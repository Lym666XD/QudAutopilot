using System;
using System.IO;

namespace QudAutopilot
{
    /// <summary>
    /// Caches a small readiness file by its resolved path and observable file fingerprint.
    /// Path/stat/read failures are deliberately transient and are never published as a cache entry.
    /// </summary>
    internal sealed class AutopilotReadinessFileCache
    {
        private readonly object Gate = new object();
        private bool _hasEntry;
        private string _path;
        private bool _exists;
        private long _length;
        private long _lastWriteTimeUtcTicks;
        private bool _value;

        public bool Read(Func<string> resolvePath, Func<string, bool> validateContent)
        {
            if (resolvePath == null) throw new ArgumentNullException(nameof(resolvePath));
            if (validateContent == null) throw new ArgumentNullException(nameof(validateContent));

            lock (Gate)
            {
                string path;
                FileFingerprint before;
                try
                {
                    path = Path.GetFullPath(resolvePath());
                    before = Inspect(path);
                }
                catch
                {
                    // DataManager and the filesystem are not available during every startup phase.
                    // A later call must be allowed to retry instead of inheriting a permanent false.
                    return false;
                }

                if (Matches(path, before))
                {
                    return _value;
                }

                if (!before.Exists)
                {
                    Publish(path, before, false);
                    return false;
                }

                string content;
                try
                {
                    content = File.ReadAllText(path);
                }
                catch
                {
                    // Sharing violations and other read failures are transient, not a stable
                    // malformed-file generation.
                    return false;
                }

                bool value;
                try
                {
                    value = validateContent(content);
                }
                catch
                {
                    // Validators should turn stable format errors into false themselves. An
                    // unexpected validator failure remains retryable and is not cached.
                    return false;
                }

                FileFingerprint after;
                try
                {
                    after = Inspect(path);
                }
                catch
                {
                    return false;
                }
                if (!before.Equals(after))
                {
                    // Do not publish a value assembled across two file generations.
                    return false;
                }

                Publish(path, after, value);
                return value;
            }
        }

        public void Invalidate()
        {
            lock (Gate)
            {
                _hasEntry = false;
                _path = null;
                _exists = false;
                _length = 0;
                _lastWriteTimeUtcTicks = 0;
                _value = false;
            }
        }

        private bool Matches(string path, FileFingerprint fingerprint)
        {
            return _hasEntry
                && string.Equals(_path, path, StringComparison.OrdinalIgnoreCase)
                && _exists == fingerprint.Exists
                && _length == fingerprint.Length
                && _lastWriteTimeUtcTicks == fingerprint.LastWriteTimeUtcTicks;
        }

        private void Publish(string path, FileFingerprint fingerprint, bool value)
        {
            _path = path;
            _exists = fingerprint.Exists;
            _length = fingerprint.Length;
            _lastWriteTimeUtcTicks = fingerprint.LastWriteTimeUtcTicks;
            _value = value;
            _hasEntry = true;
        }

        private static FileFingerprint Inspect(string path)
        {
            FileInfo info = new FileInfo(path);
            info.Refresh();
            if (!info.Exists)
            {
                return new FileFingerprint(false, -1, 0);
            }
            return new FileFingerprint(true, info.Length, info.LastWriteTimeUtc.Ticks);
        }

        private readonly struct FileFingerprint : IEquatable<FileFingerprint>
        {
            public readonly bool Exists;
            public readonly long Length;
            public readonly long LastWriteTimeUtcTicks;

            public FileFingerprint(bool exists, long length, long lastWriteTimeUtcTicks)
            {
                Exists = exists;
                Length = length;
                LastWriteTimeUtcTicks = lastWriteTimeUtcTicks;
            }

            public bool Equals(FileFingerprint other)
            {
                return Exists == other.Exists
                    && Length == other.Length
                    && LastWriteTimeUtcTicks == other.LastWriteTimeUtcTicks;
            }
        }
    }
}
