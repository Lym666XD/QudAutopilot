using XRL;

namespace QudAutopilot
{
    [HasCallAfterGameLoaded]
    internal static class AutopilotBootstrap
    {
        private static bool _initialized;

        [CallAfterGameLoaded]
        public static void OnGameLoaded()
        {
            EnsureInitialized("game loaded");
        }

        public static void EnsureInitialized(string reason)
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            AutopilotPaths.EnsureDirectories();
            AutopilotLog.StartSession(reason);
            AutopilotConfig.EnsureDefaultFiles(false);
            AutopilotLog.Info("Bootstrap complete.");
        }
    }
}
