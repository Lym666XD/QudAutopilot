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
                return state == null
                    ? "<safe-paused: invalid profile>"
                    : NormalizeProfileName(state.ProfileName);
            }
        }

        public static bool TryGetActiveName(out string profileName, out string error)
        {
            AutopilotProfileState state = Load(out error);
            if (state == null)
            {
                profileName = null;
                return false;
            }
            profileName = NormalizeProfileName(state.ProfileName);
            return true;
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
            if (!AutopilotConfigMigration.CanWriteActiveFile(AutopilotPaths.ProfileFile))
            {
                Popup.Show("Rule profile cannot be changed because only this file is withheld by legacy migration review.");
                return ActiveName;
            }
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
            string ignored;
            return Load(out ignored);
        }

        private static AutopilotProfileState Load(out string error)
        {
            try
            {
                AutopilotConfigSnapshot snapshot;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    AutopilotPaths.ProfileFile,
                    AutopilotConfigKind.Profile,
                    out snapshot,
                    out error);
                if (status != AutopilotConfigReadStatus.Valid)
                {
                    AutopilotLog.Warn("Rule profile safe-paused: " + error);
                    return null;
                }

                AutopilotProfileState state = JsonConvert.DeserializeObject<AutopilotProfileState>(snapshot.Content);
                if (state == null)
                {
                    error = "Validated profile deserialized to null.";
                    return null;
                }

                if (state.AvailableProfiles == null || state.AvailableProfiles.Count == 0)
                {
                    state.AvailableProfiles = new List<string>(KnownProfiles);
                }

                state.ProfileName = NormalizeProfileName(state.ProfileName);
                error = null;
                return state;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                AutopilotLog.Warn("Rule profile safe-paused; default was not activated. " + exception.Message);
                return null;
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
            if (!AutopilotConfigMigration.CanWriteActiveFile(AutopilotPaths.ProfileFile))
            {
                throw new InvalidOperationException(
                    "Rule profile is independently withheld by legacy migration review.");
            }
            AutopilotPaths.EnsureDirectories();
            bool written;
            string error;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                AutopilotPaths.ProfileFile,
                JsonConvert.SerializeObject(state, Formatting.Indented) + Environment.NewLine,
                AutopilotConfigKind.Profile,
                true,
                out written,
                out error))
            {
                throw new InvalidOperationException(error);
            }
            AutopilotAutoget.InvalidateRuleSnapshot();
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
