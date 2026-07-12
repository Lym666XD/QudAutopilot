using System;
using System.Collections.Generic;
using System.IO;

namespace QudAutopilot
{
    internal static class AutopilotPaths
    {
        private static string _modDirectory;
        private static string _runtimeDirectory;

        public static string LastKnownGoodOverride { get; set; }
        public static string LegacyBackupV2Override { get; set; }
        public static string MigrationV2DirectoryOverride { get; set; }
        public static string LiquidRulesFileOverride { get; set; }

        public static void Configure(string modDirectory, string runtimeDirectory)
        {
            _modDirectory = Path.GetFullPath(modDirectory);
            _runtimeDirectory = Path.GetFullPath(runtimeDirectory);
            LastKnownGoodOverride = null;
            LegacyBackupV2Override = null;
            MigrationV2DirectoryOverride = null;
            LiquidRulesFileOverride = null;
        }

        public static string RuntimeDirectory => _runtimeDirectory;
        public static string RulesDirectory => Path.Combine(RuntimeDirectory, "rules");
        public static string StateDirectory => Path.Combine(RuntimeDirectory, "state");
        public static string LogsDirectory => Path.Combine(RuntimeDirectory, "logs");
        public static string BackupsDirectory => Path.Combine(RuntimeDirectory, "backups");
        public static string MigrationDirectory => Path.Combine(RuntimeDirectory, "migration");
        public static string ValidationDirectory => Path.Combine(RuntimeDirectory, "validation");
        public static string LastKnownGoodDirectory => Path.Combine(BackupsDirectory, "last-known-good");
        public static string LegacyBackupDirectory => Path.Combine(BackupsDirectory, "legacy-import-v1");
        public static string LegacyBackupV2Directory => LegacyBackupV2Override
            ?? Path.Combine(BackupsDirectory, "legacy-import-v2");
        public static string AutomationSettingsV3BackupDirectory => Path.Combine(BackupsDirectory, "automation-settings-schema-v3");
        public static string UnassignedStateDirectory => Path.Combine(StateDirectory, "unassigned");
        public static string LogsArchiveDirectory => Path.Combine(LogsDirectory, "archive");
        public static string ValidationHistoryDirectory => Path.Combine(ValidationDirectory, "history");

        public static string PackagedConfigDirectory => Path.Combine(_modDirectory, "Config");
        public static string LegacyRulesDirectory => Path.Combine(PackagedConfigDirectory, "rules");
        public static string LegacyStateDirectory => Path.Combine(PackagedConfigDirectory, "state");
        public static string LegacyLogsDirectory => Path.Combine(_modDirectory, "Logs");

        public static string MigrationReportFile => Path.Combine(MigrationDirectory, "legacy-migration-v1.md");
        public static string MigrationDryRunFile => Path.Combine(MigrationDirectory, "v1", "dry-run.json");
        public static string MigrationResultFile => Path.Combine(MigrationDirectory, "v1", "report.json");
        public static string MigrationCompletedFile => Path.Combine(MigrationDirectory, "v1", "completed.json");
        public static string MigrationApprovalFile => Path.Combine(MigrationDirectory, "v1", "approved.json");
        private static string MigrationV2Directory => MigrationV2DirectoryOverride
            ?? Path.Combine(MigrationDirectory, "v2");
        public static string MigrationV2ReportFile => Path.Combine(MigrationV2Directory, "legacy-migration-v2.md");
        public static string MigrationV2DryRunFile => Path.Combine(MigrationV2Directory, "dry-run.json");
        public static string MigrationV2ResultFile => Path.Combine(MigrationV2Directory, "report.json");
        public static string MigrationV2CompletedFile => Path.Combine(MigrationV2Directory, "completed.json");
        public static string MigrationV2ApprovalFile => Path.Combine(MigrationV2Directory, "approved.json");

        public static string AutogetRulesFile => Path.Combine(RulesDirectory, "autoget.json");
        public static string DisassembleRulesFile => Path.Combine(RulesDirectory, "disassemble.json");
        public static string SellRulesFile => Path.Combine(RulesDirectory, "sell.json");
        public static string BuyRulesFile => Path.Combine(RulesDirectory, "buy.json");
        public static string UnloadRulesFile => Path.Combine(RulesDirectory, "unload.json");
        public static string ChargeRulesFile => Path.Combine(RulesDirectory, "charge.json");
        public static string LiquidRulesFile => LiquidRulesFileOverride
            ?? Path.Combine(RulesDirectory, "liquids.json");
        public static string AutomationSettingsFile => Path.Combine(StateDirectory, "automation_settings.json");
        public static string ProfileFile => Path.Combine(StateDirectory, "profile.json");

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
            Directory.CreateDirectory(RuntimeDirectory);
            Directory.CreateDirectory(RulesDirectory);
            Directory.CreateDirectory(StateDirectory);
            Directory.CreateDirectory(LogsDirectory);
            Directory.CreateDirectory(BackupsDirectory);
            Directory.CreateDirectory(MigrationDirectory);
            Directory.CreateDirectory(ValidationDirectory);
            Directory.CreateDirectory(LastKnownGoodDirectory);
            Directory.CreateDirectory(LegacyBackupDirectory);
            Directory.CreateDirectory(UnassignedStateDirectory);
            Directory.CreateDirectory(LogsArchiveDirectory);
            Directory.CreateDirectory(ValidationHistoryDirectory);
        }

        public static string GetLastKnownGoodFile(string activePath)
        {
            if (!string.IsNullOrEmpty(LastKnownGoodOverride))
            {
                return LastKnownGoodOverride;
            }

            string fullRoot = Path.GetFullPath(RuntimeDirectory).TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(activePath ?? string.Empty);
            string relative = fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
                ? fullPath.Substring(fullRoot.Length)
                : Path.GetFileName(fullPath);
            return Path.Combine(LastKnownGoodDirectory, relative + ".lkg");
        }
    }

    internal static class AutopilotLog
    {
        public static readonly List<string> Warnings = new List<string>();

        public static void Warn(string message)
        {
            Warnings.Add(message ?? string.Empty);
        }

        public static void Reset()
        {
            Warnings.Clear();
        }
    }
}
