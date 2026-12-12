using System;
using System.Reflection;
using HarmonyLib;
using XRL.World;
using XRL.World.Capabilities;

namespace QudAutopilot
{
    /// <summary>
    /// Pets of Harvest Dawn's Either and Or "start to flicker" when the player levels up
    /// or earns an accomplishment, then burst 8-20 turns later with a random effect:
    /// summoned creatures, walls, a disease for everyone nearby, and so on. While one of
    /// the player's own Either/Or pets is counting down, autoexplore is stopped every turn
    /// so it does not walk the player around; waiting and resting in place are untouched.
    /// The DLC part ships in the base assembly but is bound by name, so the patch is
    /// skipped on a game build without it. Without the DLC no such pet exists.
    /// </summary>
    [HarmonyPatch]
    internal static class AutopilotEitherOrCountdownPatch
    {
        private static readonly Type PetEitherOrType = AccessTools.TypeByName("XRL.World.Parts.PetEitherOr");
        private static readonly FieldInfo CooldownField = PetEitherOrType == null
            ? null
            : AccessTools.Field(PetEitherOrType, "Cooldown");

        private static bool Prepare()
        {
            return CooldownField != null && CooldownField.FieldType == typeof(int) && TargetMethod() != null;
        }

        private static MethodBase TargetMethod()
        {
            return PetEitherOrType == null
                ? null
                : AccessTools.Method(PetEitherOrType, "HandleEvent", new Type[] { typeof(EndTurnEvent) });
        }

        // Runs after the part's own countdown step: a positive Cooldown means the pet has
        // not burst yet.
        private static void Postfix(IPart __instance)
        {
            try
            {
                if (!AutopilotOption.IsPauseForEitherOrCountdown || __instance == null)
                {
                    return;
                }

                GameObject pet = __instance.ParentObject;
                if (pet == null || !pet.IsPlayerLed())
                {
                    return;
                }

                int turns = (int)CooldownField.GetValue(__instance);
                if (turns <= 0 || !AutoAct.IsAnyExploration())
                {
                    return;
                }

                AutoAct.Interrupt(
                    pet.DisplayNameOnly + " is flickering and will burst in about " + turns + (turns == 1 ? " turn" : " turns"),
                    null,
                    pet,
                    false);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Either/Or countdown check failed: " + exception.Message);
            }
        }
    }
}
