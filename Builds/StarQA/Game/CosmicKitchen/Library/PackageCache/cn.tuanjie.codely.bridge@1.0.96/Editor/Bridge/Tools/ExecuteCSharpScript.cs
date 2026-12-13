using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codely.Newtonsoft.Json.Linq;
using Codely.Microsoft.CodeAnalysis;
using Codely.Microsoft.CodeAnalysis.Emit;
using Codely.Microsoft.CodeAnalysis.CSharp;
using Codely.Microsoft.CodeAnalysis.CSharp.Scripting;
using Codely.Microsoft.CodeAnalysis.CSharp.Syntax;
using Codely.Microsoft.CodeAnalysis.Scripting;
using UnityEngine;
using UnityEditor;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    public static class ExecuteCSharpScript
    {
        static readonly string s_ShadowCopyDir = Path.Combine(
            Application.temporaryCachePath,
            "CodelyScriptRefs"
        );

        static readonly string[] s_ShadowCopyAssemblyNames =
        {
            "Assembly-CSharp",
            "Assembly-CSharp-Editor"
        };

        static readonly List<ScriptFixProvider> s_FixProviders = new List<ScriptFixProvider>
        {
            new FixMissingImports(),
            new FixMissingAssemblyReference(),
            new FixUnqualifiedUnityStaticMethod(),
            new FixMissingParenthesis(),
            new FixMissingBrace(),
            new FixMissingSquareBracket(),
            new FixMissingSemicolon(),
            new FixAmbiguousReference()
        };

        const int k_MaxFixIterations = 50;
        const string k_TextMeshProUGUIKeyword = "TextMeshProUGUI";

        // The 11th item is only used to detect "there's more" — it is never itself displayed.
        const int k_MaxCollectionPreviewItems = 11;
        const int k_MaxCollectionPreviewChars = 2000;
        const int k_MaxResultChars = 8000;
        const int k_MaxPreviewDepth = 4;
        const int k_MaxPreviewNodes = 100;

        // Console output captured while a script runs. A looping script emits logs faster than
        // any client can read them, and timeoutSeconds == 0 gives the job no deadline at all, so
        // keeping every entry grew the editor's managed heap without bound for the lifetime of
        // the job. Capture stops at this count and reports the rest as omitted.
        internal const int MaxCapturedLogs = 2000;

        /// <summary>
        /// Hard cap for script execution deadlines (seconds).
        /// Callers may opt into no deadline with an explicit <c>timeoutSeconds: 0</c>.
        /// </summary>
        public const int MaxAsyncTimeoutSeconds = 3600;

        // Split Edit Mode/Play Mode commands keep the native request on an outer StepJob. Any inner
        // Task/coroutine must therefore run detached on request 0 and be collected by that outer
        // job. These fields are request-scoped on the editor main thread and are restored before
        // HandleCommandForOrchestration returns.
        static bool m_OrchestrationDelivery;
        static string m_OrchestrationCommandName;
        // Job id of the outer StepJob, recorded on the inner job so manage_job reports the pair
        // as one job (the inner outcome is the outer job's to forward).
        static string m_OrchestrationParentJobId;

        internal static string DisplayCommandName =>
            !string.IsNullOrEmpty(m_OrchestrationCommandName)
                ? m_OrchestrationCommandName
                : (string.IsNullOrEmpty(CommandContext.CommandType)
                    ? "execute_csharp_script"
                    : CommandContext.CommandType);

        internal static object HandleCommandForOrchestration(JObject @params, string commandName)
            => HandleCommandForOrchestration(@params, commandName, parentJobId: null);

        internal static object HandleCommandForOrchestration(
            JObject @params, string commandName, string parentJobId)
        {
            bool previousDelivery = m_OrchestrationDelivery;
            string previousName = m_OrchestrationCommandName;
            string previousParent = m_OrchestrationParentJobId;
            m_OrchestrationDelivery = true;
            m_OrchestrationCommandName = commandName;
            m_OrchestrationParentJobId = parentJobId;
            try
            {
                return HandleCommand(@params);
            }
            finally
            {
                m_OrchestrationDelivery = previousDelivery;
                m_OrchestrationCommandName = previousName;
                m_OrchestrationParentJobId = previousParent;
            }
        }

        static JobContext CreateTaskJob()
            => WithParent(AsyncTaskRunner.CreateJob(
                m_OrchestrationDelivery ? 0 : CommandContext.RequestId,
                DisplayCommandName,
                detached: m_OrchestrationDelivery));

        static JobContext CreateCoroutineJob()
            => WithParent(CoroutineRunner.CreateJob(
                m_OrchestrationDelivery ? 0 : CommandContext.RequestId,
                DisplayCommandName,
                detached: m_OrchestrationDelivery));

        static JobContext WithParent(JobContext ctx)
        {
            if (m_OrchestrationDelivery)
                ctx.ParentJobId = m_OrchestrationParentJobId;
            return ctx;
        }

        /// <summary>
        /// Resolve the execution budget for this script request.
        /// Omitted / invalid → <see cref="JobRunnerBase.DefaultTimeoutSeconds"/> (300).
        /// Explicit 0 → no deadline (opt-in infinite). Positive values are capped at
        /// <see cref="MaxAsyncTimeoutSeconds"/>.
        /// </summary>
        internal static int ResolveTimeoutSeconds(JObject @params)
        {
            var token = @params?["timeoutSeconds"];
            if (token == null || token.Type == Codely.Newtonsoft.Json.Linq.JTokenType.Null)
                return JobRunnerBase.DefaultTimeoutSeconds;

            int? requested = token.ToObject<int?>();
            if (requested == null)
                return JobRunnerBase.DefaultTimeoutSeconds;

            if (requested.Value == 0)
                return 0; // explicit opt-in: never time out

            if (requested.Value < 0)
                return JobRunnerBase.DefaultTimeoutSeconds;

            return requested.Value > MaxAsyncTimeoutSeconds
                ? MaxAsyncTimeoutSeconds
                : requested.Value;
        }

        public static object HandleCommand(JObject @params)
        {
            int timeoutSeconds = ResolveTimeoutSeconds(@params);

            string script = @params["script"]?.ToString();
            string scriptPath = @params["script_path"]?.ToString();
            string description =
                (@params["summary"] ?? @params["description"])?.ToString();

            // At least one of script or script_path must be provided
            if (string.IsNullOrEmpty(script) && string.IsNullOrEmpty(scriptPath))
                return Response.Error("'script' parameter is required.");

            // Enforce the caller's declared execution mode against Unity's actual play state.
            // 'play' requires play mode, 'editor' requires edit mode; omitted means either is fine.
            string executionMode = @params["execution_mode"]?.ToString();
            if (!string.IsNullOrEmpty(executionMode))
            {
                bool isPlaying = UnityEditor.EditorApplication.isPlaying;
                // These branches refuse execution: the script never runs, so they
                // must return an error rather than a misleading success response.
                switch (executionMode)
                {
                    case "play":
                        if (!isPlaying)
                            return Response.Error(
                                "execution_mode is 'play' but Unity is not in play mode. " +
                                "Enter play mode before running this script.");
                        break;
                    case "editor":
                        if (isPlaying)
                            return Response.Error(
                                "execution_mode is 'editor' but Unity is in play mode. " +
                                "Exit play mode before running this script.");
                        break;
                    default:
                        return Response.Error(
                            $"Invalid execution_mode '{executionMode}'. Expected 'play', 'editor', or omitted.");
                }
            }

            JObject recordGameView = @params["record_game_view"] as JObject;
            if (@params["record_game_view"] != null && recordGameView == null)
                return Response.Error("'record_game_view' must be an object.");
            if (recordGameView != null &&
                !ManageScreenshot.CanAttachExecuteCSharpGameViewRecording() &&
                ManageScreenshot.TryGetActiveGameViewMp4RecordingConflict(out object recordingConflict))
                return recordingConflict;
            if (recordGameView == null && ManageScreenshot.HasGameViewMp4Recording)
            {
                if (!ManageScreenshot.HasSplitGameViewMp4Recording)
                    return Response.Error(
                        $"Another {DisplayCommandName} command owns the active Game View MP4 recording. " +
                        "Wait for that command to finish and collect its recording automatically.");

                return Response.Error(
                    $"{DisplayCommandName} cannot run inside a separately started Game View MP4 recording. " +
                    "The split start-recording -> execute-script -> finish-recording workflow can miss " +
                    "short-lived effects because compilation and tool-call latency consume the recording window. " +
                    "Collect the current recording with finish_game_view_recording and its recording_id without " +
                    "triggering the effect, then retry this one-shot script with record_game_view so recording " +
                    "starts after compilation and immediately before user code executes.");
            }
            if (recordGameView != null && !EditorApplication.isPlaying)
                return Response.Error("'record_game_view' requires Unity to already be in Play Mode.");

            if (!string.IsNullOrEmpty(description))
                CodelyLogger.Log($"[ExecuteCSharpScript] Description: {description}");

            // If script_path is provided (legacy support), read the file content
            if (!string.IsNullOrEmpty(scriptPath))
            {
                try
                {
                    if (!File.Exists(scriptPath))
                    {
                        // A U+FFFD in the path means the bytes were already decoded as UTF-8 with
                        // replacement at the TCP layer — the client sent a non-UTF-8 path and the
                        // original bytes are unrecoverable here. Diagnose it instead of a vague 404.
                        if (scriptPath.IndexOf((char)0xFFFD) >= 0)
                            return Response.Error(
                                $"Script file not found, and the path contains replacement characters (U+FFFD): '{scriptPath}'. " +
                                "The path was likely sent in a non-UTF-8 encoding (JSON must be UTF-8). " +
                                "Fix the client to send the path as UTF-8 — the original path cannot be recovered on this side.");
                        return Response.Error($"Script file not found: {scriptPath}");
                    }

                    script = ReadScriptFileSmart(scriptPath);
                    CodelyLogger.Log($"[ExecuteCSharpScript] Loaded script from file: {scriptPath} ({script.Length} chars)");

                    if (string.IsNullOrWhiteSpace(script))
                        return Response.Error($"Script file is empty: {scriptPath}");
                }
                catch (IOException ioEx)
                {
                    return Response.Error($"Failed to read script file: {ioEx.Message}");
                }
                catch (UnauthorizedAccessException uaEx)
                {
                    return Response.Error($"Access denied to script file: {uaEx.Message}");
                }
            }
            // Auto-detect if script parameter is a file path
            // Heuristic: single line, ends with .cs, and file exists
            else if (!string.IsNullOrEmpty(script))
            {
                var trimmedScript = script.Trim();
                bool looksLikePath = !trimmedScript.Contains("\n") &&
                                     trimmedScript.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

                if (looksLikePath && File.Exists(trimmedScript))
                {
                    try
                    {
                        script = ReadScriptFileSmart(trimmedScript);
                        CodelyLogger.Log($"[ExecuteCSharpScript] Auto-detected and loaded script from path: {trimmedScript} ({script.Length} chars)");

                        if (string.IsNullOrWhiteSpace(script))
                            return Response.Error($"Script file is empty: {trimmedScript}");
                    }
                    catch (IOException ioEx)
                    {
                        return Response.Error($"Failed to read script file: {ioEx.Message}");
                    }
                    catch (UnauthorizedAccessException uaEx)
                    {
                        return Response.Error($"Access denied to script file: {uaEx.Message}");
                    }
                }
            }

            ScheduleTmpEssentialsImportIfNeeded(script);

            // Every script command, exec_runtime_script included, captures logs when the
            // parameter is omitted. Older Codely CLI releases omit capture_logs and tell the model
            // that logs are captured by default, so a different fallback here would silently drop
            // the output those clients promise. Current clients always send the flag explicitly,
            // so this fallback only matters for callers that leave it out.
            bool captureLogs = @params["capture_logs"]?.ToObject<bool?>() ?? true;
            string[] imports = @params["imports"]?.ToObject<string[]>() ?? new[]
            {
                "System",
                "System.Linq",
                "System.Collections.Generic",
                "UnityEngine",
                "UnityEditor",
                "UnityEditor.SceneManagement",
                "UnityEngine.SceneManagement"
            };

            // `imports` overrides rather than extends the default list, so a caller that supplies
            // its own would otherwise make `Repl` unresolvable. Add it unconditionally because
            // Repl.Id/Repl.ById are available to every one-shot script.
            if (Array.IndexOf(imports, typeof(Repl).Namespace) < 0)
                imports = imports.Concat(new[] { typeof(Repl).Namespace }).ToArray();

            return HandleOneShotExecution(
                script, imports, captureLogs, recordGameView, timeoutSeconds, description);
        }

        static object HandleOneShotExecution(
            string script, string[] imports, bool captureLogs, JObject recordGameView, int timeoutSeconds,
            string summary)
        {
            try
            {
                CodelyLogger.Log($"[ExecuteCSharpScript] Executing script ({script.Length} chars, {imports.Length} imports)");

                // Returns a fully-built response for the synchronous case (a value, or the script's
                // OWN runtime failure, both with captured logs), or a JobContext for the async case
                // (a runner job was scheduled and will enqueue the response when it finishes). Log
                // capture is owned by ExecuteFromCompilation, scoped tightly around the invoke. The
                // stopwatch threads through the same async paths (ScheduleTask/ScheduleCoroutine) so
                // elapsed_ms reflects real completion time even when the script finishes on a later
                // frame, not just the time to schedule it.
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                var result = ExecuteScriptInternal(
                    script, imports, captureLogs, stopwatch, recordGameView, timeoutSeconds, summary);

                if (result is JobContext ctx)
                    return ctx;

                CodelyLogger.Log($"[ExecuteCSharpScript] Response: {Codely.Newtonsoft.Json.JsonConvert.SerializeObject(result)}");
                return result;
            }
            catch (BlockingCallException bce)
            {
                // Rejection happens before this call starts recording. Do not discard
                // another agent's active Game View MP4 session.
                CodelyLogger.LogWarning($"[ExecuteCSharpScript] Rejected script: {bce.Message}");
                SaveScriptSnapshot(script, "rejected: blocking call");
                return Response.Error(bce.Message);
            }
            catch (NoTopLevelStatementsException ne)
            {
                CodelyLogger.LogWarning($"[ExecuteCSharpScript] Rejected script: {ne.Message}");
                SaveScriptSnapshot(script, "rejected: no top-level statements");
                return Response.Error(ne.Message);
            }
            catch (ScriptCompilationException e)
            {
                // The caller gets the diagnostic in its reply. Publishing it to the
                // project Console would make a temporary script look like a project error.
                // A compile error is a normal failure of the feature, and it returns through
                // this catch rather than the generic one below, so the snapshot has to be
                // written here as well.
                SaveScriptSnapshot(script, "compilation failed");
                return BuildScriptFailureResponse(e, null);
            }
            catch (Exception e)
            {
                // Unexpected failure before the script ran — no captured logs to attach.
                var errorResponse = BuildScriptFailureResponse(e, null);
                CodelyLogger.LogError(
                    $"[ExecuteCSharpScript] Script execution failed: {e?.Message}\n{SafeGetStackTrace(e)}");
                SaveScriptSnapshot(script, "compilation or setup failed");
                CodelyLogger.Log($"[ExecuteCSharpScript] Error Response: {Codely.Newtonsoft.Json.JsonConvert.SerializeObject(errorResponse)}");
                return errorResponse;
            }
        }

        static string SafeTypeName(object value)
        {
            if (value == null)
                return null;
            try { return value.GetType().FullName; }
            catch { return null; }
        }

        // Reading Exception.StackTrace can itself throw on Mono/Unity: when the exception's call
        // stack passes through Roslyn's async scripting state machine (Script`1+<RunSubmissionsAsync>),
        // Mono's StackTrace.ConvertAsyncStateMachineMethod tries to decode custom attributes on a type
        // it cannot fully load and raises a TypeLoadException. Access it defensively so surfacing the
        // error never crashes the handler; fall back to the async-safe frame list when it does.
        static string SafeGetStackTrace(Exception e)
        {
            if (e == null)
                return string.Empty;

            try
            {
                return e.StackTrace ?? string.Empty;
            }
            catch (Exception traceEx)
            {
                CodelyLogger.LogWarning(
                    $"[ExecuteCSharpScript] Could not format exception stack trace ({traceEx.GetType().Name}): {traceEx.Message}");

                // Best-effort manual walk that avoids ToString()/attribute decoding on async frames.
                // needFileInfo:true resolves line numbers from the emitted PDB when available.
                try
                {
                    var trace = new System.Diagnostics.StackTrace(e, true);
                    var sb = new StringBuilder();
                    foreach (var frame in trace.GetFrames() ?? Array.Empty<System.Diagnostics.StackFrame>())
                    {
                        var method = frame.GetMethod();
                        if (method == null)
                            continue;
                        sb.Append($"  at {method.DeclaringType?.FullName}.{method.Name}");
                        var line = frame.GetFileLineNumber();
                        if (line > 0)
                            sb.Append($" (in {Path.GetFileName(frame.GetFileName())}:{line})");
                        sb.AppendLine();
                    }
                    return sb.Length > 0 ? sb.ToString() : "(stack trace unavailable)";
                }
                catch
                {
                    return "(stack trace unavailable)";
                }
            }
        }

        // Formats a script's return value for the response. Never throws: a user type's ToString()
        // (or even GetType()) can throw, and since the script's side effects already happened by
        // this point, letting that exception escape would report a successful execution as a
        // failure — the caller would then retry and double up on side effects (e.g. re-creating a
        // GameObject). Non-string IEnumerables get a bounded element-by-element preview instead of
        // the useless default `ToString()` (e.g. `System.Collections.Generic.List\`1[System.Int32]`).
        static string FormatResultValue(object result)
        {
            if (result == null)
                return null;

            try
            {
                return TruncateIfTooLong(FormatPreview(result, new PreviewContext(), 0), k_MaxResultChars);
            }
            catch (Exception)
            {
                // Formatting must not turn an already-executed script into a failed command.
                return TruncateIfTooLong(SafeToString(result), k_MaxResultChars);
            }
        }

        sealed class PreviewContext
        {
            public int RemainingNodes = k_MaxPreviewNodes;
            public int RemainingChars = k_MaxResultChars;
            public readonly HashSet<object> Parents = new HashSet<object>(new PreviewReferenceComparer());
        }

        sealed class PreviewReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object left, object right) => ReferenceEquals(left, right);
            public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
        }

        static string FormatPreview(object value, PreviewContext context, int depth)
        {
            if (context.RemainingNodes-- <= 0 || context.RemainingChars <= 0)
                return "... (preview limit)";
            if (value == null) return "null";

            var type = value.GetType();
            // Only compiler-generated anonymous properties are inspected. Unknown user
            // objects and Unity objects retain their summaries; never walk their getters.
            bool anonymous = Attribute.IsDefined(type, typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false)
                && type.Name.Contains("AnonymousType");
            bool pair = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>);
            bool enumerable = value is IEnumerable && !(value is string) && !(value is JToken);
            if (value is UnityEngine.Object || (!anonymous && !pair && !(value is DictionaryEntry) && !enumerable))
            {
                string text = SafeToString(value);
                // Root values are truncated once by FormatResultValue, preserving the
                // original length in its existing truncation notice.
                if (depth > 0) text = TruncateIfTooLong(text, context.RemainingChars);
                context.RemainingChars = Math.Max(0, context.RemainingChars - (text?.Length ?? 0));
                return text ?? "null";
            }
            if (context.Parents.Contains(value)) return "<cycle>";
            if (depth >= k_MaxPreviewDepth) return "<max depth>";

            context.Parents.Add(value);
            try
            {
                if (value is DictionaryEntry entry)
                    return "{ Key = " + FormatPreview(entry.Key, context, depth + 1)
                        + ", Value = " + FormatPreview(entry.Value, context, depth + 1) + " }";
                if (enumerable)
                    return FormatEnumerablePreview((IEnumerable)value, context, depth);

                var fields = new List<string>();
                var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
                foreach (var property in properties.Take(k_MaxCollectionPreviewItems - 1))
                {
                    if (context.RemainingNodes <= 0 || context.RemainingChars <= 0)
                    {
                        fields.Add("... (preview limit)");
                        break;
                    }
                    string text;
                    try { text = FormatPreview(property.GetValue(value), context, depth + 1); }
                    catch (Exception ex) { text = "<property threw " + ex.GetType().Name + ">"; }
                    fields.Add(property.Name + " = " + text);
                }
                if (properties.Length >= k_MaxCollectionPreviewItems) fields.Add("... (more)");
                return "{ " + string.Join(", ", fields) + " }";
            }
            finally { context.Parents.Remove(value); }
        }

        static string SafeToString(object value)
        {
            if (value == null)
                return null;

            string typeName = "?";
            try { typeName = value.GetType().FullName; }
            catch { /* keep placeholder */ }

            try
            {
                return value.ToString();
            }
            catch (Exception ex)
            {
                return $"<{typeName}> (ToString threw {ex.GetType().Name})";
            }
        }

        // Bounded preview: the enumerable can be lazy or infinite (an iterator doing
        // `while (true) yield return ...`), so "enumerate to the end to get a count" would itself
        // freeze the main thread. Only ICollection/arrays get an exact "+N more" (their Count/Length
        // is O(1) and needs no enumeration); anything else just says "more".
        static string FormatEnumerablePreview(IEnumerable enumerable, PreviewContext context, int depth)
        {
            IEnumerator enumerator;
            try
            {
                enumerator = enumerable.GetEnumerator();
            }
            catch (Exception ex)
            {
                return $"<enumeration threw {ex.GetType().Name} while getting enumerator>";
            }

            var items = new List<string>();
            Exception enumerationError = null;
            bool hasMore = false;
            bool budgetReached = false;

            try
            {
                while (true)
                {
                    if (context.RemainingNodes <= 0 || context.RemainingChars <= 0)
                    {
                        budgetReached = true;
                        break;
                    }
                    bool moved;
                    try
                    {
                        moved = enumerator.MoveNext();
                    }
                    catch (Exception ex)
                    {
                        enumerationError = ex;
                        break;
                    }

                    if (!moved)
                        break;

                    // Peek at one extra element, but do not format it or spend its budget.
                    if (items.Count == k_MaxCollectionPreviewItems - 1)
                    {
                        hasMore = true;
                        break;
                    }

                    object current;
                    try { current = enumerator.Current; }
                    catch (Exception ex)
                    {
                        context.RemainingNodes--;
                        items.Add($"<enumeration threw {ex.GetType().Name} reading Current>");
                        continue;
                    }

                    items.Add(FormatPreview(current, context, depth + 1));
                }
            }
            finally
            {
                try { (enumerator as IDisposable)?.Dispose(); }
                catch (Exception ex) { enumerationError = enumerationError ?? ex; }
            }

            var sb = new StringBuilder();
            sb.Append("[ ").Append(string.Join(", ", items));

            if (hasMore)
            {
                try
                {
                    if (enumerable is ICollection collection)
                        sb.Append($", ... (+{collection.Count - items.Count} more)");
                    else
                        sb.Append(", ... (more)");
                }
                catch { sb.Append(", ... (more)"); }
            }
            if (budgetReached) sb.Append(", ... (preview limit)");
            sb.Append(" ]");

            if (enumerationError != null)
                sb.Append($" (enumeration threw {enumerationError.GetType().Name})");

            return TruncateIfTooLong(sb.ToString(), k_MaxCollectionPreviewChars);
        }

        static string TruncateIfTooLong(string text, int maxChars)
        {
            if (text == null || text.Length <= maxChars)
                return text;
            if (maxChars > 0 && char.IsHighSurrogate(text[maxChars - 1]) && char.IsLowSurrogate(text[maxChars]))
                maxChars--;
            return text.Substring(0, maxChars) + $"... (truncated, total {text.Length} chars)";
        }

        static void ScheduleTmpEssentialsImportIfNeeded(string script)
        {
            if (string.IsNullOrEmpty(script))
                return;

            if (script.IndexOf(k_TextMeshProUGUIKeyword, StringComparison.Ordinal) < 0)
                return;

            if (TmpEssentialsAutoImporter.HasEssentialResources())
                return;

            TmpEssentialsAutoImporter.ScheduleImport();
            CodelyLogger.Log("[ExecuteCSharpScript] Scheduled TMP essential resources import because script references TextMeshProUGUI.");
        }

        // Thrown when a script contains a call that would block the Unity main thread.
        class BlockingCallException : Exception
        {
            public BlockingCallException(string message) : base(message) { }
        }

        // Thrown when a script declares types but has no top-level statements, so running it is a no-op.
        internal class NoTopLevelStatementsException : Exception
        {
            public NoTopLevelStatementsException(string message) : base(message) { }
        }

        // Thrown when the script does not compile. Its message is the whole report; the bridge's
        // own stack trace says nothing about the script, so failure responses leave it out.
        class ScriptCompilationException : Exception
        {
            public object Details { get; }
            public ScriptCompilationException(string message, object details) : base(message)
            {
                Details = details;
            }
        }

        // Compiler errors reported per script beyond this many are summarised as a count.
        const int k_MaxReportedCompileErrors = 20;

        // Builds the compile failure report. Agents that see a compile error tend to suspect the
        // transport cut the script short and resend it unchanged, so the report first confirms the
        // script arrived whole, then gives each error's id and line and quotes that line as sent.
        // Lines come from the #line-mapped span, which numbers them as the caller wrote the script
        // even after using directives were hoisted and editor defines prepended.
        static string FormatCompileFailure(string originalScript, IEnumerable<Diagnostic> diagnostics)
        {
            string script = originalScript ?? "";
            string[] lines = script.Split('\n');
            int lineCount = script.EndsWith("\n", StringComparison.Ordinal) ? lines.Length - 1 : lines.Length;

            var errors = diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => new { Diagnostic = d, Line = MappedLine(d) })
                .OrderBy(e => e.Line <= 0 ? int.MaxValue : e.Line)
                .ToList();

            var report = new StringBuilder();
            report.Append("Script compilation failed. The script was received in full (")
                .Append(lineCount).Append(" lines, ").Append(script.Length)
                .Append(" chars); line numbers below refer to the script as sent.");

            foreach (var error in errors.Take(k_MaxReportedCompileErrors))
            {
                report.Append("\n  ").Append(error.Diagnostic.Id);
                if (error.Line > 0)
                    report.Append(" at line ").Append(error.Line);
                report.Append(": ").Append(error.Diagnostic.GetMessage());
                if (error.Line > 0 && error.Line <= lineCount)
                    report.Append("\n    > ").Append(error.Line).Append(" | ")
                        .Append(lines[error.Line - 1].TrimEnd('\r'));
            }
            if (errors.Count > k_MaxReportedCompileErrors)
                report.Append("\n  ... and ").Append(errors.Count - k_MaxReportedCompileErrors)
                    .Append(" more errors.");
            return report.ToString();
        }

        static object BuildCompileFailureDetails(string originalScript, IEnumerable<Diagnostic> diagnostics)
        {
            var lines = (originalScript ?? "").Split('\n');
            var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            var items = new List<Dictionary<string, object>>();
            foreach (var diagnostic in errors.Take(k_MaxReportedCompileErrors))
            {
                var item = new Dictionary<string, object>
                {
                    ["id"] = diagnostic.Id,
                    ["message"] = diagnostic.GetMessage(),
                };
                bool mapped = diagnostic.Location != null && diagnostic.Location.IsInSource &&
                    diagnostic.Location.GetMappedLineSpan().IsValid;
                int line = mapped ? diagnostic.Location.GetMappedLineSpan().StartLinePosition.Line + 1 : 0;
                int column = mapped ? diagnostic.Location.GetMappedLineSpan().StartLinePosition.Character + 1 : 0;
                mapped = mapped && line > 0 && line <= lines.Length;
                item["mapped"] = mapped;
                if (mapped)
                {
                    item["line"] = line;
                    item["column"] = column;
                    var sourceLine = lines[line - 1].TrimEnd('\r');
                    item["source_line"] = TruncateIfTooLong(sourceLine, 300);
                }
                if (diagnostic.Id == "CS0103" && diagnostic.Location?.SourceTree != null)
                {
                    var source = diagnostic.Location.SourceTree.GetText().ToString();
                    var span = diagnostic.Location.SourceSpan;
                    if (span.Start >= 0 && span.Length <= 100 && span.End <= source.Length)
                        item["name"] = source.Substring(span.Start, span.Length);
                }
                items.Add(item);
            }
            return new Dictionary<string, object>
            {
                ["stage"] = "compile",
                ["executed"] = false,
                ["diagnostics"] = items,
                ["diagnostic_count"] = errors.Count,
                ["truncated"] = errors.Count > items.Count,
            };
        }

        static int MappedLine(Diagnostic diagnostic)
        {
            if (diagnostic.Location == null || !diagnostic.Location.IsInSource)
                return 0;
            var span = diagnostic.Location.GetMappedLineSpan();
            return span.IsValid ? span.StartLinePosition.Line + 1 : 0;
        }

        // A Roslyn submission that contains only declarations (types, methods, usings) compiles and
        // runs cleanly while doing nothing at all — the submission body is empty. Reporting that as a
        // success is actively misleading: the caller sees no error, no logs, and no effect, and is left
        // debugging the declared code instead of the missing call. Reject it instead.
        internal static void CheckForTopLevelStatements(Compilation compilation)
        {
            var root = compilation.SyntaxTrees.First().GetRoot();

            // Global statements only ever appear at the root of a script compilation unit, so a
            // shallow scan is enough — and it never mistakes a method body for an executable statement.
            if (root.ChildNodes().OfType<GlobalStatementSyntax>().Any())
                return;

            throw new NoTopLevelStatementsException(
                "Script contains only declarations and no top-level statements — nothing was executed. " +
                "This is a Roslyn script submission: it requires at least one top-level statement, so " +
                "add a call to the declared code at the end, or write the body as top-level statements.");
        }

        // Scans the (already compiled) script for calls that synchronously block the main thread and
        // throws BlockingCallException if any are found. Detection is SEMANTIC, not name-based: each
        // call is bound to its real symbol and matched against the exact declaring type, so innocent
        // look-alikes (string.Join, Enumerable.Join, Path.Join, a user type's own .Result/.Wait(),
        // SpinWait.SpinOnce, etc.) are never flagged. Symbols that cannot be resolved are skipped.
        static void CheckForBlockingCalls(string script, List<string> imports, List<MetadataReference> references,
            Compilation compilation)
        {
            if (string.IsNullOrEmpty(script))
                return;

            // Reuse the compilation produced by CompileAndAutoFix when it matches the final script.
            // Only fall back to a fresh (expensive) compilation when one wasn't provided.
            if (compilation == null)
            {
                var options = ScriptOptions.Default
                    .WithReferences(references)
                    .WithImports(imports);
                compilation = CSharpScript.Create(script, options).GetCompilation();
            }
            var tree = compilation.SyntaxTrees.First();
            var model = compilation.GetSemanticModel(tree);

            var blockingViolations = new List<string>();

            // `await` — at the top level too — is not a blocking call: the submission's Task is
            // handed to AsyncTaskRunner instead of being waited on, and each continuation resumes
            // on the main thread through UnitySynchronizationContext (pumped by the editor tick
            // in Edit Mode, by the player loop in Play Mode). Only calls that hold the thread are
            // rejected here.
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is InvocationExpressionSyntax invocation)
                {
                    if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && IsBlockingMethod(method))
                        blockingViolations.Add($"  - Line {GetLine(invocation)}: {method.ContainingType.Name}.{method.Name}(...)");
                }
                else if (node is MemberAccessExpressionSyntax member && !(member.Parent is InvocationExpressionSyntax))
                {
                    if (model.GetSymbolInfo(member).Symbol is IPropertySymbol property && IsBlockingProperty(property))
                        blockingViolations.Add($"  - Line {GetLine(member)}: {property.ContainingType.Name}.{property.Name}");
                }
            }

            if (blockingViolations.Count == 0)
                return;

            var seen = new HashSet<string>();
            var message = new StringBuilder(
                $"Blocking calls are not allowed in {DisplayCommandName} — the script runs on the Unity " +
                "main thread and these would freeze the editor:");
            message.Append("\n").Append(string.Join("\n", blockingViolations.Where(v => seen.Add(v))));
            message.Append("\nDisallowed: Thread.Sleep, Thread.SpinWait, Thread.Join, Task.Wait/WaitAll/WaitAny, " +
                "Task/ValueTask.Result, Monitor.Wait, WaitHandle.WaitOne, and GetAwaiter().GetResult(). " +
                "To wait without blocking, `await` the Task instead (top-level await is supported and " +
                "resumes on the main thread), use `await Task.Delay(...)` / `await Task.Yield()`, or " +
                "return an IEnumerator coroutine for frame-by-frame work.");

            throw new BlockingCallException(message.ToString());
        }

        // True only for methods declared on the specific blocking types below — never for a same-named
        // method on any other type.
        static bool IsBlockingMethod(IMethodSymbol method)
        {
            var declaringType = method.ContainingType?.OriginalDefinition?.ToDisplayString();
            switch (method.Name)
            {
                case "Sleep":
                case "SpinWait":
                case "Join":
                    return declaringType == "System.Threading.Thread";
                case "Wait":
                    return declaringType == "System.Threading.Tasks.Task"
                        || declaringType == "System.Threading.Monitor"
                        || declaringType == "System.Threading.SemaphoreSlim"
                        || declaringType == "System.Threading.ManualResetEventSlim"
                        || declaringType == "System.Threading.CountdownEvent";
                case "WaitAll":
                case "WaitAny":
                    return declaringType == "System.Threading.Tasks.Task"
                        || declaringType == "System.Threading.WaitHandle";
                case "WaitOne":
                    return declaringType == "System.Threading.WaitHandle";
                case "GetResult":
                    // task.GetAwaiter().GetResult() — the awaiter types live in this namespace and
                    // all end in "Awaiter" (TaskAwaiter, TaskAwaiter<T>, ConfiguredTaskAwaiter, ...).
                    return method.ContainingType?.ContainingNamespace?.ToDisplayString()
                            == "System.Runtime.CompilerServices"
                        && method.ContainingType.Name.EndsWith("Awaiter", StringComparison.Ordinal);
                default:
                    return false;
            }
        }

        // True only for Task<T>.Result / ValueTask<T>.Result — the blocking synchronous accessors.
        static bool IsBlockingProperty(IPropertySymbol property)
        {
            if (property.Name != "Result")
                return false;
            var declaringType = property.ContainingType?.OriginalDefinition?.ToDisplayString();
            return declaringType == "System.Threading.Tasks.Task<TResult>"
                || declaringType == "System.Threading.Tasks.ValueTask<TResult>";
        }

        static int GetLine(SyntaxNode node) =>
            node.GetLocation().GetMappedLineSpan().StartLinePosition.Line + 1;

        static object ExecuteScriptInternal(string script, string[] imports, bool captureLogs,
            System.Diagnostics.Stopwatch stopwatch, JObject recordGameView, int timeoutSeconds,
            string summary)
        {
            try
            {
                // Build minimal base references — no pre-loaded optional modules
                var references = BuildBaseReferences();
                var fixedImports = new List<string>(imports);
                var fixedScript = script;
                // Hoist usings from the original script first. Prepending #define / #line before
                // hoist attaches those directives as leading trivia on the first using, and
                // RemoveNodes(KeepNoTrivia) would delete them with the usings.
                var mappedStartLine = HoistUsingDirectives(ref fixedScript, fixedImports);
                fixedScript = PrependEditorDefines(fixedScript, mappedStartLine);

                // Compile and auto-fix before execution. Returns the compilation for the final
                // script so the blocking-call scan can reuse it.
                var compilation = CompileAndAutoFix(
                    ref fixedScript, fixedImports, references, ScriptOptions.Default);

                // Reject scripts that would block the Unity main thread. Even with the async/coroutine
                // runners, a synchronous blocking wait (Thread.Sleep, Task.Wait/.Result,
                // GetAwaiter().GetResult(), …) still freezes the whole editor (and this bridge) before
                // any runner can tick. The scan only flags those blocking calls — never `await` — so
                // await-based async scripts and coroutines pass through untouched.
                CheckForBlockingCalls(fixedScript, fixedImports, references, compilation);

                var options = ScriptOptions.Default
                    .WithReferences(references)
                    .WithImports(fixedImports)
                    // Emit a PDB so runtime exceptions carry line numbers that map back to the
                    // submission source — without this the stack trace only shows
                    // "Submission#0+<<Initialize>>d__0.MoveNext" with no position.
                    .WithEmitDebugInformation(true)
                    .WithFilePath("CodelyScript.csx")
                    .WithFileEncoding(Encoding.UTF8);

                // Compile, load, invoke, and — for scripts that run across frames — schedule the
                // async work on a runner. Returns a fully-built response when the script ran
                // synchronously, or a JobContext when it went async.
                return ExecuteFromCompilation(
                    fixedScript, script, options, fixedImports, references, captureLogs, stopwatch, recordGameView, timeoutSeconds,
                    summary);
            }
            catch (AggregateException ae)
            {
                if (ae.InnerException != null)
                    throw ae.InnerException;
                throw;
            }
        }

        // Compiles, emits to in-memory PE+PDB, loads via Assembly.Load(byte[]), and invokes the
        // submission entry point via reflection — bypassing InteractiveAssemblyLoader entirely.
        // On Mono with ACP=936, the loader's RegisterDependency calls Assembly.GetName() ->
        // get_code_base(), which throws EILSEQ when the project path contains non-ASCII
        // characters (e.g. Chinese) that require code page conversion.
        //
        // Roslyn's entry point always returns Task<object>. We must NOT call .Wait() — that blocks
        // the Unity main thread (and this bridge). When the script ran synchronously (e.g. "1 + 2")
        // we build and return its response directly; when it is still running (awaited) we hand the
        // Task to the AsyncTaskRunner, and when it returned a coroutine/Task to run across frames we
        // hand that to the CoroutineRunner/AsyncTaskRunner — returning a JobContext so the reply is
        // deferred until the runner job finishes. (We also avoid CSharpScript.EvaluateAsync, whose
        // InteractiveAssemblyLoader hits the same EILSEQ path described above.)
        //
        // Returns a fully-built response (sync) or a JobContext (async). `stopwatch` was started
        // when the command came in and is read (never stopped here) wherever a response is built,
        // including from ScheduleTask/ScheduleCoroutine's completion callbacks — so elapsed_ms is
        // accurate for a script that finishes several frames later, not just the time to schedule it.
        static object ExecuteFromCompilation(string script, string originalScript, ScriptOptions options,
            List<string> imports, List<MetadataReference> references, bool captureLogs,
            System.Diagnostics.Stopwatch stopwatch, JObject recordGameView, int timeoutSeconds,
            string summary)
        {
            Compilation compilation = null;
            byte[] pe = null, pdb = null;
            bool repairedDuringEmit = false;
            for (int attempt = 0; attempt <= 8; attempt++)
            {
                compilation = CSharpScript.Create(script, options).GetCompilation();
                using (var peStream = new MemoryStream())
                using (var pdbStream = new MemoryStream())
                {
                    var emitResult = compilation.Emit(
                        peStream, pdbStream, null, null, null,
                        new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb),
                        CancellationToken.None);

                    if (emitResult.Success)
                    {
                        pe = peStream.ToArray();
                        pdb = pdbStream.ToArray();
                        break;
                    }

                    var errors = emitResult.Diagnostics
                        .Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                    var tree = compilation.SyntaxTrees.First();
                    var updatedTree = tree;
                    var fixer = new FixAmbiguousReference();
                    var context = new ScriptFixContext(imports, references, new HashSet<string>());
                    bool fixedOne = false;
                    if (attempt < 8)
                    {
                        foreach (var error in errors)
                        {
                            if (!fixer.CanFix(error) || !fixer.ApplyFix(ref updatedTree, error, context))
                                continue;
                            fixedOne = true;
                            break;
                        }
                    }
                    if (!fixedOne)
                        throw new ScriptCompilationException(
                            FormatCompileFailure(originalScript, errors),
                            BuildCompileFailureDetails(originalScript, errors));

                    var candidate = updatedTree.GetText().ToString();
                    var candidateErrors = CSharpScript.Create(candidate, options).GetCompilation()
                        .GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                    if (candidateErrors.Any(d => !errors.Any(before =>
                        before.Id == d.Id && before.GetMessage() == d.GetMessage())))
                        throw new ScriptCompilationException(
                            FormatCompileFailure(originalScript, errors),
                            BuildCompileFailureDetails(originalScript, errors));
                    script = candidate;
                    repairedDuringEmit = true;
                }
            }

            // The caller already checked the original text. A fallback rewrite needs a fresh scan.
            if (repairedDuringEmit)
                CheckForBlockingCalls(script, imports, references, compilation);

            // Only once the script is known to compile: reject a declaration-only submission, which
            // would "succeed" while doing nothing. Checking this before emit would mask the real
            // diagnostics of a script that both fails to compile and lacks an entry call — including
            // errors that are themselves the reason it has none (a namespace declaration, illegal in
            // script code, makes every statement inside it a non-global one).
            CheckForTopLevelStatements(compilation);

            var assembly = Assembly.Load(pe, pdb);
            var entryPoint = compilation.GetEntryPoint(CancellationToken.None);

            var type = assembly.GetType(entryPoint.ContainingType.MetadataName, throwOnError: false)
                ?? throw new Exception(
                    $"Submission type '{entryPoint.ContainingType.MetadataName}' not found.");
            var method = type.GetMethod(entryPoint.Name,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new Exception($"Entry point '{entryPoint.Name}' not found on '{type.FullName}'.");

            ManageScreenshot.Mp4RecordingHandle recording = null;
            if (recordGameView != null)
            {
                if (!ManageScreenshot.TryBeginOrAttachExecuteCSharpGameViewRecording(
                        recordGameView, out recording, out _, out object recordingError))
                {
                    // Recording preparation failed before the execution context existed, so the
                    // disposal path cannot record it: snapshot here and keep the original reply.
                    SaveScriptSnapshot(originalScript ?? script, "recording setup failed");
                    return recordingError;
                }
            }

            var execution = new ScriptExecution(originalScript ?? script, timeoutSeconds, captureLogs, recording);
            bool scheduled = false;
            try
            {
                var result = InvokeScript(method, execution, stopwatch, summary);
                scheduled = result is JobContext;
                // A success built only after the budget ran out (e.g. formatting a large result):
                // the script itself has finished, and its changes are in place. Failures and the
                // timeouts InvokeScript already reported keep their own, more specific message.
                object finalResult = !scheduled && execution.TimedOut
                       && result is IDictionary response && Equals(response["success"], true)
                    ? JobOutcomes.TimedOut(JobStopState.Finished)
                    : result;
                // The snapshot is a failure-side artefact: a successful script is already in the
                // caller's transcript, while a failure is what needs a local copy to debug.
                if (!scheduled && finalResult is IDictionary failed && Equals(failed["success"], false))
                    execution.NoteFailure("script execution failed");
                return finalResult;
            }
            finally
            {
                if (!scheduled)
                    execution.Dispose();
            }
        }

        static object InvokeScript(MethodInfo method, ScriptExecution execution,
            System.Diagnostics.Stopwatch stopwatch, string summary)
        {
            object raw;
            try
            {
                // Roslyn submission entry points take a single object[] whose [0]=globals,
                // [1]=previous submission result (both null for standalone scripts). A
                // 1-element array throws IndexOutOfRangeException at runtime.
                raw = method.Invoke(null, new object[] { new object[2] });
            }
            catch (TargetInvocationException tie)
            {
                var thrown = tie.InnerException ?? tie;
                // Threw only after its budget ran out: the timeout wins, but name the exception
                // so the caller is not left guessing how the script ended.
                if (execution.TimedOut)
                {
                    execution.StopLogCapture();
                    return JobOutcomes.TimedOut(JobStopState.Finished,
                        $"It ended with {thrown.GetType().Name}: {thrown.Message}");
                }
                return BuildScriptFailureResponse(thrown, execution.StopLogCapture());
            }

            if (execution.TimedOut)
                return TimedOutAfterInvoke(raw);

            if (raw is Task<object> scriptTask)
            {
                // Completed synchronously (e.g. "1 + 2" or a script that returned before awaiting).
                if (scriptTask.IsCompleted)
                {
                    if (scriptTask.IsFaulted)
                    {
                        return BuildScriptFailureResponse(
                            scriptTask.Exception?.InnerException ?? scriptTask.Exception,
                            execution.StopLogCapture());
                    }

                    var userResult = scriptTask.Result;

                    // The script returned a Task to run across frames → AsyncTaskRunner.
                    if (userResult is Task innerTask)
                        return ScheduleTask(innerTask, execution, stopwatch, summary);

                    // The script returned a coroutine to run across frames → CoroutineRunner.
                    if (IsUnityCoroutine(userResult, out var routine))
                        return ScheduleCoroutine(routine, execution, stopwatch, summary);

                    // Plain value — fully synchronous. Return the response with captured logs.
                    return CompleteSynchronousScript(userResult, execution, stopwatch, summary);
                }

                return ScheduleTask(scriptTask, execution, stopwatch, summary);
            }

            return CompleteSynchronousScript(raw, execution, stopwatch, summary);
        }

        // The synchronous part of the script ran past its budget. Say what that leaves behind: the
        // script may have handed back a Task that is still running (nothing can stop it), or it
        // already ended — normally or with an exception — after the budget, changes applied.
        static object TimedOutAfterInvoke(object raw)
        {
            if (raw is Task<object> submission && submission.Status == TaskStatus.RanToCompletion)
                raw = submission.Result;
            if (raw is Task abandonedTask)
            {
                ObserveAbandonedTaskFault(abandonedTask);
                if (!abandonedTask.IsCompleted)
                {
                    DetachedJobs.ObserveTimedOutScriptTask(m_OrchestrationParentJobId, abandonedTask);
                    return JobOutcomes.TimedOut(JobStopState.StillRunning);
                }
                var fault = abandonedTask.IsFaulted
                    ? abandonedTask.Exception?.InnerException ?? abandonedTask.Exception
                    : null;
                return JobOutcomes.TimedOut(JobStopState.Finished,
                    fault == null ? null : $"It ended with {fault.GetType().Name}: {fault.Message}");
            }
            // A returned coroutine is never started once the budget is gone.
            if (IsUnityCoroutine(raw, out _))
                return JobOutcomes.TimedOut(JobStopState.Stopped);
            return JobOutcomes.TimedOut(JobStopState.Finished);
        }

        static object CompleteSynchronousScript(object result, ScriptExecution execution,
            System.Diagnostics.Stopwatch stopwatch, string summary)
        {
            var logs = execution.StopLogCapture();
            return execution.Recording == null
                ? BuildScriptSuccessResponse(result, logs, stopwatch, summary)
                : ScheduleRecordingCompletion(result, execution, stopwatch, summary);
        }

        // A script returning a plain `IEnumerable<T>` (e.g. an iterator method like
        // `IEnumerable<int> Foo() { yield return 1; }`) and one returning an actual Unity coroutine
        // (`IEnumerator Foo() { yield return new WaitForSeconds(1); }`) are NOT distinguishable by a
        // plain `is IEnumerator` check: the C# compiler's iterator state machine always implements
        // IEnumerator regardless of the method's declared return type, so a data-yielding
        // `IEnumerable<int>` result would otherwise get misrouted into ScheduleCoroutine (which
        // discards it — coroutines have no return value) instead of being formatted as data.
        //
        // [Verified against real GetInterfaces() output — see dev_docs/execute_csharp_script.md §13.3]
        // The generated state machine for a NON-generic `IEnumerator Foo()` (Unity's coroutine
        // signature) on this toolchain still implements `IEnumerator<object>` — checking for a
        // generic `IEnumerator<T>` implementation (the original approach here) is therefore never a
        // reliable signal; it is effectively always true and never actually distinguishes the two
        // cases. What that same state machine does NOT implement is `IEnumerable`/`IEnumerable<T>` —
        // a method declared `IEnumerable<T> Foo()` needs its state machine to also serve as the
        // sequence itself (so a caller's `foreach` / repeated `GetEnumerator()` works), a plain
        // `IEnumerator Foo()` coroutine never does. So the reliable check is the opposite interface:
        // does the runtime value implement `IEnumerable` at all (which `IEnumerable<T>` always does,
        // by interface inheritance)?
        static bool IsUnityCoroutine(object value, out IEnumerator routine)
        {
            routine = value as IEnumerator;
            if (routine == null)
                return false;

            return !(value is IEnumerable);
        }

        // Cached across calls: rebuilding this from scratch means CreateFromFile-ing every loaded
        // assembly's PE image, which is hundreds of MB / several seconds on a large project. A
        // domain reload wipes these static fields for free, and s_CachedAssemblyCount catches the
        // rarer case of a script loading an assembly itself (Assembly.LoadFrom/LoadFile) without a
        // reload — main-thread-only access, no locking needed.
        static List<MetadataReference> s_CachedBaseReferences;
        static int s_CachedAssemblyCount = -1;
        static string s_CachedDefinePrefix;

        // ScriptOptions in this Roslyn fork has no WithParseOptions, so Unity editor defines
        // (UNITY_6000_5_OR_NEWER etc.) are prepended as #define lines instead.
        static string PrependEditorDefines(string script, int mappedStartLine = 1)
        {
            const string defaultLineDirective = "#line 1\n";
            if (s_CachedDefinePrefix == null)
            {
                var defines = UnityEditor.Compilation.CompilationPipeline.GetAssemblies()
                    .SelectMany(a => a.defines)
                    .Distinct();
                s_CachedDefinePrefix = string.Concat(defines.Select(d => "#define " + d + "\n"))
                                     + defaultLineDirective;
            }
            if (mappedStartLine <= 1)
                return s_CachedDefinePrefix + script;

            return s_CachedDefinePrefix.Substring(0, s_CachedDefinePrefix.Length - defaultLineDirective.Length)
                 + "#line " + mappedStartLine + "\n"
                 + script;
        }

        // Returns a fresh copy every call: ScriptFix providers append to the list they're handed
        // (via ScriptFixContext) as part of a single execution's auto-fix attempts, and that must
        // never leak into the cached baseline for the next execution.
        static List<MetadataReference> BuildBaseReferences()
        {
            int assemblyCount = AppDomain.CurrentDomain.GetAssemblies().Length;
            if (s_CachedBaseReferences == null || assemblyCount != s_CachedAssemblyCount)
            {
                s_CachedBaseReferences = ComputeBaseReferences();
                s_CachedAssemblyCount = assemblyCount;
            }
            return new List<MetadataReference>(s_CachedBaseReferences);
        }

        static List<MetadataReference> ComputeBaseReferences()
        {
            var references = new List<MetadataReference>();
            var addedLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Core + Unity assemblies (Unity types are added inside AddCoreAssemblyReferences)
            AddCoreAssemblyReferences(references);

            foreach (var r in references.OfType<PortableExecutableReference>())
                if (r.FilePath != null) addedLocations.Add(r.FilePath);

            // 2. Reference all loaded non-dynamic assemblies so scripts can use any
            //    runtime type (package assemblies, third-party DLLs, etc.)
            //    This fixes CS0246/CS0311 when referencing types from packages like Codely.Utilities.
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.IsDynamic) continue;
                var loc = asm.Location;
                if (string.IsNullOrEmpty(loc)) continue;
                if (!addedLocations.Add(loc)) continue;

                // Assembly-CSharp / -Editor are handled via shadow copy below
                if (s_ShadowCopyAssemblyNames.Contains(GetAssemblySimpleName(asm))) continue;

                try { references.Add(MetadataReference.CreateFromFile(loc)); }
                catch { /* skip unreadable assemblies */ }
            }

            // 3. Assembly-CSharp / -Editor via shadow copy (avoids domain reload file locks)
            foreach (var assemblyName in s_ShadowCopyAssemblyNames)
            {
                var asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => GetAssemblySimpleName(a) == assemblyName);
                if (asm == null || string.IsNullOrEmpty(asm.Location))
                    continue;

                var shadowPath = CreateShadowCopy(asm.Location);
                if (addedLocations.Add(shadowPath))
                    references.Add(MetadataReference.CreateFromFile(shadowPath));
            }

            return references;
        }

        // Iteratively compiles the script using the same scripting engine as execution,
        // then applies auto-fixes until clean or exhausted.
        // `baseOptions` supplies everything but References/Imports; each iteration layers the
        // current `references`/`imports` on top via WithReferences/WithImports.
        static Compilation CompileAndAutoFix(ref string script, List<string> imports, List<MetadataReference> references,
            ScriptOptions baseOptions)
        {
            var addedLocations = new HashSet<string>(references
                .OfType<PortableExecutableReference>()
                .Select(r => r.FilePath ?? ""));

            var context = new ScriptFixContext(imports, references, addedLocations);
            var pendingImport = false;
            var pendingBaseline = 0;
            var rejectedAmbiguousPositions = new HashSet<int>();

            for (int iteration = 0; iteration < k_MaxFixIterations; iteration++)
            {
                var scriptOptions = baseOptions.WithReferences(references).WithImports(imports);
                var scriptObj = CSharpScript.Create(script, scriptOptions);
                var compilation = scriptObj.GetCompilation();
                var tree = compilation.SyntaxTrees.First();

                var errors = compilation.GetDiagnostics()
                    .Where(d => d.Severity == DiagnosticSeverity.Error)
                    .ToList();

                if (pendingImport)
                {
                    pendingImport = false;
                    var texts = errors.Select(e => e.Id + ": " + e.GetMessage());
                    var stillThisType = ScriptFixContext.AddedTypeStillNamed(texts, context.LastAddedImports);
                    if (errors.Count >= pendingBaseline || stillThisType)
                    {
                        context.RejectLastAdded();
                        CodelyLogger.Verbose(
                            $"[ExecuteCSharpScript] Auto-fix did not clear the added type ({pendingBaseline} → {errors.Count}), trying next import");
                        continue;
                    }

                    context.AcceptLastAdded();
                }

                if (errors.Count == 0)
                {
                    CodelyLogger.Log($"[ExecuteCSharpScript] Compilation check passed (iteration {iteration})");
                    return compilation;
                }

                int errorCountBefore = errors.Count;
                bool anyFixed = false;
                var updatedTree = tree;
                ScriptFixProvider appliedFix = null;
                int appliedPosition = -1;

                foreach (var diagnostic in errors)
                {
                    foreach (var fix in s_FixProviders)
                    {
                        if (!fix.CanFix(diagnostic))
                            continue;
                        if (fix is FixAmbiguousReference &&
                            rejectedAmbiguousPositions.Contains(diagnostic.Location.SourceSpan.Start))
                            continue;

                        if (fix.ApplyFix(ref updatedTree, diagnostic, context))
                        {
                            anyFixed = true;
                            appliedFix = fix;
                            appliedPosition = diagnostic.Location.SourceSpan.Start;
                            CodelyLogger.Log($"[ExecuteCSharpScript] {fix.GetType().Name} applied for {diagnostic.Id}");
                            goto fixesApplied;
                        }
                    }
                }

                fixesApplied:
                if (!anyFixed)
                    return compilation;

                if (!ReferenceEquals(updatedTree, tree))
                {
                    var candidate = updatedTree.GetText().ToString();

                    // Verify the fix reduced errors; if it made things worse, skip this fix
                    var checkOptions = baseOptions.WithReferences(references).WithImports(imports);
                    var checkScript = CSharpScript.Create(candidate, checkOptions);
                    var candidateErrors = checkScript.GetCompilation().GetDiagnostics()
                        .Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
                    var checkErrors = candidateErrors.Count;
                    bool ambiguousFixDidNotProgress = appliedFix is FixAmbiguousReference &&
                        (candidateErrors.Count(d => FixAmbiguousReference.IsUnityObjectAmbiguity(d)) >=
                         errors.Count(d => FixAmbiguousReference.IsUnityObjectAmbiguity(d)) ||
                         candidateErrors.Any(d => !errors.Any(before =>
                             before.Id == d.Id && before.GetMessage() == d.GetMessage())));

                    if (checkErrors > errorCountBefore || ambiguousFixDidNotProgress)
                    {
                        context.RejectLastAdded();
                        if (appliedFix is FixAmbiguousReference)
                            rejectedAmbiguousPositions.Add(appliedPosition);
                        CodelyLogger.Verbose($"[ExecuteCSharpScript] Auto-fix failed progress check ({errorCountBefore} → {checkErrors}), reverting");
                        continue;
                    }

                    script = candidate;
                    rejectedAmbiguousPositions.Clear();
                    context.AcceptLastAdded();
                }
                else if (context.LastAddedImports.Count > 0)
                {
                    pendingImport = true;
                    pendingBaseline = errorCountBefore;
                }
            }

            // Loop exhausted while still applying fixes each iteration: `script` was mutated since
            // the last compile above. Compile it once more so the returned Compilation matches the
            // final script text.
            var finalOptions = baseOptions.WithReferences(references).WithImports(imports);
            return CSharpScript.Create(script, finalOptions).GetCompilation();
        }

        // Parses top-level `using` directives out of the script, merges them into `imports`,
        // and returns the 1-based original line of the remaining body so `#line` can map
        // exceptions back to the caller's source. No usings → line 1.
        static int HoistUsingDirectives(ref string script, List<string> imports)
        {
            var root = SyntaxFactory.ParseSyntaxTree(script).GetCompilationUnitRoot();
            if (root.Usings.Count == 0)
                return 1;

            var original = script;

            foreach (var usingDirective in root.Usings)
            {
                var namespaceName = usingDirective.Name.ToString();
                if (!imports.Contains(namespaceName))
                    imports.Add(namespaceName);
            }

            // Remove the using directives from the script body
            var stripped = root.RemoveNodes(root.Usings, SyntaxRemoveOptions.KeepNoTrivia);
            script = stripped?.GetText().ToString().TrimStart() ?? script;
            return MappedStartLine(original, script);
        }

        static int MappedStartLine(string original, string body)
        {
            if (string.IsNullOrEmpty(body))
                return 1;

            // Prefer EndsWith so a short body is not matched inside a using name.
            int index = original.EndsWith(body, StringComparison.Ordinal)
                ? original.Length - body.Length
                : original.IndexOf(body, StringComparison.Ordinal);
            if (index <= 0)
                return 1;

            var line = 1;
            for (var i = 0; i < index; i++)
            {
                if (original[i] == '\n')
                    line++;
            }
            return line;
        }

        static void AddCoreAssemblyReferences(List<MetadataReference> references)
        {
            var coreTypes = new[]
            {
                typeof(object),
                typeof(System.Linq.Enumerable),
                typeof(System.Collections.Generic.List<>),
                typeof(System.Collections.ArrayList),
                typeof(System.Threading.Tasks.Task),
                typeof(System.Text.StringBuilder),
                typeof(System.IO.File),
                typeof(System.Text.RegularExpressions.Regex),
                typeof(System.Math),
                // Unity
                typeof(UnityEngine.Debug),
                typeof(UnityEngine.GameObject),
                typeof(UnityEngine.Transform),
                typeof(UnityEngine.Component),
                typeof(UnityEngine.MonoBehaviour),
                typeof(UnityEngine.Object),
                typeof(UnityEngine.UI.Button),
                typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.Text),
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.BaseEventData),
                // UnityEditor
                typeof(UnityEditor.EditorApplication),
                typeof(UnityEditor.EditorUtility),
                typeof(UnityEditor.AssetDatabase),
                typeof(UnityEditor.Selection),
                typeof(UnityEditor.SceneManagement.EditorSceneManager),
            };

            var addedLocations = new HashSet<string>();
            foreach (var type in coreTypes)
            {
                var location = type.Assembly.Location;
                if (!string.IsNullOrEmpty(location) && addedLocations.Add(location))
                    references.Add(MetadataReference.CreateFromFile(location));
            }

            foreach (var name in new[] { "netstandard", "System.Runtime", "System.Core" })
            {
                var asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => GetAssemblySimpleName(a) == name);
                if (asm != null && !string.IsNullOrEmpty(asm.Location) && addedLocations.Add(asm.Location))
                    references.Add(MetadataReference.CreateFromFile(asm.Location));
            }
        }

        static string CreateShadowCopy(string sourcePath)
        {
            var sourceTime = File.GetLastWriteTimeUtc(sourcePath).Ticks;
            var fileName = Path.GetFileNameWithoutExtension(sourcePath);
            var ext = Path.GetExtension(sourcePath);
            var versionedName = $"{fileName}_{sourceTime}{ext}";
            var destPath = Path.Combine(s_ShadowCopyDir, versionedName);

            Directory.CreateDirectory(s_ShadowCopyDir);

            if (File.Exists(destPath))
            {
                CodelyLogger.Log($"[ExecuteCSharpScript] Shadow copy exists: {versionedName}");
            }
            else
            {
                CleanupOldShadowCopies(fileName, sourceTime);
                File.Copy(sourcePath, destPath, overwrite: false);
                CodelyLogger.Log($"[ExecuteCSharpScript] Shadow copy created: {versionedName}");
            }

            var pdbSource = Path.ChangeExtension(sourcePath, ".pdb");
            var pdbDest = Path.ChangeExtension(destPath, ".pdb");
            if (File.Exists(pdbSource) && !File.Exists(pdbDest))
            {
                try { File.Copy(pdbSource, pdbDest, overwrite: false); }
                catch (IOException)
                {
                    CodelyLogger.LogWarning($"[ExecuteCSharpScript] Could not copy PDB for {fileName}");
                }
            }

            return destPath;
        }

        static void CleanupOldShadowCopies(string assemblyName, long currentTimestamp)
        {
            try
            {
                if (!Directory.Exists(s_ShadowCopyDir))
                    return;

                foreach (var file in Directory.GetFiles(s_ShadowCopyDir, $"{assemblyName}_*"))
                {
                    var nameNoExt = Path.GetFileNameWithoutExtension(file);
                    var lastUnderscore = nameNoExt.LastIndexOf('_');
                    if (lastUnderscore <= 0)
                        continue;

                    if (long.TryParse(nameNoExt.Substring(lastUnderscore + 1), out var fileTimestamp)
                        && fileTimestamp < currentTimestamp)
                    {
                        try { File.Delete(file); }
                        catch (IOException)
                        {
                            CodelyLogger.LogWarning($"[ExecuteCSharpScript] Could not delete old shadow copy: {Path.GetFileName(file)}");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                CodelyLogger.LogWarning($"[ExecuteCSharpScript] Shadow copy cleanup failed: {e.Message}");
            }
        }

        // Reads a script file with encoding auto-detection. File.ReadAllText assumes UTF-8 when
        // there is no BOM, which corrupts files saved in a local ANSI code page (e.g. GBK/936 on
        // zh-CN Windows) — Chinese identifiers/strings then arrive as '�' and Roslyn reports
        // "error CS1056: Unexpected character". We honor any BOM, validate the bytes as UTF-8
        // ourselves (Mono's UTF8Encoding.throwOnInvalidBytes is unreliable and silently substitutes
        // '�' instead of throwing), and only fall back to a local code page when they are not UTF-8.
        static string ReadScriptFileSmart(string path)
        {
            var bytes = File.ReadAllBytes(path);

            // 1) Honor an explicit BOM.
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

            // 2) No BOM: if the bytes are valid UTF-8 (the common case), decode as UTF-8.
            if (IsValidUtf8(bytes))
                return new UTF8Encoding(false).GetString(bytes);

            // 3) Not UTF-8 — if the bytes are structurally valid GBK/936 (the dominant non-UTF-8
            //    case for these scripts: zh-CN Windows), decode as GBK.
            if (IsValidGbk(bytes))
            {
                CodelyLogger.LogWarning(
                    $"[ExecuteCSharpScript] '{Path.GetFileName(path)}' is not valid UTF-8; " +
                    "decoded as GBK/936. Save the file as UTF-8 to avoid encoding issues.");
                return Encoding.GetEncoding(936).GetString(bytes);
            }

            // 4) Neither UTF-8 nor GBK — encoding cannot be detected confidently (e.g. Shift-JIS,
            //    Big5, or a single-byte ANSI page). Decode with the system default as a last resort
            //    and warn LOUDLY so the result is not silently trusted.
            var fallback = Encoding.Default;
            if (fallback.CodePage == 65001) // system is itself UTF-8 — useless for non-UTF-8 bytes
                fallback = Encoding.GetEncoding(936);
            CodelyLogger.LogWarning(
                $"[ExecuteCSharpScript] Could not confidently detect the encoding of " +
                $"'{Path.GetFileName(path)}' (not UTF-8, not GBK). Decoding with {fallback.WebName} " +
                $"(cp {fallback.CodePage}) as a last resort — output may be garbled. " +
                "Save the file as UTF-8 to fix this.");
            return fallback.GetString(bytes);
        }

        // Manual UTF-8 validation — does not rely on UTF8Encoding throwing (Mono does not).
        static bool IsValidUtf8(byte[] bytes)
        {
            int i = 0, n = bytes.Length;
            while (i < n)
            {
                byte b = bytes[i];
                if (b <= 0x7F) { i++; continue; }

                int extra;
                if ((b & 0xE0) == 0xC0) { extra = 1; if (b < 0xC2) return false; }      // 2-byte, reject overlong
                else if ((b & 0xF0) == 0xE0) { extra = 2; }                              // 3-byte
                else if ((b & 0xF8) == 0xF0) { extra = 3; if (b > 0xF4) return false; }  // 4-byte, reject > U+10FFFF
                else return false;                                                       // lone continuation / invalid lead

                if (i + extra >= n) return false;                                        // truncated sequence
                for (int j = 1; j <= extra; j++)
                    if ((bytes[i + j] & 0xC0) != 0x80) return false;                     // bad continuation byte

                i += extra + 1;
            }
            return true;
        }

        // Manual GBK/936 structural validation — does not rely on the decoder throwing (Mono does not).
        // GBK: single bytes 0x00-0x7F (ASCII) and 0x80 (euro in cp936); double bytes have a lead
        // byte 0x81-0xFE followed by a trailing byte 0x40-0x7E or 0x80-0xFE.
        static bool IsValidGbk(byte[] bytes)
        {
            int i = 0, n = bytes.Length;
            while (i < n)
            {
                byte b = bytes[i];
                if (b <= 0x7F || b == 0x80) { i++; continue; }  // ASCII / euro
                if (b == 0xFF) return false;                    // not a valid lead byte

                if (i + 1 >= n) return false;                   // dangling lead byte
                byte t = bytes[i + 1];
                bool validTrail = (t >= 0x40 && t <= 0x7E) || (t >= 0x80 && t <= 0xFE);
                if (!validTrail) return false;

                i += 2;
            }
            return true;
        }

        // --- Script snapshots (ES-06) ---------------------------------------------
        // A snapshot exists only to debug a failure: a successful script is already in the
        // caller's transcript. The directory is the project's Temp folder — never the launcher
        // process's working directory, which is not guaranteed to be the project — and only the
        // newest MaxScriptSnapshots files are kept, so a long session cannot grow without bound.
        internal const int MaxScriptSnapshots = 20;

        /// <summary>Test seam: when set, snapshots go here instead of the project Temp folder.</summary>
        internal static string SnapshotDirectoryOverride;

        internal static string DefaultSnapshotDirectory =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Temp", "ExecutedCSharpScripts");

        static string SnapshotDirectory =>
            string.IsNullOrEmpty(SnapshotDirectoryOverride) ? DefaultSnapshotDirectory : SnapshotDirectoryOverride;

        /// <summary>
        /// The name carries a content hash: two different scripts of the same length written
        /// within the same second must not overwrite each other.
        /// </summary>
        internal static string BuildSnapshotFileName(string script, DateTime timestamp)
        {
            string hash;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var digest = sha.ComputeHash(Encoding.UTF8.GetBytes(script ?? ""));
                hash = BitConverter.ToString(digest, 0, 8).Replace("-", "").ToLowerInvariant();
            }
            return $"script_{timestamp:yyyyMMdd_HHmmss_fff}_{(script ?? "").Length}_{hash}.cs";
        }

        internal static string SaveScriptSnapshot(string script, string reason)
        {
            if (script == null)
                return null;

            try
            {
                var directory = SnapshotDirectory;
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, BuildSnapshotFileName(script, DateTime.Now));
                File.WriteAllText(path, script);
                PruneScriptSnapshots(directory, MaxScriptSnapshots);
                CodelyLogger.Log($"[ExecuteCSharpScript] Script snapshot saved ({reason}): {path}");
                return path;
            }
            catch (Exception e)
            {
                CodelyLogger.LogWarning($"[ExecuteCSharpScript] Failed to save script snapshot: {e.Message}");
                return null;
            }
        }

        /// <summary>Keeps the newest <paramref name="keep"/> snapshots, deleting the rest.</summary>
        internal static void PruneScriptSnapshots(string directory, int keep)
        {
            try
            {
                var files = new DirectoryInfo(directory).GetFiles("script_*.cs");
                if (files.Length <= keep)
                    return;

                var ordered = files
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ThenByDescending(f => f.Name, StringComparer.Ordinal)
                    .ToList();
                int failed = 0;
                for (int i = keep; i < ordered.Count; i++)
                {
                    try { ordered[i].Delete(); }
                    catch (Exception) { failed++; }
                }
                if (failed > 0)
                    CodelyLogger.LogWarning(
                        $"[ExecuteCSharpScript] Could not prune {failed} old script snapshot(s).");
            }
            catch (Exception e)
            {
                CodelyLogger.LogWarning($"[ExecuteCSharpScript] Failed to prune script snapshots: {e.Message}");
            }
        }

        /// <summary>
        /// Console output captured while a script runs, plus how much of it the cap dropped.
        /// Bundled into one object so a caller cannot read the entries while dropping the fact
        /// that they are only a prefix of what the script emitted.
        /// </summary>
        sealed class LogCapture
        {
            public List<string> Entries;
            public int Omitted;
            public bool Truncated => Omitted > 0;
        }

        sealed class ScriptExecution : IDisposable
        {
            readonly long m_DeadlineTimestamp;
            readonly List<string> m_Logs = new List<string>(MaxCapturedLogs);
            readonly string m_Script;
            string m_FailureReason;
            bool m_Disposed;
            bool m_CapturingLogs;
            int m_OmittedLogs;

            public ManageScreenshot.Mp4RecordingHandle Recording { get; private set; }
            public bool TimedOut => JobRunnerBase.HasReachedExecutionDeadline(m_DeadlineTimestamp);

            public ScriptExecution(string script, int timeoutSeconds, bool captureLogs,
                ManageScreenshot.Mp4RecordingHandle recording)
            {
                m_Script = script;
                Recording = recording;
                m_CapturingLogs = captureLogs;
                if (captureLogs)
                    Application.logMessageReceived += CaptureLog;

                m_DeadlineTimestamp = timeoutSeconds == 0 ? 0 :
                    System.Diagnostics.Stopwatch.GetTimestamp() +
                    timeoutSeconds * System.Diagnostics.Stopwatch.Frequency;
            }

            /// <summary>
            /// Marks this run as failed so the script text is snapshotted when the execution is
            /// released. Only the first reason is kept.
            /// </summary>
            public void NoteFailure(string reason)
            {
                if (string.IsNullOrEmpty(m_FailureReason))
                    m_FailureReason = reason ?? "script failed";
            }

            public void TransferTo(JobContext ctx)
            {
                ctx.ExecutionDeadlineTimestamp = m_DeadlineTimestamp;
                // An async job fails through the runner (its own exception, a timeout or a
                // cancel), so the outcome is only known when the context is released.
                ctx.CompletionCleanup = () =>
                {
                    if (ctx.Failed)
                        NoteFailure("script execution failed");
                    Dispose();
                };
            }

            public LogCapture StopLogCapture()
            {
                if (m_CapturingLogs)
                {
                    Application.logMessageReceived -= CaptureLog;
                    m_CapturingLogs = false;
                }
                return new LogCapture { Entries = m_Logs, Omitted = m_OmittedLogs };
            }

            public bool IsRecordingPending => Recording != null &&
                ManageScreenshot.GetGameViewMp4RecordingStatus(Recording) ==
                    ManageScreenshot.Mp4RecordingStatus.Pending;

            public object CollectRecording()
            {
                if (Recording == null)
                    return null;
                var response = ManageScreenshot.CollectGameViewMp4Recording(Recording);
                Recording = null;
                return response;
            }

            public void Dispose()
            {
                if (m_Disposed)
                    return;
                m_Disposed = true;
                try
                {
                    if (!string.IsNullOrEmpty(m_FailureReason))
                        SaveScriptSnapshot(m_Script, m_FailureReason);
                }
                finally
                {
                    StopLogCapture();
                    ManageScreenshot.CancelGameViewMp4Recording(Recording);
                    Recording = null;
                }
            }

            void CaptureLog(string logString, string stackTrace, LogType type)
            {
                if (!m_CapturingLogs ||
                    (!string.IsNullOrEmpty(logString) && logString.StartsWith("[ExecuteCSharpScript]")))
                    return;

                // Check the cap before building the entry: neither the StringBuilder nor the
                // resulting string should be allocated for an entry that is dropped anyway.
                if (m_Logs.Count >= MaxCapturedLogs)
                {
                    m_OmittedLogs++;
                    return;
                }

                var entry = new StringBuilder();
                entry.Append($"[{type}] {logString}");
                if ((type == LogType.Error || type == LogType.Exception) && !string.IsNullOrEmpty(stackTrace))
                    entry.Append($"\n{stackTrace}");
                m_Logs.Add(entry.ToString());
            }
        }

        // Assembly.GetName() calls get_code_base() which throws EILSEQ on Mono when the project
        // path contains non-ASCII characters (ACP=936). FullName holds the simple name before
        // the first comma and never touches the code base.
        internal static string GetAssemblySimpleName(Assembly asm)
        {
            var fullName = asm.FullName ?? "";
            var comma = fullName.IndexOf(',');
            return comma >= 0 ? fullName.Substring(0, comma) : fullName;
        }

        // Builds the response returned for a successfully executed one-shot script — whether it
        // completed synchronously or (via ScheduleTask/ScheduleCoroutine) on a later frame. `stopwatch`
        // was started when the command came in, so elapsed_ms is the real end-to-end time either way.
        static object BuildScriptSuccessResponse(object result, LogCapture logs,
            System.Diagnostics.Stopwatch stopwatch, string summary, object recordingResponse = null)
        {
            // The response cap saves the original string before it builds the inline preview.
            var formatted = result as string ?? FormatResultValue(result);
            var data = new Dictionary<string, object>
            {
                { "result", formatted },
                { "elapsed_ms", stopwatch.ElapsedMilliseconds },
                { "logs", logs.Entries },
                { "log_count", logs.Entries.Count },
            };
            if (logs.Truncated)
            {
                // Distinct from ResponseSizeCap's logs_truncated: that one reports entries
                // dropped while serializing a response which already held them in memory.
                data["logs_capture_truncated"] = true;
                data["logs_omitted"] = logs.Omitted;
            }
            if (result is string text && text.Length > k_MaxResultChars)
                data["original_result_chars"] = text.Length;

            if (!string.IsNullOrEmpty(summary))
                data["summary"] = summary;

            if (recordingResponse is Dictionary<string, object> recording)
            {
                bool recordingSucceeded =
                    recording.TryGetValue("success", out object success) &&
                    success is bool succeeded &&
                    succeeded;
                if (!recordingSucceeded)
                {
                    string failureMessage = recording.TryGetValue("message", out object failure)
                        ? failure?.ToString()
                        : "unknown recording error";
                    return Response.Error(
                        $"C# script executed successfully, but Game View MP4 recording failed: {failureMessage}");
                }

                data["recording"] = recording.TryGetValue("data", out object recordingData)
                    ? recordingData
                    : recording;
            }

            // The value is returned once, in data.result: inlining it here as well doubled the
            // reply and could push a large result past the response size cap.
            var message = string.IsNullOrEmpty(formatted)
                ? "C# script executed successfully."
                : "C# script executed successfully. Result is in data.result.";
            return Response.Success(message, data);
        }

        static JobContext ScheduleRecordingCompletion(
            object result, ScriptExecution execution, System.Diagnostics.Stopwatch stopwatch,
            string summary)
        {
            var ctx = CreateCoroutineJob();
            execution.TransferTo(ctx);

            IEnumerator Wrapper()
            {
                while (execution.IsRecordingPending)
                    yield return null;

                CompleteScriptJob(ctx, result, execution, stopwatch, summary);
            }

            CoroutineRunner.RunJob(ctx, Wrapper());
            return ctx;
        }

        static void CompleteScriptJob(JobContext ctx, object result, ScriptExecution execution,
            System.Diagnostics.Stopwatch stopwatch, string summary)
        {
            if (execution.TimedOut)
                return; // The runner settles the timeout before delivering the outcome.

            var response = BuildScriptSuccessResponse(
                result, execution.StopLogCapture(), stopwatch, summary, execution.CollectRecording());
            if (response is IDictionary dictionary && Equals(dictionary["success"], false))
                ctx.SetError(response);
            else
                ctx.SetResult(response);
        }

        // Builds the response returned when a script fails. Compile failures have structured
        // diagnostics; the compatible CLI keeps success:false when data is present.
        static object BuildScriptFailureResponse(Exception e, LogCapture logs)
        {
            var enhancedError = ReplGuard.EnhanceError(e);
            // A compile error is about the script; the bridge's call stack adds nothing but size.
            // A runtime failure keeps its trace, which locates the throw inside the script.
            // The failure reply keeps only a bounded prefix of this message, and exception text can
            // itself outrun that prefix. State the capture loss ahead of the exception so the count
            // is never the part that gets cut.
            var message = e is ScriptCompilationException
                ? $"C# script execution failed: {enhancedError}"
                : $"C# script execution failed: {enhancedError}\n{SafeGetStackTrace(e)}";
            if (logs != null && logs.Entries.Count > 0)
            {
                const int inlineLogBudget = 4 * 1024;
                int inlineLogBytes = 0;
                string archive = null;
                foreach (string log in logs.Entries)
                {
                    // Per-entry quotes account for the joined string's quotes and escaped newlines.
                    if (log.Length <= inlineLogBudget - inlineLogBytes)
                        inlineLogBytes += Encoding.UTF8.GetByteCount(Codely.Newtonsoft.Json.JsonConvert.ToString(log));
                    else
                        inlineLogBytes = inlineLogBudget + 1;
                    if (inlineLogBytes <= inlineLogBudget)
                        continue;

                    archive = ResponseSizeCap.TryArchiveScriptFailureLogs(logs.Entries);
                    break;
                }
                message = archive == null
                    ? message + "\n\nLogs:\n" + string.Join("\n", logs.Entries)
                    : archive + "\n\n" + message;
            }
            if (logs != null && logs.Truncated)
                message = $"Log capture stopped at {MaxCapturedLogs} entries; "
                    + $"{logs.Omitted} further log entries were dropped.\n\n" + message;
            if (e is ScriptCompilationException compileError)
                return Response.ErrorWithCode("script_compile_failed", message, compileError.Details);
            var failure = (Dictionary<string, object>)Response.ErrorWithCode("script_runtime_failed", message);
            // Clients prefer error when present. Let them fall back to the complete
            // diagnostic in message without carrying a second copy on the wire.
            failure.Remove("error");
            return failure;
        }

        static JobContext ScheduleTask(
            Task task, ScriptExecution execution, System.Diagnostics.Stopwatch stopwatch,
            string summary)
        {
            var ctx = CreateTaskJob();
            execution.TransferTo(ctx);
            // The runner only polls TryComplete, so tell it whether the script's Task is still
            // going when a timeout or cancel ends the job — it cannot be stopped from outside.
            ctx.WorkStillRunning = () => !task.IsCompleted;
            ctx.ObserveStillRunningTimeout = () => DetachedJobs.ObserveTimedOutScriptTask(ctx.ParentJobId, task);

            // If the runner times out, this continuation only observes the eventual fault.
            // It never touches the job outcome or its resources.
            ObserveAbandonedTaskFault(task);
            AsyncTaskRunner.RunPolledJob(ctx, TryComplete);
            return ctx;

            bool TryComplete()
            {
                if (!task.IsCompleted)
                    return false;

                var logs = execution.StopLogCapture();
                try
                {
                    task.GetAwaiter().GetResult(); // IsCompleted guarantees this won't block.
                    if (execution.IsRecordingPending)
                        return false;
                    CompleteScriptJob(ctx, GetTaskResult(task), execution, stopwatch, summary);
                }
                catch (Exception e)
                {
                    ctx.SetError(BuildScriptFailureResponse(e, logs));
                }
                return true;
            }
        }

        static void ObserveAbandonedTaskFault(Task task)
            => task.ContinueWith(faulted => { _ = faulted.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);

        // Extracts Task<T>.Result via reflection (T is unknown at compile time). A non-generic Task
        // has no result → null. Only called after the Task has completed successfully.
        static object GetTaskResult(Task task)
        {
            var type = task.GetType();
            if (!type.IsGenericType)
                return null;

            var result = type.GetProperty("Result")?.GetValue(task);

            // A non-generic `async Task` is really a Task<VoidTaskResult> at runtime, so Result is
            // the internal VoidTaskResult sentinel — not a user value. Report it as an empty result
            // (compare by name; the type is internal and can't be referenced directly).
            if (result != null && result.GetType().FullName == "System.Threading.Tasks.VoidTaskResult")
                return "";

            return result;
        }

        // Drives a coroutine the script returned on the CoroutineRunner (one MoveNext per frame).
        // CoroutineRunner nests yielded IEnumerators, so `yield return routine` runs it to completion.
        static JobContext ScheduleCoroutine(IEnumerator routine, ScriptExecution execution,
            System.Diagnostics.Stopwatch stopwatch, string summary)
        {
            var ctx = CreateCoroutineJob();
            execution.TransferTo(ctx);
            ctx.FormatExecutionFailure = error => BuildScriptFailureResponse(error, execution.StopLogCapture());

            IEnumerator Wrapper()
            {
                yield return routine;
                execution.StopLogCapture();
                while (execution.IsRecordingPending)
                    yield return null;

                CompleteScriptJob(ctx, null, execution, stopwatch, summary);
            }

            CoroutineRunner.RunJob(ctx, Wrapper());
            return ctx;
        }
    }
}
