using System;
using System.Collections.Generic;
using XRL;
using XRL.Messages;
using XRL.World;
using XRL.World.AI.Pathfinding;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotPickupAction : OngoingAction
    {
        private readonly GameObject Actor;
        private readonly List<GameObject> Targets;
        private readonly HashSet<GameObject> Blacklisted = new HashSet<GameObject>();
        private readonly bool StopOnHostiles;
        private readonly bool AllowMovement;
        private readonly AutopilotPickupPolicy Policy;
        private readonly string Source;
        private readonly int InitialTargetCount;

        private GameObject CurrentTarget;
        private Cell CurrentTargetCell;
        private FindPath CachedPath;
        private int PathIndex;
        private GameObject LastDoor;
        private State CurrentState;
        private int TotalPicked;
        private int PathfindCount;
        private bool GateClosed;
        private bool Finalized;
        private bool CompletedNormally;
        private int TakeTransactionDepth;
        private bool FinalizeDeferred;
        private string InterruptReason;

        public AutopilotPickupAction(
            GameObject actor,
            List<GameObject> targets,
            bool stopOnHostiles,
            AutopilotPickupPolicy policy,
            bool allowMovement,
            string source)
        {
            Actor = actor;
            Targets = new List<GameObject>();
            if (targets != null)
            {
                HashSet<GameObject> seen = new HashSet<GameObject>();
                for (int i = 0; i < targets.Count; i++)
                {
                    if (targets[i] != null && seen.Add(targets[i]))
                    {
                        Targets.Add(targets[i]);
                    }
                }
            }
            InitialTargetCount = Targets.Count;
            StopOnHostiles = stopOnHostiles;
            Policy = policy;
            AllowMovement = allowMovement;
            Source = string.IsNullOrEmpty(source) ? "pickup" : source;
        }

        internal int DiagnosticPathfindCount
        {
            get { return PathfindCount; }
        }

        internal int DiagnosticInitialTargetCount
        {
            get { return InitialTargetCount; }
        }

        public override string GetDescription()
        {
            return "Qud Autopilot pickup";
        }

        public override string GetInterruptBecause()
        {
            return InterruptReason;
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
            if (Finalized)
            {
                return true;
            }
            if (!CanContinueGameplay(out InterruptReason))
            {
                GateClosed = true;
                return true;
            }
            PruneUnavailableTargets();
            return Targets.Count == 0;
        }

        public override bool Continue()
        {
            try
            {
                if (!CanContinueGameplay(out InterruptReason))
                {
                    GateClosed = true;
                    return false;
                }

                if (StopOnHostiles)
                {
                    AutopilotSafetyReport safety = AutopilotSafety.Assess(Actor);
                    if (!safety.Safe)
                    {
                        InterruptReason = safety.Summary;
                        AutopilotLog.Info("Pickup stopped by safety check: " + safety.Summary);
                        return false;
                    }
                }

                while (TrySelectCurrentTarget())
                {
                    string reason;
                    if (!AutopilotPickup.TryValidateForExecution(Actor, CurrentTarget, Policy, out reason))
                    {
                        RejectCurrentTarget(reason);
                        continue;
                    }

                    if (AutopilotPickup.IsLegalImmediatePickupTopology(Actor, CurrentTarget, out reason))
                    {
                        return TakeCurrentTarget();
                    }

                    if (!AllowMovement)
                    {
                        RejectCurrentTarget(reason);
                        continue;
                    }

                    if (!EnsureCachedPath(out reason))
                    {
                        RejectCurrentTarget(reason);
                        continue;
                    }

                    Cell nextCell;
                    string direction;
                    if (!TryGetNextPathStep(out nextCell, out direction, out reason))
                    {
                        RejectCurrentTarget(reason);
                        continue;
                    }
                    if (nextCell.IsSolidFor(Actor) && !HasClosedDoorForActor(nextCell))
                    {
                        RejectCurrentTarget("cached path requires a solid non-door step; digging is disabled");
                        continue;
                    }

                    CurrentState = State.Moving;
                    Cell before = Actor.CurrentCell;
                    bool moved = AutoAct.TryToMove(
                        Actor,
                        before,
                        ref LastDoor,
                        nextCell,
                        direction,
                        AllowDigging: false,
                        OpenDoors: true,
                        Peaceful: true,
                        // Avoid AutoAct clearing Action from inside Continue();
                        // the manager and our next callback perform the hostile
                        // check at a safe boundary.
                        PostMoveHostileCheck: false,
                        PostMoveSidebarCheck: true);
                    if (!moved)
                    {
                        InterruptReason = "movement failed toward pickup target";
                        return false;
                    }
                    if (AutoAct.Action != this)
                    {
                        InterruptReason = "pickup action was replaced during movement";
                        return false;
                    }

                    // Opening a door is the one action for this callback and may
                    // leave the actor in place.  Advance only after an actual move.
                    if (Actor.CurrentCell == nextCell && Actor.CurrentCell != before)
                    {
                        PathIndex++;
                    }
                    return true;
                }

                return true;
            }
            catch (Exception exception)
            {
                InterruptReason = "pickup action encountered an exception";
                AutopilotLog.Error("Pickup action failed.", exception);
                return false;
            }
        }

        public override void Complete()
        {
            CompletedNormally = !GateClosed && Targets.Count == 0;
            if (TakeTransactionDepth > 0)
            {
                FinalizeDeferred = true;
                return;
            }
            FinalizeOnce();
        }

        public override void Interrupt()
        {
            if (TakeTransactionDepth > 0)
            {
                FinalizeDeferred = true;
                return;
            }
            FinalizeOnce();
        }

        public override void End()
        {
            if (TakeTransactionDepth > 0)
            {
                FinalizeDeferred = true;
                return;
            }
            FinalizeOnce();
        }

        private bool CanContinueGameplay(out string reason)
        {
            reason = string.Empty;
            bool moduleEnabled = AllowMovement
                ? AutopilotOption.IsZonePickupModule
                : AutopilotOption.IsPickupModule;
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.Autoget, Actor, moduleEnabled))
            {
                reason = "the Qud Autopilot gameplay gate closed";
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                reason = "automation settings safe-paused: " + settingsError;
                return false;
            }
            return true;
        }

        private bool TrySelectCurrentTarget()
        {
            PruneUnavailableTargets();
            if (IsCurrentTargetUsable())
            {
                return true;
            }

            if (CurrentTarget != null)
            {
                GameObject changed = CurrentTarget;
                Blacklisted.Add(changed);
                Targets.Remove(changed);
                AutopilotLog.Info(
                    "Pickup skipped target because it disappeared, moved, or changed context: "
                    + DescribeSafe(changed));
            }

            ClearCurrentTarget();
            if (Targets.Count == 0)
            {
                return false;
            }

            // Same-cell work always wins and avoids an unnecessary path search.
            for (int i = 0; i < Targets.Count; i++)
            {
                GameObject target = Targets[i];
                if (target != null && target.CurrentCell == Actor.CurrentCell)
                {
                    SetCurrentTarget(target);
                    return true;
                }
            }

            SetCurrentTarget(Targets[0]);
            return true;
        }

        private bool IsCurrentTargetUsable()
        {
            return CurrentTarget != null
                && !Blacklisted.Contains(CurrentTarget)
                && CurrentTarget.IsValid()
                && CurrentTarget.CurrentCell != null
                && CurrentTarget.InInventory == null
                && CurrentTarget.CurrentCell == CurrentTargetCell;
        }

        private void SetCurrentTarget(GameObject target)
        {
            CurrentTarget = target;
            CurrentTargetCell = target == null ? null : target.CurrentCell;
            CachedPath = null;
            PathIndex = 0;
            LastDoor = null;
        }

        private void ClearCurrentTarget()
        {
            CurrentTarget = null;
            CurrentTargetCell = null;
            CachedPath = null;
            PathIndex = 0;
            LastDoor = null;
            CurrentState = State.None;
        }

        private void RejectCurrentTarget(string reason)
        {
            GameObject rejected = CurrentTarget;
            if (rejected != null)
            {
                Blacklisted.Add(rejected);
                Targets.Remove(rejected);
                AutopilotLog.Info("Pickup skipped target: " + reason + " | " + DescribeSafe(rejected));
            }
            ClearCurrentTarget();
        }

        private bool EnsureCachedPath(out string reason)
        {
            reason = string.Empty;
            if (CachedPath != null)
            {
                return true;
            }
            if (Actor == null || Actor.CurrentCell == null || CurrentTargetCell == null)
            {
                reason = "missing path endpoint";
                return false;
            }

            if (PathfindCount >= InitialTargetCount)
            {
                reason = "pathfinding budget exhausted";
                return false;
            }
            PathfindCount++;
            CachedPath = new FindPath(
                Actor.CurrentCell,
                CurrentTargetCell,
                PathGlobal: false,
                PathUnlimited: true,
                Looker: Actor,
                MaxWeight: 95,
                ExploredOnly: true,
                Juggernaut: false,
                IgnoreCreatures: false,
                IgnoreGases: false,
                FlexPhase: false,
                Avoid: null);
            PathIndex = 0;
            if (!CachedPath.Usable
                || CachedPath.Steps == null
                || CachedPath.Steps.Count == 0
                || CachedPath.Directions == null)
            {
                reason = "no usable non-global path";
                CachedPath = null;
                return false;
            }
            return true;
        }

        private bool TryGetNextPathStep(out Cell nextCell, out string direction, out string reason)
        {
            nextCell = null;
            direction = null;
            reason = string.Empty;
            if (CachedPath == null || CachedPath.Steps == null || CachedPath.Directions == null)
            {
                reason = "missing cached path";
                return false;
            }

            if (PathIndex >= CachedPath.Steps.Count || CachedPath.Steps[PathIndex] != Actor.CurrentCell)
            {
                int found = -1;
                for (int i = Math.Max(0, PathIndex); i < CachedPath.Steps.Count; i++)
                {
                    if (CachedPath.Steps[i] == Actor.CurrentCell)
                    {
                        found = i;
                        break;
                    }
                }
                if (found < 0)
                {
                    reason = "actor left the cached path";
                    return false;
                }
                PathIndex = found;
            }

            if (PathIndex + 1 >= CachedPath.Steps.Count || PathIndex >= CachedPath.Directions.Count)
            {
                reason = "cached path has no next step";
                return false;
            }
            nextCell = CachedPath.Steps[PathIndex + 1];
            direction = CachedPath.Directions[PathIndex];
            if (nextCell == null || !nextCell.IsAdjacentTo(Actor.CurrentCell))
            {
                reason = "cached path step is no longer adjacent";
                return false;
            }
            return true;
        }

        private bool TakeCurrentTarget()
        {
            CurrentState = State.Gathering;
            GameObject target = CurrentTarget;
            string targetBlueprint = target == null ? null : target.Blueprint;
            long targetCount = target == null ? 0 : Math.Max(1, target.Count);
            long matchingBefore;
            bool matchingBeforeKnown = TryCountDirectInventoryBlueprint(Actor, targetBlueprint, out matchingBefore);
            bool takeReturned = false;
            Exception takeException = null;
            bool settledAsTaken = false;

            TakeTransactionDepth++;
            try
            {
                takeReturned = Actor.TakeObject(
                    target,
                    NoStack: false,
                    Silent: false,
                    EnergyCost: null,
                    Context: "QudAutopilotPickup");
            }
            catch (Exception exception)
            {
                takeException = exception;
            }
            finally
            {
                long matchingAfter;
                bool matchingAfterKnown = TryCountDirectInventoryBlueprint(Actor, targetBlueprint, out matchingAfter);
                settledAsTaken = takeReturned
                    || IsDirectlyHeldBy(target, Actor)
                    || (matchingBeforeKnown
                        && matchingAfterKnown
                        && targetCount > 0
                        && matchingAfter >= matchingBefore
                        && matchingAfter - matchingBefore >= targetCount);
                if (settledAsTaken)
                {
                    TotalPicked++;
                }
                Targets.Remove(target);
                ClearCurrentTarget();

                TakeTransactionDepth--;
                if (TakeTransactionDepth == 0 && FinalizeDeferred)
                {
                    FinalizeDeferred = false;
                    FinalizeOnce();
                }
            }

            if (takeException != null)
            {
                AutopilotLog.Error("Failed to pick up " + DescribeSafe(target) + ".", takeException);
                InterruptReason = "the original pickup transaction threw an exception";
                return false;
            }
            if (Finalized || AutoAct.Action != this)
            {
                InterruptReason = "pickup action was replaced during the original pickup transaction";
                return false;
            }
            if (!takeReturned)
            {
                AutopilotLog.Info(
                    "Original TakeObject transaction declined " + DescribeSafe(target)
                    + (settledAsTaken ? ", but inventory postconditions show that the stack transferred." : "."));
            }
            return true;
        }

        private static bool IsDirectlyHeldBy(GameObject item, GameObject actor)
        {
            try
            {
                return item != null
                    && actor != null
                    && item.IsValid()
                    && (item.InInventory == actor || item.Equipped == actor);
            }
            catch
            {
                return false;
            }
        }

        private static bool TryCountDirectInventoryBlueprint(GameObject actor, string blueprint, out long total)
        {
            total = 0;
            if (actor == null || string.IsNullOrEmpty(blueprint))
            {
                return false;
            }
            try
            {
                Inventory inventory = actor.Inventory;
                if (inventory == null)
                {
                    return false;
                }
                for (int i = 0; i < inventory.Objects.Count; i++)
                {
                    GameObject item = inventory.Objects[i];
                    if (item != null && string.Equals(item.Blueprint, blueprint, StringComparison.Ordinal))
                    {
                        total = checked(total + Math.Max(1, item.Count));
                    }
                }
                return true;
            }
            catch
            {
                total = 0;
                return false;
            }
        }

        private static bool HasClosedDoorForActor(Cell cell)
        {
            if (cell == null)
            {
                return false;
            }
            for (int i = 0; i < cell.Objects.Count; i++)
            {
                GameObject obj = cell.Objects[i];
                Door door = obj == null ? null : obj.GetPart<Door>();
                if (door != null && !door.Open)
                {
                    return true;
                }
            }
            return false;
        }

        private static string DescribeSafe(GameObject obj)
        {
            try
            {
                return obj == null ? "<null>" : AutopilotItemFacts.Describe(obj);
            }
            catch
            {
                return obj == null ? "<null>" : (obj.Blueprint ?? "<unavailable object>");
            }
        }

        private void PruneUnavailableTargets()
        {
            for (int i = Targets.Count - 1; i >= 0; i--)
            {
                GameObject target = Targets[i];
                if (target == null
                    || Blacklisted.Contains(target)
                    || !target.IsValid()
                    || target.CurrentCell == null
                    || target.InInventory != null)
                {
                    Targets.RemoveAt(i);
                }
            }
        }

        private void FinalizeOnce()
        {
            if (Finalized)
            {
                return;
            }
            Finalized = true;

            try
            {
                int picked = TotalPicked;
                string status = CompletedNormally ? "completed" : "ended";
                if (GateClosed)
                {
                    status = "stopped because the gameplay gate closed";
                }
                AutopilotLog.Info(
                    Source + " " + status + ": picked " + picked
                    + " stack(s), pathfinding calls " + PathfindCount + ".");
                if (CompletedNormally)
                {
                    MessageQueue.AddPlayerMessage(
                        "Qud Autopilot " + Source + " finished: " + picked + " item stack(s).");
                }

                // Each notification is emitted at most once and carries the real
                // partial count.  The disassembly trigger is independently
                // safe-paused until it has its own single-step action scheduler.
                AutopilotDisassembleTrigger.TryRunAfterPickup(Actor, Source, picked);
                AutopilotTidyPack.TryRunAfterPickup(Actor, Source, picked);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Pickup finalization notification failed.", exception);
            }
            finally
            {
                Targets.Clear();
                Blacklisted.Clear();
                ClearCurrentTarget();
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
