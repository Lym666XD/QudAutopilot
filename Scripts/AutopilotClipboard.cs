using System;
using System.Reflection;

namespace QudAutopilot
{
    internal static class AutopilotClipboard
    {
        public static bool TrySetText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            try
            {
                Type clipboardType = Type.GetType("XRL.ClipboardHelper, Assembly-CSharp");
                if (clipboardType == null)
                {
                    return false;
                }

                MethodInfo method = FindClipboardMethod(clipboardType);
                if (method == null)
                {
                    return false;
                }

                method.Invoke(null, new object[] { text });
                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not copy Qud Autopilot path report to clipboard: " + exception.Message);
                return false;
            }
        }

        private static MethodInfo FindClipboardMethod(Type clipboardType)
        {
            string[] names =
            {
                "SetClipboard",
                "SetClipboardData"
            };

            for (int i = 0; i < names.Length; i++)
            {
                MethodInfo method = clipboardType.GetMethod(names[i], BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string) }, null);
                if (method != null)
                {
                    return method;
                }
            }

            return null;
        }
    }
}
