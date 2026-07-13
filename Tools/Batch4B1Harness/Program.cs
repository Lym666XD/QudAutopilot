using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using XRL;

namespace QudAutopilot
{
    internal static class Program
    {
        private const int ExpectedAssertions = 71;
        private static int _passed;
        private static string _root;

        private static int Main()
        {
            try
            {
                _root = Path.Combine(Path.GetTempPath(), "qud-autopilot-4b1-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_root);
                ModManager.ModRoot = Path.Combine(_root, "mod");
                Directory.CreateDirectory(ModManager.ModRoot);
                try
                {
                    TestCoreAndLogDirectoryCaching();
                    TestSettingsSnapshotOwnershipAndReload();
                    TestRepositoryKindIsolation();
                    TestReadinessFileCaching();
                    TestSafetyContextCapture();
                    TestSafetyContextSourceShape();
                }
                finally
                {
                    TryDeleteTree(_root);
                }

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, but executed " + _passed + ".");
                Console.WriteLine("Batch 4B-1 harness: " + _passed + "/" + ExpectedAssertions + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 4B-1 harness failed after " + _passed + " passed assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestCoreAndLogDirectoryCaching()
        {
            string localA = Path.Combine(_root, "local-a");
            DataManager.LocalRoot = localA;
            Parallel.For(0, 32, _ => AutopilotPaths.EnsureDirectories());
            string runtimeA = Path.Combine(localA, "QudAutopilot");
            Check(Directory.Exists(runtimeA), "core initialization creates runtime root");
            Check(Directory.Exists(Path.Combine(runtimeA, "rules")), "core initialization creates rules");
            Check(Directory.Exists(Path.Combine(runtimeA, "state")), "core initialization creates state");
            Check(!Directory.Exists(Path.Combine(runtimeA, "logs")), "core initialization leaves logs on demand");
            Check(!Directory.Exists(Path.Combine(runtimeA, "backups")), "core initialization leaves backups on demand");
            Check(!Directory.Exists(Path.Combine(runtimeA, "migration")), "core initialization leaves migration on demand");
            Check(!Directory.Exists(Path.Combine(runtimeA, "validation")), "core initialization leaves validation on demand");

            string localB = Path.Combine(_root, "local-b");
            DataManager.LocalRoot = localB;
            AutopilotPaths.EnsureDirectories();
            Check(Directory.Exists(Path.Combine(localB, "QudAutopilot", "rules")),
                "core cache follows a changed resolved Local root");

            AutopilotLog.Clear();
            string logFile = AutopilotPaths.LogFile;
            Check(File.Exists(logFile), "log clear creates only the current log directory");
            Parallel.For(0, 8, worker =>
            {
                for (int i = 0; i < 100; i++)
                {
                    AutopilotLog.Info("parallel-" + worker + "-" + i);
                }
            });
            string[] lines = File.ReadAllLines(logFile);
            Check(lines.Length == 803, "eight concurrent writers retain 800 lines plus one session header set");
            Check(lines.Count(line => line.Contains("session started")) == 1,
                "session initialization is single-writer");
            Check(AutopilotLog.GetRecentText(200).Split('\n').Length <= 100,
                "recent log memory remains bounded to 100 lines");

            Directory.Delete(AutopilotPaths.LogsDirectory, true);
            AutopilotLog.Info("after-delete");
            Check(File.Exists(AutopilotPaths.LogFile)
                && File.ReadAllText(AutopilotPaths.LogFile).Contains("after-delete"),
                "next log recreates a deleted cached logs directory and retries once");

            string localC = Path.Combine(_root, "local-c");
            DataManager.LocalRoot = localC;
            AutopilotLog.Info("new-root");
            Check(File.Exists(Path.Combine(localC, "QudAutopilot", "logs", "QudAutopilot.log")),
                "log cache follows a changed resolved Local root");
        }

        private static void TestSettingsSnapshotOwnershipAndReload()
        {
            string local = Path.Combine(_root, "settings-local");
            DataManager.LocalRoot = local;
            AutopilotPaths.EnsureDirectories();
            WriteSettingsFile(10, DateTime.UtcNow.AddSeconds(1));

            ConcurrentBag<AutopilotAutomationSettingsFile> cold = new ConcurrentBag<AutopilotAutomationSettingsFile>();
            Parallel.For(0, 32, _ => cold.Add(AutopilotAutomationSettings.Current));
            AutopilotAutomationSettingsFile first = cold.First();
            Check(cold.All(item => ReferenceEquals(item, first)),
                "concurrent cold readers publish one settings generation");
            Check(first.Equipment.ChargeLowThreshold == 10, "cold settings generation has expected values");

            bool sameGeneration = true;
            for (int i = 0; i < 1000; i++)
            {
                sameGeneration &= ReferenceEquals(first, AutopilotAutomationSettings.Current);
            }
            Check(sameGeneration, "one thousand stable reads reuse the same settings model");

            AutopilotAutomationSettingsFile edit;
            string error;
            Check(AutopilotAutomationSettings.TryCreateEditableCopy(out edit, out error),
                "valid settings produce an editable copy");
            Check(!ReferenceEquals(edit, first)
                && !ReferenceEquals(edit.Pickup.Whitelist, first.Pickup.Whitelist),
                "editable copy owns a deep mutable graph");
            edit.Equipment.ChargeLowThreshold = 20;
            edit.Pickup.Whitelist.Blueprint.Add("NeverPersisted");
            Check(AutopilotAutomationSettings.Current.Equipment.ChargeLowThreshold == 10
                && AutopilotAutomationSettings.Current.Pickup.Whitelist.Blueprint.Count == 0,
                "unsaved edits never mutate the published gameplay generation");

            WriteSettingsFile(30, DateTime.UtcNow.AddSeconds(2));
            Check(!AutopilotAutomationSettings.SaveMigrated(edit),
                "source-SHA conflict rejects an edit based on an older generation");
            AutopilotAutomationSettingsFile external = AutopilotAutomationSettings.Current;
            Check(external.Equipment.ChargeLowThreshold == 30,
                "next request adopts the complete external generation after conflict");
            Check(!external.Pickup.Whitelist.Blueprint.Contains("NeverPersisted"),
                "failed save cannot leak an edited nested collection");

            Check(AutopilotAutomationSettings.TryCreateEditableCopy(out edit, out error),
                "new generation can be edited");
            edit.Equipment.ChargeLowThreshold = 41;
            Check(AutopilotAutomationSettings.SaveMigrated(edit), "successful save commits an edit clone");
            AutopilotAutomationSettingsFile saved = AutopilotAutomationSettings.Current;
            Check(saved.Equipment.ChargeLowThreshold == 41 && !ReferenceEquals(saved, edit),
                "successful save publishes a private committed generation");

            string path = AutopilotPaths.AutomationSettingsFile;
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            string sameLength = File.ReadAllText(path).Replace(
                "\"ChargeLowThreshold\": 41",
                "\"ChargeLowThreshold\": 42");
            Require(sameLength.Contains("\"ChargeLowThreshold\": 42"), "Could not prepare same-length edit.");
            File.WriteAllText(path, sameLength);
            File.SetLastWriteTimeUtc(path, stamp);
            Check(AutopilotAutomationSettings.Current.Equipment.ChargeLowThreshold == 41,
                "stamp cache intentionally keeps an undetectable same-length/same-time edit until reload");
            Check(AutopilotAutomationSettings.Reload(out error)
                && AutopilotAutomationSettings.Current.Equipment.ChargeLowThreshold == 42,
                "explicit reload detects a same-length/same-time external edit");

            DateTime invalidStamp = DateTime.UtcNow.AddSeconds(4);
            File.WriteAllText(path, "{\n");
            File.SetLastWriteTimeUtc(path, invalidStamp);
            AutopilotAutomationSettingsFile invalidOne;
            Check(!AutopilotAutomationSettings.TryGetValidated(out invalidOne, out error),
                "valid-to-invalid transition fails closed");
            bool sameFailureGeneration = true;
            for (int i = 0; i < 100; i++)
            {
                AutopilotAutomationSettingsFile invalidNext;
                string ignored;
                sameFailureGeneration &= !AutopilotAutomationSettings.TryGetValidated(out invalidNext, out ignored)
                    && ReferenceEquals(invalidOne, invalidNext);
            }
            Check(sameFailureGeneration, "stable invalid settings reuse one safe-paused failure generation");
            Check(!invalidOne.Equipment.AutoChargeMaintenance && !invalidOne.Info.LocalWikiItemAction,
                "invalid settings generation disables destructive and disclosure behavior");

            WriteSettingsFile(43, DateTime.UtcNow.AddSeconds(5));
            AutopilotAutomationSettingsFile repaired;
            Check(AutopilotAutomationSettings.TryGetValidated(out repaired, out error)
                && repaired.Equipment.ChargeLowThreshold == 43,
                "repaired settings publish a new valid generation");
            Check(!ReferenceEquals(repaired, invalidOne), "repaired generation replaces the negative cache");
        }

        private static void TestRepositoryKindIsolation()
        {
            string path = Path.Combine(_root, "kind-isolation.json");
            File.WriteAllText(path, "{\"version\":1,\"records\":[]}");
            AutopilotConfigSnapshot snapshot;
            string error;
            Check(AutopilotConfigRepository.ReadSnapshot(
                    path, AutopilotConfigKind.State, out snapshot, out error)
                == AutopilotConfigReadStatus.Valid,
                "state schema caches a valid snapshot");
            Check(AutopilotConfigRepository.ReadSnapshot(
                    path, AutopilotConfigKind.Profile, out snapshot, out error)
                == AutopilotConfigReadStatus.Invalid,
                "same path under a different kind cannot reuse the wrong schema cache");
        }

        private static void TestReadinessFileCaching()
        {
            string directory = Path.Combine(_root, "readiness");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "completed.json");
            string currentPath = path;
            bool resolverReady = false;
            int validatorCalls = 0;
            Func<string> resolver = () =>
            {
                if (!resolverReady)
                {
                    throw new InvalidOperationException("Transient Local path failure.");
                }
                return currentPath;
            };
            Func<string, bool> validator = content =>
            {
                validatorCalls++;
                return string.Equals(content, "ready", StringComparison.Ordinal);
            };
            AutopilotReadinessFileCache cache = new AutopilotReadinessFileCache();

            Check(!cache.Read(resolver, validator),
                "transient path resolution failure safe-pauses readiness");
            Check(validatorCalls == 0,
                "transient path resolution failure is not published or validated");

            resolverReady = true;
            File.WriteAllText(path, "ready");
            DateTime stableStamp = DateTime.UtcNow.AddSeconds(1);
            File.SetLastWriteTimeUtc(path, stableStamp);
            Check(cache.Read(resolver, validator),
                "next readiness read recovers after a transient path failure");
            Check(validatorCalls == 1, "cold readiness generation validates once");

            int falseResults = 0;
            Parallel.For(0, 1000, _ =>
            {
                if (!cache.Read(resolver, validator))
                {
                    System.Threading.Interlocked.Increment(ref falseResults);
                }
            });
            Check(falseResults == 0, "parallel stable readiness readers share the valid generation");
            Check(validatorCalls == 1, "stable readiness reads do not reparse content");

            File.WriteAllText(path, "wrong");
            File.SetLastWriteTimeUtc(path, stableStamp);
            Check(cache.Read(resolver, validator),
                "same-length same-time external edit remains cached until explicit invalidation");
            Check(validatorCalls == 1,
                "undetectable same-fingerprint edit does not silently reparse on the hot path");

            cache.Invalidate();
            Check(!cache.Read(resolver, validator),
                "explicit invalidation discovers a same-length same-time external edit");
            Check(validatorCalls == 2, "explicit invalidation reparses exactly once");

            File.WriteAllText(path, "ready");
            File.SetLastWriteTimeUtc(path, stableStamp.AddSeconds(3));
            Check(cache.Read(resolver, validator) && validatorCalls == 3,
                "mtime fingerprint change automatically publishes the repaired generation");

            string secondPath = Path.Combine(directory, "other.json");
            File.WriteAllText(secondPath, "wrong");
            currentPath = secondPath;
            Check(!cache.Read(resolver, validator) && validatorCalls == 4,
                "resolved path change cannot reuse the previous file generation");
            for (int i = 0; i < 100; i++)
            {
                Require(!cache.Read(resolver, validator), "Stable invalid readiness unexpectedly changed.");
            }
            Check(validatorCalls == 4, "stable invalid content is negative-cached without reparsing");

            string createdLater = Path.Combine(directory, "created-later.json");
            currentPath = createdLater;
            Check(!cache.Read(resolver, validator), "missing readiness file safe-pauses");
            File.WriteAllText(createdLater, "ready");
            Check(cache.Read(resolver, validator) && validatorCalls == 5,
                "a file created after a missing generation is detected automatically");

            int transientValidatorCalls = 0;
            AutopilotReadinessFileCache transientValidatorCache = new AutopilotReadinessFileCache();
            Check(!transientValidatorCache.Read(
                    () => createdLater,
                    content =>
                    {
                        transientValidatorCalls++;
                        throw new IOException("Transient validator dependency failure.");
                    }),
                "unexpected validator failure safe-pauses readiness");
            Check(transientValidatorCache.Read(
                    () => createdLater,
                    content =>
                    {
                        transientValidatorCalls++;
                        return true;
                    })
                && transientValidatorCalls == 2,
                "unexpected validator failure is not permanently negative-cached");
        }

        private static void TestSafetyContextCapture()
        {
            AutopilotFeatureGate.Result = true;
            AutopilotSafety.Result = true;
            AutopilotOption.IsSafeMode = true;
            AutopilotFeatureGate.Calls = 0;
            AutopilotSafety.Calls = 0;
            AutopilotSafetyContext run = AutopilotSafetyContext.Capture(
                new XRL.World.GameObject(),
                AutopilotFeature.GameplayCommand,
                execute: true);
            Check(!run.Blocked && run.FeatureAllowed && run.Settings != null,
                "run context captures one usable settings generation");
            Check(AutopilotFeatureGate.Calls == 1,
                "run context evaluates the feature gate once");
            Check(AutopilotSafety.Calls == 1,
                "safe-mode run context performs one hostile scan");

            AutopilotFeatureGate.Calls = 0;
            AutopilotSafety.Calls = 0;
            AutopilotSafetyContext preview = AutopilotSafetyContext.Capture(
                new XRL.World.GameObject(),
                AutopilotFeature.GameplayCommand,
                execute: false);
            Check(!preview.Blocked && AutopilotFeatureGate.Calls == 1 && AutopilotSafety.Calls == 0,
                "preview context captures gates without a hostile scan");

            AutopilotFeatureGate.Calls = 0;
            AutopilotSafety.Calls = 0;
            AutopilotSafetyContext disabled = AutopilotSafetyContext.Capture(
                new XRL.World.GameObject(),
                AutopilotFeature.AutoCharge,
                execute: true,
                settingsFeatureEnabled: settings => false);
            Check(disabled.Blocked && disabled.Settings != null,
                "settings predicate closes a request after the settings snapshot");
            Check(AutopilotFeatureGate.Calls == 1 && AutopilotSafety.Calls == 0,
                "settings-disabled request avoids a hostile scan without repeating the feature gate");
        }

        private static void TestSafetyContextSourceShape()
        {
            string repository = FindRepositoryRoot();
            string scripts = Path.Combine(repository, "Scripts");
            string[] requestFiles =
            {
                "AutopilotCharge.cs",
                "AutopilotAutoCharge.cs",
                "AutopilotSafeStack.cs",
                "AutopilotUnload.cs",
                "AutopilotLiquids.cs",
                "AutopilotLiquidTransaction.cs",
                "AutopilotTidyPack.cs",
                "AutopilotDisassemble.cs",
                "AutopilotPickupAction.cs"
            };
            string requestSources = string.Join("\n", requestFiles.Select(
                name => File.ReadAllText(Path.Combine(scripts, name))));
            Check(!requestSources.Contains("AutopilotSafety.Assess")
                && !requestSources.Contains("AutopilotFeatureGate.CanRun")
                && !requestSources.Contains("AutopilotAutomationSettings.TryGetValidated"),
                "request implementations do not bypass the explicit safety context");

            string disassembly = File.ReadAllText(Path.Combine(scripts, "AutopilotDisassemble.cs"));
            string settingsUi = File.ReadAllText(Path.Combine(scripts, "AutopilotAutomationSettings.cs"));
            string mainMenu = File.ReadAllText(Path.Combine(scripts, "QudAutopilot.cs"));
            string ruleEditor = File.ReadAllText(Path.Combine(scripts, "AutopilotRuleEditor.cs"));
            string advisor = File.ReadAllText(Path.Combine(scripts, "AutopilotInventoryAdvisor.cs"));
            string simulation = File.ReadAllText(Path.Combine(scripts, "AutopilotBlueprintSimulation.cs"));
            Check(disassembly.Contains("internal static bool TrySelectWithCompatibility")
                && Count(disassembly, "TrySelectWithCompatibility(actor, item") == 2
                && advisor.Contains("AutopilotDisassemble.TrySelectWithCompatibility")
                && simulation.Contains("AutopilotDisassemble.TrySelectWithCompatibility")
                && disassembly.Contains("__result = AutopilotDisassemble.TrySelectRuntime(obj"),
                "automatic and interactive disassembly share the hard selector while interactive consumers honor live narrowing postfixes");
            string disassemblyManager = Slice(
                settingsUi,
                "public static void ManageDisassembleWhitelist",
                "public static bool AddDisassembleBlueprint");
            Check(!disassemblyManager.Contains("Popup.AskString")
                && disassemblyManager.Contains("Remove: ")
                && disassemblyManager.Contains("Clear all exact blueprint entries"),
                "game menu can only remove or clear existing exact disassembly blueprints");
            Check(mainMenu.Contains("Manage/remove exact blueprint allowlist")
                && mainMenu.Contains("Add exact blueprint from inventory item")
                && !mainMenu.Contains("Edit exact blueprint allowlist"),
                "disassembly menu separates protected inventory addition from removal-only management");
            Check(ruleEditor.Contains("IsDisassembleBlueprintAddCandidate")
                && ruleEditor.Contains("objects.Add(carried[i])")
                && settingsUi.Contains("TinkeringHelpers.ConsiderStandardScrap(item)"),
                "inventory picker lists only items that pass the same protected-item and standard-Scrap add gate");
            string configMigration = File.ReadAllText(Path.Combine(scripts, "AutopilotConfigMigration.cs"));
            Check(configMigration.Contains("2644f9bc7ec2ab0beea606bb8bde2f9d5c6b9d0e418ce60192b1a05d1b0ed60d")
                && configMigration.Contains("c169f50240624832326aacb83b51abb4c5818beed5af529c0acdce84d7fbe47a"),
                "migration recognizes both the previous and current packaged disassembly templates");

            string contextSource = File.ReadAllText(Path.Combine(scripts, "AutopilotSafetyContext.cs"));
            Check(Count(contextSource, "AutopilotFeatureGate.CanRun") == 1,
                "safety context owns one feature-gate call site");
            Check(Count(contextSource, "AutopilotAutomationSettings.TryGetValidated") == 1,
                "safety context owns one settings-snapshot call site");
            Check(Count(contextSource, "AutopilotSafety.Assess") == 1,
                "safety context owns one hostile-scan call site");
            Check(!contextSource.Contains("ThreadStatic") && !contextSource.Contains("AsyncLocal"),
                "safety context has no ambient or thread-static storage");
            Check(Count(requestSources, "AutopilotSafetyContext.Capture") == 13,
                "public and turn boundaries contain the expected thirteen explicit captures");

            string tidy = File.ReadAllText(Path.Combine(scripts, "AutopilotTidyPack.cs"));
            Check(tidy.Contains("AutopilotLiquids.Run(context)")
                && tidy.Contains("AutopilotSafeStack.Run(context)"),
                "Tidy Pack passes one context to both child modules");

            string transaction = File.ReadAllText(Path.Combine(scripts, "AutopilotLiquidTransaction.cs"));
            string autoCharge = File.ReadAllText(Path.Combine(scripts, "AutopilotAutoCharge.cs"));
            string pickupAction = File.ReadAllText(Path.Combine(scripts, "AutopilotPickupAction.cs"));
            Check(transaction.Contains("TryTransfer(\n            AutopilotSafetyContext context")
                && autoCharge.Contains("AutopilotCharge.Run(\n                    context")
                && pickupAction.Contains("TryValidateForExecution(context"),
                "nested transaction, auto-charge, and pickup execution reuse their explicit context");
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
            Require(startIndex >= 0 && endIndex >= 0, "Could not slice source between " + start + " and " + end + ".");
            return text.Substring(startIndex, endIndex - startIndex);
        }

        private static void WriteSettingsFile(int threshold, DateTime stamp)
        {
            AutopilotAutomationSettingsFile settings = new AutopilotAutomationSettingsFile();
            settings.Equipment.ChargeLowThreshold = threshold;
            string path = AutopilotPaths.AutomationSettingsFile;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonConvert.SerializeObject(settings, Formatting.Indented) + Environment.NewLine);
            File.SetLastWriteTimeUtc(path, stamp);
        }

        private static void TryDeleteTree(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch
            {
            }
        }

        private static void Check(bool condition, string description)
        {
            Require(condition, description);
            _passed++;
        }

        private static void Require(bool condition, string description)
        {
            if (!condition)
            {
                throw new InvalidOperationException(description);
            }
        }
    }
}
