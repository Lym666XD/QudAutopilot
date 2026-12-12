using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotFootprintReport
    {
        public int ObjectsScanned;
        public int Findings;
        public readonly List<string> Lines = new List<string>();

        public string Summary
        {
            get
            {
                if (Findings == 0)
                {
                    return "No QudAutopilot save-state footprint found in scanned objects.";
                }
                return Findings + " QudAutopilot footprint finding(s).";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Footprint audit");
            builder.AppendLine("Objects scanned: " + ObjectsScanned);
            builder.AppendLine("Findings: " + Findings);
            for (int i = 0; i < Lines.Count; i++)
            {
                builder.AppendLine("- " + Lines[i]);
            }
            return builder.ToString();
        }
    }

    internal static class AutopilotFootprintAudit
    {
        public static AutopilotFootprintReport Run(GameObject actor)
        {
            AutopilotFootprintReport report = new AutopilotFootprintReport();
            HashSet<GameObject> scanned = new HashSet<GameObject>();

            ScanGameSystems(report);

            if (actor != null)
            {
                ScanObject(actor, "player", report, scanned);

                List<GameObject> inventory = actor.GetInventoryDirectAndEquipment();
                for (int i = 0; i < inventory.Count; i++)
                {
                    ScanObject(inventory[i], "player inventory/equipment", report, scanned);
                }

                Cell cell = actor.CurrentCell;
                if (cell != null && cell.ParentZone != null)
                {
                    List<GameObject> objects = cell.ParentZone.GetObjects();
                    for (int i = 0; i < objects.Count; i++)
                    {
                        ScanObject(objects[i], "current zone", report, scanned);
                    }
                }
            }

            return report;
        }

        private static void ScanGameSystems(AutopilotFootprintReport report)
        {
            if (The.Game == null || The.Game.Systems == null)
            {
                return;
            }

            for (int i = 0; i < The.Game.Systems.Count; i++)
            {
                IGameSystem system = The.Game.Systems[i];
                if (system == null)
                {
                    continue;
                }

                if (IsAutopilotType(system.GetType()))
                {
                    AddFinding(report, "game system: " + system.GetType().FullName);
                }
            }
        }

        private static void ScanObject(GameObject obj, string location, AutopilotFootprintReport report, HashSet<GameObject> scanned)
        {
            if (obj == null || scanned.Contains(obj))
            {
                return;
            }

            scanned.Add(obj);
            report.ObjectsScanned++;

            string label = location + " object " + obj.Blueprint;

            if (obj.PartsList != null)
            {
                for (int i = 0; i < obj.PartsList.Count; i++)
                {
                    IPart part = obj.PartsList[i];
                    if (part != null && IsAutopilotType(part.GetType()))
                    {
                        AddFinding(report, label + " has part " + part.GetType().FullName);
                    }
                }
            }

            if (obj._Effects != null)
            {
                for (int i = 0; i < obj._Effects.Count; i++)
                {
                    Effect effect = obj._Effects[i];
                    if (effect != null && IsAutopilotType(effect.GetType()))
                    {
                        AddFinding(report, label + " has effect " + effect.GetType().FullName);
                    }
                }
            }

            ScanProperties(obj.IntProperty, label + " int property", report);
            ScanProperties(obj.Property, label + " string property", report);
        }

        // Dictionary<string, T> up to 2.0.211, StringMap<T> from 2.0.213 (Diaspora); both enumerate as pairs.
        private static void ScanProperties<T>(IEnumerable<KeyValuePair<string, T>> properties, string label, AutopilotFootprintReport report)
        {
            if (properties == null)
            {
                return;
            }

            foreach (KeyValuePair<string, T> property in properties)
            {
                if (IsAutopilotText(property.Key) || IsAutopilotText(property.Value == null ? null : property.Value.ToString()))
                {
                    AddFinding(report, label + ": " + property.Key);
                }
            }
        }

        private static bool IsAutopilotType(Type type)
        {
            return type != null && IsAutopilotText(type.FullName);
        }

        private static bool IsAutopilotText(string text)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf("QudAutopilot", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void AddFinding(AutopilotFootprintReport report, string line)
        {
            report.Findings++;
            if (report.Lines.Count < 80)
            {
                report.Lines.Add(line);
            }
        }
    }
}
