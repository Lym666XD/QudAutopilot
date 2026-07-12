using System;
using HarmonyLib;
using XRL.World;

namespace QudAutopilot
{
    [HarmonyPatch(typeof(GameObject), nameof(GameObject.HandleEvent), new Type[]
    {
        typeof(AutoexploreObjectEvent)
    })]
    internal static class AutopilotAutoexploreItemEventPatch
    {
        [ThreadStatic]
        private static bool _adjusting;

        [HarmonyPostfix]
        internal static void Postfix(GameObject __instance, AutoexploreObjectEvent __0)
        {
            AutoexploreObjectEvent E = __0;
            // Vanilla Check, CheckForAdjacent, and GetAdjacentAction dispatch this singleton
            // event to Actor and then Item, and only afterwards inspect Command/AllowRetry.
            // Adjust once at the item-return boundary without wrapping any by-ref method or
            // modifying the original HandleEvent result.
            if (_adjusting
                || __instance == null
                || E == null
                || E.Actor == null
                || E.Item == null
                || ReferenceEquals(E.Actor, E.Item)
                || !ReferenceEquals(__instance, E.Item))
            {
                return;
            }

            string command = E.Command;
            bool allowRetry = E.AllowRetry;
            _adjusting = true;
            try
            {
                if (AutopilotAutoget.TryAdjustAutoexploreCommand(
                        E.Actor,
                        E.Item,
                        ref command,
                        ref allowRetry))
                {
                    E.Command = command;
                    E.AllowRetry = allowRetry;
                }
            }
            catch
            {
                // Never let an optional preference hook interrupt vanilla event dispatch.
                // The event fields are committed only after a successful adjustment.
            }
            finally
            {
                _adjusting = false;
            }
        }
    }
}
