using System.Text;

internal static class Program
{
    private const int ExpectedAssertions = 37;
    private static int _assertions;

    private static int Main()
    {
        try
        {
            string root = FindRepositoryRoot();
            string scripts = Path.Combine(root, "Scripts");
            string liquids = File.ReadAllText(Path.Combine(scripts, "AutopilotLiquids.cs"));
            string transaction = File.ReadAllText(Path.Combine(scripts, "AutopilotLiquidTransaction.cs"));
            string tidy = File.ReadAllText(Path.Combine(scripts, "AutopilotTidyPack.cs"));
            string safeStack = File.ReadAllText(Path.Combine(scripts, "AutopilotSafeStack.cs"));

            Check(Count(transaction, ".MixWith(") == 1,
                "liquid transaction has exactly one MixWith call site");
            Check(transaction.Contains("Amount: amount") && transaction.Contains("UseTempSplit: false"),
                "the one MixWith call supplies Amount and disables temp splitting");
            Check(!transaction.Contains(".Split(") && !liquids.Contains(".Split("),
                "caller and transaction never pre-split a liquid volume");
            Check(!transaction.Contains("ItemSnapshot"),
                "field-level item/liquid snapshot type is absent");
            Check(!transaction.Contains("TryTransferWithAdapter")
                && !transaction.Contains("IAutopilotLiquidTransactionAdapter")
                && !transaction.Contains("AutopilotLiquidFaultPoint"),
                "fault adapter and injection seam are absent");
            Check(!transaction.Contains("RollBack") && !transaction.Contains(".Restore("),
                "transaction contains no handwritten rollback or restore path");
            Check(!System.Text.RegularExpressions.Regex.IsMatch(
                    transaction,
                    @"return false;\s*return false;"),
                "transaction contains no duplicate unreachable return");
            Check(!System.Text.RegularExpressions.Regex.IsMatch(
                    transaction,
                    @"\.(ComponentLiquids|Volume|Flags|MaxVolume)\s*=(?!=)"),
                "transaction never writes LiquidVolume internals");
            Check(!liquids.Contains("_liquidTransactionsLocked")
                && !liquids.Contains("TransferSafetyPauseReason")
                && !liquids.Contains("IsExecutionSafePaused"),
                "caller has no process-local liquid lock");

            Check(Count(transaction, "AllowLiquidCollectionEvent.Check") == 1,
                "target receives exactly one vanilla liquid-collection veto");
            Check(Count(transaction, "ValidateLiveTransfer(") == 3,
                "holder/container state is revalidated after the vanilla veto");
            Check(transaction.Contains("IsSafeHeldContainer"),
                "preflight checks direct player holding and container state");
            Check(transaction.Contains("EffectivelySealed()"),
                "preflight rejects sealed containers");
            Check(transaction.Contains("IsImportant()") && transaction.Contains("QuestItem"),
                "preflight rejects important and quest containers");
            Check(transaction.Contains("ReferenceEquals(sourceItem.LiquidVolume, source)")
                && transaction.Contains("ReferenceEquals(targetItem.LiquidVolume, target)"),
                "preflight and observation preserve source/target part identity");
            Check(transaction.Contains("target.MaxVolume - target.Volume < amount"),
                "preflight verifies live target capacity");
            Check(transaction.Contains("IsCanonicalPureLiquid(source, liquidId)"),
                "preflight requires canonical pure source composition");
            Check(transaction.Contains("source.Volume != expectedSource")
                && transaction.Contains("target.Volume != expectedTarget"),
                "postcondition observes exact source/target volume deltas");
            Check(transaction.Contains("combined volume is not conserved"),
                "postcondition observes combined-volume conservation");
            Check(transaction.Contains("remaining source composition changed")
                && transaction.Contains("target composition changed"),
                "postcondition observes both resulting compositions");

            Check(Count(transaction, "possible-partial:") >= 5,
                "veto, false, exception, state drift, and postcondition failures report possible-partial");
            Check(liquids.Contains("public bool PossiblePartial;"),
                "liquid report exposes possible-partial state");
            Check(liquids.Contains("Possible partial result: ")
                && liquids.Contains("no rollback was attempted"),
                "log reports partial risk and absence of handwritten recovery");
            Check(liquids.Contains("return StopAfterTransferFailure(report, source, failure, possiblePartial);"),
                "caller propagates transaction partial state before stopping the batch");

            string allowlist = Slice(liquids, "internal static bool IsSupportedCommonLiquid", "private static string GetLiquidCategory");
            Check(Count(allowlist, "EqualsNoCase(\"") == 6,
                "runtime hard allowlist has exactly six liquid IDs");
            Check(new[] { "water", "blood", "oil", "honey", "cider", "acid" }
                    .All(id => allowlist.Contains("\"" + id + "\"")),
                "runtime hard allowlist is water/blood/oil/honey/cider/acid");
            Check(liquids.IndexOf("TryGetSupportedPureLiquidId(volume, out currentLiquidId)", StringComparison.Ordinal)
                    < liquids.IndexOf("IsSafeLiquidContainer(actor, item, volume", StringComparison.Ordinal),
                "collection rejects unsupported/mixed liquid before container planning");
            Check(liquids.Contains("string liquidId = container.CurrentLiquidId;")
                && !liquids.Contains("GetLiquidId("),
                "grouping consumes only the already validated common-liquid ID");
            Check(transaction.Contains("AutopilotLiquids.IsSupportedCommonLiquid(liquidId)")
                && transaction.Contains("IsVanillaLiquid(liquidId)"),
                "transaction independently rejects unsupported or non-vanilla IDs");
            string pureLiquidGate = Slice(
                liquids,
                "private static bool TryGetSupportedPureLiquidId",
                "internal static bool IsSupportedCommonLiquid");
            Check(pureLiquidGate.Contains("IsRegisteredVanillaLiquid(liquidId)"),
                "collection rejects a mod replacement registered under a common liquid ID");
            string processGroup = Slice(
                liquids,
                "private static void ProcessGroup",
                "private static void Consolidate");
            Check(processGroup.IndexOf("return;", StringComparison.Ordinal)
                    < processGroup.IndexOf("List<LiquidContainer> containers", StringComparison.Ordinal),
                "unsafe registry metadata stops preview before transfer planning");
            string reportBoundary = Slice(
                liquids,
                "private static AutopilotLiquidReport BuildReportNoThrow",
                "private static bool TryLoadConfig");
            Check(reportBoundary.Contains("return BuildReport(context, report);")
                && reportBoundary.Contains("report.CompletedTransfers > 0"),
                "outer failures retain the in-progress report and mark completed work partial");
            Check(reportBoundary.Contains("after \"\n                    + report.CompletedTransfers + \" completed transfer(s)"),
                "outer failure diagnostics preserve the completed-transfer count");
            Check(Count(transaction, "definition.SafeContainer(item)") == 1
                && !transaction.Contains("item.IsSafeContainerForLiquid(liquidId)"),
                "transaction evaluates the vanilla container predicate once per check");

            Check(tidy.Contains("AutopilotLiquids.Run(context)")
                && tidy.Contains("AutopilotSafeStack.Run(context)"),
                "Tidy passes one request-scoped context to both independent modules");
            Check(!tidy.Contains("liquid.Blocked ?")
                && !tidy.Contains("skipped because the liquid step blocked"),
                "liquid failure no longer suppresses the Safe Stack report");
            Check(safeStack.Contains("if (item.LiquidVolume != null)")
                && safeStack.Contains("reason = \"liquid container\""),
                "independent Safe Stack still excludes every liquid container");

            if (_assertions != ExpectedAssertions)
            {
                throw new InvalidOperationException(
                    "Harness assertion count drifted: " + _assertions + "/" + ExpectedAssertions);
            }
            Console.WriteLine("Batch 4B-2 liquid harness: " + _assertions + "/" + ExpectedAssertions + " assertions passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void Check(bool condition, string message)
    {
        _assertions++;
        if (!condition)
        {
            throw new InvalidOperationException("Assertion " + _assertions + " failed: " + message);
        }
    }

    private static int Count(string text, string value)
    {
        int count = 0;
        int offset = 0;
        while ((offset = text.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += value.Length;
        }
        return count;
    }

    private static string Slice(string text, string start, string end)
    {
        int startIndex = text.IndexOf(start, StringComparison.Ordinal);
        int endIndex = text.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
        if (startIndex < 0 || endIndex < 0)
        {
            throw new InvalidOperationException("Could not slice source between " + start + " and " + end);
        }
        return text.Substring(startIndex, endIndex - startIndex);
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
}
