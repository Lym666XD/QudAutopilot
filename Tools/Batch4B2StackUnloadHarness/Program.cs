using System.Text.RegularExpressions;

namespace Batch4B2StackUnloadHarness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 45;
        private static int assertions;

        private static int Main(string[] args)
        {
            try
            {
                string root = args.Length > 0
                    ? Path.GetFullPath(args[0])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
                string scripts = Path.Combine(root, "Scripts");
                string safeStack = File.ReadAllText(Path.Combine(scripts, "AutopilotSafeStack.cs"));
                string unload = File.ReadAllText(Path.Combine(scripts, "AutopilotUnload.cs"));
                string menu = File.ReadAllText(Path.Combine(scripts, "QudAutopilot.cs"));

                TestSafeStack(safeStack);
                TestUnload(unload);
                TestUnloadMenu(menu);
                Require(assertions == ExpectedAssertions,
                    "assertion manifest must stay explicit (expected " + ExpectedAssertions
                    + ", observed " + assertions + ")");
                Console.WriteLine("Batch 4B-2 Safe Stack/Unload harness passed "
                    + assertions + "/" + assertions + " assertions.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static void TestSafeStack(string source)
        {
            Check(source.Contains("Dictionary<string, StackBucket>"),
                "Safe Stack must use a blueprint bucket dictionary");
            Check(source.Contains("StringComparer.Ordinal"),
                "Safe Stack buckets must use a stable ordinal blueprint key");
            Check(source.Contains("List<StackBucket> buckets"),
                "Safe Stack must retain deterministic first-seen bucket order");
            Check(!source.Contains(".SameAs("),
                "Safe Stack must not pre-group with handwritten SameAs calls");
            Check(!source.Contains("TryValidateLiveTargets"),
                "Safe Stack must not rescan possible targets before each vanilla call");
            Check(Count(source, "source.CheckStack()") == 1,
                "Safe Stack must have exactly one vanilla CheckStack call site");
            Check(source.Contains("item.LiquidVolume != null"),
                "Safe Stack must hard-exclude every object with a liquid volume part");
            Check(source.Contains("item.InInventory != actor")
                && source.Contains("!item.IsStackable()")
                && source.Contains("item.HasPropertyOrTag(\"NeverStack\")"),
                "Safe Stack must revalidate holder and native stackability conditions");
            Check(Count(source, "CountInventoryUnits(") >= 5,
                "Safe Stack must observe direct-inventory units around vanilla calls");
            Check(source.Contains("unitsAfterCall != unitsBeforeCall"),
                "Safe Stack must stop on non-conserving vanilla results");
            Check(source.Contains("observedReduction != 1")
                && source.Contains("observedReduction != 0"),
                "Safe Stack must observe obvious return/stack-reduction disagreement");
            Check(source.Contains("PossiblePartial"),
                "Safe Stack must expose possible-partial state");
            Check(source.Contains("HasLiveBucketPeer(actor, source, buckets[i])")
                && source.Contains("no second live safe item remains"),
                "Safe Stack must skip a source when its planned bucket has no second live safe item");
            Check(source.Contains("report.Executed && report.CheckStackCalls > 0"),
                "outer Safe Stack failures only claim partial execution after a vanilla call");
            Check(!Regex.IsMatch(source, @"\b(StackCount|Count)\s*="),
                "Safe Stack must not assign native stack counts");
            Check(!source.Contains(".Obliterate(") && !source.Contains(".Destroy("),
                "Safe Stack must not destroy objects or implement rollback");
        }

        private static void TestUnload(string source)
        {
            Check(source.Contains("List<UnloadCandidate> candidates = PlanCandidates"),
                "Unload must create an immutable planning snapshot before execution");
            Check(source.Contains("for (int i = 0; i < candidates.Count; i++)"),
                "Unload must iterate every planned candidate");
            Check(source.Contains("report.CandidatesSkipped++")
                && source.Contains("planned candidate became stale"),
                "ordinary stale unload candidates must be skipped rather than blocking the batch");
            Check(Count(source, "= InventoryActionEvent.Check(") == 1,
                "Unload must have exactly one complete ammo inventory-action call site");
            Check(Count(source, "return socket.AttemptRemoveCell(") == 1,
                "Unload must have exactly one cell-removal subtransaction call site");
            Check(source.Contains("Auto: true") && source.Contains("Silent: true"),
                "ammo unload must use the intended complete vanilla action flags");
            Check(source.Contains("InventoryActionEvent.FromPool()")
                && source.Contains("InventoryActionEvent.ResetTo(ref action)"),
                "cell removal must correctly pool its vanilla action context");
            Check(!source.Contains("TransferSnapshot")
                && !source.Contains("TryCountDirectInventoryUnits"),
                "Unload must not retain exact blueprint/unit transaction baselines");
            Check(!source.Contains("SetAmmo(") && !source.Contains("SetCell("),
                "Unload must not directly rewrite loader or socket state");
            Check(!source.Contains("ReceiveObject(") && !source.Contains("RemoveFromContext("),
                "Unload must not hand-transfer native payloads");
            Check(!source.Contains(".CheckStack()"),
                "Unload must leave payload stacking to the selected vanilla action/subtransaction");
            Check(source.Contains("report.ActionsReturnedFalse++")
                && source.Contains("remaining planned candidates were not attempted"),
                "vanilla false must stop the remaining batch");
            Check(source.Contains("report.ActionExceptions++")
                && source.Contains("no custom rollback was attempted"),
                "vanilla exceptions must stop without handwritten rollback");
            Check(source.Contains("TryObserveAmmoRemoval")
                && source.Contains("TryObserveCellRemoval")
                && source.Contains("removed = !GameObject.Validate(ref liveAmmo)")
                && source.Contains("removed = !GameObject.Validate(ref liveCell)"),
                "Unload postchecks require the live loader or socket to be empty");
            Check(source.Contains("a different payload is installed in the live magazine loader")
                && source.Contains("a different payload is installed in the live energy-cell socket"),
                "Unload treats replacement with another payload as a failed empty-state observation");
            Check(!source.Contains("liveLoader.Ammo != candidate.Payload")
                && !source.Contains("liveSocket.Cell != candidate.Payload"),
                "Unload must not mistake a swapped payload for an empty container");
            Check(source.Contains("PossiblePartial")
                && source.Contains("report.AmmoUnloaded + report.CellsEjected > 0"),
                "Unload must report retained earlier work and uncertain current actions as possible-partial");
            Check(!source.Contains("if (execute && attempted)"),
                "Unload must not return after the first attempted candidate");
            Check(source.Contains("PreviewAmmo(GameObject actor)")
                && source.Contains("RunAmmo(GameObject actor)")
                && source.Contains("PreviewCells(GameObject actor)")
                && source.Contains("RunCells(GameObject actor)"),
                "ammo and power-cell ejection must have separate preview/run entry points");
            Check(source.Contains("IncludesAmmo(scope)")
                && source.Contains("IncludesCells(scope)"),
                "each ejection scope must plan only its selected payload type");
            Check(source.Contains("TryVerifyNoLiquidContents")
                && source.Contains("liquid.Volume != 0")
                && source.Contains("IList<GameObject> contents = current.GetContents()"),
                "Unload must recursively fail closed on every non-empty liquid volume");
            Check(source.Contains("report.LiquidBearingSkipped++")
                && source.Contains("liquid safety boundary"),
                "planning must report liquid-bearing targets as hard skips");
            Check(source.Contains("liquid-bearing target is never unloaded")
                && source.Contains("gained or revealed liquid before execution"),
                "liquid state must be revalidated immediately before original actions");
            Check(source.Contains("HasPotentialEmptyMergePeer")
                && source.Contains("an empty directly carried peer with the same Blueprint already exists"),
                "Unload must skip the known empty-peer stack invalidation edge");
        }

        private static void TestUnloadMenu(string source)
        {
            Check(source.Contains("\"Eject ammunition...\"")
                && source.Contains("\"Eject power cells...\""),
                "Equipment Maintenance must expose separate ammunition and cell actions");
            Check(source.Contains("They never empty, pour, or transfer liquid inside an item")
                && source.Contains("every target or payload containing liquid is skipped"),
                "Equipment Maintenance must state the liquid non-interference boundary");
            Check(source.Contains("ConfirmAndRunUnloadAmmo")
                && source.Contains("ConfirmAndRunUnloadCells"),
                "both menu actions must use distinct confirmed runners");
            Check(source.Contains("Popup.ShowYesNo(preview.BuildConfirmationText())"),
                "ejection actions must preview and confirm before execution");
            Check(!source.Contains("\"Run unload all\""),
                "the old combined player-facing unload action must remain absent");
        }

        private static int Count(string source, string value)
        {
            int count = 0;
            int start = 0;
            while ((start = source.IndexOf(value, start, StringComparison.Ordinal)) >= 0)
            {
                count++;
                start += value.Length;
            }
            return count;
        }

        private static void Check(bool condition, string message)
        {
            Require(condition, "Assertion " + (assertions + 1) + " failed: " + message);
            assertions++;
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
