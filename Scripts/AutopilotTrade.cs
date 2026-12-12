using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Parts.Skill;

namespace QudAutopilot
{
    internal static class AutopilotVanillaScrap
    {
        public static bool IsTreatAsScrap(GameObject item)
        {
            if (item == null)
            {
                return false;
            }

            try
            {
                return Tinkering_Disassemble.CheckScrapToggle(item);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not read vanilla Treat as Scrap state for "
                    + AutopilotItemFacts.Describe(item) + ": " + exception.Message);
                return false;
            }
        }
    }

    internal sealed class AutopilotTradeCandidate
    {
        public GameObject Item;
        public bool Buy;
        public bool TreatAsScrapOnly;
        public string RuleId;
        public string Reason;
    }

    internal sealed class AutopilotTradeReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public string TraderName;
        public string TradeScreenKind;
        public int BuyBlueprints;
        public int SellBlueprints;
        public int MerchantItemsScanned;
        public int PlayerItemsScanned;
        public int BuyMatched;
        public int SellMatched;
        public int TreatAsScrapOnlyMatched;
        public int BuySelected;
        public int SellSelected;
        public int AlreadySelected;
        public int FailedToSelect;
        public readonly List<AutopilotTradeCandidate> Candidates = new List<AutopilotTradeCandidate>();
        public readonly List<string> Skips = new List<string>();

        // The trade screen and trader a planned report was built against; the apply phase
        // refuses to write selections if either changed in between.
        internal object PlannedScreen;
        internal GameObject PlannedTrader;

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                if (Executed)
                {
                    return "marked " + BuySelected + " buy and " + SellSelected
                        + " sell stack(s); " + TreatAsScrapOnlyMatched
                        + " sell match(es) came only from vanilla Treat as Scrap; "
                        + AlreadySelected + " stack(s) were already fully selected. Offer not confirmed.";
                }
                return "matched " + BuyMatched + " buy and " + SellMatched
                    + " sell stack(s); " + TreatAsScrapOnlyMatched
                    + " sell match(es) came only from vanilla Treat as Scrap.";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Trade auto-mark " + (Executed ? "run" : "preview"));
            builder.AppendLine("Trader: " + (string.IsNullOrEmpty(TraderName) ? "<none>" : TraderName));
            builder.AppendLine("Trade screen: " + (string.IsNullOrEmpty(TradeScreenKind) ? "<none>" : TradeScreenKind));
            builder.AppendLine("Exact buy blueprints: " + BuyBlueprints);
            builder.AppendLine("Exact sell blueprints: " + SellBlueprints);
            builder.AppendLine("Merchant stacks scanned: " + MerchantItemsScanned);
            builder.AppendLine("Player stacks scanned: " + PlayerItemsScanned);
            builder.AppendLine("Buy matches: " + BuyMatched);
            builder.AppendLine("Sell matches: " + SellMatched);
            builder.AppendLine("Sell matches from Treat as Scrap only: " + TreatAsScrapOnlyMatched);
            builder.AppendLine("New buy selections: " + BuySelected);
            builder.AppendLine("New sell selections: " + SellSelected);
            builder.AppendLine("Already fully selected: " + AlreadySelected);
            builder.AppendLine("Failed selections: " + FailedToSelect);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Candidates.Count > 0)
            {
                builder.AppendLine("Candidates:");
                for (int i = 0; i < Candidates.Count; i++)
                {
                    AutopilotTradeCandidate candidate = Candidates[i];
                    builder.AppendLine("- " + (candidate.Buy ? "buy " : "sell ")
                        + AutopilotItemFacts.Describe(candidate.Item)
                        + " via " + candidate.RuleId + " (" + candidate.Reason + ")");
                }
            }

            if (Skips.Count > 0)
            {
                builder.AppendLine("Skipped samples:");
                for (int i = 0; i < Skips.Count; i++)
                {
                    builder.AppendLine("- " + Skips[i]);
                }
            }

            return builder.ToString();
        }
    }

    internal static class AutopilotTrade
    {
        private sealed class TradeContext
        {
            public object Screen;
            public GameObject Trader;
            public List<TradeEntry>[] Entries;

            public bool IsModern
            {
                get { return Screen != null; }
            }
        }

        private static readonly FieldInfo TradeUIObjectsField = AccessTools.Field(typeof(TradeUI), "Objects");
        private static readonly FieldInfo TradeUITraderField = AccessTools.Field(typeof(TradeUI), "_Trader");
        private static readonly MethodInfo TradeUISetNumberSelectedMethod = AccessTools.Method(
            typeof(TradeUI),
            "SetNumberSelected",
            new Type[] { typeof(GameObject), typeof(int) });
        private static readonly FieldInfo TradeEntryObjectField = AccessTools.Field(typeof(TradeEntry), "GO");

        private static readonly Type TradeScreenType = AccessTools.TypeByName("Qud.UI.TradeScreen");
        private static readonly FieldInfo TradeScreenTraderField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "Trader");
        private static readonly FieldInfo TradeScreenModeField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "mode");
        private static readonly FieldInfo TradeScreenNumberSelectedField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "NumberSelected");
        private static readonly FieldInfo TradeScreenInstanceField = TradeScreenType == null || TradeScreenType.BaseType == null
            ? null
            : AccessTools.Field(TradeScreenType.BaseType, "instance");
        private static readonly FieldInfo TradeScreenTradeEntriesField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "tradeEntries");
        private static readonly FieldInfo TradeScreenObjectSideField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "ObjectSide");
        private static readonly FieldInfo TradeScreenObjectIndexField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "ObjectIndex");
        private static readonly FieldInfo TradeScreenListItemsField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "listItems");
        private static readonly FieldInfo TradeScreenScrollersField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "scrollerControllers");
        private static readonly MethodInfo TradeScreenUpdateTotalsMethod = TradeScreenType == null ? null : AccessTools.Method(TradeScreenType, "UpdateTotals");

        private static readonly Type TradeLineDataType = AccessTools.TypeByName("Qud.UI.TradeLineData");
        private static readonly FieldInfo TradeLineDataObjectField = TradeLineDataType == null ? null : AccessTools.Field(TradeLineDataType, "go");
        private static readonly FieldInfo TradeLineDataSelectedField = TradeLineDataType == null ? null : AccessTools.Field(TradeLineDataType, "numberSelected");
        private static readonly Type TradeLineType = AccessTools.TypeByName("Qud.UI.TradeLine");
        private static readonly FieldInfo TradeLineContextField = TradeLineType == null ? null : AccessTools.Field(TradeLineType, "context");
        private static readonly FieldInfo TradeLineCheckField = TradeLineType == null ? null : AccessTools.Field(TradeLineType, "check");
        private static readonly FieldInfo TradeLineHighlightedField = TradeLineType == null ? null : AccessTools.Field(TradeLineType, "isHighlighted");
        private static readonly Type TradeLineContextType = AccessTools.TypeByName("Qud.UI.TradeLine+Context");
        private static readonly FieldInfo TradeLineContextDataField = TradeLineContextType == null ? null : AccessTools.Field(TradeLineContextType, "data");
        private static readonly Type UiTextSkinType = AccessTools.TypeByName("XRL.UI.UITextSkin");
        private static readonly MethodInfo UiTextSkinSetTextMethod = UiTextSkinType == null
            ? null
            : AccessTools.Method(UiTextSkinType, "SetText", new Type[] { typeof(string) });
        private static readonly Type FrameworkScrollerType = AccessTools.TypeByName("XRL.UI.Framework.FrameworkScroller");
        private static readonly FieldInfo FrameworkScrollerClonesField = FrameworkScrollerType == null
            ? null
            : AccessTools.Field(FrameworkScrollerType, "selectionClones");
        private static readonly Type UnityComponentType = AccessTools.TypeByName("UnityEngine.Component");
        private static readonly MethodInfo UnityGetComponentMethod = UnityComponentType == null
            ? null
            : AccessTools.Method(UnityComponentType, "GetComponent", new Type[] { typeof(Type) });

        public static AutopilotTradeReport Preview(GameObject actor)
        {
            return BuildActiveTradeReport(actor, execute: false);
        }

        public static AutopilotTradeReport Run(GameObject actor)
        {
            return BuildActiveTradeReport(actor, execute: true);
        }

        /// <summary>
        /// Game-thread half of the modern Trade UI auto-mark: validates settings, runs every
        /// safety check and picks the candidates, without touching the screen's selection state.
        /// </summary>
        internal static AutopilotTradeReport PlanActiveTrade(GameObject actor)
        {
            return BuildActiveTradeReport(actor, execute: false);
        }

        /// <summary>
        /// UI-thread half of the modern Trade UI auto-mark: writes the planned selections into
        /// the open trade screen and repaints it. Does nothing if the screen or trader changed.
        /// </summary>
        internal static void ApplyPlannedSelections(AutopilotTradeReport report)
        {
            if (report == null || report.Blocked)
            {
                return;
            }

            TradeContext context;
            string tradeError;
            if (!TryGetTradeContext(out context, out tradeError))
            {
                report.Blocked = true;
                report.BlockReason = tradeError;
                return;
            }
            if (!ReferenceEquals(context.Screen, report.PlannedScreen)
                || !ReferenceEquals(context.Trader, report.PlannedTrader))
            {
                report.Blocked = true;
                report.BlockReason = "the trade screen changed before the selections were applied";
                return;
            }

            report.Executed = true;
            ApplySelections(context, report);
        }

        public static AutopilotTradeReport PreviewSell(GameObject actor)
        {
            AutopilotTradeReport report = new AutopilotTradeReport();
            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }

            AutopilotAutomationSettingsFile settingsFile;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settingsFile, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings safe-paused: " + settingsError;
                return report;
            }

            HashSet<string> sellBlueprints = BuildBlueprintSet(settingsFile.Trade.SellWhitelist);
            report.SellBlueprints = sellBlueprints.Count;
            Inventory inventory = actor.GetPart<Inventory>();
            if (inventory == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no inventory";
                return report;
            }

            List<GameObject> items = new List<GameObject>(inventory.GetObjectsDirect());
            report.PlayerItemsScanned = items.Count;
            CollectSellCandidates(report, actor, items, sellBlueprints);
            return report;
        }

        internal static bool TryGetCurrentMerchantItems(
            GameObject actor,
            out List<GameObject> items,
            out string error)
        {
            items = new List<GameObject>();
            TradeContext context;
            if (!TryGetTradeContext(out context, out error))
            {
                return false;
            }

            HashSet<GameObject> seenObjects = new HashSet<GameObject>();
            HashSet<string> seenBlueprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int side = 0; side < context.Entries.Length; side++)
            {
                List<TradeEntry> entries = context.Entries[side];
                if (entries == null)
                {
                    continue;
                }
                for (int i = 0; i < entries.Count; i++)
                {
                    GameObject item = GetTradeEntryObject(entries[i]);
                    string reason;
                    if (item == null
                        || !ReferenceEquals(item.InInventory, context.Trader)
                        || !seenObjects.Add(item)
                        || !IsSafeBuyCandidate(actor, context.Trader, item, out reason)
                        || string.IsNullOrWhiteSpace(item.Blueprint))
                    {
                        continue;
                    }

                    string blueprint = item.Blueprint.Trim();
                    if (seenBlueprints.Add(blueprint))
                    {
                        items.Add(item);
                    }
                }
            }
            return true;
        }

        internal static bool IsSafeBuyCandidate(
            GameObject actor,
            GameObject trader,
            GameObject item,
            out string reason)
        {
            reason = string.Empty;
            if (!IsValidUnprotectedItem(item, out reason))
            {
                return false;
            }
            if (item == actor)
            {
                reason = "actor";
                return false;
            }
            if (trader == null || !ReferenceEquals(item.InInventory, trader))
            {
                reason = "not in trader direct inventory";
                return false;
            }
            if (!item.Understood())
            {
                reason = "not understood";
                return false;
            }
            try
            {
                if (!TradeUI.ValidForTrade(item, trader, actor, 1f, true))
                {
                    reason = "TradeUI.ValidForTrade rejected item";
                    return false;
                }
            }
            catch (Exception exception)
            {
                reason = "TradeUI.ValidForTrade failed: " + exception.Message;
                return false;
            }
            return true;
        }

        internal static bool IsSafeSellCandidate(
            GameObject actor,
            GameObject item,
            out string reason)
        {
            reason = string.Empty;
            if (!IsValidUnprotectedItem(item, out reason))
            {
                return false;
            }
            if (actor == null || !ReferenceEquals(item.InInventory, actor))
            {
                reason = "not in actor direct inventory";
                return false;
            }
            if (item.Equipped != null)
            {
                reason = "equipped";
                return false;
            }
            if (item.Implantee != null)
            {
                reason = "implanted";
                return false;
            }
            if (!item.Understood())
            {
                reason = "not understood";
                return false;
            }
            if (item.HasTagOrProperty("NoTrade") || item.HasTagOrProperty("WontSell"))
            {
                reason = "trade protected";
                return false;
            }
            if (item.LiquidVolume != null && item.LiquidVolume.Volume > 0)
            {
                reason = "non-empty liquid container";
                return false;
            }
            return true;
        }

        private static AutopilotTradeReport BuildActiveTradeReport(GameObject actor, bool execute)
        {
            AutopilotTradeReport report = new AutopilotTradeReport
            {
                Executed = execute
            };
            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }

            AutopilotAutomationSettingsFile settingsFile;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settingsFile, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings safe-paused: " + settingsError;
                return report;
            }

            TradeContext context;
            string tradeError;
            if (!TryGetTradeContext(out context, out tradeError))
            {
                report.Blocked = true;
                report.BlockReason = tradeError;
                return report;
            }

            report.PlannedScreen = context.Screen;
            report.PlannedTrader = context.Trader;
            report.TraderName = AutopilotItemFacts.GetCleanDisplayName(context.Trader);
            report.TradeScreenKind = context.IsModern ? context.Screen.GetType().FullName : "legacy TradeUI";
            HashSet<string> buyBlueprints = BuildBlueprintSet(settingsFile.Trade.BuyWhitelist);
            HashSet<string> sellBlueprints = BuildBlueprintSet(settingsFile.Trade.SellWhitelist);
            report.BuyBlueprints = buyBlueprints.Count;
            report.SellBlueprints = sellBlueprints.Count;

            List<GameObject> merchantItems = new List<GameObject>();
            List<GameObject> playerItems = new List<GameObject>();
            CollectTradeSideItems(context, actor, merchantItems, playerItems);
            report.MerchantItemsScanned = merchantItems.Count;
            report.PlayerItemsScanned = playerItems.Count;

            CollectBuyCandidates(report, actor, context.Trader, merchantItems, buyBlueprints);
            CollectSellCandidates(report, actor, playerItems, sellBlueprints);

            if (execute)
            {
                ApplySelections(context, report);
            }
            return report;
        }

        private static void ApplySelections(TradeContext context, AutopilotTradeReport report)
        {
            for (int i = 0; i < report.Candidates.Count; i++)
            {
                AutopilotTradeCandidate candidate = report.Candidates[i];
                bool changed;
                string selectionError;
                if (!TrySelectStack(context, candidate.Item, out changed, out selectionError))
                {
                    report.FailedToSelect++;
                    AddSkip(report, candidate.Item, selectionError);
                    continue;
                }
                if (!changed)
                {
                    report.AlreadySelected++;
                    continue;
                }
                if (candidate.Buy)
                {
                    report.BuySelected++;
                }
                else
                {
                    report.SellSelected++;
                }
            }

            if (context.IsModern && report.FailedToSelect < report.Candidates.Count)
            {
                RefreshModernTradeDisplay(context);
            }
        }

        private static void CollectTradeSideItems(
            TradeContext context,
            GameObject actor,
            List<GameObject> merchantItems,
            List<GameObject> playerItems)
        {
            HashSet<GameObject> seen = new HashSet<GameObject>();
            for (int side = 0; side < context.Entries.Length; side++)
            {
                List<TradeEntry> entries = context.Entries[side];
                if (entries == null)
                {
                    continue;
                }
                for (int i = 0; i < entries.Count; i++)
                {
                    GameObject item = GetTradeEntryObject(entries[i]);
                    if (item == null || !seen.Add(item))
                    {
                        continue;
                    }
                    if (ReferenceEquals(item.InInventory, context.Trader))
                    {
                        merchantItems.Add(item);
                    }
                    else if (ReferenceEquals(item.InInventory, actor))
                    {
                        playerItems.Add(item);
                    }
                }
            }
        }

        private static void CollectBuyCandidates(
            AutopilotTradeReport report,
            GameObject actor,
            GameObject trader,
            List<GameObject> items,
            HashSet<string> blueprints)
        {
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string reason;
                if (!IsSafeBuyCandidate(actor, trader, item, out reason))
                {
                    AddSkip(report, item, "buy: " + reason);
                    continue;
                }
                string blueprint = NormalizeBlueprint(item);
                if (blueprint.Length == 0 || !blueprints.Contains(blueprint))
                {
                    continue;
                }

                report.BuyMatched++;
                report.Candidates.Add(new AutopilotTradeCandidate
                {
                    Item = item,
                    Buy = true,
                    RuleId = "exact_buy_blueprint",
                    Reason = "exact buy blueprint: " + blueprint
                });
            }
        }

        private static void CollectSellCandidates(
            AutopilotTradeReport report,
            GameObject actor,
            List<GameObject> items,
            HashSet<string> blueprints)
        {
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string reason;
                if (!IsSafeSellCandidate(actor, item, out reason))
                {
                    AddSkip(report, item, "sell: " + reason);
                    continue;
                }

                string blueprint = NormalizeBlueprint(item);
                bool exact = blueprint.Length > 0 && blueprints.Contains(blueprint);
                bool treatAsScrap = AutopilotVanillaScrap.IsTreatAsScrap(item);
                if (!exact && !treatAsScrap)
                {
                    continue;
                }

                bool treatAsScrapOnly = !exact && treatAsScrap;
                report.SellMatched++;
                if (treatAsScrapOnly)
                {
                    report.TreatAsScrapOnlyMatched++;
                }
                report.Candidates.Add(new AutopilotTradeCandidate
                {
                    Item = item,
                    Buy = false,
                    TreatAsScrapOnly = treatAsScrapOnly,
                    RuleId = treatAsScrapOnly ? "vanilla_treat_as_scrap" : "exact_sell_blueprint",
                    Reason = treatAsScrapOnly
                        ? "live vanilla Treat as Scrap"
                        : "exact sell blueprint: " + blueprint
                });
            }
        }

        private static bool TryGetTradeContext(out TradeContext context, out string error)
        {
            context = null;
            error = string.Empty;
            object screen = GetCurrentTradeScreen();
            GameObject trader = screen == null
                ? ReadStaticField<GameObject>(TradeUITraderField)
                : ReadStaticField<GameObject>(TradeScreenTraderField);
            if (trader == null)
            {
                error = "no active trade UI";
                return false;
            }

            if (screen != null && TradeScreenModeField != null)
            {
                object mode = ReadInstanceValue(TradeScreenModeField, screen);
                if (!(mode is TradeUI.TradeScreenMode)
                    || (TradeUI.TradeScreenMode)mode != TradeUI.TradeScreenMode.Trade)
                {
                    error = "the active vendor screen is not in Trade mode";
                    return false;
                }
            }
            else if (TradeUI.ScreenMode != TradeUI.TradeScreenMode.Trade)
            {
                error = "the active vendor screen is not in Trade mode";
                return false;
            }

            List<TradeEntry>[] entries = screen == null
                ? ReadStaticField<List<TradeEntry>[]>(TradeUIObjectsField)
                : ReadInstanceField<List<TradeEntry>[]>(TradeScreenTradeEntriesField, screen);
            if (entries == null || entries.Length < 2)
            {
                error = "active trade UI item lists are unavailable";
                return false;
            }
            if (screen == null && TradeUISetNumberSelectedMethod == null)
            {
                error = "legacy TradeUI.SetNumberSelected is unavailable";
                return false;
            }

            context = new TradeContext
            {
                Screen = screen,
                Trader = trader,
                Entries = entries
            };
            return true;
        }

        private static bool TrySelectStack(
            TradeContext context,
            GameObject item,
            out bool changed,
            out string error)
        {
            changed = false;
            error = string.Empty;
            int amount = item == null ? 0 : item.Count;
            if (context == null || item == null || amount <= 0)
            {
                error = "invalid trade selection target";
                return false;
            }

            if (!context.IsModern)
            {
                try
                {
                    TradeUISetNumberSelectedMethod.Invoke(null, new object[] { item, amount });
                    changed = true;
                    return true;
                }
                catch (Exception exception)
                {
                    error = "legacy TradeUI selection failed: " + UnwrapMessage(exception);
                    return false;
                }
            }

            try
            {
                IDictionary objectSide = ReadInstanceField<IDictionary>(TradeScreenObjectSideField, context.Screen);
                IDictionary objectIndex = ReadInstanceField<IDictionary>(TradeScreenObjectIndexField, context.Screen);
                int[][] selected = ReadStaticField<int[][]>(TradeScreenNumberSelectedField);
                if (objectSide == null || objectIndex == null || selected == null
                    || !objectSide.Contains(item) || !objectIndex.Contains(item))
                {
                    error = "item is not indexed by the active modern Trade UI";
                    return false;
                }

                int side = Convert.ToInt32(objectSide[item]);
                int index = Convert.ToInt32(objectIndex[item]);
                if (side < 0 || side >= selected.Length
                    || selected[side] == null
                    || index < 0 || index >= selected[side].Length)
                {
                    error = "modern Trade UI selection index is out of range";
                    return false;
                }

                int desired = Math.Min(amount, Math.Max(0, item.Count));
                if (desired <= selected[side][index])
                {
                    return true;
                }
                selected[side][index] = desired;
                changed = true;
                return true;
            }
            catch (Exception exception)
            {
                error = "modern Trade UI selection failed: " + UnwrapMessage(exception);
                return false;
            }
        }

        private static void RefreshModernTradeDisplay(TradeContext context)
        {
            if (context == null || context.Screen == null)
            {
                return;
            }

            try
            {
                SyncTradeLineData(context.Screen);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to synchronize Trade UI row data: " + UnwrapMessage(exception));
            }
            try
            {
                RefreshVisibleTradeLines(context.Screen);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to repaint existing Trade UI rows: " + UnwrapMessage(exception));
            }
            try
            {
                TradeScreenUpdateTotalsMethod?.Invoke(context.Screen, new object[0]);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to update Trade UI totals: " + UnwrapMessage(exception));
            }
        }

        private static void SyncTradeLineData(object screen)
        {
            if (TradeScreenListItemsField == null
                || TradeLineDataObjectField == null
                || TradeLineDataSelectedField == null)
            {
                return;
            }

            IDictionary objectSide = ReadInstanceField<IDictionary>(TradeScreenObjectSideField, screen);
            IDictionary objectIndex = ReadInstanceField<IDictionary>(TradeScreenObjectIndexField, screen);
            int[][] selected = ReadStaticField<int[][]>(TradeScreenNumberSelectedField);
            IEnumerable sides = ReadInstanceValue(TradeScreenListItemsField, screen) as IEnumerable;
            if (objectSide == null || objectIndex == null || selected == null || sides == null)
            {
                return;
            }

            foreach (object sideItemsObject in sides)
            {
                IEnumerable sideItems = sideItemsObject as IEnumerable;
                if (sideItems == null)
                {
                    continue;
                }
                foreach (object data in sideItems)
                {
                    if (data == null)
                    {
                        continue;
                    }
                    GameObject item = TradeLineDataObjectField.GetValue(data) as GameObject;
                    if (item == null || !objectSide.Contains(item) || !objectIndex.Contains(item))
                    {
                        continue;
                    }
                    int side = Convert.ToInt32(objectSide[item]);
                    int index = Convert.ToInt32(objectIndex[item]);
                    if (side >= 0 && side < selected.Length
                        && selected[side] != null
                        && index >= 0 && index < selected[side].Length)
                    {
                        TradeLineDataSelectedField.SetValue(data, selected[side][index]);
                    }
                }
            }
        }

        private static void RefreshVisibleTradeLines(object screen)
        {
            if (TradeScreenScrollersField == null
                || FrameworkScrollerClonesField == null
                || UnityGetComponentMethod == null
                || TradeLineType == null
                || TradeLineContextField == null
                || TradeLineCheckField == null
                || TradeLineHighlightedField == null
                || TradeLineContextDataField == null
                || TradeLineDataObjectField == null
                || TradeLineDataSelectedField == null
                || UiTextSkinSetTextMethod == null)
            {
                return;
            }

            IEnumerable scrollers = ReadInstanceValue(TradeScreenScrollersField, screen) as IEnumerable;
            if (scrollers == null)
            {
                return;
            }
            IDictionary objectSide = ReadInstanceField<IDictionary>(TradeScreenObjectSideField, screen);
            IDictionary objectIndex = ReadInstanceField<IDictionary>(TradeScreenObjectIndexField, screen);
            int[][] selectedAmounts = ReadStaticField<int[][]>(TradeScreenNumberSelectedField);
            foreach (object scroller in scrollers)
            {
                if (scroller == null)
                {
                    continue;
                }
                IEnumerable clones = FrameworkScrollerClonesField.GetValue(scroller) as IEnumerable;
                if (clones == null)
                {
                    continue;
                }
                foreach (object clone in clones)
                {
                    if (clone == null)
                    {
                        continue;
                    }
                    try
                    {
                        object line = UnityGetComponentMethod.Invoke(clone, new object[] { TradeLineType });
                        object lineContext = line == null ? null : TradeLineContextField.GetValue(line);
                        object data = lineContext == null ? null : TradeLineContextDataField.GetValue(lineContext);
                        if (data != null)
                        {
                            int selected = Convert.ToInt32(TradeLineDataSelectedField.GetValue(data));
                            GameObject item = TradeLineDataObjectField.GetValue(data) as GameObject;
                            if (item != null
                                && objectSide != null
                                && objectIndex != null
                                && selectedAmounts != null
                                && objectSide.Contains(item)
                                && objectIndex.Contains(item))
                            {
                                int side = Convert.ToInt32(objectSide[item]);
                                int index = Convert.ToInt32(objectIndex[item]);
                                if (side >= 0 && side < selectedAmounts.Length
                                    && selectedAmounts[side] != null
                                    && index >= 0 && index < selectedAmounts[side].Length)
                                {
                                    selected = selectedAmounts[side][index];
                                    TradeLineDataSelectedField.SetValue(data, selected);
                                }
                            }
                            object check = TradeLineCheckField.GetValue(line);
                            if (check != null)
                            {
                                UiTextSkinSetTextMethod.Invoke(
                                    check,
                                    new object[] { selected > 0 ? "{{W|" + selected + "}}" : string.Empty });
                            }
                            TradeLineHighlightedField.SetValue(line, selected > 0);
                        }
                    }
                    catch (Exception exception)
                    {
                        AutopilotLog.Debug("Could not repaint one existing Trade UI row: " + UnwrapMessage(exception));
                    }
                }
            }
        }

        private static bool IsValidUnprotectedItem(GameObject item, out string reason)
        {
            reason = string.Empty;
            if (item == null)
            {
                reason = "null item";
                return false;
            }
            if (!GameObject.Validate(ref item))
            {
                reason = "invalid item";
                return false;
            }
            if (!item.IsReal)
            {
                reason = "not real";
                return false;
            }
            if (item.IsCreature)
            {
                reason = "creature";
                return false;
            }
            if (item.IsImportant())
            {
                reason = "important";
                return false;
            }
            if (item.HasTagOrProperty("QuestItem"))
            {
                reason = "quest item";
                return false;
            }
            if (item.HasTagOrProperty("Unique"))
            {
                reason = "unique item";
                return false;
            }
            if (item.IsSpecialItem())
            {
                reason = "special item";
                return false;
            }
            return true;
        }

        private static HashSet<string> BuildBlueprintSet(AutopilotSimpleWhitelist whitelist)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (whitelist == null || whitelist.Blueprint == null)
            {
                return result;
            }
            for (int i = 0; i < whitelist.Blueprint.Count; i++)
            {
                string value = whitelist.Blueprint[i] == null ? string.Empty : whitelist.Blueprint[i].Trim();
                if (value.Length > 0)
                {
                    result.Add(value);
                }
            }
            return result;
        }

        private static string NormalizeBlueprint(GameObject item)
        {
            return item == null || string.IsNullOrWhiteSpace(item.Blueprint)
                ? string.Empty
                : item.Blueprint.Trim();
        }

        private static object GetCurrentTradeScreen()
        {
            if (TradeScreenInstanceField == null)
            {
                return null;
            }
            try
            {
                return TradeScreenInstanceField.GetValue(null);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to read current TradeScreen instance: " + exception.Message);
                return null;
            }
        }

        private static GameObject GetTradeEntryObject(TradeEntry entry)
        {
            if (entry == null || TradeEntryObjectField == null)
            {
                return null;
            }
            try
            {
                return TradeEntryObjectField.GetValue(entry) as GameObject;
            }
            catch
            {
                return null;
            }
        }

        private static T ReadStaticField<T>(FieldInfo field) where T : class
        {
            if (field == null)
            {
                return null;
            }
            try
            {
                return field.GetValue(null) as T;
            }
            catch
            {
                return null;
            }
        }

        private static T ReadInstanceField<T>(FieldInfo field, object instance) where T : class
        {
            return ReadInstanceValue(field, instance) as T;
        }

        private static object ReadInstanceValue(FieldInfo field, object instance)
        {
            if (field == null || instance == null)
            {
                return null;
            }
            try
            {
                return field.GetValue(instance);
            }
            catch
            {
                return null;
            }
        }

        private static string UnwrapMessage(Exception exception)
        {
            while (exception is TargetInvocationException && exception.InnerException != null)
            {
                exception = exception.InnerException;
            }
            return exception == null ? "unknown error" : exception.Message;
        }

        private static void AddSkip(AutopilotTradeReport report, GameObject item, string reason)
        {
            if (report == null || report.Skips.Count >= 60)
            {
                return;
            }
            report.Skips.Add((item == null ? "<null>" : AutopilotItemFacts.Describe(item))
                + ": " + reason);
        }
    }
}
