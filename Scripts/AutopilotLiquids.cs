using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotLiquidConfig
    {
        public int Version { get; set; } = 1;
        public bool Enabled { get; set; } = true;
        public string Notes { get; set; }
        public List<string> IncludeLiquids { get; set; } = new List<string> { "water", "blood", "oil", "honey", "cider", "acid", "lava", "other" };
        public List<string> ExcludeLiquids { get; set; } = new List<string> { "neutronflux" };
        public Dictionary<string, int> ReserveDrams { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public bool FillLiquidFueledCells { get; set; } = true;
        public bool UseEmptyContainers { get; set; } = true;
        public bool IncludeEquipment { get; set; } = true;
        public bool IncludeSocketedCells { get; set; } = true;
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
                    return "completed " + CompletedTransfers + " transfer(s), " + CompletedDrams + " dram(s).";
                }
                return "planned " + PlannedTransfers + " transfer(s), " + PlannedDrams + " dram(s), across " + Groups + " liquid group(s).";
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
        internal const string TransferSafetyPauseReason = "safe-paused: liquid transfer is disabled until transaction conservation is verified";

        // Batch 0A safety gate. Keep this separate from the user's liquid-rule
        // setting: disabling the gate requires the transaction implementation to
        // pass the P0-10 conservation and rollback tests first.
        private static readonly bool LiquidTransfersSafePaused = true;

        private sealed class LiquidContainer
        {
            public GameObject Item;
            public LiquidVolume Volume;
            public int CurrentVolume;
            public string CurrentLiquidId;
            public bool SocketedCell;
            public bool LiquidFueledCell;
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
            return BuildReport(actor, execute: false);
        }

        public static AutopilotLiquidReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true);
        }

        private static AutopilotLiquidReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotLiquidReport report = new AutopilotLiquidReport
            {
                Executed = execute
            };

            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }

            AutopilotAutomationSettingsFile validatedSettings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out validatedSettings, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings safe-paused: " + settingsError;
                return report;
            }

            if (execute && LiquidTransfersSafePaused)
            {
                report.Blocked = true;
                report.BlockReason = TransferSafetyPauseReason;
                AutopilotLog.Warn("Liquid execution " + TransferSafetyPauseReason + ". Preview and conservative safe stacking remain available.");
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

            List<LiquidContainer> containers = CollectContainers(actor, config, report);
            Dictionary<string, LiquidGroup> groups = BuildGroups(containers, config, report);

            foreach (LiquidGroup group in SortGroups(groups))
            {
                ProcessGroup(actor, group, config, report, execute);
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
                if (status != AutopilotConfigReadStatus.Valid
                    && status != AutopilotConfigReadStatus.ValidEmpty)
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
            List<GameObject> objects = config.IncludeEquipment ? actor.GetInventoryAndEquipment() : actor.GetInventory();
            List<LiquidContainer> result = new List<LiquidContainer>();
            HashSet<string> seen = new HashSet<string>();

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
                        AddContainer(actor, cell, cell.LiquidVolume, true, config, report, result, seen, "socketed cell in " + AutopilotItemFacts.GetCleanDisplayName(item));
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
            HashSet<string> seen,
            string note)
        {
            report.ContainersScanned++;

            string skipReason;
            if (!IsSafeLiquidContainer(actor, item, volume, config, out skipReason))
            {
                AddSkip(report, item, skipReason);
                return;
            }

            string key = item.ID ?? item.Blueprint + ":" + result.Count;
            if (!seen.Add(key))
            {
                return;
            }

            LiquidContainer container = new LiquidContainer
            {
                Item = item,
                Volume = volume,
                CurrentVolume = volume.Volume,
                CurrentLiquidId = volume.Volume > 0 ? GetLiquidId(volume) : string.Empty,
                SocketedCell = socketedCell,
                LiquidFueledCell = item.HasPart<LiquidFueledEnergyCell>(),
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

                string liquidId = GetLiquidId(container.Volume);
                if (string.IsNullOrEmpty(liquidId))
                {
                    AddSkip(report, container.Item, "could not identify liquid");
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

        private static void ProcessGroup(GameObject actor, LiquidGroup group, AutopilotLiquidConfig config, AutopilotLiquidReport report, bool execute)
        {
            List<LiquidContainer> containers = new List<LiquidContainer>();
            for (int i = 0; i < group.Containers.Count; i++)
            {
                LiquidContainer container = group.Containers[i];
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

            int before = GetTotalVolume(group);
            int transfersBefore = report.PlannedTransfers;
            Consolidate(actor, containers, reserveContainer, group.Reserve, group.LiquidId, config, report, execute);
            int transfers = report.PlannedTransfers - transfersBefore;
            if (transfers <= 0)
            {
                return;
            }

            report.Groups++;
            report.GroupSummaries.Add(group.LiquidId + " (" + group.Category + "): " + before + " dram(s), reserve " + group.Reserve + ", transfer(s) " + transfers);
        }

        private static void Consolidate(
            GameObject actor,
            List<LiquidContainer> containers,
            LiquidContainer reserveContainer,
            int reserve,
            string liquidId,
            AutopilotLiquidConfig config,
            AutopilotLiquidReport report,
            bool execute)
        {
            for (int targetIndex = 0; targetIndex < containers.Count; targetIndex++)
            {
                LiquidContainer target = containers[targetIndex];
                int space = GetTargetSpace(target, reserveContainer, reserve);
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
                    int available = GetSourceAvailable(source, reserveContainer, reserve);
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
                    if (execute && Transfer(actor, source, target, amount, report))
                    {
                        report.CompletedTransfers++;
                        report.CompletedDrams += amount;
                        transferAccepted = true;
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

                    space = GetTargetSpace(target, reserveContainer, reserve);
                }
            }
        }

        private static bool Transfer(GameObject actor, LiquidContainer source, LiquidContainer target, int amount, AutopilotLiquidReport report)
        {
            // Defense in depth for Batch 0A. The public execution path is already
            // stopped in BuildReport, but no future caller may reach Split/MixWith
            // while the transaction remains unverified.
            if (LiquidTransfersSafePaused)
            {
                AddSkip(report, source == null ? null : source.Item, TransferSafetyPauseReason);
                return false;
            }

            try
            {
                if (!GameObject.Validate(ref source.Item) || !GameObject.Validate(ref target.Item))
                {
                    AddSkip(report, source.Item, "invalid source or target during transfer");
                    return false;
                }
                if (source.Volume == null || target.Volume == null || source.Volume.Volume <= 0)
                {
                    AddSkip(report, source.Item, "source or target liquid volume unavailable during transfer");
                    return false;
                }

                int beforeTarget = target.Volume.Volume;
                LiquidVolume split = source.Volume.Split(amount);
                if (split == null || split.Volume <= 0)
                {
                    AddSkip(report, source.Item, "Split returned no liquid");
                    return false;
                }

                if (!target.Volume.MixWith(split))
                {
                    try
                    {
                        source.Volume.MixWith(split);
                    }
                    catch
                    {
                    }

                    AddSkip(report, target.Item, "MixWith returned false");
                    return false;
                }
                return target.Volume.Volume > beforeTarget || amount == 0;
            }
            catch (Exception exception)
            {
                AddSkip(report, source.Item, "transfer exception: " + exception.Message);
                AutopilotLog.Error("Liquid transfer failed: " + DescribeContainer(source) + " -> " + DescribeContainer(target), exception);
                return false;
            }
        }

        private static int GetTargetSpace(LiquidContainer target, LiquidContainer reserveContainer, int reserve)
        {
            if (target == null || target.Volume == null)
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

        private static int GetSourceAvailable(LiquidContainer source, LiquidContainer reserveContainer, int reserve)
        {
            if (source == null || source.Volume == null)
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
            if (item.IsImportant() || item.HasTagOrProperty("QuestItem"))
            {
                reason = "important or quest item";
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
                string liquidId = GetLiquidId(volume);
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
                return container.Item.IsSafeContainerForLiquid(liquidId) && LiquidVolume.IsGameObjectSafeContainerForLiquid(container.Item, liquidId);
            }
            catch
            {
                return false;
            }
        }

        private static string GetLiquidId(LiquidVolume volume)
        {
            try
            {
                return volume.GetPrimaryLiquidID() ?? volume.Primary ?? string.Empty;
            }
            catch
            {
                return volume.Primary ?? string.Empty;
            }
        }

        private static string GetLiquidCategory(string liquidId)
        {
            if (liquidId.EqualsNoCase("water")
                || liquidId.EqualsNoCase("blood")
                || liquidId.EqualsNoCase("oil")
                || liquidId.EqualsNoCase("honey")
                || liquidId.EqualsNoCase("cider")
                || liquidId.EqualsNoCase("acid")
                || liquidId.EqualsNoCase("lava"))
            {
                return liquidId.ToLowerInvariant();
            }
            return "other";
        }

        private static bool IsLiquidIncluded(string liquidId, AutopilotLiquidConfig config)
        {
            if (IsExcluded(liquidId, config))
            {
                return false;
            }

            string category = GetLiquidCategory(liquidId);
            for (int i = 0; i < config.IncludeLiquids.Count; i++)
            {
                string include = config.IncludeLiquids[i];
                if (include.EqualsNoCase(liquidId) || include.EqualsNoCase(category))
                {
                    return true;
                }
            }
            return false;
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
            return AutopilotItemFacts.GetCleanDisplayName(container.Item) + " [" + container.CurrentVolume + "/" + container.Volume.MaxVolume + " drams" + extra + "]";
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

            string blueprint = item == null ? "<null>" : item.Blueprint ?? "<unknown>";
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

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(new AutopilotSkipSample
            {
                Key = key,
                Text = label + ": " + reason,
                Count = 1
            });
        }
    }
}
