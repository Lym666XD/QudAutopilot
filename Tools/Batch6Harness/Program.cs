using System.Text.RegularExpressions;
using QudAutopilot;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;
using XRL.World.Parts.Skill;
using XRL.World.Tinkering;

namespace Batch6Harness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 66;
        private static int _passed;

        private sealed class PsychContext
        {
            public GameObject Player;
            public Inventory Inventory;
            public Psychometry Psychometry;
            public readonly List<GameObject> Samples = new List<GameObject>();
        }

        private static int Main(string[] args)
        {
            try
            {
                string root = args.Length > 0
                    ? Path.GetFullPath(args[0])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

                TestWikiPolicy();
                TestWikiActions();
                TestPsychometryBehavior();
                TestSourceBoundaries(root);

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, observed " + _passed + ".");
                Console.WriteLine("Batch 6 harness: " + _passed + "/" + ExpectedAssertions
                    + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 6 harness failed after " + _passed + " assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestWikiPolicy()
        {
            Reset();
            GameObject known = new GameObject { UnderstoodValue = true };
            GameObject unknown = new GameObject { UnderstoodValue = false };
            AutopilotLocalWikiAccessSnapshot strict = new AutopilotLocalWikiAccessSnapshot(false);
            AutopilotLocalWikiAccessSnapshot spoilerAccess = new AutopilotLocalWikiAccessSnapshot(true);

            Check(!strict.TryAuthorize(null, out _, out _),
                "wiki policy rejects a null target");
            Check(strict.TryAuthorize(known, out bool knownSpoiler, out _)
                && !knownSpoiler && known.UnderstoodCalls == 1,
                "understood target is authorized without spoiler and queried once");
            Check(!strict.TryAuthorize(unknown, out _, out string unknownReason)
                && unknownReason.Contains("not understood", StringComparison.OrdinalIgnoreCase),
                "unknown target is denied when spoiler access is off");
            Check(spoilerAccess.TryAuthorize(unknown, out bool spoiler, out _)
                && spoiler,
                "unknown target is explicitly marked spoiler when the toggle is on");
            GameObject throwing = new GameObject { UnderstoodThrows = true };
            Check(!spoilerAccess.TryAuthorize(throwing, out _, out _)
                && throwing.UnderstoodCalls == 1,
                "Understood exceptions fail closed after one query");

            GameObject actor = Player();
            AutopilotFeatureGate.CanRunValue = false;
            Check(!AutopilotLocalWikiAccess.TryCapture(actor, out _, out _),
                "wiki capture respects the feature/master gate");
            AutopilotFeatureGate.CanRunValue = true;
            AutopilotAutomationSettings.CacheAvailable = false;
            Check(!AutopilotLocalWikiAccess.TryCapture(actor, out _, out _),
                "wiki capture fails closed without a validated cached generation");
            AutopilotAutomationSettings.CacheAvailable = true;
            AutopilotAutomationSettings.Settings.Info = null;
            Check(!AutopilotLocalWikiAccess.TryCapture(actor, out _, out _),
                "wiki capture fails closed when the Info settings section is absent");
            AutopilotAutomationSettings.Settings.Info = new AutopilotInfoAutomationSettings
            {
                LocalWikiItemAction = false,
                LocalWikiAllowUnidentified = true
            };
            Check(!AutopilotLocalWikiAccess.TryCapture(actor, out _, out _),
                "the LocalWikiItemAction field gates the whole local wiki/XML feature");
            AutopilotAutomationSettings.Settings.Info.LocalWikiItemAction = true;
            Check(AutopilotLocalWikiAccess.TryCapture(actor, out var captured, out _)
                && captured.AllowUnidentified,
                "capture publishes the spoiler flag from one cached settings snapshot");
        }

        private static void TestWikiActions()
        {
            Reset();
            GameObject actor = Player();
            GameObject known = new GameObject { UnderstoodValue = true };
            OwnerGetInventoryActionsEvent actionEvent = new OwnerGetInventoryActionsEvent
            {
                Actor = actor,
                Object = known
            };
            AutopilotItemActions.AddLocalXmlAction(actionEvent);
            Check(actionEvent.Actions.Count == 1
                && actionEvent.Actions[0].Command == AutopilotItemActions.LocalXmlCommand,
                "authorized item receives exactly one local XML action");
            Check(!actionEvent.Actions[0].ReturnToModernUI,
                "custom inventory action stays on the executable modern/classic path");
            Check(!actionEvent.Actions[0].Display.Contains("spoiler", StringComparison.OrdinalIgnoreCase),
                "understood action is not mislabeled as spoiler");

            OwnerGetInventoryActionsEvent unknownEvent = new OwnerGetInventoryActionsEvent
            {
                Actor = actor,
                Object = new GameObject { UnderstoodValue = false }
            };
            AutopilotItemActions.AddLocalXmlAction(unknownEvent);
            Check(unknownEvent.Actions.Count == 0,
                "unknown target receives no action with spoiler toggle off");
            AutopilotAutomationSettings.Settings.Info.LocalWikiAllowUnidentified = true;
            AutopilotItemActions.AddLocalXmlAction(unknownEvent);
            Check(unknownEvent.Actions.Count == 1
                && unknownEvent.Actions[0].Display.Contains("spoiler", StringComparison.OrdinalIgnoreCase),
                "explicit spoiler mode adds a visibly labeled action");

            bool vanillaResult = false;
            OwnerGetInventoryActionsEvent vetoed = new OwnerGetInventoryActionsEvent
            {
                Actor = actor,
                Object = known
            };
            AutopilotOwnerGetInventoryActionsPatch.Postfix(vetoed, ref vanillaResult);
            Check(vetoed.Actions.Count == 0,
                "original inventory-action veto prevents QudAutopilot from adding an action");

            AutopilotAutomationSettings.Settings.Info.LocalWikiAllowUnidentified = false;
            InventoryActionEvent forged = new InventoryActionEvent
            {
                Actor = actor,
                Item = null,
                ObjectTarget = known,
                Command = AutopilotItemActions.LocalXmlCommand
            };
            AutopilotItemActions.HandleRecognizedLocalXmlAction(forged, known);
            Check(AutopilotBlueprintPanel.ShowCalls == 0,
                "handler never falls back from a missing Item to ObjectTarget/event owner");

            InventoryActionEvent live = new InventoryActionEvent
            {
                Actor = actor,
                Item = known,
                Command = AutopilotItemActions.LocalXmlCommand
            };
            AutopilotAutomationSettings.Settings.Info.LocalWikiItemAction = false;
            AutopilotItemActions.HandleRecognizedLocalXmlAction(live, known);
            Check(AutopilotBlueprintPanel.ShowCalls == 0,
                "handler revalidates settings after an action was constructed");
            AutopilotAutomationSettings.Settings.Info.LocalWikiItemAction = true;
            AutopilotItemActions.HandleRecognizedLocalXmlAction(live, known);
            Check(AutopilotBlueprintPanel.ShowCalls == 1
                && ReferenceEquals(AutopilotBlueprintPanel.LastTarget, known),
                "authorized handler opens the final panel exactly once for E.Item");

            bool result = false;
            bool runOriginal = AutopilotInventoryActionPatch.Prefix(known, new InventoryActionEvent
            {
                Actor = actor,
                Item = known,
                Command = "OtherCommand"
            }, ref result);
            Check(runOriginal && !result,
                "unrecognized inventory commands remain vanilla-owned");
            AutopilotAutomationSettings.Settings.Info.LocalWikiItemAction = false;
            result = false;
            runOriginal = AutopilotInventoryActionPatch.Prefix(known, live, ref result);
            Check(!runOriginal && result,
                "recognized command is consumed even when the fresh disclosure gate denies it");
        }

        private static void TestPsychometryBehavior()
        {
            Reset();
            PsychContext disabled = PsychPlayer();
            GameObject disabledItem = AddCandidate(disabled, "A", 1, addRecipe: true);
            AutopilotAutomationSettings.Settings.Equipment.MassPsychometryPrompt = false;
            CommandEvent disabledCommand = MenuCommand(disabled.Player);
            AutopilotPsychometryAbilityPatch.Prefix(disabledCommand, disabled.Psychometry);
            Check(disabledCommand.Command == Psychometry.MENU_COMMAND_NAME
                && disabled.Psychometry.ActivateCalls == 0,
                "disabled mass prompt leaves the vanilla/Sundries command untouched");

            Reset();
            PsychContext gateError = PsychPlayer();
            AddCandidate(gateError, "A", 1, addRecipe: true);
            AutopilotFeatureGate.Throw = true;
            CommandEvent gateErrorCommand = MenuCommand(gateError.Player);
            AutopilotPsychometryAbilityPatch.Prefix(gateErrorCommand, gateError.Psychometry);
            Check(gateErrorCommand.Command == Psychometry.MENU_COMMAND_NAME
                && gateError.Psychometry.ActivateCalls == 0,
                "pre-claim gate/settings exceptions fail open to vanilla without escaping");

            Reset();
            PsychContext wrongOwner = PsychPlayer();
            AddCandidate(wrongOwner, "A", 1, addRecipe: true);
            GameObject otherPlayer = new GameObject { Player = true };
            CommandEvent wrongOwnerCommand = MenuCommand(otherPlayer);
            AutopilotPsychometryAbilityPatch.Prefix(wrongOwnerCommand, wrongOwner.Psychometry);
            Check(wrongOwnerCommand.Command == Psychometry.MENU_COMMAND_NAME
                && wrongOwner.Psychometry.ActivateCalls == 0,
                "non-owner or non-The.Player ability events remain untouched");

            Reset();
            PsychContext empty = PsychPlayer();
            CommandEvent emptyCommand = MenuCommand(empty.Player);
            AutopilotPsychometryAbilityPatch.Prefix(emptyCommand, empty.Psychometry);
            Check(emptyCommand.Command == "QudAutopilot_PsychometryMenuResolved"
                && empty.Psychometry.ActivateCalls == 0
                && Popup.YesNoCalls == 0,
                "zero true candidates consumes the mass command without activation or prompt");

            Reset();
            PsychContext rejected = PsychPlayer();
            AddCandidate(rejected, "A", 1, addRecipe: true);
            rejected.Psychometry.ActivateResult = false;
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(rejected.Player), rejected.Psychometry);
            Check(rejected.Psychometry.ActivateCalls == 1
                && Popup.YesNoCalls == 1
                && rejected.Psychometry.LearnedBlueprints.Count == 0
                && TinkerData.KnownRecipes.Count == 0,
                "vanilla Activate=false stops after the player's preflight confirmation and before every recipe write");

            Reset();
            PsychContext gateThrow = PsychPlayer();
            AddCandidate(gateThrow, "A", 1, addRecipe: true);
            gateThrow.Psychometry.ActivateThrows = true;
            CommandEvent gateThrowCommand = MenuCommand(gateThrow.Player);
            AutopilotPsychometryAbilityPatch.Prefix(gateThrowCommand, gateThrow.Psychometry);
            Check(gateThrowCommand.Command == "QudAutopilot_PsychometryMenuResolved"
                && gateThrow.Psychometry.ActivateCalls == 1
                && Popup.YesNoCalls == 1
                && gateThrow.Psychometry.LearnedBlueprints.Count == 0
                && AutopilotRuntimeFailureBoundary.Reports == 1,
                "Activate exception is contained after command claim and preflight confirmation but before every write");

            Reset();
            PsychContext cancelled = PsychPlayer();
            AddCandidate(cancelled, "A", 1, addRecipe: true);
            Popup.NextYesNo = DialogResult.No;
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(cancelled.Player), cancelled.Psychometry);
            Check(cancelled.Psychometry.ActivateCalls == 0
                && Popup.YesNoCalls == 1
                && cancelled.Psychometry.LearnedBlueprints.Count == 0
                && cancelled.Player.WorldSoundCalls == 0,
                "confirmation No sends no vanilla activation/mod events, writes no recipe, and plays no sound");

            Reset();
            PsychContext success = PsychPlayer();
            GameObject first = AddCandidate(success, "A", 1, addRecipe: true);
            AddCandidate(success, "B", 2, addRecipe: true);
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(success.Player), success.Psychometry);
            Check(success.Psychometry.ActivateCalls == 1
                && ReferenceEquals(success.Psychometry.LastActivateSubject, first),
                "multi-item batch calls the complete vanilla gate exactly once on the first preflight candidate");
            Check(Popup.YesNoCalls == 1
                && Popup.YesNoPrompts[0].Contains("2 artifacts", StringComparison.Ordinal),
                "prompt N contains only the two current truly learnable candidates");
            Check(success.Psychometry.LearnedBlueprints.SequenceEqual(new[] { "A", "B" })
                && TinkerData.KnownRecipes.Count == 2,
                "successful batch learns both exact recipes including index zero exactly once");
            Check(success.Samples.Count == 2
                && success.Samples.All(sample => sample.ObliterateCalls == 1),
                "every successful recipe sample is disposed exactly once");
            Check(success.Player.WorldSoundCalls == 1 && success.Player.UiSoundCalls == 1,
                "cosmetic activation sounds play once only after gate and confirmation");

            Reset();
            PsychContext filtered = PsychPlayer();
            AddCandidate(filtered, "valid", 10, addRecipe: true);
            AddCandidate(filtered, "too-hard", 11, addRecipe: true);
            AddCandidate(filtered, "unknown", 1, addRecipe: true).EpistemicStatus = 1;
            AddCandidate(filtered, "missing", 1, addRecipe: false);
            GameObject hidden = AddCandidate(filtered, "hidden", 1, addRecipe: true);
            hidden.Hidden = true;
            GameObject brokenAction = AddCandidate(filtered, "bad-action", 1, addRecipe: true);
            brokenAction.InventoryActionThrows = true;
            GameObject initiallyKnown = AddCandidate(filtered, "known", 1, addRecipe: true);
            filtered.Psychometry.LearnedBlueprints.Add(initiallyKnown.Blueprint);
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(filtered.Player), filtered.Psychometry);
            Check(Popup.YesNoPrompts.Count == 1
                && Popup.YesNoPrompts[0].Contains("1 artifact?", StringComparison.Ordinal),
                "hidden, unknown, too-complex, missing-recipe, and throwing-action items do not inflate prompt N");
            Check(filtered.Psychometry.LearnedBlueprints.SequenceEqual(new[] { "known", "valid" }),
                "a bad modded candidate does not prevent a later/other valid exact recipe");

            Reset();
            PsychContext sifrah = PsychPlayer();
            GameObject sifrahItem = AddCandidate(sifrah, "S", 1, addRecipe: true);
            sifrahItem.AddPart(new TinkerItem { ActiveBlueprint = "S", CanDisassemble = true });
            Options.SifrahReverseEngineer = true;
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(sifrah.Player), sifrah.Psychometry);
            Check(sifrah.Psychometry.ActivateCalls == 0,
                "Reverse Engineer Sifrah disassembly candidates are excluded");

            Reset();
            PsychContext exact = PsychPlayer();
            AddCandidate(exact, "CaseKey", 1, addRecipe: false);
            TinkerData.TinkerRecipes.Add(new TinkerData { Blueprint = "casekey" });
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(exact.Player), exact.Psychometry);
            Check(exact.Psychometry.ActivateCalls == 0,
                "recipe lookup is exact ordinal rather than case-insensitive");

            Reset();
            PsychContext activeBlueprint = PsychPlayer();
            GameObject active = AddCandidate(activeBlueprint, "Base", 1, addRecipe: false);
            active.AddPart(new TinkerItem { ActiveBlueprint = string.Empty, CanDisassemble = false });
            TinkerData.TinkerRecipes.Add(new TinkerData { Blueprint = "Base" });
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(activeBlueprint.Player), activeBlueprint.Psychometry);
            Check(activeBlueprint.Psychometry.ActivateCalls == 0,
                "explicit empty ActiveBlueprint does not fall back to the base blueprint");

            Reset();
            PsychContext activePositive = PsychPlayer();
            GameObject activePositiveItem = AddCandidate(activePositive, "Base", 1, addRecipe: false);
            activePositiveItem.AddPart(new TinkerItem
            {
                ActiveBlueprint = "Active",
                CanDisassemble = false
            });
            TinkerData.TinkerRecipes.Add(new TinkerData { Blueprint = "Active" });
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(activePositive.Player), activePositive.Psychometry);
            Check(activePositive.Psychometry.LearnedBlueprints.SequenceEqual(new[] { "Active" }),
                "non-null ActiveBlueprint is the exact learned recipe key");

            Reset();
            PsychContext duplicate = PsychPlayer();
            AddCandidate(duplicate, "D", 1, addRecipe: true);
            AddCandidate(duplicate, "D", 1, addRecipe: false);
            TinkerData secondRecipe = new TinkerData { Blueprint = "D" };
            TinkerData.TinkerRecipes.Add(secondRecipe);
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(duplicate.Player), duplicate.Psychometry);
            Check(Popup.YesNoPrompts[0].Contains("1 artifact?", StringComparison.Ordinal)
                && TinkerData.KnownRecipes.Count == 1
                && !TinkerData.KnownRecipes.Contains(secondRecipe),
                "exact duplicate items collapse and only the first exact recipe is learned");

            Reset();
            PsychContext changed = PsychPlayer();
            GameObject oldItem = AddCandidate(changed, "Old", 1, addRecipe: true);
            TinkerData.TinkerRecipes.Add(new TinkerData { Blueprint = "New" });
            GameObject newItem = Item(changed, "New", 1);
            changed.Inventory.Objects.Remove(newItem);
            newItem.InInventory = null;
            changed.Psychometry.OnActivate = _ =>
            {
                changed.Inventory.Objects.Remove(oldItem);
                oldItem.InInventory = null;
                newItem.InInventory = changed.Player;
                changed.Inventory.Objects.Add(newItem);
            };
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(changed.Player), changed.Psychometry);
            Check(changed.Psychometry.ActivateCalls == 1
                && changed.Psychometry.LearnedBlueprints.SequenceEqual(new[] { "New" })
                && Popup.YesNoCalls == 2
                && Popup.YesNoPrompts[0].Contains("1 artifact?", StringComparison.Ordinal)
                && Popup.YesNoPrompts[1].Contains("changed the learnable set", StringComparison.Ordinal),
                "post-Activate replacement candidates require a second confirmation before learning fresh state");

            Reset();
            PsychContext reordered = PsychPlayer();
            AddCandidate(reordered, "A", 1, addRecipe: true);
            AddCandidate(reordered, "B", 1, addRecipe: true);
            reordered.Psychometry.OnActivate = _ => reordered.Inventory.Objects.Reverse();
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(reordered.Player), reordered.Psychometry);
            Check(reordered.Psychometry.ActivateCalls == 1
                && Popup.YesNoCalls == 1
                && reordered.Psychometry.LearnedBlueprints.Count == 2,
                "harmless post-Activate inventory reordering does not trigger a second confirmation");

            Reset();
            PsychContext knownAfterGate = PsychPlayer();
            AddCandidate(knownAfterGate, "K", 1, addRecipe: true);
            knownAfterGate.Psychometry.OnActivate = _ =>
                knownAfterGate.Psychometry.LearnedBlueprints.Add("K");
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(knownAfterGate.Player), knownAfterGate.Psychometry);
            Check(knownAfterGate.Psychometry.ActivateCalls == 1
                && Popup.YesNoCalls == 1,
                "gate handlers that make all recipes known stop after the initial confirmation without a stale second prompt");

            Reset();
            PsychContext hiddenAfterPrompt = PsychPlayer();
            GameObject drift = AddCandidate(hiddenAfterPrompt, "H", 1, addRecipe: true);
            Popup.BeforeYesNoReturn = () => drift.Hidden = true;
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(hiddenAfterPrompt.Player), hiddenAfterPrompt.Psychometry);
            Check(hiddenAfterPrompt.Psychometry.LearnedBlueprints.Count == 0
                && TinkerData.KnownRecipes.Count == 0
                && GameObject.SamplesCreated == 0,
                "item hidden during confirmation is skipped before sample creation or state writes");

            Reset();
            PsychContext blueprintDrift = PsychPlayer();
            GameObject driftingItem = AddCandidate(blueprintDrift, "Base", 1, addRecipe: true);
            TinkerItem driftingPart = new TinkerItem
            {
                ActiveBlueprint = "Base",
                CanDisassemble = false
            };
            driftingItem.AddPart(driftingPart);
            Popup.BeforeYesNoReturn = () => driftingPart.ActiveBlueprint = "Changed";
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(blueprintDrift.Player), blueprintDrift.Psychometry);
            Check(blueprintDrift.Psychometry.LearnedBlueprints.Count == 0
                && TinkerData.KnownRecipes.Count == 0,
                "effective blueprint drift after confirmation is revalidated and skipped");

            Reset();
            PsychContext sampleFailure = PsychPlayer();
            AddCandidate(sampleFailure, "bad", 1, addRecipe: true);
            AddCandidate(sampleFailure, "good", 1, addRecipe: true);
            GameObject.SampleFactory = blueprint => blueprint == "bad"
                ? null
                : NewSample(sampleFailure, blueprint, false);
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(sampleFailure.Player), sampleFailure.Psychometry);
            Check(sampleFailure.Psychometry.LearnedBlueprints.SequenceEqual(new[] { "good" }),
                "one null sample is skipped without stopping the next valid candidate");

            Reset();
            PsychContext sampleThrow = PsychPlayer();
            AddCandidate(sampleThrow, "bad", 1, addRecipe: true);
            AddCandidate(sampleThrow, "good", 1, addRecipe: true);
            GameObject.SampleFactory = blueprint => NewSample(sampleThrow, blueprint, blueprint == "bad");
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(sampleThrow.Player), sampleThrow.Psychometry);
            Check(sampleThrow.Psychometry.LearnedBlueprints.SequenceEqual(new[] { "good" })
                && sampleThrow.Samples[0].ObliterateCalls == 1,
                "sample understanding exception writes nothing, disposes sample, and continues");

            Reset();
            PsychContext reentrant = PsychPlayer();
            AddCandidate(reentrant, "R", 1, addRecipe: true);
            CommandEvent nested = MenuCommand(reentrant.Player);
            reentrant.Psychometry.OnActivate = _ =>
                AutopilotPsychometryAbilityPatch.Prefix(nested, reentrant.Psychometry);
            AutopilotPsychometryAbilityPatch.Prefix(MenuCommand(reentrant.Player), reentrant.Psychometry);
            Check(nested.Command == "QudAutopilot_PsychometryMenuResolved"
                && reentrant.Psychometry.ActivateCalls == 1
                && Popup.YesNoCalls == 1,
                "reentrant menu invocation is consumed without a second gate or prompt");
        }

        private static void TestSourceBoundaries(string root)
        {
            string scripts = Path.Combine(root, "Scripts");
            string panel = Read(scripts, "AutopilotBlueprintPanel.cs");
            string structured = Read(scripts, "AutopilotStructuredPreview.cs");
            string actions = Read(scripts, "AutopilotItemActions.cs");
            string psych = Read(scripts, "AutopilotPsychometry.cs");
            string router = Read(scripts, "QudAutopilot.cs");

            string showTarget = MethodBody(panel, "public static void Show(GameObject actor, GameObject target)");
            Check(showTarget.IndexOf("TryCapture", StringComparison.Ordinal)
                    < showTarget.IndexOf("BuildAuthorized", StringComparison.Ordinal)
                && showTarget.IndexOf("TryAuthorize", StringComparison.Ordinal)
                    < showTarget.IndexOf("AutopilotLog.Info", StringComparison.Ordinal),
                "final panel authorizes before building or logging sensitive output");
            Check(Regex.Matches(panel, @"\bBuildAuthorized\s*\(").Count == 2
                && panel.Contains("private static string BuildAuthorized", StringComparison.Ordinal),
                "authorized renderer is private and has exactly one production call site");
            Check(panel.Contains("[UNIDENTIFIED-ITEM SPOILER MODE]", StringComparison.Ordinal)
                && panel.Contains("Blueprint Panel [SPOILER]", StringComparison.Ordinal),
                "spoiler disclosure is explicit in panel title and report body");
            Check(panel.Contains("NestedName(obj, allowUnidentified)", StringComparison.Ordinal)
                && panel.Contains("DescribeNested(loader.Ammo, allowUnidentified)", StringComparison.Ordinal)
                && panel.Contains("DescribeNested(socket.Cell, allowUnidentified)", StringComparison.Ordinal),
                "nested reflected objects, ammo, and cells use their own disclosure check");
            Check(panel.Contains("TryUnderstood(item, out understood)", StringComparison.Ordinal)
                && panel.Contains("return understood ? name : \"[SPOILER] \" + name", StringComparison.Ordinal)
                && panel.Contains("return understood ? description : \"[SPOILER] \" + description", StringComparison.Ordinal)
                && panel.Contains("report.IndexOf(\"[SPOILER]\"", StringComparison.Ordinal),
                "nested unknown disclosure fails closed on status errors and promotes explicit spoiler labels to the panel title");
            Check(actions.Contains("ReturnToModernUI: false", StringComparison.Ordinal)
                && !actions.Contains("RequestInterfaceExit", StringComparison.Ordinal),
                "inventory action preserves executable modern/classic return semantics");

            string buildEntry = MethodBody(structured, "private static AutopilotStructuredPreviewEntry BuildEntry");
            Check(buildEntry.Contains("Bits = reveal ? AutopilotItemFacts.GetTinkerBits(item) : string.Empty", StringComparison.Ordinal)
                && buildEntry.Contains("RuleId = reveal ? ruleId : string.Empty", StringComparison.Ordinal)
                && buildEntry.Contains("unidentified; details hidden", StringComparison.Ordinal),
                "Structured Preview does not eagerly read bits/rules/details for an unknown target");
            Check(structured.Contains("AsIfKnown: false", StringComparison.Ordinal)
                && structured.Contains("DisclosureName", StringComparison.Ordinal)
                && structured.Contains("DetailsRevealed", StringComparison.Ordinal),
                "Structured Preview routes unknown names and public/log text through redacted fields");
            Check(buildEntry.Contains("IsSpoiler = reveal && spoiler", StringComparison.Ordinal)
                && structured.Contains("SpoilerPrefix(entry)", StringComparison.Ordinal)
                && structured.Contains("ContainsSpoiler(filtered)", StringComparison.Ordinal)
                && structured.Contains("Disclosure: [SPOILER]", StringComparison.Ordinal),
                "toggle-on unidentified entries carry explicit spoiler state through rows, reports, and logs");
            string showEntry = MethodBody(structured, "private static void ShowEntry");
            Check(showEntry.Contains("CaptureDisclosure(actor)", StringComparison.Ordinal)
                && showEntry.Contains("AutopilotStructuredPreviewEntry liveEntry = BuildEntry", StringComparison.Ordinal)
                && showEntry.Contains("AutopilotBlueprintPanel.Show(actor, liveEntry.Item)", StringComparison.Ordinal),
                "Structured Preview detail refreshes disclosure and the XML renderer performs its own final gate");
            string searchText = MethodBody(structured, "private static string SearchText");
            Check(searchText.Contains("SpoilerPrefix(entry)", StringComparison.Ordinal)
                && searchText.Contains("entry.DetailsRevealed", StringComparison.Ordinal)
                && searchText.Contains("entry.DisclosureName", StringComparison.Ordinal),
                "search text is either explicitly spoiler-marked or routed through the unidentified display name");

            Check(!router.Contains("PreviewPsychometry", StringComparison.Ordinal)
                && !router.Contains("RunPsychometry", StringComparison.Ordinal)
                && !router.Contains("QudAutopilot_PreviewPsychometry", StringComparison.Ordinal)
                && !router.Contains("QudAutopilot_RunPsychometry", StringComparison.Ordinal),
                "independent Psychometry command bypasses are removed");
            Check(Regex.Matches(psych, @"\.Activate\s*\(").Count == 1,
                "mass Psychometry has exactly one vanilla Activate call site");
            Check(!Regex.IsMatch(psych, @"\bUseEnergy\s*\(")
                && !psych.Contains("Event.New(\"InitiateRealityDistortionTransit\"", StringComparison.Ordinal)
                && !Regex.IsMatch(psych, @"\bCooldown[A-Za-z]*\s*="),
                "mod does not duplicate vanilla energy/cooldown/reality-distortion gates");
            Check(psych.Contains("[HarmonyPriority(Priority.First)]", StringComparison.Ordinal)
                && psych.Contains("[HarmonyBefore(new string[] { \"Ceres_Sundries\" })]", StringComparison.Ordinal),
                "Psychometry prefix deterministically claims the shared command before Sundries");
            Check(psych.Contains("StringComparer.Ordinal", StringComparison.Ordinal)
                && !psych.Contains("OrdinalIgnoreCase", StringComparison.Ordinal)
                && psych.Contains("recipe.Blueprint == blueprint", StringComparison.Ordinal),
                "blueprint dedupe, recipe lookup, and known checks use vanilla exact semantics");
            int firstConfirmation = psych.IndexOf("Popup.ShowYesNo", StringComparison.Ordinal);
            int activation = psych.IndexOf("psychometry.Activate", StringComparison.Ordinal);
            int refreshedPlan = psych.LastIndexOf("Plan plan = BuildPlan", StringComparison.Ordinal);
            int changeConfirmation = psych.LastIndexOf("Popup.ShowYesNo", StringComparison.Ordinal);
            Check(firstConfirmation >= 0
                && firstConfirmation < activation
                && activation < refreshedPlan
                && refreshedPlan < changeConfirmation,
                "mass Psychometry confirms preflight before one Activate and reconfirms only a changed post-gate set");
            Check(psych.Contains("VisibleInventoryContains", StringComparison.Ordinal)
                && psych.Contains("inventory.GetObjects()", StringComparison.Ordinal)
                && psych.Contains("HasInventoryActionWithCommand(\n                    Psychometry.COMMAND_NAME,\n                    plan.Actor)", StringComparison.Ordinal),
                "each Psychometry candidate is revalidated against visible inventory and the actor-specific vanilla action");
        }

        private static void Reset()
        {
            AutopilotFeatureGate.CanRunValue = true;
            AutopilotFeatureGate.Throw = false;
            AutopilotAutomationSettings.CacheAvailable = true;
            AutopilotAutomationSettings.Settings = new AutopilotAutomationSettingsFile();
            AutopilotAutomationSettings.CachedReads = 0;
            AutopilotBlueprintPanel.ShowCalls = 0;
            AutopilotBlueprintPanel.LastActor = null;
            AutopilotBlueprintPanel.LastTarget = null;
            AutopilotBootstrap.Calls = 0;
            AutopilotLog.Lines.Clear();
            AutopilotRuntimeFailureBoundary.Reports = 0;
            AutopilotItemFacts.KnownNameCalls = 0;
            Popup.Reset();
            Options.SifrahReverseEngineer = false;
            The.Player = null;
            TinkerData.TinkerRecipes.Clear();
            TinkerData.KnownRecipes.Clear();
            GameObject.SamplesCreated = 0;
            GameObject.SampleFactory = null;
        }

        private static GameObject Player()
        {
            GameObject player = new GameObject
            {
                Player = true,
                DisplayNameOnlyDirect = "player"
            };
            The.Player = player;
            return player;
        }

        private static PsychContext PsychPlayer()
        {
            PsychContext context = new PsychContext
            {
                Player = Player(),
                Inventory = new Inventory(),
                Psychometry = new Psychometry()
            };
            context.Player.AddPart(context.Inventory);
            context.Player.AddPart(new Tinkering());
            context.Player.AddPart(context.Psychometry);
            GameObject.SampleFactory = blueprint => NewSample(context, blueprint, false);
            return context;
        }

        private static GameObject AddCandidate(
            PsychContext context,
            string blueprint,
            int complexity,
            bool addRecipe)
        {
            GameObject item = Item(context, blueprint, complexity);
            if (addRecipe)
            {
                TinkerData.TinkerRecipes.Add(new TinkerData { Blueprint = blueprint });
            }
            return item;
        }

        private static GameObject Item(PsychContext context, string blueprint, int complexity)
        {
            GameObject item = new GameObject
            {
                Blueprint = blueprint,
                DisplayNameOnlyDirect = blueprint,
                UnknownDisplayName = "weird artifact",
                InInventory = context.Player,
                EpistemicStatus = 2,
                HasPsychometryAction = true
            };
            item.AddPart(new Examiner { Complexity = complexity });
            context.Inventory.Objects.Add(item);
            return item;
        }

        private static GameObject NewSample(PsychContext context, string blueprint, bool throwUnderstanding)
        {
            GameObject sample = new GameObject
            {
                Blueprint = blueprint,
                DisplayNameOnlyDirect = blueprint + " display",
                MakeUnderstoodThrows = throwUnderstanding
            };
            context.Samples.Add(sample);
            return sample;
        }

        private static CommandEvent MenuCommand(GameObject actor)
        {
            return new CommandEvent
            {
                Actor = actor,
                Command = Psychometry.MENU_COMMAND_NAME
            };
        }

        private static string Read(string directory, string name)
        {
            return File.ReadAllText(Path.Combine(directory, name));
        }

        private static string MethodBody(string source, string signature)
        {
            int signatureIndex = source.IndexOf(signature, StringComparison.Ordinal);
            Require(signatureIndex >= 0, "Missing method signature: " + signature);
            int open = source.IndexOf('{', signatureIndex);
            Require(open >= 0, "Missing method body: " + signature);
            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}' && --depth == 0)
                {
                    return source.Substring(open, i - open + 1);
                }
            }
            throw new InvalidOperationException("Unbalanced method body: " + signature);
        }

        private static void Check(bool condition, string message)
        {
            Require(condition, "Assertion " + (_passed + 1) + " failed: " + message);
            _passed++;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
