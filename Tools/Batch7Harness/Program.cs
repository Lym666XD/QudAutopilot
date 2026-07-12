using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using HarmonyLib;
using QudAutopilot;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace Batch7Harness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 56;
        private static int _passed;
        private static string _root;

        private static int Main(string[] args)
        {
            try
            {
                _root = args.Length > 0
                    ? Path.GetFullPath(args[0])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
                AutopilotPaths.Root = Path.Combine(
                    Path.GetTempPath(),
                    "QudAutopilot-Batch7-" + Guid.NewGuid().ToString("N"));

                TestOptionsAndWatervine();
                TestBlockedPathWindow();
                TestContextAndTranspiler();
                TestExternalLogger();
                TestSourceBoundaries();

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, observed " + _passed + ".");
                Console.WriteLine("Batch 7 harness: " + _passed + "/" + ExpectedAssertions
                    + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 7 harness failed after " + _passed + " assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
            finally
            {
                try
                {
                    if (!string.IsNullOrEmpty(AutopilotPaths.Root)
                        && Directory.Exists(AutopilotPaths.Root))
                    {
                        Directory.Delete(AutopilotPaths.Root, recursive: true);
                    }
                }
                catch
                {
                }
            }
        }

        private static void TestOptionsAndWatervine()
        {
            ResetRuntime();
            AutopilotVanillaMessageOptions.Refresh();
            Check(!AutopilotVanillaMessageOptions.HideRoutineWatervine
                && !AutopilotVanillaMessageOptions.DeduplicateBlockedPath,
                "both vanilla-message filters default off");

            Options.Values[AutopilotOption.HideRoutineWatervinePassBy] = "Yes";
            AutopilotVanillaMessageOptions.Refresh();
            Check(AutopilotVanillaMessageOptions.HideRoutineWatervine
                && !AutopilotVanillaMessageOptions.DeduplicateBlockedPath,
                "watervine and blocked-path switches are independent");

            GameObject ordinary = new GameObject { Blueprint = "Watervine" };
            GameObject gnawed = new GameObject { Blueprint = "Gnawed Watervine" };
            GameObject bloody = new GameObject { Blueprint = "Clue_BloodyWatervine" };
            Check(AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(ordinary),
                "exact ordinary Watervine is eligible");
            Check(!AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(gnawed)
                && !AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(bloody),
                "unusual and quest-significant watervine blueprints remain visible");
            Check(!AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(
                    new GameObject
                    {
                        Blueprint = "Watervine",
                        SeenMessageProperty = true
                    }),
                "runtime SeenMessage on an exact Watervine remains visible");
            Check(!AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(
                    new GameObject
                    {
                        Blueprint = "Watervine",
                        Important = true
                    }),
                "important, quest, storied, or player-marked exact Watervine remains visible");
            Check(!AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(
                    new GameObject
                    {
                        Blueprint = "Watervine",
                        Brain = new Brain()
                    }),
                "a runtime creature/Brain using the exact Watervine blueprint remains visible");
            Check(!AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(null),
                "null pass-by object fails open");

            bool skip = false;
            AutopilotWatervinePassByPatch.Postfix(ordinary, ref skip);
            Check(skip, "SkipInPassingBy postfix hides the exact routine object");
            skip = false;
            AutopilotWatervinePassByPatch.Postfix(gnawed, ref skip);
            Check(!skip, "SkipInPassingBy postfix preserves unusual variants");
            skip = true;
            AutopilotWatervinePassByPatch.Postfix(ordinary, ref skip);
            Check(skip, "postfix never reverses a vanilla skip decision");

            Options.Values[AutopilotOption.Enabled] = "No";
            Options.Values[AutopilotOption.DeduplicateBlockedPathMessages] = "Yes";
            AutopilotVanillaMessageOptions.Refresh();
            Check(!AutopilotVanillaMessageOptions.HideRoutineWatervine
                && !AutopilotVanillaMessageOptions.DeduplicateBlockedPath,
                "master switch disables both filters");

            Options.Throw = true;
            AutopilotVanillaMessageOptions.Refresh();
            Check(!AutopilotVanillaMessageOptions.HideRoutineWatervine
                && !AutopilotVanillaMessageOptions.DeduplicateBlockedPath,
                "option-read failure preserves vanilla behavior");
        }

        private static void TestBlockedPathWindow()
        {
            ResetRuntime();
            GameObject player = Player("zone-a");
            GameObject blocker = new GameObject { Blueprint = "Wall" };
            const string message = "The way is blocked by a wall.";
            AutopilotVanillaMessageOptions.Refresh();
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player)
                && !AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "default-off blocked-path filter leaves every repeat to vanilla");

            Options.Values[AutopilotOption.DeduplicateBlockedPathMessages] = "Yes";
            AutopilotVanillaMessageOptions.Refresh();

            The.Game.Turns = 100;
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "first ordinary blocked-path line is shown");
            Check(AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "same-turn exact repeat is suppressed");
            The.Game.Turns = 103;
            Check(AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "same context remains suppressed through the three-turn window");
            The.Game.Turns = 104;
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "window is measured from the last displayed line and emits a sparse reminder");

            GameObject otherBlocker = new GameObject { Blueprint = "Wall" };
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, otherBlocker, player),
                "a distinct blocker object is not collapsed by matching prose");
            player.CurrentCell.ParentZone.ZoneID = "zone-b";
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, otherBlocker, player),
                "zone change resets the effective duplicate context");
            The.Game.GameID = "save-b";
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, otherBlocker, player),
                "save GameID change resets the effective duplicate context");
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    "The way is blocked by an engraved wall.", otherBlocker, player),
                "different ordinary blocked-path text remains independently visible");
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    "OUCH! You collide with a wall.", otherBlocker, player),
                "forced-collision text is never filtered");

            GameObject nonPlayer = new GameObject
            {
                Player = false,
                CurrentCell = player.CurrentCell
            };
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, otherBlocker, nonPlayer),
                "non-player movement is never filtered");
            The.Game.GameID = null;
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, otherBlocker, player),
                "missing save identity fails open");

            The.Game.GameID = "save-a";
            player.CurrentCell.ParentZone.ZoneID = "zone-a";
            The.Game.Turns = 200;
            AutopilotVanillaMessageFilters.ResetBlockedPathWindow();
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "explicit reset starts a new window");
            Options.Values[AutopilotOption.DeduplicateBlockedPathMessages] = "No";
            AutopilotVanillaMessageOptions.Refresh();
            Options.Values[AutopilotOption.DeduplicateBlockedPathMessages] = "Yes";
            AutopilotVanillaMessageOptions.Refresh();
            Check(!AutopilotVanillaMessageFilters.ShouldSuppressBlockedPathMessage(
                    message, blocker, player),
                "turning the option off clears pending duplicate state");
        }

        private static void TestContextAndTranspiler()
        {
            ResetRuntime();
            Options.Values[AutopilotOption.DeduplicateBlockedPathMessages] = "Yes";
            AutopilotVanillaMessageOptions.Refresh();
            GameObject player = Player("zone-a");
            GameObject outerBlocker = new GameObject { Blueprint = "Outer" };
            GameObject innerBlocker = new GameObject { Blueprint = "Inner" };
            Physics outer = new Physics { ParentObject = outerBlocker };
            Physics inner = new Physics { ParentObject = innerBlocker };
            ObjectEnteringCellEvent e = new ObjectEnteringCellEvent { Object = player };

            AutopilotVanillaMessageFilters.BeginBlockedPathContext(outer, e, out var outerState);
            AutopilotVanillaMessageFilters.BeginBlockedPathContext(inner, e, out var innerState);
            AutopilotVanillaMessageFilters.EndBlockedPathContext(innerState);
            XRL.World.IComponent<GameObject>.PlayerMessages.Clear();
            AutopilotVanillaMessageFilters.AddBlockedPathMessage(
                "The way is blocked by the outer wall.", null, true);
            AutopilotVanillaMessageFilters.AddBlockedPathMessage(
                "The way is blocked by the outer wall.", null, true);
            AutopilotVanillaMessageFilters.EndBlockedPathContext(outerState);
            Check(XRL.World.IComponent<GameObject>.PlayerMessages.Count == 1,
                "nested handler context restores the outer blocker and suppresses only its repeat");

            MethodInfo originalCall = typeof(XRL.World.IComponent<GameObject>).GetMethod(
                nameof(XRL.World.IComponent<GameObject>.AddPlayerMessage));
            List<CodeInstruction> input = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldstr, "The way is blocked by "),
                new CodeInstruction(OpCodes.Call, typeof(string).GetMethod(
                    nameof(string.Concat), new Type[] { typeof(string), typeof(string) })),
                new CodeInstruction(OpCodes.Ldnull),
                new CodeInstruction(OpCodes.Ldc_I4_1),
                new CodeInstruction(OpCodes.Call, originalCall)
            };
            List<CodeInstruction> output =
                AutopilotBlockedPathMessagePatch.Transpiler(input).ToList();
            Check(output.Count == input.Count
                && ReferenceEquals(output[4].operand, typeof(AutopilotVanillaMessageFilters).GetMethod(
                    nameof(AutopilotVanillaMessageFilters.AddBlockedPathMessage))),
                "transpiler replaces only the same-signature message call without changing stack shape");

            MetricsManager.ErrorCalls = 0;
            List<CodeInstruction> missingAnchor = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldstr, "different message"),
                new CodeInstruction(OpCodes.Call, originalCall)
            };
            List<CodeInstruction> preserved =
                AutopilotBlockedPathMessagePatch.Transpiler(missingAnchor).ToList();
            Check(ReferenceEquals(preserved[1].operand, originalCall)
                && MetricsManager.ErrorCalls == 1,
                "missing IL anchor fails open to the original call");

            MetricsManager.ErrorCalls = 0;
            List<CodeInstruction> ambiguous = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldstr, "The way is blocked by "),
                new CodeInstruction(OpCodes.Ldstr, "The way is blocked by "),
                new CodeInstruction(OpCodes.Call, originalCall)
            };
            preserved = AutopilotBlockedPathMessagePatch.Transpiler(ambiguous).ToList();
            Check(ReferenceEquals(preserved[2].operand, originalCall)
                && MetricsManager.ErrorCalls == 1,
                "ambiguous IL anchors also fail open");
        }

        private static void TestExternalLogger()
        {
            ResetLogger();
            AutopilotLog.Info("repeat-alpha");
            AutopilotLog.Info("repeat-alpha");
            string beforeFlush = AutopilotLog.GetRecentText(100);
            Check(Count(beforeFlush, "repeat-alpha") == 1
                && !beforeFlush.Contains("Suppressed 1", StringComparison.Ordinal),
                "duplicate returns before producing a summary or second line");

            AutopilotLog.Info("next-beta");
            string afterFlush = AutopilotLog.GetRecentText(100);
            Check(Count(afterFlush, "repeat-alpha") == 2
                && Count(afterFlush, "next-beta") == 1
                && afterFlush.Contains("Suppressed 1 duplicate log line(s)", StringComparison.Ordinal),
                "next distinct line flushes one suppression summary before itself");

            AutopilotLog.Warn("warn-repeat");
            AutopilotLog.Warn("warn-repeat");
            string warnings = AutopilotLog.GetRecentText(100);
            Check(Count(warnings, "warn-repeat") == 2,
                "warnings are never suppressed");

            AutopilotLog.Info("multi\nline");
            AutopilotLog.Info("multi\nline");
            string multiline = AutopilotLog.GetRecentText(100);
            Check(Count(multiline, "multi\nline") == 2,
                "multi-line reports are never suppressed");

            AutopilotLog.Info("forced-repeat", force: true);
            AutopilotLog.Info("forced-repeat", force: true);
            string forced = AutopilotLog.GetRecentText(100);
            Check(Count(forced, "forced-repeat") == 2,
                "forced lines are never suppressed");

            string longLine = new string('x', 241);
            AutopilotLog.Info(longLine);
            AutopilotLog.Info(longLine);
            string longText = AutopilotLog.GetRecentText(100);
            Check(Count(longText, longLine) == 2,
                "long lines are never suppressed");

            AutopilotOption.IsDeduplicateLogMessages = false;
            AutopilotLog.Info("disabled-repeat");
            AutopilotLog.Info("disabled-repeat");
            Check(Count(AutopilotLog.GetRecentText(100), "disabled-repeat") == 2,
                "external logger dedup switch remains independent from vanilla filters");

            string file = File.ReadAllText(AutopilotPaths.LogFile);
            Check(file.Contains("Suppressed 1 duplicate log line(s): repeat-alpha", StringComparison.Ordinal)
                && Count(file, "warn-repeat") == 2,
                "file output preserves the same summary and unsuppressed warning behavior");

            AutopilotOption.IsDeduplicateLogMessages = true;
            AutopilotOption.IsUnityLogging = false;
            AutopilotLog.Info("cross-level");
            AutopilotLog.Debug("cross-level");
            Check(Count(AutopilotLog.GetRecentText(100), "cross-level") == 2,
                "Info and Debug lines with the same text do not suppress each other");

            AutopilotOption.IsUnityLogging = true;
            UnityEngine.Debug.Lines.Clear();
            AutopilotLog.Info("unity-alpha");
            AutopilotLog.Info("unity-alpha");
            AutopilotLog.Info("unity-beta");
            string unity = string.Join("\n", UnityEngine.Debug.Lines);
            string recent = AutopilotLog.GetRecentText(100);
            file = File.ReadAllText(AutopilotPaths.LogFile);
            Check(InOrder(unity, "unity-alpha", "Suppressed 1 duplicate", "unity-beta")
                && Count(unity, "unity-alpha") == 2
                && Count(unity, "unity-beta") == 1
                && Count(unity, "Suppressed 1 duplicate") == 1,
                "Unity mirror preserves original, suppression summary, then next-line order");
            Check(InOrder(recent, "unity-alpha", "Suppressed 1 duplicate", "unity-beta")
                && InOrder(file, "unity-alpha", "Suppressed 1 duplicate", "unity-beta"),
                "RecentLines and file preserve the same suppression-summary order");

            UnityEngine.Debug.OnWrite = () =>
            {
                UnityEngine.Debug.OnWrite = null;
                AutopilotLog.Info("recursive-unity-log");
            };
            AutopilotLog.Info("outer-unity-log");
            Check(AutopilotLog.GetRecentText(100).Contains("outer-unity-log", StringComparison.Ordinal)
                && !AutopilotLog.GetRecentText(100).Contains("recursive-unity-log", StringComparison.Ordinal),
                "ThreadStatic reentrancy guard drops a recursive Unity logging callback");

            AutopilotOption.IsUnityLogging = false;
            AutopilotOption.IsDeduplicateLogMessages = false;
            Task[] writes = Enumerable.Range(0, 8)
                .Select(i => Task.Run(() => AutopilotLog.Info("parallel-line-" + i)))
                .ToArray();
            Task.WaitAll(writes);
            recent = AutopilotLog.GetRecentText(100);
            Check(Enumerable.Range(0, 8).All(i =>
                    Count(recent, "parallel-line-" + i) == 1),
                "process-wide Gate preserves all concurrent unique writes");

            AutopilotOption.IsDeduplicateLogMessages = true;
            AutopilotLog.Info("pending-before-clear");
            AutopilotLog.Info("pending-before-clear");
            AutopilotLog.Clear();
            recent = AutopilotLog.GetRecentText(100);
            Check(!recent.Contains("pending-before-clear", StringComparison.Ordinal)
                && !recent.Contains("Suppressed 1 duplicate log line(s): pending-before-clear", StringComparison.Ordinal),
                "Clear discards both the written sample and its pending suppression state");
            AutopilotLog.StartSession("duplicate-start-a");
            AutopilotLog.StartSession("duplicate-start-b");
            Check(Count(AutopilotLog.GetRecentText(100), "session started") == 1,
                "Clear rebuilds one session and later StartSession calls remain idempotent");
        }

        private static void TestSourceBoundaries()
        {
            string filters = Read("Scripts/AutopilotVanillaMessageFilters.cs");
            string log = Read("Scripts/AutopilotLog.cs");
            string router = Read("Scripts/QudAutopilot.cs");
            string options = Read("XML/Options.xml");

            Check(!filters.Contains("Player.Messages.Terse", StringComparison.Ordinal)
                && !filters.Contains("LiquidVolume.ProcessContact", StringComparison.Ordinal)
                && !filters.Contains("Physics.EnterCell", StringComparison.Ordinal),
                "global Terse toggling and the ineffective liquid/EnterCell patches are removed");
            Check(filters.Contains("[HarmonyPatch(typeof(Physics), \"SkipInPassingBy\")]", StringComparison.Ordinal)
                && filters.Contains("obj.Blueprint, \"Watervine\", StringComparison.Ordinal", StringComparison.Ordinal),
                "watervine filtering is anchored at the vanilla per-object skip method and exact blueprint");
            Check(filters.Contains("expected exactly one ordinary blocked-path string anchor", StringComparison.Ordinal)
                && filters.Contains("Same three-argument void signature", StringComparison.Ordinal)
                && filters.Contains("return original;", StringComparison.Ordinal),
                "blocked-path transpiler validates a unique precise anchor and fails open");
            Check(filters.Contains("[HarmonyFinalizer]", StringComparison.Ordinal)
                && filters.Contains("EndBlockedPathContext(__state)", StringComparison.Ordinal),
                "thread context is restored by a Harmony finalizer on normal or exceptional exits");
            Check(filters.Contains("WeakReference _lastBlocker", StringComparison.Ordinal)
                && filters.Contains("WeakReference _lastMover", StringComparison.Ordinal)
                && filters.Contains("WeakReferenceMatches", StringComparison.Ordinal),
                "short-window cache does not keep a prior save's player or blocker graph alive");
            Check(!log.Contains("_lastSuppressionKey", StringComparison.Ordinal)
                && !log.Contains("BuildSuppressionKey", StringComparison.Ordinal),
                "logger no longer allocates a composite suppression key");
            Check(log.Contains("[ThreadStatic]", StringComparison.Ordinal)
                && log.Contains("private static bool _writing", StringComparison.Ordinal)
                && log.Contains("lock (Gate)", StringComparison.Ordinal),
                "logger retains its per-thread reentrancy guard and process-wide write gate");

            string writeBody = MethodBody(log, "private static void Write");
            int duplicateIncrement = writeBody.IndexOf(
                "_suppressedDuplicateCount++;",
                StringComparison.Ordinal);
            int duplicateReturn = duplicateIncrement < 0
                ? -1
                : writeBody.IndexOf("return;", duplicateIncrement, StringComparison.Ordinal);
            Check(duplicateIncrement >= 0
                && duplicateReturn > duplicateIncrement
                && duplicateReturn < writeBody.IndexOf("FormatLine", StringComparison.Ordinal)
                && duplicateReturn < writeBody.IndexOf("new List<LogWrite>", StringComparison.Ordinal),
                "exact duplicate hot path returns before timestamp formatting and temporary-list allocation");
            Check(Regex.Matches(options, "QudAutopilot_OptionHideRoutineWatervinePassBy").Count == 1
                && Regex.Matches(options, "QudAutopilot_OptionDeduplicateBlockedPathMessages").Count == 1
                && Regex.Matches(options, "Default=\"No\"").Count >= 3,
                "both vanilla filters have independent default-off Options.xml entries");
            Check(router.Contains("HideRoutineWatervinePassBy", StringComparison.Ordinal)
                && router.Contains("DeduplicateBlockedPathMessages", StringComparison.Ordinal)
                && router.Contains("IsDeduplicateLogMessages", StringComparison.Ordinal),
                "two vanilla filters and external log dedup remain separately addressable");
        }

        private static GameObject Player(string zoneId)
        {
            GameObject player = new GameObject
            {
                Player = true,
                Blueprint = "Player",
                CurrentCell = new Cell
                {
                    ParentZone = new Zone { ZoneID = zoneId }
                }
            };
            The.Player = player;
            The.Game = new XRLGame { GameID = "save-a", Turns = 0 };
            return player;
        }

        private static void ResetRuntime()
        {
            Options.Values.Clear();
            Options.Throw = false;
            The.Game = null;
            The.Player = null;
            MetricsManager.ErrorCalls = 0;
            XRL.World.IComponent<GameObject>.PlayerMessages.Clear();
            AutopilotVanillaMessageFilters.ResetBlockedPathWindow();
        }

        private static void ResetLogger()
        {
            Directory.CreateDirectory(AutopilotPaths.Root);
            AutopilotOption.IsDebugLogging = true;
            AutopilotOption.IsUnityLogging = false;
            AutopilotOption.IsDeduplicateLogMessages = true;
            AutopilotOption.IsVerbose = false;
            UnityEngine.Debug.Lines.Clear();
            UnityEngine.Debug.OnWrite = null;
            AutopilotLog.Clear();
        }

        private static int Count(string text, string value)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += value.Length;
            }
            return count;
        }

        private static bool InOrder(string text, string first, string second, string third)
        {
            int firstIndex = text.IndexOf(first, StringComparison.Ordinal);
            int secondIndex = firstIndex < 0
                ? -1
                : text.IndexOf(second, firstIndex + first.Length, StringComparison.Ordinal);
            int thirdIndex = secondIndex < 0
                ? -1
                : text.IndexOf(third, secondIndex + second.Length, StringComparison.Ordinal);
            return firstIndex >= 0 && secondIndex > firstIndex && thirdIndex > secondIndex;
        }

        private static string Read(string relative)
        {
            return File.ReadAllText(Path.Combine(_root, relative));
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
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
