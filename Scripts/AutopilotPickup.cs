using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Capabilities;

namespace QudAutopilot
{
    internal sealed class AutopilotSkipSample
    {
        public string Key;
        public string Text;
        public int Count;
    }

    internal sealed class AutopilotPickupCandidate
    {
        public GameObject Item;
        public AutopilotItemRule Rule;
        public string Reason;
        public int Distance;
    }

    internal sealed class AutopilotPickupReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int RulesLoaded;
        public int ItemsScanned;
        public int Matched;
        public int PickedUp;
        public bool AutoActStarted;
        public string Scope;
        public string CarryLimit;
        public double OverweightAllowance;
        public bool PickupPlayerDropped;
        public bool PickupLiquidContainers;
        public int PlannedPickupWeight;
        public readonly List<AutopilotPickupCandidate> Candidates = new List<AutopilotPickupCandidate>();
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
                    if (AutoActStarted)
                    {
                        return "started AutoAct pickup for " + Matched + " reachable item stack(s).";
                    }
                    return "picked up " + PickedUp + " item stack(s).";
                }
                return "matched " + Matched + " nearby item stack(s).";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Pickup " + (Executed ? "run" : "preview"));
            builder.AppendLine("Scope: " + Scope);
            builder.AppendLine("Rules loaded: " + RulesLoaded);
            builder.AppendLine("Items scanned: " + ItemsScanned);
            builder.AppendLine("Matched: " + Matched);
            builder.AppendLine("Picked up: " + PickedUp);
            builder.AppendLine("AutoAct started: " + AutoActStarted);
            builder.AppendLine("Overweight allowance: " + OverweightAllowance);
            builder.AppendLine("Pickup player-dropped items: " + PickupPlayerDropped);
            builder.AppendLine("Pickup liquid containers: " + PickupLiquidContainers);
            builder.AppendLine("Carry limit: " + (string.IsNullOrEmpty(CarryLimit) ? "<unknown>" : CarryLimit));
            builder.AppendLine("Planned pickup weight: " + PlannedPickupWeight);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Candidates.Count > 0)
            {
                builder.AppendLine("Candidates:");
                for (int i = 0; i < Candidates.Count; i++)
                {
                    AutopilotPickupCandidate candidate = Candidates[i];
                    builder.AppendLine("- d" + candidate.Distance + " " + AutopilotItemFacts.Describe(candidate.Item) + " via " + candidate.Rule.Id + " (" + candidate.Reason + ")");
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

    internal static class AutopilotPickup
    {
        public static AutopilotPickupReport Preview(GameObject actor)
        {
            return BuildReport(actor, execute: false);
        }

        public static AutopilotPickupReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true);
        }

        public static AutopilotPickupReport PreviewZone(GameObject actor)
        {
            return BuildZoneReport(actor, execute: false);
        }

        public static AutopilotPickupReport RunZone(GameObject actor)
        {
            return BuildZoneReport(actor, execute: true);
        }

        private static AutopilotPickupReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotPickupReport report = new AutopilotPickupReport
            {
                Executed = execute,
                Scope = "nearby"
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

            AutopilotPickupAutomationSettings settings = AutopilotAutomationSettings.Current.Pickup;
            report.OverweightAllowance = settings.OverweightAllowance;
            report.PickupPlayerDropped = settings.PickupPlayerDropped;
            report.PickupLiquidContainers = settings.PickupLiquidContainers;
            report.CarryLimit = AutopilotCarryLimits.Describe(actor, settings.OverweightAllowance);

            AutopilotLoadedRuleFile loadedRules;
            string rulesError;
            if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.AutogetRulesFile, out loadedRules, out rulesError))
            {
                report.Blocked = true;
                report.BlockReason = "pickup rules safe-paused: " + rulesError;
                return report;
            }
            List<AutopilotItemRule> rules = loadedRules.GetRules("pickup", false);
            AutopilotAutomationSettings.AppendPickupRules(rules, validatedSettings.Pickup);
            List<AutopilotItemRule> denyRules = loadedRules.GetRules("pickup", true);
            report.RulesLoaded = rules.Count;
            if (rules.Count == 0)
            {
                report.Blocked = true;
                report.BlockReason = "no enabled pickup rules";
                return report;
            }

            Cell actorCell = actor.CurrentCell;
            if (actorCell == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no current cell";
                return report;
            }

            List<GameObject> nearby = GetNearbyObjects(actorCell);
            report.ItemsScanned = nearby.Count;
            int plannedWeight = 0;

            for (int i = 0; i < nearby.Count; i++)
            {
                GameObject item = nearby[i];
                string skipReason;
                if (!IsSafePickupCandidate(actor, item, settings, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                if (AutopilotProtectedStorage.ShouldSkipPickup(item, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                string denyReason;
                if (IsDenied(item, denyRules, out denyReason))
                {
                    AddSkip(report, item, denyReason);
                    continue;
                }

                AutopilotItemRule matchedRule;
                string matchReason;
                if (!TryMatch(item, rules, out matchedRule, out matchReason))
                {
                    if (settings.PickupPlayerDropped && AutopilotItemFacts.WasDroppedByPlayer(item))
                    {
                        AddSkip(report, item, "player-dropped item is allowed, but no pickup rule matched");
                    }
                    continue;
                }

                string weightReason;
                if (!AutopilotCarryLimits.CanAddWeight(actor, item.Weight, settings.OverweightAllowance, plannedWeight, out weightReason))
                {
                    AddSkip(report, item, weightReason);
                    continue;
                }

                plannedWeight += Math.Max(0, item.Weight);
                report.PlannedPickupWeight = plannedWeight;
                report.Matched++;
                report.Candidates.Add(new AutopilotPickupCandidate
                {
                    Item = item,
                    Rule = matchedRule,
                    Reason = matchReason,
                    Distance = item.DistanceTo(actor)
                });
            }

            if (!execute)
            {
                return report;
            }

            for (int i = 0; i < report.Candidates.Count; i++)
            {
                GameObject item = report.Candidates[i].Item;
                try
                {
                    if (GameObject.Validate(ref item) && actor.TakeObject(item, NoStack: false, Silent: false, null, "QudAutopilotPickup"))
                    {
                        report.PickedUp++;
                    }
                    else
                    {
                        AddSkip(report, item, "TakeObject returned false");
                    }
                }
                catch (Exception exception)
                {
                    AddSkip(report, item, "exception while taking object: " + exception.Message);
                    AutopilotLog.Error("Failed to pick up item: " + AutopilotItemFacts.Describe(item), exception);
                }
            }

            AutopilotDisassembleTrigger.TryRunAfterPickup(actor, "nearby pickup", report.PickedUp);
            AutopilotTidyPack.TryRunAfterPickup(actor, "nearby pickup", report.PickedUp);
            return report;
        }

        private static AutopilotPickupReport BuildZoneReport(GameObject actor, bool execute)
        {
            AutopilotPickupReport report = new AutopilotPickupReport
            {
                Executed = execute,
                Scope = "zone"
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

            if (actor.CurrentZone == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no current zone";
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

            AutopilotPickupAutomationSettings settings = AutopilotAutomationSettings.Current.Pickup;
            report.OverweightAllowance = settings.OverweightAllowance;
            report.PickupPlayerDropped = settings.PickupPlayerDropped;
            report.PickupLiquidContainers = settings.PickupLiquidContainers;
            report.CarryLimit = AutopilotCarryLimits.Describe(actor, settings.OverweightAllowance);

            AutopilotLoadedRuleFile loadedRules;
            string rulesError;
            if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.AutogetRulesFile, out loadedRules, out rulesError))
            {
                report.Blocked = true;
                report.BlockReason = "pickup rules safe-paused: " + rulesError;
                return report;
            }
            List<AutopilotItemRule> rules = loadedRules.GetRules("pickup", false);
            AutopilotAutomationSettings.AppendPickupRules(rules, validatedSettings.Pickup);
            List<AutopilotItemRule> denyRules = loadedRules.GetRules("pickup", true);
            report.RulesLoaded = rules.Count;
            if (rules.Count == 0)
            {
                report.Blocked = true;
                report.BlockReason = "no enabled pickup rules";
                return report;
            }

            List<GameObject> zoneObjects = actor.CurrentZone.GetObjects();
            report.ItemsScanned = zoneObjects.Count;
            int plannedWeight = 0;
            for (int i = 0; i < zoneObjects.Count; i++)
            {
                GameObject item = zoneObjects[i];
                string skipReason;
                if (!IsSafePickupCandidate(actor, item, settings, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                if (AutopilotProtectedStorage.ShouldSkipPickup(item, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                string denyReason;
                if (IsDenied(item, denyRules, out denyReason))
                {
                    AddSkip(report, item, denyReason);
                    continue;
                }

                AutopilotItemRule matchedRule;
                string matchReason;
                if (!TryMatch(item, rules, out matchedRule, out matchReason))
                {
                    if (settings.PickupPlayerDropped && AutopilotItemFacts.WasDroppedByPlayer(item))
                    {
                        AddSkip(report, item, "player-dropped item is allowed, but no pickup rule matched");
                    }
                    continue;
                }

                string weightReason;
                if (!AutopilotCarryLimits.CanAddWeight(actor, item.Weight, settings.OverweightAllowance, plannedWeight, out weightReason))
                {
                    AddSkip(report, item, weightReason);
                    continue;
                }

                plannedWeight += Math.Max(0, item.Weight);
                report.PlannedPickupWeight = plannedWeight;
                report.Matched++;
                report.Candidates.Add(new AutopilotPickupCandidate
                {
                    Item = item,
                    Rule = matchedRule,
                    Reason = matchReason,
                    Distance = item.DistanceTo(actor)
                });
            }

            if (!execute || report.Candidates.Count == 0)
            {
                return report;
            }

            List<GameObject> targets = new List<GameObject>();
            for (int i = 0; i < report.Candidates.Count; i++)
            {
                targets.Add(report.Candidates[i].Item);
            }

            AutoAct.Action = new AutopilotPickupAction(actor, targets, AutopilotOption.IsSafeMode);
            report.AutoActStarted = true;
            return report;
        }

        private static List<GameObject> GetNearbyObjects(Cell actorCell)
        {
            List<GameObject> objects = new List<GameObject>();
            actorCell.ForeachLocalAdjacentCellAndSelf(delegate(Cell cell)
            {
                if (cell != null)
                {
                    List<GameObject> cellObjects = cell.GetObjects();
                    for (int i = 0; i < cellObjects.Count; i++)
                    {
                        objects.Add(cellObjects[i]);
                    }
                }
            });
            return objects;
        }

        private static bool TryMatch(GameObject item, List<AutopilotItemRule> rules, out AutopilotItemRule matchedRule, out string reason)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i].Matches(item, out reason))
                {
                    matchedRule = rules[i];
                    return true;
                }
            }

            matchedRule = null;
            reason = "no rule matched";
            return false;
        }

        private static bool IsDenied(GameObject item, List<AutopilotItemRule> rules, out string reason)
        {
            reason = string.Empty;
            if (rules == null || rules.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < rules.Count; i++)
            {
                string matchReason;
                if (rules[i].Matches(item, out matchReason))
                {
                    reason = "denied by rule " + rules[i].Id + " (" + matchReason + ")";
                    return true;
                }
            }

            return false;
        }

        private static bool IsSafePickupCandidate(GameObject actor, GameObject item, AutopilotPickupAutomationSettings settings, out string reason)
        {
            reason = string.Empty;

            if (item == null)
            {
                reason = "null item";
                return false;
            }
            if (item == actor)
            {
                reason = "actor";
                return false;
            }
            if (!GameObject.Validate(ref item))
            {
                reason = "invalid item";
                return false;
            }
            if (item.CurrentCell == null)
            {
                reason = "not on map";
                return false;
            }
            if (item.InInventory != null)
            {
                reason = "inside inventory/container";
                return false;
            }
            if (!item.IsReal)
            {
                reason = "not real";
                return false;
            }
            if (!item.IsTakeable())
            {
                reason = "not takeable";
                return false;
            }
            if (item.IsImportant())
            {
                reason = "important";
                return false;
            }
            if (!item.Owner.IsNullOrEmpty())
            {
                reason = "has owner";
                return false;
            }
            if (AutopilotItemFacts.WasDroppedByPlayer(item) && (settings == null || !settings.PickupPlayerDropped))
            {
                reason = "dropped by player; pickup player-dropped setting is off";
                return false;
            }
            if (item.IsCreature)
            {
                reason = "creature";
                return false;
            }
            if (item.IsInStasis())
            {
                reason = "in stasis";
                return false;
            }
            if (item.IsTemporary)
            {
                reason = "temporary";
                return false;
            }

            return true;
        }

        private static void AddSkip(AutopilotPickupReport report, GameObject item, string reason)
        {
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
