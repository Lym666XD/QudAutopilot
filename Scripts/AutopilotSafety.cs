using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;

namespace QudAutopilot
{
    internal sealed class AutopilotSafetyReport
    {
        public bool Safe;
        public int HostileCount;
        public string Summary;
        public readonly List<string> Details = new List<string>();

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Safety: " + (Safe ? "safe" : "unsafe"));
            builder.AppendLine("Summary: " + Summary);
            builder.AppendLine("Hostile count: " + HostileCount);
            for (int i = 0; i < Details.Count; i++)
            {
                builder.AppendLine("- " + Details[i]);
            }
            return builder.ToString();
        }
    }

    internal static class AutopilotSafety
    {
        public static AutopilotSafetyReport Assess(GameObject actor)
        {
            AutopilotSafetyReport report = new AutopilotSafetyReport();

            if (actor == null)
            {
                report.Safe = false;
                report.Summary = "No actor.";
                return report;
            }

            Cell cell = actor.CurrentCell;
            if (cell == null || cell.ParentZone == null)
            {
                report.Safe = false;
                report.Summary = "Actor has no current zone.";
                return report;
            }

            int range = Math.Max(1, AutopilotOption.SafetyScanRange);
            GameObject nearest = null;
            int nearestDistance = int.MaxValue;

            try
            {
                foreach (GameObject candidate in cell.ParentZone.FastSquareVisibility(cell.X, cell.Y, range, "Brain", actor, true))
                {
                    if (candidate == null || candidate == actor)
                    {
                        continue;
                    }

                    if (!candidate.IsHostileTowards(actor))
                    {
                        continue;
                    }

                    report.HostileCount++;
                    int distance = candidate.DistanceTo(actor);
                    if (distance < nearestDistance)
                    {
                        nearest = candidate;
                        nearestDistance = distance;
                    }

                    if (report.Details.Count < 8)
                    {
                        report.Details.Add(candidate.DisplayNameOnlyDirect + " at distance " + distance + " [" + candidate.Blueprint + "]");
                    }
                }
            }
            catch (Exception exception)
            {
                report.Safe = false;
                report.Summary = "Hostile scan failed; see log.";
                AutopilotLog.Error("Safety scan failed.", exception);
                return report;
            }

            if (report.HostileCount > 0)
            {
                report.Safe = false;
                report.Summary = report.HostileCount + " hostile(s) in scan range " + range + ". Nearest: " + nearest.DisplayNameOnlyDirect + " at distance " + nearestDistance + ".";
            }
            else
            {
                report.Safe = true;
                report.Summary = "No visible hostile with Brain part in scan range " + range + ".";
            }

            return report;
        }
    }
}
