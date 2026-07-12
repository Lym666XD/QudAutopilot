using System;

namespace QudAutopilot
{
    /// <summary>
    /// Harmony and lifecycle callbacks must never propagate optional automation failures into
    /// vanilla control flow. Report one identical failure until the callback next succeeds.
    /// </summary>
    internal static class AutopilotRuntimeFailureBoundary
    {
        public static void ReportOnce(
            ref string lastFailure,
            string context,
            Exception exception)
        {
            string signature = exception == null
                ? "unknown failure"
                : exception.GetType().FullName + ":" + exception.Message;
            if (string.Equals(lastFailure, signature, StringComparison.Ordinal))
            {
                return;
            }
            lastFailure = signature;

            try
            {
                AutopilotLog.Error(
                    context + " failed; vanilla flow continues and the optional feature remains fail-closed.",
                    exception);
            }
            catch
            {
                try
                {
                    UnityEngine.Debug.LogError(
                        "QudAutopilot: " + context + " failed; vanilla flow continues. " + signature);
                }
                catch
                {
                }
            }
        }
    }
}
