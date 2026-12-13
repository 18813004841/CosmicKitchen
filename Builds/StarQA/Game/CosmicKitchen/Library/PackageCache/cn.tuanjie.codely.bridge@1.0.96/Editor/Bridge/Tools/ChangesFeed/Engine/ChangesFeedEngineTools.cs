using System;
using System.Collections.Generic;
using Codely.Newtonsoft.Json.Linq;

namespace Codely.ChangesFeed.Engine
{
    /// <summary>
    /// The engine-backed equivalent of <c>ChangesFeedCustomTools</c>: same tool names, same
    /// response keys, same report schema. The engine offers no knobs, so every parameter that
    /// would normally tune the recorder is accepted and reported as ignored instead of silently
    /// pretending to have taken effect.
    /// </summary>
    public static class ChangesFeedEngineTools
    {
        internal const string FileSource = "engineRecorder";

        [UnityTcp.Editor.Tools.ExecuteCustomTool.CustomTool(
            "changes_feed_start",
            "Start recording Assets/ file changes. This editor records through the engine's " +
            "AgentAuthoring recorder, which cannot be configured: the recorder decides what to " +
            "observe and returns everything at stop. Accepted parameters (all optional) are kept " +
            "for compatibility; those the engine cannot honour are reported in `ignoredOptions`.")]
        public static object Start(JObject p)
        {
            var notes = new List<string>();
            var options = new ChangesFeedOptions();

            if (p != null)
            {
                float duration;
                if (TryFloat(p, "maxDurationSeconds", notes, out duration))
                    options.MaxDurationSeconds = duration;

                int intValue;
                if (TryInt(p, "maxChanges", notes, out intValue)) options.MaxChanges = intValue;
                if (TryInt(p, "maxFileChanges", notes, out intValue)) options.MaxFileChanges = intValue;

                bool flag;
                if (TryBool(p, "watchFiles", notes, out flag))
                {
                    if (!flag)
                    {
                        notes.Add("watchFiles=false: the engine recorder cannot be narrowed to a " +
                                  "subset; all project files are observed and Assets/ is reported");
                    }
                }

                if (TryBool(p, "keepLastReport", notes, out flag)) options.KeepLastReport = flag;

                foreach (string ignored in IgnoredWhenPresent(p))
                    notes.Add(ignored + " is not supported by the engine recorder");
            }

            options.Clamp(notes);

            string error;
            if (!ChangesFeedEngine.Start(options, out error))
            {
                return new Dictionary<string, object>
                {
                    { "success", false },
                    { "error", error },
                };
            }

            var result = new Dictionary<string, object>
            {
                { "success", true },
                { "sessionId", ChangesFeedEngine.SessionId },
                { "sequence", 0 },
                { "resumeCount", 0 },
                { "startedAtUtc", ChangesFeedEngine.StartedAtUtc },
                { "expiresAtUtc", ChangesFeedEngine.ExpiresAtUtc },
                { "remainingSeconds", Math.Round(ChangesFeedEngine.RemainingSeconds, 1) },
                { "capabilities", Capabilities() },
                { "effective", Effective(options) },
            };

            if (notes.Count > 0) result["warning"] = string.Join("; ", notes);
            return result;
        }

        [UnityTcp.Editor.Tools.ExecuteCustomTool.CustomTool(
            "changes_feed_status",
            "Report whether a recording is active and how much of its time budget is left. File " +
            "counts stay at zero until stop: the engine returns its batch once, so nothing can be " +
            "sampled mid-window.")]
        public static object Status(JObject p)
        {
            if (!ChangesFeedEngine.IsRecording)
            {
                var idle = new Dictionary<string, object>
                {
                    { "success", true },
                    { "recording", false },
                    { "state", ChangesFeedEngine.HasPendingReport ? "Stopped" : "Idle" },
                    { "capabilities", Capabilities() },
                };

                // A pending report still has an owner; naming it keeps status correlatable.
                if (ChangesFeedEngine.HasPendingReport)
                    idle["sessionId"] = ChangesFeedEngine.PendingSessionId;

                return idle;
            }

            return new Dictionary<string, object>
            {
                { "success", true },
                { "recording", true },
                { "state", "Recording" },
                { "sessionId", ChangesFeedEngine.SessionId },
                { "sequence", 0 },
                { "resumeCount", 0 },
                { "recordedSeconds", Math.Round(ChangesFeedEngine.RecordedSeconds, 1) },
                { "remainingSeconds", Math.Round(ChangesFeedEngine.RemainingSeconds, 1) },
                // The engine releases its records only at stop; these stay zero on purpose.
                { "fileChanges", 0 },
                { "objectChanges", 0 },
                { "sessionEvents", 0 },
                { "droppedChanges", 0 },
                { "truncated", false },
                { "capabilities", Capabilities() },
            };
        }

        [UnityTcp.Editor.Tools.ExecuteCustomTool.CustomTool(
            "changes_feed_stop",
            "Stop recording and return the change JSON. Optional: pretty (default true). The " +
            "engine returns its whole batch at this point, so this is the only call that carries " +
            "file details.")]
        public static object Stop(JObject p)
        {
            bool pretty = true;
            bool flag;
            if (p != null && TryBool(p, "pretty", null, out flag)) pretty = flag;

            string engineError;
            ChangesFeedReport report = ChangesFeedEngine.Stop(out engineError);
            if (report == null)
            {
                return new Dictionary<string, object>
                {
                    { "success", false },
                    // A native failure has to surface as itself, not as "there was no session".
                    { "error", engineError ?? "no active changes-feed session" },
                };
            }

            string json = report.ToJson(pretty);

            var summary = new Dictionary<string, object>
            {
                { "fileAdd", report.summary.fileAdd },
                { "fileModify", report.summary.fileModify },
                { "fileDelete", report.summary.fileDelete },
                { "objectCreate", report.summary.objectCreate },
                { "objectDestroy", report.summary.objectDestroy },
                { "componentAdd", report.summary.componentAdd },
                { "componentRemove", report.summary.componentRemove },
                { "objectModify", report.summary.objectModify },
                { "reparent", report.summary.reparent },
                { "prefabInstanceUpdated", report.summary.prefabInstanceUpdated },
                { "assetModify", report.summary.assetModify },
                { "propertyChanges", report.summary.propertyChanges },
                { "propertiesTruncated", report.summary.propertiesTruncated },
                { "totalChanges", report.summary.totalChanges },
                { "truncated", report.summary.truncated },
                { "droppedChanges", report.summary.droppedChanges },
            };

            return new Dictionary<string, object>
            {
                { "success", true },
                { "sessionId", report.recorder != null ? report.recorder.sessionId : string.Empty },
                { "stopReason", report.stopReason },
                { "autoStopped", report.autoStopped },
                { "durationSeconds", report.durationSeconds },
                { "summary", summary },
                { "jsonTruncated", false },
                { "omittedFiles", 0 },
                { "omittedObjectChanges", 0 },
                { "json", json },
            };
        }

        /// <summary>
        /// What the engine-backed recording can actually deliver. The recorder reports files only,
        /// so every capability the legacy sources advertised beyond that is false here.
        /// </summary>
        internal static Dictionary<string, object> Capabilities()
        {
            return new Dictionary<string, object>
            {
                { "properties", false },
                { "propertyValues", false },
                { "assetProperties", false },
                { "propertyValuesOptIn", false },
                { "objectChanges", false },
                { "fileSource", FileSource },
            };
        }

        /// <summary>Effective contract of the running session, after clamping.</summary>
        internal static Dictionary<string, object> Effective(ChangesFeedOptions options)
        {
            return new Dictionary<string, object>
            {
                { "maxDurationSeconds", Math.Round(options.MaxDurationSeconds, 1) },
                { "intervalSeconds", 0 },
                { "watchFiles", true },
                { "watchScene", false },
                { "captureProperties", false },
                { "capturePropertyValues", false },
                { "bulkImportThreshold", 0 },
                { "maxPropertiesPerObject", 0 },
                { "maxChanges", options.MaxChanges },
                { "keepLastReport", options.KeepLastReport },
                { "useAssetImportCallbacks", false },
                { "fileSource", FileSource },
            };
        }

        /// <summary>
        /// Parameters the legacy implementation honoured that the engine recorder has no concept
        /// of. Kept as a list so the caller is told exactly what did not take effect.
        /// </summary>
        private static IEnumerable<string> IgnoredWhenPresent(JObject p)
        {
            var names = new List<string>();
            foreach (string name in new[]
                     {
                         "intervalSeconds", "watchScene", "captureProperties", "capturePropertyValues",
                         "bulkImportThreshold", "maxPropertiesPerObject", "useAssetImportCallbacks",
                     })
            {
                JToken token = p[name];
                if (token != null && token.Type != JTokenType.Null) names.Add(name);
            }

            return names;
        }

        private static bool TryFloat(JObject p, string name, List<string> notes, out float value)
        {
            value = 0f;
            JToken token = p[name];
            if (token == null || token.Type == JTokenType.Null) return false;
            try
            {
                value = token.ToObject<float>();
                return true;
            }
            catch (Exception)
            {
                if (notes != null) notes.Add(name + " ignored: expected a number, got " + token.Type);
                return false;
            }
        }

        private static bool TryInt(JObject p, string name, List<string> notes, out int value)
        {
            value = 0;
            JToken token = p[name];
            if (token == null || token.Type == JTokenType.Null) return false;
            try
            {
                value = token.ToObject<int>();
                return true;
            }
            catch (Exception)
            {
                if (notes != null) notes.Add(name + " ignored: expected an integer, got " + token.Type);
                return false;
            }
        }

        private static bool TryBool(JObject p, string name, List<string> notes, out bool value)
        {
            value = false;
            JToken token = p[name];
            if (token == null || token.Type == JTokenType.Null) return false;
            try
            {
                value = token.ToObject<bool>();
                return true;
            }
            catch (Exception)
            {
                if (notes != null) notes.Add(name + " ignored: expected true/false, got " + token.Type);
                return false;
            }
        }
    }
}
