using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class AppearanceBaselineRecord
    {
        [JsonProperty(Required = Required.AllowNull)]
        public string Tile { get; set; }

        [JsonProperty(Required = Required.AllowNull)]
        public string ColorString { get; set; }

        [JsonProperty(Required = Required.AllowNull)]
        public string TileColor { get; set; }

        [JsonProperty(Required = Required.AllowNull)]
        public string DetailColor { get; set; }

        [JsonProperty(Required = Required.AllowNull)]
        public string RenderString { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Blueprint { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Subtype { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string GameBuild { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string CatalogProvenance { get; set; }
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class AppearanceBaselineStateFile
    {
        public AppearanceBaselineStateFile()
        {
            SchemaVersion = AppearanceStateStore.CurrentSchemaVersion;
            Games = new Dictionary<string, AppearanceBaselineRecord>(StringComparer.Ordinal);
        }

        [JsonProperty(Required = Required.Always)]
        public int SchemaVersion { get; set; }

        [JsonProperty(Required = Required.Always)]
        public Dictionary<string, AppearanceBaselineRecord> Games { get; set; }
    }

    internal static class AppearanceStateStore
    {
        public const int CurrentSchemaVersion = 1;

        private const int MaximumGameIdLength = 512;
        private const int MaximumMetadataLength = 4096;
        private const int MaximumRenderFieldLength = 4096;
        private const int MaximumGameRecords = 4096;
        private const int MaximumStateFileBytes = 1024 * 1024;
        private const int MaximumJsonDepth = 32;
        private static readonly object Sync = new object();
        private static readonly UTF8Encoding Utf8WithoutBom = new UTF8Encoding(false, true);
        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            TypeNameHandling = TypeNameHandling.None
        };

        public static string FilePath => AutopilotPaths.AppearanceBaselineStateFile;

        public static AppearanceBaselineRecord CaptureBaseline(
            GameObject player,
            string gameBuild,
            string catalogProvenance)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }
            if (!player.IsOriginalPlayerBody())
            {
                throw new InvalidOperationException("Appearance baselines may only be captured from the original player body.");
            }

            Render render = player.Render;
            if (render == null)
            {
                throw new InvalidOperationException("The original player body has no Render part.");
            }

            AppearanceBaselineRecord baseline = new AppearanceBaselineRecord
            {
                Tile = render.Tile,
                ColorString = render.ColorString,
                TileColor = render.TileColor,
                DetailColor = render.DetailColor,
                RenderString = render.RenderString,
                Blueprint = player.Blueprint,
                Subtype = player.GetSubtype(),
                GameBuild = gameBuild,
                CatalogProvenance = catalogProvenance
            };
            ValidateBaseline(baseline);
            return baseline;
        }

        public static bool MatchesPlayerIdentity(AppearanceBaselineRecord baseline, GameObject player)
        {
            return baseline != null
                && player != null
                && player.IsOriginalPlayerBody()
                && string.Equals(baseline.Blueprint, player.Blueprint, StringComparison.Ordinal)
                && string.Equals(baseline.Subtype, player.GetSubtype(), StringComparison.Ordinal);
        }

        // False means only "no file" or "no record". Malformed and unsupported files throw.
        public static bool TryGetBaseline(string gameId, out AppearanceBaselineRecord baseline)
        {
            ValidateGameId(gameId);
            lock (Sync)
            {
                if (!File.Exists(FilePath))
                {
                    baseline = null;
                    return false;
                }

                AppearanceBaselineStateFile state = LoadStateStrict();
                AppearanceBaselineRecord stored;
                if (!state.Games.TryGetValue(gameId, out stored))
                {
                    baseline = null;
                    return false;
                }

                baseline = CloneBaseline(stored);
                return true;
            }
        }

        public static AppearanceBaselineRecord GetBaseline(string gameId)
        {
            AppearanceBaselineRecord baseline;
            if (!TryGetBaseline(gameId, out baseline))
            {
                throw new KeyNotFoundException("No appearance baseline is stored for GameID '" + gameId + "'.");
            }
            return baseline;
        }

        // Existing records are returned unchanged and are never overwritten.
        public static bool TryCreateBaseline(
            string gameId,
            AppearanceBaselineRecord baseline,
            out AppearanceBaselineRecord storedBaseline)
        {
            ValidateGameId(gameId);
            ValidateBaseline(baseline);
            AppearanceBaselineRecord candidate = CloneBaseline(baseline);

            lock (Sync)
            {
                AutopilotPaths.EnsureDirectories();
                using (FileStream interprocessLock = AcquireInterprocessLock())
                {
                    bool destinationAlreadyExists = File.Exists(FilePath);
                    AppearanceBaselineStateFile state = destinationAlreadyExists
                        ? LoadStateStrict()
                        : new AppearanceBaselineStateFile();
                    AppearanceBaselineRecord existing;
                    if (state.Games.TryGetValue(gameId, out existing))
                    {
                        storedBaseline = CloneBaseline(existing);
                        return false;
                    }

                    state.Games.Add(gameId, candidate);
                    SaveStateAtomic(state, destinationAlreadyExists);
                    storedBaseline = CloneBaseline(candidate);
                    return true;
                }
            }
        }

        public static AppearanceBaselineRecord CreateBaseline(
            string gameId,
            AppearanceBaselineRecord baseline)
        {
            AppearanceBaselineRecord stored;
            if (!TryCreateBaseline(gameId, baseline, out stored))
            {
                throw new InvalidOperationException(
                    "An appearance baseline already exists for GameID '" + gameId + "' and was not overwritten.");
            }
            return stored;
        }

        private static AppearanceBaselineStateFile LoadStateStrict()
        {
            FileInfo info = new FileInfo(FilePath);
            if (info.Length > MaximumStateFileBytes)
            {
                throw new InvalidDataException(
                    "The appearance baseline state file exceeds " + MaximumStateFileBytes + " bytes.");
            }

            string json = File.ReadAllText(FilePath, Utf8WithoutBom);
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("The appearance baseline state file is empty.");
            }

            AppearanceBaselineStateFile state;
            try
            {
                RejectDuplicateJsonProperties(json);
                state = JsonConvert.DeserializeObject<AppearanceBaselineStateFile>(json, SerializerSettings);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("The appearance baseline state file is not valid JSON for this schema.", exception);
            }

            ValidateState(state);

            // Json.NET does not preserve the constructor's comparer when it replaces the dictionary.
            Dictionary<string, AppearanceBaselineRecord> ordinalGames =
                new Dictionary<string, AppearanceBaselineRecord>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, AppearanceBaselineRecord> pair in state.Games)
            {
                ordinalGames.Add(pair.Key, pair.Value);
            }
            state.Games = ordinalGames;
            return state;
        }

        private static FileStream AcquireInterprocessLock()
        {
            return new FileStream(
                FilePath + ".lock",
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None);
        }

        private static void RejectDuplicateJsonProperties(string json)
        {
            Stack<HashSet<string>> objectProperties = new Stack<HashSet<string>>();
            bool sawRoot = false;
            bool completedRoot = false;
            using (StringReader input = new StringReader(json))
            using (JsonTextReader reader = new JsonTextReader(input))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.MaxDepth = MaximumJsonDepth;
                while (reader.Read())
                {
                    if (reader.TokenType == JsonToken.Comment)
                    {
                        throw new JsonReaderException("Comments are not allowed in the appearance baseline state file.");
                    }
                    if (!sawRoot)
                    {
                        if (reader.TokenType != JsonToken.StartObject)
                        {
                            throw new JsonReaderException("The appearance baseline state root must be an object.");
                        }
                        sawRoot = true;
                    }
                    else if (completedRoot)
                    {
                        throw new JsonReaderException("The appearance baseline state file contains trailing JSON content.");
                    }

                    if (reader.TokenType == JsonToken.StartObject)
                    {
                        objectProperties.Push(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    }
                    else if (reader.TokenType == JsonToken.PropertyName)
                    {
                        if (objectProperties.Count == 0)
                        {
                            throw new JsonReaderException("A JSON property appeared outside an object.");
                        }
                        string propertyName = reader.Value as string;
                        if (propertyName == null || !objectProperties.Peek().Add(propertyName))
                        {
                            throw new JsonReaderException(
                                "The appearance baseline state file contains a duplicate property: "
                                + (propertyName ?? "<null>") + ".");
                        }
                    }
                    else if (reader.TokenType == JsonToken.EndObject)
                    {
                        if (objectProperties.Count == 0)
                        {
                            throw new JsonReaderException("A JSON object ended without a matching start.");
                        }
                        objectProperties.Pop();
                        if (objectProperties.Count == 0)
                        {
                            completedRoot = true;
                        }
                    }
                }
            }

            if (!sawRoot || !completedRoot || objectProperties.Count != 0)
            {
                throw new JsonReaderException("The appearance baseline state file is incomplete.");
            }
        }

        private static void SaveStateAtomic(
            AppearanceBaselineStateFile state,
            bool replaceExistingDestination)
        {
            ValidateState(state);
            AutopilotPaths.EnsureDirectories();

            string destinationPath = FilePath;
            string directory = Path.GetDirectoryName(destinationPath);
            if (string.IsNullOrEmpty(directory))
            {
                throw new InvalidOperationException("The appearance baseline state path has no parent directory.");
            }

            string temporaryPath = Path.Combine(
                directory,
                "." + Path.GetFileName(destinationPath) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                string json = JsonConvert.SerializeObject(state, Formatting.Indented, SerializerSettings)
                    + Environment.NewLine;
                byte[] bytes = Utf8WithoutBom.GetBytes(json);
                if (bytes.Length > MaximumStateFileBytes)
                {
                    throw new InvalidDataException(
                        "The appearance baseline state file would exceed " + MaximumStateFileBytes + " bytes.");
                }
                using (FileStream stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (replaceExistingDestination)
                {
                    File.Replace(temporaryPath, destinationPath, null);
                }
                else
                {
                    File.Move(temporaryPath, destinationPath);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    try
                    {
                        File.Delete(temporaryPath);
                    }
                    catch (Exception exception)
                    {
                        AutopilotLog.WarnOnce(
                            "appearance-baseline-temp-cleanup",
                            "An unused appearance baseline temporary file could not be removed.",
                            exception);
                    }
                }
            }
        }

        private static void ValidateState(AppearanceBaselineStateFile state)
        {
            if (state == null)
            {
                throw new InvalidDataException("The appearance baseline state file contains no object.");
            }
            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    "Unsupported appearance baseline schema version " + state.SchemaVersion
                    + "; expected " + CurrentSchemaVersion + ".");
            }
            if (state.Games == null)
            {
                throw new InvalidDataException("The appearance baseline state file has no Games map.");
            }
            if (state.Games.Count > MaximumGameRecords)
            {
                throw new InvalidDataException(
                    "The appearance baseline state file contains too many game records.");
            }

            foreach (KeyValuePair<string, AppearanceBaselineRecord> pair in state.Games)
            {
                try
                {
                    ValidateGameId(pair.Key);
                    ValidateBaseline(pair.Value);
                }
                catch (Exception exception)
                {
                    throw new InvalidDataException(
                        "The appearance baseline state file contains an invalid game record.",
                        exception);
                }
            }
        }

        private static void ValidateGameId(string gameId)
        {
            if (string.IsNullOrWhiteSpace(gameId))
            {
                throw new ArgumentException("A non-empty GameID is required.", nameof(gameId));
            }
            if (gameId.Length > MaximumGameIdLength)
            {
                throw new ArgumentException("The GameID is unexpectedly long.", nameof(gameId));
            }
        }

        private static void ValidateBaseline(AppearanceBaselineRecord baseline)
        {
            if (baseline == null)
            {
                throw new ArgumentNullException(nameof(baseline));
            }
            RequireMetadata(baseline.Blueprint, nameof(baseline.Blueprint));
            RequireMetadata(baseline.Subtype, nameof(baseline.Subtype));
            RequireMetadata(baseline.GameBuild, nameof(baseline.GameBuild));
            RequireMetadata(baseline.CatalogProvenance, nameof(baseline.CatalogProvenance));
            CheckOptionalLength(baseline.Tile, nameof(baseline.Tile), MaximumRenderFieldLength);
            CheckOptionalLength(baseline.ColorString, nameof(baseline.ColorString), MaximumRenderFieldLength);
            CheckOptionalLength(baseline.TileColor, nameof(baseline.TileColor), MaximumRenderFieldLength);
            CheckOptionalLength(baseline.DetailColor, nameof(baseline.DetailColor), MaximumRenderFieldLength);
            CheckOptionalLength(baseline.RenderString, nameof(baseline.RenderString), MaximumRenderFieldLength);
            if (string.IsNullOrWhiteSpace(baseline.Tile)
                && string.IsNullOrWhiteSpace(baseline.RenderString))
            {
                throw new InvalidDataException(
                    "An appearance baseline must contain either a Tile or a RenderString.");
            }
        }

        private static void RequireMetadata(string value, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidDataException(fieldName + " is required in an appearance baseline.");
            }
            if (value.Length > MaximumMetadataLength)
            {
                throw new InvalidDataException(fieldName + " is unexpectedly long in an appearance baseline.");
            }
        }

        private static void CheckOptionalLength(string value, string fieldName, int maximumLength)
        {
            if (value != null && value.Length > maximumLength)
            {
                throw new InvalidDataException(fieldName + " is unexpectedly long in an appearance baseline.");
            }
        }

        private static AppearanceBaselineRecord CloneBaseline(AppearanceBaselineRecord source)
        {
            return new AppearanceBaselineRecord
            {
                Tile = source.Tile,
                ColorString = source.ColorString,
                TileColor = source.TileColor,
                DetailColor = source.DetailColor,
                RenderString = source.RenderString,
                Blueprint = source.Blueprint,
                Subtype = source.Subtype,
                GameBuild = source.GameBuild,
                CatalogProvenance = source.CatalogProvenance
            };
        }
    }
}
