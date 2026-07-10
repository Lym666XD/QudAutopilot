using XRL.Messages;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotDisassembleTrigger
    {
        public static void TryRunAfterPickup(GameObject actor, string source, int pickedCount)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsDisassembleModule || !AutopilotOption.IsAutoDisassembleAfterPickup || actor == null || pickedCount <= 0)
            {
                return;
            }

            if (AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    AutopilotLog.Info("Auto-disassemble after " + source + " skipped by safety check: " + safety.Summary);
                    return;
                }
            }

            AutopilotDisassembleReport report = AutopilotDisassemble.Run(actor);
            AutopilotLog.Info("Auto-disassemble after " + source + ":\n" + report.ToLogText());
            if (!report.Blocked)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot auto-disassemble after pickup: " + report.Summary);
            }
        }
    }
}
