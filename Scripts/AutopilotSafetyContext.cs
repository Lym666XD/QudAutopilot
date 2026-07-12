using System;
using XRL.World;

namespace QudAutopilot
{
    /// <summary>
    /// Immutable, request-scoped snapshot of the global gates shared by one
    /// synchronous automation request. Object and transaction preflights must
    /// still revalidate their live game objects immediately before each native
    /// action; they must not repeat these global scans inside the same request.
    /// </summary>
    internal sealed class AutopilotSafetyContext
    {
        public readonly GameObject Actor;
        public readonly AutopilotFeature Feature;
        public readonly bool Execute;
        public readonly bool FeatureAllowed;
        public readonly bool SafeMode;
        public readonly AutopilotAutomationSettingsFile Settings;
        public readonly AutopilotSafetyReport Safety;
        public readonly string BlockReason;

        public bool Blocked
        {
            get { return !string.IsNullOrEmpty(BlockReason); }
        }

        private AutopilotSafetyContext(
            GameObject actor,
            AutopilotFeature feature,
            bool execute,
            bool featureAllowed,
            bool safeMode,
            AutopilotAutomationSettingsFile settings,
            AutopilotSafetyReport safety,
            string blockReason)
        {
            Actor = actor;
            Feature = feature;
            Execute = execute;
            FeatureAllowed = featureAllowed;
            SafeMode = safeMode;
            Settings = settings;
            Safety = safety;
            BlockReason = blockReason ?? string.Empty;
        }

        public static AutopilotSafetyContext Capture(
            GameObject actor,
            AutopilotFeature feature,
            bool execute,
            bool featureEnabled = true,
            Func<AutopilotAutomationSettingsFile, bool> settingsFeatureEnabled = null)
        {
            bool featureAllowed = false;
            bool safeMode = false;
            AutopilotAutomationSettingsFile settings = null;
            AutopilotSafetyReport safety = null;

            try
            {
                if (!GameObject.Validate(actor))
                {
                    return new AutopilotSafetyContext(
                        actor, feature, execute, false, false, null, null, "no valid actor");
                }

                featureAllowed = AutopilotFeatureGate.CanRun(feature, actor, featureEnabled);
                if (!featureAllowed)
                {
                    return new AutopilotSafetyContext(
                        actor, feature, execute, false, false, null, null,
                        feature + " gameplay gate is closed");
                }

                string settingsError;
                if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
                {
                    return new AutopilotSafetyContext(
                        actor, feature, execute, true, false, settings, null,
                        "automation settings safe-paused: " + settingsError);
                }

                if (settingsFeatureEnabled != null && !settingsFeatureEnabled(settings))
                {
                    return new AutopilotSafetyContext(
                        actor, feature, execute, false, false, settings, null,
                        feature + " settings gate is closed");
                }

                safeMode = AutopilotOption.IsSafeMode;
                if (execute && safeMode)
                {
                    safety = AutopilotSafety.Assess(actor);
                    if (safety == null || !safety.Safe)
                    {
                        return new AutopilotSafetyContext(
                            actor, feature, execute, true, true, settings, safety,
                            safety == null ? "safety scan returned no report" : safety.Summary);
                    }
                }

                return new AutopilotSafetyContext(
                    actor, feature, execute, true, safeMode, settings, safety, string.Empty);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Failed to capture an automation safety context.", exception);
                return new AutopilotSafetyContext(
                    actor, feature, execute, featureAllowed, safeMode, settings, safety,
                    "global safety snapshot failed closed: " + exception.Message);
            }
        }
    }
}
