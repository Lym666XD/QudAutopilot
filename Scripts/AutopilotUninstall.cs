using System.Text;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotUninstall
    {
        public static string Prepare(GameObject actor)
        {
            AutopilotFootprintReport audit = AutopilotFootprintAudit.Run(actor);

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Prepare Qud Autopilot uninstall");
            builder.AppendLine();
            builder.AppendLine("Save-state audit:");
            builder.AppendLine("- " + audit.Summary);
            builder.AppendLine("- Objects scanned: " + audit.ObjectsScanned);
            builder.AppendLine("- Findings: " + audit.Findings);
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
                builder.AppendLine("4. Keep Config and Logs only if you want them for later reference.");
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
    }
}
