using System;
using System.Text;
using XRL.UI;

namespace QudAutopilot
{
    internal static class AutopilotReportPopup
    {
        private const int MaxLines = 90;
        private const int MaxCharacters = 12000;

        public static void Show(string title, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            try
            {
                Popup.ShowBlock(
                    Trim(text),
                    Title: AutopilotUiText.BrandTitle(title),
                    LogMessage: false);
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Failed to show report popup: " + exception.Message);
            }
        }

        private static string Trim(string text)
        {
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');

            StringBuilder builder = new StringBuilder();
            int count = Math.Min(lines.Length, MaxLines);
            for (int i = 0; i < count; i++)
            {
                if (builder.Length + lines[i].Length + 1 > MaxCharacters)
                {
                    builder.AppendLine("...");
                    builder.AppendLine("Truncated. Full details are in the Qud Autopilot log.");
                    return builder.ToString();
                }
                builder.AppendLine(lines[i]);
            }

            if (lines.Length > MaxLines)
            {
                builder.AppendLine("...");
                builder.AppendLine("Truncated. Full details are in the Qud Autopilot log.");
            }

            return builder.ToString();
        }
    }
}
