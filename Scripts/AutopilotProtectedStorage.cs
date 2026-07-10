using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotProtectedStorageState
    {
        public int Version { get; set; } = 1;
        public string CreatedBy { get; set; } = "Qud Autopilot";
        public List<AutopilotProtectedStorageRecord> Records { get; set; } = new List<AutopilotProtectedStorageRecord>();
    }

    internal sealed class AutopilotProtectedStorageRecord
    {
        public string Key { get; set; }
        public string ZoneId { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public string ObjectId { get; set; }
        public string Blueprint { get; set; }
        public string DisplayName { get; set; }
        public string ProfileName { get; set; }
        public string Source { get; set; }
        public string LastSeenLocal { get; set; }
    }

    internal static class AutopilotProtectedStorage
    {
        private const int MaxRecords = 300;
        private static DateTime _timestamp = DateTime.MinValue;
        private static AutopilotProtectedStorageState _cachedState;

        public static void Manage(GameObject actor)
        {
            string[] options =
            {
                "Protect nearby storage containers",
                "Show protected storage list",
                "Prune missing records in current zone",
                "Clear all protected storage records",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: "Qud Autopilot Protected Storage",
                Intro: "Protected storage is saved in external JSON and only affects Qud Autopilot pickup filters.",
                Options: options);

            switch (choice)
            {
                case 0:
                    ProtectNearby(actor, "manual");
                    break;
                case 1:
                    ShowList();
                    break;
                case 2:
                    PruneMissingInCurrentZone(actor);
                    break;
                case 3:
                    ClearAll();
                    break;
            }
        }

        public static void RecordOpenCommand(GameObject actor, GameObject targetObject, Cell targetCell, string command)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsProtectedStorage || !AutopilotOption.IsAutoRecordProtectedStorage || actor == null || !actor.IsPlayer())
            {
                return;
            }

            try
            {
                List<GameObject> containers = new List<GameObject>();
                HashSet<string> seen = new HashSet<string>();
                AddIfStorageContainer(containers, seen, targetObject);
                AddContainersFromCell(containers, seen, targetCell);

                if (containers.Count == 0 && (command.EqualsNoCase("CmdOpen") || command.EqualsNoCase("CmdGetFrom")))
                {
                    AddNearbyStorageContainers(actor, containers, seen);
                }

                if (containers.Count == 0)
                {
                    return;
                }

                int added = RecordContainers(containers, "command:" + command, showMessage: false);
                if (added > 0)
                {
                    AutopilotLog.Debug("Recorded " + added + " protected storage container(s) from " + command + ".");
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Protected storage auto-record failed: " + exception.Message);
            }
        }

        public static bool ShouldSkipPickup(GameObject item, out string reason)
        {
            reason = string.Empty;
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsProtectedStorage || item == null || item.CurrentCell == null || item.CurrentZone == null)
            {
                return false;
            }

            AutopilotProtectedStorageState state = Load();
            if (state == null || state.Records == null || state.Records.Count == 0)
            {
                return false;
            }

            int radius = Math.Max(0, AutopilotOption.ProtectedStorageRadius);
            for (int i = 0; i < state.Records.Count; i++)
            {
                AutopilotProtectedStorageRecord record = state.Records[i];
                if (!MatchesZone(record, item.CurrentZone.ZoneID))
                {
                    continue;
                }

                int distance = Math.Max(Math.Abs(item.CurrentCell.X - record.X), Math.Abs(item.CurrentCell.Y - record.Y));
                bool sameProtectedObject = IsSameProtectedObject(item, record);
                if (!sameProtectedObject && distance > radius)
                {
                    continue;
                }

                if (!RecordStillPresent(record, item.CurrentZone))
                {
                    continue;
                }

                reason = sameProtectedObject
                    ? "protected storage container " + DescribeRecord(record)
                    : "near protected storage " + DescribeRecord(record) + " (d" + distance + ")";
                return true;
            }

            return false;
        }

        private static void ProtectNearby(GameObject actor, string source)
        {
            if (actor == null || actor.CurrentCell == null)
            {
                Popup.Show("Qud Autopilot cannot protect storage without a valid player cell.");
                return;
            }

            List<GameObject> containers = new List<GameObject>();
            HashSet<string> seen = new HashSet<string>();
            AddNearbyStorageContainers(actor, containers, seen);

            if (containers.Count == 0)
            {
                Popup.Show("Qud Autopilot found no storage containers on your cell or adjacent cells.");
                return;
            }

            int added = RecordContainers(containers, source, showMessage: true);
            string report = BuildListReport(Load());
            AutopilotLog.Info("Protected storage updated.\n" + report);
            AutopilotReportPopup.Show("Qud Autopilot: Protected Storage", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot protected " + added + " nearby storage container(s).");
        }

        private static void ShowList()
        {
            string report = BuildListReport(Load());
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Protected Storage", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot protected storage list shown. Details in log.");
        }

        private static void PruneMissingInCurrentZone(GameObject actor)
        {
            if (actor == null || actor.CurrentZone == null)
            {
                Popup.Show("Qud Autopilot cannot prune protected storage without a current zone.");
                return;
            }

            AutopilotProtectedStorageState state = Load();
            int before = state.Records.Count;
            for (int i = state.Records.Count - 1; i >= 0; i--)
            {
                AutopilotProtectedStorageRecord record = state.Records[i];
                if (MatchesZone(record, actor.CurrentZone.ZoneID) && !RecordStillPresent(record, actor.CurrentZone))
                {
                    state.Records.RemoveAt(i);
                }
            }

            int removed = before - state.Records.Count;
            Write(state);
            AutopilotLog.Info("Protected storage prune removed " + removed + " current-zone record(s).");
            MessageQueue.AddPlayerMessage("Qud Autopilot pruned " + removed + " missing protected storage record(s).");
        }

        private static void ClearAll()
        {
            int choice = Popup.PickOption(
                Title: "Qud Autopilot Protected Storage",
                Intro: "Clear every protected storage record from external JSON?",
                Options: new string[] { "No", "Yes, clear all" });

            if (choice != 1)
            {
                return;
            }

            AutopilotProtectedStorageState state = Load();
            int count = state.Records.Count;
            state.Records.Clear();
            Write(state);
            AutopilotLog.Info("Protected storage cleared " + count + " record(s).");
            MessageQueue.AddPlayerMessage("Qud Autopilot cleared " + count + " protected storage record(s).");
        }

        private static int RecordContainers(List<GameObject> containers, string source, bool showMessage)
        {
            AutopilotProtectedStorageState state = Load();
            int changed = 0;
            for (int i = 0; i < containers.Count; i++)
            {
                GameObject container = containers[i];
                if (!IsStorageContainer(container) || container.CurrentCell == null || container.CurrentZone == null)
                {
                    continue;
                }

                AutopilotProtectedStorageRecord record = BuildRecord(container, source);
                int existing = FindRecordIndex(state, record.Key);
                if (existing >= 0)
                {
                    state.Records[existing] = record;
                }
                else
                {
                    state.Records.Add(record);
                }
                changed++;
            }

            TrimOldRecords(state);
            Write(state);

            if (showMessage && changed > 0)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot recorded protected storage in external JSON.");
            }

            return changed;
        }

        private static AutopilotProtectedStorageRecord BuildRecord(GameObject container, string source)
        {
            Cell cell = container.CurrentCell;
            string zoneId = container.CurrentZone == null ? string.Empty : container.CurrentZone.ZoneID;
            string objectId = container.ID ?? string.Empty;
            string blueprint = container.Blueprint ?? string.Empty;
            string key = BuildKey(zoneId, cell.X, cell.Y, objectId, blueprint);

            return new AutopilotProtectedStorageRecord
            {
                Key = key,
                ZoneId = zoneId,
                X = cell.X,
                Y = cell.Y,
                ObjectId = objectId,
                Blueprint = blueprint,
                DisplayName = AutopilotItemFacts.GetCleanDisplayName(container),
                ProfileName = AutopilotProfile.ActiveName,
                Source = source,
                LastSeenLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };
        }

        private static string BuildKey(string zoneId, int x, int y, string objectId, string blueprint)
        {
            if (!string.IsNullOrEmpty(objectId))
            {
                return zoneId + ":" + objectId;
            }
            return zoneId + ":" + x + ":" + y + ":" + blueprint;
        }

        private static int FindRecordIndex(AutopilotProtectedStorageState state, string key)
        {
            for (int i = 0; i < state.Records.Count; i++)
            {
                if (string.Equals(state.Records[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static void TrimOldRecords(AutopilotProtectedStorageState state)
        {
            if (state.Records.Count <= MaxRecords)
            {
                return;
            }

            state.Records.Sort((a, b) => string.Compare(b.LastSeenLocal, a.LastSeenLocal, StringComparison.OrdinalIgnoreCase));
            while (state.Records.Count > MaxRecords)
            {
                state.Records.RemoveAt(state.Records.Count - 1);
            }
        }

        private static void AddNearbyStorageContainers(GameObject actor, List<GameObject> containers, HashSet<string> seen)
        {
            Cell cell = actor.CurrentCell;
            if (cell == null)
            {
                return;
            }

            cell.ForeachLocalAdjacentCellAndSelf(delegate(Cell localCell)
            {
                AddContainersFromCell(containers, seen, localCell);
            });
        }

        private static void AddContainersFromCell(List<GameObject> containers, HashSet<string> seen, Cell cell)
        {
            if (cell == null)
            {
                return;
            }

            List<GameObject> objects = cell.GetObjects();
            for (int i = 0; i < objects.Count; i++)
            {
                AddIfStorageContainer(containers, seen, objects[i]);
            }
        }

        private static void AddIfStorageContainer(List<GameObject> containers, HashSet<string> seen, GameObject obj)
        {
            if (!IsStorageContainer(obj))
            {
                return;
            }

            string key = obj.ID ?? obj.Blueprint + ":" + obj.CurrentCell?.X + ":" + obj.CurrentCell?.Y;
            if (seen.Add(key))
            {
                containers.Add(obj);
            }
        }

        private static bool IsStorageContainer(GameObject obj)
        {
            if (obj == null || obj.CurrentCell == null || obj.IsCreature || obj.IsPlayer())
            {
                return false;
            }

            if (obj.GetPart<Inventory>() == null)
            {
                return false;
            }

            return true;
        }

        private static bool IsSameProtectedObject(GameObject item, AutopilotProtectedStorageRecord record)
        {
            if (item == null || record == null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(record.ObjectId) && string.Equals(item.ID, record.ObjectId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return item.CurrentCell != null
                && item.CurrentCell.X == record.X
                && item.CurrentCell.Y == record.Y
                && string.Equals(item.Blueprint, record.Blueprint, StringComparison.OrdinalIgnoreCase)
                && IsStorageContainer(item);
        }

        private static bool RecordStillPresent(AutopilotProtectedStorageRecord record, Zone zone)
        {
            if (record == null || zone == null)
            {
                return false;
            }

            List<GameObject> objects = zone.GetObjects();
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject obj = objects[i];
                if (!IsStorageContainer(obj) || obj.CurrentCell == null)
                {
                    continue;
                }

                if (obj.CurrentCell.X != record.X || obj.CurrentCell.Y != record.Y)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(record.ObjectId) && string.Equals(obj.ID, record.ObjectId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(obj.Blueprint, record.Blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesZone(AutopilotProtectedStorageRecord record, string zoneId)
        {
            return record != null
                && !string.IsNullOrEmpty(record.ZoneId)
                && string.Equals(record.ZoneId, zoneId, StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildListReport(AutopilotProtectedStorageState state)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Protected storage");
            builder.AppendLine("File: " + AutopilotPaths.ProtectedStorageFile);
            builder.AppendLine("Enabled: " + AutopilotOption.IsProtectedStorage);
            builder.AppendLine("Auto-record open/get-from: " + AutopilotOption.IsAutoRecordProtectedStorage);
            builder.AppendLine("Protected cell radius: " + AutopilotOption.ProtectedStorageRadius);
            builder.AppendLine("Records: " + (state == null || state.Records == null ? 0 : state.Records.Count));
            builder.AppendLine();

            if (state == null || state.Records == null || state.Records.Count == 0)
            {
                builder.AppendLine("- <none>");
                return builder.ToString();
            }

            for (int i = 0; i < state.Records.Count; i++)
            {
                AutopilotProtectedStorageRecord record = state.Records[i];
                builder.AppendLine("- " + DescribeRecord(record)
                    + " source=" + record.Source
                    + " profile=" + record.ProfileName
                    + " seen=" + record.LastSeenLocal);
            }

            return builder.ToString();
        }

        private static string DescribeRecord(AutopilotProtectedStorageRecord record)
        {
            if (record == null)
            {
                return "<null>";
            }

            return (record.DisplayName ?? record.Blueprint ?? "<storage>")
                + " [zone=" + record.ZoneId
                + ", cell=" + record.X + "," + record.Y
                + ", blueprint=" + record.Blueprint
                + "]";
        }

        private static AutopilotProtectedStorageState Load()
        {
            try
            {
                AutopilotPaths.EnsureDirectories();
                if (!File.Exists(AutopilotPaths.ProtectedStorageFile))
                {
                    Write(new AutopilotProtectedStorageState());
                }

                DateTime timestamp = File.GetLastWriteTimeUtc(AutopilotPaths.ProtectedStorageFile);
                if (_cachedState != null && timestamp == _timestamp)
                {
                    return _cachedState;
                }

                AutopilotProtectedStorageState state = JsonConvert.DeserializeObject<AutopilotProtectedStorageState>(File.ReadAllText(AutopilotPaths.ProtectedStorageFile));
                if (state == null)
                {
                    state = new AutopilotProtectedStorageState();
                }
                if (state.Records == null)
                {
                    state.Records = new List<AutopilotProtectedStorageRecord>();
                }

                _cachedState = state;
                _timestamp = timestamp;
                return state;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not load protected storage state: " + exception.Message);
                return new AutopilotProtectedStorageState();
            }
        }

        private static void Write(AutopilotProtectedStorageState state)
        {
            AutopilotPaths.EnsureDirectories();
            File.WriteAllText(AutopilotPaths.ProtectedStorageFile, JsonConvert.SerializeObject(state, Formatting.Indented) + Environment.NewLine);
            _cachedState = state;
            _timestamp = File.GetLastWriteTimeUtc(AutopilotPaths.ProtectedStorageFile);
        }
    }
}
