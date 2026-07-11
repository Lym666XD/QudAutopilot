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
        public bool SafePaused;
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
        public int ReplacementsDone;
        public readonly List<AutopilotChargeCandidate> Candidates = new List<AutopilotChargeCandidate>();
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
                    return "replaced " + ReplacementsDone + " energy cell(s).";
                }
                string planned = "planned " + ReplacementsPlanned + " replacement(s) for " + TargetsNeedingCell + " low/missing cell target(s).";
                return SafePaused ? planned + " Execution is safe-paused." : planned;
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            string mode = SafePaused
                ? (ExecutionRequested ? "safe-paused run request" : "preview (execution safe-paused)")
                : (Executed ? "run" : (ExecutionRequested ? "run request" : "preview"));
            builder.AppendLine("Charge " + mode);
            builder.AppendLine("Execution requested: " + ExecutionRequested);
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
                : AutopilotItemFacts.Describe(candidate.CurrentCell) + " " + candidate.CurrentPercent + "%";
            return AutopilotItemFacts.Describe(candidate.Target)
                + " current=" + current
                + " replacement=" + AutopilotItemFacts.Describe(candidate.ReplacementCell)
                + " " + candidate.ReplacementPercent + "%"
                + " (" + candidate.Reason + ")";
        }
    }

    internal static class AutopilotCharge
    {
        internal const string ExecutionSafePauseReason = "safe-paused: energy-cell replacement is disabled until it uses the verified vanilla replacement transaction";

        internal static bool IsExecutionSafePaused
        {
            get { return true; }
        }

        private sealed class ChargeRules
        {
            public readonly List<AutopilotItemRule> Targets = new List<AutopilotItemRule>();
            public readonly List<AutopilotItemRule> Cells = new List<AutopilotItemRule>();
        }

        public static AutopilotChargeReport Preview(GameObject actor)
        {
            return BuildReport(actor, execute: false, missingOrEmptyOnly: false);
        }

        public static AutopilotChargeReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true, missingOrEmptyOnly: false);
        }

        public static AutopilotChargeReport PreviewMissingOrEmpty(GameObject actor)
        {
            return BuildReport(actor, execute: false, missingOrEmptyOnly: true);
        }

        public static AutopilotChargeReport RunMissingOrEmpty(GameObject actor)
        {
            return BuildReport(actor, execute: true, missingOrEmptyOnly: true);
        }

        private static AutopilotChargeReport BuildReport(GameObject actor, bool execute, bool missingOrEmptyOnly)
        {
            AutopilotChargeReport report = new AutopilotChargeReport
            {
                ExecutionRequested = execute,
                Executed = false,
                SafePaused = IsExecutionSafePaused,
                MissingOrEmptyOnly = missingOrEmptyOnly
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

            if (execute && !IsExecutionSafePaused && AutopilotOption.IsSafeMode)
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

            ChargeRules rules;
            string rulesError;
            if (!TryLoadRules(out rules, out rulesError))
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

            List<GameObject> availableCells = CollectAvailableCells(actor, cells, rules, report);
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
                if (currentCell != null && missingOrEmptyOnly && currentPercent > 0)
                {
                    continue;
                }
                if (currentCell != null && !missingOrEmptyOnly && currentPercent > AutopilotOption.ChargeLowThreshold)
                {
                    continue;
                }

                report.TargetsNeedingCell++;
                GameObject replacement = PickBestReplacement(socket, currentPercent, availableCells);
                if (replacement == null)
                {
                    AddSkip(report, target, "no compatible replacement cell better than current " + currentPercent + "%");
                    continue;
                }

                int replacementPercent = GetChargePercent(replacement);
                if (currentCell != null && replacementPercent < currentPercent + AutopilotOption.ChargeMinGain)
                {
                    AddSkip(report, target, "best compatible replacement gain too small: " + currentPercent + "% -> " + replacementPercent + "%");
                    continue;
                }

                availableCells.Remove(replacement);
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
                        : (missingOrEmptyOnly ? "empty cell <= 0%" : "low cell <= " + AutopilotOption.ChargeLowThreshold + "%")
                };

                report.Candidates.Add(candidate);
                report.ReplacementsPlanned++;
            }

            if (!execute)
            {
                return report;
            }

            if (execute && IsExecutionSafePaused)
            {
                report.Blocked = true;
                report.BlockReason = ExecutionSafePauseReason;
                return report;
            }

            report.Executed = true;

            for (int i = 0; i < report.Candidates.Count; i++)
            {
                if (AutopilotOption.IsSafeMode)
                {
                    AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                    if (!safety.Safe)
                    {
                        report.Blocked = true;
                        report.BlockReason = "interrupted: " + safety.Summary;
                        break;
                    }
                }

                ExecuteReplacement(actor, inventory, report, report.Candidates[i]);
            }

            return report;
        }

        private static bool TryLoadRules(out ChargeRules rules, out string error)
        {
            rules = new ChargeRules();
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
            rules.Targets.AddRange(loaded.GetRules("charge_target", false));
            rules.Cells.AddRange(loaded.GetRules("charge_cell", false));
            error = null;
            return true;
        }

        private static List<GameObject> CollectAvailableCells(GameObject actor, List<GameObject> items, ChargeRules rules, AutopilotChargeReport report)
        {
            List<GameObject> result = new List<GameObject>();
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
                result.Add(item);
            }

            result.Sort((a, b) => GetChargePercent(b).CompareTo(GetChargePercent(a)));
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
            if (item.IsImportant())
            {
                reason = "important target";
                return false;
            }

            socket = item.GetPart<EnergyCellSocket>();
            if (socket == null)
            {
                reason = string.Empty;
                return false;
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
            if (item.IsImportant())
            {
                reason = "important replacement cell";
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

        private static GameObject PickBestReplacement(EnergyCellSocket socket, int currentPercent, List<GameObject> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                GameObject cell = cells[i];
                if (cell == null || !cell.IsValid())
                {
                    continue;
                }
                if (!socket.CompatibleCell(cell))
                {
                    continue;
                }

                int percent = GetChargePercent(cell);
                if (percent > currentPercent)
                {
                    return cell;
                }
            }
            return null;
        }

        private static void ExecuteReplacement(GameObject actor, Inventory inventory, AutopilotChargeReport report, AutopilotChargeCandidate candidate)
        {
            if (IsExecutionSafePaused)
            {
                report.SafePaused = true;
                report.Blocked = true;
                report.BlockReason = ExecutionSafePauseReason;
                AddSkip(report, candidate == null ? null : candidate.Target, ExecutionSafePauseReason);
                return;
            }

            GameObject target = candidate.Target;
            GameObject replacement = candidate.ReplacementCell;
            if (target == null || replacement == null || !target.IsValid() || !replacement.IsValid())
            {
                AddSkip(report, target, "target or replacement no longer valid");
                return;
            }

            EnergyCellSocket socket = target.GetPart<EnergyCellSocket>();
            if (socket == null || !socket.CompatibleCell(replacement))
            {
                AddSkip(report, target, "socket unavailable or replacement no longer compatible");
                return;
            }

            if (replacement.InInventory != actor)
            {
                AddSkip(report, replacement, "replacement cell no longer in actor inventory");
                return;
            }

            try
            {
                GameObject oldCell = socket.Cell;
                if (oldCell != null)
                {
                    socket.SetCell(null);
                    actor.ReceiveObject(oldCell);
                    oldCell.CheckStack();
                }

                GameObject cellToInstall = replacement;
                if (replacement.Count > 1)
                {
                    cellToInstall = replacement.SplitFromStack();
                    if (cellToInstall == null || !cellToInstall.IsValid())
                    {
                        AddSkip(report, replacement, "could not split one replacement cell from stack");
                        return;
                    }
                }

                if (!socket.CompatibleCell(cellToInstall))
                {
                    AddSkip(report, cellToInstall, "split replacement cell no longer compatible");
                    return;
                }

                if (cellToInstall.InInventory == actor)
                {
                    inventory.RemoveObject(cellToInstall, null);
                }

                socket.SetCell(cellToInstall);
                report.ReplacementsDone++;
            }
            catch (Exception exception)
            {
                AddSkip(report, target, "replacement failed: " + exception.Message);
                AutopilotLog.Error("Failed to replace energy cell in " + AutopilotItemFacts.Describe(target), exception);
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
                    return 0;
                }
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

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(label + ": " + reason);
        }
    }
}
