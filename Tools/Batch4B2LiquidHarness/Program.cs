using System.Text;

internal static class Program
{
    private const int ExpectedAssertions = 52;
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
            string configMigration = File.ReadAllText(Path.Combine(scripts, "AutopilotConfigMigration.cs"));
            string packagedConfig = File.ReadAllText(Path.Combine(root, "Config", "rules", "liquids.json"));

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

            string allowlist = Slice(
                liquids,
                "KnownSafeLiquidTypes =",
                "private sealed class ReferenceGameObjectComparer");
            string[] safeLiquids =
            {
                "algae", "asphalt", "blood", "cider", "gel", "goo", "honey", "ink", "oil",
                "ooze", "putrid", "salt", "sap", "slime", "sludge", "water", "wax", "wine"
            };
            string[] dangerousLiquids = { "acid", "lava", "neutronflux", "warmstatic" };
            string[] specialLiquids = { "brainbrine", "cloning", "convalessence", "proteangunk", "sunslag" };
            Check(Count(allowlist, "{ \"") == 18,
                "runtime hard allowlist has exactly 18 liquid IDs");
            Check(safeLiquids.All(id => allowlist.Contains("\"" + id + "\"")),
                "runtime hard allowlist contains every approved common pure liquid");
            Check(dangerousLiquids.All(id => !allowlist.Contains("\"" + id + "\"")),
                "dangerous liquids are absent from the product allowlist");
            Check(specialLiquids.All(id => !allowlist.Contains("\"" + id + "\"")),
                "rare and special liquids are absent from the product allowlist");
            Check(liquids.IndexOf("TryGetSupportedPureLiquidId(volume, out currentLiquidId)", StringComparison.Ordinal)
                    < liquids.IndexOf("IsSafeLiquidContainer(actor, item, volume", StringComparison.Ordinal),
                "collection rejects unsupported/mixed liquid before container planning");
            string collection = Slice(
                liquids,
                "private static List<LiquidContainer> CollectContainers",
                "private static void AddContainer");
            Check(collection.Contains("actor.GetInventoryDirectAndEquipment()")
                && collection.Contains("inventory.GetObjectsDirect()")
                && !collection.Contains("actor.GetInventoryAndEquipment()")
                && !collection.Contains("actor.GetInventory()"),
                "collection excludes nested containers before preview and execution planning");
            Check(liquids.Contains("string liquidId = container.CurrentLiquidId;")
                && !liquids.Contains("GetLiquidId("),
                "grouping consumes only the already validated known-safe liquid ID");
            Check(transaction.Contains("AutopilotLiquids.IsKnownSafeLiquidId(liquidId)")
                && transaction.Contains("IsVanillaLiquid(liquidId)"),
                "transaction independently rejects unsupported or non-vanilla IDs");
            string pureLiquidGate = Slice(
                liquids,
                "private static bool TryGetSupportedPureLiquidId",
                "internal static bool IsKnownSafeLiquidId");
            Check(pureLiquidGate.Contains("IsRegisteredKnownSafeLiquid(liquidId)"),
                "collection rejects a mod replacement registered under a common liquid ID");
            Check(pureLiquidGate.Contains("volume.ComponentLiquids.Count != 1")
                && pureLiquidGate.Contains("component.Value == 1000")
                && pureLiquidGate.Contains("IsKnownSafeLiquidId(liquidId)"),
                "mixed, impure, and unknown liquid IDs fail before collection planning");
            string registeredGate = Slice(
                liquids,
                "internal static bool IsRegisteredKnownSafeLiquid",
                "private static string GetLiquidCategory");
            Check(registeredGate.Contains("definition.GetType().Assembly == typeof(LiquidVolume).Assembly")
                && registeredGate.Contains("definition.GetType().FullName, expectedType"),
                "known IDs still reject mod replacements by assembly and exact type");
            string inclusionGate = Slice(
                liquids,
                "private static bool IsLiquidIncluded",
                "private static bool IsExcluded");
            Check(!inclusionGate.Contains("config.IncludeLiquids")
                && inclusionGate.Contains("IsKnownSafeLiquidId(liquidId)")
                && inclusionGate.Contains("!IsExcluded(liquidId, config)"),
                "legacy includeLiquids can neither shrink nor expand the fixed product allowlist");
            string exclusionGate = Slice(
                liquids,
                "private static bool IsExcluded",
                "private static bool IsExecutionSafeLiquid");
            Check(exclusionGate.Contains("config.ExcludeLiquids.Count")
                && exclusionGate.Contains("EqualsNoCase(liquidId)"),
                "excludeLiquids remains an explicit per-ID opt-out");
            string processGroup = Slice(
                liquids,
                "private static void ProcessGroup",
                "private static void Consolidate");
            Check(processGroup.IndexOf("return;", StringComparison.Ordinal)
                    < processGroup.IndexOf("List<LiquidContainer> containers", StringComparison.Ordinal),
                "unsafe registry metadata stops preview before transfer planning");
            Check(processGroup.Contains("if (container.SocketedCell)")
                && processGroup.Contains("socketed liquid cell is not part of the executable plan")
                && processGroup.IndexOf("continue;", processGroup.IndexOf("if (container.SocketedCell)", StringComparison.Ordinal), StringComparison.Ordinal)
                    < processGroup.IndexOf("IsContainerCompatibleForLiquid", StringComparison.Ordinal),
                "socketed liquid cells may be reported by preview but never enter its executable plan");
            Check(processGroup.Contains("if (!container.ExecutionSourceAllowed && !container.ExecutionTargetAllowed)")
                && processGroup.Contains("functional or nonstandard liquid object is not part of the executable plan"),
                "objects with no executable liquid role are excluded from both preview and run planning");
            string targetSpace = Slice(
                liquids,
                "private static int GetTargetSpace",
                "private static int GetSourceAvailable");
            string sourceAvailable = Slice(
                liquids,
                "private static int GetSourceAvailable",
                "private static LiquidContainer PickReserveContainer");
            Check(targetSpace.Contains("if (!target.ExecutionTargetAllowed)")
                && sourceAvailable.Contains("if (!source.ExecutionSourceAllowed)"),
                "preview and run apply the same executable source/target role gates");
            Check(!targetSpace.Contains("bool execute")
                && !sourceAvailable.Contains("bool execute"),
                "liquid role planning cannot diverge by preview/run mode");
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
            string executionRoles = Slice(
                transaction,
                "internal static bool IsExecutionSourceAllowed",
                "private static bool IsPlainLiquidStorage");
            Check(executionRoles.Contains("return IsPlainLiquidStorage(item);")
                && executionRoles.Contains("LiquidFueledEnergyCell")
                && executionRoles.Contains("typeof(LiquidVolume).Assembly"),
                "execution permits only plain storage as a source and vanilla liquid cells as target-only");

            using (System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(packagedConfig))
            {
                Check(document.RootElement.GetProperty("reserveDrams").GetProperty("water").GetInt32() == 64,
                    "packaged policy preserves a 64-dram water reserve");
            }
            Check(configMigration.Contains("ed4b9f9a9ca9e0579a4248f9c2a50866d99df377df1c601ea31322a3a3ae2929")
                && configMigration.Contains("e3ec71a734de9c01b1c0a48cd42aff04efe91cd41c4a0795efb408d698cdf120"),
                "migration recognizes both the previous and current packaged liquid templates");
            string reserveGate = Slice(
                liquids,
                "private static int GetReserve",
                "private static string DescribeContainer");
            Check(reserveGate.Contains("config.ReserveDrams.TryGetValue(liquidId, out reserve)")
                && Count(reserveGate, "Math.Max(0, reserve)") == 2,
                "runtime reserve lookup honors the per-liquid water value and clamps negatives");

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
