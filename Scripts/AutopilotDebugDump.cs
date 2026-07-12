using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using XRL;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotDebugDump
    {
        private static readonly FieldInfo TradeUIObjectsField = AccessTools.Field(typeof(TradeUI), "Objects");
        private static readonly FieldInfo TradeUITraderField = AccessTools.Field(typeof(TradeUI), "_Trader");
        private static readonly FieldInfo TradeEntryObjectField = AccessTools.Field(typeof(TradeEntry), "GO");
        private static readonly Type TradeScreenType = AccessTools.TypeByName("Qud.UI.TradeScreen");
        private static readonly FieldInfo TradeScreenTraderField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "Trader");
        private static readonly FieldInfo TradeScreenInstanceField = TradeScreenType == null || TradeScreenType.BaseType == null ? null : AccessTools.Field(TradeScreenType.BaseType, "instance");
        private static readonly FieldInfo TradeScreenTradeEntriesField = TradeScreenType == null ? null : AccessTools.Field(TradeScreenType, "tradeEntries");

        public static void Show(GameObject actor)
        {
            if (actor == null)
            {
                actor = The.Player;
            }

            string report = Build(actor);
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Debug Dump", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot debug dump written to log.");
        }

        private static string Build(GameObject actor)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Qud Autopilot debug dump");
            builder.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            builder.AppendLine("Profile: " + AutopilotProfile.ActiveName);
            builder.AppendLine();

            AppendActor(builder, actor);
            AppendCurrentCell(builder, actor);
            AppendInventory(builder, actor);
            AppendTrade(builder);
            return builder.ToString();
        }

        private static void AppendActor(StringBuilder builder, GameObject actor)
        {
            builder.AppendLine("Actor:");
            if (actor == null)
            {
                builder.AppendLine("- <null>");
                builder.AppendLine();
                return;
            }

            builder.AppendLine("- " + FormatObject(actor));
            builder.AppendLine("- cell: " + FormatCell(actor.CurrentCell));
            builder.AppendLine("- zone: " + (actor.CurrentZone == null ? "<none>" : actor.CurrentZone.ZoneID));
            builder.AppendLine("- inventory count: " + SafeInventoryCount(actor));
            builder.AppendLine();
        }

        private static void AppendCurrentCell(StringBuilder builder, GameObject actor)
        {
            builder.AppendLine("Current cell objects:");
            if (actor?.CurrentCell == null)
            {
                builder.AppendLine("- <no current cell>");
                builder.AppendLine();
                return;
            }

            List<GameObject> objects = actor.CurrentCell.GetObjects();
            AppendObjectList(builder, objects, 80);
            builder.AppendLine();
        }

        private static void AppendInventory(StringBuilder builder, GameObject actor)
        {
            builder.AppendLine("Inventory and equipment:");
            if (actor == null)
            {
                builder.AppendLine("- <no actor>");
                builder.AppendLine();
                return;
            }

            List<GameObject> items = actor.GetInventoryDirectAndEquipment();
            AppendObjectList(builder, items, 120);
            builder.AppendLine();
        }

        private static void AppendTrade(StringBuilder builder)
        {
            builder.AppendLine("Trade UI:");
            GameObject trader = ReadStaticField<GameObject>(TradeUITraderField) ?? ReadStaticField<GameObject>(TradeScreenTraderField);
            object screen = GetCurrentTradeScreen();
            List<TradeEntry>[] entries = ReadStaticField<List<TradeEntry>[]>(TradeUIObjectsField);
            if (entries == null)
            {
                entries = ReadInstanceField<List<TradeEntry>[]>(TradeScreenTradeEntriesField, screen);
            }

            if (trader == null && entries == null)
            {
                builder.AppendLine("- <no active trade UI detected>");
                builder.AppendLine();
                return;
            }

            builder.AppendLine("- trader: " + (trader == null ? "<unknown>" : FormatObject(trader)));
            builder.AppendLine("- modern screen: " + (screen == null ? "no" : screen.GetType().FullName));
            if (entries == null)
            {
                builder.AppendLine("- entries unavailable");
                builder.AppendLine();
                return;
            }

            for (int side = 0; side < entries.Length; side++)
            {
                List<TradeEntry> sideEntries = entries[side];
                int count = sideEntries == null ? 0 : sideEntries.Count;
                builder.AppendLine("- side " + side + ": " + count + " entr" + (count == 1 ? "y" : "ies"));
                if (sideEntries == null)
                {
                    continue;
                }

                int limit = Math.Min(sideEntries.Count, 30);
                for (int i = 0; i < limit; i++)
                {
                    GameObject item = GetTradeEntryObject(sideEntries[i]);
                    builder.AppendLine("  " + (i + 1) + ". " + (item == null ? "<null object>" : FormatObject(item)));
                }
                if (sideEntries.Count > limit)
                {
                    builder.AppendLine("  ... " + (sideEntries.Count - limit) + " more");
                }
            }
            builder.AppendLine();
        }

        private static void AppendObjectList(StringBuilder builder, List<GameObject> objects, int limit)
        {
            if (objects == null || objects.Count == 0)
            {
                builder.AppendLine("- <none>");
                return;
            }

            int count = Math.Min(objects.Count, limit);
            for (int i = 0; i < count; i++)
            {
                builder.AppendLine("- " + FormatObject(objects[i]));
            }
            if (objects.Count > count)
            {
                builder.AppendLine("- ... " + (objects.Count - count) + " more");
            }
        }

        private static string FormatObject(GameObject item)
        {
            if (item == null)
            {
                return "<null object>";
            }

            StringBuilder builder = new StringBuilder();
            builder.Append(AutopilotItemFacts.Describe(item));
            builder.Append(" id=");
            builder.Append(AutopilotObjectIdentity.GetExistingId(item) ?? "<none>");
            builder.Append(" cell=");
            builder.Append(FormatCell(item.CurrentCell));
            if (item.InInventory != null)
            {
                builder.Append(" inInventory=");
                builder.Append(AutopilotItemFacts.GetCleanDisplayName(item.InInventory));
            }
            if (item.Equipped != null)
            {
                builder.Append(" equippedBy=");
                builder.Append(AutopilotItemFacts.GetCleanDisplayName(item.Equipped));
            }
            if (!item.Owner.IsNullOrEmpty())
            {
                builder.Append(" owner=");
                builder.Append(item.Owner);
            }
            builder.Append(" ");
            builder.Append(FormatBlueprint(item));
            return builder.ToString();
        }

        private static string FormatBlueprint(GameObject item)
        {
            GameObjectBlueprint blueprint = null;
            try
            {
                blueprint = item.GetBlueprint() ?? GameObjectFactory.Factory.GetBlueprintIfExists(item.Blueprint);
            }
            catch
            {
                blueprint = null;
            }

            if (blueprint == null)
            {
                return "blueprint=<unavailable>";
            }

            StringBuilder builder = new StringBuilder();
            builder.Append("blueprintInfo={name=");
            builder.Append(blueprint.Name);
            builder.Append(", inherits=");
            builder.Append(blueprint.Inherits ?? string.Empty);
            builder.Append(", tier=");
            builder.Append(blueprint.Tier);
            builder.Append(", techTier=");
            builder.Append(blueprint.TechTier);
            builder.Append(", tags=");
            builder.Append(SampleKeys(blueprint.Tags, 8));
            builder.Append(", props=");
            builder.Append(SampleKeys(blueprint.Props, 8));
            builder.Append(", parts=");
            builder.Append(SampleKeys(blueprint.Parts, 10));
            builder.Append("}");
            return builder.ToString();
        }

        private static string SampleKeys<T>(Dictionary<string, T> values, int limit)
        {
            if (values == null || values.Count == 0)
            {
                return "[]";
            }

            List<string> keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            StringBuilder builder = new StringBuilder();
            builder.Append("[");
            int count = Math.Min(keys.Count, limit);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    builder.Append(",");
                }
                builder.Append(keys[i]);
            }
            if (keys.Count > count)
            {
                builder.Append(",...");
            }
            builder.Append("]");
            return builder.ToString();
        }

        private static string FormatCell(Cell cell)
        {
            if (cell == null)
            {
                return "<none>";
            }
            return cell.X + "," + cell.Y;
        }

        private static int SafeInventoryCount(GameObject actor)
        {
            try
            {
                Inventory inventory = actor.GetPart<Inventory>();
                return inventory == null ? 0 : inventory.GetObjectsDirect().Count;
            }
            catch
            {
                return 0;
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
                AutopilotLog.Debug("Debug dump could not read TradeScreen instance: " + exception.Message);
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
            catch (Exception exception)
            {
                AutopilotLog.Debug("Debug dump could not read field " + field.Name + ": " + exception.Message);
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
                AutopilotLog.Debug("Debug dump could not read field " + field.Name + ": " + exception.Message);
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
    }
}
