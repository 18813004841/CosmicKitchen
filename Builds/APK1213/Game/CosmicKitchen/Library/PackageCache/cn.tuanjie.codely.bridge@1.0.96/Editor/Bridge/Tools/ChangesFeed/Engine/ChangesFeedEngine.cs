using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Codely.ChangesFeed.Engine
{
    /// <summary>
    /// Thin session around the engine recorder: it opens the window, closes it on request or when
    /// the time budget runs out, and turns the batch into the report the tools publish.
    ///
    /// The window state is never tracked here — it is asked of the engine, which is the only place
    /// that knows it. What this type does keep is the minimum needed to build a report (session id,
    /// start/expiry, options) and the report produced by an automatic stop.
    /// </summary>
    [InitializeOnLoad]
    internal static class ChangesFeedEngine
    {
        private const string StateKey = "Codely.ChangesFeed.Engine.state.v1";
        private const int StateVersion = 1;

        /// <summary>
        /// What has to outlive a domain reload. Only the session's identity and its budget are
        /// carried: the evidence itself lives in the engine's native session and never needed
        /// moving.
        /// </summary>
        [Serializable]
        private sealed class CarriedState
        {
            public int version;
            public string sessionId;
            public long startedAtTicks;
            public long expiresAtTicks;
            public double deadline;
            public string optionsJson;
            // Set once the deadline closed the window: the report belongs to the session that
            // produced it and has to stay collectable even if a reload clears the statics.
            public string pendingReportJson;
        }

        static ChangesFeedEngine()
        {
            // Runs on every domain load, including the first one. delayCall keeps the restore out
            // of the import/compile phase, where the recorder is not usable yet.
            EditorApplication.delayCall += RestoreFromSessionState;
        }

        private static ChangesFeedOptions s_Options;
        private static string s_SessionId;
        private static DateTime s_StartedAtUtc;
        private static DateTime s_ExpiresAtUtc;
        private static double s_Deadline;
        private static bool s_Started;
        private static bool s_Subscribed;
        private static ChangesFeedReport s_PendingReport;

        /// <summary>
        /// A recording is live only while this session owns an engine window. The native window is
        /// global, so its mere existence says nothing about ownership: another consumer may have
        /// opened it.
        /// </summary>
        public static bool IsRecording
        {
            get { return s_Started && EngineCapture.IsCapturing(); }
        }

        /// <summary>A report produced by the time budget, waiting for the caller to collect it.</summary>
        public static bool HasPendingReport
        {
            get { return s_PendingReport != null; }
        }

        /// <summary>
        /// The session a pending report belongs to. A caller that gets a refused start or a
        /// stopped status needs this to know which session is still holding its evidence.
        /// </summary>
        public static string PendingSessionId
        {
            get
            {
                if (s_PendingReport == null || s_PendingReport.recorder == null) return string.Empty;
                return s_PendingReport.recorder.sessionId ?? string.Empty;
            }
        }

        public static string SessionId
        {
            get { return s_SessionId ?? string.Empty; }
        }

        public static string StartedAtUtc
        {
            get { return s_Started ? ChangeText.Utc(s_StartedAtUtc) : string.Empty; }
        }

        public static string ExpiresAtUtc
        {
            get { return s_Started ? ChangeText.Utc(s_ExpiresAtUtc) : string.Empty; }
        }

        public static double RecordedSeconds
        {
            get
            {
                if (!s_Started) return 0d;
                double seconds = (DateTime.UtcNow - s_StartedAtUtc).TotalSeconds;
                return seconds < 0d ? 0d : seconds;
            }
        }

        public static double RemainingSeconds
        {
            get
            {
                if (!s_Started) return 0d;
                double seconds = s_Deadline - EditorApplication.timeSinceStartup;
                return seconds < 0d ? 0d : seconds;
            }
        }

        public static bool Start(ChangesFeedOptions options, out string error)
        {
            error = null;

            if (s_PendingReport != null)
            {
                // Two live reports with overlapping windows would make every stop ambiguous.
                error = "a finished report from session " + PendingSessionId + " is waiting; " +
                        "call changes_feed_stop to collect it before starting another one";
                return false;
            }

            if (EngineCapture.IsCapturing())
            {
                // The engine reports an open window; whether it is ours decides the wording only.
                error = s_Started
                    ? $"already recording (session {s_SessionId}, {RemainingSeconds:F0}s left); " +
                      "stop or cancel it first"
                    : "an engine capture window is already open but no changes-feed session owns it " +
                      "(a domain reload or another consumer left it behind); restart the editor to clear it";
                return false;
            }

            s_Options = options ?? new ChangesFeedOptions();
            s_Options.Clamp();

            if (!EngineCapture.Start(ProjectRoot))
            {
                error = DescribeRefusal();
                return false;
            }

            s_SessionId = Guid.NewGuid().ToString("N");
            s_StartedAtUtc = DateTime.UtcNow;
            s_ExpiresAtUtc = s_StartedAtUtc.AddSeconds(s_Options.MaxDurationSeconds);
            s_Deadline = EditorApplication.timeSinceStartup + s_Options.MaxDurationSeconds;
            s_Started = true;
            Subscribe();
            SaveState();
            return true;
        }

        /// <summary>
        /// Closes the window and returns its report, or hands back the report the time budget
        /// already produced. Null when there is nothing to collect, or when the native close
        /// failed; <paramref name="error"/> then carries the reason instead of a fake empty report.
        /// </summary>
        public static ChangesFeedReport Stop(out string error)
        {
            error = null;

            if (s_PendingReport != null)
            {
                ChangesFeedReport pending = s_PendingReport;
                s_PendingReport = null;
                ClearSavedState();
                return pending;
            }

            // A window this session does not own is left untouched: another consumer opened it.
            if (!s_Started || !EngineCapture.IsCapturing()) return null;

            // The caller takes delivery on this call, so the report must not also be parked: that
            // would hand the same evidence out twice and block the next start.
            bool expired = EditorApplication.timeSinceStartup >= s_Deadline;
            return Collect(expired, deliverToCaller: true, out error);
        }

        /// <summary>Same as <see cref="Stop(out string)"/> for callers that ignore the reason.</summary>
        public static ChangesFeedReport Stop()
        {
            string ignored;
            return Stop(out ignored);
        }

        /// <summary>Discards this session's window and anything it observed.</summary>
        public static void Cancel()
        {
            s_PendingReport = null;

            // Only a window this session opened may be discarded.
            if (s_Started && EngineCapture.IsCapturing()) EngineCapture.Stop();

            FinishLive();
        }

        /// <summary>
        /// Deadline check. Called from the editor update loop; the timestamp is a parameter so the
        /// expiry path can be exercised without waiting five minutes.
        /// </summary>
        internal static void Tick(double nowSeconds)
        {
            if (!s_Started || !s_Subscribed) return;
            if (nowSeconds < s_Deadline) return;

            string ignored;
            // Nobody is collecting synchronously: the report has to wait for a later stop.
            Collect(expired: true, deliverToCaller: false, out ignored);
        }

        /// <summary>
        /// Builds the report for a session that is ending. <paramref name="deliverToCaller"/> says
        /// whether this call hands the report back, which decides if it also has to stay parked
        /// for a later collection.
        /// </summary>
        private static ChangesFeedReport Collect(bool expired, bool deliverToCaller, out string error)
        {
            error = null;

            double duration = RecordedSeconds;
            string sessionId = s_SessionId;
            DateTime started = s_StartedAtUtc;
            DateTime expires = s_ExpiresAtUtc;
            ChangesFeedOptions options = s_Options ?? new ChangesFeedOptions();

            EngineCaptureResult result = EngineCapture.Stop();
            if (!result.Success)
            {
                // The window may still be open when the native close threw. Keeping the session
                // alive lets the caller retry instead of silently losing the whole window.
                error = "the engine recorder failed to close its window: " + result.Error;
                if (!EngineCapture.IsCapturing()) FinishLive();
                return null;
            }

            List<FileChange> files = EngineFileNormalizer.Normalize(result.Records, options, out int dropped, out _);

            ChangesFeedReport report = EngineReportBuilder.Build(new EngineReportInput
            {
                SessionId = sessionId,
                StartedAtUtc = ChangeText.Utc(started),
                ExpiresAtUtc = ChangeText.Utc(expires),
                DurationSeconds = Math.Round(duration, 3),
                StopReason = expired ? StopReasons.DurationLimit : StopReasons.Manual,
                AutoStopped = expired,
                EditorVersion = Application.unityVersion,
                ActiveScene = ActiveScenePath,
                OpenScenes = OpenScenePaths(),
                Files = files,
                Dropped = dropped,
            });

            if (expired && !deliverToCaller)
            {
                // Nobody asked for it yet, so it has to outlive a domain reload.
                s_PendingReport = report;
                FinishLive(keepPending: true);
            }
            else
            {
                FinishLive();
            }

            return report;
        }

        /// <summary>
        /// Ends the managed side of the session. The saved state is kept only when a pending
        /// report still has to be collectable after a reload.
        /// </summary>
        private static void FinishLive(bool keepPending = false)
        {
            s_Started = false;
            Unsubscribe();

            if (keepPending && s_PendingReport != null) SaveState();
            else ClearSavedState();
        }

        /// <summary>
        /// Rebuilds the session after a domain reload. Safe to call at any time: with no saved
        /// state it does nothing, and when the window did not survive it drops the state instead of
        /// resurrecting a session that can never be collected.
        /// </summary>
        internal static void RestoreFromSessionState()
        {
            string json = SessionState.GetString(StateKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;

            CarriedState carried;
            try
            {
                carried = JsonUtility.FromJson<CarriedState>(json);
            }
            catch (Exception)
            {
                carried = null;
            }

            if (carried == null || carried.version != StateVersion)
            {
                ClearSavedState();
                return;
            }

            if (!string.IsNullOrEmpty(carried.pendingReportJson))
            {
                // The deadline closed the window before the caller collected the report.
                try
                {
                    s_PendingReport = JsonUtility.FromJson<ChangesFeedReport>(carried.pendingReportJson);
                }
                catch (Exception)
                {
                    s_PendingReport = null;
                }

                if (s_PendingReport == null)
                {
                    ClearSavedState();
                    return;
                }

                s_Started = false;
                return;
            }

            if (string.IsNullOrEmpty(carried.sessionId))
            {
                ClearSavedState();
                return;
            }

            if (!EngineCapture.IsCapturing())
            {
                // Editor restart, crash, or the window was stopped elsewhere.
                ClearSavedState();
                return;
            }

            s_SessionId = carried.sessionId;
            s_StartedAtUtc = new DateTime(carried.startedAtTicks, DateTimeKind.Utc);
            s_ExpiresAtUtc = new DateTime(carried.expiresAtTicks, DateTimeKind.Utc);
            // timeSinceStartup is process-relative, so the stored deadline stays comparable.
            s_Deadline = carried.deadline;
            s_Options = string.IsNullOrEmpty(carried.optionsJson)
                ? new ChangesFeedOptions()
                : JsonUtility.FromJson<ChangesFeedOptions>(carried.optionsJson) ?? new ChangesFeedOptions();
            s_Started = true;
            Subscribe();
        }

        private static void SaveState()
        {
            if (!s_Started && s_PendingReport != null)
            {
                // No live session, but a report still belongs to one: carry the report alone so a
                // reload cannot lose what the deadline already produced.
                var pendingState = new CarriedState
                {
                    version = StateVersion,
                    pendingReportJson = JsonUtility.ToJson(s_PendingReport),
                };

                SessionState.SetString(StateKey, JsonUtility.ToJson(pendingState));
                return;
            }

            if (!s_Started)
            {
                ClearSavedState();
                return;
            }

            var carried = new CarriedState
            {
                version = StateVersion,
                sessionId = s_SessionId,
                startedAtTicks = s_StartedAtUtc.Ticks,
                expiresAtTicks = s_ExpiresAtUtc.Ticks,
                deadline = s_Deadline,
                optionsJson = JsonUtility.ToJson(s_Options),
            };

            SessionState.SetString(StateKey, JsonUtility.ToJson(carried));
        }

        private static void ClearSavedState()
        {
            SessionState.EraseString(StateKey);
        }

        /// <summary>
        /// Exactly what a domain reload does to this type: managed statics reset and the update
        /// subscription gone, with the native window untouched. SessionState is deliberately left
        /// alone, because a reload does not touch it either.
        /// </summary>
        internal static void ForgetInMemoryState()
        {
            Unsubscribe();
            s_Started = false;
            s_SessionId = null;
            s_StartedAtUtc = default(DateTime);
            s_ExpiresAtUtc = default(DateTime);
            s_Deadline = 0d;
            s_Options = null;
            s_PendingReport = null;
        }

        private static void Subscribe()
        {
            if (s_Subscribed) return;
            s_Subscribed = true;
            EditorApplication.update += OnUpdate;
        }

        private static void Unsubscribe()
        {
            if (!s_Subscribed) return;
            s_Subscribed = false;
            EditorApplication.update -= OnUpdate;
        }

        private static void OnUpdate()
        {
            Tick(EditorApplication.timeSinceStartup);
        }

        public static string ProjectRoot
        {
            get { return System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..")); }
        }

        /// <summary>
        /// Why the engine refused to open a window. The binding collapses every refusal into one
        /// <c>false</c>, so the reason has to be reconstructed here: an open window is the one case
        /// the caller can still observe, and the rest are guessed in the order the engine checks
        /// them. Naming the wrong cause is worse than being vague, so each branch is specific.
        /// </summary>
        private static string DescribeRefusal()
        {
            if (EngineCapture.IsCapturing())
            {
                return "an engine capture window is already open but no changes-feed session owns it " +
                       "(a domain reload or another consumer left it behind); restart the editor to clear it";
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "the editor is in Play Mode; the recorder only opens a window in edit mode";
            }

            if (IsAssetImportWorkerProcess())
            {
                return "this process is an asset import worker; it never records project state";
            }

            return "the AgentAuthoring recorder module is unavailable in this editor build";
        }

        /// <summary>
        /// Asset import workers run with <c>-name AssetImportWorkerN</c> on the command line; the
        /// engine refuses to record there because those processes never author project state.
        /// </summary>
        private static bool IsAssetImportWorkerProcess()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (!string.IsNullOrEmpty(args[i]) &&
                        args[i].IndexOf("AssetImportWorker", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // Unreadable command line says nothing either way.
            }

            return false;
        }

        private static string ActiveScenePath
        {
            get
            {
                try
                {
                    Scene scene = SceneManager.GetActiveScene();
                    return scene.IsValid() ? scene.path ?? string.Empty : string.Empty;
                }
                catch (Exception)
                {
                    return string.Empty;
                }
            }
        }

        private static string[] OpenScenePaths()
        {
            try
            {
                int count = SceneManager.sceneCount;
                var paths = new List<string>(count);
                for (int i = 0; i < count; i++)
                {
                    Scene scene = SceneManager.GetSceneAt(i);
                    if (scene.IsValid() && !string.IsNullOrEmpty(scene.path)) paths.Add(scene.path);
                }
                return paths.ToArray();
            }
            catch (Exception)
            {
                return new string[0];
            }
        }
    }
}
