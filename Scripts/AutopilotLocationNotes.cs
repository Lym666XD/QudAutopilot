using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Qud.API;
using XRL;
using XRL.Core;
using XRL.Messages;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotParasangRegion
    {
        public static string GetRegionCode(Zone zone)
        {
            if (zone == null)
            {
                return "?";
            }

            string y = GetYCode(zone.Y);
            string x = GetXCode(zone.X);
            string code = y + x;
            return string.IsNullOrEmpty(code) ? "C" : code;
        }

        public static string GetIndicator(Zone zone)
        {
            return "({{C|" + GetRegionCode(zone) + "}})";
        }

        public static string Describe(Zone zone)
        {
            if (zone == null)
            {
                return "<no zone>";
            }

            string displayName = SafeDisplayName(zone);
            return displayName + " " + GetIndicator(zone) + " [" + (zone.ZoneID ?? "<no zone id>") + "]";
        }

        public static string AppendIndicatorToStatusBar(string displayName, Zone zone, GameObject player)
        {
            if (string.IsNullOrEmpty(displayName)
                || zone == null
                || player == null
                || !AutopilotOption.IsShowParasangRegion
                || player.HasEffect("Lost")
                || player.OnWorldMap())
            {
                return displayName;
            }

            string suffix = " " + GetIndicator(zone);
            return displayName.EndsWith(suffix, StringComparison.Ordinal)
                ? displayName
                : displayName + suffix;
        }

        private static string SafeDisplayName(Zone zone)
        {
            try
            {
                return string.IsNullOrEmpty(zone.DisplayName) ? (zone.ZoneID ?? "<unknown>") : zone.DisplayName;
            }
            catch
            {
                return zone.ZoneID ?? "<unknown>";
            }
        }

        private static string GetXCode(int x)
        {
            switch (x)
            {
                case -1:
                    return "?";
                case 0:
                    return "W";
                case 1:
                    return string.Empty;
                case 2:
                    return "E";
                default:
                    return x.ToString();
            }
        }

        private static string GetYCode(int y)
        {
            switch (y)
            {
                case -1:
                    return "?";
                case 0:
                    return "N";
                case 1:
                    return string.Empty;
                case 2:
                    return "S";
                default:
                    return y.ToString();
            }
        }
    }

    /// <summary>
    /// Adds the current parasang region only to the modern status-bar string. Patching
    /// Zone.DisplayName itself would also alter quest, journal, and other persisted text.
    /// </summary>
    [HarmonyPatch]
    internal static class AutopilotParasangStatusBarPatch
    {
        private static string _lastFailure;

        [HarmonyTargetMethod]
        public static MethodBase TargetMethod()
        {
            Type statusBarType = AccessTools.TypeByName("Qud.UI.PlayerStatusBar");
            Type dataType = statusBarType == null
                ? null
                : statusBarType.GetNestedType("StringDataType", BindingFlags.NonPublic);
            return statusBarType == null || dataType == null
                ? null
                : AccessTools.Method(
                    statusBarType,
                    "UpdateString",
                    new[] { dataType, typeof(string), typeof(bool) });
        }

        [HarmonyPrefix]
        public static void Prefix(object __0, ref string __1)
        {
            string original = __1;
            try
            {
                string dataType = __0 == null ? string.Empty : __0.ToString();
                if (!string.Equals(dataType, "Zone", StringComparison.Ordinal)
                    && !string.Equals(dataType, "ZoneOnly", StringComparison.Ordinal))
                {
                    return;
                }

                GameObject player = The.Player;
                __1 = AutopilotParasangRegion.AppendIndicatorToStatusBar(
                    __1,
                    player == null ? null : player.CurrentZone,
                    player);
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                __1 = original;
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Parasang status-bar display",
                    exception);
            }
        }
    }

    [HasCallAfterGameLoaded]
    internal static class AutopilotLocationNotes
    {
        private const string Category = "Miscellaneous";
        private const string SecretId = "QudAutopilot_CurrentLocation";
        private const string NoteTextPrefix = "Qud Autopilot: Your current location";

        private static string _lastZoneId;
        private static string _lastGameId;
        private static XRLGame _lastGame;
        private static string _lastGameLoadedFailure;

        [CallAfterGameLoaded]
        public static void OnGameLoaded()
        {
            try
            {
                ResetRuntimeSession();
                AutopilotBootstrap.EnsureReactiveReady("location notes game loaded");
                AutoUpdate(GetPlayerZone(), "game loaded");
                _lastGameLoadedFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastGameLoadedFailure,
                    "Location-note game-load callback",
                    exception);
            }
        }

        public static void Manage(GameObject actor)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, actor))
            {
                int recoveryChoice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Location Notes"),
                    Intro: "The master switch is off. Only preview and cleanup are available.",
                    Options: new string[]
                    {
                        "Preview current location note",
                        "Clear Qud Autopilot current-location journal notes",
                        "Cancel"
                    });
                if (recoveryChoice == 0)
                {
                    ShowPreview(actor);
                }
                else if (recoveryChoice == 1)
                {
                    ClearJournalNotes(prompt: true);
                }
                return;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            bool settingsReady = AutopilotAutomationSettings.TryGetValidated(
                out settings,
                out settingsError)
                && settings != null
                && settings.NotesSafety != null;
            bool automatic = settingsReady && settings.NotesSafety.LocationNotes;
            bool regional = settingsReady && settings.NotesSafety.LocationNoteRegional;

            string[] options =
            {
                "Automatic current-location note: " + (settingsReady ? (automatic ? "ON" : "OFF") : "UNAVAILABLE") + " (toggle)",
                "Include parasang region: " + (settingsReady ? (regional ? "ON" : "OFF") : "UNAVAILABLE") + " (toggle)",
                "Preview current location note",
                "Update current location note once",
                "Clear Qud Autopilot current-location journal notes",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Location Notes"),
                Intro: settingsReady
                    ? "Current-location notes are vanilla map notes. Automatic updates are optional and off by default because journal notes persist in the save until removed."
                    : "Automation settings are unavailable (" + (settingsError ?? "unknown error")
                        + "). Preview and cleanup remain available; setting changes fail closed.",
                Options: options);

            switch (choice)
            {
                case 0:
                    if (AutopilotAutomationSettings.ToggleLocationNotes())
                    {
                        _lastZoneId = null;
                        AutoUpdate(GetPlayerZone(), "location-note toggle");
                    }
                    break;
                case 1:
                    if (AutopilotAutomationSettings.ToggleLocationNoteRegional())
                    {
                        _lastZoneId = null;
                        AutoUpdate(GetPlayerZone(), "location-note regional toggle");
                    }
                    break;
                case 2:
                    ShowPreview(actor);
                    break;
                case 3:
                    UpdateOnce(actor);
                    break;
                case 4:
                    ClearJournalNotes(prompt: true);
                    break;
            }
        }

        public static void AutoUpdate(Zone zone, string source)
        {
            AutopilotAutomationSettingsFile settings;
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.LocationNoteWrite, The.Player)
                || !AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                || settings.NotesSafety == null
                || !settings.NotesSafety.LocationNotes)
            {
                return;
            }

            if (zone == null)
            {
                zone = GetPlayerZone();
            }

            if (!EnsureCurrentGameSession())
            {
                return;
            }

            string zoneId = zone == null ? null : zone.ZoneID;
            if (!string.IsNullOrEmpty(zoneId) && string.Equals(_lastZoneId, zoneId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            UpdateCurrentLocation(
                zone,
                source,
                settings.NotesSafety.LocationNoteRegional,
                showMessage: false);
        }

        public static string CleanupForUninstall()
        {
            int removed = DeleteLocationNotes(prompt: false);
            return "Current-location journal notes removed: " + removed + ".";
        }

        public static bool IsLocationNoteText(string text)
        {
            return !string.IsNullOrEmpty(text)
                && text.StartsWith(NoteTextPrefix, StringComparison.OrdinalIgnoreCase);
        }

        private static void ShowPreview(GameObject actor)
        {
            AutopilotAutomationSettingsFile settings;
            string settingsError;
            bool settingsReady = AutopilotAutomationSettings.TryGetValidated(
                out settings,
                out settingsError)
                && settings != null
                && settings.NotesSafety != null;
            string report = BuildPreview(
                actor == null ? GetPlayerZone() : actor.CurrentZone,
                settingsReady && settings.NotesSafety.LocationNotes,
                settingsReady && settings.NotesSafety.LocationNoteRegional,
                settingsReady ? null : settingsError);
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Location Note", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot location note preview shown. Details in log.");
        }

        private static void UpdateOnce(GameObject actor)
        {
            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError)
                || settings == null
                || settings.NotesSafety == null)
            {
                Popup.Show("Qud Autopilot could not read automation settings: "
                    + (settingsError ?? "unknown error"));
                return;
            }

            if (!settings.NotesSafety.LocationNotes)
            {
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Location Notes"),
                    Intro: "The automatic location-note option is off. Add or replace one vanilla journal map note for your current location?",
                    Options: new string[] { "Cancel", "Update note once" });
                if (choice != 1)
                {
                    return;
                }
            }

            bool updated = UpdateCurrentLocation(
                actor == null ? GetPlayerZone() : actor.CurrentZone,
                "manual update",
                settings.NotesSafety.LocationNoteRegional,
                showMessage: true);
            if (!updated)
            {
                Popup.Show("Qud Autopilot could not update the current-location note. See log for details.");
            }
        }

        private static void ClearJournalNotes(bool prompt)
        {
            int removed = DeleteLocationNotes(prompt);
            if (removed < 0)
            {
                return;
            }

            AutopilotLog.Info("Current-location note cleanup removed " + removed + " journal note(s).");
            MessageQueue.AddPlayerMessage("Qud Autopilot removed " + removed + " current-location journal note(s).");
        }

        private static bool UpdateCurrentLocation(
            Zone zone,
            string source,
            bool includeRegional,
            bool showMessage)
        {
            if (!EnsureCurrentGameSession()
                || zone == null
                || string.IsNullOrEmpty(zone.ZoneID))
            {
                AutopilotLog.Warn("Could not update current-location journal note: no current zone.");
                return false;
            }

            try
            {
                List<JournalMapNote> existingNotes = FindLocationNotes();
                bool wasTracked = existingNotes.Any(note => note != null && note.Tracked);
                for (int i = 0; i < existingNotes.Count; i++)
                {
                    JournalMapNote note = existingNotes[i];
                    if (note != null)
                    {
                        JournalAPI.DeleteMapNote(note);
                    }
                }

                string text = BuildNoteText(zone, includeRegional);
                JournalAPI.AddMapNote(zone.ZoneID, text, Category, secretId: SecretId, revealed: true, sold: true, silent: true);

                JournalMapNote newNote = JournalAPI.GetMapNote(SecretId);
                if (newNote != null && wasTracked)
                {
                    newNote.Tracked = true;
                }

                JournalScreen.ResetRawHash();
                _lastZoneId = zone.ZoneID;
                AutopilotLog.Info("Current-location journal note updated from " + source + ": " + AutopilotParasangRegion.Describe(zone));
                if (showMessage)
                {
                    MessageQueue.AddPlayerMessage("Qud Autopilot updated your current-location journal note.");
                }
                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not update current-location journal note: " + exception.Message);
                return false;
            }
        }

        private static int DeleteLocationNotes(bool prompt)
        {
            if (prompt)
            {
                AutopilotAutomationSettingsFile settings;
                bool automatic = AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                    && settings.NotesSafety != null
                    && settings.NotesSafety.LocationNotes;
                string automaticWarning = automatic
                    ? " Automatic updates are currently ON; disable them first if you do not want this note recreated on the next zone change."
                    : string.Empty;
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Location Notes"),
                    Intro: "Delete Qud Autopilot current-location journal notes? This only removes notes with the Qud Autopilot secret ID or text prefix."
                        + automaticWarning,
                    Options: new string[] { "Cancel", "Delete notes" });
                if (choice != 1)
                {
                    return -1;
                }
            }

            int removed = 0;
            List<JournalMapNote> notes = FindLocationNotes();
            for (int i = 0; i < notes.Count; i++)
            {
                JournalMapNote note = notes[i];
                if (note == null)
                {
                    continue;
                }

                JournalAPI.DeleteMapNote(note);
                removed++;
            }

            if (removed > 0)
            {
                JournalScreen.ResetRawHash();
            }
            _lastZoneId = null;
            return removed;
        }

        private static List<JournalMapNote> FindLocationNotes()
        {
            List<JournalMapNote> notes = new List<JournalMapNote>();
            JournalMapNote secretNote = JournalAPI.GetMapNote(SecretId);
            if (secretNote != null)
            {
                notes.Add(secretNote);
            }

            List<JournalMapNote> prefixed = JournalAPI.GetMapNotes(note =>
                note != null
                && IsLocationNoteText(note.Text)).ToList();

            for (int i = 0; i < prefixed.Count; i++)
            {
                JournalMapNote note = prefixed[i];
                if (note != null && !notes.Contains(note))
                {
                    notes.Add(note);
                }
            }

            return notes;
        }

        private static string BuildPreview(
            Zone zone,
            bool automatic,
            bool includeRegional,
            string settingsError)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Current-location journal note");
            builder.AppendLine("Automatic updates: " + automatic + " (option is off by default)");
            builder.AppendLine("Include parasang region: " + includeRegional);
            if (!string.IsNullOrEmpty(settingsError))
            {
                builder.AppendLine("Settings: unavailable (" + settingsError + ")");
            }
            builder.AppendLine("Category: " + Category);
            builder.AppendLine("Secret ID: " + SecretId);
            builder.AppendLine("Existing Qud Autopilot location notes: " + FindLocationNotes().Count);
            builder.AppendLine();

            if (zone == null)
            {
                builder.AppendLine("Current zone: <none>");
                return builder.ToString();
            }

            builder.AppendLine("Current zone: " + AutopilotParasangRegion.Describe(zone));
            builder.AppendLine("Region code: " + AutopilotParasangRegion.GetRegionCode(zone));
            builder.AppendLine("Note text: " + BuildNoteText(zone, includeRegional));
            return builder.ToString();
        }

        private static string BuildNoteText(Zone zone, bool includeRegional)
        {
            if (!includeRegional)
            {
                return NoteTextPrefix;
            }
            return NoteTextPrefix + " " + AutopilotParasangRegion.GetIndicator(zone);
        }

        private static Zone GetPlayerZone()
        {
            GameObject player = XRLCore.Core == null || XRLCore.Core.Game == null || XRLCore.Core.Game.Player == null
                ? null
                : XRLCore.Core.Game.Player.Body;
            return player == null ? null : player.CurrentZone;
        }

        private static bool EnsureCurrentGameSession()
        {
            string gameId;
            XRLGame game = XRLCore.Core == null ? null : XRLCore.Core.Game;
            if (game == null || !AutopilotPaths.TryGetGameId(game, out gameId))
            {
                return false;
            }
            if (!ReferenceEquals(_lastGame, game)
                || !string.Equals(_lastGameId, gameId, StringComparison.Ordinal))
            {
                _lastGame = game;
                _lastGameId = gameId;
                _lastZoneId = null;
            }
            return true;
        }

        private static void ResetRuntimeSession()
        {
            _lastGame = null;
            _lastGameId = null;
            _lastZoneId = null;
        }
    }

    [HarmonyPatch(typeof(ZoneManager))]
    internal static class AutopilotLocationNotesZonePatch
    {
        private static string _lastFailure;

        [HarmonyPostfix]
        [HarmonyPatch("SetActiveZone", new Type[] { typeof(Zone) })]
        public static void Postfix(Zone __result)
        {
            try
            {
                AutopilotLocationNotes.AutoUpdate(__result, "zone change");
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Location-note zone callback",
                    exception);
            }
        }
    }
}
