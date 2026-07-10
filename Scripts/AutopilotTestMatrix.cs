using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using XRL;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotTestMatrixState
    {
        public int Version { get; set; } = 1;
        public string CreatedBy { get; set; } = "Qud Autopilot";
        public string Notes { get; set; } = "Manual in-game validation records. This file is external to Caves of Qud saves.";
        public List<AutopilotTestMatrixRecord> Records { get; set; } = new List<AutopilotTestMatrixRecord>();
    }

    internal sealed class AutopilotTestMatrixRecord
    {
        public string TestId { get; set; }
        public string TestName { get; set; }
        public string Result { get; set; }
        public string Note { get; set; }
        public string ZoneId { get; set; }
        public string ZoneDisplay { get; set; }
        public string Profile { get; set; }
        public string RecordedAtLocal { get; set; }
    }

    internal static class AutopilotTestMatrix
    {
        private static readonly string[] TestIds =
        {
            "save_uninstall",
            "trade_ui_vendor_junk",
            "joppa_baseline",
            "grit_gate_matrix",
            "merchant_zone_trade",
            "liquids",
            "guns_reload",
            "data_disk_markers",
            "modded_item_scrap",
            "structured_preview",
            "autoexplore_digging",
            "custom_observation"
        };

        private static readonly string[] TestNames =
        {
            "Save/uninstall no-crash test",
            "Trade UI vendor junk selection",
            "Joppa baseline matrix",
            "Grit Gate matrix",
            "Merchant / Zone Trade",
            "Liquid consolidation",
            "Guns / reload / ammo",
            "Data disk markers",
            "Modded item scrap normalization",
            "Structured preview browser",
            "Autoexplore / auto-digging",
            "Custom observation"
        };

        private static readonly string[] Results =
        {
            "pass",
            "fail",
            "blocked",
            "needs retest",
            "note only"
        };

        private static readonly string[] MatrixMilestoneRequiredTestIds =
        {
            "joppa_baseline",
            "grit_gate_matrix",
            "merchant_zone_trade",
            "liquids",
            "guns_reload",
            "data_disk_markers",
            "modded_item_scrap"
        };

        private static readonly string[] FinalValidationWizardTestIds =
        {
            "save_uninstall",
            "trade_ui_vendor_junk",
            "joppa_baseline",
            "grit_gate_matrix",
            "merchant_zone_trade",
            "liquids",
            "guns_reload",
            "data_disk_markers",
            "modded_item_scrap"
        };

        public static void Show(GameObject actor)
        {
            if (actor == null)
            {
                actor = The.Player;
            }

            string report = Build(actor, includeRecordedSummary: true);
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Test Matrix Helper", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot test matrix helper written to log.");

            int choice = Popup.PickOption(
                Title: "Qud Autopilot Test Matrix",
                Intro: "Optional manual validation records are written to external JSON, not to the save.",
                Options: new string[]
                {
                    "Run final validation wizard",
                    "Record a manual test result",
                    "Show recorded results",
                    "Show milestone readiness",
                    "Export validation markdown",
                    "Apply milestone checklist from pass records",
                    "Clear recorded results",
                    "Close"
                });

            switch (choice)
            {
                case 0:
                    RunFinalValidationWizard(actor);
                    break;
                case 1:
                    RecordResult(actor);
                    break;
                case 2:
                    ShowRecordedResults();
                    break;
                case 3:
                    ShowMilestoneReadiness();
                    break;
                case 4:
                    ExportValidationMarkdown();
                    break;
                case 5:
                    ApplyMilestoneChecklistFromPassRecords();
                    break;
                case 6:
                    ClearRecords();
                    break;
            }
        }

        private static string Build(GameObject actor, bool includeRecordedSummary)
        {
            TestContext context = new TestContext(actor);
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot in-game test matrix helper");
            builder.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            builder.AppendLine("Mode: read-only context report; this does not mark tests passed.");
            builder.AppendLine("Profile: " + AutopilotProfile.ActiveName);
            builder.AppendLine();

            AppendContext(builder, context);
            AppendCoverageRows(builder, context);
            AppendFeatureSwitchRows(builder);
            if (includeRecordedSummary)
            {
                AppendRecordedSummary(builder);
            }
            AppendNextActions(builder, context);
            return builder.ToString();
        }

        private static void AppendContext(StringBuilder builder, TestContext context)
        {
            builder.AppendLine("Current context:");
            if (context.Actor == null)
            {
                builder.AppendLine("- actor: <none>");
                builder.AppendLine();
                return;
            }

            builder.AppendLine("- actor: " + AutopilotItemFacts.GetCleanDisplayName(context.Actor));
            builder.AppendLine("- cell: " + FormatCell(context.Actor.CurrentCell));
            builder.AppendLine("- zone: " + context.ZoneDisplay + " [" + context.ZoneId + "]");
            builder.AppendLine("- inventory/equipment item stacks: " + context.Inventory.Count);
            builder.AppendLine("- current-zone object count: " + context.ZoneObjects.Count);
            builder.AppendLine("- safety: " + context.Safety.Summary);
            builder.AppendLine("- footprint audit: " + context.Footprint.Summary);
            builder.AppendLine();

            builder.AppendLine("Detected materials for tests:");
            builder.AppendLine("- merchants: " + context.Merchants + " visible/zone candidate(s)");
            builder.AppendLine("- liquid containers/cells: " + context.LiquidItems);
            builder.AppendLine("- missile weapons/guns: " + context.MissileWeapons);
            builder.AppendLine("- ammo stacks: " + context.AmmoStacks);
            builder.AppendLine("- energy cells or socketed cell devices: " + context.EnergyItems);
            builder.AppendLine("- data disks: " + context.DataDisks);
            builder.AppendLine("- books: " + context.Books);
            builder.AppendLine("- tinker-bit items: " + context.TinkerItems);
            builder.AppendLine("- modded-item-like stacks: " + context.ModdedItems);
            builder.AppendLine("- protected-storage-like containers: " + context.StorageLikeItems);
            builder.AppendLine();
        }

        private static void AppendCoverageRows(StringBuilder builder, TestContext context)
        {
            builder.AppendLine("Matrix coverage hints:");
            AppendRow(builder, "Joppa", context.InJoppa, context.ZoneDisplay, "Travel to Joppa and rerun this helper.");
            AppendRow(builder, "Grit Gate", context.InGritGate, context.ZoneDisplay, "Travel to Grit Gate and rerun this helper.");
            AppendRow(builder, "Merchant / Trade UI", context.Merchants > 0, context.Merchants + " merchant candidate(s)", "Stand near a merchant, open Trade UI, run vendor junk test.");
            AppendRow(builder, "Liquid tests", context.LiquidItems > 0, context.LiquidItems + " liquid item(s)", "Carry mixed test containers/cells, then preview/run liquids.");
            AppendRow(builder, "Gun/reload tests", context.MissileWeapons > 0, context.MissileWeapons + " missile weapon(s)", "Carry an empty/low-ammo weapon and ammo, then preview/run reload.");
            AppendRow(builder, "Data disk markers", context.DataDisks > 0, context.DataDisks + " data disk(s)", "Carry an unlearned data disk and check display marker.");
            AppendRow(builder, "Book markers", context.Books > 0, context.Books + " book-like item(s)", "Carry unread books/cookbooks and check display marker.");
            AppendRow(builder, "Modded item scrap", context.ModdedItems > 0, context.ModdedItems + " modded-item-like stack(s)", "Carry a modded item and test scrap toggle normalization.");
            AppendRow(builder, "Save footprint", context.Footprint.Findings == 0, context.Footprint.Summary, "Run Prepare Uninstall before removing the mod.");
            builder.AppendLine();
        }

        private static void AppendFeatureSwitchRows(StringBuilder builder)
        {
            builder.AppendLine("Key feature switches:");
            builder.AppendLine("- Enable Qud Autopilot: " + AutopilotOption.IsEnabled);
            builder.AppendLine("- Safe mode: " + AutopilotOption.IsSafeMode);
            builder.AppendLine("- Disassembly: " + AutopilotOption.IsDisassembleModule);
            builder.AppendLine("- Nearby pickup: " + AutopilotOption.IsPickupModule);
            builder.AppendLine("- Zone pickup/browser: " + AutopilotOption.IsZonePickupModule);
            builder.AppendLine("- Reload: " + AutopilotOption.IsReloadModule);
            builder.AppendLine("- Charge: " + AutopilotOption.IsChargeModule);
            builder.AppendLine("- Unload: " + AutopilotOption.IsUnloadModule);
            builder.AppendLine("- Vendor junk: " + AutopilotOption.IsSellModule);
            builder.AppendLine("- Trade buy: " + AutopilotOption.IsBuyModule);
            builder.AppendLine("- Zone trade: " + AutopilotOption.IsZoneTradeModule);
            builder.AppendLine("- Structured preview: " + AutopilotOption.IsStructuredPreviewModule);
            builder.AppendLine("- Inventory advisor: " + AutopilotOption.IsInventoryAdvisorModule);
            builder.AppendLine("- Liquids: " + AutopilotOption.IsLiquidsModule);
            builder.AppendLine("- Blueprint/XML: " + AutopilotOption.IsBlueprintPanelModule);
            builder.AppendLine("- Important targets: " + AutopilotOption.IsImportantTargetsModule);
            builder.AppendLine("- Location notes: " + AutopilotOption.IsLocationNotesModule);
            builder.AppendLine("- Journal important notes: " + AutopilotOption.IsImportantTargetJournalNotes + " (persistent vanilla journal notes)");
            builder.AppendLine("- Journal location note: " + AutopilotOption.IsLocationNotes + " (persistent vanilla journal note)");
            builder.AppendLine();
        }

        private static void AppendRecordedSummary(StringBuilder builder)
        {
            AutopilotTestMatrixState state = Load();
            builder.AppendLine("Recorded manual results:");
            builder.AppendLine("- file: " + AutopilotPaths.TestMatrixFile);
            builder.AppendLine("- total records: " + (state.Records == null ? 0 : state.Records.Count));

            if (state.Records == null || state.Records.Count == 0)
            {
                builder.AppendLine("- latest: <none>");
                builder.AppendLine();
                return;
            }

            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            for (int i = 0; i < TestIds.Length; i++)
            {
                AutopilotTestMatrixRecord record;
                if (!latest.TryGetValue(TestIds[i], out record))
                {
                    continue;
                }
                builder.AppendLine("- " + TestNames[i] + ": " + record.Result + " at " + record.RecordedAtLocal + " [" + record.ZoneDisplay + "]");
            }
            builder.AppendLine();
        }

        private static void AppendNextActions(StringBuilder builder, TestContext context)
        {
            builder.AppendLine("Suggested next actions:");
            int wrote = 0;
            wrote += AppendNextAction(builder, !context.InJoppa, "Run baseline menu/status/pickup/disassembly tests in Joppa.");
            wrote += AppendNextAction(builder, !context.InGritGate, "Run vendor, tinker, data disk, and modded-item tests in Grit Gate.");
            wrote += AppendNextAction(builder, context.Merchants == 0, "Move to a current-zone merchant before testing Zone Trade or Trade UI vendor junk.");
            wrote += AppendNextAction(builder, context.LiquidItems == 0, "Carry water/acid/oil/blood containers and at least one liquid-fueled cell for liquid tests.");
            wrote += AppendNextAction(builder, context.MissileWeapons == 0, "Carry a missile weapon and ammo for reload/reactive reload tests.");
            wrote += AppendNextAction(builder, context.DataDisks == 0, "Carry an unlearned data disk for marker and psychometry-adjacent tests.");
            wrote += AppendNextAction(builder, context.ModdedItems == 0, "Carry a modded item or robot limb for scrap-key normalization tests.");
            wrote += AppendNextAction(builder, context.Footprint.Findings > 0, "Inspect footprint findings before save/uninstall testing.");
            if (wrote == 0)
            {
                builder.AppendLine("- Current context has most matrix materials; run the relevant commands and record actual pass/fail with Test matrix helper or Docs/TestPlan.zh-CN.md template.");
            }
        }

        private static void RecordResult(GameObject actor)
        {
            int testChoice = Popup.PickOption(
                Title: "Qud Autopilot Test Matrix",
                Intro: "Choose the manual validation item you just tested.",
                Options: BuildOptions(TestNames, "Cancel"));
            if (testChoice < 0 || testChoice >= TestIds.Length)
            {
                return;
            }

            int resultChoice = Popup.PickOption(
                Title: "Qud Autopilot Test Matrix",
                Intro: "Record the observed result for " + TestNames[testChoice] + ".",
                Options: BuildOptions(Results, "Cancel"));
            if (resultChoice < 0 || resultChoice >= Results.Length)
            {
                return;
            }

            string note = Popup.AskString(
                "Optional note. Include exact action, expected/actual result, or log snippet. Leave blank if unnecessary.",
                Default: string.Empty,
                MaxLength: 240,
                ReturnNullForEscape: true);
            if (note == null)
            {
                return;
            }

            TestContext context = new TestContext(actor);
            AutopilotTestMatrixState state = Load();
            if (state.Records == null)
            {
                state.Records = new List<AutopilotTestMatrixRecord>();
            }

            state.Records.Add(new AutopilotTestMatrixRecord
            {
                TestId = TestIds[testChoice],
                TestName = TestNames[testChoice],
                Result = Results[resultChoice],
                Note = note.Trim(),
                ZoneId = context.ZoneId,
                ZoneDisplay = context.ZoneDisplay,
                Profile = AutopilotProfile.ActiveName,
                RecordedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
            TrimOldRecords(state);
            Write(state);

            string message = "Qud Autopilot recorded test result: " + TestNames[testChoice] + " = " + Results[resultChoice] + ".";
            AutopilotLog.Info(message + " File: " + AutopilotPaths.TestMatrixFile);
            MessageQueue.AddPlayerMessage(message);
        }

        private static void RunFinalValidationWizard(GameObject actor)
        {
            int introChoice = Popup.PickOption(
                Title: "Qud Autopilot Final Validation",
                Intro: "This wizard records your manual observations to external JSON only. Choose pass only after you have actually completed the described in-game action. Save/uninstall must be recorded after you restore/re-enable this mod and return to the helper.",
                Options: new string[] { "Start wizard", "Cancel" });
            if (introChoice != 0)
            {
                return;
            }

            TestContext context = new TestContext(actor);
            AutopilotTestMatrixState state = Load();
            if (state.Records == null)
            {
                state.Records = new List<AutopilotTestMatrixRecord>();
            }

            int added = 0;
            for (int i = 0; i < FinalValidationWizardTestIds.Length; i++)
            {
                string testId = FinalValidationWizardTestIds[i];
                int resultChoice = Popup.PickOption(
                    Title: "Qud Autopilot Final Validation",
                    Intro: BuildWizardPrompt(testId, context),
                    Options: new string[]
                    {
                        "pass",
                        "fail",
                        "blocked",
                        "needs retest",
                        "skip"
                    });

                if (resultChoice < 0 || resultChoice == 4)
                {
                    continue;
                }

                string result = Results[resultChoice];
                string defaultNote = BuildWizardDefaultNote(testId);
                string note = Popup.AskString(
                    "Optional note for " + GetTestName(testId) + ". Include exact action, expected/actual result, or log snippet.",
                    Default: defaultNote,
                    MaxLength: 240,
                    ReturnNullForEscape: true);
                if (note == null)
                {
                    continue;
                }

                state.Records.Add(new AutopilotTestMatrixRecord
                {
                    TestId = testId,
                    TestName = GetTestName(testId),
                    Result = result,
                    Note = note.Trim(),
                    ZoneId = context.ZoneId,
                    ZoneDisplay = context.ZoneDisplay,
                    Profile = AutopilotProfile.ActiveName,
                    RecordedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                });
                added++;
            }

            if (added == 0)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot final validation wizard did not record any results.");
                return;
            }

            TrimOldRecords(state);
            Write(state);
            string readiness = BuildMilestoneReadinessReport();
            AutopilotLog.Info("Final validation wizard recorded " + added + " result(s).\n" + readiness);
            AutopilotReportPopup.Show("Qud Autopilot: Final Validation Readiness", readiness);
            MessageQueue.AddPlayerMessage("Qud Autopilot recorded " + added + " validation result(s).");

            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            if (IsLatestPass(latest, "save_uninstall") && IsLatestPass(latest, "trade_ui_vendor_junk") && IsInGameMatrixReady(latest))
            {
                int applyChoice = Popup.PickOption(
                    Title: "Qud Autopilot Final Validation",
                    Intro: "All non-deferred in-game milestone evidence is now latest pass. Apply checklist updates now?",
                    Options: new string[] { "Not now", "Apply milestone checklist" });
                if (applyChoice == 1)
                {
                    ApplyMilestoneChecklistFromPassRecords();
                }
            }
        }

        private static void ShowRecordedResults()
        {
            string report = BuildRecordedReport();
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Recorded Test Results", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot test records shown. Details in log.");
        }

        private static void ShowMilestoneReadiness()
        {
            string report = BuildMilestoneReadinessReport();
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Milestone Readiness", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot milestone readiness shown. Details in log.");
        }

        private static void ExportValidationMarkdown()
        {
            string markdown = BuildValidationMarkdown();
            try
            {
                AutopilotPaths.EnsureDirectories();
                File.WriteAllText(AutopilotPaths.ValidationReportFile, markdown);
                bool copied = AutopilotClipboard.TrySetText(AutopilotPaths.ValidationReportFile);
                AutopilotLog.Info("Exported validation markdown: " + AutopilotPaths.ValidationReportFile + "\n" + markdown);
                MessageQueue.AddPlayerMessage("Qud Autopilot validation report exported: " + AutopilotPaths.ValidationReportFile + (copied ? " (path copied)" : string.Empty));
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not export validation markdown: " + exception.Message);
                Popup.Show("Qud Autopilot could not export validation markdown: " + exception.Message);
            }
        }

        private static void ApplyMilestoneChecklistFromPassRecords()
        {
            AutopilotTestMatrixState state = Load();
            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            bool saveReady = IsLatestPass(latest, "save_uninstall");
            bool tradeReady = IsLatestPass(latest, "trade_ui_vendor_junk");
            bool matrixReady = IsInGameMatrixReady(latest);
            string preview = BuildMilestoneApplyPreview(latest, saveReady, tradeReady, matrixReady);

            if (!saveReady && !tradeReady && !matrixReady)
            {
                AutopilotLog.Info(preview);
                AutopilotReportPopup.Show("Qud Autopilot: Milestone Update", preview);
                MessageQueue.AddPlayerMessage("Qud Autopilot milestone checklist not changed; no latest pass evidence is ready.");
                return;
            }

            if (!File.Exists(AutopilotPaths.MilestonesFile))
            {
                string missing = preview
                    + "\nMilestone file not found: " + AutopilotPaths.MilestonesFile
                    + "\nNo changes were made.";
                AutopilotLog.Warn(missing);
                Popup.Show(missing);
                return;
            }

            int choice = Popup.PickOption(
                Title: "Qud Autopilot Test Matrix",
                Intro: preview + "\nApply latest pass evidence to Docs/Milestones.zh-CN.md? A backup is written to Logs first. Milestone 9 remains deferred.",
                Options: new string[] { "Cancel", "Apply checked evidence" });
            if (choice != 1)
            {
                return;
            }

            try
            {
                AutopilotPaths.EnsureDirectories();
                string original = File.ReadAllText(AutopilotPaths.MilestonesFile);
                List<string> lines = SplitMilestoneLines(original);
                StringBuilder report = new StringBuilder();
                report.AppendLine("Qud Autopilot milestone checklist update");
                report.AppendLine("Source: " + AutopilotPaths.TestMatrixFile);
                report.AppendLine("Target: " + AutopilotPaths.MilestonesFile);
                report.AppendLine("Rule: only latest pass records are applied. Milestone 9 is not touched.");
                report.AppendLine();

                int changed = 0;
                if (saveReady)
                {
                    ApplyMilestoneReplacement(
                        lines,
                        "Milestone 0 save/uninstall",
                        "进游戏实测：",
                        "- [x] 进游戏实测：新建角色、保存、退出、删除 mod 后验证不崩溃。证据：`test_matrix.json` 最新 `save_uninstall=pass`。",
                        report,
                        ref changed);
                }
                else
                {
                    report.AppendLine("- Milestone 0 save/uninstall: missing latest pass; not changed.");
                }

                if (tradeReady)
                {
                    ApplyMilestoneReplacement(
                        lines,
                        "Milestone 5 Trade UI vendor junk",
                        "Trade UI 进游戏实测：",
                        "- [x] Trade UI 进游戏实测：绑定 Trade 层命令后确认选中数量、totals 刷新、退出交易后状态正常。证据：`test_matrix.json` 最新 `trade_ui_vendor_junk=pass`。",
                        report,
                        ref changed);
                }
                else
                {
                    report.AppendLine("- Milestone 5 Trade UI vendor junk: missing latest pass; not changed.");
                }

                if (matrixReady)
                {
                    ApplyMilestoneReplacement(
                        lines,
                        "Milestone 10 in-game matrix",
                        "in-game test matrix：",
                        "- [x] in-game test matrix：Joppa、Grit Gate、商人、液体、枪械、数据盘、modded item。证据：`test_matrix.json` 中 Joppa/Grit Gate/商人/液体/枪械/数据盘/modded item 子项最新记录均为 `pass`。",
                        report,
                        ref changed);
                }
                else
                {
                    report.AppendLine("- Milestone 10 in-game matrix: missing one or more latest pass records; not changed.");
                    AppendMissingMatrixEvidence(report, latest);
                }

                if (changed == 0)
                {
                    report.AppendLine();
                    report.AppendLine("No file changes were necessary.");
                    AutopilotLog.Info(report.ToString());
                    AutopilotReportPopup.Show("Qud Autopilot: Milestone Update", report.ToString());
                    MessageQueue.AddPlayerMessage("Qud Autopilot milestone checklist already matched ready evidence.");
                    return;
                }

                File.WriteAllText(AutopilotPaths.MilestoneUpdateBackupFile, original);
                File.WriteAllText(AutopilotPaths.MilestonesFile, JoinMilestoneLines(lines));
                bool copied = AutopilotClipboard.TrySetText(AutopilotPaths.MilestonesFile);

                report.AppendLine();
                report.AppendLine("Updated lines: " + changed);
                report.AppendLine("Backup: " + AutopilotPaths.MilestoneUpdateBackupFile);
                report.AppendLine("Milestone file: " + AutopilotPaths.MilestonesFile + (copied ? " (path copied)" : string.Empty));

                AutopilotLog.Info(report.ToString());
                AutopilotReportPopup.Show("Qud Autopilot: Milestone Update", report.ToString());
                MessageQueue.AddPlayerMessage("Qud Autopilot updated milestone checklist from latest pass evidence.");
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not update milestone checklist: " + exception.Message);
                Popup.Show("Qud Autopilot could not update milestone checklist: " + exception.Message);
            }
        }

        private static void ClearRecords()
        {
            int choice = Popup.PickOption(
                Title: "Qud Autopilot Test Matrix",
                Intro: "Clear external test matrix records? This only edits Config/state/test_matrix.json.",
                Options: new string[] { "Cancel", "Clear records" });
            if (choice != 1)
            {
                return;
            }

            AutopilotTestMatrixState state = Load();
            int count = state.Records == null ? 0 : state.Records.Count;
            state.Records = new List<AutopilotTestMatrixRecord>();
            Write(state);
            AutopilotLog.Info("Cleared " + count + " test matrix record(s). File: " + AutopilotPaths.TestMatrixFile);
            MessageQueue.AddPlayerMessage("Qud Autopilot cleared " + count + " external test matrix record(s).");
        }

        private static string BuildRecordedReport()
        {
            AutopilotTestMatrixState state = Load();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot recorded manual test results");
            builder.AppendLine("File: " + AutopilotPaths.TestMatrixFile);
            builder.AppendLine("Records: " + (state.Records == null ? 0 : state.Records.Count));
            builder.AppendLine();

            if (state.Records == null || state.Records.Count == 0)
            {
                builder.AppendLine("- <none>");
                return builder.ToString();
            }

            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            builder.AppendLine("Latest by test:");
            for (int i = 0; i < TestIds.Length; i++)
            {
                AutopilotTestMatrixRecord record;
                if (!latest.TryGetValue(TestIds[i], out record))
                {
                    builder.AppendLine("- " + TestNames[i] + ": <not recorded>");
                    continue;
                }
                builder.AppendLine("- " + FormatRecord(record));
            }

            builder.AppendLine();
            builder.AppendLine("All records:");
            for (int i = 0; i < state.Records.Count; i++)
            {
                builder.AppendLine("- " + FormatRecord(state.Records[i]));
            }
            return builder.ToString();
        }

        private static string BuildValidationMarkdown()
        {
            AutopilotTestMatrixState state = Load();
            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            bool saveReady = IsLatestPass(latest, "save_uninstall");
            bool tradeReady = IsLatestPass(latest, "trade_ui_vendor_junk");
            bool matrixReady = IsInGameMatrixReady(latest);

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("# Qud Autopilot In-Game Validation Results");
            builder.AppendLine();
            builder.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            builder.AppendLine("Source JSON: `" + AutopilotPaths.TestMatrixFile + "`");
            builder.AppendLine("Rule: only the latest `pass` record counts as ready. Milestone 9 remains deferred by user request.");
            builder.AppendLine();

            builder.AppendLine("## Remaining Non-Deferred Milestones");
            builder.AppendLine();
            builder.AppendLine("| Milestone item | Readiness | Latest evidence |");
            builder.AppendLine("| --- | --- | --- |");
            AppendMarkdownRow(builder, "Milestone 0 save/uninstall no-crash", saveReady, Latest(latest, "save_uninstall"));
            AppendMarkdownRow(builder, "Milestone 5 Trade UI vendor junk", tradeReady, Latest(latest, "trade_ui_vendor_junk"));
            AppendMarkdownRow(builder, "Milestone 10 in-game matrix", matrixReady, null);
            builder.AppendLine();

            builder.AppendLine("## Matrix Subtests");
            builder.AppendLine();
            builder.AppendLine("| Test | Readiness | Latest evidence |");
            builder.AppendLine("| --- | --- | --- |");
            AppendMarkdownRow(builder, "Joppa baseline", IsLatestPass(latest, "joppa_baseline"), Latest(latest, "joppa_baseline"));
            AppendMarkdownRow(builder, "Grit Gate matrix", IsLatestPass(latest, "grit_gate_matrix"), Latest(latest, "grit_gate_matrix"));
            AppendMarkdownRow(builder, "Merchant / Zone Trade", IsLatestPass(latest, "merchant_zone_trade"), Latest(latest, "merchant_zone_trade"));
            AppendMarkdownRow(builder, "Liquid consolidation", IsLatestPass(latest, "liquids"), Latest(latest, "liquids"));
            AppendMarkdownRow(builder, "Guns / reload / ammo", IsLatestPass(latest, "guns_reload"), Latest(latest, "guns_reload"));
            AppendMarkdownRow(builder, "Data disk markers", IsLatestPass(latest, "data_disk_markers"), Latest(latest, "data_disk_markers"));
            AppendMarkdownRow(builder, "Modded item scrap", IsLatestPass(latest, "modded_item_scrap"), Latest(latest, "modded_item_scrap"));
            builder.AppendLine();

            builder.AppendLine("## Missing Pass Evidence");
            builder.AppendLine();
            int missing = 0;
            missing += AppendMissingMarkdown(builder, !saveReady, "save_uninstall");
            missing += AppendMissingMarkdown(builder, !tradeReady, "trade_ui_vendor_junk");
            if (!matrixReady)
            {
                for (int i = 0; i < MatrixMilestoneRequiredTestIds.Length; i++)
                {
                    missing += AppendMissingMarkdown(builder, !IsLatestPass(latest, MatrixMilestoneRequiredTestIds[i]), MatrixMilestoneRequiredTestIds[i]);
                }
            }
            if (missing == 0)
            {
                builder.AppendLine("- None. Review the notes/logs, then update `Docs/Milestones.zh-CN.md` manually.");
            }
            builder.AppendLine();

            builder.AppendLine("## All Manual Records");
            builder.AppendLine();
            if (state.Records == null || state.Records.Count == 0)
            {
                builder.AppendLine("- <none>");
            }
            else
            {
                for (int i = 0; i < state.Records.Count; i++)
                {
                    builder.AppendLine("- " + EscapeMarkdown(FormatRecord(state.Records[i])));
                }
            }

            return builder.ToString();
        }

        private static void AppendMarkdownRow(StringBuilder builder, string label, bool ready, AutopilotTestMatrixRecord latest)
        {
            builder.Append("| ");
            builder.Append(EscapeMarkdown(label));
            builder.Append(" | ");
            builder.Append(ready ? "ready" : "missing pass");
            builder.Append(" | ");
            builder.Append(EscapeMarkdown(FormatLatestEvidence(latest)));
            builder.AppendLine(" |");
        }

        private static string FormatLatestEvidence(AutopilotTestMatrixRecord latest)
        {
            if (latest == null)
            {
                return "<not recorded>";
            }

            string note = string.IsNullOrEmpty(latest.Note) ? string.Empty : "; note=" + latest.Note;
            return latest.Result
                + " at " + latest.RecordedAtLocal
                + "; zone=" + latest.ZoneDisplay
                + "; profile=" + latest.Profile
                + note;
        }

        private static int AppendMissingMarkdown(StringBuilder builder, bool condition, string testId)
        {
            if (!condition)
            {
                return 0;
            }

            builder.AppendLine("- `" + testId + "`");
            return 1;
        }

        private static string EscapeMarkdown(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        }

        private static string BuildMilestoneReadinessReport()
        {
            AutopilotTestMatrixState state = Load();
            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot milestone readiness");
            builder.AppendLine("Source: " + AutopilotPaths.TestMatrixFile);
            builder.AppendLine("Rule: only latest result=pass counts as ready; Milestone 9 remains deferred by user request.");
            builder.AppendLine();

            bool saveReady = IsLatestPass(latest, "save_uninstall");
            bool tradeReady = IsLatestPass(latest, "trade_ui_vendor_junk");
            bool matrixReady = IsInGameMatrixReady(latest);

            AppendReadinessRow(builder, "Milestone 0 in-game save/uninstall", saveReady, Latest(latest, "save_uninstall"));
            AppendReadinessRow(builder, "Milestone 5 Trade UI vendor junk", tradeReady, Latest(latest, "trade_ui_vendor_junk"));
            AppendReadinessRow(builder, "Milestone 10 in-game matrix", matrixReady, null);
            AppendReadinessRow(builder, "  Joppa baseline", IsLatestPass(latest, "joppa_baseline"), Latest(latest, "joppa_baseline"));
            AppendReadinessRow(builder, "  Grit Gate matrix", IsLatestPass(latest, "grit_gate_matrix"), Latest(latest, "grit_gate_matrix"));
            AppendReadinessRow(builder, "  Merchant / Zone Trade", IsLatestPass(latest, "merchant_zone_trade"), Latest(latest, "merchant_zone_trade"));
            AppendReadinessRow(builder, "  Liquids", IsLatestPass(latest, "liquids"), Latest(latest, "liquids"));
            AppendReadinessRow(builder, "  Guns / reload / ammo", IsLatestPass(latest, "guns_reload"), Latest(latest, "guns_reload"));
            AppendReadinessRow(builder, "  Data disk markers", IsLatestPass(latest, "data_disk_markers"), Latest(latest, "data_disk_markers"));
            AppendReadinessRow(builder, "  Modded item scrap", IsLatestPass(latest, "modded_item_scrap"), Latest(latest, "modded_item_scrap"));

            builder.AppendLine();
            if (saveReady && tradeReady && matrixReady)
            {
                builder.AppendLine("Non-deferred in-game evidence is complete. Update Milestones.zh-CN.md only after reviewing the actual notes/logs.");
            }
            else
            {
                builder.AppendLine("Still missing pass evidence:");
                if (!saveReady)
                {
                    builder.AppendLine("- save_uninstall");
                }
                if (!tradeReady)
                {
                    builder.AppendLine("- trade_ui_vendor_junk");
                }
                if (!matrixReady)
                {
                    AppendMissingMatrixEvidence(builder, latest);
                }
            }

            return builder.ToString();
        }

        private static void AppendMissingMatrixEvidence(StringBuilder builder, Dictionary<string, AutopilotTestMatrixRecord> latest)
        {
            for (int i = 0; i < MatrixMilestoneRequiredTestIds.Length; i++)
            {
                if (!IsLatestPass(latest, MatrixMilestoneRequiredTestIds[i]))
                {
                    builder.AppendLine("- " + MatrixMilestoneRequiredTestIds[i]);
                }
            }
        }

        private static string BuildWizardPrompt(string testId, TestContext context)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(GetTestName(testId));
            builder.AppendLine();
            builder.AppendLine(GetWizardCriteria(testId));
            builder.AppendLine();
            builder.AppendLine("Current context:");
            builder.AppendLine("- zone: " + (context == null ? "<unknown>" : context.ZoneDisplay + " [" + context.ZoneId + "]"));
            builder.AppendLine("- profile: " + AutopilotProfile.ActiveName);
            builder.AppendLine();
            builder.AppendLine("Choose pass only after the observed behavior matches the criteria.");
            return builder.ToString();
        }

        private static string GetWizardCriteria(string testId)
        {
            if (string.Equals(testId, "save_uninstall", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: create or use a test character, save, exit, remove/disable Qud Autopilot, reload that save, confirm the game reports at most recoverable mod warnings and does not crash, then restore/re-enable the mod and record the result here.";
            }
            if (string.Equals(testId, "trade_ui_vendor_junk", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: open a real merchant Trade UI, run Run vendor junk in trade UI, confirm selected count/totals refresh correctly, do not auto-confirm trade, exit trade, and confirm normal state afterward.";
            }
            if (string.Equals(testId, "joppa_baseline", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: in Joppa, run status/safety/helper, preview-only pickup/disassemble/reload/vendor/info actions, confirm menus work and disabled module switches no-op cleanly.";
            }
            if (string.Equals(testId, "grit_gate_matrix", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: in or near Grit Gate, cover tinker/vendor/data disk/modded-item contexts, confirm no custom Qud Autopilot saved object/part/effect/system is added by default.";
            }
            if (string.Equals(testId, "merchant_zone_trade", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: stand in a zone with merchants, run Zone Trade and Trade UI vendor junk diagnostics, confirm merchant filtering, item selection, and exit behavior are correct.";
            }
            if (string.Equals(testId, "liquids", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: carry water/acid/oil/blood or comparable pure liquids and liquid-fueled cells, preview/run liquids, confirm reserve rules, dangerous-liquid exclusions, and final containers are correct.";
            }
            if (string.Equals(testId, "guns_reload", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: carry empty or low-ammo missile weapons, matching ammo, and cell devices; preview/run reload/charge/unload as applicable and confirm safe summaries match observed item state.";
            }
            if (string.Equals(testId, "data_disk_markers", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: carry an unlearned data disk and relevant books/cells/containers; confirm display markers and local XML/info actions show expected details without adding custom saved parts.";
            }
            if (string.Equals(testId, "modded_item_scrap", StringComparison.OrdinalIgnoreCase))
            {
                return "Criteria: carry a modded item or robot limb, preview disassembly/scrap behavior, confirm normalized scrap key behavior and protected item rules are correct.";
            }
            return "Criteria: complete the manual observation described in Docs/TestPlan.zh-CN.md.";
        }

        private static string BuildWizardDefaultNote(string testId)
        {
            if (string.Equals(testId, "save_uninstall", StringComparison.OrdinalIgnoreCase))
            {
                return "manual save/uninstall/reload observed";
            }
            if (string.Equals(testId, "trade_ui_vendor_junk", StringComparison.OrdinalIgnoreCase))
            {
                return "manual Trade UI selection/totals/exit observed";
            }
            return "manual matrix observation";
        }

        private static string GetTestName(string testId)
        {
            for (int i = 0; i < TestIds.Length; i++)
            {
                if (string.Equals(TestIds[i], testId, StringComparison.OrdinalIgnoreCase))
                {
                    return TestNames[i];
                }
            }
            return string.IsNullOrEmpty(testId) ? "<unknown test>" : testId;
        }

        private static string BuildMilestoneApplyPreview(
            Dictionary<string, AutopilotTestMatrixRecord> latest,
            bool saveReady,
            bool tradeReady,
            bool matrixReady)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot milestone checklist apply preview");
            builder.AppendLine("Source: " + AutopilotPaths.TestMatrixFile);
            builder.AppendLine("Target: " + AutopilotPaths.MilestonesFile);
            builder.AppendLine("Backup: " + AutopilotPaths.MilestoneUpdateBackupFile);
            builder.AppendLine("Rule: latest result must be pass. Milestone 9 remains deferred and is never changed here.");
            builder.AppendLine();
            AppendReadinessRow(builder, "Milestone 0 save/uninstall", saveReady, Latest(latest, "save_uninstall"));
            AppendReadinessRow(builder, "Milestone 5 Trade UI vendor junk", tradeReady, Latest(latest, "trade_ui_vendor_junk"));
            AppendReadinessRow(builder, "Milestone 10 in-game matrix", matrixReady, null);
            if (!matrixReady)
            {
                builder.AppendLine("Missing matrix pass evidence:");
                AppendMissingMatrixEvidence(builder, latest);
            }
            return builder.ToString();
        }

        private static bool IsInGameMatrixReady(Dictionary<string, AutopilotTestMatrixRecord> latest)
        {
            for (int i = 0; i < MatrixMilestoneRequiredTestIds.Length; i++)
            {
                if (!IsLatestPass(latest, MatrixMilestoneRequiredTestIds[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static void ApplyMilestoneReplacement(
            List<string> lines,
            string label,
            string marker,
            string replacement,
            StringBuilder report,
            ref int changed)
        {
            bool found;
            bool wasChecked;
            bool lineChanged;
            ReplaceMilestoneLine(lines, marker, replacement, out found, out wasChecked, out lineChanged);
            if (!found)
            {
                report.AppendLine("- " + label + ": ready, but matching milestone line was not found; not changed.");
                return;
            }

            if (lineChanged)
            {
                changed++;
                report.AppendLine("- " + label + ": checked from latest pass evidence" + (wasChecked ? " (refreshed existing checked line)." : "."));
                return;
            }

            report.AppendLine("- " + label + ": already checked with current evidence text.");
        }

        private static void ReplaceMilestoneLine(
            List<string> lines,
            string marker,
            string replacement,
            out bool found,
            out bool wasChecked,
            out bool changed)
        {
            found = false;
            wasChecked = false;
            changed = false;

            if (lines == null)
            {
                return;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i] ?? string.Empty;
                if (!IsMilestoneLineForMarker(line, marker))
                {
                    continue;
                }

                found = true;
                wasChecked = line.StartsWith("- [x] ", StringComparison.OrdinalIgnoreCase);
                if (!string.Equals(line, replacement, StringComparison.Ordinal))
                {
                    lines[i] = replacement;
                    changed = true;
                }
                return;
            }
        }

        private static bool IsMilestoneLineForMarker(string line, string marker)
        {
            return line != null
                && (line.StartsWith("- [ ] " + marker, StringComparison.Ordinal)
                    || line.StartsWith("- [x] " + marker, StringComparison.OrdinalIgnoreCase));
        }

        private static List<string> SplitMilestoneLines(string text)
        {
            string normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
            List<string> lines = new List<string>(normalized.Split('\n'));
            if (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }
            return lines;
        }

        private static string JoinMilestoneLines(List<string> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                return string.Empty;
            }
            return string.Join("\n", lines.ToArray()) + "\n";
        }

        private static void AppendReadinessRow(StringBuilder builder, string label, bool ready, AutopilotTestMatrixRecord latest)
        {
            builder.Append("- ");
            builder.Append(label);
            builder.Append(": ");
            builder.Append(ready ? "ready" : "missing pass");
            if (latest != null)
            {
                builder.Append(" | latest=");
                builder.Append(latest.Result);
                builder.Append(" at ");
                builder.Append(latest.RecordedAtLocal);
                if (!string.IsNullOrEmpty(latest.Note))
                {
                    builder.Append(" note=\"");
                    builder.Append(latest.Note);
                    builder.Append("\"");
                }
            }
            builder.AppendLine();
        }

        private static bool IsLatestPass(Dictionary<string, AutopilotTestMatrixRecord> latest, string testId)
        {
            AutopilotTestMatrixRecord record = Latest(latest, testId);
            return record != null && string.Equals(record.Result, "pass", StringComparison.OrdinalIgnoreCase);
        }

        private static AutopilotTestMatrixRecord Latest(Dictionary<string, AutopilotTestMatrixRecord> latest, string testId)
        {
            if (latest == null || string.IsNullOrEmpty(testId))
            {
                return null;
            }

            AutopilotTestMatrixRecord record;
            return latest.TryGetValue(testId, out record) ? record : null;
        }

        private static string FormatRecord(AutopilotTestMatrixRecord record)
        {
            if (record == null)
            {
                return "<null>";
            }

            string note = string.IsNullOrEmpty(record.Note) ? string.Empty : " note=\"" + record.Note + "\"";
            return record.TestName
                + " => " + record.Result
                + " at " + record.RecordedAtLocal
                + " zone=" + record.ZoneDisplay
                + " [" + record.ZoneId + "]"
                + " profile=" + record.Profile
                + note;
        }

        private static Dictionary<string, AutopilotTestMatrixRecord> LatestByTestId(AutopilotTestMatrixState state)
        {
            Dictionary<string, AutopilotTestMatrixRecord> latest = new Dictionary<string, AutopilotTestMatrixRecord>(StringComparer.OrdinalIgnoreCase);
            if (state == null || state.Records == null)
            {
                return latest;
            }

            for (int i = 0; i < state.Records.Count; i++)
            {
                AutopilotTestMatrixRecord record = state.Records[i];
                if (record == null || string.IsNullOrEmpty(record.TestId))
                {
                    continue;
                }
                latest[record.TestId] = record;
            }
            return latest;
        }

        private static AutopilotTestMatrixState Load()
        {
            try
            {
                AutopilotPaths.EnsureDirectories();
                if (!File.Exists(AutopilotPaths.TestMatrixFile))
                {
                    AutopilotTestMatrixState created = new AutopilotTestMatrixState();
                    Write(created);
                    return created;
                }

                string json = File.ReadAllText(AutopilotPaths.TestMatrixFile);
                AutopilotTestMatrixState state = JsonConvert.DeserializeObject<AutopilotTestMatrixState>(json);
                if (state == null)
                {
                    return new AutopilotTestMatrixState();
                }
                if (state.Records == null)
                {
                    state.Records = new List<AutopilotTestMatrixRecord>();
                }
                return state;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not load test matrix state: " + exception.Message);
                return new AutopilotTestMatrixState();
            }
        }

        private static void Write(AutopilotTestMatrixState state)
        {
            try
            {
                AutopilotPaths.EnsureDirectories();
                if (state == null)
                {
                    state = new AutopilotTestMatrixState();
                }
                if (state.Records == null)
                {
                    state.Records = new List<AutopilotTestMatrixRecord>();
                }
                File.WriteAllText(AutopilotPaths.TestMatrixFile, JsonConvert.SerializeObject(state, Formatting.Indented));
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not write test matrix state: " + exception.Message);
            }
        }

        private static void TrimOldRecords(AutopilotTestMatrixState state)
        {
            if (state == null || state.Records == null)
            {
                return;
            }
            while (state.Records.Count > 200)
            {
                state.Records.RemoveAt(0);
            }
        }

        private static string[] BuildOptions(string[] values, string cancel)
        {
            string[] options = new string[values.Length + 1];
            for (int i = 0; i < values.Length; i++)
            {
                options[i] = values[i];
            }
            options[values.Length] = cancel;
            return options;
        }

        private static int AppendNextAction(StringBuilder builder, bool condition, string text)
        {
            if (!condition)
            {
                return 0;
            }
            builder.AppendLine("- " + text);
            return 1;
        }

        private static void AppendRow(StringBuilder builder, string label, bool present, string evidence, string nextAction)
        {
            builder.Append("- ");
            builder.Append(label);
            builder.Append(": ");
            builder.Append(present ? "context ready" : "not seen here");
            builder.Append(" | ");
            builder.Append(string.IsNullOrEmpty(evidence) ? "<none>" : evidence);
            if (!present)
            {
                builder.Append(" | next: ");
                builder.Append(nextAction);
            }
            builder.AppendLine();
        }

        private static string FormatCell(Cell cell)
        {
            if (cell == null)
            {
                return "<none>";
            }
            return cell.X + "," + cell.Y;
        }

        private static bool ContainsText(string text, string value)
        {
            return !string.IsNullOrEmpty(text)
                && !string.IsNullOrEmpty(value)
                && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsMerchantLike(GameObject obj)
        {
            if (obj == null || !obj.IsCreature || obj.IsPlayer())
            {
                return false;
            }
            return obj.HasPart("Commerce")
                || obj.HasPart("GenericInventoryRestocker")
                || obj.HasPart("Restocker")
                || obj.HasTagOrProperty("Merchant")
                || BlueprintContains(obj, "Merchant")
                || BlueprintContains(obj, "Trader")
                || BlueprintEquals(obj, "Mafeo")
                || BlueprintEquals(obj, "MafeoCopy")
                || BlueprintEquals(obj, "Wild Water Merchant")
                || BlueprintEquals(obj, "Wild Watervine Merchant")
                || BlueprintEquals(obj, "Tillifergaewicz");
        }

        private static bool IsLiquidLike(GameObject obj)
        {
            return obj != null
                && (obj.HasPart<LiquidVolume>()
                    || obj.HasPart("LiquidFueledEnergyCell")
                    || BlueprintContains(obj, "Waterskin")
                    || BlueprintContains(obj, "Canteen")
                    || BlueprintContains(obj, "Phial")
                    || BlueprintContains(obj, "Vial"));
        }

        private static bool IsAmmoLike(GameObject obj)
        {
            return obj != null
                && (BlueprintContains(obj, "Ammo")
                    || BlueprintContains(obj, "Arrow")
                    || BlueprintContains(obj, "Slug")
                    || BlueprintContains(obj, "Dart"));
        }

        private static bool IsBookLike(GameObject obj)
        {
            return obj != null
                && (obj.HasPart<Book>()
                    || obj.HasPart<Cookbook>()
                    || obj.HasPart<MarkovBook>()
                    || obj.HasPart<VillageHistoryBook>()
                    || obj.HasPart<MerchantRevealer>());
        }

        private static bool IsEnergyLike(GameObject obj)
        {
            return obj != null && (obj.HasPart<EnergyCell>() || obj.HasPart<EnergyCellSocket>());
        }

        private static bool IsModdedItemLike(GameObject obj)
        {
            if (obj == null || obj.PartsList == null)
            {
                return false;
            }

            for (int i = 0; i < obj.PartsList.Count; i++)
            {
                IPart part = obj.PartsList[i];
                if (part == null || string.IsNullOrEmpty(part.Name))
                {
                    continue;
                }
                if (part.Name.StartsWith("Mod", StringComparison.OrdinalIgnoreCase)
                    || part.Name.IndexOf("_Mod", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsStorageLike(GameObject obj)
        {
            return obj != null && !obj.IsCreature && obj.HasPart<Inventory>();
        }

        private static bool BlueprintEquals(GameObject obj, string value)
        {
            return obj != null
                && !string.IsNullOrEmpty(obj.Blueprint)
                && string.Equals(obj.Blueprint, value, StringComparison.OrdinalIgnoreCase);
        }

        private static bool BlueprintContains(GameObject obj, string value)
        {
            return obj != null
                && !string.IsNullOrEmpty(obj.Blueprint)
                && obj.Blueprint.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class TestContext
        {
            public readonly GameObject Actor;
            public readonly List<GameObject> Inventory = new List<GameObject>();
            public readonly List<GameObject> ZoneObjects = new List<GameObject>();
            public readonly string ZoneId;
            public readonly string ZoneDisplay;
            public readonly bool InJoppa;
            public readonly bool InGritGate;
            public readonly int Merchants;
            public readonly int LiquidItems;
            public readonly int MissileWeapons;
            public readonly int AmmoStacks;
            public readonly int EnergyItems;
            public readonly int DataDisks;
            public readonly int Books;
            public readonly int TinkerItems;
            public readonly int ModdedItems;
            public readonly int StorageLikeItems;
            public readonly AutopilotSafetyReport Safety;
            public readonly AutopilotFootprintReport Footprint;

            public TestContext(GameObject actor)
            {
                Actor = actor;
                if (actor != null)
                {
                    Inventory = actor.GetInventoryDirectAndEquipment() ?? new List<GameObject>();
                    if (actor.CurrentZone != null)
                    {
                        ZoneObjects = actor.CurrentZone.GetObjects() ?? new List<GameObject>();
                        ZoneId = actor.CurrentZone.ZoneID ?? string.Empty;
                        ZoneDisplay = string.IsNullOrEmpty(actor.CurrentZone.DisplayName) ? ZoneId : actor.CurrentZone.DisplayName;
                    }
                }

                if (string.IsNullOrEmpty(ZoneId))
                {
                    ZoneId = "<none>";
                }
                if (string.IsNullOrEmpty(ZoneDisplay))
                {
                    ZoneDisplay = ZoneId;
                }

                string zoneText = ZoneDisplay + " " + ZoneId;
                InJoppa = ContainsText(zoneText, "Joppa");
                InGritGate = ContainsText(zoneText, "Grit Gate") || ContainsText(zoneText, "GritGate");

                Merchants = Count(ZoneObjects, IsMerchantLike);
                LiquidItems = Count(Inventory, IsLiquidLike) + Count(ZoneObjects, IsLiquidLike);
                MissileWeapons = Count(Inventory, obj => obj != null && obj.HasPart<MissileWeapon>());
                AmmoStacks = Count(Inventory, IsAmmoLike) + Count(ZoneObjects, IsAmmoLike);
                EnergyItems = Count(Inventory, IsEnergyLike);
                DataDisks = Count(Inventory, obj => obj != null && obj.HasPart<DataDisk>());
                Books = Count(Inventory, IsBookLike);
                TinkerItems = Count(Inventory, obj => obj != null && obj.HasPart<TinkerItem>());
                ModdedItems = Count(Inventory, IsModdedItemLike);
                StorageLikeItems = Count(ZoneObjects, IsStorageLike);
                Safety = AutopilotSafety.Assess(actor);
                Footprint = AutopilotFootprintAudit.Run(actor);
            }

            private static int Count(List<GameObject> items, Predicate<GameObject> predicate)
            {
                if (items == null || predicate == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    try
                    {
                        if (predicate(items[i]))
                        {
                            count++;
                        }
                    }
                    catch
                    {
                        // Ignore one bad object so the helper remains useful in unstable test saves.
                    }
                }
                return count;
            }
        }
    }
}
