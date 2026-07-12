using System;
using System.IO;

internal static class Program
{
    private const int ExpectedAssertions = 33;
    private static int _passed;

    private static int Main(string[] args)
    {
        try
        {
            string repository = args.Length > 0
                ? Path.GetFullPath(args[0])
                : FindRepositoryRoot();
            string chargePath = Path.Combine(repository, "Scripts", "AutopilotCharge.cs");
            string autoPath = Path.Combine(repository, "Scripts", "AutopilotAutoCharge.cs");
            Check(File.Exists(chargePath), "charge source exists");
            Check(File.Exists(autoPath), "auto-charge source exists");

            string charge = File.ReadAllText(chargePath);
            string autoCharge = File.ReadAllText(autoPath);
            string minimumResult = Slice(
                charge,
                "private static bool MinimumSocketResultHolds(",
                "private static void StopReplacement(");
            string transaction = Slice(
                charge,
                "private static ReplacementOutcome TryExecuteReplacement(",
                "private static RevalidationOutcome TryRevalidateCandidate(");

            Check(Count(charge, "InventoryActionEvent.Check(") == 1,
                "charge has one original Replace Cell action call site");
            Check(!charge.Contains("SetCell(")
                && !charge.Contains("RemoveOne(")
                && !charge.Contains("RemoveFromContext(")
                && !charge.Contains("UseEnergy("),
                "charge does not hand-edit sockets, split cells, move cells, or spend extra energy");
            Check(charge.Contains("i < report.Candidates.Count && report.ReplacementAttempts < maxVanillaActions"),
                "execution walks the planning snapshot under an action budget");
            Check(charge.Contains("int capacity = item.Count")
                && charge.Contains("Remaining = capacity")
                && charge.Contains("allocation.Remaining--"),
                "replacement stacks reserve exactly one unit per planned candidate");
            Check(charge.Contains("int.MaxValue);"),
                "manual request has an unlimited per-request action budget");
            Check(autoCharge.Contains("maxVanillaActions: 1"),
                "auto-charge explicitly limits a player-turn request to one original action");
            Check(autoCharge.Contains("if (turn == _lastTurn)") && autoCharge.Contains("_lastTurn = turn;"),
                "auto-charge retains its one-request-per-player-turn guard");

            Check(transaction.Contains("TryRevalidateCandidate("),
                "each planned candidate is revalidated before submission");
            Check(charge.Contains("ReferenceEquals(socket, candidate.Socket)"),
                "revalidation retains planned socket identity");
            Check(charge.Contains("ReferenceEquals(socket.Cell, candidate.CurrentCell)"),
                "revalidation retains planned current-cell identity");
            Check(charge.Contains("IsSafeReplacementCell(actor, candidate.ReplacementCell"),
                "revalidation retains the planned replacement object");
            Check(charge.Contains("CanBeSlotted(")
                && charge.Contains("candidate.Target,")
                && charge.Contains("candidate.ReplacementCell,"),
                "revalidation runs the final CanBeSlotted check");
            Check(charge.Contains("item.Count != 1") && charge.Contains("current.Count != 1"),
                "structurally invalid stacked targets and socketed cells stay excluded");
            Check(charge.Contains("replacementPercent <= currentPercent")
                && charge.Contains("replacementPercent < currentPercent + equipmentSettings.ChargeMinGain"),
                "revalidation retains live charge-improvement thresholds");

            Check(transaction.Contains("candidate changed after planning; skipped before action")
                && transaction.Contains("return ReplacementOutcome.Skipped;"),
                "ordinary candidate invalidation is skipped without submitting an action");
            Check(transaction.Contains("report.ReplacementAttempts++;")
                && transaction.IndexOf("report.ReplacementAttempts++;", StringComparison.Ordinal)
                    < transaction.IndexOf("InventoryActionEvent.Check(", StringComparison.Ordinal),
                "a submitted original action is counted before control enters vanilla code");
            Check(transaction.Contains("return ReplacementOutcome.Stop;"),
                "original failures stop the remaining planning snapshot");
            Check(Count(transaction, "possiblePartial: true") == 4,
                "revalidation throw, vanilla throw/false, and minimum-result failure report possible-partial");
            Check(charge.Contains("public bool PossiblePartial;")
                && charge.Contains("Possible partial result: "),
                "the charge report exposes possible-partial state");
            Check(charge.Contains("report.ReplacementsDone++;"),
                "completed items accumulate across a manual batch");

            Check(minimumResult.Contains("ReferenceEquals(liveSocket, plannedSocket)"),
                "minimum result retains target/socket identity");
            Check(minimumResult.Contains("ReferenceEquals(installed, oldCell)"),
                "minimum result rejects an unchanged old cell");
            Check(minimumResult.Contains("liveSocket.CompatibleCell(installed)"),
                "minimum result retains the socket compatibility invariant");
            Check(!minimumResult.Contains("Blueprint")
                && !minimumResult.Contains("replacementCount")
                && !minimumResult.Contains("installed.Count")
                && !minimumResult.Contains("GetChargePercent")
                && !minimumResult.Contains("GetObjectContext"),
                "minimum result does not demand exact blueprint, stack, charge, or context shape");
            Check(!charge.Contains("ReplacementPostconditionHolds")
                && !charge.Contains("ExecuteFirstReplacement"),
                "the old exact postcondition and one-item execution path are removed");
            Check(charge.Contains("private enum RevalidationOutcome")
                && charge.Contains("Ready,")
                && charge.Contains("Skipped,")
                && charge.Contains("return RevalidationOutcome.Stop;"),
                "execution distinguishes ready, ordinary stale, and request-fatal revalidation");
            Check(transaction.Contains("revalidation == RevalidationOutcome.Stop")
                && transaction.Contains("request stopped before the next vanilla Replace Cell action"),
                "request-fatal revalidation stops the remaining batch");
            Check(transaction.Contains("report.ReplacementAttempts > 0 || report.ReplacementsDone > 0"),
                "a fatal pre-action stop reports retained earlier batch work as possible-partial");
            Check(charge.Contains("throwOnInspectionFailure: true")
                && charge.Contains("CanBeSlotted inspection threw during final execution revalidation"),
                "final CanBeSlotted inspection exceptions propagate to first-error-stop handling");
            Check(charge.Contains("no retry or repair was attempted"),
                "failure handling explicitly avoids retry or handwritten repair");
            Check(autoCharge.Contains("report.ReplacementsDone <= 0 && !report.ReplacementAttempted"),
                "auto-charge keeps attempted partial failures observable in its report path");

            Require(_passed == ExpectedAssertions,
                "Expected " + ExpectedAssertions + " assertions, but executed " + _passed + ".");
            Console.WriteLine("Batch 4B-2 Charge harness: " + _passed + "/" + ExpectedAssertions
                + " assertions passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("Batch 4B-2 Charge harness failed after " + _passed
                + " passed assertion(s):");
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "manifest.json"))
                && Directory.Exists(Path.Combine(current.FullName, "Scripts")))
            {
                return current.FullName;
            }
            current = current.Parent;
        }
        throw new InvalidOperationException("Could not locate the QudAutopilot repository root.");
    }

    private static string Slice(string source, string startMarker, string endMarker)
    {
        int start = source.IndexOf(startMarker, StringComparison.Ordinal);
        Require(start >= 0, "Missing source marker: " + startMarker);
        int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
        Require(end > start, "Missing source marker: " + endMarker);
        return source.Substring(start, end - start);
    }

    private static int Count(string source, string value)
    {
        int count = 0;
        int offset = 0;
        while ((offset = source.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += value.Length;
        }
        return count;
    }

    private static void Check(bool condition, string message)
    {
        Require(condition, message);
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
