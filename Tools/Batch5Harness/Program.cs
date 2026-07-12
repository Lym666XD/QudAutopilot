using System.Text.RegularExpressions;

namespace Batch5Harness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 6;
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

        private static string Read(string scripts, string name)
        {
            return File.ReadAllText(Path.Combine(scripts, name));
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
