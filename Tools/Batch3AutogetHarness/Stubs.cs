using System;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string methodName, Type[] argumentTypes)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPostfix : Attribute
    {
    }
}

namespace XRL.World
{
    internal sealed class GameObject
    {
        public string Name;

        public bool HandleEvent(AutoexploreObjectEvent E)
        {
            return true;
        }
    }

    internal sealed class AutoexploreObjectEvent
    {
        public GameObject Actor;
        public GameObject Item;
        public string Command;
        public bool AllowRetry;
    }
}

namespace QudAutopilot
{
    using XRL.World;

    internal delegate bool AdjustHandler(
        GameObject actor,
        GameObject item,
        ref string command,
        ref bool allowRetry);

    internal static class AutopilotAutoget
    {
        public static int Calls;
        public static GameObject LastActor;
        public static GameObject LastItem;
        public static string LastCommand;
        public static bool LastAllowRetry;
        public static AdjustHandler Handler;

        public static void Reset()
        {
            Calls = 0;
            LastActor = null;
            LastItem = null;
            LastCommand = null;
            LastAllowRetry = false;
            Handler = null;
        }

        internal static bool TryAdjustAutoexploreCommand(
            GameObject actor,
            GameObject item,
            ref string command,
            ref bool allowRetry)
        {
            Calls++;
            LastActor = actor;
            LastItem = item;
            LastCommand = command;
            LastAllowRetry = allowRetry;
            return Handler != null && Handler(actor, item, ref command, ref allowRetry);
        }
    }
}
