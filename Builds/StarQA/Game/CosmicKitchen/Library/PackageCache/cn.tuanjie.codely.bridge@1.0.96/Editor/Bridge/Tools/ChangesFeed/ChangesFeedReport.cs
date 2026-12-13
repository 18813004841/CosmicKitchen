using System;
using UnityEngine;

namespace Codely.ChangesFeed
{
    [Serializable]
    public sealed class RecorderIdentity
    {
        public string editorInstanceId;
        public string sessionId;
        public int sequence;
        public int resumeCount;
    }

    [Serializable]
    public sealed class ProjectInfo
    {
        public string editorVersion;
        public string activeScene;
        public string[] openScenes;
    }

    [Serializable]
    public sealed class IntegrityInfo
    {
        public bool baselineRebuilt;
        public bool degraded;
        public int observedAfterReload;
    }

    /// <summary>
    /// The payload handed back by <see cref="ChangesFeed.Stop"/>. Serialize with
    /// <see cref="ToJson"/>; the cached string never participates in JSON output itself.
    /// </summary>
    [Serializable]
    public sealed class ChangesFeedReport
    {
        public int schemaVersion = ChangesFeedSchema.Version;
        public RecorderIdentity recorder;
        public string startedAtUtc;
        public string expiresAtUtc;
        public string stoppedAtUtc;
        public double durationSeconds;
        public bool autoStopped;
        public string stopReason;
        public IntegrityInfo integrity;
        public ProjectInfo project;
        public ChangeSummary summary;
        public FileChange[] files;
        public ObjectChange[] objectChanges;
        public SessionEvent[] sessionEvents;

        [NonSerialized] private string _json;

        public string ToJson(bool pretty = true)
        {
            _json = JsonUtility.ToJson(this, pretty);
            return _json;
        }

        /// <summary>Cached JSON produced by the last <see cref="ToJson"/> call (may be null).</summary>
        public string Json
        {
            get { return _json; }
        }
    }

    /// <summary>Lightweight live view returned by <see cref="ChangesFeed.Current"/>.</summary>
    public sealed class ChangesFeedSessionInfo
    {
        public string SessionId;
        public string EditorInstanceId;
        public int Sequence;
        public int ResumeCount;
        public string State;
        public string StartedAtUtc;
        public string ExpiresAtUtc;
        public double MaxDurationSeconds;
        public double RecordedSeconds;
        public double RemainingSeconds;
        public int FileChanges;
        public int ObjectChanges;
        public int SessionEvents;
        public int DroppedChanges;
        public bool Truncated;
        // Effective capabilities of the running session, so status never has to guess.
        public bool CaptureProperties;
        public bool CapturePropertyValues;
    }
}