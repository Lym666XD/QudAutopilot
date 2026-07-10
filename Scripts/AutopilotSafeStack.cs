using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotSafeStackReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int ItemsScanned;
        public int SafeCandidates;
        public int StackGroups;
        public int StacksInGroups;
        public int CheckStackCalls;
        public int CheckStackAccepted;
        public int InventoryStacksBefore;
        public int InventoryStacksAfter;
        public readonly List<string> Groups = new List<string>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                if (Executed)
                {
                    return "ran CheckStack on " + CheckStackCalls + " safe stack candidate(s); inventory stacks " + InventoryStacksBefore + " -> " + InventoryStacksAfter + ".";
                }
                return "found " + StackGroups + " safe stack group(s), " + StacksInGroups + " item stack(s).";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Safe Stack " + (Executed ? "run" : "preview"));
            builder.AppendLine("Items scanned: " + ItemsScanned);
            builder.AppendLine("Safe candidates: " + SafeCandidates);
            builder.AppendLine("Stack groups: " + StackGroups);
            builder.AppendLine("Stacks in groups: " + StacksInGroups);
            builder.AppendLine("CheckStack calls: " + CheckStackCalls);
            builder.AppendLine("CheckStack accepted: " + CheckStackAccepted);
            builder.AppendLine("Inventory stacks before: " + InventoryStacksBefore);
            builder.AppendLine("Inventory stacks after: " + InventoryStacksAfter);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Groups.Count > 0)
            {
                builder.AppendLine("Groups:");
                for (int i = 0; i < Groups.Count; i++)
                {
                    builder.AppendLine("- " + Groups[i]);
                }
            }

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
    }

    internal static class AutopilotSafeStack
    {
        public static AutopilotSafeStackReport Preview(GameObject actor)
        {
            return BuildReport(actor, execute: false);
        }

        public static AutopilotSafeStackReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true);
        }

        private static AutopilotSafeStackReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotSafeStackReport report = new AutopilotSafeStackReport
            {
                Executed = execute
            };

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

            List<GameObject> items = new List<GameObject>(inventory.GetObjectsDirect());
            report.ItemsScanned = items.Count;
            report.InventoryStacksBefore = items.Count;

            List<GameObject> candidates = new List<GameObject>();
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string skipReason;
                if (!IsSafeStackCandidate(actor, item, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }
                candidates.Add(item);
            }

            report.SafeCandidates = candidates.Count;
            List<List<GameObject>> groups = BuildGroups(candidates);
            SummarizeGroups(report, groups);

            if (execute && report.StackGroups > 0)
            {
                RunCheckStack(actor, groups, report);
            }

            report.InventoryStacksAfter = inventory.GetObjectsDirect().Count;
            return report;
        }

        private static List<List<GameObject>> BuildGroups(List<GameObject> candidates)
        {
            candidates.Sort((a, b) => string.Compare(a?.Blueprint, b?.Blueprint, StringComparison.OrdinalIgnoreCase));
            List<List<GameObject>> groups = new List<List<GameObject>>();

            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject item = candidates[i];
                bool added = false;
                for (int j = 0; j < groups.Count; j++)
                {
                    if (groups[j].Count > 0 && CanStackTogether(item, groups[j][0]))
                    {
                        groups[j].Add(item);
                        added = true;
                        break;
                    }
                }

                if (!added)
                {
                    groups.Add(new List<GameObject> { item });
                }
            }

            return groups;
        }

        private static void SummarizeGroups(AutopilotSafeStackReport report, List<List<GameObject>> groups)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                List<GameObject> group = groups[i];
                if (group.Count < 2)
                {
                    continue;
                }

                int totalCount = 0;
                for (int j = 0; j < group.Count; j++)
                {
                    totalCount += Math.Max(1, group[j].Count);
                }

                report.StackGroups++;
                report.StacksInGroups += group.Count;
                report.Groups.Add(group.Count + " stack(s), total count " + totalCount + ": " + AutopilotItemFacts.Describe(group[0]));
            }
        }

        private static void RunCheckStack(GameObject actor, List<List<GameObject>> groups, AutopilotSafeStackReport report)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                List<GameObject> group = groups[i];
                if (group.Count < 2)
                {
                    continue;
                }

                for (int j = 0; j < group.Count; j++)
                {
                    GameObject item = group[j];
                    if (!GameObject.Validate(ref item) || item.InInventory != actor)
                    {
                        continue;
                    }

                    string skipReason;
                    if (!IsSafeStackCandidate(actor, item, out skipReason))
                    {
                        AddSkip(report, item, "skipped before CheckStack: " + skipReason);
                        continue;
                    }

                    try
                    {
                        report.CheckStackCalls++;
                        if (item.CheckStack())
                        {
                            report.CheckStackAccepted++;
                        }
                    }
                    catch (Exception exception)
                    {
                        AddSkip(report, item, "CheckStack exception: " + exception.Message);
                        AutopilotLog.Error("Safe Stack CheckStack failed for " + AutopilotItemFacts.Describe(item), exception);
                    }
                }
            }
        }

        private static bool CanStackTogether(GameObject a, GameObject b)
        {
            if (a == null || b == null || a == b)
            {
                return false;
            }
            if (!string.Equals(a.Blueprint, b.Blueprint, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (a.GetIntProperty("Number") != b.GetIntProperty("Number"))
            {
                return false;
            }

            try
            {
                return a.SameAs(b);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsSafeStackCandidate(GameObject actor, GameObject item, out string reason)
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
            if (item == actor)
            {
                reason = "actor";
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
            if (item.HasTag("Unique") || item.HasTag("Unidentified"))
            {
                reason = "unique or unidentified";
                return false;
            }
            if (AutopilotItemFacts.IsBookOrDataDisk(item))
            {
                reason = "book or data disk";
                return false;
            }
            if (item.LiquidVolume != null)
            {
                reason = "liquid container";
                return false;
            }
            if (item.GetPart<Inventory>() != null)
            {
                reason = "container";
                return false;
            }

            EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
            if (socket != null && GameObject.Validate(ref socket.Cell))
            {
                reason = "contains energy cell";
                return false;
            }
            if (!item.IsStackable())
            {
                reason = "not stackable";
                return false;
            }

            return true;
        }

        private static void AddSkip(AutopilotSafeStackReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 60)
            {
                return;
            }

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(label + ": " + reason);
        }
    }
}
