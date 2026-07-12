using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Effects;
using XRL.World.Parts;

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
        public bool PlayerDropped;
    }

    internal sealed class AutopilotPickupPolicy
    {
        public readonly double OverweightAllowance;
        public readonly bool PickupPlayerDropped;
        public readonly bool PickupLiquidContainers;
        public readonly List<AutopilotItemRule> AllowRules;
        public readonly List<AutopilotItemRule> DenyRules;

        public AutopilotPickupPolicy(
            AutopilotPickupAutomationSettings settings,
            List<AutopilotItemRule> allowRules,
            List<AutopilotItemRule> denyRules,
            bool explicitPlayerDroppedConsent)
        {
            OverweightAllowance = settings == null ? 0.0 : settings.OverweightAllowance;
            PickupPlayerDropped = settings != null
                && settings.PickupPlayerDropped
                && explicitPlayerDroppedConsent;
            PickupLiquidContainers = settings != null && settings.PickupLiquidContainers;
            AllowRules = new List<AutopilotItemRule>(allowRules ?? new List<AutopilotItemRule>());
            DenyRules = new List<AutopilotItemRule>(denyRules ?? new List<AutopilotItemRule>());
        }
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
        public long PlannedPickupWeight;
        internal AutopilotPickupPolicy Policy;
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
                    builder.Append("- d" + candidate.Distance + " " + AutopilotItemFacts.Describe(candidate.Item));
                    if (candidate.PlayerDropped)
                    {
                        builder.Append(" [player-dropped: explicit pickup consent]");
                    }
                    builder.AppendLine(" via " + candidate.Rule.Id + " (" + candidate.Reason + ")");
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
            return BuildReport(actor, execute: false, explicitPlayerDroppedConsent: true);
        }

        public static AutopilotPickupReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true, explicitPlayerDroppedConsent: true);
        }

        public static AutopilotPickupReport RunForAutoexplorePrep(GameObject actor)
        {
            return BuildReport(actor, execute: true, explicitPlayerDroppedConsent: false);
        }

        public static AutopilotPickupReport PreviewZone(GameObject actor)
        {
            return BuildZoneReport(actor, execute: false);
        }

        public static AutopilotPickupReport RunZone(GameObject actor)
        {
            return BuildZoneReport(actor, execute: true);
        }

        private static AutopilotPickupReport BuildReport(
            GameObject actor,
            bool execute,
            bool explicitPlayerDroppedConsent)
        {
            AutopilotPickupReport report = new AutopilotPickupReport
            {
                Executed = execute,
                PickedUp = 0,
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

            AutopilotPickupAutomationSettings settings = validatedSettings.Pickup;
            report.OverweightAllowance = settings.OverweightAllowance;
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
            report.Policy = new AutopilotPickupPolicy(
                settings,
                rules,
                denyRules,
                explicitPlayerDroppedConsent);
            report.PickupPlayerDropped = report.Policy.PickupPlayerDropped;
            AutopilotPickupAutomationSettings selectionSettings = CreateSelectionSettings(report.Policy);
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
            long plannedWeight = 0;

            for (int i = 0; i < nearby.Count; i++)
            {
                GameObject item = nearby[i];
                string skipReason;
                if (!IsLegalImmediatePickupTopology(actor, item, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }
                if (!IsSafePickupCandidate(actor, item, selectionSettings, out skipReason))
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
                    if (selectionSettings.PickupPlayerDropped && AutopilotItemFacts.WasDroppedByPlayer(item))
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

                plannedWeight = checked(plannedWeight + item.Weight);
                report.PlannedPickupWeight = plannedWeight;
                report.Matched++;
                report.Candidates.Add(new AutopilotPickupCandidate
                {
                    Item = item,
                    Rule = matchedRule,
                    Reason = matchReason,
                    Distance = item.DistanceTo(actor),
                    PlayerDropped = AutopilotItemFacts.WasDroppedByPlayer(item)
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

            AutoAct.Action = new AutopilotPickupAction(
                actor,
                targets,
                AutopilotOption.IsSafeMode,
                report.Policy,
                allowMovement: false,
                source: "nearby pickup");
            report.AutoActStarted = true;
            return report;
        }

        private static AutopilotPickupReport BuildZoneReport(GameObject actor, bool execute)
        {
            AutopilotPickupReport report = new AutopilotPickupReport
            {
                Executed = execute,
                PickedUp = 0,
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

            AutopilotPickupAutomationSettings settings = validatedSettings.Pickup;
            report.OverweightAllowance = settings.OverweightAllowance;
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
            report.Policy = new AutopilotPickupPolicy(
                settings,
                rules,
                denyRules,
                explicitPlayerDroppedConsent: true);
            report.PickupPlayerDropped = report.Policy.PickupPlayerDropped;
            AutopilotPickupAutomationSettings selectionSettings = CreateSelectionSettings(report.Policy);
            report.RulesLoaded = rules.Count;
            if (rules.Count == 0)
            {
                report.Blocked = true;
                report.BlockReason = "no enabled pickup rules";
                return report;
            }

            List<GameObject> zoneObjects = actor.CurrentZone.GetObjects();
            report.ItemsScanned = zoneObjects.Count;
            long plannedWeight = 0;
            for (int i = 0; i < zoneObjects.Count; i++)
            {
                GameObject item = zoneObjects[i];
                string skipReason;
                if (!IsSafePickupCandidate(actor, item, selectionSettings, out skipReason))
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
                    if (selectionSettings.PickupPlayerDropped && AutopilotItemFacts.WasDroppedByPlayer(item))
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

                plannedWeight = checked(plannedWeight + item.Weight);
                report.PlannedPickupWeight = plannedWeight;
                report.Matched++;
                report.Candidates.Add(new AutopilotPickupCandidate
                {
                    Item = item,
                    Rule = matchedRule,
                    Reason = matchReason,
                    Distance = item.DistanceTo(actor),
                    PlayerDropped = AutopilotItemFacts.WasDroppedByPlayer(item)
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

            // Direct zone pickup has no user-selected sort, so preserve a stable
            // nearest-first order before the action caches one path per target.
            report.Candidates.Sort(delegate(AutopilotPickupCandidate a, AutopilotPickupCandidate b)
            {
                int distance = a.Distance.CompareTo(b.Distance);
                if (distance != 0)
                {
                    return distance;
                }
                return string.Compare(
                    a.Item == null ? string.Empty : a.Item.Blueprint,
                    b.Item == null ? string.Empty : b.Item.Blueprint,
                    StringComparison.OrdinalIgnoreCase);
            });
            targets.Clear();
            for (int i = 0; i < report.Candidates.Count; i++)
            {
                targets.Add(report.Candidates[i].Item);
            }

            AutoAct.Action = new AutopilotPickupAction(
                actor,
                targets,
                AutopilotOption.IsSafeMode,
                report.Policy,
                allowMovement: true,
                source: "zone pickup");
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

        private static AutopilotPickupAutomationSettings CreateSelectionSettings(AutopilotPickupPolicy policy)
        {
            return new AutopilotPickupAutomationSettings
            {
                PickupPlayerDropped = policy != null && policy.PickupPlayerDropped,
                PickupLiquidContainers = policy != null && policy.PickupLiquidContainers,
                OverweightAllowance = policy == null ? 0.0 : policy.OverweightAllowance
            };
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

            try
            {
                if (actor == null || !actor.IsPlayer())
                {
                    reason = "pickup actor is not the player";
                    return false;
                }
            }
            catch
            {
                reason = "could not validate pickup actor";
                return false;
            }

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

            bool playerDropped = AutopilotItemFacts.WasDroppedByPlayer(item);
            if (!playerDropped)
            {
                try
                {
                    if (!item.CanAutoget())
                    {
                        reason = "vanilla CanAutoget veto";
                        return false;
                    }
                }
                catch (Exception exception)
                {
                    reason = "could not confirm vanilla CanAutoget capability: " + exception.Message;
                    return false;
                }
            }
            else
            {
                if (settings == null || !settings.PickupPlayerDropped)
                {
                    reason = "dropped by player; pickup player-dropped setting is off";
                    return false;
                }

                // This is the sole deliberate distinction from vanilla autoget:
                // the explicit, confirmed pickup path may select a player-dropped
                // item, but all other current vanilla capability conditions remain.
                try
                {
                    if (item.Physics == null
                        || item.Physics.Owner != null
                        || !item.Physics.IsReal
                        || item.IsTemporary
                        || (FungalVisionary.VisionLevel <= 0 && item.HasPart<FungalVision>())
                        || !item.PhaseMatches(actor)
                        || item.IsHidden
                        || !item.IsTakeable()
                        || item.HasTagOrProperty("NoAutoget"))
                    {
                        reason = "vanilla pickup capability veto (apart from player-dropped status)";
                        return false;
                    }
                }
                catch (Exception exception)
                {
                    reason = "could not confirm player-dropped pickup capability: " + exception.Message;
                    return false;
                }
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

        internal static bool TryValidateForExecution(
            AutopilotSafetyContext context,
            GameObject item,
            AutopilotPickupPolicy policy,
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
            if (policy == null)
            {
                reason = "missing validated pickup policy snapshot";
                return false;
            }

            AutopilotPickupAutomationSettings candidateSettings = new AutopilotPickupAutomationSettings
            {
                PickupPlayerDropped = policy.PickupPlayerDropped,
                PickupLiquidContainers = policy.PickupLiquidContainers,
                OverweightAllowance = policy.OverweightAllowance
            };
            if (!IsSafePickupCandidate(actor, item, candidateSettings, out reason))
            {
                return false;
            }

            if (IsDenied(item, policy.DenyRules, out reason))
            {
                return false;
            }

            AutopilotItemRule matchedRule;
            string matchReason;
            if (!TryMatch(item, policy.AllowRules, out matchedRule, out matchReason))
            {
                reason = "no rule in the validated pickup snapshot matched";
                return false;
            }

            if (!AutopilotCarryLimits.CanAddWeight(
                    actor,
                    item.Weight,
                    policy.OverweightAllowance,
                    0,
                    out reason))
            {
                return false;
            }
            return true;
        }

        internal static bool IsLegalImmediatePickupTopology(GameObject actor, GameObject item, out string reason)
        {
            reason = string.Empty;
            if (actor == null || actor.CurrentCell == null || item == null || item.CurrentCell == null)
            {
                reason = "missing pickup topology";
                return false;
            }

            Cell actorCell = actor.CurrentCell;
            Cell targetCell = item.CurrentCell;
            if (targetCell != actorCell && !targetCell.IsAdjacentTo(actorCell))
            {
                reason = "not in the same or an adjacent cell";
                return false;
            }

            try
            {
                if (!actor.FlightCanReach(item))
                {
                    reason = "outside flight interaction reach";
                    return false;
                }
                List<GameObject> interactable = Inventory.GetInteractableObjects(
                    actor,
                    actorCell,
                    targetCell,
                    DoInteractNearby: true);
                if (!interactable.Contains(item))
                {
                    reason = "blocked by cell topology";
                    return false;
                }
            }
            catch (Exception exception)
            {
                reason = "could not validate pickup topology: " + exception.Message;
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
