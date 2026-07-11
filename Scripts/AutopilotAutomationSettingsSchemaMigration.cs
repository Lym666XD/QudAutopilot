using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal static class AutopilotAutomationSettingsSchemaMigration
    {
        private const string MigrationId = "automation-settings-schema-v2";
        private const string MigrationV3Id = "automation-settings-schema-v3";

        public static void PrepareV3Upgrade(AutopilotConfigSnapshot snapshot, int sourceVersion)
        {
            if (snapshot == null
                || string.IsNullOrEmpty(snapshot.Path)
                || string.IsNullOrEmpty(snapshot.Sha256)
                || (sourceVersion != 1 && sourceVersion != 2))
            {
                throw new InvalidDataException("Cannot upgrade automation settings to v3 without an immutable v1/v2 source snapshot.");
            }

            AutopilotPaths.EnsureDirectories();
            string currentSha = AutopilotConfigRepository.ComputeFileSha256(snapshot.Path);
            if (!currentSha.Equals(snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Automation settings changed before the v3 backup could be created.");
            }

            string backup = Path.Combine(
                AutopilotPaths.AutomationSettingsV3BackupDirectory,
                "v" + sourceVersion + "-" + snapshot.Sha256 + ".json");
            if (!File.Exists(backup))
            {
                AutopilotConfigRepository.CopyFileVerified(snapshot.Path, backup, false);
            }
            string backupSha = AutopilotConfigRepository.ComputeFileSha256(backup);
            if (!backupSha.Equals(snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Automation settings pre-v3 backup hash mismatch: " + backup);
            }

            WriteV3Report(new JObject
            {
                ["version"] = 1,
                ["migration"] = MigrationV3Id,
                ["status"] = "prepared",
                ["preparedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["sourceVersion"] = sourceVersion,
                ["sourcePath"] = snapshot.Path,
                ["sourceSha256"] = snapshot.Sha256,
                ["sourceLength"] = snapshot.Length,
                ["exactSourceBackup"] = backup
            });
        }

        public static void CompleteV3Upgrade(AutopilotConfigSnapshot source, int sourceVersion, string targetSha256)
        {
            if (source == null
                || (sourceVersion != 1 && sourceVersion != 2)
                || string.IsNullOrEmpty(targetSha256))
            {
                throw new InvalidDataException("Cannot complete automation settings v3 migration without source and target hashes.");
            }

            JObject report = ReadV3Report() ?? new JObject();
            report["version"] = 1;
            report["migration"] = MigrationV3Id;
            report["status"] = "complete";
            report["completedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            report["sourceVersion"] = sourceVersion;
            report["sourcePath"] = source.Path;
            report["sourceSha256"] = source.Sha256;
            report["targetVersion"] = 3;
            report["targetSha256"] = targetSha256;
            WriteV3Report(report);
        }

        public static void FinalizePreparedV3Upgrade(AutopilotConfigSnapshot currentV3)
        {
            JObject report = ReadV3Report();
            if (report == null
                || !string.Equals(report.Value<string>("migration"), MigrationV3Id, StringComparison.Ordinal)
                || !string.Equals(report.Value<string>("status"), "prepared", StringComparison.Ordinal)
                || currentV3 == null)
            {
                return;
            }

            string sourceSha = report.Value<string>("sourceSha256");
            string backup = report.Value<string>("exactSourceBackup");
            if (string.IsNullOrEmpty(sourceSha)
                || string.IsNullOrEmpty(backup)
                || !File.Exists(backup)
                || !AutopilotConfigRepository.ComputeFileSha256(backup)
                    .Equals(sourceSha, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Prepared automation settings v3 migration is missing its exact source backup.");
            }

            report["status"] = "complete-recovered-after-interruption";
            report["completedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            report["targetVersion"] = 3;
            report["targetSha256"] = currentV3.Sha256;
            WriteV3Report(report);
        }

        public static void PrepareV1Upgrade(AutopilotConfigSnapshot snapshot)
        {
            if (snapshot == null
                || string.IsNullOrEmpty(snapshot.Path)
                || string.IsNullOrEmpty(snapshot.Sha256))
            {
                throw new InvalidDataException("Cannot upgrade automation settings without an immutable source snapshot.");
            }

            AutopilotPaths.EnsureDirectories();
            string currentSha = AutopilotConfigRepository.ComputeFileSha256(snapshot.Path);
            if (!currentSha.Equals(snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Automation settings changed before the v2 backup could be created.");
            }

            string backup = Path.Combine(
                AutopilotPaths.AutomationSettingsSchemaBackupDirectory,
                snapshot.Sha256 + ".json");
            if (!File.Exists(backup))
            {
                AutopilotConfigRepository.CopyFileVerified(snapshot.Path, backup, false);
            }
            string backupSha = AutopilotConfigRepository.ComputeFileSha256(backup);
            if (!backupSha.Equals(snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Automation settings v1 backup hash mismatch: " + backup);
            }

            WriteReport(new JObject
            {
                ["version"] = 1,
                ["migration"] = MigrationId,
                ["status"] = "prepared",
                ["preparedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["sourcePath"] = snapshot.Path,
                ["sourceSha256"] = snapshot.Sha256,
                ["sourceLength"] = snapshot.Length,
                ["exactV1Backup"] = backup
            });
        }

        public static void CompleteV1Upgrade(AutopilotConfigSnapshot source, string targetSha256)
        {
            if (source == null || string.IsNullOrEmpty(targetSha256))
            {
                throw new InvalidDataException("Cannot complete automation settings migration without source and target hashes.");
            }
            JObject report = ReadReport() ?? new JObject();
            report["version"] = 1;
            report["migration"] = MigrationId;
            report["status"] = "complete";
            report["completedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            report["sourcePath"] = source.Path;
            report["sourceSha256"] = source.Sha256;
            report["targetSha256"] = targetSha256;
            WriteReport(report);
        }

        public static void FinalizePreparedUpgrade(AutopilotConfigSnapshot currentV2)
        {
            JObject report = ReadReport();
            if (report == null
                || !string.Equals(report.Value<string>("migration"), MigrationId, StringComparison.Ordinal)
                || !string.Equals(report.Value<string>("status"), "prepared", StringComparison.Ordinal)
                || currentV2 == null)
            {
                return;
            }

            string sourceSha = report.Value<string>("sourceSha256");
            string backup = report.Value<string>("exactV1Backup");
            if (string.IsNullOrEmpty(sourceSha)
                || string.IsNullOrEmpty(backup)
                || !File.Exists(backup)
                || !AutopilotConfigRepository.ComputeFileSha256(backup)
                    .Equals(sourceSha, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Prepared automation settings migration is missing its exact v1 backup.");
            }

            report["status"] = "complete-recovered-after-interruption";
            report["completedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            report["targetSha256"] = currentV2.Sha256;
            WriteReport(report);
        }

        private static JObject ReadReport()
        {
            try
            {
                if (!File.Exists(AutopilotPaths.AutomationSettingsSchemaMigrationFile))
                {
                    return null;
                }
                return JObject.Parse(File.ReadAllText(AutopilotPaths.AutomationSettingsSchemaMigrationFile));
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("Invalid automation settings migration report.", exception);
            }
        }

        private static JObject ReadV3Report()
        {
            try
            {
                if (!File.Exists(AutopilotPaths.AutomationSettingsV3MigrationFile))
                {
                    return null;
                }
                return JObject.Parse(File.ReadAllText(AutopilotPaths.AutomationSettingsV3MigrationFile));
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("Invalid automation settings v3 migration report.", exception);
            }
        }

        private static void WriteReport(JObject report)
        {
            AutopilotConfigRepository.WriteAllTextAtomic(
                AutopilotPaths.AutomationSettingsSchemaMigrationFile,
                report.ToString(Formatting.Indented) + Environment.NewLine,
                true);
        }

        private static void WriteV3Report(JObject report)
        {
            AutopilotConfigRepository.WriteAllTextAtomic(
                AutopilotPaths.AutomationSettingsV3MigrationFile,
                report.ToString(Formatting.Indented) + Environment.NewLine,
                true);
        }
    }
}
