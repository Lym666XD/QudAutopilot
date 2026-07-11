using System.Text;
using XRL.Messages;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotTidyPack
    {
        public static void RunManual(GameObject actor)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TidyPack, actor))
            {
                return;
            }
            Run(actor, "manual menu", showMessage: true);
        }

        public static void TryRunAfterPickup(GameObject actor, string source, int pickedUp)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TidyPack, actor)
                || pickedUp <= 0
                || !AutopilotOption.IsAutoTidyAfterPickup)
            {
                return;
            }

            if (AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    AutopilotLog.Info("Auto tidy pack after " + source + " skipped by safety mode: " + safety.Summary);
                    return;
                }
            }

            Run(actor, source + " picked up " + pickedUp + " item stack(s)", showMessage: AutopilotOption.IsVerbose);
        }

        private static void Run(GameObject actor, string reason, bool showMessage)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TidyPack, actor))
            {
                return;
            }
            AutopilotLiquidReport liquid = AutopilotLiquids.Run(actor);
            AutopilotSafeStackReport stack = liquid.Blocked ? null : AutopilotSafeStack.Run(actor);
            string stackSummary = stack == null
                ? "skipped because the liquid step blocked"
                : stack.Summary;

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Tidy pack run");
            builder.AppendLine("Reason: " + reason);
            builder.AppendLine("Liquid summary: " + liquid.Summary);
            builder.AppendLine("Safe stack summary: " + stackSummary);
            builder.AppendLine();
            builder.AppendLine(liquid.ToLogText());
            if (stack != null)
            {
                builder.AppendLine(stack.ToLogText());
            }
            AutopilotLog.Info(builder.ToString());

            if (showMessage)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot tidy pack: liquids " + liquid.Summary + " Stacks " + stackSummary + " Details in log.");
            }
        }
    }
}
