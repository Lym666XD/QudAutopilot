using System;
using System.Collections.Generic;
using XRL;
using XRL.World;
using XRL.World.Skills;

namespace QudAutopilot
{
    internal sealed class AutopilotImportantSignalCatalogSnapshot
    {
        private readonly Dictionary<string, Faction> _factions;
        private readonly Dictionary<string, IBaseSkillEntry> _skills;

        internal AutopilotImportantSignalCatalogSnapshot(
            Dictionary<string, Faction> factions,
            Dictionary<string, IBaseSkillEntry> skills)
        {
            _factions = factions;
            _skills = skills;
        }

        public bool TryGetFaction(string key, out Faction faction)
        {
            faction = null;
            return key != null && _factions.TryGetValue(key, out faction);
        }

        public bool TryGetSkill(string rawKey, out IBaseSkillEntry entry)
        {
            entry = null;
            return rawKey != null && _skills.TryGetValue(rawKey, out entry);
        }
    }

    [HasGameBasedStaticCache]
    [HasModSensitiveStaticCache]
    internal static class AutopilotImportantSignalCatalog
    {
        private static readonly object Gate = new object();

        [GameBasedStaticCache(false)]
        [ModSensitiveStaticCache(false)]
        private static AutopilotImportantSignalCatalogSnapshot _snapshot;

        public static bool TryGet(out AutopilotImportantSignalCatalogSnapshot snapshot)
        {
            lock (Gate)
            {
                snapshot = _snapshot;
                return snapshot != null;
            }
        }

        /// <summary>
        /// Explicit non-display initialization boundary. Vanilla factions and skills are lazy
        /// XML catalogs; build complete local dictionaries before publishing one generation.
        /// </summary>
        public static bool TryLoad(out string error)
        {
            lock (Gate)
            {
                if (_snapshot != null)
                {
                    error = null;
                    return true;
                }
            }

            try
            {
                Dictionary<string, IBaseSkillEntry> skills =
                    new Dictionary<string, IBaseSkillEntry>(StringComparer.Ordinal);
                SkillFactory factory = SkillFactory.Factory;
                if (factory == null || factory.EntriesByClass == null)
                {
                    throw new InvalidOperationException("Vanilla skill catalog is unavailable.");
                }
                foreach (KeyValuePair<string, List<IBaseSkillEntry>> pair in factory.EntriesByClass)
                {
                    if (!string.IsNullOrEmpty(pair.Key)
                        && pair.Value != null
                        && pair.Value.Count > 0
                        && pair.Value[0] != null)
                    {
                        skills[pair.Key] = pair.Value[0];
                    }
                }

                Dictionary<string, Faction> factions =
                    new Dictionary<string, Faction>(StringComparer.Ordinal);
                List<string> factionNames = Factions.GetFactionNames();
                if (factionNames == null)
                {
                    throw new InvalidOperationException("Vanilla faction catalog is unavailable.");
                }
                for (int i = 0; i < factionNames.Count; i++)
                {
                    string name = factionNames[i];
                    Faction faction = string.IsNullOrEmpty(name) ? null : Factions.GetIfExists(name);
                    if (faction != null)
                    {
                        factions[name] = faction;
                    }
                }

                // Do not publish a superficially successful but unusable generation.
                // Both vanilla registries are expected to contain entries in every playable
                // game; an empty snapshot is most likely an early-lifecycle or load failure and
                // must remain retryable from the next safe player-turn boundary.
                if (skills.Count == 0)
                {
                    throw new InvalidOperationException("Vanilla skill catalog contained no usable entries.");
                }
                if (factions.Count == 0)
                {
                    throw new InvalidOperationException("Vanilla faction catalog contained no usable entries.");
                }

                AutopilotImportantSignalCatalogSnapshot published =
                    new AutopilotImportantSignalCatalogSnapshot(factions, skills);
                lock (Gate)
                {
                    _snapshot = published;
                }
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
