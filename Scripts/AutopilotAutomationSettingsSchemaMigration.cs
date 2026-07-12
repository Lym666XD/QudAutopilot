using System;
using System.IO;

namespace QudAutopilot
{
    /// <summary>
    /// The settings schema upgrade owns only the exact pre-upgrade backup.
    /// The caller performs the pure v1/v2 -> v3 model conversion and commits it
    /// through the normal validated atomic writer with source-SHA protection.
    /// Historical prepared/complete reports remain untouched and are no longer
    /// correctness gates.
    /// </summary>
    internal static class AutopilotAutomationSettingsSchemaMigration
    {
        public static void PrepareV3Upgrade(AutopilotConfigSnapshot snapshot, int sourceVersion)
        {
            if (snapshot == null
                || string.IsNullOrEmpty(snapshot.Path)
                || string.IsNullOrEmpty(snapshot.Sha256)
                || (sourceVersion != 1 && sourceVersion != 2))
            {
                throw new InvalidDataException(
                    "Cannot upgrade automation settings to v3 without an immutable v1/v2 source snapshot.");
            }

            AutopilotPaths.EnsureDirectories();
            string currentSha = AutopilotConfigRepository.ComputeFileSha256(snapshot.Path);
            if (!currentSha.Equals(snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(
                    "Automation settings changed before the exact pre-v3 backup could be created.");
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
                throw new IOException(
                    "Automation settings pre-v3 backup hash mismatch: " + backup);
            }

            // Recheck after backup creation. SaveLocked performs the same source-SHA
            // comparison immediately before the validated atomic primary write.
            currentSha = AutopilotConfigRepository.ComputeFileSha256(snapshot.Path);
            if (!currentSha.Equals(snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(
                    "Automation settings changed while the exact pre-v3 backup was being created.");
            }
        }
    }
}
