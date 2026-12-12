using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using XRL.UI;
using XRL.World;
using XRL.World.Tinkering;

namespace QudAutopilot
{
    internal sealed class AutopilotAutomationSettingsFile
    {
        public int Version { get; set; } = 3;
        public AutopilotPickupAutomationSettings Pickup { get; set; } = new AutopilotPickupAutomationSettings();
        public AutopilotDisassembleAutomationSettings Disassemble { get; set; } = new AutopilotDisassembleAutomationSettings();
        public AutopilotTradeAutomationSettings Trade { get; set; } = new AutopilotTradeAutomationSettings();
        public AutopilotEquipmentAutomationSettings Equipment { get; set; } = new AutopilotEquipmentAutomationSettings();
        public AutopilotTidyAutomationSettings Tidy { get; set; } = new AutopilotTidyAutomationSettings();
        public AutopilotInfoAutomationSettings Info { get; set; } = new AutopilotInfoAutomationSettings();
        public AutopilotExploreAutomationSettings Explore { get; set; } = new AutopilotExploreAutomationSettings();
        public AutopilotNotesSafetyAutomationSettings NotesSafety { get; set; } = new AutopilotNotesSafetyAutomationSettings();

        [JsonIgnore]
        public string SourceSha256 { get; set; }
    }

    internal sealed class AutopilotSimpleWhitelist
    {
        public List<string> Blueprint { get; set; } = new List<string>();
        public List<string> Bits { get; set; } = new List<string>();
        public int MinTier { get; set; } = -1;
        public int MaxTier { get; set; } = -1;

        [JsonIgnore]
        public bool IsEmpty
        {
            get
            {
                return (Blueprint == null || Blueprint.Count == 0)
                    && (Bits == null || Bits.Count == 0)
                    && MinTier < 0
                    && MaxTier < 0;
            }
        }
    }

    internal sealed class AutopilotPickupAutomationSettings
    {
        public AutopilotSimpleWhitelist Whitelist { get; set; } = new AutopilotSimpleWhitelist();
        public bool HookVanillaAutoget { get; set; } = false;
        public bool PickupPlayerDropped { get; set; } = false;
        public bool PickupLiquidContainers { get; set; } = false;
        public double OverweightAllowance { get; set; } = 0.0;
    }

    internal sealed class AutopilotDisassembleAutomationSettings
    {
        public AutopilotSimpleWhitelist Whitelist { get; set; } = new AutopilotSimpleWhitelist();
        public int MaxHighestBitTier { get; set; } = -1;
        public bool DisassemblePlayerCrafted { get; set; } = false;
        public bool AutoDisassembleAfterPickup { get; set; } = false;
        public bool NormalizeScrapToggleKeys { get; set; } = false;
    }

    internal sealed class AutopilotTradeAutomationSettings
    {
        public AutopilotSimpleWhitelist BuyWhitelist { get; set; } = new AutopilotSimpleWhitelist();
        public AutopilotSimpleWhitelist SellWhitelist { get; set; } = new AutopilotSimpleWhitelist();

        // Legacy JSON fields retained so existing automation_settings.json files remain valid.
        // Automatic trade no longer reads either value.
        public double BuyOverweightAllowance { get; set; } = 0.0;
        public int ReserveWaterDrams { get; set; } = 64;
        public bool HideEmptyTradeConversationOption { get; set; } = false;
        public bool BulkVendorServices { get; set; } = false;
        public bool ConfirmBulkVendorServicesPrice { get; set; } = true;
    }

    internal sealed class AutopilotEquipmentAutomationSettings
    {
        public bool AutoReloadEmptyWeapons { get; set; } = false;
        public bool AutoChargeMaintenance { get; set; } = false;
        public bool ReactiveCellReplacement { get; set; } = false;
        public bool MassPsychometryPrompt { get; set; } = false;
        public int ChargeLowThreshold { get; set; } = 1;
        public int ChargeMinGain { get; set; } = 1;
    }

    internal sealed class AutopilotTidyAutomationSettings
    {
        // Legacy v2/v3 JSON key retained for existing Local configurations.
        // The runtime behavior is rest-only; zone changes are not observed.
        public bool AutoTidyAfterZoneOrRest { get; set; } = false;

        [JsonIgnore]
        public bool AutoTidyAfterRest
        {
            get { return AutoTidyAfterZoneOrRest; }
            set { AutoTidyAfterZoneOrRest = value; }
        }
    }

    internal sealed class AutopilotInfoAutomationSettings
    {
        public bool LocalWikiItemAction { get; set; } = true;
        public bool LocalWikiAllowUnidentified { get; set; } = false;
        public bool BookImportanceMarkers { get; set; } = true;
        public bool DataDiskImportanceMarkers { get; set; } = true;
        public bool LiquidContainerImportanceMarkers { get; set; } = false;
        public bool LowCellImportanceMarkers { get; set; } = true;
        public bool ImportantTargetMarkers { get; set; } = true;
        public bool CookingIngredientHints { get; set; } = true;
    }

    internal sealed class AutopilotExploreAutomationSettings
    {
        public bool AutoDigging { get; set; } = false;
        public bool AutoDiggingContextExperimental { get; set; } = false;
        public bool AutoexploreIgnoreDistantHostiles { get; set; } = false;
        public int AutoexploreIgnoreDistantHostileRange { get; set; } = 2;
        public bool AutoexploreStopReasonMessages { get; set; } = true;
        public bool AutoexplorePrep { get; set; } = false;
        public bool AutoexplorePrepReload { get; set; } = false;
        public bool AutoexplorePrepPickup { get; set; } = false;
        public bool AutoexplorePrepInventoryHint { get; set; } = false;
        public bool PauseForEitherOrCountdown { get; set; } = false;
    }

    internal sealed class AutopilotNotesSafetyAutomationSettings
    {
        public bool ImportantTargetJournalNotes { get; set; } = false;
        public bool LocationNotes { get; set; } = false;
        public bool LocationNoteRegional { get; set; } = true;
    }

    internal static class AutopilotAutomationSettings
    {
        private static readonly object SettingsGate = new object();
        private static SettingsCacheEntry _cache;

        // Every option property reads Current, and autoexplore, pickup and display markers
        // read options per object per turn. Re-verifying the file (GetFullPath, Exists,
        // FileInfo) on each read cost hundreds of filesystem calls per step, so a valid
        // generation is trusted for a short interval. In-game saves publish a new
        // generation immediately; external edits to the JSON apply within the interval.
        private const int ValidCacheRecheckIntervalMs = 500;
        private static int _validCacheCheckedAt;
        private static bool _validCacheChecked;

        private static SettingsCacheEntry MarkValidCacheChecked()
        {
            _validCacheCheckedAt = Environment.TickCount;
            _validCacheChecked = true;
            return _cache;
        }

        private sealed class SettingsCacheEntry
        {
            public readonly string Path;
            public readonly string SourceSha256;
            public readonly AutopilotConfigReadStatus ReadStatus;
            public readonly bool Valid;
            public readonly string Error;
            public readonly AutopilotAutomationSettingsFile Model;

            public SettingsCacheEntry(
                string path,
                string sourceSha256,
                AutopilotConfigReadStatus readStatus,
                bool valid,
                string error,
                AutopilotAutomationSettingsFile model)
            {
                Path = path;
                SourceSha256 = sourceSha256;
                ReadStatus = readStatus;
                Valid = valid;
                Error = error;
                Model = model;
            }
        }

        public static AutopilotAutomationSettingsFile Current
        {
            get
            {
                return LoadEntry().Model;
            }
        }

        public static bool TryGetValidated(
            out AutopilotAutomationSettingsFile settings,
            out string error)
        {
            SettingsCacheEntry entry = LoadEntry();
            settings = entry.Model;
            error = entry.Error;
            return entry.Valid;
        }

        /// <summary>
        /// Returns the already-published validated generation without filesystem access,
        /// migration, logging, or cache creation. Callers must treat the model as read-only.
        /// Hot display paths use this and fail closed until bootstrap has loaded settings.
        /// </summary>
        internal static bool TryGetCachedValidated(out AutopilotAutomationSettingsFile settings)
        {
            lock (SettingsGate)
            {
                if (_cache != null && _cache.Valid && _cache.Model != null)
                {
                    settings = _cache.Model;
                    return true;
                }
            }
            settings = null;
            return false;
        }

        internal static bool TryCreateEditableCopy(
            out AutopilotAutomationSettingsFile settings,
            out string error)
        {
            SettingsCacheEntry entry = LoadEntry();
            error = entry.Error;
            if (!entry.Valid)
            {
                settings = null;
                return false;
            }
            settings = CloneSettings(entry.Model);
            return true;
        }

        internal static bool Reload(out string error)
        {
            string path;
            try
            {
                path = AutopilotPaths.AutomationSettingsFile;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }

            AutopilotConfigRepository.Invalidate(path);
            lock (SettingsGate)
            {
                _cache = null;
                _validCacheChecked = false;
            }
            SettingsCacheEntry entry = LoadEntry();
            error = entry.Error;
            return entry.Valid;
        }

        public static int EnsureDefaultFile(bool overwriteExisting)
        {
            if (!AutopilotConfigMigration.CanInitializeDefault(
                AutopilotPaths.AutomationSettingsFile))
            {
                throw new InvalidOperationException(
                    "Automation settings default is independently withheld by its legacy migration result.");
            }
            AutopilotPaths.EnsureDirectories();
            bool written;
            string error;
            string json = JsonConvert.SerializeObject(BuildDefault(), Formatting.Indented) + Environment.NewLine;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                AutopilotPaths.AutomationSettingsFile,
                json,
                AutopilotConfigKind.AutomationSettings,
                overwriteExisting,
                out written,
                out error))
            {
                throw new InvalidOperationException(error);
            }
            return written ? 1 : 0;
        }

        public static string BuildSummary()
        {
            AutopilotAutomationSettingsFile settings = Current;
            return "Pickup: " + FormatWhitelist(settings.Pickup.Whitelist)
                + ", liquid containers=" + settings.Pickup.PickupLiquidContainers
                + ", player dropped=" + settings.Pickup.PickupPlayerDropped
                + ", overweight=" + settings.Pickup.OverweightAllowance.ToString("0.###", CultureInfo.InvariantCulture)
                + "\nDisassemble: standard Scrap + live Treat as Scrap + exact blueprint="
                + FormatExactBlueprintList(settings.Disassemble.Whitelist.Blueprint)
                + " (legacy bits/tier rules ignored)"
                + "\nTrade buy exact blueprints: " + FormatExactBlueprintList(settings.Trade.BuyWhitelist.Blueprint)
                + " (legacy bits/tier and advanced JSON rules ignored)"
                + ", hide empty trade option=" + settings.Trade.HideEmptyTradeConversationOption
                + ", bulk vendor services=" + settings.Trade.BulkVendorServices
                + ", confirm bulk price=" + settings.Trade.ConfirmBulkVendorServicesPrice
                + "\nTrade sell exact blueprints: " + FormatExactBlueprintList(settings.Trade.SellWhitelist.Blueprint)
                + " + live vanilla Treat as Scrap"
                + "\nEquipment: auto reload=" + settings.Equipment.AutoReloadEmptyWeapons
                + ", auto charge maintenance=" + settings.Equipment.AutoChargeMaintenance
                + ", reactive cell replacement=" + settings.Equipment.ReactiveCellReplacement
                + ", mass psychometry prompt=" + settings.Equipment.MassPsychometryPrompt
                + ", low charge threshold=" + settings.Equipment.ChargeLowThreshold + "%"
                + ", minimum replacement gain=" + settings.Equipment.ChargeMinGain + "%"
                + "\nTidy pack: auto after rest=" + settings.Tidy.AutoTidyAfterRest
                + "\nInfo/wiki: local wiki action=" + settings.Info.LocalWikiItemAction
                + ", unidentified wiki spoiler=" + settings.Info.LocalWikiAllowUnidentified
                + ", book markers=" + settings.Info.BookImportanceMarkers
                + ", data disk markers=" + settings.Info.DataDiskImportanceMarkers
                + ", low cell markers=" + settings.Info.LowCellImportanceMarkers
                + ", important target markers=" + settings.Info.ImportantTargetMarkers
                + "\nExplore: auto digging=" + settings.Explore.AutoDigging
                + ", prep=" + settings.Explore.AutoexplorePrep
                + ", ignore distant hostiles=" + settings.Explore.AutoexploreIgnoreDistantHostiles
                + ", ignore range=" + settings.Explore.AutoexploreIgnoreDistantHostileRange
                + ", Either/Or countdown stop=" + settings.Explore.PauseForEitherOrCountdown
                + "\nNotes/safety: protected storage=retired"
                + ", important-target notes=" + settings.NotesSafety.ImportantTargetJournalNotes
                + ", location notes=" + settings.NotesSafety.LocationNotes;
        }

        public static void EditPickupWhitelist()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            if (EditWhitelist("Pickup Rules", settings.Pickup.Whitelist))
            {
                Save(settings);
            }
        }

        public static void ManageDisassembleWhitelist()
        {
            while (true)
            {
                AutopilotAutomationSettingsFile settings = CreateEditableCopy();
                List<string> allowlist = settings.Disassemble.Whitelist.Blueprint;
                List<string> options = new List<string>();
                for (int i = 0; i < allowlist.Count; i++)
                {
                    options.Add("Remove: " + allowlist[i]);
                }

                int clearIndex = -1;
                if (allowlist.Count > 0)
                {
                    clearIndex = options.Count;
                    options.Add("Clear all exact blueprint entries");
                }
                options.Add("Back");

                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Exact Disassembly Blueprints"),
                    Intro: allowlist.Count == 0
                        ? "No non-Scrap blueprints are allowed. Add one by selecting an eligible item carried directly in your inventory."
                        : "Select an entry to remove it. New entries can only be added from an eligible item carried directly in your inventory; protected items cannot create rules.",
                    Options: options.ToArray());

                if (choice < 0 || choice == options.Count - 1)
                {
                    return;
                }
                if (choice == clearIndex)
                {
                    if (Popup.ShowYesNo("Remove all exact disassembly blueprint entries?") == DialogResult.Yes)
                    {
                        allowlist.Clear();
                        Save(settings);
                    }
                    continue;
                }
                if (choice >= allowlist.Count)
                {
                    return;
                }

                string blueprint = allowlist[choice];
                if (Popup.ShowYesNo("Remove exact disassembly blueprint " + blueprint + "?") == DialogResult.Yes)
                {
                    allowlist.RemoveAt(choice);
                    Save(settings);
                }
            }
        }

        public static bool AddDisassembleBlueprint(
            GameObject actor,
            GameObject item,
            out string message)
        {
            if (!IsDisassembleBlueprintAddCandidate(actor, item, out message))
            {
                return false;
            }

            string blueprint = item.Blueprint.Trim();
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            List<string> allowlist = settings.Disassemble.Whitelist.Blueprint;
            for (int i = 0; i < allowlist.Count; i++)
            {
                if (string.Equals(allowlist[i], blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    message = blueprint + " is already in the exact disassembly allowlist.";
                    return false;
                }
            }

            allowlist.Add(blueprint);
            if (!Save(settings))
            {
                message = "The exact disassembly allowlist was not changed.";
                return false;
            }
            message = "Added exact disassembly blueprint: " + blueprint + ".";
            return true;
        }

        internal static bool IsDisassembleBlueprintAddCandidate(
            GameObject actor,
            GameObject item,
            out string message)
        {
            message = null;
            if (actor == null || item == null || !ReferenceEquals(item.InInventory, actor))
            {
                message = "Choose an item carried directly in your inventory.";
                return false;
            }
            if (TinkeringHelpers.ConsiderStandardScrap(item))
            {
                message = "Standard Scrap is already automatically eligible and needs no blueprint rule.";
                return false;
            }
            if (AutopilotVanillaScrap.IsTreatAsScrap(item))
            {
                message = "Vanilla Treat as Scrap is already honored live and needs no blueprint rule.";
                return false;
            }

            string protectionReason;
            if (!AutopilotDisassemble.IsSafeDisassembleCandidate(actor, item, out protectionReason))
            {
                message = "This blueprint cannot be added from the selected protected item: "
                    + protectionReason + ".";
                return false;
            }
            if (string.IsNullOrWhiteSpace(item.Blueprint))
            {
                message = "The selected item has no stable runtime blueprint ID.";
                return false;
            }
            return true;
        }

        public static void ManageBuyWhitelist()
        {
            ManageTradeWhitelist(buy: true);
        }

        public static void ManageSellWhitelist()
        {
            ManageTradeWhitelist(buy: false);
        }

        public static bool AddTradeBlueprint(
            GameObject actor,
            GameObject item,
            bool buy,
            out string message)
        {
            if (!IsTradeBlueprintAddCandidate(actor, item, buy, out message))
            {
                return false;
            }

            string blueprint = item.Blueprint.Trim();
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            List<string> allowlist = buy
                ? settings.Trade.BuyWhitelist.Blueprint
                : settings.Trade.SellWhitelist.Blueprint;
            for (int i = 0; i < allowlist.Count; i++)
            {
                if (string.Equals(allowlist[i], blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    message = blueprint + " is already in the exact "
                        + (buy ? "buy" : "sell") + " blueprint list.";
                    return false;
                }
            }

            allowlist.Add(blueprint);
            if (!Save(settings))
            {
                message = "The exact " + (buy ? "buy" : "sell")
                    + " blueprint list was not changed.";
                return false;
            }
            message = "Added exact " + (buy ? "buy" : "sell")
                + " blueprint: " + blueprint + ".";
            return true;
        }

        internal static bool IsTradeBlueprintAddCandidate(
            GameObject actor,
            GameObject item,
            bool buy,
            out string message)
        {
            message = null;
            if (buy)
            {
                List<GameObject> merchantItems;
                string tradeError;
                if (!AutopilotTrade.TryGetCurrentMerchantItems(actor, out merchantItems, out tradeError))
                {
                    message = "Open an active Trade screen first: " + tradeError + ".";
                    return false;
                }

                bool found = false;
                for (int i = 0; i < merchantItems.Count; i++)
                {
                    if (ReferenceEquals(merchantItems[i], item))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    message = "Choose an eligible item from the current merchant's Trade list.";
                    return false;
                }
            }
            else
            {
                string protectionReason;
                if (!AutopilotTrade.IsSafeSellCandidate(actor, item, out protectionReason))
                {
                    message = "This sell blueprint cannot be added from the selected protected item: "
                        + protectionReason + ".";
                    return false;
                }
            }

            if (item == null || string.IsNullOrWhiteSpace(item.Blueprint))
            {
                message = "The selected item has no stable runtime blueprint ID.";
                return false;
            }
            return true;
        }

        public static void TogglePickupPlayerDropped()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Pickup.PickupPlayerDropped = !settings.Pickup.PickupPlayerDropped;
            Save(settings);
        }

        public static void TogglePickupLiquidContainers()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Pickup.PickupLiquidContainers = !settings.Pickup.PickupLiquidContainers;
            Save(settings);
        }

        public static void SetPickupOverweightAllowance()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            double value;
            if (AskDouble(
                "Pickup overweight allowance. 0 means no overweight; 0.1 allows 10%.",
                settings.Pickup.OverweightAllowance,
                out value))
            {
                settings.Pickup.OverweightAllowance = ClampAllowance(value);
                Save(settings);
            }
        }

        public static void ToggleHideEmptyTradeConversationOption()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Trade.HideEmptyTradeConversationOption = !settings.Trade.HideEmptyTradeConversationOption;
            Save(settings);
        }

        public static void ToggleBulkVendorServices()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Trade.BulkVendorServices = !settings.Trade.BulkVendorServices;
            Save(settings);
        }

        public static void ToggleConfirmBulkVendorServicesPrice()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Trade.ConfirmBulkVendorServicesPrice = !settings.Trade.ConfirmBulkVendorServicesPrice;
            Save(settings);
        }

        public static void ToggleAutoReloadEmptyWeapons()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Equipment.AutoReloadEmptyWeapons = !settings.Equipment.AutoReloadEmptyWeapons;
            Save(settings);
        }

        public static void ToggleAutoChargeMaintenance()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Equipment.AutoChargeMaintenance = !settings.Equipment.AutoChargeMaintenance;
            Save(settings);
        }

        public static void ToggleReactiveCellReplacement()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Equipment.ReactiveCellReplacement = !settings.Equipment.ReactiveCellReplacement;
            Save(settings);
        }

        public static void SetChargeLowThreshold()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            int value;
            if (AskPercentage(
                "Replace a cell when its remaining charge percentage is at or below this value (0-100).",
                settings.Equipment.ChargeLowThreshold,
                out value))
            {
                settings.Equipment.ChargeLowThreshold = value;
                Save(settings);
            }
        }

        public static void SetChargeMinGain()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            int value;
            if (AskPercentage(
                "Minimum percentage-point gain required before replacing a non-empty cell (0-100).",
                settings.Equipment.ChargeMinGain,
                out value))
            {
                settings.Equipment.ChargeMinGain = value;
                Save(settings);
            }
        }

        public static void ToggleMassPsychometryPrompt()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Equipment.MassPsychometryPrompt = !settings.Equipment.MassPsychometryPrompt;
            Save(settings);
        }

        public static void ToggleAutoTidyAfterRest()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            bool enabled = !settings.Tidy.AutoTidyAfterRest;
            settings.Tidy.AutoTidyAfterRest = enabled;
            if (Save(settings))
            {
                AutopilotTidyScheduler.OnAutoToggleChanged(enabled);
            }
        }

        public static void ToggleHookVanillaAutoget()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Pickup.HookVanillaAutoget = !settings.Pickup.HookVanillaAutoget;
            Save(settings);
        }

        public static void ToggleLocalWikiItemAction()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.LocalWikiItemAction = !settings.Info.LocalWikiItemAction;
            Save(settings);
        }

        public static void ToggleLocalWikiAllowUnidentified()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            if (!settings.Info.LocalWikiAllowUnidentified
                && Popup.ShowYesNo(
                    "This exposes exact blueprint, part, property, and local XML details for unidentified items. "
                    + "It can reveal artifact information before normal identification. Enable this spoiler setting?")
                    != DialogResult.Yes)
            {
                return;
            }
            settings.Info.LocalWikiAllowUnidentified = !settings.Info.LocalWikiAllowUnidentified;
            Save(settings);
        }

        public static void ToggleBookImportanceMarkers()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.BookImportanceMarkers = !settings.Info.BookImportanceMarkers;
            Save(settings);
        }

        public static void ToggleDataDiskImportanceMarkers()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.DataDiskImportanceMarkers = !settings.Info.DataDiskImportanceMarkers;
            Save(settings);
        }

        public static void ToggleLiquidContainerImportanceMarkers()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.LiquidContainerImportanceMarkers = !settings.Info.LiquidContainerImportanceMarkers;
            Save(settings);
        }

        public static void ToggleLowCellImportanceMarkers()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.LowCellImportanceMarkers = !settings.Info.LowCellImportanceMarkers;
            Save(settings);
        }

        public static void ToggleImportantTargetMarkers()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.ImportantTargetMarkers = !settings.Info.ImportantTargetMarkers;
            Save(settings);
        }

        public static bool ToggleImportantTargetJournalNotes()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.NotesSafety.ImportantTargetJournalNotes =
                !settings.NotesSafety.ImportantTargetJournalNotes;
            return Save(settings);
        }

        public static bool ToggleLocationNotes()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.NotesSafety.LocationNotes = !settings.NotesSafety.LocationNotes;
            return Save(settings);
        }

        public static bool ToggleLocationNoteRegional()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.NotesSafety.LocationNoteRegional = !settings.NotesSafety.LocationNoteRegional;
            return Save(settings);
        }

        public static void ToggleCookingIngredientHints()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Info.CookingIngredientHints = !settings.Info.CookingIngredientHints;
            Save(settings);
        }

        public static void ToggleAutoDigging()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoDigging = !settings.Explore.AutoDigging;
            Save(settings);
        }

        public static void ToggleAutoexplorePrep()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoexplorePrep = !settings.Explore.AutoexplorePrep;
            Save(settings);
        }

        public static void ToggleAutoexplorePrepReload()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoexplorePrepReload = !settings.Explore.AutoexplorePrepReload;
            Save(settings);
        }

        public static void ToggleAutoexplorePrepPickup()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoexplorePrepPickup = !settings.Explore.AutoexplorePrepPickup;
            Save(settings);
        }

        public static void ToggleAutoexplorePrepInventoryHint()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoexplorePrepInventoryHint = !settings.Explore.AutoexplorePrepInventoryHint;
            Save(settings);
        }

        public static void ToggleAutoexploreIgnoreDistantHostiles()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoexploreIgnoreDistantHostiles = !settings.Explore.AutoexploreIgnoreDistantHostiles;
            Save(settings);
        }

        public static void TogglePauseForEitherOrCountdown()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.PauseForEitherOrCountdown = !settings.Explore.PauseForEitherOrCountdown;
            Save(settings);
        }

        public static void ToggleAutoexploreStopReasonMessages()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            settings.Explore.AutoexploreStopReasonMessages = !settings.Explore.AutoexploreStopReasonMessages;
            Save(settings);
        }

        public static void SetAutoexploreIgnoreDistantHostileRange()
        {
            AutopilotAutomationSettingsFile settings = CreateEditableCopy();
            string input = Popup.AskString(
                "Distance beyond which non-targeting hostiles may be ignored by autoexplore.",
                Default: settings.Explore.AutoexploreIgnoreDistantHostileRange.ToString(CultureInfo.InvariantCulture),
                MaxLength: 4,
                ReturnNullForEscape: true);
            if (input == null)
            {
                return;
            }

            int value;
            if (!int.TryParse(input.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                Popup.Show("Invalid range. Use an integer such as 2, 4, or 8.");
                return;
            }

            settings.Explore.AutoexploreIgnoreDistantHostileRange = Math.Max(1, Math.Min(30, value));
            Save(settings);
        }

        public static void AppendPickupRules(
            List<AutopilotItemRule> rules,
            AutopilotPickupAutomationSettings settings)
        {
            AppendSimpleRules(rules, "simple_pickup", settings.Whitelist);
            if (settings.PickupLiquidContainers)
            {
                AutopilotItemRule liquid = new AutopilotItemRule
                {
                    Id = "simple_pickup_liquid_containers"
                };
                liquid.PartsAny.Add("LiquidVolume");
                rules.Add(liquid);
            }
        }

        private static SettingsCacheEntry LoadEntry()
        {
            lock (SettingsGate)
            {
                if (_validCacheChecked
                    && _cache != null
                    && _cache.Valid
                    && unchecked(Environment.TickCount - _validCacheCheckedAt) < ValidCacheRecheckIntervalMs)
                {
                    return _cache;
                }
                _validCacheChecked = false;

                try
                {
                    string path = AutopilotPaths.AutomationSettingsFile;
                    AutopilotConfigSnapshot snapshot;
                    string error;
                    AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                        path,
                        AutopilotConfigKind.AutomationSettings,
                        out snapshot,
                        out error);
                    if (status != AutopilotConfigReadStatus.Valid)
                    {
                        if (FailureCacheMatches(path, status, error))
                        {
                            return _cache;
                        }

                        SettingsCacheEntry failure = new SettingsCacheEntry(
                            path,
                            null,
                            status,
                            false,
                            error,
                            BuildSafePaused());
                        _cache = failure;
                        AutopilotLog.Warn("Automation settings safe-paused: " + error);
                        return failure;
                    }

                    if (_cache != null
                        && _cache.Valid
                        && string.Equals(_cache.Path, path, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(_cache.SourceSha256, snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        return MarkValidCacheChecked();
                    }

                    AutopilotAutomationSettingsFile settings =
                        JsonConvert.DeserializeObject<AutopilotAutomationSettingsFile>(snapshot.Content);
                    if (settings == null)
                    {
                        throw new InvalidDataException("validated settings deserialized to null");
                    }
                    settings.SourceSha256 = snapshot.Sha256;

                    int sourceVersion = settings.Version;
                    AutopilotDisassemblyPolicyMigrationResult disassemblyMigration;
                    string disassemblyMigrationError;
                    if (!AutopilotDisassemblyPolicyMigration.TryPrepare(
                        snapshot,
                        settings,
                        out disassemblyMigration,
                        out disassemblyMigrationError))
                    {
                        disassemblyMigration = null;
                        AutopilotLog.Warn(
                            "Disassembly blueprint migration was skipped; legacy broad rules remain inactive: "
                            + (disassemblyMigrationError ?? "unknown error"));
                    }
                    bool upgradeToV3 = sourceVersion == 1 || sourceVersion == 2;
                    if (upgradeToV3)
                    {
                        AutopilotAutomationSettingsSchemaMigration.PrepareV3Upgrade(snapshot, sourceVersion);
                        // Product decisions are deliberately conservative: the removed pickup tidy
                        // flag never enables the rest trigger, and retired protected
                        // storage fields are not represented in v3. New trade features are opt-in.
                        settings.Version = 3;
                        if (sourceVersion == 1)
                        {
                            settings.Tidy.AutoTidyAfterZoneOrRest = false;
                            settings.Info.LocalWikiAllowUnidentified = false;
                            settings.Explore.AutoDiggingContextExperimental = false;
                        }
                        settings.Trade.HideEmptyTradeConversationOption = false;
                        settings.Trade.BulkVendorServices = false;
                        settings.Trade.ConfirmBulkVendorServicesPrice = true;
                    }
                    Normalize(settings);
                    _cache = new SettingsCacheEntry(
                        path,
                        snapshot.Sha256,
                        status,
                        true,
                        null,
                        settings);
                    if (upgradeToV3
                        || (disassemblyMigration != null && disassemblyMigration.SettingsChanged))
                    {
                        if (!SaveLocked(settings))
                        {
                            throw new InvalidDataException(
                                "Automation settings schema/disassembly-policy upgrade was not persisted.");
                        }
                    }
                    if (disassemblyMigration != null)
                    {
                        try
                        {
                            AutopilotDisassemblyPolicyMigration.Complete(
                                disassemblyMigration,
                                settings.SourceSha256 ?? snapshot.Sha256);
                        }
                        catch (Exception exception)
                        {
                            // The primary settings commit is already complete. A missing marker is
                            // retryable and must not turn valid settings into a runtime safe-pause.
                            AutopilotLog.Warn(
                                "Disassembly blueprint migration completed in memory but its external completion record could not be written: "
                                + exception.Message);
                        }
                    }
                    return MarkValidCacheChecked();
                }
                catch (Exception exception)
                {
                    // Path-resolution and migration I/O failures can be transient during early
                    // initialization. Do not publish them as a permanent negative cache entry.
                    _cache = null;
                    AutopilotLog.Error("Automation settings safe-paused; defaults were not activated.", exception);
                    return new SettingsCacheEntry(
                        null,
                        null,
                        AutopilotConfigReadStatus.Invalid,
                        false,
                        exception.Message,
                        BuildSafePaused());
                }
            }
        }

        private static bool Save(AutopilotAutomationSettingsFile settings)
        {
            lock (SettingsGate)
            {
                return SaveLocked(settings);
            }
        }

        private static bool SaveLocked(AutopilotAutomationSettingsFile settings)
        {
            string path = AutopilotPaths.AutomationSettingsFile;
            if (!AutopilotConfigMigration.CanWriteActiveFile(path))
            {
                Popup.Show("Automation settings were not changed because this file is independently withheld by legacy migration review.");
                return false;
            }
            if (_cache == null || !_cache.Valid)
            {
                string message = "Automation settings were not changed because the active file is invalid. "
                    + (_cache == null ? "Restore or repair it first." : (_cache.Error ?? "Restore or repair it first."));
                AutopilotLog.Warn(message);
                Popup.Show(message);
                return false;
            }
            bool exists = File.Exists(path);
            if (exists)
            {
                string actualSha = AutopilotConfigRepository.ComputeFileSha256(path);
                if (string.IsNullOrEmpty(settings.SourceSha256)
                    || !actualSha.Equals(settings.SourceSha256, StringComparison.OrdinalIgnoreCase))
                {
                    string message = "Automation settings changed on disk while the menu/action was open. No values were overwritten; reopen the menu and retry.";
                    AutopilotLog.Warn(message);
                    Popup.Show(message);
                    return false;
                }
            }
            else if (!string.IsNullOrEmpty(settings.SourceSha256))
            {
                string message = "Automation settings disappeared while the menu/action was open. No replacement file was created; run Initialize/check config explicitly.";
                AutopilotLog.Warn(message);
                Popup.Show(message);
                return false;
            }
            Normalize(settings);
            AutopilotPaths.EnsureDirectories();
            string serialized = JsonConvert.SerializeObject(settings, Formatting.Indented) + Environment.NewLine;
            string committedSha256 = AutopilotConfigRepository.ComputeSha256(serialized);
            AutopilotAutomationSettingsFile published = CloneSettings(settings);
            bool written;
            string error;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                path,
                serialized,
                AutopilotConfigKind.AutomationSettings,
                true,
                out written,
                out error))
            {
                throw new InvalidOperationException(error);
            }
            // The primary commit is the success boundary. Everything that can reasonably fail
            // (serialization, clone construction, and hashing) happened before the atomic write.
            settings.SourceSha256 = committedSha256;
            published.SourceSha256 = committedSha256;
            _cache = new SettingsCacheEntry(
                path,
                committedSha256,
                AutopilotConfigReadStatus.Valid,
                true,
                null,
                published);
            MarkValidCacheChecked();
            try
            {
                AutopilotLog.Info("Automation settings saved: " + path);
            }
            catch
            {
                // Logging is best-effort after a committed primary write and must not turn the
                // caller-visible result back into a failure.
            }
            return true;
        }

        internal static bool SaveMigrated(AutopilotAutomationSettingsFile settings)
        {
            return Save(settings);
        }

        private static bool FailureCacheMatches(
            string path,
            AutopilotConfigReadStatus status,
            string error)
        {
            return _cache != null
                && !_cache.Valid
                && string.Equals(_cache.Path, path, StringComparison.OrdinalIgnoreCase)
                && _cache.ReadStatus == status
                && string.Equals(_cache.Error, error, StringComparison.Ordinal);
        }

        private static AutopilotAutomationSettingsFile CreateEditableCopy()
        {
            return CloneSettings(LoadEntry().Model);
        }

        private static AutopilotAutomationSettingsFile CloneSettings(
            AutopilotAutomationSettingsFile source)
        {
            string sourceSha = source == null ? null : source.SourceSha256;
            AutopilotAutomationSettingsFile clone = JsonConvert.DeserializeObject<AutopilotAutomationSettingsFile>(
                JsonConvert.SerializeObject(source ?? BuildSafePaused(), Formatting.None));
            if (clone == null)
            {
                throw new InvalidDataException("Automation settings clone deserialized to null.");
            }
            clone.SourceSha256 = sourceSha;
            return clone;
        }

        private static AutopilotAutomationSettingsFile BuildDefault()
        {
            return new AutopilotAutomationSettingsFile();
        }

        private static AutopilotAutomationSettingsFile BuildSafePaused()
        {
            AutopilotAutomationSettingsFile settings = new AutopilotAutomationSettingsFile();
            settings.Pickup.HookVanillaAutoget = false;
            settings.Pickup.PickupLiquidContainers = false;
            settings.Pickup.PickupPlayerDropped = false;
            settings.Disassemble.AutoDisassembleAfterPickup = false;
            settings.Disassemble.NormalizeScrapToggleKeys = false;
            settings.Trade.HideEmptyTradeConversationOption = false;
            settings.Trade.BulkVendorServices = false;
            settings.Trade.ConfirmBulkVendorServicesPrice = true;
            settings.Equipment.AutoReloadEmptyWeapons = false;
            settings.Equipment.AutoChargeMaintenance = false;
            settings.Equipment.ReactiveCellReplacement = false;
            settings.Equipment.MassPsychometryPrompt = false;
            settings.Tidy.AutoTidyAfterRest = false;
            settings.Info.LocalWikiItemAction = false;
            settings.Info.LocalWikiAllowUnidentified = false;
            settings.Info.BookImportanceMarkers = false;
            settings.Info.DataDiskImportanceMarkers = false;
            settings.Info.LiquidContainerImportanceMarkers = false;
            settings.Info.LowCellImportanceMarkers = false;
            settings.Info.ImportantTargetMarkers = false;
            settings.Info.CookingIngredientHints = false;
            settings.Explore.AutoDigging = false;
            settings.Explore.AutoDiggingContextExperimental = false;
            settings.Explore.AutoexploreIgnoreDistantHostiles = false;
            settings.Explore.AutoexploreStopReasonMessages = false;
            settings.Explore.AutoexplorePrep = false;
            settings.Explore.AutoexplorePrepReload = false;
            settings.Explore.AutoexplorePrepPickup = false;
            settings.Explore.AutoexplorePrepInventoryHint = false;
            settings.Explore.PauseForEitherOrCountdown = false;
            settings.NotesSafety.ImportantTargetJournalNotes = false;
            settings.NotesSafety.LocationNotes = false;
            settings.NotesSafety.LocationNoteRegional = false;
            return settings;
        }

        private static void Normalize(AutopilotAutomationSettingsFile settings)
        {
            if (settings.Pickup == null)
            {
                settings.Pickup = new AutopilotPickupAutomationSettings();
            }
            if (settings.Pickup.Whitelist == null)
            {
                settings.Pickup.Whitelist = new AutopilotSimpleWhitelist();
            }
            NormalizeWhitelist(settings.Pickup.Whitelist);
            settings.Pickup.OverweightAllowance = ClampAllowance(settings.Pickup.OverweightAllowance);

            if (settings.Disassemble == null)
            {
                settings.Disassemble = new AutopilotDisassembleAutomationSettings();
            }
            if (settings.Disassemble.Whitelist == null)
            {
                settings.Disassemble.Whitelist = new AutopilotSimpleWhitelist();
            }
            NormalizeWhitelist(settings.Disassemble.Whitelist);
            SortBlueprintsDescending(settings.Disassemble.Whitelist.Blueprint);

            if (settings.Trade == null)
            {
                settings.Trade = new AutopilotTradeAutomationSettings();
            }
            if (settings.Trade.BuyWhitelist == null)
            {
                settings.Trade.BuyWhitelist = new AutopilotSimpleWhitelist();
            }
            if (settings.Trade.SellWhitelist == null)
            {
                settings.Trade.SellWhitelist = new AutopilotSimpleWhitelist();
            }
            NormalizeExactTradeWhitelist(settings.Trade.BuyWhitelist);
            NormalizeExactTradeWhitelist(settings.Trade.SellWhitelist);
            settings.Trade.BuyOverweightAllowance = ClampAllowance(settings.Trade.BuyOverweightAllowance);
            settings.Trade.ReserveWaterDrams = Math.Max(0, settings.Trade.ReserveWaterDrams);

            if (settings.Equipment == null)
            {
                settings.Equipment = new AutopilotEquipmentAutomationSettings();
            }
            settings.Equipment.ChargeLowThreshold = Math.Max(0, Math.Min(100, settings.Equipment.ChargeLowThreshold));
            settings.Equipment.ChargeMinGain = Math.Max(0, Math.Min(100, settings.Equipment.ChargeMinGain));

            if (settings.Tidy == null)
            {
                settings.Tidy = new AutopilotTidyAutomationSettings();
            }

            if (settings.Info == null)
            {
                settings.Info = new AutopilotInfoAutomationSettings();
            }

            if (settings.Explore == null)
            {
                settings.Explore = new AutopilotExploreAutomationSettings();
            }
            settings.Explore.AutoexploreIgnoreDistantHostileRange = Math.Max(1, Math.Min(30, settings.Explore.AutoexploreIgnoreDistantHostileRange));

            if (settings.NotesSafety == null)
            {
                settings.NotesSafety = new AutopilotNotesSafetyAutomationSettings();
            }
        }

        private static void NormalizeWhitelist(AutopilotSimpleWhitelist whitelist)
        {
            if (whitelist.Blueprint == null)
            {
                whitelist.Blueprint = new List<string>();
            }
            if (whitelist.Bits == null)
            {
                whitelist.Bits = new List<string>();
            }
            whitelist.Blueprint = CleanList(whitelist.Blueprint);
            whitelist.Bits = CleanList(whitelist.Bits);
        }

        private static void NormalizeExactTradeWhitelist(AutopilotSimpleWhitelist whitelist)
        {
            NormalizeWhitelist(whitelist);
            whitelist.Bits.Clear();
            whitelist.MinTier = -1;
            whitelist.MaxTier = -1;
            SortBlueprintsDescending(whitelist.Blueprint);
        }

        private static void ManageTradeWhitelist(bool buy)
        {
            while (true)
            {
                AutopilotAutomationSettingsFile settings = CreateEditableCopy();
                List<string> allowlist = buy
                    ? settings.Trade.BuyWhitelist.Blueprint
                    : settings.Trade.SellWhitelist.Blueprint;
                List<string> options = new List<string>();
                for (int i = 0; i < allowlist.Count; i++)
                {
                    options.Add("Remove: " + allowlist[i]);
                }

                int clearIndex = -1;
                if (allowlist.Count > 0)
                {
                    clearIndex = options.Count;
                    options.Add("Clear all exact blueprint entries");
                }
                options.Add("Back");

                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title(
                        "Exact " + (buy ? "Buy" : "Sell") + " Blueprints"),
                    Intro: allowlist.Count == 0
                        ? "No exact " + (buy ? "buy" : "sell") + " blueprints are configured. "
                            + (buy
                                ? "Add one from the current merchant through the Trade UI's Trade Lists action."
                                : "Add one by selecting an eligible item carried directly in your inventory.")
                        : "Select an entry to remove it. New entries can only be added by selecting an eligible item; protected items cannot create rules.",
                    Options: options.ToArray());

                if (choice < 0 || choice == options.Count - 1)
                {
                    return;
                }
                if (choice == clearIndex)
                {
                    if (Popup.ShowYesNo("Remove all exact " + (buy ? "buy" : "sell")
                        + " blueprint entries?") == DialogResult.Yes)
                    {
                        allowlist.Clear();
                        Save(settings);
                    }
                    continue;
                }
                if (choice >= allowlist.Count)
                {
                    return;
                }

                string blueprint = allowlist[choice];
                if (Popup.ShowYesNo("Remove exact " + (buy ? "buy" : "sell")
                    + " blueprint " + blueprint + "?") == DialogResult.Yes)
                {
                    allowlist.RemoveAt(choice);
                    Save(settings);
                }
            }
        }

        private static bool EditWhitelist(string title, AutopilotSimpleWhitelist whitelist)
        {
            bool changed = false;
            while (true)
            {
                List<string> options = new List<string>
                {
                    "Set blueprint allowlist: " + FormatList(whitelist.Blueprint),
                    "Set bits allowlist: " + FormatList(whitelist.Bits),
                    "Set tier range: " + FormatTier(whitelist),
                    "Clear this simple whitelist"
                };

                options.Add("Done");

                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title(title),
                    Intro: "These are simple whitelist rules. Existing advanced JSON rules are preserved.",
                    Options: options.ToArray());

                if (choice == 0)
                {
                    string input = Popup.AskString(
                        "Blueprint IDs. Use commas for names with spaces, for example: Desert Rifle, Steel Dagger",
                        Default: JoinList(whitelist.Blueprint),
                        MaxLength: 500,
                        ReturnNullForEscape: true);
                    if (input != null)
                    {
                        whitelist.Blueprint = ParseList(input);
                        changed = true;
                    }
                }
                else if (choice == 1)
                {
                    string input = Popup.AskString(
                        "Tinker bits. Use comma or space separated values, for example: A B C or ABC.",
                        Default: JoinList(whitelist.Bits),
                        MaxLength: 100,
                        ReturnNullForEscape: true);
                    if (input != null)
                    {
                        whitelist.Bits = ParseList(input);
                        changed = true;
                    }
                }
                else if (choice == 2)
                {
                    string input = Popup.AskString(
                        "Tier range. Blank means any; 2 means max tier 2; 1-3 means tier 1 through 3.",
                        Default: FormatTierInput(whitelist),
                        MaxLength: 20,
                        ReturnNullForEscape: true);
                    if (input != null && SetTierRange(whitelist, input))
                    {
                        changed = true;
                    }
                }
                else if (choice == 3)
                {
                    whitelist.Blueprint.Clear();
                    whitelist.Bits.Clear();
                    whitelist.MinTier = -1;
                    whitelist.MaxTier = -1;
                    changed = true;
                }
                else
                {
                    return changed;
                }
            }
        }

        private static void AppendSimpleRules(
            List<AutopilotItemRule> rules,
            string prefix,
            AutopilotSimpleWhitelist whitelist)
        {
            if (rules == null || whitelist == null)
            {
                return;
            }

            if (whitelist.IsEmpty)
            {
                return;
            }

            AutopilotItemRule rule = new AutopilotItemRule
            {
                Id = prefix + "_combined"
            };
            if (whitelist.Blueprint != null && whitelist.Blueprint.Count > 0)
            {
                for (int i = 0; i < whitelist.Blueprint.Count; i++)
                {
                    rule.BlueprintEquals.Add(whitelist.Blueprint[i]);
                }
            }

            if (whitelist.Bits != null && whitelist.Bits.Count > 0)
            {
                AddBits(rule.BitsAny, whitelist.Bits);
            }

            if (whitelist.MinTier >= 0 || whitelist.MaxTier >= 0)
            {
                rule.MinTier = whitelist.MinTier;
                rule.MaxTier = whitelist.MaxTier;
            }

            rules.Add(rule);
        }

        private static void AddBits(List<char> target, List<string> values)
        {
            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i];
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }
                for (int j = 0; j < value.Length; j++)
                {
                    char c = value[j];
                    if (!char.IsWhiteSpace(c) && c != ',')
                    {
                        target.Add(c);
                    }
                }
            }
        }

        private static bool AskDouble(string prompt, double current, out double value)
        {
            value = current;
            string input = Popup.AskString(
                prompt,
                Default: current.ToString("0.###", CultureInfo.InvariantCulture),
                MaxLength: 16,
                ReturnNullForEscape: true);
            if (input == null)
            {
                return false;
            }

            if (!double.TryParse(input.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                Popup.Show("Invalid number. Use a decimal such as 0, 0.1, or 0.2.");
                return false;
            }
            return true;
        }

        private static bool AskPercentage(string prompt, int current, out int value)
        {
            value = current;
            string input = Popup.AskString(
                prompt,
                Default: current.ToString(CultureInfo.InvariantCulture),
                MaxLength: 4,
                ReturnNullForEscape: true);
            if (input == null)
            {
                return false;
            }
            if (!int.TryParse(input.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                || value < 0
                || value > 100)
            {
                Popup.Show("Invalid percentage. Use an integer from 0 to 100.");
                return false;
            }
            return true;
        }

        private static double ClampAllowance(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return 0.0;
            }
            if (value < 0.0)
            {
                return 0.0;
            }
            if (value > 2.0)
            {
                return 2.0;
            }
            return value;
        }

        private static List<string> ParseList(string input)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
            {
                return result;
            }

            char[] separators = input.IndexOf(',') >= 0
                ? new char[] { ',' }
                : new char[] { ' ', '\t', '\r', '\n' };
            string[] tokens = input.Split(separators, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i].Trim();
                if (token.Length > 0)
                {
                    result.Add(token);
                }
            }
            return CleanList(result);
        }

        private static bool SetTierRange(AutopilotSimpleWhitelist whitelist, string input)
        {
            input = input == null ? string.Empty : input.Trim();
            if (input.Length == 0)
            {
                whitelist.MinTier = -1;
                whitelist.MaxTier = -1;
                return true;
            }

            string[] parts = input.Split(new char[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
            int min = -1;
            int max = -1;
            if (parts.Length == 1)
            {
                if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out max))
                {
                    Popup.Show("Invalid tier. Use 2 or 1-3.");
                    return false;
                }
            }
            else if (parts.Length == 2)
            {
                if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out min)
                    || !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out max))
                {
                    Popup.Show("Invalid tier range. Use 1-3.");
                    return false;
                }
            }
            else
            {
                Popup.Show("Invalid tier range. Use 2 or 1-3.");
                return false;
            }

            whitelist.MinTier = min < 0 ? -1 : min;
            whitelist.MaxTier = max < 0 ? -1 : max;
            return true;
        }

        private static List<string> CleanList(List<string> values)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (values == null)
            {
                return result;
            }

            for (int i = 0; i < values.Count; i++)
            {
                string value = values[i] == null ? string.Empty : values[i].Trim();
                if (value.Length > 0 && seen.Add(value))
                {
                    result.Add(value);
                }
            }
            return result;
        }

        private static void SortBlueprintsDescending(List<string> blueprints)
        {
            if (blueprints == null || blueprints.Count < 2)
            {
                return;
            }
            blueprints.Sort(CompareBlueprintsDescending);
        }

        private static int CompareBlueprintsDescending(string left, string right)
        {
            int result = StringComparer.OrdinalIgnoreCase.Compare(right, left);
            return result != 0 ? result : StringComparer.Ordinal.Compare(right, left);
        }

        private static string FormatWhitelist(AutopilotSimpleWhitelist whitelist)
        {
            if (whitelist == null || whitelist.IsEmpty)
            {
                return "<empty>";
            }

            return "blueprint=" + FormatList(whitelist.Blueprint)
                + ", bits=" + FormatList(whitelist.Bits)
                + ", tier=" + FormatTier(whitelist);
        }

        private static string FormatList(List<string> values)
        {
            if (values == null || values.Count == 0)
            {
                return "<any>";
            }
            return JoinList(values);
        }

        private static string FormatExactBlueprintList(List<string> values)
        {
            return values == null || values.Count == 0 ? "<empty>" : JoinList(values);
        }

        private static string JoinList(List<string> values)
        {
            if (values == null || values.Count == 0)
            {
                return string.Empty;
            }
            return string.Join(", ", values.ToArray());
        }

        private static string FormatTier(AutopilotSimpleWhitelist whitelist)
        {
            string input = FormatTierInput(whitelist);
            return input.Length == 0 ? "<any>" : input;
        }

        private static string FormatTierInput(AutopilotSimpleWhitelist whitelist)
        {
            if (whitelist == null || (whitelist.MinTier < 0 && whitelist.MaxTier < 0))
            {
                return string.Empty;
            }
            if (whitelist.MinTier >= 0 && whitelist.MaxTier >= 0)
            {
                return whitelist.MinTier.ToString(CultureInfo.InvariantCulture) + "-" + whitelist.MaxTier.ToString(CultureInfo.InvariantCulture);
            }
            if (whitelist.MaxTier >= 0)
            {
                return whitelist.MaxTier.ToString(CultureInfo.InvariantCulture);
            }
            return whitelist.MinTier.ToString(CultureInfo.InvariantCulture) + "-";
        }

    }

    internal static class AutopilotCarryLimits
    {
        public static bool CanAddWeight(GameObject actor, int itemWeight, double allowance, long plannedAdditionalWeight, out string reason)
        {
            reason = string.Empty;
            if (actor == null)
            {
                reason = "no actor";
                return false;
            }

            try
            {
                int current = actor.GetCarriedWeight();
                int max = actor.GetMaxCarriedWeight();
                return EvaluateCarry(current, max, itemWeight, allowance, plannedAdditionalWeight, out reason);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not check carry weight: " + exception.Message);
                reason = "carry weight query failed: " + exception.Message;
                return false;
            }
        }

        internal static bool EvaluateCarry(
            long current,
            long max,
            long itemWeight,
            double allowance,
            long plannedAdditionalWeight,
            out string reason)
        {
            reason = string.Empty;
            if (current < 0 || max <= 0 || itemWeight < 0 || plannedAdditionalWeight < 0)
            {
                reason = "invalid carry-weight input";
                return false;
            }
            if (double.IsNaN(allowance) || double.IsInfinity(allowance) || allowance < 0.0)
            {
                reason = "invalid carry-weight allowance";
                return false;
            }

            long final;
            try
            {
                final = checked(current + plannedAdditionalWeight + itemWeight);
            }
            catch (OverflowException)
            {
                reason = "carry-weight calculation overflow";
                return false;
            }

            double allowed = max * (1.0 + allowance);
            if (double.IsNaN(allowed) || double.IsInfinity(allowed) || allowed < 0.0)
            {
                reason = "invalid calculated carry-weight limit";
                return false;
            }
            if (final <= allowed)
            {
                return true;
            }

            reason = "would exceed carried weight allowance: " + final + " > " + allowed.ToString("0.###", CultureInfo.InvariantCulture)
                + " (current " + current + ", max " + max + ", allowance " + allowance.ToString("0.###", CultureInfo.InvariantCulture) + ")";
            return false;
        }

        public static string Describe(GameObject actor, double allowance)
        {
            if (actor == null)
            {
                return "carry weight unavailable";
            }

            try
            {
                int current = actor.GetCarriedWeight();
                int max = actor.GetMaxCarriedWeight();
                double allowed = max * (1.0 + Math.Max(0.0, allowance));
                return "current " + current + ", max " + max + ", allowed " + allowed.ToString("0.###", CultureInfo.InvariantCulture);
            }
            catch
            {
                return "carry weight unavailable";
            }
        }
    }
}
