using System;
using HarmonyLib;
using XRL;
using XRL.Core;

namespace QudAutopilot
{
    [HarmonyPatch(typeof(XRLCore), nameof(XRLCore.PlayerTurn))]
    internal static class AutopilotRuntimePlayerTurnPatch
    {
        private static string _lastFailure;
        private static string _lastTidyFailure;

        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            try
            {
                AutopilotBootstrap.EnsureReactiveReady("player turn");
                AutopilotImportantTargets.ObserveVisibleTargets(The.Player, "player turn");
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                // This prefix runs before the core player-turn method. No Qud Autopilot
                // initialization or optional journal failure may prevent vanilla from taking
                // the turn. Repeated identical failures are reported once until a clean turn.
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Reactive player-turn preparation",
                    exception);
            }

            try
            {
                AutopilotTidyScheduler.OnPlayerTurn(The.Player);
                _lastTidyFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastTidyFailure,
                    "Scheduled Tidy player-turn consumption",
                    exception);
            }
        }
    }
}
