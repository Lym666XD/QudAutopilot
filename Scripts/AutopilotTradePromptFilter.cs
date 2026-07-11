using System;
using System.Reflection;
using HarmonyLib;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Conversations;

namespace QudAutopilot
{
    internal static class AutopilotTradePromptFilter
    {
        private const ulong YoureNotADromadWorkshopId = 3395418832UL;
        private const string YoureNotADromadModId = "yourenotadromad";

        // Kept injectable so fault/static tests can exercise this observation-only hook without
        // constructing the external settings service. Production uses the persisted v3 toggle.
        internal static Func<bool> EnablePredicate = DefaultEnablePredicate;

        public static void Apply(GameObject actor, GameObject trader, ref bool canTrade)
        {
            // This hook may only tighten a successful vanilla result. Every unknown or failed
            // observation deliberately leaves the conversation option available.
            if (!canTrade)
            {
                return;
            }

            try
            {
                Func<bool> predicate = EnablePredicate;
                if (predicate == null || !predicate() || ExternalFilterIsActive())
                {
                    return;
                }

                if (actor == null || actor != The.Player || trader == null)
                {
                    return;
                }

                GameObject validatedTrader = trader;
                if (!GameObject.Validate(ref validatedTrader) || validatedTrader.IsPlayerLed())
                {
                    return;
                }

                if (HasTradeableInventory(actor, validatedTrader))
                {
                    return;
                }

                if (!AllowTradeWithNoInventoryEvent.Check(actor, validatedTrader))
                {
                    canTrade = false;
                }
            }
            catch (Exception exception)
            {
                // Conversation access is more important than this cosmetic filter. Logging is
                // separately guarded so even an unavailable logger cannot turn fail-open into a
                // failed conversation check.
                try
                {
                    AutopilotLog.Debug("Trade prompt filter failed open: " + exception.Message);
                }
                catch
                {
                }
            }
        }

        private static bool DefaultEnablePredicate()
        {
            return AutopilotOption.IsHideEmptyTradeConversationOption;
        }

        private static bool ExternalFilterIsActive()
        {
            ModInfo workshopMod = ModManager.GetMod(YoureNotADromadWorkshopId);
            if (workshopMod != null && workshopMod.IsEnabled)
            {
                return true;
            }

            ModInfo idMod = ModManager.GetMod(YoureNotADromadModId);
            return idMod != null && idMod.IsEnabled;
        }

        private static bool HasTradeableInventory(GameObject actor, GameObject trader)
        {
            if (trader.Inventory == null)
            {
                return false;
            }

            TradeUI.TradeScreenMode previousMode = TradeUI.ScreenMode;
            try
            {
                // ValidForTrade reads this process-global mode. Restore the exact prior value even
                // when an event handler throws; nested calls naturally restore in LIFO order.
                TradeUI.ScreenMode = TradeUI.TradeScreenMode.Trade;
                bool acceptRelevant = CanAcceptObjectEvent.Relevant(actor);
                var inventory = trader.Inventory.GetObjects();
                for (int i = 0; i < inventory.Count; i++)
                {
                    GameObject item = inventory[i];
                    if (GameObject.Validate(ref item)
                        && IsValidForTradeInTradeMode(item, trader, actor, 1f, acceptRelevant))
                    {
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                TradeUI.ScreenMode = previousMode;
            }
        }

        internal static bool IsValidForTradeInTradeMode(
            GameObject item,
            GameObject trader,
            GameObject actor,
            float costMultiple,
            bool acceptRelevant)
        {
            TradeUI.TradeScreenMode previousMode = TradeUI.ScreenMode;
            try
            {
                TradeUI.ScreenMode = TradeUI.TradeScreenMode.Trade;
                return TradeUI.ValidForTrade(item, trader, actor, costMultiple, acceptRelevant);
            }
            finally
            {
                TradeUI.ScreenMode = previousMode;
            }
        }
    }

    [HarmonyPatch]
    internal static class AutopilotCanTradeCheckPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(CanTradeEvent),
                nameof(CanTradeEvent.Check),
                new Type[]
                {
                    typeof(GameObject),
                    typeof(GameObject),
                    typeof(GameObject),
                    typeof(GameObject),
                    typeof(GameObject).MakeByRefType(),
                    typeof(Conversation),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool)
                });
        }

        [HarmonyPostfix]
        private static void Postfix(GameObject Actor, ref GameObject Trader, ref bool __result)
        {
            AutopilotTradePromptFilter.Apply(Actor, Trader, ref __result);
        }
    }
}
