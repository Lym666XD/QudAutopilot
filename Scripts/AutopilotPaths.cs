using System;
using System.IO;
using XRL;
using XRL.Core;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotPaths
    {
        public const string ModId = "Lym_QudAutopilot";
        public const string ModTitle = "Qud Autopilot";

        private static string _modDirectory;
        private static readonly object DirectoryGate = new object();
        private static string _initializedCoreRoot;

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

        // DataManager is not available during every static initialization phase. Deliberately
        // resolve this on each access instead of caching a fallback inside the mod directory.
        public static string RuntimeDirectory => DataManager.LocalPath("QudAutopilot");
        public static string ConfigDirectory => RuntimeDirectory;
        public static string RulesDirectory => Path.Combine(RuntimeDirectory, "rules");
        public static string StateDirectory => Path.Combine(RuntimeDirectory, "state");
        public static string LogsDirectory => Path.Combine(RuntimeDirectory, "logs");
        public static string BackupsDirectory => Path.Combine(RuntimeDirectory, "backups");
        public static string MigrationDirectory => Path.Combine(RuntimeDirectory, "migration");
        public static string ValidationDirectory => Path.Combine(RuntimeDirectory, "validation");
        public static string LastKnownGoodDirectory => Path.Combine(BackupsDirectory, "last-known-good");
        public static string LegacyBackupDirectory => Path.Combine(BackupsDirectory, "legacy-import-v1");
        public static string LegacyBackupV2Directory => Path.Combine(BackupsDirectory, "legacy-import-v2");
        public static string AutomationSettingsSchemaBackupDirectory => Path.Combine(BackupsDirectory, "automation-settings-schema-v1");
        public static string AutomationSettingsV3BackupDirectory => Path.Combine(BackupsDirectory, "automation-settings-schema-v3");
        public static string DisassemblyPolicyBackupDirectory => Path.Combine(BackupsDirectory, "disassembly-policy-v1");
        public static string UnassignedStateDirectory => Path.Combine(StateDirectory, "unassigned");
        public static string LogsArchiveDirectory => Path.Combine(LogsDirectory, "archive");
        public static string ValidationHistoryDirectory => Path.Combine(ValidationDirectory, "history");

        // Packaged files are immutable installation assets. Legacy aliases are retained so the
        // one-way migration can keep reading old installs without making them active again.
        public static string PackagedConfigDirectory => Path.Combine(ModDirectory, "Config");
        public static string PackagedRulesDirectory => Path.Combine(PackagedConfigDirectory, "rules");
        public static string PackagedStateDirectory => Path.Combine(PackagedConfigDirectory, "state");
        public static string LegacyConfigDirectory => PackagedConfigDirectory;
        public static string LegacyRulesDirectory => PackagedRulesDirectory;
        public static string LegacyStateDirectory => PackagedStateDirectory;
        public static string LegacyLogsDirectory => Path.Combine(ModDirectory, "Logs");

        public static string DocsDirectory => Path.Combine(ModDirectory, "Docs");
        public static string LogFile => Path.Combine(LogsDirectory, "QudAutopilot.log");
        public static string ValidationReportFile => Path.Combine(ValidationDirectory, "InGameValidationResults.md");
        public static string MigrationReportFile => Path.Combine(MigrationDirectory, "legacy-migration-v1.md");
        public static string MigrationDryRunFile => Path.Combine(MigrationDirectory, "v1", "dry-run.json");
        public static string MigrationResultFile => Path.Combine(MigrationDirectory, "v1", "report.json");
        public static string MigrationCompletedFile => Path.Combine(MigrationDirectory, "v1", "completed.json");
        public static string MigrationApprovalFile => Path.Combine(MigrationDirectory, "v1", "approved.json");
        public static string MigrationV2ReportFile => Path.Combine(MigrationDirectory, "v2", "legacy-migration-v2.md");
        public static string MigrationV2DryRunFile => Path.Combine(MigrationDirectory, "v2", "dry-run.json");
        public static string MigrationV2ResultFile => Path.Combine(MigrationDirectory, "v2", "report.json");
        public static string MigrationV2CompletedFile => Path.Combine(MigrationDirectory, "v2", "completed.json");
        public static string MigrationV2ApprovalFile => Path.Combine(MigrationDirectory, "v2", "approved.json");
        public static string LegacyOptionsMigrationFile => Path.Combine(MigrationDirectory, "legacy-options-v1.json");
        public static string LegacyOptionsMigrationIncompleteFile => Path.Combine(MigrationDirectory, "legacy-options-v1.incomplete.json");
        public static string AutomationSettingsSchemaMigrationFile => Path.Combine(MigrationDirectory, "automation-settings-v2.json");
        public static string AutomationSettingsV3MigrationFile => Path.Combine(MigrationDirectory, "automation-settings-v3.json");
        public static string DisassemblyPolicyMigrationFile => Path.Combine(MigrationDirectory, "disassembly-policy-v1.json");
        public static string MilestonesFile => Path.Combine(DocsDirectory, "Milestones.zh-CN.md");
        public static string MilestoneUpdateBackupFile => Path.Combine(LogsDirectory, "Milestones.zh-CN.before-test-update.md");

        public static string AutogetRulesFile => Path.Combine(RulesDirectory, "autoget.json");
        public static string DisassembleRulesFile => Path.Combine(RulesDirectory, "disassemble.json");
        public static string SellRulesFile => Path.Combine(RulesDirectory, "sell.json");
        public static string BuyRulesFile => Path.Combine(RulesDirectory, "buy.json");
        public static string UnloadRulesFile => Path.Combine(RulesDirectory, "unload.json");
        public static string ChargeRulesFile => Path.Combine(RulesDirectory, "charge.json");
        public static string LiquidRulesFile => Path.Combine(RulesDirectory, "liquids.json");

        // Retired/reserved paths remain addressable for cleanup and diagnostics, but bootstrap
        // neither migrates nor creates these as active configuration.
        public static string CombatRulesFile => Path.Combine(RulesDirectory, "combat.json");
        public static string AutomationSettingsFile => Path.Combine(StateDirectory, "automation_settings.json");
        public static string ProfileFile => Path.Combine(StateDirectory, "profile.json");
        public static string ImportantTargetsFile
        {
            get
            {
                string gameId;
                return TryGetCurrentGameId(out gameId)
                    ? Path.Combine(StateDirectory, MakeSafePathSegment(gameId), "important_targets.json")
                    : null;
            }
        }
        public static string TestMatrixFile => Path.Combine(ValidationDirectory, "test_matrix.json");

        public static string LegacyAutogetRulesFile => Path.Combine(LegacyRulesDirectory, "autoget.json");
        public static string LegacyDisassembleRulesFile => Path.Combine(LegacyRulesDirectory, "disassemble.json");
        public static string LegacySellRulesFile => Path.Combine(LegacyRulesDirectory, "sell.json");
        public static string LegacyBuyRulesFile => Path.Combine(LegacyRulesDirectory, "buy.json");
        public static string LegacyUnloadRulesFile => Path.Combine(LegacyRulesDirectory, "unload.json");
        public static string LegacyChargeRulesFile => Path.Combine(LegacyRulesDirectory, "charge.json");
        public static string LegacyLiquidRulesFile => Path.Combine(LegacyRulesDirectory, "liquids.json");
        public static string LegacyCombatRulesFile => Path.Combine(LegacyRulesDirectory, "combat.json");
        public static string LegacyAutomationSettingsFile => Path.Combine(LegacyStateDirectory, "automation_settings.json");
        public static string LegacyProfileFile => Path.Combine(LegacyStateDirectory, "profile.json");
        public static string LegacyProtectedStorageFile => Path.Combine(LegacyStateDirectory, "protected_storage.json");
        public static string LegacyImportantTargetsFile => Path.Combine(LegacyStateDirectory, "important_targets.json");
        public static string LegacyTestMatrixFile => Path.Combine(LegacyStateDirectory, "test_matrix.json");

        public static void EnsureDirectories()
        {
            // Let DataManager.LocalPath failures propagate. Falling back to the installation
            // directory here would make mutable data vulnerable to Workshop replacement.
            string root = RuntimeDirectory;
            lock (DirectoryGate)
            {
                if (string.Equals(_initializedCoreRoot, root, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Directory.CreateDirectory(root);
                Directory.CreateDirectory(Path.Combine(root, "rules"));
                Directory.CreateDirectory(Path.Combine(root, "state"));
                _initializedCoreRoot = root;
            }
        }

        public static string GetLastKnownGoodFile(string activePath)
        {
            string fullRoot = Path.GetFullPath(RuntimeDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(activePath ?? string.Empty);
            string relative;
            if (fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                relative = fullPath.Substring(fullRoot.Length);
            }
            else
            {
                relative = Path.GetFileName(fullPath);
            }

            return Path.Combine(LastKnownGoodDirectory, relative + ".lkg");
        }

        public static bool TryGetCurrentGameId(out string gameId)
        {
            try
            {
                return TryGetGameId(The.Game, out gameId);
            }
            catch
            {
                // Main menu and early game construction do not own a stable GameID yet.
                gameId = null;
                return false;
            }
        }

        internal static bool TryGetGameId(XRLGame game, out string gameId)
        {
            gameId = null;
            try
            {
                if (game == null || string.IsNullOrWhiteSpace(game.GameID))
                {
                    return false;
                }
                gameId = game.GameID.Trim();
                return gameId.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private static string MakeSafePathSegment(string value)
        {
            string result = value ?? string.Empty;
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++)
            {
                result = result.Replace(invalid[i], '_');
            }
            result = result.Replace(Path.DirectorySeparatorChar, '_').Replace(Path.AltDirectorySeparatorChar, '_');
            return result.Length == 0 ? "unavailable" : result;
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
