using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotItemRule
    {
        public string Id = "unnamed";
        public bool Enabled = true;
        public readonly List<string> BlueprintEquals = new List<string>();
        public readonly List<string> BlueprintContains = new List<string>();
        public readonly List<string> BlueprintFuzzy = new List<string>();
        public readonly List<string> NameContains = new List<string>();
        public readonly List<string> NameFuzzy = new List<string>();
        public readonly List<string> TextFuzzy = new List<string>();
        public readonly List<string> PartsAny = new List<string>();
        public readonly List<string> TagsOrPropertiesAny = new List<string>();
        public readonly List<char> BitsAny = new List<char>();
        public readonly List<char> BitsAll = new List<char>();
        public int MinTier = -1;
        public int MaxTier = -1;
        public int MaxHighestBitTier = -1;
        public int FuzzyMaxDistance = -1;

        public bool Matches(GameObject item, out string reason)
        {
            reason = string.Empty;

            if (!Enabled)
            {
                reason = "rule disabled";
                return false;
            }

            if (item == null)
            {
                reason = "item is null";
                return false;
            }

            if (!MatchesAnyText(item.Blueprint, BlueprintEquals, true))
            {
                reason = "blueprint equality did not match";
                return false;
            }

            if (!MatchesAnyText(item.Blueprint, BlueprintContains, false))
            {
                reason = "blueprint contains did not match";
                return false;
            }

            if (!MatchesAnyFuzzy(item.Blueprint, BlueprintFuzzy, FuzzyMaxDistance))
            {
                reason = "blueprint fuzzy did not match";
                return false;
            }

            string name = AutopilotItemFacts.GetCleanDisplayName(item);
            string nameSearchText = AutopilotItemFacts.GetSearchableNameText(item);
            if (!MatchesAnyText(nameSearchText, NameContains, false))
            {
                reason = "name contains did not match";
                return false;
            }

            if (!MatchesAnyFuzzy(nameSearchText, NameFuzzy, FuzzyMaxDistance))
            {
                reason = "name fuzzy did not match";
                return false;
            }

            if (!MatchesAnyFuzzy(nameSearchText + " " + item.Blueprint, TextFuzzy, FuzzyMaxDistance))
            {
                reason = "combined fuzzy text did not match";
                return false;
            }

            if (!MatchesAnyPart(item, PartsAny))
            {
                reason = "required part did not match";
                return false;
            }

            if (!MatchesAnyTagOrProperty(item, TagsOrPropertiesAny))
            {
                reason = "required tag/property did not match";
                return false;
            }

            int tier = item.GetTechTier();
            if (MinTier >= 0 && tier < MinTier)
            {
                reason = "tier " + tier + " below minimum " + MinTier;
                return false;
            }
            if (MaxTier >= 0 && tier > MaxTier)
            {
                reason = "tier " + tier + " above maximum " + MaxTier;
                return false;
            }

            string bits = AutopilotItemFacts.GetTinkerBits(item);
            if (!MatchesBitsAny(bits, BitsAny))
            {
                reason = "bits did not include any requested bit";
                return false;
            }
            if (!MatchesBitsAll(bits, BitsAll))
            {
                reason = "bits did not include all requested bits";
                return false;
            }

            int highestBitTier = AutopilotItemFacts.GetHighestBitTier(item);
            if (MaxHighestBitTier >= 0 && highestBitTier > MaxHighestBitTier)
            {
                reason = "highest bit tier " + highestBitTier + " above maximum " + MaxHighestBitTier;
                return false;
            }

            reason = "matched rule " + Id;
            return true;
        }

        private static bool MatchesAnyText(string value, List<string> patterns, bool exact)
        {
            if (patterns == null || patterns.Count == 0)
            {
                return true;
            }

            value = value ?? string.Empty;
            for (int i = 0; i < patterns.Count; i++)
            {
                string pattern = patterns[i];
                if (string.IsNullOrEmpty(pattern))
                {
                    continue;
                }

                if (exact)
                {
                    if (value.Equals(pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                else if (value.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesAnyFuzzy(string value, List<string> patterns, int explicitMaxDistance)
        {
            if (patterns == null || patterns.Count == 0)
            {
                return true;
            }

            string normalizedValue = NormalizeForFuzzy(value);
            if (normalizedValue.Length == 0)
            {
                return false;
            }

            string[] tokens = normalizedValue.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < patterns.Count; i++)
            {
                string normalizedPattern = NormalizeForFuzzy(patterns[i]);
                if (normalizedPattern.Length == 0)
                {
                    continue;
                }

                if (IsFuzzyMatch(normalizedValue, tokens, normalizedPattern, explicitMaxDistance))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsFuzzyMatch(string normalizedValue, string[] tokens, string normalizedPattern, int explicitMaxDistance)
        {
            if (normalizedValue.IndexOf(normalizedPattern, StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            int maxDistance = GetAllowedFuzzyDistance(normalizedPattern.Length, explicitMaxDistance);
            if (LevenshteinWithin(normalizedValue, normalizedPattern, maxDistance))
            {
                return true;
            }

            for (int i = 0; i < tokens.Length; i++)
            {
                if (LevenshteinWithin(tokens[i], normalizedPattern, maxDistance))
                {
                    return true;
                }
            }

            if (normalizedPattern.IndexOf(' ') >= 0)
            {
                for (int i = 0; i < tokens.Length; i++)
                {
                    StringBuilder phrase = new StringBuilder();
                    for (int j = i; j < tokens.Length; j++)
                    {
                        if (phrase.Length > 0)
                        {
                            phrase.Append(' ');
                        }
                        phrase.Append(tokens[j]);
                        if (phrase.Length > normalizedPattern.Length + maxDistance)
                        {
                            break;
                        }
                        if (LevenshteinWithin(phrase.ToString(), normalizedPattern, maxDistance))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static string NormalizeForFuzzy(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(text.Length);
            bool lastWasSpace = true;
            for (int i = 0; i < text.Length; i++)
            {
                char c = char.ToLowerInvariant(text[i]);
                if (char.IsLetterOrDigit(c) || c > 127)
                {
                    builder.Append(c);
                    lastWasSpace = false;
                }
                else if (!lastWasSpace)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }
            }

            return builder.ToString().Trim();
        }

        private static int GetAllowedFuzzyDistance(int patternLength, int explicitMaxDistance)
        {
            if (explicitMaxDistance >= 0)
            {
                return explicitMaxDistance;
            }

            if (patternLength <= 3)
            {
                return 0;
            }
            if (patternLength <= 7)
            {
                return 1;
            }
            if (patternLength <= 12)
            {
                return 2;
            }
            return 3;
        }

        private static bool LevenshteinWithin(string left, string right, int maxDistance)
        {
            if (left == null || right == null)
            {
                return false;
            }

            if (left == right)
            {
                return true;
            }

            int leftLength = left.Length;
            int rightLength = right.Length;
            if (Math.Abs(leftLength - rightLength) > maxDistance)
            {
                return false;
            }

            if (leftLength == 0 || rightLength == 0)
            {
                return Math.Max(leftLength, rightLength) <= maxDistance;
            }

            int[] previous = new int[rightLength + 1];
            int[] current = new int[rightLength + 1];

            for (int j = 0; j <= rightLength; j++)
            {
                previous[j] = j;
            }

            for (int i = 1; i <= leftLength; i++)
            {
                current[0] = i;
                int rowMinimum = current[0];

                for (int j = 1; j <= rightLength; j++)
                {
                    int cost = left[i - 1] == right[j - 1] ? 0 : 1;
                    int deletion = previous[j] + 1;
                    int insertion = current[j - 1] + 1;
                    int substitution = previous[j - 1] + cost;
                    int value = Math.Min(Math.Min(deletion, insertion), substitution);
                    current[j] = value;
                    if (value < rowMinimum)
                    {
                        rowMinimum = value;
                    }
                }

                if (rowMinimum > maxDistance)
                {
                    return false;
                }

                int[] swap = previous;
                previous = current;
                current = swap;
            }

            return previous[rightLength] <= maxDistance;
        }

        private static bool MatchesAnyPart(GameObject item, List<string> partNames)
        {
            if (partNames == null || partNames.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < partNames.Count; i++)
            {
                if (!string.IsNullOrEmpty(partNames[i]) && item.HasPart(partNames[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool MatchesAnyTagOrProperty(GameObject item, List<string> names)
        {
            if (names == null || names.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < names.Count; i++)
            {
                if (!string.IsNullOrEmpty(names[i]) && item.HasTagOrProperty(names[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool MatchesBitsAny(string bits, List<char> requested)
        {
            if (requested == null || requested.Count == 0)
            {
                return true;
            }

            bits = bits ?? string.Empty;
            for (int i = 0; i < requested.Count; i++)
            {
                if (bits.IndexOf(requested[i]) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool MatchesBitsAll(string bits, List<char> requested)
        {
            if (requested == null || requested.Count == 0)
            {
                return true;
            }

            bits = bits ?? string.Empty;
            for (int i = 0; i < requested.Count; i++)
            {
                if (bits.IndexOf(requested[i]) < 0)
                {
                    return false;
                }
            }
            return true;
        }
    }

    internal static class AutopilotItemFacts
    {
        public static string GetCleanDisplayName(GameObject item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            try
            {
                return item.GetDisplayName(int.MaxValue, null, null, AsIfKnown: true, Single: true, NoConfusion: true, NoColor: true, Stripped: true);
            }
            catch
            {
                return item.DisplayNameOnlyDirect ?? item.Blueprint ?? string.Empty;
            }
        }

        public static string GetSearchableNameText(GameObject item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            AppendUnique(builder, GetCleanDisplayName(item));
            AppendUnique(builder, SafeString(() => item.BaseDisplayName));
            AppendUnique(builder, SafeString(() => item.DisplayNameOnly));
            AppendUnique(builder, SafeString(() => item.DisplayNameOnlyDirect));
            AppendUnique(builder, SafeString(() => item.GetDisplayName(int.MaxValue, null, null, AsIfKnown: false, Single: true, NoConfusion: true, NoColor: true, Stripped: true)));
            return builder.ToString();
        }

        private static void AppendUnique(StringBuilder builder, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (builder.ToString().IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }
            builder.Append(text);
        }

        private static string SafeString(Func<string> getter)
        {
            try
            {
                return getter() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string GetTinkerBits(GameObject item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            TinkerItem tinkerItem;
            if (item.TryGetPart<TinkerItem>(out tinkerItem))
            {
                try
                {
                    return tinkerItem.Bits ?? string.Empty;
                }
                catch (Exception exception)
                {
                    AutopilotLog.Warn("Could not read tinker bits for " + item.Blueprint + ": " + exception.Message);
                }
            }
            return string.Empty;
        }

        public static int GetHighestBitTier(GameObject item)
        {
            if (item == null)
            {
                return 0;
            }

            int highest = GetHighestBitTier(GetTinkerBits(item));
            highest = Math.Max(highest, GetHighestAngleBracketBitTier(GetSearchableNameText(item)));
            return highest;
        }

        public static int GetHighestBitTier(string bits)
        {
            if (string.IsNullOrEmpty(bits))
            {
                return 0;
            }

            int highest = 0;
            for (int i = 0; i < bits.Length; i++)
            {
                char c = bits[i];
                if (char.IsDigit(c))
                {
                    int value = c - '0';
                    if (value > highest)
                    {
                        highest = value;
                    }
                }
            }
            return highest;
        }

        private static int GetHighestAngleBracketBitTier(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            int highest = 0;
            bool inBracket = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '<')
                {
                    inBracket = true;
                    continue;
                }
                if (c == '>')
                {
                    inBracket = false;
                    continue;
                }
                if (inBracket && char.IsDigit(c))
                {
                    int value = c - '0';
                    if (value > highest)
                    {
                        highest = value;
                    }
                }
            }
            return highest;
        }

        public static bool WasDroppedByPlayer(GameObject item)
        {
            if (item == null)
            {
                return false;
            }

            try
            {
                return item.HasIntProperty("DroppedByPlayer");
            }
            catch
            {
                return false;
            }
        }

        public static bool IsLikelyPlayerCrafted(GameObject item, GameObject actor, out string reason)
        {
            reason = string.Empty;
            if (item == null)
            {
                return false;
            }

            if (item.HasPart("MakersMark") || item.HasTagOrProperty("MakersMark") || item.HasTagOrProperty("HeroAddMakersMark"))
            {
                reason = "maker's mark";
                return true;
            }

            if (item.PartsList != null)
            {
                for (int i = 0; i < item.PartsList.Count; i++)
                {
                    if (item.PartsList[i] != null
                        && item.PartsList[i].Name != null
                        && item.PartsList[i].Name.IndexOf("MakersMark", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        reason = "maker's mark part " + item.PartsList[i].Name;
                        return true;
                    }
                }
            }

            string creator = ReadStringMember(item, "Creator");
            if (!string.IsNullOrEmpty(creator))
            {
                string actorId = AutopilotObjectIdentity.GetExistingId(actor) ?? string.Empty;
                string actorBlueprint = actor == null ? string.Empty : actor.Blueprint;
                string actorName = actor == null ? string.Empty : GetCleanDisplayName(actor);
                if ((!string.IsNullOrEmpty(actorId) && creator.Equals(actorId, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(actorBlueprint) && creator.Equals(actorBlueprint, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(actorName) && creator.IndexOf(actorName, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    reason = "creator=" + creator;
                    return true;
                }
            }

            return false;
        }

        private static string ReadStringMember(GameObject item, string name)
        {
            try
            {
                Type type = item.GetType();
                System.Reflection.PropertyInfo property = type.GetProperty(name);
                if (property != null)
                {
                    object value = property.GetValue(item, null);
                    return value == null ? string.Empty : value.ToString();
                }

                System.Reflection.FieldInfo field = type.GetField(name);
                if (field != null)
                {
                    object value = field.GetValue(item);
                    return value == null ? string.Empty : value.ToString();
                }
            }
            catch
            {
                return string.Empty;
            }

            return string.Empty;
        }

        public static string Describe(GameObject item)
        {
            if (item == null)
            {
                return "<null item>";
            }

            StringBuilder builder = new StringBuilder();
            builder.Append(GetCleanDisplayName(item));
            builder.Append(" [blueprint=");
            builder.Append(item.Blueprint);
            builder.Append(", tier=");
            builder.Append(item.GetTechTier());
            builder.Append(", weight=");
            builder.Append(item.Weight);
            builder.Append(", value=");
            builder.Append(item.Value);

            string bits = GetTinkerBits(item);
            if (!string.IsNullOrEmpty(bits))
            {
                builder.Append(", bits=");
                builder.Append(bits);
            }

            if (item.PartsList != null && item.PartsList.Count > 0)
            {
                builder.Append(", parts=");
                int count = Math.Min(item.PartsList.Count, 12);
                for (int i = 0; i < count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append("|");
                    }
                    builder.Append(item.PartsList[i].Name);
                }
                if (item.PartsList.Count > count)
                {
                    builder.Append("|...");
                }
            }

            builder.Append("]");
            return builder.ToString();
        }

        public static bool IsBookOrDataDisk(GameObject item)
        {
            return item != null
                && (item.HasPart<Book>()
                    || item.HasPart<Cookbook>()
                    || item.HasPart<MarkovBook>()
                    || item.HasPart<VillageHistoryBook>()
                    || item.HasPart<MerchantRevealer>()
                    || item.HasPart<DataDisk>());
        }
    }
}
