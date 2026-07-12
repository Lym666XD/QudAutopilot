using System.Reflection;
using System.Reflection.Emit;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string methodName)
        {
        }

        public HarmonyPatch(Type type, string methodName, Type[] argumentTypes)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPrefix : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPostfix : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyFinalizer : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyTranspiler : Attribute
    {
    }

    internal sealed class CodeInstruction
    {
        public OpCode opcode;
        public object operand;
        public readonly List<object> labels = new List<object>();
        public readonly List<object> blocks = new List<object>();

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
                null,
                parameters,
                null);
        }
    }
}

namespace UnityEngine
{
    internal static class Debug
    {
        public static readonly List<string> Lines = new List<string>();
        public static Action OnWrite;

        public static void Log(object message)
        {
            Lines.Add("INFO:" + message);
            OnWrite?.Invoke();
        }

        public static void LogWarning(object message)
        {
            Lines.Add("WARN:" + message);
            OnWrite?.Invoke();
        }

        public static void LogError(object message)
        {
            Lines.Add("ERROR:" + message);
            OnWrite?.Invoke();
        }
    }
}

namespace XRL
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HasOptionFlagUpdate : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class OptionFlagUpdate : Attribute
    {
    }

    internal sealed class XRLGame
    {
        public string GameID;
        public long Turns;
    }

    internal static class The
    {
        public static XRLGame Game;
        public static XRL.World.GameObject Player;
    }

    internal static class MetricsManager
    {
        public static int ErrorCalls;

        public static void LogError(string message, Exception exception)
        {
            ErrorCalls++;
        }
    }
}

namespace XRL.UI
{
    internal static class Options
    {
        public static readonly Dictionary<string, string> Values =
            new Dictionary<string, string>(StringComparer.Ordinal);
        public static bool Throw;

        public static string GetOption(string id, string defaultValue)
        {
            if (Throw)
            {
                throw new InvalidOperationException("option read failed");
            }
            return Values.TryGetValue(id, out string value) ? value : defaultValue;
        }
    }
}

namespace XRL.Messages
{
    internal static class MessageQueue
    {
        public static readonly List<string> Lines = new List<string>();

        public static void AddPlayerMessage(string message)
        {
            Lines.Add(message);
        }
    }
}

namespace XRL.World
{
    internal sealed class Zone
    {
        public string ZoneID;
    }

    internal sealed class Cell
    {
        public Zone ParentZone;
    }

    internal sealed class GameObject
    {
        public string Blueprint;
        public bool Player;
        public bool SeenMessageProperty;
        public bool Important;
        public Cell CurrentCell;
        public XRL.World.Parts.Brain Brain;

        public bool IsPlayer()
        {
            return Player;
        }

        public bool HasProperty(string name)
        {
            return name == "SeenMessage" && SeenMessageProperty;
        }

        public bool IsImportant()
        {
            return Important;
        }
    }

    internal sealed class ObjectEnteringCellEvent
    {
        public GameObject Object;
    }

    internal class IComponent<T>
    {
        public static readonly List<string> PlayerMessages = new List<string>();

        public static void AddPlayerMessage(
            string message,
            string color,
            bool capitalize)
        {
            PlayerMessages.Add(message + "|" + (color ?? "<null>") + "|" + capitalize);
        }
    }
}

namespace XRL.World.Parts
{
    using XRL.World;

    internal sealed class Brain
    {
    }

    internal sealed class Physics
    {
        public GameObject ParentObject;

        public bool HandleEvent(ObjectEnteringCellEvent e)
        {
            return true;
        }
    }
}

namespace QudAutopilot
{
    internal static class AutopilotOption
    {
        public const string Enabled = "QudAutopilot_OptionEnabled";
        public const string HideRoutineWatervinePassBy =
            "QudAutopilot_OptionHideRoutineWatervinePassBy";
        public const string DeduplicateBlockedPathMessages =
            "QudAutopilot_OptionDeduplicateBlockedPathMessages";

        public static bool IsDebugLogging = true;
        public static bool IsUnityLogging;
        public static bool IsDeduplicateLogMessages = true;
        public static bool IsVerbose;
    }

    internal static class AutopilotPaths
    {
        public static string Root;

        public static string LogsDirectory => Path.Combine(Root, "logs");
        public static string LogFile => Path.Combine(LogsDirectory, "QudAutopilot.log");
        public static string ModDirectory => Path.Combine(Root, "mod");
        public static string ConfigDirectory => Path.Combine(Root, "config");
    }
}
