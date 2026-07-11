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
        public int VanillaReportedMerges;
        public int ObservedStackReductions;
        public bool Interrupted;
        public int InventoryStacksBefore;
        public int InventoryStacksAfter;
        public long InventoryUnitsBefore;
        public long InventoryUnitsAfter;
        public readonly List<string> Groups = new List<string>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked after " + CheckStackCalls + " vanilla CheckStack call(s): " + BlockReason;
                }
                if (Executed)
                {
                    return "ran " + CheckStackCalls + " vanilla CheckStack call(s); observed "
                        + ObservedStackReductions + " inventory stack reduction(s), "
                        + InventoryStacksBefore + " -> " + InventoryStacksAfter + ".";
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
            builder.AppendLine("Vanilla-reported merges: " + VanillaReportedMerges);
            builder.AppendLine("Observed inventory stack reductions: " + ObservedStackReductions);
            builder.AppendLine("Interrupted: " + Interrupted);
            builder.AppendLine("Inventory stacks before: " + InventoryStacksBefore);
            builder.AppendLine("Inventory stacks after: " + InventoryStacksAfter);
            builder.AppendLine("Inventory units before: " + InventoryUnitsBefore);
            builder.AppendLine("Inventory units after: " + InventoryUnitsAfter);
            builder.AppendLine("Risk model: vanilla-risk-equivalent; the mod calls CheckStack once per revalidated source and never edits counts or rolls back native results.");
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
            return BuildReportNoThrow(actor, execute: false);
        }

        public static AutopilotSafeStackReport Run(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: true);
        }

        private static AutopilotSafeStackReport BuildReportNoThrow(GameObject actor, bool execute)
        {
            try
            {
                return BuildReport(actor, execute);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Safe Stack stopped; earlier vanilla CheckStack calls, if any, were not rolled back", exception);
                return new AutopilotSafeStackReport
                {
                    Executed = execute,
                    Blocked = true,
                    Interrupted = true,
                    BlockReason = "safe stack failed: " + exception.Message
                };
            }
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

            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TidyPack, actor))
            {
                report.Blocked = true;
                report.BlockReason = "tidy pack gameplay gate is closed";
                return report;
            }

            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no inventory";
                return report;
            }

            if (execute && AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    report.Blocked = true;
                    report.BlockReason = safety.Summary;
                    return report;
                }
            }
            if (execute)
            {
                AutopilotAutomationSettingsFile validatedSettings;
                string settingsError;
                if (!AutopilotAutomationSettings.TryGetValidated(out validatedSettings, out settingsError))
                {
                    report.Blocked = true;
                    report.BlockReason = "automation settings unavailable: " + settingsError;
                    return report;
                }
            }

            List<GameObject> items = new List<GameObject>(inventory.GetObjectsDirect());
            report.ItemsScanned = items.Count;
            report.InventoryStacksBefore = items.Count;
            report.InventoryUnitsBefore = CountInventoryUnits(items);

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
                RunCheckStack(actor, inventory, groups, report);
            }

            report.InventoryStacksAfter = inventory.GetObjectsDirect().Count;
            report.InventoryUnitsAfter = CountInventoryUnits(inventory.GetObjectsDirect());
            if (execute
                && report.InventoryUnitsBefore >= 0
                && report.InventoryUnitsAfter >= 0
                && report.InventoryUnitsAfter != report.InventoryUnitsBefore)
            {
                string diagnostic = "diagnostic only: vanilla CheckStack changed inventory units from "
                    + report.InventoryUnitsBefore + " to " + report.InventoryUnitsAfter + "; no rollback was attempted";
                AddSkip(report, null, diagnostic);
                AutopilotLog.Warn("Safe Stack " + diagnostic);
            }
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

                long totalCount = 0;
                for (int j = 0; j < group.Count; j++)
                {
                    try
                    {
                        int count = group[j].Count;
                        if (count <= 0)
                        {
                            totalCount = -1;
                            break;
                        }
                        totalCount = checked(totalCount + count);
                    }
                    catch
                    {
                        totalCount = -1;
                        break;
                    }
                }

                report.StackGroups++;
                report.StacksInGroups += group.Count;
                report.Groups.Add(group.Count + " stack(s), total count " + totalCount + ": " + DescribeNoThrow(group[0]));
            }
        }

        private static void RunCheckStack(
            GameObject actor,
            Inventory inventory,
            List<List<GameObject>> groups,
            AutopilotSafeStackReport report)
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
                    GameObject source = group[j];
                    try
                    {
                        if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TidyPack, actor))
                        {
                            StopStackBatch(report, source,
                                "tidy pack gameplay gate closed before the next CheckStack call", null);
                            return;
                        }
                        AutopilotAutomationSettingsFile validatedSettings;
                        string settingsError;
                        if (!AutopilotAutomationSettings.TryGetValidated(out validatedSettings, out settingsError))
                        {
                            StopStackBatch(report, source,
                                "automation settings became unavailable before the next CheckStack call: "
                                + settingsError,
                                null);
                            return;
                        }
                        if (AutopilotOption.IsSafeMode)
                        {
                            AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                            if (!safety.Safe)
                            {
                                StopStackBatch(report, source,
                                    "safety mode stopped the batch before the next CheckStack call: " + safety.Summary,
                                    null);
                                return;
                            }
                        }

                        string sourceReason;
                        if (!IsSafeStackCandidate(actor, source, out sourceReason))
                        {
                            AddSkip(report, source, "skipped before CheckStack: " + sourceReason);
                            continue;
                        }

                        bool hasLiveTarget;
                        string targetValidationReason;
                        if (!TryValidateLiveTargets(
                            actor,
                            source,
                            inventory,
                            out hasLiveTarget,
                            out targetValidationReason))
                        {
                            AddSkip(report, source, "skipped before CheckStack: " + targetValidationReason);
                            continue;
                        }
                        if (!hasLiveTarget)
                        {
                            continue;
                        }

                        IList<GameObject> itemsBeforeCall = inventory.GetObjectsDirect();
                        int stacksBeforeCall = itemsBeforeCall.Count;
                        long unitsBeforeCall = CountInventoryUnits(itemsBeforeCall);
                        if (unitsBeforeCall < 0)
                        {
                            StopStackBatch(report, source,
                                "could not establish the diagnostic unit baseline before CheckStack", null);
                            return;
                        }
                        report.CheckStackCalls++;
                        bool vanillaReportedMerge = source.CheckStack();
                        IList<GameObject> itemsAfterCall = inventory.GetObjectsDirect();
                        int stacksAfterCall = itemsAfterCall.Count;
                        long unitsAfterCall = CountInventoryUnits(itemsAfterCall);
                        int observedReduction = stacksBeforeCall - stacksAfterCall;
                        if (observedReduction > 0)
                        {
                            report.ObservedStackReductions += observedReduction;
                        }

                        if (unitsAfterCall < 0 || unitsAfterCall != unitsBeforeCall)
                        {
                            StopStackBatch(report, source,
                                "the diagnostic unit total changed across vanilla CheckStack from "
                                + unitsBeforeCall + " to " + unitsAfterCall
                                + "; remaining sources were not attempted and no rollback was attempted",
                                null);
                            return;
                        }

                        if (vanillaReportedMerge)
                        {
                            report.VanillaReportedMerges++;
                            if (observedReduction != 1)
                            {
                                StopStackBatch(report, source,
                                    "vanilla CheckStack reported a merge but the observed direct-inventory stack reduction was "
                                    + observedReduction + " instead of exactly one; native state was left unchanged by the mod",
                                    null);
                                return;
                            }
                        }
                        else if (observedReduction != 0)
                        {
                            StopStackBatch(report, source,
                                "vanilla CheckStack returned false but the direct-inventory stack count changed; native state was left unchanged by the mod",
                                null);
                            return;
                        }
                        else
                        {
                            AddSkip(report, source,
                                "vanilla CheckStack returned false (including an AllowInventoryStack veto or a now-stale match); continuing the group");
                        }
                    }
                    catch (Exception exception)
                    {
                        StopStackBatch(report, source,
                            "CheckStack threw; remaining sources were not attempted and earlier native merges were not rolled back",
                            exception);
                        return;
                    }
                }
            }
        }

        private static bool TryValidateLiveTargets(
            GameObject actor,
            GameObject source,
            Inventory inventory,
            out bool hasLiveTarget,
            out string reason)
        {
            hasLiveTarget = false;
            reason = string.Empty;
            IList<GameObject> directItems = inventory.GetObjectsDirect();
            for (int i = 0; i < directItems.Count; i++)
            {
                GameObject candidate = directItems[i];
                if (ReferenceEquals(candidate, source))
                {
                    continue;
                }

                if (!CouldBeVanillaStackTarget(candidate, source))
                {
                    continue;
                }

                string targetReason;
                if (!IsSafeStackCandidate(actor, candidate, out targetReason))
                {
                    reason = "a possible vanilla destination is not a safe candidate: "
                        + DescribeNoThrow(candidate) + " (" + targetReason + ")";
                    return false;
                }

                // Stacker.CheckInventoryForStacking invokes target.SameAs(source), so preserve
                // that direction during the final candidate revalidation.
                hasLiveTarget = true;
            }
            return true;
        }

        private static bool CouldBeVanillaStackTarget(GameObject target, GameObject source)
        {
            if (CanStackTogether(target, source))
            {
                return true;
            }
            try
            {
                return target != null
                    && source != null
                    && target.HasTag("AlwaysStack")
                    && string.Equals(target.Blueprint, source.Blueprint, StringComparison.Ordinal)
                    && target.IsTemporary == source.IsTemporary;
            }
            catch
            {
                return false;
            }
        }

        private static void StopStackBatch(
            AutopilotSafeStackReport report,
            GameObject source,
            string reason,
            Exception exception)
        {
            report.Interrupted = true;
            report.Blocked = true;
            report.BlockReason = reason;
            AddSkip(report, source, reason);
            string message = "Safe Stack stopped after " + report.CheckStackCalls
                + " vanilla-risk-equivalent CheckStack call(s) at " + DescribeNoThrow(source)
                + ": " + reason;
            if (exception == null)
            {
                AutopilotLog.Warn(message);
            }
            else
            {
                AutopilotLog.Error(message, exception);
            }
        }

        internal static long CountInventoryUnits(IList<GameObject> items)
        {
            if (items == null)
            {
                return -1;
            }
            long total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                if (item == null)
                {
                    return -1;
                }
                try
                {
                    int count = item.Count;
                    if (count <= 0)
                    {
                        return -1;
                    }
                    total = checked(total + count);
                }
                catch
                {
                    return -1;
                }
            }
            return total;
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
            if (item.HasTag("Unique") || !item.Understood())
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
            if (item.HasPropertyOrTag("NeverStack"))
            {
                reason = "NeverStack";
                return false;
            }
            if (item.Count <= 0)
            {
                reason = "invalid stack count";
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

            string label = DescribeNoThrow(item);
            report.Skips.Add(label + ": " + reason);
        }

        private static string DescribeNoThrow(GameObject item)
        {
            if (item == null)
            {
                return "<null>";
            }
            try
            {
                return AutopilotItemFacts.Describe(item);
            }
            catch
            {
                try
                {
                    return string.IsNullOrEmpty(item.Blueprint) ? "<unreadable item>" : item.Blueprint;
                }
                catch
                {
                    return "<unreadable item>";
                }
            }
        }
    }
}
