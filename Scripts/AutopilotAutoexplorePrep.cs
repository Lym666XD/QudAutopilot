using System;
using XRL.Messages;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotAutoexplorePrep
    {
        private static DateTime _lastInventoryHintAt = DateTime.MinValue;

        public static bool TryPrepare(GameObject actor, out bool cancelAutoexplore)
        {
            cancelAutoexplore = false;
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsAutoexplorePrep)
            {
                return false;
            }
            if (actor == null || !actor.IsPlayer())
            {
                return false;
            }

            bool didAnything = false;
            try
            {
                if (AutopilotOption.IsAutoexplorePrepReload && AutopilotOption.IsReloadModule && TryReload(actor))
                {
                    cancelAutoexplore = true;
                    return true;
                }

                if (AutopilotOption.IsAutoexplorePrepPickup && AutopilotOption.IsPickupModule)
                {
                    didAnything = TryPickup(actor) || didAnything;
                }

                if (AutopilotOption.IsAutoexplorePrepInventoryHint && AutopilotOption.IsInventoryAdvisorModule)
                {
                    didAnything = TryInventoryHint(actor) || didAnything;
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Autoexplore preparation failed: " + exception.Message);
            }

            return didAnything;
        }

        private static bool TryReload(GameObject actor)
        {
            AutopilotReloadReport preview = AutopilotReload.Preview(actor);
            if (preview.Blocked || preview.WeaponsNeedingReload <= 0)
            {
                return false;
            }

            AutopilotReloadReport reload = AutopilotReload.Run(actor);
            AutopilotLog.Info("Autoexplore prep reload:\n" + reload.ToLogText());
            if (reload.ReloadCommandAccepted)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot autoexplore prep: reloading first.");
                return true;
            }

            return false;
        }

        private static bool TryPickup(GameObject actor)
        {
            AutopilotPickupReport report = AutopilotPickup.Run(actor);
            if (report.Blocked)
            {
                AutopilotLog.Debug("Autoexplore prep pickup skipped: " + report.BlockReason);
                return false;
            }

            if (report.PickedUp > 0)
            {
                AutopilotLog.Info("Autoexplore prep pickup:\n" + report.ToLogText());
                MessageQueue.AddPlayerMessage("Qud Autopilot autoexplore prep: picked up " + report.PickedUp + " nearby item stack(s).");
                return true;
            }

            return false;
        }

        private static bool TryInventoryHint(GameObject actor)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastInventoryHintAt).TotalSeconds < 30)
            {
                return false;
            }

            AutopilotInventoryAdvisorReport report = AutopilotInventoryAdvisor.Build(actor);
            if (report.Blocked || report.Recommendations.Count == 0)
            {
                return false;
            }

            AutopilotInventoryAdvisorItem top = report.Recommendations[0];
            if (top == null || top.RecommendationPriority <= 0)
            {
                return false;
            }

            _lastInventoryHintAt = now;
            string message = "Qud Autopilot inventory hint: "
                + top.RecommendedAction
                + " "
                + AutopilotItemFacts.GetCleanDisplayName(top.Item)
                + " before long autoexplore.";
            AutopilotLog.Info("Autoexplore prep inventory hint: " + message + "\n" + report.ToLogText());
            MessageQueue.AddPlayerMessage(message);
            return true;
        }
    }
}
