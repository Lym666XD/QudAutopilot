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
                        return "stopped after original " + (string.IsNullOrEmpty(ActionKind) ? "unload action" : ActionKind)
                            + " (verified: " + AmmoUnloaded + " ammo stack(s), " + CellsEjected + " cell(s)): " + BlockReason;
                    }
                    return "blocked: " + BlockReason;
                }
                if (!Executed)
                {
                    return WeaponsWithAmmo + " weapon(s) with ammo and " + ItemsWithCells + " item(s) with cells.";
                }
                return "unloaded " + AmmoUnloaded + " ammo stack(s) and ejected " + CellsEjected + " cell(s).";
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
            builder.AppendLine("Ammo unloaded: " + AmmoUnloaded);
            builder.AppendLine("Cells ejected: " + CellsEjected);
            builder.AppendLine("Original action submitted: " + ActionSubmitted);
            builder.AppendLine("Original action kind: " + (string.IsNullOrEmpty(ActionKind) ? "<none>" : ActionKind));
            builder.AppendLine("Original action return observed: " + ActionReturnObserved);
            builder.AppendLine("Original action returned: " + ActionReturned);
            builder.AppendLine("Postcondition satisfied: " + PostconditionSatisfied);
            if (!string.IsNullOrEmpty(ActionFailure))
            {
                builder.AppendLine("Action failure: " + ActionFailure);
            }
            builder.AppendLine("Filtered by rule: " + RuleFiltered);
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

        private sealed class TransferSnapshot
        {
            public string Blueprint;
            public int Units;
            public long DirectInventoryUnitsBefore;
            public bool WasEquipped;
        }

        public static AutopilotUnloadReport Preview(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: false);
        }

        public static AutopilotUnloadReport Run(GameObject actor)
        {
            return BuildReportNoThrow(actor, execute: true);
        }

        private static AutopilotUnloadReport BuildReportNoThrow(GameObject actor, bool execute)
        {
            try
            {
                return BuildReport(actor, execute);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Unload inspection failed closed before an original action was submitted", exception);
                return new AutopilotUnloadReport
                {
                    Executed = execute,
                    Blocked = true,
                    BlockReason = "unload inspection failed closed: " + exception.Message,
                    AmmoUnloaded = 0,
                    CellsEjected = 0,
                    ActionSubmitted = false
                };
            }
        }

        private static AutopilotUnloadReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotUnloadReport report = new AutopilotUnloadReport
            {
                Executed = execute,
                AmmoUnloaded = 0,
                CellsEjected = 0,
                ActionSubmitted = false
            };

            if (!GameObject.Validate(actor) || !actor.IsPlayer())
            {
                report.Blocked = true;
                report.BlockReason = "no valid player actor";
                return report;
            }

            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, actor))
            {
                report.Blocked = true;
                report.BlockReason = "unload gameplay gate is closed";
                return report;
            }

            AutopilotAutomationSettingsFile ignoredSettings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out ignoredSettings, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings safe-paused: " + settingsError;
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
            report.RulesLoaded = report.AmmoRulesLoaded + report.CellRulesLoaded + report.EquippedContainerRulesLoaded;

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

            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no inventory";
                return report;
            }

            List<GameObject> items = GetUniqueInventoryAndEquipment(actor);
            report.ItemsScanned = items.Count;

            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string skipReason;
                if (!IsSafeInventoryItem(actor, item, rules, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                bool attempted = HandleAmmo(actor, item, report, execute, rules);
                if (execute && attempted)
                {
                    return report;
                }
                attempted = HandleCell(actor, item, report, execute, rules);
                if (execute && attempted)
                {
                    return report;
                }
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

        private static bool HandleAmmo(GameObject actor, GameObject item, AutopilotUnloadReport report, bool execute, UnloadRules rules)
        {
            MagazineAmmoLoader loader = item.GetPart<MagazineAmmoLoader>();
            if (loader == null)
            {
                return false;
            }

            GameObject ammo = loader.Ammo;
            if (!GameObject.Validate(ref ammo))
            {
                return false;
            }
            string payloadReason;
            if (!IsSafeContainedPayload(actor, item, ammo, out payloadReason))
            {
                AddSkip(report, item, "loaded ammo is not safe: " + payloadReason);
                return false;
            }

            string filterReason;
            if (!MatchesOptionalFilter(ammo, rules.Ammo, out filterReason))
            {
                report.RuleFiltered++;
                AddSkip(report, item, "ammo filtered by unload rules: " + DescribeNoThrow(ammo));
                return false;
            }

            report.WeaponsWithAmmo++;
            report.Items.Add(DescribeNoThrow(item) + " has ammo: " + DescribeNoThrow(ammo) + " (" + filterReason + ")");
            if (!execute)
            {
                return false;
            }

            string preflightReason;
            if (!TryValidateAmmoExecution(actor, item, loader, ammo, rules, out preflightReason))
            {
                BlockBeforeAction(report, "ammo unload execution preflight failed closed: " + preflightReason);
                return true;
            }

            TransferSnapshot snapshot;
            if (!TryCaptureTransferSnapshot(actor, item, ammo, out snapshot, out preflightReason))
            {
                BlockBeforeAction(report, "ammo unload could not establish a postcondition baseline: " + preflightReason);
                return true;
            }

            report.ActionKind = "UnloadMagazineAmmo";
            report.ActionSubmitted = true;
            string exceptionMessage = null;
            try
            {
                report.ActionReturned = InventoryActionEvent.Check(
                    item,
                    actor,
                    item,
                    "UnloadMagazineAmmo",
                    Auto: true,
                    Silent: true);
                report.ActionReturnObserved = true;
            }
            catch (Exception exception)
            {
                exceptionMessage = exception.GetType().Name + ": " + exception.Message;
                LogErrorNoThrow("Original UnloadMagazineAmmo action threw; no custom rollback was attempted", exception);
            }

            string postReason;
            try
            {
                report.PostconditionSatisfied = TryVerifyAmmoPostcondition(
                    actor,
                    item,
                    loader,
                    snapshot,
                    out postReason);
            }
            catch (Exception exception)
            {
                report.PostconditionSatisfied = false;
                postReason = "postcondition inspection threw " + exception.GetType().Name + ": " + exception.Message;
                LogErrorNoThrow("Ammo unload postcondition inspection failed closed", exception);
            }
            if (report.PostconditionSatisfied)
            {
                report.AmmoUnloaded++;
            }
            FinishOriginalAction(report, exceptionMessage, postReason);
            return true;
        }

        private static bool HandleCell(GameObject actor, GameObject item, AutopilotUnloadReport report, bool execute, UnloadRules rules)
        {
            EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
            if (socket == null)
            {
                return false;
            }

            GameObject cell = socket.Cell;
            if (!GameObject.Validate(ref cell))
            {
                return false;
            }
            string payloadReason;
            if (!IsSafeContainedPayload(actor, item, cell, out payloadReason))
            {
                AddSkip(report, item, "slotted cell is not safe: " + payloadReason);
                return false;
            }

            string filterReason;
            if (!MatchesOptionalFilter(cell, rules.Cells, out filterReason))
            {
                report.RuleFiltered++;
                AddSkip(report, item, "cell filtered by unload rules: " + AutopilotItemFacts.Describe(cell));
                return false;
            }

            report.ItemsWithCells++;
            report.Items.Add(DescribeNoThrow(item) + " has cell: " + DescribeNoThrow(cell) + " (" + filterReason + ")");
            if (!execute)
            {
                return false;
            }

            string preflightReason;
            if (!TryValidateCellExecution(actor, item, socket, cell, rules, out preflightReason))
            {
                BlockBeforeAction(report, "cell removal execution preflight failed closed: " + preflightReason);
                return true;
            }

            TransferSnapshot snapshot;
            if (!TryCaptureTransferSnapshot(actor, item, cell, out snapshot, out preflightReason))
            {
                BlockBeforeAction(report, "cell removal could not establish a postcondition baseline: " + preflightReason);
                return true;
            }

            report.ActionKind = "EnergyCellSocket.AttemptRemoveCell";
            report.ActionSubmitted = true;
            string exceptionMessage = null;
            try
            {
                report.ActionReturned = SubmitOriginalCellRemoval(actor, item, socket);
                report.ActionReturnObserved = true;
            }
            catch (Exception exception)
            {
                exceptionMessage = exception.GetType().Name + ": " + exception.Message;
                LogErrorNoThrow("Original EnergyCellSocket.AttemptRemoveCell action threw; no custom rollback was attempted", exception);
            }

            string postReason;
            try
            {
                report.PostconditionSatisfied = TryVerifyCellPostcondition(
                    actor,
                    item,
                    socket,
                    snapshot,
                    out postReason);
            }
            catch (Exception exception)
            {
                report.PostconditionSatisfied = false;
                postReason = "postcondition inspection threw " + exception.GetType().Name + ": " + exception.Message;
                LogErrorNoThrow("Cell removal postcondition inspection failed closed", exception);
            }
            if (report.PostconditionSatisfied)
            {
                report.CellsEjected++;
            }
            FinishOriginalAction(report, exceptionMessage, postReason);
            return true;
        }

        private static bool SubmitOriginalCellRemoval(GameObject actor, GameObject item, EnergyCellSocket socket)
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

        private static void FinishOriginalAction(
            AutopilotUnloadReport report,
            string exceptionMessage,
            string postReason)
        {
            StringBuilder failure = new StringBuilder();
            if (!string.IsNullOrEmpty(exceptionMessage))
            {
                failure.Append("original action threw ").Append(exceptionMessage);
            }
            else if (!report.ActionReturnObserved)
            {
                failure.Append("original action did not produce an observable return value");
            }
            else if (!report.ActionReturned)
            {
                failure.Append("original action returned false");
            }

            if (!report.PostconditionSatisfied)
            {
                if (failure.Length > 0)
                {
                    failure.Append("; ");
                }
                failure.Append("postcondition failed: ").Append(postReason);
            }

            if (failure.Length > 0)
            {
                report.ActionFailure = failure.ToString();
                report.Blocked = true;
                report.BlockReason = report.ActionFailure + "; automation stopped without a handwritten rollback";
            }
        }

        private static void BlockBeforeAction(AutopilotUnloadReport report, string reason)
        {
            report.Blocked = true;
            report.BlockReason = reason;
            report.ActionSubmitted = false;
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

        private static bool TryValidateAmmoExecution(
            GameObject actor,
            GameObject item,
            MagazineAmmoLoader loader,
            GameObject ammo,
            UnloadRules rules,
            out string reason)
        {
            if (!TryValidateExecutionActor(actor, out reason))
            {
                return false;
            }
            if (!IsSafeInventoryItem(actor, item, rules, out reason))
            {
                return false;
            }
            if (item.GetPart<MagazineAmmoLoader>() != loader || loader.Ammo != ammo)
            {
                reason = "weapon loader or loaded ammo changed";
                return false;
            }
            if (!IsSafeContainedPayload(actor, item, ammo, out reason))
            {
                return false;
            }
            if (!MatchesOptionalFilter(ammo, rules.Ammo, out reason))
            {
                reason = "ammo no longer matches the immutable unload rule snapshot: " + reason;
                return false;
            }
            return true;
        }

        private static bool TryValidateCellExecution(
            GameObject actor,
            GameObject item,
            EnergyCellSocket socket,
            GameObject cell,
            UnloadRules rules,
            out string reason)
        {
            if (!TryValidateExecutionActor(actor, out reason))
            {
                return false;
            }
            if (!IsSafeInventoryItem(actor, item, rules, out reason))
            {
                return false;
            }
            if (item.GetPart<EnergyCellSocket>() != socket || socket.Cell != cell)
            {
                reason = "energy-cell socket or slotted cell changed";
                return false;
            }
            if (!IsSafeContainedPayload(actor, item, cell, out reason))
            {
                return false;
            }
            if (!MatchesOptionalFilter(cell, rules.Cells, out reason))
            {
                reason = "cell no longer matches the immutable unload rule snapshot: " + reason;
                return false;
            }
            return true;
        }

        private static bool TryValidateExecutionActor(GameObject actor, out string reason)
        {
            reason = string.Empty;
            if (!GameObject.Validate(actor) || !actor.IsPlayer())
            {
                reason = "actor is no longer a valid player";
                return false;
            }
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, actor))
            {
                reason = "unload gameplay gate closed before execution";
                return false;
            }

            AutopilotAutomationSettingsFile ignoredSettings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out ignoredSettings, out settingsError))
            {
                reason = "automation settings safe-paused before execution: " + settingsError;
                return false;
            }

            if (AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    reason = safety.Summary;
                    return false;
                }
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

        private static bool TryCaptureTransferSnapshot(
            GameObject actor,
            GameObject item,
            GameObject payload,
            out TransferSnapshot snapshot,
            out string reason)
        {
            snapshot = null;
            reason = string.Empty;
            if (payload.Count <= 0 || string.IsNullOrEmpty(payload.Blueprint))
            {
                reason = "payload blueprint or stack count is unavailable";
                return false;
            }

            long inventoryUnits;
            if (!TryCountDirectInventoryUnits(actor, payload.Blueprint, out inventoryUnits, out reason))
            {
                return false;
            }

            snapshot = new TransferSnapshot
            {
                Blueprint = payload.Blueprint,
                Units = payload.Count,
                DirectInventoryUnitsBefore = inventoryUnits,
                WasEquipped = item.Equipped == actor
            };
            return true;
        }

        private static bool TryVerifyAmmoPostcondition(
            GameObject actor,
            GameObject item,
            MagazineAmmoLoader loader,
            TransferSnapshot snapshot,
            out string reason)
        {
            if (!TryVerifyCommonPostcondition(actor, item, snapshot, out reason))
            {
                return false;
            }
            if (item.GetPart<MagazineAmmoLoader>() != loader)
            {
                reason = "weapon loader changed";
                return false;
            }
            if (loader.Ammo != null)
            {
                reason = "weapon loader still contains ammo";
                return false;
            }
            return true;
        }

        private static bool TryVerifyCellPostcondition(
            GameObject actor,
            GameObject item,
            EnergyCellSocket socket,
            TransferSnapshot snapshot,
            out string reason)
        {
            if (!TryVerifyCommonPostcondition(actor, item, snapshot, out reason))
            {
                return false;
            }
            if (item.GetPart<EnergyCellSocket>() != socket)
            {
                reason = "energy-cell socket changed";
                return false;
            }
            if (socket.Cell != null)
            {
                reason = "energy-cell socket still contains a cell";
                return false;
            }
            return true;
        }

        private static bool TryVerifyCommonPostcondition(
            GameObject actor,
            GameObject item,
            TransferSnapshot snapshot,
            out string reason)
        {
            reason = string.Empty;
            if (!GameObject.Validate(actor) || !GameObject.Validate(ref item))
            {
                reason = "actor or container became invalid";
                return false;
            }
            if (item.Count != 1)
            {
                reason = "container stack count changed";
                return false;
            }
            if (snapshot.WasEquipped)
            {
                if (item.Equipped != actor)
                {
                    reason = "container is no longer equipped by the actor";
                    return false;
                }
            }
            else if (item.InInventory != actor)
            {
                reason = "container is no longer in the actor's direct inventory";
                return false;
            }

            long directUnitsAfter;
            if (!TryCountDirectInventoryUnits(actor, snapshot.Blueprint, out directUnitsAfter, out reason))
            {
                return false;
            }

            long expected;
            try
            {
                expected = checked(snapshot.DirectInventoryUnitsBefore + snapshot.Units);
            }
            catch (OverflowException)
            {
                reason = "expected inventory unit count overflowed";
                return false;
            }
            if (directUnitsAfter != expected)
            {
                reason = "direct inventory contains " + directUnitsAfter + " matching unit(s), expected " + expected;
                return false;
            }
            return true;
        }

        private static bool TryCountDirectInventoryUnits(
            GameObject actor,
            string blueprint,
            out long units,
            out string reason)
        {
            units = 0;
            reason = string.Empty;
            try
            {
                Inventory inventory = actor.GetPart<Inventory>();
                if (inventory == null)
                {
                    reason = "actor has no inventory";
                    return false;
                }
                List<GameObject> objects = inventory.GetObjectsDirect();
                for (int i = 0; i < objects.Count; i++)
                {
                    GameObject current = objects[i];
                    if (current == null || !GameObject.Validate(ref current))
                    {
                        continue;
                    }
                    if (!string.Equals(current.Blueprint, blueprint, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (current.Count <= 0)
                    {
                        reason = "matching inventory stack has a non-positive count";
                        return false;
                    }
                    units = checked(units + current.Count);
                }
                return true;
            }
            catch (Exception exception)
            {
                reason = "direct inventory count failed closed: " + exception.Message;
                units = 0;
                return false;
            }
        }

        private static bool MatchesOptionalFilter(GameObject item, List<AutopilotItemRule> rules, out string reason)
        {
            if (CountEnabled(rules) == 0)
            {
                reason = "no active type filter";
                return true;
            }

            return MatchesRequiredFilter(item, rules, out reason);
        }

        private static bool MatchesRequiredFilter(GameObject item, List<AutopilotItemRule> rules, out string reason)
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

        private static bool IsSafeInventoryItem(GameObject actor, GameObject item, UnloadRules rules, out string reason)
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
            if (report.Skips.Count >= 20)
            {
                return;
            }

            AddSkipLabel(report, DescribeNoThrow(item), reason);
        }

        private static void AddSkipLabel(AutopilotUnloadReport report, string label, string reason)
        {
            if (report.Skips.Count >= 20)
            {
                return;
            }
            report.Skips.Add((string.IsNullOrEmpty(label) ? "<unreadable item>" : label) + ": " + reason);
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
