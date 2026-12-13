using System.Collections.Generic;

namespace Codely.ChangesFeed
{
    /// <summary>The three change kinds the engine recorder reports.</summary>
    public enum EngineFileChangeKind
    {
        Added = 0,
        Modified = 1,
        Deleted = 2,
    }

    /// <summary>
    /// One record from the engine's <c>FileBatch</c>, in the shape this package understands.
    /// The engine's own record types stay behind the <c>ENABLE_AGENT_AUTHORING</c> guard; this is
    /// the plain translation the normalizer consumes, which is why it can be tested anywhere.
    /// </summary>
    public struct EngineFileRecord
    {
        public string Path;
        public EngineFileChangeKind Kind;
        public bool Unsaved;
    }
    /// <summary>
    /// Turns the engine's record list into the report rows the changes feed already publishes.
    /// </summary>
    internal static class EngineFileNormalizer
    {
        public static List<FileChange> Normalize(IList<EngineFileRecord> records,
            ChangesFeedOptions options, out int dropped, out int skipped)
        {
            dropped = 0;
            skipped = 0;

            var files = new List<FileChange>();
            if (records == null) return files;

            int maxFiles = options != null ? options.MaxFileChanges : ChangesFeedOptions.HardMaxFileChanges;
            if (maxFiles <= 0) maxFiles = ChangesFeedOptions.HardMaxFileChanges;

            for (int i = 0; i < records.Count; i++)
            {
                EngineFileRecord record = records[i];
                // Scope, .meta, temp/backup suffixes and the caller's ignore prefixes all live in
                // one place. The engine path must not grow a second, divergent filter set.
                if (!IsUnderAssets(record.Path) ||
                    (options != null && options.ShouldIgnorePath(record.Path)))
                {
                    skipped++;
                    continue;
                }

                string operation = OperationFor(record.Kind);
                if (operation == null)
                {
                    skipped++;
                    continue;
                }

                // Only a row that survives filtering can spend a cap slot, so the dropped count
                // reflects what the report actually lost.
                if (files.Count >= maxFiles)
                {
                    dropped++;
                    continue;
                }

                files.Add(new FileChange
                {
                    path = record.Path,
                    operation = operation,
                    timestampUtc = ChangeText.Now(),
                });
            }

            return files;
        }

        /// <summary>
        /// The recorder observes the whole project, but this feed has always reported Assets/ only.
        /// Keeping the scope here also keeps our own .codely-cli state files out of the report.
        /// </summary>
        private static bool IsUnderAssets(string path)
        {
            return !string.IsNullOrEmpty(path) &&
                   path.StartsWith("Assets/", global::System.StringComparison.Ordinal);
        }

        private static string OperationFor(EngineFileChangeKind kind)
        {
            switch (kind)
            {
                case EngineFileChangeKind.Added: return ChangeOps.Add;
                case EngineFileChangeKind.Modified: return ChangeOps.Modify;
                case EngineFileChangeKind.Deleted: return ChangeOps.Delete;
                default: return null;
            }
        }
    }
}
