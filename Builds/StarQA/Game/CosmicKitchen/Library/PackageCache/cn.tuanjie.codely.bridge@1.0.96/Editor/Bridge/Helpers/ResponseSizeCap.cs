using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Bounds the size of every reply the bridge sends. Replies come from many handlers (console
    /// reads, compile diagnostics, script output, asset dumps) and any of them can grow without
    /// limit; a reply that large overflows the agent's tool-output budget and gets cut off
    /// mid-JSON on the client. Enforcing one limit at the single exit point covers them all.
    ///
    /// A reply within the limit is returned unchanged, byte for byte, because clients parse it
    /// as-is. A state snapshot can keep its shape by shortening its package list. Other
    /// oversized replies are saved to a file under the project and replaced with a small, valid
    /// envelope that keeps the reply's outcome. Script replies keep a bounded result and
    /// leave their captured logs in the saved response. Script failures retain their stable
    /// code and any available source location. Generic failures remain message-only.
    /// </summary>
    public static class ResponseSizeCap
    {
        public const int MaxResponseBytes = 32768;

        // Bound script previews and failure summaries independently of the transport cap.
        private const int MaxScriptEnvelopeBytes = 8 * 1024;
        // The client adds a heading and correlation fields when it formats the payload.
        private const int ScriptClientFormattingReserveBytes = 512;
        private const int MaxResultPreviewChars = 1024;
        // Codely search displays at most 500 characters from each matching line.
        private const int SearchPageChars = 320;
        private const int SearchPageOverlap = 128;
        private const int MaxConsoleEnvelopeBytes = 4 * 1024;
        // Leave room for JSON property names and indentation around bounded archive lines.
        private const int MaxConsoleArchiveTextBytes = 960;
        // Codely read_file scans at most 4 MiB from the start of each file.
        private const int MaxArchivePageBytes = 4 * 1024 * 1024;
        private const int MaxLogTailBytes = 512;
        private const int MaxLogTailEntries = 2;
        private const int PagedLogThresholdBytes = 1024;
        private const string MinimalFailureEnvelope = "{\"success\":false}";
        private const string MinimalSuccessEnvelope = "{\"success\":true}";

        // Upper bound on the original message kept in the envelope; halved until the
        // envelope fits.
        private const int MaxSummaryChars = 4000;

        // Application.dataPath may only be read on the main thread, but replies are also sent
        // from the background command executor, so the project root is captured on load.
        private static string s_ProjectRoot;

        [InitializeOnLoadMethod]
        private static void CaptureProjectRoot()
        {
            try { s_ProjectRoot = Path.GetDirectoryName(Application.dataPath); }
            catch { s_ProjectRoot = null; }
        }

        // Commands whose reply size is set by this package's own catalog rather than by the
        // project or the request. list_tools also carries the names of project-registered custom
        // tools, but only their names, so a project would need thousands of them to matter. The
        // limit exists to stop project-driven output from flooding the client; applied to these
        // it only replaces a reply that clients must parse in full (the tool catalog) with a file
        // pointer they do not follow, and they then fall back to a stale built-in listing.
        // Commands that enumerate project code with descriptions and schemas (get_custom_tools,
        // get_app_editor_actions) are deliberately not listed: a project can register any number
        // of them.
        private static readonly HashSet<string> s_UncappedCommandTypes =
            new HashSet<string>(StringComparer.Ordinal) { "list_tools" };

        /// <summary>
        /// Caps <paramref name="json"/> at <see cref="MaxResponseBytes"/>, saving an oversized reply
        /// under the project's Temp folder.
        /// </summary>
        public static string Apply(string json) => ApplyForCommand(null, json);

        /// <summary>True when replies to <paramref name="commandType"/> are sent without the cap.</summary>
        public static bool IsUncapped(string commandType)
            => commandType != null && s_UncappedCommandTypes.Contains(commandType);

        /// <summary>
        /// Caps the reply according to its canonical command type. Unknown commands use the
        /// general size limit, and only script commands get the script-specific projection.
        /// </summary>
        public static string ApplyForCommand(string commandType, string json)
            => IsUncapped(commandType) ? json : ApplyCore(commandType, json, MaxResponseBytes, SaveUnderProject, true);

        /// <summary>
        /// Returns <paramref name="json"/> unchanged when it fits in <paramref name="maxBytes"/>
        /// UTF-8 bytes. Otherwise hands the complete reply to <paramref name="persist"/>, which
        /// returns the saved path (or null when it could not be saved), and returns an envelope
        /// no larger than the cap.
        /// </summary>
        public static string Apply(string json, int maxBytes, Func<string, string> persist)
            => ApplyForCommand(null, json, maxBytes, persist);

        internal static string ApplyForCommand(string commandType, string json, int maxBytes, Func<string, string> persist)
            => ApplyCore(commandType, json, maxBytes, (original, _) => persist?.Invoke(original), false);

        private static string ApplyCore(string commandType, string json, int maxBytes,
            Func<string, JObject, string> persist, bool projectArchive)
        {
            if (string.IsNullOrEmpty(json))
                return json;

            int originalBytes = Encoding.UTF8.GetByteCount(json);
            bool exceedsWireBudget = originalBytes > maxBytes;
            bool isScript = commandType == "execute_csharp_script" || commandType == "exec_editor_script" || commandType == "exec_runtime_script";
            bool checkFormattedBudget = isScript && !exceedsWireBudget
                && originalBytes > maxBytes / 2
                && json.IndexOf("\"logs\"", StringComparison.Ordinal) >= 0;
            if (!exceedsWireBudget && !checkFormattedBudget
                && (!isScript || json.IndexOf("\"original_result_chars\"", StringComparison.Ordinal) < 0))
                return json;

            // A state snapshot can keep its shape by shortening its package list in place, so
            // isPlaying/isCompiling and the rest of the state survive instead of the whole reply
            // collapsing into a file pointer.
            if (exceedsWireBudget && commandType == "manage_editor")
            {
                string fitted = FitEditorStatePackages(json, maxBytes);
                if (fitted != null)
                    return fitted;
            }

            JObject response = ReadOutcome(json, out bool failed, out string originalMessage);
            JObject scriptData = isScript && !failed ? GetScriptData(response) : null;
            bool longStringResult = HasOriginalStringResult(scriptData);
            bool exceedsFormattedBudget = checkFormattedBudget
                && scriptData?["logs"] is JArray capturedLogs && capturedLogs.Count != 0
                && Encoding.UTF8.GetByteCount(response["data"].ToString(Formatting.Indented))
                    > maxBytes - ScriptClientFormattingReserveBytes;
            if (!exceedsWireBudget && !longStringResult && !exceedsFormattedBudget)
                return json;
            if (maxBytes < MinimalFailureEnvelope.Length)
                throw new ArgumentOutOfRangeException(nameof(maxBytes));

            if (projectArchive && commandType == "read_console" && !failed)
            {
                string consoleWire = TryArchiveConsoleResponse(response, originalBytes, maxBytes);
                if (consoleWire != null)
                    return consoleWire;
            }

            if (isScript && failed)
            {
                string failureWire = TryArchiveScriptFailure(json, response, originalBytes, maxBytes, persist, projectArchive);
                if (failureWire != null)
                    return failureWire;
            }

            // Keep a separate response archive when compaction omits logs or recording details.
            string path = null;
            if (exceedsWireBudget || !projectArchive || ((JArray)scriptData["logs"]).Count > 0 || scriptData["recording"] != null)
            {
                try { path = persist(json, scriptData == null ? null : response); }
                catch { path = null; }
            }
            if (string.IsNullOrEmpty(path))
                path = null;

            string sizeDetail = exceedsFormattedBudget
                ? $"the {originalBytes}-byte reply needs room for client formatting"
                : $"{originalBytes} bytes exceeds the {maxBytes}-byte limit";
            string notice = path != null
                ? $"[Response too large: {sizeDetail}. " +
                  $"The complete response was saved to {path}; read it if you need omitted details.]"
                : $"[Response too large: {sizeDetail}, " +
                  "and the complete response could not be saved to a file.]";

            if (scriptData != null)
            {
                originalMessage = "C# script executed successfully.";
                string scriptEnvelope = TryBuildScriptEnvelope(scriptData, originalBytes, path, maxBytes, projectArchive,
                    longStringResult, out int scriptBudget);
                if (scriptEnvelope != null)
                    return AddScriptLogDetails(scriptEnvelope, scriptData, path, scriptBudget, projectArchive);
            }

            int summaryChars = Math.Min(originalMessage?.Length ?? 0, MaxSummaryChars);
            while (true)
            {
                var envelope = BuildEnvelope(
                    failed, Shorten(originalMessage, summaryChars), notice, originalBytes, path);
                string wire = SerializeWithinBudget(envelope, maxBytes);
                if (wire != null)
                    return wire;
                if (summaryChars == 0)
                    return BuildMinimalEnvelope(failed, path, maxBytes);
                summaryChars /= 2;
            }
        }

        private static string TryArchiveScriptFailure(string json, JObject response, int originalBytes, int maxBytes,
            Func<string, JObject, string> persist, bool projectArchive)
        {
            var inner = response["data"] as JObject;
            var failure = IsFalse(inner?["success"]) ? inner : response;
            string code = failure["code"]?.Type == JTokenType.String ? (string)failure["code"] : null;
            if (code != "script_compile_failed" && code != "script_runtime_failed")
                return null;

            var details = code == "script_compile_failed" ? failure["data"] as JObject : null;
            string summary = SummarizeScriptFailure((string)failure["message"], code == "script_runtime_failed");
            var source = (details?["diagnostics"] as JArray)?.OfType<JObject>()
                .FirstOrDefault(item => item["line"]?.Type == JTokenType.Integer);
            if (source != null)
                summary += $"\n{(string)source["id"]} at line {(int)source["line"]}.";
            int budget = Math.Min(maxBytes, MaxScriptEnvelopeBytes);
            string BuildReply(string file, JObject pages)
            {
                var reply = new JObject
                {
                    ["success"] = false,
                    ["code"] = code,
                    ["truncated"] = true,
                    ["original_bytes"] = originalBytes,
                };
                string notice = "The full script failure could not be saved to a file.";
                if (!string.IsNullOrEmpty(file))
                {
                    reply["full_response_file"] = file;
                    notice = $"Read the full script failure with read_file on \"{(pages == null ? file : (string)pages["last_file"])}\" using a small limit."
                        + " Join ordered text fragments to recover long fields.";
                    if (pages != null)
                    {
                        reply["archive_pages"] = pages;
                        notice += " For earlier pages, append the page number and .txt to archive_pages.file_prefix.";
                    }
                }
                reply["message"] = summary + "\n\n" + notice;
                return SerializeScriptFailure(reply, details, budget);
            }

            if (!projectArchive)
            {
                string saved = null;
                try { saved = persist(json, null); }
                catch { /* The failure code and location are still useful without a file. */ }
                return BuildReply(saved, null);
            }

            string path = NewArchivePath("script-failure.json");
            if (path == null)
                return BuildReply(null, null);

            // Preserve the original failure, including every diagnostic. Split long strings
            // into exact fragments so line-based file reads can reach their tails.
            var archive = (JObject)response.DeepClone();
            foreach (var field in archive.Descendants().OfType<JValue>().Where(IsLongArchiveString).ToArray())
                field.Replace(new JArray(ArchiveTextFragments((string)field)));
            return TryWritePagedArchive(path, archive.ToString(Formatting.Indented), "diagnostic-page-",
                pages => BuildReply(path, pages)) ?? BuildReply(null, null);
        }

        private static string SerializeScriptFailure(JObject reply, JObject details, int budget)
        {
            string wire = SerializeWithinBudget(reply, budget);
            if (!(details?["diagnostics"] is JArray diagnostics))
                return wire;

            var kept = new JArray();
            var data = new JObject
            {
                ["stage"] = details["stage"],
                ["executed"] = details["executed"],
                ["diagnostic_count"] = details["diagnostic_count"] ?? new JValue(diagnostics.Count),
                ["diagnostics"] = kept,
                ["truncated"] = true,
            };
            reply["data"] = data;
            wire = SerializeWithinBudget(reply, budget) ?? wire;
            foreach (var diagnostic in diagnostics.OfType<JObject>().OrderByDescending(entry => entry["line"]?.Type == JTokenType.Integer))
            {
                var item = (JObject)diagnostic.DeepClone();
                item["message"] = Shorten((string)item["message"], 512);
                kept.Add(item);
                string withDiagnostic = SerializeWithinBudget(reply, budget);
                if (withDiagnostic == null)
                    break;
                wire = withDiagnostic;
            }
            return wire;
        }

        private static string SummarizeScriptFailure(string message, bool includeSourceFrame)
        {
            using (var reader = new StringReader(message ?? "Script execution failed."))
            {
                string firstLine = Shorten(reader.ReadLine(), 512);
                string diagnostic = null;
                string firstFrame = null;
                string scriptFrame = null;
                string modeNote = null;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (diagnostic == null && line.StartsWith("C# script execution failed:", StringComparison.Ordinal))
                        diagnostic = Shorten(line, 512);
                    if (line.StartsWith("play mode: ", StringComparison.Ordinal))
                        modeNote = Shorten(line, 160);
                    if (!includeSourceFrame || !line.TrimStart().StartsWith("at ", StringComparison.Ordinal))
                        continue;
                    if (firstFrame == null)
                        firstFrame = Shorten(line.Trim(), 768);
                    if (scriptFrame == null && line.IndexOf("CodelyScript.csx:", StringComparison.Ordinal) >= 0)
                        scriptFrame = Shorten(line.Trim(), 768);
                }
                return string.Join("\n", new[] { firstLine, diagnostic, scriptFrame ?? firstFrame, modeNote }
                    .Where(lineText => lineText != null));
            }
        }

        private static string TryBuildScriptEnvelope(
            JObject scriptData, int originalBytes, string path, int maxBytes, bool projectArchive, bool longStringResult,
            out int budget)
        {
            budget = Math.Min(maxBytes, MaxScriptEnvelopeBytes);
            const string archiveFailure = "The complete response could not be saved to a file.";
            var envelope = BuildEnvelope(false, null, "Script response truncated.", originalBytes, path);
            var data = (JObject)envelope["data"];
            data["elapsed_ms"] = scriptData["elapsed_ms"];
            data["log_count"] = scriptData["log_count"];
            var logs = (JArray)scriptData["logs"];
            bool omittedLogs = logs.Count > 0;
            data["logs_truncated"] = omittedLogs;
            // Capture-stage truncation is a separate fact from this projection's logs_truncated:
            // the capture window dropped entries before this reply existed, so the flag and its
            // count must survive the projection too.
            bool captureTruncated = scriptData["logs_capture_truncated"]?.Type == JTokenType.Boolean
                && scriptData["logs_capture_truncated"].Value<bool>();
            if (captureTruncated)
            {
                data["logs_capture_truncated"] = true;
                if (scriptData["logs_omitted"]?.Type == JTokenType.Integer)
                    data["logs_omitted"] = scriptData["logs_omitted"];
            }
            // The archive holds only what the capture window kept, so "full log text" would
            // overstate it once capture stopped early.
            string details = omittedLogs
                ? (captureTruncated ? "the captured log text and execution details" : "full log text and execution details")
                : "execution details";
            string archiveLocation = path == null ? archiveFailure
                : "Use read_file on full_response_file if you need " + details + ".";
            string logNotice = omittedLogs ? "log_counts covers all captured logs, including omitted entries. " : "";
            if (captureTruncated)
                logNotice += scriptData["logs_omitted"]?.Type == JTokenType.Integer
                    ? "Capture stopped early; " + scriptData["logs_omitted"].Value<int>()
                        + " further entries were dropped and are in neither this reply nor the archive. "
                    : "Capture stopped early; later entries are in neither this reply nor the archive. ";
            string formatNotice = logNotice;
            bool shortenedDuringFormatting = false;
            if (scriptData["original_result_chars"]?.Type == JTokenType.Integer)
            {
                data["original_result_chars"] = scriptData["original_result_chars"];
                shortenedDuringFormatting = !longStringResult;
                if (shortenedDuringFormatting)
                    formatNotice += "The original string was shortened during formatting. ";
            }
            if (scriptData["play_mode"]?.Type == JTokenType.String)
                data["play_mode"] = scriptData["play_mode"];
            if (scriptData["mode_switched"]?.Type == JTokenType.Boolean)
                data["mode_switched"] = scriptData["mode_switched"];
            JToken recordingPath = (scriptData["recording"] as JObject)?["path"];

            var samples = new JArray();
            if (omittedLogs)
            {
                data["log_counts"] = SummarizeScriptLogs(logs, samples);
                data["log_counts_scope"] = "script_capture_window";
            }

            string result = scriptData["result"].Value<string>();
            data["result_truncated"] = false;
            // The compact budget bounds previews and metadata. A complete formatted result
            // can use the remaining wire budget, leaving space for the client's formatting.
            int resultBudget = result == null || shortenedDuringFormatting
                ? budget : Math.Max(budget, maxBytes - ScriptClientFormattingReserveBytes);
            if (!longStringResult && (result == null || result.Length <= resultBudget))
            {
                data["summary"] = result == null
                    ? logNotice + "The script returned no value. " + archiveLocation
                    : formatNotice + "The formatted script return value is shown in full below. " + archiveLocation;
                data["result"] = result;
                string withResult = SerializeScriptEnvelope(envelope, recordingPath, samples, resultBudget);
                if (withResult != null || result == null)
                {
                    budget = resultBudget;
                    return withResult;
                }
                data.Remove("result");
            }

            data["result_truncated"] = true;
            data["result_preview"] = Shorten(result, MaxResultPreviewChars);
            if (projectArchive)
            {
                string resultFile = path == null ? NewArchivePath("result.txt") : Path.ChangeExtension(path, "result.txt");
                if (resultFile != null)
                {
                    string pagesFile = NeedsSearchPages(result) ? Path.ChangeExtension(resultFile, "pages.txt") : null;
                    data["result_file"] = resultFile;
                    string summaryDetails = (formatNotice.Length > 0 ? " " + formatNotice.TrimEnd() : "")
                        + (path != null || omittedLogs ? " " + archiveLocation : "");
                    if (pagesFile != null)
                        data["result_pages_file"] = pagesFile;
                    data["summary"] = ResultFileSummary(pagesFile != null) + summaryDetails;
                    string wire = SerializeScriptEnvelope(envelope, recordingPath, samples, budget);
                    if (wire != null && TryWriteTextFile(resultFile, writer => writer.Write(result)))
                    {
                        if (pagesFile == null || TryWriteTextFile(pagesFile, writer => WriteSearchPages(writer, result)))
                            return wire;

                        data.Remove("result_pages_file");
                        data["summary"] = "If result_preview contains the requested value, answer directly. The full result is in result_file. "
                            + "The searchable copy could not be saved, so some lines may be clipped." + summaryDetails;
                        return SerializeScriptEnvelope(envelope, recordingPath, samples, budget);
                    }
                    data.Remove("result_pages_file");
                    data.Remove("result_file");
                }
            }
            string saved = path == null ? "The full script result could not be saved to a file."
                : "Use read_file on full_response_file for the formatted return value and "
                    + details + ". Long lines may be clipped.";
            data["summary"] = formatNotice + "The script return value is previewed below. " + saved;
            string withPreview = SerializeScriptEnvelope(envelope, recordingPath, samples, budget);
            if (withPreview != null)
                return withPreview;
            data.Remove("result_preview");
            data["summary"] = formatNotice + "The formatted return value was too large to display. " + saved;
            return SerializeScriptEnvelope(envelope, recordingPath, samples, budget);
        }

        private static bool HasOriginalStringResult(JObject scriptData)
            => scriptData?["original_result_chars"]?.Type == JTokenType.Integer && scriptData["result"]?.Type == JTokenType.String
                && JToken.DeepEquals(scriptData["original_result_chars"], new JValue(((string)scriptData["result"]).Length));

        private static string ResultFileSummary(bool paged)
        {
            string file = paged ? "result_pages_file" : "result_file";
            return "If result_preview contains the requested value, answer directly. Otherwise, " + AttachmentReadHint(file)
                + (paged ? " Long lines overlap between pages. result_file holds the original text." : "");
        }

        private static string AttachmentReadHint(string file)
            => $"use read_file on {file} for the relevant lines with a small limit. For this attachment, continue from the next offset "
                + "in small pages, even if read_file suggests a larger window or the whole file. "
                + $"To locate a marker, use search_file_content on {file}. If it returns no matches, project rules may have skipped the file. "
                + "Try a literal search with rg -n -F on that exact path. Avoid printing the whole attachment.";

        private static bool NeedsSearchPages(string text)
        {
            int lineLength = 0;
            for (int index = 0; index < text.Length; index++)
            {
                char ch = text[index];
                if (ch == '\r' && (index + 1 == text.Length || text[index + 1] != '\n'))
                    return true;
                if (ch == '\r' || ch == '\n')
                    lineLength = 0;
                else if (++lineLength > SearchPageChars || ch == '\0')
                    return true;
            }
            return false;
        }

        private static JObject SummarizeScriptLogs(JArray logs, JArray samples)
        {
            var counts = new JObject { ["warning"] = 0, ["error"] = 0, ["assert"] = 0, ["exception"] = 0 };
            // CaptureLog prefixes each entry with its actual Unity LogType. Inspect only the
            // prefix so exception names in regular logs or stack frames cannot change counts.
            var lineBreaks = new[] { '\r', '\n' };
            foreach (JToken log in logs)
            {
                if (log.Type != JTokenType.String)
                    continue;
                string text = (string)log;
                int prefixEnd = text.IndexOf("] ", 0, Math.Min(text.Length, 12), StringComparison.Ordinal);
                if (prefixEnd < 2 || prefixEnd > 10 || text[0] != '[')
                    continue;
                string level = text.Substring(1, prefixEnd - 1).ToLowerInvariant();
                if (counts[level] == null)
                    continue;
                counts[level] = counts.Value<int>(level) + 1;
                if (level == "warning" || samples.Count >= 3)
                    continue;
                int firstBreak = text.IndexOfAny(lineBreaks, 0, Math.Min(text.Length, 240));
                string sample = firstBreak < 0 ? Shorten(text, 240) : text.Substring(0, firstBreak);
                if (!samples.Values<string>().Contains(sample, StringComparer.Ordinal))
                    samples.Add(sample);
            }
            return counts;
        }

        private static string SerializeScriptEnvelope(JObject envelope, JToken recordingPath, JArray samples, int budget)
        {
            string wire = SerializeWithinBudget(envelope, budget);
            if (wire == null)
                return wire;

            var data = (JObject)envelope["data"];
            if (recordingPath?.Type == JTokenType.String && !string.IsNullOrEmpty((string)recordingPath))
            {
                data["recording"] = new JObject { ["path"] = recordingPath };
                string withRecording = SerializeWithinBudget(envelope, budget);
                if (withRecording != null)
                    wire = withRecording;
                else
                    data.Remove("recording");
            }
            if (samples.Count > 0)
            {
                data["log_samples"] = samples;
                wire = SerializeWithinBudget(envelope, budget) ?? wire;
                data.Remove("log_samples");
            }
            data.Remove("recording");
            return wire;
        }

        private static string AddScriptLogDetails(string wire, JObject scriptData, string archive, int budget, bool projectArchive)
        {
            var logs = (JArray)scriptData["logs"];
            if (logs.Count == 0)
                return wire;

            var envelope = ReadOutcome(wire, out _, out _);
            var data = (JObject)envelope["data"];
            string summary = (string)data["summary"];
            if (archive != null)
            {
                const string shellHint = " Avoid dumping the full archive with shell commands.";
                string pagedWire = null;
                if (projectArchive && logs.Any(log => log.Type == JTokenType.String
                    && (((string)log).Length > PagedLogThresholdBytes || Encoding.UTF8.GetByteCount((string)log) > PagedLogThresholdBytes
                        || NeedsSearchPages((string)log))))
                {
                    string logFile = Path.ChangeExtension(archive, "logs.txt");
                    data["log_file"] = logFile;
                    string logHint = "For omitted log details, " + AttachmentReadHint("log_file");
                    string resultHint = summary.Replace("full log text and execution details", "other execution details");
                    data["summary"] = data["result_file"] == null ? logHint + " " + resultHint : resultHint + " " + logHint;
                    pagedWire = SerializeWithinBudget(envelope, budget);
                    if (pagedWire == null || !TryWriteTextFile(logFile, writer => WriteLogPages(writer, logs)))
                    {
                        pagedWire = null;
                        data.Remove("log_file");
                    }
                }

                if (pagedWire != null)
                    wire = pagedWire;
                else if (data["result_file"] == null)
                {
                    data["summary"] = summary + " Read only the relevant range." + shellHint;
                    string withHint = SerializeWithinBudget(envelope, budget);
                    if (withHint != null)
                        wire = withHint;
                    else
                        data["summary"] = summary;
                }
                else
                    data["summary"] = summary;
            }

            string result = (string)scriptData["result"];
            if (result != null && !string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                return wire;

            data["summary"] = "Recent ordinary logs are shown in log_tail. Read saved files only for details missing from this reply. "
                + (string)data["summary"];
            var tail = new JArray();
            for (int i = logs.Count - 1; i >= 0 && tail.Count < MaxLogTailEntries; i--)
            {
                if (logs[i].Type != JTokenType.String)
                    continue;
                string log = (string)logs[i];
                if (!log.StartsWith("[Log] ", StringComparison.Ordinal))
                    continue;
                if (log.Length > MaxLogTailBytes)
                    break;

                tail.AddFirst(log);
                var field = new JObject { ["log_tail"] = tail };
                if (Encoding.UTF8.GetByteCount(field.ToString(Formatting.None)) > MaxLogTailBytes)
                    break;
                data["log_tail"] = field["log_tail"];
                string withTail = SerializeWithinBudget(envelope, budget);
                if (withTail == null)
                    break;
                wire = withTail;
            }
            return wire;
        }

        private static void WriteLogPages(StreamWriter writer, JArray logs)
        {
            for (int i = 0; i < logs.Count; i++)
            {
                if (logs[i].Type != JTokenType.String)
                    continue;
                writer.WriteLine("# Log entry " + (i + 1));
                WriteSearchPages(writer, (string)logs[i]);
            }
        }

        private static void WriteSearchPages(StreamWriter writer, string text)
        {
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    // NUL makes ripgrep treat the entire searchable copy as binary.
                    line = line.Replace('\0', '\u2400');
                    for (int start = 0; ;)
                    {
                        int end = start + Math.Min(SearchPageChars, line.Length - start);
                        if (end < line.Length && char.IsLowSurrogate(line[end]) && char.IsHighSurrogate(line[end - 1]))
                            end--;
                        writer.WriteLine(line.Substring(start, end - start));
                        if (end == line.Length)
                            break;

                        // Keep short literal matches visible even when they span a page boundary.
                        start = end - SearchPageOverlap;
                        if (char.IsLowSurrogate(line[start]) && char.IsHighSurrogate(line[start - 1]))
                            start--;
                    }
                }
            }
        }

        private static IEnumerable<string> ArchiveTextFragments(string text)
        {
            // Preserve logical lines. Even fully escaped, 160 UTF-16 units fit in 1 KiB.
            for (int start = 0; start < text.Length;)
            {
                int count = Math.Min(160, text.Length - start);
                for (int index = 0; index < count; index++)
                {
                    char ch = text[start + index];
                    if (ch == '\n')
                    {
                        count = index + 1;
                        break;
                    }
                    if (ch == '\r')
                    {
                        bool hasLineFeed = start + index + 1 < text.Length && text[start + index + 1] == '\n';
                        count = hasLineFeed && index + 1 == count ? index : index + (hasLineFeed ? 2 : 1);
                        break;
                    }
                }
                if (start + count < text.Length && char.IsHighSurrogate(text[start + count - 1])
                    && char.IsLowSurrogate(text[start + count]))
                    count--;
                yield return text.Substring(start, count);
                start += count;
            }
        }

        private static string TryArchiveConsoleResponse(JObject response, int originalBytes, int maxBytes)
        {
            // Console dispatch normally wraps the handler response in data.
            var console = response?["data"] as JObject ?? response;
            if (!(console?["data"] is JArray entries) || entries.Count == 0)
                return null;

            string path = NewArchivePath("json");
            if (path == null)
                return null;

            var envelope = BuildEnvelope(false, null, "Console response truncated.", originalBytes, path);
            var data = (JObject)envelope["data"];
            data["returnedCount"] = entries.Count;
            foreach (string field in new[] { "totalCount", "fullLogFile", "stackTraceFile" })
                if (console[field] != null)
                    data[field] = console[field];
            string attachments = "";
            if (!string.IsNullOrEmpty((string)data["fullLogFile"]))
                attachments += " fullLogFile contains all matching entries, including older entries omitted by the count limit.";
            if (!string.IsNullOrEmpty((string)data["stackTraceFile"]))
                attachments += " stackTraceFile contains omitted stacks for the most recent entries.";

            var firstException = entries.OfType<JObject>().FirstOrDefault(entry => (string)entry["type"] == "Exception");
            if (firstException != null)
            {
                data["first_exception"] = new JObject
                {
                    ["type"] = "Exception",
                    ["message"] = Shorten((string)firstException["message"], 256),
                    ["file"] = Shorten((string)firstException["file"], 384),
                    ["line"] = firstException["line"],
                };
            }

            // Keep the original envelope and fields. Concatenating the fragments of a split
            // field restores its original value, including every newline.
            var archive = (JObject)response.DeepClone();
            var archivedConsole = archive["data"] as JObject ?? archive;
            var archivedEntries = (JArray)archivedConsole["data"];
            for (int i = 0; i < archivedEntries.Count; i++)
            {
                if (archivedEntries[i] is JObject entry)
                {
                    if (entry["stackTrace"]?.Type == JTokenType.String)
                        entry["stackTrace"] = new JArray(ArchiveTextFragments((string)entry["stackTrace"]));
                    if (IsLongArchiveString(entry["message"]))
                        entry["message"] = new JArray(ArchiveTextFragments((string)entry["message"]));
                }
                else if (IsLongArchiveString(archivedEntries[i]))
                {
                    archivedEntries[i] = new JArray(ArchiveTextFragments((string)archivedEntries[i]));
                }
            }

            string archiveJson = archive.ToString(Formatting.Indented);
            data["archive_lines"] = archiveJson.Count(ch => ch == '\n') + 1;
            int budget = Math.Min(maxBytes, MaxConsoleEnvelopeBytes);
            return TryWritePagedArchive(path, archiveJson, "console-page-", pages =>
            {
                string summary = pages == null
                    ? "Console output exceeded the reply limit. Use read_file on full_response_file with a small explicit limit. "
                        + "For recent entries, use archive_lines to set an offset near the end on the first read."
                    : "Console output exceeded the read_file scan window. Use read_file on archive_pages.last_file with a small explicit limit. "
                        + "For recent entries, use archive_pages.last_lines to set an offset near the end. "
                        + "For other entries, append the page number (1 through archive_pages.count) and .txt to archive_pages.file_prefix.";
                data["summary"] = summary + " Join ordered text fragments to recover long messages and stacks." + attachments;
                if (pages != null)
                    data["archive_pages"] = pages;
                envelope["message"] = (string)data["summary"] + "\n\nConsole response truncated.";
                return SerializeWithinBudget(envelope, budget);
            });
        }

        private static bool IsLongArchiveString(JToken value)
            => value?.Type == JTokenType.String &&
                Encoding.UTF8.GetByteCount(JsonConvert.ToString((string)value)) > MaxConsoleArchiveTextBytes;

        internal static string TryArchiveScriptFailureLogs(IReadOnlyList<string> logs)
        {
            string path = NewArchivePath("failure-logs.json");
            if (path == null)
                return null;

            var entries = new JArray(logs.Select(log => new JArray(ArchiveTextFragments(log))));
            string archive = entries.ToString(Formatting.Indented);
            return TryWritePagedArchive(path, archive, "log-page-", pages =>
            {
                string file = pages == null ? path : (string)pages["last_file"];
                int lines = pages == null ? archive.Count(ch => ch == '\n') + 1 : (int)pages["last_lines"];
                string hint = $"Captured {logs.Count} log entries. Use read_file with a small explicit limit on \"{file}\" ({lines} lines). "
                    + "Start near the end for recent logs. Join ordered text fragments within each entry to recover the original text.";
                if (pages != null)
                    hint += $" For earlier logs, append a page number from 1 through {(int)pages["count"] - 1} and .txt to \"{(string)pages["file_prefix"]}\".";
                return hint;
            });
        }

        private static string TryWritePagedArchive(string path, string archiveJson, string pageExtension,
            Func<JObject, string> buildReply)
        {
            if (Encoding.UTF8.GetByteCount(archiveJson) <= MaxArchivePageBytes)
            {
                string singleFileReply = buildReply(null);
                return singleFileReply != null && TryWriteTextFile(path, writer => writer.Write(archiveJson))
                    ? singleFileReply : null;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(archiveJson);
            var offsets = new List<int> { 0 };
            // End pages on complete lines. Use half of the scan limit for each cut
            // so the last page has room for the diagnostic tail, including at a size boundary.
            const int pageTargetBytes = MaxArchivePageBytes / 2;
            while (bytes.Length - offsets[offsets.Count - 1] > MaxArchivePageBytes)
            {
                int start = offsets[offsets.Count - 1];
                int end = Array.LastIndexOf(bytes, (byte)'\n', start + pageTargetBytes - 1, pageTargetBytes);
                if (end < start)
                    return null;
                offsets.Add(end + 1);
            }

            int pageCount = offsets.Count;
            int lastLines = 1;
            for (int i = offsets[pageCount - 1]; i < bytes.Length; i++)
                if (bytes[i] == '\n')
                    lastLines++;
            offsets.Add(bytes.Length);

            string prefix = Path.ChangeExtension(path, pageExtension);
            string PagePath(int number) => prefix + number.ToString(CultureInfo.InvariantCulture) + ".txt";
            string wire = buildReply(new JObject
            {
                ["count"] = pageCount,
                ["file_prefix"] = prefix,
                ["last_file"] = PagePath(pageCount),
                ["last_lines"] = lastLines,
            });
            if (wire == null || !TryWriteArchiveFile(path, stream => stream.Write(bytes, 0, bytes.Length)))
                return null;
            for (int i = 0; i < pageCount; i++)
            {
                int start = offsets[i];
                int length = offsets[i + 1] - start;
                if (TryWriteArchiveFile(PagePath(i + 1), stream => stream.Write(bytes, start, length)))
                    continue;

                DeleteArchiveFile(path);
                for (int written = 1; written <= i; written++)
                    DeleteArchiveFile(PagePath(written));
                return null;
            }
            return wire;
        }

        private static bool TryWriteTextFile(string path, Action<StreamWriter> write)
            => TryWriteArchiveFile(path, stream =>
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    write(writer);
            });

        private static bool TryWriteArchiveFile(string path, Action<FileStream> write)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                    write(stream);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The name belongs to this response. Discard any partially written file.
                DeleteArchiveFile(path);
                return false;
            }
        }

        private static void DeleteArchiveFile(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>
        /// Shortens a get_state reply by trimming <c>state.project.packages</c> in place, so the
        /// snapshot keeps its shape (legacy <c>data.isPlaying</c>/<c>data.isCompiling</c> and the
        /// core <c>state</c> fields) instead of being replaced by a file pointer. Returns null
        /// when the reply is not a state snapshot or cannot fit without the package fields.
        /// </summary>
        private static string FitEditorStatePackages(string json, int maxBytes)
        {
            JObject response;
            try
            {
                // When re-emitting the state, keep date-shaped strings as strings.
                using (var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                    response = JObject.Load(reader);
            }
            catch (JsonException)
            {
                return null;
            }

            // Only get_state has the legacy editor flags alongside the state snapshot.
            if (!IsTrue(response["success"]) || !(response["data"] is JObject result) ||
                !IsTrue(result["success"]) || !(result["data"] is JObject) ||
                !(result["state"] is JObject state) ||
                !(state["project"] is JObject project) ||
                !(project["packages"] is JArray packages) || packages.Count == 0)
                return null;

            var included = new JArray();
            project["packages"] = included;
            project["packagesTruncated"] = true;
            string compact = response.ToString(Formatting.None);
            int remaining = maxBytes - Encoding.UTF8.GetByteCount(compact);
            if (remaining < 0)
            {
                // At the exact boundary, the package metadata can push a previously fitting
                // snapshot over budget. Preserve the core state and omit the optional fields
                // in order of importance. An absent packages field means no list was delivered.
                project.Remove("packages");
                compact = response.ToString(Formatting.None);
                if (Encoding.UTF8.GetByteCount(compact) <= maxBytes)
                    return compact;

                project.Remove("packagesSource");
                compact = response.ToString(Formatting.None);
                if (Encoding.UTF8.GetByteCount(compact) <= maxBytes)
                    return compact;

                project.Remove("packagesTruncated");
                compact = response.ToString(Formatting.None);
                return Encoding.UTF8.GetByteCount(compact) <= maxBytes ? compact : null;
            }

            // Count the exact serialized UTF-8 bytes and the separators between names.
            foreach (JToken package in packages)
            {
                int bytes = Encoding.UTF8.GetByteCount(package.ToString(Formatting.None)) +
                    (included.Count == 0 ? 0 : 1);
                if (bytes > remaining)
                    break;
                included.Add(package);
                remaining -= bytes;
            }

            if (included.Count == packages.Count)
                project.Remove("packagesTruncated");
            return included.Count == 0 ? compact : response.ToString(Formatting.None);
        }

        private static JObject BuildEnvelope(
            bool failed, string summary, string notice, int originalBytes, string path)
        {
            string message = string.IsNullOrEmpty(summary) ? notice : summary + "\n\n" + notice;
            var envelope = new JObject
            {
                ["success"] = !failed,
                ["message"] = message,
            };
            if (!failed)
            {
                envelope["data"] = new JObject
                {
                    ["truncated"] = true,
                    ["summary"] = summary,
                    ["original_bytes"] = originalBytes,
                    ["full_response_file"] = path,
                };
            }
            return envelope;
        }

        private static string SerializeWithinBudget(JObject envelope, int maxBytes)
        {
            string json = envelope.ToString(Formatting.None);
            return Encoding.UTF8.GetByteCount(json) <= maxBytes ? json : null;
        }

        // With an unusually long path or a very small caller budget, fit the path by
        // itself first. Always leave a valid outcome instead of sending an oversized reply.
        private static string BuildMinimalEnvelope(bool failed, string path, int maxBytes)
        {
            var envelope = new JObject
            {
                ["success"] = !failed,
                ["message"] = string.IsNullOrEmpty(path) ? "Response truncated; the full response could not be saved." : path,
            };
            return SerializeWithinBudget(envelope, maxBytes)
                ?? (failed ? MinimalFailureEnvelope : MinimalSuccessEnvelope);
        }

        private static JObject GetScriptData(JObject response)
        {
            // A synchronous dispatch wraps the script reply; an attached job sends it
            // directly. Match the script payload in either layout at the shared wire boundary.
            var data = response?["data"] as JObject;
            if (data?["success"]?.Type == JTokenType.Boolean && data["success"].Value<bool>())
                data = data["data"] as JObject;

            var resultType = data?["result"]?.Type;
            return (resultType == JTokenType.String || resultType == JTokenType.Null)
                && data["logs"] is JArray
                && data["log_count"]?.Type == JTokenType.Integer
                && data["elapsed_ms"]?.Type == JTokenType.Integer
                ? data : null;
        }

        // Reads the outcome the client would see: a top-level failure, or a success wrapper whose
        // data object is itself a failure (synchronous handlers are wrapped that way). Unparsable
        // text is treated as a success with no message.
        private static JObject ReadOutcome(string json, out bool failed, out string message)
        {
            failed = false;
            message = null;
            JObject root;
            try
            {
                using (var reader = new JsonTextReader(new StringReader(json)))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    root = JObject.Load(reader);
                }
            }
            catch (JsonException) { return null; }

            JObject inner = root["data"] as JObject;
            if (IsFalse(root["success"]))
            {
                failed = true;
                message = root["message"]?.ToString() ?? root["error"]?.ToString();
            }
            else if (IsFalse(inner?["success"]))
            {
                failed = true;
                message = inner["message"]?.ToString() ?? inner["error"]?.ToString();
            }
            else
            {
                message = root["message"]?.ToString();
            }
            return root;
        }

        private static bool IsFalse(JToken token)
            => token != null && token.Type == JTokenType.Boolean && !token.ToObject<bool>();

        private static bool IsTrue(JToken token)
            => token != null && token.Type == JTokenType.Boolean && token.ToObject<bool>();

        // Cuts on a character boundary so a surrogate pair is never split into an invalid character.
        private static string Shorten(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text) || maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            int cut = maxChars;
            if (char.IsHighSurrogate(text[cut - 1])) cut--;
            return text.Substring(0, cut) + "...";
        }

        /// <summary>
        /// Writes an arbitrary JSON document into the same project Temp archive used by the
        /// response-size cap. Returns the absolute path, or null when the archive cannot be written.
        /// </summary>
        internal static string SaveResponseArchive(string json, string extension = "json")
        {
            if (string.IsNullOrEmpty(json)) return null;
            string path = NewArchivePath(extension);
            if (path == null) return null;
            return TryWriteTextFile(path, writer => writer.Write(json)) ? path : null;
        }

        private static string SaveUnderProject(string json, JObject scriptResponse)
        {
            try
            {
                string path = NewArchivePath("json");
                if (path == null)
                    return null;
                var encoding = new UTF8Encoding(false);
                if (scriptResponse == null)
                    File.WriteAllText(path, json, encoding);
                else
                {
                    // Give file tools separate lines for the result and log entries.
                    using (var stream = new StreamWriter(path, false, encoding))
                    using (var writer = new JsonTextWriter(stream) { Formatting = Formatting.Indented })
                        scriptResponse.WriteTo(writer);
                }
                return path;
            }
            catch
            {
                return null;
            }
        }

        private static string NewArchivePath(string extension)
        {
            try
            {
                string root = s_ProjectRoot ?? Directory.GetCurrentDirectory();
                string directory = Path.Combine(root, "Temp", "CodelyResponses");
                Directory.CreateDirectory(directory);
                return Path.GetFullPath(Path.Combine(directory,
                    $"response_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.{extension}"));
            }
            catch
            {
                return null;
            }
        }
    }
}
