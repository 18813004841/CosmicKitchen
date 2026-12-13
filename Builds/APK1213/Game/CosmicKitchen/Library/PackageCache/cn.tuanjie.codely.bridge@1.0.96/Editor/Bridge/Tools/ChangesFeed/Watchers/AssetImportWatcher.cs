#if !ENABLE_AGENT_AUTHORING
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Codely.ChangesFeed
{
    /// <summary>
    /// File-level changes sourced from Unity's own import pipeline instead of a periodic directory
    /// scan.
    ///
    /// The scan answered "did the bytes change" but paid for it with a full <c>Assets/</c> walk
    /// every half second, and it could not tell an import from a move from a delete. The import
    /// callbacks hand over all three lists at once for free.
    ///
    /// Two behaviours change with this source, both intentional:
    /// - a rewrite that leaves the content identical no longer reports (Unity dedupes the import),
    /// - a file written by another process is only reported once the editor imports it.
    /// </summary>
    internal static class AssetImportWatcher
    {
        private const string SessionEventSource = "fileWatcher";

        // Floor for the buffer, so a session started with a tiny maxFileChanges still has room to
        // observe a transition before the session's own cap decides what survives.
        private const int MinPendingCapacity = 512;

        // Bounded on purpose. This buffer sits between Unity's import callback and the next editor
        // tick; a burst of sub-threshold callbacks could otherwise grow it with the size of the
        // import. Order is preserved: the session nets add->delete out, and collapsing it here
        // would hide a real transition from the report and from the cap accounting.
        private static readonly List<FileSystemDiffWatcher.DetectedChange> Pending =
            new List<FileSystemDiffWatcher.DetectedChange>();
        internal static int PendingCapacity = MinPendingCapacity;
        private static int PendingOverflow;

        private static readonly List<KeyValuePair<string, string>> Notes =
            new List<KeyValuePair<string, string>>();

        // Every asset path that existed when the session started; used both to tell an add from a
        // modify and to reconcile after a domain reload. Paths only: no length, no mtime.
        private static HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal);

        private static ChangesFeedOptions Options;
        private static bool Armed;
        private static bool ReconcilePending;

#if !UNITY_2021_2_OR_NEWER
        // 2019.4-2021.1 cannot tell a reload batch from an edit batch. Unity always fires one batch
        // right after a domain reload, and that is exactly when RestoreFromCarrier re-arms this
        // watcher, so the first batch armed by a restore is the reload reimport. Without this the
        // restore would report every known asset as a modification.
        private static bool s_ReloadBatchPending;

        internal static bool TakeReloadBatchGuess()
        {
            bool pending = s_ReloadBatchPending;
            s_ReloadBatchPending = false;
            return pending;
        }
#endif

        public static void Arm(ChangesFeedOptions options, CarriedBaselineEntry[] carriedPaths, bool reconcile)
        {
            Options = options;
            Pending.Clear();
            Notes.Clear();
            PendingOverflow = 0;
            PendingCapacity = Math.Max(MinPendingCapacity, options.MaxFileChanges * 2);

            if (carriedPaths != null && carriedPaths.Length > 0)
            {
                Known = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < carriedPaths.Length; i++)
                {
                    string path = carriedPaths[i] != null ? carriedPaths[i].p : null;
                    if (!string.IsNullOrEmpty(path)) Known.Add(path);
                }
                ReconcilePending = reconcile;
            }
            else
            {
                if (TryEnumerateAssetPaths(out var seeded, out string error))
                {
                    Known = seeded;
                }
                else
                {
                    // Could not read the asset list: start empty and say so. Reporting the first
                    // import batch as a wave of adds is the lesser evil here, but the consumer
                    // must be able to tell why.
                    Known = new HashSet<string>(StringComparer.Ordinal);
                    Note(SessionEventNames.FilesScanFailed, error);
                }
                ReconcilePending = false;
            }

            // No time-based skip window: the batch a reload produces is already filtered by
            // didDomainReload, and a window here silently ate real edits made right after Start
            // (measured: an asset written 200ms after Start produced zero file changes).
#if !UNITY_2021_2_OR_NEWER
            // `reconcile` is only true for a session rebuilt by RestoreFromCarrier, i.e. right
            // after a domain reload, so its first batch is the one the engine would have flagged.
            s_ReloadBatchPending = reconcile;
#endif
            Armed = true;
        }

        public static void Disarm()
        {
            Armed = false;
            Pending.Clear();
            Notes.Clear();
            PendingOverflow = 0;
#if !UNITY_2021_2_OR_NEWER
            s_ReloadBatchPending = false;
#endif
        }

        /// <summary>Takes the buffered changes. The first call after a restore also reconciles.</summary>
        public static List<FileSystemDiffWatcher.DetectedChange> Drain()
        {
            if (ReconcilePending)
            {
                ReconcilePending = false;
                Reconcile();
            }

            var result = new List<FileSystemDiffWatcher.DetectedChange>(Pending);
            Pending.Clear();
            return result;
        }

        /// <summary>
        /// Operations the bounded buffer had to refuse since the last call. Reported as a drop by
        /// the session, because silently losing a transition is worse than an honest truncation.
        /// </summary>
        public static int TakeOverflowCount()
        {
            int count = PendingOverflow;
            PendingOverflow = 0;
            return count;
        }

        /// <summary>Notes produced since the last call, as (name, detail) pairs for session events.</summary>
        public static List<KeyValuePair<string, string>> DrainNotes()
        {
            var result = new List<KeyValuePair<string, string>>(Notes);
            Notes.Clear();
            return result;
        }

        private static void Note(string name, string detail)
        {
            Notes.Add(new KeyValuePair<string, string>(name, detail ?? string.Empty));
        }

        /// <summary>Path list to carry across a domain reload (metadata is irrelevant for this source).</summary>
        public static CarriedBaselineEntry[] ExportPaths()
        {
            var result = new CarriedBaselineEntry[Known.Count];
            int index = 0;
            foreach (string path in Known)
                result[index++] = new CarriedBaselineEntry { p = path, l = 0, t = 0 };
            return result;
        }

        // ---- Unity callback ---- //

        /// <summary>
        /// Called by Unity after each import batch. <paramref name="didDomainReload"/> is the
        /// engine's own flag on 2021.2+; older editors have no such parameter and the postprocessor
        /// guesses it for the first batch of a restore (see the class below).
        /// </summary>
        internal static void Handle(string[] imported, string[] deleted, string[] moved, string[] movedFrom,
            bool didDomainReload)
        {
            if (!Armed) return;
            if (didDomainReload) return; // a reload reimports what is already known, not a human edit

            int total = (imported != null ? imported.Length : 0)
                        + (deleted != null ? deleted.Length : 0)
                        + (moved != null ? moved.Length : 0);
            // Opening a project or importing a package is not an edit; reporting thousands of
            // adds would drown the turn that actually matters. The changes are suppressed, but
            // the path set below still moves: a baseline stuck in the old world would make the
            // next scan report every imported file as new.
            bool suppressed = total > Options.BulkImportThreshold;
            if (suppressed) Note(SessionEventNames.BulkImportSkipped, total.ToString());

            // Dedupe is scoped to this one callback. Unity's arrays can overlap (a moved asset is
            // also reported as imported), but anything that arrives in a later callback has to
            // reach the session in order: add->delete nets to nothing only there.
            var emitted = new HashSet<string>(StringComparer.Ordinal);

            if (imported != null)
            {
                for (int i = 0; i < imported.Length; i++)
                {
                    string path = Normalize(imported[i]);
                    if (path == null) continue;
                    // Present in the known set means it already existed: this is a modification.
                    string operation = Known.Remove(path) ? ChangeOps.Modify : ChangeOps.Add;
                    Known.Add(path);
                    if (!suppressed) Enqueue(path, operation, emitted);
                }
            }

            if (deleted != null)
            {
                for (int i = 0; i < deleted.Length; i++)
                {
                    string path = Normalize(deleted[i]);
                    if (path == null) continue;
                    Known.Remove(path);
                    if (!suppressed) Enqueue(path, ChangeOps.Delete, emitted);
                }
            }

            if (moved != null && movedFrom != null)
            {
                int count = Math.Min(moved.Length, movedFrom.Length);
                for (int i = 0; i < count; i++)
                {
                    string from = Normalize(movedFrom[i]);
                    string to = Normalize(moved[i]);
                    if (from != null) Known.Remove(from);
                    if (to != null) Known.Add(to);
                    // Kept as delete + add so the report shape and the plugin wording stay as they are.
                    if (from != null && !suppressed) Enqueue(from, ChangeOps.Delete, emitted);
                    if (to != null && !suppressed) Enqueue(to, ChangeOps.Add, emitted);
                }
            }
        }

        // ---- Internals ---- //

        private static void Reconcile()
        {
            if (!TryEnumerateAssetPaths(out var current, out string error))
            {
                // Same rule as the scan watcher: an unreadable asset list is not an empty project.
                // Leave Known alone so the next successful reconcile still has a baseline.
                Note(SessionEventNames.FilesReconcileFailed, error);
                return;
            }

            foreach (string path in Known)
            {
                if (!current.Contains(path)) EnqueueInternal(path, ChangeOps.Delete);
            }

            foreach (string path in current)
            {
                if (!Known.Contains(path)) EnqueueInternal(path, ChangeOps.Add);
            }

            Known = current;

            // Even a clean diff cannot tell "modified while we were blind"; say so.
            Note(SessionEventNames.FilesReconciled, string.Empty);
        }

        private static bool TryEnumerateAssetPaths(out HashSet<string> set, out string error)
        {
            set = new HashSet<string>(StringComparer.Ordinal);
            error = null;

            string[] paths;
            try { paths = AssetDatabase.GetAllAssetPaths(); }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }

            if (paths == null)
            {
                error = "AssetDatabase returned no path list";
                return false;
            }

            for (int i = 0; i < paths.Length; i++)
            {
                string path = Normalize(paths[i]);
                if (path == null) continue;
                // Known is only ever consulted for Assets/ paths (EnqueueInternal drops the rest),
                // and the package cache alone can be tens of thousands of entries. Seeding it
                // would inflate the set that has to be carried across a domain reload.
                if (!path.StartsWith("Assets/", StringComparison.Ordinal)) continue;
                set.Add(path);
            }
            return true;
        }

        private static void Enqueue(string path, string operation, HashSet<string> emitted)
        {
            // Only the same operation is collapsed: imported and moved overlap by design, while a
            // different operation on the same path is a real state change the session must see.
            if (!emitted.Add(operation + "|" + path)) return;
            EnqueueInternal(path, operation);
        }

        private static void EnqueueInternal(string path, string operation)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (Options.ShouldIgnorePath(path)) return;
            // Packages and project settings are not project assets; the report speaks in Assets/.
            if (!path.StartsWith("Assets/", StringComparison.Ordinal)) return;
            if (AssetDatabase.IsValidFolder(path)) return;

            // The buffer has a hard cap so one editor tick cannot grow it with the size of the
            // import. What it refuses is counted and surfaced by the session; dropping silently is
            // how droppedChanges previously stayed 0 while truncated said true.
            if (Pending.Count >= PendingCapacity)
            {
                PendingOverflow++;
                return;
            }

            Pending.Add(new FileSystemDiffWatcher.DetectedChange { Path = path, Operation = operation });
        }

        private static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string normalized = path.Replace('\\', '/').TrimEnd('/');
            return normalized.Length == 0 ? null : normalized;
        }
    }

    /// <summary>
    /// The callback surface Unity looks for. It must live on a class deriving
    /// <see cref="AssetPostprocessor"/>; the work is delegated so the state stays in one place.
    /// </summary>
    internal sealed class AssetImportWatcherPostprocessor : AssetPostprocessor
    {
#if UNITY_2021_2_OR_NEWER
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths,
            bool didDomainReload)
        {
            AssetImportWatcher.Handle(importedAssets, deletedAssets, movedAssets, movedFromAssetPaths,
                didDomainReload);
        }
#else
        /// <summary>
        /// 2019.4-2021.1 only publish the four-argument shape (<c>didDomainReload</c> arrived in
        /// 2021.2). Unity finds this callback by name and invokes it with its own fixed argument
        /// list, so declaring only the five-argument overload is not a compile error there: every
        /// import batch then fails at invoke time with TargetParameterCountException.
        /// </summary>
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            AssetImportWatcher.Handle(importedAssets, deletedAssets, movedAssets, movedFromAssetPaths,
                AssetImportWatcher.TakeReloadBatchGuess());
        }
#endif
    }
}
#endif
