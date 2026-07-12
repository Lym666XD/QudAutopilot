using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using XRL.World;

namespace QudAutopilot
{
    internal static class Program
    {
        private const int ExpectedAssertions = 30;
        private static int _passed;
        private static string _repositoryRoot;

        private static int Main(string[] args)
        {
            try
            {
                _repositoryRoot = Path.GetFullPath(
                    args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());

                TestItemBoundaryGates();
                TestSuccessfulAtomicCommit();
                TestFalseAndExceptionAreAtomic();
                TestReentryGuard();
                TestSourceShape();
                TestCommandsXml();

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, but executed " + _passed + ".");
                Console.WriteLine("Batch 3 autoget harness: " + _passed + "/"
                    + ExpectedAssertions + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 3 autoget harness failed after " + _passed
                    + " passed assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestItemBoundaryGates()
        {
            GameObject actor = NewObject("actor");
            GameObject item = NewObject("item");
            GameObject child = NewObject("child");
            AutoexploreObjectEvent E = NewEvent(actor, item, "Open", true);

            AutopilotAutoget.Reset();
            AutopilotAutoexploreItemEventPatch.Postfix(null, E);
            Check(AutopilotAutoget.Calls == 0 && E.Command == "Open" && E.AllowRetry,
                "null instance is ignored without changing the event");

            AutopilotAutoexploreItemEventPatch.Postfix(item, null);
            Check(AutopilotAutoget.Calls == 0,
                "null event is ignored");

            E = NewEvent(null, item, "Open", true);
            AutopilotAutoexploreItemEventPatch.Postfix(item, E);
            Check(AutopilotAutoget.Calls == 0 && E.Command == "Open" && E.AllowRetry,
                "null actor is ignored without changing the event");

            E = NewEvent(actor, null, "Open", true);
            AutopilotAutoexploreItemEventPatch.Postfix(item, E);
            Check(AutopilotAutoget.Calls == 0 && E.Command == "Open" && E.AllowRetry,
                "null item is ignored without changing the event");

            E = NewEvent(actor, actor, "Open", true);
            AutopilotAutoexploreItemEventPatch.Postfix(actor, E);
            Check(AutopilotAutoget.Calls == 0 && E.Command == "Open" && E.AllowRetry,
                "actor-item identity is ignored instead of adjusting twice");

            E = NewEvent(actor, item, "Open", true);
            AutopilotAutoexploreItemEventPatch.Postfix(actor, E);
            Check(AutopilotAutoget.Calls == 0 && E.Command == "Open" && E.AllowRetry,
                "actor event return is not treated as the item boundary");

            AutopilotAutoexploreItemEventPatch.Postfix(child, E);
            Check(AutopilotAutoget.Calls == 0 && E.Command == "Open" && E.AllowRetry,
                "nested or unrelated object returns are ignored by identity");
        }

        private static void TestSuccessfulAtomicCommit()
        {
            GameObject actor = NewObject("actor");
            GameObject item = NewObject("item");
            AutoexploreObjectEvent E = NewEvent(actor, item, null, true);
            AutopilotAutoget.Reset();
            AutopilotAutoget.Handler = delegate(
                GameObject seenActor,
                GameObject seenItem,
                ref string command,
                ref bool allowRetry)
            {
                command = "Autoget";
                allowRetry = false;
                return true;
            };

            AutopilotAutoexploreItemEventPatch.Postfix(item, E);

            Check(AutopilotAutoget.Calls == 1,
                "the exact item return invokes one rule decision");
            Check(ReferenceEquals(AutopilotAutoget.LastActor, actor)
                && ReferenceEquals(AutopilotAutoget.LastItem, item),
                "the decision receives the event actor and item");
            Check(AutopilotAutoget.LastCommand == null && AutopilotAutoget.LastAllowRetry,
                "the decision receives the original command and retry values");
            Check(E.Command == "Autoget" && !E.AllowRetry,
                "a successful decision commits both adjusted fields");
        }

        private static void TestFalseAndExceptionAreAtomic()
        {
            GameObject actor = NewObject("actor");
            GameObject item = NewObject("item");
            AutoexploreObjectEvent E = NewEvent(actor, item, "Open", true);
            AutopilotAutoget.Reset();
            AutopilotAutoget.Handler = delegate(
                GameObject seenActor,
                GameObject seenItem,
                ref string command,
                ref bool allowRetry)
            {
                command = "Autoget";
                allowRetry = false;
                return false;
            };

            AutopilotAutoexploreItemEventPatch.Postfix(item, E);
            Check(AutopilotAutoget.Calls == 1,
                "a false decision is invoked exactly once");
            Check(E.Command == "Open" && E.AllowRetry,
                "a false decision cannot commit modified local values");

            E = NewEvent(actor, item, "Open", true);
            AutopilotAutoget.Reset();
            AutopilotAutoget.Handler = delegate(
                GameObject seenActor,
                GameObject seenItem,
                ref string command,
                ref bool allowRetry)
            {
                command = "Autoget";
                allowRetry = false;
                throw new InvalidOperationException("synthetic decision failure");
            };
            bool escaped = false;
            try
            {
                AutopilotAutoexploreItemEventPatch.Postfix(item, E);
            }
            catch
            {
                escaped = true;
            }
            Check(!escaped && AutopilotAutoget.Calls == 1,
                "a decision exception never escapes the optional postfix");
            Check(E.Command == "Open" && E.AllowRetry,
                "a decision exception leaves both event fields unchanged");

            AutopilotAutoget.Handler = delegate(
                GameObject seenActor,
                GameObject seenItem,
                ref string command,
                ref bool allowRetry)
            {
                command = "Autoget";
                allowRetry = false;
                return true;
            };
            AutopilotAutoexploreItemEventPatch.Postfix(item, E);
            Check(AutopilotAutoget.Calls == 2 && E.Command == "Autoget" && !E.AllowRetry,
                "the finally block unlocks the next event after an exception");
        }

        private static void TestReentryGuard()
        {
            GameObject actor = NewObject("actor");
            GameObject item = NewObject("item");
            AutoexploreObjectEvent E = NewEvent(actor, item, null, false);
            AutopilotAutoget.Reset();
            AutopilotAutoget.Handler = delegate(
                GameObject seenActor,
                GameObject seenItem,
                ref string command,
                ref bool allowRetry)
            {
                AutopilotAutoexploreItemEventPatch.Postfix(item, E);
                command = "Autoget";
                allowRetry = false;
                return true;
            };

            AutopilotAutoexploreItemEventPatch.Postfix(item, E);
            Check(AutopilotAutoget.Calls == 1,
                "thread-local reentry is skipped rather than recursing");
            Check(E.Command == "Autoget" && !E.AllowRetry,
                "the outer decision still commits after nested reentry is skipped");
        }

        private static void TestSourceShape()
        {
            string scripts = Path.Combine(_repositoryRoot, "Scripts");
            string autoget = File.ReadAllText(Path.Combine(scripts, "AutopilotAutoget.cs"));
            string patch = File.ReadAllText(Path.Combine(
                scripts,
                "AutopilotAutoexploreItemEventPatch.cs"));
            string combined = autoget + "\n" + patch;
            string allScripts = string.Join("\n", Directory.GetFiles(scripts, "*.cs")
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(File.ReadAllText));

            Check(!combined.Contains("AutopilotAutoexploreObjectCheckPatch", StringComparison.Ordinal)
                && !combined.Contains("AutopilotAutoexploreObjectCheckForAdjacentPatch", StringComparison.Ordinal)
                && !combined.Contains("AutopilotAutoexploreObjectGetAdjacentActionPatch", StringComparison.Ordinal),
                "all three method-level autoexplore postfix classes are retired");
            Check(!combined.Contains("MakeByRefType", StringComparison.Ordinal),
                "the autoget production boundary contains no by-ref target construction");
            Check(!combined.Contains("TargetMethod", StringComparison.Ordinal),
                "the autoget production boundary contains no reflective Harmony target");
            Check(!allScripts.Contains("nameof(AutoexploreObjectEvent.Check)", StringComparison.Ordinal)
                && !allScripts.Contains("nameof(AutoexploreObjectEvent.CheckForAdjacent)", StringComparison.Ordinal)
                && !allScripts.Contains("nameof(AutoexploreObjectEvent.GetAdjacentAction)", StringComparison.Ordinal),
                "no production script patches any AutoexploreObjectEvent decision method");
            Check(!combined.Contains("TryEvaluateAutoexploreCommand", StringComparison.Ordinal),
                "the mod no longer duplicates vanilla action-property evaluation");
            Check(patch.Contains("typeof(GameObject), nameof(GameObject.HandleEvent)", StringComparison.Ordinal)
                && patch.Contains("typeof(AutoexploreObjectEvent)", StringComparison.Ordinal),
                "the sole patch target is the typed GameObject event overload");
            Check(patch.Contains("Postfix(GameObject __instance, AutoexploreObjectEvent __0)", StringComparison.Ordinal)
                && !patch.Contains("__result", StringComparison.Ordinal),
                "the postfix binds the original event by position and never receives the result");
            Check(patch.Contains("ReferenceEquals(E.Actor, E.Item)", StringComparison.Ordinal)
                && patch.Contains("ReferenceEquals(__instance, E.Item)", StringComparison.Ordinal),
                "source locks the actor/item and exact item-return identity gates");
            Check(patch.Contains("[ThreadStatic]", StringComparison.Ordinal)
                && patch.Contains("finally", StringComparison.Ordinal)
                && patch.Contains("_adjusting = false", StringComparison.Ordinal),
                "source locks thread-local recursion protection and finally cleanup");
        }

        private static void TestCommandsXml()
        {
            string path = Path.Combine(_repositoryRoot, "XML", "Commands.xml");
            string source = File.ReadAllText(path);
            XDocument document = XDocument.Load(path);
            XElement[] commands = document.Root.Elements("command").ToArray();
            XElement[] binds = commands.SelectMany(command => command.Elements("keyboardBind")).ToArray();

            Check(document.Root != null
                && document.Root.Name.LocalName == "commands"
                && commands.Length == 4,
                "Commands.xml parses with the expected root and four commands");
            Check(binds.Length == 2
                && binds.All(bind => bind.Attribute("Modifier") != null && bind.Attribute("Key") != null)
                && !source.Contains("</keyboardBind>", StringComparison.Ordinal)
                && CountOccurrences(source, "<keyboardBind ") == 2
                && CountOccurrences(source, " />") == 2,
                "both default keyboard binds use the accepted self-closing element form");
            Check(binds.Select(bind => bind.Attribute("Key").Value).SequenceEqual(new[] { "r", "c" })
                && binds.All(bind => bind.Attribute("Modifier").Value == "shift"),
                "repair and recharge retain their intended Shift-R and Shift-C defaults");
        }

        private static GameObject NewObject(string name)
        {
            return new GameObject { Name = name };
        }

        private static AutoexploreObjectEvent NewEvent(
            GameObject actor,
            GameObject item,
            string command,
            bool allowRetry)
        {
            return new AutoexploreObjectEvent
            {
                Actor = actor,
                Item = item,
                Command = command,
                AllowRetry = allowRetry
            };
        }

        private static void Check(bool condition, string message)
        {
            Require(condition, message);
            _passed++;
        }

        private static int CountOccurrences(string text, string value)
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

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
