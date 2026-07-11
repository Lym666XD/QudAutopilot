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

            // A pickup OngoingAction may spend at most one original action in a
            // scheduler callback.  The legacy trigger synchronously submitted an
            // unbounded number of DisassembleAll actions from pickup finalization,
            // so keep this automation fail-closed until it has an independent
            // single-step scheduler.  Manual preview/run remains available.
            AutopilotLog.Warn(
                "Auto-disassemble after " + source
                + " safe-paused: " + pickedCount
                + " stack(s) were picked up, but chained bulk actions are disabled.");
            MessageQueue.AddPlayerMessage(
                "Qud Autopilot auto-disassemble after pickup is safe-paused; use the manual disassemble command.");
        }
    }
}
