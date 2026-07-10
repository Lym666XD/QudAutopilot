using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotBlueprintPanel
    {
        private static readonly MethodInfo GetParameterStringsMethod =
            typeof(GamePartBlueprint).GetMethod("GetParameterStrings", Type.EmptyTypes);

        public static void Show(GameObject actor)
        {
            GameObject target = PickTarget(actor);
            if (target == null)
            {
                return;
            }

            Show(actor, target);
        }

        public static void Show(GameObject actor, GameObject target)
        {
            if (target == null)
            {
                Popup.Show("Qud Autopilot found no object to inspect.");
                return;
            }

            string report = Build(target);
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Blueprint Panel", report);
        }

        private static GameObject PickTarget(GameObject actor)
        {
            List<GameObject> objects = new List<GameObject>();
            HashSet<string> seen = new HashSet<string>();
            AddObject(objects, seen, actor);

            if (actor != null)
            {
                List<GameObject> inventory = actor.GetInventoryDirectAndEquipment();
                for (int i = 0; i < inventory.Count; i++)
                {
                    AddObject(objects, seen, inventory[i]);
                }

                Cell cell = actor.CurrentCell;
                if (cell != null)
                {
                    List<GameObject> local = cell.GetObjects();
                    for (int i = 0; i < local.Count; i++)
                    {
                        AddObject(objects, seen, local[i]);
                    }
                }
            }

            if (objects.Count == 0)
            {
                Popup.Show("Qud Autopilot found no object to inspect.");
                return null;
            }

            return Popup.PickGameObject(
                Title: "Qud Autopilot Blueprint Panel",
                Objects: objects,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: true,
                ShortDisplayNames: true);
        }

        private static void AddObject(List<GameObject> objects, HashSet<string> seen, GameObject item)
        {
            if (item == null)
            {
                return;
            }
            string key = item.ID ?? item.Blueprint + ":" + objects.Count;
            if (seen.Add(key))
            {
                objects.Add(item);
            }
        }

        private static string Build(GameObject item)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Blueprint panel");
            builder.AppendLine("Object: " + AutopilotItemFacts.GetCleanDisplayName(item));
            builder.AppendLine("Blueprint: " + item.Blueprint);
            builder.AppendLine("Runtime summary: " + AutopilotItemFacts.Describe(item));
            builder.AppendLine("Inventory category: " + SafeGetInventoryCategory(item));
            builder.AppendLine("Count: " + item.Count);
            builder.AppendLine("Equipped: " + (item.Equipped == null ? "no" : AutopilotItemFacts.GetCleanDisplayName(item.Equipped)));
            builder.AppendLine("Implanted: " + (item.Implantee == null ? "no" : AutopilotItemFacts.GetCleanDisplayName(item.Implantee)));
            builder.AppendLine("Important: " + item.IsImportant());
            builder.AppendLine("Understood: " + SafeUnderstood(item));
            builder.AppendLine();

            AppendEnhancedItemInfo(builder, item);
            AppendRuntimeDetails(builder, item);
            AppendBlueprintDetails(builder, item);
            return builder.ToString();
        }

        private static void AppendEnhancedItemInfo(StringBuilder builder, GameObject item)
        {
            builder.AppendLine("Enhanced item info:");

            bool wrote = false;
            wrote = AppendBlueprintStatHints(builder, item) || wrote;
            wrote = AppendRuntimePartHints(builder, item) || wrote;

            if (!wrote)
            {
                builder.AppendLine("- <no weapon, ammo, charge, or use details detected>");
            }

            builder.AppendLine();
        }

        private static bool AppendBlueprintStatHints(StringBuilder builder, GameObject item)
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

            if (blueprint == null || blueprint.Stats == null || blueprint.Stats.Count == 0)
            {
                return false;
            }

            List<string> keys = new List<string>(blueprint.Stats.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            bool wrote = false;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (!IsEnhancedInfoKey(key))
                {
                    continue;
                }

                Statistic stat = blueprint.Stats[key];
                builder.AppendLine("- stat " + key + "=" + (stat == null ? "<null>" : stat.ValueOrSValue));
                wrote = true;
            }

            return wrote;
        }

        private static bool AppendRuntimePartHints(StringBuilder builder, GameObject item)
        {
            if (item.PartsList == null || item.PartsList.Count == 0)
            {
                return false;
            }

            string[] names =
            {
                "PV",
                "Penetration",
                "PenBonus",
                "BasePenetration",
                "Damage",
                "BaseDamage",
                "MaxRange",
                "RangeIncrement",
                "AmmoPerAction",
                "ShotsPerAction",
                "WeaponAccuracy",
                "AmmoPart",
                "MaxAmmo",
                "Ammo",
                "ProjectileObject",
                "Projectile",
                "SlotType",
                "SlottedType",
                "Cell",
                "Charge",
                "MaxCharge",
                "ChargeUse",
                "ChargeUsed",
                "ChargePerUse",
                "EnergyUse",
                "UseCharge",
                "Uses",
                "MaxUses"
            };

            string[] methodNames =
            {
                "GetCharge",
                "GetChargePercentage",
                "ChargeStatus"
            };

            bool wrote = false;
            for (int i = 0; i < item.PartsList.Count; i++)
            {
                object part = item.PartsList[i];
                if (part == null || !IsInterestingRuntimePart(part))
                {
                    continue;
                }

                List<string> values = new List<string>();
                AppendReflectedValues(values, part, names);
                AppendReflectedMethodValues(values, part, methodNames);
                if (values.Count == 0)
                {
                    continue;
                }

                values.Sort(StringComparer.OrdinalIgnoreCase);
                builder.Append("- part ");
                builder.Append(item.PartsList[i].Name);
                builder.Append(": ");
                builder.AppendLine(string.Join(", ", values.ToArray()));
                wrote = true;
            }

            return wrote;
        }

        private static bool IsEnhancedInfoKey(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            return key.IndexOf("damage", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("range", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("ammo", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("charge", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("energy", StringComparison.OrdinalIgnoreCase) >= 0
                || key.IndexOf("use", StringComparison.OrdinalIgnoreCase) >= 0
                || key.Equals("PV", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Penetration", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInterestingRuntimePart(object part)
        {
            string name = SafePartName(part);
            return name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Ammo", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("EnergyCell", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Charge", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Magazine", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Melee", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Missile", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Use", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string SafePartName(object part)
        {
            try
            {
                IPart gamePart = part as IPart;
                if (gamePart != null)
                {
                    return gamePart.Name ?? string.Empty;
                }
            }
            catch
            {
            }

            return part == null ? string.Empty : part.GetType().Name;
        }

        private static void AppendReflectedValues(List<string> values, object instance, string[] names)
        {
            Type type = instance.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                if (TryReadProperty(type, instance, name, flags, values))
                {
                    continue;
                }
                TryReadField(type, instance, name, flags, values);
            }
        }

        private static bool TryReadProperty(Type type, object instance, string name, BindingFlags flags, List<string> values)
        {
            try
            {
                PropertyInfo property = type.GetProperty(name, flags);
                if (property == null || property.GetIndexParameters().Length != 0)
                {
                    return false;
                }

                object value = property.GetValue(instance, null);
                AddReflectedValue(values, name, value);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryReadField(Type type, object instance, string name, BindingFlags flags, List<string> values)
        {
            try
            {
                FieldInfo field = type.GetField(name, flags);
                if (field == null)
                {
                    return false;
                }

                object value = field.GetValue(instance);
                AddReflectedValue(values, name, value);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void AppendReflectedMethodValues(List<string> values, object instance, string[] names)
        {
            Type type = instance.GetType();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    MethodInfo method = type.GetMethod(names[i], flags, null, Type.EmptyTypes, null);
                    if (method == null)
                    {
                        continue;
                    }

                    object value = method.Invoke(instance, null);
                    AddReflectedValue(values, names[i] + "()", value);
                }
                catch
                {
                }
            }
        }

        private static void AddReflectedValue(List<string> values, string name, object value)
        {
            if (value == null)
            {
                return;
            }

            GameObject obj = value as GameObject;
            if (obj != null)
            {
                values.Add(name + "=" + AutopilotItemFacts.GetCleanDisplayName(obj));
                return;
            }

            string text = Convert.ToString(value);
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            values.Add(name + "=" + text);
        }

        private static void AppendRuntimeDetails(StringBuilder builder, GameObject item)
        {
            builder.AppendLine("Runtime parts:");
            if (item.PartsList == null || item.PartsList.Count == 0)
            {
                builder.AppendLine("- <none>");
            }
            else
            {
                int count = Math.Min(item.PartsList.Count, 80);
                for (int i = 0; i < count; i++)
                {
                    builder.AppendLine("- " + item.PartsList[i].Name);
                }
                if (item.PartsList.Count > count)
                {
                    builder.AppendLine("- ... " + (item.PartsList.Count - count) + " more");
                }
            }
            builder.AppendLine();

            TinkerItem tinker = item.GetPart<TinkerItem>();
            if (tinker != null)
            {
                builder.AppendLine("Tinker:");
                builder.AppendLine("- bits: " + (tinker.Bits ?? string.Empty));
                builder.AppendLine();
            }

            LiquidVolume liquid = item.LiquidVolume;
            if (liquid != null)
            {
                builder.AppendLine("Liquid:");
                builder.AppendLine("- volume: " + liquid.Volume + "/" + liquid.MaxVolume);
                builder.AppendLine("- primary: " + SafeLiquidId(liquid));
                builder.AppendLine("- pure: " + SafeBool(() => liquid.IsPureLiquid()));
                builder.AppendLine("- mixed: " + SafeBool(() => liquid.IsMixed()));
                builder.AppendLine("- sealed: " + SafeBool(() => liquid.EffectivelySealed()));
                builder.AppendLine("- weight/dram: " + SafeDouble(() => liquid.GetLiquidWeightPerDram()));
                builder.AppendLine();
            }

            MagazineAmmoLoader loader = item.GetPart<MagazineAmmoLoader>();
            if (loader != null)
            {
                builder.AppendLine("Ammo loader:");
                builder.AppendLine("- ammo part: " + loader.AmmoPart);
                builder.AppendLine("- max ammo: " + loader.MaxAmmo);
                builder.AppendLine("- current ammo: " + (loader.Ammo == null ? "<none>" : AutopilotItemFacts.Describe(loader.Ammo)));
                builder.AppendLine("- projectile: " + loader.ProjectileObject);
                builder.AppendLine();
            }

            MissileWeapon missile = item.GetPart<MissileWeapon>();
            if (missile != null)
            {
                builder.AppendLine("Missile weapon:");
                builder.AppendLine("- max range: " + missile.MaxRange);
                builder.AppendLine("- range increment: " + missile.RangeIncrement);
                builder.AppendLine("- ammo per action: " + missile.AmmoPerAction);
                builder.AppendLine("- shots per action: " + missile.ShotsPerAction);
                builder.AppendLine("- accuracy: " + missile.WeaponAccuracy);
                builder.AppendLine();
            }

            EnergyCellSocket socket = item.GetPart<EnergyCellSocket>();
            if (socket != null)
            {
                builder.AppendLine("Energy cell socket:");
                builder.AppendLine("- slot type: " + socket.SlotType);
                builder.AppendLine("- slotted type: " + socket.SlottedType);
                builder.AppendLine("- cell: " + (socket.Cell == null ? "<none>" : AutopilotItemFacts.Describe(socket.Cell)));
                builder.AppendLine();
            }

            LiquidFueledEnergyCell fueled = item.GetPart<LiquidFueledEnergyCell>();
            if (fueled != null)
            {
                builder.AppendLine("Liquid fueled cell:");
                builder.AppendLine("- liquid: " + fueled.Liquid);
                builder.AppendLine("- charge: " + SafeInt(() => fueled.GetCharge()));
                builder.AppendLine("- charge percent: " + SafeInt(() => fueled.GetChargePercentage()));
                builder.AppendLine("- charge status: " + SafeString(() => fueled.ChargeStatus()));
                builder.AppendLine();
            }
        }

        private static void AppendBlueprintDetails(StringBuilder builder, GameObject item)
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
                builder.AppendLine("Blueprint data unavailable.");
                return;
            }

            builder.AppendLine("Blueprint:");
            builder.AppendLine("- name: " + blueprint.Name);
            builder.AppendLine("- inherits: " + (blueprint.Inherits ?? string.Empty));
            builder.AppendLine("- tier: " + blueprint.Tier);
            builder.AppendLine("- tech tier: " + blueprint.TechTier);
            builder.AppendLine("- display: " + blueprint.CachedDisplayNameStripped);
            builder.AppendLine("- lineage: " + BuildLineage(blueprint));
            builder.AppendLine();

            AppendDictionary(builder, "Tags", blueprint.Tags, 80);
            AppendDictionary(builder, "Properties", blueprint.Props, 80);
            AppendIntDictionary(builder, "Int properties", blueprint.IntProps, 80);
            AppendStats(builder, blueprint);
            AppendBlueprintParts(builder, blueprint);
            AppendBlueprintXml(builder, blueprint);
        }

        private static string BuildLineage(GameObjectBlueprint blueprint)
        {
            List<string> chain = new List<string>();
            GameObjectBlueprint current = blueprint;
            for (int i = 0; i < 24 && current != null; i++)
            {
                chain.Add(current.Name);
                if (string.IsNullOrEmpty(current.Inherits))
                {
                    break;
                }
                current = GameObjectFactory.Factory.GetBlueprintIfExists(current.Inherits);
            }
            return string.Join(" <- ", chain.ToArray());
        }

        private static void AppendDictionary(StringBuilder builder, string title, Dictionary<string, string> values, int limit)
        {
            builder.AppendLine(title + ":");
            if (values == null || values.Count == 0)
            {
                builder.AppendLine("- <none>");
                builder.AppendLine();
                return;
            }

            List<string> keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            int count = Math.Min(keys.Count, limit);
            for (int i = 0; i < count; i++)
            {
                string key = keys[i];
                builder.AppendLine("- " + key + "=" + values[key]);
            }
            if (keys.Count > count)
            {
                builder.AppendLine("- ... " + (keys.Count - count) + " more");
            }
            builder.AppendLine();
        }

        private static void AppendIntDictionary(StringBuilder builder, string title, Dictionary<string, int> values, int limit)
        {
            builder.AppendLine(title + ":");
            if (values == null || values.Count == 0)
            {
                builder.AppendLine("- <none>");
                builder.AppendLine();
                return;
            }

            List<string> keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            int count = Math.Min(keys.Count, limit);
            for (int i = 0; i < count; i++)
            {
                string key = keys[i];
                builder.AppendLine("- " + key + "=" + values[key]);
            }
            if (keys.Count > count)
            {
                builder.AppendLine("- ... " + (keys.Count - count) + " more");
            }
            builder.AppendLine();
        }

        private static void AppendStats(StringBuilder builder, GameObjectBlueprint blueprint)
        {
            builder.AppendLine("Stats:");
            if (blueprint.Stats == null || blueprint.Stats.Count == 0)
            {
                builder.AppendLine("- <none>");
                builder.AppendLine();
                return;
            }

            List<string> keys = new List<string>(blueprint.Stats.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < keys.Count && i < 80; i++)
            {
                Statistic stat = blueprint.Stats[keys[i]];
                builder.AppendLine("- " + keys[i] + "=" + (stat == null ? "<null>" : stat.ValueOrSValue));
            }
            if (keys.Count > 80)
            {
                builder.AppendLine("- ... " + (keys.Count - 80) + " more");
            }
            builder.AppendLine();
        }

        private static void AppendBlueprintParts(StringBuilder builder, GameObjectBlueprint blueprint)
        {
            builder.AppendLine("Blueprint parts:");
            if (blueprint.Parts == null || blueprint.Parts.Count == 0)
            {
                builder.AppendLine("- <none>");
                builder.AppendLine();
                return;
            }

            List<string> keys = new List<string>(blueprint.Parts.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            int count = Math.Min(keys.Count, 100);
            for (int i = 0; i < count; i++)
            {
                string key = keys[i];
                GamePartBlueprint part = blueprint.Parts[key];
                builder.Append("- ");
                builder.Append(key);
                AppendPartParameters(builder, part);
                builder.AppendLine();
            }
            if (keys.Count > count)
            {
                builder.AppendLine("- ... " + (keys.Count - count) + " more");
            }
            builder.AppendLine();
        }

        private static void AppendPartParameters(StringBuilder builder, GamePartBlueprint part)
        {
            List<string> values = GetPartParameterStrings(part);
            if (values.Count == 0)
            {
                return;
            }

            values.Sort(StringComparer.OrdinalIgnoreCase);
            builder.Append(" {");
            int count = Math.Min(values.Count, 8);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }
                builder.Append(values[i]);
            }
            if (values.Count > count)
            {
                builder.Append(", ...");
            }
            builder.Append("}");
        }

        private static List<string> GetPartParameterStrings(GamePartBlueprint part)
        {
            List<string> values = new List<string>();
            if (part == null || GetParameterStringsMethod == null)
            {
                return values;
            }

            try
            {
                object raw = GetParameterStringsMethod.Invoke(part, null);
                IEnumerable enumerable = raw as IEnumerable;
                if (enumerable == null)
                {
                    return values;
                }

                foreach (object entry in enumerable)
                {
                    string text = FormatParameterEntry(entry);
                    if (!string.IsNullOrEmpty(text))
                    {
                        values.Add(text);
                    }
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not read blueprint part parameters for " + part.Name + ": " + exception.Message);
            }

            return values;
        }

        private static string FormatParameterEntry(object entry)
        {
            if (entry == null)
            {
                return string.Empty;
            }

            string text = entry as string;
            if (text != null)
            {
                return text;
            }

            try
            {
                PropertyInfo keyProperty = entry.GetType().GetProperty("Key");
                PropertyInfo valueProperty = entry.GetType().GetProperty("Value");
                if (keyProperty != null && valueProperty != null)
                {
                    object key = keyProperty.GetValue(entry, null);
                    object value = valueProperty.GetValue(entry, null);
                    return Convert.ToString(key) + "=" + Convert.ToString(value);
                }
            }
            catch
            {
            }

            return entry.ToString();
        }

        private static void AppendBlueprintXml(StringBuilder builder, GameObjectBlueprint blueprint)
        {
            builder.AppendLine("Merged blueprint XML excerpt:");
            try
            {
                string xml = blueprint.BlueprintXML() ?? string.Empty;
                if (xml.Length > 5000)
                {
                    xml = xml.Substring(0, 5000) + "\n... truncated";
                }
                builder.AppendLine(xml);
            }
            catch (Exception exception)
            {
                builder.AppendLine("<unavailable: " + exception.Message + ">");
            }
        }

        private static string SafeGetInventoryCategory(GameObject item)
        {
            try
            {
                return item.GetInventoryCategory() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool SafeUnderstood(GameObject item)
        {
            try
            {
                return item.Understood();
            }
            catch
            {
                return false;
            }
        }

        private static string SafeLiquidId(LiquidVolume liquid)
        {
            try
            {
                return liquid.GetPrimaryLiquidID() ?? liquid.Primary ?? string.Empty;
            }
            catch
            {
                return liquid.Primary ?? string.Empty;
            }
        }

        private static bool SafeBool(Func<bool> getter)
        {
            try
            {
                return getter();
            }
            catch
            {
                return false;
            }
        }

        private static int SafeInt(Func<int> getter)
        {
            try
            {
                return getter();
            }
            catch
            {
                return 0;
            }
        }

        private static double SafeDouble(Func<double> getter)
        {
            try
            {
                return getter();
            }
            catch
            {
                return 0;
            }
        }

        private static string SafeString(Func<string> getter)
        {
            try
            {
                return getter() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
