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
        private static bool _safePauseLogged;

        public static void TryRun(string reason)
        {
            GameObject actor = The.Player;
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.AutoCharge, actor)
                || (!AutopilotOption.IsAutoChargeMaintenance && !AutopilotOption.IsReactiveCellReplacement))
            {
                return;
            }

            if (AutopilotCharge.IsExecutionSafePaused)
            {
                if (!_safePauseLogged)
                {
                    _safePauseLogged = true;
                    AutopilotLog.Warn("Auto charge " + AutopilotCharge.ExecutionSafePauseReason + "; no cell replacement was attempted.");
                }
                return;
            }

            try
            {
                int turn = (int)(The.Game?.Turns ?? -1);
                if (turn == _lastTurn)
                {
                    return;
                }
                _lastTurn = turn;

                if (actor == null || !actor.IsPlayer())
                {
                    return;
                }

                if (AutopilotOption.IsSafeMode)
                {
                    AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                    if (!safety.Safe)
                    {
                        return;
                    }
                }

                AutopilotChargeReport report = AutopilotOption.IsAutoChargeMaintenance
                    ? AutopilotCharge.Run(actor)
                    : AutopilotCharge.RunMissingOrEmpty(actor);

                if (report.ReplacementsDone <= 0)
                {
                    return;
                }

                try
                {
                    actor.UseEnergy(1000, "Qud Autopilot cell replacement");
                }
                catch (Exception exception)
                {
                    AutopilotLog.Debug("Auto cell replacement could not spend energy: " + exception.Message);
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
