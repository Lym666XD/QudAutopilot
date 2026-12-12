using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using XRL;
using XRL.Messages;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    public static class AutopilotCommands
    {
        public const string OpenMenu = "QudAutopilot_OpenMenu";
        public const string ShowStatus = "QudAutopilot_ShowStatus";
        public const string InitializeConfig = "QudAutopilot_InitializeConfig";
        public const string SelectProfile = "QudAutopilot_SelectProfile";
        public const string RuleEditor = "QudAutopilot_RuleEditor";
        public const string ProtectedStorage = "QudAutopilot_ProtectedStorage";
        public const string ImportantTargets = "QudAutopilot_ImportantTargets";
        public const string LocationNotes = "QudAutopilot_LocationNotes";
        public const string SafetyReport = "QudAutopilot_SafetyReport";
        public const string PrepareUninstall = "QudAutopilot_PrepareUninstall";
        public const string ShowLogPath = "QudAutopilot_ShowLogPath";
        public const string PreviewDisassemble = "QudAutopilot_PreviewDisassemble";
        public const string RunDisassemble = "QudAutopilot_RunDisassemble";
        public const string PreviewPickup = "QudAutopilot_PreviewPickup";
        public const string RunPickup = "QudAutopilot_RunPickup";
        public const string PreviewZonePickup = "QudAutopilot_PreviewZonePickup";
        public const string RunZonePickup = "QudAutopilot_RunZonePickup";
        public const string ZoneLootList = "QudAutopilot_ZoneLootList";
        public const string PreviewReload = "QudAutopilot_PreviewReload";
        public const string RunReload = "QudAutopilot_RunReload";
        public const string PreviewCharge = "QudAutopilot_PreviewCharge";
        public const string RunCharge = "QudAutopilot_RunCharge";
        public const string PreviewUnload = "QudAutopilot_PreviewUnload";
        public const string RunUnload = "QudAutopilot_RunUnload";
        public const string PreviewSell = "QudAutopilot_PreviewSell";
        public const string RunSell = "QudAutopilot_RunSell";
        public const string PreviewBuy = "QudAutopilot_PreviewBuy";
        public const string RunBuy = "QudAutopilot_RunBuy";
        public const string ZoneTrade = "QudAutopilot_ZoneTrade";
        public const string StructuredPreview = "QudAutopilot_StructuredPreview";
        public const string InventoryAdvisor = "QudAutopilot_InventoryAdvisor";
        public const string PreviewSafeStack = "QudAutopilot_PreviewSafeStack";
        public const string RunSafeStack = "QudAutopilot_RunSafeStack";
        public const string PreviewLiquids = "QudAutopilot_PreviewLiquids";
        public const string RunLiquids = "QudAutopilot_RunLiquids";
        public const string BlueprintPanel = "QudAutopilot_BlueprintPanel";
        public const string BulkVendorRepair = "QudAutopilot_BulkVendorRepair";
        public const string BulkVendorRecharge = "QudAutopilot_BulkVendorRecharge";
        public const string ManageTradeLists = "QudAutopilot_ManageTradeLists";
    }

    public static class AutopilotOption
    {
        public const string Enabled = "QudAutopilot_OptionEnabled";
        public const string SafeMode = "QudAutopilot_OptionSafeMode";
        public const string Verbose = "QudAutopilot_OptionVerbose";
        public const string DebugLogging = "QudAutopilot_OptionDebugLogging";
        public const string UnityLogging = "QudAutopilot_OptionUnityLogging";
        public const string DeduplicateLogMessages = "QudAutopilot_OptionDeduplicateLogMessages";
        public const string HideRoutineWatervinePassBy = "QudAutopilot_OptionHideRoutineWatervinePassBy";
        public const string DeduplicateBlockedPathMessages = "QudAutopilot_OptionDeduplicateBlockedPathMessages";
        public const string TraceCommands = "QudAutopilot_OptionTraceCommands";
        public const string SafetyRange = "QudAutopilot_OptionSafetyRange";
        public const string RuleEditorModule = "QudAutopilot_OptionRuleEditorModule";
        public const string DisassembleModule = "QudAutopilot_OptionDisassembleModule";
        public const string PickupModule = "QudAutopilot_OptionPickupModule";
        public const string ZonePickupModule = "QudAutopilot_OptionZonePickupModule";
        public const string ReloadModule = "QudAutopilot_OptionReloadModule";
        public const string ChargeModule = "QudAutopilot_OptionChargeModule";
        public const string UnloadModule = "QudAutopilot_OptionUnloadModule";
        public const string SellModule = "QudAutopilot_OptionSellModule";
        public const string BuyModule = "QudAutopilot_OptionBuyModule";
        public const string ZoneTradeModule = "QudAutopilot_OptionZoneTradeModule";
        public const string StructuredPreviewModule = "QudAutopilot_OptionStructuredPreviewModule";
        public const string InventoryAdvisorModule = "QudAutopilot_OptionInventoryAdvisorModule";
        public const string SafeStackModule = "QudAutopilot_OptionSafeStackModule";
        public const string LiquidsModule = "QudAutopilot_OptionLiquidsModule";
        public const string BlueprintPanelModule = "QudAutopilot_OptionBlueprintPanelModule";
        public const string PsychometryModule = "QudAutopilot_OptionPsychometryModule";
        public const string ImportantTargetsModule = "QudAutopilot_OptionImportantTargetsModule";
        public const string LocationNotesModule = "QudAutopilot_OptionLocationNotesModule";
        public const string ReactiveReload = "QudAutopilot_OptionReactiveReload";
        public const string AutoDisassembleAfterPickup = "QudAutopilot_OptionAutoDisassembleAfterPickup";
        public const string ChargeLowThresholdOption = "QudAutopilot_OptionChargeLowThreshold";
        public const string ChargeMinGainOption = "QudAutopilot_OptionChargeMinGain";
        public const string HookAutoget = "QudAutopilot_OptionHookAutoget";
        public const string CopperWireMode = "QudAutopilot_OptionCopperWireMode";
        public const string CopperWireMinLength = "QudAutopilot_OptionCopperWireMinLength";
        public const string NormalizeScrapToggleKeys = "QudAutopilot_OptionNormalizeScrapToggleKeys";
        public const string DisplayMarkers = "QudAutopilot_OptionDisplayMarkers";
        public const string BookMarkers = "QudAutopilot_OptionBookMarkers";
        public const string DataDiskMarkers = "QudAutopilot_OptionDataDiskMarkers";
        public const string LiquidContainerMarkers = "QudAutopilot_OptionLiquidContainerMarkers";
        public const string LowCellMarkers = "QudAutopilot_OptionLowCellMarkers";
        public const string ImportantTargetMarkers = "QudAutopilot_OptionImportantTargetMarkers";
        public const string LocalXmlItemAction = "QudAutopilot_OptionLocalXmlItemAction";
        public const string CookingIngredientHints = "QudAutopilot_OptionCookingIngredientHints";
        public const string ShowParasangRegion = "QudAutopilot_OptionShowParasangRegion";
        public const string HideCompanionChatter = "QudAutopilot_OptionHideCompanionChatter";
        public const string ImportantTargetJournalNotes = "QudAutopilot_OptionImportantTargetJournalNotes";
        public const string LocationNotes = "QudAutopilot_OptionLocationNotes";
        public const string LocationNoteRegional = "QudAutopilot_OptionLocationNoteRegional";
        public const string AutoDigging = "QudAutopilot_OptionAutoDigging";
        public const string AutoexploreIgnoreDistantHostiles = "QudAutopilot_OptionAutoexploreIgnoreDistantHostiles";
        public const string AutoexploreIgnoreDistantHostileRangeOption = "QudAutopilot_OptionAutoexploreIgnoreDistantHostileRange";
        public const string AutoexploreStopReasonMessages = "QudAutopilot_OptionAutoexploreStopReasonMessages";
        public const string AutoexplorePrep = "QudAutopilot_OptionAutoexplorePrep";
        public const string AutoexplorePrepReload = "QudAutopilot_OptionAutoexplorePrepReload";
        public const string AutoexplorePrepPickup = "QudAutopilot_OptionAutoexplorePrepPickup";
        public const string AutoexplorePrepInventoryHint = "QudAutopilot_OptionAutoexplorePrepInventoryHint";
        public const string ProtectedStorage = "QudAutopilot_OptionProtectedStorage";
        public const string AutoRecordProtectedStorage = "QudAutopilot_OptionAutoRecordProtectedStorage";
        public const string ProtectedStorageRadiusOption = "QudAutopilot_OptionProtectedStorageRadius";

        public static bool IsEnabled => AutopilotFeatureGate.IsMasterEnabled;
        public static bool IsSafeMode => Options.GetOption(SafeMode, "Yes").EqualsNoCase("Yes");
        public static bool IsVerbose => Options.GetOption(Verbose, "Yes").EqualsNoCase("Yes");
        public static bool IsDebugLogging => Options.GetOption(DebugLogging, "Yes").EqualsNoCase("Yes");
        public static bool IsUnityLogging => Options.GetOption(UnityLogging, "Yes").EqualsNoCase("Yes");
        public static bool IsDeduplicateLogMessages => Options.GetOption(DeduplicateLogMessages, "Yes").EqualsNoCase("Yes");
        public static bool IsHideRoutineWatervinePassBy => IsEnabled
            && Options.GetOption(HideRoutineWatervinePassBy, "No").EqualsNoCase("Yes");
        public static bool IsDeduplicateBlockedPathMessages => IsEnabled
            && Options.GetOption(DeduplicateBlockedPathMessages, "No").EqualsNoCase("Yes");
        public static bool IsTraceCommands => Options.GetOption(TraceCommands, "No").EqualsNoCase("Yes");
        public static bool IsRuleEditorModule => true;
        public static bool IsDisassembleModule => true;
        public static bool IsPickupModule => true;
        public static bool IsZonePickupModule => true;
        public static bool IsReloadModule => true;
        public static bool IsChargeModule => true;
        public static bool IsUnloadModule => true;
        public static bool IsSellModule => true;
        public static bool IsBuyModule => true;
        public static bool IsZoneTradeModule => true;
        public static bool IsHideEmptyTradeConversationOption => IsEnabled
            && AutopilotAutomationSettings.Current.Trade.HideEmptyTradeConversationOption;
        public static bool IsBulkVendorServices => IsEnabled
            && AutopilotAutomationSettings.Current.Trade.BulkVendorServices;
        public static bool IsConfirmBulkVendorServicesPrice => AutopilotAutomationSettings.Current.Trade.ConfirmBulkVendorServicesPrice;
        public static bool IsStructuredPreviewModule => true;
        public static bool IsInventoryAdvisorModule => true;
        public static bool IsSafeStackModule => true;
        public static bool IsLiquidsModule => true;
        public static bool IsBlueprintPanelModule => true;
        public static bool IsPsychometryModule => IsEnabled && AutopilotAutomationSettings.Current.Equipment.MassPsychometryPrompt;
        public static bool IsImportantTargetsModule => true;
        public static bool IsLocationNotesModule => true;
        public static bool IsReactiveReload => IsEnabled && AutopilotAutomationSettings.Current.Equipment.AutoReloadEmptyWeapons;
        public static bool IsHookAutoget => IsEnabled
            && AutopilotAutomationSettings.Current.Pickup.HookVanillaAutoget;
        public static bool IsDisplayMarkers => true;
        public static bool IsBookMarkers => IsEnabled && AutopilotAutomationSettings.Current.Info.BookImportanceMarkers;
        public static bool IsDataDiskMarkers => IsEnabled && AutopilotAutomationSettings.Current.Info.DataDiskImportanceMarkers;
        public static bool IsLiquidContainerMarkers => IsEnabled && AutopilotAutomationSettings.Current.Info.LiquidContainerImportanceMarkers;
        public static bool IsLowCellMarkers => IsEnabled && AutopilotAutomationSettings.Current.Info.LowCellImportanceMarkers;
        public static bool IsImportantTargetMarkers => IsEnabled && AutopilotAutomationSettings.Current.Info.ImportantTargetMarkers;
        public static bool IsLocalXmlItemAction => IsEnabled && AutopilotAutomationSettings.Current.Info.LocalWikiItemAction;
        public static bool IsLocalWikiAllowUnidentified => IsEnabled && AutopilotAutomationSettings.Current.Info.LocalWikiAllowUnidentified;
        public static bool IsCookingIngredientHints => IsEnabled && AutopilotAutomationSettings.Current.Info.CookingIngredientHints;
        public static bool IsShowParasangRegionConfigured => Options.GetOption(ShowParasangRegion, "Yes").EqualsNoCase("Yes");
        public static bool IsShowParasangRegion => IsEnabled && IsShowParasangRegionConfigured;
        public static bool IsImportantTargetJournalNotes => IsEnabled && AutopilotAutomationSettings.Current.NotesSafety.ImportantTargetJournalNotes;
        public static bool IsLocationNotes => IsEnabled && AutopilotAutomationSettings.Current.NotesSafety.LocationNotes;
        public static bool IsLocationNoteRegional => IsEnabled && AutopilotAutomationSettings.Current.NotesSafety.LocationNoteRegional;
        public static bool IsAutoDigging => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoDigging;
        public static bool IsAutoexploreIgnoreDistantHostiles => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoexploreIgnoreDistantHostiles;
        public static bool IsAutoexploreStopReasonMessages => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoexploreStopReasonMessages;
        public static bool IsAutoexplorePrep => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoexplorePrep;
        public static bool IsAutoexplorePrepReload => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoexplorePrepReload;
        public static bool IsAutoexplorePrepPickup => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoexplorePrepPickup;
        public static bool IsAutoexplorePrepInventoryHint => IsEnabled && AutopilotAutomationSettings.Current.Explore.AutoexplorePrepInventoryHint;
        public static bool IsPauseForEitherOrCountdown => IsEnabled && AutopilotAutomationSettings.Current.Explore.PauseForEitherOrCountdown;
        public static string CopperWireAutogetMode => "Never";
        public static int CopperWireAutogetMinLength => int.MaxValue;
        public static int ChargeLowThreshold => AutopilotAutomationSettings.Current.Equipment.ChargeLowThreshold;
        public static int ChargeMinGain => AutopilotAutomationSettings.Current.Equipment.ChargeMinGain;
        public static int SafetyScanRange => GetIntOption(SafetyRange, 30);
        public static int AutoexploreIgnoreDistantHostileRange => AutopilotAutomationSettings.Current.Explore.AutoexploreIgnoreDistantHostileRange;
        public static bool IsAutoChargeMaintenance => IsEnabled && AutopilotAutomationSettings.Current.Equipment.AutoChargeMaintenance;
        public static bool IsReactiveCellReplacement => IsEnabled && AutopilotAutomationSettings.Current.Equipment.ReactiveCellReplacement;
        public static bool IsAutoTidyAfterRest => IsEnabled && AutopilotAutomationSettings.Current.Tidy.AutoTidyAfterRest;

        private static int GetIntOption(string id, int defaultValue)
        {
            int value;
            if (int.TryParse(Options.GetOption(id, defaultValue.ToString()), out value))
            {
                return value;
            }
            return defaultValue;
        }
    }

    internal static class AutopilotCommandRouter
    {
        public static bool Handle(GameObject actor, string command)
        {
            if (actor == null || command == null || !actor.IsPlayer())
            {
                return false;
            }

            if (command.StartsWith("QudAutopilot_", StringComparison.Ordinal))
            {
                AutopilotFeature gateFeature = IsRecoveryCommand(command)
                    ? RecoveryFeatureForCommand(command)
                    : AutopilotFeature.GameplayCommand;
                if (!AutopilotFeatureGate.CanRun(gateFeature, actor))
                {
                    if (AutopilotFeatureGate.OptionsReady)
                    {
                        MessageQueue.AddPlayerMessage("Qud Autopilot gameplay is disabled by the master switch.");
                    }
                    return true;
                }
            }

            switch (command)
            {
                case AutopilotCommands.OpenMenu:
                    Execute(command, actor, OpenMenu);
                    return true;
                case AutopilotCommands.ShowStatus:
                    Execute(command, actor, ShowStatus);
                    return true;
                case AutopilotCommands.InitializeConfig:
                    Execute(command, actor, InitializeConfig);
                    return true;
                case AutopilotCommands.SelectProfile:
                    Execute(command, actor, SelectProfile);
                    return true;
                case AutopilotCommands.RuleEditor:
                    Execute(command, actor, RuleEditor);
                    return true;
                case AutopilotCommands.ProtectedStorage:
                    Execute(command, actor, ShowProtectedStorageRetired);
                    return true;
                case AutopilotCommands.ImportantTargets:
                    Execute(command, actor, ManageImportantTargets);
                    return true;
                case AutopilotCommands.LocationNotes:
                    Execute(command, actor, ManageLocationNotes);
                    return true;
                case AutopilotCommands.SafetyReport:
                    Execute(command, actor, ShowSafetyReport);
                    return true;
                case AutopilotCommands.PrepareUninstall:
                    Execute(command, actor, PrepareUninstall);
                    return true;
                case AutopilotCommands.ShowLogPath:
                    Execute(command, actor, ShowLogPath);
                    return true;
                case AutopilotCommands.PreviewDisassemble:
                    ExecuteFeature(command, actor, AutopilotOption.IsDisassembleModule, "disassembly", PreviewDisassemble);
                    return true;
                case AutopilotCommands.RunDisassemble:
                    ExecuteFeature(command, actor, AutopilotOption.IsDisassembleModule, "disassembly", RunDisassemble);
                    return true;
                case AutopilotCommands.PreviewPickup:
                    ExecuteFeature(command, actor, AutopilotOption.IsPickupModule, "nearby pickup", PreviewPickup);
                    return true;
                case AutopilotCommands.RunPickup:
                    ExecuteFeature(command, actor, AutopilotOption.IsPickupModule, "nearby pickup", RunPickup);
                    return true;
                case AutopilotCommands.PreviewZonePickup:
                    ExecuteFeature(command, actor, AutopilotOption.IsZonePickupModule, "zone pickup", PreviewZonePickup);
                    return true;
                case AutopilotCommands.RunZonePickup:
                    ExecuteFeature(command, actor, AutopilotOption.IsZonePickupModule, "zone pickup", RunZonePickup);
                    return true;
                case AutopilotCommands.ZoneLootList:
                    ExecuteFeature(command, actor, AutopilotOption.IsZonePickupModule, "zone loot browser", BrowseZoneLoot);
                    return true;
                case AutopilotCommands.PreviewReload:
                    ExecuteFeature(command, actor, AutopilotOption.IsReloadModule, "reload", PreviewReload);
                    return true;
                case AutopilotCommands.RunReload:
                    ExecuteFeature(command, actor, AutopilotOption.IsReloadModule, "reload", RunReload);
                    return true;
                case AutopilotCommands.PreviewCharge:
                    ExecuteFeature(command, actor, AutopilotOption.IsChargeModule, "charge", PreviewCharge);
                    return true;
                case AutopilotCommands.RunCharge:
                    ExecuteFeature(command, actor, AutopilotOption.IsChargeModule, "charge", RunCharge);
                    return true;
                case AutopilotCommands.PreviewUnload:
                    ExecuteFeature(command, actor, AutopilotOption.IsUnloadModule, "unload", PreviewUnload);
                    return true;
                case AutopilotCommands.RunUnload:
                    ExecuteFeature(command, actor, AutopilotOption.IsUnloadModule, "unload", RunUnload);
                    return true;
                case AutopilotCommands.PreviewSell:
                    ExecuteFeature(command, actor, AutopilotOption.IsSellModule, "auto sell", PreviewSell);
                    return true;
                case AutopilotCommands.RunSell:
                    ExecuteFeature(command, actor, AutopilotOption.IsSellModule, "trade auto-mark", RunSell);
                    return true;
                case AutopilotCommands.PreviewBuy:
                    ExecuteFeature(command, actor, AutopilotOption.IsBuyModule, "buy candidates", PreviewBuy);
                    return true;
                case AutopilotCommands.RunBuy:
                    ExecuteFeature(command, actor, AutopilotOption.IsBuyModule, "buy candidates", RunBuy);
                    return true;
                case AutopilotCommands.ZoneTrade:
                    ExecuteFeature(command, actor, AutopilotOption.IsZoneTradeModule, "zone trade", BrowseZoneTrade);
                    return true;
                case AutopilotCommands.StructuredPreview:
                    ExecuteFeature(command, actor, AutopilotOption.IsStructuredPreviewModule, "structured preview", BrowseStructuredPreview);
                    return true;
                case AutopilotCommands.InventoryAdvisor:
                    ExecuteFeature(command, actor, AutopilotOption.IsInventoryAdvisorModule, "inventory advisor", ShowInventoryAdvisor);
                    return true;
                case AutopilotCommands.PreviewSafeStack:
                    ExecuteFeature(command, actor, AutopilotOption.IsSafeStackModule, "safe stack", PreviewSafeStack);
                    return true;
                case AutopilotCommands.RunSafeStack:
                    ExecuteFeature(command, actor, AutopilotOption.IsSafeStackModule, "safe stack", RunSafeStack);
                    return true;
                case AutopilotCommands.PreviewLiquids:
                    ExecuteFeature(command, actor, AutopilotOption.IsLiquidsModule, "liquids", PreviewLiquids);
                    return true;
                case AutopilotCommands.RunLiquids:
                    ExecuteFeature(command, actor, AutopilotOption.IsLiquidsModule, "liquids", RunLiquids);
                    return true;
                case AutopilotCommands.BlueprintPanel:
                    ExecuteFeature(command, actor, AutopilotOption.IsLocalXmlItemAction, "local wiki/XML", ShowBlueprintPanel);
                    return true;
                default:
                    return false;
            }
        }

        private static void Execute(string command, GameObject actor, Action<GameObject> action)
        {
            try
            {
                AutopilotBootstrap.EnsureInitialized("command " + command, IsRecoveryCommand(command));
                if (AutopilotOption.IsTraceCommands)
                {
                    AutopilotLog.Debug("Handling command: " + command);
                }
                action(actor);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Command failed: " + command, exception);
                MessageQueue.AddPlayerMessage("Qud Autopilot command failed. See log: " + AutopilotPaths.LogFile);
            }
        }

        private static void ExecuteFeature(string command, GameObject actor, bool enabled, string featureName, Action<GameObject> action)
        {
            Execute(command, actor, a => RunFeatureAction(a, enabled, featureName, action, command));
        }

        private static void RunFeatureAction(GameObject actor, bool enabled, string featureName, Action<GameObject> action, string command = null)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, actor, enabled))
            {
                string message = "Qud Autopilot " + featureName + " is disabled by the master switch or feature setting.";
                AutopilotLog.Info(message + (string.IsNullOrEmpty(command) ? string.Empty : " Command skipped: " + command));
                MessageQueue.AddPlayerMessage(message);
                return;
            }

            action(actor);
        }

        internal static bool IsRecoveryCommand(string command)
        {
            switch (command)
            {
                case AutopilotCommands.OpenMenu:
                case AutopilotCommands.ShowStatus:
                case AutopilotCommands.InitializeConfig:
                case AutopilotCommands.SelectProfile:
                case AutopilotCommands.RuleEditor:
                case AutopilotCommands.ProtectedStorage:
                case AutopilotCommands.ImportantTargets:
                case AutopilotCommands.LocationNotes:
                case AutopilotCommands.SafetyReport:
                case AutopilotCommands.PrepareUninstall:
                case AutopilotCommands.ShowLogPath:
                    return true;
                default:
                    return false;
            }
        }

        private static AutopilotFeature RecoveryFeatureForCommand(string command)
        {
            switch (command)
            {
                case AutopilotCommands.PrepareUninstall:
                    return AutopilotFeature.Cleanup;
                case AutopilotCommands.ShowStatus:
                case AutopilotCommands.SafetyReport:
                case AutopilotCommands.ShowLogPath:
                    return AutopilotFeature.Diagnostic;
                default:
                    return AutopilotFeature.Configuration;
            }
        }

        private static string CheckBox(bool value)
        {
            return value ? "{{G|[x]}} " : "{{y|[ ]}} ";
        }

        private static void OpenMenu(GameObject actor)
        {
            string[] options =
            {
                "Status / config",
                "Pickup / zone loot",
                "Disassembly",
                "Trade / buy / sell",
                "Equipment maintenance",
                "Tidy pack",
                "Information / wiki",
                "Appearance editor",
                "Explore",
                "Notes / safety",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title(),
                Intro: "Choose an action.",
                Options: options);

            switch (choice)
            {
                case 0:
                    ShowStatusMenu(actor);
                    break;
                case 1:
                    ShowPickupMenu(actor);
                    break;
                case 2:
                    ShowDisassemblyMenu(actor);
                    break;
                case 3:
                    ShowTradeMenu(actor);
                    break;
                case 4:
                    ShowMaintenanceMenu(actor);
                    break;
                case 5:
                    ShowLiquidMenu(actor);
                    break;
                case 6:
                    ShowInformationMenu(actor);
                    break;
                case 7:
                    AppearanceCommands.OpenAppearanceEditor();
                    break;
                case 8:
                    ShowExploreMenu(actor);
                    break;
                case 9:
                    ShowNotesSafetyMenu(actor);
                    break;
            }
        }

        private static void ShowStatusMenu(GameObject actor)
        {
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Status / Config"),
                Intro: "Configuration lives outside the save.",
                Options: new string[]
                {
                    "Show status",
                    "Show automation settings",
                    "Review/approve pending legacy migration",
                    "Initialize/check config",
                    "Select rule profile",
                    "Create rule from item",
                    "Show config/log paths",
                    "Back"
                });

            switch (choice)
            {
                case 0:
                    ShowStatus(actor);
                    break;
                case 1:
                    ShowAutomationSettings(actor);
                    break;
                case 2:
                    ReviewLegacyMigration(actor);
                    break;
                case 3:
                    InitializeConfig(actor);
                    break;
                case 4:
                    SelectProfile(actor);
                    break;
                case 5:
                    RuleEditor(actor);
                    break;
                case 6:
                    ShowLogPath(actor);
                    break;
            }
        }

        private static void ShowPickupMenu(GameObject actor)
        {
            AutopilotPickupAutomationSettings settings = AutopilotAutomationSettings.Current.Pickup;
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Pickup / Zone Loot"),
                Intro: "Pickup behavior comes from the validated external automation settings.",
                Options: new string[]
                {
                    "Edit pickup whitelist",
                    "Toggle vanilla autoget rule hook: " + (settings.HookVanillaAutoget ? "Yes" : "No"),
                    "Toggle pickup player-dropped items: " + (settings.PickupPlayerDropped ? "Yes" : "No"),
                    "Toggle pickup liquid containers: " + (settings.PickupLiquidContainers ? "Yes" : "No"),
                    "Set pickup overweight allowance: " + settings.OverweightAllowance.ToString("0.###"),
                    "Preview nearby pickup",
                    "Run nearby pickup",
                    "Preview zone pickup",
                    "Run zone pickup",
                    "Browse/sort zone loot",
                    "Create rule from item",
                    "Back"
                });

            switch (choice)
            {
                case 0:
                    AutopilotAutomationSettings.EditPickupWhitelist();
                    break;
                case 1:
                    AutopilotAutomationSettings.ToggleHookVanillaAutoget();
                    break;
                case 2:
                    AutopilotAutomationSettings.TogglePickupPlayerDropped();
                    break;
                case 3:
                    AutopilotAutomationSettings.TogglePickupLiquidContainers();
                    break;
                case 4:
                    AutopilotAutomationSettings.SetPickupOverweightAllowance();
                    break;
                case 5:
                    RunFeatureAction(actor, AutopilotOption.IsPickupModule, "nearby pickup", PreviewPickup);
                    break;
                case 6:
                    RunFeatureAction(actor, AutopilotOption.IsPickupModule, "nearby pickup", RunPickup);
                    break;
                case 7:
                    RunFeatureAction(actor, AutopilotOption.IsZonePickupModule, "zone pickup", PreviewZonePickup);
                    break;
                case 8:
                    RunFeatureAction(actor, AutopilotOption.IsZonePickupModule, "zone pickup", RunZonePickup);
                    break;
                case 9:
                    RunFeatureAction(actor, AutopilotOption.IsZonePickupModule, "zone loot browser", BrowseZoneLoot);
                    break;
                case 10:
                    RunFeatureAction(actor, AutopilotOption.IsRuleEditorModule, "rule editor", RuleEditor);
                    break;
            }
        }

        private static void ShowDisassemblyMenu(GameObject actor)
        {
            while (true)
            {
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Disassembly"),
                    Intro: "Uses the original Automatically disassemble scrap option and original action chain. Standard Scrap and the live vanilla Treat as Scrap toggle need no Qud Autopilot rule; every other item requires an exact runtime blueprint. Treat as Scrap is never copied into the exact list. Important, quest, special, owned, unidentified, equipped, filled, crafted, or confirmation-required items are never automated.",
                    Options: new string[]
                    {
                        CheckBox(Options.AutoDisassembleScrap) + "Original Automatically disassemble scrap",
                        "Manage/remove exact blueprint allowlist",
                        "Add exact blueprint from inventory item",
                        "Preview eligible carried items",
                        "Run eligible carried items now",
                        "Back"
                    });

                switch (choice)
                {
                    case 0:
                        Options.SetOption("OptionAutoDisassembleScrap", !Options.AutoDisassembleScrap);
                        continue;
                    case 1:
                        AutopilotAutomationSettings.ManageDisassembleWhitelist();
                        continue;
                    case 2:
                        AutopilotRuleEditor.AddDisassembleBlueprintFromInventory(actor);
                        continue;
                    case 3:
                        RunFeatureAction(actor, AutopilotOption.IsDisassembleModule, "disassembly", PreviewDisassemble);
                        continue;
                    case 4:
                        RunFeatureAction(actor, AutopilotOption.IsDisassembleModule, "disassembly", RunDisassemble);
                        continue;
                    default:
                        return;
                }
            }
        }

        private static void ShowTradeMenu(GameObject actor)
        {
            AutopilotTradeAutomationSettings settings = AutopilotAutomationSettings.Current.Trade;
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Trade / Buy / Sell"),
                Intro: "The Trade-layer QudAutopilot_RunSell key (your existing binding is preserved) marks both sides at once: exact buy blueprints on the merchant side, exact sell blueprints plus live vanilla Treat as Scrap on your side. It never confirms Offer and does not plan water or carry weight. Add merchant buy blueprints through the Trade UI's Trade Lists action.",
                Options: new string[]
                {
                    "Manage/remove exact buy blueprint list",
                    "Manage/remove exact sell blueprint list",
                    "Add exact sell blueprint from inventory item",
                    "Browse zone trade",
                    "Structured preview browser",
                    CheckBox(settings.HideEmptyTradeConversationOption) + "Hide trade option when final trader has no entries",
                    CheckBox(settings.BulkVendorServices) + "Bulk vendor Repair all / Recharge all (modern Trade UI)",
                    CheckBox(settings.ConfirmBulkVendorServicesPrice) + "Confirm bulk vendor estimated total",
                    "Back"
                });

            switch (choice)
            {
                case 0:
                    AutopilotAutomationSettings.ManageBuyWhitelist();
                    break;
                case 1:
                    AutopilotAutomationSettings.ManageSellWhitelist();
                    break;
                case 2:
                    AutopilotRuleEditor.AddSellBlueprintFromInventory(actor);
                    break;
                case 3:
                    RunFeatureAction(actor, AutopilotOption.IsZoneTradeModule, "zone trade", BrowseZoneTrade);
                    break;
                case 4:
                    RunFeatureAction(actor, AutopilotOption.IsStructuredPreviewModule, "structured preview", BrowseStructuredPreview);
                    break;
                case 5:
                    AutopilotAutomationSettings.ToggleHideEmptyTradeConversationOption();
                    break;
                case 6:
                    AutopilotAutomationSettings.ToggleBulkVendorServices();
                    break;
                case 7:
                    AutopilotAutomationSettings.ToggleConfirmBulkVendorServicesPrice();
                    break;
            }
        }

        private static void ShowMaintenanceMenu(GameObject actor)
        {
            while (true)
            {
                AutopilotEquipmentAutomationSettings settings = AutopilotAutomationSettings.Current.Equipment;
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Equipment Maintenance"),
                    Intro: "Reloads, power cells, and Psychometry ability behavior. Ammunition and power-cell ejection are separate confirmed actions. They never empty, pour, or transfer liquid inside an item; every target or payload containing liquid is skipped. Mass Psychometry requires Tinkering plus identified, directly carried, currently learnable artifacts. Activate Psychometry from the ability list; an item's Psychometry action remains the original single-item operation.",
                    Options: new string[]
                    {
                        CheckBox(settings.AutoReloadEmptyWeapons) + "Auto reload empty weapons",
                        "Run reload once",
                        CheckBox(settings.AutoChargeMaintenance) + "Auto charge maintenance",
                        "Set low charge threshold: " + settings.ChargeLowThreshold + "%",
                        "Set minimum replacement gain: " + settings.ChargeMinGain + "%",
                        "Run charge maintenance once",
                        CheckBox(settings.ReactiveCellReplacement) + "Reactive cell replacement",
                        "Run empty/missing cell replacement once",
                        "Eject ammunition...",
                        "Eject power cells...",
                        CheckBox(settings.MassPsychometryPrompt) + "Prompt for mass Psychometry on ability activation",
                        "Back"
                    });

                switch (choice)
                {
                    case 0:
                        AutopilotAutomationSettings.ToggleAutoReloadEmptyWeapons();
                        continue;
                    case 1:
                        RunFeatureAction(actor, AutopilotOption.IsReloadModule, "reload", RunReload);
                        continue;
                    case 2:
                        AutopilotAutomationSettings.ToggleAutoChargeMaintenance();
                        continue;
                    case 3:
                        AutopilotAutomationSettings.SetChargeLowThreshold();
                        continue;
                    case 4:
                        AutopilotAutomationSettings.SetChargeMinGain();
                        continue;
                    case 5:
                        RunFeatureAction(actor, AutopilotOption.IsChargeModule, "charge", RunCharge);
                        continue;
                    case 6:
                        AutopilotAutomationSettings.ToggleReactiveCellReplacement();
                        continue;
                    case 7:
                        RunFeatureAction(actor, AutopilotOption.IsChargeModule, "cell replacement", RunChargeMissingOrEmpty);
                        continue;
                    case 8:
                        RunFeatureAction(actor, AutopilotOption.IsUnloadModule, "ammunition ejection", ConfirmAndRunUnloadAmmo);
                        continue;
                    case 9:
                        RunFeatureAction(actor, AutopilotOption.IsUnloadModule, "power-cell ejection", ConfirmAndRunUnloadCells);
                        continue;
                    case 10:
                        AutopilotAutomationSettings.ToggleMassPsychometryPrompt();
                        continue;
                    default:
                        return;
                }
            }
        }

        private static void ShowLiquidMenu(GameObject actor)
        {
            while (true)
            {
                AutopilotTidyAutomationSettings settings = AutopilotAutomationSettings.Current.Tidy;
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Tidy Pack"),
                    Intro: "Consolidates 18 known-safe ordinary vanilla pure liquids without mixing IDs. Dangerous, rare/special, mixed, unknown, and mod-provided liquids are ignored before planning. Compatible loose liquid cells are target-only; socketed cells are never changed. Full Tidy Pack then runs vanilla same-item restacking.",
                    Options: new string[]
                    {
                        CheckBox(settings.AutoTidyAfterRest) + "Auto tidy after rest",
                        "Run tidy pack",
                        "Back"
                    });

                switch (choice)
                {
                    case 0:
                        AutopilotAutomationSettings.ToggleAutoTidyAfterRest();
                        continue;
                    case 1:
                        RunFeatureAction(actor, true, "tidy pack", AutopilotTidyPack.RunManual);
                        continue;
                    default:
                        return;
                }
            }
        }

        private static void ShowInformationMenu(GameObject actor)
        {
            while (true)
            {
                AutopilotInfoAutomationSettings settings = AutopilotAutomationSettings.Current.Info;
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Info / Wiki / Importance Markers"),
                    Intro: "Read-only local wiki tools and runtime display markers. These do not rename objects or add parts.",
                    Options: new string[]
                    {
                        CheckBox(settings.LocalWikiItemAction) + "Local wiki/XML access and item action",
                        CheckBox(settings.LocalWikiAllowUnidentified) + "Allow full wiki/XML for unidentified items (spoiler)",
                        CheckBox(settings.BookImportanceMarkers) + "Unread book marker",
                        CheckBox(settings.DataDiskImportanceMarkers) + "Unlearned data disk marker",
                        CheckBox(settings.LowCellImportanceMarkers) + "Low cell marker",
                        CheckBox(settings.ImportantTargetMarkers) + "Important NPC marker",
                        CheckBox(settings.CookingIngredientHints) + "Cooking ingredient hints",
                        CheckBox(AutopilotOption.IsShowParasangRegionConfigured) + "Show current parasang region in status bar",
                        "Blueprint / local XML panel",
                        "Structured preview browser",
                        "Manage important target notes",
                        "Back"
                    });

                switch (choice)
                {
                    case 0:
                        AutopilotAutomationSettings.ToggleLocalWikiItemAction();
                        continue;
                    case 1:
                        AutopilotAutomationSettings.ToggleLocalWikiAllowUnidentified();
                        continue;
                    case 2:
                        AutopilotAutomationSettings.ToggleBookImportanceMarkers();
                        continue;
                    case 3:
                        AutopilotAutomationSettings.ToggleDataDiskImportanceMarkers();
                        continue;
                    case 4:
                        AutopilotAutomationSettings.ToggleLowCellImportanceMarkers();
                        continue;
                    case 5:
                        AutopilotAutomationSettings.ToggleImportantTargetMarkers();
                        continue;
                    case 6:
                        AutopilotAutomationSettings.ToggleCookingIngredientHints();
                        continue;
                    case 7:
                        Options.SetOption(
                            AutopilotOption.ShowParasangRegion,
                            !AutopilotOption.IsShowParasangRegionConfigured);
                        continue;
                    case 8:
                        RunFeatureAction(actor, AutopilotOption.IsLocalXmlItemAction, "local wiki/XML", ShowBlueprintPanel);
                        continue;
                    case 9:
                        RunFeatureAction(actor, AutopilotOption.IsStructuredPreviewModule, "structured preview", BrowseStructuredPreview);
                        continue;
                    case 10:
                        ManageImportantTargets(actor);
                        continue;
                    default:
                        return;
                }
            }
        }

        private static void ShowExploreMenu(GameObject actor)
        {
            while (true)
            {
                AutopilotExploreAutomationSettings settings = AutopilotAutomationSettings.Current.Explore;
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Explore"),
                    Intro: "Autoexplore preparation and movement helpers.",
                    Options: new string[]
                    {
                        CheckBox(settings.AutoDigging) + "Auto digging (equip tool; bump again)",
                        CheckBox(settings.AutoexplorePrep) + "Prepare before autoexplore",
                        CheckBox(settings.AutoexplorePrepReload) + "Autoexplore prep reloads",
                        CheckBox(settings.AutoexplorePrepPickup) + "Autoexplore prep picks up allowlist",
                        CheckBox(settings.AutoexplorePrepInventoryHint) + "Autoexplore prep inventory hint",
                        CheckBox(settings.AutoexploreIgnoreDistantHostiles) + "Ignore distant non-targeting hostiles",
                        "Set hostile ignore range: " + settings.AutoexploreIgnoreDistantHostileRange,
                        CheckBox(settings.AutoexploreStopReasonMessages) + "Show autoexplore stop reasons",
                        CheckBox(settings.PauseForEitherOrCountdown) + "Stop autoexplore while an Either/Or pet is about to burst",
                        "Back"
                    });

                switch (choice)
                {
                    case 0:
                        AutopilotAutomationSettings.ToggleAutoDigging();
                        continue;
                    case 1:
                        AutopilotAutomationSettings.ToggleAutoexplorePrep();
                        continue;
                    case 2:
                        AutopilotAutomationSettings.ToggleAutoexplorePrepReload();
                        continue;
                    case 3:
                        AutopilotAutomationSettings.ToggleAutoexplorePrepPickup();
                        continue;
                    case 4:
                        AutopilotAutomationSettings.ToggleAutoexplorePrepInventoryHint();
                        continue;
                    case 5:
                        AutopilotAutomationSettings.ToggleAutoexploreIgnoreDistantHostiles();
                        continue;
                    case 6:
                        AutopilotAutomationSettings.SetAutoexploreIgnoreDistantHostileRange();
                        continue;
                    case 7:
                        AutopilotAutomationSettings.ToggleAutoexploreStopReasonMessages();
                        continue;
                    case 8:
                        AutopilotAutomationSettings.TogglePauseForEitherOrCountdown();
                        continue;
                    default:
                        return;
                }
            }
        }

        private static void ShowNotesSafetyMenu(GameObject actor)
        {
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Notes / Safety"),
                Intro: "Journal-note management, safety status, and the uninstall cleanup helper. Automatic notes use external automation settings.",
                Options: new string[]
                {
                    "Safety report",
                    "Manage important target notes",
                    "Manage current-location note",
                    "Prepare uninstall",
                    "Back"
                });

            switch (choice)
            {
                case 0:
                    ShowSafetyReport(actor);
                    break;
                case 1:
                    ManageImportantTargets(actor);
                    break;
                case 2:
                    ManageLocationNotes(actor);
                    break;
                case 3:
                    PrepareUninstall(actor);
                    break;
            }
        }

        private static void ShowStatus(GameObject actor)
        {
            string enabled = AutopilotOption.IsEnabled ? "enabled" : "disabled";
            string safety = AutopilotOption.IsSafeMode ? "safe mode" : "direct mode";
            string verbosity = AutopilotOption.IsVerbose ? "messages on" : "messages off";
            string debug = AutopilotOption.IsDebugLogging ? "debug log on" : "debug log off";
            GameObject diggingTool;
            string autoDig = AutopilotOption.IsAutoDigging
                ? (AutopilotAutoDigging.TryFindDiggingTool(actor, out diggingTool)
                    ? "auto-dig ready; vanilla tool " + AutopilotItemFacts.GetCleanDisplayName(diggingTool)
                    : "auto-dig on; no ready direct/equipped tool")
                : "auto-dig off";
            string autoexplore = AutopilotOption.IsAutoexploreIgnoreDistantHostiles
                ? "autoexplore ignores non-targeting hostiles beyond " + AutopilotOption.AutoexploreIgnoreDistantHostileRange
                : "autoexplore strict hostiles";

            AutopilotSafetyReport safetyReport = AutopilotSafety.Assess(actor);
            string status = $"Qud Autopilot is {enabled}; profile {AutopilotProfile.ActiveName}; {safety}; {verbosity}; {debug}; {autoDig}; {autoexplore}. {safetyReport.Summary}";
            AutopilotLog.Info("Status requested. " + status);
            MessageQueue.AddPlayerMessage(status);
        }

        private static void InitializeConfig(GameObject actor)
        {
            InvalidateConfigurationReadCaches();
            AutopilotConfigMigrationResult migration = AutopilotConfigMigration.RunStartupMigration();
            if (!migration.CanInitializeDefaults)
            {
                Popup.Show("Configuration initialization could not access the Local root.\n\n" + migration.BuildSummary());
                return;
            }
            int written = AutopilotConfig.EnsureDefaultFiles(false, migration);
            string settingsError;
            bool settingsReady = AutopilotAutomationSettings.Reload(out settingsError);
            AutopilotLog.Info(AutopilotConfig.BuildSummary());
            MessageQueue.AddPlayerMessage(
                "Qud Autopilot config checked. Missing files created: " + written
                + "; migration-withheld files: " + migration.DefaultsWithheld
                + ". Automation settings: " + (settingsReady ? "reloaded" : "safe-paused: " + settingsError)
                + ". Log: " + AutopilotPaths.LogFile);
        }

        private static void ReviewLegacyMigration(GameObject actor)
        {
            InvalidateConfigurationReadCaches();
            AutopilotConfigMigrationResult current = AutopilotConfigMigration.RunStartupMigration();
            if (current.Completed)
            {
                AutopilotBootstrap.EnsureInitialized("legacy migration already complete", true);
                Popup.Show("Legacy migration is complete.\n\n" + current.BuildSummary());
                return;
            }
            if (current.AwaitingConfirmation <= 0)
            {
                AutopilotBootstrap.EnsureInitialized("per-file migration review", true);
                Popup.Show((current.Conflict || current.Failed > 0
                    ? "Some files remain independently withheld; valid Local files and unrelated defaults remain active.\n\n"
                    : "No hash-confirmable legacy files are pending.\n\n")
                    + current.BuildSummary());
                return;
            }

            if (!current.ApprovalReviewReady)
            {
                Popup.Show(
                    "Legacy files are waiting for confirmation, but the exact approval review could not be verified on disk. "
                    + "No hashes were approved. Fix access to the Local migration directory and open this action again.\n\n"
                    + current.BuildSummary());
                return;
            }

            string prompt = "The dry-run found " + current.AwaitingConfirmation
                + " legacy file(s) whose origin is ambiguous. Exact byte backups and SHA-256 entries already exist. "
                + "Approve only the hashes shown in the migration report?\n\n"
                + AutopilotPaths.MigrationV2ReportFile;
            if (Popup.ShowYesNo(prompt) != DialogResult.Yes)
            {
                return;
            }

            AutopilotConfigMigrationResult approved = AutopilotConfigMigration.ApprovePendingMigration(
                current.PendingApprovalFingerprint);
            if (approved.CanInitializeDefaults)
            {
                AutopilotBootstrap.EnsureInitialized("per-file legacy migration approved", true);
            }
            Popup.Show((approved.ApprovalSnapshotChanged
                ? "Legacy sources changed after the report was shown. Nothing new was approved; review the refreshed exact hashes before trying again.\n\n"
                : string.Empty)
                + approved.BuildSummary());
        }

        private static void InvalidateConfigurationReadCaches()
        {
            AutopilotConfigMigration.InvalidateReadinessCache();
            AutopilotRuleLoader.InvalidateAll();
            AutopilotProfile.InvalidateCache(invalidateRepository: true);
            AutopilotCharge.InvalidateRuleSnapshot();
            AutopilotAutoget.InvalidateRuleSnapshot();
        }

        private static void SelectProfile(GameObject actor)
        {
            string selected = AutopilotProfile.PickAndSet();
            AutopilotLog.Info("Active rule profile set to " + selected);
            MessageQueue.AddPlayerMessage("Qud Autopilot active rule profile: " + selected);
        }

        private static void RuleEditor(GameObject actor)
        {
            AutopilotRuleEditor.Show(actor);
        }

        private static void ShowProtectedStorageRetired(GameObject actor)
        {
            Popup.Show("Protected Storage is retired and has no active runtime hook. Legacy files are backup-only and are not recreated.");
        }

        private static void ManageImportantTargets(GameObject actor)
        {
            AutopilotImportantTargets.Manage(actor);
        }

        private static void ManageLocationNotes(GameObject actor)
        {
            AutopilotLocationNotes.Manage(actor);
        }

        private static void ShowSafetyReport(GameObject actor)
        {
            AutopilotSafetyReport report = AutopilotSafety.Assess(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot safety: " + report.Summary);
        }

        private static void PrepareUninstall(GameObject actor)
        {
            const string prompt =
                "Prepare uninstall scans the player, carried/equipped items, nested inventories, and the current zone. "
                + "It may remove obsolete Qud Autopilot Local Wiki action footprints from loaded objects. "
                + "If this save has an appearance baseline, a separate prompt will let you restore it or keep the current appearance. "
                + "It does not delete external configuration, logs, baselines, or backups.\n\nContinue?";
            if (Popup.ShowYesNo(prompt) != DialogResult.Yes)
            {
                return;
            }

            string appearanceStatus = AppearanceCommands.PrepareForUninstall(actor);
            string report = AutopilotUninstall.Prepare(actor, appearanceStatus);
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Prepare Uninstall", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot prepare uninstall complete. Details in popup/log.");
        }

        private static void ShowLogPath(GameObject actor)
        {
            string report = BuildPathReport();
            bool copied = AutopilotClipboard.TrySetText(report);
            AutopilotLog.Info("Path report requested.\n" + report);
            AutopilotReportPopup.Show("Qud Autopilot: Paths", report + "\nClipboard: " + (copied ? "copied" : "unavailable"));
            MessageQueue.AddPlayerMessage("Qud Autopilot paths shown" + (copied ? " and copied to clipboard." : "."));
        }

        private static string BuildPathReport()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot paths");
            builder.AppendLine("Mod: " + AutopilotPaths.ModDirectory);
            builder.AppendLine("Config: " + AutopilotPaths.ConfigDirectory);
            builder.AppendLine("Rules: " + AutopilotPaths.RulesDirectory);
            builder.AppendLine("State: " + AutopilotPaths.StateDirectory);
            builder.AppendLine("Active profile: " + AutopilotProfile.ActiveName);
            builder.AppendLine("Logs: " + AutopilotPaths.LogsDirectory);
            builder.AppendLine("Log file: " + AutopilotPaths.LogFile);
            builder.AppendLine();
            builder.AppendLine("Rule files:");
            builder.AppendLine("- autoget: " + AutopilotPaths.AutogetRulesFile);
            builder.AppendLine("- disassemble: " + AutopilotPaths.DisassembleRulesFile);
            builder.AppendLine("- sell compatibility file (runtime ignored): " + AutopilotPaths.SellRulesFile);
            builder.AppendLine("- buy compatibility file (runtime ignored): " + AutopilotPaths.BuyRulesFile);
            builder.AppendLine("- unload: " + AutopilotPaths.UnloadRulesFile);
            builder.AppendLine("- charge: " + AutopilotPaths.ChargeRulesFile);
            builder.AppendLine("- liquids: " + AutopilotPaths.LiquidRulesFile);
            builder.AppendLine("- combat: retired; no active file");
            builder.AppendLine("- automation settings: " + AutopilotPaths.AutomationSettingsFile);
            builder.AppendLine("- profile: " + AutopilotPaths.ProfileFile);
            builder.AppendLine("- protected storage: retired; legacy backup only");
            builder.AppendLine("- important targets: " + AutopilotPaths.ImportantTargetsFile);
            builder.AppendLine("- appearance baselines: " + AutopilotPaths.AppearanceBaselineStateFile);
            return builder.ToString();
        }

        private static void ShowAutomationSettings(GameObject actor)
        {
            string report = "Automation settings file: " + AutopilotPaths.AutomationSettingsFile + "\n\n" + AutopilotAutomationSettings.BuildSummary();
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Automation Settings", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot automation settings shown.");
        }

        private static void PreviewDisassemble(GameObject actor)
        {
            AutopilotDisassembleReport report = AutopilotDisassemble.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Disassemble Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot disassemble preview: " + report.Summary + " Details in log.");
        }

        private static void RunDisassemble(GameObject actor)
        {
            AutopilotDisassembleReport report = AutopilotDisassemble.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot disassemble: " + report.Summary + " Details in log.");
        }

        private static void PreviewPickup(GameObject actor)
        {
            AutopilotPickupReport report = AutopilotPickup.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Pickup Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot pickup preview: " + report.Summary + " Details in log.");
        }

        private static void RunPickup(GameObject actor)
        {
            AutopilotPickupReport report = AutopilotPickup.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot pickup: " + report.Summary + " Details in log.");
        }

        private static void PreviewZonePickup(GameObject actor)
        {
            AutopilotPickupReport report = AutopilotPickup.PreviewZone(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Zone Pickup Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot zone pickup preview: " + report.Summary + " Details in log.");
        }

        private static void RunZonePickup(GameObject actor)
        {
            AutopilotPickupReport report = AutopilotPickup.RunZone(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot zone pickup: " + report.Summary + " Details in log.");
        }

        private static void BrowseZoneLoot(GameObject actor)
        {
            AutopilotZoneLoot.Show(actor);
        }

        private static void PreviewReload(GameObject actor)
        {
            AutopilotReloadReport report = AutopilotReload.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Reload Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot reload preview: " + report.Summary + " Details in log.");
        }

        private static void RunReload(GameObject actor)
        {
            AutopilotReloadReport report = AutopilotReload.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot reload: " + report.Summary + " Details in log.");
        }

        private static void PreviewCharge(GameObject actor)
        {
            AutopilotChargeReport report = AutopilotCharge.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Charge Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot charge preview: " + report.Summary + " Details in log.");
        }

        private static void RunCharge(GameObject actor)
        {
            AutopilotChargeReport report = AutopilotCharge.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot charge: " + report.Summary + " Details in log.");
        }

        private static void RunChargeMissingOrEmpty(GameObject actor)
        {
            AutopilotChargeReport report = AutopilotCharge.RunMissingOrEmpty(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot empty/missing cell replacement: " + report.Summary + " Details in log.");
        }

        private static void ConfirmAndRunUnloadAmmo(GameObject actor)
        {
            ConfirmAndRunUnload(actor, AutopilotUnloadScope.Ammo);
        }

        private static void ConfirmAndRunUnloadCells(GameObject actor)
        {
            ConfirmAndRunUnload(actor, AutopilotUnloadScope.Cells);
        }

        private static void ConfirmAndRunUnload(GameObject actor, AutopilotUnloadScope scope)
        {
            bool ammo = scope == AutopilotUnloadScope.Ammo;
            AutopilotUnloadReport preview = ammo
                ? AutopilotUnload.PreviewAmmo(actor)
                : AutopilotUnload.PreviewCells(actor);
            string previewText = preview.ToLogText();
            AutopilotLog.Info(previewText);
            string title = ammo
                ? "Qud Autopilot: Ammunition Ejection"
                : "Qud Autopilot: Power-Cell Ejection";

            if (preview.Blocked || preview.CandidatesPlanned <= 0)
            {
                AutopilotReportPopup.Show(title + " Preview", previewText);
                MessageQueue.AddPlayerMessage((ammo
                    ? "Qud Autopilot ammunition ejection: "
                    : "Qud Autopilot power-cell ejection: ")
                    + preview.Summary + " Details in log.");
                return;
            }

            if (Popup.ShowYesNo(preview.BuildConfirmationText()) != DialogResult.Yes)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot ejection cancelled before any action.");
                return;
            }

            AutopilotUnloadReport report = ammo
                ? AutopilotUnload.RunAmmo(actor)
                : AutopilotUnload.RunCells(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage((ammo
                ? "Qud Autopilot ammunition ejection: "
                : "Qud Autopilot power-cell ejection: ")
                + report.Summary + " Details in log.");
        }

        private static void PreviewUnload(GameObject actor)
        {
            AutopilotUnloadReport report = AutopilotUnload.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Unload Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot unload preview: " + report.Summary + " Details in log.");
        }

        private static void RunUnload(GameObject actor)
        {
            AutopilotUnloadReport report = AutopilotUnload.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot unload: " + report.Summary + " Details in log.");
        }

        private static void PreviewSell(GameObject actor)
        {
            AutopilotTradeReport report = AutopilotTrade.PreviewSell(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Sell Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot sell preview: " + report.Summary + " Details in log.");
        }

        private static void RunSell(GameObject actor)
        {
            AutopilotTradeReport report = AutopilotTrade.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot trade auto-mark: " + report.Summary + " Details in log.");
        }

        private static void PreviewBuy(GameObject actor)
        {
            AutopilotTradeReport report = AutopilotTrade.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Trade Auto-Mark Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot trade auto-mark preview: " + report.Summary + " Details in log.");
        }

        private static void RunBuy(GameObject actor)
        {
            AutopilotTradeReport report = AutopilotTrade.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot trade auto-mark: " + report.Summary + " Details in log.");
        }

        private static void BrowseZoneTrade(GameObject actor)
        {
            AutopilotZoneTrade.Show(actor);
        }

        private static void BrowseStructuredPreview(GameObject actor)
        {
            AutopilotStructuredPreview.Show(actor);
        }

        private static void ShowInventoryAdvisor(GameObject actor)
        {
            AutopilotInventoryAdvisorReport report = AutopilotInventoryAdvisor.Build(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Inventory Advisor", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot inventory advisor: " + report.Summary + " Details in log.");
        }

        private static void PreviewSafeStack(GameObject actor)
        {
            AutopilotSafeStackReport report = AutopilotSafeStack.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Safe Stack Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot safe stack preview: " + report.Summary + " Details in log.");
        }

        private static void RunSafeStack(GameObject actor)
        {
            AutopilotSafeStackReport report = AutopilotSafeStack.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot safe stack: " + report.Summary + " Details in log.");
        }

        private static void PreviewLiquids(GameObject actor)
        {
            AutopilotLiquidReport report = AutopilotLiquids.Preview(actor);
            string logText = report.ToLogText();
            AutopilotLog.Info(logText);
            AutopilotReportPopup.Show("Qud Autopilot: Liquid Preview", logText);
            MessageQueue.AddPlayerMessage("Qud Autopilot liquid preview: " + report.Summary + " Details in log.");
        }

        private static void RunLiquids(GameObject actor)
        {
            AutopilotLiquidReport report = AutopilotLiquids.Run(actor);
            AutopilotLog.Info(report.ToLogText());
            MessageQueue.AddPlayerMessage("Qud Autopilot liquids: " + report.Summary + " Details in log.");
        }

        private static void ShowBlueprintPanel(GameObject actor)
        {
            AutopilotBlueprintPanel.Show(actor);
        }

    }

    internal static class AutopilotCommandDispatcher
    {
        public static bool Handle(GameObject Actor, string Command, GameObject Target, Cell TargetCell, ref bool __result)
        {
            if (Actor == null || !Actor.IsPlayer())
            {
                return true;
            }

            if (Command != null
                && Command.StartsWith("QudAutopilot_", StringComparison.Ordinal)
                && AutopilotCommandRouter.Handle(Actor, Command))
            {
                __result = true;
                return false;
            }

            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, Actor))
            {
                return true;
            }

            if (Command != null && Command.EqualsNoCase("CmdAutoExplore"))
            {
                if (AutopilotFeatureGate.CanRun(AutopilotFeature.AutoexplorePreparation, Actor))
                {
                    bool cancelAutoexplore;
                    AutopilotAutoexplorePrep.TryPrepare(Actor, out cancelAutoexplore);
                    if (cancelAutoexplore)
                    {
                        __result = true;
                        return false;
                    }
                }
            }

            return true;
        }
    }

    [HarmonyPatch]
    public static class CommandEventSendWithInterfaceExitPatch
    {
        [HarmonyTargetMethods]
        public static IEnumerable<MethodBase> TargetMethods()
        {
            Type[] basic =
            {
                typeof(GameObject),
                typeof(string),
                typeof(bool).MakeByRefType(),
                typeof(GameObject),
                typeof(Cell),
                typeof(int),
                typeof(GameObject)
            };
            Type[] forced =
            {
                typeof(GameObject),
                typeof(string),
                typeof(bool).MakeByRefType(),
                typeof(GameObject),
                typeof(Cell),
                typeof(int),
                typeof(bool),
                typeof(bool),
                typeof(GameObject)
            };

            MethodInfo basicMethod = AccessTools.Method(typeof(CommandEvent), nameof(CommandEvent.Send), basic);
            if (basicMethod != null)
            {
                yield return basicMethod;
            }

            MethodInfo forcedMethod = AccessTools.Method(typeof(CommandEvent), nameof(CommandEvent.Send), forced);
            if (forcedMethod != null)
            {
                yield return forcedMethod;
            }
        }

        [HarmonyPrefix]
        public static bool Prefix(GameObject Actor, string Command, GameObject Target, Cell TargetCell, ref bool __result)
        {
            return AutopilotCommandDispatcher.Handle(Actor, Command, Target, TargetCell, ref __result);
        }
    }

    [HarmonyPatch]
    public static class TradeScreenSetupContextPatch
    {
        [HarmonyTargetMethod]
        public static MethodBase TargetMethod()
        {
            Type tradeScreenType = AccessTools.TypeByName("Qud.UI.TradeScreen");
            if (tradeScreenType == null)
            {
                return null;
            }

            return AccessTools.Method(tradeScreenType, "SetupContext");
        }

        [HarmonyPostfix]
        public static void Postfix(object __instance)
        {
            AutopilotTradeScreenBridge.Register(__instance);
        }
    }

    [HarmonyPatch]
    public static class TradeScreenHandleMenuOptionPatch
    {
        [HarmonyTargetMethod]
        public static MethodBase TargetMethod()
        {
            Type tradeScreenType = AccessTools.TypeByName("Qud.UI.TradeScreen");
            return tradeScreenType == null
                ? null
                : AccessTools.Method(tradeScreenType, "HandleMenuOption", new[] { typeof(FrameworkDataElement) });
        }

        [HarmonyPrefix]
        public static bool Prefix(object __instance, FrameworkDataElement element)
        {
            // Modern TradeScreen sends clicks on its screen-wide hotkey bar directly to
            // HandleMenuOption rather than through navigationContext.commandHandlers.
            // Consume only Qud Autopilot's screen-wide actions; all vanilla and
            // other-mod elements continue through the original method.
            return !AutopilotTradeScreenBridge.TryHandleAutopilotMenuOption(__instance, element);
        }
    }

    internal static class AutopilotTradeScreenBridge
    {
        private const string TradeAutoMarkMenuOptionId = "QUD_AUTOPILOT_TRADE_AUTO_MARK";
        private const string TradeListsMenuOptionId = "QUD_AUTOPILOT_TRADE_LISTS";
        private const string BulkVendorRepairMenuOptionId = "QUD_AUTOPILOT_BULK_VENDOR_REPAIR";
        private const string BulkVendorRechargeMenuOptionId = "QUD_AUTOPILOT_BULK_VENDOR_RECHARGE";

        private static readonly Type TradeScreenType = AccessTools.TypeByName("Qud.UI.TradeScreen");
        private static readonly FieldInfo NavigationContextField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "navigationContext");
        private static readonly FieldInfo TradeScreenTraderField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "Trader");
        private static readonly FieldInfo TradeScreenModeField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "mode");
        private static readonly FieldInfo TradeScreenItemMenuOptionsField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "getItemMenuOptions");
        private static readonly MethodInfo ClearAndSetupTradeUiMethod = TradeScreenType == null ? null : AccessTools.Method(TradeScreenType, "ClearAndSetupTradeUI");
        private static readonly MethodInfo UpdateViewFromDataMethod = TradeScreenType == null ? null : AccessTools.Method(TradeScreenType, "UpdateViewFromData");
        private static readonly FieldInfo CommandHandlersField = AccessTools.Field(typeof(NavigationContext), "commandHandlers");
        private static bool _bulkServiceRunning;
        private static bool _tradeListsRunning;
        private static bool _tradeAutoMarkRunning;

        public static void Register(object tradeScreen)
        {
            if (tradeScreen == null || NavigationContextField == null || CommandHandlersField == null)
            {
                return;
            }

            try
            {
                NavigationContext context = NavigationContextField.GetValue(tradeScreen) as NavigationContext;
                if (context == null)
                {
                    return;
                }

                Dictionary<string, Action> handlers = CommandHandlersField.GetValue(context) as Dictionary<string, Action>;
                if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TradeScreenActions, The.Player))
                {
                    RemoveMenuOption(context, AutopilotCommands.RunSell);
                    RemoveTradeListRegistration(handlers);
                    RemoveBulkVendorRegistration(handlers);
                    if (handlers != null)
                    {
                        handlers.Remove(AutopilotCommands.RunSell);
                    }
                    return;
                }
                if (handlers != null)
                {
                    handlers[AutopilotCommands.RunSell] = RunTradeAutoMark;
                    handlers[AutopilotCommands.ManageTradeLists] = OpenTradeLists;
                }

                AddTradeAutoMarkMenuOption(context);
                AddTradeListsMenuOption();
                RegisterBulkVendorServices(tradeScreen, handlers);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to register TradeScreen auto-mark bridge: " + exception.Message);
            }
        }

        private static void RemoveMenuOption(NavigationContext context, string command)
        {
            List<MenuOption> options = context.menuOptionDescriptions;
            if (options == null)
            {
                return;
            }
            for (int i = options.Count - 1; i >= 0; i--)
            {
                if (options[i] != null && options[i].InputCommand == command)
                {
                    options.RemoveAt(i);
                }
            }
        }

        private static void AddTradeAutoMarkMenuOption(NavigationContext context)
        {
            List<MenuOption> options = context.menuOptionDescriptions;
            if (options == null)
            {
                options = new List<MenuOption>();
                context.menuOptionDescriptions = options;
            }

            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] != null && options[i].InputCommand == AutopilotCommands.RunSell)
                {
                    return;
                }
            }

            options.Add(new MenuOption
            {
                Id = TradeAutoMarkMenuOptionId,
                Description = "auto mark",
                InputCommand = AutopilotCommands.RunSell,
                KeyDescription = "Auto Mark"
            });
        }

        private static void AddTradeListsMenuOption()
        {
            AddTradeScreenMenuOption(new MenuOption
            {
                Id = TradeListsMenuOptionId,
                Description = "trade lists",
                InputCommand = AutopilotCommands.ManageTradeLists,
                KeyDescription = "Trade Lists"
            });
        }

        private static void RunTradeAutoMark()
        {
            RunTradeAutoMarkAsync();
        }

        // Runs on the Unity UI thread, like every TradeScreen command handler. Settings,
        // safety checks and candidate selection are game logic, so they run on the game
        // thread; only writing NumberSelected and repainting the rows stays on the UI
        // thread, which owns the trade screen.
        private static async void RunTradeAutoMarkAsync()
        {
            if (_tradeAutoMarkRunning)
            {
                return;
            }

            _tradeAutoMarkRunning = true;
            try
            {
                GameObject player = The.Player;
                if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TradeScreenActions, player))
                {
                    return;
                }

                AutopilotTradeReport report = null;
                await APIDispatch.RunAndWaitAsync(delegate
                {
                    AutopilotBootstrap.EnsureInitialized("command " + AutopilotCommands.RunSell, false);
                    if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, player, AutopilotOption.IsSellModule))
                    {
                        string message = "Qud Autopilot trade auto-mark is disabled by the master switch or feature setting.";
                        AutopilotLog.Info(message);
                        MessageQueue.AddPlayerMessage(message);
                        return;
                    }
                    report = AutopilotTrade.PlanActiveTrade(player);
                });
                if (report == null)
                {
                    return;
                }

                AutopilotTrade.ApplyPlannedSelections(report);

                await APIDispatch.RunAndWaitAsync(delegate
                {
                    AutopilotLog.Info(report.ToLogText());
                    MessageQueue.AddPlayerMessage("Qud Autopilot trade auto-mark: " + report.Summary + " Details in log.");
                });
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Trade auto-mark failed", exception);
            }
            finally
            {
                _tradeAutoMarkRunning = false;
            }
        }

        private static void OpenTradeLists()
        {
            OpenTradeListsAsync();
        }

        // TradeScreen command handlers and HandleMenuOption run on the Unity UI thread.
        // There, the synchronous Popup API returns its default selection immediately
        // instead of waiting for input, so the Trade Lists loop would keep choosing
        // option 0 and never exit. Run the synchronous editor on the game thread, the
        // same way vanilla vendor actions and the bulk vendor services do.
        private static async void OpenTradeListsAsync()
        {
            if (_tradeListsRunning)
            {
                return;
            }

            _tradeListsRunning = true;
            try
            {
                GameObject player = The.Player;
                if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TradeScreenActions, player))
                {
                    return;
                }

                await APIDispatch.RunAndWaitAsync(delegate
                {
                    AutopilotRuleEditor.ShowTradeLists(player);
                });
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Trade Lists editor failed", exception);
            }
            finally
            {
                _tradeListsRunning = false;
            }
        }

        private static void RegisterBulkVendorServices(object tradeScreen, Dictionary<string, Action> handlers)
        {
            RemoveBulkVendorRegistration(handlers);
            if (handlers == null
                || !AutopilotOption.IsBulkVendorServices
                || AutopilotBulkVendorServices.ExternalImplementationIsActive()
                || TradeScreenTraderField == null
                || TradeScreenModeField == null
                || TradeScreenItemMenuOptionsField == null)
            {
                return;
            }

            GameObject player = The.Player;
            GameObject trader = TradeScreenTraderField.GetValue(null) as GameObject;
            object mode = TradeScreenModeField.GetValue(tradeScreen);
            if (!GameObject.Validate(player)
                || !GameObject.Validate(trader)
                || trader == player
                || trader.IsPlayerLed()
                || player.CurrentZone == null
                || trader.CurrentZone != player.CurrentZone
                || !(mode is TradeUI.TradeScreenMode)
                || (TradeUI.TradeScreenMode)mode != TradeUI.TradeScreenMode.Trade)
            {
                return;
            }

            if (trader.HasPart("Tinkering_Repair"))
            {
                handlers[AutopilotCommands.BulkVendorRepair] = delegate
                {
                    RunBulkVendorServiceAsync(tradeScreen, repair: true);
                };
                AddTradeScreenMenuOption(new MenuOption
                {
                    Id = BulkVendorRepairMenuOptionId,
                    Description = "repair all",
                    InputCommand = AutopilotCommands.BulkVendorRepair,
                    KeyDescription = "Repair All"
                });
            }

            if (trader.HasSkill("Tinkering_Tinker1"))
            {
                handlers[AutopilotCommands.BulkVendorRecharge] = delegate
                {
                    RunBulkVendorServiceAsync(tradeScreen, repair: false);
                };
                AddTradeScreenMenuOption(new MenuOption
                {
                    Id = BulkVendorRechargeMenuOptionId,
                    Description = "recharge all",
                    InputCommand = AutopilotCommands.BulkVendorRecharge,
                    KeyDescription = "Recharge All"
                });
            }
        }

        internal static bool TryHandleAutopilotMenuOption(object tradeScreen, FrameworkDataElement element)
        {
            MenuOption option = element as MenuOption;
            string command = option == null ? null : option.InputCommand;
            if ((element != null && element.Id == TradeListsMenuOptionId)
                || command == AutopilotCommands.ManageTradeLists)
            {
                OpenTradeLists();
                return true;
            }
            if ((element != null && element.Id == BulkVendorRepairMenuOptionId)
                || command == AutopilotCommands.BulkVendorRepair)
            {
                RunBulkVendorServiceAsync(tradeScreen, repair: true);
                return true;
            }
            if ((element != null && element.Id == BulkVendorRechargeMenuOptionId)
                || command == AutopilotCommands.BulkVendorRecharge)
            {
                RunBulkVendorServiceAsync(tradeScreen, repair: false);
                return true;
            }
            return false;
        }

        private static void RemoveTradeListRegistration(Dictionary<string, Action> handlers)
        {
            if (handlers != null)
            {
                handlers.Remove(AutopilotCommands.ManageTradeLists);
            }
            RemoveTradeScreenMenuOption(AutopilotCommands.ManageTradeLists);
        }

        private static void RemoveBulkVendorRegistration(Dictionary<string, Action> handlers)
        {
            if (handlers != null)
            {
                handlers.Remove(AutopilotCommands.BulkVendorRepair);
                handlers.Remove(AutopilotCommands.BulkVendorRecharge);
            }
            RemoveTradeScreenMenuOption(AutopilotCommands.BulkVendorRepair);
            RemoveTradeScreenMenuOption(AutopilotCommands.BulkVendorRecharge);
        }

        private static void AddTradeScreenMenuOption(MenuOption option)
        {
            // Despite the vanilla field name, TradeScreen.yieldMenuOptions emits this list first
            // as the screen-wide hotkey/menu bar. Active TradeLine context options are yielded
            // separately afterward; these actions therefore never target the selected item.
            List<MenuOption> options = TradeScreenItemMenuOptionsField?.GetValue(null) as List<MenuOption>;
            if (options == null || option == null)
            {
                return;
            }
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] != null && options[i].InputCommand == option.InputCommand)
                {
                    return;
                }
            }
            options.Add(option);
        }

        private static void RemoveTradeScreenMenuOption(string command)
        {
            List<MenuOption> options = TradeScreenItemMenuOptionsField?.GetValue(null) as List<MenuOption>;
            if (options == null)
            {
                return;
            }
            for (int i = options.Count - 1; i >= 0; i--)
            {
                if (options[i] != null && options[i].InputCommand == command)
                {
                    options.RemoveAt(i);
                }
            }
        }

        private static async void RunBulkVendorServiceAsync(object tradeScreen, bool repair)
        {
            if (_bulkServiceRunning)
            {
                await Popup.ShowAsync("A Qud Autopilot bulk vendor service is already running.", LogMessage: false);
                return;
            }

            _bulkServiceRunning = true;
            try
            {
                GameObject player = The.Player;
                GameObject trader = TradeScreenTraderField?.GetValue(null) as GameObject;
                if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TradeScreenActions, player)
                    || !AutopilotOption.IsBulkVendorServices
                    || AutopilotBulkVendorServices.ExternalImplementationIsActive())
                {
                    return;
                }

                AutopilotBulkVendorReport preview = null;
                await APIDispatch.RunAndWaitAsync(delegate
                {
                    preview = repair
                        ? AutopilotBulkVendorServices.PreviewRepairAll(player, trader)
                        : AutopilotBulkVendorServices.PreviewRechargeAll(player, trader);
                });
                if (preview == null)
                {
                    await Popup.ShowAsync("Qud Autopilot could not build the bulk vendor preview.", LogMessage: false);
                    return;
                }

                AutopilotLog.Info(preview.ToLogText());
                if (preview.Blocked || preview.Candidates <= 0)
                {
                    await Popup.ShowAsync("Qud Autopilot bulk vendor " + preview.ServiceName + ":\n\n" + preview.Summary,
                        LogMessage: false);
                    return;
                }

                if (AutopilotOption.IsConfirmBulkVendorServicesPrice
                    && await Popup.ShowYesNoAsync(preview.BuildConfirmationText()) != DialogResult.Yes)
                {
                    return;
                }

                if (TradeScreenTraderField?.GetValue(null) as GameObject != trader)
                {
                    await Popup.ShowAsync("The current trader changed; Qud Autopilot cancelled the batch before execution.",
                        LogMessage: false);
                    return;
                }

                AutopilotBulkVendorReport result = null;
                await APIDispatch.RunAndWaitAsync(delegate
                {
                    result = repair
                        ? AutopilotBulkVendorServices.RunRepairAll(player, trader)
                        : AutopilotBulkVendorServices.RunRechargeAll(player, trader);
                });
                if (result == null)
                {
                    await Popup.ShowAsync("Qud Autopilot did not receive a bulk vendor result.", LogMessage: false);
                    return;
                }

                AutopilotLog.Info(result.ToLogText());
                RefreshTradeScreen(tradeScreen, trader);
                await Popup.ShowAsync("Qud Autopilot bulk vendor " + result.ServiceName + ":\n\n" + result.Summary
                    + (result.PossiblePartial ? "\n\nThe result may be partial; inspect inventory and the log before retrying." : string.Empty),
                    LogMessage: false);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Bulk vendor UI action failed; inspect inventory before retrying", exception);
                try
                {
                    await Popup.ShowAsync("Qud Autopilot bulk vendor action failed. Earlier transactions may remain committed; inspect inventory and the log before retrying.",
                        LogMessage: false);
                }
                catch
                {
                }
            }
            finally
            {
                _bulkServiceRunning = false;
            }
        }

        private static void RefreshTradeScreen(object tradeScreen, GameObject expectedTrader)
        {
            try
            {
                if (tradeScreen == null
                    || TradeScreenTraderField?.GetValue(null) as GameObject != expectedTrader)
                {
                    return;
                }
                ClearAndSetupTradeUiMethod?.Invoke(tradeScreen, null);
                UpdateViewFromDataMethod?.Invoke(tradeScreen, null);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to refresh modern TradeScreen after bulk vendor service: " + exception.Message);
            }
        }
    }
}

namespace XRL.World.Parts
{
    [Serializable]
    public class QudAutopilot_CommandListener : IPart
    {
        public override void ObjectLoaded()
        {
            ParentObject?.RemovePart(this);
        }
    }
}
