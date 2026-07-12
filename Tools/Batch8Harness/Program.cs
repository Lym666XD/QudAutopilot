using System.Text.RegularExpressions;
using QudAutopilot;
using XRL;
using XRL.World;
using XRL.World.Capabilities;

namespace Batch8Harness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 59;
        private static int _passed;
        private static string _root;

        private static int Main(string[] args)
        {
            try
            {
                _root = args.Length > 0
                    ? Path.GetFullPath(args[0])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

                TestZoneScheduling();
                TestRestScheduling();
                TestThreatAndCombinedScheduling();
                TestSourceBoundaries();

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, observed " + _passed + ".");
                Console.WriteLine("Batch 8 harness: " + _passed + "/" + ExpectedAssertions
                    + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 8 harness failed after " + _passed + " assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestZoneScheduling()
        {
            Context context = Reset("zone-a", arm: false);
            Zone zoneA = context.Player.CurrentZone;
            AutopilotTidyScheduler.ObserveZoneChange(null, zoneA);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "initial playable-zone observation establishes a baseline without running Tidy");

            AutopilotTidyScheduler.ObserveZoneChange(zoneA, zoneA);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "same zone object reactivation is ignored");

            Zone rebuiltA = Local("zone-a");
            AutopilotTidyScheduler.ObserveZoneChange(zoneA, rebuiltA);
            context.Player.CurrentZone = rebuiltA;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "same ZoneID rebuild is ignored");

            Zone zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(rebuiltA, zoneB);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "zone callback only queues and never mutates inventory in SetActiveZone");
            context.Player.CurrentZone = zoneB;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("zone-a -> zone-b", StringComparison.Ordinal),
                "real playable ZoneID change runs once at the next player-turn boundary");
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "zone pending is consumed exactly once");

            Zone world = World();
            AutopilotTidyScheduler.ObserveZoneChange(zoneB, world);
            context.Player.CurrentZone = world;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "entering the world map is not a Tidy trigger");

            Zone zoneC = Local("zone-c");
            AutopilotTidyScheduler.ObserveZoneChange(world, zoneC);
            context.Player.CurrentZone = zoneC;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 2
                && AutopilotTidyPack.Reasons[1].Contains("zone-b -> zone-c", StringComparison.Ordinal),
                "world map to a different last-playable ZoneID triggers once");

            AutopilotTidyScheduler.ObserveZoneChange(zoneC, world);
            AutopilotTidyScheduler.ObserveZoneChange(world, Local("zone-c"));
            context.Player.CurrentZone = Local("zone-c");
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 2,
                "local-world-same-local rebuild does not mimic travel");

            context = Reset("zone-a", arm: false);
            zoneA = context.Player.CurrentZone;
            world = World();
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(zoneA, world);
            AutopilotTidyScheduler.ObserveZoneChange(world, zoneB);
            context.Player.CurrentZone = zoneB;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "all zone callbacks before the first live player turn remain load/setup baselines");

            context = Reset("zone-a");
            zoneA = context.Player.CurrentZone;
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(zoneA, zoneB);
            context.Game = new XRLGame { GameID = "save-b", Turns = 0 };
            The.Game = context.Game;
            context.Player.CurrentZone = zoneB;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "GameID/reference change clears a prior save's pending zone trigger");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            The.Game = new XRLGame { GameID = context.Game.GameID, Turns = 0 };
            context.Player.CurrentZone = zoneB;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "a new game object with the same GameID still clears process-only pending state");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Game.GameID = "mutated-save-id";
            context.Player.CurrentZone = zoneB;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "an in-place GameID change clears process-only pending state");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Player.CurrentZone = World();
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            context.Player.CurrentZone = zoneB;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "non-playable consumption clears pending instead of retrying later");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Player.CurrentZone = zoneB;
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "a zone change observed while disabled is never queued for later replay");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Player.CurrentZone = zoneB;
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "default-off/disabled toggle clears an occurrence without delayed replay");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Player.CurrentZone = zoneB;
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            AutopilotTidyScheduler.OnAutoToggleChanged(enabled: false);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "turning the feature off clears an already queued zone occurrence");

            context = Reset("zone-a");
            zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Player.CurrentZone = zoneB;
            AutoAct.Setting = "o";
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            AutoAct.Setting = string.Empty;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "a busy AutoAct boundary consumes and skips the occurrence without a delayed retry");
        }

        private static void TestRestScheduling()
        {
            Check(AutopilotTidyScheduler.IsTrackedRestSetting("r")
                && AutopilotTidyScheduler.IsTrackedRestSetting("r+")
                && AutopilotTidyScheduler.IsTrackedRestSetting("z"),
                "only the three accepted rest session codes are recognized positively");
            Check(!AutopilotTidyScheduler.IsTrackedRestSetting(".")
                && !AutopilotTidyScheduler.IsTrackedRestSetting(".20")
                && !AutopilotTidyScheduler.IsTrackedRestSetting(".100")
                && !AutopilotTidyScheduler.IsTrackedRestSetting("o")
                && !AutopilotTidyScheduler.IsTrackedRestSetting(null),
                "single/N-turn waits, ongoing actions, and null are not tracked rest");

            Context context = Reset("zone-a");
            ChangeSetting("r");
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "rest canceled before a completed player PassTurn does not trigger");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            ChangeSetting(string.Empty);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "completed rest only queues during the AutoAct setter callback");
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("rest r", StringComparison.Ordinal),
                "rest-until-healed completion runs Tidy once at the next boundary");
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "rest pending is consumed exactly once");

            context = Reset("zone-a");
            ChangeSetting("r+");
            Pass(context.Player);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("rest r+", StringComparison.Ordinal),
                "rest-until-party-healed is tracked");

            context = Reset("zone-a");
            ChangeSetting("z");
            Pass(context.Player);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("rest z", StringComparison.Ordinal),
                "rest-until-morning is tracked");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            ChangeSetting("r+");
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("rest r+", StringComparison.Ordinal),
                "r-to-r+ transition retains the same session's completed PassTurn");

            context = Reset("zone-a");
            GameObject companion = new GameObject { Player = false, CurrentZone = context.Player.CurrentZone };
            ChangeSetting("r");
            Pass(companion);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "a non-player PassTurn cannot make the rest session eligible");

            context = Reset("zone-a");
            Pass(context.Player);
            ChangeSetting("r");
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "a PassTurn before the rest session does not count");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            ChangeSetting(string.Empty);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "rest occurrence while toggle is disabled is not replayed later");

            context = Reset("zone-a");
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "enabling during a rest that began disabled does not retroactively qualify it");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            AutopilotTidyScheduler.OnAutoToggleChanged(enabled: false);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "turning auto Tidy off during rest permanently cancels that session's eligibility");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = false;
            ChangeSetting(string.Empty);
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "a rest that ends while disabled is not queued if the feature is re-enabled before consumption");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            The.Game = new XRLGame { GameID = context.Game.GameID, Turns = 0 };
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "an active rest session cannot cross into a replacement game object");
        }

        private static void TestThreatAndCombinedScheduling()
        {
            Context context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyScheduler.CancelActiveRestForThreat(true);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "explicit threat cancellation prevents a rest trigger");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyThreatInterruptPatch.Prefix(__3: false);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "ordinary/manual Interrupt remains a valid rest-after signal");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyThreatInterruptPatch.Prefix(__3: true);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "IsThreat Interrupt clears the active rest occurrence");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyObjectInterruptPatch.Prefix(new GameObject(), __2: true);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 0,
                "object/hostile Interrupt clears the active rest occurrence");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyObjectInterruptPatch.Prefix(new GameObject(), __2: false);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "a non-threat object Interrupt remains a valid rest-after signal");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyHostileInterruptPatch.Prefix(out bool wasRest);
            ChangeSetting(string.Empty);
            AutopilotTidyHostileInterruptPatch.Postfix(__result: true, __state: wasRest);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(wasRest && AutopilotTidyPack.Reasons.Count == 0,
                "CheckHostileInterrupt clears a rest pending queued by the inner Interrupt");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            AutopilotTidyHostileInterruptPatch.Prefix(out wasRest);
            ChangeSetting(string.Empty);
            AutopilotTidyHostileInterruptPatch.Postfix(__result: false, __state: wasRest);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "non-hostile CheckHostileInterrupt result does not discard manual/natural rest completion");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            Event damageEvent = new Event();
            damageEvent.SetParameter("Damage", new Damage { Amount = 3 });
            XRL.World.Parts.Physics playerPhysics = new XRL.World.Parts.Physics
            {
                ParentObject = context.Player
            };
            AutopilotTidyDamageInterruptPatch.Prefix(playerPhysics, out bool playerWasResting);
            ChangeSetting(string.Empty);
            AutopilotTidyDamageInterruptPatch.Postfix(
                __0: damageEvent,
                __result: true,
                __state: playerWasResting);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(playerWasResting && AutopilotTidyPack.Reasons.Count == 0,
                "positive player damage cancels a rest completion even through a plain vanilla Interrupt");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            damageEvent = new Event();
            damageEvent.SetParameter("Damage", new Damage { Amount = 0 });
            playerPhysics = new XRL.World.Parts.Physics { ParentObject = context.Player };
            AutopilotTidyDamageInterruptPatch.Prefix(playerPhysics, out playerWasResting);
            ChangeSetting(string.Empty);
            AutopilotTidyDamageInterruptPatch.Postfix(
                __0: damageEvent,
                __result: true,
                __state: playerWasResting);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "zero damage does not misclassify a natural/manual rest exit as danger");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            damageEvent = new Event();
            damageEvent.SetParameter("Damage", new Damage { Amount = 3 });
            playerPhysics = new XRL.World.Parts.Physics { ParentObject = context.Player };
            AutopilotTidyDamageInterruptPatch.Prefix(playerPhysics, out playerWasResting);
            ChangeSetting(string.Empty);
            AutopilotTidyDamageInterruptPatch.Postfix(
                __0: damageEvent,
                __result: false,
                __state: playerWasResting);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1,
                "a failed vanilla damage transaction does not discard an otherwise valid rest exit");

            context = Reset("zone-a");
            ChangeSetting("r");
            Pass(context.Player);
            GameObject other = new GameObject { Player = false, CurrentZone = context.Player.CurrentZone };
            XRL.World.Parts.Physics otherPhysics = new XRL.World.Parts.Physics { ParentObject = other };
            AutopilotTidyDamageInterruptPatch.Prefix(otherPhysics, out bool otherWasResting);
            ChangeSetting(string.Empty);
            AutopilotTidyDamageInterruptPatch.Postfix(
                __0: damageEvent,
                __result: true,
                __state: otherWasResting);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(!otherWasResting && AutopilotTidyPack.Reasons.Count == 1,
                "damage to another object cannot cancel the player's rest trigger");

            context = Reset("zone-a");
            Zone threatZoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, threatZoneB);
            context.Player.CurrentZone = threatZoneB;
            ChangeSetting("r");
            Pass(context.Player);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.CancelActiveRestForThreat(restWasActive: true);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("zone change", StringComparison.Ordinal)
                && !AutopilotTidyPack.Reasons[0].Contains("rest r", StringComparison.Ordinal),
                "a late threat removes only the rest reason and preserves an independent zone trigger");

            context = Reset("zone-a");
            Zone zoneB = Local("zone-b");
            AutopilotTidyScheduler.ObserveZoneChange(context.Player.CurrentZone, zoneB);
            context.Player.CurrentZone = zoneB;
            ChangeSetting("z");
            Pass(context.Player);
            ChangeSetting(string.Empty);
            AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            Check(AutopilotTidyPack.Reasons.Count == 1
                && AutopilotTidyPack.Reasons[0].Contains("zone change", StringComparison.Ordinal)
                && AutopilotTidyPack.Reasons[0].Contains("rest z", StringComparison.Ordinal),
                "zone and rest reasons coalesce into one Tidy request");
        }

        private static void TestSourceBoundaries()
        {
            string scheduler = Read("Scripts/AutopilotTidyScheduler.cs");
            string tidy = Read("Scripts/AutopilotTidyPack.cs");
            string pickup = Read("Scripts/AutopilotPickupAction.cs");
            string pickupEntry = Read("Scripts/AutopilotPickup.cs");
            string runtime = Read("Scripts/AutopilotRuntimePlayerTurn.cs");
            string settings = Read("Scripts/AutopilotAutomationSettings.cs");
            string repository = Read("Scripts/AutopilotConfigRepository.cs");
            string router = Read("Scripts/QudAutopilot.cs");
            string allScripts = string.Join(
                "\n",
                Directory.GetFiles(Path.Combine(_root, "Scripts"), "*.cs")
                    .Select(File.ReadAllText));

            Check(!tidy.Contains("TryRunAfterPickup", StringComparison.Ordinal)
                && !pickup.Contains("AutopilotTidyPack", StringComparison.Ordinal)
                && !pickupEntry.Contains("AutopilotTidyPack", StringComparison.Ordinal)
                && Regex.Matches(allScripts, "AutopilotTidyPack\\.TryRunScheduled").Count == 1,
                "pickup-finalization Tidy path is removed rather than silently gated");
            int manualStart = tidy.IndexOf("public static void RunManual", StringComparison.Ordinal);
            int scheduledStart = tidy.IndexOf("public static void TryRunScheduled", StringComparison.Ordinal);
            Check(manualStart >= 0
                && scheduledStart > manualStart
                && !tidy.Substring(manualStart, scheduledStart - manualStart)
                    .Contains("AutoTidyAfterZoneOrRest", StringComparison.Ordinal)
                && router.Contains("AutopilotTidyPack.RunManual", StringComparison.Ordinal),
                "manual Tidy button remains available independently");
            int v1UpgradeStart = settings.IndexOf("if (sourceVersion == 1)", StringComparison.Ordinal);
            int v1UpgradeEnd = settings.IndexOf(
                "settings.Trade.HideEmptyTradeConversationOption",
                v1UpgradeStart,
                StringComparison.Ordinal);
            string v1Upgrade = v1UpgradeStart >= 0 && v1UpgradeEnd > v1UpgradeStart
                ? settings.Substring(v1UpgradeStart, v1UpgradeEnd - v1UpgradeStart)
                : string.Empty;
            Check(settings.Contains("AutoTidyAfterZoneOrRest { get; set; } = false", StringComparison.Ordinal)
                && repository.Contains("version == 1 ? \"autoTidyAfterPickup\"", StringComparison.Ordinal)
                && v1Upgrade.Contains("settings.Tidy.AutoTidyAfterZoneOrRest = false", StringComparison.Ordinal)
                && !settings.Contains("public bool AutoTidyAfterPickup", StringComparison.Ordinal)
                && !router.Contains("IsAutoTidyAfterPickup", StringComparison.Ordinal),
                "new toggle defaults off, v1 input remains migratable, and retired runtime symbols are removed");
            Check(scheduler.Contains("\"set_Setting\"", StringComparison.Ordinal)
                && scheduler.Contains("new Type[] { typeof(string) }", StringComparison.Ordinal)
                && scheduler.Contains("[HarmonyPatch(typeof(GameObject), nameof(GameObject.PassTurn))]", StringComparison.Ordinal),
                "rest session and completed player action use exact vanilla setter/PassTurn signals");
            Check(scheduler.Contains("nameof(AutoAct.CheckHostileInterrupt)", StringComparison.Ordinal)
                && Regex.Matches(scheduler, "nameof\\(AutoAct.Interrupt\\)").Count == 2,
                "hostile and both threat Interrupt paths can cancel only the rest reason");
            Check(scheduler.Contains("nameof(Physics.ProcessTakeDamage)", StringComparison.Ordinal)
                && scheduler.Contains("damage.Amount > 0", StringComparison.Ordinal),
                "actual positive player damage covers vanilla plain-Interrupt rest cancellation");
            Check(scheduler.Contains("[HarmonyPatch(\"SetActiveZone\", new Type[] { typeof(Zone) })]", StringComparison.Ordinal)
                && scheduler.Contains("_lastPlayableZoneId", StringComparison.Ordinal)
                && scheduler.Contains("_zoneTriggersArmed", StringComparison.Ordinal),
                "zone scheduling distinguishes load baseline, world map, rebuild, and real playable ID changes");
            Check(runtime.Contains("AutopilotTidyScheduler.OnPlayerTurn(The.Player)", StringComparison.Ordinal)
                && scheduler.IndexOf("ClearPendingLocked();", StringComparison.Ordinal)
                    < scheduler.IndexOf("AutopilotTidyPack.TryRunScheduled", StringComparison.Ordinal),
                "next PlayerTurn consumes pending before any fallible automation call");
            Check(scheduler.Contains("string.IsNullOrEmpty(AutoAct.Setting)", StringComparison.Ordinal)
                && scheduler.Contains("!playable || !autoActIdle", StringComparison.Ordinal),
                "scheduled Tidy runs only at a playable idle AutoAct boundary");
            Check(scheduler.Contains("AutopilotOption.IsAutoTidyAfterZoneOrRest", StringComparison.Ordinal)
                && scheduler.Contains("_restAutoEnabledAtStart", StringComparison.Ordinal)
                && scheduler.Contains("OnAutoToggleChanged", StringComparison.Ordinal)
                && settings.Contains("if (Save(settings))", StringComparison.Ordinal)
                && settings.Contains("AutopilotTidyScheduler.OnAutoToggleChanged(enabled)", StringComparison.Ordinal)
                && tidy.Contains("settings.Tidy.AutoTidyAfterZoneOrRest", StringComparison.Ordinal),
                "queue, rest-session, toggle-cancel, consume, and request snapshot gates share one setting");
            Check(scheduler.Contains("!ReferenceEquals(__instance, The.Player)", StringComparison.Ordinal)
                && scheduler.Contains("IsTrackedRestSetting(AutoAct.Setting)", StringComparison.Ordinal),
                "global PassTurn postfix exits before scheduler locking for NPC and non-rest traffic");
            Check(!scheduler.Contains("AddPart", StringComparison.Ordinal)
                && !scheduler.Contains("AddEffect", StringComparison.Ordinal)
                && !scheduler.Contains("AddActivatedAbility", StringComparison.Ordinal)
                && !scheduler.Contains("SetIntProperty", StringComparison.Ordinal)
                && !scheduler.Contains("GameObject.ID", StringComparison.Ordinal),
                "Tidy scheduling is process-only and adds no save object footprint");
        }

        private static Context Reset(string zoneId, bool arm = true)
        {
            The.Game = null;
            The.Player = null;
            AutopilotTidyScheduler.OnPlayerTurn(null);

            Context context = new Context
            {
                Game = new XRLGame { GameID = Guid.NewGuid().ToString("N"), Turns = 0 },
                Player = new GameObject { Player = true, CurrentZone = Local(zoneId) }
            };
            The.Game = context.Game;
            The.Player = context.Player;
            AutoAct.Setting = string.Empty;
            AutopilotOption.IsAutoTidyAfterZoneOrRest = true;
            AutopilotTidyPack.Reasons.Clear();
            AutopilotTidyPack.Actors.Clear();
            AutopilotRuntimeFailureBoundary.Reports = 0;
            if (arm)
            {
                AutopilotTidyScheduler.OnPlayerTurn(context.Player);
            }
            return context;
        }

        private static void ChangeSetting(string next)
        {
            AutopilotTidyAutoActSettingPatch.Prefix(next);
            AutoAct.Setting = next;
        }

        private static void Pass(GameObject actor)
        {
            AutopilotTidyPassTurnPatch.Postfix(actor);
        }

        private static Zone Local(string id)
        {
            return new Zone { ZoneID = id, WorldMap = false };
        }

        private static Zone World()
        {
            return new Zone { ZoneID = "JoppaWorld", WorldMap = true };
        }

        private static string Read(string relative)
        {
            return File.ReadAllText(Path.Combine(_root, relative));
        }

        private static void Check(bool condition, string message)
        {
            Require(condition, "Assertion " + (_passed + 1) + " failed: " + message);
            _passed++;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private sealed class Context
        {
            public XRLGame Game;
            public GameObject Player;
        }
    }
}
