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
        public int RuleFiltered;
        public readonly List<string> Items = new List<string>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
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

        public static AutopilotUnloadReport Preview(GameObject actor)
        {
            return BuildReport(actor, execute: false);
        }

        public static AutopilotUnloadReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true);
        }

        private static AutopilotUnloadReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotUnloadReport report = new AutopilotUnloadReport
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

            List<GameObject> items = new List<GameObject>(inventory.GetObjectsDirect());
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

                HandleAmmo(actor, item, report, execute, rules);
                HandleCell(actor, item, report, execute, rules);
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

        private static void HandleAmmo(GameObject actor, GameObject item, AutopilotUnloadReport report, bool execute, UnloadRules rules)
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

            string filterReason;
            if (!MatchesOptionalFilter(ammo, rules.Ammo, out filterReason))
            {
                report.RuleFiltered++;
                AddSkip(report, item, "ammo filtered by unload rules: " + AutopilotItemFacts.Describe(ammo));
                return;
            }

            report.WeaponsWithAmmo++;
            report.Items.Add(AutopilotItemFacts.Describe(item) + " has ammo: " + AutopilotItemFacts.Describe(ammo) + " (" + filterReason + ")");
            if (!execute)
            {
                return;
            }

            try
            {
                loader.SetAmmo(null);
                actor.ReceiveObject(ammo);
                ammo.CheckStack();
                report.AmmoUnloaded++;
            }
            catch (Exception exception)
            {
                AddSkip(report, item, "failed to unload ammo: " + exception.Message);
                AutopilotLog.Error("Failed to unload ammo from " + AutopilotItemFacts.Describe(item), exception);
            }
        }

        private static void HandleCell(GameObject actor, GameObject item, AutopilotUnloadReport report, bool execute, UnloadRules rules)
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

            string filterReason;
            if (!MatchesOptionalFilter(cell, rules.Cells, out filterReason))
            {
                report.RuleFiltered++;
                AddSkip(report, item, "cell filtered by unload rules: " + AutopilotItemFacts.Describe(cell));
                return;
            }

            report.ItemsWithCells++;
            report.Items.Add(AutopilotItemFacts.Describe(item) + " has cell: " + AutopilotItemFacts.Describe(cell) + " (" + filterReason + ")");
            if (!execute)
            {
                return;
            }

            try
            {
                socket.SetCell(null);
                actor.ReceiveObject(cell);
                cell.CheckStack();
                report.CellsEjected++;
            }
            catch (Exception exception)
            {
                AddSkip(report, item, "failed to eject cell: " + exception.Message);
                AutopilotLog.Error("Failed to eject cell from " + AutopilotItemFacts.Describe(item), exception);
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
            if (item.InInventory != actor)
            {
                reason = "not in actor direct inventory";
                return false;
            }
            if (item.Equipped != null)
            {
                string equippedReason;
                if (!MatchesRequiredFilter(item, rules.EquippedContainers, out equippedReason))
                {
                    reason = "equipped and not allowed by unload_equipped_container rules";
                    return false;
                }
            }

            return true;
        }

        private static void AddSkip(AutopilotUnloadReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 20)
            {
                return;
            }

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(label + ": " + reason);
        }
    }
}
