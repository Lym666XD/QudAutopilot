using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Qud.API;
using XRL;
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
        Restocker = 32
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
        internal const string JournalCreationSafePauseReason = "safe-paused: important-target journal note creation is disabled until observation no longer runs from display-name formatting";

        private static DateTime _timestamp = DateTime.MinValue;
        private static AutopilotImportantTargetState _cachedState;
        private static string _cachedPath;
        private static bool _lastStateValid;
        private static string _lastStateError;
        private static bool _journalCreationPauseLogged;

        internal static bool IsJournalCreationSafePaused
        {
            get { return true; }
        }

        public static AutopilotImportantTargetKind Classify(GameObject obj)
        {
            if (obj == null || !obj.IsCreature || obj.IsPlayer())
            {
                return AutopilotImportantTargetKind.None;
            }

            AutopilotImportantTargetKind kind = AutopilotImportantTargetKind.None;
            if (IsLegendary(obj))
            {
                kind |= AutopilotImportantTargetKind.Legendary;
            }
            if (IsWaterRitualTarget(obj))
            {
                kind |= AutopilotImportantTargetKind.Ritual;
            }
            if (IsMerchantLike(obj))
            {
                kind |= AutopilotImportantTargetKind.Merchant;
            }
            if (IsQuestRelated(obj))
            {
                kind |= AutopilotImportantTargetKind.Quest;
            }
            if (IsTrainerLike(obj))
            {
                kind |= AutopilotImportantTargetKind.Trainer;
            }
            if (IsRestockerLike(obj))
            {
                kind |= AutopilotImportantTargetKind.Restocker;
            }
            return kind;
        }

        public static bool IsQuestRelated(GameObject obj)
        {
            return obj != null
                && (HasAnyTagOrProperty(obj, "QuestItem", "QuestGiver", "SlynthQuestGiver")
                    || obj.HasPart("QuestStarter")
                    || obj.HasPart("CompleteQuestOnTaken"));
        }

        public static void Observe(GameObject obj, AutopilotImportantTargetKind kind, string source)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.ImportantTargetObservation, The.Player)
                || !AutopilotOption.IsImportantTargetsModule
                || !AutopilotOption.IsImportantTargetJournalNotes)
            {
                return;
            }

            if (IsJournalCreationSafePaused)
            {
                LogJournalCreationSafePause(source);
                return;
            }

            TryAddJournalNote(obj, kind, source, force: false, showMessage: false);
        }

        public static void Manage(GameObject actor)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.GameplayCommand, actor))
            {
                int recoveryChoice = Popup.PickOption(
                    Title: "Qud Autopilot Important Targets",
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
                "Preview visible important targets",
                "Add journal notes for visible targets [safe-paused]",
                "Show Qud Autopilot important-target note index",
                "Clear Qud Autopilot important-target journal notes",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: "Qud Autopilot Important Targets",
                Intro: "Journal notes are vanilla map notes. New important-target note creation is currently safe-paused; preview, index, and cleanup remain available.",
                Options: options);

            switch (choice)
            {
                case 0:
                    ShowPreview(actor);
                    break;
                case 1:
                    AddVisibleJournalNotes(actor);
                    break;
                case 2:
                    ShowIndex();
                    break;
                case 3:
                    ClearJournalNotes();
                    break;
            }
        }

        public static string CleanupForUninstall()
        {
            int removed = DeleteRecordedNotes(prompt: false);
            AutopilotImportantTargetState state = Load();
            int external = state.Records.Count;
            state.Records.Clear();
            Write(state);
            return "Important target journal notes removed: " + removed + "; external index records cleared: " + external + ".";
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
            if (IsJournalCreationSafePaused)
            {
                string message = "Qud Autopilot important-target journal note creation is "
                    + JournalCreationSafePauseReason
                    + ". No note or external record was created. Existing notes and the cleanup action are unchanged.";
                AutopilotLog.Warn(message);
                Popup.Show(message);
                return;
            }

            List<GameObject> targets = CollectVisibleTargets(actor);
            if (targets.Count == 0)
            {
                Popup.Show("Qud Autopilot found no visible important targets in the current zone.");
                return;
            }

            if (!AutopilotOption.IsImportantTargetJournalNotes)
            {
                int choice = Popup.PickOption(
                    Title: "Qud Autopilot Important Targets",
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
                if (TryAddJournalNote(target, kind, "manual visible scan", force: true, showMessage: false))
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

            AutopilotImportantTargetState state = Load();
            int external = state.Records.Count;
            state.Records.Clear();
            Write(state);
            AutopilotLog.Info("Important target note cleanup removed " + removed + " journal note(s) and cleared " + external + " external record(s).");
            MessageQueue.AddPlayerMessage("Qud Autopilot removed " + removed + " important target journal note(s).");
        }

        private static int DeleteRecordedNotes(bool prompt)
        {
            AutopilotImportantTargetState state = Load();
            int known = state.Records == null ? 0 : state.Records.Count;

            if (prompt)
            {
                int choice = Popup.PickOption(
                    Title: "Qud Autopilot Important Targets",
                    Intro: "Delete Qud Autopilot important-target journal notes? This only removes notes with Qud Autopilot secret IDs or text prefix.",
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

        private static bool TryAddJournalNote(GameObject obj, AutopilotImportantTargetKind kind, string source, bool force, bool showMessage)
        {
            if (IsJournalCreationSafePaused)
            {
                LogJournalCreationSafePause(source);
                return false;
            }

            if (!force && (!AutopilotOption.IsImportantTargetsModule || !AutopilotOption.IsImportantTargetJournalNotes))
            {
                return false;
            }
            if (obj == null || obj.CurrentZone == null || kind == AutopilotImportantTargetKind.None)
            {
                return false;
            }

            try
            {
                string secretId = MakeSecretId(obj);
                AutopilotImportantTargetState state = Load();
                if (FindRecordIndex(state, secretId) >= 0 || JournalAPI.GetMapNote(secretId) != null)
                {
                    return false;
                }

                string category = CategoryFor(kind);
                string text = BuildNoteText(obj, kind);
                JournalAPI.AddMapNote(obj.CurrentZone.ZoneID, text, category, secretId: secretId, revealed: true, sold: true, silent: true);
                JournalScreen.ResetRawHash();

                state.Records.Add(new AutopilotImportantTargetRecord
                {
                    SecretId = secretId,
                    ZoneId = obj.CurrentZone.ZoneID,
                    Blueprint = obj.Blueprint ?? string.Empty,
                    DisplayName = AutopilotItemFacts.GetCleanDisplayName(obj),
                    Kind = KindLabels(kind),
                    Category = category,
                    Source = source,
                    AddedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                });
                TrimOldRecords(state);
                Write(state);

                if (showMessage)
                {
                    MessageQueue.AddPlayerMessage("Qud Autopilot noted " + AutopilotItemFacts.GetCleanDisplayName(obj) + " in your journal.");
                }
                else
                {
                    AutopilotLog.Debug("Important target journal note added: " + AutopilotItemFacts.GetCleanDisplayName(obj) + " [" + KindLabels(kind) + "].");
                }

                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not add important target journal note: " + exception.Message);
                return false;
            }
        }

        private static List<GameObject> CollectVisibleTargets(GameObject actor)
        {
            List<GameObject> targets = new List<GameObject>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (actor == null || actor.CurrentZone == null)
            {
                return targets;
            }

            List<GameObject> objects = actor.CurrentZone.GetObjects();
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject obj = objects[i];
                if (obj == null || obj.IsPlayer() || !obj.IsCreature || !obj.IsVisible())
                {
                    continue;
                }

                AutopilotImportantTargetKind kind = Classify(obj);
                if (kind == AutopilotImportantTargetKind.None)
                {
                    continue;
                }

                string key = obj.ID ?? obj.Blueprint + ":" + AutopilotItemFacts.GetCleanDisplayName(obj);
                if (seen.Add(key))
                {
                    targets.Add(obj);
                }
            }

            targets.Sort((a, b) => string.Compare(AutopilotItemFacts.GetCleanDisplayName(a), AutopilotItemFacts.GetCleanDisplayName(b), StringComparison.OrdinalIgnoreCase));
            return targets;
        }

        private static string BuildTargetReport(List<GameObject> targets)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Important targets");
            builder.AppendLine("Journal note creation: " + JournalCreationSafePauseReason);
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
                builder.AppendLine("- " + AutopilotItemFacts.GetCleanDisplayName(target)
                    + " [" + KindLabels(kind) + "]"
                    + " zone=" + (target.CurrentZone == null ? "<none>" : target.CurrentZone.ZoneID)
                    + " blueprint=" + target.Blueprint);
            }

            return builder.ToString();
        }

        private static void LogJournalCreationSafePause(string source)
        {
            if (_journalCreationPauseLogged)
            {
                return;
            }

            _journalCreationPauseLogged = true;
            AutopilotLog.Warn("Important-target journal note creation "
                + JournalCreationSafePauseReason
                + "; no note or external record was created"
                + (string.IsNullOrEmpty(source) ? "." : " (source: " + source + ")."));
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

        private static bool IsLegendary(GameObject obj)
        {
            return TagEquals(obj, "Role", "Hero");
        }

        private static bool IsWaterRitualTarget(GameObject obj)
        {
            return obj.HasPart<GivesRep>()
                || HasAnyTagOrProperty(obj, "WaterRitualLiquid", "WaterRitualRecord", "ShowWaterRitualTagName")
                || !string.IsNullOrEmpty(SafeGetxTag(obj, "WaterRitual"));
        }

        private static bool IsMerchantLike(GameObject obj)
        {
            return HasAnyTagOrProperty(obj, "Merchant")
                || IsRestockerLike(obj)
                || BlueprintContains(obj, "Merchant")
                || BlueprintContains(obj, "Trader")
                || BlueprintEquals(obj, "Mafeo")
                || BlueprintEquals(obj, "MafeoCopy")
                || BlueprintEquals(obj, "Wild Water Merchant")
                || BlueprintEquals(obj, "Wild Watervine Merchant")
                || BlueprintEquals(obj, "Tillifergaewicz");
        }

        private static bool IsRestockerLike(GameObject obj)
        {
            return obj != null
                && (obj.HasPart<GenericInventoryRestocker>() || obj.HasPart("Restocker"));
        }

        private static bool IsTrainerLike(GameObject obj)
        {
            return HasAnyTagOrProperty(obj,
                "SkillTrainer",
                "Trainer",
                "Teaches",
                "TeachesSkill",
                "TeachSkill",
                "TrainSkill",
                "Training");
        }

        private static string BuildNoteText(GameObject obj, AutopilotImportantTargetKind kind)
        {
            string name = AutopilotItemFacts.GetCleanDisplayName(obj);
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
            if ((kind & AutopilotImportantTargetKind.Quest) != 0)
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
            string raw = zone + "|" + (obj.Blueprint ?? string.Empty) + "|" + AutopilotItemFacts.GetCleanDisplayName(obj);
            return "QudAutopilot_ImportantTarget_" + Sanitize(raw);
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

        private static bool HasAnyTagOrProperty(GameObject obj, params string[] names)
        {
            if (obj == null || names == null)
            {
                return false;
            }

            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                if (!string.IsNullOrEmpty(name) && obj.HasTagOrProperty(name))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TagEquals(GameObject obj, string tag, string value)
        {
            string found = SafeGetTag(obj, tag);
            return !string.IsNullOrEmpty(found) && string.Equals(found, value, StringComparison.OrdinalIgnoreCase);
        }

        private static bool BlueprintEquals(GameObject obj, string value)
        {
            return obj != null
                && !string.IsNullOrEmpty(obj.Blueprint)
                && string.Equals(obj.Blueprint, value, StringComparison.OrdinalIgnoreCase);
        }

        private static bool BlueprintContains(GameObject obj, string value)
        {
            return obj != null
                && !string.IsNullOrEmpty(obj.Blueprint)
                && obj.Blueprint.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string SafeGetTag(GameObject obj, string tag)
        {
            try
            {
                return obj == null ? null : obj.GetTag(tag, null);
            }
            catch
            {
                return null;
            }
        }

        private static string SafeGetxTag(GameObject obj, string tag)
        {
            try
            {
                return obj == null ? null : obj.GetxTag(tag, null, null);
            }
            catch
            {
                return null;
            }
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
