using System.Collections.Generic;
using XRL;
using XRL.Core;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.AI.Pathfinding;
using XRL.World.Capabilities;

namespace QudAutopilot
{
    internal sealed class AutopilotPickupAction : OngoingAction
    {
        private readonly GameObject Actor;
        private readonly List<GameObject> Targets;
        private readonly bool StopOnHostiles;
        private State CurrentState;
        private int TotalPicked;

        public AutopilotPickupAction(GameObject actor, List<GameObject> targets, bool stopOnHostiles)
        {
            Actor = actor;
            Targets = targets ?? new List<GameObject>();
            StopOnHostiles = stopOnHostiles;
        }

        public override string GetDescription()
        {
            return "Qud Autopilot pickup";
        }

        public override bool IsMovement()
        {
            return CurrentState == State.Moving;
        }

        public override bool IsGathering()
        {
            return CurrentState == State.Gathering;
        }

        public override bool ShouldHostilesInterrupt()
        {
            return StopOnHostiles;
        }

        public override bool CanComplete()
        {
            PruneTargets();
            return Targets.Count == 0;
        }

        public override void Complete()
        {
            MessageQueue.AddPlayerMessage("Qud Autopilot picked up all matching reachable items.");
            The.Core.PlayerAvoid.Clear();
            AutopilotLog.Info("Zone pickup action complete.");
            AutopilotDisassembleTrigger.TryRunAfterPickup(Actor, "zone pickup", TotalPicked);
            AutopilotTidyPack.TryRunAfterPickup(Actor, "zone pickup", TotalPicked);
        }

        public override void End()
        {
            CurrentState = State.None;
        }

        public override bool Continue()
        {
            PruneTargets();
            if (Targets.Count == 0)
            {
                return true;
            }

            if (StopOnHostiles)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(Actor);
                if (!safety.Safe)
                {
                    AutopilotLog.Info("Zone pickup stopped by safety check: " + safety.Summary);
                    return false;
                }
            }

            FindPath path = GetBestPath();
            if (path == null || !path.Usable || path.Steps == null || path.Steps.Count == 0)
            {
                Popup.Show("Qud Autopilot cannot find a safe path to any matching pickup target.");
                AutopilotLog.Info("Zone pickup found no usable path. Remaining targets: " + Targets.Count);
                return false;
            }

            Cell targetCell = path.Steps[path.Steps.Count - 1];
            if (targetCell == Actor.CurrentCell || targetCell.IsAdjacentTo(Actor.CurrentCell))
            {
                CurrentState = State.Gathering;
                int picked = PickUpTargetsIn(targetCell);
                if (picked > 0)
                {
                    AutopilotLog.Info("Zone pickup collected " + picked + " item stack(s) at " + targetCell.X + "," + targetCell.Y + ".");
                }
                PruneTargets();
                if (Targets.Count == 0)
                {
                    return true;
                }
            }

            if (path.Steps.Count < 2 || path.Directions == null || path.Directions.Count == 0)
            {
                return true;
            }

            CurrentState = State.Moving;
            The.Core.PlayerAvoid.Enqueue(new XRLCore.SortPoint(Actor.CurrentCell.X, Actor.CurrentCell.Y));
            bool moved = AutoAct.TryToMove(Actor, Actor.CurrentCell, path.Steps[1], path.Directions[0]);
            if (!moved)
            {
                AutopilotLog.Info("Zone pickup movement failed toward " + targetCell.X + "," + targetCell.Y + ".");
                return false;
            }

            AutoAct.Action = this;
            return true;
        }

        private FindPath GetBestPath()
        {
            List<FindPath> paths = new List<FindPath>();
            for (int i = 0; i < Targets.Count; i++)
            {
                GameObject target = Targets[i];
                if (target?.CurrentCell == null)
                {
                    continue;
                }

                FindPath path = new FindPath(Actor.CurrentCell, target.CurrentCell, false, true, Actor, 95, true, false, false, false, false, The.Core.PlayerAvoid);
                if (path.Usable)
                {
                    paths.Add(path);
                }
            }

            paths.Sort((a, b) => a.Steps.Count - b.Steps.Count);
            return paths.Count > 0 ? paths[0] : null;
        }

        private int PickUpTargetsIn(Cell cell)
        {
            int picked = 0;
            List<GameObject> objects = cell.GetObjects((GameObject obj) => Targets.Contains(obj));
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject target = objects[i];
                if (!CanStillPickUp(target, cell))
                {
                    Targets.Remove(target);
                    continue;
                }

                if (Actor.TakeObject(target, NoStack: false, Silent: false, null, "QudAutopilotZonePickup"))
                {
                    picked++;
                    TotalPicked++;
                    Targets.Remove(target);
                }
            }
            return picked;
        }

        private bool CanStillPickUp(GameObject target, Cell cell)
        {
            if (target == null || !target.IsValid())
            {
                return false;
            }
            if (target.CurrentCell != cell || target.InInventory != null)
            {
                return false;
            }
            if (!target.IsReal || !target.IsTakeable() || target.IsTemporary)
            {
                return false;
            }
            AutopilotPickupAutomationSettings settings = AutopilotAutomationSettings.Current.Pickup;
            if (!target.Owner.IsNullOrEmpty() || (AutopilotItemFacts.WasDroppedByPlayer(target) && !settings.PickupPlayerDropped))
            {
                return false;
            }
            if (target.IsImportant() || target.IsCreature || target.IsInStasis())
            {
                return false;
            }
            string protectedReason;
            if (AutopilotProtectedStorage.ShouldSkipPickup(target, out protectedReason))
            {
                AutopilotLog.Info("Zone pickup skipped protected storage target: " + protectedReason + " | " + AutopilotItemFacts.Describe(target));
                return false;
            }
            string weightReason;
            if (!AutopilotCarryLimits.CanAddWeight(Actor, target.Weight, settings.OverweightAllowance, 0, out weightReason))
            {
                AutopilotLog.Info("Zone pickup skipped overweight target: " + weightReason + " | " + AutopilotItemFacts.Describe(target));
                return false;
            }
            return true;
        }

        private void PruneTargets()
        {
            for (int i = Targets.Count - 1; i >= 0; i--)
            {
                GameObject target = Targets[i];
                if (target == null || !target.IsValid() || target.CurrentCell == null || target.InInventory != null)
                {
                    Targets.RemoveAt(i);
                }
            }
        }

        private enum State
        {
            None,
            Moving,
            Gathering
        }
    }
}
