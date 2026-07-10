using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;
using XRL.World.Parts.Skill;
using XRL.World.Tinkering;

namespace QudAutopilot
{
    internal sealed class AutopilotPsychometryReport
    {
        public readonly List<string> Candidates = new List<string>();
        public readonly List<string> Learned = new List<string>();
        public readonly List<string> TooComplex = new List<string>();
        public readonly List<string> Skipped = new List<string>();
        public string BlockReason;

        public string Summary
        {
            get
            {
                if (!string.IsNullOrEmpty(BlockReason))
                {
                    return "Blocked: " + BlockReason;
                }
                return Candidates.Count + " candidate(s), " + Learned.Count + " learned, " + TooComplex.Count + " too complex, " + Skipped.Count + " skipped.";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Mass psychometry");
            builder.AppendLine("Summary: " + Summary);
            AppendSection(builder, "Candidates", Candidates);
            AppendSection(builder, "Learned", Learned);
            AppendSection(builder, "Too complex", TooComplex);
            AppendSection(builder, "Skipped", Skipped);
            return builder.ToString();
        }

        private static void AppendSection(StringBuilder builder, string title, List<string> lines)
        {
            builder.AppendLine();
            builder.AppendLine(title + ": " + lines.Count);
            for (int i = 0; i < lines.Count; i++)
            {
                builder.AppendLine("- " + lines[i]);
            }
        }
    }

    internal static class AutopilotPsychometry
    {
        public static AutopilotPsychometryReport Preview(GameObject actor)
        {
            AutopilotPsychometryReport report = new AutopilotPsychometryReport();
            Psychometry psychometry = GetPsychometry(actor, report);
            if (psychometry == null)
            {
                return report;
            }

            List<GameObject> candidates = CollectCandidates(actor, report);
            int learnableComplexity = psychometry.GetLearnableComplexity();
            for (int i = 0; i < candidates.Count; i++)
            {
                AddCandidateLine(candidates[i], psychometry, learnableComplexity, report);
            }

            return report;
        }

        public static AutopilotPsychometryReport Run(GameObject actor)
        {
            AutopilotPsychometryReport report = new AutopilotPsychometryReport();
            Psychometry psychometry = GetPsychometry(actor, report);
            if (psychometry == null)
            {
                return report;
            }

            List<GameObject> candidates = CollectCandidates(actor, report);
            int learnableComplexity = psychometry.GetLearnableComplexity();
            if (candidates.Count == 0)
            {
                return report;
            }

            try
            {
                actor.PlayWorldSound("Sounds/Abilities/sfx_ability_mutation_psychometry_activate", 0.5f);
                actor.PlayWorldOrUISound("sfx_characterMod_tinkerSchematic_learn");
            }
            catch
            {
                // Sounds are cosmetic; learning should still proceed if sound playback fails.
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                Learn(candidates[i], psychometry, learnableComplexity, report);
            }

            return report;
        }

        private static Psychometry GetPsychometry(GameObject actor, AutopilotPsychometryReport report)
        {
            if (actor == null)
            {
                report.BlockReason = "no actor";
                return null;
            }

            if (!actor.HasPart<Tinkering>())
            {
                report.BlockReason = "Tinkering skill is required for psychometry learning.";
                return null;
            }

            Psychometry psychometry = actor.GetPart<Psychometry>();
            if (psychometry == null)
            {
                report.BlockReason = "Psychometry mutation/part not found on actor.";
                return null;
            }

            return psychometry;
        }

        private static List<GameObject> CollectCandidates(GameObject actor, AutopilotPsychometryReport report)
        {
            List<GameObject> candidates = new List<GameObject>();
            HashSet<string> seenBlueprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null)
            {
                report.BlockReason = "inventory not found";
                return candidates;
            }

            List<GameObject> objects = inventory.GetObjects();
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject item = objects[i];
                if (item == null)
                {
                    continue;
                }

                if (!item.HasInventoryActionWithCommand(Psychometry.COMMAND_NAME))
                {
                    continue;
                }

                if (item.GetEpistemicStatus() != 2)
                {
                    report.Skipped.Add(AutopilotItemFacts.GetCleanDisplayName(item) + " [not identified/understood enough]");
                    continue;
                }

                string blueprint = GetLearnedBlueprint(item);
                if (string.IsNullOrEmpty(blueprint))
                {
                    report.Skipped.Add(AutopilotItemFacts.GetCleanDisplayName(item) + " [no learned blueprint]");
                    continue;
                }

                if (!seenBlueprints.Add(blueprint))
                {
                    report.Skipped.Add(AutopilotItemFacts.GetCleanDisplayName(item) + " [duplicate blueprint " + blueprint + "]");
                    continue;
                }

                candidates.Add(item);
            }

            return candidates;
        }

        private static void AddCandidateLine(GameObject item, Psychometry psychometry, int learnableComplexity, AutopilotPsychometryReport report)
        {
            string blueprint = GetLearnedBlueprint(item);
            int complexity = GetComplexity(item);
            if (complexity > learnableComplexity)
            {
                string line = Describe(item, blueprint, complexity, learnableComplexity, "too complex");
                report.Candidates.Add(line);
                report.TooComplex.Add(line);
                return;
            }

            if (AlreadyKnown(psychometry, blueprint))
            {
                string line = Describe(item, blueprint, complexity, learnableComplexity, "already known");
                report.Candidates.Add(line);
                report.Skipped.Add(line);
                return;
            }

            report.Candidates.Add(Describe(item, blueprint, complexity, learnableComplexity, "learnable"));
        }

        private static void Learn(GameObject item, Psychometry psychometry, int learnableComplexity, AutopilotPsychometryReport report)
        {
            string blueprint = GetLearnedBlueprint(item);
            int complexity = GetComplexity(item);
            string description = Describe(item, blueprint, complexity, learnableComplexity, "learn");
            report.Candidates.Add(description);

            if (complexity > learnableComplexity)
            {
                report.TooComplex.Add(description);
                return;
            }

            if (AlreadyKnown(psychometry, blueprint))
            {
                report.Skipped.Add(Describe(item, blueprint, complexity, learnableComplexity, "already known"));
                return;
            }

            if (!psychometry.LearnedBlueprints.Contains(blueprint))
            {
                psychometry.LearnedBlueprints.Add(blueprint);
            }

            bool learnedRecipe = false;
            for (int i = 0; i < TinkerData.TinkerRecipes.Count; i++)
            {
                TinkerData data = TinkerData.TinkerRecipes[i];
                if (data == null || !string.Equals(data.Blueprint, blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!TinkerData.KnownRecipes.Contains(data))
                {
                    GameObject sample = GameObject.CreateSample(data.Blueprint);
                    try
                    {
                        sample.MakeUnderstood(false);
                        data.DisplayName = sample.DisplayNameOnlyDirect;
                        TinkerData.KnownRecipes.Add(data);
                    }
                    finally
                    {
                        sample.Obliterate(null, false, null);
                    }
                }

                learnedRecipe = true;
            }

            if (learnedRecipe)
            {
                report.Learned.Add(Describe(item, blueprint, complexity, learnableComplexity, "learned"));
            }
            else
            {
                report.Skipped.Add(Describe(item, blueprint, complexity, learnableComplexity, "no matching tinker recipe"));
            }
        }

        private static bool AlreadyKnown(Psychometry psychometry, string blueprint)
        {
            if (psychometry.LearnedBlueprints.Contains(blueprint))
            {
                return true;
            }

            for (int i = 0; i < TinkerData.KnownRecipes.Count; i++)
            {
                TinkerData data = TinkerData.KnownRecipes[i];
                if (data != null && string.Equals(data.Blueprint, blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetLearnedBlueprint(GameObject item)
        {
            TinkerItem tinker = item.GetPart<TinkerItem>();
            if (tinker != null && !string.IsNullOrEmpty(tinker.ActiveBlueprint))
            {
                return tinker.ActiveBlueprint;
            }
            return item.Blueprint ?? string.Empty;
        }

        private static int GetComplexity(GameObject item)
        {
            Examiner examiner = item.GetPart<Examiner>();
            return examiner == null ? 0 : examiner.Complexity;
        }

        private static string Describe(GameObject item, string blueprint, int complexity, int learnableComplexity, string status)
        {
            return AutopilotItemFacts.GetCleanDisplayName(item)
                + " [" + status
                + ", blueprint=" + blueprint
                + ", complexity=" + complexity + "/" + learnableComplexity
                + "]";
        }
    }

    [HarmonyPatch(typeof(Psychometry), nameof(Psychometry.HandleEvent), new Type[] { typeof(CommandEvent) })]
    internal static class AutopilotPsychometryAbilityPatch
    {
        public static void Prefix(CommandEvent E, Psychometry __instance)
        {
            if (E == null
                || __instance == null
                || !AutopilotOption.IsEnabled
                || !AutopilotOption.IsPsychometryModule
                || !string.Equals(E.Command, Psychometry.MENU_COMMAND_NAME, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            GameObject actor = __instance.ParentObject ?? E.Actor;
            AutopilotBootstrap.EnsureInitialized("mass psychometry ability");
            AutopilotPsychometryReport preview = AutopilotPsychometry.Preview(actor);
            if (!string.IsNullOrEmpty(preview.BlockReason))
            {
                Popup.Show(preview.BlockReason);
                E.Command = "QudAutopilot_PsychometryMenuResolved";
                return;
            }

            if (preview.Candidates.Count == 0)
            {
                Popup.Show("You don't have any artifacts to perform mass psychometry on.");
                E.Command = "QudAutopilot_PsychometryMenuResolved";
                return;
            }

            if (Popup.ShowYesNo("Perform mass psychometry on " + preview.Candidates.Count + " artifact" + (preview.Candidates.Count == 1 ? string.Empty : "s") + "?") == DialogResult.Yes)
            {
                AutopilotPsychometryReport report = AutopilotPsychometry.Run(actor);
                AutopilotLog.Info(report.ToLogText());
                Popup.Show("Qud Autopilot mass psychometry: " + report.Summary + "\n\nDetails were written to the log.");
            }

            E.Command = "QudAutopilot_PsychometryMenuResolved";
        }
    }
}
