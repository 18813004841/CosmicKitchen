#if !ENABLE_AGENT_AUTHORING
using System;
using System.Collections.Generic;
using Codely.Newtonsoft.Json.Linq;
using UnityTcp.Editor.Tools;

namespace Codely.ChangesFeed.Tools
{
    /// <summary>
    /// Thin bridge adapter: exposes the changes feed to the agent tooling as
    /// <c>changes_feed_start</c> / <c>changes_feed_status</c> / <c>changes_feed_stop</c>.
    /// All real work lives in <see cref="ChangesFeed"/>; this file only parses parameters and
    /// shapes the response dictionaries the bridge expects.
    /// </summary>
    public static class ChangesFeedCustomTools
    {
        // A single tool response must stay small; oversized payloads are cut, not streamed.
        private const int MaxJsonChars = 512 * 1024;

        [ExecuteCustomTool.CustomTool("changes_feed_start",
            "Start recording Assets/ file changes and scene/prefab structure changes. Recording is " +
            "bounded: at most 5 minutes, and every buffer has a hard cap. " +
            "Accepted parameters (all optional): maxDurationSeconds (number, 1-300), " +
            "intervalSeconds (number, 0.1-10), watchFiles (bool), watchScene (bool), " +
            "captureProperties (bool, default true: report which properties changed), " +
            "capturePropertyValues (bool, default false: also report the from/to values - these are " +
            "raw user input and can contain credentials, so leave it off unless the caller really " +
            "needs the values), bulkImportThreshold (int, 100-200000), maxPropertiesPerObject " +
            "(int, 1-32), maxChanges (int, 1-1000), keepLastReport (bool), useAssetImportCallbacks " +
            "(bool, default true; false falls back to the periodic directory scan). " +
            "The response reports the effective values and any request that had to be adjusted.")]
        public static object Start(JObject p)
        {
            var options = new ChangesFeedOptions();
            var notes = new List<string>();

            if (p != null)
            {
                float duration;
                if (TryFloat(p, "maxDurationSeconds", notes, out duration))
                    options.MaxDurationSeconds = duration;

                float interval;
                if (TryFloat(p, "intervalSeconds", notes, out interval))
                    options.ScanIntervalSeconds = interval;

                bool flag;
                if (TryBool(p, "watchFiles", notes, out flag)) options.WatchFiles = flag;
                if (TryBool(p, "watchScene", notes, out flag)) options.WatchScene = flag;
                if (TryBool(p, "keepLastReport", notes, out flag)) options.KeepLastReport = flag;
                if (TryBool(p, "captureProperties", notes, out flag)) options.CaptureProperties = flag;
                if (TryBool(p, "capturePropertyValues", notes, out flag))
                    options.CapturePropertyValues = flag;
                if (TryBool(p, "useAssetImportCallbacks", notes, out flag))
                    options.UseAssetImportCallbacks = flag;

                int intValue;
                if (TryInt(p, "bulkImportThreshold", notes, out intValue))
                    options.BulkImportThreshold = intValue;
                if (TryInt(p, "maxPropertiesPerObject", notes, out intValue))
                    options.MaxPropertiesPerObject = intValue;
                if (TryInt(p, "maxChanges", notes, out intValue))
                    options.MaxChanges = intValue;
            }

            // A property value is reported only when the caller asked for both levels.
            if (options.CapturePropertyValues && !options.CaptureProperties)
            {
                options.CaptureProperties = true;
                notes.Add("capturePropertyValues implies captureProperties; enabled");
            }

            // Single source of truth: the clamp reports every value it had to change.
            options.Clamp(notes);

            string error;
            if (!ChangesFeed.Start(options, out error))
            {
                return new Dictionary<string, object>
                {
                    { "success", false },
                    { "error", error },
                };
            }

            ChangesFeedSessionInfo info = ChangesFeed.Current;
            var result = new Dictionary<string, object>
            {
                { "success", true },
                { "sessionId", info != null ? info.SessionId : string.Empty },
                { "sequence", info != null ? info.Sequence : 0 },
                { "resumeCount", info != null ? info.ResumeCount : 0 },
                { "startedAtUtc", info != null ? info.StartedAtUtc : string.Empty },
                { "expiresAtUtc", info != null ? info.ExpiresAtUtc : string.Empty },
                { "remainingSeconds", info != null ? Math.Round(info.RemainingSeconds, 1) : 0d },
                { "capabilities", Capabilities(options.CaptureProperties, options.CapturePropertyValues) },
                { "effective", Effective(options) },
            };

            if (notes.Count > 0) result["warning"] = string.Join("; ", notes);
            return result;
        }

        [ExecuteCustomTool.CustomTool("changes_feed_status",
            "Report whether a recording is active, elapsed/remaining seconds, collected counts and " +
            "resume count. Also reports the recording's effective capabilities.")]
        public static object Status(JObject p)
        {
            ChangesFeedSessionInfo info = ChangesFeed.Current;
            if (info == null)
            {
                return new Dictionary<string, object>
                {
                    { "success", true },
                    { "recording", false },
                    { "state", "Idle" },
                    { "capabilities", Capabilities(true, false) },
                };
            }

            return new Dictionary<string, object>
            {
                { "success", true },
                { "recording", info.State == "Recording" },
                { "state", info.State },
                { "sessionId", info.SessionId },
                { "sequence", info.Sequence },
                { "resumeCount", info.ResumeCount },
                { "recordedSeconds", Math.Round(info.RecordedSeconds, 1) },
                { "remainingSeconds", Math.Round(info.RemainingSeconds, 1) },
                { "fileChanges", info.FileChanges },
                { "objectChanges", info.ObjectChanges },
                { "sessionEvents", info.SessionEvents },
                { "droppedChanges", info.DroppedChanges },
                { "truncated", info.Truncated },
                { "capabilities", Capabilities(info.CaptureProperties, info.CapturePropertyValues) },
            };
        }

        /// <summary>
        /// What this recording can actually deliver. <c>propertyValues</c> is the effective answer,
        /// not a feature-support flag: values are withheld unless the caller opted in.
        /// </summary>
        private static Dictionary<string, object> Capabilities(bool captureProperties,
            bool capturePropertyValues)
        {
            return new Dictionary<string, object>
            {
                { "properties", captureProperties },
                { "propertyValues", captureProperties && capturePropertyValues },
                { "assetProperties", true },
                { "propertyValuesOptIn", true },
            };
        }

        /// <summary>Effective contract of the running session, after clamping.</summary>
        private static Dictionary<string, object> Effective(ChangesFeedOptions options)
        {
            return new Dictionary<string, object>
            {
                { "maxDurationSeconds", Math.Round(options.MaxDurationSeconds, 1) },
                { "intervalSeconds", Math.Round(options.ScanIntervalSeconds, 2) },
                { "watchFiles", options.WatchFiles },
                { "watchScene", options.WatchScene },
                { "captureProperties", options.CaptureProperties },
                { "capturePropertyValues", options.CapturePropertyValues },
                { "bulkImportThreshold", options.BulkImportThreshold },
                { "maxPropertiesPerObject", options.MaxPropertiesPerObject },
                { "maxChanges", options.MaxChanges },
                { "keepLastReport", options.KeepLastReport },
                { "useAssetImportCallbacks", options.UseAssetImportCallbacks },
                { "fileSource", options.UseAssetImportCallbacks ? "assetImportCallbacks" : "directoryScan" },
            };
        }

        [ExecuteCustomTool.CustomTool("changes_feed_stop",
            "Stop recording and return the change JSON. Optional: pretty (default true).")]
        public static object Stop(JObject p)
        {
            bool pretty = true;
            bool flag;
            if (p != null && TryBool(p, "pretty", null, out flag)) pretty = flag;

            ChangesFeedReport report = ChangesFeed.Stop();
            if (report == null)
            {
                return new Dictionary<string, object>
                {
                    { "success", false },
                    { "error", "no active changes-feed session" },
                };
            }

            string json = report.ToJson(pretty);
            bool detailsOmitted = false;
            int omittedFiles = 0;
            int omittedObjectChanges = 0;

            // Never cut the payload: a truncated JSON string cannot be parsed at all. When the
            // report is too large, drop the coarse arrays and keep the summary, which carries
            // every count the caller needs to know what it lost.
            if (json.Length > MaxJsonChars)
            {
                detailsOmitted = true;
                omittedObjectChanges = report.objectChanges != null ? report.objectChanges.Length : 0;
                json = Slim(report, keepFiles: true).ToJson(pretty);

                if (json.Length > MaxJsonChars)
                {
                    omittedFiles = report.files != null ? report.files.Length : 0;
                    json = Slim(report, keepFiles: false).ToJson(pretty);
                }
            }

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
                // Kept for callers that already branch on it; `json` is always parseable now.
                { "jsonTruncated", detailsOmitted },
                { "omittedFiles", omittedFiles },
                { "omittedObjectChanges", omittedObjectChanges },
                { "json", json },
            };
        }

        /// <summary>
        /// Same report with the bulk arrays replaced by empty ones. Used only to fit the wire
        /// budget; every scalar, the summary and the session events stay intact.
        /// </summary>
        internal static ChangesFeedReport Slim(ChangesFeedReport report, bool keepFiles)
        {
            return new ChangesFeedReport
            {
                schemaVersion = report.schemaVersion,
                recorder = report.recorder,
                startedAtUtc = report.startedAtUtc,
                expiresAtUtc = report.expiresAtUtc,
                stoppedAtUtc = report.stoppedAtUtc,
                durationSeconds = report.durationSeconds,
                autoStopped = report.autoStopped,
                stopReason = report.stopReason,
                integrity = report.integrity,
                project = report.project,
                summary = report.summary,
                files = keepFiles ? report.files : new FileChange[0],
                objectChanges = new ObjectChange[0],
                sessionEvents = report.sessionEvents,
            };
        }

        // ---- Parameter helpers (tolerant, but never silent about what it ignored) ---- //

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
#endif
