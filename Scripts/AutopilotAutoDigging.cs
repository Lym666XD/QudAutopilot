using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotAutoDigging
    {
        private static string _lastAutoEquipFailure;
        private static string _lastMovePreflightFailure;

        public static bool TryHandleManualMove(GameObject actor, string direction, out bool result)
        {
            result = false;
            if (!IsHorizontalDirection(direction)
                || actor == null
                || actor.CurrentCell == null)
            {
                return false;
            }

            try
            {
                if (!ReferenceEquals(actor, The.Player)
                    || !actor.IsPlayer()
                    || !AutopilotOption.IsEnabled
                    || !AutopilotOption.IsAutoDigging
                    || !AutopilotFeatureGate.CanRun(
                        AutopilotFeature.GameplayCommand,
                        actor)
                    || AutoAct.Action != null
                    || AutoAct.Attacking
                    || AutoAct.IsActive()
                    || actor.HasPart<Digging>()
                    || !Options.DigOnMove)
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            Cell targetCell;
            try
            {
                targetCell = actor.CurrentCell.GetCellFromDirection(direction);
            }
            catch
            {
                return false;
            }

            if (!IsManualDigTarget(actor, targetCell))
            {
                return false;
            }

            if (!TryFindInventoryDiggingTool(actor, out GameObject tool))
            {
                return false;
            }

            // Once the original equip transaction has begun, always consume this Move
            // call. AutoEquip can leave vanilla partial equipment state when another
            // handler vetoes late; falling through could otherwise attack in the same
            // bump. A successful equip spends the vanilla Equip Item action. The next
            // player bump is deliberately left to the complete vanilla digging chain.
            bool equipped;
            try
            {
                equipped = actor.AutoEquip(
                    tool,
                    Forced: false,
                    ForceHeld: true,
                    Silent: false);
                _lastAutoEquipFailure = null;
            }
            catch (Exception exception)
            {
                try
                {
                    AutopilotRuntimeFailureBoundary.ReportOnce(
                        ref _lastAutoEquipFailure,
                        "Auto-dig vanilla AutoEquip; the triggering Move was stopped",
                        exception);
                }
                catch
                {
                }
                return true;
            }

            string toolName = SafeToolName(tool);
            if (equipped)
            {
                try
                {
                    AutopilotLog.Info(
                        "Auto-dig equipped "
                        + toolName
                        + " with the vanilla transaction; bump "
                        + direction
                        + " again to use vanilla digging.");
                }
                catch
                {
                }
                try
                {
                    MessageQueue.AddPlayerMessage(
                        "Qud Autopilot equipped "
                        + toolName
                        + "; bump again to dig.");
                }
                catch
                {
                }
            }
            else
            {
                try
                {
                    AutopilotLog.Debug(
                        "Auto-dig vanilla AutoEquip declined "
                        + toolName
                        + "; the triggering Move was not continued.");
                }
                catch
                {
                }
            }
            return true;
        }

        public static bool TryFindDiggingTool(GameObject actor, out GameObject tool)
        {
            tool = null;
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsAutoDigging)
            {
                return false;
            }
            if (actor == null || !actor.IsPlayer())
            {
                return false;
            }

            try
            {
                List<GameObject> items = actor.GetInventoryDirectAndEquipment();
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject item = items[i];
                    if (IsDirectlyHeldBy(actor, item)
                        && IsUsableDiggingTool(item))
                    {
                        tool = item;
                        return true;
                    }
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Auto-digging tool scan failed: " + exception.Message);
            }

            return false;
        }

        private static bool TryFindInventoryDiggingTool(GameObject actor, out GameObject tool)
        {
            tool = null;
            if (!AutopilotOption.IsEnabled
                || !AutopilotOption.IsAutoDigging
                || actor == null
                || !actor.IsPlayer())
            {
                return false;
            }

            try
            {
                List<GameObject> items = actor.GetInventoryDirectAndEquipment();
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject item = items[i];
                    if (IsUnequippedDirectInventoryTool(actor, item))
                    {
                        tool = item;
                        return true;
                    }
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Auto-digging direct inventory scan failed: " + exception.Message);
            }

            return false;
        }

        private static bool IsDirectlyHeldBy(GameObject actor, GameObject item)
        {
            try
            {
                return item != null
                    && (ReferenceEquals(item.InInventory, actor)
                        || ReferenceEquals(item.Equipped, actor));
            }
            catch
            {
                return false;
            }
        }

        private static bool IsUnequippedDirectInventoryTool(
            GameObject actor,
            GameObject item)
        {
            try
            {
                return item != null
                    && ReferenceEquals(item.InInventory, actor)
                    && item.Equipped == null
                    && IsUsableDiggingTool(item);
            }
            catch
            {
                return false;
            }
        }

        private static string SafeToolName(GameObject tool)
        {
            try
            {
                return AutopilotItemFacts.GetCleanDisplayName(tool);
            }
            catch
            {
                return "digging tool";
            }
        }

        private static bool IsUsableDiggingTool(GameObject item)
        {
            try
            {
                if (item == null
                    || !item.IsValid()
                    || item.HasTag("HiddenInInventory")
                    || !item.HasPart<Drill>()
                    || !item.HasPart<DiggingTool>()
                    || !item.HasPart<MeleeWeapon>())
                {
                    return false;
                }

                Examiner examiner = item.GetPart<Examiner>();
                if (examiner != null)
                {
                    if (examiner.GetEpistemicStatus() != 2)
                    {
                        return false;
                    }
                }
                else if (item.GetEpistemicStatus() != 2)
                {
                    return false;
                }

                Drill drill = item.GetPart<Drill>();
                return drill != null
                    && drill.IsReady(
                        UseCharge: false,
                        IgnoreSubject: true);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsManualDigTarget(GameObject actor, Cell targetCell)
        {
            if (actor == null || targetCell == null)
            {
                return false;
            }

            List<GameObject> objects = targetCell.GetObjects();
            bool hasDiggable = false;
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject obj = objects[i];
                if (obj == null)
                {
                    continue;
                }
                if (obj.IsCreature)
                {
                    return false;
                }
                if (obj.HasPart<Door>())
                {
                    return false;
                }
                if (obj.IsWall()
                    && obj.IsDiggable()
                    && obj.ConsiderSolidFor(actor))
                {
                    hasDiggable = true;
                }
            }

            return hasDiggable;
        }

        internal static bool IsHorizontalDirection(string direction)
        {
            return string.Equals(direction, "N", StringComparison.Ordinal)
                || string.Equals(direction, "NE", StringComparison.Ordinal)
                || string.Equals(direction, "E", StringComparison.Ordinal)
                || string.Equals(direction, "SE", StringComparison.Ordinal)
                || string.Equals(direction, "S", StringComparison.Ordinal)
                || string.Equals(direction, "SW", StringComparison.Ordinal)
                || string.Equals(direction, "W", StringComparison.Ordinal)
                || string.Equals(direction, "NW", StringComparison.Ordinal);
        }

        internal static bool HandlePlayerTurnMove(
            GameObject actor,
            string Direction,
            bool Forced,
            bool System,
            bool IgnoreGravity,
            bool NoStack,
            bool AllowDashing,
            bool DoConfirmations,
            GameObject Dragging,
            GameObject Actor,
            bool NearestAvailable,
            int? EnergyCost,
            string Type,
            int? MoveSpeed,
            bool Peaceful,
            bool IgnoreMobility,
            GameObject ForceSwap,
            GameObject Ignore,
            int CallDepth)
        {
            if (IsDefaultPlayerMove(
                Forced,
                System,
                IgnoreGravity,
                NoStack,
                AllowDashing,
                DoConfirmations,
                Dragging,
                Actor,
                NearestAvailable,
                EnergyCost,
                Type,
                MoveSpeed,
                Peaceful,
                IgnoreMobility,
                ForceSwap,
                Ignore,
                CallDepth))
            {
                try
                {
                    bool moveResult;
                    if (TryHandleManualMove(actor, Direction, out moveResult))
                    {
                        _lastMovePreflightFailure = null;
                        return moveResult;
                    }
                    _lastMovePreflightFailure = null;
                }
                catch (Exception exception)
                {
                    try
                    {
                        AutopilotRuntimeFailureBoundary.ReportOnce(
                            ref _lastMovePreflightFailure,
                            "Manual auto-dig player-command preflight",
                            exception);
                    }
                    catch
                    {
                    }
                }
            }

            return actor.Move(
                Direction,
                Forced,
                System,
                IgnoreGravity,
                NoStack,
                AllowDashing,
                DoConfirmations,
                Dragging,
                Actor,
                NearestAvailable,
                EnergyCost,
                Type,
                MoveSpeed,
                Peaceful,
                IgnoreMobility,
                ForceSwap,
                Ignore,
                CallDepth);
        }

        private static bool IsDefaultPlayerMove(
            bool Forced,
            bool System,
            bool IgnoreGravity,
            bool NoStack,
            bool AllowDashing,
            bool DoConfirmations,
            GameObject Dragging,
            GameObject Actor,
            bool NearestAvailable,
            int? EnergyCost,
            string Type,
            int? MoveSpeed,
            bool Peaceful,
            bool IgnoreMobility,
            GameObject ForceSwap,
            GameObject Ignore,
            int CallDepth)
        {
            return !Forced
                && !System
                && !IgnoreGravity
                && !NoStack
                && AllowDashing
                && DoConfirmations
                && Dragging == null
                && Actor == null
                && !NearestAvailable
                && !EnergyCost.HasValue
                && Type == null
                && !MoveSpeed.HasValue
                && !Peaceful
                && !IgnoreMobility
                && ForceSwap == null
                && Ignore == null
                && CallDepth == 0;
        }
    }

    [HarmonyPatch(typeof(XRLCore), nameof(XRLCore.PlayerTurn))]
    internal static class AutopilotManualAutoDigPlayerTurnPatch
    {
        private const int ExpectedDirectMoveCallSites = 12;
        private const int ManualMoveCallSites = 10;

        private static readonly Type[] ManualMoveParameterTypes =
        {
            typeof(string),
            typeof(bool),
            typeof(bool),
            typeof(bool),
            typeof(bool),
            typeof(bool),
            typeof(bool),
            typeof(GameObject),
            typeof(GameObject),
            typeof(bool),
            typeof(int?),
            typeof(string),
            typeof(int?),
            typeof(bool),
            typeof(bool),
            typeof(GameObject),
            typeof(GameObject),
            typeof(int)
        };

        [HarmonyTranspiler]
        [HarmonyPriority(Priority.Last)]
        public static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> original = new List<CodeInstruction>(instructions);
            try
            {
                MethodInfo move = AccessTools.Method(
                    typeof(GameObject),
                    nameof(GameObject.Move),
                    ManualMoveParameterTypes);
                Type[] wrapperTypes = new Type[ManualMoveParameterTypes.Length + 1];
                wrapperTypes[0] = typeof(GameObject);
                Array.Copy(
                    ManualMoveParameterTypes,
                    0,
                    wrapperTypes,
                    1,
                    ManualMoveParameterTypes.Length);
                MethodInfo wrapper = AccessTools.Method(
                    typeof(AutopilotAutoDigging),
                    nameof(AutopilotAutoDigging.HandlePlayerTurnMove),
                    wrapperTypes);
                if (move == null || wrapper == null)
                {
                    WarnFailOpen("manual Move or wrapper method was not found");
                    return original;
                }

                int matches = 0;
                for (int i = 0; i < original.Count; i++)
                {
                    if ((original[i].opcode == OpCodes.Call
                            || original[i].opcode == OpCodes.Callvirt)
                        && Equals(original[i].operand, move))
                    {
                        matches++;
                    }
                }
                if (matches != ExpectedDirectMoveCallSites)
                {
                    WarnFailOpen(
                        "expected "
                        + ExpectedDirectMoveCallSites
                        + " direct Move calls but found "
                        + matches);
                    return original;
                }

                int ordinal = 0;
                for (int i = 0; i < original.Count; i++)
                {
                    if ((original[i].opcode == OpCodes.Call
                            || original[i].opcode == OpCodes.Callvirt)
                        && Equals(original[i].operand, move))
                    {
                        // The first ten are direct player movement commands. The final
                        // two are CmdAttackNearest's calculated escape/path steps and
                        // must retain the original Move call.
                        if (ordinal < ManualMoveCallSites)
                        {
                            original[i].opcode = OpCodes.Call;
                            original[i].operand = wrapper;
                        }
                        ordinal++;
                    }
                }
                return original;
            }
            catch (Exception exception)
            {
                WarnFailOpen("transpiler exception: " + exception.Message);
                return original;
            }
        }

        private static void WarnFailOpen(string reason)
        {
            try
            {
                AutopilotLog.Warn(
                    "Auto-dig PlayerTurn patch failed open; assistance remains inactive: "
                    + reason);
            }
            catch
            {
            }
        }
    }
}
