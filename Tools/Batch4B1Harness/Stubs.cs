using System;
using System.Collections.Generic;
using System.IO;

namespace XRL
{
    public static class DataManager
    {
        public static string LocalRoot;

        public static string LocalPath(string relative)
        {
            if (string.IsNullOrEmpty(LocalRoot))
            {
                throw new InvalidOperationException("Test Local root is unavailable.");
            }
            return System.IO.Path.Combine(LocalRoot, relative ?? string.Empty);
        }
    }

    public sealed class ModInfo
    {
        public string Path;
    }

    public static class ModManager
    {
        public static string ModRoot;

        public static ModInfo GetMod(string id)
        {
            return string.IsNullOrEmpty(ModRoot) ? null : new ModInfo { Path = ModRoot };
        }
    }
}

namespace XRL.Core
{
    public sealed class XRLGame
    {
        public string GameID;
    }
}

namespace XRL.World
{
    public static class The
    {
        public static XRL.Core.XRLGame Game;
    }

    public class GameObject
    {
        public int CarriedWeight;
        public int MaxCarriedWeight = 100;
        public GameObject InInventory;
        public string Blueprint;

        public bool HasTagOrProperty(string name)
        {
            return false;
        }

        public int GetCarriedWeight()
        {
            return CarriedWeight;
        }

        public int GetMaxCarriedWeight()
        {
            return MaxCarriedWeight;
        }

        public static bool Validate(GameObject obj)
        {
            return obj != null;
        }
    }
}

namespace XRL.World.Tinkering
{
    public static class TinkeringHelpers
    {
        public static bool ConsiderStandardScrap(XRL.World.GameObject item)
        {
            return item != null && item.HasTagOrProperty("Scrap");
        }
    }
}

namespace XRL.Messages
{
    public static class MessageQueue
    {
        public static readonly List<string> Messages = new List<string>();

        public static void AddPlayerMessage(string message)
        {
            lock (Messages)
            {
                Messages.Add(message ?? string.Empty);
            }
        }
    }
}

namespace XRL.UI
{
    public enum DialogResult
    {
        No,
        Yes
    }

    public static class Popup
    {
        public static readonly List<string> Messages = new List<string>();

        public static string AskString(
            string prompt,
            string Default = "",
            int MaxLength = 80,
            bool ReturnNullForEscape = false)
        {
            return ReturnNullForEscape ? null : Default;
        }

        public static int PickOption(string Title, string Intro, string[] Options)
        {
            return Options == null ? -1 : Options.Length - 1;
        }

        public static void Show(string message)
        {
            lock (Messages)
            {
                Messages.Add(message ?? string.Empty);
            }
        }

        public static DialogResult ShowYesNo(string message)
        {
            return DialogResult.No;
        }
    }
}

namespace UnityEngine
{
    public static class Debug
    {
        public static readonly List<string> Lines = new List<string>();

        public static void Log(object value)
        {
            Add(value);
        }

        public static void LogWarning(object value)
        {
            Add(value);
        }

        public static void LogError(object value)
        {
            Add(value);
        }

        private static void Add(object value)
        {
            lock (Lines)
            {
                Lines.Add(value == null ? string.Empty : value.ToString());
            }
        }
    }
}

namespace QudAutopilot
{
    internal static class AutopilotTidyScheduler
    {
        public static void OnAutoToggleChanged(bool enabled)
        {
        }
    }

    internal static class AutopilotConfigMigration
    {
        public static bool CanInitializeDefault(string path)
        {
            return true;
        }

        public static bool CanWriteActiveFile(string path)
        {
            return true;
        }
    }

    internal static class AutopilotProfile
    {
        public static bool TryGetActiveName(out string profileName, out string error)
        {
            profileName = "default";
            error = null;
            return true;
        }
    }

    internal static class AutopilotDisassemble
    {
        public static bool IsSafeDisassembleCandidate(
            XRL.World.GameObject actor,
            XRL.World.GameObject item,
            out string reason)
        {
            reason = string.Empty;
            return actor != null && item != null;
        }
    }

    internal static class AutopilotOption
    {
        public static bool IsDebugLogging { get; set; } = true;
        public static bool IsUnityLogging { get; set; } = false;
        public static bool IsDeduplicateLogMessages { get; set; } = false;
        public static bool IsVerbose { get; set; } = false;
        public static bool IsSafeMode { get; set; } = false;
    }

    internal enum AutopilotFeature
    {
        GameplayCommand,
        AutoCharge,
        TidyPack,
        Autoget
    }

    internal static class AutopilotFeatureGate
    {
        public static int Calls;
        public static bool Result = true;

        public static bool CanRun(
            AutopilotFeature feature,
            XRL.World.GameObject actor,
            bool featureEnabled = true)
        {
            Calls++;
            return Result && actor != null && featureEnabled;
        }
    }

    internal sealed class AutopilotSafetyReport
    {
        public bool Safe;
        public string Summary;
    }

    internal static class AutopilotSafety
    {
        public static int Calls;
        public static bool Result = true;

        public static AutopilotSafetyReport Assess(XRL.World.GameObject actor)
        {
            Calls++;
            return new AutopilotSafetyReport
            {
                Safe = Result,
                Summary = Result ? "safe" : "unsafe"
            };
        }
    }

    internal sealed class AutopilotItemRule
    {
        public string Id;
        public int MinTier = -1;
        public int MaxTier = -1;
        public int MaxHighestBitTier = -1;
        public readonly List<string> BlueprintEquals = new List<string>();
        public readonly List<string> PartsAny = new List<string>();
        public readonly List<char> BitsAny = new List<char>();
    }

    internal sealed class AutopilotRuleFile
    {
        public int Version { get; set; }
        public bool Enabled { get; set; } = true;
        public List<AutopilotRuleDefinition> Rules { get; set; } = new List<AutopilotRuleDefinition>();
    }

    internal sealed class AutopilotRuleDefinition
    {
        public string Id { get; set; } = "unnamed";
        public bool Enabled { get; set; } = true;
        public string Action { get; set; }
        public List<string> Profiles { get; set; } = new List<string>();
        public AutopilotRuleMatch Match { get; set; } = new AutopilotRuleMatch();
        public List<string> RequireBitsAny { get; set; } = new List<string>();
        public List<string> RequireBitsAll { get; set; } = new List<string>();
    }

    internal sealed class AutopilotRuleMatch
    {
        public List<string> BlueprintEquals { get; set; } = new List<string>();
        public List<string> BlueprintContains { get; set; } = new List<string>();
        public List<string> BlueprintFuzzy { get; set; } = new List<string>();
        public List<string> NameContains { get; set; } = new List<string>();
        public List<string> NameFuzzy { get; set; } = new List<string>();
        public List<string> TextFuzzy { get; set; } = new List<string>();
        public List<string> PartsAny { get; set; } = new List<string>();
        public List<string> TagsOrPropertiesAny { get; set; } = new List<string>();
        public List<string> BitsAny { get; set; } = new List<string>();
        public List<string> BitsAll { get; set; } = new List<string>();
        public int? MinTier { get; set; }
        public int? MaxTier { get; set; }
        public int? MaxHighestBitTier { get; set; }
        public int? FuzzyMaxDistance { get; set; }
    }
}
