using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using XRL;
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
        public string StopReason;
        public bool PossiblePartial;

        public string Summary
        {
            get
            {
                if (!string.IsNullOrEmpty(BlockReason))
                {
                    return "Blocked: " + BlockReason;
                }
                string summary = Candidates.Count + " candidate(s), "
                    + Learned.Count + " learned, "
                    + TooComplex.Count + " too complex, "
                    + Skipped.Count + " skipped";
                if (!string.IsNullOrEmpty(StopReason))
                {
                    summary += "; stopped: " + StopReason;
                }
                if (PossiblePartial)
                {
                    summary += "; possible partial vanilla state";
                }
                return summary + ".";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Mass psychometry");
            builder.AppendLine("Summary: " + Summary);
            builder.AppendLine("Activation: one vanilla Psychometry.Activate gate for the first live candidate; no invented energy or cooldown.");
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
        // Options.SifrahReverseEngineer exists up to 2.0.211. The 2.0.213 (Diaspora)
        // build has no Sifrah games at all, so a missing option means "off".
        // compat-optional
        private static readonly System.Reflection.PropertyInfo SifrahReverseEngineerProperty =
            AccessTools.Property(typeof(Options), "SifrahReverseEngineer");
        // compat-optional
        private static readonly System.Reflection.FieldInfo SifrahReverseEngineerField =
            SifrahReverseEngineerProperty == null ? AccessTools.Field(typeof(Options), "SifrahReverseEngineer") : null;

        private static bool IsReverseEngineerSifrahEnabled()
        {
            object value = SifrahReverseEngineerProperty != null
                ? SifrahReverseEngineerProperty.GetValue(null, null)
                : SifrahReverseEngineerField?.GetValue(null);
            return value is bool enabled && enabled;
        }

        private sealed class Candidate
        {
            public GameObject Item;
            public string Blueprint;
            public TinkerData Recipe;
            public int Complexity;
        }

        private sealed class Plan
        {
            public GameObject Actor;
            public Psychometry Psychometry;
            public Inventory Inventory;
            public readonly List<Candidate> Candidates = new List<Candidate>();
            public readonly AutopilotPsychometryReport Report = new AutopilotPsychometryReport();
        }

        public static void HandleAbilityInvocation(GameObject actor, Psychometry psychometry)
        {
            Plan preflight = BuildPlan(actor, psychometry);
            if (!string.IsNullOrEmpty(preflight.Report.BlockReason))
            {
                Popup.Show(preflight.Report.BlockReason);
                return;
            }
            if (preflight.Candidates.Count == 0)
            {
                Popup.Show("You don't have any currently learnable identified artifacts for mass psychometry.");
                return;
            }

            if (Popup.ShowYesNo(
                "Perform mass psychometry on " + preflight.Candidates.Count + " artifact"
                + (preflight.Candidates.Count == 1 ? string.Empty : "s") + "?")
                != DialogResult.Yes)
            {
                return;
            }

            // Preserve the complete vanilla activation gate only after the player confirms the
            // batch. Cancel therefore sends no reality-distortion/mod events. Activate validates
            // subject, confusion, ability enabled/cooldown, and both transit vetoes; it does not
            // learn, spend energy, or set cooldown in this build.
            if (!psychometry.Activate(preflight.Candidates[0].Item))
            {
                return;
            }

            // Reality-distortion transit handlers are mod-extensible and may change inventory
            // or learned state. Rebuild after the single vanilla gate. A changed identity/key set
            // receives a rare second confirmation rather than silently substituting candidates.
            Plan plan = BuildPlan(actor, psychometry);
            AutopilotPsychometryReport report = plan.Report;
            if (!string.IsNullOrEmpty(report.BlockReason))
            {
                Popup.Show(report.BlockReason);
                return;
            }
            if (plan.Candidates.Count == 0)
            {
                Popup.Show("No learnable artifacts remain after the Psychometry activation check.");
                return;
            }
            if (!SameCandidateSet(preflight.Candidates, plan.Candidates)
                && Popup.ShowYesNo(
                    "Psychometry activation changed the learnable set. Continue with "
                    + plan.Candidates.Count + " current artifact"
                    + (plan.Candidates.Count == 1 ? string.Empty : "s") + "?")
                    != DialogResult.Yes)
            {
                return;
            }

            PlayActivationSounds(actor);
            ExecutePlan(plan);
            AutopilotLog.Info(report.ToLogText());
            Popup.Show("Qud Autopilot mass psychometry: " + report.Summary
                + "\n\nDetails were written to the log.");
        }

        private static bool SameCandidateSet(
            List<Candidate> before,
            List<Candidate> after)
        {
            if (before == null || after == null || before.Count != after.Count)
            {
                return false;
            }

            // Inventory events may reorder the visible list without substituting any
            // candidate. Reconfirm only an actual object/key-set change, not a harmless
            // enumeration-order change.
            bool[] matched = new bool[after.Count];
            for (int i = 0; i < before.Count; i++)
            {
                bool found = false;
                for (int j = 0; j < after.Count; j++)
                {
                    if (!matched[j]
                        && ReferenceEquals(before[i].Item, after[j].Item)
                        && before[i].Blueprint == after[j].Blueprint)
                    {
                        matched[j] = true;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return false;
                }
            }
            return true;
        }

        private static Plan BuildPlan(GameObject actor, Psychometry psychometry)
        {
            Plan plan = new Plan
            {
                Actor = actor,
                Psychometry = psychometry
            };
            if (actor == null
                || psychometry == null
                || !ReferenceEquals(psychometry.ParentObject, actor)
                || !actor.IsPlayer()
                || !ReferenceEquals(actor, The.Player))
            {
                plan.Report.BlockReason = "Mass psychometry requires the player who owns the activated Psychometry ability.";
                return plan;
            }
            if (!actor.HasPart<Tinkering>())
            {
                plan.Report.BlockReason = "Tinkering skill is required for psychometry learning.";
                return plan;
            }

            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null || psychometry.LearnedBlueprints == null)
            {
                plan.Report.BlockReason = "The player's inventory or Psychometry learning record is unavailable.";
                return plan;
            }
            plan.Inventory = inventory;

            HashSet<string> seenBlueprints = new HashSet<string>(StringComparer.Ordinal);
            List<GameObject> objects = inventory.GetObjects();
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject item = objects[i];
                Candidate candidate;
                string reason;
                if (!TryResolveLiveCandidate(
                    plan,
                    item,
                    expectedBlueprint: null,
                    out candidate,
                    out reason))
                {
                    AddPlanningDiagnostic(plan.Report, item, reason);
                    continue;
                }
                if (!seenBlueprints.Add(candidate.Blueprint))
                {
                    plan.Report.Skipped.Add(SafeKnownName(item)
                        + " [duplicate exact blueprint candidate]");
                    continue;
                }

                plan.Candidates.Add(candidate);
                plan.Report.Candidates.Add(Describe(candidate, "learnable"));
            }
            return plan;
        }

        private static void ExecutePlan(Plan plan)
        {
            for (int i = 0; i < plan.Candidates.Count; i++)
            {
                Candidate planned = plan.Candidates[i];
                Candidate live;
                string reason;
                if (!TryResolveLiveCandidate(
                    plan,
                    planned.Item,
                    planned.Blueprint,
                    out live,
                    out reason))
                {
                    plan.Report.Skipped.Add(SafeKnownName(planned.Item)
                        + " [changed after confirmation: " + reason + "]");
                    continue;
                }

                string displayName;
                string sampleError;
                if (!TryPrepareRecipeDisplayName(live.Recipe, out displayName, out sampleError))
                {
                    plan.Report.Skipped.Add(SafeKnownName(live.Item)
                        + " [sample unavailable; no recipe state written: " + sampleError + "]");
                    continue;
                }

                // Sample construction can invoke mod code. Revalidate every live fact after it
                // and immediately before the vanilla-shaped recipe-state commit.
                if (!TryResolveLiveCandidate(
                    plan,
                    live.Item,
                    live.Blueprint,
                    out live,
                    out reason))
                {
                    plan.Report.Skipped.Add(SafeKnownName(planned.Item)
                        + " [changed during sample preparation: " + reason + "]");
                    continue;
                }

                bool commitStarted = false;
                try
                {
                    commitStarted = true;
                    live.Recipe.DisplayName = displayName;
                    if (!TinkerData.KnownRecipes.Contains(live.Recipe))
                    {
                        TinkerData.KnownRecipes.Add(live.Recipe);
                    }
                    plan.Psychometry.LearnedBlueprints.Add(live.Blueprint);
                    plan.Report.Learned.Add(Describe(live, "learned"));
                }
                catch (Exception exception)
                {
                    plan.Report.PossiblePartial = commitStarted;
                    plan.Report.StopReason = "recipe commit failed for one candidate: "
                        + exception.Message;
                    break;
                }
            }
        }

        private static bool TryResolveLiveCandidate(
            Plan plan,
            GameObject item,
            string expectedBlueprint,
            out Candidate candidate,
            out string reason)
        {
            candidate = null;
            reason = null;
            try
            {
                if (plan == null
                    || plan.Actor == null
                    || plan.Psychometry == null
                    || plan.Inventory == null
                    || !ReferenceEquals(plan.Psychometry.ParentObject, plan.Actor)
                    || !plan.Actor.IsPlayer()
                    || !ReferenceEquals(plan.Actor, The.Player)
                    || !plan.Actor.HasPart<Tinkering>())
                {
                    reason = "actor/ability context is no longer valid";
                    return false;
                }

                GameObject live = item;
                if (!GameObject.Validate(ref live)
                    || !ReferenceEquals(live, item)
                    || !ReferenceEquals(item.InInventory, plan.Actor)
                    || !VisibleInventoryContains(plan.Inventory, item))
                {
                    reason = "item is no longer in the visible direct inventory";
                    return false;
                }
                if (item.GetEpistemicStatus() != 2)
                {
                    reason = "item is not fully identified";
                    return false;
                }
                if (!item.HasInventoryActionWithCommand(
                    Psychometry.COMMAND_NAME,
                    plan.Actor))
                {
                    reason = "vanilla Psychometry inventory action is unavailable";
                    return false;
                }

                TinkerItem tinker = item.GetPart<TinkerItem>();
                if (IsReverseEngineerSifrahEnabled()
                    && tinker != null
                    && tinker.CanDisassemble)
                {
                    reason = "Reverse Engineer Sifrah requires learning through disassembly";
                    return false;
                }

                string blueprint = tinker == null
                    ? item.Blueprint
                    : tinker.ActiveBlueprint ?? item.Blueprint;
                if (string.IsNullOrEmpty(blueprint)
                    || (expectedBlueprint != null && blueprint != expectedBlueprint))
                {
                    reason = "effective blueprint is missing or changed";
                    return false;
                }
                if (AlreadyKnown(plan.Psychometry, blueprint))
                {
                    reason = "recipe is already known";
                    return false;
                }

                TinkerData recipe = FindFirstExactRecipe(blueprint);
                if (recipe == null)
                {
                    reason = "no exact tinker recipe exists";
                    return false;
                }

                Examiner examiner = item.GetPart<Examiner>();
                int complexity = examiner == null ? 0 : examiner.Complexity;
                int learnable = plan.Psychometry.GetLearnableComplexity();
                if (complexity > learnable)
                {
                    reason = "too complex " + complexity + "/" + learnable;
                    return false;
                }

                candidate = new Candidate
                {
                    Item = item,
                    Blueprint = blueprint,
                    Recipe = recipe,
                    Complexity = complexity
                };
                return true;
            }
            catch
            {
                reason = "candidate check failed closed";
                return false;
            }
        }

        private static bool VisibleInventoryContains(Inventory inventory, GameObject item)
        {
            List<GameObject> visible = inventory.GetObjects();
            for (int i = 0; i < visible.Count; i++)
            {
                if (ReferenceEquals(visible[i], item))
                {
                    return true;
                }
            }
            return false;
        }

        private static TinkerData FindFirstExactRecipe(string blueprint)
        {
            for (int i = 0; i < TinkerData.TinkerRecipes.Count; i++)
            {
                TinkerData recipe = TinkerData.TinkerRecipes[i];
                if (recipe != null && recipe.Blueprint == blueprint)
                {
                    return recipe;
                }
            }
            return null;
        }

        private static bool AlreadyKnown(Psychometry psychometry, string blueprint)
        {
            if (psychometry.LearnedBlueprints.Contains(blueprint))
            {
                return true;
            }
            for (int i = 0; i < TinkerData.KnownRecipes.Count; i++)
            {
                TinkerData known = TinkerData.KnownRecipes[i];
                if (known != null && known.Blueprint == blueprint)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryPrepareRecipeDisplayName(
            TinkerData recipe,
            out string displayName,
            out string error)
        {
            displayName = null;
            error = null;
            GameObject sample = null;
            Exception failure = null;
            try
            {
                sample = recipe == null ? null : GameObject.CreateSample(recipe.Blueprint);
                if (sample == null)
                {
                    throw new InvalidOperationException("sample creation returned null");
                }
                sample.MakeUnderstood(false);
                displayName = sample.DisplayNameOnlyDirect;
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                if (sample != null)
                {
                    try
                    {
                        sample.Obliterate(null, false, null);
                    }
                    catch (Exception exception)
                    {
                        if (failure == null)
                        {
                            failure = exception;
                        }
                    }
                }
            }

            if (failure != null)
            {
                displayName = null;
                error = failure.Message;
                return false;
            }
            return true;
        }

        private static void AddPlanningDiagnostic(
            AutopilotPsychometryReport report,
            GameObject item,
            string reason)
        {
            if (string.IsNullOrEmpty(reason))
            {
                return;
            }
            string line = SafeObservedName(item) + " [" + reason + "]";
            if (reason.StartsWith("too complex", StringComparison.Ordinal))
            {
                report.TooComplex.Add(line);
            }
            else if (reason != "item is not fully identified"
                && reason != "vanilla Psychometry inventory action is unavailable")
            {
                report.Skipped.Add(line);
            }
        }

        private static string Describe(Candidate candidate, string status)
        {
            return SafeKnownName(candidate.Item)
                + " [" + status
                + ", blueprint=" + candidate.Blueprint
                + ", complexity=" + candidate.Complexity + "]";
        }

        private static string SafeKnownName(GameObject item)
        {
            return item == null ? "<missing item>" : AutopilotItemFacts.GetCleanDisplayName(item);
        }

        private static string SafeObservedName(GameObject item)
        {
            if (item == null)
            {
                return "<missing item>";
            }
            try
            {
                string name = item.GetDisplayName(
                    int.MaxValue,
                    null,
                    null,
                    AsIfKnown: false,
                    Single: true,
                    NoConfusion: true,
                    NoColor: true,
                    Stripped: true);
                return string.IsNullOrEmpty(name) ? "<inventory item>" : name;
            }
            catch
            {
                return "<inventory item>";
            }
        }

        private static void PlayActivationSounds(GameObject actor)
        {
            try
            {
                actor.PlayWorldSound(
                    "Sounds/Abilities/sfx_ability_mutation_psychometry_activate",
                    0.5f);
                actor.PlayWorldOrUISound("sfx_characterMod_tinkerSchematic_learn");
            }
            catch
            {
                // Sounds are cosmetic after the vanilla activation gate succeeds.
            }
        }
    }

    [HarmonyPatch(typeof(Psychometry), nameof(Psychometry.HandleEvent), new Type[] { typeof(CommandEvent) })]
    [HarmonyBefore(new string[] { "Ceres_Sundries" })]
    internal static class AutopilotPsychometryAbilityPatch
    {
        private const string ResolvedCommand = "QudAutopilot_PsychometryMenuResolved";

        [ThreadStatic]
        private static int _depth;
        private static string _lastFailure;

        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        public static void Prefix(CommandEvent E, Psychometry __instance)
        {
            if (E == null
                || __instance == null
                || E.Command != Psychometry.MENU_COMMAND_NAME)
            {
                return;
            }

            GameObject actor;
            if (!ShouldClaim(E, __instance, out actor))
            {
                return;
            }

            // Claim only the player's explicit vanilla ability invocation. Mutating the shared
            // CommandEvent immediately also prevents later mass-Psychometry prefixes (including
            // Sundries) from presenting a second prompt or writing a second batch.
            E.Command = ResolvedCommand;
            if (_depth != 0)
            {
                return;
            }

            _depth++;
            try
            {
                AutopilotPsychometry.HandleAbilityInvocation(actor, __instance);
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Mass Psychometry ability callback",
                    exception);
                try
                {
                    Popup.Show("Qud Autopilot mass psychometry stopped before further recipe changes. See the log for details.");
                }
                catch
                {
                }
            }
            finally
            {
                _depth--;
            }
        }

        private static bool ShouldClaim(
            CommandEvent command,
            Psychometry psychometry,
            out GameObject actor)
        {
            actor = null;
            try
            {
                actor = command.Actor;
                AutopilotAutomationSettingsFile settings;
                return actor != null
                    && actor.IsPlayer()
                    && ReferenceEquals(actor, The.Player)
                    && ReferenceEquals(psychometry.ParentObject, actor)
                    && AutopilotFeatureGate.CanRun(AutopilotFeature.Psychometry, actor)
                    && AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                    && settings.Equipment != null
                    && settings.Equipment.MassPsychometryPrompt;
            }
            catch
            {
                actor = null;
                return false;
            }
        }
    }
}
