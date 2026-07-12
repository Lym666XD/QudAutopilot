using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QudAutopilot
{
    internal enum AutopilotConfigKind
    {
        Rule,
        AutomationSettings,
        Profile,
        Liquids,
        State,
        Text
    }

    internal enum AutopilotConfigReadStatus
    {
        Missing,
        Valid,
        Invalid
    }

    /// <summary>
    /// Immutable bytes-as-text captured after strict validation. A caller keeps one snapshot
    /// for an entire preview/run so a mid-action edit cannot widen the selected objects.
    /// </summary>
    internal sealed class AutopilotConfigSnapshot
    {
        public readonly string Path;
        public readonly string Content;
        public readonly string Sha256;
        public readonly DateTime LastWriteTimeUtc;
        public readonly long Length;
        public readonly bool IsLastKnownGood;

        public AutopilotConfigSnapshot(
            string path,
            string content,
            string sha256,
            DateTime lastWriteTimeUtc,
            long length,
            bool isLastKnownGood)
        {
            Path = path;
            Content = content;
            Sha256 = sha256;
            LastWriteTimeUtc = lastWriteTimeUtc;
            Length = length;
            IsLastKnownGood = isLastKnownGood;
        }
    }

    internal static class AutopilotConfigRepository
    {
        private const int MaxJsonBytes = 1024 * 1024;
        private const int MaxJsonDepth = 32;
        private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(false);
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, Dictionary<AutopilotConfigKind, CacheEntry>> Cache =
            new Dictionary<string, Dictionary<AutopilotConfigKind, CacheEntry>>(StringComparer.OrdinalIgnoreCase);

        private sealed class CacheEntry
        {
            public readonly DateTime LastWriteTimeUtc;
            public readonly long Length;
            public readonly AutopilotConfigReadStatus Status;
            public readonly AutopilotConfigSnapshot Snapshot;
            public readonly string Error;

            public CacheEntry(
                DateTime lastWriteTimeUtc,
                long length,
                AutopilotConfigReadStatus status,
                AutopilotConfigSnapshot snapshot,
                string error)
            {
                LastWriteTimeUtc = lastWriteTimeUtc;
                Length = length;
                Status = status;
                Snapshot = snapshot;
                Error = error;
            }
        }

        public static AutopilotConfigReadStatus ReadSnapshot(
            string path,
            AutopilotConfigKind kind,
            out AutopilotConfigSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "Configuration path is unavailable.";
                return AutopilotConfigReadStatus.Missing;
            }

            try
            {
                string fullPath = Path.GetFullPath(path);
                if (!File.Exists(fullPath))
                {
                    Invalidate(fullPath);
                    error = "File is missing: " + fullPath;
                    return AutopilotConfigReadStatus.Missing;
                }

                FileInfo info = new FileInfo(fullPath);
                lock (CacheLock)
                {
                    Dictionary<AutopilotConfigKind, CacheEntry> byKind;
                    CacheEntry cached;
                    if (Cache.TryGetValue(fullPath, out byKind)
                        && byKind.TryGetValue(kind, out cached)
                        && cached.LastWriteTimeUtc == info.LastWriteTimeUtc
                        && cached.Length == info.Length)
                    {
                        snapshot = cached.Snapshot;
                        error = cached.Error;
                        return cached.Status;
                    }
                }

                string primaryError;
                bool cacheableFailure;
                DateTime failureLastWriteTimeUtc;
                long failureLength;
                if (!TryReadAndValidate(
                    fullPath,
                    kind,
                    false,
                    out snapshot,
                    out primaryError,
                    out cacheableFailure,
                    out failureLastWriteTimeUtc,
                    out failureLength))
                {
                    if (cacheableFailure)
                    {
                        StoreCacheEntry(
                            fullPath,
                            kind,
                            new CacheEntry(
                                failureLastWriteTimeUtc,
                                failureLength,
                                AutopilotConfigReadStatus.Invalid,
                                null,
                                primaryError));
                    }
                    else
                    {
                        // Sharing violations, replacement races, and other I/O failures are
                        // retryable. Do not turn them into a stable negative generation.
                        Invalidate(fullPath);
                    }
                    error = primaryError;
                    return AutopilotConfigReadStatus.Invalid;
                }

                StoreCacheEntry(
                    fullPath,
                    kind,
                    new CacheEntry(
                        snapshot.LastWriteTimeUtc,
                        snapshot.Length,
                        AutopilotConfigReadStatus.Valid,
                        snapshot,
                        null));
                if (kind != AutopilotConfigKind.Text)
                {
                    TryRefreshLastKnownGood(fullPath, snapshot.Content);
                }
                return AutopilotConfigReadStatus.Valid;
            }
            catch (Exception exception)
            {
                error = "Failed to inspect " + path + ": " + exception.Message;
                return AutopilotConfigReadStatus.Invalid;
            }
        }

        // LKG is diagnostic and explicit recovery only. Runtime action selection never calls
        // this method automatically after an invalid primary file.
        public static bool TryReadLastKnownGoodSnapshot(
            string activePath,
            AutopilotConfigKind kind,
            out AutopilotConfigSnapshot snapshot,
            out string error)
        {
            if (string.IsNullOrWhiteSpace(activePath))
            {
                snapshot = null;
                error = "Active path is unavailable.";
                return false;
            }
            return TryReadAndValidate(
                AutopilotPaths.GetLastKnownGoodFile(activePath),
                kind,
                true,
                out snapshot,
                out error);
        }

        public static bool TryWriteValidatedJson(
            string path,
            string content,
            AutopilotConfigKind kind,
            bool overwriteExisting,
            out bool written,
            out string error)
        {
            written = false;
            error = null;
            if (kind == AutopilotConfigKind.Text)
            {
                error = "TryWriteValidatedJson requires a JSON kind.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "Destination path is unavailable.";
                return false;
            }
            if (File.Exists(path) && !overwriteExisting)
            {
                if (!TryValidateFile(path, kind, out error))
                {
                    error = "Existing file is invalid and was not overwritten: " + error;
                    return false;
                }
                return true;
            }
            if (!TryValidateJson(content, kind, path, out error))
            {
                return false;
            }

            string normalized = EnsureTrailingNewLine(content);
            try
            {
                WriteAllTextAtomic(path, normalized, true);
                Invalidate(path);
                written = true;
            }
            catch (Exception exception)
            {
                error = "Primary atomic write failed for " + path + ": " + exception.Message;
                return false;
            }

            try
            {
                WriteLastKnownGood(path, normalized);
            }
            catch (Exception exception)
            {
                TryLogLastKnownGoodWarning(path, exception);
            }
            return true;
        }

        public static void WriteAllTextAtomic(string path, string content, bool keepSingleBackup)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A destination path is required.", "path");
            }
            string directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory))
            {
                throw new InvalidOperationException("Destination has no parent directory: " + path);
            }

            Directory.CreateDirectory(directory);
            string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
            string backup = keepSingleBackup ? path + ".bak" : null;
            string previousBackup = keepSingleBackup ? backup + ".previous" : null;
            bool movedPreviousBackup = false;
            try
            {
                WriteDurableText(temporary, content ?? string.Empty);
                if (!File.Exists(path))
                {
                    File.Move(temporary, path);
                    temporary = null;
                    return;
                }

                if (keepSingleBackup && File.Exists(backup))
                {
                    if (File.Exists(previousBackup))
                    {
                        File.Delete(previousBackup);
                    }
                    File.Move(backup, previousBackup);
                    movedPreviousBackup = true;
                }

                try
                {
                    File.Replace(temporary, path, backup);
                    temporary = null;
                }
                catch
                {
                    if (movedPreviousBackup && !File.Exists(backup) && File.Exists(previousBackup))
                    {
                        File.Move(previousBackup, backup);
                    }
                    throw;
                }

                if (movedPreviousBackup && File.Exists(previousBackup))
                {
                    TryDeleteCommittedBackupRemainder(path, previousBackup);
                }
            }
            finally
            {
                if (!string.IsNullOrEmpty(temporary) && File.Exists(temporary))
                {
                    try
                    {
                        File.Delete(temporary);
                    }
                    catch
                    {
                    }
                }
            }
        }

        public static void CopyFileVerified(string source, string target, bool overwrite)
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
            {
                throw new ArgumentException("Source and target paths are required.");
            }
            if (!File.Exists(source))
            {
                throw new FileNotFoundException("Migration source is missing.", source);
            }
            if (File.Exists(target) && !overwrite)
            {
                throw new IOException("Migration target already exists: " + target);
            }

            string directory = Path.GetDirectoryName(target);
            Directory.CreateDirectory(directory);
            string temporary = target + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, temporary, false);
                string sourceHash = ComputeFileSha256(source);
                string copyHash = ComputeFileSha256(temporary);
                if (!sourceHash.Equals(copyHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException("Backup hash mismatch for " + source);
                }
                if (File.Exists(target))
                {
                    File.Replace(temporary, target, null);
                }
                else
                {
                    File.Move(temporary, target);
                }
                temporary = null;
            }
            finally
            {
                if (!string.IsNullOrEmpty(temporary) && File.Exists(temporary))
                {
                    try
                    {
                        File.Delete(temporary);
                    }
                    catch
                    {
                    }
                }
            }
        }

        public static bool TryValidateFile(string path, AutopilotConfigKind kind, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    error = "File is missing: " + path;
                    return false;
                }
                if (kind == AutopilotConfigKind.Text)
                {
                    return true;
                }
                return TryValidateJson(ReadJsonFileStrict(path), kind, path, out error);
            }
            catch (Exception exception)
            {
                error = "Failed to read " + path + ": " + exception.Message;
                return false;
            }
        }

        public static bool TryValidateJson(string content, AutopilotConfigKind kind, out string error)
        {
            return TryValidateJson(content, kind, null, out error);
        }

        public static bool TryValidateJson(string content, AutopilotConfigKind kind, string sourcePath, out string error)
        {
            error = null;
            JObject root;
            if (!TryParseStrictObject(content, out root, out error))
            {
                return false;
            }

            if (kind == AutopilotConfigKind.State)
            {
                // Diagnostic/state files own separate schemas (for example test-matrix v2).
                // Their concrete readers validate those models; this repository only guarantees
                // strict JSON syntax and an object root for the generic State kind.
                return true;
            }

            int version;
            if (!TryGetInteger(root, "version", out version)
                || (kind == AutopilotConfigKind.AutomationSettings
                    ? (version != 1 && version != 2 && version != 3)
                    : version != 1))
            {
                error = kind == AutopilotConfigKind.AutomationSettings
                    ? "Unsupported or missing automation-settings version; expected integer version 1, 2, or 3."
                    : "Unsupported or missing version; expected integer version 1.";
                return false;
            }

            switch (kind)
            {
                case AutopilotConfigKind.Rule:
                    return ValidateRuleFile(root, sourcePath, out error);
                case AutopilotConfigKind.AutomationSettings:
                    return ValidateAutomationSettings(root, out error);
                case AutopilotConfigKind.Profile:
                    return ValidateProfile(root, out error);
                case AutopilotConfigKind.Liquids:
                    return ValidateLiquids(root, out error);
                default:
                    error = "Unsupported JSON configuration kind: " + kind;
                    return false;
            }
        }

        public static string ComputeSha256(string content)
        {
            return ComputeSha256(Utf8WithoutBom.GetBytes(content ?? string.Empty));
        }

        public static string ComputeFileSha256(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(stream));
            }
        }

        private static string ComputeSha256(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(bytes));
            }
        }

        private static string ToHex(byte[] hash)
        {
            StringBuilder builder = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        private static bool TryReadAndValidate(
            string path,
            AutopilotConfigKind kind,
            bool isLastKnownGood,
            out AutopilotConfigSnapshot snapshot,
            out string error)
        {
            bool ignored;
            DateTime ignoredTime;
            long ignoredLength;
            return TryReadAndValidate(
                path,
                kind,
                isLastKnownGood,
                out snapshot,
                out error,
                out ignored,
                out ignoredTime,
                out ignoredLength);
        }

        private static bool TryReadAndValidate(
            string path,
            AutopilotConfigKind kind,
            bool isLastKnownGood,
            out AutopilotConfigSnapshot snapshot,
            out string error,
            out bool cacheableFailure,
            out DateTime failureLastWriteTimeUtc,
            out long failureLength)
        {
            snapshot = null;
            error = null;
            cacheableFailure = false;
            failureLastWriteTimeUtc = DateTime.MinValue;
            failureLength = -1;
            try
            {
                FileInfo before = new FileInfo(path);
                before.Refresh();
                if (!before.Exists)
                {
                    error = "File is missing: " + path;
                    return false;
                }

                DateTime beforeLastWriteTimeUtc = before.LastWriteTimeUtc;
                long beforeLength = before.Length;
                byte[] bytes = null;
                string content = null;
                string stableValidationError = null;

                if (kind != AutopilotConfigKind.Text && beforeLength > MaxJsonBytes)
                {
                    stableValidationError = path + ": JSON exceeds " + MaxJsonBytes + " bytes.";
                }
                else
                {
                    bytes = File.ReadAllBytes(path);
                    if (bytes.LongLength != beforeLength)
                    {
                        error = "File changed while it was being read: " + path;
                        return false;
                    }
                    try
                    {
                        content = DecodeStrictUtf8(bytes);
                    }
                    catch (DecoderFallbackException exception)
                    {
                        stableValidationError = path + ": invalid UTF-8: " + exception.Message;
                    }
                    if (stableValidationError == null
                        && kind != AutopilotConfigKind.Text)
                    {
                        string validationError;
                        if (!TryValidateJson(content, kind, path, out validationError))
                        {
                            stableValidationError = path + ": " + validationError;
                        }
                    }
                }

                DateTime confirmedLastWriteTimeUtc;
                long confirmedLength;
                if (!TryConfirmFileGeneration(
                    path,
                    beforeLastWriteTimeUtc,
                    beforeLength,
                    out confirmedLastWriteTimeUtc,
                    out confirmedLength))
                {
                    error = "File changed while it was being read or validated: " + path;
                    return false;
                }

                if (stableValidationError != null)
                {
                    error = stableValidationError;
                    cacheableFailure = true;
                    failureLastWriteTimeUtc = confirmedLastWriteTimeUtc;
                    failureLength = confirmedLength;
                    return false;
                }

                snapshot = new AutopilotConfigSnapshot(
                    path,
                    content,
                    ComputeSha256(bytes),
                    confirmedLastWriteTimeUtc,
                    confirmedLength,
                    isLastKnownGood);
                return true;
            }
            catch (Exception exception)
            {
                error = "Failed to read " + path + ": " + exception.Message;
                return false;
            }
        }

        private static bool TryConfirmFileGeneration(
            string path,
            DateTime expectedLastWriteTimeUtc,
            long expectedLength,
            out DateTime actualLastWriteTimeUtc,
            out long actualLength)
        {
            FileInfo after = new FileInfo(path);
            after.Refresh();
            if (!after.Exists)
            {
                actualLastWriteTimeUtc = DateTime.MinValue;
                actualLength = -1;
                return false;
            }
            actualLastWriteTimeUtc = after.LastWriteTimeUtc;
            actualLength = after.Length;
            return actualLastWriteTimeUtc == expectedLastWriteTimeUtc
                && actualLength == expectedLength;
        }

        private static string DecodeStrictUtf8(byte[] bytes)
        {
            Encoding strict = new UTF8Encoding(false, true);
            string value = strict.GetString(bytes ?? new byte[0]);
            return value.Length > 0 && value[0] == '\ufeff' ? value.Substring(1) : value;
        }

        internal static string ReadJsonFileStrict(string path)
        {
            FileInfo info = new FileInfo(path);
            if (info.Length > MaxJsonBytes)
            {
                throw new InvalidDataException("JSON exceeds " + MaxJsonBytes + " bytes: " + path);
            }
            return DecodeStrictUtf8(File.ReadAllBytes(path));
        }

        internal static bool TryParseStrictObject(string content, out JObject root, out string error)
        {
            root = null;
            error = null;
            try
            {
                if (Utf8WithoutBom.GetByteCount(content ?? string.Empty) > MaxJsonBytes)
                {
                    error = "JSON exceeds " + MaxJsonBytes + " bytes.";
                    return false;
                }
                using (StringReader stringReader = new StringReader(content ?? string.Empty))
                using (JsonTextReader reader = new JsonTextReader(stringReader))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    reader.MaxDepth = MaxJsonDepth;
                    JToken token = JToken.ReadFrom(reader, new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
                        CommentHandling = CommentHandling.Ignore,
                        LineInfoHandling = LineInfoHandling.Load
                    });
                    root = token as JObject;
                    if (root == null)
                    {
                        error = "JSON root must be an object.";
                        return false;
                    }
                    if (reader.Read())
                    {
                        error = "JSON contains trailing content.";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception exception)
            {
                error = "Invalid JSON: " + exception.Message;
                return false;
            }
        }

        private static bool ValidateRuleFile(JObject root, string sourcePath, out string error)
        {
            if (!ValidateKnownProperties(root, "rule file", new[] { "version", "enabled", "notes", "rules", "deny" }, out error)
                || !ValidateRequiredProperties(root, "rule file", new[] { "enabled", "rules" }, out error)
                || !ValidateOptionalBoolean(root, "enabled", out error)
                || !ValidateOptionalString(root, "notes", true, out error))
            {
                return false;
            }
            JToken rulesToken = GetValue(root, "rules");
            if (rulesToken == null || rulesToken.Type != JTokenType.Array)
            {
                error = "Rule file requires a rules array.";
                return false;
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> expectedActions = GetExpectedActions(sourcePath);
            if (!ValidateRuleArray((JArray)rulesToken, "rules", ids, expectedActions, out error))
            {
                return false;
            }
            JToken denyToken = GetValue(root, "deny");
            if (denyToken != null && denyToken.Type != JTokenType.Null)
            {
                if (denyToken.Type != JTokenType.Array)
                {
                    error = "deny must be an array when present.";
                    return false;
                }
                if (!ValidateRuleArray((JArray)denyToken, "deny", ids, expectedActions, out error))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool ValidateRuleArray(
            JArray rules,
            string arrayName,
            HashSet<string> ids,
            HashSet<string> expectedActions,
            out string error)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                JObject rule = rules[i] as JObject;
                string location = arrayName + "[" + i + "]";
                if (rule == null)
                {
                    error = location + " must be an object.";
                    return false;
                }
                if (!ValidateKnownProperties(rule, location, new[]
                    {
                        "id", "enabled", "action", "profiles", "match", "requireBitsAny", "requireBitsAll"
                    }, out error)
                    || !ValidateRequiredProperties(rule, location, new[] { "id", "enabled" }, out error)
                    || !ValidateOptionalBoolean(rule, "enabled", out error)
                    || !ValidateOptionalStringArray(rule, "profiles", true, out error)
                    || !ValidateOptionalStringArray(rule, "requireBitsAny", false, out error)
                    || !ValidateOptionalStringArray(rule, "requireBitsAll", false, out error))
                {
                    return false;
                }

                bool enabled;
                if (!TryGetBoolean(rule, "enabled", out enabled))
                {
                    enabled = true;
                }
                string id;
                if (!TryGetRequiredString(rule, "id", out id))
                {
                    error = location + " requires a non-empty string id.";
                    return false;
                }
                if (!ids.Add(id))
                {
                    error = location + " duplicates rule id '" + id + "'.";
                    return false;
                }

                string action;
                if (!TryGetRequiredString(rule, "action", out action))
                {
                    if (enabled)
                    {
                        error = location + " is enabled but has no exact action.";
                        return false;
                    }
                }
                else if (!IsKnownAction(action)
                    || (expectedActions != null && !expectedActions.Contains(action)))
                {
                    error = location + " has unsupported action '" + action + "' for this file.";
                    return false;
                }

                JObject match = GetValue(rule, "match") as JObject;
                if (match != null && !ValidateRuleMatch(match, location + ".match", out error))
                {
                    return false;
                }
                if (enabled
                    && !HasEffectiveMatch(match)
                    && !HasNonEmptyArray(rule, "requireBitsAny")
                    && !HasNonEmptyArray(rule, "requireBitsAll"))
                {
                    error = location + " is enabled but has no effective match constraint.";
                    return false;
                }
            }
            error = null;
            return true;
        }

        private static bool ValidateRuleMatch(JObject match, string location, out string error)
        {
            string[] arrays =
            {
                "blueprintEquals", "blueprintContains", "blueprintFuzzy", "nameContains", "nameFuzzy",
                "textFuzzy", "partsAny", "tagsOrPropertiesAny", "bitsAny", "bitsAll"
            };
            if (!ValidateKnownProperties(match, location, new[]
                {
                    "blueprintEquals", "blueprintContains", "blueprintFuzzy", "nameContains", "nameFuzzy",
                    "textFuzzy", "partsAny", "tagsOrPropertiesAny", "bitsAny", "bitsAll", "minTier",
                    "maxTier", "maxHighestBitTier", "fuzzyMaxDistance"
                }, out error))
            {
                return false;
            }
            for (int i = 0; i < arrays.Length; i++)
            {
                if (!ValidateOptionalStringArray(match, arrays[i], false, out error))
                {
                    return false;
                }
            }

            int minTier;
            int maxTier;
            bool hasMin = TryGetInteger(match, "minTier", out minTier);
            bool hasMax = TryGetInteger(match, "maxTier", out maxTier);
            if (!ValidateOptionalIntegerRange(match, "minTier", -1, 99, out error)
                || !ValidateOptionalIntegerRange(match, "maxTier", -1, 99, out error)
                || !ValidateOptionalIntegerRange(match, "maxHighestBitTier", -1, 9, out error)
                || !ValidateOptionalIntegerRange(match, "fuzzyMaxDistance", 0, 8, out error))
            {
                return false;
            }
            if (hasMin && hasMax && minTier >= 0 && maxTier >= 0 && minTier > maxTier)
            {
                error = location + " minTier cannot exceed maxTier.";
                return false;
            }
            return true;
        }

        private static HashSet<string> GetExpectedActions(string sourcePath)
        {
            if (string.IsNullOrEmpty(sourcePath))
            {
                return null;
            }
            string name = Path.GetFileName(sourcePath);
            string[] actions = null;
            if (name.Equals("autoget.json", StringComparison.OrdinalIgnoreCase)) actions = new[] { "pickup" };
            else if (name.Equals("disassemble.json", StringComparison.OrdinalIgnoreCase)) actions = new[] { "disassemble" };
            else if (name.Equals("sell.json", StringComparison.OrdinalIgnoreCase)) actions = new[] { "sell" };
            else if (name.Equals("buy.json", StringComparison.OrdinalIgnoreCase)) actions = new[] { "buy" };
            else if (name.Equals("unload.json", StringComparison.OrdinalIgnoreCase)) actions = new[] { "unload_ammo", "unload_cell", "unload_equipped_container" };
            else if (name.Equals("charge.json", StringComparison.OrdinalIgnoreCase)) actions = new[] { "charge_target", "charge_cell" };
            return actions == null ? null : new HashSet<string>(actions, StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsKnownAction(string action)
        {
            switch ((action ?? string.Empty).ToLowerInvariant())
            {
                case "pickup":
                case "disassemble":
                case "sell":
                case "buy":
                case "unload_ammo":
                case "unload_cell":
                case "unload_equipped_container":
                case "charge_target":
                case "charge_cell":
                    return true;
                default:
                    return false;
            }
        }

        private static bool ValidateAutomationSettings(JObject root, out string error)
        {
            int version;
            if (!TryGetInteger(root, "version", out version) || (version != 1 && version != 2 && version != 3))
            {
                error = "Automation settings require version 1, 2, or 3.";
                return false;
            }
            if (!ValidateKnownProperties(root, "automation settings", new[]
                {
                    "version", "pickup", "disassemble", "trade", "equipment", "tidy", "info", "explore", "notesSafety"
                }, out error))
            {
                return false;
            }
            string[] required = { "pickup", "disassemble", "trade", "equipment", "tidy", "info", "explore", "notesSafety" };
            for (int i = 0; i < required.Length; i++)
            {
                if (!(GetValue(root, required[i]) is JObject))
                {
                    error = "Automation settings require object '" + required[i] + "'.";
                    return false;
                }
            }

            JObject pickup = (JObject)GetValue(root, "pickup");
            JObject disassemble = (JObject)GetValue(root, "disassemble");
            JObject trade = (JObject)GetValue(root, "trade");
            JObject equipment = (JObject)GetValue(root, "equipment");
            JObject tidy = (JObject)GetValue(root, "tidy");
            JObject info = (JObject)GetValue(root, "info");
            JObject explore = (JObject)GetValue(root, "explore");
            JObject notes = (JObject)GetValue(root, "notesSafety");

            string[] pickupFields = version == 1
                ? new[] { "whitelist", "pickupPlayerDropped", "pickupLiquidContainers", "overweightAllowance" }
                : new[] { "whitelist", "hookVanillaAutoget", "pickupPlayerDropped", "pickupLiquidContainers", "overweightAllowance" };
            if (!ValidateKnownProperties(pickup, "pickup", pickupFields, out error)
                || !ValidateRequiredProperties(pickup, "pickup", pickupFields, out error)
                || !ValidateRequiredWhitelist(pickup, "whitelist", "pickup.whitelist", out error)
                || !ValidateOptionalBooleans(pickup, new[] { "hookVanillaAutoget", "pickupPlayerDropped", "pickupLiquidContainers" }, out error)
                || !ValidateOptionalNumberRange(pickup, "overweightAllowance", 0.0, 2.0, out error)) return false;

            string[] disassembleFields = version == 1
                ? new[] { "whitelist", "maxHighestBitTier", "disassemblePlayerCrafted" }
                : new[] { "whitelist", "maxHighestBitTier", "disassemblePlayerCrafted", "autoDisassembleAfterPickup", "normalizeScrapToggleKeys" };
            if (!ValidateKnownProperties(disassemble, "disassemble", disassembleFields, out error)
                || !ValidateRequiredProperties(disassemble, "disassemble", disassembleFields, out error)
                || !ValidateRequiredWhitelist(disassemble, "whitelist", "disassemble.whitelist", out error)
                || !ValidateOptionalIntegerRange(disassemble, "maxHighestBitTier", -1, 9, out error)
                || !ValidateOptionalBooleans(disassemble, new[] { "disassemblePlayerCrafted", "autoDisassembleAfterPickup", "normalizeScrapToggleKeys" }, out error)) return false;

            string[] tradeFields = version >= 3
                ? new[]
                {
                    "buyWhitelist", "sellWhitelist", "buyOverweightAllowance", "reserveWaterDrams",
                    "hideEmptyTradeConversationOption", "bulkVendorServices", "confirmBulkVendorServicesPrice"
                }
                : new[] { "buyWhitelist", "sellWhitelist", "buyOverweightAllowance", "reserveWaterDrams" };
            if (!ValidateKnownProperties(trade, "trade", tradeFields, out error)
                || !ValidateRequiredProperties(trade, "trade", tradeFields, out error)
                || !ValidateRequiredWhitelist(trade, "buyWhitelist", "trade.buyWhitelist", out error)
                || !ValidateRequiredWhitelist(trade, "sellWhitelist", "trade.sellWhitelist", out error)
                || !ValidateOptionalNumberRange(trade, "buyOverweightAllowance", 0.0, 2.0, out error)
                || !ValidateOptionalIntegerRange(trade, "reserveWaterDrams", 0, 1000000, out error)
                || !ValidateOptionalBooleans(trade, new[]
                {
                    "hideEmptyTradeConversationOption", "bulkVendorServices", "confirmBulkVendorServicesPrice"
                }, out error)) return false;

            string[] equipmentFields =
                {
                    "autoReloadEmptyWeapons", "autoChargeMaintenance", "reactiveCellReplacement", "massPsychometryPrompt",
                    "chargeLowThreshold", "chargeMinGain"
                };
            if (!ValidateKnownProperties(equipment, "equipment", equipmentFields, out error)
                || !ValidateRequiredProperties(equipment, "equipment", equipmentFields, out error)
                || !ValidateOptionalBooleans(equipment, new[]
                {
                    "autoReloadEmptyWeapons", "autoChargeMaintenance", "reactiveCellReplacement", "massPsychometryPrompt"
                }, out error)
                || !ValidateOptionalIntegerRange(equipment, "chargeLowThreshold", 0, 100, out error)
                || !ValidateOptionalIntegerRange(equipment, "chargeMinGain", 0, 100, out error)) return false;

            string tidyField = version == 1 ? "autoTidyAfterPickup" : "autoTidyAfterZoneOrRest";
            if (!ValidateKnownProperties(tidy, "tidy", new[] { tidyField }, out error)
                || !ValidateRequiredProperties(tidy, "tidy", new[] { tidyField }, out error)
                || !ValidateOptionalBoolean(tidy, tidyField, out error)) return false;

            string[] infoFields = version == 1
                ? new[]
                {
                    "localWikiItemAction", "bookImportanceMarkers", "dataDiskImportanceMarkers",
                    "liquidContainerImportanceMarkers", "lowCellImportanceMarkers", "importantTargetMarkers", "cookingIngredientHints"
                }
                : new[]
                {
                    "localWikiItemAction", "localWikiAllowUnidentified", "bookImportanceMarkers", "dataDiskImportanceMarkers",
                    "liquidContainerImportanceMarkers", "lowCellImportanceMarkers", "importantTargetMarkers", "cookingIngredientHints"
                };
            if (!ValidateKnownProperties(info, "info", infoFields, out error)
                || !ValidateRequiredProperties(info, "info", infoFields, out error)
                || !ValidateOptionalBooleans(info, new[]
                {
                    "localWikiItemAction", "localWikiAllowUnidentified", "bookImportanceMarkers", "dataDiskImportanceMarkers",
                    "liquidContainerImportanceMarkers", "lowCellImportanceMarkers", "importantTargetMarkers", "cookingIngredientHints"
                }, out error)) return false;

            string[] exploreFields = version == 1
                ? new[]
                {
                    "autoDigging", "autoexploreIgnoreDistantHostiles", "autoexploreIgnoreDistantHostileRange",
                    "autoexploreStopReasonMessages", "autoexplorePrep", "autoexplorePrepReload",
                    "autoexplorePrepPickup", "autoexplorePrepInventoryHint"
                }
                : new[]
                {
                    "autoDigging", "autoDiggingContextExperimental", "autoexploreIgnoreDistantHostiles", "autoexploreIgnoreDistantHostileRange",
                    "autoexploreStopReasonMessages", "autoexplorePrep", "autoexplorePrepReload",
                    "autoexplorePrepPickup", "autoexplorePrepInventoryHint"
                };
            if (!ValidateKnownProperties(explore, "explore", exploreFields, out error)
                || !ValidateRequiredProperties(explore, "explore", exploreFields, out error)
                || !ValidateOptionalBooleans(explore, new[]
                {
                    "autoDigging", "autoDiggingContextExperimental", "autoexploreIgnoreDistantHostiles", "autoexploreStopReasonMessages",
                    "autoexplorePrep", "autoexplorePrepReload", "autoexplorePrepPickup", "autoexplorePrepInventoryHint"
                }, out error)
                || !ValidateOptionalIntegerRange(explore, "autoexploreIgnoreDistantHostileRange", 1, 30, out error)) return false;

            string[] notesFields = version == 1
                ? new[]
                {
                    "protectedStorage", "autoRecordProtectedStorage", "protectedStorageRadius",
                    "importantTargetJournalNotes", "locationNotes", "locationNoteRegional"
                }
                : new[] { "importantTargetJournalNotes", "locationNotes", "locationNoteRegional" };
            if (!ValidateKnownProperties(notes, "notesSafety", notesFields, out error)
                || !ValidateRequiredProperties(notes, "notesSafety", notesFields, out error)
                || !ValidateOptionalBooleans(notes, new[]
                {
                    "protectedStorage", "autoRecordProtectedStorage", "importantTargetJournalNotes", "locationNotes", "locationNoteRegional"
                }, out error)
                || (version == 1 && !ValidateOptionalIntegerRange(notes, "protectedStorageRadius", 0, 10, out error))) return false;

            return true;
        }

        private static bool ValidateRequiredProperties(
            JObject obj,
            string location,
            string[] names,
            out string error)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (GetValue(obj, names[i]) == null)
                {
                    error = location + " requires property '" + names[i] + "'.";
                    return false;
                }
            }
            error = null;
            return true;
        }

        private static bool ValidateRequiredWhitelist(JObject parent, string name, string location, out string error)
        {
            JObject whitelist = GetValue(parent, name) as JObject;
            if (whitelist == null)
            {
                error = location + " must be an object.";
                return false;
            }
            if (!ValidateKnownProperties(whitelist, location, new[] { "blueprint", "bits", "minTier", "maxTier" }, out error)
                || !ValidateRequiredProperties(whitelist, location, new[] { "blueprint", "bits", "minTier", "maxTier" }, out error)
                || !ValidateOptionalStringArray(whitelist, "blueprint", false, out error)
                || !ValidateOptionalStringArray(whitelist, "bits", false, out error)
                || !ValidateOptionalIntegerRange(whitelist, "minTier", -1, 99, out error)
                || !ValidateOptionalIntegerRange(whitelist, "maxTier", -1, 99, out error))
            {
                return false;
            }
            int min;
            int max;
            if (TryGetInteger(whitelist, "minTier", out min)
                && TryGetInteger(whitelist, "maxTier", out max)
                && min >= 0 && max >= 0 && min > max)
            {
                error = location + " minTier cannot exceed maxTier.";
                return false;
            }
            return true;
        }

        private static bool ValidateProfile(JObject root, out string error)
        {
            if (!ValidateKnownProperties(root, "profile", new[]
                {
                    "version", "profileName", "createdBy", "createdAtLocal", "availableProfiles"
                }, out error)) return false;
            string profileName;
            if (!TryGetRequiredString(root, "profileName", out profileName))
            {
                error = "Profile requires a non-empty profileName.";
                return false;
            }
            if (!ValidateOptionalString(root, "createdBy", true, out error)
                || !ValidateOptionalString(root, "createdAtLocal", true, out error)
                || !ValidateOptionalStringArray(root, "availableProfiles", false, out error)) return false;
            return true;
        }

        private static bool ValidateLiquids(JObject root, out string error)
        {
            string[] knownFields =
                {
                    "version", "enabled", "notes", "includeLiquids", "excludeLiquids", "reserveDrams",
                    "fillLiquidFueledCells", "useEmptyContainers", "includeEquipment", "includeSocketedCells", "maxTransfersPerRun"
                };
            string[] requiredBehaviorFields =
                {
                    "enabled", "includeLiquids", "excludeLiquids", "reserveDrams",
                    "fillLiquidFueledCells", "useEmptyContainers", "includeEquipment", "includeSocketedCells", "maxTransfersPerRun"
                };
            if (!ValidateKnownProperties(root, "liquids", knownFields, out error)
                || !ValidateRequiredProperties(root, "liquids", requiredBehaviorFields, out error)
                || !ValidateOptionalBoolean(root, "enabled", out error)
                || !ValidateOptionalString(root, "notes", true, out error)
                || !ValidateRequiredStringArray(root, "includeLiquids", true, out error)
                || !ValidateRequiredStringArray(root, "excludeLiquids", true, out error)
                || !ValidateOptionalBooleans(root, new[]
                {
                    "fillLiquidFueledCells", "useEmptyContainers", "includeEquipment", "includeSocketedCells"
                }, out error)
                || !ValidateOptionalIntegerRange(root, "maxTransfersPerRun", 1, 1000, out error)) return false;

            JObject reserves = GetValue(root, "reserveDrams") as JObject;
            if (reserves == null)
            {
                error = "reserveDrams must be an object.";
                return false;
            }
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (JProperty property in reserves.Properties())
            {
                if (string.IsNullOrWhiteSpace(property.Name) || !names.Add(property.Name))
                {
                    error = "reserveDrams has a blank or duplicate liquid id.";
                    return false;
                }
                int reserve;
                if (property.Value.Type != JTokenType.Integer
                    || !int.TryParse(property.Value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out reserve)
                    || reserve < 0 || reserve > 1000000)
                {
                    error = "reserveDrams.'" + property.Name + "' must be an integer from 0 to 1000000.";
                    return false;
                }
            }
            return true;
        }

        private static bool HasEffectiveMatch(JObject match)
        {
            if (match == null) return false;
            string[] arrays =
            {
                "blueprintEquals", "blueprintContains", "blueprintFuzzy", "nameContains", "nameFuzzy",
                "textFuzzy", "partsAny", "tagsOrPropertiesAny", "bitsAny", "bitsAll"
            };
            for (int i = 0; i < arrays.Length; i++)
            {
                if (HasNonEmptyArray(match, arrays[i])) return true;
            }
            string[] ranges = { "minTier", "maxTier", "maxHighestBitTier" };
            for (int i = 0; i < ranges.Length; i++)
            {
                int value;
                if (TryGetInteger(match, ranges[i], out value) && value >= 0) return true;
            }
            return false;
        }

        private static void TryRefreshLastKnownGood(string path, string content)
        {
            try
            {
                string lastKnownGood = AutopilotPaths.GetLastKnownGoodFile(path);
                if (File.Exists(lastKnownGood)
                    && ComputeFileSha256(lastKnownGood).Equals(ComputeSha256(content), StringComparison.OrdinalIgnoreCase)) return;
                WriteLastKnownGood(path, content);
            }
            catch
            {
            }
        }

        private static void WriteLastKnownGood(string activePath, string content)
        {
            WriteAllTextAtomic(AutopilotPaths.GetLastKnownGoodFile(activePath), content, false);
        }

        private static void TryLogLastKnownGoodWarning(string activePath, Exception exception)
        {
            TryLogRepositoryWarning(
                "Primary configuration committed, but the last-known-good snapshot could not be refreshed for "
                + activePath + ": " + exception.Message);
        }

        private static void TryDeleteCommittedBackupRemainder(string activePath, string previousBackup)
        {
            try
            {
                File.Delete(previousBackup);
            }
            catch (Exception exception)
            {
                TryLogRepositoryWarning(
                    "Primary configuration and its current backup committed, but stale backup cleanup failed for "
                    + activePath + ": " + exception.Message);
            }
        }

        private static void TryLogRepositoryWarning(string message)
        {
            try
            {
                AutopilotLog.Warn(message);
            }
            catch
            {
                // Logging is also best effort. It must never turn an already committed primary
                // write back into a reported failure.
            }
        }

        private static void WriteDurableText(string path, string content)
        {
            byte[] bytes = Utf8WithoutBom.GetBytes(content ?? string.Empty);
            using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        private static void StoreCacheEntry(
            string fullPath,
            AutopilotConfigKind kind,
            CacheEntry entry)
        {
            lock (CacheLock)
            {
                Dictionary<AutopilotConfigKind, CacheEntry> byKind;
                if (!Cache.TryGetValue(fullPath, out byKind))
                {
                    byKind = new Dictionary<AutopilotConfigKind, CacheEntry>();
                    Cache[fullPath] = byKind;
                }
                byKind[kind] = entry;
            }
        }

        internal static void Invalidate(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch
            {
                fullPath = path;
            }
            lock (CacheLock)
            {
                Cache.Remove(fullPath);
            }
        }

        private static bool ValidateKnownProperties(JObject obj, string location, string[] allowed, out string error)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> allowedNames = new HashSet<string>(allowed, StringComparer.OrdinalIgnoreCase);
            foreach (JProperty property in obj.Properties())
            {
                if (!names.Add(property.Name))
                {
                    error = location + " contains duplicate property '" + property.Name + "'.";
                    return false;
                }
                if (!allowedNames.Contains(property.Name))
                {
                    error = location + " contains unknown property '" + property.Name + "'.";
                    return false;
                }
            }
            error = null;
            return true;
        }

        private static bool ValidateOptionalBooleans(JObject obj, string[] names, out string error)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (!ValidateOptionalBoolean(obj, names[i], out error)) return false;
            }
            error = null;
            return true;
        }

        private static bool ValidateOptionalBoolean(JObject obj, string name, out string error)
        {
            JToken token = GetValue(obj, name);
            if (token != null && token.Type != JTokenType.Boolean)
            {
                error = name + " must be a boolean.";
                return false;
            }
            error = null;
            return true;
        }

        private static bool ValidateOptionalString(JObject obj, string name, bool allowBlank, out string error)
        {
            JToken token = GetValue(obj, name);
            if (token == null || token.Type == JTokenType.Null)
            {
                error = null;
                return true;
            }
            if (token.Type != JTokenType.String || (!allowBlank && string.IsNullOrWhiteSpace(token.ToString())))
            {
                error = name + " must be " + (allowBlank ? "a string" : "a non-empty string") + ".";
                return false;
            }
            error = null;
            return true;
        }

        private static bool ValidateRequiredStringArray(JObject obj, string name, bool allowEmpty, out string error)
        {
            if (GetValue(obj, name) == null)
            {
                error = name + " is required.";
                return false;
            }
            return ValidateOptionalStringArray(obj, name, allowEmpty, out error);
        }

        private static bool ValidateOptionalStringArray(JObject obj, string name, bool allowEmpty, out string error)
        {
            JToken token = GetValue(obj, name);
            if (token == null || token.Type == JTokenType.Null)
            {
                error = null;
                return true;
            }
            JArray values = token as JArray;
            if (values == null)
            {
                error = name + " must be an array of strings.";
                return false;
            }
            if (!allowEmpty && values.Count == 0)
            {
                // Empty match arrays are valid; they simply are not effective constraints.
                error = null;
                return true;
            }
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i].Type != JTokenType.String || string.IsNullOrWhiteSpace(values[i].ToString()))
                {
                    error = name + "[" + i + "] must be a non-empty string.";
                    return false;
                }
                if (!seen.Add(values[i].ToString().Trim()))
                {
                    error = name + " contains duplicate value '" + values[i] + "'.";
                    return false;
                }
            }
            error = null;
            return true;
        }

        private static bool ValidateOptionalIntegerRange(JObject obj, string name, int minimum, int maximum, out string error)
        {
            JToken token = GetValue(obj, name);
            if (token == null || token.Type == JTokenType.Null)
            {
                error = null;
                return true;
            }
            int value;
            if (token.Type != JTokenType.Integer
                || !int.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                || value < minimum || value > maximum)
            {
                error = name + " must be an integer from " + minimum + " to " + maximum + ".";
                return false;
            }
            error = null;
            return true;
        }

        private static bool ValidateOptionalNumberRange(JObject obj, string name, double minimum, double maximum, out string error)
        {
            JToken token = GetValue(obj, name);
            if (token == null || token.Type == JTokenType.Null)
            {
                error = null;
                return true;
            }
            double value;
            if ((token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                || !double.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.IsNaN(value) || double.IsInfinity(value) || value < minimum || value > maximum)
            {
                error = name + " must be a finite number from " + minimum + " to " + maximum + ".";
                return false;
            }
            error = null;
            return true;
        }

        private static JToken GetValue(JObject obj, string name)
        {
            if (obj == null) return null;
            foreach (JProperty property in obj.Properties())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property.Value;
            }
            return null;
        }

        private static bool TryGetRequiredString(JObject obj, string name, out string value)
        {
            value = null;
            JToken token = GetValue(obj, name);
            if (token == null || token.Type != JTokenType.String || string.IsNullOrWhiteSpace(token.ToString())) return false;
            value = token.ToString().Trim();
            return true;
        }

        private static bool TryGetInteger(JObject obj, string name, out int value)
        {
            value = 0;
            JToken token = GetValue(obj, name);
            return token != null
                && token.Type == JTokenType.Integer
                && int.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryGetBoolean(JObject obj, string name, out bool value)
        {
            value = false;
            JToken token = GetValue(obj, name);
            return token != null && token.Type == JTokenType.Boolean && bool.TryParse(token.ToString(), out value);
        }

        private static bool HasNonEmptyArray(JObject obj, string name)
        {
            JArray array = GetValue(obj, name) as JArray;
            if (array == null) return false;
            for (int i = 0; i < array.Count; i++)
            {
                if (array[i] != null && array[i].Type == JTokenType.String && !string.IsNullOrWhiteSpace(array[i].ToString())) return true;
            }
            return false;
        }

        private static string EnsureTrailingNewLine(string content)
        {
            string value = content ?? string.Empty;
            return value.EndsWith("\n", StringComparison.Ordinal) ? value : value + Environment.NewLine;
        }
    }
}
