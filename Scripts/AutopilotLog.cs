using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using XRL.Messages;

namespace QudAutopilot
{
    internal enum AutopilotLogLevel
    {
        Debug,
        Info,
        Warn,
        Error
    }

    internal static class AutopilotLog
    {
        private const long MaxLogFileBytes = 4L * 1024L * 1024L;
        private const int RetainedLogArchives = 3;
        private static readonly object Gate = new object();
        private static readonly List<string> RecentLines = new List<string>();
        private static readonly HashSet<string> WarningOnceKeys = new HashSet<string>(StringComparer.Ordinal);
        private static bool _sessionStarted;
        [ThreadStatic]
        private static bool _writing;
        private static string _ensuredLogDirectory;
        private static string _lastSuppressionMessage;
        private static AutopilotLogLevel _lastSuppressionLevel;
        private static int _suppressedDuplicateCount;

        public static string Path => AutopilotPaths.LogFile;

        public static void StartSession(string reason)
        {
            lock (Gate)
            {
                if (_sessionStarted)
                {
                    return;
                }

                _sessionStarted = true;
                Info("===== Qud Autopilot session started: " + (reason ?? "unknown") + " =====", force: true);
                Info("Mod directory: " + AutopilotPaths.ModDirectory, force: true);
                Info("Config directory: " + AutopilotPaths.ConfigDirectory, force: true);
            }
        }

        public static void Debug(string message)
        {
            if (AutopilotOption.IsDebugLogging)
            {
                Write(AutopilotLogLevel.Debug, message, null, false);
            }
        }

        public static void Info(string message, bool force = false)
        {
            Write(AutopilotLogLevel.Info, message, null, force);
        }

        public static void Warn(string message)
        {
            Write(AutopilotLogLevel.Warn, message, null, false);
        }

        public static void WarnOnce(string key, string message, Exception exception = null)
        {
            lock (Gate)
            {
                if (!WarningOnceKeys.Add(key ?? message ?? string.Empty))
                {
                    return;
                }
            }

            Write(AutopilotLogLevel.Warn, message, exception, false);
        }

        public static void Error(string message, Exception exception = null)
        {
            Write(AutopilotLogLevel.Error, message, exception, true);
        }

        public static void PlayerMessage(string message)
        {
            Info("PlayerMessage: " + message);
            if (AutopilotOption.IsVerbose)
            {
                MessageQueue.AddPlayerMessage(message);
            }
        }

        public static void Clear()
        {
            lock (Gate)
            {
                string logFile = EnsureLogDirectoryLocked(force: true);
                File.WriteAllText(logFile, string.Empty);
                RecentLines.Clear();
                WarningOnceKeys.Clear();
                _lastSuppressionMessage = null;
                _suppressedDuplicateCount = 0;
                _sessionStarted = false;
                StartSession("log cleared");
            }
        }

        public static string GetRecentText(int maxLines)
        {
            lock (Gate)
            {
                int start = Math.Max(0, RecentLines.Count - Math.Max(1, maxLines));
                StringBuilder builder = new StringBuilder();
                for (int i = start; i < RecentLines.Count; i++)
                {
                    if (builder.Length > 0)
                    {
                        builder.AppendLine();
                    }
                    builder.Append(RecentLines[i]);
                }
                return builder.ToString();
            }
        }

        private static void Write(AutopilotLogLevel level, string message, Exception exception, bool force)
        {
            if (_writing)
            {
                return;
            }

            _writing = true;
            try
            {
                bool canSuppress = CanSuppress(level, message, exception, force);
                List<LogWrite> unityWrites;

                lock (Gate)
                {
                    if (canSuppress
                        && level == _lastSuppressionLevel
                        && string.Equals(message, _lastSuppressionMessage, StringComparison.Ordinal))
                    {
                        _suppressedDuplicateCount++;
                        return;
                    }

                    string line = FormatLine(level, message, exception);
                    unityWrites = new List<LogWrite>(2);
                    FlushSuppressedLocked(unityWrites);
                    AppendLineLocked(level, line, force, unityWrites);

                    if (!canSuppress)
                    {
                        _lastSuppressionMessage = null;
                        _suppressedDuplicateCount = 0;
                    }
                    else
                    {
                        _lastSuppressionMessage = message;
                        _lastSuppressionLevel = level;
                    }
                }

                for (int i = 0; i < unityWrites.Count; i++)
                {
                    WriteUnity(unityWrites[i].Level, unityWrites[i].Line);
                }
            }
            finally
            {
                _writing = false;
            }
        }

        private static bool CanSuppress(AutopilotLogLevel level, string message, Exception exception, bool force)
        {
            if (force
                || exception != null
                || !AutopilotOption.IsDeduplicateLogMessages
                || (level != AutopilotLogLevel.Info && level != AutopilotLogLevel.Debug)
                || string.IsNullOrEmpty(message)
                || message.Length > 240
                || message.IndexOf('\n') >= 0
                || message.IndexOf('\r') >= 0)
            {
                return false;
            }

            return true;
        }

        private static void FlushSuppressedLocked(List<LogWrite> unityWrites)
        {
            if (_suppressedDuplicateCount <= 0)
            {
                return;
            }

            string sample = _lastSuppressionMessage ?? string.Empty;
            if (sample.Length > 160)
            {
                sample = sample.Substring(0, 160) + "...";
            }

            string line = FormatLine(_lastSuppressionLevel, "Suppressed " + _suppressedDuplicateCount + " duplicate log line(s): " + sample, null);
            AppendLineLocked(_lastSuppressionLevel, line, false, unityWrites);
            _suppressedDuplicateCount = 0;
        }

        private static void AppendLineLocked(AutopilotLogLevel level, string line, bool force, List<LogWrite> unityWrites)
        {
            RecentLines.Add(line);
            while (RecentLines.Count > 100)
            {
                RecentLines.RemoveAt(0);
            }

            if (force || level != AutopilotLogLevel.Debug || AutopilotOption.IsDebugLogging)
            {
                try
                {
                    AppendLogFileLocked(line);
                }
                catch (Exception fileException)
                {
                    UnityEngine.Debug.LogWarning("QudAutopilot: failed to write log file: " + fileException);
                }
            }

            unityWrites.Add(new LogWrite(level, line));
        }

        private static void AppendLogFileLocked(string line)
        {
            string logFile = EnsureLogDirectoryLocked(force: false);
            string text = line + Environment.NewLine;
            try
            {
                RotateLogIfNeededLocked(logFile, Encoding.UTF8.GetByteCount(text));
                File.AppendAllText(logFile, text);
            }
            catch (DirectoryNotFoundException)
            {
                // A user or cleanup tool may remove logs during a running session. Re-resolve
                // the current Local root and retry once; other I/O failures stay observable.
                _ensuredLogDirectory = null;
                logFile = EnsureLogDirectoryLocked(force: true);
                RotateLogIfNeededLocked(logFile, Encoding.UTF8.GetByteCount(text));
                File.AppendAllText(logFile, text);
            }
        }

        private static void RotateLogIfNeededLocked(string logFile, int incomingBytes)
        {
            try
            {
                FileInfo current = new FileInfo(logFile);
                if (!current.Exists || current.Length + incomingBytes <= MaxLogFileBytes)
                {
                    return;
                }

                for (int index = RetainedLogArchives; index >= 1; index--)
                {
                    string destination = logFile + "." + index;
                    if (File.Exists(destination))
                    {
                        File.Delete(destination);
                    }

                    string source = index == 1
                        ? logFile
                        : logFile + "." + (index - 1);
                    if (File.Exists(source))
                    {
                        File.Move(source, destination);
                    }
                }
            }
            catch (Exception exception)
            {
                // Rotation is maintenance, not a reason to suppress the current diagnostic.
                // The caller still appends to the active log after this method returns.
                UnityEngine.Debug.LogWarning(
                    "QudAutopilot: log rotation failed; continuing with the active log: "
                        + exception);
            }
        }

        private static string EnsureLogDirectoryLocked(bool force)
        {
            string directory = AutopilotPaths.LogsDirectory;
            if (force
                || !string.Equals(_ensuredLogDirectory, directory, StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(directory);
                _ensuredLogDirectory = directory;
            }
            return System.IO.Path.Combine(directory, "QudAutopilot.log");
        }

        private static string FormatLine(AutopilotLogLevel level, string message, Exception exception)
        {
            string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + (message ?? string.Empty);
            if (exception != null)
            {
                text += Environment.NewLine + exception;
            }
            return text;
        }

        private static void WriteUnity(AutopilotLogLevel level, string line)
        {
            if (!AutopilotOption.IsUnityLogging && level != AutopilotLogLevel.Error)
            {
                return;
            }

            if (level == AutopilotLogLevel.Error)
            {
                UnityEngine.Debug.LogError("QudAutopilot: " + line);
            }
            else if (level == AutopilotLogLevel.Warn)
            {
                UnityEngine.Debug.LogWarning("QudAutopilot: " + line);
            }
            else
            {
                UnityEngine.Debug.Log("QudAutopilot: " + line);
            }
        }

        private sealed class LogWrite
        {
            public readonly AutopilotLogLevel Level;
            public readonly string Line;

            public LogWrite(AutopilotLogLevel level, string line)
            {
                Level = level;
                Line = line;
            }
        }
    }
}
