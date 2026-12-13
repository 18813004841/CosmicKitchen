using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityTcp.Editor.Helpers; // For Response class

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// Handles reading and clearing Unity Editor console log entries.
    /// Uses reflection to access internal LogEntry methods/properties.
    /// To read only the output of an operation, clear the console first and read after.
    /// </summary>
    public static class ReadConsole
    {
        private const int MaxConsoleEntries = 1000;
        // Entries returned by get when the caller omits count: enough to diagnose, small
        // enough not to flood the caller's tool-output budget.
        private const int DefaultGetCount = 50;
        private const int MaxStackSnapshotBytes = 4 * 1024 * 1024;
        private const int MaxStackSnapshots = 32;
        // Error groups listed by the errors view embedded in refresh / compile replies. That
        // view rides inside a reply bound by the response size cap, and a reply over the cap is
        // replaced by a file pointer that loses hasErrors and the counts, so a build with a few
        // hundred distinct errors must not list them all. It matches get's default so both
        // reads show the same amount before pointing at the full log file.
        internal const int ErrorsViewMaxGroups = DefaultGetCount;
        // Longest error message kept in the editor state's console.lastErrors. One exception
        // message can be arbitrarily long, and the state reply must stay small enough to arrive
        // whole; the complete text stays available from get.
        internal const int MaxStateErrorMessageChars = 500;

        // Reflection members for accessing Unity's internal LogEntries API.
        // StartGettingEntries/EndGettingEntries bracket each read; the API has no
        // single "get all entries" member, so the pair is the access path.
        private static MethodInfo _startGettingEntriesMethod;
        private static MethodInfo _endGettingEntriesMethod;
        private static MethodInfo _clearMethod;
        private static MethodInfo _getCountMethod;
        private static MethodInfo _getEntryCountMethod;
        private static MethodInfo _getEntryMethod;
        private static PropertyInfo _consoleFlagsProperty;
        private static MethodInfo _setConsoleFlagMethod;
        private static MethodInfo _setFilteringTextMethod;
        private static MethodInfo _getFilteringTextMethod;
        private static FieldInfo _modeField;
        private static FieldInfo _messageField;
        private static FieldInfo _fileField;
        private static FieldInfo _lineField;
        private static FieldInfo _instanceIdField;

        // Note: Timestamp is not directly available in LogEntry; need to parse message or find alternative?

        private const int ConsoleFlagCollapse = 1 << 0;
        private const int ConsoleFlagLogLevelLog = 1 << 7;
        private const int ConsoleFlagLogLevelWarning = 1 << 8;
        private const int ConsoleFlagLogLevelError = 1 << 9;

        // Static constructor for reflection setup
        static ReadConsole()
        {
            try
            {
                Type logEntriesType = typeof(EditorApplication).Assembly.GetType(
                    "UnityEditor.LogEntries"
                );
                if (logEntriesType == null)
                    throw new Exception("Could not find internal type UnityEditor.LogEntries");
                
                

                // Include NonPublic binding flags as internal APIs might change accessibility
                BindingFlags staticFlags =
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                BindingFlags instanceFlags =
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

                _startGettingEntriesMethod = logEntriesType.GetMethod(
                    "StartGettingEntries",
                    staticFlags
                );
                if (_startGettingEntriesMethod == null)
                    throw new Exception("Failed to reflect LogEntries.StartGettingEntries");

                // Try reflecting EndGettingEntries based on warning message
                _endGettingEntriesMethod = logEntriesType.GetMethod(
                    "EndGettingEntries",
                    staticFlags
                );
                if (_endGettingEntriesMethod == null)
                    throw new Exception("Failed to reflect LogEntries.EndGettingEntries");

                _clearMethod = logEntriesType.GetMethod("Clear", staticFlags);
                if (_clearMethod == null)
                    throw new Exception("Failed to reflect LogEntries.Clear");

                _getCountMethod = logEntriesType.GetMethod("GetCount", staticFlags);
                if (_getCountMethod == null)
                    throw new Exception("Failed to reflect LogEntries.GetCount");

                _getEntryCountMethod = logEntriesType.GetMethod(
                    "GetEntryCount",
                    staticFlags,
                    null,
                    new[] { typeof(int) },
                    null
                );

                _getEntryMethod = logEntriesType.GetMethod("GetEntryInternal", staticFlags);
                if (_getEntryMethod == null)
                    throw new Exception("Failed to reflect LogEntries.GetEntryInternal");

                // Optional: bypass Console toolbar filters (severity / Collapse / search).
                _consoleFlagsProperty = logEntriesType.GetProperty("consoleFlags", staticFlags);
                _setConsoleFlagMethod = logEntriesType.GetMethod(
                    "SetConsoleFlag",
                    staticFlags,
                    null,
                    new[] { typeof(int), typeof(bool) },
                    null
                );
                _setFilteringTextMethod = logEntriesType.GetMethod(
                    "SetFilteringText",
                    staticFlags,
                    null,
                    new[] { typeof(string) },
                    null
                );
                _getFilteringTextMethod = logEntriesType.GetMethod(
                    "GetFilteringText",
                    staticFlags,
                    null,
                    Type.EmptyTypes,
                    null
                );

                Type logEntryType = typeof(EditorApplication).Assembly.GetType(
                    "UnityEditor.LogEntry"
                );
                if (logEntryType == null)
                    throw new Exception("Could not find internal type UnityEditor.LogEntry");

                _modeField = logEntryType.GetField("mode", instanceFlags);
                if (_modeField == null)
                    throw new Exception("Failed to reflect LogEntry.mode");

                _messageField = logEntryType.GetField("message", instanceFlags);
                if (_messageField == null)
                    throw new Exception("Failed to reflect LogEntry.message");

                _fileField = logEntryType.GetField("file", instanceFlags);
                if (_fileField == null)
                    throw new Exception("Failed to reflect LogEntry.file");

                _lineField = logEntryType.GetField("line", instanceFlags);
                if (_lineField == null)
                    throw new Exception("Failed to reflect LogEntry.line");

                _instanceIdField = logEntryType.GetField("instanceID", instanceFlags)
                    ?? logEntryType.GetField("entityId", instanceFlags);
                // Optional: log entry instance id is not used when reading messages.
                
                // (Calibration removed)
                
            }
            catch (Exception e)
            {
                CodelyLogger.LogError(
                    $"[ReadConsole] Static Initialization Failed: Could not setup reflection for LogEntries/LogEntry. Console reading/clearing will likely fail. Specific Error: {e.Message}"
                );
                // Set members to null to prevent NullReferenceExceptions later, HandleCommand should check this.
                _startGettingEntriesMethod =
                    _endGettingEntriesMethod =
                    _clearMethod =
                    _getCountMethod =
                    _getEntryMethod =
                        null;
                _getEntryCountMethod = null;
                _consoleFlagsProperty = null;
                _setConsoleFlagMethod = null;
                _setFilteringTextMethod = null;
                _getFilteringTextMethod = null;
                _modeField = _messageField = _fileField = _lineField = _instanceIdField = null;
            }
        }

        // --- Main Handler ---

        public static object HandleCommand(JObject @params)
        {
            // Check if ALL required reflection members were successfully initialized.
            if (
                _startGettingEntriesMethod == null
                || _endGettingEntriesMethod == null
                || _clearMethod == null
                || _getCountMethod == null
                || _getEntryMethod == null
                || _modeField == null
                || _messageField == null
                || _fileField == null
                || _lineField == null
            )
            {
                // Log the error here as well for easier debugging in Unity Console
                CodelyLogger.LogError(
                    "[ReadConsole] HandleCommand called but reflection members are not initialized. Static constructor might have failed silently or there's an issue."
                );
                string requestedAction = (@params?["action"]?.ToString() ?? "get").ToLowerInvariant();
                object initializationError = Response.Error(
                    "ReadConsole handler failed to initialize due to reflection errors. Cannot access console logs."
                );
                return requestedAction == "get" || requestedAction == "set_collapse"
                    ? AddCollapseStatus(initializationError, ReadCollapseState())
                    : initializationError;
            }

            return ActionRouter.Route(@params, ActionHandlers, defaultAction: "get");
        }

        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "clear", ClearAction },
                { "get", GetAction },
                { "set_collapse", SetCollapseAction },
            };

        private static object ClearAction(JObject @params)
        {
            // ClearConsole normalizes with ToLowerInvariant(); parse the parameter the
            // same way so the comparison holds in every culture, not just invariant ones.
            string scope = (@params["scope"]?.ToString() ?? "all").ToLowerInvariant();
            return ClearConsole(scope);
        }

        private static object GetAction(JObject @params)
        {
            try
            {
                var types =
                    (@params["types"] as JArray)?.Select(t => t.ToString().ToLowerInvariant()).ToList()
                    ?? new List<string> { "error", "warning", "log" };
                // Defaults keep an option-less call compact: plain messages, no stack traces,
                // at most DefaultGetCount entries. Each can still be requested explicitly.
                int count = @params["count"]?.ToObject<int?>() ?? DefaultGetCount;
                string filterText = @params["filterText"]?.ToString();
                string sinceTimestampStr = @params["sinceTimestamp"]?.ToString();
                string format = (@params["format"]?.ToString() ?? "plain").ToLowerInvariant();
                bool includeStacktrace =
                    @params["includeStacktrace"]?.ToObject<bool?>() ?? false;
                // Response-level grouping. It is independent of the Console window's persistent
                // Collapse flag, which is the user's view setting: get neither reads its grouping
                // from that flag nor writes into it. A non-boolean value is ignored.
                JToken collapseToken = @params["collapse"];
                bool collapse = collapseToken == null || collapseToken.Type != JTokenType.Boolean
                    || collapseToken.ToObject<bool>();

                if (types.Contains("all"))
                {
                    types = new List<string> { "error", "warning", "log" };
                }

                if (!string.IsNullOrEmpty(sinceTimestampStr))
                {
                    CodelyLogger.LogWarning(
                        "[ReadConsole] Filtering by 'since_timestamp' is not currently implemented."
                    );
                }

                object response = GetConsoleEntries(
                    types,
                    count,
                    filterText,
                    format,
                    includeStacktrace,
                    collapse
                );
                JObject result = response as JObject ?? JObject.FromObject(response);
                // A successful read reports the grouping it applied; a failed one reports the
                // Console flag, as before, since no grouping was applied.
                bool succeeded = result["success"]?.ToObject<bool?>() == true;
                return AddCollapseStatus(result, succeeded ? collapse : ReadCollapseState());
            }
            catch (Exception e)
            {
                return AddCollapseStatus(Response.Error(e.Message), ReadCollapseState());
            }
        }

        private static object SetCollapseAction(JObject @params)
        {
            bool? current = ReadCollapseState();
            JToken token = @params["collapse"];
            if (token == null || token.Type != JTokenType.Boolean)
            {
                return AddCollapseStatus(
                    Response.Error("collapse must be true or false for set_collapse action"),
                    current
                );
            }

            try
            {
                bool effective = SetCollapseState(token.ToObject<bool>());
                return AddCollapseStatus(
                    Response.Success(effective ? "Console collapse enabled." : "Console collapse disabled."),
                    effective
                );
            }
            catch (Exception e)
            {
                return AddCollapseStatus(Response.Error(e.Message), ReadCollapseState());
            }
        }

        /// <summary>
        /// Reads the effective post-compile Console view for
        /// <c>start_compilation_pipeline</c>. The result intentionally respects the
        /// persistent Unity Console Collapse state: collapsed entries represent groups
        /// and include occurrence counts. Keeping this adapter here ensures the
        /// standalone Console tool and compilation pipeline use the same filtering,
        /// formatting, truncation, Collapse, and full-log-file behavior.
        /// </summary>
        internal static JObject ReadForCompilationPipeline(string consoleMode)
        {
            switch (consoleMode)
            {
                case "none":
                    return new JObject
                    {
                        ["mode"] = "none",
                        ["included"] = false,
                    };
                case "errors":
                    return ReadErrorsViewForCompilationPipeline();
                default:
                    JObject full = ReadForCompilationPipeline();
                    full["mode"] = "full";
                    return full;
            }
        }

        /// <summary>
        /// The compact console view embedded by default in refresh / compile responses. The
        /// complete view (every log, every warning, every stack trace) routinely overflowed
        /// the caller's tool-output budget, while what a caller acts on after a compile is the
        /// errors. Errors and exceptions are kept as plain messages, identical ones merged with
        /// a count; warnings are reduced to a bare count with no text.
        ///
        /// Errors are selected from the whole console rather than from a window of the newest
        /// entries: a compile logs its errors before the warnings of everything else it built,
        /// so on a large project a window of recent entries can hold only warnings and the view
        /// would report errors it does not list. Only error groups count toward the listing
        /// bound (<see cref="ErrorsViewMaxGroups"/>), and the full log file is written only when
        /// error groups were cut.
        /// </summary>
        private static JObject ReadErrorsViewForCompilationPipeline()
        {
            var result = new JObject
            {
                ["mode"] = "errors",
                ["included"] = true,
                ["cleared"] = true,
            };

            if (!TryReadErrorsAndCountWarnings(out JArray errorEntries, out int warningCount, out string readError))
            {
                result["read_success"] = false;
                result["entries"] = new JArray();
                result["error"] = readError ?? "Failed to read the Unity console after compilation.";
                return result;
            }

            result["read_success"] = true;
            JObject summary = SummarizeForErrorsMode(errorEntries);
            LimitErrorGroups(summary);
            // The summary saw errors only, so the warning count comes from the same pass.
            summary["warning_count"] = warningCount;
            foreach (var property in summary.Properties())
                result[property.Name] = property.Value;

            StateComposer.UpdateConsoleState(
                errorEntries.Count + warningCount, ExtractErrorsFromList(MergeIdenticalEntries(errorEntries)));
            return result;
        }

        /// <summary>
        /// One pass over every console entry, classified exactly as get classifies them so the
        /// errors view agrees with get. Every entry is classified, but only errors, exceptions and
        /// assertions are split into message and stack (the stack is part of the merge key) and
        /// collected; warnings are only counted, which keeps a console of thousands of warnings
        /// cheap. The counts are taken from this same pass rather than from the native per-type
        /// counter (LogEntries.GetCountsByType) so they always match the listing. Since
        /// <see cref="ClassifyEntry"/> uses the Console window's own severity masks, the two are
        /// expected to agree for the same console contents; they can still differ for an entry
        /// with no severity bit at all (classified here from its text), or when entries are
        /// logged between the two reads. Both count every entry individually, never collapsed
        /// groups.
        /// </summary>
        private static bool TryReadErrorsAndCountWarnings(out JArray errorEntries, out int warningCount, out string error)
        {
            errorEntries = new JArray();
            warningCount = 0;
            error = null;
            if (_startGettingEntriesMethod == null || _getEntryMethod == null || _getCountMethod == null
                || _modeField == null || _messageField == null || _fileField == null || _lineField == null)
            {
                error = "ReadConsole handler failed to initialize due to reflection errors. Cannot access console logs.";
                return false;
            }

            SafeEndGettingEntries();
            try
            {
                // The bypass makes the native list hold every entry individually, whatever the
                // user's Collapse, severity and search settings are.
                using (BeginConsoleUiBypass())
                {
                    try
                    {
                        object started = _startGettingEntriesMethod.Invoke(null, null);
                        int totalEntries = started is int n ? n : (int)_getCountMethod.Invoke(null, null);
                        Type logEntryType = typeof(EditorApplication).Assembly.GetType("UnityEditor.LogEntry");
                        if (logEntryType == null)
                        {
                            error = "Could not find internal type UnityEditor.LogEntry.";
                            return false;
                        }
                        object logEntryInstance = Activator.CreateInstance(logEntryType);

                        for (int i = 0; i < totalEntries; i++)
                        {
                            object[] getArgs = { i, logEntryInstance };
                            if (_getEntryMethod.Invoke(null, getArgs) is bool ok && !ok)
                                continue;
                            logEntryInstance = getArgs[1];

                            string message = (string)_messageField.GetValue(logEntryInstance);
                            if (string.IsNullOrEmpty(message))
                                continue;

                            LogType type = ClassifyEntry((int)_modeField.GetValue(logEntryInstance), message);
                            if (type == LogType.Warning)
                            {
                                warningCount++;
                                continue;
                            }
                            if (!IsErrorSeverity(type))
                                continue;

                            SplitMessageAndStack(message, out string messageOnly, out string embeddedStack);
                            errorEntries.Add(new JObject
                            {
                                ["type"] = type.ToString(),
                                ["message"] = messageOnly,
                                ["file"] = (string)_fileField.GetValue(logEntryInstance),
                                ["line"] = (int)_lineField.GetValue(logEntryInstance),
                                ["stackTrace"] = embeddedStack,
                            });
                        }
                        return true;
                    }
                    finally
                    {
                        SafeEndGettingEntries();
                    }
                }
            }
            catch (Exception e)
            {
                CodelyLogger.LogError($"[ReadConsole] Error while reading the errors view: {e}");
                errorEntries = new JArray();
                warningCount = 0;
                error = $"Error retrieving log entries: {e.Message}";
                return false;
            }
        }

        // Exceptions and assertions are errors to Unity's Console and its error counter, so the
        // errors view lists and counts them with the errors.
        private static bool IsErrorSeverity(LogType type)
            => type == LogType.Error || type == LogType.Exception || type == LogType.Assert;

        private static bool IsErrorSeverity(string type)
            => type == "Error" || type == "Exception" || type == "Assert";

        /// <summary>
        /// Reduces detailed console entries to the errors view: error, exception and assertion
        /// messages as plain strings (merged like a plain get, "[xN] " marking repeats, each
        /// group at its latest occurrence), plus occurrence counts of errors and warnings. Logs
        /// are dropped, and no stack trace or warning text is returned.
        /// </summary>
        internal static JObject SummarizeForErrorsMode(JArray entries)
        {
            var errors = new JArray();
            int errorCount = 0;
            int warningCount = 0;
            foreach (var token in entries ?? new JArray())
            {
                if (!(token is JObject entry)) continue;
                string type = entry["type"]?.ToString();
                int occurrences = entry["count"]?.ToObject<int?>() ?? 1;
                if (IsErrorSeverity(type))
                {
                    errors.Add(entry);
                    errorCount += occurrences;
                }
                else if (type == "Warning")
                {
                    warningCount += occurrences;
                }
            }

            var lines = new JArray();
            foreach (JObject group in MergeIdenticalEntries(errors))
                lines.Add(FormatEntry(group, "plain", includeStacktrace: false, collapse: true));

            return new JObject
            {
                ["entries"] = lines,
                ["error_count"] = errorCount,
                ["warning_count"] = warningCount,
            };
        }

        /// <summary>
        /// Bounds the error groups of an errors-view summary to <see cref="ErrorsViewMaxGroups"/>.
        /// Above the bound the newest groups are kept in chronological order, as get keeps them,
        /// since those are what the caller just caused; the complete list goes to a full log file
        /// so nothing is lost. The counts are left untouched: they describe the whole console,
        /// not the listing. A summary within the bound is not modified and no file is written.
        /// </summary>
        internal static void LimitErrorGroups(JObject summary)
        {
            if (!(summary?["entries"] is JArray lines) || lines.Count <= ErrorsViewMaxGroups)
                return;

            var allLines = lines.Select(l => (object)l.ToString()).ToList();
            string fullLogFile = WriteFullLogToTempFile(allLines);
            summary["entries"] = new JArray(TakeNewest(allLines, ErrorsViewMaxGroups));
            summary["truncated"] = true;
            if (fullLogFile != null)
                summary["fullLogFile"] = fullLogFile;
            summary["note"] = $"showing newest {ErrorsViewMaxGroups} of {allLines.Count} error groups; " +
                              (fullLogFile != null
                                  ? $"the complete list is in fullLogFile: {fullLogFile}"
                                  : "the complete list could not be saved; read unity_console get for more");
        }

        internal static JObject ReadForCompilationPipeline()
        {
            // The complete view keeps its established shape: it follows the Console's Collapse
            // flag and is bounded only by MaxConsoleEntries, not by get's compact default count.
            object raw = HandleCommand(new JObject
            {
                ["action"] = "get",
                ["types"] = new JArray("all"),
                ["format"] = "detailed",
                ["includeStacktrace"] = true,
                ["collapse"] = ReadCollapseState() ?? false,
                ["count"] = MaxConsoleEntries,
            });

            JObject response;
            try
            {
                response = raw as JObject ?? JObject.FromObject(raw);
            }
            catch (Exception e)
            {
                return new JObject
                {
                    ["included"] = true,
                    ["cleared"] = true,
                    ["read_success"] = false,
                    ["entries"] = new JArray(),
                    ["error"] = $"Failed to serialize console response: {e.Message}",
                };
            }

            bool readSuccess = response?["success"]?.ToObject<bool?>() == true;
            var result = new JObject
            {
                ["included"] = true,
                ["cleared"] = true,
                ["read_success"] = readSuccess,
                ["entries"] = response?["data"] is JArray entries ? entries : new JArray(),
                ["truncated"] = response?["truncated"]?.ToObject<bool?>() ?? false,
            };

            CopyIfPresent(response, result, "totalCount");
            CopyIfPresent(response, result, "returnedCount");
            CopyIfPresent(response, result, "fullLogFile");
            CopyIfPresent(response, result, "collapse");

            if (!readSuccess)
            {
                result["error"] =
                    response?["message"]?.ToString()
                    ?? response?["error"]?.ToString()
                    ?? "Failed to read the Unity console after compilation.";
            }

            return result;
        }

        /// <summary>
        /// Folds identical console entries into one entry carrying an occurrence <c>count</c>.
        /// The key is the complete native entry (type, message body, stack trace, file, line):
        /// the Console window's own Collapse keeps the same text logged from two different call
        /// stacks apart, and get must show exactly the groups a user sees with Collapse on.
        /// Each group sits at its latest occurrence, so a message repeated just now counts as
        /// recent and survives newest-first truncation. Counts already on the input are summed.
        /// </summary>
        internal static JArray MergeIdenticalEntries(JArray entries)
        {
            var groups = new Dictionary<string, (JObject entry, int count, int last)>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                if (!(entries[i] is JObject entry)) continue;
                string key = string.Join("\u0001",
                    entry["type"]?.ToString(), entry["message"]?.ToString(),
                    entry["stackTrace"]?.ToString(), entry["file"]?.ToString(),
                    entry["line"]?.ToString());
                int occurrences = entry["count"]?.ToObject<int?>() ?? 1;
                groups[key] = groups.TryGetValue(key, out var existing)
                    ? (entry, existing.count + occurrences, i)
                    : (entry, occurrences, i);
            }

            var merged = new JArray();
            foreach (var group in groups.Values.OrderBy(g => g.last))
            {
                var entry = (JObject)group.entry.DeepClone();
                entry["count"] = group.count;
                merged.Add(entry);
            }
            return merged;
        }

        /// <summary>
        /// The last <paramref name="limit"/> items, oldest first. Console reads keep the newest
        /// entries when over the limit, since those are what the caller just caused.
        /// </summary>
        internal static List<T> TakeNewest<T>(IList<T> items, int limit)
        {
            if (items == null || limit <= 0) return new List<T>();
            return items.Count <= limit
                ? new List<T>(items)
                : items.Skip(items.Count - limit).ToList();
        }

        private static void CopyIfPresent(JObject source, JObject destination, string name)
        {
            if (source?[name] != null)
                destination[name] = source[name].DeepClone();
        }

        // --- Action Implementations ---

        /// <summary>
        /// Clears the console with optional scope.
        /// </summary>
        /// <param name="scope">
        /// "all" clears everything (default). "errors_only" is refused: Unity's LogEntries API can
        /// only clear every entry, so clearing all of them under that name would destroy evidence
        /// the caller did not ask to destroy. Read the errors first, then clear with "all".
        /// </param>
        private static object ClearConsole(string scope = "all")
        {
            scope = string.IsNullOrWhiteSpace(scope) ? "all" : scope.Trim().ToLowerInvariant();

            try
            {
                if (scope == "errors_only")
                {
                    // Unity's LogEntries.Clear() removes every entry — there is no API to
                    // drop only the errors. Clearing everything and reporting success would
                    // destroy evidence the caller did not ask to destroy, so refuse instead
                    // and name the two-step alternative.
                    return Response.ErrorWithCode(
                        "errors_only_unsupported",
                        "'errors_only' is not supported: the editor API can only clear the whole " +
                        "console. Nothing was cleared. Read the errors first (read_console.get with " +
                        "types [\"error\"]) and only then call clear with scope \"all\" if a full " +
                        "reset is really intended.");
                }

                if (scope != "all")
                {
                    return Response.Error(
                        $"Invalid scope '{scope}'. Use 'all' to clear the console; 'errors_only' is " +
                        "refused because the editor API can only clear every entry.");
                }

                _clearMethod.Invoke(null, null); // Static method, no instance, no parameters

                StateComposer.UpdateConsoleState(0, new object[0]);

                return new
                {
                    success = true,
                    message = "Console cleared successfully.",
                    data = new
                    {
                        scope = scope
                    }
                };
            }
            catch (Exception e)
            {
                CodelyLogger.LogError($"[ReadConsole] Failed to clear console: {e}");
                return Response.Error($"Failed to clear console: {e.Message}");
            }
        }

        // Errors for the editor state's console.lastErrors: the newest ones, each message
        // shortened, so the state reply stays bounded however many errors the console holds.
        internal static object[] ExtractErrorsFromList(System.Collections.IList list)
        {
            var errors = new List<object>();

            if (list == null) return errors.ToArray();

            foreach (var entry in list)
            {
                if (entry is JObject json)
                {
                    string jsonType = json["type"]?.ToString();
                    if (IsErrorSeverity(jsonType))
                        errors.Add(new
                        {
                            message = ShortenStateMessage(json["message"]?.ToString()),
                            file = json["file"]?.ToString(),
                            line = json["line"]?.ToObject<int?>()
                        });
                    continue;
                }

                var entryType = entry?.GetType();
                if (entryType == null) continue;

                var typeProp = entryType.GetProperty("type");
                var typeValue = typeProp?.GetValue(entry)?.ToString();
                if (IsErrorSeverity(typeValue))
                {
                    var messageProp = entryType.GetProperty("message");
                    var fileProp = entryType.GetProperty("file");
                    var lineProp = entryType.GetProperty("line");

                    errors.Add(new
                    {
                        message = ShortenStateMessage(messageProp?.GetValue(entry)?.ToString()),
                        file = fileProp?.GetValue(entry)?.ToString(),
                        line = lineProp?.GetValue(entry)
                    });
                }
            }

            return TakeNewest(errors, StateComposer.MaxLastConsoleErrors).ToArray();
        }

        // Cuts on a character boundary so a surrogate pair is never split.
        private static string ShortenStateMessage(string message)
        {
            if (message == null || message.Length <= MaxStateErrorMessageChars) return message;
            int cut = MaxStateErrorMessageChars;
            if (char.IsHighSurrogate(message[cut - 1])) cut--;
            return message.Substring(0, cut) + "...";
        }

        private static object GetConsoleEntries(
            List<string> types,
            int count,
            string filterText,
            string format,
            bool includeStacktrace,
            bool collapse
        )
        {
            return GetConsoleEntriesFromIndex(
                0,
                types,
                count,
                filterText,
                format,
                includeStacktrace,
                collapse
            );
        }

        /// <summary>
        /// Gets console entries starting from a specific index. Entries are always read
        /// individually (the Console's Collapse flag is switched off for the read and restored
        /// afterwards) and, when <paramref name="collapse"/> is set, merged here, so the
        /// response shape never depends on the user's Console view.
        /// </summary>
        private static object GetConsoleEntriesFromIndex(
            int startIndex,
            List<string> types,
            int count,
            string filterText,
            string format,
            bool includeStacktrace,
            bool collapse
        )
        {
            var entries = new JArray();

            SafeEndGettingEntries();
            using (BeginConsoleUiBypass())
            {
                try
                {
                    object started = _startGettingEntriesMethod.Invoke(null, null);
                    int totalEntries = started is int n ? n : (int)_getCountMethod.Invoke(null, null);

                    Type logEntryType = typeof(EditorApplication).Assembly.GetType(
                        "UnityEditor.LogEntry"
                    );
                    if (logEntryType == null)
                        throw new Exception(
                            "Could not find internal type UnityEditor.LogEntry during GetConsoleEntries."
                        );
                    object logEntryInstance = Activator.CreateInstance(logEntryType);

                    if (startIndex < 0) startIndex = 0;
                    if (startIndex > totalEntries) startIndex = totalEntries;

                    for (int i = startIndex; i < totalEntries; i++)
                    {
                        object[] getArgs = { i, logEntryInstance };
                        if (_getEntryMethod.Invoke(null, getArgs) is bool ok && !ok)
                            continue;
                        logEntryInstance = getArgs[1];

                        int mode = (int)_modeField.GetValue(logEntryInstance);
                        string message = (string)_messageField.GetValue(logEntryInstance);
                        string file = (string)_fileField.GetValue(logEntryInstance);
                        int line = (int)_lineField.GetValue(logEntryInstance);

                        if (string.IsNullOrEmpty(message))
                            continue;

                        LogType unityType = ClassifyEntry(mode, message);

                        bool want;
                        if (unityType == LogType.Exception)
                            want = types.Contains("error") || types.Contains("exception");
                        else if (unityType == LogType.Assert)
                            want = types.Contains("error") || types.Contains("assert");
                        else
                            want = types.Contains(unityType.ToString().ToLowerInvariant());

                        if (!want) continue;

                        if (
                            !string.IsNullOrEmpty(filterText)
                            && message.IndexOf(filterText, StringComparison.OrdinalIgnoreCase) < 0
                        )
                            continue;

                        // LogEntry.message embeds the callstack in the text itself, so the
                        // stack must always be split off. It is kept here even when the caller
                        // did not ask for it, because it is part of the merge key; includeStacktrace
                        // only decides whether it is returned.
                        // IMPORTANT: the message body may itself be multi-line — take every
                        // line before the stack start, not only the first line.
                        SplitMessageAndStack(message, out string messageOnly, out string embeddedStack);
                        entries.Add(new JObject
                        {
                            ["type"] = unityType.ToString(),
                            ["message"] = messageOnly,
                            ["file"] = file,
                            ["line"] = line,
                            ["stackTrace"] = embeddedStack,
                        });
                    }
                }
                catch (Exception e)
                {
                    CodelyLogger.LogError($"[ReadConsole] Error while retrieving log entries: {e}");
                    SafeEndGettingEntries();
                    return Response.Error($"Error retrieving log entries: {e.Message}");
                }
                finally
                {
                    SafeEndGettingEntries();
                }
            }

            JArray grouped = collapse ? MergeIdenticalEntries(entries) : entries;
            // Keep the composed editor state's console section fresh on every read.
            StateComposer.UpdateConsoleState(grouped.Count, ExtractErrorsFromList(grouped));
            return BuildGetResponse(grouped, count, format, includeStacktrace, collapse);
        }

        private static JObject BuildGetResponse(
            JArray grouped, int count, string format, bool includeStacktrace, bool collapse
        )
        {
            var formattedEntries = new List<object>(grouped.Count);
            foreach (JObject entry in grouped)
                formattedEntries.Add(FormatEntry(entry, format, includeStacktrace, collapse));

            int totalCount = formattedEntries.Count;
            int returnLimit = Math.Min(Math.Max(count, 0), MaxConsoleEntries);
            string unit = collapse ? "log groups" : "entries";
            bool truncated = totalCount > returnLimit;
            var returnedEntries = truncated ? TakeNewest(formattedEntries, returnLimit) : formattedEntries;
            string message = collapse
                ? $"Retrieved {returnedEntries.Count} log groups (identical entries merged)."
                : $"Retrieved {returnedEntries.Count} log entries.";
            var response = JObject.FromObject(Response.Success(message, returnedEntries));

            if (truncated)
            {
                string tempFilePath = WriteFullLogToTempFile(formattedEntries);
                message = $"Console has {totalCount} {unit}, showing the latest {returnLimit} of {totalCount}; " +
                          $"{totalCount - returnLimit} older {unit} omitted.";
                response["truncated"] = true;
                response["totalCount"] = totalCount;
                response["returnedCount"] = returnedEntries.Count;
                response["fullLogFile"] = tempFilePath;
                if (tempFilePath != null)
                {
                    message += " Full log saved to temp file.";
                    response["hint"] = $"To read the complete log, use the file reading tool on: {tempFilePath}";
                }
            }

            if (format == "plain" || !includeStacktrace)
            {
                var snapshotEntries = TakeNewest(grouped, returnLimit).Cast<JObject>();
                if (snapshotEntries.Any(entry => !string.IsNullOrWhiteSpace((string)entry["stackTrace"])))
                {
                    string snapshotPath = WriteStackSnapshot(snapshotEntries, collapse);
                    if (snapshotPath != null)
                    {
                        response["stackTraceFile"] = snapshotPath;
                        message += " Stack traces omitted. If needed, read stackTraceFile for the captured stacks.";
                    }
                    else
                    {
                        message += " Stack traces omitted. Use format=detailed and includeStacktrace=true to request them from the Console.";
                    }
                }
            }

            response["message"] = message;
            return response;
        }

        private static string WriteStackSnapshot(IEnumerable<JObject> entries, bool collapse)
        {
            // Keep individual frames on separate lines so line-based file reads can recover
            // stacks larger than the reader's per-line limit.
            var snapshot = new JArray();
            foreach (var entry in entries)
            {
                var detailed = (JObject)FormatEntry(entry, "detailed", includeStacktrace: true, collapse: collapse);
                string stack = (string)detailed["stackTrace"];
                if (stack != null)
                    detailed["stackTrace"] = new JArray(stack.Split('\n'));
                snapshot.Add(detailed);
            }

            string json = snapshot.ToString(Formatting.Indented);
            if (Encoding.UTF8.GetByteCount(json) > MaxStackSnapshotBytes)
                return null;

            string pendingPath = null;
            try
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                string hash;
                using (var sha256 = SHA256.Create())
                    hash = BitConverter.ToString(sha256.ComputeHash(bytes)).Replace("-", "");

                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "CodelyConsoleSnapshots"));
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "console_" + hash + ".json");
                if (File.Exists(path))
                {
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                    return path;
                }

                var oldest = new DirectoryInfo(directory).GetFiles("console_*.json")
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .Skip(MaxStackSnapshots - 1);
                foreach (var file in oldest)
                    file.Delete();

                pendingPath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllBytes(pendingPath, bytes);
                File.Move(pendingPath, path);
                pendingPath = null;
                return path;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            finally
            {
                if (pendingPath != null)
                {
                    try { File.Delete(pendingPath); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        // Plain entries are message strings, annotated "[xN] " only when a merged group holds
        // more than one occurrence. Detailed entries carry count whenever grouping was applied.
        private static object FormatEntry(JObject entry, string format, bool includeStacktrace, bool collapse)
        {
            int occurrences = entry["count"]?.ToObject<int?>() ?? 1;
            string message = entry["message"]?.ToString();
            if (format == "plain")
                return collapse && occurrences > 1 ? $"[x{occurrences}] {message}" : message;

            var detailed = new JObject
            {
                ["type"] = entry["type"],
                ["message"] = message,
                ["file"] = entry["file"],
                ["line"] = entry["line"],
                ["stackTrace"] = includeStacktrace ? entry["stackTrace"] : JValue.CreateNull(),
            };
            if (collapse)
                detailed["count"] = occurrences;
            return detailed;
        }

        private sealed class ConsoleUiBypassRestore : IDisposable
        {
            private readonly int _savedFlags;
            private readonly string _savedFilter;

            public ConsoleUiBypassRestore(int savedFlags, string savedFilter)
            {
                _savedFlags = savedFlags;
                _savedFilter = savedFilter;
            }

            public void Dispose()
            {
                SafeEndGettingEntries();
                if (_setFilteringTextMethod != null)
                {
                    try { _setFilteringTextMethod.Invoke(null, new object[] { _savedFilter ?? string.Empty }); }
                    catch { /* ignore */ }
                }
                if (_consoleFlagsProperty != null)
                {
                    try { _consoleFlagsProperty.SetValue(null, _savedFlags, null); }
                    catch (Exception e)
                    {
                        CodelyLogger.LogError($"[ReadConsole] Failed to restore consoleFlags: {e.Message}");
                    }
                }
            }
        }

        private static int ReadConsoleFlags()
        {
            if (_consoleFlagsProperty == null) return 0;
            return (int)_consoleFlagsProperty.GetValue(null, null);
        }

        private static bool? ReadCollapseState()
        {
            if (_consoleFlagsProperty == null) return null;
            try
            {
                return (ReadConsoleFlags() & ConsoleFlagCollapse) != 0;
            }
            catch
            {
                return null;
            }
        }

        private static bool SetCollapseState(bool collapse)
        {
            if (_setConsoleFlagMethod == null || _consoleFlagsProperty == null)
                throw new InvalidOperationException(
                    "Console collapse is unavailable because the required UnityEditor.LogEntries APIs could not be reflected."
                );

            SafeEndGettingEntries();
            _setConsoleFlagMethod.Invoke(null, new object[] { ConsoleFlagCollapse, collapse });
            bool? effective = ReadCollapseState();
            if (!effective.HasValue)
                throw new InvalidOperationException("Failed to read Console collapse state after setting it.");
            return effective.Value;
        }

        private static JObject AddCollapseStatus(object response, bool? collapse)
        {
            JObject result = response as JObject ?? JObject.FromObject(response);
            result["collapse"] = collapse.HasValue
                ? JToken.FromObject(collapse.Value)
                : JValue.CreateNull();
            return result;
        }

        private static ConsoleUiBypassRestore BeginConsoleUiBypass()
        {
            int savedFlags = ReadConsoleFlags();
            string savedFilter = _getFilteringTextMethod?.Invoke(null, null) as string;
            var restore = new ConsoleUiBypassRestore(savedFlags, savedFilter);
            if (_setConsoleFlagMethod == null)
                return restore;

            try
            {
                SafeEndGettingEntries();
                _setConsoleFlagMethod.Invoke(null, new object[] { ConsoleFlagLogLevelLog, true });
                _setConsoleFlagMethod.Invoke(null, new object[] { ConsoleFlagLogLevelWarning, true });
                _setConsoleFlagMethod.Invoke(null, new object[] { ConsoleFlagLogLevelError, true });
                // Read every entry individually; get groups them itself when asked to.
                _setConsoleFlagMethod.Invoke(null, new object[] { ConsoleFlagCollapse, false });
                if (_setFilteringTextMethod != null)
                    _setFilteringTextMethod.Invoke(null, new object[] { string.Empty });

                return restore;
            }
            catch
            {
                restore.Dispose();
                throw;
            }
        }

        private static void SafeEndGettingEntries()
        {
            if (_endGettingEntriesMethod == null) return;
            try { _endGettingEntriesMethod.Invoke(null, null); }
            catch { /* ignore */ }
        }

        // --- Internal Helpers ---

        // LogEntry.mode bits, as UnityEditor.ConsoleWindow.Mode and the native LogMessageFlags
        // define them; ConsoleClassificationTests pins them against the running editor so a
        // version that moves a bit fails a test instead of silently misreporting severities.
        // Only the bits that decide severity are listed.
        private const int ModeBitError = 1 << 0;
        private const int ModeBitAssert = 1 << 1;
        private const int ModeBitLog = 1 << 2;
        private const int ModeBitFatal = 1 << 4;
        private const int ModeBitAssetImportError = 1 << 6;
        private const int ModeBitAssetImportWarning = 1 << 7;
        private const int ModeBitScriptingError = 1 << 8;
        private const int ModeBitScriptingWarning = 1 << 9;
        private const int ModeBitScriptingLog = 1 << 10;
        private const int ModeBitScriptCompileError = 1 << 11;
        private const int ModeBitScriptCompileWarning = 1 << 12;
        private const int ModeBitScriptingException = 1 << 17;
        private const int ModeBitGraphCompileError = 1 << 20;
        private const int ModeBitScriptingAssertion = 1 << 21;

        // The masks the Console window itself uses to pick a row's error / warning / log style
        // (ConsoleWindow.GetStyleForErrorMode; its icon mask is the same minus
        // ScriptingException). Bit 22 is deliberately absent: ConsoleWindow.Mode calls it
        // VisualScriptingError, but the native flags reuse it for "stack trace is
        // post-processed", which ordinary logs carry, and Unity's own masks leave it out too.
        private const int ErrorSeverityMask =
            ModeBitError | ModeBitAssert | ModeBitFatal | ModeBitAssetImportError | ModeBitScriptingError
            | ModeBitScriptCompileError | ModeBitScriptingException | ModeBitGraphCompileError
            | ModeBitScriptingAssertion;
        private const int WarningSeverityMask =
            ModeBitAssetImportWarning | ModeBitScriptingWarning | ModeBitScriptCompileWarning;
        private const int LogSeverityMask = ModeBitLog | ModeBitScriptingLog;

        /// <summary>
        /// The severity of one console entry, decided the way Unity's Console decides it so the
        /// listing agrees with the window and with the native per-type counts reported next to
        /// it. The mode bits are authoritative: error bits outrank warning bits, which outrank
        /// log bits. The message text is consulted only to tell an exception or assertion apart
        /// within an error, and to classify an entry that carries no severity bit at all; it can
        /// never move an entry Unity shows as a warning or log into the errors, because message
        /// text such as an asset path or a quoted type name routinely contains "error" or
        /// "Exception".
        /// </summary>
        internal static LogType ClassifyEntry(int mode, string message)
        {
            if ((mode & ErrorSeverityMask) != 0)
            {
                if ((mode & ModeBitScriptingException) != 0) return LogType.Exception;
                if ((mode & (ModeBitAssert | ModeBitScriptingAssertion)) != 0) return LogType.Assert;
                LogType inferred = InferTypeFromMessage(message);
                return inferred == LogType.Exception || inferred == LogType.Assert ? inferred : LogType.Error;
            }
            if ((mode & WarningSeverityMask) != 0) return LogType.Warning;
            if ((mode & LogSeverityMask) != 0) return LogType.Log;
            return InferTypeFromMessage(message);
        }

        /// <summary>
        /// Classifies severity from message/stacktrace content. Used only to refine an error and
        /// for entries whose mode carries no severity bit.
        /// </summary>
        private static LogType InferTypeFromMessage(string fullMessage)
        {
            if (string.IsNullOrEmpty(fullMessage)) return LogType.Log;

            // Fast path: look for explicit Debug API names in the appended stack trace
            // e.g., "UnityEngine.Debug:LogError (object)" or "LogWarning"
            if (fullMessage.IndexOf("LogError", StringComparison.OrdinalIgnoreCase) >= 0)
                return LogType.Error;
            if (fullMessage.IndexOf("LogWarning", StringComparison.OrdinalIgnoreCase) >= 0)
                return LogType.Warning;

            // Compiler diagnostics (C#): "warning CSxxxx" / "error CSxxxx"
            if (fullMessage.IndexOf(" warning CS", StringComparison.OrdinalIgnoreCase) >= 0
                || fullMessage.IndexOf(": warning CS", StringComparison.OrdinalIgnoreCase) >= 0)
                return LogType.Warning;
            if (fullMessage.IndexOf(" error CS", StringComparison.OrdinalIgnoreCase) >= 0
                || fullMessage.IndexOf(": error CS", StringComparison.OrdinalIgnoreCase) >= 0)
                return LogType.Error;

            // Exceptions (avoid misclassifying compiler diagnostics)
            if (fullMessage.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0)
                return LogType.Exception;

            // Unity assertions
            if (fullMessage.IndexOf("Assertion", StringComparison.OrdinalIgnoreCase) >= 0)
                return LogType.Assert;

            return LogType.Log;
        }

        /// <summary>
        /// Applies the "one level lower" remapping for filtering, like the old version.
        /// This ensures compatibility with the filtering logic that expects remapped types.
        /// </summary>
        private static LogType GetRemappedTypeForFiltering(LogType unityType)
        {
            switch (unityType)
            {
                case LogType.Error:
                    return LogType.Warning; // Error becomes Warning
                case LogType.Warning:
                    return LogType.Log; // Warning becomes Log
                case LogType.Assert:
                    return LogType.Assert; // Assert remains Assert
                case LogType.Log:
                    return LogType.Log; // Log remains Log
                case LogType.Exception:
                    return LogType.Warning; // Exception becomes Warning
                default:
                    return LogType.Log; // Default fallback
            }
        }

        private static string WriteFullLogToTempFile(List<object> entries)
        {
            try
            {
                string tempDir = Path.Combine(Application.dataPath, "..", "Temp");
                Directory.CreateDirectory(tempDir);
                string fileName = $"unity_console_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N").Substring(0, 8)}.json";
                string filePath = Path.GetFullPath(Path.Combine(tempDir, fileName));

                var jArray = new JArray();
                foreach (var entry in entries)
                {
                    if (entry is string s)
                    {
                        jArray.Add(s);
                    }
                    else
                    {
                        jArray.Add(JObject.FromObject(entry));
                    }
                }

                File.WriteAllText(filePath, jArray.ToString(Codely.Newtonsoft.Json.Formatting.Indented), System.Text.Encoding.UTF8);
                return filePath;
            }
            catch (Exception e)
            {
                CodelyLogger.LogError($"[ReadConsole] Failed to write full log to temp file: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Splits a Unity LogEntry.message into the log body (which may itself be multi-line)
        /// and the appended callstack. Previously only the first line was kept as the message,
        /// which truncated multi-line log bodies whenever a stack was present.
        /// </summary>
        internal static void SplitMessageAndStack(
            string fullMessage,
            out string messageBody,
            out string stackTrace
        )
        {
            messageBody = fullMessage ?? "";
            stackTrace = null;
            if (string.IsNullOrEmpty(fullMessage))
                return;

            string[] lines = fullMessage.Split(
                new[] { '\r', '\n' },
                StringSplitOptions.None
            );

            // Drop trailing empty lines from the split, but keep internal blank lines in the body.
            int lastNonEmpty = lines.Length - 1;
            while (lastNonEmpty >= 0 && string.IsNullOrEmpty(lines[lastNonEmpty]))
                lastNonEmpty--;
            if (lastNonEmpty < 0)
            {
                messageBody = "";
                return;
            }

            int stackStartIndex = -1;
            for (int i = 1; i <= lastNonEmpty; ++i)
            {
                string trimmedLine = lines[i].TrimStart();
                if (
                    trimmedLine.StartsWith("at ")
                    || trimmedLine.StartsWith("UnityEngine.")
                    || trimmedLine.StartsWith("UnityEditor.")
                    || trimmedLine.Contains("(at ")
                    || (
                        trimmedLine.Length > 0
                        && char.IsUpper(trimmedLine[0])
                        && trimmedLine.Contains(".")
                    )
                )
                {
                    stackStartIndex = i;
                    break;
                }
            }

            if (stackStartIndex > 0)
            {
                messageBody = string.Join(
                    "\n",
                    lines,
                    0,
                    stackStartIndex
                ).TrimEnd('\r', '\n');
                stackTrace = string.Join(
                    "\n",
                    lines,
                    stackStartIndex,
                    lastNonEmpty - stackStartIndex + 1
                );
            }
            else
            {
                messageBody = string.Join("\n", lines, 0, lastNonEmpty + 1);
            }
        }

        /// <summary>
        /// Attempts to extract the stack trace part from a log message.
        /// Prefer <see cref="SplitMessageAndStack"/> when you also need the message body.
        /// </summary>
        private static string ExtractStackTrace(string fullMessage)
        {
            SplitMessageAndStack(fullMessage, out _, out string stackTrace);
            return stackTrace;
        }

        /* LogEntry.mode bits (UnityEditor.ConsoleWindow.Mode / native LogMessageFlags).
           There is no plain "warning" bit: warnings are always one of the three *Warning bits.

           kError = 1 << 0                kScriptCompileError = 1 << 11
           kAssert = 1 << 1               kScriptCompileWarning = 1 << 12
           kLog = 1 << 2                  kStickyLog = 1 << 13
           kFatal = 1 << 4                kMayIgnoreLineNumber = 1 << 14
           kDontPreprocessCondition = 1 << 5   kReportBug = 1 << 15
           kAssetImportError = 1 << 6     kDisplayPreviousErrorInStatusBar = 1 << 16
           kAssetImportWarning = 1 << 7   kScriptingException = 1 << 17
           kScriptingError = 1 << 8       kDontExtractStacktrace = 1 << 18
           kScriptingWarning = 1 << 9     kShouldClearOnPlay = 1 << 19
           kScriptingLog = 1 << 10        kGraphCompileError = 1 << 20
                                          kScriptingAssertion = 1 << 21
                                          1 << 22: VisualScriptingError in ConsoleWindow.Mode,
                                                   kStacktraceIsPostprocessed natively
                                          kIsCalledFromManaged = 1 << 23

           Debug.* calls from editor code also carry kIsCalledFromManaged | kDontExtractStacktrace
           | kMayIgnoreLineNumber, so modifier bits must never be read as severities.
        */
    }
}

