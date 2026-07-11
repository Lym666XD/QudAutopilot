using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace QudAutopilot
{
    internal sealed class AutopilotRuleFile
    {
        public int Version { get; set; }
        public bool Enabled { get; set; } = true;
        public string Notes { get; set; }
        public List<AutopilotRuleDefinition> Rules { get; set; } = new List<AutopilotRuleDefinition>();
        public List<AutopilotRuleDefinition> Deny { get; set; } = new List<AutopilotRuleDefinition>();
    }

    internal sealed class AutopilotRuleDefinition
    {
        public string Id { get; set; } = "unnamed";
        public bool Enabled { get; set; } = true;
        public string Action { get; set; }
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

    internal static class AutopilotRuleLoader
    {
        public static List<AutopilotItemRule> LoadRules(string path, string actionFilter)
        {
            return LoadRuleSet(path, actionFilter, useDeny: false);
        }

        public static List<AutopilotItemRule> LoadDenyRules(string path, string actionFilter)
        {
            return LoadRuleSet(path, actionFilter, useDeny: true);
        }

        private static List<AutopilotItemRule> LoadRuleSet(string path, string actionFilter, bool useDeny)
        {
            if (string.IsNullOrWhiteSpace(actionFilter))
            {
                AutopilotLog.Warn("Rule safe-pause rejected load without an exact action filter: " + path);
                return new List<AutopilotItemRule>();
            }

            if (!File.Exists(path))
            {
                AutopilotLog.Warn("Rule file missing: " + path);
                return new List<AutopilotItemRule>();
            }

            try
            {
                string json = File.ReadAllText(path);
                AutopilotRuleFile file = JsonConvert.DeserializeObject<AutopilotRuleFile>(json);
                if (file == null)
                {
                    AutopilotLog.Warn("Rule file parsed to null: " + path);
                    return new List<AutopilotItemRule>();
                }

                if (!file.Enabled)
                {
                    AutopilotLog.Info("Rule file disabled: " + path);
                    return new List<AutopilotItemRule>();
                }

                List<AutopilotItemRule> result = new List<AutopilotItemRule>();
                List<AutopilotRuleDefinition> definitions = useDeny ? file.Deny : file.Rules;
                if (definitions == null)
                {
                    return result;
                }

                for (int i = 0; i < definitions.Count; i++)
                {
                    AutopilotRuleDefinition definition = definitions[i];
                    if (definition == null)
                    {
                        continue;
                    }

                    if (!definition.Enabled)
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(definition.Action))
                    {
                        WarnRejectedRule(path, actionFilter, useDeny, i, definition, "missing action");
                        continue;
                    }

                    if (!definition.Action.Equals(actionFilter, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!HasEffectiveMatchConstraint(definition))
                    {
                        WarnRejectedRule(path, actionFilter, useDeny, i, definition, "no effective item match constraint");
                        continue;
                    }

                    if (!AutopilotProfile.RuleAllowsActiveProfile(definition.Profiles))
                    {
                        continue;
                    }

                    result.Add(ToRuntimeRule(definition));
                }

                AutopilotLog.Info("Loaded " + result.Count + " " + (useDeny ? "deny " : string.Empty) + "rule(s) from " + path + " for profile " + AutopilotProfile.ActiveName);
                return result;
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Failed to load rules from " + path, exception);
                return new List<AutopilotItemRule>();
            }
        }

        private static void WarnRejectedRule(
            string path,
            string expectedAction,
            bool useDeny,
            int index,
            AutopilotRuleDefinition definition,
            string reason)
        {
            string id = definition == null || string.IsNullOrWhiteSpace(definition.Id)
                ? "<missing id>"
                : definition.Id;
            string setName = useDeny ? "deny" : "allow";
            AutopilotLog.Warn(
                "Rule safe-pause rejected enabled " + setName + " rule '" + id + "' at index " + index
                + " from " + path + ": " + reason + "; expected exact action '" + expectedAction + "'.");
        }

        private static bool HasEffectiveMatchConstraint(AutopilotRuleDefinition definition)
        {
            if (definition == null)
            {
                return false;
            }

            AutopilotRuleMatch match = definition.Match;
            if (match != null)
            {
                if (HasNonBlankValue(match.BlueprintEquals)
                    || HasNonBlankValue(match.BlueprintContains)
                    || HasNonBlankValue(match.BlueprintFuzzy)
                    || HasNonBlankValue(match.NameContains)
                    || HasNonBlankValue(match.NameFuzzy)
                    || HasNonBlankValue(match.TextFuzzy)
                    || HasNonBlankValue(match.PartsAny)
                    || HasNonBlankValue(match.TagsOrPropertiesAny)
                    || HasBitValue(match.BitsAny)
                    || HasBitValue(match.BitsAll)
                    || IsNonNegative(match.MinTier)
                    || IsNonNegative(match.MaxTier)
                    || IsNonNegative(match.MaxHighestBitTier))
                {
                    return true;
                }
            }

            return HasBitValue(definition.RequireBitsAny) || HasBitValue(definition.RequireBitsAll);
        }

        private static bool HasNonBlankValue(List<string> values)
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

        private static bool HasBitValue(List<string> values)
        {
            if (values == null)
            {
                return false;
            }

            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i];
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }

                for (int j = 0; j < value.Length; j++)
                {
                    if (!char.IsWhiteSpace(value[j]) && value[j] != ',')
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsNonNegative(int? value)
        {
            return value.HasValue && value.Value >= 0;
        }

        private static AutopilotItemRule ToRuntimeRule(AutopilotRuleDefinition definition)
        {
            AutopilotRuleMatch match = definition.Match ?? new AutopilotRuleMatch();
            AutopilotItemRule rule = new AutopilotItemRule
            {
                Id = string.IsNullOrEmpty(definition.Id) ? "unnamed" : definition.Id,
                Enabled = definition.Enabled,
                MinTier = match.MinTier ?? -1,
                MaxTier = match.MaxTier ?? -1,
                MaxHighestBitTier = match.MaxHighestBitTier ?? -1,
                FuzzyMaxDistance = match.FuzzyMaxDistance ?? -1
            };

            AddAll(rule.BlueprintEquals, match.BlueprintEquals);
            AddAll(rule.BlueprintContains, match.BlueprintContains);
            AddAll(rule.BlueprintFuzzy, match.BlueprintFuzzy);
            AddAll(rule.NameContains, match.NameContains);
            AddAll(rule.NameFuzzy, match.NameFuzzy);
            AddAll(rule.TextFuzzy, match.TextFuzzy);
            AddAll(rule.PartsAny, match.PartsAny);
            AddAll(rule.TagsOrPropertiesAny, match.TagsOrPropertiesAny);
            AddChars(rule.BitsAny, match.BitsAny);
            AddChars(rule.BitsAny, definition.RequireBitsAny);
            AddChars(rule.BitsAll, match.BitsAll);
            AddChars(rule.BitsAll, definition.RequireBitsAll);

            return rule;
        }

        private static void AddAll(List<string> target, List<string> source)
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrEmpty(source[i]))
                {
                    target.Add(source[i]);
                }
            }
        }

        private static void AddChars(List<char> target, List<string> source)
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                string text = source[i];
                if (string.IsNullOrEmpty(text))
                {
                    continue;
                }

                for (int j = 0; j < text.Length; j++)
                {
                    if (!char.IsWhiteSpace(text[j]) && text[j] != ',')
                    {
                        target.Add(text[j]);
                    }
                }
            }
        }
    }
}
