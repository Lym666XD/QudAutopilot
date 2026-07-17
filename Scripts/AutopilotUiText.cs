using System;

namespace QudAutopilot
{
    internal static class AutopilotUiText
    {
        public const string PlainBrand = "Qud Autopilot";
        public const string Brand = "{{M|Qud Autopilot}}";

        public static string Title()
        {
            return Brand;
        }

        public static string Title(string section)
        {
            return string.IsNullOrEmpty(section)
                ? Brand
                : Brand + ": " + section;
        }

        public static string BrandTitle(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return Brand;
            }

            if (title.StartsWith(PlainBrand, StringComparison.Ordinal)
                && (title.Length == PlainBrand.Length
                    || title[PlainBrand.Length] == ':'
                    || title[PlainBrand.Length] == ' '))
            {
                return Brand + title.Substring(PlainBrand.Length);
            }

            return title;
        }
    }
}
