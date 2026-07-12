using XRL;
using XRL.Core;

namespace QudAutopilot
{
    [HasCallAfterGameLoaded]
    internal static class AutopilotBootstrap
    {
        private const long ReactiveRetryDelayTurns = 10L;

        private static bool _initialized;
        private static bool _initializing;
        private static string _lastGameLoadedFailure;
        private static string _lastCoreInitializationFailure;
        private static XRLGame _coreAttemptGame;
        private static string _coreAttemptGameId;
        private static long _coreRetryAfterTurn = long.MinValue;
        private static string _lastAutomationSettingsError;
        private static XRLGame _settingsAttemptGame;
        private static string _settingsAttemptGameId;
        private static long _settingsRetryAfterTurn = long.MinValue;
        private static string _lastImportantSignalCatalogError;
        private static XRLGame _catalogAttemptGame;
        private static string _catalogAttemptGameId;
        private static long _catalogRetryAfterTurn = long.MinValue;

        [CallAfterGameLoaded]
        public static void OnGameLoaded()
        {
            try
            {
                if (!AutopilotFeatureGate.CanInitializeRuntime())
                {
                    return;
                }
                EnsureReactiveReady("game loaded");
                _lastGameLoadedFailure = null;
            }
            catch (System.Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastGameLoadedFailure,
                    "Bootstrap game-load callback",
                    exception);
            }
        }

        public static void EnsureReactiveReady(string reason)
        {
            if (!AutopilotFeatureGate.CanInitializeRuntime())
            {
                return;
            }
            EnsureInitialized(reason, false);
            if (!_initialized)
            {
                return;
            }
            EnsureAutomationSettingsCache();
            EnsureImportantSignalCatalog();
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

            bool retryReady = ShouldAttemptReactiveLoad(
                ref _coreAttemptGame,
                ref _coreAttemptGameId,
                ref _coreRetryAfterTurn,
                _lastCoreInitializationFailure != null);
            if (!allowRecovery && !retryReady)
            {
                return;
            }

            _initializing = true;
            try
            {
                AutopilotPaths.EnsureDirectories();
                AutopilotConfigMigrationResult migration = AutopilotConfigMigration.RunStartupMigration();
                TryWriteBootstrapLog(delegate
                {
                    AutopilotLog.StartSession(reason);
                    AutopilotLog.Info(migration.BuildSummary(), force: true);
                });
                if (migration.CanInitializeDefaults)
                {
                    AutopilotConfig.EnsureDefaultFiles(false, migration);
                    AutopilotLegacyOptionsMigration.RunOnce();
                    _initialized = true;
                    _lastCoreInitializationFailure = null;
                    _coreRetryAfterTurn = long.MinValue;
                    TryWriteBootstrapLog(delegate
                    {
                        AutopilotLog.Info(
                            "Bootstrap complete; migration-withheld defaults: "
                            + migration.DefaultsWithheld + ".");
                    });
                }
                else
                {
                    RecordCoreInitializationFailure(new System.InvalidOperationException(
                        "Default initialization could not start because the Local root is unavailable."));
                }
            }
            catch (System.Exception exception)
            {
                // Do not cache an installation-directory fallback or a failed initialization.
                // A later bounded retry or explicit recovery command can try again after the
                // platform data path/configuration becomes available.
                RecordCoreInitializationFailure(exception);
            }
            finally
            {
                _initializing = false;
            }
        }

        private static void RecordCoreInitializationFailure(System.Exception exception)
        {
            ScheduleReactiveRetry(_coreAttemptGame, ref _coreRetryAfterTurn);
            AutopilotRuntimeFailureBoundary.ReportOnce(
                ref _lastCoreInitializationFailure,
                "Core bootstrap initialization",
                exception);
        }

        private static void TryWriteBootstrapLog(System.Action write)
        {
            try
            {
                if (write != null)
                {
                    write();
                }
            }
            catch (System.Exception exception)
            {
                try
                {
                    UnityEngine.Debug.LogWarning(
                        "QudAutopilot: bootstrap logging failed but configuration initialization continues. "
                        + exception.Message);
                }
                catch
                {
                }
            }
        }

        private static void EnsureAutomationSettingsCache()
        {
            AutopilotAutomationSettingsFile existing;
            if (AutopilotAutomationSettings.TryGetCachedValidated(out existing))
            {
                _lastAutomationSettingsError = null;
                _settingsRetryAfterTurn = long.MinValue;
                return;
            }
            if (!ShouldAttemptReactiveLoad(
                ref _settingsAttemptGame,
                ref _settingsAttemptGameId,
                ref _settingsRetryAfterTurn,
                _lastAutomationSettingsError != null))
            {
                return;
            }

            string error;
            if (AutopilotAutomationSettings.Reload(out error))
            {
                _lastAutomationSettingsError = null;
                _settingsRetryAfterTurn = long.MinValue;
                return;
            }

            ScheduleReactiveRetry(_settingsAttemptGame, ref _settingsRetryAfterTurn);
            string normalized = string.IsNullOrEmpty(error) ? "unknown settings load failure" : error;
            if (!string.Equals(
                _lastAutomationSettingsError,
                normalized,
                System.StringComparison.Ordinal))
            {
                _lastAutomationSettingsError = normalized;
                AutopilotLog.Warn(
                    "Automation settings were not preloaded; reactive display features remain fail-closed and will retry: "
                    + normalized);
            }
        }

        private static void EnsureImportantSignalCatalog()
        {
            AutopilotImportantSignalCatalogSnapshot existing;
            if (AutopilotImportantSignalCatalog.TryGet(out existing))
            {
                _lastImportantSignalCatalogError = null;
                _catalogRetryAfterTurn = long.MinValue;
                return;
            }
            if (!ShouldAttemptReactiveLoad(
                ref _catalogAttemptGame,
                ref _catalogAttemptGameId,
                ref _catalogRetryAfterTurn,
                _lastImportantSignalCatalogError != null))
            {
                return;
            }

            string error;
            if (AutopilotImportantSignalCatalog.TryLoad(out error))
            {
                _lastImportantSignalCatalogError = null;
                _catalogRetryAfterTurn = long.MinValue;
                return;
            }

            ScheduleReactiveRetry(_catalogAttemptGame, ref _catalogRetryAfterTurn);
            string normalized = string.IsNullOrEmpty(error) ? "unknown catalog load failure" : error;
            if (!string.Equals(
                _lastImportantSignalCatalogError,
                normalized,
                System.StringComparison.Ordinal))
            {
                _lastImportantSignalCatalogError = normalized;
                AutopilotLog.Warn(
                    "Important-target faction/skill catalog was not preloaded; trainer markers remain fail-closed: "
                    + normalized);
            }
        }

        private static bool ShouldAttemptReactiveLoad(
            ref XRLGame attemptGame,
            ref string attemptGameId,
            ref long retryAfterTurn,
            bool previousAttemptFailed)
        {
            XRLGame game = The.Game;
            string gameId;
            if (!AutopilotPaths.TryGetGameId(game, out gameId))
            {
                gameId = null;
            }
            if (!object.ReferenceEquals(attemptGame, game)
                || !string.Equals(attemptGameId, gameId, System.StringComparison.Ordinal))
            {
                attemptGame = game;
                attemptGameId = gameId;
                retryAfterTurn = long.MinValue;
                return true;
            }
            if (!previousAttemptFailed)
            {
                return true;
            }

            long turn = TryGetTurn(game);
            return turn != long.MinValue
                && (retryAfterTurn == long.MinValue || turn >= retryAfterTurn);
        }

        private static void ScheduleReactiveRetry(XRLGame game, ref long retryAfterTurn)
        {
            long turn = TryGetTurn(game);
            retryAfterTurn = turn == long.MinValue
                ? long.MinValue
                : (turn > long.MaxValue - ReactiveRetryDelayTurns
                    ? long.MaxValue
                    : turn + ReactiveRetryDelayTurns);
        }

        private static long TryGetTurn(XRLGame game)
        {
            try
            {
                return game == null ? long.MinValue : game.Turns;
            }
            catch
            {
                return long.MinValue;
            }
        }
    }
}
