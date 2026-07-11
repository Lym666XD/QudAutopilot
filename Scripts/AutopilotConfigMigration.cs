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

        public string BuildSummary()
        {
            return "Legacy config migration v1: inspected=" + Inspected
                + ", backed up=" + BackedUp
                + ", migrated=" + Migrated
                + ", awaiting confirmation=" + AwaitingConfirmation
                + ", skipped=" + Skipped
                + ", failed=" + Failed
                + ", conflict=" + Conflict
                + ", completed=" + Completed
                + ". Report: " + AutopilotPaths.MigrationReportFile;
        }
    }

    internal static class AutopilotConfigMigration
    {
        private const string MigrationVersion = "legacy-import-v1";

        private enum CandidateMode
        {
            ActiveJson,
            PackagedTemplate,
            Retired,
            HistoryArchive,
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
        }

        public static AutopilotConfigMigrationResult RunStartupMigration()
        {
            AutopilotPaths.EnsureDirectories();
            if (HasValidCompletionMarker())
            {
                return new AutopilotConfigMigrationResult
                {
                    Completed = true,
                    CanInitializeDefaults = true,
                    Skipped = 1
                };
            }

            List<Candidate> candidates = BuildCandidates();
            Analyze(candidates);
            HashSet<string> approvedHashes = ReadApprovedHashes();
            ApplyApprovals(candidates, approvedHashes);
            bool conflict = HasActiveTargetConflict(candidates);

            WriteJsonAtomic(AutopilotPaths.MigrationDryRunFile, BuildReport(candidates, true, conflict));
            AutopilotConfigRepository.WriteAllTextAtomic(
                AutopilotPaths.MigrationReportFile,
                BuildMarkdownReport(candidates, true, conflict),
                true);

            AutopilotConfigMigrationResult result = Apply(candidates, conflict);
            WriteJsonAtomic(AutopilotPaths.MigrationResultFile, BuildReport(candidates, false, conflict));
            AutopilotConfigRepository.WriteAllTextAtomic(
                AutopilotPaths.MigrationReportFile,
                BuildMarkdownReport(candidates, false, conflict),
                true);

            if (result.Failed == 0 && !result.Conflict && result.AwaitingConfirmation == 0)
            {
                JObject completed = new JObject
                {
                    ["version"] = 1,
                    ["migration"] = MigrationVersion,
                    ["completedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    ["sourceManifest"] = BuildManifest(candidates)
                };
                WriteJsonAtomic(AutopilotPaths.MigrationCompletedFile, completed);
                result.Completed = true;
                result.CanInitializeDefaults = true;
            }
            return result;
        }

        private static bool HasValidCompletionMarker()
        {
            try
            {
                if (!File.Exists(AutopilotPaths.MigrationCompletedFile)) return false;
                JObject root = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationCompletedFile));
                return root.Value<int?>("version") == 1
                    && string.Equals(root.Value<string>("migration"), MigrationVersion, StringComparison.Ordinal)
                    && root.Value<bool?>("verified") != false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Explicit recovery action. It approves only the exact hashes visible in the current
        /// dry-run; a later source change requires a new confirmation.
        /// </summary>
        public static AutopilotConfigMigrationResult ApprovePendingMigration()
        {
            List<Candidate> candidates = BuildCandidates();
            Analyze(candidates);
            JArray hashes = new JArray();
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (item.RequiresApproval && !string.IsNullOrEmpty(item.Sha256))
                {
                    hashes.Add(item.Sha256);
                }
            }
            JObject approval = new JObject
            {
                ["version"] = 1,
                ["migration"] = MigrationVersion,
                ["approved"] = true,
                ["approvedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["approvedHashes"] = hashes
            };
            WriteJsonAtomic(AutopilotPaths.MigrationApprovalFile, approval);
            return RunStartupMigration();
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
                "ed4b9f9a9ca9e0579a4248f9c2a50866d99df377df1c601ea31322a3a3ae2929");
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
            Add(result, known, "test matrix", AutopilotPaths.LegacyTestMatrixFile, null,
                "Config/state/test_matrix.json", AutopilotConfigKind.State, CandidateMode.HistoryArchive,
                "d6fb804e0a36145c597f14e259741a0b7bfe367ee2c2addf82e11cb6021be94b");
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
                    continue;
                }
                try
                {
                    FileInfo info = new FileInfo(item.Source);
                    item.Length = info.Length;
                    item.LastWriteTimeUtc = info.LastWriteTimeUtc;
                    item.Sha256 = AutopilotConfigRepository.ComputeFileSha256(item.Source);
                    item.BackupPath = Path.Combine(AutopilotPaths.LegacyBackupDirectory, item.BackupRelativePath);
                    item.PreparedContent = PrepareContent(item);
                    item.Valid = ValidatePrepared(item, out item.Detail);

                    if (!item.Valid && item.Kind != AutopilotConfigKind.Text)
                    {
                        item.Classification = "malformed-or-unsupported";
                        item.PlannedAction = "backup only; fail closed";
                        continue;
                    }

                    bool exactPublished = !string.IsNullOrEmpty(item.KnownPublishedSha256)
                        && item.Sha256.Equals(item.KnownPublishedSha256, StringComparison.OrdinalIgnoreCase);
                    switch (item.Mode)
                    {
                        case CandidateMode.Retired:
                            item.Classification = "retired";
                            item.PlannedAction = "backup only; never activate";
                            break;
                        case CandidateMode.HistoryArchive:
                            item.Classification = "legacy-test-history";
                            item.Target = Path.Combine(AutopilotPaths.ValidationHistoryDirectory,
                                "test_matrix.legacy-" + ShortHash(item.Sha256) + ".json");
                            item.PlannedAction = "backup and history archive; never count as current pass";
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
                }
                catch (Exception exception)
                {
                    item.Valid = false;
                    item.Classification = "inspection-failed";
                    item.PlannedAction = "skip; fail closed";
                    item.Detail = exception.Message;
                }
            }
        }

        private static string PrepareContent(Candidate item)
        {
            if (item.Kind == AutopilotConfigKind.Text) return null;
            string source = File.ReadAllText(item.Source);
            if (item.Kind == AutopilotConfigKind.State) return source;
            JObject root = JObject.Parse(source);
            if (item.Kind == AutopilotConfigKind.Rule)
            {
                RemoveLegacyRuleFields(root["rules"] as JArray);
                RemoveLegacyRuleFields(root["deny"] as JArray);
            }
            else if (item.Kind == AutopilotConfigKind.AutomationSettings)
            {
                RemovePropertiesRecursively(root, "IsEmpty");
                JObject notes = FindObject(root, "NotesSafety");
                if (notes != null)
                {
                    SetCaseInsensitive(notes, "ProtectedStorage", false);
                    SetCaseInsensitive(notes, "AutoRecordProtectedStorage", false);
                    SetCaseInsensitive(notes, "ProtectedStorageRadius", 0);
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

        private static HashSet<string> ReadApprovedHashes()
        {
            HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(AutopilotPaths.MigrationApprovalFile)) return result;
                JObject root = JObject.Parse(File.ReadAllText(AutopilotPaths.MigrationApprovalFile));
                if (root.Value<bool?>("approved") != true) return result;
                JArray hashes = root["approvedHashes"] as JArray;
                if (hashes == null) return result;
                for (int i = 0; i < hashes.Count; i++)
                {
                    string hash = hashes[i].ToString();
                    if (!string.IsNullOrWhiteSpace(hash)) result.Add(hash.Trim());
                }
            }
            catch
            {
            }
            return result;
        }

        private static bool HasActiveTargetConflict(List<Candidate> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if ((item.Mode == CandidateMode.ActiveJson || item.Mode == CandidateMode.PackagedTemplate)
                    && !string.IsNullOrEmpty(item.Target)
                    && File.Exists(item.Target))
                {
                    return true;
                }
            }
            return false;
        }

        private static AutopilotConfigMigrationResult Apply(List<Candidate> candidates, bool conflict)
        {
            AutopilotConfigMigrationResult result = new AutopilotConfigMigrationResult
            {
                Conflict = conflict,
                CanInitializeDefaults = false
            };

            // Phase 1: every source is backed up and hash-verified before any active target write.
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source))
                {
                    result.Skipped++;
                    item.FinalAction = "source absent";
                    continue;
                }
                result.Inspected++;
                try
                {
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
                }
                catch (Exception exception)
                {
                    result.Failed++;
                    item.FinalAction = "backup failed: " + exception.Message;
                }
            }
            WriteJsonAtomic(Path.Combine(AutopilotPaths.LegacyBackupDirectory, "manifest.json"),
                new JObject { ["version"] = 1, ["files"] = BuildManifest(candidates) });

            if (result.Failed > 0 || conflict)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (string.IsNullOrEmpty(candidates[i].FinalAction))
                    {
                        candidates[i].FinalAction = conflict
                            ? "backed up; active target conflict, no migration writes"
                            : "backed up; another backup failed, no migration writes";
                    }
                }
                return result;
            }

            // Phase 2: archive-only copies and approved active transforms.
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                if (!File.Exists(item.Source) || !string.IsNullOrEmpty(item.FinalAction)) continue;
                try
                {
                    if (!item.Valid)
                    {
                        result.Failed++;
                        item.FinalAction = "backed up; invalid source kept inactive";
                        continue;
                    }
                    if (item.RequiresApproval && !item.Approved)
                    {
                        result.AwaitingConfirmation++;
                        item.FinalAction = "backed up; awaiting exact-hash confirmation";
                        continue;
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
                    if (File.Exists(item.Target))
                    {
                        result.Failed++;
                        item.FinalAction = "target appeared during migration; not overwritten";
                        continue;
                    }

                    if (item.Mode == CandidateMode.ActiveJson)
                    {
                        bool written;
                        string error;
                        if (!AutopilotConfigRepository.TryWriteValidatedJson(
                            item.Target, item.PreparedContent, item.Kind, false, out written, out error)
                            || !written)
                        {
                            throw new InvalidOperationException(error ?? "active target was not written");
                        }
                    }
                    else
                    {
                        AutopilotConfigRepository.CopyFileVerified(item.Source, item.Target, false);
                    }
                    result.Migrated++;
                    item.FinalAction = "migrated; legacy source retained";
                }
                catch (Exception exception)
                {
                    result.Failed++;
                    item.FinalAction = "migration failed: " + exception.Message;
                }
            }
            return result;
        }

        private static JObject BuildReport(List<Candidate> candidates, bool dryRun, bool conflict)
        {
            return new JObject
            {
                ["version"] = 1,
                ["migration"] = MigrationVersion,
                ["mode"] = dryRun ? "dry-run" : "post-apply",
                ["generatedAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["activeTargetConflict"] = conflict,
                ["files"] = BuildManifest(candidates)
            };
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
                    ["backup"] = item.BackupPath,
                    ["length"] = item.Length,
                    ["lastWriteTimeUtc"] = item.LastWriteTimeUtc == DateTime.MinValue ? null : (JToken)item.LastWriteTimeUtc.ToString("o"),
                    ["sha256"] = item.Sha256,
                    ["classification"] = item.Classification,
                    ["valid"] = item.Valid,
                    ["requiresApproval"] = item.RequiresApproval,
                    ["approved"] = item.Approved,
                    ["plannedAction"] = item.PlannedAction,
                    ["finalAction"] = item.FinalAction,
                    ["detail"] = item.Detail
                });
            }
            return files;
        }

        private static string BuildMarkdownReport(List<Candidate> candidates, bool dryRun, bool conflict)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("# Qud Autopilot legacy migration v1");
            builder.AppendLine();
            builder.AppendLine("Mode: " + (dryRun ? "classification dry-run" : "post-apply"));
            builder.AppendLine("Active target conflict: " + conflict);
            builder.AppendLine("Legacy sources are never deleted; every source is backed up before active writes.");
            builder.AppendLine();
            builder.AppendLine("| File | SHA-256 | Classification | Approval | Planned | Result |");
            builder.AppendLine("|---|---|---|---|---|---|");
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate item = candidates[i];
                builder.Append("| ").Append(Escape(item.Source)).Append(" | ")
                    .Append(item.Sha256 ?? "-").Append(" | ")
                    .Append(Escape(item.Classification)).Append(" | ")
                    .Append(item.RequiresApproval ? (item.Approved ? "approved" : "required") : "not required").Append(" | ")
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
            if (item == null || item.Kind != AutopilotConfigKind.Rule || string.IsNullOrEmpty(item.Sha256))
            {
                return false;
            }
            string file = Path.GetFileName(item.Source);
            if (file.Equals("autoget.json", StringComparison.OrdinalIgnoreCase))
            {
                return item.Sha256.Equals("be9590db7a96388ed719187a75264e3bb10d617a27731adcf52a64adbf536ff9", StringComparison.OrdinalIgnoreCase);
            }
            if (file.Equals("disassemble.json", StringComparison.OrdinalIgnoreCase))
            {
                return item.Sha256.Equals("2644f9bc7ec2ab0beea606bb8bde2f9d5c6b9d0e418ce60192b1a05d1b0ed60d", StringComparison.OrdinalIgnoreCase);
            }
            if (file.Equals("sell.json", StringComparison.OrdinalIgnoreCase))
            {
                return item.Sha256.Equals("c5d9956e623326e7805823f36639c8949b8046df4eee511ff263c09d151be690", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private static JObject FindObject(JObject root, string name)
        {
            JProperty property = FindProperty(root, name);
            return property == null ? null : property.Value as JObject;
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

        private static void SetCaseInsensitive(JObject root, string name, JToken value)
        {
            JProperty property = FindProperty(root, name);
            if (property == null) root[name] = value;
            else property.Value = value;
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
