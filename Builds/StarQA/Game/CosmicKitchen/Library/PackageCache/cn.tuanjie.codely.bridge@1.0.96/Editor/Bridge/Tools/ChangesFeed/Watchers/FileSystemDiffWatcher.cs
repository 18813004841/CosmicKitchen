#if !ENABLE_AGENT_AUTHORING
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Codely.ChangesFeed
{
    /// <summary>
    /// Watches Assets/ by comparing periodic stat snapshots against a baseline.
    ///
    /// A snapshot diff is used on purpose instead of <c>FileSystemWatcher</c> (Windows buffer
    /// overflow silently drops events, Unity's own import writes create noise, rename semantics
    /// are ambiguous) and instead of <c>AssetPostprocessor</c> (would still need its own path
    /// diffing, misses changes that skip reimport, and complicates cross-reload state).
    /// Only file metadata is read; contents are never touched.
    /// </summary>
    internal sealed class FileSystemDiffWatcher
    {
        internal struct DetectedChange
        {
            public string Path;
            public string Operation;
        }

        private struct Stamp
        {
            public long Length;
            public long MtimeTicks;
        }

        /// <summary>
        /// Enumeration seam. The default reads the tree through <see cref="DirectoryInfo.GetFiles(string, SearchOption)"/>;
        /// tests inject a delegate that throws so the unreadable-tree path can be exercised on every
        /// platform instead of depending on directory ACLs.
        /// </summary>
        internal delegate FileInfo[] FileEnumerator(DirectoryInfo directory);

        private readonly ChangesFeedOptions _options;
        private readonly FileEnumerator _enumerate;
        private readonly Dictionary<string, Stamp> _baseline = new Dictionary<string, Stamp>(StringComparer.Ordinal);

        public FileSystemDiffWatcher(ChangesFeedOptions options) : this(options, null)
        {
        }

        public FileSystemDiffWatcher(ChangesFeedOptions options, FileEnumerator enumerateFiles)
        {
            _options = options ?? new ChangesFeedOptions();
            _enumerate = enumerateFiles;
        }

        private static string AssetsFullPath
        {
            get { return Application.dataPath.Replace('\\', '/'); }
        }

        // ---- Baseline lifecycle (exported/imported so a domain reload does not look like
        //      "the whole Assets tree was just added") ---- //

        /// <summary>
        /// Builds the initial baseline. False means the tree could not be read: the baseline stays
        /// empty and the caller must report degraded instead of treating everything as new.
        /// </summary>
        public bool BuildBaseline()
        {
            _baseline.Clear();
            if (!TryEnumerate(out var current, out string error))
            {
                LastError = error;
                FailedScans++;
                return false;
            }

            foreach (var kv in current) _baseline[kv.Key] = kv.Value;
            LastError = null;
            return true;
        }

        /// <summary>Why the last enumeration failed, or null when it succeeded.</summary>
        public string LastError { get; private set; }

        /// <summary>Number of scans that could not read the tree (they report no changes).</summary>
        public int FailedScans { get; private set; }

        public CarriedBaselineEntry[] ExportBaseline()
        {
            var result = new CarriedBaselineEntry[_baseline.Count];
            int i = 0;
            foreach (var kv in _baseline)
            {
                result[i++] = new CarriedBaselineEntry { p = kv.Key, l = kv.Value.Length, t = kv.Value.MtimeTicks };
            }
            return result;
        }

        public void ImportBaseline(CarriedBaselineEntry[] entries)
        {
            _baseline.Clear();
            if (entries == null) return;
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.p)) continue;
                _baseline[entry.p] = new Stamp { Length = entry.l, MtimeTicks = entry.t };
            }
        }

        // ---- Diff ---- //

        public List<DetectedChange> Scan()
        {
            var changes = new List<DetectedChange>();

            // A failed read is not an empty tree. Report "no change" and leave the baseline alone,
            // otherwise one unreadable file turns into "the whole Assets/ tree was deleted" and the
            // next scan reports it all as newly added.
            if (!TryEnumerate(out var current, out string error))
            {
                LastError = error;
                FailedScans++;
                return changes;
            }

            LastError = null;

            foreach (var kv in current)
            {
                if (!_baseline.TryGetValue(kv.Key, out var previous))
                {
                    changes.Add(new DetectedChange { Path = kv.Key, Operation = ChangeOps.Add });
                }
                else if (previous.Length != kv.Value.Length || previous.MtimeTicks != kv.Value.MtimeTicks)
                {
                    changes.Add(new DetectedChange { Path = kv.Key, Operation = ChangeOps.Modify });
                }
            }

            foreach (var kv in _baseline)
            {
                if (!current.ContainsKey(kv.Key))
                {
                    changes.Add(new DetectedChange { Path = kv.Key, Operation = ChangeOps.Delete });
                }
            }

            _baseline.Clear();
            foreach (var kv in current) _baseline[kv.Key] = kv.Value;

            changes.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            return changes;
        }

        // ---- Enumeration ---- //

        private bool TryEnumerate(out Dictionary<string, Stamp> map, out string error)
        {
            map = new Dictionary<string, Stamp>(StringComparer.Ordinal);
            error = null;
            string root = AssetsFullPath;

            FileInfo[] files;
            try
            {
                var dir = new DirectoryInfo(root);
                if (!dir.Exists)
                {
                    // Not "empty": the project root is momentarily unavailable.
                    error = "Assets folder not found: " + root;
                    return false;
                }

                // GetFiles(AllDirectories) is all-or-nothing: one unreadable subfolder throws for
                // the whole walk, which is exactly why the failure must not be read as "empty".
                files = _enumerate != null
                    ? _enumerate(dir)
                    : dir.GetFiles("*", SearchOption.AllDirectories);
                if (files == null) files = new FileInfo[0];
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }

            foreach (var file in files)
            {
                string relative = ToAssetPath(file.FullName, root);
                if (relative == null || _options.ShouldIgnorePath(relative)) continue;
                map[relative] = new Stamp
                {
                    Length = file.Length,
                    MtimeTicks = file.LastWriteTimeUtc.Ticks,
                };
            }

            return true;
        }

        private static string ToAssetPath(string fullPath, string assetsRoot)
        {
            string normalized = fullPath.Replace('\\', '/');
            if (!normalized.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase)) return null;
            string tail = normalized.Substring(assetsRoot.Length).TrimStart('/');
            return string.IsNullOrEmpty(tail) ? null : "Assets/" + tail;
        }
    }
}
#endif
