using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{

    internal sealed class AutopilotChargeCandidate
    {
        public GameObject Target;
        public EnergyCellSocket Socket;
        public GameObject CurrentCell;
        public GameObject ReplacementCell;
        public int CurrentPercent;
        public int ReplacementPercent;
        public string Reason;
    }

    internal sealed class AutopilotChargeReport
    {
        public bool ExecutionRequested;
        public bool Executed;
        public bool ReplacementAttempted;
        public bool PossiblePartial;
        public bool MissingOrEmptyOnly;
        public bool Blocked;
        public string BlockReason;
        public int RulesLoaded;
        public int TargetRulesLoaded;
        public int CellRulesLoaded;
        public int TargetsScanned;
        public int CellsScanned;
        public int TargetsNeedingCell;
        public int ReplacementsPlanned;
        public int ReplacementAttempts;
        public int ReplacementsDone;
        public readonly List<AutopilotChargeCandidate> Candidates = new List<AutopilotChargeCandidate>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    if (ReplacementAttempts == 0 && ReplacementsDone == 0 && !PossiblePartial)
                    {
                        return "blocked: " + BlockReason;
                    }
                    return "stopped after " + ReplacementAttempts + " vanilla Replace Cell action(s), "
                        + ReplacementsDone + " completed"
                        + (PossiblePartial ? "; possible-partial" : string.Empty)
                        + ": " + BlockReason;
                }
                if (Executed)
                {
                    return "replaced " + ReplacementsDone + " energy cell(s).";
                }
                if (ExecutionRequested)
                {
                    return "no eligible energy-cell replacement was completed.";
                }
                return "planned " + ReplacementsPlanned + " replacement(s) for " + TargetsNeedingCell + " low/missing cell target(s).";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            string mode = Executed ? "run" : (ExecutionRequested ? "run request" : "preview");
            builder.AppendLine("Charge " + mode);
            builder.AppendLine("Risk model: " + AutopilotCharge.ExecutionRiskModel);
            builder.AppendLine("Execution requested: " + ExecutionRequested);
            builder.AppendLine("Vanilla replacement attempted: " + ReplacementAttempted);
            builder.AppendLine("Vanilla replacement actions submitted: " + ReplacementAttempts);
            builder.AppendLine("Possible partial result: " + PossiblePartial);
            builder.AppendLine("Execution performed: " + Executed);
            builder.AppendLine("Missing/empty only: " + MissingOrEmptyOnly);
            builder.AppendLine("Rules loaded: " + RulesLoaded);
            builder.AppendLine("Target rules loaded: " + TargetRulesLoaded);
            builder.AppendLine("Cell rules loaded: " + CellRulesLoaded);
            builder.AppendLine("Targets scanned: " + TargetsScanned);
            builder.AppendLine("Cells scanned: " + CellsScanned);
            builder.AppendLine("Targets needing cell: " + TargetsNeedingCell);
            builder.AppendLine("Replacements planned: " + ReplacementsPlanned);
            builder.AppendLine("Replacements done: " + ReplacementsDone);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Candidates.Count > 0)
            {
                builder.AppendLine("Candidates:");
                for (int i = 0; i < Candidates.Count; i++)
                {
                    AutopilotChargeCandidate candidate = Candidates[i];
                    builder.AppendLine("- " + DescribeCandidate(candidate));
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

        private static string DescribeCandidate(AutopilotChargeCandidate candidate)
        {
            string current = candidate.CurrentCell == null
                ? "<none>"
                : DescribeNoThrow(candidate.CurrentCell) + " " + candidate.CurrentPercent + "%";
            return DescribeNoThrow(candidate.Target)
                + " current=" + current
                + " replacement=" + DescribeNoThrow(candidate.ReplacementCell)
                + " " + candidate.ReplacementPercent + "%"
                + " (" + candidate.Reason + ")";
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

    internal static class AutopilotCharge
    {
        internal const string ExecutionRiskModel = "vanilla-risk-equivalent: each replacement is delegated exactly once to the original Replace Cell inventory action; native partial failure is reported and never repaired or retried by the mod";
        private static readonly object ChargeRulesGate = new object();
        private static ChargeRuleSnapshot _chargeRuleSnapshot;

        private sealed class ChargeRules
        {
            public readonly List<AutopilotItemRule> Targets;
            public readonly List<AutopilotItemRule> Cells;

            public ChargeRules(
                List<AutopilotItemRule> targets,
                List<AutopilotItemRule> cells)
            {
                Targets = targets ?? new List<AutopilotItemRule>();
                Cells = cells ?? new List<AutopilotItemRule>();
            }
        }

        private sealed class ChargeRuleSnapshot
        {
            public readonly AutopilotLoadedRuleFile SourceGeneration;
            public readonly AutopilotAutomationSettingsFile SettingsGeneration;
            public readonly ChargeRules Rules;

            public ChargeRuleSnapshot(
                AutopilotLoadedRuleFile sourceGeneration,
                AutopilotAutomationSettingsFile settingsGeneration,
                ChargeRules rules)
            {
                SourceGeneration = sourceGeneration;
                SettingsGeneration = settingsGeneration;
                Rules = rules;
            }
        }

        private sealed class AvailableCell
        {
            public GameObject Item;
            public int Remaining;
        }


        public static AutopilotChargeReport Preview(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: false, missingOrEmptyOnly: false);
        }

        public static AutopilotChargeReport Run(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: true, missingOrEmptyOnly: false);
        }

        public static AutopilotChargeReport PreviewMissingOrEmpty(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: false, missingOrEmptyOnly: true);
        }

        public static AutopilotChargeReport RunMissingOrEmpty(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: true, missingOrEmptyOnly: true);
        }

        internal static AutopilotChargeReport Run(
            AutopilotSafetyContext context,
            bool missingOrEmptyOnly,
            int maxVanillaActions = int.MaxValue)
        {
            return BuildReportNoThrow(context, missingOrEmptyOnly, maxVanillaActions);
        }

        private static AutopilotChargeReport BuildReportNoThrow(GameObject actor, bool execute, bool missingOrEmptyOnly)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute),
                missingOrEmptyOnly,
                int.MaxValue);
        }

        private static AutopilotChargeReport BuildReportNoThrow(
            AutopilotSafetyContext context,
            bool missingOrEmptyOnly,
            int maxVanillaActions)
        {
            try
            {
                return BuildReport(context, missingOrEmptyOnly, maxVanillaActions);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Charge planning/execution failed closed", exception);
                return new AutopilotChargeReport
                {
                    ExecutionRequested = context != null && context.Execute,
                    Executed = false,
                    MissingOrEmptyOnly = missingOrEmptyOnly,
                    Blocked = true,
                    BlockReason = "charge failed closed: " + exception.Message
                };
            }
        }

        private static AutopilotChargeReport BuildReport(
            AutopilotSafetyContext context,
            bool missingOrEmptyOnly,
            int maxVanillaActions)
        {
            bool execute = context != null && context.Execute;
            GameObject actor = context == null ? null : context.Actor;
            AutopilotChargeReport report = new AutopilotChargeReport
            {
                ExecutionRequested = execute,
                Executed = false,
                MissingOrEmptyOnly = missingOrEmptyOnly,
                ReplacementsDone = 0
            };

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

            AutopilotEquipmentAutomationSettings equipmentSettings = context.Settings.Equipment;

            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no inventory";
                return report;
            }

            ChargeRules rules;
            string rulesError;
            if (!TryLoadRules(context.Settings, out rules, out rulesError))
            {
                report.Blocked = true;
                report.BlockReason = "charge rules safe-paused: " + rulesError;
                return report;
            }
            report.TargetRulesLoaded = CountEnabled(rules.Targets);
            report.CellRulesLoaded = CountEnabled(rules.Cells);
            report.RulesLoaded = report.TargetRulesLoaded + report.CellRulesLoaded;

            List<GameObject> targets = actor.GetInventoryDirectAndEquipment();
            List<GameObject> cells = new List<GameObject>(inventory.GetObjectsDirect());
            report.TargetsScanned = targets.Count;
            report.CellsScanned = cells.Count;

            List<AvailableCell> availableCells = CollectAvailableCells(actor, cells, rules, report);
            for (int i = 0; i < targets.Count; i++)
            {
                GameObject target = targets[i];
                string skipReason;
                EnergyCellSocket socket;
                if (!IsSafeTarget(actor, target, rules, out socket, out skipReason))
                {
                    AddSkip(report, target, skipReason);
                    continue;
                }

                GameObject currentCell = socket.Cell;
                int currentPercent = currentCell == null ? -1 : GetChargePercent(currentCell);
                if (currentCell != null && currentPercent < 0)
                {
                    AddSkip(report, target, "current cell charge could not be determined safely");
                    continue;
                }
                if (currentCell != null && missingOrEmptyOnly && currentPercent > 0)
                {
                    continue;
                }
                if (currentCell != null && !missingOrEmptyOnly && currentPercent > equipmentSettings.ChargeLowThreshold)
                {
                    continue;
                }

                report.TargetsNeedingCell++;
                AvailableCell allocation = PickBestReplacement(target, socket, currentPercent, availableCells);
                if (allocation == null)
                {
                    AddSkip(report, target, "no compatible replacement cell better than current " + currentPercent + "%");
                    continue;
                }

                GameObject replacement = allocation.Item;
                int replacementPercent = GetChargePercent(replacement);
                if (currentCell != null && replacementPercent < currentPercent + equipmentSettings.ChargeMinGain)
                {
                    AddSkip(report, target, "best compatible replacement gain too small: " + currentPercent + "% -> " + replacementPercent + "%");
                    continue;
                }

                allocation.Remaining--;
                AutopilotChargeCandidate candidate = new AutopilotChargeCandidate
                {
                    Target = target,
                    Socket = socket,
                    CurrentCell = currentCell,
                    ReplacementCell = replacement,
                    CurrentPercent = currentPercent,
                    ReplacementPercent = replacementPercent,
                    Reason = currentCell == null
                        ? "missing cell"
                        : (missingOrEmptyOnly ? "empty cell <= 0%" : "low cell <= " + equipmentSettings.ChargeLowThreshold + "%")
                };

                report.Candidates.Add(candidate);
                report.ReplacementsPlanned++;
            }

            if (!execute)
            {
                return report;
            }

            if (maxVanillaActions < 0)
            {
                maxVanillaActions = 0;
            }

            for (int i = 0;
                i < report.Candidates.Count && report.ReplacementAttempts < maxVanillaActions;
                i++)
            {
                ReplacementOutcome outcome = TryExecuteReplacement(
                    context,
                    report,
                    report.Candidates[i],
                    rules,
                    missingOrEmptyOnly);
                if (outcome == ReplacementOutcome.Stop)
                {
                    break;
                }
            }
            report.Executed = report.ReplacementsDone > 0;

            return report;
        }

        private static bool TryLoadRules(
            AutopilotAutomationSettingsFile settingsGeneration,
            out ChargeRules rules,
            out string error)
        {
            rules = null;
            AutopilotLoadedRuleFile loaded;
            if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.ChargeRulesFile, out loaded, out error))
            {
                return false;
            }
            if (!loaded.Enabled)
            {
                error = "rule file is disabled";
                return false;
            }

            lock (ChargeRulesGate)
            {
                if (_chargeRuleSnapshot != null
                    && ReferenceEquals(_chargeRuleSnapshot.SourceGeneration, loaded)
                    && ReferenceEquals(_chargeRuleSnapshot.SettingsGeneration, settingsGeneration))
                {
                    rules = _chargeRuleSnapshot.Rules;
                    error = null;
                    return true;
                }

                // These lists are private to Charge and are never appended to after this
                // generation is published. Empty target/cell sets are deliberately cached.
                rules = new ChargeRules(
                    loaded.GetRules("charge_target", false),
                    loaded.GetRules("charge_cell", false));
                _chargeRuleSnapshot = new ChargeRuleSnapshot(loaded, settingsGeneration, rules);
            }
            error = null;
            return true;
        }

        internal static void InvalidateRuleSnapshot()
        {
            lock (ChargeRulesGate)
            {
                _chargeRuleSnapshot = null;
            }
        }

        private static List<AvailableCell> CollectAvailableCells(GameObject actor, List<GameObject> items, ChargeRules rules, AutopilotChargeReport report)
        {
            List<AvailableCell> result = new List<AvailableCell>();
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string reason;
                if (!IsSafeReplacementCell(actor, item, rules, out reason))
                {
                    if (!string.IsNullOrEmpty(reason))
                    {
                        AddSkip(report, item, reason);
                    }
                    continue;
                }
                int capacity = item.Count;
                if (capacity <= 0)
                {
                    AddSkip(report, item, "invalid replacement stack count " + capacity);
                    continue;
                }
                result.Add(new AvailableCell
                {
                    Item = item,
                    Remaining = capacity
                });
            }

            result.Sort((a, b) => GetChargePercent(b.Item).CompareTo(GetChargePercent(a.Item)));
            return result;
        }

        private static bool IsSafeTarget(GameObject actor, GameObject item, ChargeRules rules, out EnergyCellSocket socket, out string reason)
        {
            socket = null;
            reason = string.Empty;

            if (item == null)
            {
                reason = "null target";
                return false;
            }
            if (!GameObject.Validate(ref item))
            {
                reason = "invalid target";
                return false;
            }
            if (item == actor)
            {
                reason = "actor";
                return false;
            }
            if (item.InInventory != actor && item.Equipped != actor)
            {
                reason = "not in actor direct inventory/equipment";
                return false;
            }
            if (item.Count != 1)
            {
                reason = "stacked target does not have one independent socket state per unit";
                return false;
            }
            if (!IsUnderstood(item))
            {
                reason = "unidentified target";
                return false;
            }
            if (item.IsImportant())
            {
                reason = "important target";
                return false;
            }
            if (item.IsBroken() || item.IsRusted() || item.IsEMPed())
            {
                reason = "target is broken, rusted, or EMPed";
                return false;
            }
            if (IsDangerousAutomaticTransactionItem(item, out reason))
            {
                reason = "dangerous target: " + reason;
                return false;
            }

            socket = item.GetPart<EnergyCellSocket>();
            if (socket == null)
            {
                reason = string.Empty;
                return false;
            }

            GameObject current = socket.Cell;
            if (current != null)
            {
                if (!GameObject.Validate(ref current))
                {
                    reason = "invalid current cell";
                    return false;
                }
                if (current.Count != 1)
                {
                    reason = "socket contains a stacked current cell";
                    return false;
                }
                if (!IsUnderstood(current))
                {
                    reason = "unidentified current cell";
                    return false;
                }
                if (current.IsImportant())
                {
                    reason = "important current cell";
                    return false;
                }
                if (current.IsBroken() || current.IsRusted() || current.IsEMPed())
                {
                    reason = "current cell is broken, rusted, or EMPed";
                    return false;
                }
                if (IsDangerousAutomaticTransactionItem(current, out reason))
                {
                    reason = "dangerous current cell: " + reason;
                    return false;
                }
                try
                {
                    if (current.GetObjectContext() != item)
                    {
                        reason = "current cell is not in the target socket context";
                        return false;
                    }
                }
                catch (Exception exception)
                {
                    reason = "current cell context failed closed: " + exception.Message;
                    return false;
                }
            }

            string ruleReason;
            if (!MatchesOptionalFilter(item, rules.Targets, out ruleReason))
            {
                reason = "target filtered by charge rules: " + ruleReason;
                return false;
            }

            return true;
        }

        private static bool IsSafeReplacementCell(GameObject actor, GameObject item, ChargeRules rules, out string reason)
        {
            reason = string.Empty;
            if (item == null || item == actor)
            {
                return false;
            }
            if (!GameObject.Validate(ref item))
            {
                reason = "invalid cell";
                return false;
            }
            if (item.InInventory != actor || item.Equipped != null || item.Implantee != null)
            {
                return false;
            }
            if (item.Count <= 0)
            {
                reason = "invalid cell stack count";
                return false;
            }
            if (!IsUnderstood(item))
            {
                reason = "unidentified replacement cell";
                return false;
            }
            if (item.IsImportant())
            {
                reason = "important replacement cell";
                return false;
            }
            if (item.IsBroken() || item.IsRusted() || item.IsEMPed())
            {
                reason = "replacement cell is broken, rusted, or EMPed";
                return false;
            }
            if (IsDangerousAutomaticTransactionItem(item, out reason))
            {
                reason = "dangerous replacement cell: " + reason;
                return false;
            }
            if (!HasUsableCharge(item))
            {
                return false;
            }

            string ruleReason;
            if (!MatchesOptionalFilter(item, rules.Cells, out ruleReason))
            {
                reason = "replacement cell filtered by charge rules: " + ruleReason;
                return false;
            }

            return true;
        }

        private static bool HasUsableCharge(GameObject item)
        {
            return GetChargePercent(item) > 0;
        }

        private static AvailableCell PickBestReplacement(GameObject target, EnergyCellSocket socket, int currentPercent, List<AvailableCell> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                AvailableCell allocation = cells[i];
                GameObject cell = allocation.Item;
                if (allocation.Remaining <= 0 || cell == null || !cell.IsValid())
                {
                    continue;
                }
                if (ReferenceEquals(cell, target))
                {
                    continue;
                }
                string slotReason;
                if (!CanBeSlotted(target, socket, cell, out slotReason))
                {
                    continue;
                }

                int percent = GetChargePercent(cell);
                if (percent > currentPercent)
                {
                    return allocation;
                }
            }
            return null;
        }


        private static bool CanBeSlotted(
            GameObject target,
            EnergyCellSocket socket,
            GameObject cell,
            out string reason,
            bool throwOnInspectionFailure = false)
        {
            reason = string.Empty;
            try
            {
                if (target == null || socket == null || cell == null || !socket.CompatibleCell(cell))
                {
                    reason = "incompatible slot type";
                    return false;
                }
                IEnergyCell cellPart = socket.CompatibleCellPart(cell);
                if (cellPart == null)
                {
                    reason = "no compatible IEnergyCell part";
                    return false;
                }
                if (!CanBeSlottedEvent.Check(target, cell, cellPart))
                {
                    reason = "CanBeSlottedEvent returned false";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                if (throwOnInspectionFailure)
                {
                    throw new InvalidOperationException(
                        "CanBeSlotted inspection threw during final execution revalidation.",
                        exception);
                }
                reason = "CanBeSlotted check failed closed: " + exception.Message;
                return false;
            }
        }

        private static bool IsUnderstood(GameObject item)
        {
            try
            {
                return item != null && item.Understood();
            }
            catch
            {
                return false;
            }
        }

        private static bool IsDangerousAutomaticTransactionItem(GameObject item, out string reason)
        {
            reason = string.Empty;
            try
            {
                if (item == null)
                {
                    reason = "null item";
                    return true;
                }
                if (item.HasPart("Cursed") || item.HasTagOrProperty("Cursed"))
                {
                    reason = "cursed";
                    return true;
                }
                if (item.HasPart<CursedCellSocket>())
                {
                    reason = "cursed cell socket";
                    return true;
                }
                if (item.HasPart<NeutronFluxContainment>())
                {
                    reason = "neutron-flux containment";
                    return true;
                }

                string blueprint = item.Blueprint ?? string.Empty;
                if (blueprint.IndexOf("neutron", StringComparison.OrdinalIgnoreCase) >= 0
                    || item.HasTagOrProperty("Neutron")
                    || item.HasTagOrProperty("Neutronic"))
                {
                    reason = "neutronic";
                    return true;
                }

                LiquidFueledEnergyCell fueled = item.GetPart<LiquidFueledEnergyCell>();
                if (fueled != null && string.Equals(fueled.Liquid, "neutronflux", StringComparison.OrdinalIgnoreCase))
                {
                    reason = "neutron-flux fueled";
                    return true;
                }
                LiquidVolume volume = item.LiquidVolume;
                if (volume != null
                    && (volume.HasLiquid("neutronflux")
                        || string.Equals(volume.Primary, "neutronflux", StringComparison.OrdinalIgnoreCase)))
                {
                    reason = "contains neutron flux";
                    return true;
                }
                return false;
            }
            catch (Exception exception)
            {
                reason = "danger check failed closed: " + exception.Message;
                return true;
            }
        }

        private static bool IsValid(GameObject item)
        {
            try
            {
                return item != null && item.IsValid();
            }
            catch
            {
                return false;
            }
        }

        private enum ReplacementOutcome
        {
            Skipped,
            Completed,
            Stop
        }

        private enum RevalidationOutcome
        {
            Ready,
            Skipped,
            Stop
        }

        private static ReplacementOutcome TryExecuteReplacement(
            AutopilotSafetyContext context,
            AutopilotChargeReport report,
            AutopilotChargeCandidate candidate,
            ChargeRules rules,
            bool missingOrEmptyOnly)
        {
            GameObject actor = context.Actor;
            EnergyCellSocket socket;
            string revalidationReason;
            try
            {
                RevalidationOutcome revalidation = TryRevalidateCandidate(
                    context,
                    candidate,
                    rules,
                    missingOrEmptyOnly,
                    out socket,
                    out revalidationReason);
                if (revalidation == RevalidationOutcome.Stop)
                {
                    StopReplacement(
                        report,
                        candidate == null ? null : candidate.Target,
                        "request stopped before the next vanilla Replace Cell action: " + revalidationReason,
                        null,
                        possiblePartial: report.ReplacementAttempts > 0 || report.ReplacementsDone > 0);
                    return ReplacementOutcome.Stop;
                }
                if (revalidation == RevalidationOutcome.Skipped)
                {
                    AddSkip(report, candidate == null ? null : candidate.Target,
                        "candidate changed after planning; skipped before action: " + revalidationReason);
                    return ReplacementOutcome.Skipped;
                }
            }
            catch (Exception exception)
            {
                StopReplacement(report, candidate == null ? null : candidate.Target,
                    "candidate revalidation threw before the vanilla Replace Cell action",
                    exception,
                    possiblePartial: true);
                return ReplacementOutcome.Stop;
            }

            GameObject replacement = candidate.ReplacementCell;
            GameObject oldCell = socket.Cell;
            report.ReplacementAttempted = true;
            report.ReplacementAttempts++;

            bool vanillaResult;
            try
            {
                vanillaResult = InventoryActionEvent.Check(
                    candidate.Target,
                    actor,
                    candidate.Target,
                    EnergyCellSocket.REPLACE_CELL_INTERACTION,
                    Auto: true,
                    Silent: true,
                    ObjectTarget: replacement);
            }
            catch (Exception exception)
            {
                string postExceptionReason;
                if (MinimumSocketResultHolds(
                    candidate.Target,
                    socket,
                    oldCell,
                    out postExceptionReason))
                {
                    report.ReplacementsDone++;
                }
                StopReplacement(report, candidate.Target,
                    "the vanilla Replace Cell action threw; its actual socket state was left as-is by the mod"
                    + (string.IsNullOrEmpty(postExceptionReason) ? string.Empty : ": " + postExceptionReason),
                    exception,
                    possiblePartial: true);
                return ReplacementOutcome.Stop;
            }

            string postconditionReason;
            bool installed = MinimumSocketResultHolds(
                candidate.Target,
                socket,
                oldCell,
                out postconditionReason);
            if (installed)
            {
                report.ReplacementsDone++;
            }

            if (!vanillaResult)
            {
                StopReplacement(report, candidate.Target,
                    "the vanilla Replace Cell action returned false; no retry or repair was attempted"
                    + (installed ? ", although the socket now contains a replacement cell" : ": " + postconditionReason),
                    null,
                    possiblePartial: true);
                return ReplacementOutcome.Stop;
            }

            if (!installed)
            {
                StopReplacement(report, candidate.Target,
                    "the vanilla Replace Cell action did not satisfy its minimum socket result: "
                    + postconditionReason + "; no retry or repair was attempted",
                    null,
                    possiblePartial: true);
                return ReplacementOutcome.Stop;
            }

            return ReplacementOutcome.Completed;
        }

        private static RevalidationOutcome TryRevalidateCandidate(
            AutopilotSafetyContext context,
            AutopilotChargeCandidate candidate,
            ChargeRules rules,
            bool missingOrEmptyOnly,
            out EnergyCellSocket socket,
            out string reason)
        {
            GameObject actor = context == null ? null : context.Actor;
            socket = null;
            reason = string.Empty;
            if (candidate == null)
            {
                reason = "null candidate";
                return RevalidationOutcome.Skipped;
            }
            if (context == null || context.Blocked)
            {
                reason = context == null ? "missing safety context" : context.BlockReason;
                return RevalidationOutcome.Stop;
            }
            AutopilotEquipmentAutomationSettings equipmentSettings = context.Settings.Equipment;
            if (!GameObject.Validate(actor) || !actor.IsPlayer())
            {
                reason = "actor is no longer a valid player";
                return RevalidationOutcome.Stop;
            }

            string targetReason;
            if (!IsSafeTarget(actor, candidate.Target, rules, out socket, out targetReason))
            {
                reason = "target no longer eligible: " + targetReason;
                return RevalidationOutcome.Skipped;
            }
            if (!ReferenceEquals(socket, candidate.Socket))
            {
                reason = "target socket changed after planning";
                return RevalidationOutcome.Skipped;
            }
            if (!ReferenceEquals(socket.Cell, candidate.CurrentCell))
            {
                reason = "current cell changed after planning";
                return RevalidationOutcome.Skipped;
            }

            int currentPercent = socket.Cell == null ? -1 : GetChargePercent(socket.Cell);
            if (socket.Cell != null && currentPercent < 0)
            {
                reason = "current cell charge is no longer readable";
                return RevalidationOutcome.Skipped;
            }
            if (socket.Cell != null && missingOrEmptyOnly && currentPercent > 0)
            {
                reason = "current cell is no longer empty";
                return RevalidationOutcome.Skipped;
            }
            if (socket.Cell != null && !missingOrEmptyOnly && currentPercent > equipmentSettings.ChargeLowThreshold)
            {
                reason = "current cell is no longer below the configured threshold";
                return RevalidationOutcome.Skipped;
            }

            string replacementReason;
            if (!IsSafeReplacementCell(actor, candidate.ReplacementCell, rules, out replacementReason))
            {
                reason = "replacement cell no longer eligible: " + replacementReason;
                return RevalidationOutcome.Skipped;
            }
            if (candidate.ReplacementCell.Count <= 0)
            {
                reason = "replacement stack has no remaining capacity";
                return RevalidationOutcome.Skipped;
            }

            int replacementPercent = GetChargePercent(candidate.ReplacementCell);
            if (replacementPercent <= currentPercent)
            {
                reason = "replacement cell is no longer better than the current cell";
                return RevalidationOutcome.Skipped;
            }
            if (socket.Cell != null
                && replacementPercent < currentPercent + equipmentSettings.ChargeMinGain)
            {
                reason = "replacement gain is now below the configured minimum";
                return RevalidationOutcome.Skipped;
            }

            string slotReason;
            if (!CanBeSlotted(
                candidate.Target,
                socket,
                candidate.ReplacementCell,
                out slotReason,
                throwOnInspectionFailure: true))
            {
                reason = "replacement failed final CanBeSlotted validation: " + slotReason;
                return RevalidationOutcome.Skipped;
            }
            return RevalidationOutcome.Ready;
        }

        private static bool MinimumSocketResultHolds(
            GameObject target,
            EnergyCellSocket plannedSocket,
            GameObject oldCell,
            out string reason)
        {
            reason = string.Empty;
            try
            {
                GameObject validatedTarget = target;
                if (!GameObject.Validate(ref validatedTarget))
                {
                    reason = "target is no longer valid";
                    return false;
                }
                EnergyCellSocket liveSocket = validatedTarget.GetPart<EnergyCellSocket>();
                if (liveSocket == null || !ReferenceEquals(liveSocket, plannedSocket))
                {
                    reason = "target socket is missing or changed";
                    return false;
                }

                GameObject installed = liveSocket.Cell;
                if (!GameObject.Validate(ref installed))
                {
                    reason = oldCell == null
                        ? "socket is still empty"
                        : "old cell may have been removed but the replacement is not installed";
                    return false;
                }
                if (ReferenceEquals(installed, oldCell))
                {
                    reason = "socket still contains the old cell";
                    return false;
                }
                if (!liveSocket.CompatibleCell(installed))
                {
                    reason = "socket contains an incompatible replacement cell";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                reason = "postcondition inspection failed: " + exception.Message;
                return false;
            }
        }

        private static void StopReplacement(
            AutopilotChargeReport report,
            GameObject target,
            string reason,
            Exception exception,
            bool possiblePartial)
        {
            report.Blocked = true;
            report.BlockReason = reason;
            report.PossiblePartial = report.PossiblePartial || possiblePartial;
            AddSkip(report, target, reason);
            string message = "Charge stopped after " + report.ReplacementAttempts
                + " vanilla-risk-equivalent Replace Cell submission(s) for "
                + DescribeNoThrow(target) + ": " + reason;
            if (exception == null)
            {
                AutopilotLog.Warn(message);
            }
            else
            {
                AutopilotLog.Error(message, exception);
            }
        }

        private static int GetChargePercent(GameObject cellObject)
        {
            if (cellObject == null)
            {
                return -1;
            }

            EnergyCell cell = cellObject.GetPart<EnergyCell>();
            if (cell != null)
            {
                try
                {
                    return EnergyStorage.GetChargePercentage(cell.Charge, cell.MaxCharge);
                }
                catch
                {
                    return cell.MaxCharge <= 0 ? 0 : Math.Max(0, Math.Min(100, cell.Charge * 100 / Math.Max(1, cell.MaxCharge)));
                }
            }

            LiquidFueledEnergyCell liquidCell = cellObject.GetPart<LiquidFueledEnergyCell>();
            if (liquidCell != null)
            {
                try
                {
                    return Math.Max(0, Math.Min(100, liquidCell.GetChargePercentage()));
                }
                catch
                {
                    return -1;
                }
            }

            try
            {
                IEnergyCell genericCell = cellObject.GetPartDescendedFrom<IEnergyCell>();
                if (genericCell != null)
                {
                    return Math.Max(0, Math.Min(100, genericCell.GetChargePercentage()));
                }
            }
            catch
            {
                return -1;
            }

            return -1;
        }

        private static bool MatchesOptionalFilter(GameObject item, List<AutopilotItemRule> rules, out string reason)
        {
            if (CountEnabled(rules) == 0)
            {
                reason = "no active filter";
                return true;
            }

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

            reason = "no enabled charge rule matched";
            return false;
        }

        private static int CountEnabled(List<AutopilotItemRule> rules)
        {
            int count = 0;
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i] != null && rules[i].Enabled)
                {
                    count++;
                }
            }
            return count;
        }

        private static void AddSkip(AutopilotChargeReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 40 || string.IsNullOrEmpty(reason))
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
