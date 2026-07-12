using System;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.Messages;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotAutoCharge
    {
        private static int _lastTurn = -1;

        public static void TryRun(string reason)
        {
            GameObject actor = The.Player;
            try
            {
                int turn = (int)(The.Game?.Turns ?? -1);
                if (turn == _lastTurn)
                {
                    return;
                }
                _lastTurn = turn;

                AutopilotSafetyContext context = AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.AutoCharge,
                    execute: true,
                    settingsFeatureEnabled: settings =>
                        settings.Equipment.AutoChargeMaintenance
                        || settings.Equipment.ReactiveCellReplacement);
                if (context.Blocked)
                {
                    return;
                }

                bool autoMaintenance = context.Settings.Equipment.AutoChargeMaintenance;

                AutopilotChargeReport report = AutopilotCharge.Run(
                    context,
                    missingOrEmptyOnly: !autoMaintenance,
                    maxVanillaActions: 1);

                if (report.ReplacementsDone <= 0 && !report.ReplacementAttempted)
                {
                    return;
                }

                AutopilotLog.Info("Auto charge from " + reason + ":\n" + report.ToLogText());
                if (AutopilotOption.IsVerbose)
                {
                    MessageQueue.AddPlayerMessage("Qud Autopilot auto charge: " + report.Summary);
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Auto charge failed: " + exception.Message);
            }
        }
    }

    [HarmonyPatch(typeof(XRLCore), nameof(XRLCore.PlayerTurn))]
    internal static class AutopilotAutoChargePlayerTurnPatch
    {
        public static void Prefix()
        {
            AutopilotAutoCharge.TryRun("player turn");
        }
    }
}
