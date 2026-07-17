using System;
using System.Collections.Generic;
using System.Text;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    internal sealed class AutopilotStructuredPreviewEntry
    {
        public string Source;
        public string Action;
        public GameObject Item;
        public string RuleId;
        public string Reason;
        public string Bits;
        public int Weight;
        public double Value;
        public bool DetailsRevealed;
        public bool IsSpoiler;
        public string DisclosureName;

        public double ValuePerWeight
        {
            get
            {
                return Weight <= 0 ? Value : Value / Weight;
            }
        }
    }

    internal static class AutopilotStructuredPreview
    {
        private enum SourceMode
        {
            Inventory,
            Disassemble,
            Sell,
            AdvisorRecommendations,
            AdvisorHeaviest,
            AdvisorValueWeight
        }

        private enum SortMode
        {
            Source,
            Name,
            Weight,
            Value,
            ValuePerWeight,
            Bits,
            Action
        }

        public static void Show(GameObject actor)
        {
            SourceMode source;
            if (!PickSource(out source))
            {
                return;
            }
            if (!IsSourceEnabled(source))
            {
                Popup.Show("Qud Autopilot " + SourceFeatureName(source) + " source is unavailable under the current gameplay/settings gate.");
                return;
            }

            string filter = Popup.AskString(
                "Filter by item name, blueprint, rule, action, bits, or reason. Leave blank for all.",
                Default: string.Empty,
                MaxLength: 80,
                ReturnNullForEscape: true);
            SortMode sort;
            if (!PickSort(out sort))
            {
                return;
            }

            AutopilotLocalWikiAccessSnapshot disclosure =
                AutopilotLocalWikiAccess.CaptureDisclosure(actor);
            List<AutopilotStructuredPreviewEntry> entries = Collect(
                actor,
                source,
                disclosure);
            List<AutopilotStructuredPreviewEntry> filtered = Filter(entries, filter);
            Sort(filtered, sort);

            string report = BuildReport(source, sort, filter, entries.Count, filtered);
            AutopilotLog.Info(report);
            bool containsSpoiler = ContainsSpoiler(filtered);
            AutopilotReportPopup.Show(
                containsSpoiler
                    ? "Qud Autopilot: Structured Preview [SPOILER]"
                    : "Qud Autopilot: Structured Preview",
                report);

            if (filtered.Count == 0)
            {
                Popup.Show("Qud Autopilot structured preview found no matching entries.");
                return;
            }

            int limit = Math.Min(filtered.Count, 200);
            string[] options = new string[limit + 2];
            for (int i = 0; i < limit; i++)
            {
                options[i] = Shorten(FormatLine(filtered[i]), 120);
            }
            options[limit] = "Report only";
            options[limit + 1] = "Cancel";

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title(
                    containsSpoiler
                        ? "Structured Preview [SPOILER]"
                        : "Structured Preview"),
                Intro: containsSpoiler
                    ? "[SPOILER] Unidentified-item details are included. Choose an entry to inspect. This browser is read-only."
                    : "Choose an entry to inspect. This browser is read-only.",
                Options: options);

            if (choice < 0 || choice >= limit)
            {
                return;
            }

            ShowEntry(actor, filtered[choice]);
        }

        private static bool PickSource(out SourceMode source)
        {
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Structured Preview"),
                Intro: "Choose a candidate source.",
                Options: new string[]
                {
                    "Inventory/equipment: all direct items",
                    "Disassembly candidates",
                    "Vendor junk candidates",
                    "Inventory advisor: recommendations",
                    "Inventory advisor: heaviest",
                    "Inventory advisor: lowest value/weight",
                    "Cancel"
                });

            switch (choice)
            {
                case 0:
                    source = SourceMode.Inventory;
                    return true;
                case 1:
                    source = SourceMode.Disassemble;
                    return true;
                case 2:
                    source = SourceMode.Sell;
                    return true;
                case 3:
                    source = SourceMode.AdvisorRecommendations;
                    return true;
                case 4:
                    source = SourceMode.AdvisorHeaviest;
                    return true;
                case 5:
                    source = SourceMode.AdvisorValueWeight;
                    return true;
                default:
                    source = SourceMode.Inventory;
                    return false;
            }
        }

        private static bool PickSort(out SortMode sort)
        {
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Structured Preview"),
                Intro: "Choose a sort order.",
                Options: new string[]
                {
                    "Source/action",
                    "Name: A-Z",
                    "Weight: heaviest first",
                    "Value: highest first",
                    "Value/weight: highest first",
                    "Tinker bits: richest first",
                    "Action/rule",
                    "Cancel"
                });

            switch (choice)
            {
                case 0:
                    sort = SortMode.Source;
                    return true;
                case 1:
                    sort = SortMode.Name;
                    return true;
                case 2:
                    sort = SortMode.Weight;
                    return true;
                case 3:
                    sort = SortMode.Value;
                    return true;
                case 4:
                    sort = SortMode.ValuePerWeight;
                    return true;
                case 5:
                    sort = SortMode.Bits;
                    return true;
                case 6:
                    sort = SortMode.Action;
                    return true;
                default:
                    sort = SortMode.Source;
                    return false;
            }
        }

        private static List<AutopilotStructuredPreviewEntry> Collect(
            GameObject actor,
            SourceMode source,
            AutopilotLocalWikiAccessSnapshot disclosure)
        {
            switch (source)
            {
                case SourceMode.Disassemble:
                    return CollectDisassemble(actor, disclosure);
                case SourceMode.Sell:
                    return CollectSell(actor, disclosure);
                case SourceMode.AdvisorRecommendations:
                    return CollectAdvisor(actor, source, "advisor recommendation", disclosure);
                case SourceMode.AdvisorHeaviest:
                    return CollectAdvisor(actor, source, "advisor heavy", disclosure);
                case SourceMode.AdvisorValueWeight:
                    return CollectAdvisor(actor, source, "advisor low value/weight", disclosure);
                default:
                    return CollectInventory(actor, disclosure);
            }
        }

        private static List<AutopilotStructuredPreviewEntry> CollectInventory(
            GameObject actor,
            AutopilotLocalWikiAccessSnapshot disclosure)
        {
            List<AutopilotStructuredPreviewEntry> entries = new List<AutopilotStructuredPreviewEntry>();
            if (actor == null)
            {
                return entries;
            }

            List<GameObject> items = actor.GetInventoryDirectAndEquipment();
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                if (item == null)
                {
                    continue;
                }

                entries.Add(BuildEntry("inventory", "review", item, string.Empty, LocationReason(item), disclosure));
            }
            return entries;
        }

        private static List<AutopilotStructuredPreviewEntry> CollectDisassemble(
            GameObject actor,
            AutopilotLocalWikiAccessSnapshot disclosure)
        {
            List<AutopilotStructuredPreviewEntry> entries = new List<AutopilotStructuredPreviewEntry>();
            AutopilotDisassembleReport report = AutopilotDisassemble.Preview(actor);
            for (int i = 0; i < report.Candidates.Count; i++)
            {
                AutopilotDisassembleCandidate candidate = report.Candidates[i];
                entries.Add(BuildEntry(
                    "disassemble",
                    "disassemble",
                    candidate.Item,
                    candidate.Rule == null ? string.Empty : candidate.Rule.Id,
                    candidate.Reason + "; " + candidate.YieldSummary,
                    disclosure));
            }
            return entries;
        }

        private static List<AutopilotStructuredPreviewEntry> CollectSell(
            GameObject actor,
            AutopilotLocalWikiAccessSnapshot disclosure)
        {
            List<AutopilotStructuredPreviewEntry> entries = new List<AutopilotStructuredPreviewEntry>();
            AutopilotTradeReport report = AutopilotTrade.PreviewSell(actor);
            for (int i = 0; i < report.Candidates.Count; i++)
            {
                AutopilotTradeCandidate candidate = report.Candidates[i];
                entries.Add(BuildEntry(
                    "auto sell",
                    "sell",
                    candidate.Item,
                    candidate.RuleId,
                    candidate.Reason,
                    disclosure));
            }
            return entries;
        }

        private static List<AutopilotStructuredPreviewEntry> CollectAdvisor(
            GameObject actor,
            SourceMode source,
            string sourceLabel,
            AutopilotLocalWikiAccessSnapshot disclosure)
        {
            List<AutopilotStructuredPreviewEntry> entries = new List<AutopilotStructuredPreviewEntry>();
            AutopilotInventoryAdvisorReport report = AutopilotInventoryAdvisor.Build(actor);
            List<AutopilotInventoryAdvisorItem> items;
            if (source == SourceMode.AdvisorHeaviest)
            {
                items = report.Heaviest;
            }
            else if (source == SourceMode.AdvisorValueWeight)
            {
                items = report.LowestValueRatio;
            }
            else
            {
                items = report.Recommendations;
            }

            for (int i = 0; i < items.Count; i++)
            {
                AutopilotInventoryAdvisorItem item = items[i];
                string action = string.IsNullOrEmpty(item.RecommendedAction) ? "review" : item.RecommendedAction;
                string reason = item.RecommendationReason;
                if (item.Duplicate)
                {
                    reason = AppendReason(reason, "duplicate stacks=" + item.DuplicateGroupSize);
                }
                entries.Add(BuildEntry(sourceLabel, action, item.Item, string.Empty, reason, disclosure));
            }
            return entries;
        }

        private static AutopilotStructuredPreviewEntry BuildEntry(
            string source,
            string action,
            GameObject item,
            string ruleId,
            string reason,
            AutopilotLocalWikiAccessSnapshot disclosure)
        {
            bool spoiler = false;
            string denial;
            bool reveal = item != null
                && disclosure != null
                && disclosure.TryAuthorize(item, out spoiler, out denial);
            return new AutopilotStructuredPreviewEntry
            {
                Source = source,
                Action = action,
                Item = item,
                RuleId = reveal ? ruleId : string.Empty,
                Reason = reveal ? reason : "unidentified; details hidden",
                Bits = reveal ? AutopilotItemFacts.GetTinkerBits(item) : string.Empty,
                Weight = item == null ? 0 : item.Weight,
                Value = item == null ? 0 : item.Value,
                DetailsRevealed = reveal,
                IsSpoiler = reveal && spoiler,
                DisclosureName = reveal
                    ? AutopilotItemFacts.GetCleanDisplayName(item)
                    : GetUnidentifiedDisplayName(item)
            };
        }

        private static bool IsSourceEnabled(SourceMode source)
        {
            switch (source)
            {
                case SourceMode.Disassemble:
                    return AutopilotOption.IsDisassembleModule;
                case SourceMode.Sell:
                    return AutopilotOption.IsSellModule;
                case SourceMode.AdvisorRecommendations:
                case SourceMode.AdvisorHeaviest:
                case SourceMode.AdvisorValueWeight:
                    return AutopilotOption.IsInventoryAdvisorModule;
                default:
                    return true;
            }
        }

        private static string SourceFeatureName(SourceMode source)
        {
            switch (source)
            {
                case SourceMode.Disassemble:
                    return "disassembly";
                case SourceMode.Sell:
                    return "auto sell";
                case SourceMode.AdvisorRecommendations:
                case SourceMode.AdvisorHeaviest:
                case SourceMode.AdvisorValueWeight:
                    return "inventory advisor";
                default:
                    return "inventory";
            }
        }

        private static List<AutopilotStructuredPreviewEntry> Filter(List<AutopilotStructuredPreviewEntry> entries, string filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
            {
                return new List<AutopilotStructuredPreviewEntry>(entries);
            }

            string needle = filter.Trim().ToLowerInvariant();
            List<AutopilotStructuredPreviewEntry> filtered = new List<AutopilotStructuredPreviewEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                string haystack = SearchText(entries[i]).ToLowerInvariant();
                if (haystack.Contains(needle))
                {
                    filtered.Add(entries[i]);
                }
            }
            return filtered;
        }

        private static void Sort(List<AutopilotStructuredPreviewEntry> entries, SortMode sort)
        {
            entries.Sort((a, b) =>
            {
                int result;
                switch (sort)
                {
                    case SortMode.Name:
                        result = string.Compare(Name(a), Name(b), StringComparison.OrdinalIgnoreCase);
                        break;
                    case SortMode.Weight:
                        result = b.Weight.CompareTo(a.Weight);
                        break;
                    case SortMode.Value:
                        result = b.Value.CompareTo(a.Value);
                        break;
                    case SortMode.ValuePerWeight:
                        result = b.ValuePerWeight.CompareTo(a.ValuePerWeight);
                        break;
                    case SortMode.Bits:
                        result = BitsScore(b.Bits).CompareTo(BitsScore(a.Bits));
                        break;
                    case SortMode.Action:
                        result = string.Compare(a.Action + a.RuleId, b.Action + b.RuleId, StringComparison.OrdinalIgnoreCase);
                        break;
                    default:
                        result = string.Compare(a.Source, b.Source, StringComparison.OrdinalIgnoreCase);
                        break;
                }
                if (result != 0)
                {
                    return result;
                }
                return string.Compare(Name(a), Name(b), StringComparison.OrdinalIgnoreCase);
            });
        }

        private static string BuildReport(SourceMode source, SortMode sort, string filter, int total, List<AutopilotStructuredPreviewEntry> entries)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Structured preview browser");
            builder.AppendLine("Source: " + SourceLabel(source));
            builder.AppendLine("Sort: " + SortLabel(sort));
            builder.AppendLine("Filter: " + (string.IsNullOrWhiteSpace(filter) ? "<none>" : filter.Trim()));
            builder.AppendLine("Total entries: " + total);
            builder.AppendLine("Shown entries: " + entries.Count);
            builder.AppendLine("Mode: read-only; selecting an entry shows details or opens local XML.");
            if (ContainsSpoiler(entries))
            {
                builder.AppendLine("Disclosure: [SPOILER] unidentified-item details are included.");
            }
            builder.AppendLine();

            int limit = Math.Min(entries.Count, 150);
            for (int i = 0; i < limit; i++)
            {
                builder.Append(i + 1);
                builder.Append(". ");
                builder.AppendLine(FormatLine(entries[i]));
            }
            if (entries.Count > limit)
            {
                builder.AppendLine("- <" + (entries.Count - limit) + " more entry/entries omitted>");
            }
            return builder.ToString();
        }

        private static void ShowEntry(GameObject actor, AutopilotStructuredPreviewEntry entry)
        {
            if (entry == null || entry.Item == null)
            {
                Popup.Show("Qud Autopilot selected entry is no longer valid.");
                return;
            }

            // Re-evaluate the live item and latest spoiler toggle at the final detail
            // renderer. Never trust the disclosure decision captured for the list row.
            AutopilotLocalWikiAccessSnapshot disclosure =
                AutopilotLocalWikiAccess.CaptureDisclosure(actor);
            AutopilotStructuredPreviewEntry liveEntry = BuildEntry(
                entry.Source,
                entry.Action,
                entry.Item,
                entry.RuleId,
                entry.Reason,
                disclosure);

            string detail = BuildEntryDetail(liveEntry);
            int action = Popup.PickOption(
                Title: AutopilotUiText.Title(
                    liveEntry.IsSpoiler
                        ? "Structured Preview [SPOILER]"
                        : "Structured Preview"),
                Intro: detail,
                Options: new string[]
                {
                    "Open local XML panel",
                    "Close"
                });

            if (action == 0)
            {
                if (!AutopilotOption.IsLocalXmlItemAction)
                {
                    Popup.Show("Qud Autopilot local wiki/XML action is unavailable under the current gameplay/settings gate.");
                    return;
                }
                // The panel performs its own fresh feature/settings/target authorization.
                AutopilotBlueprintPanel.Show(actor, liveEntry.Item);
            }
        }

        private static string BuildEntryDetail(AutopilotStructuredPreviewEntry entry)
        {
            StringBuilder builder = new StringBuilder();
            if (entry.IsSpoiler)
            {
                builder.AppendLine("[SPOILER] Unidentified-item details follow.");
            }
            builder.AppendLine("Source: " + entry.Source);
            builder.AppendLine("Action: " + entry.Action);
            builder.AppendLine("Item: " + (entry.DetailsRevealed
                ? SpoilerPrefix(entry) + AutopilotItemFacts.Describe(entry.Item)
                : entry.DisclosureName + " [unidentified; details hidden]"));
            builder.AppendLine("Rule: " + (string.IsNullOrEmpty(entry.RuleId) ? "<none>" : entry.RuleId));
            builder.AppendLine("Reason: " + (string.IsNullOrEmpty(entry.Reason) ? "<none>" : entry.Reason));
            builder.AppendLine("Bits: " + (string.IsNullOrEmpty(entry.Bits) ? "<none>" : entry.Bits));
            builder.AppendLine("Weight: " + entry.Weight);
            builder.AppendLine("Value: " + entry.Value.ToString("0.###"));
            builder.AppendLine("Value/weight: " + entry.ValuePerWeight.ToString("0.###"));
            return builder.ToString();
        }

        private static string FormatLine(AutopilotStructuredPreviewEntry entry)
        {
            return SpoilerPrefix(entry)
                + "[" + entry.Source + "] "
                + entry.Action
                + RuleSuffix(entry)
                + " | w" + entry.Weight
                + " v" + entry.Value.ToString("0.###")
                + " v/w " + entry.ValuePerWeight.ToString("0.###")
                + " bits " + (string.IsNullOrEmpty(entry.Bits) ? "-" : entry.Bits)
                + " | " + Name(entry);
        }

        private static string SearchText(AutopilotStructuredPreviewEntry entry)
        {
            if (entry == null)
            {
                return string.Empty;
            }
            return (entry.Source ?? string.Empty)
                + " " + (entry.Action ?? string.Empty)
                + " " + (entry.RuleId ?? string.Empty)
                + " " + (entry.Reason ?? string.Empty)
                + " " + (entry.Bits ?? string.Empty)
                + " " + SpoilerPrefix(entry)
                + " " + (entry.DetailsRevealed
                    ? AutopilotItemFacts.Describe(entry.Item)
                    : entry.DisclosureName);
        }

        private static string SpoilerPrefix(AutopilotStructuredPreviewEntry entry)
        {
            return entry != null && entry.IsSpoiler ? "[SPOILER] " : string.Empty;
        }

        private static bool ContainsSpoiler(List<AutopilotStructuredPreviewEntry> entries)
        {
            if (entries == null)
            {
                return false;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].IsSpoiler)
                {
                    return true;
                }
            }
            return false;
        }

        private static string Name(AutopilotStructuredPreviewEntry entry)
        {
            return entry == null ? string.Empty : (entry.DisclosureName ?? string.Empty);
        }

        private static string GetUnidentifiedDisplayName(GameObject item)
        {
            if (item == null)
            {
                return "<unidentified object>";
            }
            try
            {
                string name = item.GetDisplayName(
                    int.MaxValue,
                    null,
                    null,
                    AsIfKnown: false,
                    Single: true,
                    NoConfusion: true,
                    NoColor: true,
                    Stripped: true);
                return string.IsNullOrEmpty(name) ? "<unidentified object>" : name;
            }
            catch
            {
                return "<unidentified object>";
            }
        }

        private static string RuleSuffix(AutopilotStructuredPreviewEntry entry)
        {
            return entry == null || string.IsNullOrEmpty(entry.RuleId) ? string.Empty : " via " + entry.RuleId;
        }

        private static string LocationReason(GameObject item)
        {
            if (item == null)
            {
                return string.Empty;
            }
            if (item.Equipped != null)
            {
                return "equipped";
            }
            if (item.Implantee != null)
            {
                return "implanted";
            }
            return "direct inventory";
        }

        private static string AppendReason(string reason, string extra)
        {
            if (string.IsNullOrEmpty(reason))
            {
                return extra;
            }
            return reason + "; " + extra;
        }

        private static int BitsScore(string bits)
        {
            if (string.IsNullOrEmpty(bits))
            {
                return 0;
            }

            int score = bits.Length * 100;
            for (int i = 0; i < bits.Length; i++)
            {
                char ch = bits[i];
                if (char.IsDigit(ch))
                {
                    score += (ch - '0' + 1) * 10;
                }
                else if (char.IsLetter(ch))
                {
                    score += (char.ToUpperInvariant(ch) - 'A' + 11) * 10;
                }
                else
                {
                    score++;
                }
            }
            return score;
        }

        private static string SourceLabel(SourceMode source)
        {
            switch (source)
            {
                case SourceMode.Disassemble:
                    return "disassembly candidates";
                case SourceMode.Sell:
                    return "auto-sell candidates";
                case SourceMode.AdvisorRecommendations:
                    return "inventory advisor recommendations";
                case SourceMode.AdvisorHeaviest:
                    return "inventory advisor heaviest";
                case SourceMode.AdvisorValueWeight:
                    return "inventory advisor lowest value/weight";
                default:
                    return "inventory/equipment";
            }
        }

        private static string SortLabel(SortMode sort)
        {
            switch (sort)
            {
                case SortMode.Name:
                    return "name asc";
                case SortMode.Weight:
                    return "weight desc";
                case SortMode.Value:
                    return "value desc";
                case SortMode.ValuePerWeight:
                    return "value/weight desc";
                case SortMode.Bits:
                    return "tinker bits desc";
                case SortMode.Action:
                    return "action/rule asc";
                default:
                    return "source asc";
            }
        }

        private static string Shorten(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            {
                return value;
            }
            if (maxLength <= 3)
            {
                return value.Substring(0, maxLength);
            }
            return value.Substring(0, maxLength - 3) + "...";
        }
    }
}
