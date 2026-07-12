using System;
using System.Collections.Generic;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string name, Type[] parameters) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPrefix : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class HarmonyPriority : Attribute
    {
        public HarmonyPriority(int priority) { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    internal sealed class HarmonyBefore : Attribute
    {
        public HarmonyBefore(params string[] owners) { }
    }

    internal static class Priority
    {
        public const int First = 800;
    }
}

namespace XRL
{
    using XRL.World;

    internal static class The
    {
        public static GameObject Player;
    }
}

namespace XRL.UI
{
    internal enum DialogResult
    {
        No,
        Yes
    }

    internal static class Options
    {
        public static bool SifrahReverseEngineer { get; set; }
    }

    internal static class Popup
    {
        public static DialogResult NextYesNo = DialogResult.Yes;
        public static Action BeforeYesNoReturn;
        public static int YesNoCalls;
        public static readonly List<string> Messages = new List<string>();
        public static readonly List<string> YesNoPrompts = new List<string>();

        public static void Reset()
        {
            NextYesNo = DialogResult.Yes;
            BeforeYesNoReturn = null;
            YesNoCalls = 0;
            Messages.Clear();
            YesNoPrompts.Clear();
        }

        public static DialogResult ShowYesNo(string message)
        {
            YesNoCalls++;
            YesNoPrompts.Add(message ?? string.Empty);
            BeforeYesNoReturn?.Invoke();
            return NextYesNo;
        }

        public static void Show(string message)
        {
            Messages.Add(message ?? string.Empty);
        }
    }
}

namespace XRL.World
{
    using XRL.World.Parts;
    using XRL.World.Parts.Mutation;

    internal sealed class InventoryActionRecord
    {
        public string Name;
        public string Display;
        public string Command;
        public bool ReturnToModernUI;
    }

    internal sealed class OwnerGetInventoryActionsEvent
    {
        public GameObject Actor;
        public GameObject Object;
        public readonly List<InventoryActionRecord> Actions = new List<InventoryActionRecord>();

        public void AddAction(
            string Name,
            string Display,
            string Command,
            string PreferToHighlight,
            char Key,
            bool FireOnActor,
            bool WorksAtDistance,
            bool WorksTelepathically,
            bool ReturnToModernUI)
        {
            Actions.Add(new InventoryActionRecord
            {
                Name = Name,
                Display = Display,
                Command = Command,
                ReturnToModernUI = ReturnToModernUI
            });
        }
    }

    internal sealed class InventoryActionEvent
    {
        public GameObject Actor;
        public GameObject Item;
        public GameObject ObjectTarget;
        public string Command;
    }

    internal sealed class CommandEvent
    {
        public GameObject Actor;
        public string Command;
    }

    internal sealed class GameObject
    {
        private readonly Dictionary<Type, object> _parts = new Dictionary<Type, object>();
        private readonly Dictionary<string, int> _ints = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _strings = new Dictionary<string, string>(StringComparer.Ordinal);

        public static Func<string, GameObject> SampleFactory;
        public static int SamplesCreated;

        public bool Player;
        public bool Valid = true;
        public bool Hidden;
        public bool UnderstoodValue = true;
        public bool UnderstoodThrows;
        public int UnderstoodCalls;
        public int EpistemicStatus = 2;
        public bool HasPsychometryAction = true;
        public bool InventoryActionThrows;
        public int InventoryActionChecks;
        public GameObject InInventory;
        public string Blueprint;
        public string DisplayNameOnlyDirect = "item";
        public string UnknownDisplayName = "weird artifact";
        public int MakeUnderstoodCalls;
        public bool MakeUnderstoodThrows;
        public int ObliterateCalls;
        public bool ObliterateThrows { get; set; }
        public int WorldSoundCalls;
        public int UiSoundCalls;

        public bool IsPlayer() => Player;

        public bool Understood()
        {
            UnderstoodCalls++;
            if (UnderstoodThrows) throw new InvalidOperationException("understood failure");
            return UnderstoodValue;
        }

        public int GetEpistemicStatus() => EpistemicStatus;

        public bool HasInventoryActionWithCommand(string command, GameObject actor = null)
        {
            InventoryActionChecks++;
            if (InventoryActionThrows) throw new InvalidOperationException("inventory action failure");
            return HasPsychometryAction;
        }

        public string GetDisplayName(
            int Cutoff,
            object Context,
            object AsPossessedBy,
            bool AsIfKnown,
            bool Single,
            bool NoConfusion,
            bool NoColor,
            bool Stripped)
        {
            return AsIfKnown ? DisplayNameOnlyDirect : UnknownDisplayName;
        }

        public T GetPart<T>() where T : class
        {
            return _parts.TryGetValue(typeof(T), out object value) ? (T)value : null;
        }

        public bool HasPart<T>() where T : class => GetPart<T>() != null;

        public GameObject AddPart<T>(T part) where T : class
        {
            _parts[typeof(T)] = part;
            Psychometry psychometry = part as Psychometry;
            if (psychometry != null) psychometry.ParentObject = this;
            return this;
        }

        public static bool Validate(ref GameObject item)
        {
            return item != null && item.Valid;
        }

        public static GameObject CreateSample(string blueprint)
        {
            SamplesCreated++;
            return SampleFactory == null ? null : SampleFactory(blueprint);
        }

        public void MakeUnderstood(bool silent)
        {
            MakeUnderstoodCalls++;
            if (MakeUnderstoodThrows) throw new InvalidOperationException("sample understanding failure");
            UnderstoodValue = true;
        }

        public void Obliterate(object reason, bool silent, object third)
        {
            ObliterateCalls++;
            if (ObliterateThrows) throw new InvalidOperationException("sample disposal failure");
            Valid = false;
        }

        public void PlayWorldSound(string sound, float volume)
        {
            WorldSoundCalls++;
        }

        public void PlayWorldOrUISound(string sound)
        {
            UiSoundCalls++;
        }

        public bool HandleEvent(OwnerGetInventoryActionsEvent e) => true;
        public bool HandleEvent(InventoryActionEvent e) => true;

        public int GetIntProperty(string key) => _ints.TryGetValue(key, out int value) ? value : 0;
        public void SetIntProperty(string key, int value) => _ints[key] = value;
        public void RemoveIntProperty(string key) => _ints.Remove(key);
        public bool HasIntProperty(string key) => _ints.ContainsKey(key);
        public string GetStringProperty(string key) => _strings.TryGetValue(key, out string value) ? value : null;
        public void SetStringProperty(string key, string value) => _strings[key] = value;
        public void RemoveStringProperty(string key) => _strings.Remove(key);
    }
}

namespace XRL.World.Parts
{
    using XRL.World;

    internal sealed class Inventory
    {
        public readonly List<GameObject> Objects = new List<GameObject>();

        public List<GameObject> GetObjects()
        {
            List<GameObject> result = new List<GameObject>();
            for (int i = 0; i < Objects.Count; i++)
            {
                GameObject item = Objects[i];
                if (item != null && !item.Hidden)
                {
                    result.Add(item);
                }
            }
            return result;
        }
    }

    internal sealed class TinkerItem
    {
        public string ActiveBlueprint { get; set; }
        public bool CanDisassemble = true;
    }

    internal sealed class Examiner
    {
        public int Complexity;
    }
}

namespace XRL.World.Parts.Skill
{
    internal sealed class Tinkering { }
}

namespace XRL.World.Parts.Mutation
{
    using XRL.World;

    internal sealed class Psychometry
    {
        public const string COMMAND_NAME = "CommandPsychometry";
        public const string MENU_COMMAND_NAME = "CommandPsychometryMenu";

        public GameObject ParentObject;
        public readonly List<string> LearnedBlueprints = new List<string>();
        public int LearnableComplexity = 10;
        public int ActivateCalls;
        public GameObject LastActivateSubject;
        public bool ActivateResult = true;
        public bool ActivateThrows { get; set; }
        public Action<GameObject> OnActivate;

        public bool Activate(GameObject subject)
        {
            ActivateCalls++;
            LastActivateSubject = subject;
            OnActivate?.Invoke(subject);
            if (ActivateThrows) throw new InvalidOperationException("activate failure");
            return ActivateResult;
        }

        public int GetLearnableComplexity() => LearnableComplexity;
        public bool HandleEvent(CommandEvent e) => true;
    }
}

namespace XRL.World.Tinkering
{
    internal sealed class TinkerData
    {
        public static readonly List<TinkerData> TinkerRecipes = new List<TinkerData>();
        public static readonly List<TinkerData> KnownRecipes = new List<TinkerData>();

        public string Blueprint;
        public string DisplayName;
    }
}

namespace QudAutopilot
{
    using XRL.World;

    internal enum AutopilotFeature
    {
        LocalWiki,
        Psychometry
    }

    internal sealed class AutopilotAutomationSettingsFile
    {
        public AutopilotInfoAutomationSettings Info = new AutopilotInfoAutomationSettings();
        public AutopilotEquipmentAutomationSettings Equipment = new AutopilotEquipmentAutomationSettings();
    }

    internal sealed class AutopilotInfoAutomationSettings
    {
        public bool LocalWikiItemAction = true;
        public bool LocalWikiAllowUnidentified;
    }

    internal sealed class AutopilotEquipmentAutomationSettings
    {
        public bool MassPsychometryPrompt = true;
    }

    internal static class AutopilotFeatureGate
    {
        public static bool CanRunValue = true;
        public static bool Throw;

        public static bool CanRun(AutopilotFeature feature, GameObject actor, bool enabled = true)
        {
            if (Throw) throw new InvalidOperationException("feature gate failure");
            return CanRunValue && actor != null && actor.IsPlayer() && enabled;
        }
    }

    internal static class AutopilotAutomationSettings
    {
        public static bool CacheAvailable = true;
        public static AutopilotAutomationSettingsFile Settings = new AutopilotAutomationSettingsFile();
        public static int CachedReads;

        public static bool TryGetCachedValidated(out AutopilotAutomationSettingsFile settings)
        {
            CachedReads++;
            settings = CacheAvailable ? Settings : null;
            return CacheAvailable;
        }
    }

    internal static class AutopilotBootstrap
    {
        public static int Calls;
        public static void EnsureInitialized(string reason) => Calls++;
    }

    internal static class AutopilotBlueprintPanel
    {
        public static int ShowCalls;
        public static GameObject LastActor;
        public static GameObject LastTarget;

        public static void Show(GameObject actor, GameObject target)
        {
            ShowCalls++;
            LastActor = actor;
            LastTarget = target;
        }
    }

    internal static class AutopilotLog
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Warn(string message) => Lines.Add("WARN:" + message);
        public static void Info(string message, bool force = false) => Lines.Add("INFO:" + message);
        public static void Error(string message, Exception exception = null) =>
            Lines.Add("ERROR:" + message + (exception == null ? string.Empty : ":" + exception.Message));
    }

    internal static class AutopilotRuntimeFailureBoundary
    {
        public static int Reports;
        public static void ReportOnce(ref string lastFailure, string context, Exception exception)
        {
            Reports++;
            lastFailure = exception == null ? "unknown" : exception.Message;
        }
    }

    internal static class AutopilotItemFacts
    {
        public static int KnownNameCalls;
        public static string GetCleanDisplayName(GameObject item)
        {
            KnownNameCalls++;
            return item == null ? "<missing>" : item.DisplayNameOnlyDirect;
        }
    }
}
