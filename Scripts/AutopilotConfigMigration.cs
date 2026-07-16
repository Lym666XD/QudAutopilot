using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal sealed class AutopilotConfigMigrationResult
    {
        public int Inspected;
        public int BackedUp;
        public int Migrated;
        public int AwaitingConfirmation;
        public int Skipped;
        public int Failed;
        public bool Conflict;
        public bool Completed;
        public bool CanInitializeDefaults;
        public bool ApprovalSnapshotChanged;
        public bool ApprovalReviewReady;
        public string ApprovalReviewError;
        public string PendingApprovalFingerprint;
        private readonly HashSet<string> _withheldDefaultTargets =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int DefaultsWithheld => _withheldDefaultTargets.Count;

        internal void WithholdDefault(string path)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                _withheldDefaultTargets.Add(Path.GetFullPath(path));
            }
        }

        public bool CanInitializeDefault(string path)
        {
            return CanInitializeDefaults
                && !string.IsNullOrWhiteSpace(path)
                && !_withheldDefaultTargets.Contains(Path.GetFullPath(path));
        }

        internal JArray BuildWithheldDefaultManifest()
        {
            List<string> paths = new List<string>(_withheldDefaultTargets);
            paths.Sort(StringComparer.OrdinalIgnoreCase);
            return new JArray(paths);
        }

        public string BuildSummary()
        {
            return "Per-file legacy config migration v2: inspected=" + Inspected
                + ", backed up=" + BackedUp
                + ", migrated=" + Migrated
                + ", awaiting confirmation=" + AwaitingConfirmation
                + ", skipped=" + Skipped
                + ", failed=" + Failed
                + ", conflict=" + Conflict
                + ", completed=" + Completed
                + ", defaults withheld=" + DefaultsWithheld
                + ", approval snapshot changed=" + ApprovalSnapshotChanged
                + ", approval review ready=" + ApprovalReviewReady
                + (string.IsNullOrEmpty(ApprovalReviewError)
                    ? string.Empty
                    : ", approval review error=" + ApprovalReviewError)
                + ". Report: " + AutopilotPaths.MigrationV2ReportFile;
        }
    }

    internal static class AutopilotConfigMigration
    {
        private const string MigrationVersion = "legacy-import-v2";
        private static readonly object LatestResultGate = new object();
        private static AutopilotConfigMigrationResult _latestResult;

        private enum CandidateMode
        {
            ActiveJson,
            PackagedTemplate,
            Retired,
            UnassignedArchive,
            DiagnosticArchive,
            UnknownArchive
        }

        private sealed class Candidate
        {
            public string Name;
            public string Source;
            public string Target;
            public string BackupRelativePath;
            public AutopilotConfigKind Kind;
            public CandidateMode Mode;
            public string KnownPublishedSha256;
            public string Sha256;
            public string NormalizedTextSha256;
            public long Length;
            public DateTime LastWriteTimeUtc;
            public string Classification;
            public string PlannedAction;
            public string FinalAction;
            public string Detail;
            public string BackupPath;
            public string PreparedContent;
            public bool Valid;
            public bool RequiresApproval;
            public bool Approved;
            public string ExpectedTargetSha256;
            public bool TargetAlreadyApplied;
            public bool TargetConflict;
            public bool TargetExists;
            public bool TargetValid;
            public bool TargetAuthoritative;
            public string TargetValidationError;
            public bool BackupVerified;
        }

        public static AutopilotConfigMigrationResult RunStartupMigration()
        {
            AutopilotPaths.EnsureDirectories();
            List<Candidate> candidates = BuildCandidates();
            Analyze(candidates);
            HashSet<string> approvedHashes = ReadApprovedHashes();
            ApplyApprovals(candidates, approvedHashes);
            bool conflict = HasActiveTargetConflict(candidates);

            TryWriteDiagnosticJson(
                AutopilotPaths.MigrationV2DryRunFile,
                BuildReport(candidates, true, conflict));
            TryWriteDiagnosticText(
                AutopilotPaths.MigrationV2ReportFile,
                BuildMarkdownReport(candidates, true, conflict));

            AutopilotConfigMigrationResult result = Apply(candidates);
            string pendingApprovalFingerprint = BuildPendingApprovalFingerprint(candidates);
            result.PendingApprovalFingerprint = pendingApprovalFingerprint;

            // Approval review is the one migration artifact that is not merely
            // diagnostic. It binds the UI confirmation to the exact subset whose
            // source and content-addressed backup were both verified in this run.
            bool reviewJsonWritten = TryWriteDiagnosticJson(
                AutopilotPaths.MigrationV2DryRunFile,
                BuildReport(candidates, true, result.Conflict, result));
            bool reviewMarkdownWritten = TryWriteDiagnosticText(
                AutopilotPaths.MigrationV2ReportFile,
                BuildMarkdownReport(candidates, false, result.Conflict));
            if (result.AwaitingConfirmation > 0)
            {
                result.ApprovalReviewReady = reviewJsonWritten
                    && reviewMarkdownWritten
                    && TryValidateApprovalReview(
                        candidates,
                        pendingApprovalFingerprint,
                        out result.ApprovalReviewError);
                if (!result.ApprovalReviewReady
                    && string.IsNullOrEmpty(result.ApprovalReviewError))
                {
                    result.ApprovalReviewError = "The exact approval review could not be persisted.";
                }
            }

            TryWriteDiagnosticJson(AutopilotPaths.MigrationV2ResultFile, BuildReport(
                candidates,
                false,
                result.Conflict,
                result));

            if (result.Failed == 0 && !result.Conflict && result.AwaitingConfirmation == 0)
            {
                JObject completed = new JObject
                {
                    ["version"] = 1,
                    ["migration"] = MigrationVersion,
                    ["verified"] = true,
                    ["diagnosticOnly"] = true,
                    ["completedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    ["sourceManifest"] = BuildManifest(candidates)
                };
                TryWriteDiagnosticJson(AutopilotPaths.MigrationV2CompletedFile, completed);
                result.Completed = true;
            }
            PublishLatestResult(result);
            return result;
        }

        public static bool CanInitializeDefault(string path)
        {
            lock (LatestResultGate)
            {
                return _latestResult != null && _latestResult.CanInitializeDefault(path);
            }
        }

        public static bool CanWriteActiveFile(string path)
        {
            return CanInitializeDefault(path);
        }

        private static void PublishLatestResult(AutopilotConfigMigrationResult result)
        {
            lock (LatestResultGate)
            {
                _latestResult = result;
            }
        }

        internal static void InvalidateReadinessCache()
        {
            lock (LatestResultGate)
            {
                _latestResult = null;
            }
        }

        /// <summary>
        /// Explicit recovery action. It approves only the exact pending-hash snapshot passed
        /// from the report the player just reviewed; a later source change requires a new confirmation.
        /// </summary>
        public static AutopilotConfigMigrationResult ApprovePendingMigration(string expectedPendingApprovalFingerprint)
        {
            List<Candidate> candidates = BuildCandidates();
            Analyze(candidates);
            ApplyApprovals(candidates, ReadApprovedHashes());
            VerifyExistingApprovalBackups(candidates);
            string currentPendingApprovalFingerprint = BuildPendingApprovalFingerprint(candidates);
            if (string.IsNullOrEmpty(expectedPendingApprovalFingerprint)
                || !currentPendingApprovalFingerprint.Equals(
                    expectedPendingApprovalFingerprint,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BuildChangedApprovalReview(candidates, currentPendingApprovalFingerprint);
            }

            string approvalReviewError;
            if (!TryValidateApprovalReview(
                candidates,
                currentPendingApprovalFingerprint,
                out approvalReviewError))
            {
                return BuildUnavailableApprovalReview(
                    candidates,
                    currentPendingApprovalFingerprint,
                    approvalReviewError);
            }

            HashSet<string> approvedHashes = ReadApprovedHashes();
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (IsApprovalReady(item))
                {
                    approvedHashes.Add(item.Sha256);
                }
            }
            List<string> sortedHashes = new List<string>(approvedHashes);
            sortedHashes.Sort(StringComparer.OrdinalIgnoreCase);
            JArray hashes = new JArray(sortedHashes);
            JObject approval = new JObject
            {
                ["version"] = 1,
                ["migration"] = MigrationVersion,
                ["approved"] = true,
                ["approvedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["approvedHashes"] = hashes
            };
            WriteJsonAtomic(AutopilotPaths.MigrationV2ApprovalFile, approval);
            return RunStartupMigration();
        }

        private static AutopilotConfigMigrationResult BuildUnavailableApprovalReview(
            List<Candidate> candidates,
            string pendingApprovalFingerprint,
            string error)
        {
            AutopilotConfigMigrationResult result = new AutopilotConfigMigrationResult
            {
                PendingApprovalFingerprint = pendingApprovalFingerprint,
                CanInitializeDefaults = true,
                Completed = false,
                ApprovalReviewReady = false,
                ApprovalReviewError = string.IsNullOrWhiteSpace(error)
                    ? "The persisted approval review is unavailable or stale."
                    : error
            };
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source))
                {
                    result.Skipped++;
                }
                else
                {
                    result.Inspected++;
                    if (item.TargetAuthoritative)
                    {
                        result.Skipped++;
                    }
                    else if (!item.Valid || (item.RequiresApproval && !item.BackupVerified))
                    {
                        result.Failed++;
                        WithholdCandidateDefault(result, item);
                    }
                    else if (item.TargetConflict)
                    {
                        result.Conflict = true;
                        WithholdCandidateDefault(result, item);
                    }
                    else if (IsApprovalReady(item))
                    {
                        result.AwaitingConfirmation++;
                        WithholdCandidateDefault(result, item);
                    }
                }
                item.FinalAction = "not applied; persisted approval review unavailable or stale";
            }
            PublishLatestResult(result);
            return result;
        }

        private static AutopilotConfigMigrationResult BuildChangedApprovalReview(
            List<Candidate> candidates,
            string pendingApprovalFingerprint)
        {
            AutopilotConfigMigrationResult result = new AutopilotConfigMigrationResult
            {
                ApprovalSnapshotChanged = true,
                PendingApprovalFingerprint = pendingApprovalFingerprint,
                CanInitializeDefaults = true,
                Completed = false
            };
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source))
                {
                    result.Skipped++;
                }
                else
                {
                    result.Inspected++;
                    if (item.TargetAuthoritative)
                    {
                        result.Skipped++;
                    }
                    else if (!item.Valid)
                    {
                        result.Failed++;
                        WithholdCandidateDefault(result, item);
                    }
                    else if (item.TargetConflict)
                    {
                        result.Conflict = true;
                        WithholdCandidateDefault(result, item);
                    }
                    else if (IsApprovalReady(item))
                    {
                        result.AwaitingConfirmation++;
                        WithholdCandidateDefault(result, item);
                    }
                    else if (item.RequiresApproval && !item.Approved)
                    {
                        result.Failed++;
                        WithholdCandidateDefault(result, item);
                    }
                }
                item.FinalAction = "not applied; approval snapshot changed after review";
            }

            TryWriteDiagnosticJson(AutopilotPaths.MigrationV2DryRunFile, BuildReport(
                candidates,
                true,
                result.Conflict,
                result: result));
            TryWriteDiagnosticText(
                AutopilotPaths.MigrationV2ReportFile,
                BuildMarkdownReport(candidates, true, result.Conflict));
            PublishLatestResult(result);
            return result;
        }

        private static string BuildPendingApprovalFingerprint(List<Candidate> candidates)
        {
            List<string> entries = new List<string>();
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (IsApprovalReady(item))
                {
                    entries.Add(Path.GetFullPath(item.Source) + "\n" + item.Sha256);
                }
            }
            entries.Sort(StringComparer.Ordinal);
            return entries.Count == 0
                ? string.Empty
                : AutopilotConfigRepository.ComputeSha256(string.Join("\n--\n", entries.ToArray()));
        }

        private static bool IsApprovalReady(Candidate item)
        {
            return item != null
                && item.RequiresApproval
                && !item.Approved
                && !item.TargetExists
                && item.BackupVerified
                && !string.IsNullOrEmpty(item.Sha256);
        }

        private static List<Candidate> BuildCandidates()
        {
            List<Candidate> result = new List<Candidate>();
            HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Add(result, known, "autoget", AutopilotPaths.LegacyAutogetRulesFile, AutopilotPaths.AutogetRulesFile,
                "Config/rules/autoget.json", AutopilotConfigKind.Rule, CandidateMode.ActiveJson,
                "580db6e9b01962ad7d248c7cc6ba2b984956fe7b73835fd0c6d0b9078371bd3f");
            Add(result, known, "disassemble", AutopilotPaths.LegacyDisassembleRulesFile, AutopilotPaths.DisassembleRulesFile,
                "Config/rules/disassemble.json", AutopilotConfigKind.Rule, CandidateMode.ActiveJson,
                "28e3c2693fb76cf74ef21bfb71d59b30c1a6cf7796796ed579336f852a3560d2");
            Add(result, known, "sell", AutopilotPaths.LegacySellRulesFile, AutopilotPaths.SellRulesFile,
                "Config/rules/sell.json", AutopilotConfigKind.Rule, CandidateMode.ActiveJson,
                "b996d6bed3ef7c05dea80fb377b5171705841b207937d73c4ae313985f395b63");
            Add(result, known, "buy", AutopilotPaths.LegacyBuyRulesFile, AutopilotPaths.BuyRulesFile,
                "Config/rules/buy.json", AutopilotConfigKind.Rule, CandidateMode.PackagedTemplate,
                "abe3fd643220bfd6df53cb6cc24e2342606e384a8ccbcbb480a75984dcbdcd95");
            Add(result, known, "unload", AutopilotPaths.LegacyUnloadRulesFile, AutopilotPaths.UnloadRulesFile,
                "Config/rules/unload.json", AutopilotConfigKind.Rule, CandidateMode.PackagedTemplate,
                "88789851833dc62a785e40146ca96417b17945d414a658440e10d4a161b19aaf");
            Add(result, known, "charge", AutopilotPaths.LegacyChargeRulesFile, AutopilotPaths.ChargeRulesFile,
                "Config/rules/charge.json", AutopilotConfigKind.Rule, CandidateMode.PackagedTemplate,
                "f4dbeb190ac834b736029728f0cf7de2619982843a1ae992d875c855dcad2b7b");
            Add(result, known, "liquids", AutopilotPaths.LegacyLiquidRulesFile, AutopilotPaths.LiquidRulesFile,
                "Config/rules/liquids.json", AutopilotConfigKind.Liquids, CandidateMode.PackagedTemplate,
                "bfb8b499f024ae95f39c965683ded00fdc1c530cd32d96d88a96a66973663f61");
            Add(result, known, "combat", AutopilotPaths.LegacyCombatRulesFile, null,
                "Config/rules/combat.json", AutopilotConfigKind.State, CandidateMode.Retired,
                "d1beac602f6cc4eecff5a2047f6a11af08a4a5953cee215735cbada696c8ba9d");

            Add(result, known, "automation settings", AutopilotPaths.LegacyAutomationSettingsFile, AutopilotPaths.AutomationSettingsFile,
                "Config/state/automation_settings.json", AutopilotConfigKind.AutomationSettings, CandidateMode.ActiveJson,
                "21df5cfa77f6cff5398c6215917a71d466b30c6559690f4a9156b00fd02d1399");
            Add(result, known, "profile", AutopilotPaths.LegacyProfileFile, AutopilotPaths.ProfileFile,
                "Config/state/profile.json", AutopilotConfigKind.Profile, CandidateMode.PackagedTemplate,
                "67cd868f998b05db57cd68aa154ddecfe37b470348fdd278b7e233a33e2b08a3");
            Add(result, known, "important targets", AutopilotPaths.LegacyImportantTargetsFile, null,
                "Config/state/important_targets.json", AutopilotConfigKind.State, CandidateMode.UnassignedArchive,
                "cb656ebf4a22c7da2de8cb9b5cb90ed7a1010215890e8acb3af82440294cec8a");
            Add(result, known, "protected storage", AutopilotPaths.LegacyProtectedStorageFile, null,
                "Config/state/protected_storage.json", AutopilotConfigKind.State, CandidateMode.Retired,
                "cb656ebf4a22c7da2de8cb9b5cb90ed7a1010215890e8acb3af82440294cec8a");

            AddUnknownJson(result, known, AutopilotPaths.LegacyRulesDirectory, "Config/rules");
            AddUnknownJson(result, known, AutopilotPaths.LegacyStateDirectory, "Config/state");
            AddLegacyDiagnostics(result, known);
            return result;
        }

        private static void Add(
            List<Candidate> result,
            HashSet<string> known,
            string name,
            string source,
            string target,
            string backupRelativePath,
            AutopilotConfigKind kind,
            CandidateMode mode,
            string knownPublishedSha256)
        {
            if (string.IsNullOrEmpty(source)) return;
            known.Add(Path.GetFullPath(source));
            result.Add(new Candidate
            {
                Name = name,
                Source = source,
                Target = target,
                BackupRelativePath = backupRelativePath,
                Kind = kind,
                Mode = mode,
                KnownPublishedSha256 = knownPublishedSha256
            });
        }

        private static void AddUnknownJson(
            List<Candidate> result,
            HashSet<string> known,
            string directory,
            string backupCategory)
        {
            if (!Directory.Exists(directory)) return;
            string[] files = Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                if (known.Contains(Path.GetFullPath(files[i]))) continue;
                Add(result, known, "unknown JSON", files[i], null,
                    backupCategory + "/" + Path.GetFileName(files[i]),
                    AutopilotConfigKind.State, CandidateMode.UnknownArchive, null);
            }
        }

        private static void AddLegacyDiagnostics(List<Candidate> result, HashSet<string> known)
        {
            if (!Directory.Exists(AutopilotPaths.LegacyLogsDirectory)) return;
            string[] files = Directory.GetFiles(AutopilotPaths.LegacyLogsDirectory, "*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                Add(result, known, "legacy diagnostic", files[i], null,
                    "Logs/" + Path.GetFileName(files[i]),
                    AutopilotConfigKind.Text, CandidateMode.DiagnosticArchive, null);
            }
        }

        private static void Analyze(List<Candidate> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source))
                {
                    item.Classification = "missing";
                    item.PlannedAction = "skip";
                    AnalyzeTargetState(item);
                    continue;
                }
                try
                {
                    FileInfo info = new FileInfo(item.Source);
                    item.Length = info.Length;
                    item.LastWriteTimeUtc = info.LastWriteTimeUtc;
                    item.Sha256 = AutopilotConfigRepository.ComputeFileSha256(item.Source);
                    item.NormalizedTextSha256 = ComputeNormalizedTextSha256(item.Source);
                    item.BackupPath = ResolveBackupPath(item);
                    item.PreparedContent = PrepareContent(item);
                    item.Valid = ValidatePrepared(item, out item.Detail);

                    if (!item.Valid && item.Kind != AutopilotConfigKind.Text)
                    {
                        item.Classification = "malformed-or-unsupported";
                        item.PlannedAction = "backup only; fail closed";
                        AnalyzeTargetState(item);
                        continue;
                    }

                    bool exactPublished = MatchesContentSha256(item, item.KnownPublishedSha256)
                        || IsCurrentSafePackagedTemplate(item);
                    switch (item.Mode)
                    {
                        case CandidateMode.Retired:
                            item.Classification = "retired";
                            item.PlannedAction = "backup only; never activate";
                            break;
                        case CandidateMode.UnassignedArchive:
                            if (StateRecordsAreEmpty(item.PreparedContent))
                            {
                                item.Classification = "empty-global-state";
                                item.Mode = CandidateMode.Retired;
                                item.PlannedAction = "backup only; do not assign a GameID";
                            }
                            else
                            {
                                item.Classification = "legacy-global-state-unassigned";
                                item.Target = Path.Combine(AutopilotPaths.UnassignedStateDirectory,
                                    "important_targets.legacy-" + ShortHash(item.Sha256) + ".json");
                                item.PlannedAction = "backup and unassigned archive; never auto-assign";
                            }
                            break;
                        case CandidateMode.DiagnosticArchive:
                            item.Classification = "legacy-diagnostic";
                            item.Target = Path.Combine(AutopilotPaths.LogsArchiveDirectory,
                                Path.GetFileNameWithoutExtension(item.Source) + ".pre-migration-"
                                + ShortHash(item.Sha256) + Path.GetExtension(item.Source));
                            item.PlannedAction = "backup and archive; start a new active log";
                            break;
                        case CandidateMode.UnknownArchive:
                            item.Classification = "unknown-backup-only";
                            item.PlannedAction = "backup only; no active consumer";
                            break;
                        case CandidateMode.PackagedTemplate:
                            if (exactPublished)
                            {
                                item.Classification = "known-packaged-template";
                                item.PlannedAction = "backup; initialize clean external default";
                            }
                            else
                            {
                                item.Classification = "modified-or-ambiguous-user-file";
                                item.PlannedAction = "backup; require explicit hash confirmation";
                                item.RequiresApproval = true;
                                item.Mode = CandidateMode.ActiveJson;
                            }
                            break;
                        case CandidateMode.ActiveJson:
                            if (IsCurrentSafePackagedRule(item))
                            {
                                item.Classification = "known-clean-packaged-template";
                                item.PlannedAction = "backup; initialize clean external default";
                                item.Mode = CandidateMode.PackagedTemplate;
                            }
                            else
                            {
                                item.Classification = exactPublished
                                    ? "known-published-blob-containing-runtime-data"
                                    : "modified-or-ambiguous-user-file";
                                item.PlannedAction = "backup; require explicit hash confirmation";
                                item.RequiresApproval = true;
                            }
                            break;
                    }
                    AnalyzeTargetState(item);
                }
                catch (Exception exception)
                {
                    item.Valid = false;
                    item.Classification = "inspection-failed";
                    item.PlannedAction = "skip; fail closed";
                    item.Detail = exception.Message;
                    try
                    {
                        AnalyzeTargetState(item);
                    }
                    catch (Exception targetException)
                    {
                        item.TargetExists = !string.IsNullOrEmpty(item.Target) && File.Exists(item.Target);
                        item.TargetConflict = item.TargetExists;
                        item.TargetValidationError = targetException.Message;
                    }
                }
            }
        }

        private static string ResolveBackupPath(Candidate item)
        {
            string fixedPath = Path.Combine(AutopilotPaths.LegacyBackupV2Directory, item.BackupRelativePath);
            try
            {
                if (File.Exists(fixedPath)
                    && AutopilotConfigRepository.ComputeFileSha256(fixedPath)
                        .Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    return fixedPath;
                }
            }
            catch
            {
            }

            return Path.Combine(
                AutopilotPaths.LegacyBackupV2Directory,
                "by-sha256",
                item.Sha256,
                item.BackupRelativePath);
        }

        private static bool WritesTarget(Candidate item)
        {
            return item != null
                && !string.IsNullOrEmpty(item.Target)
                && (item.Mode == CandidateMode.ActiveJson
                    || item.Mode == CandidateMode.UnassignedArchive
                    || item.Mode == CandidateMode.DiagnosticArchive);
        }

        private static void AnalyzeTargetState(Candidate item)
        {
            if (item == null || string.IsNullOrEmpty(item.Target))
            {
                return;
            }

            if (WritesTarget(item))
            {
                item.ExpectedTargetSha256 = item.Mode == CandidateMode.ActiveJson
                    ? (item.PreparedContent == null
                        ? null
                        : AutopilotConfigRepository.ComputeSha256(item.PreparedContent))
                    : item.Sha256;
            }

            if (!File.Exists(item.Target))
            {
                return;
            }
            item.TargetExists = true;

            if (item.Mode == CandidateMode.ActiveJson
                || item.Mode == CandidateMode.PackagedTemplate)
            {
                try
                {
                    string targetContent = AutopilotConfigRepository.ReadJsonFileStrict(item.Target);
                    string validationError;
                    item.TargetValid = AutopilotConfigRepository.TryValidateJson(
                        targetContent,
                        item.Kind,
                        item.Target,
                        out validationError);
                    item.TargetValidationError = validationError;
                    if (item.TargetValid)
                    {
                        item.TargetAuthoritative = true;
                        item.TargetConflict = false;
                        item.RequiresApproval = false;
                        item.Approved = false;
                        item.PlannedAction = "preserve valid Local target; legacy source is backup-only";
                        return;
                    }
                    item.TargetConflict = true;
                    return;
                }
                catch (Exception exception)
                {
                    item.TargetValid = false;
                    item.TargetConflict = true;
                    item.TargetValidationError = exception.Message;
                    return;
                }
            }

            if (!WritesTarget(item))
            {
                return;
            }

            string existingHash = AutopilotConfigRepository.ComputeFileSha256(item.Target);
            item.TargetAlreadyApplied = existingHash.Equals(
                item.ExpectedTargetSha256,
                StringComparison.OrdinalIgnoreCase);
            item.TargetConflict = !item.TargetAlreadyApplied;
        }

        private static string PrepareContent(Candidate item)
        {
            if (item.Kind == AutopilotConfigKind.Text) return null;
            string source = item.Kind == AutopilotConfigKind.State
                ? File.ReadAllText(item.Source)
                : AutopilotConfigRepository.ReadJsonFileStrict(item.Source);
            if (item.Kind == AutopilotConfigKind.State) return source;
            JObject root;
            string parseError;
            if (!AutopilotConfigRepository.TryParseStrictObject(source, out root, out parseError))
            {
                throw new InvalidDataException(parseError);
            }
            if (item.Kind == AutopilotConfigKind.Rule)
            {
                RemoveLegacyRuleFields(root["rules"] as JArray);
                RemoveLegacyRuleFields(root["deny"] as JArray);
            }
            else if (item.Kind == AutopilotConfigKind.AutomationSettings)
            {
                JProperty versionProperty = FindProperty(root, "Version");
                int version;
                if (versionProperty == null
                    || versionProperty.Value.Type != JTokenType.Integer
                    || !int.TryParse(versionProperty.Value.ToString(), out version)
                    || (version != 1 && version != 2 && version != 3))
                {
                    throw new InvalidDataException("Legacy automation settings require explicit version 1, 2, or 3.");
                }

                if (version == 1)
                {
                    // IsEmpty was a serializer-only computed property in v1. Remove only this
                    // explicitly known artifact, validate the complete v1 model, and only then
                    // transform it. Missing/unknown versions and duplicate properties cannot be
                    // washed into a valid pre-v3 migration input.
                    RemovePropertiesRecursively(root, "IsEmpty");
                    string legacyNormalized = root.ToString(Formatting.Indented) + Environment.NewLine;
                    string legacyError;
                    if (!AutopilotConfigRepository.TryValidateJson(
                        legacyNormalized,
                        AutopilotConfigKind.AutomationSettings,
                        item.Source,
                        out legacyError))
                    {
                        throw new InvalidDataException("Invalid v1 automation settings: " + legacyError);
                    }

                    // Keep the validated v1 representation as the legacy-import target.
                    // The settings loader owns the later pure v1→v3 conversion after
                    // creating an exact content-addressed source backup.
                }
            }
            return root.ToString(Formatting.Indented) + Environment.NewLine;
        }

        private static void RemoveLegacyRuleFields(JArray rules)
        {
            if (rules == null) return;
            for (int i = 0; i < rules.Count; i++)
            {
                JObject rule = rules[i] as JObject;
                if (rule == null) continue;
                JProperty safety = FindProperty(rule, "safety");
                if (safety != null) safety.Remove();
            }
        }

        private static void RemovePropertiesRecursively(JToken token, string propertyName)
        {
            JObject obj = token as JObject;
            if (obj != null)
            {
                List<JProperty> properties = new List<JProperty>(obj.Properties());
                for (int i = 0; i < properties.Count; i++)
                {
                    if (properties[i].Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                    {
                        properties[i].Remove();
                    }
                    else
                    {
                        RemovePropertiesRecursively(properties[i].Value, propertyName);
                    }
                }
                return;
            }
            JArray array = token as JArray;
            if (array == null) return;
            for (int i = 0; i < array.Count; i++) RemovePropertiesRecursively(array[i], propertyName);
        }

        private static bool ValidatePrepared(Candidate item, out string error)
        {
            if (item.Kind == AutopilotConfigKind.Text)
            {
                error = null;
                return true;
            }
            string validationPath = string.IsNullOrEmpty(item.Target) ? item.Source : item.Target;
            return AutopilotConfigRepository.TryValidateJson(item.PreparedContent, item.Kind, validationPath, out error);
        }

        private static void ApplyApprovals(List<Candidate> candidates, HashSet<string> approvedHashes)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                item.Approved = item.RequiresApproval
                    && !string.IsNullOrEmpty(item.Sha256)
                    && approvedHashes.Contains(item.Sha256);
            }
        }

        private static void VerifyExistingApprovalBackups(List<Candidate> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                item.BackupVerified = false;
                if (!item.RequiresApproval
                    || item.Approved
                    || item.TargetExists
                    || string.IsNullOrEmpty(item.Sha256)
                    || string.IsNullOrEmpty(item.BackupPath))
                {
                    continue;
                }
                try
                {
                    item.BackupVerified = File.Exists(item.Source)
                        && AutopilotConfigRepository.ComputeFileSha256(item.Source)
                            .Equals(item.Sha256, StringComparison.OrdinalIgnoreCase)
                        && File.Exists(item.BackupPath)
                        && AutopilotConfigRepository.ComputeFileSha256(item.BackupPath)
                            .Equals(item.Sha256, StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    item.BackupVerified = false;
                }
            }
        }

        private static HashSet<string> ReadApprovedHashes()
        {
            HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ReadApprovedHashesFrom(AutopilotPaths.MigrationApprovalFile, result);
            ReadApprovedHashesFrom(AutopilotPaths.MigrationV2ApprovalFile, result);
            return result;
        }

        private static void ReadApprovedHashesFrom(string path, HashSet<string> result)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                JObject root = JObject.Parse(File.ReadAllText(path));
                if (root.Value<bool?>("approved") != true) return;
                JArray hashes = root["approvedHashes"] as JArray;
                if (hashes == null) return;
                for (int i = 0; i < hashes.Count; i++)
                {
                    string hash = hashes[i].ToString();
                    if (!string.IsNullOrWhiteSpace(hash)) result.Add(hash.Trim());
                }
            }
            catch
            {
            }
        }

        private static bool HasActiveTargetConflict(List<Candidate> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].TargetConflict)
                {
                    return true;
                }
            }
            return false;
        }

        private static AutopilotConfigMigrationResult Apply(List<Candidate> candidates)
        {
            AutopilotConfigMigrationResult result = new AutopilotConfigMigrationResult
            {
                CanInitializeDefaults = true
            };

            // Preserve each legacy source independently. A failure here can only
            // withhold that source's missing active target; unrelated files keep moving.
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source))
                {
                    if (!string.IsNullOrEmpty(item.Sha256))
                    {
                        result.Failed++;
                        item.FinalAction = "source disappeared after analysis; retry required";
                        WithholdCandidateDefault(result, item);
                    }
                    else
                    {
                        result.Skipped++;
                        item.FinalAction = item.TargetConflict
                            ? "source absent; invalid Local target preserved"
                            : "source absent";
                        if (item.TargetConflict)
                        {
                            result.Conflict = true;
                            WithholdCandidateDefault(result, item);
                        }
                    }
                    continue;
                }
                result.Inspected++;
                try
                {
                    string currentSourceHash = AutopilotConfigRepository.ComputeFileSha256(item.Source);
                    if (!currentSourceHash.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("Source changed after migration analysis; retry required.");
                    }
                    if (!File.Exists(item.BackupPath))
                    {
                        AutopilotConfigRepository.CopyFileVerified(item.Source, item.BackupPath, false);
                        result.BackedUp++;
                    }
                    if (!AutopilotConfigRepository.ComputeFileSha256(item.BackupPath)
                        .Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("Existing backup hash mismatch: " + item.BackupPath);
                    }
                    item.BackupVerified = true;
                }
                catch (Exception exception)
                {
                    item.BackupVerified = false;
                    result.Failed++;
                    item.FinalAction = "backup failed: " + exception.Message;
                }
            }
            TryWriteDiagnosticJson(Path.Combine(AutopilotPaths.LegacyBackupV2Directory, "manifest.json"),
                new JObject { ["version"] = 1, ["files"] = BuildManifest(candidates) });

            // Each candidate is its own idempotent migration. Valid Local targets
            // are authoritative; invalid Local targets are preserved and only
            // withhold their own module/default.
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source))
                {
                    continue;
                }

                if (item.TargetAuthoritative)
                {
                    string targetError;
                    if (!IsCurrentValidLocalTarget(item, out targetError))
                    {
                        item.TargetAuthoritative = false;
                        item.TargetValid = false;
                        item.TargetExists = File.Exists(item.Target);
                        item.TargetConflict = item.TargetExists;
                        item.TargetValidationError = targetError;
                        result.Failed++;
                        result.Conflict |= item.TargetConflict;
                        item.FinalAction = "Local target changed after analysis; bytes were preserved and this file was withheld"
                            + (string.IsNullOrEmpty(targetError) ? string.Empty : ": " + targetError);
                        // This was authoritative at analysis time, including the packaged-template
                        // case. Never let the later default loop replace a target that disappeared
                        // or became invalid while this candidate snapshot was being applied.
                        result.WithholdDefault(item.Target);
                        continue;
                    }
                    result.Skipped++;
                    item.FinalAction = string.IsNullOrEmpty(item.FinalAction)
                        ? "valid Local target preserved; legacy source retained as exact backup"
                        : "valid Local target preserved; " + item.FinalAction;
                    continue;
                }

                if (!string.IsNullOrEmpty(item.FinalAction))
                {
                    WithholdCandidateDefault(result, item);
                    continue;
                }

                if (!item.Valid)
                {
                    result.Failed++;
                    item.FinalAction = "backed up; invalid legacy source kept inactive";
                    WithholdCandidateDefault(result, item);
                    continue;
                }
                if (item.TargetConflict)
                {
                    result.Conflict = true;
                    item.FinalAction = "target exists but is not a valid authoritative Local file; original bytes preserved";
                    WithholdCandidateDefault(result, item);
                    continue;
                }
                if (item.RequiresApproval && !item.Approved)
                {
                    result.AwaitingConfirmation++;
                    item.FinalAction = "backed up; awaiting exact-hash confirmation";
                    WithholdCandidateDefault(result, item);
                    continue;
                }

                try
                {
                    string currentSourceHash = AutopilotConfigRepository.ComputeFileSha256(item.Source);
                    if (!currentSourceHash.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("Source changed before its per-file migration write.");
                    }
                    if (string.IsNullOrEmpty(item.BackupPath)
                        || !File.Exists(item.BackupPath)
                        || !AutopilotConfigRepository.ComputeFileSha256(item.BackupPath)
                            .Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("Exact verified backup is unavailable before migration write.");
                    }
                    if (item.Mode == CandidateMode.PackagedTemplate
                        || item.Mode == CandidateMode.Retired
                        || item.Mode == CandidateMode.UnknownArchive)
                    {
                        result.Skipped++;
                        item.FinalAction = "backed up; no active copy";
                        continue;
                    }
                    if (string.IsNullOrEmpty(item.Target))
                    {
                        result.Skipped++;
                        item.FinalAction = "backed up; no target";
                        continue;
                    }
                    if (item.TargetAlreadyApplied || TargetMatchesExpected(item))
                    {
                        result.Skipped++;
                        item.FinalAction = "already applied; exact target hash matches";
                        continue;
                    }
                    if (File.Exists(item.Target))
                    {
                        AnalyzeTargetState(item);
                        if (item.TargetAuthoritative)
                        {
                            result.Skipped++;
                            item.FinalAction = "valid Local target appeared before write and was preserved";
                            continue;
                        }
                        result.Conflict = true;
                        throw new IOException("Target appeared but is not a valid authoritative Local file; not overwritten.");
                    }

                    if (item.Mode == CandidateMode.ActiveJson)
                    {
                        bool written;
                        string error;
                        if (!AutopilotConfigRepository.TryWriteValidatedJson(
                            item.Target, item.PreparedContent, item.Kind, false, out written, out error)
                            || (!written && !TargetMatchesExpected(item)))
                        {
                            throw new InvalidOperationException(error ?? "active target was not written");
                        }
                    }
                    else
                    {
                        // Archive exactly the phase-1 bytes. The live legacy source may be
                        // replaced by an editor after its pre-write hash check.
                        AutopilotConfigRepository.CopyFileVerified(item.BackupPath, item.Target, false);
                    }
                    if (!TargetMatchesExpected(item))
                    {
                        throw new IOException("Written target hash did not match the analyzed source/content.");
                    }
                    result.Migrated++;
                    item.FinalAction = "migrated; legacy source retained";
                }
                catch (Exception exception)
                {
                    result.Failed++;
                    item.FinalAction = "migration failed: " + exception.Message;
                    WithholdCandidateDefault(result, item);
                }
            }
            return result;
        }

        private static bool IsCurrentValidLocalTarget(Candidate item, out string error)
        {
            error = null;
            if (item == null || string.IsNullOrEmpty(item.Target) || !File.Exists(item.Target))
            {
                error = "Local target disappeared after migration analysis.";
                return false;
            }
            try
            {
                string content = AutopilotConfigRepository.ReadJsonFileStrict(item.Target);
                return AutopilotConfigRepository.TryValidateJson(
                    content,
                    item.Kind,
                    item.Target,
                    out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static void WithholdCandidateDefault(
            AutopilotConfigMigrationResult result,
            Candidate item)
        {
            if (result != null
                && item != null
                && !item.TargetAuthoritative
                && (item.Mode == CandidateMode.ActiveJson
                    || (item.Mode == CandidateMode.PackagedTemplate
                        && (!item.Valid || item.TargetConflict)))
                && !string.IsNullOrEmpty(item.Target))
            {
                result.WithholdDefault(item.Target);
            }
        }

        private static bool TargetMatchesExpected(Candidate item)
        {
            return item != null
                && !string.IsNullOrEmpty(item.Target)
                && !string.IsNullOrEmpty(item.ExpectedTargetSha256)
                && File.Exists(item.Target)
                && AutopilotConfigRepository.ComputeFileSha256(item.Target)
                    .Equals(item.ExpectedTargetSha256, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryValidateApprovalReview(
            List<Candidate> candidates,
            string expectedFingerprint,
            out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(expectedFingerprint))
            {
                error = "No approval-ready fingerprint is available.";
                return false;
            }

            try
            {
                List<Candidate> ready = new List<Candidate>();
                HashSet<string> expectedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < candidates.Count; i++)
                {
                    Candidate item = candidates[i];
                    if (!IsApprovalReady(item)) continue;
                    string sourceHash = AutopilotConfigRepository.ComputeFileSha256(item.Source);
                    string backupHash = AutopilotConfigRepository.ComputeFileSha256(item.BackupPath);
                    if (!sourceHash.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase)
                        || !backupHash.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        error = "An approval-ready source or exact backup changed after review generation.";
                        return false;
                    }
                    ready.Add(item);
                    expectedEntries.Add(Path.GetFullPath(item.Source) + "\n" + item.Sha256);
                }
                if (ready.Count == 0)
                {
                    error = "No candidates have both a current source and verified exact backup.";
                    return false;
                }

                JObject review = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationV2DryRunFile));
                if (!string.Equals(review.Value<string>("migration"), MigrationVersion, StringComparison.Ordinal)
                    || !string.Equals(review.Value<string>("mode"), "dry-run", StringComparison.Ordinal)
                    || !string.Equals(
                        review.Value<string>("pendingApprovalFingerprint"),
                        expectedFingerprint,
                        StringComparison.OrdinalIgnoreCase))
                {
                    error = "The persisted approval review header does not match the current fingerprint.";
                    return false;
                }

                JArray files = review["files"] as JArray;
                if (files == null)
                {
                    error = "The persisted approval review has no file manifest.";
                    return false;
                }
                HashSet<string> persistedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Count; i++)
                {
                    JObject file = files[i] as JObject;
                    if (file == null || file.Value<bool?>("approvalReady") != true) continue;
                    string source = file.Value<string>("source");
                    string sha256 = file.Value<string>("sha256");
                    if (string.IsNullOrEmpty(source)
                        || string.IsNullOrEmpty(sha256)
                        || !persistedEntries.Add(Path.GetFullPath(source) + "\n" + sha256))
                    {
                        error = "The persisted approval review contains an invalid or duplicate ready entry.";
                        return false;
                    }
                }
                if (!persistedEntries.SetEquals(expectedEntries))
                {
                    error = "The persisted approval-ready file set is stale.";
                    return false;
                }

                string markdown = File.ReadAllText(AutopilotPaths.MigrationV2ReportFile);
                if (markdown.IndexOf(
                    "Pending approval fingerprint: " + expectedFingerprint,
                    StringComparison.OrdinalIgnoreCase) < 0)
                {
                    error = "The human-readable migration report does not match the current fingerprint.";
                    return false;
                }
                for (int i = 0; i < ready.Count; i++)
                {
                    if (markdown.IndexOf(ready[i].Sha256, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        error = "The human-readable migration report is missing an approval-ready hash.";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception exception)
            {
                error = "Approval review validation failed: " + exception.Message;
                return false;
            }
        }

        private static JObject BuildReport(
            List<Candidate> candidates,
            bool dryRun,
            bool conflict,
            AutopilotConfigMigrationResult result = null)
        {
            JObject report = new JObject
            {
                ["version"] = 1,
                ["migration"] = MigrationVersion,
                ["completionMarkerDiagnosticOnly"] = true,
                ["mode"] = dryRun ? "dry-run" : "post-apply",
                ["generatedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["activeTargetConflict"] = conflict,
                ["pendingApprovalFingerprint"] = BuildPendingApprovalFingerprint(candidates),
                ["canInitializeUnrelatedDefaults"] = result == null || result.CanInitializeDefaults,
                ["withheldDefaultTargets"] = result == null
                    ? new JArray()
                    : result.BuildWithheldDefaultManifest(),
                ["files"] = BuildManifest(candidates)
            };
            if (!dryRun && result != null)
            {
                report["approvalReviewReady"] = result.ApprovalReviewReady;
                report["approvalReviewError"] = result.ApprovalReviewError;
            }
            return report;
        }

        private static JArray BuildManifest(List<Candidate> candidates)
        {
            JArray files = new JArray();
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                files.Add(new JObject
                {
                    ["name"] = item.Name,
                    ["source"] = item.Source,
                    ["target"] = item.Target,
                    ["expectedTargetSha256"] = item.ExpectedTargetSha256,
                    ["targetAlreadyApplied"] = item.TargetAlreadyApplied,
                    ["targetConflict"] = item.TargetConflict,
                    ["targetExists"] = item.TargetExists,
                    ["targetValid"] = item.TargetValid,
                    ["targetAuthoritative"] = item.TargetAuthoritative,
                    ["targetValidationError"] = item.TargetValidationError,
                    ["backup"] = item.BackupPath,
                    ["length"] = item.Length,
                    ["lastWriteTimeUtc"] = item.LastWriteTimeUtc == DateTime.MinValue ? null : (JToken)item.LastWriteTimeUtc.ToString("o"),
                    ["sha256"] = item.Sha256,
                    ["classification"] = item.Classification,
                    ["valid"] = item.Valid,
                    ["requiresApproval"] = item.RequiresApproval,
                    ["approved"] = item.Approved,
                    ["backupVerified"] = item.BackupVerified,
                    ["approvalReady"] = IsApprovalReady(item),
                    ["plannedAction"] = item.PlannedAction,
                    ["finalAction"] = item.FinalAction,
                    ["detail"] = item.Detail
                });
            }
            return files;
        }

        private static string BuildMarkdownReport(
            List<Candidate> candidates,
            bool dryRun,
            bool conflict)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("# Qud Autopilot per-file legacy migration v2");
            builder.AppendLine();
            builder.AppendLine("Mode: " + (dryRun ? "classification dry-run" : "post-apply"));
            builder.AppendLine("Active target conflict: " + conflict);
            builder.AppendLine("The completion marker is diagnostic only; each active target is decided independently.");
            builder.AppendLine("Legacy sources are never deleted; every source is backed up before active writes.");
            string pendingFingerprint = BuildPendingApprovalFingerprint(candidates);
            builder.AppendLine("Pending approval fingerprint: "
                + (string.IsNullOrEmpty(pendingFingerprint) ? "none" : pendingFingerprint));
            builder.AppendLine();
            builder.AppendLine("| File | SHA-256 | Classification | Approval | Planned | Result |");
            builder.AppendLine("|---|---|---|---|---|---|");
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                builder.Append("| ").Append(Escape(item.Source)).Append(" | ")
                    .Append(item.Sha256 ?? "-").Append(" | ")
                    .Append(Escape(item.Classification)).Append(" | ")
                    .Append(item.RequiresApproval
                        ? (item.Approved
                            ? "approved"
                            : (IsApprovalReady(item) ? "review-ready" : "blocked; backup unavailable"))
                        : "not required").Append(" | ")
                    .Append(Escape(item.PlannedAction)).Append(" | ")
                    .Append(Escape(dryRun ? "not applied" : item.FinalAction)).AppendLine(" |");
            }
            return builder.ToString();
        }

        private static void WriteJsonAtomic(string path, JObject root)
        {
            AutopilotConfigRepository.WriteAllTextAtomic(
                path,
                root.ToString(Formatting.Indented) + Environment.NewLine,
                true);
        }

        private static bool TryWriteDiagnosticJson(string path, JObject root)
        {
            return TryWriteDiagnosticText(
                path,
                root.ToString(Formatting.Indented) + Environment.NewLine);
        }

        private static bool TryWriteDiagnosticText(string path, string content)
        {
            try
            {
                AutopilotConfigRepository.WriteAllTextAtomic(path, content, true);
                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn(
                    "Per-file migration diagnostic could not be written; active file decisions were retained: "
                    + exception.Message);
                return false;
            }
        }

        private static bool StateRecordsAreEmpty(string content)
        {
            try
            {
                JObject root = JObject.Parse(content ?? "{}");
                JArray records = root["records"] as JArray ?? root["Records"] as JArray;
                return records != null && records.Count == 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsCurrentSafePackagedRule(Candidate item)
        {
            if (item == null || item.Kind != AutopilotConfigKind.Rule)
            {
                return false;
            }
            string file = Path.GetFileName(item.Source);
            if (file.Equals("autoget.json", StringComparison.OrdinalIgnoreCase))
            {
                return MatchesContentSha256(
                    item,
                    "be9590db7a96388ed719187a75264e3bb10d617a27731adcf52a64adbf536ff9");
            }
            if (file.Equals("disassemble.json", StringComparison.OrdinalIgnoreCase))
            {
                return MatchesContentSha256(
                        item,
                        "2644f9bc7ec2ab0beea606bb8bde2f9d5c6b9d0e418ce60192b1a05d1b0ed60d")
                    || MatchesContentSha256(
                        item,
                        "c169f50240624832326aacb83b51abb4c5818beed5af529c0acdce84d7fbe47a");
            }
            if (file.Equals("sell.json", StringComparison.OrdinalIgnoreCase))
            {
                return MatchesContentSha256(
                        item,
                        "c5d9956e623326e7805823f36639c8949b8046df4eee511ff263c09d151be690")
                    || MatchesContentSha256(
                        item,
                        "494bbddbceaa45a0f72f2e26d4f37f428190e2a1022f3517a4beb413c74d6b98");
            }
            return false;
        }

        private static bool IsCurrentSafePackagedTemplate(Candidate item)
        {
            if (item == null)
            {
                return false;
            }

            string file = Path.GetFileName(item.Source);
            if (item.Kind == AutopilotConfigKind.Rule
                && file.Equals("unload.json", StringComparison.OrdinalIgnoreCase))
            {
                return MatchesContentSha256(
                    item,
                    "26d15f070398a2f84f6c09d57d3ba1eac8486f90d73910600de0718ea6beddd2");
            }

            if (item.Kind == AutopilotConfigKind.Liquids
                && file.Equals("liquids.json", StringComparison.OrdinalIgnoreCase))
            {
                // Keep both the previous six-ID template and the current closed
                // 18-ID template recognizable across LF and CRLF checkouts.
                return MatchesContentSha256(
                        item,
                        "ed4b9f9a9ca9e0579a4248f9c2a50866d99df377df1c601ea31322a3a3ae2929")
                    || MatchesContentSha256(
                        item,
                        "e3ec71a734de9c01b1c0a48cd42aff04efe91cd41c4a0795efb408d698cdf120");
            }
            return false;
        }

        private static bool MatchesContentSha256(Candidate item, string expectedSha256)
        {
            return item != null
                && !string.IsNullOrEmpty(expectedSha256)
                && ((!string.IsNullOrEmpty(item.Sha256)
                        && item.Sha256.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(item.NormalizedTextSha256)
                        && item.NormalizedTextSha256.Equals(
                            expectedSha256,
                            StringComparison.OrdinalIgnoreCase)));
        }

        private static string ComputeNormalizedTextSha256(string path)
        {
            string content = File.ReadAllText(path)
                .Replace("\r\n", "\n")
                .Replace("\r", "\n");
            return AutopilotConfigRepository.ComputeSha256(content);
        }

        private static JProperty FindProperty(JObject root, string name)
        {
            if (root == null) return null;
            foreach (JProperty property in root.Properties())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property;
            }
            return null;
        }

        private static string ShortHash(string hash)
        {
            return string.IsNullOrEmpty(hash) ? "unknown" : hash.Substring(0, Math.Min(16, hash.Length));
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
