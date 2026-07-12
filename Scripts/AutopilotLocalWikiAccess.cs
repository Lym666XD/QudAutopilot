using XRL.World;

namespace QudAutopilot
{
    internal sealed class AutopilotLocalWikiAccessSnapshot
    {
        public bool AllowUnidentified { get; private set; }

        internal AutopilotLocalWikiAccessSnapshot(bool allowUnidentified)
        {
            AllowUnidentified = allowUnidentified;
        }

        public bool TryAuthorize(
            GameObject target,
            out bool spoiler,
            out string reason)
        {
            spoiler = false;
            reason = null;
            if (target == null)
            {
                reason = "No object is available for local wiki/XML inspection.";
                return false;
            }

            bool understood;
            try
            {
                understood = target.Understood();
            }
            catch
            {
                reason = "Qud Autopilot could not verify whether this object is understood; local wiki/XML access was denied.";
                return false;
            }

            if (understood)
            {
                return true;
            }
            if (!AllowUnidentified)
            {
                reason = "This object is not understood. Enable the explicit unidentified-item spoiler toggle to inspect its local wiki/XML data.";
                return false;
            }

            spoiler = true;
            return true;
        }
    }

    internal static class AutopilotLocalWikiAccess
    {
        public static AutopilotLocalWikiAccessSnapshot CaptureDisclosure(GameObject actor)
        {
            bool allowUnidentified = false;
            try
            {
                AutopilotAutomationSettingsFile settings;
                allowUnidentified = AutopilotFeatureGate.CanRun(
                        AutopilotFeature.LocalWiki,
                        actor)
                    && AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                    && settings.Info != null
                    && settings.Info.LocalWikiItemAction
                    && settings.Info.LocalWikiAllowUnidentified;
            }
            catch
            {
                allowUnidentified = false;
            }
            return new AutopilotLocalWikiAccessSnapshot(allowUnidentified);
        }

        public static bool TryCapture(
            GameObject actor,
            out AutopilotLocalWikiAccessSnapshot snapshot,
            out string reason)
        {
            snapshot = null;
            reason = null;

            try
            {
                AutopilotAutomationSettingsFile settings;
                if (!AutopilotFeatureGate.CanRun(AutopilotFeature.LocalWiki, actor)
                    || !AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                    || settings.Info == null
                    || !settings.Info.LocalWikiItemAction)
                {
                    reason = "Local wiki/XML access is disabled or its validated settings are unavailable.";
                    return false;
                }

                snapshot = new AutopilotLocalWikiAccessSnapshot(
                    settings.Info.LocalWikiAllowUnidentified);
                return true;
            }
            catch
            {
                // Inventory-action discovery and render gates must never propagate a
                // settings/game-state exception into vanilla UI dispatch. Fail closed.
                snapshot = null;
                reason = "Qud Autopilot could not validate local wiki/XML access; access was denied.";
                return false;
            }
        }
    }
}
