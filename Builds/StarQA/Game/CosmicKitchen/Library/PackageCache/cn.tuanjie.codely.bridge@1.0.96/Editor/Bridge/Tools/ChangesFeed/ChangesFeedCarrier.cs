#if !ENABLE_AGENT_AUTHORING
using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Codely.ChangesFeed
{
    /// <summary>Compact baseline row (short names keep the carried payload small).</summary>
    [Serializable]
    public sealed class CarriedBaselineEntry
    {
        public string p;   // project-relative path
        public long l;     // file length
        public long t;     // last-write ticks (UTC)
    }

    /// <summary>
    /// The project path set, stored apart from the rest of the session.
    ///
    /// It is the only large field, and only a restore right after a domain reload reads it, so it
    /// lives in its own entry instead of riding along with every periodic save. The session id and
    /// start tick pair it with the change list it belongs to: a leftover blob from another session
    /// must never become this session's pre-image.
    /// </summary>
    [Serializable]
    public sealed class CarriedFileBaseline
    {
        public string sessionId;
        public long startedAtUtcTicks;
        public CarriedBaselineEntry[] entries;
    }

    /// <summary>One accumulated property edit of the session ledger.</summary>
    [Serializable]
    public sealed class CarriedPropertyEntry
    {
        public string key;    // object+component ledger key
        public string path;   // serialized property path
        public string from;
        public string to;
        // Fingerprints travel instead of values whenever the values are withheld: restore needs
        // them to keep the net-zero rule, and a hash is not the secret.
        public long fromFp;
        public long toFp;
        public bool valueOmitted;
    }

    /// <summary>
    /// Everything needed to synthesize an object modify when no structural event ever arrived for
    /// the target. Carried alongside the ledger because property edits outlive their entry.
    /// </summary>
    [Serializable]
    public sealed class CarriedPropertyTarget
    {
        public string key;
        public string operation;
        public string targetKind;
        public string targetPath;
        public string objectPath;
        public string objectName;
        public string componentType;
        public long objectInstanceId;
        public long componentInstanceId;
    }

    /// <summary>
    /// Exactly the state that has to survive a domain reload. Component/path baselines are
    /// deliberately absent: instance ids are invalidated by the reload, so carrying them is
    /// both useless and large.
    /// </summary>
    [Serializable]
    public sealed class ChangesFeedCarriedState
    {
        public int schemaVersion = ChangesFeedCarrier.SchemaVersion;
        public string editorInstanceId;
        public string sessionId;
        public int sequence;
        public int resumeCount;
        public long startedAtUtcTicks;
        public long expiresAtUtcTicks;
        public bool frozen;
        // Collection deadline of a frozen session; 0 for a session that is still recording.
        public long frozenReleaseUtcTicks;
        public string stopReason;
        public bool truncated;
        public bool propertiesTruncated;
        public bool degraded;
        // Integrity bit: whether the file baseline had to be rebuilt (no pre-image).
        public bool baselineRebuilt;
        // Nonce for the property-value fingerprints; carrying it keeps them comparable after a
        // reload without carrying anything derived from the secret itself.
        public string fingerprintSalt;
        public int droppedChanges;
        public ChangesFeedOptions options;
        public FileChange[] files;
        public ObjectChange[] objectChanges;
        public SessionEvent[] sessionEvents;
        // Transport slot only: Save() moves this array into its own session state entry and never
        // serializes it as part of this object. Null means "the caller had no fresh path set".
        public CarriedBaselineEntry[] baseline;
        public bool baselineDropped;
        // Property detail has to cross the reload too: it is materialised onto the report only at
        // stop time, so without this the first half of a session silently loses its `properties`.
        public CarriedPropertyEntry[] propertyLedger;
        public CarriedPropertyTarget[] propertyTargets;
    }

    /// <summary>
    /// Carries a live session across a domain reload. The only medium used is
    /// <see cref="SessionState"/>: memory-only, atomic, and gone when the editor process exits
    /// (so no change data is ever written to disk and a crashed session leaves nothing behind).
    /// </summary>
    public static class ChangesFeedCarrier
    {
        // Bumped with the two-entry layout: an in-flight payload written by the previous build
        // carries its baseline inline, and must be rejected rather than silently half-read.
        // 4: property values are withheld by default (valueOmitted) and instance ids travel as
        // decimal strings on the wire, so a payload from the previous contract is not readable.
        // 5: property rows carry a salted fingerprint and their omitted flag, and the state
        // carries the fingerprint salt plus the baselineRebuilt integrity bit.
        public const int SchemaVersion = 5;
        private const string StateKey = "Codely.ChangesFeed.state.v1";
        private const string BaselineKey = "Codely.ChangesFeed.baseline.v1";

        /// <summary>
        /// Serializes and stores the session. The path set is written to its own entry, and only
        /// when the caller supplies one, so a periodic carry stays small and cheap. An oversized
        /// path set is dropped rather than allowed to cost the whole session: re-enumerating after
        /// the reload is the documented fallback for a missing baseline.
        /// </summary>
        public static void Save(ChangesFeedCarriedState state, int maxCarriedBytes)
        {
            if (state == null) return;

            try
            {
                CarriedBaselineEntry[] baseline = state.baseline;
                state.baseline = null;

                string baselineJson = null;
                if (baseline != null && baseline.Length > 0)
                {
                    var blob = new CarriedFileBaseline
                    {
                        sessionId = state.sessionId,
                        startedAtUtcTicks = state.startedAtUtcTicks,
                        entries = baseline,
                    };

                    string candidate = JsonUtility.ToJson(blob);
                    // Bytes, not chars: a UTF-8 payload with CJK content is up to 3x its length.
                    if (Encoding.UTF8.GetByteCount(candidate) >
                        Math.Min(maxCarriedBytes, ChangesFeedOptions.HardLimitCarriedBytes))
                    {
                        state.baselineDropped = true;
                    }
                    else
                    {
                        baselineJson = candidate;
                    }
                }

                string json = JsonUtility.ToJson(state);
                if (Encoding.UTF8.GetByteCount(json) > ChangesFeedOptions.HardLimitCarriedBytes)
                {
                    Clear();
                    Debug.LogWarning("[ChangesFeed] carried state exceeded the hard limit; session will not survive a reload.");
                    return;
                }

                SessionState.SetString(StateKey, json);
                if (baselineJson != null) SessionState.SetString(BaselineKey, baselineJson);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ChangesFeed] carrier save failed: {e.Message}");
            }
        }

        /// <summary>
        /// Reads stored state. Returns false when there is nothing to restore; <paramref name="error"/>
        /// is non-empty only for a corrupted/unsupported payload (the entry is cleared in that case).
        /// </summary>
        public static bool TryLoad(out ChangesFeedCarriedState state, out string error)
        {
            state = null;
            error = null;

            string raw;
            try { raw = SessionState.GetString(StateKey, null); }
            catch (Exception e)
            {
                error = $"read failed: {e.Message}";
                return false;
            }

            if (string.IsNullOrEmpty(raw)) return false;

            ChangesFeedCarriedState loaded = null;
            try { loaded = JsonUtility.FromJson<ChangesFeedCarriedState>(raw); }
            catch (Exception) { loaded = null; }

            if (loaded == null)
            {
                Clear();
                error = "corrupt payload";
                return false;
            }

            if (loaded.schemaVersion != SchemaVersion)
            {
                Clear();
                error = $"unsupported schemaVersion {loaded.schemaVersion}";
                return false;
            }

            // The path set lives in its own entry, tagged with the session it belongs to. Anything
            // that does not pair up is treated as "not carried", which is the same state as an
            // oversized baseline: the restore re-enumerates and reports the blind window.
            // JsonUtility round-trips a null array as an empty one, so normalize to null here
            // instead of leaving two shapes for "there is no path set".
            loaded.baseline = null;
            if (!loaded.baselineDropped)
            {
                loaded.baselineDropped = true;

                string baselineRaw = null;
                try { baselineRaw = SessionState.GetString(BaselineKey, null); }
                catch (Exception) { }

                if (!string.IsNullOrEmpty(baselineRaw))
                {
                    CarriedFileBaseline blob = null;
                    try { blob = JsonUtility.FromJson<CarriedFileBaseline>(baselineRaw); }
                    catch (Exception) { blob = null; }

                    if (blob != null && blob.entries != null &&
                        blob.startedAtUtcTicks == loaded.startedAtUtcTicks &&
                        string.Equals(blob.sessionId, loaded.sessionId, StringComparison.Ordinal))
                    {
                        loaded.baseline = blob.entries;
                        loaded.baselineDropped = false;
                    }
                }
            }

            state = loaded;
            return true;
        }

        public static bool HasState
        {
            get
            {
                try { return !string.IsNullOrEmpty(SessionState.GetString(StateKey, null)); }
                catch (Exception) { return false; }
            }
        }

        public static void Clear()
        {
            try { SessionState.EraseString(StateKey); }
            catch (Exception) { }

            try { SessionState.EraseString(BaselineKey); }
            catch (Exception) { }
        }
    }
}
#endif
