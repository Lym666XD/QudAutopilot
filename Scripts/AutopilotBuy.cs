using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    internal sealed class AutopilotBuyCandidate
    {
        public GameObject Item;
        public AutopilotItemRule Rule;
        public string Reason;
    }

    internal sealed class AutopilotBuyReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int RulesLoaded;
        public int ItemsScanned;
        public int Matched;
        public int Selected;
        public int FailedToSelect;
        public int TotalWeight;
        public double TotalValue;
        public int ReserveWaterDrams;
        public string CarryLimit;
        public string TraderName;
        public string TradeScreenKind;
        public int SelectionTotalBefore = -1;
        public int SelectionTotalAfter = -1;
        public int TradeUiBackendSelections;
        public int ModernBackendSelections;
        public int TradeScreenRefreshes;
        public readonly List<AutopilotBuyCandidate> Candidates = new List<AutopilotBuyCandidate>();
        public readonly List<string> Skips = new List<string>();
        public readonly List<string> Diagnostics = new List<string>();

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
                    return "selected " + Selected + " of " + Matched + " matched merchant item stack(s). Offer not confirmed.";
                }
                return "matched " + Matched + " merchant item stack(s), weight " + TotalWeight + ", base value " + TotalValue + ".";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Buy " + (Executed ? "run" : "preview"));
            builder.AppendLine("Rules loaded: " + RulesLoaded);
            builder.AppendLine("Items scanned: " + ItemsScanned);
            builder.AppendLine("Matched: " + Matched);
            builder.AppendLine("Selected in trade UI: " + Selected);
            builder.AppendLine("Failed to select: " + FailedToSelect);
            builder.AppendLine("Total weight: " + TotalWeight);
            builder.AppendLine("Total base value: " + TotalValue);
            builder.AppendLine("Reserve water drams setting: " + ReserveWaterDrams + " (reported only; final trade confirmation remains manual)");
            builder.AppendLine("Carry limit: " + (string.IsNullOrEmpty(CarryLimit) ? "<unknown>" : CarryLimit));
            builder.AppendLine("Trader: " + (string.IsNullOrEmpty(TraderName) ? "<unknown>" : TraderName));
            builder.AppendLine("Trade screen: " + (string.IsNullOrEmpty(TradeScreenKind) ? "<unknown>" : TradeScreenKind));
            if (Executed)
            {
                builder.AppendLine("Selection total before: " + SelectionTotalBefore);
                builder.AppendLine("Selection total after: " + SelectionTotalAfter);
                builder.AppendLine("Selection total delta: " + (SelectionTotalBefore < 0 || SelectionTotalAfter < 0 ? 0 : SelectionTotalAfter - SelectionTotalBefore));
                builder.AppendLine("Legacy TradeUI selections: " + TradeUiBackendSelections);
                builder.AppendLine("Modern TradeScreen selections: " + ModernBackendSelections);
                builder.AppendLine("TradeScreen refresh attempts: " + TradeScreenRefreshes);
            }
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Candidates.Count > 0)
            {
                builder.AppendLine("Candidates:");
                for (int i = 0; i < Candidates.Count; i++)
                {
                    AutopilotBuyCandidate candidate = Candidates[i];
                    builder.AppendLine("- " + AutopilotItemFacts.Describe(candidate.Item) + " via " + candidate.Rule.Id + " (" + candidate.Reason + ")");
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

            if (Diagnostics.Count > 0)
            {
                builder.AppendLine("Diagnostics:");
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    builder.AppendLine("- " + Diagnostics[i]);
                }
            }

            return builder.ToString();
        }
    }

    internal static class AutopilotBuy
    {
        private sealed class TradeContext
        {
            public GameObject Trader;
            public List<TradeEntry>[] Objects;
        }

        private static readonly FieldInfo TradeUIObjectsField = AccessTools.Field(typeof(TradeUI), "Objects");
        private static readonly FieldInfo TradeUITraderField = AccessTools.Field(typeof(TradeUI), "_Trader");
        private static readonly MethodInfo TradeUISetNumberSelectedMethod = AccessTools.Method(typeof(TradeUI), "SetNumberSelected", new Type[] { typeof(GameObject), typeof(int) });
        private static readonly FieldInfo TradeEntryObjectField = AccessTools.Field(typeof(TradeEntry), "GO");
        private static readonly Type TradeScreenType = AccessTools.TypeByName("Qud.UI.TradeScreen");
        private static readonly FieldInfo TradeScreenTraderField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "Trader");
        private static readonly FieldInfo TradeScreenNumberSelectedField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "NumberSelected");
        private static readonly FieldInfo TradeScreenInstanceField = TradeScreenType == null || TradeScreenType.BaseType == null ? null : AccessTools.Field(TradeScreenType.BaseType, "instance");
        private static readonly FieldInfo TradeScreenTradeEntriesField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "tradeEntries");
        private static readonly FieldInfo TradeScreenObjectSideField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "ObjectSide");
        private static readonly FieldInfo TradeScreenObjectIndexField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "ObjectIndex");
        private static readonly MethodInfo TradeScreenUpdateTotalsMethod = TradeScreenType == null ? null : AccessTools.Method(TradeScreenType, "UpdateTotals");
        private static readonly MethodInfo TradeScreenUpdateViewMethod = TradeScreenType == null ? null : AccessTools.Method(TradeScreenType, "UpdateViewFromData");

        public static AutopilotBuyReport Preview(GameObject actor)
        {
            return BuildReport(actor, execute: false);
        }

        public static AutopilotBuyReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true);
        }

        private static AutopilotBuyReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotBuyReport report = new AutopilotBuyReport
            {
                Executed = execute
            };

            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }

            AutopilotAutomationSettingsFile validatedSettings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out validatedSettings, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings safe-paused: " + settingsError;
                return report;
            }

            TradeContext tradeContext;
            string tradeBlockReason;
            if (!TryGetTradeContext(out tradeContext, out tradeBlockReason))
            {
                report.Blocked = true;
                report.BlockReason = tradeBlockReason;
                return report;
            }
            CaptureTradeContext(report, tradeContext, before: true);

            AutopilotTradeAutomationSettings settings = validatedSettings.Trade;
            report.ReserveWaterDrams = settings.ReserveWaterDrams;
            report.CarryLimit = AutopilotCarryLimits.Describe(actor, settings.BuyOverweightAllowance);

            AutopilotLoadedRuleFile loadedRules;
            string rulesError;
            if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.BuyRulesFile, out loadedRules, out rulesError))
            {
                report.Blocked = true;
                report.BlockReason = "buy rules safe-paused: " + rulesError;
                return report;
            }
            List<AutopilotItemRule> rules = loadedRules.GetRules("buy", false);
            AutopilotAutomationSettings.AppendBuyRules(rules, validatedSettings.Trade);
            report.RulesLoaded = rules.Count;
            if (rules.Count == 0)
            {
                report.Blocked = true;
                report.BlockReason = "no enabled buy rules";
                return report;
            }

            List<GameObject> merchantItems = GetMerchantTradeItems(tradeContext);
            report.ItemsScanned = merchantItems.Count;
            int plannedWeight = 0;

            for (int i = 0; i < merchantItems.Count; i++)
            {
                GameObject item = merchantItems[i];
                string skipReason;
                if (!IsSafeBuyCandidate(actor, tradeContext.Trader, item, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                AutopilotItemRule matchedRule;
                string matchReason;
                if (!TryMatch(item, rules, out matchedRule, out matchReason))
                {
                    continue;
                }

                string weightReason;
                if (!AutopilotCarryLimits.CanAddWeight(actor, item.Weight, settings.BuyOverweightAllowance, plannedWeight, out weightReason))
                {
                    AddSkip(report, item, weightReason);
                    continue;
                }
                plannedWeight += Math.Max(0, item.Weight);

                report.Matched++;
                report.TotalWeight += item.Weight;
                report.TotalValue += item.Value;
                report.Candidates.Add(new AutopilotBuyCandidate
                {
                    Item = item,
                    Rule = matchedRule,
                    Reason = matchReason
                });

                if (execute)
                {
                    ApplyTradeSelection(report, item);
                }
            }

            if (execute)
            {
                CaptureTradeContext(report, tradeContext, before: false);
            }

            AddDiagnostic(report, "Reserve water is currently reported for manual confirmation; Qud Autopilot does not confirm the trade or force a water balance.");
            return report;
        }

        private static List<GameObject> GetMerchantTradeItems(TradeContext context)
        {
            List<GameObject> result = new List<GameObject>();
            HashSet<GameObject> seen = new HashSet<GameObject>();
            if (context == null || context.Objects == null)
            {
                return result;
            }

            for (int side = 0; side < context.Objects.Length; side++)
            {
                List<TradeEntry> list = context.Objects[side];
                if (list == null)
                {
                    continue;
                }

                for (int i = 0; i < list.Count; i++)
                {
                    GameObject item = GetTradeEntryObject(list[i]);
                    if (item != null && item.InInventory == context.Trader && seen.Add(item))
                    {
                        result.Add(item);
                    }
                }
            }

            return result;
        }

        private static bool TryGetTradeContext(out TradeContext context, out string blockReason)
        {
            context = null;
            blockReason = string.Empty;

            GameObject trader = GetCurrentTrader();
            if (trader == null)
            {
                blockReason = "no active trade UI";
                return false;
            }

            List<TradeEntry>[] objects = GetCurrentTradeObjects();
            if (objects == null || objects.Length == 0)
            {
                blockReason = "active trade UI item lists are unavailable";
                return false;
            }

            if (TradeUISetNumberSelectedMethod == null)
            {
                blockReason = "TradeUI.SetNumberSelected is unavailable";
                return false;
            }

            context = new TradeContext
            {
                Trader = trader,
                Objects = objects
            };
            return true;
        }

        private static void CaptureTradeContext(AutopilotBuyReport report, TradeContext context, bool before)
        {
            if (report == null || context == null)
            {
                return;
            }

            if (before)
            {
                report.TraderName = context.Trader == null ? "<unknown>" : AutopilotItemFacts.GetCleanDisplayName(context.Trader);
                object screen = GetCurrentTradeScreen();
                report.TradeScreenKind = screen == null ? "legacy/static TradeUI" : screen.GetType().FullName;
                report.SelectionTotalBefore = ReadSelectionTotal();
            }
            else
            {
                report.SelectionTotalAfter = ReadSelectionTotal();
            }
        }

        private static int ReadSelectionTotal()
        {
            int[][] selected = ReadStaticField<int[][]>(TradeScreenNumberSelectedField);
            if (selected == null)
            {
                return -1;
            }

            int total = 0;
            for (int side = 0; side < selected.Length; side++)
            {
                if (selected[side] == null)
                {
                    continue;
                }
                for (int i = 0; i < selected[side].Length; i++)
                {
                    if (selected[side][i] > 0)
                    {
                        total += selected[side][i];
                    }
                }
            }
            return total;
        }

        private static GameObject GetCurrentTrader()
        {
            GameObject trader = ReadStaticField<GameObject>(TradeUITraderField);
            if (trader != null)
            {
                return trader;
            }

            return ReadStaticField<GameObject>(TradeScreenTraderField);
        }

        private static List<TradeEntry>[] GetCurrentTradeObjects()
        {
            List<TradeEntry>[] objects = ReadStaticField<List<TradeEntry>[]>(TradeUIObjectsField);
            if (objects != null)
            {
                return objects;
            }

            object screen = GetCurrentTradeScreen();
            return ReadInstanceField<List<TradeEntry>[]>(TradeScreenTradeEntriesField, screen);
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
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to read trade UI field " + field.Name + ": " + exception.Message);
                return null;
            }
        }

        private static T ReadInstanceField<T>(FieldInfo field, object instance) where T : class
        {
            if (field == null || instance == null)
            {
                return null;
            }

            try
            {
                return field.GetValue(instance) as T;
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to read trade screen field " + field.Name + ": " + exception.Message);
                return null;
            }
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

        private static void ApplyTradeSelection(AutopilotBuyReport report, GameObject item)
        {
            try
            {
                int amount = Math.Max(1, item.Count);
                bool legacySelected = TrySelectWithTradeUI(item, amount);
                if (legacySelected)
                {
                    report.TradeUiBackendSelections++;
                }
                bool modernSelected = TrySelectWithModernTradeScreen(report, item, amount);
                if (modernSelected)
                {
                    report.ModernBackendSelections++;
                }
                bool selected = modernSelected || legacySelected;
                if (!selected)
                {
                    throw new InvalidOperationException("no trade selection backend accepted the item");
                }
                report.Selected++;
                AddDiagnostic(report, "Selected buy candidate " + AutopilotItemFacts.GetCleanDisplayName(item)
                    + " x" + amount
                    + " using " + BackendLabel(legacySelected, modernSelected) + ".");
            }
            catch (Exception exception)
            {
                report.FailedToSelect++;
                AddSkip(report, item, "failed to select in trade UI: " + exception.Message);
                AutopilotLog.Error("Failed to select buy candidate in TradeUI: " + AutopilotItemFacts.Describe(item), exception);
            }
        }

        private static string BackendLabel(bool legacySelected, bool modernSelected)
        {
            if (legacySelected && modernSelected)
            {
                return "TradeUI+TradeScreen";
            }
            if (modernSelected)
            {
                return "TradeScreen";
            }
            if (legacySelected)
            {
                return "TradeUI";
            }
            return "none";
        }

        private static bool TrySelectWithTradeUI(GameObject item, int amount)
        {
            try
            {
                TradeUISetNumberSelectedMethod.Invoke(null, new object[] { item, amount });
                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("TradeUI.SetNumberSelected failed for buy candidate " + AutopilotItemFacts.Describe(item) + ": " + exception.Message);
                return false;
            }
        }

        private static bool TrySelectWithModernTradeScreen(AutopilotBuyReport report, GameObject item, int amount)
        {
            object screen = GetCurrentTradeScreen();
            if (screen == null)
            {
                return false;
            }

            try
            {
                IDictionary objectSide = ReadInstanceField<IDictionary>(TradeScreenObjectSideField, screen);
                IDictionary objectIndex = ReadInstanceField<IDictionary>(TradeScreenObjectIndexField, screen);
                int[][] selected = ReadStaticField<int[][]>(TradeScreenNumberSelectedField);
                if (objectSide == null || objectIndex == null || selected == null)
                {
                    return false;
                }
                if (!objectSide.Contains(item) || !objectIndex.Contains(item))
                {
                    return false;
                }

                int side = Convert.ToInt32(objectSide[item]);
                int index = Convert.ToInt32(objectIndex[item]);
                if (side < 0 || side >= selected.Length || selected[side] == null || index < 0 || index >= selected[side].Length)
                {
                    return false;
                }

                selected[side][index] = amount;
                if (InvokeTradeScreenRefresh(screen))
                {
                    report.TradeScreenRefreshes++;
                }
                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Modern TradeScreen selection failed for buy candidate " + AutopilotItemFacts.Describe(item) + ": " + exception.Message);
                return false;
            }
        }

        private static bool InvokeTradeScreenRefresh(object screen)
        {
            bool invoked = false;
            try
            {
                if (TradeScreenUpdateTotalsMethod != null)
                {
                    TradeScreenUpdateTotalsMethod.Invoke(screen, new object[0]);
                    invoked = true;
                }
                if (TradeScreenUpdateViewMethod != null)
                {
                    TradeScreenUpdateViewMethod.Invoke(screen, new object[0]);
                    invoked = true;
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("TradeScreen refresh failed after buy selection: " + exception.Message);
            }
            return invoked;
        }

        private static GameObject GetTradeEntryObject(TradeEntry entry)
        {
            if (TradeEntryObjectField == null)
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

        private static bool TryMatch(GameObject item, List<AutopilotItemRule> rules, out AutopilotItemRule matchedRule, out string reason)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i].Matches(item, out reason))
                {
                    matchedRule = rules[i];
                    return true;
                }
            }

            matchedRule = null;
            reason = "no rule matched";
            return false;
        }

        private static bool IsSafeBuyCandidate(GameObject actor, GameObject trader, GameObject item, out string reason)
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
            if (item == actor)
            {
                reason = "actor";
                return false;
            }
            if (item.InInventory != trader)
            {
                reason = "not in trader direct inventory";
                return false;
            }
            if (item.IsCreature)
            {
                reason = "creature";
                return false;
            }
            if (item.IsImportant() || item.HasTagOrProperty("QuestItem"))
            {
                reason = "important/quest";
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

        private static void AddSkip(AutopilotBuyReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 60)
            {
                return;
            }

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(label + ": " + reason);
        }

        private static void AddDiagnostic(AutopilotBuyReport report, string line)
        {
            if (report == null || report.Diagnostics.Count >= 80 || string.IsNullOrEmpty(line))
            {
                return;
            }

            report.Diagnostics.Add(line);
        }
    }
}
