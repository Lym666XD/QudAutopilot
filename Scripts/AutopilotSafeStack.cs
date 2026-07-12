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
        public bool PossiblePartial;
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
                    return "blocked after " + CheckStackCalls + " vanilla CheckStack call(s): "
                        + BlockReason
                        + (PossiblePartial ? " Possible partial result; inspect inventory before retrying." : string.Empty);
                }
                if (Executed)
                {
                    return "ran " + CheckStackCalls + " vanilla CheckStack call(s); observed "
                        + ObservedStackReductions + " inventory stack reduction(s), "
                        + InventoryStacksBefore + " -> " + InventoryStacksAfter + ".";
                }
                return "found " + StackGroups + " possible blueprint bucket(s), "
                    + StacksInGroups + " item stack(s); vanilla decides actual compatibility.";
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
            builder.AppendLine("Possible partial result: " + PossiblePartial);
            builder.AppendLine("Inventory stacks before: " + InventoryStacksBefore);
            builder.AppendLine("Inventory stacks after: " + InventoryStacksAfter);
            builder.AppendLine("Inventory units before: " + InventoryUnitsBefore);
            builder.AppendLine("Inventory units after: " + InventoryUnitsAfter);
            builder.AppendLine("Risk model: vanilla-risk-equivalent; blueprint buckets only select possible peers, and vanilla CheckStack decides actual compatibility once per revalidated source. The mod never edits counts or rolls back native results.");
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
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.TidyPack,
                    execute: false));
        }

        public static AutopilotSafeStackReport Run(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.TidyPack,
                    execute: true));
        }

        internal static AutopilotSafeStackReport Run(AutopilotSafetyContext context)
        {
            return BuildReportNoThrow(context);
        }

        private static AutopilotSafeStackReport BuildReportNoThrow(AutopilotSafetyContext context)
        {
            AutopilotSafeStackReport report = new AutopilotSafeStackReport
            {
                Executed = context != null && context.Execute
            };
            try
            {
                return BuildReport(context, report);
            }
            catch (Exception exception)
            {
                report.Blocked = true;
                report.Interrupted = true;
                report.PossiblePartial = report.PossiblePartial
                    || (report.Executed && report.CheckStackCalls > 0);
                report.BlockReason = "safe stack failed after " + report.CheckStackCalls
                    + " vanilla CheckStack call(s): " + exception.Message;
                try
                {
                    AutopilotLog.Error(
                        "Safe Stack stopped; completed vanilla CheckStack calls were retained",
                        exception);
                }
                catch
                {
                }
                return report;
            }
        }

        private static AutopilotSafeStackReport BuildReport(
            AutopilotSafetyContext context,
            AutopilotSafeStackReport report)
        {
            bool execute = context != null && context.Execute;
            GameObject actor = context == null ? null : context.Actor;

            if (context == null)
            {
                report.Blocked = true;
                report.BlockReason = "missing safety context";
                return report;
            }

            if (context.Blocked)
            {
                report.Blocked = true;
                report.BlockReason = context.BlockReason;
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
            List<StackBucket> buckets = BuildBuckets(candidates);
            SummarizeBuckets(report, buckets);

            if (execute && report.StackGroups > 0)
            {
                RunCheckStack(context, inventory, buckets, report);
            }

            report.InventoryStacksAfter = inventory.GetObjectsDirect().Count;
            report.InventoryUnitsAfter = CountInventoryUnits(inventory.GetObjectsDirect());
            if (execute
                && !report.Blocked
                && report.InventoryUnitsBefore >= 0
                && report.InventoryUnitsAfter >= 0
                && report.InventoryUnitsAfter != report.InventoryUnitsBefore)
            {
                StopStackBatch(
                    report,
                    null,
                    "the final direct-inventory unit total changed from " + report.InventoryUnitsBefore
                        + " to " + report.InventoryUnitsAfter
                        + "; native state was retained and no rollback was attempted",
                    null,
                    possiblePartial: true);
            }
            return report;
        }

        private sealed class StackBucket
        {
            public string Blueprint;
            public readonly List<GameObject> Items = new List<GameObject>();
        }

        private static List<StackBucket> BuildBuckets(List<GameObject> candidates)
        {
            Dictionary<string, StackBucket> byBlueprint =
                new Dictionary<string, StackBucket>(StringComparer.Ordinal);
            List<StackBucket> buckets = new List<StackBucket>();

            for (int i = 0; i < candidates.Count; i++)
            {
                GameObject item = candidates[i];
                string blueprint = item.Blueprint;
                StackBucket bucket;
                if (!byBlueprint.TryGetValue(blueprint, out bucket))
                {
                    bucket = new StackBucket
                    {
                        Blueprint = blueprint
                    };
                    byBlueprint.Add(blueprint, bucket);
                    buckets.Add(bucket);
                }
                bucket.Items.Add(item);
            }

            return buckets;
        }

        private static void SummarizeBuckets(AutopilotSafeStackReport report, List<StackBucket> buckets)
        {
            for (int i = 0; i < buckets.Count; i++)
            {
                StackBucket bucket = buckets[i];
                List<GameObject> group = bucket.Items;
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
                report.Groups.Add("blueprint " + bucket.Blueprint + ": " + group.Count
                    + " possible stack(s), total count " + totalCount
                    + "; vanilla compatibility is decided only by CheckStack");
            }
        }

        private static void RunCheckStack(
            AutopilotSafetyContext context,
            Inventory inventory,
            List<StackBucket> buckets,
            AutopilotSafeStackReport report)
        {
            GameObject actor = context.Actor;
            for (int i = 0; i < buckets.Count; i++)
            {
                List<GameObject> group = buckets[i].Items;
                if (group.Count < 2)
                {
                    continue;
                }

                for (int j = 0; j < group.Count; j++)
                {
                    GameObject source = group[j];
                    try
                    {
                        if (!GameObject.Validate(actor) || !actor.IsPlayer())
                        {
                            StopStackBatch(report, source,
                                "actor is no longer a valid player before the next CheckStack call", null,
                                possiblePartial: report.CheckStackCalls > 0);
                            return;
                        }

                        string sourceReason;
                        if (!IsSafeStackCandidate(actor, source, out sourceReason))
                        {
                            AddSkip(report, source, "skipped before CheckStack: " + sourceReason);
                            continue;
                        }
                        if (!string.Equals(source.Blueprint, buckets[i].Blueprint, StringComparison.Ordinal))
                        {
                            AddSkip(report, source, "skipped before CheckStack: blueprint changed after planning");
                            continue;
                        }
                        if (!HasLiveBucketPeer(actor, source, buckets[i]))
                        {
                            AddSkip(report, source,
                                "skipped before CheckStack: no second live safe item remains in the planned blueprint bucket");
                            continue;
                        }

                        IList<GameObject> itemsBeforeCall = inventory.GetObjectsDirect();
                        int stacksBeforeCall = itemsBeforeCall.Count;
                        long unitsBeforeCall = CountInventoryUnits(itemsBeforeCall);
                        if (unitsBeforeCall < 0)
                        {
                            StopStackBatch(report, source,
                                "could not establish the diagnostic unit baseline before CheckStack", null,
                                possiblePartial: report.CheckStackCalls > 0);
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
                                null,
                                possiblePartial: true);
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
                                    null,
                                    possiblePartial: true);
                                return;
                            }
                        }
                        else if (observedReduction != 0)
                        {
                            StopStackBatch(report, source,
                                "vanilla CheckStack returned false but the direct-inventory stack count changed; native state was left unchanged by the mod",
                                null,
                                possiblePartial: true);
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
                            exception,
                            possiblePartial: true);
                        return;
                    }
                }
            }
        }

        private static bool HasLiveBucketPeer(
            GameObject actor,
            GameObject source,
            StackBucket bucket)
        {
            if (bucket == null
                || source == null
                || !string.Equals(source.Blueprint, bucket.Blueprint, StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = 0; i < bucket.Items.Count; i++)
            {
                GameObject peer = bucket.Items[i];
                if (ReferenceEquals(peer, source))
                {
                    continue;
                }

                string peerReason;
                if (IsSafeStackCandidate(actor, peer, out peerReason)
                    && string.Equals(peer.Blueprint, bucket.Blueprint, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static void StopStackBatch(
            AutopilotSafeStackReport report,
            GameObject source,
            string reason,
            Exception exception,
            bool possiblePartial)
        {
            report.Interrupted = true;
            report.Blocked = true;
            report.PossiblePartial = report.PossiblePartial || possiblePartial;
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
            if (string.IsNullOrEmpty(item.Blueprint))
            {
                reason = "missing blueprint bucket key";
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
