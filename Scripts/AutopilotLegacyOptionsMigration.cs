using System;
using XRL.UI;

namespace QudAutopilot
{
    /// <summary>
    /// Hidden legacy Options are no longer an authoritative settings source or
    /// a runtime readiness gate. Once Options is available, retain a narrow,
    /// read-only diagnostic for the three values that historically fed external
    /// settings. Existing migration reports remain untouched.
    /// </summary>
    internal static class AutopilotLegacyOptionsMigration
    {
        private static readonly object AttemptGate = new object();
        private static bool _attempted;

        private static readonly string[] SupportedLegacyIds =
        {
            AutopilotOption.HookAutoget,
            AutopilotOption.AutoDisassembleAfterPickup,
            AutopilotOption.NormalizeScrapToggleKeys
        };

        public static void RunOnce()
        {
            if (!AutopilotFeatureGate.OptionsReady)
            {
                return;
            }

            lock (AttemptGate)
            {
                if (_attempted)
                {
                    return;
                }
                _attempted = true;
            }

            for (int i = 0; i < SupportedLegacyIds.Length; i++)
            {
                string id = SupportedLegacyIds[i];
                try
                {
                    if (!Options.HasOptionValue(id))
                    {
                        continue;
                    }
                    string value = Options.GetOption(id, string.Empty);
                    AutopilotLog.Info(
                        "Observed hidden legacy option " + id + "=" + value
                        + "; authoritative external settings were not changed.");
                }
                catch (Exception exception)
                {
                    AutopilotLog.Warn(
                        "Could not inspect one hidden legacy option; external settings remain authoritative: "
                        + id + ": " + exception.Message);
                }
            }
        }
    }
}
