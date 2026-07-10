using System;
using HarmonyLib;
using XRL;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal struct AutopilotTerseMessageState
    {
        public bool Applied;
        public bool Previous;
    }

    internal static class AutopilotTerseMessages
    {
        public static void Begin(out AutopilotTerseMessageState state)
        {
            state = new AutopilotTerseMessageState();
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsDeduplicateLogMessages)
            {
                return;
            }

            try
            {
                if (The.Game == null || The.Game.Player == null || The.Game.Player.Messages == null)
                {
                    return;
                }

                state.Applied = true;
                state.Previous = The.Game.Player.Messages.Terse;
                The.Game.Player.Messages.Terse = true;
            }
            catch
            {
                state.Applied = false;
            }
        }

        public static void End(AutopilotTerseMessageState state)
        {
            if (!state.Applied)
            {
                return;
            }

            try
            {
                if (The.Game != null && The.Game.Player != null && The.Game.Player.Messages != null)
                {
                    The.Game.Player.Messages.Terse = state.Previous;
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(Physics), nameof(Physics.EnterCell))]
    internal static class AutopilotEnterCellTersePatch
    {
        public static void Prefix(out AutopilotTerseMessageState __state)
        {
            AutopilotTerseMessages.Begin(out __state);
        }

        public static void Postfix(AutopilotTerseMessageState __state)
        {
            AutopilotTerseMessages.End(__state);
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), nameof(LiquidVolume.ProcessContact))]
    internal static class AutopilotLiquidContactTersePatch
    {
        public static void Prefix(out AutopilotTerseMessageState __state)
        {
            AutopilotTerseMessages.Begin(out __state);
        }

        public static void Postfix(AutopilotTerseMessageState __state)
        {
            AutopilotTerseMessages.End(__state);
        }
    }
}
