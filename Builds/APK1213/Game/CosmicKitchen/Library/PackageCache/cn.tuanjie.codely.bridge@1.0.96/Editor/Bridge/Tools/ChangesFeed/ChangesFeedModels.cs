using System;
using System.Globalization;

namespace Codely.ChangesFeed
{
    /// <summary>
    /// Wire version of the report JSON. One copy on purpose: the engine-backed feed has to emit
    /// exactly the shape the legacy recorder emits, so the number cannot live with either
    /// implementation.
    /// </summary>
    public static class ChangesFeedSchema
    {
        public const int Version = 5;
    }

    // ---- Operation names (kept as constants so the JSON contract is greppable) ---- //

    public static class ChangeOps
    {
        public const string Add = "add";
        public const string Modify = "modify";
        public const string Delete = "delete";

        /// <summary>
        /// Folds two observations of the same path into the one state a directory scan could have
        /// seen. Returns null when they cancel out (add followed by delete), which is what stops a
        /// net-zero transition from consuming a cap slot twice.
        /// </summary>
        internal static string Merge(string existing, string incoming)
        {
            if (existing == incoming) return existing;

            if (existing == Add)
            {
                if (incoming == Delete) return null;   // add then delete: net nothing
                return Add;                            // add then modify
            }

            if (existing == Delete)
            {
                // delete then re-created: report a modification, not a second add
                return Modify;
            }

            // existing == modify
            if (incoming == Delete) return Delete;
            return Modify;
        }

        public const string ObjectCreate = "objectCreate";
        public const string ObjectDestroy = "objectDestroy";
        public const string ComponentAdd = "componentAdd";
        public const string ComponentRemove = "componentRemove";
        public const string ObjectModify = "objectModify";
        public const string Reparent = "reparent";
        public const string PrefabInstanceUpdated = "prefabInstanceUpdated";
        // Property edits on an asset, a settings object or an unsaved object: same shape as
        // objectModify, but the address is an asset path (or a type name) instead of a hierarchy.
        public const string AssetModify = "assetModify";
        // No sibling-order op: this engine exposes no ObjectChangeKind for pure reorders, so they
        // surface as the coarse hierarchyChangedUnattributed marker instead.
    }

    public static class SessionEventNames
    {
        public const string SessionStarted = "sessionStarted";
        public const string SceneOpened = "sceneOpened";
        public const string SceneClosed = "sceneClosed";
        public const string SceneSaved = "sceneSaved";
        public const string PrefabStageOpened = "prefabStageOpened";
        public const string PrefabStageClosed = "prefabStageClosed";
        public const string DomainReload = "domainReload";
        public const string EnterPlayMode = "enterPlayMode";
        public const string AutoStop = "autoStop";
        public const string Degraded = "degraded";
        public const string HierarchyUnattributed = "hierarchyChangedUnattributed";
        public const string BaselineRebuilt = "baselineRebuilt";
        // File-source notes. Kept as constants because the report JSON is a contract: consumers
        // match on these names, so they must be greppable rather than inline literals.
        public const string FilesReconciled = "filesReconciled";
        public const string FilesReconcileFailed = "filesReconcileFailed";
        public const string FilesScanFailed = "filesScanFailed";
        public const string BulkImportSkipped = "bulkImportSkipped";
        public const string FileChangesTruncated = "fileChangesTruncated";
    }

    public static class StopReasons
    {
        public const string Manual = "manual";
        public const string DurationLimit = "durationLimit";
        public const string EditorQuit = "editorQuit";
        public const string Peek = "peek";
    }

    // ---- Record DTOs (plain classes: JsonUtility-serializable, no polymorphism) ---- //

    [Serializable]
    public sealed class FileChange
    {
        public string path;
        public string guid;
        public string assetType;
        public string operation;
        public string timestampUtc;
        public bool observedAfterReload;
    }

    [Serializable]
    public sealed class PropertyChange
    {
        public string path;
        public string from;
        public string to;
        // True when the recorder saw the edit but withheld the values on purpose: the undo stream
        // carries whatever the user typed, including credentials, so values need an explicit
        // opt-in. Kept explicit so an empty from/to is never mistaken for "the field was empty".
        // Defaults to true: a future writer that forgets to set it withholds rather than leaks.
        public bool valueOmitted = true;

        // Internal, never serialized: a salted hash of the value, used to keep the net-zero rule
        // working while the value itself is withheld. Carried across a reload by the carrier.
        [NonSerialized] public long fromFingerprint;
        [NonSerialized] public long toFingerprint;
    }

    /// <summary>
    /// Salted, non-reversible value fingerprint. The recorder needs to know "did this field come
    /// back to where it started" even when it must not keep the value; a hash answers that
    /// question without storing the secret. The salt is per session and travels in the carrier,
    /// so a fingerprint cannot be matched against a precomputed table.
    /// </summary>
    internal static class PropertyFingerprint
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private static string _salt = string.Empty;

        public static void SetSalt(string salt)
        {
            _salt = salt ?? string.Empty;
        }

        public static string NewSalt()
        {
            // Not a secret itself: only a nonce that makes the hash table useless.
            return Guid.NewGuid().ToString("N").Substring(0, 16);
        }

        public static long Of(string value)
        {
            if (value == null) return 0L;

            ulong hash = OffsetBasis;
            for (int i = 0; i < _salt.Length; i++)
            {
                hash ^= _salt[i];
                hash *= Prime;
            }
            for (int i = 0; i < value.Length; i++)
            {
                hash ^= value[i];
                hash *= Prime;
            }
            return unchecked((long)hash);
        }
    }

    [Serializable]
    public sealed class ObjectChange
    {
        public string operation;
        public string targetKind;
        public string targetPath;
        public string objectPath;
        public string objectName;
        // Decimal strings on purpose: these are 64-bit on Unity 6.5 (EntityId), and a JSON number
        // silently loses precision past 2^53 in a JavaScript consumer. Null means "no identity".
        public string objectInstanceId;
        public string componentType;
        public string componentInstanceId;
        public string fromObjectPath;
        public string timestampUtc;
        // Only objectModify carries these; null for every other operation keeps the report small.
        public PropertyChange[] properties;
    }

    [Serializable]
    public sealed class SessionEvent
    {
        public string name;
        public string detail;
        public string timestampUtc;
    }

    [Serializable]
    public sealed class ChangeSummary
    {
        public int fileAdd;
        public int fileModify;
        public int fileDelete;
        public int objectCreate;
        public int objectDestroy;
        public int componentAdd;
        public int componentRemove;
        public int objectModify;
        public int reparent;
        public int prefabInstanceUpdated;
        public int assetModify;
        public int totalChanges;
        public bool truncated;
        public int droppedChanges;
        // Property-level detail: how many (object, component, property) triples were reported, and
        // whether any were dropped because a cap was reached.
        public int propertyChanges;
        public bool propertiesTruncated;
    }

    // ---- Small helpers shared by every writer of the DTOs ---- //

    public static class ChangeText
    {
        public const int MaxPathChars = 512;
        public const int MaxNameChars = 256;
        public const int MaxTypeChars = 128;
        public const int MaxPropertyPathChars = 256;
        public const int MaxPropertyValueChars = 120;

        public static string Clamp(string value, int maxChars)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            if (maxChars <= 0) return string.Empty;
            if (value.Length <= maxChars) return value;

            // Never cut a surrogate pair in half: the report is JSON that a consumer has to
            // parse, and an unpaired surrogate makes the payload invalid.
            int cut = maxChars;
            if (char.IsHighSurrogate(value[cut - 1])) cut--;
            return value.Substring(0, cut);
        }

        public static string Utc(DateTime when)
        {
            return when.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Decimal text for a raw 64-bit instance id, or null when there is no identity. Instance
        /// ids travel as strings because a Unity 6.5 EntityId can exceed the 2^53 range that a
        /// JavaScript consumer can hold as a JSON number.
        /// </summary>
        public static string InstanceId(long instanceId)
        {
            return instanceId == 0 ? null : instanceId.ToString(CultureInfo.InvariantCulture);
        }

        public static string Now()
        {
            return Utc(DateTime.UtcNow);
        }
    }
}