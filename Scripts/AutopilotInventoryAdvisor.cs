using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotInventoryAdvisorItem
    {
        public GameObject Item;
        public int Weight;
        public double Value;
        public string Bits;
        public bool Duplicate;
        public int DuplicateGroupSize;
        public string RecommendedAction;
        public string RecommendationReason;
        public int RecommendationPriority;

        public double ValuePerWeight
        {
            get
            {
                if (Weight <= 0)
                {
                    return Value;
                }
                return Value / Weight;
            }
        }
    }

    internal sealed class AutopilotInventoryAdvisorReport
    {
        public bool Blocked;
        public string BlockReason;
        public int ItemsScanned;
        public int Candidates;
        public int DuplicateStacks;
        public int ItemsWithBits;
        public int SellRuleMatches;
        public int DisassembleRuleMatches;
        public int TotalCandidateWeight;
        public double TotalCandidateValue;
        public readonly List<AutopilotInventoryAdvisorItem> Heaviest = new List<AutopilotInventoryAdvisorItem>();
        public readonly List<AutopilotInventoryAdvisorItem> LowestValueRatio = new List<AutopilotInventoryAdvisorItem>();
        public readonly List<AutopilotInventoryAdvisorItem> Recommendations = new List<AutopilotInventoryAdvisorItem>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                return "scanned " + ItemsScanned + " item stack(s), " + Candidates + " candidate(s), candidate weight " + TotalCandidateWeight + ".";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Inventory advisor");
            builder.AppendLine("Items scanned: " + ItemsScanned);
            builder.AppendLine("Candidates: " + Candidates);
            builder.AppendLine("Duplicate stacks: " + DuplicateStacks);
            builder.AppendLine("Items with bits: " + ItemsWithBits);
            builder.AppendLine("Sell rule matches: " + SellRuleMatches);
            builder.AppendLine("Disassemble rule matches: " + DisassembleRuleMatches);
            builder.AppendLine("Candidate total weight: " + TotalCandidateWeight);
            builder.AppendLine("Candidate total base value: " + TotalCandidateValue);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            AppendItems(builder, "Recommended review", Recommendations);
            AppendItems(builder, "Heaviest candidates", Heaviest);
            AppendItems(builder, "Lowest base value/weight candidates", LowestValueRatio);

            if (Skips.Count > 0)
            {
                builder.AppendLine("Skipped samples:");
                for (int i = 0; i < Skips.Count; i++)
                {
                    builder.AppendLine("- " + Skips[i]);
                }
            }

            return builder.ToString();
        }

        private static void AppendItems(StringBuilder builder, string title, List<AutopilotInventoryAdvisorItem> items)
        {
            if (items.Count == 0)
            {
                return;
            }

            builder.AppendLine(title + ":");
            for (int i = 0; i < items.Count; i++)
            {
                AutopilotInventoryAdvisorItem entry = items[i];
                builder.AppendLine("- " + Describe(entry));
            }
        }

        private static string Describe(AutopilotInventoryAdvisorItem entry)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(AutopilotItemFacts.Describe(entry.Item));
            builder.Append(", value/weight=");
            builder.Append(entry.ValuePerWeight.ToString("0.###"));
            if (!string.IsNullOrEmpty(entry.Bits))
            {
                builder.Append(", bits=");
                builder.Append(entry.Bits);
            }
            if (entry.Duplicate)
            {
                builder.Append(", duplicate stacks=");
                builder.Append(entry.DuplicateGroupSize);
            }
            if (!string.IsNullOrEmpty(entry.RecommendedAction))
            {
                builder.Append(", recommend=");
                builder.Append(entry.RecommendedAction);
                if (!string.IsNullOrEmpty(entry.RecommendationReason))
                {
                    builder.Append(" (");
                    builder.Append(entry.RecommendationReason);
                    builder.Append(")");
                }
            }
            return builder.ToString();
        }
    }

    internal static class AutopilotInventoryAdvisor
    {
        public static AutopilotInventoryAdvisorReport Build(GameObject actor)
        {
            AutopilotInventoryAdvisorReport report = new AutopilotInventoryAdvisorReport();

            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }

            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no inventory";
                return report;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings invalid: " + settingsError;
                return report;
            }

            List<GameObject> items = new List<GameObject>(inventory.GetObjectsDirect());
            report.ItemsScanned = items.Count;

            string profileName;
            string profileError;
            if (!AutopilotProfile.TryGetActiveName(out profileName, out profileError))
            {
                report.Blocked = true;
                report.BlockReason = "profile configuration invalid: " + profileError;
                return report;
            }

            AutopilotLoadedRuleFile sellLoaded;
            string sellError;
            if (!AutopilotRuleLoader.TryLoadFile(
                    AutopilotPaths.SellRulesFile,
                    profileName,
                    out sellLoaded,
                    out sellError))
            {
                report.Blocked = true;
                report.BlockReason = "sell rules safe-paused: " + sellError;
                return report;
            }
            AutopilotLoadedRuleFile disassembleLoaded;
            string disassembleError;
            if (!AutopilotRuleLoader.TryLoadFile(
                    AutopilotPaths.DisassembleRulesFile,
                    profileName,
                    out disassembleLoaded,
                    out disassembleError))
            {
                report.Blocked = true;
                report.BlockReason = "disassemble rules safe-paused: " + disassembleError;
                return report;
            }

            List<AutopilotItemRule> sellRules = sellLoaded.GetRules("sell", false);
            List<AutopilotItemRule> disassembleRules = disassembleLoaded.GetRules("disassemble", false);
            AutopilotAutomationSettings.AppendSellRules(sellRules, settings.Trade);
            AutopilotAutomationSettings.AppendDisassembleRules(disassembleRules, settings.Disassemble);

            List<AutopilotInventoryAdvisorItem> candidates = new List<AutopilotInventoryAdvisorItem>();
            Dictionary<string, List<AutopilotInventoryAdvisorItem>> byBlueprint = new Dictionary<string, List<AutopilotInventoryAdvisorItem>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string skipReason;
                if (!IsSafeAdvisorCandidate(actor, item, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                AutopilotInventoryAdvisorItem entry = new AutopilotInventoryAdvisorItem
                {
                    Item = item,
                    Weight = item.Weight,
                    Value = item.Value,
                    Bits = AutopilotItemFacts.GetTinkerBits(item)
                };
                candidates.Add(entry);
                AddByBlueprint(byBlueprint, item.Blueprint, entry);
                report.Candidates++;
                report.TotalCandidateWeight += entry.Weight;
                report.TotalCandidateValue += entry.Value;
                if (!string.IsNullOrEmpty(entry.Bits))
                {
                    report.ItemsWithBits++;
                }
            }

            MarkDuplicates(byBlueprint, report);
            AddRecommendations(candidates, sellRules, disassembleRules, report);

            candidates.Sort((a, b) => b.Weight.CompareTo(a.Weight));
            AddTop(report.Heaviest, candidates, 10);

            candidates.Sort(CompareValuePerWeightAscending);
            AddTop(report.LowestValueRatio, candidates, 10);

            candidates.Sort(CompareRecommendation);
            AddTop(report.Recommendations, candidates, 15);

            return report;
        }

        private static void AddByBlueprint(Dictionary<string, List<AutopilotInventoryAdvisorItem>> byBlueprint, string blueprint, AutopilotInventoryAdvisorItem entry)
        {
            string key = string.IsNullOrEmpty(blueprint) ? "<unknown>" : blueprint;
            List<AutopilotInventoryAdvisorItem> group;
            if (!byBlueprint.TryGetValue(key, out group))
            {
                group = new List<AutopilotInventoryAdvisorItem>();
                byBlueprint[key] = group;
            }
            group.Add(entry);
        }

        private static void MarkDuplicates(Dictionary<string, List<AutopilotInventoryAdvisorItem>> byBlueprint, AutopilotInventoryAdvisorReport report)
        {
            foreach (KeyValuePair<string, List<AutopilotInventoryAdvisorItem>> pair in byBlueprint)
            {
                List<AutopilotInventoryAdvisorItem> group = pair.Value;
                if (group == null || group.Count <= 1)
                {
                    continue;
                }

                for (int i = 0; i < group.Count; i++)
                {
                    group[i].Duplicate = true;
                    group[i].DuplicateGroupSize = group.Count;
                    report.DuplicateStacks++;
                }
            }
        }

        private static void AddRecommendations(
            List<AutopilotInventoryAdvisorItem> candidates,
            List<AutopilotItemRule> sellRules,
            List<AutopilotItemRule> disassembleRules,
            AutopilotInventoryAdvisorReport report)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                AutopilotInventoryAdvisorItem entry = candidates[i];
                string reason;
                if (TryMatch(entry.Item, sellRules, out reason))
                {
                    entry.RecommendedAction = "sell";
                    entry.RecommendationReason = reason;
                    entry.RecommendationPriority = 0;
                    report.SellRuleMatches++;
                    continue;
                }

                if (TryMatch(entry.Item, disassembleRules, out reason))
                {
                    entry.RecommendedAction = "disassemble";
                    entry.RecommendationReason = reason;
                    entry.RecommendationPriority = 1;
                    report.DisassembleRuleMatches++;
                    continue;
                }

                if (entry.Weight >= 5 && entry.ValuePerWeight <= 1)
                {
                    entry.RecommendedAction = "drop/sell";
                    entry.RecommendationReason = "heavy low base value/weight";
                    entry.RecommendationPriority = 2;
                    continue;
                }

                if (entry.Duplicate)
                {
                    entry.RecommendedAction = "duplicate";
                    entry.RecommendationReason = entry.DuplicateGroupSize + " stacks share blueprint";
                    entry.RecommendationPriority = 3;
                    continue;
                }

                if (!string.IsNullOrEmpty(entry.Bits))
                {
                    entry.RecommendedAction = "review bits";
                    entry.RecommendationReason = "contains tinker bits " + entry.Bits;
                    entry.RecommendationPriority = 4;
                    continue;
                }

                entry.RecommendedAction = "keep/review";
                entry.RecommendationReason = "no rule matched";
                entry.RecommendationPriority = 9;
            }
        }

        private static bool TryMatch(GameObject item, List<AutopilotItemRule> rules, out string reason)
        {
            if (rules != null)
            {
                for (int i = 0; i < rules.Count; i++)
                {
                    AutopilotItemRule rule = rules[i];
                    if (rule == null || !rule.Enabled)
                    {
                        continue;
                    }
                    if (rule.Matches(item, out reason))
                    {
                        reason = "via " + rule.Id + ": " + reason;
                        return true;
                    }
                }
            }

            reason = "no enabled rule matched";
            return false;
        }

        private static int CompareValuePerWeightAscending(AutopilotInventoryAdvisorItem a, AutopilotInventoryAdvisorItem b)
        {
            int ratio = a.ValuePerWeight.CompareTo(b.ValuePerWeight);
            if (ratio != 0)
            {
                return ratio;
            }
            return b.Weight.CompareTo(a.Weight);
        }

        private static void AddTop(List<AutopilotInventoryAdvisorItem> destination, List<AutopilotInventoryAdvisorItem> source, int limit)
        {
            int count = Math.Min(limit, source.Count);
            for (int i = 0; i < count; i++)
            {
                destination.Add(source[i]);
            }
        }

        private static int CompareRecommendation(AutopilotInventoryAdvisorItem a, AutopilotInventoryAdvisorItem b)
        {
            int priority = a.RecommendationPriority.CompareTo(b.RecommendationPriority);
            if (priority != 0)
            {
                return priority;
            }

            int weight = b.Weight.CompareTo(a.Weight);
            if (weight != 0)
            {
                return weight;
            }

            return a.ValuePerWeight.CompareTo(b.ValuePerWeight);
        }

        private static bool IsSafeAdvisorCandidate(GameObject actor, GameObject item, out string reason)
        {
            reason = string.Empty;

            if (item == null)
            {
                reason = "null item";
                return false;
            }
            if (!GameObject.Validate(ref item))
            {
                reason = "invalid item";
                return false;
            }
            if (!item.IsReal)
            {
                reason = "not real";
                return false;
            }
            if (item.InInventory != actor)
            {
                reason = "not in actor direct inventory";
                return false;
            }
            if (item.Equipped != null)
            {
                reason = "equipped";
                return false;
            }
            if (item.Implantee != null)
            {
                reason = "implanted";
                return false;
            }
            if (item.IsImportant())
            {
                reason = "important";
                return false;
            }
            if (item.IsCreature)
            {
                reason = "creature";
                return false;
            }
            if (item.LiquidVolume != null && item.LiquidVolume.Volume > 0)
            {
                reason = "non-empty liquid container";
                return false;
            }
            if (AutopilotItemFacts.IsBookOrDataDisk(item))
            {
                reason = "book or data disk";
                return false;
            }

            return true;
        }

        private static void AddSkip(AutopilotInventoryAdvisorReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 40)
            {
                return;
            }

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(label + ": " + reason);
        }
    }
}
