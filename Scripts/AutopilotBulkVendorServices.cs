using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;
using XRL.World.Parts.Skill;
using XRL.World.Tinkering;

namespace QudAutopilot
{
    internal enum AutopilotVendorServiceKind
    {
        Repair,
        Recharge
    }

    internal sealed class AutopilotBulkVendorReport
    {
        public AutopilotVendorServiceKind Kind;
        public bool ExecutionRequested;
        public bool Blocked;
        public string BlockReason;
        public string StopReason;
        public bool PossiblePartial;
        public int ObjectsScanned;
        public int Candidates;
        public int CandidateUnits;
        public long EstimatedCost;
        public int Completed;
        public int CompletedUnits;
        public int CompletedParts;
        public int Skipped;
        public int Failed;
        public int RareLiquidSkipped;
        public long ActualCost;
        public readonly List<string> Details = new List<string>();
        public readonly List<string> Skips = new List<string>();

        public string ServiceName => Kind == AutopilotVendorServiceKind.Repair ? "repair" : "recharge";

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                if (!ExecutionRequested)
                {
                    return "planned " + Candidates + " candidate(s), " + CandidateUnits
                        + " unit(s), estimated " + EstimatedCost + " dram(s).";
                }

                string result = "completed " + Completed + " candidate(s), " + CompletedUnits
                    + " unit(s); skipped " + Skipped + "; failed " + Failed
                    + "; paid " + ActualCost + " dram(s)";
                if (!string.IsNullOrEmpty(StopReason))
                {
                    result += "; stopped: " + StopReason;
                }
                return result + ".";
            }
        }

        public string BuildConfirmationText()
        {
            return "Qud Autopilot found " + Candidates + " " + ServiceName + " candidate(s) ("
                + CandidateUnits + " unit(s)).\n\nEstimated total: {{C|" + EstimatedCost + "}} "
                + (EstimatedCost == 1 ? "dram" : "drams") + " of fresh water.\n\n"
                + "The batch uses sequential vanilla-equivalent transactions. If a later item fails or water runs out, earlier services stay committed. Continue?";
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Bulk vendor " + ServiceName + " " + (ExecutionRequested ? "run" : "preview"));
            builder.AppendLine("Objects scanned: " + ObjectsScanned);
            builder.AppendLine("Candidates: " + Candidates);
            builder.AppendLine("Candidate units: " + CandidateUnits);
            builder.AppendLine("Estimated cost: " + EstimatedCost);
            builder.AppendLine("Completed candidates: " + Completed);
            builder.AppendLine("Completed units: " + CompletedUnits);
            builder.AppendLine("Completed rechargeable parts: " + CompletedParts);
            builder.AppendLine("Skipped: " + Skipped);
            builder.AppendLine("Failed: " + Failed);
            builder.AppendLine("Rare/mixed liquid objects excluded before planning: " + RareLiquidSkipped);
            builder.AppendLine("Actual cost: " + ActualCost);
            builder.AppendLine("Possible partial result: " + PossiblePartial);
            builder.AppendLine("Risk model: sequential vanilla-risk-equivalent transactions; completed earlier services are never rolled back.");
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }
            if (!string.IsNullOrEmpty(StopReason))
            {
                builder.AppendLine("Stopped: " + StopReason);
            }
            if (Details.Count > 0)
            {
                builder.AppendLine("Candidates/results:");
                for (int i = 0; i < Details.Count; i++)
                {
                    builder.AppendLine("- " + Details[i]);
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

    internal static class AutopilotBulkVendorServices
    {
        private const ulong BulkTraderServicesWorkshopId = 3424547553UL;
        private const string BulkTraderServicesModId = "repairall";
        private const int MaximumTraversalDepth = 12;
        private const int MaximumObjectsScanned = 4096;
        private const int MaximumSamples = 32;

        private sealed class RepairTarget
        {
            public GameObject Item;
            public int Units;
            public int EstimatedCost;
        }

        private sealed class RechargeTarget
        {
            public GameObject Root;
            public GameObject MembershipOwner;
            public bool SocketedCell;
            public int Units;
            public long EstimatedCost;
        }

        private sealed class ServicePlan
        {
            public Tinkering_Repair RepairSkill;
            public readonly List<RepairTarget> Repairs = new List<RepairTarget>();
            public readonly List<RechargeTarget> Recharges = new List<RechargeTarget>();
        }

        public static AutopilotBulkVendorReport PreviewRepairAll(GameObject actor, GameObject trader)
        {
            return BuildNoThrow(actor, trader, AutopilotVendorServiceKind.Repair, execute: false);
        }

        public static AutopilotBulkVendorReport RunRepairAll(GameObject actor, GameObject trader)
        {
            return BuildNoThrow(actor, trader, AutopilotVendorServiceKind.Repair, execute: true);
        }

        public static AutopilotBulkVendorReport PreviewRechargeAll(GameObject actor, GameObject trader)
        {
            return BuildNoThrow(actor, trader, AutopilotVendorServiceKind.Recharge, execute: false);
        }

        public static AutopilotBulkVendorReport RunRechargeAll(GameObject actor, GameObject trader)
        {
            return BuildNoThrow(actor, trader, AutopilotVendorServiceKind.Recharge, execute: true);
        }

        internal static bool ExternalImplementationIsActive()
        {
            try
            {
                ModInfo workshopMod = ModManager.GetMod(BulkTraderServicesWorkshopId);
                if (workshopMod != null && workshopMod.IsEnabled)
                {
                    return true;
                }

                ModInfo idMod = ModManager.GetMod(BulkTraderServicesModId);
                return idMod != null && idMod.IsEnabled;
            }
            catch (Exception exception)
            {
                // Coexistence uncertainty must not produce duplicate bulk transactions.
                AutopilotLog.Debug("Bulk vendor external-mod detection failed closed: " + exception.Message);
                return true;
            }
        }

        private static AutopilotBulkVendorReport BuildNoThrow(
            GameObject actor,
            GameObject trader,
            AutopilotVendorServiceKind kind,
            bool execute)
        {
            AutopilotBulkVendorReport report = new AutopilotBulkVendorReport
            {
                Kind = kind,
                ExecutionRequested = execute
            };

            try
            {
                ServicePlan plan;
                if (!TryBuildPlan(actor, trader, kind, report, out plan))
                {
                    return report;
                }
                if (!execute)
                {
                    return report;
                }

                if (kind == AutopilotVendorServiceKind.Repair)
                {
                    ExecuteRepairs(actor, trader, plan, report);
                }
                else
                {
                    ExecuteRecharges(actor, trader, plan, report);
                }
                return report;
            }
            catch (Exception exception)
            {
                report.Blocked = true;
                report.Failed++;
                report.PossiblePartial = execute && report.ActualCost > 0;
                report.BlockReason = "bulk vendor " + report.ServiceName + " failed: " + exception.Message;
                report.StopReason = report.BlockReason;
                AutopilotLog.Error("Bulk vendor " + report.ServiceName
                    + " stopped; completed earlier services were not rolled back", exception);
                return report;
            }
        }

        private static bool TryBuildPlan(
            GameObject actor,
            GameObject trader,
            AutopilotVendorServiceKind kind,
            AutopilotBulkVendorReport report,
            out ServicePlan plan)
        {
            plan = new ServicePlan();
            string contextError;
            if (!ValidateContext(actor, trader, out contextError))
            {
                report.Blocked = true;
                report.BlockReason = contextError;
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings safe-paused: " + settingsError;
                return false;
            }
            if (!settings.Trade.BulkVendorServices)
            {
                report.Blocked = true;
                report.BlockReason = "bulk vendor services are disabled";
                return false;
            }
            if (ExternalImplementationIsActive())
            {
                report.Blocked = true;
                report.BlockReason = "Workshop 3424547553 / repairall is active; Qud Autopilot deferred to it";
                return false;
            }

            if (kind == AutopilotVendorServiceKind.Repair)
            {
                plan.RepairSkill = trader.GetPart<Tinkering_Repair>();
                if (plan.RepairSkill == null)
                {
                    report.Blocked = true;
                    report.BlockReason = Describe(trader) + " does not have Tinkering_Repair";
                    return false;
                }
            }
            else if (!trader.HasSkill("Tinkering_Tinker1"))
            {
                report.Blocked = true;
                report.BlockReason = Describe(trader) + " does not have Tinkering_Tinker1";
                return false;
            }

            List<GameObject> objects;
            string traversalError;
            if (!TryCollectVisibleHeldObjects(actor, out objects, out traversalError))
            {
                report.Blocked = true;
                report.BlockReason = traversalError;
                return false;
            }
            report.ObjectsScanned = objects.Count;

            if (kind == AutopilotVendorServiceKind.Repair)
            {
                BuildRepairPlan(actor, trader, objects, plan, report, allowVanillaCacheMutation: report.ExecutionRequested);
            }
            else
            {
                BuildRechargePlan(actor, trader, objects, plan, report);
            }
            return true;
        }

        private static void BuildRepairPlan(
            GameObject actor,
            GameObject trader,
            List<GameObject> objects,
            ServicePlan plan,
            AutopilotBulkVendorReport report,
            bool allowVanillaCacheMutation)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject item = objects[i];
                if (ContainsRareOrMixedLiquid(item))
                {
                    report.RareLiquidSkipped++;
                    AddSkip(report, item, "rare, unknown, or mixed liquid excluded before repair planning");
                    continue;
                }

                int cost;
                string reason;
                if (!TryGetRepairCost(actor, trader, item, plan.RepairSkill, allowVanillaCacheMutation, out cost, out reason))
                {
                    if (!string.Equals(reason, "not currently repairable", StringComparison.Ordinal))
                    {
                        AddSkip(report, item, reason);
                    }
                    continue;
                }

                int units = Math.Max(1, item.Count);
                plan.Repairs.Add(new RepairTarget
                {
                    Item = item,
                    Units = units,
                    EstimatedCost = cost
                });
                report.Candidates++;
                report.CandidateUnits += units;
                report.EstimatedCost += cost;
                AddDetail(report, Describe(item) + " x" + units + ": estimated " + cost + " dram(s)");
            }
        }

        private static void BuildRechargePlan(
            GameObject actor,
            GameObject trader,
            List<GameObject> objects,
            ServicePlan plan,
            AutopilotBulkVendorReport report)
        {
            int identifyLevel = Tinkering.GetIdentifyLevel(trader);
            HashSet<GameObject> rechargeRoots = new HashSet<GameObject>();

            for (int i = 0; i < objects.Count; i++)
            {
                GameObject item = objects[i];
                if (ContainsRareOrMixedLiquid(item))
                {
                    report.RareLiquidSkipped++;
                    AddSkip(report, item, "rare, unknown, or mixed liquid excluded before recharge planning");
                    continue;
                }
                if (!CanTraderIdentify(item, identifyLevel))
                {
                    AddSkip(report, item, "too complex for this trader to identify");
                    continue;
                }

                AddRechargeTarget(item, item, socketedCell: false, rechargeRoots, plan, report);

                EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
                GameObject cell = socket == null ? null : socket.Cell;
                if (GameObject.Validate(ref cell))
                {
                    if (cell.Count > 1)
                    {
                        AddSkip(report, cell, "stacked cell inside a socket is excluded");
                    }
                    else
                    {
                        AddRechargeTarget(cell, item, socketedCell: true, rechargeRoots, plan, report);
                    }
                }
            }
        }

        private static void AddRechargeTarget(
            GameObject root,
            GameObject owner,
            bool socketedCell,
            HashSet<GameObject> rechargeRoots,
            ServicePlan plan,
            AutopilotBulkVendorReport report)
        {
            if (!GameObject.Validate(root) || !rechargeRoots.Add(root))
            {
                return;
            }

            long totalCost;
            int units;
            string reason;
            if (!TryGetRechargeCost(root, socketedCell, out totalCost, out units, out reason))
            {
                if (!string.Equals(reason, "no charge needed", StringComparison.Ordinal))
                {
                    AddSkip(report, root, reason);
                }
                return;
            }

            plan.Recharges.Add(new RechargeTarget
            {
                Root = root,
                MembershipOwner = owner,
                SocketedCell = socketedCell,
                Units = units,
                EstimatedCost = totalCost
            });
            report.Candidates++;
            report.CandidateUnits += units;
            report.EstimatedCost += totalCost;
            AddDetail(report, Describe(root) + " x" + units + (socketedCell ? " (socketed cell)" : string.Empty)
                + ": estimated " + totalCost + " dram(s)");
        }

        private static void ExecuteRepairs(
            GameObject actor,
            GameObject trader,
            ServicePlan plan,
            AutopilotBulkVendorReport report)
        {
            for (int i = 0; i < plan.Repairs.Count; i++)
            {
                RepairTarget target = plan.Repairs[i];
                string contextError;
                if (!ValidateContext(actor, trader, out contextError))
                {
                    Stop(report, contextError, possiblePartial: report.ActualCost > 0);
                    return;
                }
                if (!IsVisibleHeldBy(actor, target.Item))
                {
                    report.Skipped++;
                    AddSkip(report, target.Item, "item is no longer visibly held by the player");
                    continue;
                }
                if (ContainsRareOrMixedLiquid(target.Item))
                {
                    report.Skipped++;
                    report.RareLiquidSkipped++;
                    AddSkip(report, target.Item, "liquid changed to rare, unknown, or mixed before execution");
                    continue;
                }

                int cost;
                string reason;
                Tinkering_Repair liveRepairSkill = trader.GetPart<Tinkering_Repair>();
                if (liveRepairSkill == null)
                {
                    Stop(report, "trader no longer has Tinkering_Repair",
                        possiblePartial: report.ActualCost > 0);
                    return;
                }
                if (!TryGetRepairCost(actor, trader, target.Item, liveRepairSkill,
                    allowVanillaCacheMutation: true, out cost, out reason))
                {
                    report.Skipped++;
                    AddSkip(report, target.Item, "revalidation: " + reason);
                    continue;
                }
                int waterBefore = actor.GetFreeDrams();
                if (waterBefore < cost)
                {
                    Stop(report, "not enough fresh water before " + Describe(target.Item)
                        + " (needs " + cost + " dram(s))", possiblePartial: report.ActualCost > 0);
                    return;
                }

                bool paymentTaken = false;
                bool transactionAttempted = false;
                int units = Math.Max(1, target.Item.Count);
                string description = Describe(target.Item);
                try
                {
                    transactionAttempted = true;
                    if (!actor.UseDrams(cost))
                    {
                        AddObservedWaterSpend(report, actor, waterBefore);
                        Stop(report, "vanilla UseDrams declined during payment for " + description,
                            possiblePartial: true);
                        return;
                    }
                    paymentTaken = true;
                    report.ActualCost += cost;
                    trader.GiveDrams(cost);
                    actor.PlayWorldOrUISound("Sounds/Misc/sfx_interact_artifact_repair");
                    RepairedEvent.Send(trader, target.Item, null, liveRepairSkill);
                    report.Completed++;
                    report.CompletedUnits += units;
                    AddDetail(report, "repaired " + description + " for " + cost + " dram(s)");
                }
                catch (Exception exception)
                {
                    if (!paymentTaken && transactionAttempted)
                    {
                        AddObservedWaterSpend(report, actor, waterBefore);
                    }
                    report.Failed++;
                    Stop(report, "repair transaction threw for " + description + ": " + exception.Message,
                        possiblePartial: transactionAttempted || paymentTaken || report.ActualCost > 0);
                    AutopilotLog.Error("Bulk vendor repair stopped after a transaction exception", exception);
                    return;
                }
            }
        }

        private static void ExecuteRecharges(
            GameObject actor,
            GameObject trader,
            ServicePlan plan,
            AutopilotBulkVendorReport report)
        {
            bool anyRecharged = false;
            for (int i = 0; i < plan.Recharges.Count; i++)
            {
                RechargeTarget target = plan.Recharges[i];
                if (!ExecuteRechargeTarget(actor, trader, target, report, ref anyRecharged))
                {
                    break;
                }
            }

            if (anyRecharged && Options.Sound)
            {
                SoundManager.PlaySound("Sounds/Abilities/sfx_ability_energyCell_recharge");
            }
        }

        private static bool ExecuteRechargeTarget(
            GameObject actor,
            GameObject trader,
            RechargeTarget target,
            AutopilotBulkVendorReport report,
            ref bool anyRecharged)
        {
            GameObject current = target.Root;
            int completedUnitsForTarget = 0;
            for (int unitIndex = 0; unitIndex < target.Units; unitIndex++)
            {
                if (!GameObject.Validate(ref current))
                {
                    if (completedUnitsForTarget > 0)
                    {
                        Stop(report, "remaining recharge stack became invalid after "
                            + completedUnitsForTarget + " completed unit(s)", possiblePartial: true);
                        return false;
                    }
                    report.Skipped++;
                    AddSkip(report, target.Root, "recharge target became invalid before execution");
                    return true;
                }
                string contextError;
                if (!ValidateContext(actor, trader, out contextError))
                {
                    Stop(report, contextError, possiblePartial: report.ActualCost > 0);
                    return false;
                }
                if (!trader.HasSkill("Tinkering_Tinker1"))
                {
                    Stop(report, "trader no longer has Tinkering_Tinker1",
                        possiblePartial: report.ActualCost > 0);
                    return false;
                }
                if (!ValidateRechargeMembership(actor, target, current))
                {
                    report.Skipped++;
                    AddSkip(report, current, "recharge target is no longer in the validated player-held context");
                    return true;
                }
                int identifyLevel = Tinkering.GetIdentifyLevel(trader);
                GameObject identifyTarget = target.SocketedCell ? target.MembershipOwner : current;
                if (!CanTraderIdentify(identifyTarget, identifyLevel))
                {
                    report.Skipped++;
                    AddSkip(report, identifyTarget, "trader can no longer identify the recharge target");
                    return true;
                }
                if (ContainsRareOrMixedLiquid(current)
                    || (target.MembershipOwner != current && ContainsRareOrMixedLiquid(target.MembershipOwner)))
                {
                    report.Skipped++;
                    report.RareLiquidSkipped++;
                    AddSkip(report, current, "liquid changed to rare, unknown, or mixed before execution");
                    return true;
                }

                List<IRechargeable> parts = GetRechargeableParts(current);
                GameObject remainder = null;
                bool didWork = false;
                for (int i = 0; i < parts.Count; i++)
                {
                    IRechargeable part = parts[i];
                    int amount;
                    string partError;
                    if (!TryGetRechargeAmount(part, out amount, out partError))
                    {
                        if (!string.IsNullOrEmpty(partError))
                        {
                            report.Skipped++;
                            AddSkip(report, current, partError);
                        }
                        continue;
                    }

                    int cost = Math.Max(amount / 500, 1);
                    int waterBefore = actor.GetFreeDrams();
                    if (waterBefore < cost)
                    {
                        Stop(report, "not enough fresh water before the next rechargeable part in "
                            + Describe(current) + " (needs " + cost + " dram(s))",
                            possiblePartial: didWork || report.ActualCost > 0);
                        return false;
                    }

                    bool paymentTaken = false;
                    bool transactionAttempted = false;
                    try
                    {
                        GameObject partObject = part.ParentObject;
                        if (!GameObject.Validate(partObject) || partObject != current)
                        {
                            throw new InvalidOperationException("rechargeable part changed parent object");
                        }
                        transactionAttempted = true;
                        if (!actor.UseDrams(cost))
                        {
                            AddObservedWaterSpend(report, actor, waterBefore);
                            Stop(report, "vanilla UseDrams declined during payment for " + Describe(current),
                                possiblePartial: true);
                            return false;
                        }
                        paymentTaken = true;
                        report.ActualCost += cost;

                        if (remainder == null && partObject.Count > 1)
                        {
                            remainder = partObject.SplitStack(1);
                            if (!GameObject.Validate(remainder))
                            {
                                throw new InvalidOperationException("vanilla stack split did not produce the remaining stack");
                            }
                        }
                        else
                        {
                            partObject.SplitFromStack();
                        }

                        part.AddCharge(amount);
                        partObject.CheckStack();
                        trader.GiveDrams(cost);
                        report.CompletedParts++;
                        didWork = true;
                        anyRecharged = true;
                    }
                    catch (Exception exception)
                    {
                        if (!paymentTaken && transactionAttempted)
                        {
                            AddObservedWaterSpend(report, actor, waterBefore);
                        }
                        report.Failed++;
                        Stop(report, "recharge transaction threw for " + Describe(current) + ": " + exception.Message,
                            possiblePartial: transactionAttempted || paymentTaken || didWork || report.ActualCost > 0);
                        AutopilotLog.Error("Bulk vendor recharge stopped after a transaction exception", exception);
                        return false;
                    }
                }

                if (didWork)
                {
                    report.CompletedUnits++;
                    completedUnitsForTarget++;
                    AddDetail(report, "recharged one " + Describe(current));
                }
                else
                {
                    report.Skipped++;
                    AddSkip(report, current, "no charge was needed at execution time");
                    return true;
                }

                if (target.SocketedCell)
                {
                    // A socketed cell is required to be a single object; never create an orphaned
                    // remainder outside the socket ownership model.
                    break;
                }
                current = remainder;
            }
            if (completedUnitsForTarget == target.Units)
            {
                report.Completed++;
            }
            return true;
        }

        private static bool TryCollectVisibleHeldObjects(
            GameObject actor,
            out List<GameObject> result,
            out string error)
        {
            result = new List<GameObject>();
            error = null;
            HashSet<GameObject> seen = new HashSet<GameObject>();
            HashSet<GameObject> excludedBodyObjects = new HashSet<GameObject>();

            Body body = actor.Body;
            if (body != null)
            {
                body.ForeachInstalledCybernetics(delegate(GameObject item)
                {
                    if (item != null)
                    {
                        excludedBodyObjects.Add(item);
                    }
                });
                body.ForeachDefaultBehavior(delegate(GameObject item)
                {
                    if (item != null)
                    {
                        excludedBodyObjects.Add(item);
                    }
                });
            }

            List<GameObject> roots = new List<GameObject>();
            actor.Inventory?.GetObjects(roots);
            body?.GetEquippedObjects(roots);
            for (int i = 0; i < roots.Count; i++)
            {
                if (!CollectVisibleObject(roots[i], 0, seen, excludedBodyObjects, result, out error))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool CollectVisibleObject(
            GameObject item,
            int depth,
            HashSet<GameObject> seen,
            HashSet<GameObject> excludedBodyObjects,
            List<GameObject> result,
            out string error)
        {
            error = null;
            if (depth > MaximumTraversalDepth)
            {
                error = "player-held item traversal exceeded depth " + MaximumTraversalDepth;
                return false;
            }
            if (!GameObject.Validate(item) || !seen.Add(item))
            {
                return true;
            }
            if (result.Count >= MaximumObjectsScanned)
            {
                error = "player-held item traversal exceeded " + MaximumObjectsScanned + " objects";
                return false;
            }
            if (excludedBodyObjects.Contains(item)
                || item.HasTag("HiddenInInventory")
                || item.IsNatural()
                || item.Implantee != null)
            {
                return true;
            }

            result.Add(item);
            Inventory inventory = item.Inventory;
            if (inventory == null)
            {
                return true;
            }
            List<GameObject> children = inventory.GetObjects();
            for (int i = 0; i < children.Count; i++)
            {
                if (!CollectVisibleObject(children[i], depth + 1, seen, excludedBodyObjects, result, out error))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool ValidateContext(GameObject actor, GameObject trader, out string error)
        {
            error = null;
            if (!GameObject.Validate(actor) || actor != The.Player || !actor.IsPlayer())
            {
                error = "no valid player actor";
                return false;
            }
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TradeScreenActions, actor))
            {
                error = "trade-screen action gate is closed";
                return false;
            }
            if (!GameObject.Validate(trader) || trader == actor || trader.IsPlayerLed())
            {
                error = "no valid non-player-led trader";
                return false;
            }
            if (actor.CurrentZone == null || trader.CurrentZone == null || actor.CurrentZone != trader.CurrentZone)
            {
                error = "player and trader are no longer in the same zone";
                return false;
            }
            if (TradeUI.ScreenMode != TradeUI.TradeScreenMode.Trade)
            {
                error = "bulk vendor services require the original Trade screen mode";
                return false;
            }
            return true;
        }

        private static bool IsVisibleHeldBy(GameObject actor, GameObject item)
        {
            try
            {
                GameObject current = item;
                HashSet<GameObject> seen = new HashSet<GameObject>();
                for (int depth = 0; depth <= MaximumTraversalDepth; depth++)
                {
                    if (current == actor)
                    {
                        return true;
                    }
                    if (!GameObject.Validate(current) || !seen.Add(current)
                        || current.HasTag("HiddenInInventory")
                        || current.IsNatural()
                        || current.Implantee != null)
                    {
                        return false;
                    }
                    current = current.Holder;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool ValidateRechargeMembership(
            GameObject actor,
            RechargeTarget target,
            GameObject current)
        {
            if (!target.SocketedCell)
            {
                return IsVisibleHeldBy(actor, current);
            }

            if (!IsVisibleHeldBy(actor, target.MembershipOwner))
            {
                return false;
            }
            EnergyCellSocket socket = target.MembershipOwner?.GetPart<EnergyCellSocket>();
            return socket != null && socket.Cell == current && current.Count == 1;
        }

        private static bool TryGetRepairCost(
            GameObject actor,
            GameObject trader,
            GameObject item,
            Tinkering_Repair repairSkill,
            bool allowVanillaCacheMutation,
            out int cost,
            out string reason)
        {
            cost = 0;
            reason = null;
            if (!IsVisibleHeldBy(actor, item))
            {
                reason = "not visibly held by the player";
                return false;
            }
            if (!IsRepairableEvent.Check(trader, item, null, repairSkill))
            {
                reason = "not currently repairable";
                return false;
            }
            bool repairableBy = allowVanillaCacheMutation
                ? Tinkering_Repair.IsRepairableBy(item, trader, null, repairSkill)
                : IsRepairableByWithoutCaching(item, trader, repairSkill);
            if (!repairableBy)
            {
                reason = "not currently repairable";
                return false;
            }

            double value = TradeUI.GetValue(item, false);
            if (double.IsNaN(value) || double.IsInfinity(value)
                || value / 25.0 > int.MaxValue - 5.0
                || value / 25.0 < int.MinValue + 5.0)
            {
                reason = "repair value is outside the supported numeric range";
                return false;
            }
            long perUnit = Math.Max(5L + (int)(value / 25.0), 5L);
            long total = perUnit * Math.Max(1, item.Count);
            if (total <= 0 || total > int.MaxValue)
            {
                reason = "repair price is outside the supported numeric range";
                return false;
            }
            cost = (int)total;
            return true;
        }

        private static bool IsRepairableByWithoutCaching(
            GameObject item,
            GameObject trader,
            Tinkering_Repair repairSkill)
        {
            // The original IsRepairableBy lazily persists RepairCost/RustedRepairCost on the
            // inspected object. Preview reproduces its deterministic calculation without that
            // write; execution returns to the original helper and accepts the vanilla cache.
            if (!IsRepairableEvent.Check(trader, item, null, repairSkill))
            {
                return false;
            }
            int repairTier = Tinkering_Repair.GetRepairTier(GetRepairCostWithoutCaching(item));
            Repair repair = item.GetPart<Repair>();
            if (repair != null)
            {
                repairTier = Math.Max(repairTier, Math.Min(Math.Max(repair.Difficulty / 2, 0), 8));
            }
            return repairTier <= 0 || trader.HasSkill(DataDisk.GetRequiredSkill(repairTier));
        }

        private static string GetRepairCostWithoutCaching(GameObject item)
        {
            TinkerItem tinkerItem = item.GetPart<TinkerItem>();
            bool rusted = item.HasEffect<Rusted>();
            string property = rusted ? "RustedRepairCost" : "RepairCost";
            string cached = tinkerItem == null
                ? item.GetTagOrStringProperty(property)
                : (rusted ? tinkerItem.RustedRepairCost : tinkerItem.RepairCost);
            if (!string.IsNullOrEmpty(cached))
            {
                return cached;
            }

            string bits = tinkerItem == null ? BitType.ToRealBits("BC", item.Blueprint) : tinkerItem.Bits;
            string generated = string.Empty;
            int attempts = 0;
            while (generated.Length == 0)
            {
                Random random = new Random(The.Game.GetWorldSeed(item.Blueprint + "RepairCost"));
                int chance = rusted ? 75 : 50;
                int forcedIndex = rusted ? bits.Length - 1 : random.Next(0, bits.Length);
                for (int i = 0; i < bits.Length; i++)
                {
                    if (forcedIndex == i || random.Next(0, 100) < chance)
                    {
                        generated += bits[i];
                    }
                }
                attempts++;
                if (generated.Length == 0 && attempts >= 10)
                {
                    generated = "BC";
                }
            }
            return generated;
        }

        private static bool TryGetRechargeCost(
            GameObject root,
            bool socketedCell,
            out long total,
            out int units,
            out string reason)
        {
            total = 0;
            units = Math.Max(1, root == null ? 1 : root.Count);
            reason = null;
            if (socketedCell && units > 1)
            {
                reason = "stacked socketed cells are excluded";
                return false;
            }

            List<IRechargeable> parts = GetRechargeableParts(root);
            long perUnit = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                int amount;
                string partError;
                if (!TryGetRechargeAmount(parts[i], out amount, out partError))
                {
                    if (!string.IsNullOrEmpty(partError))
                    {
                        reason = partError;
                        return false;
                    }
                    continue;
                }
                perUnit += Math.Max(amount / 500, 1);
                if (perUnit > int.MaxValue)
                {
                    reason = "recharge price is outside the supported numeric range";
                    return false;
                }
            }
            if (perUnit <= 0)
            {
                reason = "no charge needed";
                return false;
            }
            total = perUnit * units;
            if (total <= 0 || total > int.MaxValue)
            {
                reason = "aggregate recharge price is outside the supported numeric range";
                return false;
            }
            return true;
        }

        private static List<IRechargeable> GetRechargeableParts(GameObject root)
        {
            List<IRechargeable> parts = new List<IRechargeable>();
            if (GameObject.Validate(root))
            {
                root.ForeachPartDescendedFrom(delegate(IRechargeable part)
                {
                    if (part != null)
                    {
                        parts.Add(part);
                    }
                });
            }
            return parts;
        }

        private static bool TryGetRechargeAmount(IRechargeable part, out int amount, out string error)
        {
            amount = 0;
            error = null;
            try
            {
                if (part == null || !GameObject.Validate(part.ParentObject))
                {
                    error = "invalid rechargeable part";
                    return false;
                }
                if (!part.CanBeRecharged())
                {
                    return false;
                }
                amount = part.GetRechargeAmount();
                return amount > 0;
            }
            catch (Exception exception)
            {
                error = "recharge inspection failed: " + exception.Message;
                return false;
            }
        }

        private static bool CanTraderIdentify(GameObject item, int identifyLevel)
        {
            try
            {
                return item != null && (item.Understood() || identifyLevel >= item.GetComplexity());
            }
            catch
            {
                return false;
            }
        }

        private static bool ContainsRareOrMixedLiquid(GameObject item)
        {
            try
            {
                if (!GameObject.Validate(item))
                {
                    return true;
                }
                if (IsRareOrMixedLiquid(item.LiquidVolume))
                {
                    return true;
                }
                LiquidFueledEnergyCell fueledCell = item.GetPart<LiquidFueledEnergyCell>();
                if (fueledCell != null && !AutopilotLiquids.IsSupportedCommonLiquid(fueledCell.Liquid))
                {
                    return true;
                }
                EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
                GameObject cell = socket == null ? null : socket.Cell;
                if (!GameObject.Validate(ref cell))
                {
                    return false;
                }
                LiquidFueledEnergyCell socketedFueledCell = cell.GetPart<LiquidFueledEnergyCell>();
                return IsRareOrMixedLiquid(cell.LiquidVolume)
                    || (socketedFueledCell != null
                        && !AutopilotLiquids.IsSupportedCommonLiquid(socketedFueledCell.Liquid));
            }
            catch
            {
                // Unknown liquid metadata is excluded before it can reach a transaction.
                return true;
            }
        }

        private static bool IsRareOrMixedLiquid(LiquidVolume volume)
        {
            if (volume == null || volume.Volume <= 0)
            {
                return false;
            }
            if (volume.ComponentLiquids == null || volume.ComponentLiquids.Count != 1)
            {
                return true;
            }
            foreach (KeyValuePair<string, int> component in volume.ComponentLiquids)
            {
                return component.Value != 1000 || !AutopilotLiquids.IsSupportedCommonLiquid(component.Key);
            }
            return true;
        }

        private static void Stop(AutopilotBulkVendorReport report, string reason, bool possiblePartial)
        {
            report.StopReason = reason;
            report.PossiblePartial = report.PossiblePartial || possiblePartial;
        }

        private static void AddObservedWaterSpend(
            AutopilotBulkVendorReport report,
            GameObject actor,
            int waterBefore)
        {
            try
            {
                int observed = waterBefore - actor.GetFreeDrams();
                if (observed > 0)
                {
                    report.ActualCost += observed;
                }
            }
            catch
            {
            }
        }

        private static void AddDetail(AutopilotBulkVendorReport report, string text)
        {
            if (report.Details.Count < MaximumSamples)
            {
                report.Details.Add(text);
            }
        }

        private static void AddSkip(AutopilotBulkVendorReport report, GameObject item, string reason)
        {
            if (report.Skips.Count < MaximumSamples)
            {
                report.Skips.Add(Describe(item) + ": " + reason);
            }
        }

        private static string Describe(GameObject item)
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
