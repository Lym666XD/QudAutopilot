using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotZoneTradeMerchant
    {
        public GameObject Merchant;
        public int Distance;
        public int ItemStacks;
        public int TotalWeight;
        public double TotalValue;
        public string Reason;
    }

    internal sealed class AutopilotZoneTradeItem
    {
        public GameObject Merchant;
        public GameObject Item;
        public int Distance;
        public int Weight;
        public double Value;
    }

    internal sealed class AutopilotZoneTradeReport
    {
        public bool Blocked;
        public string BlockReason;
        public int ObjectsScanned;
        public int CreaturesScanned;
        public int MerchantsFound;
        public int ItemStacks;
        public int SkippedMerchants;
        public int SkippedItems;
        public readonly List<AutopilotZoneTradeMerchant> Merchants = new List<AutopilotZoneTradeMerchant>();
        public readonly List<AutopilotZoneTradeItem> Items = new List<AutopilotZoneTradeItem>();
        public readonly List<AutopilotSkipSample> Skips = new List<AutopilotSkipSample>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                return "found " + MerchantsFound + " merchant(s), " + ItemStacks + " trade item stack(s).";
            }
        }
    }

    internal static class AutopilotZoneTrade
    {
        private enum SortMode
        {
            Merchant,
            Distance,
            Value,
            ValuePerWeight,
            Weight,
            Name
        }

        public static void Show(GameObject actor)
        {
            AutopilotZoneTradeReport report = BuildReport(actor);
            if (report.Blocked || report.Merchants.Count == 0)
            {
                string text = BuildReportText(report, SortMode.Merchant);
                AutopilotLog.Info(text);
                AutopilotReportPopup.Show("Qud Autopilot: Zone Trade", text);
                MessageQueue.AddPlayerMessage("Qud Autopilot zone trade: " + report.Summary + " Details in log.");
                return;
            }

            SortMode mode;
            if (!PickSortMode(out mode))
            {
                return;
            }

            Sort(report, mode);
            string reportText = BuildReportText(report, mode);
            AutopilotLog.Info(reportText);
            AutopilotReportPopup.Show("Qud Autopilot: Zone Trade", reportText);

            int action = Popup.PickOption(
                Title: AutopilotUiText.Title("Zone Trade"),
                Intro: "This is a safe aggregate browser. It opens the original Trade UI for the selected merchant and does not create virtual items.",
                Options: new string[]
                {
                    "Open trade with selected item seller",
                    "Open trade with selected merchant",
                    "Report only",
                    "Cancel"
                });

            if (action == 0)
            {
                OpenSellerForItem(report);
            }
            else if (action == 1)
            {
                OpenSelectedMerchant(report);
            }
            else if (action == 2)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot zone trade report shown.");
            }
        }

        private static AutopilotZoneTradeReport BuildReport(GameObject actor)
        {
            AutopilotZoneTradeReport report = new AutopilotZoneTradeReport();
            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }
            if (actor.CurrentZone == null)
            {
                report.Blocked = true;
                report.BlockReason = "actor has no current zone";
                return report;
            }

            List<GameObject> objects = actor.CurrentZone.GetObjects();
            report.ObjectsScanned = objects.Count;
            HashSet<GameObject> seenMerchants = new HashSet<GameObject>();

            for (int i = 0; i < objects.Count; i++)
            {
                GameObject obj = objects[i];
                string skipReason;
                if (!IsSafeMerchantCandidate(actor, obj, out skipReason))
                {
                    AddSkip(report, obj, skipReason);
                    continue;
                }

                report.CreaturesScanned++;
                if (!seenMerchants.Add(obj))
                {
                    continue;
                }

                Inventory inventory = obj.GetPart<Inventory>();
                // Match the original Trade UI inventory surface. GetObjects filters
                // HiddenInInventory without marking anything Seen.
                List<GameObject> items = inventory.GetObjects();
                List<AutopilotZoneTradeItem> tradeItems = new List<AutopilotZoneTradeItem>();
                for (int j = 0; j < items.Count; j++)
                {
                    GameObject item = items[j];
                    string itemSkip;
                    if (!IsSafeTradeItem(actor, obj, item, out itemSkip))
                    {
                        report.SkippedItems++;
                        AddSkip(report, item, AutopilotItemFacts.GetCleanDisplayName(obj) + ": " + itemSkip);
                        continue;
                    }

                    tradeItems.Add(new AutopilotZoneTradeItem
                    {
                        Merchant = obj,
                        Item = item,
                        Distance = SafeDistance(obj, actor),
                        Weight = item.Weight,
                        Value = item.Value
                    });
                }

                if (tradeItems.Count == 0)
                {
                    report.SkippedMerchants++;
                    AddSkip(report, obj, "merchant has no currently tradable direct inventory items");
                    continue;
                }

                AutopilotZoneTradeMerchant merchant = new AutopilotZoneTradeMerchant
                {
                    Merchant = obj,
                    Distance = SafeDistance(obj, actor),
                    ItemStacks = tradeItems.Count,
                    Reason = MerchantReason(obj)
                };

                for (int j = 0; j < tradeItems.Count; j++)
                {
                    merchant.TotalWeight += tradeItems[j].Weight;
                    merchant.TotalValue += tradeItems[j].Value;
                    report.Items.Add(tradeItems[j]);
                }

                report.Merchants.Add(merchant);
                report.MerchantsFound++;
                report.ItemStacks += tradeItems.Count;
            }

            return report;
        }

        private static bool PickSortMode(out SortMode mode)
        {
            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Zone Trade"),
                Intro: "Sort current-zone merchant inventory.",
                Options: new string[]
                {
                    "Merchant name",
                    "Distance: nearest merchant first",
                    "Value: highest item first",
                    "Value/weight: highest item first",
                    "Weight: heaviest item first",
                    "Item name",
                    "Cancel"
                });

            switch (choice)
            {
                case 0:
                    mode = SortMode.Merchant;
                    return true;
                case 1:
                    mode = SortMode.Distance;
                    return true;
                case 2:
                    mode = SortMode.Value;
                    return true;
                case 3:
                    mode = SortMode.ValuePerWeight;
                    return true;
                case 4:
                    mode = SortMode.Weight;
                    return true;
                case 5:
                    mode = SortMode.Name;
                    return true;
                default:
                    mode = SortMode.Merchant;
                    return false;
            }
        }

        private static void Sort(AutopilotZoneTradeReport report, SortMode mode)
        {
            report.Merchants.Sort((a, b) =>
            {
                int result = mode == SortMode.Distance
                    ? a.Distance.CompareTo(b.Distance)
                    : string.Compare(GetName(a.Merchant), GetName(b.Merchant), StringComparison.OrdinalIgnoreCase);
                return result != 0 ? result : a.Distance.CompareTo(b.Distance);
            });

            report.Items.Sort((a, b) =>
            {
                int result;
                switch (mode)
                {
                    case SortMode.Distance:
                        result = a.Distance.CompareTo(b.Distance);
                        break;
                    case SortMode.Value:
                        result = b.Value.CompareTo(a.Value);
                        break;
                    case SortMode.ValuePerWeight:
                        result = GetValuePerWeight(b).CompareTo(GetValuePerWeight(a));
                        break;
                    case SortMode.Weight:
                        result = b.Weight.CompareTo(a.Weight);
                        break;
                    case SortMode.Name:
                        result = string.Compare(GetName(a.Item), GetName(b.Item), StringComparison.OrdinalIgnoreCase);
                        break;
                    default:
                        result = string.Compare(GetName(a.Merchant), GetName(b.Merchant), StringComparison.OrdinalIgnoreCase);
                        break;
                }

                if (result != 0)
                {
                    return result;
                }
                result = string.Compare(GetName(a.Item), GetName(b.Item), StringComparison.OrdinalIgnoreCase);
                if (result != 0)
                {
                    return result;
                }
                return a.Distance.CompareTo(b.Distance);
            });
        }

        private static string BuildReportText(AutopilotZoneTradeReport report, SortMode mode)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Zone trade aggregate browser");
            builder.AppendLine("Scope: current zone only");
            builder.AppendLine("Mode: safe aggregate report + original Trade UI handoff");
            builder.AppendLine("Sort: " + SortLabel(mode));
            builder.AppendLine("Objects scanned: " + report.ObjectsScanned);
            builder.AppendLine("Creature candidates scanned: " + report.CreaturesScanned);
            builder.AppendLine("Merchants found: " + report.MerchantsFound);
            builder.AppendLine("Trade item stacks: " + report.ItemStacks);
            builder.AppendLine("Skipped merchants: " + report.SkippedMerchants);
            builder.AppendLine("Skipped items: " + report.SkippedItems);
            if (report.Blocked)
            {
                builder.AppendLine("Blocked: " + report.BlockReason);
                return builder.ToString();
            }

            builder.AppendLine();
            builder.AppendLine("Merchant safety filters:");
            builder.AppendLine("- only creatures in current zone");
            builder.AppendLine("- merchant identity requires vanilla IsMerchant");
            builder.AppendLine("- WillTrade and phase matching are current-readiness vetoes, never merchant identity signals");
            builder.AppendLine("- mirrors vanilla melee/on-fire refusal and excludes HiddenInInventory stacks");
            builder.AppendLine("- excludes player, same-party companions, player-owned creatures, slaves/companion parts, hostiles, and non-merchants");
            builder.AppendLine("- only direct merchant inventory items passing TradeUI.ValidForTrade are listed");

            if (report.Merchants.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Merchants:");
                for (int i = 0; i < report.Merchants.Count; i++)
                {
                    AutopilotZoneTradeMerchant merchant = report.Merchants[i];
                    builder.Append(i + 1);
                    builder.Append(". d");
                    builder.Append(merchant.Distance);
                    builder.Append(" ");
                    builder.Append(GetName(merchant.Merchant));
                    builder.Append(" | stacks ");
                    builder.Append(merchant.ItemStacks);
                    builder.Append(" weight ");
                    builder.Append(merchant.TotalWeight);
                    builder.Append(" value ");
                    builder.Append(merchant.TotalValue.ToString("0.###"));
                    builder.Append(" | ");
                    builder.Append(merchant.Reason);
                    builder.Append(" | blueprint ");
                    builder.AppendLine(merchant.Merchant == null ? "<null>" : merchant.Merchant.Blueprint);
                }
            }

            if (report.Items.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Items:");
                int limit = Math.Min(report.Items.Count, 120);
                for (int i = 0; i < limit; i++)
                {
                    builder.Append(i + 1);
                    builder.Append(". ");
                    builder.AppendLine(FormatItem(report.Items[i]));
                }
                if (report.Items.Count > limit)
                {
                    builder.AppendLine("- <" + (report.Items.Count - limit) + " more item stack(s) omitted from popup; full data is in runtime objects only>");
                }
            }

            if (report.Skips.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Skipped samples:");
                for (int i = 0; i < report.Skips.Count; i++)
                {
                    AutopilotSkipSample skip = report.Skips[i];
                    builder.Append("- ");
                    builder.Append(skip.Text);
                    if (skip.Count > 1)
                    {
                        builder.Append(" (x");
                        builder.Append(skip.Count);
                        builder.Append(")");
                    }
                    builder.AppendLine();
                }
            }

            return builder.ToString();
        }

        private static void OpenSellerForItem(AutopilotZoneTradeReport report)
        {
            List<AutopilotZoneTradeItem> valid = ValidItems(report);
            if (valid.Count == 0)
            {
                Popup.Show("Qud Autopilot found no valid zone trade item.");
                return;
            }

            int limit = Math.Min(valid.Count, 200);
            string[] options = new string[limit + 1];
            for (int i = 0; i < limit; i++)
            {
                options[i] = Shorten(FormatItem(valid[i]), 120);
            }
            options[limit] = "Cancel";

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Zone Trade"),
                Intro: "Choose an item. Qud Autopilot will open the original Trade UI with that item's seller.",
                Options: options);

            if (choice < 0 || choice >= limit)
            {
                return;
            }

            OpenTrade(valid[choice].Merchant);
        }

        private static void OpenSelectedMerchant(AutopilotZoneTradeReport report)
        {
            List<GameObject> merchants = new List<GameObject>();
            for (int i = 0; i < report.Merchants.Count; i++)
            {
                GameObject merchant = report.Merchants[i].Merchant;
                if (IsStillValidMerchant(merchant))
                {
                    merchants.Add(merchant);
                }
            }

            if (merchants.Count == 0)
            {
                Popup.Show("Qud Autopilot found no valid zone trade merchant.");
                return;
            }

            GameObject selected = Popup.PickGameObject(
                Title: AutopilotUiText.Title("Zone Trade"),
                Objects: merchants,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: false,
                ShortDisplayNames: true);

            if (selected == null)
            {
                return;
            }

            OpenTrade(selected);
        }

        private static void OpenTrade(GameObject merchant)
        {
            if (!IsStillValidMerchant(merchant))
            {
                Popup.Show("Qud Autopilot selected merchant is no longer a valid trade target.");
                return;
            }

            AutopilotLog.Info("Zone trade opening original TradeUI with " + AutopilotItemFacts.Describe(merchant));
            TradeUI.ShowTradeScreen(merchant, 1f, TradeUI.TradeScreenMode.Trade);
        }

        private static List<AutopilotZoneTradeItem> ValidItems(AutopilotZoneTradeReport report)
        {
            List<AutopilotZoneTradeItem> valid = new List<AutopilotZoneTradeItem>();
            if (report == null)
            {
                return valid;
            }

            for (int i = 0; i < report.Items.Count; i++)
            {
                AutopilotZoneTradeItem item = report.Items[i];
                if (item != null && IsStillValidMerchant(item.Merchant) && IsStillValidTradeItem(item.Merchant, item.Item))
                {
                    valid.Add(item);
                }
            }
            return valid;
        }

        private static bool IsSafeMerchantCandidate(GameObject actor, GameObject merchant, out string reason)
        {
            reason = string.Empty;
            if (merchant == null)
            {
                reason = "null object";
                return false;
            }

            GameObject candidate = merchant;
            if (!GameObject.Validate(ref candidate))
            {
                reason = "invalid object";
                return false;
            }
            if (candidate == actor || candidate.IsPlayer())
            {
                reason = "player";
                return false;
            }
            if (!candidate.IsCreature)
            {
                reason = "not a creature";
                return false;
            }
            if (candidate.CurrentZone == null || actor.CurrentZone == null || candidate.CurrentZone != actor.CurrentZone)
            {
                reason = "not in actor current zone";
                return false;
            }
            if (!SafePhaseMatches(candidate, actor))
            {
                reason = "phase mismatch";
                return false;
            }
            if (SafeInSameParty(candidate, actor) || candidate.PartyLeader == actor)
            {
                reason = "same party or player-led companion";
                return false;
            }
            if (SafeOwnedByPlayer(candidate))
            {
                reason = "player-owned creature";
                return false;
            }
            if (candidate.HasPart("Companion") || candidate.HasPart("DomesticatedSlave") || candidate.HasPart("SlaveMask"))
            {
                reason = "companion/slave part";
                return false;
            }
            if (SafeHostile(candidate, actor))
            {
                reason = "hostile to player";
                return false;
            }
            if (!AutopilotImportantTargetSignals.IsMerchantIdentity(candidate))
            {
                reason = "not a vanilla merchant identity";
                return false;
            }
            if (!SafeWillTrade(candidate))
            {
                reason = "merchant is not currently willing/able to trade";
                return false;
            }
            if (!SafeTradeUiReady(candidate, out reason))
            {
                return false;
            }

            Inventory inventory = candidate.GetPart<Inventory>();
            if (inventory == null || inventory.GetObjects().Count == 0)
            {
                reason = "no direct inventory";
                return false;
            }

            return true;
        }

        private static bool IsSafeTradeItem(GameObject actor, GameObject merchant, GameObject item, out string reason)
        {
            reason = string.Empty;
            if (item == null)
            {
                reason = "null item";
                return false;
            }

            GameObject candidate = item;
            if (!GameObject.Validate(ref candidate))
            {
                reason = "invalid item";
                return false;
            }
            if (candidate.InInventory != merchant)
            {
                reason = "not in merchant direct inventory";
                return false;
            }
            if (candidate.IsCreature)
            {
                reason = "creature item";
                return false;
            }
            if (!SafeValidForTrade(candidate, merchant, actor))
            {
                reason = "TradeUI.ValidForTrade rejected item";
                return false;
            }

            return true;
        }

        private static bool IsStillValidMerchant(GameObject merchant)
        {
            if (merchant == null)
            {
                return false;
            }
            GameObject candidate = merchant;
            if (!GameObject.Validate(ref candidate))
            {
                return false;
            }
            GameObject player = The.Player;
            string reason;
            return player != null && IsSafeMerchantCandidate(player, candidate, out reason);
        }

        private static bool IsStillValidTradeItem(GameObject merchant, GameObject item)
        {
            GameObject player = The.Player;
            string reason;
            return player != null && IsSafeTradeItem(player, merchant, item, out reason);
        }

        private static bool SafeWillTrade(GameObject obj)
        {
            try
            {
                return obj != null && obj.WillTrade();
            }
            catch
            {
                return false;
            }
        }

        private static bool SafeTradeUiReady(GameObject merchant, out string reason)
        {
            reason = string.Empty;
            try
            {
                if (merchant != null
                    && merchant.Brain != null
                    && merchant.IsEngagedInMelee())
                {
                    reason = "merchant is engaged in melee";
                    return false;
                }
                if (merchant != null
                    && merchant.Brain != null
                    && merchant.IsAflame())
                {
                    reason = "merchant is on fire";
                    return false;
                }
                return merchant != null;
            }
            catch
            {
                reason = "merchant readiness could not be verified";
                return false;
            }
        }

        private static bool SafePhaseMatches(GameObject merchant, GameObject actor)
        {
            try
            {
                return merchant != null && actor != null && merchant.PhaseMatches(actor);
            }
            catch
            {
                return false;
            }
        }

        private static bool SafeValidForTrade(GameObject item, GameObject merchant, GameObject actor)
        {
            try
            {
                return AutopilotTradePromptFilter.IsValidForTradeInTradeMode(
                    item,
                    merchant,
                    actor,
                    1f,
                    CanAcceptObjectEvent.Relevant(actor));
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Zone trade ValidForTrade failed for " + AutopilotItemFacts.Describe(item) + ": " + exception.Message);
                return false;
            }
        }

        private static bool SafeHostile(GameObject merchant, GameObject actor)
        {
            try
            {
                return merchant != null && actor != null && merchant.IsHostileTowards(actor);
            }
            catch
            {
                return true;
            }
        }

        private static bool SafeInSameParty(GameObject merchant, GameObject actor)
        {
            try
            {
                return merchant != null && actor != null && merchant.InSamePartyAs(actor);
            }
            catch
            {
                return true;
            }
        }

        private static bool SafeOwnedByPlayer(GameObject merchant)
        {
            try
            {
                return merchant != null && merchant.OwnedByPlayer;
            }
            catch
            {
                return true;
            }
        }

        private static int SafeDistance(GameObject a, GameObject b)
        {
            try
            {
                return a == null || b == null ? int.MaxValue : a.DistanceTo(b);
            }
            catch
            {
                return int.MaxValue;
            }
        }

        private static string MerchantReason(GameObject merchant)
        {
            List<string> reasons = new List<string>();
            if (AutopilotImportantTargetSignals.IsRestocker(merchant))
            {
                reasons.Add("GenericInventoryRestocker");
            }
            if (reasons.Count == 0)
            {
                reasons.Add("vanilla IsMerchant");
            }
            if (SafeWillTrade(merchant))
            {
                reasons.Add("WillTrade ready");
            }
            return string.Join(", ", reasons.ToArray());
        }

        private static string FormatItem(AutopilotZoneTradeItem item)
        {
            return "d" + item.Distance
                + " v" + item.Value.ToString("0.###")
                + " w" + item.Weight
                + " v/w " + GetValuePerWeight(item).ToString("0.###")
                + " | " + GetName(item.Item)
                + " | seller " + GetName(item.Merchant);
        }

        private static double GetValuePerWeight(AutopilotZoneTradeItem item)
        {
            if (item == null)
            {
                return 0;
            }
            return item.Weight <= 0 ? item.Value : item.Value / item.Weight;
        }

        private static string GetName(GameObject obj)
        {
            return obj == null ? "<null>" : AutopilotItemFacts.GetCleanDisplayName(obj);
        }

        private static string SortLabel(SortMode mode)
        {
            switch (mode)
            {
                case SortMode.Distance:
                    return "distance asc";
                case SortMode.Value:
                    return "item value desc";
                case SortMode.ValuePerWeight:
                    return "item value/weight desc";
                case SortMode.Weight:
                    return "item weight desc";
                case SortMode.Name:
                    return "item name asc";
                default:
                    return "merchant name asc";
            }
        }

        private static string Shorten(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            {
                return value;
            }
            if (maxLength <= 3)
            {
                return value.Substring(0, maxLength);
            }
            return value.Substring(0, maxLength - 3) + "...";
        }

        private static void AddSkip(AutopilotZoneTradeReport report, GameObject obj, string reason)
        {
            if (string.IsNullOrEmpty(reason) || reason == "not a creature")
            {
                return;
            }

            string blueprint = obj == null ? "<null>" : obj.Blueprint ?? "<unknown>";
            string key = blueprint + "\n" + reason;
            for (int i = 0; i < report.Skips.Count; i++)
            {
                if (report.Skips[i].Key == key)
                {
                    report.Skips[i].Count++;
                    return;
                }
            }

            if (report.Skips.Count >= 32)
            {
                return;
            }

            string label = obj == null ? "<null>" : AutopilotItemFacts.Describe(obj);
            report.Skips.Add(new AutopilotSkipSample
            {
                Key = key,
                Text = label + ": " + reason,
                Count = 1
            });
        }
    }
}
