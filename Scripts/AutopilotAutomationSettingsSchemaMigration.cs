using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal static class AutopilotAutomationSettingsSchemaMigration
    {
        private const string MigrationId = "automation-settings-schema-v2";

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

        private static void WriteReport(JObject report)
        {
            AutopilotConfigRepository.WriteAllTextAtomic(
                AutopilotPaths.AutomationSettingsSchemaMigrationFile,
                report.ToString(Formatting.Indented) + Environment.NewLine,
                true);
        }
    }
}
