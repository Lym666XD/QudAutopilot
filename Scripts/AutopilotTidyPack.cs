using System.Text;
using XRL.Messages;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotTidyPack
    {
        public static void RunManual(GameObject actor)
        {
            AutopilotSafetyContext context = AutopilotSafetyContext.Capture(
                actor,
                AutopilotFeature.TidyPack,
                execute: true);
            if (context.Blocked)
            {
                AutopilotLog.Info("Manual tidy pack blocked: " + context.BlockReason);
                MessageQueue.AddPlayerMessage("Qud Autopilot tidy pack blocked: " + context.BlockReason);
                return;
            }
            Run(context, "manual menu", showMessage: true);
        }

        public static void TryRunAfterPickup(GameObject actor, string source, int pickedUp)
        {
            if (pickedUp <= 0)
            {
                return;
            }

            AutopilotSafetyContext context = AutopilotSafetyContext.Capture(
                actor,
                AutopilotFeature.TidyPack,
                execute: true,
                settingsFeatureEnabled: settings => settings.Tidy.AutoTidyAfterPickup);
            if (context.Blocked)
            {
                if (context.Safety != null && !context.Safety.Safe)
                {
                    AutopilotLog.Info("Auto tidy pack after " + source + " skipped by safety mode: " + context.BlockReason);
                }
                return;
            }

            Run(context, source + " picked up " + pickedUp + " item stack(s)", showMessage: AutopilotOption.IsVerbose);
        }

        private static void Run(AutopilotSafetyContext context, string reason, bool showMessage)
        {
            AutopilotLiquidReport liquid = AutopilotLiquids.Run(context);
            // Safe Stack excludes every LiquidVolume candidate, so it can report
            // independently even when the liquid batch stops. Both children
            // still share the same request-scoped settings/safety snapshot.
            AutopilotSafeStackReport stack = AutopilotSafeStack.Run(context);
            string stackSummary = stack.Summary;

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Tidy pack run");
            builder.AppendLine("Reason: " + reason);
            builder.AppendLine("Liquid summary: " + liquid.Summary);
            builder.AppendLine("Safe stack summary: " + stackSummary);
            builder.AppendLine();
            builder.AppendLine(liquid.ToLogText());
            builder.AppendLine(stack.ToLogText());
            AutopilotLog.Info(builder.ToString());

            if (showMessage)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot tidy pack: liquids " + liquid.Summary + " Stacks " + stackSummary + " Details in log.");
            }
        }
    }
}
