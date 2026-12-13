#if !ENABLE_AGENT_AUTHORING
using System;
using UnityEditor;
using UnityEngine;

namespace Codely.ChangesFeed
{
    /// <summary>
    /// Public entry point of the changes-feed recorder.
    ///
    /// Usage:
    ///   ChangesFeed.Start();                 // begins recording, 5 minute hard budget
    ///   ... editor work ...
    ///   string json = ChangesFeed.StopAndGetJson();
    ///
    /// Recording is off by default: nothing is subscribed and nothing is buffered until
    /// <see cref="Start"/> is called. A session stops itself after five minutes and never
    /// records unbounded data (see <see cref="ChangesFeedOptions"/> for the hard caps).
    /// </summary>
    [InitializeOnLoad]
    public static class ChangesFeed
    {
        public const string ModuleVersion = "1.0.0";

        private static ChangesFeedReport _lastReport;

        static ChangesFeed()
        {
            // Restores an in-flight session that survived a script recompile. Data is carried in
            // SessionState (memory only), so a crashed/restarted editor restores nothing.
            try
            {
                ChangesFeedSession.RestoreFromCarrier();
            }
            catch (Exception e)
            {
                Debug.LogError($"[ChangesFeed] restore on load failed: {e}");
            }
        }

        /// <summary>Raised after a session produced a report (before the caller sees it).</summary>
        public static event Action<ChangesFeedReport> Stopped;

        public static bool IsRecording
        {
            get
            {
                var session = ChangesFeedSession.Current;
                return session != null && session.IsRecording;
            }
        }

        public static double RecordedSeconds
        {
            get
            {
                var session = ChangesFeedSession.Current;
                return session != null ? session.RecordedSeconds : 0d;
            }
        }

        public static double RemainingSeconds
        {
            get
            {
                var session = ChangesFeedSession.Current;
                return session != null ? session.RemainingSeconds : 0d;
            }
        }

        /// <summary>Live view of the current session, or null when idle.</summary>
        public static ChangesFeedSessionInfo Current
        {
            get { return ChangesFeedSession.Describe(); }
        }

        /// <summary>Starts recording. Returns false (with a reason) when a session is already live.</summary>
        public static bool Start(ChangesFeedOptions options, out string error)
        {
            _lastReport = null;
            return ChangesFeedSession.Start(options, out error);
        }

        public static bool Start(ChangesFeedOptions options = null)
        {
            string ignored;
            return Start(options, out ignored);
        }

        /// <summary>Stops and returns the report (runs one final scan first). Null when idle.</summary>
        public static ChangesFeedReport Stop()
        {
            ChangesFeedReport report = ChangesFeedSession.Stop();
            if (report != null) NotifyStopped(report);
            return report;
        }

        public static string StopAndGetJson(bool pretty = true)
        {
            ChangesFeedReport report = ChangesFeedSession.Stop();
            if (report == null) return null;

            string json = report.ToJson(pretty);
            NotifyStopped(report);
            return json;
        }

        /// <summary>Stops and discards everything collected so far.</summary>
        public static void Cancel()
        {
            ChangesFeedSession.Cancel();
            _lastReport = null;
        }

        /// <summary>Report of what has been collected so far, without stopping.</summary>
        public static ChangesFeedReport Peek()
        {
            return ChangesFeedSession.Peek();
        }

        /// <summary>
        /// Last finished report, only when <see cref="ChangesFeedOptions.KeepLastReport"/> was
        /// enabled. Single slot, memory only, cleared by Start/Cancel and never carried across a
        /// domain reload.
        /// </summary>
        public static ChangesFeedReport PeekLast()
        {
            return _lastReport;
        }

        internal static void SetLastReport(ChangesFeedReport report)
        {
            _lastReport = report;
        }

        private static void NotifyStopped(ChangesFeedReport report)
        {
            var handler = Stopped;
            if (handler == null) return;
            try
            {
                handler(report);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ChangesFeed] Stopped handler failed: {e.Message}");
            }
        }
    }
}
#endif
