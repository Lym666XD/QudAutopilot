namespace HarmonyLib
{
    using System.Reflection;
    using System.Reflection.Emit;

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch()
        {
        }

        public HarmonyPatch(Type type, string methodName)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPrefix : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyTargetMethods : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyTranspiler : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPriority : Attribute
    {
        public HarmonyPriority(int priority)
        {
        }
    }

    internal static class Priority
    {
        public const int Last = 0;
    }

    internal sealed class CodeInstruction
    {
        public OpCode opcode;
        public object operand;

        public CodeInstruction(OpCode opcode, object operand = null)
        {
            this.opcode = opcode;
            this.operand = operand;
        }
    }

    internal static class AccessTools
    {
        public static MethodInfo Method(Type type, string name, Type[] parameters)
        {
            return type.GetMethod(
                name,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance,
                binder: null,
                types: parameters,
                modifiers: null);
        }
    }
}

namespace XRL.Core
{
    internal sealed class XRLCore
    {
        public void PlayerTurn()
        {
        }
    }
}

namespace XRL
{
    internal static class The
    {
        public static XRL.World.GameObject Player;
    }
}

namespace XRL.UI
{
    internal static class Options
    {
        public static bool DigOnMove = true;
    }
}

namespace XRL.Messages
{
    internal static class MessageQueue
    {
        public static int Count;
        public static bool Throw;

        public static void AddPlayerMessage(string message)
        {
            if (Throw)
            {
                throw new InvalidOperationException("injected message failure");
            }
            Count++;
        }
    }
}

namespace XRL.World
{
    using XRL.World.Parts;

    internal sealed class Cell
    {
        public readonly Dictionary<string, Cell> Neighbors = new Dictionary<string, Cell>();
        public readonly List<GameObject> Objects = new List<GameObject>();

        public Cell GetCellFromDirection(string direction)
        {
            Neighbors.TryGetValue(direction, out Cell cell);
            return cell;
        }

        public List<GameObject> GetObjects()
        {
            return Objects;
        }
    }

    internal sealed class GameObject
    {
        private readonly Dictionary<Type, object> Parts = new Dictionary<Type, object>();

        public bool Player;
        public bool Valid = true;
        public bool Hidden;
        public bool Creature;
        public bool Wall;
        public bool Diggable;
        public bool Solid;
        public int EpistemicStatus = 2;
        public string Name = "object";
        public Cell CurrentCell;
        public GameObject InInventory;
        public GameObject Equipped;
        public readonly List<GameObject> DirectInventoryAndEquipment = new List<GameObject>();
        public bool AutoEquipResult = true;
        public bool AutoEquipThrows;
        public bool AutoEquipGrantsDigging = true;
        public int AutoEquipCalls;
        public int MoveCalls;
        public bool MoveResult = true;
        public bool LastForced;
        public bool LastForceHeld;
        public bool LastSilent;
        public GameObject LastAutoEquipTarget;

        public bool IsPlayer()
        {
            return Player;
        }

        public bool IsValid()
        {
            return Valid;
        }

        public bool HasTag(string tag)
        {
            return tag == "HiddenInInventory" && Hidden;
        }

        public bool HasPart<T>()
        {
            return Parts.ContainsKey(typeof(T));
        }

        public T GetPart<T>() where T : class
        {
            return Parts.TryGetValue(typeof(T), out object part) ? (T)part : null;
        }

        public void AddTestPart<T>(T part) where T : class
        {
            Parts[typeof(T)] = part;
        }

        public int GetEpistemicStatus()
        {
            return EpistemicStatus;
        }

        public List<GameObject> GetInventoryDirectAndEquipment()
        {
            return DirectInventoryAndEquipment;
        }

        public bool AutoEquip(
            GameObject target,
            bool Forced = false,
            bool ForceHeld = false,
            bool Silent = false)
        {
            AutoEquipCalls++;
            LastAutoEquipTarget = target;
            LastForced = Forced;
            LastForceHeld = ForceHeld;
            LastSilent = Silent;
            if (AutoEquipThrows)
            {
                throw new InvalidOperationException("injected AutoEquip failure");
            }
            if (AutoEquipResult)
            {
                target.InInventory = null;
                target.Equipped = this;
                if (AutoEquipGrantsDigging)
                {
                    AddTestPart(new Digging());
                }
            }
            return AutoEquipResult;
        }

        public bool IsCreature
        {
            get { return Creature; }
        }

        public bool IsWall()
        {
            return Wall;
        }

        public bool IsDiggable()
        {
            return Diggable;
        }

        public bool ConsiderSolidFor(GameObject actor)
        {
            return Solid;
        }

        public bool Move(
            string Direction,
            bool Forced = false,
            bool System = false,
            bool IgnoreGravity = false,
            bool NoStack = false,
            bool AllowDashing = true,
            bool DoConfirmations = true,
            GameObject Dragging = null,
            GameObject Actor = null,
            bool NearestAvailable = false,
            int? EnergyCost = null,
            string Type = null,
            int? MoveSpeed = null,
            bool Peaceful = false,
            bool IgnoreMobility = false,
            GameObject ForceSwap = null,
            GameObject Ignore = null,
            int CallDepth = 0)
        {
            MoveCalls++;
            return MoveResult;
        }
    }
}

namespace XRL.World.Capabilities
{
    internal static class AutoAct
    {
        public static object Action;
        public static bool Active;
        public static bool Attacking;

        public static bool IsActive(bool IgnoreAutoget = false)
        {
            return Active;
        }
    }
}

namespace XRL.World.Parts
{
    internal sealed class Digging
    {
    }

    internal sealed class DiggingTool
    {
    }

    internal sealed class MeleeWeapon
    {
    }

    internal sealed class Door
    {
    }

    internal sealed class Examiner
    {
        public int Status = 2;

        public int GetEpistemicStatus()
        {
            return Status;
        }
    }

    internal sealed class Drill
    {
        public bool Ready = true;
        public int ReadyCalls;
        public bool LastUseCharge;
        public bool LastIgnoreSubject;

        public bool IsReady(
            bool UseCharge = false,
            bool IgnoreCharge = false,
            bool IgnoreLiquid = false,
            bool IgnoreBootSequence = false,
            bool IgnoreBreakage = false,
            bool IgnoreRust = false,
            bool IgnoreEMP = false,
            bool IgnoreRealityStabilization = false,
            bool IgnoreSubject = false,
            bool IgnoreLocallyDefinedFailure = false,
            int MultipleCharge = 1,
            int? ChargeUse = null,
            bool UseChargeIfUnpowered = false,
            long GridMask = 0L,
            int? PowerLoadLevel = null)
        {
            ReadyCalls++;
            LastUseCharge = UseCharge;
            LastIgnoreSubject = IgnoreSubject;
            return Ready;
        }
    }
}

namespace QudAutopilot
{
    using XRL.World;

    internal enum AutopilotFeature
    {
        GameplayCommand
    }

    internal static class AutopilotFeatureGate
    {
        public static bool Result = true;

        public static bool CanRun(AutopilotFeature feature, GameObject actor)
        {
            return Result;
        }
    }

    internal static class AutopilotOption
    {
        public static bool IsEnabled = true;
        public static bool IsAutoDigging = true;
    }

    internal static class AutopilotItemFacts
    {
        public static string GetCleanDisplayName(GameObject item)
        {
            return item == null ? "null" : item.Name;
        }
    }

    internal static class AutopilotLog
    {
        public static int InfoCount;
        public static int DebugCount;
        public static int WarnCount;
        public static bool ThrowInfo;
        public static bool ThrowDebug;

        public static void Info(string message)
        {
            if (ThrowInfo)
            {
                throw new InvalidOperationException("injected info failure");
            }
            InfoCount++;
        }

        public static void Debug(string message)
        {
            if (ThrowDebug)
            {
                throw new InvalidOperationException("injected debug failure");
            }
            DebugCount++;
        }

        public static void Warn(string message)
        {
            WarnCount++;
        }
    }

    internal static class AutopilotRuntimeFailureBoundary
    {
        public static int Reports;
        public static bool Throw;

        public static void ReportOnce(
            ref string lastFailure,
            string context,
            Exception exception)
        {
            if (Throw)
            {
                throw new InvalidOperationException("injected failure reporter failure");
            }
            Reports++;
            lastFailure = context + ": " + exception.Message;
        }
    }
}
