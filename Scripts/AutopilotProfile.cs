using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using XRL.UI;

namespace QudAutopilot
{
    internal sealed class AutopilotProfileState
    {
        public int Version { get; set; } = 1;
        public string ProfileName { get; set; } = "default";
        public string CreatedBy { get; set; } = "Qud Autopilot";
        public string CreatedAtLocal { get; set; }
        public List<string> AvailableProfiles { get; set; } = new List<string>();
    }

    internal static class AutopilotProfile
    {
        public static readonly string[] KnownProfiles =
        {
            "default",
            "minimal-safe",
            "tinker",
            "rifle-looter",
            "merchant-run"
        };

        public static string ActiveName
        {
            get
            {
                AutopilotProfileState state = Load();
                return NormalizeProfileName(state == null ? null : state.ProfileName);
            }
        }

        public static bool RuleAllowsActiveProfile(List<string> profiles)
        {
            if (profiles == null || profiles.Count == 0)
            {
                return true;
            }

            string active = ActiveName;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (NormalizeProfileName(profiles[i]).Equals(active, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static string PickAndSet()
        {
            string active = ActiveName;
            List<string> options = new List<string>();
            for (int i = 0; i < KnownProfiles.Length; i++)
            {
                string profile = KnownProfiles[i];
                options.Add(profile.Equals(active, StringComparison.OrdinalIgnoreCase) ? profile + " (current)" : profile);
            }

            int choice = Popup.PickOption(
                Title: "Qud Autopilot Rule Profile",
                Intro: "Choose the active rule profile.",
                Options: options.ToArray());

            if (choice < 0 || choice >= KnownProfiles.Length)
            {
                return active;
            }

            string selected = KnownProfiles[choice];
            Save(selected);
            return selected;
        }

        public static AutopilotProfileState Load()
        {
            try
            {
                if (!File.Exists(AutopilotPaths.ProfileFile))
                {
                    Save("default");
                }

                AutopilotProfileState state = JsonConvert.DeserializeObject<AutopilotProfileState>(File.ReadAllText(AutopilotPaths.ProfileFile));
                if (state == null)
                {
                    state = BuildState("default");
                    Write(state);
                }

                if (state.AvailableProfiles == null || state.AvailableProfiles.Count == 0)
                {
                    state.AvailableProfiles = new List<string>(KnownProfiles);
                    Write(state);
                }

                state.ProfileName = NormalizeProfileName(state.ProfileName);
                return state;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not load Qud Autopilot profile; using default. " + exception.Message);
                return BuildState("default");
            }
        }

        public static void Save(string profileName)
        {
            AutopilotProfileState state = BuildState(profileName);
            Write(state);
        }

        private static AutopilotProfileState BuildState(string profileName)
        {
            return new AutopilotProfileState
            {
                Version = 1,
                ProfileName = NormalizeProfileName(profileName),
                CreatedBy = "Qud Autopilot",
                CreatedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                AvailableProfiles = new List<string>(KnownProfiles)
            };
        }

        private static void Write(AutopilotProfileState state)
        {
            AutopilotPaths.EnsureDirectories();
            File.WriteAllText(AutopilotPaths.ProfileFile, JsonConvert.SerializeObject(state, Formatting.Indented) + Environment.NewLine);
        }

        private static string NormalizeProfileName(string profileName)
        {
            if (string.IsNullOrEmpty(profileName))
            {
                return "default";
            }

            for (int i = 0; i < KnownProfiles.Length; i++)
            {
                if (KnownProfiles[i].Equals(profileName, StringComparison.OrdinalIgnoreCase))
                {
                    return KnownProfiles[i];
                }
            }

            return profileName.Trim();
        }
    }
}
