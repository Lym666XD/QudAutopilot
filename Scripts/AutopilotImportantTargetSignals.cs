using System;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Skills;

namespace QudAutopilot
{
    /// <summary>
    /// Shared, read-only vanilla signal resolution for markers, notes, and Zone Trade.
    /// This type must not allocate object IDs, require parts, initialize quest systems,
    /// write logs, or invoke display-name formatting.
    /// </summary>
    internal static class AutopilotImportantTargetSignals
    {
        public static AutopilotImportantTargetKind Resolve(GameObject obj, XRLGame game)
        {
            if (obj == null)
            {
                return AutopilotImportantTargetKind.None;
            }

            AutopilotImportantTargetKind result = ResolveQuest(obj, game);
            try
            {
                if (obj.IsPlayer())
                {
                    return AutopilotImportantTargetKind.None;
                }
                if (!obj.IsCreature)
                {
                    return result;
                }
            }
            catch
            {
                return result;
            }

            if (IsLegendary(obj))
            {
                result |= AutopilotImportantTargetKind.Legendary;
            }
            bool ritual = IsRitual(obj);
            if (ritual)
            {
                result |= AutopilotImportantTargetKind.Ritual;
            }
            if (IsMerchantIdentity(obj))
            {
                result |= AutopilotImportantTargetKind.Merchant;
            }
            if (IsRestocker(obj))
            {
                result |= AutopilotImportantTargetKind.Restocker;
            }
            IBaseSkillEntry entry;
            if (ritual && TryResolveTrainerSkill(obj, out entry))
            {
                result |= AutopilotImportantTargetKind.Trainer;
            }

            if ((result & AutopilotImportantTargetKind.Quest) != 0)
            {
                result &= ~AutopilotImportantTargetKind.QuestGiver;
            }
            return result;
        }

        public static bool IsMerchantIdentity(GameObject obj)
        {
            try
            {
                return obj != null
                    && obj.IsMerchant();
            }
            catch
            {
                return false;
            }
        }

        public static bool IsRestocker(GameObject obj)
        {
            try
            {
                return obj != null && obj.HasPart<GenericInventoryRestocker>();
            }
            catch
            {
                return false;
            }
        }

        public static bool IsRitual(GameObject obj)
        {
            try
            {
                return obj != null && obj.HasPart<GivesRep>();
            }
            catch
            {
                return false;
            }
        }

        public static bool TryResolveTrainerSkill(GameObject obj, out IBaseSkillEntry entry)
        {
            entry = null;
            try
            {
                if (!IsRitual(obj) || obj.HasProperty("WaterRitualNoSellSkill"))
                {
                    return false;
                }
                AutopilotImportantSignalCatalogSnapshot catalog;
                if (!AutopilotImportantSignalCatalog.TryGet(out catalog))
                {
                    return false;
                }

                string skill = obj.GetStringProperty("WaterRitual_Skill", null);
                if (skill == null)
                {
                    skill = obj.GetxTag("WaterRitual", "SellSkill", null);
                }
                if (skill == null)
                {
                    WaterRitualRecord record = obj.GetPart<WaterRitualRecord>();
                    string factionName = record == null ? null : record.faction;
                    if (string.IsNullOrEmpty(factionName))
                    {
                        factionName = obj.GetPrimaryFaction(Base: true);
                    }
                    Faction faction;
                    if (string.IsNullOrEmpty(factionName)
                        || !catalog.TryGetFaction(factionName, out faction))
                    {
                        return false;
                    }
                    skill = faction.UseAltBehavior(obj)
                        ? faction.WaterRitualAltSkill
                        : faction.WaterRitualSkill;
                }

                if (string.IsNullOrEmpty(skill))
                {
                    return false;
                }
                return catalog.TryGetSkill(skill, out entry)
                    && entry != null;
            }
            catch
            {
                entry = null;
                return false;
            }
        }

        public static AutopilotImportantTargetKind ResolveQuest(GameObject obj, XRLGame game)
        {
            if (obj == null || game == null)
            {
                return AutopilotImportantTargetKind.None;
            }

            AutopilotImportantTargetKind result = AutopilotImportantTargetKind.None;
            try
            {
                result |= ResolveQuestGiverState(game.GetQuestGiverState(obj));
            }
            catch
            {
            }

            try
            {
                if (obj.HasTagOrProperty("SlynthQuestGiver"))
                {
                    result |= AutopilotImportantTargetKind.QuestGiver;
                }
            }
            catch
            {
            }

            try
            {
                CompleteQuestOnTaken taken = obj.GetPart<CompleteQuestOnTaken>();
                if (taken != null && HasActiveQuestStep(game, taken.Quest, taken.QuestStep))
                {
                    result |= AutopilotImportantTargetKind.Quest;
                }
            }
            catch
            {
            }

            try
            {
                FinishQuestStepWhenSlain slain = obj.GetPart<FinishQuestStepWhenSlain>();
                if (slain != null && HasActiveQuestStep(game, slain.Quest, slain.Step))
                {
                    result |= AutopilotImportantTargetKind.Quest;
                }
            }
            catch
            {
            }

            try
            {
                QuestStepFinisher finisher = obj.GetPart<QuestStepFinisher>();
                if (finisher != null
                    && IsFinishedPrerequisite(game, finisher.IfFinishedQuestStep)
                    && HasActiveQuestStep(game, finisher.Quest, finisher.Step))
                {
                    result |= AutopilotImportantTargetKind.Quest;
                }
            }
            catch
            {
            }

            try
            {
                QuestStarter starter = obj.GetPart<QuestStarter>();
                if (starter != null
                    && !string.IsNullOrWhiteSpace(starter.Quest)
                    && IsFinishedPrerequisite(game, starter.IfFinishedQuestStep)
                    && !game.HasQuest(starter.Quest))
                {
                    result |= AutopilotImportantTargetKind.QuestGiver;
                }
            }
            catch
            {
            }

            if ((result & AutopilotImportantTargetKind.Quest) != 0)
            {
                result &= ~AutopilotImportantTargetKind.QuestGiver;
            }
            return result;
        }

        internal static AutopilotImportantTargetKind ResolveQuestGiverState(int state)
        {
            switch (state)
            {
                case 1:
                    return AutopilotImportantTargetKind.Quest;
                case 0:
                    return AutopilotImportantTargetKind.QuestGiver;
                default:
                    return AutopilotImportantTargetKind.None;
            }
        }

        internal static bool HasActiveQuestStep(XRLGame game, string questId, string stepList)
        {
            if (game == null
                || string.IsNullOrWhiteSpace(questId))
            {
                return false;
            }
            Quest quest;
            if (game.Quests == null
                || !game.Quests.TryGetValue(questId, out quest)
                || quest == null)
            {
                return false;
            }
            if (string.IsNullOrEmpty(stepList))
            {
                return false;
            }

            string[] steps = stepList.Split('~');
            for (int i = 0; i < steps.Length; i++)
            {
                string step = steps[i];
                QuestStep questStep;
                if (!string.IsNullOrEmpty(step)
                    && quest.StepsByID != null
                    && quest.StepsByID.TryGetValue(step, out questStep)
                    && questStep != null
                    && !questStep.Finished)
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsFinishedPrerequisite(
            XRLGame game,
            string prerequisiteStep)
        {
            if (string.IsNullOrEmpty(prerequisiteStep)) return true;
            try
            {
                return game != null && game.FinishedQuestStep(prerequisiteStep);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsLegendary(GameObject obj)
        {
            try
            {
                string role = obj.GetTag("Role", null);
                return string.Equals(role, "Hero", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

    }
}
