using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal enum AutopilotUnloadScope
    {
        Ammo,
        Cells,
        AmmoAndCells
    }

    internal sealed class AutopilotUnloadReport
    {
        public AutopilotUnloadScope Scope;
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int RulesLoaded;
        public int AmmoRulesLoaded;
        public int CellRulesLoaded;
        public int EquippedContainerRulesLoaded;
        public int ItemsScanned;
        public int WeaponsWithAmmo;
        public int ItemsWithCells;
        public int AmmoUnloaded;
        public int CellsEjected;
        public int CandidatesPlanned;
        public int CandidatesSkipped;
        public int ActionsSubmitted;
        public int ActionsReturnedFalse;
        public int ActionExceptions;
        public bool PossiblePartial;
        public bool ActionSubmitted;
        public string ActionKind;
        public bool ActionReturnObserved;
        public bool ActionReturned;
        public bool PostconditionSatisfied;
        public string ActionFailure;
        public int RuleFiltered;
        public int LiquidBearingSkipped;
        public int StackMergeRiskSkipped;
        public readonly List<string> Items = new List<string>();
        public readonly List<string> Skips = new List<string>();

        private string OperationName
        {
            get
            {
                switch (Scope)
                {
                    case AutopilotUnloadScope.Ammo:
                        return "ammunition ejection";
                    case AutopilotUnloadScope.Cells:
                        return "power-cell ejection";
                    default:
                        return "combined unload";
                }
            }
        }

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    if (ActionSubmitted)
                    {
                        return "stopped after " + ActionsSubmitted + " original unload action(s)"
                            + " (observed removed: " + AmmoUnloaded + " ammo stack(s), "
                            + CellsEjected + " cell(s)): " + BlockReason
                            + (PossiblePartial ? " Possible partial result; inspect inventory before retrying." : string.Empty);
                    }
                    return "blocked: " + BlockReason;
                }
                if (!Executed)
                {
                    switch (Scope)
                    {
                        case AutopilotUnloadScope.Ammo:
                            return CandidatesPlanned + " eligible ammunition stack(s) planned; "
                                + LiquidBearingSkipped + " liquid-bearing target(s) skipped.";
                        case AutopilotUnloadScope.Cells:
                            return CandidatesPlanned + " eligible power cell(s) planned; "
                                + LiquidBearingSkipped + " liquid-bearing target(s) skipped.";
                        default:
                            return WeaponsWithAmmo + " weapon(s) with ammo and " + ItemsWithCells
                                + " item(s) with cells.";
                    }
                }
                if (Scope == AutopilotUnloadScope.Ammo)
                {
                    return "ejected " + AmmoUnloaded + " ammunition stack(s); skipped "
                        + CandidatesSkipped + " stale candidate(s).";
                }
                if (Scope == AutopilotUnloadScope.Cells)
                {
                    return "ejected " + CellsEjected + " power cell(s); skipped "
                        + CandidatesSkipped + " stale candidate(s).";
                }
                return "unloaded " + AmmoUnloaded + " ammo stack(s) and ejected "
                    + CellsEjected + " cell(s); skipped " + CandidatesSkipped + " stale candidate(s).";
            }
        }

        public string BuildConfirmationText()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Qud Autopilot planned ").Append(CandidatesPlanned).Append(' ')
                .Append(OperationName).Append(" action(s).");
            builder.AppendLine().AppendLine();
            builder.AppendLine("This action never pours, drains, transfers, or otherwise unloads liquid.");
            builder.AppendLine("Any target or contained payload holding liquid is skipped, including neutron flux and modded liquids.");
            if (Scope == AutopilotUnloadScope.Ammo)
            {
                builder.AppendLine("Ammunition targets at risk of becoming an invalid merged container are also skipped.");
            }
            else if (Scope == AutopilotUnloadScope.Cells)
            {
                builder.AppendLine("The original removal may stack the ejected cells; it does not stack-check the artifact container.");
            }
            builder.AppendLine();
            builder.AppendLine("Each accepted target uses one original game action. Earlier results remain committed if a later action fails.");
            if (Items.Count > 0)
            {
                builder.AppendLine().AppendLine("Planned candidates:");
                int shown = Math.Min(8, Items.Count);
                for (int i = 0; i < shown; i++)
                {
                    builder.Append("- ").AppendLine(Items[i]);
                }
                if (Items.Count > shown)
                {
                    builder.Append("- ... and ").Append(Items.Count - shown).AppendLine(" more (full preview is in the log)");
                }
            }
            builder.AppendLine().Append("Proceed?");
            return builder.ToString();
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Unload scope: " + OperationName);
            builder.AppendLine("Unload " + (Executed ? "run" : "preview"));
            builder.AppendLine("Rules loaded: " + RulesLoaded);
            builder.AppendLine("Ammo rules loaded: " + AmmoRulesLoaded);
            builder.AppendLine("Cell rules loaded: " + CellRulesLoaded);
            builder.AppendLine("Equipped container rules loaded: " + EquippedContainerRulesLoaded);
            builder.AppendLine("Items scanned: " + ItemsScanned);
            builder.AppendLine("Weapons with ammo: " + WeaponsWithAmmo);
            builder.AppendLine("Items with cells: " + ItemsWithCells);
            builder.AppendLine("Candidates planned: " + CandidatesPlanned);
            builder.AppendLine("Stale candidates skipped: " + CandidatesSkipped);
            builder.AppendLine("Ammo unloaded: " + AmmoUnloaded);
            builder.AppendLine("Cells ejected: " + CellsEjected);
            builder.AppendLine("Original actions submitted: " + ActionsSubmitted);
            builder.AppendLine("Original actions returned false: " + ActionsReturnedFalse);
            builder.AppendLine("Original action exceptions: " + ActionExceptions);
            builder.AppendLine("Possible partial result: " + PossiblePartial);
            builder.AppendLine("Last original action kind: "
                + (string.IsNullOrEmpty(ActionKind) ? "<none>" : ActionKind));
            builder.AppendLine("Last original action return observed: " + ActionReturnObserved);
            builder.AppendLine("Last original action returned: " + ActionReturned);
            builder.AppendLine("Last minimal removal observation satisfied: " + PostconditionSatisfied);
            if (!string.IsNullOrEmpty(ActionFailure))
            {
                builder.AppendLine("Action failure: " + ActionFailure);
            }
            builder.AppendLine("Filtered by rule: " + RuleFiltered);
            builder.AppendLine("Liquid-bearing targets skipped: " + LiquidBearingSkipped);
            builder.AppendLine("Potential stack-merge targets skipped: " + StackMergeRiskSkipped);
            builder.AppendLine("Liquid boundary: this operation never drains or transfers liquid; any target or payload containing liquid is skipped before an original action.");
            builder.AppendLine("Risk model: each planned candidate gets at most one vanilla ammo action or cell-removal subtransaction; completed earlier items are retained, and the mod does not rewrite payloads, counts, or container shapes.");
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Items.Count > 0)
            {
                builder.AppendLine("Candidates:");
                for (int i = 0; i < Items.Count; i++)
                {
                    builder.AppendLine("- " + Items[i]);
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

    internal static class AutopilotUnload
    {
        private sealed class UnloadRules
        {
            public readonly List<AutopilotItemRule> Ammo = new List<AutopilotItemRule>();
            public readonly List<AutopilotItemRule> Cells = new List<AutopilotItemRule>();
            public readonly List<AutopilotItemRule> EquippedContainers = new List<AutopilotItemRule>();
        }

        private enum UnloadCandidateKind
        {
            Ammo,
            Cell
        }

        private sealed class UnloadCandidate
        {
            public UnloadCandidateKind Kind;
            public GameObject Item;
            public GameObject Payload;
            public MagazineAmmoLoader Loader;
            public EnergyCellSocket Socket;
        }

        public static AutopilotUnloadReport Preview(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: false),
                AutopilotUnloadScope.AmmoAndCells);
        }

        public static AutopilotUnloadReport Run(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: true),
                AutopilotUnloadScope.AmmoAndCells);
        }

        public static AutopilotUnloadReport PreviewAmmo(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: false),
                AutopilotUnloadScope.Ammo);
        }

        public static AutopilotUnloadReport RunAmmo(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: true),
                AutopilotUnloadScope.Ammo);
        }

        public static AutopilotUnloadReport PreviewCells(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: false),
                AutopilotUnloadScope.Cells);
        }

        public static AutopilotUnloadReport RunCells(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: true),
                AutopilotUnloadScope.Cells);
        }

        private static AutopilotUnloadReport BuildReportNoThrow(
            AutopilotSafetyContext context,
            AutopilotUnloadScope scope)
        {
            try
            {
                return BuildReport(context, scope);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Unload inspection failed closed before an original action was submitted", exception);
                return new AutopilotUnloadReport
                {
                    Scope = scope,
                    Executed = context != null && context.Execute,
                    Blocked = true,
                    BlockReason = "unload inspection failed closed: " + exception.Message
                };
            }
        }

        private static AutopilotUnloadReport BuildReport(
            AutopilotSafetyContext context,
            AutopilotUnloadScope scope)
        {
            bool execute = context != null && context.Execute;
            GameObject actor = context == null ? null : context.Actor;
            AutopilotUnloadReport report = new AutopilotUnloadReport
            {
                Scope = scope,
                Executed = execute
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

            UnloadRules rules;
            string rulesError;
            if (!TryLoadUnloadRules(out rules, out rulesError))
            {
                report.Blocked = true;
                report.BlockReason = "unload rules safe-paused: " + rulesError;
                return report;
            }
            report.AmmoRulesLoaded = IncludesAmmo(scope) ? CountEnabled(rules.Ammo) : 0;
            report.CellRulesLoaded = IncludesCells(scope) ? CountEnabled(rules.Cells) : 0;
            report.EquippedContainerRulesLoaded = CountEnabled(rules.EquippedContainers);
            report.RulesLoaded = report.AmmoRulesLoaded + report.CellRulesLoaded
                + report.EquippedContainerRulesLoaded;

            if (actor.GetPart<Inventory>() == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no inventory";
                return report;
            }

            List<GameObject> items = GetUniqueInventoryAndEquipment(actor);
            report.ItemsScanned = items.Count;
            List<UnloadCandidate> candidates = PlanCandidates(actor, items, report, rules, scope);
            report.CandidatesPlanned = candidates.Count;
            if (execute)
            {
                RunCandidates(context, candidates, report, rules);
            }
            return report;
        }

        private static bool IncludesAmmo(AutopilotUnloadScope scope)
        {
            return scope == AutopilotUnloadScope.Ammo
                || scope == AutopilotUnloadScope.AmmoAndCells;
        }

        private static bool IncludesCells(AutopilotUnloadScope scope)
        {
            return scope == AutopilotUnloadScope.Cells
                || scope == AutopilotUnloadScope.AmmoAndCells;
        }

        private static bool TryLoadUnloadRules(out UnloadRules rules, out string error)
        {
            rules = new UnloadRules();
            AutopilotLoadedRuleFile loaded;
            if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.UnloadRulesFile, out loaded, out error))
            {
                return false;
            }
            if (!loaded.Enabled)
            {
                error = "rule file is disabled";
                return false;
            }
            rules.Ammo.AddRange(loaded.GetRules("unload_ammo", false));
            rules.Cells.AddRange(loaded.GetRules("unload_cell", false));
            rules.EquippedContainers.AddRange(loaded.GetRules("unload_equipped_container", false));
            error = null;
            return true;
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

        private static List<UnloadCandidate> PlanCandidates(
            GameObject actor,
            List<GameObject> items,
            AutopilotUnloadReport report,
            UnloadRules rules,
            AutopilotUnloadScope scope)
        {
            List<UnloadCandidate> candidates = new List<UnloadCandidate>();
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                try
                {
                    bool hasSelectedPayload = false;
                    if (IncludesAmmo(scope))
                    {
                        MagazineAmmoLoader loader = item.GetPart<MagazineAmmoLoader>();
                        if (loader != null)
                        {
                            GameObject ammo = loader.Ammo;
                            hasSelectedPayload = GameObject.Validate(ref ammo);
                        }
                    }
                    if (!hasSelectedPayload && IncludesCells(scope))
                    {
                        EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
                        if (socket != null)
                        {
                            GameObject cell = socket.Cell;
                            hasSelectedPayload = GameObject.Validate(ref cell);
                        }
                    }
                    if (!hasSelectedPayload)
                    {
                        continue;
                    }

                    string skipReason;
                    if (!TryVerifyNoLiquidContents(item, out skipReason))
                    {
                        report.LiquidBearingSkipped++;
                        AddSkip(report, item, "liquid safety boundary: " + skipReason);
                        continue;
                    }
                    if (!IsSafeInventoryItem(actor, item, rules, out skipReason))
                    {
                        AddSkip(report, item, skipReason);
                        continue;
                    }
                    if (IncludesAmmo(scope))
                    {
                        PlanAmmoCandidate(actor, item, report, rules, candidates);
                    }
                    if (IncludesCells(scope))
                    {
                        PlanCellCandidate(actor, item, report, rules, candidates);
                    }
                }
                catch (Exception exception)
                {
                    AddSkip(report, item, "candidate inspection failed closed: "
                        + exception.GetType().Name + ": " + exception.Message);
                }
            }
            return candidates;
        }

        private static void PlanAmmoCandidate(
            GameObject actor,
            GameObject item,
            AutopilotUnloadReport report,
            UnloadRules rules,
            List<UnloadCandidate> candidates)
        {
            MagazineAmmoLoader loader = item.GetPart<MagazineAmmoLoader>();
            if (loader == null)
            {
                return;
            }
            GameObject ammo = loader.Ammo;
            if (!GameObject.Validate(ref ammo))
            {
                return;
            }

            string reason;
            if (!TryVerifyNoLiquidContents(ammo, out reason))
            {
                report.LiquidBearingSkipped++;
                AddSkip(report, item, "loaded ammo carries liquid and is never unloaded: " + reason);
                return;
            }
            if (!IsSafeContainedPayload(actor, item, ammo, out reason))
            {
                AddSkip(report, item, "loaded ammo is not safe: " + reason);
                return;
            }
            if (HasPotentialEmptyMergePeer(actor, item, UnloadCandidateKind.Ammo, out reason))
            {
                report.StackMergeRiskSkipped++;
                AddSkip(report, item, "ammo ejection could invalidate a merged container: " + reason);
                return;
            }
            if (!MatchesOptionalFilter(ammo, rules.Ammo, out reason))
            {
                report.RuleFiltered++;
                AddSkip(report, item, "ammo filtered by unload rules: " + DescribeNoThrow(ammo));
                return;
            }

            report.WeaponsWithAmmo++;
            report.Items.Add(DescribeNoThrow(item) + " has ammo: " + DescribeNoThrow(ammo)
                + " (" + reason + ")");
            candidates.Add(new UnloadCandidate
            {
                Kind = UnloadCandidateKind.Ammo,
                Item = item,
                Payload = ammo,
                Loader = loader
            });
        }

        private static void PlanCellCandidate(
            GameObject actor,
            GameObject item,
            AutopilotUnloadReport report,
            UnloadRules rules,
            List<UnloadCandidate> candidates)
        {
            EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
            if (socket == null)
            {
                return;
            }
            GameObject cell = socket.Cell;
            if (!GameObject.Validate(ref cell))
            {
                return;
            }

            string reason;
            if (!TryVerifyNoLiquidContents(cell, out reason))
            {
                report.LiquidBearingSkipped++;
                AddSkip(report, item, "slotted cell carries liquid and is never ejected: " + reason);
                return;
            }
            if (!IsSafeContainedPayload(actor, item, cell, out reason))
            {
                AddSkip(report, item, "slotted cell is not safe: " + reason);
                return;
            }
            if (!MatchesOptionalFilter(cell, rules.Cells, out reason))
            {
                report.RuleFiltered++;
                AddSkip(report, item, "cell filtered by unload rules: " + DescribeNoThrow(cell));
                return;
            }

            report.ItemsWithCells++;
            report.Items.Add(DescribeNoThrow(item) + " has cell: " + DescribeNoThrow(cell)
                + " (" + reason + ")");
            candidates.Add(new UnloadCandidate
            {
                Kind = UnloadCandidateKind.Cell,
                Item = item,
                Payload = cell,
                Socket = socket
            });
        }

        private static void RunCandidates(
            AutopilotSafetyContext context,
            List<UnloadCandidate> candidates,
            AutopilotUnloadReport report,
            UnloadRules rules)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                UnloadCandidate candidate = candidates[i];
                try
                {
                    string reason;
                    if (!TryValidateExecutionActor(context, out reason))
                    {
                        StopBeforeAction(report, "unload actor preflight failed: " + reason);
                        return;
                    }

                    bool valid = candidate.Kind == UnloadCandidateKind.Ammo
                        ? TryValidateAmmoCandidate(context.Actor, candidate, rules, out reason)
                        : TryValidateCellCandidate(context.Actor, candidate, rules, out reason);
                    if (!valid)
                    {
                        report.CandidatesSkipped++;
                        AddSkip(report, candidate.Item, "planned candidate became stale: " + reason);
                        continue;
                    }

                    bool completed = candidate.Kind == UnloadCandidateKind.Ammo
                        ? ExecuteAmmoCandidate(context.Actor, candidate, report)
                        : ExecuteCellCandidate(context.Actor, candidate, report);
                    if (!completed)
                    {
                        return;
                    }
                }
                catch (Exception exception)
                {
                    StopBeforeAction(
                        report,
                        "unload candidate preflight threw " + exception.GetType().Name + ": "
                            + exception.Message);
                    LogErrorNoThrow("Unload candidate preflight failed; earlier original actions were retained", exception);
                    return;
                }
            }
        }

        private static bool ExecuteAmmoCandidate(
            GameObject actor,
            UnloadCandidate candidate,
            AutopilotUnloadReport report)
        {
            BeginAction(report, "UnloadMagazineAmmo");
            string exceptionMessage = null;
            try
            {
                report.ActionReturned = InventoryActionEvent.Check(
                    candidate.Item,
                    actor,
                    candidate.Item,
                    "UnloadMagazineAmmo",
                    Auto: true,
                    Silent: true);
                report.ActionReturnObserved = true;
            }
            catch (Exception exception)
            {
                report.ActionExceptions++;
                exceptionMessage = exception.GetType().Name + ": " + exception.Message;
                LogErrorNoThrow("Original UnloadMagazineAmmo action threw; no custom rollback was attempted", exception);
            }

            bool removed;
            string observation;
            bool observationAvailable = TryObserveAmmoRemoval(candidate, out removed, out observation);
            report.PostconditionSatisfied = observationAvailable && removed;
            if (report.PostconditionSatisfied)
            {
                report.AmmoUnloaded++;
            }
            return FinishAction(report, exceptionMessage, observationAvailable, removed, observation);
        }

        private static bool ExecuteCellCandidate(
            GameObject actor,
            UnloadCandidate candidate,
            AutopilotUnloadReport report)
        {
            BeginAction(report, "EnergyCellSocket.AttemptRemoveCell");
            string exceptionMessage = null;
            try
            {
                report.ActionReturned = SubmitOriginalCellRemoval(actor, candidate.Item, candidate.Socket);
                report.ActionReturnObserved = true;
            }
            catch (Exception exception)
            {
                report.ActionExceptions++;
                exceptionMessage = exception.GetType().Name + ": " + exception.Message;
                LogErrorNoThrow("Original EnergyCellSocket.AttemptRemoveCell action threw; no custom rollback was attempted", exception);
            }

            bool removed;
            string observation;
            bool observationAvailable = TryObserveCellRemoval(candidate, out removed, out observation);
            report.PostconditionSatisfied = observationAvailable && removed;
            if (report.PostconditionSatisfied)
            {
                report.CellsEjected++;
            }
            return FinishAction(report, exceptionMessage, observationAvailable, removed, observation);
        }

        private static void BeginAction(AutopilotUnloadReport report, string kind)
        {
            report.ActionKind = kind;
            report.ActionSubmitted = true;
            report.ActionsSubmitted++;
            report.ActionReturnObserved = false;
            report.ActionReturned = false;
            report.PostconditionSatisfied = false;
            report.ActionFailure = null;
        }

        private static bool FinishAction(
            AutopilotUnloadReport report,
            string exceptionMessage,
            bool observationAvailable,
            bool removed,
            string observation)
        {
            StringBuilder failure = new StringBuilder();
            bool uncertainCurrentAction = false;
            if (!string.IsNullOrEmpty(exceptionMessage))
            {
                failure.Append("original action threw ").Append(exceptionMessage);
                uncertainCurrentAction = true;
            }
            else if (!report.ActionReturnObserved)
            {
                failure.Append("original action did not produce an observable return value");
                uncertainCurrentAction = true;
            }
            else if (!report.ActionReturned)
            {
                report.ActionsReturnedFalse++;
                failure.Append("original action returned false");
                uncertainCurrentAction = removed || !observationAvailable;
            }

            if (!observationAvailable)
            {
                AppendFailure(failure, "minimal removal observation was unavailable: " + observation);
                uncertainCurrentAction = true;
            }
            else if (!removed)
            {
                AppendFailure(failure, "the container is not empty after unload: " + observation);
                uncertainCurrentAction = true;
            }

            if (failure.Length == 0)
            {
                return true;
            }

            report.ActionFailure = failure.ToString();
            report.Blocked = true;
            report.BlockReason = report.ActionFailure
                + "; remaining planned candidates were not attempted and no handwritten rollback was used";
            report.PossiblePartial = report.PossiblePartial
                || uncertainCurrentAction
                || report.AmmoUnloaded + report.CellsEjected > 0;
            AutopilotLog.Warn("Unload stopped after " + report.ActionsSubmitted
                + " original action(s): " + report.BlockReason);
            return false;
        }

        private static void AppendFailure(StringBuilder failure, string text)
        {
            if (failure.Length > 0)
            {
                failure.Append("; ");
            }
            failure.Append(text);
        }

        private static bool TryObserveAmmoRemoval(
            UnloadCandidate candidate,
            out bool removed,
            out string reason)
        {
            removed = false;
            GameObject item = candidate.Item;
            if (!GameObject.Validate(ref item))
            {
                reason = "container became invalid";
                return false;
            }
            try
            {
                MagazineAmmoLoader liveLoader = item.GetPart<MagazineAmmoLoader>();
                if (liveLoader == null)
                {
                    removed = true;
                    reason = "the magazine loader was removed";
                    return true;
                }

                GameObject liveAmmo = liveLoader.Ammo;
                removed = !GameObject.Validate(ref liveAmmo);
                reason = removed
                    ? "the live magazine loader is empty"
                    : ReferenceEquals(liveAmmo, candidate.Payload)
                        ? "the planned payload remains in the live magazine loader"
                        : "a different payload is installed in the live magazine loader";
                return true;
            }
            catch (Exception exception)
            {
                reason = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool TryObserveCellRemoval(
            UnloadCandidate candidate,
            out bool removed,
            out string reason)
        {
            removed = false;
            GameObject item = candidate.Item;
            if (!GameObject.Validate(ref item))
            {
                reason = "container became invalid";
                return false;
            }
            try
            {
                EnergyCellSocket liveSocket = item.GetPart<EnergyCellSocket>();
                if (liveSocket == null)
                {
                    removed = true;
                    reason = "the energy-cell socket was removed";
                    return true;
                }

                GameObject liveCell = liveSocket.Cell;
                removed = !GameObject.Validate(ref liveCell);
                reason = removed
                    ? "the live energy-cell socket is empty"
                    : ReferenceEquals(liveCell, candidate.Payload)
                        ? "the planned payload remains in the live energy-cell socket"
                        : "a different payload is installed in the live energy-cell socket";
                return true;
            }
            catch (Exception exception)
            {
                reason = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool SubmitOriginalCellRemoval(
            GameObject actor,
            GameObject item,
            EnergyCellSocket socket)
        {
            InventoryActionEvent action = InventoryActionEvent.FromPool();
            try
            {
                action.Actor = actor;
                action.Item = item;
                action.Command = EnergyCellSocket.REPLACE_CELL_INTERACTION;
                action.Auto = true;
                action.Silent = true;
                return socket.AttemptRemoveCell(actor, action, CheckStack: true);
            }
            finally
            {
                InventoryActionEvent.ResetTo(ref action);
            }
        }

        private static void StopBeforeAction(AutopilotUnloadReport report, string reason)
        {
            report.Blocked = true;
            report.BlockReason = reason;
            report.PossiblePartial = report.PossiblePartial || report.ActionsSubmitted > 0;
        }

        private static void LogErrorNoThrow(string message, Exception exception)
        {
            try
            {
                AutopilotLog.Error(message, exception);
            }
            catch
            {
            }
        }

        private static bool TryValidateAmmoCandidate(
            GameObject actor,
            UnloadCandidate candidate,
            UnloadRules rules,
            out string reason)
        {
            GameObject item = candidate.Item;
            GameObject ammo = candidate.Payload;
            if (!IsSafeInventoryItem(actor, item, rules, out reason))
            {
                return false;
            }
            if (!TryVerifyNoLiquidContents(ammo, out reason))
            {
                reason = "loaded ammo gained or revealed liquid before execution: " + reason;
                return false;
            }
            if (item.GetPart<MagazineAmmoLoader>() != candidate.Loader
                || candidate.Loader.Ammo != ammo)
            {
                reason = "weapon loader or planned ammo changed";
                return false;
            }
            if (!IsSafeContainedPayload(actor, item, ammo, out reason))
            {
                return false;
            }
            if (!MatchesOptionalFilter(ammo, rules.Ammo, out reason))
            {
                reason = "ammo no longer matches the unload rule snapshot: " + reason;
                return false;
            }
            if (HasPotentialEmptyMergePeer(actor, item, UnloadCandidateKind.Ammo, out reason))
            {
                reason = "ammo ejection could invalidate a merged container: " + reason;
                return false;
            }
            return true;
        }

        private static bool TryValidateCellCandidate(
            GameObject actor,
            UnloadCandidate candidate,
            UnloadRules rules,
            out string reason)
        {
            GameObject item = candidate.Item;
            GameObject cell = candidate.Payload;
            if (!IsSafeInventoryItem(actor, item, rules, out reason))
            {
                return false;
            }
            if (!TryVerifyNoLiquidContents(cell, out reason))
            {
                reason = "slotted cell gained or revealed liquid before execution: " + reason;
                return false;
            }
            if (item.GetPart<EnergyCellSocket>() != candidate.Socket
                || candidate.Socket.Cell != cell)
            {
                reason = "energy-cell socket or planned cell changed";
                return false;
            }
            if (!IsSafeContainedPayload(actor, item, cell, out reason))
            {
                return false;
            }
            if (!MatchesOptionalFilter(cell, rules.Cells, out reason))
            {
                reason = "cell no longer matches the unload rule snapshot: " + reason;
                return false;
            }
            return true;
        }

        private static bool TryValidateExecutionActor(
            AutopilotSafetyContext context,
            out string reason)
        {
            GameObject actor = context == null ? null : context.Actor;
            reason = string.Empty;
            if (context == null || context.Blocked)
            {
                reason = context == null ? "missing safety context" : context.BlockReason;
                return false;
            }
            if (!GameObject.Validate(actor) || !actor.IsPlayer())
            {
                reason = "actor is no longer a valid player";
                return false;
            }
            if (actor.GetPart<Inventory>() == null)
            {
                reason = "actor no longer has an inventory";
                return false;
            }
            if (actor.IsInStasis())
            {
                reason = "actor is in stasis";
                return false;
            }
            if (!actor.CheckFrozen(Telepathic: false, Telekinetic: true, Silent: true))
            {
                reason = "actor is frozen and cannot take an inventory action";
                return false;
            }
            return true;
        }

        private static bool IsSafeContainedPayload(
            GameObject actor,
            GameObject container,
            GameObject payload,
            out string reason)
        {
            reason = string.Empty;
            if (payload == null || !GameObject.Validate(ref payload))
            {
                reason = "invalid payload";
                return false;
            }
            if (!payload.IsReal || payload.IsCreature)
            {
                reason = "payload is not a real item";
                return false;
            }
            if (payload.Count <= 0)
            {
                reason = "payload has a non-positive stack count";
                return false;
            }
            if (payload.IsImportant())
            {
                reason = "payload is important or quest-related";
                return false;
            }
            if (!payload.Understood())
            {
                reason = "payload is unidentified";
                return false;
            }
            if (payload.IsTemporary)
            {
                reason = "payload is temporary";
                return false;
            }
            if (payload.IsInStasis())
            {
                reason = "payload is in stasis";
                return false;
            }
            if (!payload.PhaseMatches(actor))
            {
                reason = "payload is out of phase with the actor";
                return false;
            }

            GameObject objectContext;
            try
            {
                objectContext = payload.GetObjectContext();
            }
            catch (Exception exception)
            {
                reason = "payload context lookup failed closed: " + exception.Message;
                return false;
            }
            if (objectContext != container)
            {
                reason = "payload is not in the expected loader or socket context";
                return false;
            }
            return true;
        }

        private static bool TryVerifyNoLiquidContents(GameObject root, out string reason)
        {
            reason = string.Empty;
            if (root == null)
            {
                reason = "missing object; liquid state cannot be verified";
                return false;
            }

            try
            {
                List<GameObject> pending = new List<GameObject> { root };
                List<GameObject> visited = new List<GameObject>();
                for (int index = 0; index < pending.Count; index++)
                {
                    if (pending.Count > 64)
                    {
                        reason = "more than 64 contained objects; liquid state is too complex to verify safely";
                        return false;
                    }

                    GameObject current = pending[index];
                    if (!GameObject.Validate(ref current))
                    {
                        reason = "a contained object became invalid during liquid inspection";
                        return false;
                    }

                    bool alreadyVisited = false;
                    for (int i = 0; i < visited.Count; i++)
                    {
                        if (ReferenceEquals(visited[i], current))
                        {
                            alreadyVisited = true;
                            break;
                        }
                    }
                    if (alreadyVisited)
                    {
                        continue;
                    }
                    visited.Add(current);

                    LiquidVolume liquid = current.LiquidVolume;
                    if (liquid != null)
                    {
                        if (!ReferenceEquals(liquid.ParentObject, current))
                        {
                            reason = DescribeNoThrow(current)
                                + " has an unexpected LiquidVolume owner; liquid state failed closed";
                            return false;
                        }
                        if (liquid.Volume != 0)
                        {
                            reason = DescribeNoThrow(current) + " contains " + liquid.Volume
                                + " dram(s) of liquid";
                            return false;
                        }
                    }

                    IList<GameObject> contents = current.GetContents();
                    if (contents == null)
                    {
                        continue;
                    }
                    for (int i = 0; i < contents.Count; i++)
                    {
                        GameObject contained = contents[i];
                        if (contained != null)
                        {
                            pending.Add(contained);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                reason = "liquid inspection failed closed: " + exception.Message;
                return false;
            }

            reason = "no non-empty liquid volume was found";
            return true;
        }

        private static bool HasPotentialEmptyMergePeer(
            GameObject actor,
            GameObject item,
            UnloadCandidateKind kind,
            out string reason)
        {
            reason = string.Empty;
            if (item == null || item.InInventory != actor)
            {
                return false;
            }

            string blueprint = item.Blueprint;
            if (string.IsNullOrEmpty(blueprint))
            {
                reason = "the target has no stable Blueprint for a stack-merge check";
                return true;
            }

            List<GameObject> peers = GetUniqueInventoryAndEquipment(actor);
            for (int i = 0; i < peers.Count; i++)
            {
                GameObject peer = peers[i];
                if (ReferenceEquals(peer, item)
                    || !GameObject.Validate(ref peer)
                    || peer.InInventory != actor
                    || !string.Equals(peer.Blueprint, blueprint, StringComparison.Ordinal))
                {
                    continue;
                }

                bool empty;
                if (kind == UnloadCandidateKind.Ammo)
                {
                    MagazineAmmoLoader loader = peer.GetPart<MagazineAmmoLoader>();
                    if (loader == null)
                    {
                        continue;
                    }
                    GameObject ammo = loader.Ammo;
                    empty = !GameObject.Validate(ref ammo);
                }
                else
                {
                    EnergyCellSocket socket = peer.GetPart<EnergyCellSocket>();
                    if (socket == null)
                    {
                        continue;
                    }
                    GameObject cell = socket.Cell;
                    empty = !GameObject.Validate(ref cell);
                }

                if (empty)
                {
                    reason = "an empty directly carried peer with the same Blueprint already exists: "
                        + DescribeNoThrow(peer);
                    return true;
                }
            }
            return false;
        }

        private static bool MatchesOptionalFilter(
            GameObject item,
            List<AutopilotItemRule> rules,
            out string reason)
        {
            if (CountEnabled(rules) == 0)
            {
                reason = "no active type filter";
                return true;
            }
            return MatchesRequiredFilter(item, rules, out reason);
        }

        private static bool MatchesRequiredFilter(
            GameObject item,
            List<AutopilotItemRule> rules,
            out string reason)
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
            reason = "no enabled unload rule matched";
            return false;
        }

        private static bool IsSafeInventoryItem(
            GameObject actor,
            GameObject item,
            UnloadRules rules,
            out string reason)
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
            if (item == actor)
            {
                reason = "actor";
                return false;
            }
            if (!item.IsReal || item.IsCreature)
            {
                reason = "not a real inventory item";
                return false;
            }
            if (item.Count != 1)
            {
                reason = "stacked unload target is not safe for one original action";
                return false;
            }
            if (item.Implantee != null)
            {
                reason = "implanted item";
                return false;
            }
            if (item.IsTemporary)
            {
                reason = "temporary item";
                return false;
            }
            if (item.IsInStasis())
            {
                reason = "item in stasis";
                return false;
            }
            string liquidReason;
            if (!TryVerifyNoLiquidContents(item, out liquidReason))
            {
                reason = "liquid-bearing target is never unloaded: " + liquidReason;
                return false;
            }
            if (!item.PhaseMatches(actor))
            {
                reason = "item is out of phase with the actor";
                return false;
            }

            bool equippedByActor = item.Equipped == actor;
            bool directlyCarried = item.InInventory == actor;
            if (!equippedByActor && !directlyCarried)
            {
                reason = "not in actor direct inventory or equipment";
                return false;
            }
            if (item.Equipped != null && !equippedByActor)
            {
                reason = "equipped by a different object";
                return false;
            }
            if (equippedByActor)
            {
                string equippedReason;
                if (!MatchesRequiredFilter(item, rules.EquippedContainers, out equippedReason))
                {
                    reason = "equipped and not allowed by unload_equipped_container rules";
                    return false;
                }
            }
            if (item.IsImportant())
            {
                reason = "important or quest-related item";
                return false;
            }
            if (!item.Understood())
            {
                reason = "unidentified item";
                return false;
            }
            return true;
        }

        private static List<GameObject> GetUniqueInventoryAndEquipment(GameObject actor)
        {
            List<GameObject> source = actor.GetInventoryAndEquipment();
            List<GameObject> result = new List<GameObject>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                GameObject candidate = source[i];
                bool duplicate = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (ReferenceEquals(result[j], candidate))
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (!duplicate)
                {
                    result.Add(candidate);
                }
            }
            return result;
        }

        private static void AddSkip(AutopilotUnloadReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 40)
            {
                return;
            }
            report.Skips.Add(DescribeNoThrow(item) + ": " + reason);
        }

        private static string DescribeNoThrow(GameObject item)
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
                return AutopilotItemFacts.Describe(item);
            }
            catch
            {
                return "<unreadable item>";
            }
        }
    }
}
