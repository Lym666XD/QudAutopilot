using System;
using System.IO;
using XRL;

namespace QudAutopilot
{
    internal static class AutopilotPaths
    {
        public const string ModId = "Lym_QudAutopilot";
        public const string ModTitle = "Qud Autopilot";

        private static string _modDirectory;

        public static string ModDirectory
        {
            get
            {
                if (string.IsNullOrEmpty(_modDirectory))
                {
                    _modDirectory = ResolveModDirectory();
                }
                return _modDirectory;
            }
        }

        public static string ConfigDirectory => Path.Combine(ModDirectory, "Config");
        public static string DocsDirectory => Path.Combine(ModDirectory, "Docs");
        public static string RulesDirectory => Path.Combine(ConfigDirectory, "rules");
        public static string StateDirectory => Path.Combine(ConfigDirectory, "state");
        public static string LogsDirectory => Path.Combine(ModDirectory, "Logs");
        public static string LogFile => Path.Combine(LogsDirectory, "QudAutopilot.log");
        public static string ValidationReportFile => Path.Combine(LogsDirectory, "InGameValidationResults.md");
        public static string MilestonesFile => Path.Combine(DocsDirectory, "Milestones.zh-CN.md");
        public static string MilestoneUpdateBackupFile => Path.Combine(LogsDirectory, "Milestones.zh-CN.before-test-update.md");

        public static string AutogetRulesFile => Path.Combine(RulesDirectory, "autoget.json");
        public static string DisassembleRulesFile => Path.Combine(RulesDirectory, "disassemble.json");
        public static string SellRulesFile => Path.Combine(RulesDirectory, "sell.json");
        public static string BuyRulesFile => Path.Combine(RulesDirectory, "buy.json");
        public static string UnloadRulesFile => Path.Combine(RulesDirectory, "unload.json");
        public static string ChargeRulesFile => Path.Combine(RulesDirectory, "charge.json");
        public static string LiquidRulesFile => Path.Combine(RulesDirectory, "liquids.json");
        public static string CombatRulesFile => Path.Combine(RulesDirectory, "combat.json");
        public static string AutomationSettingsFile => Path.Combine(StateDirectory, "automation_settings.json");
        public static string ProfileFile => Path.Combine(StateDirectory, "profile.json");
        public static string ProtectedStorageFile => Path.Combine(StateDirectory, "protected_storage.json");
        public static string ImportantTargetsFile => Path.Combine(StateDirectory, "important_targets.json");
        public static string TestMatrixFile => Path.Combine(StateDirectory, "test_matrix.json");

        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(ConfigDirectory);
            Directory.CreateDirectory(RulesDirectory);
            Directory.CreateDirectory(StateDirectory);
            Directory.CreateDirectory(LogsDirectory);
        }

        private static string ResolveModDirectory()
        {
            try
            {
                ModInfo modInfo = ModManager.GetMod(ModId) ?? ModManager.GetMod(ModTitle);
                if (modInfo != null && !string.IsNullOrEmpty(modInfo.Path))
                {
                    return modInfo.Path;
                }
            }
            catch
            {
                // Options and ModManager can be unavailable during very early static initialization.
            }

            try
            {
                string assemblyLocation = typeof(AutopilotPaths).Assembly.Location;
                if (!string.IsNullOrEmpty(assemblyLocation))
                {
                    string directory = Path.GetDirectoryName(assemblyLocation);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        return directory;
                    }
                }
            }
            catch
            {
                // Fall through to current directory.
            }

            return Environment.CurrentDirectory;
        }
    }
}
