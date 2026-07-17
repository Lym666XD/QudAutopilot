using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;

namespace QudAutopilot
{
    internal static class AutopilotZoneLoot
    {
        public static void Show(GameObject actor)
        {
            AutopilotPickupReport report = AutopilotPickup.PreviewZone(actor);
            if (report.Blocked || report.Candidates.Count == 0)
            {
                string logText = BuildReport(report, "none");
                AutopilotLog.Info(logText);
                AutopilotReportPopup.Show("Qud Autopilot: Zone Loot", logText);
                MessageQueue.AddPlayerMessage("Qud Autopilot zone loot: " + report.Summary + " Details in log.");
                return;
            }

            SortMode mode;
            if (!PickSortMode(out mode))
            {
                return;
            }

            Sort(report.Candidates, mode);
            string sortedReport = BuildReport(report, GetSortLabel(mode));
            AutopilotLog.Info(sortedReport);
            AutopilotReportPopup.Show("Qud Autopilot: Zone Loot", sortedReport);

            int action = Popup.PickOption(
                Title: AutopilotUiText.Title("Zone Loot"),
                Intro: "Choose what to do with the sorted candidate list.",
                Options: new string[]
                {
                    "Fetch one selected item",
                    "Fetch all listed items",
                    "Report only",
                    "Cancel"
                });

            if (action == 0)
            {
                FetchOne(actor, report.Candidates, report.Policy);
            }
            else if (action == 1)
            {
                FetchAll(actor, report.Candidates, report.Policy);
            }
            else
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot zone loot report shown.");
            }
        }

        private static bool PickSortMode(out SortMode mode)
        {
            string[] options =
            {
                "Distance: nearest first",
                "Value: highest first",
                "Value/weight: highest first",
                "Weight: heaviest first",
                "Tinker bits: richest first",
                "Name: A-Z",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Zone Loot"),
                Intro: "Sort current-zone pickup candidates.",
                Options: options);

            switch (choice)
            {
                case 0:
                    mode = SortMode.Distance;
                    return true;
                case 1:
                    mode = SortMode.Value;
                    return true;
                case 2:
                    mode = SortMode.ValuePerWeight;
                    return true;
                case 3:
                    mode = SortMode.Weight;
                    return true;
                case 4:
                    mode = SortMode.Bits;
                    return true;
                case 5:
                    mode = SortMode.Name;
                    return true;
                default:
                    mode = SortMode.Distance;
                    return false;
            }
        }

        private static void FetchOne(
            GameObject actor,
            List<AutopilotPickupCandidate> candidates,
            AutopilotPickupPolicy policy)
        {
            List<GameObject> targets = BuildTargetList(candidates);
            if (targets.Count == 0)
            {
                Popup.Show("Qud Autopilot found no valid zone loot target.");
                return;
            }

            GameObject selected = Popup.PickGameObject(
                Title: AutopilotUiText.Title("Zone Loot"),
                Objects: targets,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: false,
                ShortDisplayNames: true);

            if (selected == null)
            {
                return;
            }

            if (!CanStartPickup(actor))
            {
                return;
            }

            GameObject target = selected;
            if (!GameObject.Validate(ref target) || target.CurrentCell == null || target.InInventory != null)
            {
                Popup.Show("Qud Autopilot selected target is no longer available.");
                return;
            }

            AutoAct.Action = new AutopilotPickupAction(
                actor,
                new List<GameObject> { target },
                AutopilotOption.IsSafeMode,
                policy,
                allowMovement: true,
                source: "zone loot selected pickup");
            AutopilotLog.Info("Zone loot started pickup for selected item: " + AutopilotItemFacts.Describe(target));
            MessageQueue.AddPlayerMessage("Qud Autopilot zone loot: fetching selected item.");
        }

        private static void FetchAll(
            GameObject actor,
            List<AutopilotPickupCandidate> candidates,
            AutopilotPickupPolicy policy)
        {
            if (!CanStartPickup(actor))
            {
                return;
            }

            List<GameObject> targets = BuildTargetList(candidates);
            if (targets.Count == 0)
            {
                Popup.Show("Qud Autopilot found no valid zone loot targets.");
                return;
            }

            AutoAct.Action = new AutopilotPickupAction(
                actor,
                targets,
                AutopilotOption.IsSafeMode,
                policy,
                allowMovement: true,
                source: "zone loot sorted pickup");
            AutopilotLog.Info("Zone loot started sorted pickup for " + targets.Count + " item stack(s).");
            MessageQueue.AddPlayerMessage("Qud Autopilot zone loot: fetching " + targets.Count + " sorted item stack(s).");
        }

        private static bool CanStartPickup(GameObject actor)
        {
            if (actor == null || actor.CurrentCell == null)
            {
                Popup.Show("Qud Autopilot cannot start pickup without a valid actor.");
                return false;
            }

            if (AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    Popup.Show("Qud Autopilot zone loot blocked by safety mode: " + safety.Summary);
                    AutopilotLog.Info("Zone loot blocked by safety mode: " + safety.Summary);
                    return false;
                }
            }

            return true;
        }

        private static List<GameObject> BuildTargetList(List<AutopilotPickupCandidate> candidates)
        {
            List<GameObject> targets = new List<GameObject>();
            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject item = candidates[i].Item;
                if (item != null
                    && item.IsValid()
                    && item.CurrentCell != null
                    && item.InInventory == null)
                {
                    targets.Add(item);
                }
            }
            return targets;
        }

        private static void Sort(List<AutopilotPickupCandidate> candidates, SortMode mode)
        {
            candidates.Sort(delegate(AutopilotPickupCandidate a, AutopilotPickupCandidate b)
            {
                int result;
                switch (mode)
                {
                    case SortMode.Value:
                        result = GetValue(b).CompareTo(GetValue(a));
                        break;
                    case SortMode.ValuePerWeight:
                        result = GetValuePerWeight(b).CompareTo(GetValuePerWeight(a));
                        break;
                    case SortMode.Weight:
                        result = GetWeight(b).CompareTo(GetWeight(a));
                        break;
                    case SortMode.Bits:
                        result = GetBitsScore(b).CompareTo(GetBitsScore(a));
                        if (result == 0)
                        {
                            result = string.Compare(GetBits(a), GetBits(b), StringComparison.OrdinalIgnoreCase);
                        }
                        break;
                    case SortMode.Name:
                        result = string.Compare(GetName(a), GetName(b), StringComparison.OrdinalIgnoreCase);
                        break;
                    default:
                        result = GetDistance(a).CompareTo(GetDistance(b));
                        break;
                }

                if (result != 0)
                {
                    return result;
                }
                return CompareFallback(a, b);
            });
        }

        private static int CompareFallback(AutopilotPickupCandidate a, AutopilotPickupCandidate b)
        {
            int distance = GetDistance(a).CompareTo(GetDistance(b));
            if (distance != 0)
            {
                return distance;
            }
            int value = GetValue(b).CompareTo(GetValue(a));
            if (value != 0)
            {
                return value;
            }
            return string.Compare(GetName(a), GetName(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildReport(AutopilotPickupReport report, string sortLabel)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Zone loot browser");
            builder.AppendLine("Zone: " + AutopilotParasangRegion.Describe(GetCurrentZone(report)));
            builder.AppendLine("Sort: " + sortLabel);
            builder.AppendLine("Scope: " + report.Scope);
            builder.AppendLine("Rules loaded: " + report.RulesLoaded);
            builder.AppendLine("Items scanned: " + report.ItemsScanned);
            builder.AppendLine("Matched: " + report.Matched);
            if (report.Blocked)
            {
                builder.AppendLine("Blocked: " + report.BlockReason);
            }

            if (report.Candidates.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Candidates:");
                for (int i = 0; i < report.Candidates.Count; i++)
                {
                    builder.Append(i + 1);
                    builder.Append(". ");
                    builder.AppendLine(FormatCandidate(report.Candidates[i]));
                }
            }

            if (report.Skips.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Skipped samples:");
                for (int i = 0; i < report.Skips.Count; i++)
                {
                    AutopilotSkipSample skip = report.Skips[i];
                    builder.Append("- ");
                    builder.Append(skip.Text);
                    if (skip.Count > 1)
                    {
                        builder.Append(" (x");
                        builder.Append(skip.Count);
                        builder.Append(")");
                    }
                    builder.AppendLine();
                }
            }

            return builder.ToString();
        }

        private static Zone GetCurrentZone(AutopilotPickupReport report)
        {
            if (report != null && report.Candidates.Count > 0)
            {
                GameObject item = report.Candidates[0].Item;
                if (item != null && item.CurrentZone != null)
                {
                    return item.CurrentZone;
                }
            }

            GameObject player = The.Player;
            return player == null ? null : player.CurrentZone;
        }

        private static string FormatCandidate(AutopilotPickupCandidate candidate)
        {
            GameObject item = candidate.Item;
            string ruleId = candidate.Rule == null ? "<no rule>" : candidate.Rule.Id;
            string bits = GetBits(candidate);
            if (string.IsNullOrEmpty(bits))
            {
                bits = "-";
            }

            return "d" + GetDistance(candidate)
                + " w" + GetWeight(candidate)
                + " v" + GetValue(candidate).ToString("0.###")
                + " v/w " + GetValuePerWeight(candidate).ToString("0.###")
                + " bits " + bits
                + " | " + AutopilotItemFacts.Describe(item)
                + (candidate.PlayerDropped ? " [player-dropped: explicit pickup consent]" : string.Empty)
                + " via " + ruleId
                + " (" + candidate.Reason + ")";
        }

        private static int GetDistance(AutopilotPickupCandidate candidate)
        {
            if (candidate == null)
            {
                return int.MaxValue;
            }
            return candidate.Distance < 0 ? int.MaxValue : candidate.Distance;
        }

        private static int GetWeight(AutopilotPickupCandidate candidate)
        {
            GameObject item = candidate == null ? null : candidate.Item;
            return item == null ? 0 : item.Weight;
        }

        private static double GetValue(AutopilotPickupCandidate candidate)
        {
            GameObject item = candidate == null ? null : candidate.Item;
            return item == null ? 0 : item.Value;
        }

        private static double GetValuePerWeight(AutopilotPickupCandidate candidate)
        {
            int weight = GetWeight(candidate);
            double value = GetValue(candidate);
            return weight <= 0 ? value : value / weight;
        }

        private static string GetBits(AutopilotPickupCandidate candidate)
        {
            GameObject item = candidate == null ? null : candidate.Item;
            return AutopilotItemFacts.GetTinkerBits(item);
        }

        private static int GetBitsScore(AutopilotPickupCandidate candidate)
        {
            string bits = GetBits(candidate);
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

        private static string GetName(AutopilotPickupCandidate candidate)
        {
            GameObject item = candidate == null ? null : candidate.Item;
            return item == null ? string.Empty : AutopilotItemFacts.GetCleanDisplayName(item);
        }

        private static string GetSortLabel(SortMode mode)
        {
            switch (mode)
            {
                case SortMode.Value:
                    return "value desc";
                case SortMode.ValuePerWeight:
                    return "value/weight desc";
                case SortMode.Weight:
                    return "weight desc";
                case SortMode.Bits:
                    return "tinker bits desc";
                case SortMode.Name:
                    return "name asc";
                default:
                    return "distance asc";
            }
        }

        private enum SortMode
        {
            Distance,
            Value,
            ValuePerWeight,
            Weight,
            Bits,
            Name
        }
    }
}
