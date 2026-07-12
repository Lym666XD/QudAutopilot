using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotUnloadReport
    {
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
        public readonly List<string> Items = new List<string>();
        public readonly List<string> Skips = new List<string>();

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
                    return WeaponsWithAmmo + " weapon(s) with ammo and " + ItemsWithCells
                        + " item(s) with cells.";
                }
                return "unloaded " + AmmoUnloaded + " ammo stack(s) and ejected "
                    + CellsEjected + " cell(s); skipped " + CandidatesSkipped + " stale candidate(s).";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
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
                    execute: false));
        }

        public static AutopilotUnloadReport Run(GameObject actor)
        {
            return BuildReportNoThrow(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: true));
        }

        private static AutopilotUnloadReport BuildReportNoThrow(AutopilotSafetyContext context)
        {
            try
            {
                return BuildReport(context);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Unload inspection failed closed before an original action was submitted", exception);
                return new AutopilotUnloadReport
                {
                    Executed = context != null && context.Execute,
                    Blocked = true,
                    BlockReason = "unload inspection failed closed: " + exception.Message
                };
            }
        }

        private static AutopilotUnloadReport BuildReport(AutopilotSafetyContext context)
        {
            bool execute = context != null && context.Execute;
            GameObject actor = context == null ? null : context.Actor;
            AutopilotUnloadReport report = new AutopilotUnloadReport
            {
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
            report.AmmoRulesLoaded = CountEnabled(rules.Ammo);
            report.CellRulesLoaded = CountEnabled(rules.Cells);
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
            List<UnloadCandidate> candidates = PlanCandidates(actor, items, report, rules);
            report.CandidatesPlanned = candidates.Count;
            if (execute)
            {
                RunCandidates(context, candidates, report, rules);
            }
            return report;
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
            UnloadRules rules)
        {
            List<UnloadCandidate> candidates = new List<UnloadCandidate>();
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                try
                {
                    string skipReason;
                    if (!IsSafeInventoryItem(actor, item, rules, out skipReason))
                    {
                        AddSkip(report, item, skipReason);
                        continue;
                    }
                    PlanAmmoCandidate(actor, item, report, rules, candidates);
                    PlanCellCandidate(actor, item, report, rules, candidates);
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
            if (!IsSafeContainedPayload(actor, item, ammo, out reason))
            {
                AddSkip(report, item, "loaded ammo is not safe: " + reason);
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
