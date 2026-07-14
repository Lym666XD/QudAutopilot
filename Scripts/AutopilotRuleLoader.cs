using System;
using System.Collections.Generic;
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

    internal sealed class AutopilotLoadedRuleFile
    {
        private readonly AutopilotRuleFile _file;
        private readonly string _profileName;

        public readonly string Path;
        public readonly string Sha256;
        public readonly bool Enabled;

        public AutopilotLoadedRuleFile(
            string path,
            string sha256,
            AutopilotRuleFile file,
            string profileName)
        {
            Path = path;
            Sha256 = sha256;
            _file = file;
            _profileName = profileName;
            Enabled = file != null && file.Enabled;
        }

        public List<AutopilotItemRule> GetRules(string actionFilter, bool useDeny)
        {
            return AutopilotRuleLoader.Materialize(_file, Path, _profileName, actionFilter, useDeny);
        }
    }

    internal static class AutopilotRuleLoader
    {
        private static readonly object LoadedCacheGate = new object();
        private static readonly Dictionary<string, LoadedCacheEntry> LoadedCache =
            new Dictionary<string, LoadedCacheEntry>(StringComparer.OrdinalIgnoreCase);

        private sealed class LoadedCacheEntry
        {
            public readonly AutopilotConfigKind Kind;
            public readonly string Sha256;
            public readonly string ProfileName;
            public readonly AutopilotLoadedRuleFile Loaded;

            public LoadedCacheEntry(
                AutopilotConfigKind kind,
                string sha256,
                string profileName,
                AutopilotLoadedRuleFile loaded)
            {
                Kind = kind;
                Sha256 = sha256;
                ProfileName = profileName;
                Loaded = loaded;
            }
        }

        public static List<AutopilotItemRule> LoadRules(string path, string actionFilter)
        {
            return LoadRuleSetCompatibility(path, actionFilter, useDeny: false);
        }

        public static List<AutopilotItemRule> LoadDenyRules(string path, string actionFilter)
        {
            return LoadRuleSetCompatibility(path, actionFilter, useDeny: true);
        }

        public static bool TryLoadFile(string path, out AutopilotLoadedRuleFile loaded, out string error)
        {
            try
            {
                string profileName;
                if (!AutopilotProfile.TryGetActiveName(out profileName, out error))
                {
                    error = "Profile configuration invalid: " + error;
                    loaded = null;
                    return false;
                }
                return TryLoadFile(path, profileName, out loaded, out error);
            }
            catch (Exception exception)
            {
                loaded = null;
                error = exception.Message;
                return false;
            }
        }

        internal static bool TryLoadFile(
            string path,
            string profileName,
            out AutopilotLoadedRuleFile loaded,
            out string error)
        {
            loaded = null;
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(profileName))
                {
                    error = "Active profile snapshot is unavailable.";
                    return false;
                }

                AutopilotConfigSnapshot snapshot;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    path,
                    AutopilotConfigKind.Rule,
                    out snapshot,
                    out error);
                if (status != AutopilotConfigReadStatus.Valid)
                {
                    return false;
                }

                string cachePath = snapshot.Path ?? path;
                LoadedCacheEntry cached;
                lock (LoadedCacheGate)
                {
                    if (LoadedCache.TryGetValue(cachePath, out cached)
                        && cached.Kind == AutopilotConfigKind.Rule
                        && string.Equals(cached.Sha256, snapshot.Sha256, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(cached.ProfileName, profileName, StringComparison.OrdinalIgnoreCase))
                    {
                        loaded = cached.Loaded;
                        return true;
                    }
                }

                AutopilotRuleFile file = JsonConvert.DeserializeObject<AutopilotRuleFile>(snapshot.Content);
                if (file == null)
                {
                    error = "Validated rule file deserialized to null: " + path;
                    return false;
                }

                AutopilotLoadedRuleFile parsed = new AutopilotLoadedRuleFile(
                    cachePath,
                    snapshot.Sha256,
                    file,
                    profileName);
                lock (LoadedCacheGate)
                {
                    // Another caller may have published the same immutable generation while
                    // this caller was deserializing. Reuse it rather than replacing it and
                    // invalidating feature-local generation tokens unnecessarily.
                    if (LoadedCache.TryGetValue(cachePath, out cached)
                        && cached.Kind == AutopilotConfigKind.Rule
                        && string.Equals(cached.Sha256, snapshot.Sha256, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(cached.ProfileName, profileName, StringComparison.OrdinalIgnoreCase))
                    {
                        loaded = cached.Loaded;
                        return true;
                    }

                    LoadedCache[cachePath] = new LoadedCacheEntry(
                        AutopilotConfigKind.Rule,
                        snapshot.Sha256,
                        profileName,
                        parsed);
                    loaded = parsed;
                }
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        internal static void InvalidateAll()
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lock (LoadedCacheGate)
            {
                foreach (string path in LoadedCache.Keys)
                {
                    paths.Add(path);
                }
                LoadedCache.Clear();
            }

            // Explicit configuration reload must also bypass the repository's normal
            // timestamp/length fast path. This catches externally replaced files whose
            // metadata was deliberately preserved.
            try
            {
                paths.Add(AutopilotPaths.AutogetRulesFile);
                paths.Add(AutopilotPaths.DisassembleRulesFile);
                paths.Add(AutopilotPaths.SellRulesFile);
                paths.Add(AutopilotPaths.BuyRulesFile);
                paths.Add(AutopilotPaths.UnloadRulesFile);
                paths.Add(AutopilotPaths.ChargeRulesFile);
            }
            catch
            {
                // Cached absolute paths are still invalidated if no Local root is available.
            }

            foreach (string path in paths)
            {
                AutopilotConfigRepository.Invalidate(path);
            }
        }

        private static List<AutopilotItemRule> LoadRuleSetCompatibility(
            string path,
            string actionFilter,
            bool useDeny)
        {
            if (string.IsNullOrWhiteSpace(actionFilter))
            {
                AutopilotLog.Warn("Rule safe-pause rejected load without an exact action filter: " + path);
                return new List<AutopilotItemRule>();
            }
            AutopilotLoadedRuleFile loaded;
            string error;
            if (!TryLoadFile(path, out loaded, out error))
            {
                AutopilotLog.Warn("Rule configuration safe-paused: " + path + ": " + error);
                return new List<AutopilotItemRule>();
            }
            return loaded.GetRules(actionFilter, useDeny);
        }

        internal static List<AutopilotItemRule> Materialize(
            AutopilotRuleFile file,
            string path,
            string profileName,
            string actionFilter,
            bool useDeny)
        {
            List<AutopilotItemRule> result = new List<AutopilotItemRule>();
            if (file == null || !file.Enabled)
            {
                return result;
            }
            if (string.IsNullOrWhiteSpace(actionFilter))
            {
                return result;
            }

            List<AutopilotRuleDefinition> definitions = useDeny ? file.Deny : file.Rules;
            if (definitions == null)
            {
                return result;
            }
            for (int i = 0; i < definitions.Count; i++)
            {
                AutopilotRuleDefinition definition = definitions[i];
                if (definition == null || !definition.Enabled)
                {
                    continue;
                }
                if (string.IsNullOrWhiteSpace(definition.Action)
                    || !definition.Action.Equals(actionFilter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!HasEffectiveMatchConstraint(definition))
                {
                    WarnRejectedRule(path, actionFilter, useDeny, i, definition, "no effective item match constraint");
                    continue;
                }
                if (!RuleAllowsProfile(definition.Profiles, profileName))
                {
                    continue;
                }
                result.Add(ToRuntimeRule(definition));
            }
            AutopilotLog.Info("Loaded " + result.Count + " " + (useDeny ? "deny " : string.Empty)
                + "rule(s) from " + path + " for profile " + profileName + ".");
            return result;
        }

        private static bool RuleAllowsProfile(List<string> profiles, string activeProfile)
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
