using System.Text.RegularExpressions;
using QudAutopilot;
using XRL.Core;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Skills;

namespace Batch5Harness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 50;
        private static int _passed;

        private static int Main(string[] args)
        {
            try
            {
                string root = args.Length > 0
                    ? Path.GetFullPath(args[0])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
                string scripts = Path.Combine(root, "Scripts");
                string identity = Read(scripts, "AutopilotObjectIdentity.cs");
                string editor = Read(scripts, "AutopilotRuleEditor.cs");
                string panel = Read(scripts, "AutopilotBlueprintPanel.cs");
                string debug = Read(scripts, "AutopilotDebugDump.cs");
                string rules = Read(scripts, "AutopilotRules.cs");
                string important = Read(scripts, "AutopilotImportantTargets.cs");
                string trade = Read(scripts, "AutopilotZoneTrade.cs");
                string signals = Read(scripts, "AutopilotImportantTargetSignals.cs");
                string signalCatalog = Read(scripts, "AutopilotImportantSignalCatalog.cs");
                string display = Read(scripts, "AutopilotDisplayMarkers.cs");
                string settings = Read(scripts, "AutopilotAutomationSettings.cs");
                string bootstrap = Read(scripts, "AutopilotBootstrap.cs");
                string runtimeTurn = Read(scripts, "AutopilotRuntimePlayerTurn.cs");
                string runtimeBoundary = Read(scripts, "AutopilotRuntimeFailureBoundary.cs");
                string locationNotes = Read(scripts, "AutopilotLocationNotes.cs");

                Check(identity.Contains("obj.IDIfAssigned")
                    && !Regex.IsMatch(identity, @"\bobj\.ID\b"),
                    "existing-ID helper uses only the non-assigning IDIfAssigned getter");
                Check(editor.Contains("HashSet<GameObject> seen")
                    && panel.Contains("HashSet<GameObject> seen"),
                    "rule editor and blueprint picker deduplicate by object reference");
                Check(important.Contains("HashSet<GameObject> seen")
                    && trade.Contains("HashSet<GameObject> seenMerchants"),
                    "important-target and Zone Trade scans deduplicate by object reference");
                Check(debug.Contains("AutopilotObjectIdentity.GetExistingId(item)"),
                    "debug reports never allocate an object ID while formatting");
                Check(rules.Contains("AutopilotObjectIdentity.GetExistingId(actor)"),
                    "creator matching uses only an already-assigned actor ID");

                string production = string.Join("\n", Directory.GetFiles(scripts, "*.cs")
                    .Select(File.ReadAllText));
                production = Regex.Replace(production, @"//[^\r\n]*", string.Empty);
                Check(!Regex.IsMatch(production, @"\.[ \t]*ID\b"),
                    "production code has no live GameObject.ID getter call site");
                Check(signals.Contains("obj.IsMerchant()")
                    && signals.Contains("HasPart<GenericInventoryRestocker>()")
                    && signals.Contains("HasPart<GivesRep>()")
                    && !signals.Contains("WillTrade")
                    && !signals.Contains("\"Restocker\"")
                    && !signals.Contains("BlueprintContains"),
                    "shared identity signals use exact vanilla merchant/restocker/ritual facts");
                Check(signals.Contains("WaterRitualNoSellSkill")
                    && signals.Contains("WaterRitual_Skill")
                    && signals.Contains("GetxTag(\"WaterRitual\", \"SellSkill\"")
                    && signals.Contains("GetPrimaryFaction(Base: true)")
                    && signals.Contains("UseAltBehavior(obj)")
                    && signals.Contains("catalog.TryGetSkill(skill, out entry)"),
                    "trainer resolution follows the vanilla read-only chain");
                Check(!signals.Contains("RequirePart")
                    && !signals.Contains("WaterRitual.Record")
                    && !signals.Contains("WaterRitualLearnSkill")
                    && !signals.Contains("\"QuestItem\"")
                    && !signals.Contains("DynamicQuestTarget")
                    && !signals.Contains("InteractQuestTarget"),
                    "signals avoid persistent ritual helpers and unsupported quest guesses");
                Check(trade.Contains("IsMerchantIdentity(candidate)")
                    && trade.IndexOf("IsMerchantIdentity(candidate)", StringComparison.Ordinal)
                        < trade.IndexOf("SafeWillTrade(candidate)", StringComparison.Ordinal)
                    && trade.Contains("SafePhaseMatches(candidate, actor)")
                    && trade.Contains("inventory.GetObjects()")
                    && !trade.Contains("inventory.GetObjectsDirect()")
                    && trade.Contains("CanAcceptObjectEvent.Relevant(actor)")
                    && trade.Contains("merchant.IsEngagedInMelee()")
                    && trade.Contains("merchant.IsAflame()")
                    && !trade.Contains("IsMerchantLike")
                    && !trade.Contains("HasPart(\"Commerce\")")
                    && !trade.Contains("HasPart(\"Restocker\")"),
                    "Zone Trade separates exact merchant identity from live readiness");
                Check(display.Contains("[ThreadStatic]")
                    && display.Contains("finally")
                    && display.Contains("TryGetCachedValidated")
                    && !display.Contains("AutopilotLog")
                    && !display.Contains("AutopilotOption")
                    && !display.Contains("JournalAPI")
                    && !display.Contains("Observe("),
                    "display markers are reentrant, cached, and free of logs/observation/writes");
                Check(settings.Contains("TryGetCachedValidated")
                    && bootstrap.Contains("AutopilotAutomationSettings.Reload(out error)")
                    && bootstrap.Contains("AutopilotImportantSignalCatalog.TryLoad(out error)")
                    && signalCatalog.Contains("factory.EntriesByClass")
                    && signalCatalog.Contains("StringComparer.Ordinal")
                    && signalCatalog.Contains("[GameBasedStaticCache(false)]")
                    && signalCatalog.Contains("[ModSensitiveStaticCache(false)]"),
                    "bootstrap publishes game/mod-sensitive settings and signal catalogs before display reads them");
                Check(signalCatalog.Contains("skills.Count == 0")
                    && signalCatalog.Contains("factions.Count == 0")
                    && signalCatalog.IndexOf("skills.Count == 0", StringComparison.Ordinal)
                        < signalCatalog.IndexOf("_snapshot = published", StringComparison.Ordinal)
                    && signalCatalog.IndexOf("factions.Count == 0", StringComparison.Ordinal)
                        < signalCatalog.IndexOf("_snapshot = published", StringComparison.Ordinal),
                    "empty vanilla registries are rejected before an important-signal generation is published");
                Check(bootstrap.Contains("_lastImportantSignalCatalogError")
                    && bootstrap.Contains("StringComparison.Ordinal")
                    && bootstrap.Contains("_lastImportantSignalCatalogError = null")
                    && bootstrap.Contains("ReactiveRetryDelayTurns")
                    && bootstrap.Contains("ShouldAttemptReactiveLoad")
                    && bootstrap.Contains("ScheduleReactiveRetry"),
                    "catalog preload retries on a turn backoff without repeating or recomputing the same failure every turn");
                Check(bootstrap.Contains("EnsureAutomationSettingsCache")
                    && bootstrap.Contains("TryGetCachedValidated")
                    && bootstrap.Contains("_lastAutomationSettingsError")
                    && bootstrap.Contains("AutopilotAutomationSettings.Reload(out error)"),
                    "transient initial settings preload failures remain retryable on the reactive backoff");
                Check(bootstrap.Contains("_lastCoreInitializationFailure")
                    && bootstrap.Contains("_coreRetryAfterTurn")
                    && bootstrap.Contains("if (!allowRecovery && !retryReady)")
                    && bootstrap.Contains("RecordCoreInitializationFailure")
                    && bootstrap.Contains("TryWriteBootstrapLog"),
                    "persistent core bootstrap failures are backoff-limited while explicit recovery bypasses the delay");
                Check(runtimeTurn.Contains("[HarmonyPatch(typeof(XRLCore), nameof(XRLCore.PlayerTurn))]")
                    && runtimeTurn.Contains("[HarmonyPriority(Priority.First)]")
                    && runtimeTurn.IndexOf("EnsureReactiveReady", StringComparison.Ordinal)
                        < runtimeTurn.IndexOf("ObserveVisibleTargets", StringComparison.Ordinal)
                    && runtimeTurn.Contains("catch (Exception exception)")
                    && runtimeTurn.Contains("AutopilotRuntimeFailureBoundary.ReportOnce")
                    && runtimeBoundary.Contains("vanilla flow continues")
                    && runtimeBoundary.Contains("lastFailure"),
                    "central player-turn preload and observation are ordered, no-throw, and failure-deduplicated");

                string automaticObservation = Slice(
                    important,
                    "public static void ObserveVisibleTargets",
                    "internal static void ResetObservationCache");
                string journalWrite = Slice(
                    important,
                    "private static bool TryEnsureJournalNote",
                    "private static List<GameObject> CollectVisibleTargets");
                Check(automaticObservation.Contains("TryGetCachedValidated")
                    && automaticObservation.Contains("ImportantTargetJournalNotes")
                    && automaticObservation.IndexOf("ImportantTargetJournalNotes", StringComparison.Ordinal)
                        < automaticObservation.IndexOf("CollectVisibleTargets", StringComparison.Ordinal)
                    && automaticObservation.Contains("_lastObservationTurn")
                    && automaticObservation.Contains("ObservedObjects.Contains(target)"),
                    "disabled automatic notes perform no scan and enabled observation is turn/reference deduplicated");
                Check(!journalWrite.Contains("AutopilotOption")
                    && !journalWrite.Contains("force:")
                    && journalWrite.Contains("JournalAPI.AddMapNote")
                    && journalWrite.Contains("JournalAPI.GetMapNote(secretId)"),
                    "manual and automatic journal writes share one vanilla-note transaction without re-reading settings");
                Check(important.Contains("ReferenceEquals(_runtimeGame, game)")
                    && important.Contains("_runtimeGameId")
                    && important.Contains("TryGetGameId(game, out gameId)")
                    && important.Contains("ResetObservationCache();")
                    && important.Contains("_cachedPath = null"),
                    "important-target transient observations and external state cache reset across vanilla GameID sessions");
                Check(important.Contains("DisplayNameOnlyDirectAndStripped")
                    && important.Contains("AutopilotObjectIdentity.GetExistingId(obj)")
                    && !important.Contains("GetCleanDisplayName")
                    && !important.Contains("JournalCreationSafePause"),
                    "note identifiers and text avoid display events and the obsolete journal safe-pause is removed");
                Check(important.Contains("ToggleImportantTargetJournalNotes")
                    && important.Contains("Add journal notes for visible targets once")
                    && important.Contains("QuestGiver")
                    && !important.Contains("!obj.IsCreature"),
                    "important-target UI retains opt-in automatic/manual notes and reliable non-creature quest targets");
                Check(important.Contains("TryClearExternalIndex")
                    && important.Contains("prefix cleanup remains available")
                    && important.Contains("external index was retained because it could not be safely rewritten")
                    && important.Contains("StartsWith(NoteTextPrefix")
                    && important.Contains("disable them first"),
                    "journal cleanup removes owned vanilla notes while preserving an unreadable external index");
                Check(locationNotes.Contains("ReferenceEquals(_lastGame, game)")
                    && locationNotes.Contains("_lastGameId")
                    && locationNotes.Contains("TryGetGameId(game, out gameId)")
                    && locationNotes.Contains("ResetRuntimeSession();")
                    && locationNotes.Contains("_lastZoneId = null"),
                    "location-note zone deduplication is reset when the live game or GameID changes");
                string locationAuto = Slice(
                    locationNotes,
                    "public static void AutoUpdate",
                    "public static string CleanupForUninstall");
                string locationWrite = Slice(
                    locationNotes,
                    "private static bool UpdateCurrentLocation",
                    "private static int DeleteLocationNotes");
                Check(locationAuto.Contains("TryGetCachedValidated")
                    && locationAuto.Contains("settings.NotesSafety.LocationNotes")
                    && locationAuto.Contains("settings.NotesSafety.LocationNoteRegional")
                    && !locationAuto.Contains("AutopilotOption")
                    && !locationWrite.Contains("AutopilotOption")
                    && locationWrite.Contains("BuildNoteText(zone, includeRegional)"),
                    "zone-triggered location notes use one cached settings generation without hot-path file re-reads");
                Check(locationNotes.Contains("Location-note zone callback")
                    && locationNotes.Contains("catch (Exception exception)")
                    && locationNotes.Contains("AutopilotRuntimeFailureBoundary.ReportOnce")
                    && locationNotes.Contains("location-note regional toggle")
                    && locationNotes.Contains("_lastZoneId = null"),
                    "location lifecycle hooks are no-throw and successful toggles invalidate same-zone deduplication");
                Check(settings.Contains("ImportantTargetJournalNotes { get; set; } = false")
                    && settings.Contains("LocationNotes { get; set; } = false")
                    && settings.Contains("ToggleImportantTargetJournalNotes")
                    && settings.Contains("ToggleLocationNotes")
                    && settings.Contains("ToggleLocationNoteRegional")
                    && locationNotes.Contains("Automatic current-location note:")
                    && locationNotes.Contains("Include parasang region:"),
                    "both vanilla-note features remain default-off and expose usable runtime toggles");

                TestSignalResolver();

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, observed " + _passed + ".");
                Console.WriteLine("Batch 5 harness: " + _passed + "/" + ExpectedAssertions
                    + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 5 harness failed after " + _passed + " assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestSignalResolver()
        {
            Check(AutopilotImportantTargetSignals.ResolveQuestGiverState(-1)
                    == AutopilotImportantTargetKind.None
                && AutopilotImportantTargetSignals.ResolveQuestGiverState(2)
                    == AutopilotImportantTargetKind.None,
                "non-giver and completed quest-giver states produce no marker");
            Check(AutopilotImportantTargetSignals.ResolveQuestGiverState(0)
                    == AutopilotImportantTargetKind.QuestGiver,
                "available vanilla quest giver maps to quest-giver");
            Check(AutopilotImportantTargetSignals.ResolveQuestGiverState(1)
                    == AutopilotImportantTargetKind.Quest,
                "accepted vanilla quest giver maps to active quest");

            XRLGame game = new XRLGame();
            game.ActiveQuests.Add("Q");
            game.FinishedSteps.Add("Q\nDone");
            XRL.World.Quest quest = new XRL.World.Quest();
            quest.StepsByID["Done"] = new XRL.World.QuestStep { Finished = true };
            quest.StepsByID["Open"] = new XRL.World.QuestStep { Finished = false };
            game.Quests["Q"] = quest;
            Check(AutopilotImportantTargetSignals.HasActiveQuestStep(game, "Q", "Done~Open"),
                "a multi-step active relation remains live while one listed step is unfinished");
            Check(!AutopilotImportantTargetSignals.HasActiveQuestStep(game, "Q", "Done")
                && !AutopilotImportantTargetSignals.HasActiveQuestStep(game, "Q", "Done~Missing")
                && !AutopilotImportantTargetSignals.HasActiveQuestStep(game, "Q", " Open")
                && !AutopilotImportantTargetSignals.HasActiveQuestStep(game, "Q", string.Empty)
                && !AutopilotImportantTargetSignals.HasActiveQuestStep(game, "Missing", "Open"),
                "finished, missing, whitespace-altered, empty, and unaccepted quest steps are not active relations");
            game.FinishedSteps.Add("Prerequisite\nComplete");
            Check(AutopilotImportantTargetSignals.IsFinishedPrerequisite(
                    game, "Prerequisite~Complete")
                && !AutopilotImportantTargetSignals.IsFinishedPrerequisite(
                    game, "Prerequisite~Missing"),
                "quest prerequisite uses vanilla Quest ID~Step ID semantics");

            GameObject merchant = new GameObject { IsCreature = true, Merchant = true };
            GameObject namedGuess = new GameObject { IsCreature = true, Blueprint = "Some Trader" };
            Check(AutopilotImportantTargetSignals.IsMerchantIdentity(merchant)
                && !AutopilotImportantTargetSignals.IsMerchantIdentity(namedGuess),
                "merchant identity uses vanilla IsMerchant rather than blueprint substring guesses");
            Check(!AutopilotImportantTargetSignals.IsMerchantIdentity(
                    new GameObject { Blueprint = "Wild Water Merchant" }),
                "a merchant-like display name or blueprint does not override vanilla IsMerchant");

            GameObject restocker = new GameObject().AddPart(new GenericInventoryRestocker());
            GameObject stringRestocker = new GameObject();
            stringRestocker.Signals.Add("Restocker");
            Check(AutopilotImportantTargetSignals.IsRestocker(restocker)
                && !AutopilotImportantTargetSignals.IsRestocker(stringRestocker),
                "restocks requires GenericInventoryRestocker");
            Check(AutopilotImportantTargetSignals.IsRitual(
                    new GameObject().AddPart(new GivesRep()))
                && !AutopilotImportantTargetSignals.IsRitual(
                    new GameObject { }.Also(obj => obj.Signals.Add("WaterRitualLiquid"))),
                "ritual requires GivesRep rather than ritual-adjacent tags");

            GameObject propertyTrainer = new GameObject().AddPart(new GivesRep());
            propertyTrainer.Strings["WaterRitual_Skill"] = "CookingAndGathering";
            Check(!AutopilotImportantTargetSignals.TryResolveTrainerSkill(propertyTrainer, out _),
                "trainer resolution fails closed before the non-display catalog is published");
            Check(!AutopilotImportantSignalCatalog.TryLoad(out string emptyCatalogError)
                    && !string.IsNullOrEmpty(emptyCatalogError)
                    && !AutopilotImportantSignalCatalog.TryGet(out _),
                "empty vanilla skill/faction registries remain unpublished and retryable");

            SkillFactory.Factory.Register("CookingAndGathering");
            XRL.World.Factions.Entries["test faction"] = new XRL.World.Faction
            {
                WaterRitualSkill = "Unknown",
                WaterRitualAltSkill = "CookingAndGathering"
            };
            XRL.World.Factions.Entries["record faction"] = new XRL.World.Faction
            {
                WaterRitualSkill = "CookingAndGathering"
            };
            Check(AutopilotImportantSignalCatalog.TryLoad(out string catalogError)
                && catalogError == null,
                "faction and skill catalogs publish before trainer resolution");
            Check(AutopilotImportantTargetSignals.TryResolveTrainerSkill(propertyTrainer, out _),
                "trainer resolves a valid WaterRitual_Skill property");
            propertyTrainer.Signals.Add("property:WaterRitualNoSellSkill");
            Check(!AutopilotImportantTargetSignals.TryResolveTrainerSkill(propertyTrainer, out _),
                "WaterRitualNoSellSkill vetoes trainer resolution");
            propertyTrainer.Signals.Remove("property:WaterRitualNoSellSkill");
            propertyTrainer.Signals.Add("WaterRitualNoSellSkill");
            Check(AutopilotImportantTargetSignals.TryResolveTrainerSkill(propertyTrainer, out _),
                "a same-named tag does not impersonate the vanilla NoSell property");
            propertyTrainer.Strings["WaterRitual_Skill"] = " CookingAndGathering";
            Check(!AutopilotImportantTargetSignals.TryResolveTrainerSkill(propertyTrainer, out _),
                "explicit skill overrides are matched raw and never trimmed into validity");

            GameObject factionTrainer = new GameObject
            {
                PrimaryFaction = "test faction",
                AltBehavior = true
            }.AddPart(new GivesRep());
            Check(AutopilotImportantTargetSignals.TryResolveTrainerSkill(factionTrainer, out _),
                "trainer follows the vanilla alternate-faction skill branch");
            GameObject recordTrainer = new GameObject
            {
                PrimaryFaction = "missing faction"
            }.AddPart(new GivesRep()).AddPart(new WaterRitualRecord { faction = "record faction" });
            Check(AutopilotImportantTargetSignals.TryResolveTrainerSkill(recordTrainer, out _),
                "an existing WaterRitualRecord faction precedes the base primary faction");
            GameObject emptyXTagTrainer = new GameObject
            {
                PrimaryFaction = "record faction"
            }.AddPart(new GivesRep());
            emptyXTagTrainer.Strings["WaterRitual/SellSkill"] = string.Empty;
            Check(!AutopilotImportantTargetSignals.TryResolveTrainerSkill(emptyXTagTrainer, out _),
                "an explicit empty SellSkill xTag terminates the vanilla fallback chain");
            Check(!AutopilotImportantTargetSignals.TryResolveTrainerSkill(
                    new GameObject { IsCreature = true }, out _),
                "objects without GivesRep are never trainers");

            GameObject questItemGuess = new GameObject();
            questItemGuess.Signals.Add("QuestItem");
            Check(AutopilotImportantTargetSignals.ResolveQuest(questItemGuess, game)
                    == AutopilotImportantTargetKind.None,
                "bare QuestItem never implies an active quest relation");
            GameObject questPart = new GameObject().AddPart(new CompleteQuestOnTaken
            {
                Quest = "Q",
                QuestStep = "Open"
            });
            Check((AutopilotImportantTargetSignals.ResolveQuest(questPart, game)
                    & AutopilotImportantTargetKind.Quest) != 0,
                "an explicit unfinished CompleteQuestOnTaken relation maps to quest");
        }

        private static string Read(string scripts, string name)
        {
            return File.ReadAllText(Path.Combine(scripts, name));
        }

        private static string Slice(string source, string start, string end)
        {
            int startIndex = source.IndexOf(start, StringComparison.Ordinal);
            int endIndex = startIndex < 0
                ? -1
                : source.IndexOf(end, startIndex, StringComparison.Ordinal);
            Require(startIndex >= 0 && endIndex > startIndex,
                "Could not isolate source section " + start + ".");
            return source.Substring(startIndex, endIndex - startIndex);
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

    internal static class TestExtensions
    {
        public static T Also<T>(this T value, Action<T> action)
        {
            action(value);
            return value;
        }
    }
}
