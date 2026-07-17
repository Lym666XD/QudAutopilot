using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Qud.API;
using XRL;
using XRL.Core;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    [Flags]
    internal enum AutopilotImportantTargetKind
    {
        None = 0,
        Legendary = 1,
        Ritual = 2,
        Merchant = 4,
        Quest = 8,
        Trainer = 16,
        Restocker = 32,
        QuestGiver = 64
    }

    internal sealed class AutopilotImportantTargetState
    {
        public int Version { get; set; } = 1;
        public string CreatedBy { get; set; } = "Qud Autopilot";
        public List<AutopilotImportantTargetRecord> Records { get; set; } = new List<AutopilotImportantTargetRecord>();
    }

    internal sealed class AutopilotImportantTargetRecord
    {
        public string SecretId { get; set; }
        public string ZoneId { get; set; }
        public string Blueprint { get; set; }
        public string DisplayName { get; set; }
        public string Kind { get; set; }
        public string Category { get; set; }
        public string Source { get; set; }
        public string AddedAtLocal { get; set; }
    }

    internal static class AutopilotImportantTargets
    {
        private const int MaxRecords = 500;
        private const string NoteTextPrefix = "Qud Autopilot: ";

        private static DateTime _timestamp = DateTime.MinValue;
        private static AutopilotImportantTargetState _cachedState;
        private static string _cachedPath;
        private static bool _lastStateValid;
        private static string _lastStateError;
        private static XRLGame _runtimeGame;
        private static string _runtimeGameId;
        private static long _lastObservationTurn = long.MinValue;
        private static readonly HashSet<GameObject> ObservedObjects = new HashSet<GameObject>();

        public static AutopilotImportantTargetKind Classify(GameObject obj)
        {
            return AutopilotImportantTargetSignals.Resolve(obj, The.Game);
        }

        public static void Observe(GameObject obj, AutopilotImportantTargetKind kind, string source)
        {
            GameObject actor = The.Player;
            AutopilotAutomationSettingsFile settings;
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.ImportantTargetObservation, actor)
                || !AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                || settings.NotesSafety == null
                || !settings.NotesSafety.ImportantTargetJournalNotes
                || !EnsureRuntimeGameSession())
            {
                return;
            }

            bool created;
            if (TryEnsureJournalNote(obj, kind, source, showMessage: false, out created))
            {
                ObservedObjects.Add(obj);
            }
        }

        public static void ObserveVisibleTargets(GameObject actor, string source)
        {
            AutopilotAutomationSettingsFile settings;
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.ImportantTargetObservation, actor)
                || !AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                || settings.NotesSafety == null
                || !settings.NotesSafety.ImportantTargetJournalNotes
                || !EnsureRuntimeGameSession())
            {
                return;
            }

            long turn;
            try
            {
                turn = The.Game == null ? long.MinValue : The.Game.Turns;
            }
            catch
            {
                return;
            }
            if (turn == long.MinValue || turn == _lastObservationTurn)
            {
                return;
            }
            _lastObservationTurn = turn;

            List<GameObject> targets = CollectVisibleTargets(actor);
            for (int i = 0; i < targets.Count; i++)
            {
                GameObject target = targets[i];
                if (target == null || ObservedObjects.Contains(target)) continue;
                AutopilotImportantTargetKind kind = Classify(target);
                bool created;
                if (TryEnsureJournalNote(
                    target,
                    kind,
                    source,
                    showMessage: false,
                    out created))
                {
                    ObservedObjects.Add(target);
                }
            }
        }

        internal static void ResetObservationCache()
        {
            _lastObservationTurn = long.MinValue;
            ObservedObjects.Clear();
        }

        public static void Manage(GameObject actor)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, actor))
            {
                int recoveryChoice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Important Targets"),
                    Intro: "The master switch is off. Only diagnostic index and cleanup are available.",
                    Options: new string[]
                    {
                        "Show Qud Autopilot important-target note index",
                        "Clear Qud Autopilot important-target journal notes",
                        "Cancel"
                    });
                if (recoveryChoice == 0)
                {
                    ShowIndex();
                }
                else if (recoveryChoice == 1)
                {
                    ClearJournalNotes();
                }
                return;
            }

            string[] options =
            {
                "Automatic journal notes: " + (AutopilotOption.IsImportantTargetJournalNotes ? "ON" : "OFF") + " (toggle)",
                "Preview visible important targets",
                "Add journal notes for visible targets once",
                "Show Qud Autopilot important-target note index",
                "Clear Qud Autopilot important-target journal notes",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Important Targets"),
                Intro: "Journal notes are vanilla map notes. Automatic observation is optional and off by default; cleanup remains available even when automation is off.",
                Options: options);

            switch (choice)
            {
                case 0:
                    if (AutopilotAutomationSettings.ToggleImportantTargetJournalNotes())
                    {
                        ResetObservationCache();
                    }
                    break;
                case 1:
                    ShowPreview(actor);
                    break;
                case 2:
                    AddVisibleJournalNotes(actor);
                    break;
                case 3:
                    ShowIndex();
                    break;
                case 4:
                    ClearJournalNotes();
                    break;
            }
        }

        public static string CleanupForUninstall()
        {
            int removed = DeleteRecordedNotes(prompt: false);
            ResetObservationCache();
            int external;
            string clearError;
            if (TryClearExternalIndex(out external, out clearError))
            {
                return "Important target journal notes removed: " + removed
                    + "; external index records cleared: " + external + ".";
            }
            return "Important target journal notes removed: " + removed
                + "; external index was retained because it could not be safely rewritten: "
                + clearError + ".";
        }

        private static void ShowPreview(GameObject actor)
        {
            List<GameObject> targets = CollectVisibleTargets(actor);
            string report = BuildTargetReport(targets);
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Important Targets", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot important target preview: " + targets.Count + " visible target(s).");
        }

        private static void AddVisibleJournalNotes(GameObject actor)
        {
            List<GameObject> targets = CollectVisibleTargets(actor);
            if (targets.Count == 0)
            {
                Popup.Show("Qud Autopilot found no visible important targets in the current zone.");
                return;
            }

            if (!AutopilotOption.IsImportantTargetJournalNotes)
            {
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Important Targets"),
                    Intro: "The automatic journal-note option is off. Add vanilla journal map notes for currently visible important targets once?",
                    Options: new string[] { "Cancel", "Add notes once" });
                if (choice != 1)
                {
                    return;
                }
            }

            int added = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                GameObject target = targets[i];
                AutopilotImportantTargetKind kind = Classify(target);
                bool created;
                if (TryEnsureJournalNote(
                    target,
                    kind,
                    "manual visible scan",
                    showMessage: false,
                    out created)
                    && created)
                {
                    added++;
                }
            }

            AutopilotLog.Info("Important target manual note scan added " + added + " note(s) from " + targets.Count + " visible target(s).");
            MessageQueue.AddPlayerMessage("Qud Autopilot added " + added + " important target journal note(s).");
        }

        private static void ShowIndex()
        {
            string report = BuildIndexReport();
            AutopilotLog.Info(report);
            AutopilotReportPopup.Show("Qud Autopilot: Important Target Notes", report);
            MessageQueue.AddPlayerMessage("Qud Autopilot important-target note index shown. Details in log.");
        }

        private static void ClearJournalNotes()
        {
            int removed = DeleteRecordedNotes(prompt: true);
            if (removed < 0)
            {
                return;
            }

            ResetObservationCache();
            int external;
            string clearError;
            if (TryClearExternalIndex(out external, out clearError))
            {
                AutopilotLog.Info("Important target note cleanup removed " + removed + " journal note(s) and cleared " + external + " external record(s).");
                MessageQueue.AddPlayerMessage("Qud Autopilot removed " + removed + " important target journal note(s).");
            }
            else
            {
                string message = "Qud Autopilot removed " + removed
                    + " important target journal note(s), but retained the unreadable external index: "
                    + clearError;
                AutopilotLog.Warn(message);
                Popup.Show(message);
            }
        }

        private static bool TryClearExternalIndex(out int cleared, out string error)
        {
            cleared = 0;
            error = null;
            try
            {
                AutopilotImportantTargetState state = Load();
                cleared = state.Records == null ? 0 : state.Records.Count;
                if (state.Records == null)
                {
                    state.Records = new List<AutopilotImportantTargetRecord>();
                }
                else
                {
                    state.Records.Clear();
                }
                Write(state);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static int DeleteRecordedNotes(bool prompt)
        {
            AutopilotImportantTargetState state = Load();
            int known = state.Records == null ? 0 : state.Records.Count;

            if (prompt)
            {
                string automaticWarning = AutopilotOption.IsImportantTargetJournalNotes
                    ? " Automatic notes are currently ON; disable them first if you do not want visible targets to be noted again on the next player turn."
                    : string.Empty;
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Important Targets"),
                    Intro: "Delete Qud Autopilot important-target journal notes? This only removes notes with Qud Autopilot secret IDs or text prefix."
                        + automaticWarning,
                    Options: new string[] { "Cancel", "Delete notes" });
                if (choice != 1)
                {
                    return -1;
                }
            }

            int removed = 0;
            HashSet<string> deleted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (state.Records != null)
            {
                for (int i = 0; i < state.Records.Count; i++)
                {
                    string secretId = state.Records[i].SecretId;
                    if (string.IsNullOrEmpty(secretId) || !deleted.Add(secretId))
                    {
                        continue;
                    }

                    JournalMapNote note = JournalAPI.GetMapNote(secretId);
                    if (note != null)
                    {
                        JournalAPI.DeleteMapNote(note);
                        removed++;
                    }
                }
            }

            List<JournalMapNote> prefixed = JournalAPI.GetMapNotes(note =>
                note != null
                && !string.IsNullOrEmpty(note.Text)
                && note.Text.StartsWith(NoteTextPrefix, StringComparison.OrdinalIgnoreCase)
                && !AutopilotLocationNotes.IsLocationNoteText(note.Text)).ToList();

            for (int i = 0; i < prefixed.Count; i++)
            {
                JournalMapNote note = prefixed[i];
                if (note == null)
                {
                    continue;
                }

                JournalAPI.DeleteMapNote(note);
                removed++;
            }

            if (known > 0 || removed > 0)
            {
                JournalScreen.ResetRawHash();
            }

            return removed;
        }

        private static bool TryEnsureJournalNote(
            GameObject obj,
            AutopilotImportantTargetKind kind,
            string source,
            bool showMessage,
            out bool created)
        {
            created = false;
            if (obj == null
                || obj.CurrentZone == null
                || kind == AutopilotImportantTargetKind.None
                || !EnsureRuntimeGameSession())
            {
                return false;
            }

            try
            {
                string secretId = MakeSecretId(obj);
                AutopilotImportantTargetState state = Load();
                int recordIndex = FindRecordIndex(state, secretId);
                if (JournalAPI.GetMapNote(secretId) != null)
                {
                    return true;
                }
                if (recordIndex >= 0)
                {
                    // A vanilla note may have been removed manually while the external
                    // index remained. Recreate from current live facts without duplicating.
                    state.Records.RemoveAt(recordIndex);
                }

                string category = CategoryFor(kind);
                string text = BuildNoteText(obj, kind);
                string directName = GetDirectName(obj);
                JournalAPI.AddMapNote(obj.CurrentZone.ZoneID, text, category, secretId: secretId, revealed: true, sold: true, silent: true);
                JournalScreen.ResetRawHash();

                state.Records.Add(new AutopilotImportantTargetRecord
                {
                    SecretId = secretId,
                    ZoneId = obj.CurrentZone.ZoneID,
                    Blueprint = obj.Blueprint ?? string.Empty,
                    DisplayName = directName,
                    Kind = KindLabels(kind),
                    Category = category,
                    Source = source,
                    AddedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                });
                TrimOldRecords(state);
                Write(state);
                created = true;

                if (showMessage)
                {
                    MessageQueue.AddPlayerMessage("Qud Autopilot noted " + directName + " in your journal.");
                }
                else
                {
                    AutopilotLog.Debug("Important target journal note added: " + directName + " [" + KindLabels(kind) + "].");
                }

                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn(
                    "Could not complete important-target note/index update; a vanilla note may already exist and prefix cleanup remains available: "
                    + exception.Message);
                return false;
            }
        }

        private static List<GameObject> CollectVisibleTargets(GameObject actor)
        {
            List<GameObject> targets = new List<GameObject>();
            HashSet<GameObject> seen = new HashSet<GameObject>();
            if (actor == null || actor.CurrentZone == null)
            {
                return targets;
            }

            List<GameObject> objects = actor.CurrentZone.GetObjects();
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject obj = objects[i];
                if (obj == null || obj.IsPlayer() || !obj.IsVisible())
                {
                    continue;
                }

                AutopilotImportantTargetKind kind = Classify(obj);
                if (kind == AutopilotImportantTargetKind.None)
                {
                    continue;
                }

                if (seen.Add(obj))
                {
                    targets.Add(obj);
                }
            }

            targets.Sort((a, b) => string.Compare(
                GetDirectName(a),
                GetDirectName(b),
                StringComparison.OrdinalIgnoreCase));
            return targets;
        }

        private static string BuildTargetReport(List<GameObject> targets)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Important targets");
            builder.AppendLine("Journal auto notes: " + AutopilotOption.IsImportantTargetJournalNotes + " (option is off by default)");
            builder.AppendLine("State file: " + AutopilotPaths.ImportantTargetsFile);
            builder.AppendLine("Visible targets: " + (targets == null ? 0 : targets.Count));
            builder.AppendLine();

            if (targets == null || targets.Count == 0)
            {
                builder.AppendLine("- <none visible>");
                return builder.ToString();
            }

            for (int i = 0; i < targets.Count; i++)
            {
                GameObject target = targets[i];
                AutopilotImportantTargetKind kind = Classify(target);
                builder.AppendLine("- " + GetDirectName(target)
                    + " [" + KindLabels(kind) + "]"
                    + " zone=" + (target.CurrentZone == null ? "<none>" : target.CurrentZone.ZoneID)
                    + " blueprint=" + target.Blueprint);
            }

            return builder.ToString();
        }

        private static string BuildIndexReport()
        {
            AutopilotImportantTargetState state = Load();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Important target note index");
            builder.AppendLine("File: " + AutopilotPaths.ImportantTargetsFile);
            builder.AppendLine("Records: " + (state.Records == null ? 0 : state.Records.Count));
            builder.AppendLine();

            if (state.Records == null || state.Records.Count == 0)
            {
                builder.AppendLine("- <none>");
                return builder.ToString();
            }

            for (int i = 0; i < state.Records.Count; i++)
            {
                AutopilotImportantTargetRecord record = state.Records[i];
                builder.AppendLine("- " + record.DisplayName
                    + " [" + record.Kind + "]"
                    + " category=" + record.Category
                    + " zone=" + record.ZoneId
                    + " blueprint=" + record.Blueprint
                    + " source=" + record.Source
                    + " added=" + record.AddedAtLocal);
            }

            return builder.ToString();
        }

        private static string BuildNoteText(GameObject obj, AutopilotImportantTargetKind kind)
        {
            string name = GetDirectName(obj);
            string relations = BuildReputationSummary(obj);
            return NoteTextPrefix + name + " [" + KindLabels(kind) + "]" + relations;
        }

        private static string BuildReputationSummary(GameObject obj)
        {
            try
            {
                GivesRep givesRep = obj.GetPart<GivesRep>();
                if (givesRep == null)
                {
                    return string.Empty;
                }

                StringBuilder builder = new StringBuilder();
                givesRep.AppendReputationDescription(builder);
                string text = builder.ToString()
                    .Replace("{{C|-----}}", string.Empty)
                    .Replace('\n', ' ')
                    .Trim();
                return string.IsNullOrEmpty(text) ? string.Empty : ": " + text;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string CategoryFor(AutopilotImportantTargetKind kind)
        {
            if ((kind & (AutopilotImportantTargetKind.Legendary | AutopilotImportantTargetKind.Ritual)) != 0)
            {
                return "Legendary Creatures";
            }
            if ((kind & (AutopilotImportantTargetKind.Quest | AutopilotImportantTargetKind.QuestGiver)) != 0)
            {
                return "Quest NPCs";
            }
            if ((kind & AutopilotImportantTargetKind.Merchant) != 0)
            {
                return "Merchants";
            }
            return "Miscellaneous";
        }

        private static string KindLabels(AutopilotImportantTargetKind kind)
        {
            List<string> labels = new List<string>();
            if ((kind & AutopilotImportantTargetKind.Legendary) != 0)
            {
                labels.Add("legendary");
            }
            if ((kind & AutopilotImportantTargetKind.Ritual) != 0)
            {
                labels.Add("ritual");
            }
            if ((kind & AutopilotImportantTargetKind.Merchant) != 0)
            {
                labels.Add("merchant");
            }
            if ((kind & AutopilotImportantTargetKind.Quest) != 0)
            {
                labels.Add("quest");
            }
            else if ((kind & AutopilotImportantTargetKind.QuestGiver) != 0)
            {
                labels.Add("quest-giver");
            }
            if ((kind & AutopilotImportantTargetKind.Trainer) != 0)
            {
                labels.Add("trainer");
            }
            if ((kind & AutopilotImportantTargetKind.Restocker) != 0)
            {
                labels.Add("restocks");
            }
            return labels.Count == 0 ? "none" : string.Join(", ", labels.ToArray());
        }

        private static string MakeSecretId(GameObject obj)
        {
            string zone = obj.CurrentZone == null ? string.Empty : obj.CurrentZone.ZoneID;
            string existingId = AutopilotObjectIdentity.GetExistingId(obj);
            string location = string.Empty;
            try
            {
                if (obj.CurrentCell != null)
                {
                    location = obj.CurrentCell.X + "," + obj.CurrentCell.Y;
                }
            }
            catch
            {
            }
            string raw = !string.IsNullOrEmpty(existingId)
                ? zone + "|id|" + existingId
                : zone + "|" + (obj.Blueprint ?? string.Empty) + "|" + GetDirectName(obj) + "|" + location;
            return "QudAutopilot_ImportantTarget_" + Sanitize(raw);
        }

        private static string GetDirectName(GameObject obj)
        {
            try
            {
                if (obj == null) return "<null>";
                string name = obj.DisplayNameOnlyDirectAndStripped;
                if (string.IsNullOrEmpty(name)) name = obj.DisplayNameOnlyDirect;
                if (string.IsNullOrEmpty(name)) name = obj.Blueprint;
                return string.IsNullOrEmpty(name) ? "<unknown>" : name;
            }
            catch
            {
                return obj == null || string.IsNullOrEmpty(obj.Blueprint)
                    ? "<unknown>"
                    : obj.Blueprint;
            }
        }

        private static bool EnsureRuntimeGameSession()
        {
            string gameId;
            XRLGame game = The.Game;
            if (game == null || !AutopilotPaths.TryGetGameId(game, out gameId))
            {
                return false;
            }
            if (!ReferenceEquals(_runtimeGame, game)
                || !string.Equals(_runtimeGameId, gameId, StringComparison.Ordinal))
            {
                _runtimeGame = game;
                _runtimeGameId = gameId;
                ResetObservationCache();
                _cachedPath = null;
                _cachedState = null;
                _timestamp = DateTime.MinValue;
                _lastStateValid = false;
                _lastStateError = null;
            }
            return true;
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "unknown";
            }

            StringBuilder builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (char.IsLetterOrDigit(ch))
                {
                    builder.Append(ch);
                }
                else
                {
                    builder.Append('_');
                }
            }
            return builder.ToString();
        }

        private static int FindRecordIndex(AutopilotImportantTargetState state, string secretId)
        {
            if (state == null || state.Records == null)
            {
                return -1;
            }

            for (int i = 0; i < state.Records.Count; i++)
            {
                if (string.Equals(state.Records[i].SecretId, secretId, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static void TrimOldRecords(AutopilotImportantTargetState state)
        {
            if (state.Records.Count <= MaxRecords)
            {
                return;
            }

            state.Records.Sort((a, b) => string.Compare(b.AddedAtLocal, a.AddedAtLocal, StringComparison.OrdinalIgnoreCase));
            while (state.Records.Count > MaxRecords)
            {
                state.Records.RemoveAt(state.Records.Count - 1);
            }
        }

        private static AutopilotImportantTargetState Load()
        {
            try
            {
                AutopilotPaths.EnsureDirectories();
                string path = AutopilotPaths.ImportantTargetsFile;
                if (string.IsNullOrEmpty(path))
                {
                    _lastStateValid = false;
                    _lastStateError = "No current vanilla GameID is available.";
                    _cachedPath = null;
                    _cachedState = null;
                    return new AutopilotImportantTargetState();
                }

                AutopilotConfigSnapshot snapshot;
                string error;
                AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                    path,
                    AutopilotConfigKind.State,
                    out snapshot,
                    out error);
                if (status == AutopilotConfigReadStatus.Missing)
                {
                    _lastStateValid = true;
                    _lastStateError = null;
                    _cachedPath = path;
                    _cachedState = new AutopilotImportantTargetState();
                    _timestamp = DateTime.MinValue;
                    return _cachedState;
                }
                if (status == AutopilotConfigReadStatus.Invalid)
                {
                    _lastStateValid = false;
                    _lastStateError = error;
                    AutopilotLog.Warn("Important-target state safe-paused: " + error);
                    return new AutopilotImportantTargetState();
                }
                if (_cachedState != null
                    && string.Equals(_cachedPath, path, StringComparison.OrdinalIgnoreCase)
                    && snapshot.LastWriteTimeUtc == _timestamp)
                {
                    _lastStateValid = true;
                    _lastStateError = null;
                    return _cachedState;
                }

                AutopilotImportantTargetState state =
                    JsonConvert.DeserializeObject<AutopilotImportantTargetState>(snapshot.Content);
                if (state == null)
                {
                    throw new InvalidDataException("Validated important-target state deserialized to null.");
                }
                if (state.Records == null)
                {
                    state.Records = new List<AutopilotImportantTargetRecord>();
                }

                _cachedState = state;
                _cachedPath = path;
                _timestamp = snapshot.LastWriteTimeUtc;
                _lastStateValid = true;
                _lastStateError = null;
                return state;
            }
            catch (Exception exception)
            {
                _lastStateValid = false;
                _lastStateError = exception.Message;
                AutopilotLog.Warn("Could not load important target state: " + exception.Message);
                return new AutopilotImportantTargetState();
            }
        }

        private static void Write(AutopilotImportantTargetState state)
        {
            AutopilotPaths.EnsureDirectories();
            string path = AutopilotPaths.ImportantTargetsFile;
            if (string.IsNullOrEmpty(path))
            {
                throw new InvalidOperationException("Important-target state cannot be written without a current vanilla GameID.");
            }
            if (!_lastStateValid && File.Exists(path))
            {
                throw new InvalidOperationException("Important-target state is invalid and was not overwritten: " + _lastStateError);
            }
            bool written;
            string error;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                path,
                JsonConvert.SerializeObject(state, Formatting.Indented) + Environment.NewLine,
                AutopilotConfigKind.State,
                true,
                out written,
                out error))
            {
                throw new InvalidOperationException(error);
            }
            _cachedState = state;
            _cachedPath = path;
            _timestamp = File.GetLastWriteTimeUtc(path);
            _lastStateValid = true;
            _lastStateError = null;
        }
    }
}
