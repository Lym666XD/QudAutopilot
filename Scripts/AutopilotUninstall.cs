using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotUninstall
    {
        public static string Prepare(GameObject actor, string appearanceStatus)
        {
            int legacyWikiFootprintsCleaned = CleanupLoadedLegacyWikiFootprints(actor);
            AutopilotFootprintReport audit = AutopilotFootprintAudit.Run(actor);

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Prepare Qud Autopilot uninstall");
            builder.AppendLine();
            builder.AppendLine("Save-state audit:");
            builder.AppendLine("- " + audit.Summary);
            builder.AppendLine("- Objects scanned: " + audit.ObjectsScanned);
            builder.AppendLine("- Findings: " + audit.Findings);
            builder.AppendLine("- Legacy Local Wiki action footprints cleaned: " + legacyWikiFootprintsCleaned);
            builder.AppendLine();
            builder.AppendLine("Appearance:");
            builder.AppendLine("- " + (string.IsNullOrWhiteSpace(appearanceStatus)
                ? "Appearance baseline status was unavailable."
                : appearanceStatus));
            builder.AppendLine("- Completed appearance changes use vanilla Render fields and do not require Qud Autopilot to load.");
            builder.AppendLine();

            if (audit.Findings == 0)
            {
                builder.AppendLine("Result:");
                builder.AppendLine("- No QudAutopilot part/effect/system/property footprint was found in the scanned save state.");
                builder.AppendLine("- Current default modules use Harmony patches, Options, runtime state, and external JSON/log files.");
                builder.AppendLine();
                builder.AppendLine("Suggested uninstall steps:");
                builder.AppendLine("1. Save the game from a stable non-combat state.");
                builder.AppendLine("2. Quit to desktop.");
                builder.AppendLine("3. Remove or disable the QudAutopilot mod folder.");
                builder.AppendLine("4. Keep or remove Local/QudAutopilot configuration, logs, and backups as desired after the no-mod load test.");
            }
            else
            {
                builder.AppendLine("Result:");
                builder.AppendLine("- QudAutopilot-looking save-state data was found.");
                builder.AppendLine("- Do not remove the mod yet unless you are intentionally testing recovery.");
                builder.AppendLine("- Send or inspect the log before uninstalling.");
            }

            builder.AppendLine();
            builder.AppendLine("Full audit:");
            builder.Append(audit.ToLogText());
            return builder.ToString();
        }

        private static int CleanupLoadedLegacyWikiFootprints(GameObject actor)
        {
            if (actor == null)
            {
                return 0;
            }

            int cleaned = 0;
            Queue<GameObject> pending = new Queue<GameObject>();
            HashSet<GameObject> visited = new HashSet<GameObject>();
            pending.Enqueue(actor);

            List<GameObject> carried = actor.GetInventoryDirectAndEquipment();
            if (carried != null)
            {
                for (int i = 0; i < carried.Count; i++) pending.Enqueue(carried[i]);
            }

            Cell cell = actor.CurrentCell;
            if (cell != null && cell.ParentZone != null)
            {
                List<GameObject> zoneObjects = cell.ParentZone.GetObjects();
                for (int i = 0; i < zoneObjects.Count; i++) pending.Enqueue(zoneObjects[i]);
            }

            while (pending.Count > 0)
            {
                GameObject current = pending.Dequeue();
                if (current == null || !visited.Add(current))
                {
                    continue;
                }

                if (AutopilotItemActions.HasLegacyFootprint(current))
                {
                    if (AutopilotItemActions.CleanupLegacyFootprint(current))
                    {
                        cleaned++;
                    }
                }

                try
                {
                    Inventory inventory = current.GetPart<Inventory>();
                    if (inventory == null)
                    {
                        continue;
                    }
                    List<GameObject> contents = inventory.GetObjectsDirect();
                    for (int i = 0; i < contents.Count; i++) pending.Enqueue(contents[i]);
                }
                catch (System.Exception exception)
                {
                    AutopilotLog.Warn("Could not inspect nested inventory during uninstall cleanup: " + exception.Message);
                }
            }

            return cleaned;
        }
    }
}
