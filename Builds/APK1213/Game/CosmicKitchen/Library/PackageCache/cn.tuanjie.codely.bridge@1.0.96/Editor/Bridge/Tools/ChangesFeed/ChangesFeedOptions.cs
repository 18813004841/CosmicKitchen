using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Codely.ChangesFeed
{
    /// <summary>
    /// Recording parameters. Every value is clamped by <see cref="Clamp"/> before use, so a
    /// session can never outlive five minutes or buffer an unbounded number of changes.
    /// </summary>
    [Serializable]
    public sealed class ChangesFeedOptions
    {
        // Hard ceilings. Options can only make the budget smaller, never larger.
        public const float HardMaxDurationSeconds = 300f;
        public const int HardMaxChanges = 1000;
        public const int HardMaxFileChanges = 500;
        public const int HardMaxSessionEvents = 100;
        public const int HardMaxCachedObjects = 50000;
        public const int HardMaxCarriedBytes = 1024 * 1024;
        public const int HardLimitCarriedBytes = 4 * 1024 * 1024;

        public float ScanIntervalSeconds = 0.5f;
        public float MaxDurationSeconds = HardMaxDurationSeconds;
        public bool WatchFiles = true;
        public bool WatchScene = true;
        // Source of file-level changes. True uses Unity's import callbacks; false keeps the
        // periodic directory scan, which stays available as the rollback path.
        public bool UseAssetImportCallbacks = true;
        // Import batches above this size (open project, package import) are not human edits.
        public int BulkImportThreshold = 5000;
        public bool IncludePrefabStages = true;
        public bool IncludeMetaFiles = false;
        public int MaxChanges = HardMaxChanges;
        public int MaxFileChanges = HardMaxFileChanges;
        public int MaxSessionEvents = HardMaxSessionEvents;
        public int MaxCachedObjects = HardMaxCachedObjects;
        public int MaxCarriedBytes = HardMaxCarriedBytes;
        public bool KeepLastReport = false;
        // Project-relative prefixes the recorder never reports. The probe menu writes its scratch
        // assets under Assets/ChangesFeedProbe; ignoring them keeps manual verification out of a
        // real report. (The previous default pointed at a path this package never writes.)
        public string[] IgnorePathPrefixes = { "Assets/ChangesFeedProbe/" };
        public bool LogOnStop = false;

        // Property-level capture from the undo stream. Turning it off is the pre-feature behaviour:
        // objectModify still reports the component, just without the per-property detail.
        public bool CaptureProperties = true;
        // Off by default: the undo stream carries whatever the user typed, which includes API keys
        // and tokens. Only the property path travels unless the caller asks for the values.
        public bool CapturePropertyValues = false;
        public int MaxPropertiesPerObject = 8;
        public int MaxPropertyChanges = 300;
        public int MaxPropertyValueChars = 120;
        // Unity rewrites these by itself during normal editing; reporting them is pure noise.
        public string[] IgnorePropertyPaths = { "m_ObjectHideFlags", "m_EditorHideFlags" };

        public ChangesFeedOptions Clone()
        {
            var clone = JsonUtility.FromJson<ChangesFeedOptions>(JsonUtility.ToJson(this));
            return clone ?? new ChangesFeedOptions();
        }

        /// <summary>
        /// Applies the hard ceilings. When <paramref name="notes"/> is supplied it receives one
        /// line per value that had to be changed, so the caller can publish the effective
        /// contract instead of silently running with something other than what was asked for.
        /// </summary>
        public void Clamp(List<string> notes = null)
        {
            ScanIntervalSeconds = ClampFloat(notes, "scanIntervalSeconds", ScanIntervalSeconds,
                ScanIntervalSeconds <= 0f ? 0.5f : ScanIntervalSeconds, 0.1f, 10f);
            MaxDurationSeconds = ClampFloat(notes, "maxDurationSeconds", MaxDurationSeconds,
                MaxDurationSeconds <= 0f ? HardMaxDurationSeconds : MaxDurationSeconds,
                1f, HardMaxDurationSeconds);

            MaxChanges = ClampInt(notes, "maxChanges", MaxChanges, MaxChanges, 1, HardMaxChanges);
            MaxFileChanges = ClampInt(notes, "maxFileChanges", MaxFileChanges, MaxFileChanges, 1,
                Mathf.Min(HardMaxFileChanges, MaxChanges));
            MaxSessionEvents = ClampInt(notes, "maxSessionEvents", MaxSessionEvents, MaxSessionEvents,
                1, HardMaxSessionEvents);
            MaxCachedObjects = ClampInt(notes, "maxCachedObjects", MaxCachedObjects, MaxCachedObjects,
                100, HardMaxCachedObjects);
            MaxCarriedBytes = ClampInt(notes, "maxCarriedBytes", MaxCarriedBytes, MaxCarriedBytes,
                64 * 1024, HardMaxCarriedBytes);

            MaxPropertiesPerObject = ClampInt(notes, "maxPropertiesPerObject", MaxPropertiesPerObject,
                MaxPropertiesPerObject, 1, 32);
            BulkImportThreshold = ClampInt(notes, "bulkImportThreshold", BulkImportThreshold,
                BulkImportThreshold, 100, 200000);
            MaxPropertyChanges = ClampInt(notes, "maxPropertyChanges", MaxPropertyChanges,
                MaxPropertyChanges, 0, 1000);
            MaxPropertyValueChars = ClampInt(notes, "maxPropertyValueChars", MaxPropertyValueChars,
                MaxPropertyValueChars, 16, 512);

            if (IgnorePathPrefixes == null) IgnorePathPrefixes = new string[0];
            if (IgnorePropertyPaths == null) IgnorePropertyPaths = new string[0];
        }

        private static float ClampFloat(List<string> notes, string name, float requested, float value,
            float min, float max)
        {
            float clamped = Mathf.Clamp(value, min, max);
            if (notes != null && !Mathf.Approximately(clamped, requested))
                notes.Add(Note(name, requested, clamped));
            return clamped;
        }

        private static int ClampInt(List<string> notes, string name, int requested, int value,
            int min, int max)
        {
            int clamped = Mathf.Clamp(value, min, max);
            if (notes != null && clamped != requested) notes.Add(Note(name, requested, clamped));
            return clamped;
        }

        private static string Note(string name, object requested, object applied)
        {
            return name + " " + Convert.ToString(requested, CultureInfo.InvariantCulture) +
                   " -> " + Convert.ToString(applied, CultureInfo.InvariantCulture);
        }

        /// <summary>Exact-match filter for serialized property paths (e.g. "m_ObjectHideFlags").</summary>
        public bool ShouldIgnoreProperty(string propertyPath)
        {
            if (string.IsNullOrEmpty(propertyPath)) return true;

            var ignored = IgnorePropertyPaths;
            if (ignored == null) return false;
            for (int i = 0; i < ignored.Length; i++)
            {
                if (!string.IsNullOrEmpty(ignored[i]) &&
                    string.Equals(ignored[i], propertyPath, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Project-relative asset path filter (e.g. "Assets/Scenes/Main.unity").</summary>
        public bool ShouldIgnorePath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return true;
            if (!IncludeMetaFiles && assetPath.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) return true;
            if (assetPath.EndsWith("~", StringComparison.Ordinal) ||
                assetPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) return true;
            if (assetPath.EndsWith("/.DS_Store", StringComparison.Ordinal) ||
                assetPath.Equals("Assets/.DS_Store", StringComparison.Ordinal)) return true;

            var prefixes = IgnorePathPrefixes;
            if (prefixes == null) return false;
            for (int i = 0; i < prefixes.Length; i++)
            {
                var prefix = prefixes[i];
                if (!string.IsNullOrEmpty(prefix) &&
                    assetPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}