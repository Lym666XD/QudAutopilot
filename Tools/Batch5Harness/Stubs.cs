using System;
using System.Collections.Generic;

namespace XRL
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HasGameBasedStaticCacheAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HasModSensitiveStaticCacheAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Field)]
    internal sealed class GameBasedStaticCacheAttribute : Attribute
    {
        public GameBasedStaticCacheAttribute(bool initialize) { }
    }
    [AttributeUsage(AttributeTargets.Field)]
    internal sealed class ModSensitiveStaticCacheAttribute : Attribute
    {
        public ModSensitiveStaticCacheAttribute(bool initialize) { }
    }

    internal interface IBaseSkillEntry
    {
    }
}

namespace XRL.Core
{
    using XRL.World;

    internal sealed class XRLGame
    {
        public readonly HashSet<string> ActiveQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> FinishedQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> FinishedSteps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Quest> Quests =
            new Dictionary<string, Quest>(StringComparer.OrdinalIgnoreCase);

        public int GetQuestGiverState(GameObject obj) => obj == null ? -1 : obj.QuestGiverState;
        public bool HasQuest(string id) => ActiveQuests.Contains(id) || FinishedQuests.Contains(id);
        public bool HasUnfinishedQuest(string id) => ActiveQuests.Contains(id);
        public bool HasFinishedQuestStep(string quest, string step) => FinishedSteps.Contains(quest + "\n" + step);
        public bool FinishedQuestStep(string questStep)
        {
            string[] parts = (questStep ?? string.Empty).Split('~');
            return parts.Length == 2 && HasFinishedQuestStep(parts[0], parts[1]);
        }
    }
}

namespace XRL.World
{
    internal sealed class GameObject
    {
        private readonly Dictionary<Type, object> _parts = new Dictionary<Type, object>();
        public readonly HashSet<string> Signals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> Strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public bool IsCreature { get; set; }
        public bool Player { get; set; }
        public bool Merchant { get; set; }
        public bool AltBehavior { get; set; }
        public int QuestGiverState { get; set; } = -1;
        public string Blueprint { get; set; }
        public string PrimaryFaction { get; set; }

        public bool IsPlayer() => Player;
        public bool IsMerchant() => Merchant || HasPart<XRL.World.Parts.GenericInventoryRestocker>();
        public bool HasProperty(string name) => Signals.Contains("property:" + name);
        public bool HasTagOrProperty(string name) => Signals.Contains(name);
        public string GetStringProperty(string name, string fallback) =>
            Strings.TryGetValue(name, out string value) ? value : fallback;
        public string GetxTag(string tag, string attribute, string fallback) =>
            Strings.TryGetValue(tag + "/" + attribute, out string value) ? value : fallback;
        public string GetPrimaryFaction(bool Base = false) => PrimaryFaction;
        public string GetTag(string name, string fallback) =>
            Strings.TryGetValue("tag:" + name, out string value) ? value : fallback;
        public bool HasPart<T>() where T : class => GetPart<T>() != null;
        public T GetPart<T>() where T : class =>
            _parts.TryGetValue(typeof(T), out object part) ? (T)part : null;
        public GameObject AddPart<T>(T part) where T : class
        {
            _parts[typeof(T)] = part;
            return this;
        }
    }

    internal sealed class Faction
    {
        public string WaterRitualSkill;
        public string WaterRitualAltSkill;
        public bool UseAltBehavior(GameObject obj) => obj != null && obj.AltBehavior;
    }

    internal sealed class Quest
    {
        public readonly Dictionary<string, QuestStep> StepsByID =
            new Dictionary<string, QuestStep>(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed class QuestStep
    {
        public bool Finished { get; set; }
    }

    internal static class Factions
    {
        public static readonly Dictionary<string, Faction> Entries =
            new Dictionary<string, Faction>(StringComparer.OrdinalIgnoreCase);
        public static Faction GetIfExists(string name) =>
            name != null && Entries.TryGetValue(name, out Faction value) ? value : null;
        public static List<string> GetFactionNames() => new List<string>(Entries.Keys);
    }
}

namespace XRL.World.Parts
{
    internal sealed class GenericInventoryRestocker { }
    internal sealed class GivesRep { }
    internal sealed class WaterRitualRecord { public string faction { get; set; } }
    internal sealed class CompleteQuestOnTaken { public string Quest { get; set; } public string QuestStep { get; set; } }
    internal sealed class FinishQuestStepWhenSlain { public string Quest { get; set; } public string Step { get; set; } }
    internal sealed class QuestStepFinisher
    {
        public string Quest { get; set; }
        public string Step { get; set; }
        public string IfFinishedQuestStep { get; set; }
    }
    internal sealed class QuestStarter { public string Quest { get; set; } public string IfFinishedQuestStep { get; set; } }
}

namespace XRL.World.Skills
{
    using XRL;

    internal sealed class StubSkillEntry : IBaseSkillEntry
    {
    }

    internal sealed class SkillFactory
    {
        public static readonly SkillFactory Factory = new SkillFactory();
        public readonly HashSet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, List<IBaseSkillEntry>> EntriesByClass =
            new Dictionary<string, List<IBaseSkillEntry>>(StringComparer.Ordinal);

        public void Register(string id)
        {
            Known.Add(id);
            EntriesByClass[id] = new List<IBaseSkillEntry> { new StubSkillEntry() };
        }

        public bool TryGetFirstEntry(string id, out IBaseSkillEntry entry)
        {
            entry = Known.Contains(id) ? new StubSkillEntry() : null;
            return entry != null;
        }
    }
}

namespace QudAutopilot
{
    [Flags]
    internal enum AutopilotImportantTargetKind
    {
        None = 0,
        Legendary = 1,
        Ritual = 2,
        Merchant = 4,
        Quest = 8,
        Trainer = 16,
        Restocker = 32,
        QuestGiver = 64
    }
}
