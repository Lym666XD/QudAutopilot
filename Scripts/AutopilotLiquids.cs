using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json;
using XRL.Liquids;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotLiquidConfig
    {
        public int Version { get; set; } = 1;
        public bool Enabled { get; set; } = true;
        public string Notes { get; set; }
        public List<string> IncludeLiquids { get; set; } = new List<string>
        {
            "algae",
            "asphalt",
            "blood",
            "cider",
            "gel",
            "goo",
            "honey",
            "ink",
            "oil",
            "ooze",
            "putrid",
            "salt",
            "sap",
            "slime",
            "sludge",
            "water",
            "wax",
            "wine"
        };
        public List<string> ExcludeLiquids { get; set; } = new List<string>();
        public Dictionary<string, int> ReserveDrams { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public bool FillLiquidFueledCells { get; set; } = true;
        public bool UseEmptyContainers { get; set; } = true;
        public bool IncludeEquipment { get; set; } = true;
        public bool IncludeSocketedCells { get; set; } = false;
        public int MaxTransfersPerRun { get; set; } = 80;
    }

    internal sealed class AutopilotLiquidReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int ContainersScanned;
        public int LiquidContainers;
        public int EmptyContainers;
        public int Groups;
        public int PlannedTransfers;
        public int CompletedTransfers;
        public int PlannedDrams;
        public int CompletedDrams;
        public int ExecutionPolicySkips;
        public int UnsupportedLiquidsIgnored;
        public int PreviewOnlyCandidates;
        public bool PossiblePartial;
        public readonly List<string> GroupSummaries = new List<string>();
        public readonly List<string> Transfers = new List<string>();
        public readonly List<AutopilotSkipSample> Skips = new List<AutopilotSkipSample>();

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
                    string completed = "completed " + CompletedTransfers + " transfer(s), " + CompletedDrams + " dram(s).";
                    if (PossiblePartial)
                    {
                        completed += " possible-partial; inspect the containers before retrying.";
                    }
                    return ExecutionPolicySkips > 0
                        ? completed + " Skipped " + ExecutionPolicySkips + " preview-only group/container candidate(s)."
                        : completed;
                }
                string planned = "planned " + PlannedTransfers + " transfer(s), " + PlannedDrams + " dram(s), across " + Groups + " liquid group(s).";
                return PreviewOnlyCandidates > 0
                    ? planned + " " + PreviewOnlyCandidates + " group/container candidate(s) are execution-restricted."
                    : planned;
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Liquid consolidation " + (Executed ? "run" : "preview"));
            builder.AppendLine("Containers scanned: " + ContainersScanned);
            builder.AppendLine("Liquid containers: " + LiquidContainers);
            builder.AppendLine("Empty containers: " + EmptyContainers);
            builder.AppendLine("Groups: " + Groups);
            builder.AppendLine("Planned transfers: " + PlannedTransfers);
            builder.AppendLine("Completed transfers: " + CompletedTransfers);
            builder.AppendLine("Planned drams: " + PlannedDrams);
            builder.AppendLine("Completed drams: " + CompletedDrams);
            builder.AppendLine("Execution policy skips: " + ExecutionPolicySkips);
            builder.AppendLine("Unsupported/rare liquids ignored: " + UnsupportedLiquidsIgnored);
            builder.AppendLine("Preview-only candidates: " + PreviewOnlyCandidates);
            builder.AppendLine("Possible partial result: " + PossiblePartial);
            builder.AppendLine("Risk model: vanilla-risk-equivalent; each transfer calls MixWith once and never rewrites liquid fields or rolls back native results.");
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (GroupSummaries.Count > 0)
            {
                builder.AppendLine("Groups:");
                for (int i = 0; i < GroupSummaries.Count; i++)
                {
                    builder.AppendLine("- " + GroupSummaries[i]);
                }
            }

            if (Transfers.Count > 0)
            {
                builder.AppendLine("Transfers:");
                for (int i = 0; i < Transfers.Count; i++)
                {
                    builder.AppendLine("- " + Transfers[i]);
                }
            }

            if (Skips.Count > 0)
            {
                builder.AppendLine("Skipped samples:");
                for (int i = 0; i < Skips.Count; i++)
                {
                    AutopilotSkipSample skip = Skips[i];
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
    }

    internal static class AutopilotLiquids
    {
        // This is deliberately a closed, versioned product boundary rather
        // than "every liquid currently registered". The expected runtime type
        // also makes a mod-provided definition registered under a familiar ID
        // fail closed before it can enter preview or execution planning.
        private static readonly Dictionary<string, string> KnownSafeLiquidTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "algae", "XRL.Liquids.LiquidAlgae" },
                { "asphalt", "XRL.Liquids.LiquidAsphalt" },
                { "blood", "XRL.Liquids.LiquidBlood" },
                { "cider", "XRL.Liquids.LiquidCider" },
                { "gel", "XRL.Liquids.LiquidGel" },
                { "goo", "XRL.Liquids.LiquidGoo" },
                { "honey", "XRL.Liquids.LiquidHoney" },
                { "ink", "XRL.Liquids.LiquidInk" },
                { "oil", "XRL.Liquids.LiquidOil" },
                { "ooze", "XRL.Liquids.LiquidOoze" },
                { "putrid", "XRL.Liquids.LiquidPutrescence" },
                { "salt", "XRL.Liquids.LiquidSalt" },
                { "sap", "XRL.Liquids.LiquidSap" },
                { "slime", "XRL.Liquids.LiquidSlime" },
                { "sludge", "XRL.Liquids.LiquidSludge" },
                { "water", "XRL.Liquids.LiquidWater" },
                { "wax", "XRL.Liquids.LiquidWax" },
                { "wine", "XRL.Liquids.LiquidWine" }
            };

        private sealed class ReferenceGameObjectComparer : IEqualityComparer<GameObject>
        {
            public static readonly ReferenceGameObjectComparer Instance = new ReferenceGameObjectComparer();

            public bool Equals(GameObject x, GameObject y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(GameObject obj)
            {
                return obj == null ? 0 : RuntimeHelpers.GetHashCode(obj);
            }
        }

        private sealed class LiquidContainer
        {
            public GameObject Item;
            public LiquidVolume Volume;
            public int CurrentVolume;
            public string CurrentLiquidId;
            public bool SocketedCell;
            public bool LiquidFueledCell;
            public bool ExecutionSourceAllowed;
            public bool ExecutionTargetAllowed;
            public string Note;
        }

        private sealed class LiquidGroup
        {
            public string LiquidId;
            public string Category;
            public int Reserve;
            public readonly List<LiquidContainer> Containers = new List<LiquidContainer>();
        }

        public static AutopilotLiquidReport Preview(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.TidyPack,
                    execute: false));
        }

        public static AutopilotLiquidReport Run(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.TidyPack,
                    execute: true));
        }

        internal static AutopilotLiquidReport Run(AutopilotSafetyContext context)
        {
            return BuildReportNoThrow(context);
        }

        private static AutopilotLiquidReport BuildReportNoThrow(AutopilotSafetyContext context)
        {
            AutopilotLiquidReport report = new AutopilotLiquidReport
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
                report.PossiblePartial = report.PossiblePartial
                    || (report.Executed && report.CompletedTransfers > 0);
                report.BlockReason = "liquid consolidation failed closed after "
                    + report.CompletedTransfers + " completed transfer(s): " + exception.Message;
                try
                {
                    AutopilotLog.Error("Liquid consolidation stopped; completed vanilla transfers were retained", exception);
                }
                catch
                {
                }
                return report;
            }
        }

        private static AutopilotLiquidReport BuildReport(
            AutopilotSafetyContext context,
            AutopilotLiquidReport report)
        {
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

            AutopilotLiquidConfig config;
            string configError;
            if (!TryLoadConfig(out config, out configError))
            {
                report.Blocked = true;
                report.BlockReason = "liquid rules safe-paused: " + configError;
                return report;
            }
            if (!config.Enabled)
            {
                report.Blocked = true;
                report.BlockReason = "liquid rules disabled";
                return report;
            }

            List<LiquidContainer> containers = CollectContainers(actor, config, report);
            Dictionary<string, LiquidGroup> groups = BuildGroups(containers, config, report);

            foreach (LiquidGroup group in SortGroups(groups))
            {
                ProcessGroup(context, group, config, report);
                if (report.Blocked)
                {
                    break;
                }
            }

            return report;
        }

        private static bool TryLoadConfig(out AutopilotLiquidConfig config, out string error)
        {
            config = null;
            error = null;
            try
            {
                AutopilotConfigSnapshot snapshot;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    AutopilotPaths.LiquidRulesFile,
                    AutopilotConfigKind.Liquids,
                    out snapshot,
                    out error);
                if (status != AutopilotConfigReadStatus.Valid)
                {
                    return false;
                }

                config = JsonConvert.DeserializeObject<AutopilotLiquidConfig>(snapshot.Content);
                if (config == null)
                {
                    error = "Validated liquid rules deserialized to null.";
                    return false;
                }
                NormalizeConfig(config);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                AutopilotLog.Error("Liquid rules safe-paused: " + AutopilotPaths.LiquidRulesFile, exception);
                config = null;
                return false;
            }
        }

        private static void NormalizeConfig(AutopilotLiquidConfig config)
        {
            if (config.IncludeLiquids == null)
            {
                config.IncludeLiquids = new List<string>();
            }
            if (config.ExcludeLiquids == null)
            {
                config.ExcludeLiquids = new List<string>();
            }
            if (config.ReserveDrams == null)
            {
                config.ReserveDrams = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                config.ReserveDrams = new Dictionary<string, int>(config.ReserveDrams, StringComparer.OrdinalIgnoreCase);
            }
        }

        private static List<LiquidContainer> CollectContainers(GameObject actor, AutopilotLiquidConfig config, AutopilotLiquidReport report)
        {
            List<GameObject> objects;
            if (config.IncludeEquipment)
            {
                objects = actor.GetInventoryDirectAndEquipment();
            }
            else
            {
                Inventory inventory = actor.GetPart<Inventory>();
                objects = inventory == null
                    ? new List<GameObject>()
                    : inventory.GetObjectsDirect();
            }
            List<LiquidContainer> result = new List<LiquidContainer>();
            // GameObject.ID is lazy and reading it can write a persistent ID into
            // the object. Preview must be observational, so deduplicate strictly
            // by reference identity instead.
            HashSet<GameObject> seen = new HashSet<GameObject>(ReferenceGameObjectComparer.Instance);

            for (int i = 0; i < objects.Count; i++)
            {
                GameObject item = objects[i];
                AddContainer(actor, item, item == null ? null : item.LiquidVolume, false, config, report, result, seen, "container");

                if (config.IncludeSocketedCells && item != null)
                {
                    EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
                    GameObject cell = socket == null ? null : socket.Cell;
                    if (GameObject.Validate(ref cell))
                    {
                        AddContainer(actor, cell, cell.LiquidVolume, true, config, report, result, seen, "socketed cell in " + DescribeStable(item));
                    }
                }
            }

            return result;
        }

        private static void AddContainer(
            GameObject actor,
            GameObject item,
            LiquidVolume volume,
            bool socketedCell,
            AutopilotLiquidConfig config,
            AutopilotLiquidReport report,
            List<LiquidContainer> result,
            HashSet<GameObject> seen,
            string note)
        {
            report.ContainersScanned++;

            string currentLiquidId = string.Empty;
            if (volume != null && volume.Volume > 0)
            {
                if (!TryGetSupportedPureLiquidId(volume, out currentLiquidId))
                {
                    // Product boundary: rare, unknown, and mixed liquids never
                    // enter collection, grouping, preview, or transaction code.
                    report.UnsupportedLiquidsIgnored++;
                    return;
                }
            }
            else if (volume != null
                && volume.ComponentLiquids != null
                && volume.ComponentLiquids.Count > 0)
            {
                report.UnsupportedLiquidsIgnored++;
                return;
            }

            string skipReason;
            if (!IsSafeLiquidContainer(actor, item, volume, config, out skipReason))
            {
                AddSkip(report, item, skipReason);
                return;
            }

            if (!seen.Add(item))
            {
                return;
            }

            LiquidContainer container = new LiquidContainer
            {
                Item = item,
                Volume = volume,
                CurrentVolume = volume.Volume,
                CurrentLiquidId = currentLiquidId,
                SocketedCell = socketedCell,
                LiquidFueledCell = item.HasPart<LiquidFueledEnergyCell>(),
                ExecutionSourceAllowed = AutopilotLiquidTransaction.IsExecutionSourceAllowed(item),
                ExecutionTargetAllowed = AutopilotLiquidTransaction.IsExecutionTargetAllowed(item),
                Note = note
            };
            result.Add(container);

            if (container.CurrentVolume > 0)
            {
                report.LiquidContainers++;
            }
            else
            {
                report.EmptyContainers++;
            }
        }

        private static Dictionary<string, LiquidGroup> BuildGroups(List<LiquidContainer> containers, AutopilotLiquidConfig config, AutopilotLiquidReport report)
        {
            Dictionary<string, LiquidGroup> groups = new Dictionary<string, LiquidGroup>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < containers.Count; i++)
            {
                LiquidContainer container = containers[i];
                if (container.CurrentVolume <= 0)
                {
                    continue;
                }

                string liquidId = container.CurrentLiquidId;
                if (!IsKnownSafeLiquidId(liquidId))
                {
                    report.UnsupportedLiquidsIgnored++;
                    continue;
                }
                if (!IsLiquidIncluded(liquidId, config))
                {
                    AddSkip(report, container.Item, "liquid not enabled: " + liquidId);
                    continue;
                }

                LiquidGroup group;
                if (!groups.TryGetValue(liquidId, out group))
                {
                    group = new LiquidGroup
                    {
                        LiquidId = liquidId,
                        Category = GetLiquidCategory(liquidId),
                        Reserve = GetReserve(liquidId, config)
                    };
                    groups[liquidId] = group;
                }
                group.Containers.Add(container);
            }

            if (config.UseEmptyContainers)
            {
                foreach (LiquidGroup group in groups.Values)
                {
                    for (int i = 0; i < containers.Count; i++)
                    {
                        LiquidContainer container = containers[i];
                        if (container.CurrentVolume == 0 && IsContainerCompatibleForLiquid(container, group.LiquidId, config))
                        {
                            group.Containers.Add(container);
                        }
                    }
                }
            }

            return groups;
        }

        private static List<LiquidGroup> SortGroups(Dictionary<string, LiquidGroup> groups)
        {
            List<LiquidGroup> list = new List<LiquidGroup>(groups.Values);
            list.Sort((a, b) => GetTotalVolume(b).CompareTo(GetTotalVolume(a)));
            return list;
        }

        private static int GetTotalVolume(LiquidGroup group)
        {
            int total = 0;
            for (int i = 0; i < group.Containers.Count; i++)
            {
                total += Math.Max(0, group.Containers[i].CurrentVolume);
            }
            return total;
        }

        private static int GetTotalVolume(List<LiquidContainer> containers)
        {
            int total = 0;
            for (int i = 0; i < containers.Count; i++)
            {
                total += Math.Max(0, containers[i].CurrentVolume);
            }
            return total;
        }

        private static void ProcessGroup(
            AutopilotSafetyContext context,
            LiquidGroup group,
            AutopilotLiquidConfig config,
            AutopilotLiquidReport report)
        {
            bool execute = context.Execute;
            string executionBlockReason;
            if (!IsExecutionSafeLiquid(group.LiquidId, out executionBlockReason))
            {
                report.UnsupportedLiquidsIgnored++;
                for (int i = 0; i < group.Containers.Count; i++)
                {
                    AddSkip(report, group.Containers[i].Item, "unsupported liquid removed before planning: " + executionBlockReason);
                }
                return;
            }

            List<LiquidContainer> containers = new List<LiquidContainer>();
            for (int i = 0; i < group.Containers.Count; i++)
            {
                LiquidContainer container = group.Containers[i];
                if (execute)
                {
                    string refreshReason;
                    if (!TryRefreshExecutionContainer(container, out refreshReason))
                    {
                        report.ExecutionPolicySkips++;
                        AddSkip(report, container == null ? null : container.Item, "live liquid container skipped: " + refreshReason);
                        continue;
                    }
                }
                if (execute && container.SocketedCell)
                {
                    report.ExecutionPolicySkips++;
                    AddSkip(report, container.Item, "socketed liquid cell is preview-only; remove it before liquid consolidation");
                    continue;
                }
                if (!execute && container.SocketedCell)
                {
                    report.PreviewOnlyCandidates++;
                    AddSkip(report, container.Item, "socketed liquid cell is execution-restricted");
                }
                if (execute && !container.ExecutionSourceAllowed && !container.ExecutionTargetAllowed)
                {
                    report.ExecutionPolicySkips++;
                    AddSkip(report, container.Item, "functional or nonstandard liquid object is preview-only");
                    continue;
                }
                if (!execute && (!container.ExecutionSourceAllowed || !container.ExecutionTargetAllowed))
                {
                    report.PreviewOnlyCandidates++;
                    string role = container.ExecutionTargetAllowed ? "target-only" : "preview-only";
                    AddSkip(report, container.Item, "liquid execution role is " + role);
                }
                if (IsContainerCompatibleForLiquid(container, group.LiquidId, config))
                {
                    containers.Add(container);
                }
                else
                {
                    AddSkip(report, container.Item, "container not safe for " + group.LiquidId);
                }
            }

            if (containers.Count < 2)
            {
                return;
            }

            containers.Sort((a, b) => ScoreContainer(b, group.LiquidId, config).CompareTo(ScoreContainer(a, group.LiquidId, config)));
            LiquidContainer reserveContainer = PickReserveContainer(containers, group.Reserve);

            int before = GetTotalVolume(containers);
            int transfersBefore = report.PlannedTransfers;
            Consolidate(context, containers, reserveContainer, group.Reserve, group.LiquidId, config, report);
            int transfers = report.PlannedTransfers - transfersBefore;
            if (transfers <= 0)
            {
                return;
            }

            report.Groups++;
            report.GroupSummaries.Add(group.LiquidId + " (" + group.Category + "): " + before + " dram(s), reserve " + group.Reserve + ", transfer(s) " + transfers);
        }

        private static void Consolidate(
            AutopilotSafetyContext context,
            List<LiquidContainer> containers,
            LiquidContainer reserveContainer,
            int reserve,
            string liquidId,
            AutopilotLiquidConfig config,
            AutopilotLiquidReport report)
        {
            bool execute = context.Execute;
            for (int targetIndex = 0; targetIndex < containers.Count; targetIndex++)
            {
                LiquidContainer target = containers[targetIndex];
                int space = GetTargetSpace(target, reserveContainer, reserve, execute);
                if (space <= 0)
                {
                    continue;
                }

                for (int sourceIndex = containers.Count - 1; sourceIndex > targetIndex && space > 0; sourceIndex--)
                {
                    if (report.PlannedTransfers >= config.MaxTransfersPerRun)
                    {
                        AddSkip(report, target.Item, "maxTransfersPerRun reached");
                        return;
                    }

                    LiquidContainer source = containers[sourceIndex];
                    int available = GetSourceAvailable(source, reserveContainer, reserve, execute);
                    if (available <= 0)
                    {
                        continue;
                    }

                    int amount = Math.Min(space, available);
                    if (amount <= 0)
                    {
                        continue;
                    }

                    string description = amount + " dram(s) " + liquidId + " from " + DescribeContainer(source) + " -> " + DescribeContainer(target);
                    report.PlannedTransfers++;
                    report.PlannedDrams += amount;
                    AddTransfer(report, description);

                    bool transferAccepted = !execute;
                    if (execute && Transfer(context, source, target, amount, liquidId, report))
                    {
                        report.CompletedTransfers++;
                        report.CompletedDrams += amount;
                        transferAccepted = true;
                    }
                    else if (execute)
                    {
                        // A transaction rejection or failure terminates this
                        // whole run. Continuing could amplify a single stale or
                        // partially recovered state into multiple containers.
                        return;
                    }

                    if (transferAccepted)
                    {
                        string sourceLiquid = source.CurrentLiquidId;
                        source.CurrentVolume -= amount;
                        if (source.CurrentVolume <= 0)
                        {
                            source.CurrentVolume = 0;
                            source.CurrentLiquidId = string.Empty;
                        }
                        if (target.CurrentVolume <= 0 && !string.IsNullOrEmpty(sourceLiquid))
                        {
                            target.CurrentLiquidId = sourceLiquid;
                        }
                        target.CurrentVolume += amount;
                    }

                    space = GetTargetSpace(target, reserveContainer, reserve, execute);
                }
            }
        }

        private static bool Transfer(
            AutopilotSafetyContext context,
            LiquidContainer source,
            LiquidContainer target,
            int amount,
            string liquidId,
            AutopilotLiquidReport report)
        {
            string failure;
            bool possiblePartial;
            bool transferred = AutopilotLiquidTransaction.TryTransfer(
                context,
                source == null ? null : source.Item,
                source == null ? null : source.Volume,
                source == null ? 0 : source.CurrentVolume,
                source != null && source.LiquidFueledCell,
                target == null ? null : target.Item,
                target == null ? null : target.Volume,
                target == null ? 0 : target.CurrentVolume,
                amount,
                liquidId,
                out failure,
                out possiblePartial);
            if (transferred)
            {
                return true;
            }
            return StopAfterTransferFailure(report, source, failure, possiblePartial);
        }

        private static int GetTargetSpace(LiquidContainer target, LiquidContainer reserveContainer, int reserve, bool execute)
        {
            if (target == null || target.Volume == null)
            {
                return 0;
            }
            if (execute && !target.ExecutionTargetAllowed)
            {
                return 0;
            }
            int maxSpace = Math.Max(0, target.Volume.MaxVolume - target.CurrentVolume);
            if (reserveContainer != null && target == reserveContainer && reserve > 0)
            {
                return Math.Min(maxSpace, Math.Max(0, reserve - target.CurrentVolume));
            }
            return maxSpace;
        }

        private static int GetSourceAvailable(LiquidContainer source, LiquidContainer reserveContainer, int reserve, bool execute)
        {
            if (source == null || source.Volume == null)
            {
                return 0;
            }
            if (execute && !source.ExecutionSourceAllowed)
            {
                return 0;
            }
            // A liquid-fueled energy cell is a destination only. Draining charge
            // from it to make another stack tidier would silently change gameplay.
            if (source.LiquidFueledCell)
            {
                return 0;
            }
            if (reserveContainer != null && source == reserveContainer && reserve > 0)
            {
                return Math.Max(0, source.CurrentVolume - reserve);
            }
            return Math.Max(0, source.CurrentVolume);
        }

        private static LiquidContainer PickReserveContainer(List<LiquidContainer> containers, int reserve)
        {
            if (reserve <= 0)
            {
                return null;
            }

            LiquidContainer best = null;
            int bestDelta = int.MaxValue;
            for (int i = 0; i < containers.Count; i++)
            {
                LiquidContainer container = containers[i];
                if (container.LiquidFueledCell || container.Volume.MaxVolume < reserve)
                {
                    continue;
                }

                int delta = Math.Abs(container.CurrentVolume - reserve);
                if (best == null || delta < bestDelta)
                {
                    best = container;
                    bestDelta = delta;
                }
            }
            return best;
        }

        private static int ScoreContainer(LiquidContainer container, string liquidId, AutopilotLiquidConfig config)
        {
            GameObject item = container.Item;
            int score = 0;

            LiquidFueledEnergyCell cell = item.GetPart<LiquidFueledEnergyCell>();
            if (config.FillLiquidFueledCells && cell != null && cell.IsLiquidCollectionCompatible(liquidId))
            {
                score += 100000;
            }
            if (item.IsWorn())
            {
                score += 10000;
                AdjustLiquidWeightWhileWorn adjust = item.GetPart<AdjustLiquidWeightWhileWorn>();
                if (adjust != null && adjust.Factor < 1f)
                {
                    score += 5000 + (int)((1f - adjust.Factor) * 1000f);
                }
            }

            Suspensor suspensor = item.GetPart<Suspensor>();
            if (suspensor != null && suspensor.PercentageForce > 0)
            {
                score += 3000 + suspensor.PercentageForce;
            }
            if (string.IsNullOrEmpty(container.Volume.AutoCollectLiquidType))
            {
                score += 500;
            }
            else
            {
                score -= 500;
            }

            score += container.Volume.MaxVolume * 4;
            score -= Math.Max(0, item.IntrinsicWeight) * 20;
            if (container.CurrentVolume > 0)
            {
                score += 2000 + Math.Min(container.CurrentVolume, container.Volume.MaxVolume) * 8;
            }
            return score;
        }

        private static bool IsSafeLiquidContainer(GameObject actor, GameObject item, LiquidVolume volume, AutopilotLiquidConfig config, out string reason)
        {
            reason = string.Empty;
            if (item == null || volume == null)
            {
                reason = "no liquid volume";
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
            try
            {
                if (item.Physics == null)
                {
                    reason = "missing physics";
                    return false;
                }
                if (item.Count != 1)
                {
                    reason = "stacked liquid object";
                    return false;
                }
                if (item.IsOwned())
                {
                    reason = "owned liquid object";
                    return false;
                }
                if (item.IsTemporary)
                {
                    reason = "temporary liquid object";
                    return false;
                }
                if (item.IsInStasis())
                {
                    reason = "liquid object in stasis";
                    return false;
                }
                if (!item.PhaseMatches(actor))
                {
                    reason = "liquid object is out of phase";
                    return false;
                }
                if (volume.IsOpenVolume())
                {
                    reason = "open liquid volume";
                    return false;
                }
            }
            catch (Exception exception)
            {
                reason = "liquid object safety inspection failed closed: " + exception.Message;
                return false;
            }
            if (item.IsImportant() || item.HasTagOrProperty("QuestItem"))
            {
                reason = "important or quest item";
                return false;
            }
            if (!item.Understood())
            {
                reason = "unidentified liquid container";
                return false;
            }
            if (item.IsCreature)
            {
                reason = "creature";
                return false;
            }
            if (volume.MaxVolume <= 0)
            {
                reason = "not a container";
                return false;
            }
            if (volume.EffectivelySealed())
            {
                reason = "sealed";
                return false;
            }
            if (volume.Volume > 0 && !volume.IsPureLiquid())
            {
                reason = "not pure liquid";
                return false;
            }
            if (volume.Volume > 0)
            {
                string liquidId;
                if (!TryGetSupportedPureLiquidId(volume, out liquidId))
                {
                    reason = "unsupported or mixed liquid";
                    return false;
                }
                if (IsExcluded(liquidId, config))
                {
                    reason = "excluded liquid " + liquidId;
                    return false;
                }
            }
            return true;
        }

        private static bool IsContainerCompatibleForLiquid(LiquidContainer container, string liquidId, AutopilotLiquidConfig config)
        {
            if (container == null || container.Item == null || container.Volume == null)
            {
                return false;
            }
            if (container.CurrentVolume > 0 && !string.Equals(container.CurrentLiquidId, liquidId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            LiquidFueledEnergyCell cell = container.Item.GetPart<LiquidFueledEnergyCell>();
            if (cell != null)
            {
                return config.FillLiquidFueledCells && cell.IsLiquidCollectionCompatible(liquidId);
            }

            try
            {
                BaseLiquid definition = LiquidVolume.GetLiquid(liquidId);
                return definition != null
                    && definition.GetType().Assembly == typeof(LiquidVolume).Assembly
                    && definition.SafeContainer(container.Item);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryRefreshExecutionContainer(LiquidContainer container, out string reason)
        {
            reason = string.Empty;
            if (container == null
                || !GameObject.Validate(container.Item)
                || container.Volume == null
                || !ReferenceEquals(container.Item.LiquidVolume, container.Volume)
                || !ReferenceEquals(container.Volume.ParentObject, container.Item))
            {
                reason = "object or LiquidVolume identity changed";
                return false;
            }

            LiquidVolume volume = container.Volume;
            if (volume.ComponentLiquids == null
                || volume.Volume < 0
                || volume.MaxVolume <= 0
                || volume.Volume > volume.MaxVolume)
            {
                reason = "live liquid volume is invalid";
                return false;
            }

            string liquidId = string.Empty;
            if (volume.Volume > 0)
            {
                if (!TryGetSupportedPureLiquidId(volume, out liquidId))
                {
                    reason = "live contents are mixed, unknown, special, dangerous, or mod-provided";
                    return false;
                }
            }
            else if (volume.ComponentLiquids.Count != 0)
            {
                reason = "empty live container retained a composition";
                return false;
            }

            // BuildGroups intentionally shares one wrapper for an empty
            // container among candidate groups. Preview mutates that wrapper as
            // virtual state. Execution refreshes it from live state at each
            // group boundary so a callback or prior vanilla transfer cannot
            // leave a later group with a stale empty-container view.
            container.CurrentVolume = volume.Volume;
            container.CurrentLiquidId = liquidId;
            container.LiquidFueledCell = container.Item.HasPart<LiquidFueledEnergyCell>();
            container.ExecutionSourceAllowed = AutopilotLiquidTransaction.IsExecutionSourceAllowed(container.Item);
            container.ExecutionTargetAllowed = AutopilotLiquidTransaction.IsExecutionTargetAllowed(container.Item);
            return true;
        }

        private static bool TryGetSupportedPureLiquidId(LiquidVolume volume, out string liquidId)
        {
            liquidId = string.Empty;
            try
            {
                if (volume == null || volume.Volume <= 0 || volume.ComponentLiquids == null || volume.ComponentLiquids.Count != 1)
                {
                    return false;
                }
                foreach (KeyValuePair<string, int> component in volume.ComponentLiquids)
                {
                    liquidId = component.Value == 1000 ? component.Key ?? string.Empty : string.Empty;
                    return IsKnownSafeLiquidId(liquidId)
                        && IsRegisteredKnownSafeLiquid(liquidId);
                }
                return false;
            }
            catch
            {
                liquidId = string.Empty;
                return false;
            }
        }

        internal static bool IsKnownSafeLiquidId(string liquidId)
        {
            return !string.IsNullOrEmpty(liquidId)
                && KnownSafeLiquidTypes.ContainsKey(liquidId);
        }

        internal static bool IsRegisteredKnownSafeLiquid(string liquidId)
        {
            try
            {
                string expectedType;
                if (string.IsNullOrEmpty(liquidId)
                    || !KnownSafeLiquidTypes.TryGetValue(liquidId, out expectedType)
                    || !LiquidVolume.isValidLiquid(liquidId))
                {
                    return false;
                }
                BaseLiquid definition = LiquidVolume.GetLiquid(liquidId);
                return definition != null
                    && definition.GetType().Assembly == typeof(LiquidVolume).Assembly
                    && string.Equals(definition.GetType().FullName, expectedType, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static string GetLiquidCategory(string liquidId)
        {
            return IsKnownSafeLiquidId(liquidId) ? liquidId.ToLowerInvariant() : string.Empty;
        }

        private static bool IsLiquidIncluded(string liquidId, AutopilotLiquidConfig config)
        {
            // includeLiquids remains readable for schema-v1 compatibility, but
            // it can no longer widen or narrow the product policy. Every one of
            // the 18 known-safe IDs is enabled unless the user explicitly opts
            // it out through excludeLiquids. In particular, legacy entries such
            // as acid/lava/other never become executable.
            return IsKnownSafeLiquidId(liquidId)
                && !IsExcluded(liquidId, config);
        }

        private static bool IsExcluded(string liquidId, AutopilotLiquidConfig config)
        {
            if (string.IsNullOrEmpty(liquidId))
            {
                return true;
            }
            for (int i = 0; i < config.ExcludeLiquids.Count; i++)
            {
                if (config.ExcludeLiquids[i].EqualsNoCase(liquidId))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsExecutionSafeLiquid(string liquidId, out string reason)
        {
            reason = string.Empty;
            if (string.IsNullOrEmpty(liquidId))
            {
                reason = "unidentified liquid";
                return false;
            }

            if (!IsKnownSafeLiquidId(liquidId))
            {
                reason = "liquid is outside the known-safe allowlist";
                return false;
            }

            if (!IsRegisteredKnownSafeLiquid(liquidId))
            {
                reason = "liquid definition is missing, replaced, or not the expected vanilla type: " + liquidId;
                return false;
            }

            return true;
        }

        private static bool StopAfterTransferFailure(
            AutopilotLiquidReport report,
            LiquidContainer source,
            string failure,
            bool possiblePartial)
        {
            if (string.IsNullOrEmpty(failure))
            {
                failure = "liquid transaction failed without a diagnostic";
            }

            report.PossiblePartial = report.PossiblePartial || possiblePartial;
            if (possiblePartial)
            {
                report.BlockReason = failure.StartsWith("possible-partial:", StringComparison.OrdinalIgnoreCase)
                    ? failure
                    : "possible-partial: " + failure;
            }
            else
            {
                report.BlockReason = "liquid transaction stopped before later transfers: " + failure;
            }

            report.Blocked = true;
            AutopilotLog.Warn(report.BlockReason + "; no rollback was attempted and later liquid transfers were stopped");
            AddSkip(report, source == null ? null : source.Item, report.BlockReason);
            return false;
        }

        private static int GetReserve(string liquidId, AutopilotLiquidConfig config)
        {
            int reserve;
            if (config.ReserveDrams.TryGetValue(liquidId, out reserve))
            {
                return Math.Max(0, reserve);
            }
            if (config.ReserveDrams.TryGetValue(GetLiquidCategory(liquidId), out reserve))
            {
                return Math.Max(0, reserve);
            }
            return 0;
        }

        private static string DescribeContainer(LiquidContainer container)
        {
            string extra = container.SocketedCell ? ", " + container.Note : string.Empty;
            return DescribeStable(container.Item) + " [" + container.CurrentVolume + "/" + container.Volume.MaxVolume + " drams" + extra + "]";
        }

        private static void AddTransfer(AutopilotLiquidReport report, string description)
        {
            if (report.Transfers.Count < 80)
            {
                report.Transfers.Add(description);
            }
        }

        private static void AddSkip(AutopilotLiquidReport report, GameObject item, string reason)
        {
            if (string.IsNullOrEmpty(reason) || reason == "no liquid volume")
            {
                return;
            }

            string blueprint = DescribeStable(item);
            string key = blueprint + "\n" + reason;
            for (int i = 0; i < report.Skips.Count; i++)
            {
                if (report.Skips[i].Key == key)
                {
                    report.Skips[i].Count++;
                    return;
                }
            }

            if (report.Skips.Count >= 24)
            {
                return;
            }

            string label = DescribeStable(item);
            report.Skips.Add(new AutopilotSkipSample
            {
                Key = key,
                Text = label + ": " + reason,
                Count = 1
            });
        }

        private static string DescribeStable(GameObject item)
        {
            if (item == null)
            {
                return "<null>";
            }
            try
            {
                if (!item.Understood())
                {
                    return "<unidentified item>";
                }
                return string.IsNullOrEmpty(item.Blueprint) ? "<unknown>" : item.Blueprint;
            }
            catch
            {
                return "<unreadable item>";
            }
        }
    }
}
