using XRL;

namespace QudAutopilot
{
    [HasCallAfterGameLoaded]
    internal static class AutopilotBootstrap
    {
        private static bool _initialized;
        private static bool _initializing;

        [CallAfterGameLoaded]
        public static void OnGameLoaded()
        {
            if (!AutopilotFeatureGate.CanInitializeRuntime())
            {
                return;
            }
            EnsureInitialized("game loaded", false);
        }

        public static void EnsureInitialized(string reason, bool allowRecovery = false)
        {
            if (_initializing || (_initialized && !allowRecovery))
            {
                return;
            }
            if (!AutopilotFeatureGate.CanInitializeRuntime() && !allowRecovery)
            {
                return;
            }

            _initializing = true;
            try
            {
                AutopilotPaths.EnsureDirectories();
                AutopilotConfigMigrationResult migration = AutopilotConfigMigration.RunStartupMigration();
                AutopilotLog.StartSession(reason);
                AutopilotLog.Info(migration.BuildSummary(), force: true);
                if (migration.CanInitializeDefaults)
                {
                    AutopilotConfig.EnsureDefaultFiles(false, migration);
                    AutopilotLegacyOptionsMigration.RunOnce();
                    _initialized = true;
                    AutopilotLog.Info(
                        "Bootstrap complete; migration-withheld defaults: "
                        + migration.DefaultsWithheld + ".");
                }
                else
                {
                    AutopilotLog.Warn("Default initialization could not start because the Local root is unavailable.");
                }
            }
            catch (System.Exception exception)
            {
                // Do not cache an installation-directory fallback or a failed initialization.
                // A later call can retry after the platform data path becomes available.
                UnityEngine.Debug.LogError("QudAutopilot: bootstrap failed; runtime configuration remains inactive. " + exception);
            }
            finally
            {
                _initializing = false;
            }
        }
    }
}
