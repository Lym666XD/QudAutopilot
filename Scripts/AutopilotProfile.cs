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
        private static readonly object ActiveCacheGate = new object();
        private static ActiveProfileCacheEntry _activeCache;

        private sealed class ActiveProfileCacheEntry
        {
            public readonly string Path;
            public readonly string Sha256;
            public readonly string ProfileName;

            public ActiveProfileCacheEntry(string path, string sha256, string profileName)
            {
                Path = path;
                Sha256 = sha256;
                ProfileName = profileName;
            }
        }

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
                string profileName;
                string ignored;
                return TryGetActiveName(out profileName, out ignored)
                    ? profileName
                    : "<safe-paused: invalid profile>";
            }
        }

        public static bool TryGetActiveName(out string profileName, out string error)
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
                    profileName = null;
                    AutopilotLog.Warn("Rule profile safe-paused: " + error);
                    return false;
                }

                string cachePath = snapshot.Path ?? AutopilotPaths.ProfileFile;
                lock (ActiveCacheGate)
                {
                    if (_activeCache != null
                        && string.Equals(_activeCache.Path, cachePath, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(_activeCache.Sha256, snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        profileName = _activeCache.ProfileName;
                        error = null;
                        return true;
                    }
                }

                AutopilotProfileState state = JsonConvert.DeserializeObject<AutopilotProfileState>(snapshot.Content);
                if (state == null)
                {
                    profileName = null;
                    error = "Validated profile deserialized to null.";
                    return false;
                }

                profileName = NormalizeProfileName(state.ProfileName);
                lock (ActiveCacheGate)
                {
                    _activeCache = new ActiveProfileCacheEntry(cachePath, snapshot.Sha256, profileName);
                }
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                profileName = null;
                error = exception.Message;
                AutopilotLog.Warn("Rule profile safe-paused; default was not activated. " + exception.Message);
                return false;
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
                Title: AutopilotUiText.Title("Rule Profile"),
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
            InvalidateCache();
            AutopilotAutoget.InvalidateRuleSnapshot();
        }

        internal static void InvalidateCache(bool invalidateRepository = false)
        {
            lock (ActiveCacheGate)
            {
                _activeCache = null;
            }

            if (invalidateRepository)
            {
                try
                {
                    AutopilotConfigRepository.Invalidate(AutopilotPaths.ProfileFile);
                }
                catch
                {
                    // Cache invalidation must remain best-effort when no Local root exists yet.
                }
            }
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
