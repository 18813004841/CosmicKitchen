using System;
using System.Collections.Generic;
using System.Linq;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityTcp.Editor.Helpers;
using UnityTcp.Editor.Native;
using UnityTcp.Editor.Tools;
using UnityTcp.Editor.Tools.Jobs;

namespace UnityTcp.Editor
{
    /// <summary>
    /// Command structure for JSON deserialization
    /// </summary>
    public class Command
    {
        public string type { get; set; }
        public JObject @params { get; set; }
    }

    public class Notification
    {
        public string notification_type { get; set; }
        public JObject payload { get; set; }
    }

    [InitializeOnLoad]
    public static partial class UnityTcpBridge
    {
        private static bool isRunning = false;
        private static bool stopInProgress;
        private static bool startAfterStop;
        // SessionState (not EditorPrefs): a manual stop must survive domain reloads but be
        // forgotten when the editor process exits, so a relaunch starts the bridge again.
        private const string ManualStopKey = "UnityTcp.ManualStop";
        private const string ResumeAfterReloadKey = "UnityTcp.ResumeAfterReload";
        private const string ResumeAfterPackageUpdateKey = "UnityTcp.ResumeAfterPackageUpdate";
        public static event Action OnClientPlatformsChanged;
        // Heartbeat file writing lives entirely in native (configured via
        // NativeUnityTcpBridgeHost.StartOrAttach); this just gates how often
        // C# refreshes the NWB stream_port native doesn't know on its own.
        private static double nextStreamPortSyncAt = 0.0;
        private static string serverVer = "1.0.0-beta.1";
        private static int currentUnityPort = -1;
        private const ulong MaxFrameBytes = 64UL * 1024 * 1024; // 64 MiB hard cap for framed payloads
        private const int NativePollLimitPerTick = 128;
        private static int previousConnectionCount = -1;

        // Debug helpers. CodelyLogger caches the UnityTcp.DebugLogs pref
        // (its VerboseKey), so the bridge and the logger agree on one source
        // instead of each re-reading the pref.
        private static void LogBreadcrumb(string stage)
        {
            if (CodelyLogger.VerboseEnabled)
            {
                CodelyLogger.Verbose($"[{stage}]");
            }
        }

        public static bool IsRunning => isRunning;
        public static int GetCurrentPort() => currentUnityPort;

        /// <summary>
        /// Get all connected clients with their platform types
        /// </summary>
        public static Dictionary<string, string> GetConnectedClients()
        {
            if (!isRunning)
            {
                return new Dictionary<string, string>();
            }

            return NativeUnityTcpBridgeHost.GetConnectedClients();
        }



        static UnityTcpBridge()
        {
            // Initialize main thread ID for safe thread checks
            MainThreadHelper.InitializeMainThreadId();

#if UNITY_2020_1_OR_NEWER
            // Keep this subscription even when auto-start is disabled, so an
            // explicitly started bridge can resume after a package update.
            UnityEditor.PackageManager.Events.registeredPackages -= OnPackagesRegistered;
            UnityEditor.PackageManager.Events.registeredPackages += OnPackagesRegistered;
#endif

            // Auto-start eligibility does not revoke an already-running bridge's
            // reload lifecycle (including explicit starts in secondary Editors).
            if (EditorAutomationGuard.ShouldSkipBridgeAutoStart()
                && !SessionState.GetBool(ResumeAfterReloadKey, false)
                && !SessionState.GetBool(ResumeAfterPackageUpdateKey, false))
            {
                return;
            }

            // Drop the pre-1.0.70 EditorPrefs flag, which would otherwise keep the bridge
            // stopped forever for anyone who manually stopped it on an older version.
            EditorPrefs.DeleteKey(ManualStopKey);

            // Respect manual stop across domain reloads (cleared on editor relaunch).
            if (!SessionState.GetBool(ManualStopKey, false))
            {
                Start();
            }

        }

#if UNITY_2020_1_OR_NEWER
        // A package update with no script or assembly changes may not reload
        // the domain, so InitializeOnLoad is not invoked. In that case, restart
        // the bridge here after NativeDllLoader unloads it. If a reload does
        // occur, InitializeOnLoad attempts startup; this callback retries on
        // the next tick only if the resume marker remains set.
        private static void OnPackagesRegistered(UnityEditor.PackageManager.PackageRegistrationEventArgs _)
        {
            if (!SessionState.GetBool(ResumeAfterPackageUpdateKey, false)
                && !BridgeUpdateRestartPrompt.IsPending())
                return;

            // A delayCall from the old domain is dropped if a reload follows.
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(ResumeAfterPackageUpdateKey, false)
                    && !isRunning && !SessionState.GetBool(ManualStopKey, false))
                    Start();
                BridgeUpdateRestartPrompt.TryShowPendingPrompt();
            };
        }
#endif

        private static void OnNativeDllUnload(string reason)
        {
            bool resume = reason == "package_updating" && isRunning;
            Stop(reason: reason);
            if (resume)
                SessionState.SetBool(ResumeAfterPackageUpdateKey, true);
        }

        private static void OnEditorQuitting()
        {
            Stop(reason: "unity_quit");
        }

        public static void Start()
        {
            // A job can request a restart while its own runner still needs the native queue.
            if (stopInProgress)
            {
                startAfterStop = true;
                return;
            }

            // Clear any prior manual-stop so the bridge can run (and survive future domain reloads).
            SessionState.EraseBool(ManualStopKey);

            // isRunning is guarded first to short-circuit the IsRunning() call (requires DLL loaded).
            if (isRunning && NativeUnityTcpBridgeHost.IsRunning())
            {
                if (CodelyLogger.VerboseEnabled)
                    CodelyLogger.Log($"<b><color=#2EA3FF>Codely-Bridge</color></b>: UnityTcpBridge already running on port {currentUnityPort}");
                return;
            }

            try
            {
                int initialStreamPort = 0;
                initialStreamPort = NativeWindowBridgeHost.GetBoundPort();

                // Unified native bridge: one TCP listener serves both commands and notifications.
                // StartOrAttach loads the DLL if needed and handles the already-running case
                // natively, and (re)configures the native heartbeat writer in the same call —
                // idempotent, so safe to pass every time even on a post-reload reattach.
                if (!NativeUnityTcpBridgeHost.StartOrAttach(
                        0, (int)MaxFrameBytes,
                        PortManager.GetRegistryFilePath(), Application.dataPath, 500, initialStreamPort,
                        out int boundPort))
                    throw new Exception("Native Codely Bridge failed to start.");

                currentUnityPort = boundPort;
                isRunning = true;
                previousConnectionCount = NativeUnityTcpBridgeHost.GetConnectionCount();

                // Force DetachedJobs' static init here, on the main thread — its Load() reads
                // SessionState, a main-thread-only API. Once the pump starts, a manage_job
                // command on the worker thread could otherwise be the store's first toucher
                // and silently lose everything persisted across the last reload.
                DetachedJobs.EnsureLoaded();
                // Restore and reconcile jobs before the worker can serve manage_job.
                StepJobRunner.EnsureInitialized();

                // A modal dialog may block afterAssemblyReload.
                // Initialize DialogWatcher on Unity's main thread before starting the command worker;
                // otherwise its static initialization could run on the worker thread.
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(
                    typeof(DialogWatcher).TypeHandle);

                // Fetch commands off the main thread and execute background-eligible ones
                // (manage_job/manage_dialog) on the pump's worker thread; everything else is
                // drained from the pump's main-thread queue in ProcessCommands.
                BackgroundCommandPump.Start(
                    NativeUnityTcpBridgeHost.TryDequeueCommand,
                    ProcessBackgroundCommand,
                    RespondQueuedError,
                    RespondQueuedErrorWithCode);

                EditorApplication.update -= ProcessCommands;
                EditorApplication.update += ProcessCommands;
                AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
                AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
                AssemblyReloadEvents.afterAssemblyReload  -= OnAfterAssemblyReload;
                AssemblyReloadEvents.afterAssemblyReload  += OnAfterAssemblyReload;
                EditorApplication.quitting -= OnEditorQuitting;
                EditorApplication.quitting += OnEditorQuitting;
                EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
                Native.NativeDllLoader.OnUnload -= OnNativeDllUnload;
                Native.NativeDllLoader.OnUnload += OnNativeDllUnload;
                nextStreamPortSyncAt = EditorApplication.timeSinceStartup + 0.5f;

                // The native gate protects the gap between managed consumers, not Unity's
                // complete reload callback sequence. At this point the new consumer and its
                // modal-dialog escape path are ready, even if afterAssemblyReload is blocked.
                CodelyLogger.Log("ResumeManagedCommandProcessing");
                NativeUnityTcpBridgeHost.ResumeManagedCommandProcessing();
                SessionState.EraseBool(ResumeAfterReloadKey);
                SessionState.EraseBool(ResumeAfterPackageUpdateKey);

                CodelyLogger.Log($"<b><color=#2EA3FF>Codely-Bridge</color></b>: Native Codely Bridge running on port {currentUnityPort}. (OS={Application.platform}, server={serverVer})");
            }
            catch (Exception ex)
            {
                isRunning = false;
                CodelyLogger.LogError($"<b><color=#2EA3FF>Codely-Bridge</color></b>: Native-only mode failed to start. {ex.Message}");
            }
        }

        // reason is surfaced in the heartbeat file while the bridge stays
        // stopped, so clients can tell why it went down. When omitted, a
        // manual stop reports "manually_stopped" and anything else the
        // generic "stopped".
        public static void Stop(bool isManualStop = false, string reason = null)
        {
            SessionState.EraseBool(ResumeAfterReloadKey);
            SessionState.EraseBool(ResumeAfterPackageUpdateKey);
            if (isManualStop)
                SessionState.SetBool(ManualStopKey, true);
            startAfterStop = false;
            if (!isRunning) return;

            isRunning = false;

            EditorApplication.update -= ProcessCommands;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.afterAssemblyReload  -= OnAfterAssemblyReload;
            EditorApplication.quitting -= OnEditorQuitting;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            Native.NativeDllLoader.OnUnload -= OnNativeDllUnload;

            const string cancelReason = "Bridge stopped while command was queued.";
            // Stop the fetch thread, then let both runners enqueue their outcomes before
            // releasing the native queue. Stop can be called from the job being advanced.
            BackgroundCommandPump.Stop(cancelReason);
            string stopReason = reason ?? (isManualStop ? "manually_stopped" : null);
            stopInProgress = true;
            AsyncTaskRunner.CancelAllThen(cancelReason, () =>
                CoroutineRunner.CancelAllThen(cancelReason, () => FinishStop(stopReason)));
        }

        private static void FinishStop(string stopReason)
        {
            bool restart;
            try
            {
                // Retire step jobs and clear their persisted state before stopping the listener.
                StepJobRunner.CancelAll("Bridge stopped while step job was running.");
                // Native writes the final heartbeat as it stops the listener.
                NativeUnityTcpBridgeHost.StopServer(stopReason);
                currentUnityPort = -1;

                if (CodelyLogger.VerboseEnabled) CodelyLogger.Log("<b><color=#2EA3FF>Codely-Bridge</color></b>: UnityTcpBridge stopped.");
            }
            finally
            {
                restart = startAfterStop;
                startAfterStop = false;
                stopInProgress = false;
            }

            if (restart) Start();
        }

        private static void DrainPendingCommandsWithError(string reason, bool domainReload = false)
        {
            // Fail any in-flight async-runner jobs on their request ids so nothing is left hanging.
            AsyncTaskRunner.CancelAll(reason, domainReload);
            CoroutineRunner.CancelAll(reason, domainReload);
        }

        private static void ProcessCommands()
        {
            if (!isRunning) return;

            if (!NativeUnityTcpBridgeHost.IsRunning())
            {
                // The native server died out from under us — run the full teardown rather than
                // just flipping the flag, which would leave the pump's threads running, step
                // jobs never ticked (their clients hanging), and a later Stop() a no-op behind
                // its !isRunning early-return.
                Stop(reason: "native_stopped");
                return;
            }

            int polled = 0;
            if (BackgroundCommandPump.IsRunning)
            {
                // The pump's fetch thread owns the native dequeue; the main thread only drains
                // the queue of commands routed to it.
                while (polled < NativePollLimitPerTick
                       && BackgroundCommandPump.TryDequeueForMainThread(out ulong requestId, out string commandText))
                {
                    polled++;
                    ProcessSingleCommand(requestId, commandText);
                }
            }
            else
            {
                // Fallback when the pump could not start (thread creation failed): poll native
                // directly, as before the pump existed. Still gated — a fetch thread abandoned
                // by a timed-out pump stop may be stuck inside the native dequeue, which is not
                // safe to call concurrently.
                while (polled < NativePollLimitPerTick
                       && BackgroundCommandPump.GatedTryDequeue(
                              NativeUnityTcpBridgeHost.TryDequeueCommand,
                              out ulong requestId, out string commandText))
                {
                    polled++;
                    ProcessSingleCommand(requestId, commandText);
                }
            }

            double now = EditorApplication.timeSinceStartup;
            if (now >= nextStreamPortSyncAt)
            {
                NativeUnityTcpBridgeHost.SetStreamPort(NativeWindowBridgeHost.GetBoundPort());

                nextStreamPortSyncAt = now + 0.5f;
            }

            NotifyClientPlatformChangesIfNeeded();

            // Advance async jobs (Tasks / coroutines) and enqueue responses for finished ones.
            AsyncTaskRunner.Tick();
            CoroutineRunner.Tick();
            // Step jobs advance one step per frame and survive domain reloads, so they are ticked
            // here but deliberately left out of DrainPendingCommandsWithError.
            StepJobRunner.Tick();
            // DetachedJobs may have been mutated from the pump's worker thread (detach, status
            // collection); persistence is main-thread only, so flush its dirty state here.
            DetachedJobs.FlushIfDirty();
        }

        private static void ProcessSingleCommand(ulong requestId, string commandText)
        {
            if (!NativeUnityTcpBridgeHost.TryBeginCommand(requestId)) return;
            DispatchCommandText(requestId, commandText, NativeUnityTcpBridgeHost.EnqueueResponse);
        }

        // Executes one main-thread command and hands each reply to `reply` with the canonical
        // command type it answers, or null when the reply cannot be attributed to a parsed
        // command. The transport needs that type to decide the size cap, so the reply sink is a
        // parameter: tests pass a recording sink and check the exact type the transport receives.
        internal static void DispatchCommandText(
            ulong requestId, string commandText, Func<ulong, string, string, bool> reply)
        {
            commandText = commandText?.Trim();

            if (string.IsNullOrEmpty(commandText))
            {
                reply(requestId, JsonConvert.SerializeObject(Response.Error("Empty command received")), null);
                return;
            }

            // One JSON tree for the shape check, and the original text for the binding: a valid
            // request costs the same two parses it did before this check existed (the parse here
            // replaces the earlier IsValidJson one), and DeserializeObject keeps binding exactly
            // as it always has. Binding from the tree instead is not equivalent — a boolean `type`
            // comes back as "True" from a JValue but as "true" from the reader.
            //
            // It runs inside the try: the native admission check has already claimed this request
            // id, so a throw here would leave the client waiting for its own timeout with no reply
            // at all. A shape the protocol forbids, and any binding failure, answer like any other
            // failure instead of escaping into the editor update loop.
            Command command = null;
            try
            {
                if (!JsonCommandHelper.TryParseJson(commandText, out JToken envelope))
                {
                    reply(requestId, JsonConvert.SerializeObject(Response.Error("Invalid JSON format", new
                    {
                        receivedText = commandText.Length > 50 ? commandText.Substring(0, 50) + "..." : commandText
                    })), null);
                    return;
                }

                if (!TryValidateCommandEnvelope(envelope, out string shapeError))
                {
                    reply(requestId, JsonConvert.SerializeObject(
                        Response.ErrorWithCode("invalid_request_shape", shapeError, null)), null);
                    return;
                }

                command = JsonConvert.DeserializeObject<Command>(commandText);
                if (command == null)
                {
                    reply(requestId, JsonConvert.SerializeObject(Response.Error("Command deserialized to null")), null);
                    return;
                }

                // Canonicalize aliases at the entry point so every downstream identity —
                // CommandContext, job names, response metadata — matches the canonical
                // command regardless of whether the client sent an alias.
                command.type = ListTools.ResolveTypeAlias(command.type);
                // Expose the request id to the handler (so async tools can start a runner job on
                // it) without changing the HandleCommand(JObject) prototype.
                CommandContext.Set(requestId, command.type);
                // A null response means the handler started an async runner job that will enqueue
                // the real response later (see JobContext / CoroutineRunner).
                var response = ExecuteCommand(command);
                if (response != null)
                    reply(requestId, response, command.type);
            }
            catch (Exception ex)
            {
                CodelyLogger.LogError($"Error processing command: {ex.Message}\n{ex.StackTrace}");
                reply(requestId, JsonConvert.SerializeObject(Response.Error(ex.Message, new
                {
                    commandType = command?.type,
                    stackTrace = ex.StackTrace
                })), null);
            }
            finally
            {
                CommandContext.Clear();
            }
        }

        /// <summary>
        /// Rejects the envelope shapes the protocol forbids, reading the tree the caller already
        /// parsed (<see cref="JsonCommandHelper.TryParseJson"/>), so the check costs no extra
        /// parse.
        ///
        /// <c>params</c> must be a JSON object (or absent/null). A non-object root or a
        /// non-object <c>params</c> used to throw out of the dispatch, and because the native
        /// admission check had already claimed the request id, no reply was ever sent: the
        /// client waited out its own timeout while the editor logged an unhandled exception.
        ///
        /// Any other <c>params</c> type is rejected, including an empty array: every command
        /// sent that way failed to answer before this check existed, so no working client can
        /// depend on it, and running a command with defaults it did not ask for is worse than
        /// telling the caller its envelope is wrong.
        /// </summary>
        /// <returns>False with a caller-facing <paramref name="error"/> describing the shape
        /// problem; the reply then carries <c>invalid_request_shape</c>.</returns>
        private static bool TryValidateCommandEnvelope(JToken envelope, out string error)
        {
            error = null;

            if (!(envelope is JObject root))
            {
                error = "The request must be a JSON object such as " +
                        "{\"type\":\"read_console\",\"params\":{\"action\":\"get\"}}. " +
                        $"Received a JSON {DescribeTokenType(envelope.Type)}.";
                return false;
            }

            JToken parameters = root["params"];
            if (parameters != null
                && parameters.Type != JTokenType.Object
                && parameters.Type != JTokenType.Null)
            {
                error = "'params' must be a JSON object (or omitted). " +
                        $"Received a JSON {DescribeTokenType(parameters.Type)}.";
                return false;
            }

            return true;
        }

        private static string DescribeTokenType(JTokenType type)
        {
            switch (type)
            {
                case JTokenType.Object: return "object";
                case JTokenType.Array: return "array";
                case JTokenType.String: return "string";
                case JTokenType.Integer:
                case JTokenType.Float: return "number";
                case JTokenType.Boolean: return "boolean";
                case JTokenType.Null: return "null";
                default: return type.ToString().ToLowerInvariant();
            }
        }

        // Answers a command the pump fetched but will never execute (pump stopped, worker crash).
        private static void RespondQueuedError(ulong requestId, string reason)
            => NativeUnityTcpBridgeHost.EnqueueResponse(
                requestId, JsonConvert.SerializeObject(Response.Error(reason)));

        // The pump's token-coded failure seam (the stall watchdog's overdue-job timeout): the
        // stable code and the human-readable message stay separate through one serialization,
        // so the client's "code" field is the token, not text or a wrapped envelope.
        private static void RespondQueuedErrorWithCode(ulong requestId, string code, string message)
        {
            if (!NativeUnityTcpBridgeHost.EnqueueResponse(
                    requestId, BuildWatchdogTimeoutResponseJson(code, message)))
                // The claim already happened and the pending marker is set, so the late result
                // stays collectable — but without this line a dropped frame would leave the
                // client waiting on its own timeout with no pointer to manage_job.
                CodelyLogger.LogWarning(
                    $"[UnityTcpBridge] Watchdog timeout for request {requestId} could not be enqueued; " +
                    "the late result remains collectable via manage_job.");
        }

        // Internal (not private), following the ExecuteCommand precedent: the pump's watchdog
        // test pins this wire contract over InternalsVisibleTo. The envelope is the
        // three-argument ErrorWithCode with no data: "error" mirrors the readable message
        // because the CLI's generic failure projection prefers error over message — with
        // error = code (the two-argument shape) the model would only ever see the token and
        // lose the manage_job collection pointer it needs to poll the still-running job;
        // "code" stays the stable token clients branch on; and no data keeps the
        // message-only shape older clients still render as a failure.
        internal static string BuildWatchdogTimeoutResponseJson(string code, string message)
            => JsonConvert.SerializeObject(Response.ErrorWithCode(code, message, null));

        // Runs on the BackgroundCommandPump worker thread. Only commands BackgroundCommandPump.RunsInBackground
        // admitted arrive here — manage_job (thread-safe job control) and manage_dialog (clicks
        // a dialog that is blocking the main thread). Anything else is answered with an error
        // rather than risking a Unity API call off the main thread. The response envelope
        // matches the main-thread path (ExecuteCommand).
        private static void ProcessBackgroundCommand(ulong requestId, string commandText)
        {
            if (!NativeUnityTcpBridgeHost.TryBeginCommand(requestId)) return;

            string responseJson;
            try
            {
                var command = JsonConvert.DeserializeObject<Command>(commandText);
                var paramsObject = command?.@params ?? new JObject();

                // The pump admits catalog aliases, so canonicalize here too — an alias must
                // reach the same executor (and the same CommandContext type) as its canonical
                // name.
                var type = string.IsNullOrEmpty(command?.type)
                    ? null
                    : ListTools.ResolveTypeAlias(command.type);
                if (type == "manage_job" || type == "manage_dialog")
                {
                    CommandContext.Set(requestId, type);
                    try
                    {
                        object result = type == "manage_job"
                            ? ManageJob.HandleCommand(paramsObject)
                            : ManageDialog.HandleCommand(paramsObject);
                        responseJson = JsonConvert.SerializeObject(
                            Response.Success("Command executed successfully", result));
                    }
                    finally
                    {
                        CommandContext.Clear();
                    }
                }
                else
                {
                    responseJson = JsonConvert.SerializeObject(Response.Error(
                        $"Command '{command?.type}' cannot run on the background executor."));
                }
            }
            catch (Exception ex)
            {
                responseJson = JsonConvert.SerializeObject(Response.Error(ex.Message));
            }
            NativeUnityTcpBridgeHost.EnqueueResponse(requestId, responseJson);
        }

        private static void NotifyClientPlatformChangesIfNeeded()
        {
            int current = NativeUnityTcpBridgeHost.GetConnectionCount();
            if (current != previousConnectionCount)
            {
                previousConnectionCount = current;
                try
                {
                    OnClientPlatformsChanged?.Invoke();
                }
                catch
                {
                    // Keep polling path resilient even if UI callbacks fail.
                }
            }
        }



        // Internal (not private): ListToolsCatalogTests pins the unified error-path
        // wire contract over InternalsVisibleTo.
        internal static string ExecuteCommand(Command command)
        {
            try
            {
                if (string.IsNullOrEmpty(command.type))
                {
                    var errorResponse = Response.Error("Command type cannot be empty",
                        "A valid command type is required for processing");
                    return JsonConvert.SerializeObject(errorResponse);
                }

                // Resolve catalog aliases (e.g. "eval" → "execute_csharp_script") so
                // any documented alias is as callable as the canonical type. The
                // write guard and the dispatch switch below key on canonical names.
                command.type = ListTools.ResolveTypeAlias(command.type);

                // Use JObject for parameters as the new handlers likely expect this
                JObject paramsObject = command.@params ?? new JObject();
                string action = paramsObject["action"]?.ToString();

                // Central Play Mode write guard. Clients are stateless and rely on
                // the bridge to reject writes while in Play/Paused mode; handlers
                // may additionally enforce stricter rules of their own.
                var writeBlocked = WriteGuard.CheckCommandWriteAllowed(command.type, action);
                if (writeBlocked != null)
                {
                    // The guard returns a complete failure response. Wrapping it in another
                    // Response.Error used to nest it one level down, so clients read the
                    // generic "Command blocked by write guard" token and lost the readable
                    // reason that lives in the guard's message.
                    return JsonConvert.SerializeObject(writeBlocked);
                }

                // Route command based on the tool structure from the existing project
                object result;
                switch (command.type)
                {
                    case "manage_gameobject":
                        // Keep find for #GameObject/ completion, prompt references, and ACP object queries.
                        result = ManageGameObject.HandleCommand(paramsObject);
                        break;
                    case "manage_scene":
                        // An ACP object context request with no query needs get_hierarchy.
                        result = ManageScene.HandleCommand(paramsObject);
                        break;
                    case "manage_editor":
                        result = ManageEditor.HandleCommand(paramsObject);
                        break;
                    case "manage_shader":
                        result = ManageShader.HandleCommand(paramsObject);
                        break;
                    case "manage_guid":
                        result = ManageGuid.HandleCommand(paramsObject);
                        break;
                    case "read_console":
                        result = ReadConsole.HandleCommand(paramsObject);
                        break;
                    case "execute_menu_item":
                        result = ExecuteMenuItem.HandleCommand(paramsObject);
                        break;
                    case "execute_csharp_script":
                        result = ExecuteCSharpScript.HandleCommand(paramsObject);
                        // Keep the message-only failure envelope even when archiving the
                        // logs makes it small enough to pass through the cap as-is.
                        if (result is Dictionary<string, object> scriptReply &&
                            !scriptReply.ContainsKey("data") &&
                            scriptReply.TryGetValue("success", out object scriptSucceeded) &&
                            Equals(scriptSucceeded, false))
                            return JsonConvert.SerializeObject(scriptReply);
                        break;
                    case "exec_editor_script":
                        result = ExecuteScriptCommand.HandleEditorScript(paramsObject);
                        break;
                    case "exec_runtime_script":
                        result = ExecuteScriptCommand.HandleRuntimeScript(paramsObject);
                        break;
                    case "manage_package":
                        result = ManagePackage.HandleCommand(paramsObject);
                        break;
                    case "manage_bake":
                        result = ManageBake.HandleCommand(paramsObject);
                        break;
                    case "execute_custom_tool":
                        result = ExecuteCustomTool.HandleCommand(paramsObject);
                        break;
                    case "get_app_editor_actions":
                        result = AppEditorActions.GetActionsInfo();
                        break;
                    case "execute_app_editor_action":
                        result = AppEditorActions.HandleCommand(paramsObject);
                        break;
                    case "get_custom_tools":
                        result = ExecuteCustomTool.GetCustomToolsInfo();
                        break;
                    case "_internal_refresh_app_editor_support":
                        result = StepJobRunner.Start(CommandContext.RequestId, CommandContext.CommandType,
                            new RefreshAppEditorSupportJob(), timeoutSeconds: 30);
                        break;
                    case "_internal_list_app_editor_support_packages":
                        result = AppEditorSupportPackages.ListRegistered(paramsObject);
                        break;
                    case "_internal_asset_listening":
                        result = _InternalAssetListening.HandleCommand(paramsObject);
                        break;
                    case "manage_window_bridge":
                        result = ManageWindowBridge.HandleCommand(paramsObject);
                        break;
                    case "manage_gameview":
                        result = ManageGameView.HandleCommand(paramsObject);
                        break;
                    case "manage_screenshot":
                        result = ManageScreenshot.HandleCommand(paramsObject);
                        break;
                    case "manage_input":
                        result = ManageInput.HandleCommand(paramsObject);
                        break;
                    case "manage_dialog":
                        result = ManageDialog.HandleCommand(paramsObject);
                        break;
                    // Normally runs on the pump's background worker (see ProcessBackgroundCommand);
                    // this main-thread route covers the no-pump fallback path.
                    case "manage_job":
                        result = ManageJob.HandleCommand(paramsObject);
                        break;
                    case "list_tools":
                        result = ListTools.HandleCommand(paramsObject);
                        break;
                    default:
                        // The valid-type list comes from the ListTools registry — keep that
                        // table in sync when adding a case above.
                        throw new ArgumentException(
                            $"Unknown or unsupported command type: {command.type}. " +
                            $"Valid types: {ListTools.ToolTypeList()}"
                        );
                }

                // A JobContext means the handler started an async runner job: the response will be
                // enqueued later by the runner, so don't produce one now.
                if (result is JobContext)
                    return null;

                // Convert result to success response format compatible with Response helper.
                // Responses carry only the tool's own result; editor state is an
                // explicit read (manage_editor.get_state).
                return JsonConvert.SerializeObject(
                    Response.Success("Command executed successfully", result));
            }
            catch (Exception ex)
            {
                // Log the detailed error in Unity for debugging
                CodelyLogger.LogError(
                    $"Error executing command '{command?.type ?? "Unknown"}': {ex.Message}\n{ex.StackTrace}"
                );

                // Use Response helper for consistent error format
                var response = Response.Error(ex.Message, new
                {
                    command = command?.type ?? "Unknown",
                    stackTrace = ex.StackTrace,
                    paramsSummary = command?.@params != null
                        ? JsonCommandHelper.GetParamsSummary(command.@params)
                        : "No parameters"
                });
                return JsonConvert.SerializeObject(response);
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
            {
                // Fail in-flight jobs before Unity tears down play-mode objects — otherwise the
                // runners would advance coroutines against destroyed objects.
                DrainPendingCommandsWithError("Play mode exiting.");
            }
        }

        // Heartbeat/status helpers
        private static void OnBeforeAssemblyReload()
        {
            if (isRunning)
                SessionState.SetBool(ResumeAfterReloadKey, true);

            CodelyLogger.Log("PauseManagedCommandProcessing");
            NativeUnityTcpBridgeHost.PauseManagedCommandProcessing();
            // The pump's threads and delegates die with this domain. Native has restored the
            // leases, so discard only the managed queue copies without answering them.
            BackgroundCommandPump.StopForReload();
            DrainPendingCommandsWithError("C# is performing domain reloading.", domainReload: true);
            // The cancels above recorded outcomes for any detached jobs; persist them here
            // explicitly instead of relying on DetachedJobs' own beforeAssemblyReload
            // subscriber, whose order relative to this one is unspecified.
            DetachedJobs.FlushIfDirty();
        }

        private static void OnAfterAssemblyReload()
        {
            // Reset custom tool registry so the next call rescans the reloaded domain.
            ExecuteCustomTool.InvalidateCache();
            AppEditorActions.InvalidateCache();
        }

        // ---- Notify API ---------------------------------------------------- //

        /// <summary>
        /// Broadcasts a push notification to every client that advertised CLIENT_VERSION>=2.
        /// In the unified bridge, notifications share the same socket as commands.
        /// </summary>
        /// <param name="eventType">Event type identifier (e.g. "scene_changed").</param>
        /// <param name="payload">Optional payload object; serialized to JSON.</param>
        /// <returns>True if the notification was enqueued to at least one client.</returns>
        public static bool NotifyAll(string eventType, JObject payload = null)
        {
            if (!isRunning || string.IsNullOrWhiteSpace(eventType))
                return false;

            string json = JsonConvert.SerializeObject(new Notification { notification_type = eventType, payload = payload });
            return NativeUnityTcpBridgeHost.NotifyAll(json);
        }
    }
}
