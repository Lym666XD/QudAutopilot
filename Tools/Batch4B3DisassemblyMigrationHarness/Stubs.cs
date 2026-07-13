using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace QudAutopilot
{
    internal static class AutopilotPaths
    {
        private static string _runtimeDirectory;

        public static void Configure(string runtimeDirectory)
        {
            _runtimeDirectory = Path.GetFullPath(runtimeDirectory);
        }

        public static string RulesDirectory => Path.Combine(_runtimeDirectory, "rules");
        public static string StateDirectory => Path.Combine(_runtimeDirectory, "state");
        public static string BackupsDirectory => Path.Combine(_runtimeDirectory, "backups");
        public static string MigrationDirectory => Path.Combine(_runtimeDirectory, "migration");
        public static string LastKnownGoodDirectory => Path.Combine(BackupsDirectory, "last-known-good");
        public static string DisassemblyPolicyBackupDirectory => Path.Combine(BackupsDirectory, "disassembly-policy-v1");
        public static string DisassemblyPolicyMigrationFile => Path.Combine(MigrationDirectory, "disassembly-policy-v1.json");
        public static string DisassembleRulesFile => Path.Combine(RulesDirectory, "disassemble.json");
        public static string AutomationSettingsFile => Path.Combine(StateDirectory, "automation_settings.json");

        public static string GetLastKnownGoodFile(string activePath)
        {
            string relative = Path.GetFileName(activePath ?? string.Empty);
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
    }

    internal static class AutopilotConfigMigration
    {
        public static bool CanWrite = true;

        public static bool CanWriteActiveFile(string path)
        {
            return CanWrite;
        }
    }

    internal static class AutopilotProfile
    {
        public static string ActiveName = "default";

        public static bool TryGetActiveName(out string profileName, out string error)
        {
            profileName = ActiveName;
            error = null;
            return !string.IsNullOrWhiteSpace(profileName);
        }
    }

    internal sealed class AutopilotAutomationSettingsFile
    {
        public int Version { get; set; } = 3;
        public AutopilotDisassembleAutomationSettings Disassemble { get; set; } = new AutopilotDisassembleAutomationSettings();

        [JsonIgnore]
        public string SourceSha256 { get; set; }
    }

    internal sealed class AutopilotDisassembleAutomationSettings
    {
        public AutopilotSimpleWhitelist Whitelist { get; set; } = new AutopilotSimpleWhitelist();
    }

    internal sealed class AutopilotSimpleWhitelist
    {
        public List<string> Blueprint { get; set; } = new List<string>();
    }

    internal sealed class AutopilotRuleFile
    {
        public int Version { get; set; } = 1;
        public bool Enabled { get; set; } = true;
        public string Notes { get; set; }
        public List<AutopilotRuleDefinition> Rules { get; set; } = new List<AutopilotRuleDefinition>();
        public List<AutopilotRuleDefinition> Deny { get; set; } = new List<AutopilotRuleDefinition>();
    }

    internal sealed class AutopilotRuleDefinition
    {
        public string Id { get; set; } = "unnamed";
        public bool Enabled { get; set; } = true;
        public string Action { get; set; } = "disassemble";
        public List<string> Profiles { get; set; } = new List<string>();
        public AutopilotRuleMatch Match { get; set; } = new AutopilotRuleMatch();
        public List<string> RequireBitsAny { get; set; } = new List<string>();
        public List<string> RequireBitsAll { get; set; } = new List<string>();
    }

    internal sealed class AutopilotRuleMatch
    {
        public List<string> BlueprintEquals { get; set; } = new List<string>();
        public List<string> BlueprintContains { get; set; } = new List<string>();
        public List<string> BlueprintFuzzy { get; set; } = new List<string>();
        public List<string> NameContains { get; set; } = new List<string>();
        public List<string> NameFuzzy { get; set; } = new List<string>();
        public List<string> TextFuzzy { get; set; } = new List<string>();
        public List<string> PartsAny { get; set; } = new List<string>();
        public List<string> TagsOrPropertiesAny { get; set; } = new List<string>();
        public List<string> BitsAny { get; set; } = new List<string>();
        public List<string> BitsAll { get; set; } = new List<string>();
        public int? MinTier { get; set; }
        public int? MaxTier { get; set; }
        public int? MaxHighestBitTier { get; set; }
        public int? FuzzyMaxDistance { get; set; }
    }
}
