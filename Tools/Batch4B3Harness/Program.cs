using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal static class Program
    {
        private const int ExpectedAssertions = 72;
        private static int _passed;
        private static string _repositoryRoot;
        private static string _testRoot;

        private static int Main(string[] args)
        {
            try
            {
                _repositoryRoot = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());
                _testRoot = Path.Combine(Path.GetTempPath(), "qud-autopilot-4b3-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_testRoot);
                try
                {
                    TestApprovedAndPendingFilesAreIndependent();
                    TestValidLocalTargetAlwaysWins();
                    TestInvalidLocalWithholdsOnlyItself();
                    TestModifiedLegacyWithInvalidLocalIsConflictNotApproval();
                    TestAuthoritativePackagedTargetDisappearanceIsWithheld();
                    TestCandidateBackupFailureIsLocal();
                    TestCandidateTargetWriteFailureIsLocal();
                    TestDiagnosticWriteFailureDoesNotGate();
                    TestApprovalOnlyCoversVerifiedReviewSet();
                    TestPendingApprovalRequiresPersistedReview();
                    TestOldEvidenceIsReadOnlyAndMarkerIsDiagnostic();
                    TestMarkerlessRerunIsIdempotent();
                    TestSettingsBackupIsExactAndReportFree();
                    TestSourceShapeContracts();
                }
                finally
                {
                    TryDeleteTree(_testRoot);
                }

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, but executed " + _passed + ".");
                Console.WriteLine("Batch 4B-3 harness: " + _passed + "/" + ExpectedAssertions
                    + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 4B-3 harness failed after " + _passed + " passed assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestApprovedAndPendingFilesAreIndependent()
        {
            CreateScenario("approved-and-pending");
            ModifyLiquidReserve(31);
            EnableFirstRule(AutopilotPaths.LegacyBuyRulesFile);
            string liquidHash = AutopilotConfigRepository.ComputeFileSha256(
                AutopilotPaths.LegacyLiquidRulesFile);
            WriteApproval(liquidHash);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.CanInitializeDefaults && !result.Completed,
                "partial migration still enters the per-file default loop");
            Check(result.AwaitingConfirmation == 1,
                "only the unapproved modified buy file remains pending");
            Check(File.Exists(AutopilotPaths.LiquidRulesFile),
                "approved liquid source migrates despite another pending file");
            Check(!File.Exists(AutopilotPaths.BuyRulesFile),
                "unapproved buy source does not become active");
            Check(result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && !result.CanInitializeDefault(AutopilotPaths.BuyRulesFile)
                && result.CanInitializeDefault(AutopilotPaths.AutogetRulesFile),
                "readiness is independent for approved, pending, and unrelated targets");
            Check(JObject.Parse(File.ReadAllText(AutopilotPaths.LiquidRulesFile))
                    .SelectToken("reserveDrams.water").Value<int>() == 31,
                "approved transformed content preserves the user value");
        }

        private static void TestValidLocalTargetAlwaysWins()
        {
            CreateScenario("valid-local-wins");
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.LiquidRulesFile));
            string local = File.ReadAllText(AutopilotPaths.LegacyLiquidRulesFile)
                .Replace("\"water\": 16", "\"water\": 23");
            File.WriteAllText(AutopilotPaths.LiquidRulesFile, local);
            string localHash = Hash(AutopilotPaths.LiquidRulesFile);
            File.WriteAllText(AutopilotPaths.LegacyLiquidRulesFile, "{\"version\":1");
            string legacyHash = Hash(AutopilotPaths.LegacyLiquidRulesFile);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile),
                "strictly valid Local target stays available despite malformed legacy bytes");
            Check(Hash(AutopilotPaths.LiquidRulesFile) == localHash,
                "valid Local target bytes are never normalized or overwritten by legacy import");
            Check(FindBackupByHash(legacyHash) != null,
                "malformed legacy bytes still receive an exact v2 backup");
            JObject item = FindReportItem("liquids");
            Check(item.Value<bool>("targetAuthoritative")
                && item.Value<bool>("targetValid")
                && !item.Value<bool>("requiresApproval"),
                "report identifies valid Local as authoritative without legacy approval");
            Check(result.DefaultsWithheld == 0,
                "malformed legacy does not withhold an already valid Local module");
        }

        private static void TestInvalidLocalWithholdsOnlyItself()
        {
            CreateScenario("invalid-local");
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.LiquidRulesFile));
            File.WriteAllText(AutopilotPaths.LiquidRulesFile, "{invalid-local");
            string before = Hash(AutopilotPaths.LiquidRulesFile);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.Conflict && result.DefaultsWithheld == 1,
                "invalid Local creates one per-target conflict");
            Check(!result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && result.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "invalid Local withholds only its own default");
            Check(Hash(AutopilotPaths.LiquidRulesFile) == before,
                "invalid Local bytes are preserved exactly");
            Check(!File.Exists(AutopilotPaths.BuyRulesFile),
                "migration itself does not eagerly create unrelated defaults");
        }

        private static void TestModifiedLegacyWithInvalidLocalIsConflictNotApproval()
        {
            CreateScenario("modified-with-invalid-local");
            ModifyLiquidReserve(21);
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.LiquidRulesFile));
            File.WriteAllText(AutopilotPaths.LiquidRulesFile, "{invalid-local");
            string localHash = Hash(AutopilotPaths.LiquidRulesFile);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.Conflict && result.AwaitingConfirmation == 0,
                "an invalid existing Local target takes precedence over ambiguous-source approval");
            Check(!result.ApprovalReviewReady
                && string.IsNullOrEmpty(result.PendingApprovalFingerprint),
                "a target conflict never exposes an empty or misleading approval review");
            Check(!result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && result.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "the combined conflict still withholds only its own target");
            Check(Hash(AutopilotPaths.LiquidRulesFile) == localHash,
                "the invalid Local bytes remain unchanged when the legacy source is ambiguous");
        }

        private static void TestAuthoritativePackagedTargetDisappearanceIsWithheld()
        {
            CreateScenario("authoritative-target-disappears");
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.LiquidRulesFile));
            File.Copy(
                AutopilotPaths.LegacyLiquidRulesFile,
                AutopilotPaths.LiquidRulesFile,
                true);

            Type migration = typeof(AutopilotConfigMigration);
            object candidates = migration.GetMethod(
                    "BuildCandidates",
                    BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, null);
            migration.GetMethod(
                    "Analyze",
                    BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new[] { candidates });
            File.Delete(AutopilotPaths.LiquidRulesFile);
            AutopilotConfigMigrationResult result = (AutopilotConfigMigrationResult)migration.GetMethod(
                    "Apply",
                    BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new[] { candidates });

            Check(result.Failed > 0 && result.DefaultsWithheld == 1,
                "a packaged Local target lost after analysis is force-withheld");
            Check(!result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && result.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "authoritative-target drift cannot block unrelated defaults");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "Apply never recreates or replaces the disappeared authoritative target");
            Check(FindBackupByHash(Hash(AutopilotPaths.LegacyLiquidRulesFile)) != null,
                "legacy bytes are still captured exactly before authoritative-target drift is reported");
        }

        private static void TestCandidateBackupFailureIsLocal()
        {
            CreateScenario("one-backup-failure");
            ModifyLiquidReserve(29);
            string sourceHash = Hash(AutopilotPaths.LegacyLiquidRulesFile);
            WriteApproval(sourceHash);
            string blockedBackup = Path.Combine(
                AutopilotPaths.LegacyBackupV2Directory,
                "by-sha256",
                sourceHash,
                "Config",
                "rules",
                "liquids.json");
            Directory.CreateDirectory(blockedBackup);

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.Failed > 0 && !result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile),
                "one approved source with a blocked exact backup withholds only itself");
            Check(result.CanInitializeDefault(AutopilotPaths.BuyRulesFile)
                && result.CanInitializeDefault(AutopilotPaths.AutogetRulesFile),
                "unrelated packaged defaults remain eligible after one backup failure");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "source is never activated without its verified exact backup");
            Check(File.Exists(Path.Combine(AutopilotPaths.LegacyBackupV2Directory, "manifest.json")),
                "best-effort v2 manifest still records the mixed result");
        }

        private static void TestDiagnosticWriteFailureDoesNotGate()
        {
            CreateScenario("diagnostic-failure");
            string blocker = Path.Combine(_testRoot, "diagnostic-failure", "v2-parent-is-file");
            File.WriteAllText(blocker, "block");
            AutopilotPaths.MigrationV2DirectoryOverride = blocker;

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.Completed && result.CanInitializeDefaults,
                "diagnostic write failure does not reverse per-file decisions");
            Check(result.DefaultsWithheld == 0,
                "diagnostic write failure withholds no active default");
            Check(AutopilotLog.Warnings.Any(line => line.Contains("diagnostic")),
                "diagnostic write failure is visible as a warning");
        }

        private static void TestApprovalOnlyCoversVerifiedReviewSet()
        {
            CreateScenario("approval-ready-subset");
            ModifyLiquidReserve(24);
            EnableFirstRule(AutopilotPaths.LegacyBuyRulesFile);
            string liquidHash = Hash(AutopilotPaths.LegacyLiquidRulesFile);
            string buyHash = Hash(AutopilotPaths.LegacyBuyRulesFile);
            string blockedBuyBackup = Path.Combine(
                AutopilotPaths.LegacyBackupV2Directory,
                "by-sha256",
                buyHash,
                "Config",
                "rules",
                "buy.json");
            Directory.CreateDirectory(blockedBuyBackup);

            AutopilotConfigMigrationResult review = AutopilotConfigMigration.RunStartupMigration();
            Check(review.AwaitingConfirmation == 1 && review.Failed > 0,
                "only the ambiguous file with an exact verified backup enters the review set");
            Check(review.ApprovalReviewReady
                && !string.IsNullOrEmpty(review.PendingApprovalFingerprint),
                "the persisted review is ready for the independently backed-up candidate");
            JObject liquid = FindReportItem("liquids");
            JObject buy = FindReportItem("buy");
            Check(liquid.Value<bool>("approvalReady")
                && !buy.Value<bool>("approvalReady")
                && !buy.Value<bool>("backupVerified"),
                "review evidence distinguishes ready and backup-blocked ambiguous files");

            string reviewedFingerprint = review.PendingApprovalFingerprint;
            AutopilotConfigMigrationResult approved = AutopilotConfigMigration.ApprovePendingMigration(
                reviewedFingerprint);
            Check(File.Exists(AutopilotPaths.LiquidRulesFile)
                && !File.Exists(AutopilotPaths.BuyRulesFile)
                && approved.Failed > 0,
                "approval migrates only the reviewed candidate while the blocked candidate stays inactive");
            JObject approval = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationV2ApprovalFile));
            HashSet<string> approvedHashes = new HashSet<string>(
                ((JArray)approval["approvedHashes"]).Select(token => token.ToString()),
                StringComparer.OrdinalIgnoreCase);
            Check(approvedHashes.Contains(liquidHash) && !approvedHashes.Contains(buyHash),
                "the approval file contains only hashes from the verified review set");

            Directory.Delete(blockedBuyBackup);
            AutopilotConfigMigrationResult repaired = AutopilotConfigMigration.RunStartupMigration();
            Check(repaired.AwaitingConfirmation == 1 && repaired.ApprovalReviewReady,
                "a formerly blocked ambiguous file requires a new persisted review after backup repair");
            Check(!File.Exists(AutopilotPaths.BuyRulesFile)
                && !string.Equals(
                    repaired.PendingApprovalFingerprint,
                    reviewedFingerprint,
                    StringComparison.OrdinalIgnoreCase),
                "backup repair never inherits the earlier candidate fingerprint or activates the file");
        }

        private static void TestPendingApprovalRequiresPersistedReview()
        {
            CreateScenario("pending-review-write-failure");
            ModifyLiquidReserve(22);
            string blocker = Path.Combine(
                _testRoot,
                "pending-review-write-failure",
                "v2-parent-is-file");
            File.WriteAllText(blocker, "block");
            AutopilotPaths.MigrationV2DirectoryOverride = blocker;

            AutopilotConfigMigrationResult review = AutopilotConfigMigration.RunStartupMigration();
            Check(review.AwaitingConfirmation == 1 && !review.ApprovalReviewReady,
                "a pending file is not approvable when its JSON/Markdown review cannot be persisted");
            Check(!review.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && review.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "review evidence failure withholds only the pending target");

            AutopilotConfigMigrationResult rejected = AutopilotConfigMigration.ApprovePendingMigration(
                review.PendingApprovalFingerprint);
            Check(rejected.AwaitingConfirmation == 1 && !rejected.ApprovalReviewReady,
                "the approval API independently rejects a missing persisted review");
            Check(!File.Exists(AutopilotPaths.MigrationV2ApprovalFile),
                "no approval state is written without durable review evidence");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "the ambiguous legacy file remains inactive after rejected approval");
        }

        private static void TestCandidateTargetWriteFailureIsLocal()
        {
            CreateScenario("one-target-failure");
            ModifyLiquidReserve(28);
            string sourceHash = Hash(AutopilotPaths.LegacyLiquidRulesFile);
            WriteApproval(sourceHash);
            string blocker = Path.Combine(_testRoot, "one-target-failure", "target-parent-is-file");
            File.WriteAllText(blocker, "block");
            AutopilotPaths.LiquidRulesFileOverride = Path.Combine(blocker, "liquids.json");

            AutopilotConfigMigrationResult result = AutopilotConfigMigration.RunStartupMigration();
            Check(result.Failed > 0 && result.DefaultsWithheld == 1,
                "one target write failure is recorded as one withheld default");
            Check(!result.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && result.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "target write failure does not gate unrelated defaults");
            Check(!File.Exists(AutopilotPaths.LiquidRulesFile),
                "failed primary target is never partially published");
            Check(FindBackupByHash(sourceHash) != null,
                "target write is attempted only after an exact source backup exists");
        }

        private static void TestOldEvidenceIsReadOnlyAndMarkerIsDiagnostic()
        {
            CreateScenario("old-evidence");
            Dictionary<string, string> evidence = new Dictionary<string, string>
            {
                [AutopilotPaths.MigrationDryRunFile] = "old dry run\n",
                [AutopilotPaths.MigrationResultFile] = "old result\n",
                [AutopilotPaths.MigrationCompletedFile] = "old completion\n",
                [AutopilotPaths.MigrationApprovalFile] = "old approval\n",
                [AutopilotPaths.MigrationReportFile] = "old markdown\n",
                [Path.Combine(AutopilotPaths.LegacyBackupDirectory, "manifest.json")] = "old manifest\n",
                [Path.Combine(AutopilotPaths.MigrationDirectory, "legacy-options-v1.json")] = "old options complete\n",
                [Path.Combine(AutopilotPaths.MigrationDirectory, "legacy-options-v1.incomplete.json")] = "old options incomplete\n",
                [Path.Combine(AutopilotPaths.MigrationDirectory, "automation-settings-v2.json")] = "old schema v2 report\n",
                [Path.Combine(AutopilotPaths.MigrationDirectory, "automation-settings-v3.json")] = "old schema v3 report\n",
                [Path.Combine(AutopilotPaths.BackupsDirectory, "automation-settings-schema-v1", "legacy.json")] = "old schema backup\n"
            };
            foreach (KeyValuePair<string, string> pair in evidence)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(pair.Key));
                File.WriteAllText(pair.Key, pair.Value);
            }
            Dictionary<string, string> before = evidence.Keys.ToDictionary(path => path, Hash);

            AutopilotConfigMigrationResult first = AutopilotConfigMigration.RunStartupMigration();
            ModifyLiquidReserve(27);
            AutopilotConfigMigrationResult second = AutopilotConfigMigration.RunStartupMigration();

            Check(first.Completed && !second.Completed && second.AwaitingConfirmation == 1,
                "an existing completion marker never hides a newly changed source");
            Check(before.All(pair => Hash(pair.Key) == pair.Value),
                "all v1 migration and backup evidence remains byte-for-byte unchanged");
            Check(File.Exists(AutopilotPaths.MigrationV2ResultFile)
                && File.Exists(AutopilotPaths.MigrationV2DryRunFile),
                "new per-file evidence is written only in the v2 namespace");
            Check(!second.CanInitializeDefault(AutopilotPaths.LiquidRulesFile)
                && second.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "marker-independent rerun withholds only the changed source target");
        }

        private static void TestSettingsBackupIsExactAndReportFree()
        {
            CreateScenario("settings-backup");
            string active = Path.Combine(AutopilotPaths.StateDirectory, "schema-fixture.json");
            Directory.CreateDirectory(Path.GetDirectoryName(active));
            byte[] bytes = new UTF8Encoding(true).GetPreamble()
                .Concat(Encoding.UTF8.GetBytes("{\r\n  \"Version\": 1\r\n}"))
                .ToArray();
            File.WriteAllBytes(active, bytes);
            string sha = Hash(active);
            AutopilotConfigSnapshot snapshot = new AutopilotConfigSnapshot(
                active,
                Encoding.UTF8.GetString(bytes),
                sha,
                File.GetLastWriteTimeUtc(active),
                bytes.LongLength,
                false);
            string oldReport = Path.Combine(AutopilotPaths.MigrationDirectory, "automation-settings-v3.json");
            Directory.CreateDirectory(Path.GetDirectoryName(oldReport));
            File.WriteAllText(oldReport, "historical report\n");
            string reportHash = Hash(oldReport);

            AutopilotAutomationSettingsSchemaMigration.PrepareV3Upgrade(snapshot, 1);
            string backup = Path.Combine(
                AutopilotPaths.AutomationSettingsV3BackupDirectory,
                "v1-" + sha + ".json");
            Check(File.Exists(backup) && File.ReadAllBytes(backup).SequenceEqual(bytes),
                "settings schema backup preserves BOM, CRLF, and missing final newline exactly");
            Check(Hash(active) == sha,
                "backup preparation never mutates the active settings primary");
            Check(Hash(oldReport) == reportHash,
                "historical schema report is not read, repaired, or rewritten");

            File.WriteAllText(backup, "corrupt backup");
            bool threw = false;
            try
            {
                AutopilotAutomationSettingsSchemaMigration.PrepareV3Upgrade(snapshot, 1);
            }
            catch (IOException)
            {
                threw = true;
            }
            Check(threw && Hash(active) == sha,
                "bad existing content-addressed backup pauses upgrade without changing primary");
        }

        private static void TestMarkerlessRerunIsIdempotent()
        {
            CreateScenario("markerless-rerun");
            ModifyLiquidReserve(26);
            string sourceHash = Hash(AutopilotPaths.LegacyLiquidRulesFile);
            WriteApproval(sourceHash);
            AutopilotConfigMigrationResult first = AutopilotConfigMigration.RunStartupMigration();
            string targetHash = Hash(AutopilotPaths.LiquidRulesFile);
            string backup = FindBackupByHash(sourceHash);
            string backupHash = Hash(backup);
            if (File.Exists(AutopilotPaths.MigrationV2CompletedFile))
            {
                File.Delete(AutopilotPaths.MigrationV2CompletedFile);
            }

            AutopilotConfigMigrationResult second = AutopilotConfigMigration.RunStartupMigration();
            Check(first.Completed && second.Completed && second.AwaitingConfirmation == 0,
                "missing diagnostic marker does not prevent an idempotent rerun");
            Check(Hash(AutopilotPaths.LiquidRulesFile) == targetHash,
                "rerun preserves the already migrated active target bytes");
            Check(Hash(AutopilotPaths.LegacyLiquidRulesFile) == sourceHash
                && Hash(backup) == backupHash,
                "rerun preserves legacy source and exact backup bytes");
            Check(FindReportItem("liquids").Value<bool>("targetAuthoritative"),
                "rerun derives completion from the valid Local target rather than a marker");
            Check(second.CanInitializeDefault(AutopilotPaths.BuyRulesFile),
                "markerless rerun keeps unrelated default eligibility");
        }

        private static void TestSourceShapeContracts()
        {
            string scripts = Path.Combine(_repositoryRoot, "Scripts");
            string migration = File.ReadAllText(Path.Combine(scripts, "AutopilotConfigMigration.cs"));
            string config = File.ReadAllText(Path.Combine(scripts, "AutopilotConfig.cs"));
            string bootstrap = File.ReadAllText(Path.Combine(scripts, "AutopilotBootstrap.cs"));
            string legacyOptions = File.ReadAllText(Path.Combine(scripts, "AutopilotLegacyOptionsMigration.cs"));
            string schema = File.ReadAllText(Path.Combine(scripts, "AutopilotAutomationSettingsSchemaMigration.cs"));
            string settings = File.ReadAllText(Path.Combine(scripts, "AutopilotAutomationSettings.cs"));
            string profile = File.ReadAllText(Path.Combine(scripts, "AutopilotProfile.cs"));
            string editor = File.ReadAllText(Path.Combine(scripts, "AutopilotRuleEditor.cs"));
            string autoget = File.ReadAllText(Path.Combine(scripts, "AutopilotAutoget.cs"));
            string root = File.ReadAllText(Path.Combine(scripts, "QudAutopilot.cs"));

            Check(!migration.Contains("global preflight")
                && !migration.Contains("stopAfterFailure")
                && !migration.Contains("HasValidCompletionMarker"),
                "config migration has no global completion/preflight gate");
            Check(migration.Contains("CanInitializeDefault(string path)")
                && migration.Contains("WithholdCandidateDefault"),
                "config migration exposes explicit per-target default readiness");
            Check(config.Contains("WriteIfAllowed")
                && config.Contains("unrelated defaults continue"),
                "default initialization catches and reports each file independently");
            Check(bootstrap.Contains("EnsureDefaultFiles(false, migration)")
                && bootstrap.Contains("migration-withheld defaults"),
                "bootstrap always enters the per-file default loop");
            Check(!settings.Contains("IsReadyForActiveConfiguration")
                && !profile.Contains("IsReadyForActiveConfiguration")
                && !editor.Contains("IsReadyForActiveConfiguration"),
                "settings, profile, and rule editor no longer depend on a global marker");
            Check(!editor.Contains("EnsureDefaultFiles(false)")
                && editor.Contains("EnsureDefaultFile(path)"),
                "rule editor initializes only its selected rule file");
            Check(Count(legacyOptions, "AutopilotOption.") == 3
                && legacyOptions.Contains("read-only diagnostic")
                && !legacyOptions.Contains("SaveMigrated")
                && !legacyOptions.Contains("WriteAllTextAtomic"),
                "Legacy Options is a three-ID read-only diagnostic without a state machine");
            Check(!root.Contains("IsReadyForOptionsSourcedBehavior")
                && !autoget.Contains("IsReadyForOptionsSourcedBehavior"),
                "runtime behavior is sourced directly from validated external settings");
            Check(root.Contains("if (!current.ApprovalReviewReady)")
                && root.Contains("No hashes were approved"),
                "the player approval UI refuses an unavailable persisted review");
            Check(!schema.Contains("MigrationFile")
                && !schema.Contains("WriteReport")
                && Count(schema, "CopyFileVerified(") == 1,
                "settings schema migration is one exact-backup boundary without report gates");
            int prepareUpgrade = settings.IndexOf(
                "PrepareV3Upgrade(snapshot, sourceVersion)",
                StringComparison.Ordinal);
            int transformVersion = settings.IndexOf(
                "settings.Version = 3",
                StringComparison.Ordinal);
            int persistUpgrade = settings.IndexOf(
                "SaveLocked(settings)",
                transformVersion < 0 ? 0 : transformVersion,
                StringComparison.Ordinal);
            Check(prepareUpgrade >= 0
                && transformVersion > prepareUpgrade
                && persistUpgrade > transformVersion,
                "settings load orders exact backup before pure v3 transform and normal writer commit");
            Check(settings.Contains("actualSha.Equals(settings.SourceSha256")
                && settings.Contains("TryWriteValidatedJson("),
                "settings v3 commit retains source-SHA conflict detection and validated atomic writing");
            Check(migration.Contains("MigrationV2")
                && migration.Contains("LegacyBackupV2Directory")
                && !migration.Contains("WriteJsonAtomic(AutopilotPaths.MigrationCompletedFile"),
                "new mutable migration evidence is isolated from v1 artifacts");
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

        private static void ModifyLiquidReserve(int water)
        {
            JObject root = JObject.Parse(File.ReadAllText(AutopilotPaths.LegacyLiquidRulesFile));
            ((JObject)root["reserveDrams"])["water"] = water;
            File.WriteAllText(
                AutopilotPaths.LegacyLiquidRulesFile,
                root.ToString(Formatting.Indented) + Environment.NewLine);
        }

        private static void EnableFirstRule(string path)
        {
            JObject root = JObject.Parse(File.ReadAllText(path));
            JArray rules = (JArray)root["rules"];
            ((JObject)rules[0])["enabled"] = true;
            File.WriteAllText(path, root.ToString(Formatting.Indented) + Environment.NewLine);
        }

        private static void WriteApproval(params string[] hashes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AutopilotPaths.MigrationV2ApprovalFile));
            JObject approval = new JObject
            {
                ["version"] = 1,
                ["migration"] = "legacy-import-v2",
                ["approved"] = true,
                ["approvedHashes"] = new JArray(hashes)
            };
            File.WriteAllText(
                AutopilotPaths.MigrationV2ApprovalFile,
                approval.ToString(Formatting.Indented) + Environment.NewLine);
        }

        private static JObject FindReportItem(string name)
        {
            JObject report = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationV2ResultFile));
            JObject item = ((JArray)report["files"])
                .OfType<JObject>()
                .FirstOrDefault(candidate => candidate.Value<string>("name") == name);
            Require(item != null, "Migration report has no candidate named " + name + ".");
            return item;
        }

        private static string FindBackupByHash(string hash)
        {
            if (!Directory.Exists(AutopilotPaths.LegacyBackupV2Directory)) return null;
            return Directory.GetFiles(
                    AutopilotPaths.LegacyBackupV2Directory,
                    "*",
                    SearchOption.AllDirectories)
                .FirstOrDefault(path => !path.EndsWith("manifest.json", StringComparison.OrdinalIgnoreCase)
                    && Hash(path) == hash);
        }

        private static string Hash(string path)
        {
            return AutopilotConfigRepository.ComputeFileSha256(path);
        }

        private static int Count(string text, string value)
        {
            int count = 0;
            int offset = 0;
            while ((offset = text.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
            {
                count++;
                offset += value.Length;
            }
            return count;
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
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch
            {
            }
        }

        private static void Check(bool condition, string description)
        {
            Require(condition, "Assertion " + (_passed + 1) + " failed: " + description);
            _passed++;
        }

        private static void Require(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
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
