using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal sealed class AutopilotDisassemblyPolicyMigrationResult
    {
        public string ActiveProfile;
        public string SettingsSourceSha256;
        public string RulesSourceSha256;
        public readonly List<string> ImportedBlueprints = new List<string>();
        public readonly List<string> SkippedRuleIds = new List<string>();
        public bool SettingsChanged;
    }

    /// <summary>
    /// One-way compatibility bridge from the old general-purpose disassembly rule
    /// engine to the exact-blueprint product policy. It never edits the legacy rule
    /// file. Both inputs are copied byte-for-byte before an unambiguous exact rule is
    /// added to automation_settings.json. To roll back the imported allowlist,
    /// restore the content-addressed settings backup while retaining the valid
    /// completion marker; deleting the marker deliberately requests migration
    /// again on the next load.
    /// </summary>
    internal static class AutopilotDisassemblyPolicyMigration
    {
        public static bool TryPrepare(
            AutopilotConfigSnapshot settingsSnapshot,
            AutopilotAutomationSettingsFile settings,
            out AutopilotDisassemblyPolicyMigrationResult result,
            out string error)
        {
            result = null;
            error = null;
            try
            {
                if (File.Exists(AutopilotPaths.DisassemblyPolicyMigrationFile))
                {
                    return ValidateCompletionRecord(out error);
                }
                if (settingsSnapshot == null
                    || settings == null
                    || settings.Disassemble == null
                    || settings.Disassemble.Whitelist == null
                    || string.IsNullOrEmpty(settingsSnapshot.Path)
                    || string.IsNullOrEmpty(settingsSnapshot.Sha256))
                {
                    error = "The exact automation-settings source snapshot is unavailable.";
                    return false;
                }
                if (!AutopilotConfigMigration.CanWriteActiveFile(settingsSnapshot.Path))
                {
                    error = "Automation settings are withheld by legacy migration review.";
                    return false;
                }

                VerifyCurrentSha(settingsSnapshot.Path, settingsSnapshot.Sha256, "automation settings");
                BackupExact(
                    settingsSnapshot.Path,
                    settingsSnapshot.Sha256,
                    "automation-settings-v" + settings.Version + "-" + settingsSnapshot.Sha256 + ".json");

                string profile;
                string profileError;
                if (!AutopilotProfile.TryGetActiveName(out profile, out profileError))
                {
                    error = "Active profile is unavailable: " + profileError;
                    return false;
                }

                result = new AutopilotDisassemblyPolicyMigrationResult
                {
                    ActiveProfile = profile,
                    SettingsSourceSha256 = settingsSnapshot.Sha256
                };

                AutopilotConfigSnapshot rulesSnapshot;
                string rulesError;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    AutopilotPaths.DisassembleRulesFile,
                    AutopilotConfigKind.Rule,
                    out rulesSnapshot,
                    out rulesError);
                if (status == AutopilotConfigReadStatus.Valid && rulesSnapshot != null)
                {
                    VerifyCurrentSha(rulesSnapshot.Path, rulesSnapshot.Sha256, "disassembly rules");
                    BackupExact(
                        rulesSnapshot.Path,
                        rulesSnapshot.Sha256,
                        "disassemble-v1-" + rulesSnapshot.Sha256 + ".json");
                    result.RulesSourceSha256 = rulesSnapshot.Sha256;
                    CollectExactRules(rulesSnapshot.Content, profile, settings, result);
                }
                else
                {
                    result = null;
                    error = "Disassembly rules are unavailable; migration was not marked complete: "
                        + (rulesError ?? "unknown error");
                    return false;
                }

                VerifyCurrentSha(settingsSnapshot.Path, settingsSnapshot.Sha256, "automation settings");
                if (!string.IsNullOrEmpty(result.RulesSourceSha256))
                {
                    VerifyCurrentSha(
                        AutopilotPaths.DisassembleRulesFile,
                        result.RulesSourceSha256,
                        "disassembly rules");
                }
                ApplyCollectedRules(settings, result);
                return true;
            }
            catch (Exception exception)
            {
                result = null;
                error = exception.Message;
                return false;
            }
        }

        public static void Complete(
            AutopilotDisassemblyPolicyMigrationResult result,
            string committedSettingsSha256)
        {
            if (result == null || File.Exists(AutopilotPaths.DisassemblyPolicyMigrationFile))
            {
                return;
            }

            JObject record = new JObject
            {
                ["version"] = 1,
                ["createdBy"] = "Qud Autopilot",
                ["createdAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["activeProfile"] = result.ActiveProfile ?? string.Empty,
                ["settingsSourceSha256"] = result.SettingsSourceSha256 ?? string.Empty,
                ["settingsCommittedSha256"] = committedSettingsSha256 ?? string.Empty,
                ["rulesSourceSha256"] = result.RulesSourceSha256 ?? string.Empty,
                ["settingsChanged"] = result.SettingsChanged,
                ["importedBlueprints"] = new JArray(result.ImportedBlueprints),
                ["skippedRuleIds"] = new JArray(result.SkippedRuleIds),
                ["note"] = "Only enabled, active-profile, exact-blueprint-only rules were imported. Legacy rule bytes and legacy settings fields remain available in the content-addressed backup."
            };

            bool written;
            string error;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                AutopilotPaths.DisassemblyPolicyMigrationFile,
                record.ToString(Formatting.Indented) + Environment.NewLine,
                AutopilotConfigKind.State,
                false,
                out written,
                out error))
            {
                throw new InvalidOperationException(
                    "Could not record the completed disassembly-policy migration: " + error);
            }
        }

        private static void CollectExactRules(
            string content,
            string activeProfile,
            AutopilotAutomationSettingsFile settings,
            AutopilotDisassemblyPolicyMigrationResult result)
        {
            AutopilotRuleFile file = JsonConvert.DeserializeObject<AutopilotRuleFile>(content);
            if (file == null || !file.Enabled || file.Rules == null)
            {
                return;
            }

            HashSet<string> blueprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> existing = settings.Disassemble.Whitelist.Blueprint;
            if (existing == null)
            {
                existing = new List<string>();
                settings.Disassemble.Whitelist.Blueprint = existing;
            }
            for (int i = 0; i < existing.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(existing[i]))
                {
                    blueprints.Add(existing[i].Trim());
                }
            }

            for (int i = 0; i < file.Rules.Count; i++)
            {
                AutopilotRuleDefinition rule = file.Rules[i];
                if (rule == null
                    || !rule.Enabled
                    || !string.Equals(rule.Action, "disassemble", StringComparison.OrdinalIgnoreCase)
                    || !AllowsProfile(rule.Profiles, activeProfile))
                {
                    continue;
                }
                if (!IsExactBlueprintOnly(rule))
                {
                    result.SkippedRuleIds.Add(string.IsNullOrWhiteSpace(rule.Id) ? "<unnamed>" : rule.Id);
                    continue;
                }

                for (int j = 0; j < rule.Match.BlueprintEquals.Count; j++)
                {
                    string blueprint = rule.Match.BlueprintEquals[j];
                    if (string.IsNullOrWhiteSpace(blueprint))
                    {
                        continue;
                    }
                    blueprint = blueprint.Trim();
                    if (blueprints.Add(blueprint))
                    {
                        result.ImportedBlueprints.Add(blueprint);
                    }
                }
            }
        }

        private static void ApplyCollectedRules(
            AutopilotAutomationSettingsFile settings,
            AutopilotDisassemblyPolicyMigrationResult result)
        {
            if (settings == null
                || settings.Disassemble == null
                || settings.Disassemble.Whitelist == null
                || result == null
                || result.ImportedBlueprints.Count == 0)
            {
                return;
            }

            List<string> existing = settings.Disassemble.Whitelist.Blueprint;
            if (existing == null)
            {
                existing = new List<string>();
                settings.Disassemble.Whitelist.Blueprint = existing;
            }
            for (int i = 0; i < result.ImportedBlueprints.Count; i++)
            {
                existing.Add(result.ImportedBlueprints[i]);
            }
            result.SettingsChanged = true;
        }

        private static bool IsExactBlueprintOnly(AutopilotRuleDefinition rule)
        {
            AutopilotRuleMatch match = rule == null ? null : rule.Match;
            return match != null
                && HasText(match.BlueprintEquals)
                && !HasText(match.BlueprintContains)
                && !HasText(match.BlueprintFuzzy)
                && !HasText(match.NameContains)
                && !HasText(match.NameFuzzy)
                && !HasText(match.TextFuzzy)
                && !HasText(match.PartsAny)
                && !HasText(match.TagsOrPropertiesAny)
                && !HasText(match.BitsAny)
                && !HasText(match.BitsAll)
                && !HasText(rule.RequireBitsAny)
                && !HasText(rule.RequireBitsAll)
                && !IsConstraint(match.MinTier)
                && !IsConstraint(match.MaxTier)
                && !IsConstraint(match.MaxHighestBitTier)
                && !IsConstraint(match.FuzzyMaxDistance);
        }

        private static bool AllowsProfile(List<string> profiles, string activeProfile)
        {
            if (profiles == null || profiles.Count == 0)
            {
                return true;
            }
            for (int i = 0; i < profiles.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(profiles[i])
                    && profiles[i].Trim().Equals(activeProfile, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasText(List<string> values)
        {
            if (values == null)
            {
                return false;
            }
            for (int i = 0; i < values.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(values[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsConstraint(int? value)
        {
            return value.HasValue && value.Value >= 0;
        }

        private static bool ValidateCompletionRecord(out string error)
        {
            error = null;
            try
            {
                AutopilotConfigSnapshot snapshot;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    AutopilotPaths.DisassemblyPolicyMigrationFile,
                    AutopilotConfigKind.State,
                    out snapshot,
                    out error);
                if (status != AutopilotConfigReadStatus.Valid || snapshot == null)
                {
                    error = "Disassembly migration completion record is invalid: "
                        + (error ?? "unknown error");
                    return false;
                }

                JObject record = JObject.Parse(snapshot.Content);
                int version = record.Value<int?>("version") ?? -1;
                string committed = (string)record["settingsCommittedSha256"];
                if (version != 1 || string.IsNullOrWhiteSpace(committed))
                {
                    error = "Disassembly migration completion record is incomplete or unsupported.";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                error = "Disassembly migration completion record could not be verified: "
                    + exception.Message;
                return false;
            }
        }

        private static void BackupExact(string source, string sha256, string fileName)
        {
            Directory.CreateDirectory(AutopilotPaths.DisassemblyPolicyBackupDirectory);
            string backup = Path.Combine(AutopilotPaths.DisassemblyPolicyBackupDirectory, fileName);
            if (!File.Exists(backup))
            {
                AutopilotConfigRepository.CopyFileVerified(source, backup, false);
            }
            string backupSha = AutopilotConfigRepository.ComputeFileSha256(backup);
            if (!backupSha.Equals(sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Disassembly migration backup hash mismatch: " + backup);
            }
        }

        private static void VerifyCurrentSha(string path, string expected, string label)
        {
            string actual = AutopilotConfigRepository.ComputeFileSha256(path);
            if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(label + " changed during disassembly-policy migration.");
            }
        }
    }
}
