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
        public int Version { get; set; } = 2;
        public string CreatedBy { get; set; } = "Qud Autopilot";
        public string Notes { get; set; } = "Manual regression evidence. Records never edit milestone documentation and are external to Caves of Qud saves.";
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
        private static bool _lastLoadValid = true;
        private static string _lastLoadError;
        private static readonly string[] TestIds =
        {
            "fresh_install_defaults",
            "config_migration_preserves_user_data",
            "master_switch_off",
            "command_single_dispatch",
            "autoget_vanilla_veto",
            "pickup_topology",
            "charge_transaction",
            "safe_stack_transaction",
            "unload_transaction",
            "journal_display_reentrancy",
            "zone_trade_merchant_signal",
            "hostile_scope",
            "invalid_config_fail_closed",
            "invalid_settings_profile_liquids",
            "liquid_transaction",
            "bulk_vendor_services",
            "uninstall_default",
            "uninstall_notes_legacy",
            "trade_prompt_availability",
            "settings_single_source",
            "wiki_disclosure_boundary",
            "psychometry_activation_gate",
            "marker_signal_matrix",
            "footprint_loaded_scope",
            "protected_storage_retired",
            "tidy_event_trigger",
            "autodig_vanilla_fallback",
            "autodig_context_spike"
        };

        private static readonly string[] TestNames =
        {
            "P0: Fresh-install defaults",
            "P0: Config migration preserves user data",
            "P0: Master switch off",
            "P0: Command single dispatch",
            "P0: Autoget preserves vanilla veto",
            "P0: Pickup topology and interruption",
            "P0: Charge transaction",
            "P0: Safe Stack transaction",
            "P0: Unload transaction",
            "P0: Journal/display reentrancy",
            "P0: Zone Trade merchant signal",
            "P0: Hostile-check scope",
            "P0: Invalid rules fail closed",
            "P0: Invalid settings/profile/liquids fail closed",
            "P0: Liquid transaction conservation",
            "P0: Bulk vendor services",
            "P0: Default uninstall path",
            "P0: Notes/legacy uninstall path",
            "P1: Trade prompt availability",
            "P1: Settings have one source",
            "P1: Local Wiki disclosure boundary",
            "P1: Psychometry activation gate",
            "P1: Marker signal matrix",
            "P1: Footprint loaded-scope wording",
            "P1: Protected Storage retired",
            "P1: Tidy zone/rest trigger",
            "P1: Auto-dig vanilla fallback",
            "P1: Auto-dig contextual spike"
        };

        private const int P0TestCount = 18;

        private static readonly string[] Results =
        {
            "pass",
            "fail",
            "blocked",
            "needs retest",
            "note only"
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
                    "Record a manual regression result",
                    "Show recorded results",
                    "Show regression evidence summary",
                    "Export validation markdown",
                    "Clear recorded results",
                    "Close"
                });

            switch (choice)
            {
                case 0:
                    RecordResult(actor);
                    break;
                case 1:
                    ShowRecordedResults();
                    break;
                case 2:
                    ShowRegressionEvidence();
                    break;
                case 3:
                    ExportValidationMarkdown();
                    break;
                case 4:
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
            AppendRow(builder, "Exact disassembly blueprint", context.TinkerItems > 0, context.TinkerItems + " TinkerItem stack(s)", "Add one directly carried eligible item blueprint, then compare disassembly preview with an unlisted item.");
            AppendRow(builder, "Save footprint", context.Footprint.Findings == 0, context.Footprint.Summary, "Run Prepare Uninstall before removing the mod.");
            builder.AppendLine();
        }

        private static void AppendFeatureSwitchRows(StringBuilder builder)
        {
            AutopilotAutomationSettingsFile settings = AutopilotAutomationSettings.Current;
            builder.AppendLine("Global Options and external behavior settings:");
            builder.AppendLine("- Enable Qud Autopilot: " + AutopilotOption.IsEnabled);
            builder.AppendLine("- Safe mode: " + AutopilotOption.IsSafeMode);
            builder.AppendLine("- Vanilla autoget rule hook: " + settings.Pickup.HookVanillaAutoget);
            builder.AppendLine("- Original automatic-disassembly master: " + Options.AutoDisassembleScrap);
            builder.AppendLine("- Exact disassembly blueprints: " + AutopilotDisassemble.CountExactBlueprints(settings.Disassemble));
            builder.AppendLine("- Reactive reload: " + settings.Equipment.AutoReloadEmptyWeapons);
            builder.AppendLine("- Auto charge maintenance: " + settings.Equipment.AutoChargeMaintenance);
            builder.AppendLine("- Zone/rest auto tidy: " + settings.Tidy.AutoTidyAfterZoneOrRest);
            builder.AppendLine("- Hide empty trade conversation option: " + settings.Trade.HideEmptyTradeConversationOption);
            builder.AppendLine("- Bulk vendor services: " + settings.Trade.BulkVendorServices);
            builder.AppendLine("- Confirm bulk vendor estimated price: " + settings.Trade.ConfirmBulkVendorServicesPrice);
            builder.AppendLine("- Local wiki item action: " + settings.Info.LocalWikiItemAction);
            builder.AppendLine("- Wiki unidentified spoiler: " + settings.Info.LocalWikiAllowUnidentified);
            builder.AppendLine("- Important target markers: " + settings.Info.ImportantTargetMarkers);
            builder.AppendLine("- Journal important notes: " + settings.NotesSafety.ImportantTargetJournalNotes + " (persistent vanilla journal notes)");
            builder.AppendLine("- Journal location note: " + settings.NotesSafety.LocationNotes + " (persistent vanilla journal note)");
            builder.AppendLine("- Auto digging: " + settings.Explore.AutoDigging);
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
            wrote += AppendNextAction(builder, context.TinkerItems == 0, "Carry an identified, non-important TinkerItem for exact-blueprint disassembly tests.");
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

        private static void ShowRecordedResults()
        {
            string report = BuildRecordedReport();
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Recorded Test Results", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot test records shown. Details in log.");
        }

        private static void ShowRegressionEvidence()
        {
            string report = BuildRegressionEvidenceReport();
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Regression Evidence", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot regression evidence shown. Details in log.");
        }

        private static void ExportValidationMarkdown()
        {
            string markdown = BuildValidationMarkdown();
            try
            {
                AutopilotPaths.EnsureDirectories();
                AutopilotConfigRepository.WriteAllTextAtomic(
                    AutopilotPaths.ValidationReportFile,
                    markdown,
                    true);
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

        private static void ClearRecords()
        {
            int choice = Popup.PickOption(
                Title: "Qud Autopilot Test Matrix",
                Intro: "Clear external test matrix records? This only edits Local/QudAutopilot/validation/test_matrix.json.",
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

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("# Qud Autopilot Permanent Regression Evidence");
            builder.AppendLine();
            builder.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            builder.AppendLine("Source JSON: `" + AutopilotPaths.TestMatrixFile + "`");
            builder.AppendLine("Scope: manual observations only. This report never edits `Docs/Milestones.zh-CN.md`.");
            builder.AppendLine("Rule: an unrecorded test is `not verified`; an old or legacy test ID does not satisfy the current permanent matrix.");
            builder.AppendLine();

            builder.AppendLine("## Current Permanent Matrix");
            builder.AppendLine();
            builder.AppendLine("| Test ID | Priority | Evidence status | Latest evidence |");
            builder.AppendLine("| --- | --- | --- | --- |");
            for (int i = 0; i < TestIds.Length; i++)
            {
                AppendMarkdownRow(builder, TestIds[i], i < P0TestCount ? "P0" : "P1", Latest(latest, TestIds[i]));
            }
            builder.AppendLine();

            builder.AppendLine("## Missing Pass Evidence");
            builder.AppendLine();
            int missing = 0;
            for (int i = 0; i < TestIds.Length; i++)
            {
                missing += AppendMissingMarkdown(builder, !IsLatestPass(latest, TestIds[i]), TestIds[i]);
            }
            if (missing == 0)
            {
                builder.AppendLine("- None in the external record. Review the notes, logs, game build, commit, configuration snapshot and affected documentation manually before changing release status.");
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

        private static void AppendMarkdownRow(StringBuilder builder, string testId, string priority, AutopilotTestMatrixRecord latest)
        {
            builder.Append("| ");
            builder.Append(EscapeMarkdown(testId));
            builder.Append(" | ");
            builder.Append(priority);
            builder.Append(" | ");
            builder.Append(latest == null ? "not verified" : latest.Result);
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

        private static string BuildRegressionEvidenceReport()
        {
            AutopilotTestMatrixState state = Load();
            Dictionary<string, AutopilotTestMatrixRecord> latest = LatestByTestId(state);
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot permanent regression evidence");
            builder.AppendLine("Source: " + AutopilotPaths.TestMatrixFile);
            builder.AppendLine("Scope: manual observations only; this helper never edits milestone documentation.");
            builder.AppendLine("Rule: an absent current test ID is not verified. Legacy IDs remain as history but do not satisfy this matrix.");
            builder.AppendLine();

            int passing = 0;
            for (int i = 0; i < TestIds.Length; i++)
            {
                bool passed = IsLatestPass(latest, TestIds[i]);
                if (passed)
                {
                    passing++;
                }
                AppendReadinessRow(builder, TestNames[i], passed, Latest(latest, TestIds[i]));
            }

            builder.AppendLine();
            builder.AppendLine("Observed latest pass records: " + passing + "/" + TestIds.Length + ".");
            builder.AppendLine("A complete record is still not release approval: review game build, mod commit, other mods, configuration snapshot, notes and logs manually.");
            return builder.ToString();
        }

        private static void AppendReadinessRow(StringBuilder builder, string label, bool ready, AutopilotTestMatrixRecord latest)
        {
            builder.Append("- ");
            builder.Append(label);
            builder.Append(": ");
            builder.Append(ready ? "latest pass recorded" : "not verified");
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
                AutopilotConfigSnapshot snapshot;
                string error;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    AutopilotPaths.TestMatrixFile,
                    AutopilotConfigKind.State,
                    out snapshot,
                    out error);
                if (status == AutopilotConfigReadStatus.Missing)
                {
                    AutopilotTestMatrixState created = new AutopilotTestMatrixState();
                    _lastLoadValid = true;
                    _lastLoadError = null;
                    Write(created);
                    return created;
                }
                if (status == AutopilotConfigReadStatus.Invalid)
                {
                    _lastLoadValid = false;
                    _lastLoadError = error;
                    AutopilotLog.Warn("Test matrix state safe-paused: " + error);
                    return new AutopilotTestMatrixState();
                }

                AutopilotTestMatrixState state =
                    JsonConvert.DeserializeObject<AutopilotTestMatrixState>(snapshot.Content);
                if (state == null || state.Version != 2)
                {
                    _lastLoadValid = false;
                    _lastLoadError = "Unsupported test matrix version; expected version 2.";
                    return new AutopilotTestMatrixState();
                }
                if (state.Records == null)
                {
                    state.Records = new List<AutopilotTestMatrixRecord>();
                }
                _lastLoadValid = true;
                _lastLoadError = null;
                return state;
            }
            catch (Exception exception)
            {
                _lastLoadValid = false;
                _lastLoadError = exception.Message;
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
                if (!_lastLoadValid && File.Exists(AutopilotPaths.TestMatrixFile))
                {
                    throw new InvalidOperationException("Invalid test matrix was not overwritten: " + _lastLoadError);
                }
                state.Version = 2;
                state.Notes = "Manual regression evidence. Records never edit milestone documentation and are external to Caves of Qud saves.";
                bool written;
                string error;
                if (!AutopilotConfigRepository.TryWriteValidatedJson(
                    AutopilotPaths.TestMatrixFile,
                    JsonConvert.SerializeObject(state, Formatting.Indented) + Environment.NewLine,
                    AutopilotConfigKind.State,
                    true,
                    out written,
                    out error))
                {
                    throw new InvalidOperationException(error);
                }
                _lastLoadValid = true;
                _lastLoadError = null;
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
