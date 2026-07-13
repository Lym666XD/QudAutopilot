using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal static class DisassemblyMigrationProgram
    {
        private const int ExpectedAssertions = 19;
        private static int _passed;
        private static string _testRoot;

        private static int Main()
        {
            try
            {
                _testRoot = Path.Combine(
                    Path.GetTempPath(),
                    "qud-autopilot-disassembly-migration-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_testRoot);
                try
                {
                    TestSelectiveImportAndOneShotMarker();
                    TestInvalidRulesNeverWriteCompletionMarker();
                }
                finally
                {
                    TryDeleteTree(_testRoot);
                }

                if (_passed != ExpectedAssertions)
                {
                    throw new InvalidOperationException(
                        "Expected " + ExpectedAssertions + " assertions, but executed " + _passed + ".");
                }
                Console.WriteLine("Batch 4B-3 disassembly migration harness: "
                    + _passed + "/" + ExpectedAssertions + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    "Batch 4B-3 disassembly migration harness failed after "
                    + _passed + " passed assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestSelectiveImportAndOneShotMarker()
        {
            string runtime = Path.Combine(_testRoot, "selective-import");
            AutopilotPaths.Configure(runtime);
            AutopilotProfile.ActiveName = "DEFAULT";
            AutopilotConfigMigration.CanWrite = true;
            Directory.CreateDirectory(AutopilotPaths.RulesDirectory);
            Directory.CreateDirectory(AutopilotPaths.StateDirectory);

            AutopilotAutomationSettingsFile settings = new AutopilotAutomationSettingsFile();
            settings.Disassemble.Whitelist.Blueprint.Add("Already Allowed");
            string originalSettings = "{\n  \"version\": 3,\n  \"source\": \"test bytes\"\n}\n";
            File.WriteAllText(AutopilotPaths.AutomationSettingsFile, originalSettings);
            AutopilotConfigSnapshot settingsSnapshot = Snapshot(AutopilotPaths.AutomationSettingsFile);

            AutopilotRuleFile rules = new AutopilotRuleFile();
            rules.Rules.Add(Exact("exact-current", "Desert Rifle", true, "default"));
            rules.Rules.Add(Exact("exact-unscoped", "Scrap Electronics", true));
            rules.Rules.Add(Exact("disabled", "Disabled Item", false, "default"));
            rules.Rules.Add(Exact("other-profile", "Other Profile Item", true, "tinker"));

            AutopilotRuleDefinition broad = Exact("broad", "Broad Item", true, "default");
            broad.Match.NameContains.Add("rifle");
            rules.Rules.Add(broad);

            AutopilotRuleDefinition bitConstrained = Exact("bit-constrained", "Bit Item", true, "default");
            bitConstrained.RequireBitsAny.Add("A");
            rules.Rules.Add(bitConstrained);

            string originalRules = JsonConvert.SerializeObject(rules, Formatting.Indented) + Environment.NewLine;
            File.WriteAllText(AutopilotPaths.DisassembleRulesFile, originalRules);
            string rulesSha = Hash(AutopilotPaths.DisassembleRulesFile);

            AutopilotDisassemblyPolicyMigrationResult result;
            string error;
            Check(AutopilotDisassemblyPolicyMigration.TryPrepare(
                    settingsSnapshot,
                    settings,
                    out result,
                    out error),
                "valid inputs prepare the migration: " + error);
            Check(result != null && result.SettingsChanged,
                "selective exact rules produce a settings change");
            Check(result.ImportedBlueprints.SequenceEqual(
                    new[] { "Desert Rifle", "Scrap Electronics" },
                    StringComparer.OrdinalIgnoreCase),
                "only enabled, current-profile or unscoped exact rules are imported");
            Check(settings.Disassemble.Whitelist.Blueprint.Contains("Already Allowed")
                && settings.Disassemble.Whitelist.Blueprint.Contains("Desert Rifle")
                && settings.Disassemble.Whitelist.Blueprint.Contains("Scrap Electronics"),
                "imports append to the existing exact-blueprint policy");
            Check(!settings.Disassemble.Whitelist.Blueprint.Contains("Disabled Item")
                && !settings.Disassemble.Whitelist.Blueprint.Contains("Other Profile Item")
                && !settings.Disassemble.Whitelist.Blueprint.Contains("Broad Item")
                && !settings.Disassemble.Whitelist.Blueprint.Contains("Bit Item"),
                "disabled, wrong-profile, and broader rules remain inactive");
            Check(result.SkippedRuleIds.Contains("broad")
                && result.SkippedRuleIds.Contains("bit-constrained"),
                "active non-exact rules are recorded as skipped for review");
            Check(File.ReadAllText(AutopilotPaths.AutomationSettingsFile) == originalSettings
                && File.ReadAllText(AutopilotPaths.DisassembleRulesFile) == originalRules,
                "prepare never edits either source file");

            string settingsBackup = FindBackupByHash(settingsSnapshot.Sha256);
            string rulesBackup = FindBackupByHash(rulesSha);
            Check(settingsBackup != null && File.ReadAllText(settingsBackup) == originalSettings,
                "automation settings receive an exact content-addressed backup");
            Check(rulesBackup != null && File.ReadAllText(rulesBackup) == originalRules,
                "legacy disassembly rules receive an exact content-addressed backup");

            string committed = JsonConvert.SerializeObject(settings, Formatting.Indented) + Environment.NewLine;
            File.WriteAllText(AutopilotPaths.AutomationSettingsFile, committed);
            string committedSha = Hash(AutopilotPaths.AutomationSettingsFile);
            AutopilotDisassemblyPolicyMigration.Complete(result, committedSha);
            Check(File.Exists(AutopilotPaths.DisassemblyPolicyMigrationFile),
                "successful settings commit receives a completion marker");
            JObject marker = JObject.Parse(File.ReadAllText(AutopilotPaths.DisassemblyPolicyMigrationFile));
            Check(marker.Value<int>("version") == 1
                && marker.Value<string>("settingsCommittedSha256") == committedSha
                && marker.Value<string>("rulesSourceSha256") == rulesSha,
                "completion marker binds the source and committed generations");
            Check(((JArray)marker["importedBlueprints"]).Values<string>()
                    .SequenceEqual(new[] { "Desert Rifle", "Scrap Electronics" }),
                "completion marker records the exact imported blueprint set");

            rules.Rules.Add(Exact("later", "Laser Rifle", true, "default"));
            File.WriteAllText(
                AutopilotPaths.DisassembleRulesFile,
                JsonConvert.SerializeObject(rules, Formatting.Indented) + Environment.NewLine);
            AutopilotAutomationSettingsFile laterSettings = settings;
            AutopilotDisassemblyPolicyMigrationResult laterResult;
            Check(AutopilotDisassemblyPolicyMigration.TryPrepare(
                    Snapshot(AutopilotPaths.AutomationSettingsFile),
                    laterSettings,
                    out laterResult,
                    out error),
                "a valid completion marker makes rerun a successful no-op: " + error);
            Check(laterResult == null
                && !laterSettings.Disassemble.Whitelist.Blueprint.Contains("Laser Rifle"),
                "one-shot marker prevents later legacy rules from being re-imported");
            Check(Hash(settingsBackup) == settingsSnapshot.Sha256
                && Hash(rulesBackup) == rulesSha,
                "one-shot rerun leaves both exact backups unchanged");
        }

        private static void TestInvalidRulesNeverWriteCompletionMarker()
        {
            string runtime = Path.Combine(_testRoot, "invalid-rules");
            AutopilotPaths.Configure(runtime);
            AutopilotProfile.ActiveName = "default";
            AutopilotConfigMigration.CanWrite = true;
            Directory.CreateDirectory(AutopilotPaths.RulesDirectory);
            Directory.CreateDirectory(AutopilotPaths.StateDirectory);

            AutopilotAutomationSettingsFile settings = new AutopilotAutomationSettingsFile();
            File.WriteAllText(AutopilotPaths.AutomationSettingsFile, "{\"version\":3}\n");
            File.WriteAllText(AutopilotPaths.DisassembleRulesFile, "{ invalid rules");

            AutopilotDisassemblyPolicyMigrationResult result;
            string error;
            Check(!AutopilotDisassemblyPolicyMigration.TryPrepare(
                    Snapshot(AutopilotPaths.AutomationSettingsFile),
                    settings,
                    out result,
                    out error),
                "invalid rule bytes fail migration preparation");
            Check(result == null && !string.IsNullOrWhiteSpace(error),
                "invalid preparation returns no committable result");
            Check(settings.Disassemble.Whitelist.Blueprint.Count == 0,
                "invalid rules cannot mutate the exact blueprint policy");
            Check(!File.Exists(AutopilotPaths.DisassemblyPolicyMigrationFile),
                "invalid rules never create a completion marker");
        }

        private static AutopilotRuleDefinition Exact(
            string id,
            string blueprint,
            bool enabled,
            params string[] profiles)
        {
            AutopilotRuleDefinition rule = new AutopilotRuleDefinition
            {
                Id = id,
                Enabled = enabled,
                Action = "disassemble",
                Profiles = new List<string>(profiles ?? Array.Empty<string>())
            };
            rule.Match.BlueprintEquals.Add(blueprint);
            return rule;
        }

        private static AutopilotConfigSnapshot Snapshot(string path)
        {
            FileInfo info = new FileInfo(path);
            return new AutopilotConfigSnapshot(
                path,
                File.ReadAllText(path),
                Hash(path),
                info.LastWriteTimeUtc,
                info.Length,
                false);
        }

        private static string FindBackupByHash(string hash)
        {
            if (!Directory.Exists(AutopilotPaths.DisassemblyPolicyBackupDirectory))
            {
                return null;
            }
            return Directory.GetFiles(
                    AutopilotPaths.DisassemblyPolicyBackupDirectory,
                    "*",
                    SearchOption.AllDirectories)
                .FirstOrDefault(path => string.Equals(Hash(path), hash, StringComparison.OrdinalIgnoreCase));
        }

        private static string Hash(string path)
        {
            return AutopilotConfigRepository.ComputeFileSha256(path);
        }

        private static void Check(bool condition, string message)
        {
            _passed++;
            if (!condition)
            {
                throw new InvalidOperationException(
                    "Assertion " + _passed + " failed: " + message);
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
    }
}
