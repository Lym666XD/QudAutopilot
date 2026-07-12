using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal static class Program
    {
        private const int ExpectedAssertions = 50;
        private static int _passed;
        private static string _repositoryRoot;
        private static string _testRoot;

        private static int Main(string[] args)
        {
            try
            {
                _repositoryRoot = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());
                string packagedConfig = Path.Combine(_repositoryRoot, "Config");
                Require(Directory.Exists(packagedConfig), "Repository Config directory is unavailable: " + packagedConfig);

                _testRoot = Path.Combine(Path.GetTempPath(), "qud-autopilot-4b0-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_testRoot);
                try
                {
                    TestFreshInstallAndPublishedFingerprints();
                    TestDamagedCompletionMarker();
                    TestExistingLocalTargetIsPreserved();
                    TestModifiedLegacyRequiresExactApproval();
                    TestMalformedLegacyFailsClosed();
                    TestCompletionMarkerFastPath();
                    TestPrimaryCommitSurvivesLastKnownGoodFailure();
                }
                finally
                {
                    TryDeleteTree(_testRoot);
                }

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, but executed " + _passed + ".");
                Console.WriteLine("Batch 4B-0 harness: " + _passed + "/" + ExpectedAssertions + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 4B-0 harness failed after " + _passed + " passed assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestFreshInstallAndPublishedFingerprints()
        {
            Scenario scenario = CreateScenario("fresh-install");
            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();

            Check(result.Completed && result.CanInitializeDefaults, "fresh install completes and enables defaults");
            Check(result.AwaitingConfirmation == 0 && result.Failed == 0 && !result.Conflict,
                "fresh install has no approval, failure, or conflict");
            Check(File.Exists(AutopilotPaths.MigrationV2CompletedFile), "fresh install writes diagnostic v2 completion marker");
            Check(AutopilotConfigMigration.CanInitializeDefault(AutopilotPaths.LiquidRulesFile),
                "fresh install allows the liquid default independently");

            JObject dryRun = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationV2DryRunFile));
            string[] names = { "buy", "unload", "charge", "liquids" };
            for (int i = 0; i < names.Length; i++)
            {
                JObject item = FindReportItem(dryRun, names[i]);
                Check(item.Value<string>("classification") == "known-packaged-template",
                    names[i] + " published fingerprint matches the packaged asset");
                Check(item.Value<bool?>("requiresApproval") != true,
                    names[i] + " packaged asset does not require approval");
            }
            Check(PackagedItemRuleTemplatesAreOptIn(),
                "published item action templates contain no enabled personal rules");

            string source = Path.Combine(scenario.ModDirectory, "Config", "rules", "liquids.json");
            string backup = FindReportItem(dryRun, "liquids").Value<string>("backup");
            Check(File.Exists(backup), "fresh install preserves exact liquids source backup");
            Check(
                AutopilotConfigRepository.ComputeFileSha256(source)
                    == AutopilotConfigRepository.ComputeFileSha256(backup),
                "fresh install liquids backup hash is exact");
        }

        private static void TestDamagedCompletionMarker()
        {
            KeyValuePair<string, string>[] invalidMarkers =
            {
                new KeyValuePair<string, string>("malformed", "{"),
                new KeyValuePair<string, string>(
                    "wrong-version",
                    "{\"version\":999,\"migration\":\"wrong\"}\n"),
                new KeyValuePair<string, string>(
                    "explicitly-unverified",
                    "{\"version\":1,\"migration\":\"legacy-import-v1\",\"verified\":false}\n")
            };

            for (int i = 0; i < invalidMarkers.Length; i++)
            {
                CreateScenario("damaged-marker-" + invalidMarkers[i].Key);
                Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.MigrationCompletedFile));
                File.WriteAllText(AutopilotPaths.MigrationCompletedFile, invalidMarkers[i].Value);
                string oldMarkerHash = AutopilotConfigRepository.ComputeFileSha256(
                    AutopilotPaths.MigrationCompletedFile);

                AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
                Check(result.Completed && result.CanInitializeDefaults,
                    invalidMarkers[i].Key + " old marker does not gate the per-file migration");
                JObject completed = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationV2CompletedFile));
                Check(completed.Value<int>("version") == 1
                    && completed.Value<string>("migration") == "legacy-import-v2"
                    && oldMarkerHash == AutopilotConfigRepository.ComputeFileSha256(
                        AutopilotPaths.MigrationCompletedFile),
                    invalidMarkers[i].Key + " v1 evidence is unchanged while v2 records current status");
            }
        }

        private static void TestExistingLocalTargetIsPreserved()
        {
            CreateScenario("existing-local");
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.LiquidRulesFile));
            string original = "\n" + File.ReadAllText(AutopilotPaths.LegacyLiquidRulesFile);
            File.WriteAllText(AutopilotPaths.LiquidRulesFile, original);
            string beforeHash = AutopilotConfigRepository.ComputeFileSha256(AutopilotPaths.LiquidRulesFile);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.Completed && result.CanInitializeDefaults,
                "valid existing Local target does not block a packaged-template fresh install");
            Check(beforeHash == AutopilotConfigRepository.ComputeFileSha256(AutopilotPaths.LiquidRulesFile),
                "valid existing Local target bytes are preserved");
        }

        private static void TestModifiedLegacyRequiresExactApproval()
        {
            CreateScenario("modified-legacy");
            JObject modified = JObject.Parse(File.ReadAllText(AutopilotPaths.LegacyLiquidRulesFile));
            ((JObject)modified["reserveDrams"])["water"] = 32;
            File.WriteAllText(
                AutopilotPaths.LegacyLiquidRulesFile,
                modified.ToString(Formatting.Indented) + Environment.NewLine);
            string modifiedHash = AutopilotConfigRepository.ComputeFileSha256(AutopilotPaths.LegacyLiquidRulesFile);

            AutopilotConfigMigrationResult pending = AutopilotConfigMigration.RunStartupMigration();
            Check(!pending.Completed && pending.CanInitializeDefaults && pending.AwaitingConfirmation == 1
                && !pending.CanInitializeDefault(AutopilotPaths.LiquidRulesFile),
                "modified legacy liquids withholds only its own default pending exact-hash approval");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "modified legacy liquids is not activated before approval");
            JObject dryRun = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationV2DryRunFile));
            string backup = FindReportItem(dryRun, "liquids").Value<string>("backup");
            Check(File.Exists(backup)
                && AutopilotConfigRepository.ComputeFileSha256(backup) == modifiedHash,
                "modified legacy liquids is backed up byte-for-byte before approval");
            Check(!string.IsNullOrEmpty(pending.PendingApprovalFingerprint),
                "modified legacy report exposes a non-empty approval fingerprint");

            ((JObject)modified["reserveDrams"])["water"] = 31;
            File.WriteAllText(
                AutopilotPaths.LegacyLiquidRulesFile,
                modified.ToString(Formatting.Indented) + Environment.NewLine);
            AutopilotConfigMigrationResult changed = AutopilotConfigMigration.ApprovePendingMigration(
                pending.PendingApprovalFingerprint);
            Check(changed.ApprovalSnapshotChanged && !changed.Completed
                && string.IsNullOrEmpty(changed.PendingApprovalFingerprint),
                "approval rejects a changed source until its new exact backup and review are generated");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "stale approval fingerprint never writes the changed source");
            AutopilotConfigMigrationResult refreshed = AutopilotConfigMigration.RunStartupMigration();
            Check(refreshed.ApprovalReviewReady
                && !string.IsNullOrEmpty(refreshed.PendingApprovalFingerprint)
                && refreshed.PendingApprovalFingerprint != pending.PendingApprovalFingerprint,
                "changed source produces a new backed-up, persisted approval fingerprint on refresh");

            AutopilotConfigMigrationResult approved = AutopilotConfigMigration.ApprovePendingMigration(
                refreshed.PendingApprovalFingerprint);
            Check(approved.Completed && approved.CanInitializeDefaults && approved.Failed == 0,
                "exact pending fingerprint approval completes migration");
            Check(File.Exists(AutopilotPaths.LiquidRulesFile),
                "approved modified legacy liquids is migrated to Local");
            JObject active = JObject.Parse(File.ReadAllText(AutopilotPaths.LiquidRulesFile));
            Check(active.SelectToken("reserveDrams.water").Value<int>() == 31,
                "approved modified legacy liquid setting is preserved");
        }

        private static void TestMalformedLegacyFailsClosed()
        {
            CreateScenario("malformed-legacy");
            File.WriteAllText(AutopilotPaths.LegacyLiquidRulesFile, "{\"version\":1");
            string sourceHash = AutopilotConfigRepository.ComputeFileSha256(AutopilotPaths.LegacyLiquidRulesFile);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(!result.Completed && result.CanInitializeDefaults && result.Failed > 0
                && !result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile),
                "malformed legacy source withholds only the corresponding default");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "malformed legacy source never becomes active");
            string backupRoot = AutopilotPaths.LegacyBackupV2Directory;
            string matchingBackup = Directory.GetFiles(backupRoot, "liquids.json", SearchOption.AllDirectories)
                .FirstOrDefault(path => AutopilotConfigRepository.ComputeFileSha256(path) == sourceHash);
            Check(!string.IsNullOrEmpty(matchingBackup),
                "malformed legacy source still receives an exact backup");
        }

        private static void TestCompletionMarkerFastPath()
        {
            CreateScenario("completion-fast-path");
            AutopilotConfigMigrationResult first = AutopilotConfigMigration.RunStartupMigration();
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.MigrationCompletedFile));
            File.WriteAllText(AutopilotPaths.MigrationCompletedFile, "{\"historical\":true}\n");
            string markerHash = AutopilotConfigRepository.ComputeFileSha256(AutopilotPaths.MigrationCompletedFile);
            AutopilotConfigMigrationResult second = AutopilotConfigMigration.RunStartupMigration();

            Check(first.Completed && second.Completed && second.CanInitializeDefaults,
                "second startup remains idempotent without treating a marker as a gate");
            Check(second.Inspected > 0,
                "diagnostic completion marker never bypasses per-file source/target inspection");
            Check(markerHash == AutopilotConfigRepository.ComputeFileSha256(AutopilotPaths.MigrationCompletedFile),
                "historical v1 completion evidence is not rewritten");
        }

        private static void TestPrimaryCommitSurvivesLastKnownGoodFailure()
        {
            string root = Path.Combine(_testRoot, "repository-write");
            Directory.CreateDirectory(root);
            AutopilotPaths.Configure(Path.Combine(root, "mod"), Path.Combine(root, "local"));
            AutopilotPaths.EnsureDirectories();
            AutopilotLog.Reset();

            string blocker = Path.Combine(root, "lkg-parent-is-a-file");
            File.WriteAllText(blocker, "block");
            AutopilotPaths.LastKnownGoodOverride = Path.Combine(blocker, "state.json.lkg");
            string primary = Path.Combine(AutopilotPaths.StateDirectory, "state.json");
            string emptyState = "{\"version\":1,\"records\":[]}";
            bool written;
            string error;
            bool success = AutopilotConfigRepository.TryWriteValidatedJson(
                primary,
                emptyState,
                AutopilotConfigKind.State,
                true,
                out written,
                out error);

            Check(success && written && error == null,
                "LKG failure does not turn a committed primary write into failure");
            Check(File.Exists(primary), "primary file remains committed after LKG failure");
            Check(AutopilotLog.Warnings.Count == 1
                && AutopilotLog.Warnings[0].Contains("last-known-good"),
                "LKG failure emits one explicit best-effort warning");

            AutopilotPaths.LastKnownGoodOverride = null;
            AutopilotConfigSnapshot snapshot;
            AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                primary,
                AutopilotConfigKind.State,
                out snapshot,
                out error);
            Check(status == AutopilotConfigReadStatus.Valid && snapshot != null,
                "committed primary remains readable after LKG failure");
            string lkg = AutopilotPaths.GetLastKnownGoodFile(primary);
            Check(File.Exists(lkg), "later validated read refreshes the missing LKG best-effort snapshot");

            string populatedState = "{\"version\":1,\"records\":[{\"id\":\"kept\"}]}";
            success = AutopilotConfigRepository.TryWriteValidatedJson(
                primary,
                populatedState,
                AutopilotConfigKind.State,
                true,
                out written,
                out error);
            Check(success && written, "normal primary and LKG replacement succeeds");
            Check(File.Exists(primary + ".bak"), "primary replacement retains one backup");
            Check(AutopilotConfigRepository.ComputeFileSha256(primary)
                == AutopilotConfigRepository.ComputeFileSha256(lkg),
                "successful primary and LKG contain the same normalized bytes");

            string beforeNoOverwrite = AutopilotConfigRepository.ComputeFileSha256(primary);
            success = AutopilotConfigRepository.TryWriteValidatedJson(
                primary,
                emptyState,
                AutopilotConfigKind.State,
                false,
                out written,
                out error);
            Check(success && !written
                && beforeNoOverwrite == AutopilotConfigRepository.ComputeFileSha256(primary),
                "overwrite=false accepts a valid existing primary without changing it");

            string invalidParent = Path.Combine(root, "primary-parent-is-a-file");
            File.WriteAllText(invalidParent, "block");
            string impossiblePrimary = Path.Combine(invalidParent, "state.json");
            success = AutopilotConfigRepository.TryWriteValidatedJson(
                impossiblePrimary,
                emptyState,
                AutopilotConfigKind.State,
                true,
                out written,
                out error);
            Check(!success && !written && error != null
                && error.StartsWith("Primary atomic write failed", StringComparison.Ordinal),
                "primary write failure remains false/false and is labeled precisely");

            success = AutopilotConfigRepository.TryWriteValidatedJson(
                Path.Combine(root, "invalid.json"),
                "{",
                AutopilotConfigKind.State,
                true,
                out written,
                out error);
            Check(!success && !written && !File.Exists(Path.Combine(root, "invalid.json")),
                "invalid JSON is rejected before primary or LKG mutation");
        }

        private static Scenario CreateScenario(string name)
        {
            string root = Path.Combine(_testRoot, name);
            string mod = Path.Combine(root, "mod");
            string local = Path.Combine(root, "local");
            CopyTree(Path.Combine(_repositoryRoot, "Config"), Path.Combine(mod, "Config"));
            AutopilotPaths.Configure(mod, local);
            AutopilotLog.Reset();
            return new Scenario(mod, local);
        }

        private static JObject FindReportItem(JObject report, string name)
        {
            JArray files = report["files"] as JArray;
            Require(files != null, "Migration report has no files array.");
            JObject item = files.OfType<JObject>()
                .FirstOrDefault(candidate => candidate.Value<string>("name") == name);
            Require(item != null, "Migration report has no candidate named " + name + ".");
            return item;
        }

        private static bool PackagedItemRuleTemplatesAreOptIn()
        {
            string rulesDirectory = Path.Combine(_repositoryRoot, "Config", "rules");
            string[] names = { "autoget", "disassemble", "sell", "buy", "unload", "charge" };
            for (int i = 0; i < names.Length; i++)
            {
                JObject root = JObject.Parse(File.ReadAllText(Path.Combine(rulesDirectory, names[i] + ".json")));
                JArray[] arrays = { root["rules"] as JArray, root["deny"] as JArray };
                for (int arrayIndex = 0; arrayIndex < arrays.Length; arrayIndex++)
                {
                    if (arrays[arrayIndex] == null)
                    {
                        continue;
                    }
                    foreach (JObject rule in arrays[arrayIndex].OfType<JObject>())
                    {
                        if (rule.Value<bool?>("enabled") != false)
                        {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        private static void CopyTree(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
            }
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, true);
            }
        }

        private static void TryDeleteTree(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }

        private static void Check(bool condition, string description)
        {
            Require(condition, description);
            _passed++;
        }

        private static void Require(bool condition, string description)
        {
            if (!condition)
            {
                throw new InvalidOperationException(description);
            }
        }

        private sealed class Scenario
        {
            public readonly string ModDirectory;
            public readonly string RuntimeDirectory;

            public Scenario(string modDirectory, string runtimeDirectory)
            {
                ModDirectory = modDirectory;
                RuntimeDirectory = runtimeDirectory;
            }
        }
    }
}
