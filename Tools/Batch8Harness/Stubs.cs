namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type)
        {
        }

        public HarmonyPatch(Type type, string methodName)
        {
        }

        public HarmonyPatch(Type type, string methodName, Type[] argumentTypes)
        {
        }

        public HarmonyPatch(string methodName, Type[] argumentTypes)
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
}

namespace XRL
{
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
}

namespace XRL.Core
{
    internal sealed class XRLCore
    {
    }
}

namespace XRL.World
{
    internal sealed class Damage
    {
        public int Amount;
    }

    internal sealed class Event
    {
        private readonly Dictionary<string, object> Parameters = new Dictionary<string, object>();

        public object GetParameter(string name)
        {
            Parameters.TryGetValue(name, out object value);
            return value;
        }

        public void SetParameter(string name, object value)
        {
            Parameters[name] = value;
        }
    }

    internal sealed class Zone
    {
        public string ZoneID;
        public bool WorldMap;

        public bool IsWorldMap()
        {
            return WorldMap;
        }
    }

    internal sealed class Cell
    {
    }

    internal sealed class GameObject
    {
        public bool Player;
        public Zone CurrentZone;

        public bool IsPlayer()
        {
            return Player;
        }

        public void PassTurn()
        {
        }
    }

    internal sealed class ZoneManager
    {
        public Zone ActiveZone;

        public Zone SetActiveZone(Zone zone)
        {
            ActiveZone = zone;
            return zone;
        }
    }
}

namespace XRL.World.Parts
{
    using XRL.World;

    internal sealed class Physics
    {
        public GameObject ParentObject;

        public bool ProcessTakeDamage(Event e)
        {
            return true;
        }
    }
}

namespace XRL.World.Capabilities
{
    using XRL.World;

    internal static class AutoAct
    {
        public static string Setting { get; set; } = string.Empty;

        public static bool CheckHostileInterrupt(bool logSpot)
        {
            return false;
        }

        public static void Interrupt(
            string because,
            Cell indicateCell,
            GameObject indicateObject,
            bool isThreat)
        {
        }

        public static void Interrupt(
            GameObject becauseOf,
            bool showIndicator,
            bool isThreat)
        {
        }
    }
}

namespace QudAutopilot
{
    using XRL.World;

    internal static class AutopilotOption
    {
        public static bool IsAutoTidyAfterZoneOrRest;
    }

    internal static class AutopilotTidyPack
    {
        public static readonly List<string> Reasons = new List<string>();
        public static readonly List<GameObject> Actors = new List<GameObject>();

        public static void TryRunScheduled(GameObject actor, string reason)
        {
            Actors.Add(actor);
            Reasons.Add(reason);
        }
    }

    internal static class AutopilotRuntimeFailureBoundary
    {
        public static int Reports;

        public static void ReportOnce(
            ref string lastFailure,
            string context,
            Exception exception)
        {
            Reports++;
            lastFailure = exception == null ? context : exception.Message;
        }
    }
}
