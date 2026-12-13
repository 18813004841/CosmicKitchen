using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditorInternal; // Required for tag management
using UnityEngine;
using UnityTcp.Editor.Helpers; // For Response class
using UnityTcp.Editor.Tools.Jobs;

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// Handles operations related to controlling and querying the Unity Editor state,
    /// including managing Tags and Layers, and compilation workflow.
    /// Compatible with Unity 2022.3 LTS.
    /// </summary>
    public static class ManageEditor
    {
        // Constant for starting user layer index
        private const int FirstUserLayerIndex = 8;

        // Constant for total layer count
        private const int TotalLayerCount = 32;

        // Compilation event tracking
        private static bool _compilationCallbackRegistered = false;
        private static readonly object _compilationLock = new object();

        // Compiler messages reported by the assemblies of the compilation currently in flight,
        // buffered per compilation (cleared on compilationStarted) so recovery never inspects a
        // previous build's diagnostics.
        private static readonly List<string> _currentCompilationMessages = new List<string>();

        // Whether the compilation in flight reported an Error-level assembly message. This is the
        // per-compilation failure signal: EditorUtility.scriptCompilationFailed is written by the
        // native pipeline *after* the managed TickCompilationPipeline call that raises
        // compilationFinished returns, so it still describes the previous build at this point.
        private static bool _currentCompilationHadErrors;

        // The recovery is a local, self-removing callback on EditorApplication.update — not on
        // delayCall: the engine only pumps the delayCall queue while the editor is active
        // (Application.cpp gates Internal_CallDelayFunctions on "if (active)"), so an unfocused
        // agent-driven editor — the very case this recovery exists for — would never run it.
        // update is pumped regardless of focus. Its deadline lives in the callback's own closure,
        // and the decision table is pure (CompileRecovery.DecideSchedule / DecideTick): the only
        // module-level state is the attempt budget, which the redline allows.
        private static int _compileRecoveryAttempts;
        private const double CompileRecoveryIdleWindowSeconds = 10;

        // Test seams (UnityTcp.Editor.Tests sees internals): a test replaces these so the production
        // entry below runs against a scripted editor instead of the live one, and records the
        // compile request rather than starting a build that would reload the domain mid-test.
        internal static Func<bool> BusyOverrideForTests;
        internal static Func<bool> PlayingOverrideForTests;
        internal static Func<bool> JobInFlightOverrideForTests;
        internal static Func<double> ClockOverrideForTests;
        internal static Func<int> CompileStartCountOverrideForTests;
        internal static Action RequestCompileOverrideForTests;

        private static bool IsEditorBusy()
            => BusyOverrideForTests?.Invoke()
               ?? (EditorApplication.isCompiling || EditorApplication.isUpdating);

        private static bool IsEditorPlaying()
            => PlayingOverrideForTests?.Invoke()
               ?? (EditorApplication.isPlaying || EditorApplication.isPaused);

        private static bool HasStepJobInFlight()
            => JobInFlightOverrideForTests?.Invoke()
               ?? StepJobRunner.InFlightCount > 0;

        private static double EditorClock()
            => ClockOverrideForTests?.Invoke() ?? EditorApplication.timeSinceStartup;

        private static int CompilationStartCountNow()
            => CompileStartCountOverrideForTests?.Invoke() ?? CompilationHelper.CompilationStartCount;

        private static void RequestCompileForRecovery()
        {
            if (RequestCompileOverrideForTests != null)
            {
                RequestCompileOverrideForTests();
                return;
            }

            // Must use the safe entry: a raw request lets Unity raise its blocking "Save scene?"
            // dialog during the reload while a scene is dirty.
            CompilationHelper.RequestScriptCompilationSafe();
        }

        // Compiling and play-mode transitions both reload the domain, so these budgets have to
        // cover the reload itself — the step job's clock keeps running through it.
        private const int DefaultCompileTimeoutSeconds = 300;
        private const int DefaultPlayModeTimeoutSeconds = 120;

        /// <summary>
        /// Starts <paramref name="job"/> on the current request and returns its context, which
        /// tells the command loop to hold the response open. The job answers on this same request
        /// once it reaches its end state — even if a domain reload happens in between, which is why
        /// these are <see cref="StepJob"/>s and not coroutines.
        /// </summary>
        private static object RunToCompletion(StepJob job, int timeoutSeconds)
            => StepJobRunner.Start(
                CommandContext.RequestId, CommandContext.CommandType, job, timeoutSeconds);

        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "request_compile", StartCompilation },
                { "start_compilation_pipeline", StartCompilation },
                { "refresh", Refresh },
                { "get_compilation_summary", _ => CompilationHelper.GetCompilationSummary() },
                { "wait_for_idle", p => StepJobRunner.Start(
                    CommandContext.RequestId, WaitForIdleJob.CommandName,
                    new WaitForIdleJob(),
                    p["timeoutSeconds"]?.ToObject<int?>() ?? 600) },
                { "play", p => RunToCompletion(new PlayJob(),
                    p["timeoutSeconds"]?.ToObject<int?>() ?? DefaultPlayModeTimeoutSeconds) },
                { "pause", Pause },
                { "resume", Resume },
                { "stop", p => RunToCompletion(new StopPlayModeJob(),
                    p["timeoutSeconds"]?.ToObject<int?>() ?? DefaultPlayModeTimeoutSeconds) },
                { "step", _ => StepFrame() },
                { "get_state", _ => GetEditorState() },
                { "get_project_root", _ => GetProjectRoot() },
                { "get_windows", _ => GetEditorWindows() },
                { "get_active_tool", _ => GetActiveTool() },
                { "get_selection", _ => GetSelection() },
                { "drain_agent_input", _ =>
                {
                    var pendingAgentInputs = Notifier.AgentInputNotifier.DrainPending();
                    return Response.Success(
                        $"Drained {pendingAgentInputs.Count} pending agent input message(s).",
                        pendingAgentInputs);
                } },
                { "set_active_tool", p =>
                {
                    string toolName = p["toolName"]?.ToString();
                    if (string.IsNullOrEmpty(toolName))
                        return Response.Error("'toolName' parameter required for set_active_tool.");
                    return SetActiveTool(toolName);
                } },
                { "ensure_tag", RequireTag(EnsureTag, "ensure_tag") },
                { "add_tag", RequireTag(AddTag, "add_tag") },
                { "remove_tag", RequireTag(RemoveTag, "remove_tag") },
                { "get_tags", _ => GetTags() },
                { "ensure_layer", RequireLayer(EnsureLayer, "ensure_layer") },
                { "add_layer", RequireLayer(AddLayer, "add_layer") },
                { "remove_layer", RequireLayer(RemoveLayer, "remove_layer") },
                { "get_layers", _ => GetLayers() },
                { "focus_window", p =>
                {
                    string windowType = p["windowType"]?.ToString();
                    if (string.IsNullOrEmpty(windowType))
                        return Response.Error("'windowType' parameter required for focus_window.");
                    return FocusWindow(windowType);
                } },
            };

        public static object HandleCommand(JObject @params)
        {
            EnsureCompilationCallbacksRegistered();
            return ActionRouter.Route(@params, ActionHandlers);
        }

        private static object StartCompilation(JObject @params)
        {
            string consoleMode = CompileResult.ResolveConsoleMode(@params);
            if (consoleMode == null)
                return InvalidConsoleMode(@params);

            return RunToCompletion(
                new CompilePipelineJob
                {
                    ClearCache = @params["clearCache"]?.ToObject<bool?>() ?? false,
                    ConsoleMode = consoleMode,
                },
                @params["timeoutSeconds"]?.ToObject<int?>() ?? DefaultCompileTimeoutSeconds);
        }

        private static object Refresh(JObject @params)
        {
            string consoleMode = CompileResult.ResolveConsoleMode(@params);
            if (consoleMode == null)
                return InvalidConsoleMode(@params);

            return RunToCompletion(
                new RefreshJob { ConsoleMode = consoleMode },
                @params["timeoutSeconds"]?.ToObject<int?>() ?? DefaultCompileTimeoutSeconds);
        }

        // A typo in console_mode must not silently fall back to another view, and must not
        // start a refresh or compile the caller would then have to wait out.
        private static object InvalidConsoleMode(JObject @params)
            => Response.Error(
                $"Invalid console_mode '{@params["console_mode"]}'. Expected one of: none, errors, full.");

        private static object Pause(JObject @params)
        {
            var targetPaused = @params["targetPaused"];
            if (targetPaused != null && targetPaused.Type != JTokenType.Boolean)
                return Response.Error("'targetPaused' must be a boolean.");

            return RunToCompletion(
                new PauseJob
                {
                    TogglePaused = targetPaused == null,
                    TargetPaused = targetPaused?.ToObject<bool>() ?? false,
                },
                @params["timeoutSeconds"]?.ToObject<int?>()
                    ?? DefaultPlayModeTimeoutSeconds);
        }

        private static object Resume(JObject @params)
        {
            var singleFrame = @params["singleFrame"];
            if (singleFrame == null)
                return Response.Error("'singleFrame' parameter required for resume.");
            if (singleFrame.Type != JTokenType.Boolean)
                return Response.Error("'singleFrame' must be a boolean.");

            return singleFrame.ToObject<bool>()
                ? StepFrame()
                : RunToCompletion(
                    new PauseJob { TargetPaused = false },
                    @params["timeoutSeconds"]?.ToObject<int?>()
                        ?? DefaultPlayModeTimeoutSeconds);
        }

        private static object StepFrame()
        {
            bool acquiredRunInBackground = false;
            try
            {
                if (!EditorApplication.isPlaying)
                {
                    // Same override as PlayJob: it is the project's "Run In Background" Player
                    // Setting, so it is released on play-mode exit rather than left set. Only a
                    // request that registered the need may watch or release it: a step taken while
                    // another call already holds it belongs to that call.
                    acquiredRunInBackground = RunInBackgroundOverride.Acquire(
                        RunInBackgroundOverride.Reason.PlayMode);
                    EditorApplication.isPlaying = true;
                    EditorApplication.isPaused = true;

                    // This path holds no job, so nothing would notice a transition Unity refused
                    // (scripts failed to compile) — no play-mode callback fires for one. PlayJob
                    // gets the same confirmation from its await-playing step.
                    if (acquiredRunInBackground)
                        RunInBackgroundOverride.VerifyPlayModeStarted();
                }
                else if (!EditorApplication.isPaused)
                {
                    EditorApplication.isPaused = true;
                }
                EditorApplication.Step();
                return Response.Success("Stepped one frame.", new { playMode = "paused" });
            }
            catch (Exception e)
            {
                // This path holds no job, so nothing else would ever release the need this call
                // took. Only this call's: a step requested while already playing took none, and a
                // play that is still starting will release its own through EnteredEditMode.
                if (acquiredRunInBackground)
                {
                    // The verification window goes with the request that armed it. Leaving it
                    // running would make the next attempt — the retry this failure invites —
                    // inherit the remains of this countdown and give up on its need early.
                    RunInBackgroundOverride.CancelPlayModeStartVerification();
                    RunInBackgroundOverride.Release(RunInBackgroundOverride.Reason.PlayMode);
                }
                return Response.Error($"Error stepping frame: {e.Message}");
            }
        }

        private static Func<JObject, object> RequireTag(Func<string, object> impl, string action)
            => p =>
            {
                string tagName = p["tagName"]?.ToString();
                if (string.IsNullOrEmpty(tagName))
                    return Response.Error($"'tagName' parameter required for {action}.");
                return impl(tagName);
            };

        private static Func<JObject, object> RequireLayer(Func<string, object> impl, string action)
            => p =>
            {
                string layerName = p["layerName"]?.ToString();
                if (string.IsNullOrEmpty(layerName))
                    return Response.Error($"'layerName' parameter required for {action}.");
                return impl(layerName);
            };

        // --- Editor State/Info Methods ---
        private static object GetEditorState()
        {
            try
            {
                // Use StateComposer to build comprehensive state
                var fullState = StateComposer.BuildFullState();
                
                // Also include legacy fields for backward compatibility
                var legacyData = new
                {
                    isPlaying = EditorApplication.isPlaying,
                    isPaused = EditorApplication.isPaused,
                    isCompiling = EditorApplication.isCompiling,
                    isUpdating = EditorApplication.isUpdating,
                    applicationPath = EditorApplication.applicationPath,
                    applicationContentsPath = EditorApplication.applicationContentsPath,
                    timeSinceStartup = EditorApplication.timeSinceStartup,
                };

                return new
                {
                    success = true,
                    message = "Retrieved editor state.",
                    data = legacyData,
                    state = fullState // NEW: Full state snapshot
                };
            }
            catch (Exception e)
            {
                return Response.Error($"Error getting editor state: {e.Message}");
            }
        }

        private static object GetProjectRoot()
        {
            try
            {
                // Application.dataPath points to <Project>/Assets
                string assetsPath = Application.dataPath.Replace('\\', '/');
                string projectRoot = Directory.GetParent(assetsPath)?.FullName.Replace('\\', '/');
                if (string.IsNullOrEmpty(projectRoot))
                {
                    return Response.Error("Could not determine project root from Application.dataPath");
                }
                return Response.Success("Project root resolved.", new { projectRoot });
            }
            catch (Exception e)
            {
                return Response.Error($"Error getting project root: {e.Message}");
            }
        }

        private static object GetEditorWindows()
        {
            try
            {
                // Get all types deriving from EditorWindow
                var windowTypes = AppDomain
                    .CurrentDomain.GetAssemblies()
                    .SelectMany(assembly => assembly.GetTypes())
                    .Where(type => type.IsSubclassOf(typeof(EditorWindow)))
                    .ToList();

                var openWindows = new List<object>();

                // Find currently open instances
                // Resources.FindObjectsOfTypeAll seems more reliable than GetWindow for finding *all* open windows
                EditorWindow[] allWindows = Resources.FindObjectsOfTypeAll<EditorWindow>();

                foreach (EditorWindow window in allWindows)
                {
                    if (window == null)
                        continue; // Skip potentially destroyed windows

                    // The bridge's own capture windows (mask, GameView slot placeholder) are not
                    // editor windows an agent should be offered.
                    string windowTitle = window.titleContent?.text ?? string.Empty;
                    string windowTypeName = window.GetType().FullName;
                    if (ManageWindowBridge.IsStreamControlWindow(window, windowTitle, windowTypeName))
                        continue;

                    try
                    {
                        openWindows.Add(
                            new
                            {
                                title = windowTitle,
                                typeName = windowTypeName,
                                isFocused = EditorWindow.focusedWindow == window,
                                position = new
                                {
                                    x = window.position.x,
                                    y = window.position.y,
                                    width = window.position.width,
                                    height = window.position.height,
                                },
                                instanceID = window.FormatStableInstanceId(),
                            }
                        );
                    }
                    catch (Exception ex)
                    {
                        CodelyLogger.LogWarning(
                            $"Could not get info for window {window.GetType().Name}: {ex.Message}"
                        );
                    }
                }

                return Response.Success("Retrieved list of open editor windows.", openWindows);
            }
            catch (Exception e)
            {
                return Response.Error($"Error getting editor windows: {e.Message}");
            }
        }

        /// <summary>
        /// Focuses an editor window by type name.
        /// Supports common window names like "Console", "Inspector", "Hierarchy", "Project", "Scene", "Game".
        /// </summary>
        private static object FocusWindow(string windowType)
        {
            try
            {
                // Map common names to actual EditorWindow type names
                var typeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Console", "UnityEditor.ConsoleWindow" },
                    { "Inspector", "UnityEditor.InspectorWindow" },
                    { "Hierarchy", "UnityEditor.SceneHierarchyWindow" },
                    { "Project", "UnityEditor.ProjectBrowser" },
                    { "Scene", "UnityEditor.SceneView" },
                    { "Game", "UnityEditor.GameView" },
                    { "Animator", "UnityEditor.Graphs.AnimatorControllerTool" },
                    { "Animation", "UnityEditor.AnimationWindow" },
                    { "Profiler", "UnityEditor.ProfilerWindow" },
                    { "AssetStore", "UnityEditor.AssetStoreWindow" },
                    { "PackageManager", "UnityEditor.PackageManager.UI.PackageManagerWindow" },
                    { "Build", "UnityEditor.BuildPlayerWindow" },
                    { "Lighting", "UnityEditor.LightingWindow" },
                    { "Navigation", "UnityEditor.NavMeshEditorWindow" },
                    { "Occlusion", "UnityEditor.OcclusionCullingWindow" },
                    { "FrameDebugger", "UnityEditor.FrameDebuggerWindow" },
                    { "AudioMixer", "UnityEditor.AudioMixerWindow" }
                };

                string fullTypeName = windowType;
                if (typeMap.TryGetValue(windowType, out var mappedType))
                {
                    fullTypeName = mappedType;
                }

                // Find all open windows
                EditorWindow[] allWindows = Resources.FindObjectsOfTypeAll<EditorWindow>();
                EditorWindow targetWindow = null;

                foreach (EditorWindow window in allWindows)
                {
                    if (window == null) continue;

                    var winTypeName = window.GetType().FullName;
                    // Match by full type name, short type name, or title
                    if (winTypeName.Equals(fullTypeName, StringComparison.OrdinalIgnoreCase) ||
                        winTypeName.EndsWith("." + windowType, StringComparison.OrdinalIgnoreCase) ||
                        window.GetType().Name.Equals(windowType, StringComparison.OrdinalIgnoreCase) ||
                        window.titleContent.text.Equals(windowType, StringComparison.OrdinalIgnoreCase))
                    {
                        targetWindow = window;
                        break;
                    }
                }

                if (targetWindow == null)
                {
                    // Try to open the window if it's a known type
                    Type windowTypeObj = null;
                    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        windowTypeObj = assembly.GetType(fullTypeName);
                        if (windowTypeObj != null) break;
                    }

                    if (windowTypeObj != null && typeof(EditorWindow).IsAssignableFrom(windowTypeObj))
                    {
                        // Use GetWindow to open it
                        targetWindow = EditorWindow.GetWindow(windowTypeObj);
                    }
                    else
                    {
                        return Response.Error(
                            $"Window '{windowType}' not found. Available windows can be queried with get_windows action. " +
                            $"Common window types: Console, Inspector, Hierarchy, Project, Scene, Game, Animator, Animation, Profiler."
                        );
                    }
                }

                // Bring the Unity application itself to the foreground first; otherwise
                // EditorWindow.Focus() only changes focus *within* Unity and the user
                // won't see it if another app or a minimized Unity is on top.
                NativeWindowFocus.BringUnityToFront();

                // Focus the window
                targetWindow.Focus();

                // Verify focus was successful
                bool isFocused = EditorWindow.focusedWindow == targetWindow;

                return Response.Success(
                    $"Focused window: {targetWindow.titleContent.text} ({targetWindow.GetType().Name})",
                    new
                    {
                        windowType = targetWindow.GetType().FullName,
                        title = targetWindow.titleContent.text,
                        isFocused = isFocused,
                        instanceID = targetWindow.FormatStableInstanceId()
                    }
                );
            }
            catch (Exception e)
            {
                return Response.Error($"Error focusing window '{windowType}': {e.Message}");
            }
        }

        private static object GetActiveTool()
        {
            try
            {
                Tool currentTool = UnityEditor.Tools.current;
                string toolName = currentTool.ToString(); // Enum to string
                bool customToolActive = UnityEditor.Tools.current == Tool.Custom; // Check if a custom tool is active
                string activeToolName = customToolActive
                    ? EditorTools.GetActiveToolName()
                    : toolName; // Get custom name if needed

                // Convert Unity types to serializable arrays to avoid self-referencing loop
                var handleRot = UnityEditor.Tools.handleRotation.eulerAngles;
                var handlePos = UnityEditor.Tools.handlePosition;

                var toolInfo = new
                {
                    activeTool = activeToolName,
                    isCustom = customToolActive,
                    pivotMode = UnityEditor.Tools.pivotMode.ToString(),
                    pivotRotation = UnityEditor.Tools.pivotRotation.ToString(),
                    handleRotation = new float[] { handleRot.x, handleRot.y, handleRot.z },
                    handlePosition = new float[] { handlePos.x, handlePos.y, handlePos.z },
                };

                return Response.Success("Retrieved active tool information.", toolInfo);
            }
            catch (Exception e)
            {
                return Response.Error($"Error getting active tool: {e.Message}");
            }
        }

        private static object SetActiveTool(string toolName)
        {
            try
            {
                Tool targetTool;
                if (Enum.TryParse<Tool>(toolName, true, out targetTool)) // Case-insensitive parse
                {
                    // Check if it's a valid built-in tool
                    if (targetTool != Tool.None && targetTool <= Tool.Custom) // Tool.Custom is the last standard tool
                    {
                        UnityEditor.Tools.current = targetTool;
                        return Response.Success($"Set active tool to '{targetTool}'.");
                    }
                    else
                    {
                        return Response.Error(
                            $"Cannot directly set tool to '{toolName}'. It might be None, Custom, or invalid."
                        );
                    }
                }
                else
                {
                    // Potentially try activating a custom tool by name here if needed
                    // This often requires specific editor scripting knowledge for that tool.
                    return Response.Error(
                        $"Could not parse '{toolName}' as a standard Unity Tool (View, Move, Rotate, Scale, Rect, Transform, Custom)."
                    );
                }
            }
            catch (Exception e)
            {
                return Response.Error($"Error setting active tool: {e.Message}");
            }
        }
        private static object GetSelection()
        {
            try
            {
                return Response.Success("Retrieved current selection details.", SelectionPayloadBuilder.Build());
            }
            catch (Exception e)
            {
                return Response.Error($"Error getting selection: {e.Message}");
            }
        }

        // --- Tag Management Methods ---

        private static object AddTag(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName))
                return Response.Error("Tag name cannot be empty or whitespace.");

            // Check if tag already exists
            if (InternalEditorUtility.tags.Contains(tagName))
            {
                return Response.Error($"Tag '{tagName}' already exists.");
            }

            try
            {
                // Add the tag using the internal utility
                InternalEditorUtility.AddTag(tagName);
                // Force save assets to ensure the change persists in the TagManager asset
                AssetDatabase.SaveAssets();
                return Response.Success($"Tag '{tagName}' added successfully.");
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to add tag '{tagName}': {e.Message}");
            }
        }
        
        /// <summary>
        /// Idempotent ensure tag - adds tag if not exists, returns success if already exists.
        /// </summary>
        private static object EnsureTag(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName))
                return Response.Error("Tag name cannot be empty or whitespace.");

            // Check if tag already exists
            if (InternalEditorUtility.tags.Contains(tagName))
            {
                return new
                {
                    success = true,
                    message = $"Tag '{tagName}' already exists.",
                    data = new { tagName = tagName, alreadyExists = true }
                };
            }

            // Tag doesn't exist, add it
            try
            {
                InternalEditorUtility.AddTag(tagName);
                AssetDatabase.SaveAssets();
                return new
                {
                    success = true,
                    message = $"Tag '{tagName}' created successfully.",
                    data = new { tagName = tagName, alreadyExists = false }
                };
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to ensure tag '{tagName}': {e.Message}");
            }
        }

        private static object RemoveTag(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName))
                return Response.Error("Tag name cannot be empty or whitespace.");
            if (tagName.Equals("Untagged", StringComparison.OrdinalIgnoreCase))
                return Response.Error("Cannot remove the built-in 'Untagged' tag.");

            // Check if tag exists before attempting removal
            if (!InternalEditorUtility.tags.Contains(tagName))
            {
                return Response.Error($"Tag '{tagName}' does not exist.");
            }

            try
            {
                // Remove the tag using the internal utility
                InternalEditorUtility.RemoveTag(tagName);
                // Force save assets
                AssetDatabase.SaveAssets();
                return Response.Success($"Tag '{tagName}' removed successfully.");
            }
            catch (Exception e)
            {
                // Catch potential issues if the tag is somehow in use or removal fails
                return Response.Error($"Failed to remove tag '{tagName}': {e.Message}");
            }
        }

        private static object GetTags()
        {
            try
            {
                string[] tags = InternalEditorUtility.tags;
                return Response.Success("Retrieved current tags.", tags);
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to retrieve tags: {e.Message}");
            }
        }

        // --- Layer Management Methods ---

        private static object AddLayer(string layerName)
        {
            if (string.IsNullOrWhiteSpace(layerName))
                return Response.Error("Layer name cannot be empty or whitespace.");

            // Access the TagManager asset
            SerializedObject tagManager = GetTagManager();
            if (tagManager == null)
                return Response.Error("Could not access TagManager asset.");

            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray)
                return Response.Error("Could not find 'layers' property in TagManager.");

            // Check if layer name already exists (case-insensitive check recommended)
            for (int i = 0; i < TotalLayerCount; i++)
            {
                SerializedProperty layerSP = layersProp.GetArrayElementAtIndex(i);
                if (
                    layerSP != null
                    && layerName.Equals(layerSP.stringValue, StringComparison.OrdinalIgnoreCase)
                )
                {
                    return Response.Error($"Layer '{layerName}' already exists at index {i}.");
                }
            }

            // Find the first empty user layer slot (indices 8 to 31)
            int firstEmptyUserLayer = -1;
            for (int i = FirstUserLayerIndex; i < TotalLayerCount; i++)
            {
                SerializedProperty layerSP = layersProp.GetArrayElementAtIndex(i);
                if (layerSP != null && string.IsNullOrEmpty(layerSP.stringValue))
                {
                    firstEmptyUserLayer = i;
                    break;
                }
            }

            if (firstEmptyUserLayer == -1)
            {
                return Response.Error("No empty User Layer slots available (8-31 are full).");
            }

            // Assign the name to the found slot
            try
            {
                SerializedProperty targetLayerSP = layersProp.GetArrayElementAtIndex(
                    firstEmptyUserLayer
                );
                targetLayerSP.stringValue = layerName;
                // Apply the changes to the TagManager asset
                tagManager.ApplyModifiedProperties();
                // Save assets to make sure it's written to disk
                AssetDatabase.SaveAssets();
                return Response.Success(
                    $"Layer '{layerName}' added successfully to slot {firstEmptyUserLayer}."
                );
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to add layer '{layerName}': {e.Message}");
            }
        }
        
        /// <summary>
        /// Idempotent ensure layer - adds layer if not exists, returns success if already exists.
        /// </summary>
        private static object EnsureLayer(string layerName)
        {
            if (string.IsNullOrWhiteSpace(layerName))
                return Response.Error("Layer name cannot be empty or whitespace.");

            // Access the TagManager asset
            SerializedObject tagManager = GetTagManager();
            if (tagManager == null)
                return Response.Error("Could not access TagManager asset.");

            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray)
                return Response.Error("Could not find 'layers' property in TagManager.");

            // Check if layer already exists
            for (int i = 0; i < TotalLayerCount; i++)
            {
                SerializedProperty layerSP = layersProp.GetArrayElementAtIndex(i);
                if (layerSP != null && layerName.Equals(layerSP.stringValue, StringComparison.OrdinalIgnoreCase))
                {
                    return new
                    {
                        success = true,
                        message = $"Layer '{layerName}' already exists at index {i}.",
                        data = new { layerName = layerName, layerIndex = i, alreadyExists = true }
                    };
                }
            }

            // Find first empty user layer slot
            int firstEmptyUserLayer = -1;
            for (int i = FirstUserLayerIndex; i < TotalLayerCount; i++)
            {
                SerializedProperty layerSP = layersProp.GetArrayElementAtIndex(i);
                if (layerSP != null && string.IsNullOrEmpty(layerSP.stringValue))
                {
                    firstEmptyUserLayer = i;
                    break;
                }
            }

            if (firstEmptyUserLayer == -1)
            {
                return Response.Error("No empty User Layer slots available (8-31 are full).");
            }

            // Add the layer
            try
            {
                SerializedProperty targetLayerSP = layersProp.GetArrayElementAtIndex(firstEmptyUserLayer);
                targetLayerSP.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                return new
                {
                    success = true,
                    message = $"Layer '{layerName}' created at slot {firstEmptyUserLayer}.",
                    data = new { layerName = layerName, layerIndex = firstEmptyUserLayer, alreadyExists = false }
                };
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to ensure layer '{layerName}': {e.Message}");
            }
        }

        private static object RemoveLayer(string layerName)
        {
            if (string.IsNullOrWhiteSpace(layerName))
                return Response.Error("Layer name cannot be empty or whitespace.");

            // Access the TagManager asset
            SerializedObject tagManager = GetTagManager();
            if (tagManager == null)
                return Response.Error("Could not access TagManager asset.");

            SerializedProperty layersProp = tagManager.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray)
                return Response.Error("Could not find 'layers' property in TagManager.");

            // Find the layer by name (must be user layer)
            int layerIndexToRemove = -1;
            for (int i = FirstUserLayerIndex; i < TotalLayerCount; i++) // Start from user layers
            {
                SerializedProperty layerSP = layersProp.GetArrayElementAtIndex(i);
                // Case-insensitive comparison is safer
                if (
                    layerSP != null
                    && layerName.Equals(layerSP.stringValue, StringComparison.OrdinalIgnoreCase)
                )
                {
                    layerIndexToRemove = i;
                    break;
                }
            }

            if (layerIndexToRemove == -1)
            {
                return Response.Error($"User layer '{layerName}' not found.");
            }

            // Clear the name for that index
            try
            {
                SerializedProperty targetLayerSP = layersProp.GetArrayElementAtIndex(
                    layerIndexToRemove
                );
                targetLayerSP.stringValue = string.Empty; // Set to empty string to remove
                // Apply the changes
                tagManager.ApplyModifiedProperties();
                // Save assets
                AssetDatabase.SaveAssets();
                return Response.Success(
                    $"Layer '{layerName}' (slot {layerIndexToRemove}) removed successfully."
                );
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to remove layer '{layerName}': {e.Message}");
            }
        }

        private static object GetLayers()
        {
            try
            {
                var layers = new Dictionary<int, string>();
                for (int i = 0; i < TotalLayerCount; i++)
                {
                    string layerName = LayerMask.LayerToName(i);
                    if (!string.IsNullOrEmpty(layerName)) // Only include layers that have names
                    {
                        layers.Add(i, layerName);
                    }
                }
                return Response.Success("Retrieved current named layers.", layers);
            }
            catch (Exception e)
            {
                return Response.Error($"Failed to retrieve layers: {e.Message}");
            }
        }

        // --- Compilation Management Methods ---

        /// <summary>
        /// Ensures the compilation event callbacks are registered. Registration also runs on every
        /// domain reload (<see cref="RegisterCompilationCallbacksOnLoad"/>) because the managed
        /// subscriptions die with the domain, and the automatic refresh path (an external tool
        /// writing a .cs file) never issues a <c>manage_editor</c> command first.
        /// </summary>
        private static void EnsureCompilationCallbacksRegistered()
        {
            lock (_compilationLock)
            {
                if (!_compilationCallbackRegistered)
                {
                    UnityEditor.Compilation.CompilationPipeline.compilationStarted += OnCompilationStarted;
                    UnityEditor.Compilation.CompilationPipeline.compilationFinished += OnCompilationFinished;
                    UnityEditor.Compilation.CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompilationFinished;
                    _compilationCallbackRegistered = true;
                    CodelyLogger.Log("[ManageEditor] Compilation callbacks registered");
                }
            }
        }

        [InitializeOnLoadMethod]
        private static void RegisterCompilationCallbacksOnLoad()
            => EnsureCompilationCallbacksRegistered();

        private static void OnCompilationStarted(object obj)
        {
            // Scope recovery diagnostics to the compilation that is starting. The automatic refresh
            // path never clears the console, so anything read from there could belong to an
            // earlier build.
            lock (_compilationLock)
            {
                _currentCompilationMessages.Clear();
                _currentCompilationHadErrors = false;
            }
            CodelyLogger.Log("[ManageEditor] Compilation started");
        }

        private static void OnAssemblyCompilationFinished(string assemblyPath, UnityEditor.Compilation.CompilerMessage[] messages)
        {
            if (messages == null || messages.Length == 0)
                return;

            lock (_compilationLock)
            {
                foreach (var message in messages)
                {
                    if (message.type == UnityEditor.Compilation.CompilerMessageType.Error)
                        _currentCompilationHadErrors = true;
                    if (!string.IsNullOrEmpty(message.message))
                        _currentCompilationMessages.Add(message.message);
                }
            }
        }

        private static void OnCompilationFinished(object obj)
        {
            string[] messages;
            bool hadErrors;
            lock (_compilationLock)
            {
                messages = _currentCompilationMessages.ToArray();
                hadErrors = _currentCompilationHadErrors;
                _currentCompilationMessages.Clear();
                _currentCompilationHadErrors = false;
            }

            if (!hadErrors)
            {
                // A successful build is the only thing that clears the recovery budget, and it
                // also makes a pending retry pointless.
                NoteCompilationSucceeded();
                CodelyLogger.Log($"[ManageEditor] Compilation finished (messages={messages.Length})");
                return;
            }

            CodelyLogger.LogWarning($"[ManageEditor] Compilation finished with errors (messages={messages.Length})");
            ScheduleCompileRecovery(messages);
        }

        /// <summary>
        /// Retries a compilation that failed on a transient IL post-processing file lock. The lock
        /// is released within seconds — a single manual rebuild was enough on the reported incident
        /// — but nothing else in the pipeline retries: the failed build leaves
        /// Library/ScriptAssemblies unpublished and the editor keeps loading the previous assembly,
        /// which upper layers then report as if the source code were still wrong.
        /// </summary>
        private static void ScheduleCompileRecovery(string[] messages)
        {
            if (!CompileRecovery.IsRecoverableIlppLockFailure(messages))
                return;

            var schedule = CompileRecovery.DecideSchedule(_compileRecoveryAttempts, HasStepJobInFlight());
            if (!schedule.Arm)
            {
                CodelyLogger.LogWarning($"[CompileRecovery] skipped: {schedule.SkipReason}");
                return;
            }

            // Local, self-removing callback: the deadline and the build this retry belongs to live
            // in the closure for exactly as long as the wait does. Nothing module-level, so a cold
            // path does not grow a lifecycle owner — the attempt budget is the only shared state.
            double idleDeadline = EditorClock() + CompileRecoveryIdleWindowSeconds;
            int compileStartCountAtSchedule = CompilationStartCountNow();

            void TickRecovery()
            {
                var tick = CompileRecovery.DecideTick(
                    IsEditorPlaying(),
                    IsEditorBusy(),
                    HasStepJobInFlight(),
                    EditorClock(),
                    idleDeadline,
                    compileStartCountAtSchedule,
                    CompilationStartCountNow());

                if (tick.Action == CompileRecovery.RecoveryTickAction.Wait)
                    return;

                // Detach before acting: this retry fires at most once per armed failure.
                EditorApplication.update -= TickRecovery;

                if (tick.Action == CompileRecovery.RecoveryTickAction.Obsolete)
                {
                    CodelyLogger.Log($"[CompileRecovery] dropped: {tick.SkipReason}");
                    return;
                }

                if (tick.Action == CompileRecovery.RecoveryTickAction.Skip)
                {
                    CodelyLogger.LogWarning($"[CompileRecovery] skipped: {tick.SkipReason}");
                    return;
                }

                _compileRecoveryAttempts++;
                CodelyLogger.LogWarning(
                    $"[CompileRecovery] attempt {_compileRecoveryAttempts}/{CompileRecovery.MaxAttempts}: " +
                    "retrying script compilation after a transient IL post-processing file lock");

                try
                {
                    RequestCompileForRecovery();
                }
                catch (Exception e)
                {
                    CodelyLogger.LogError($"[CompileRecovery] failed to request recompilation: {e.Message}");
                }
            }

            EditorApplication.update += TickRecovery;
        }

        /// <summary>
        /// A successful build clears the attempt budget. A retry that is still waiting drops itself:
        /// its build was superseded, which <see cref="CompileRecovery.DecideTick"/> reports as
        /// obsolete on the next pump pass.
        /// </summary>
        private static void NoteCompilationSucceeded()
        {
            _compileRecoveryAttempts = 0;
        }

        // --- Test seams (UnityTcp.Editor.Tests) ------------------------------------------------
        // The recovery's production entry is ScheduleCompileRecovery, driven by the real
        // compilationFinished event. These let an EditMode test run that same entry with a scripted
        // editor and a recorded compile request. They deliberately do not bypass the predicate, the
        // pure decision table or the scheduling path: what is under test is production minus the
        // live editor.
        //
        // The scheduling state itself (deadline, owning build) is local to the callback, so there
        // is no module-level latch for a test to poke at. Tests observe the real
        // EditorApplication.update / delayCall handler lists instead: attaching and self-removing
        // are the production behaviour, and driving a handler from the real delegate list is what
        // "the editor pumped it" means.
        //
        // Coverage limit, stated here so the next review does not have to rediscover it: an
        // EditMode test cannot move OS focus, so "focused vs unfocused" is not asserted directly.
        // What is asserted is falsifiable without focus control: the retry is attached to the pump
        // that runs while the editor is unfocused and never to the one that does not, so wiring it
        // back to delayCall turns the subscription test red.

        internal static int CompileRecoveryAttemptsForTests => _compileRecoveryAttempts;

        internal static void ScheduleCompileRecoveryForTests(string[] messages)
            => ScheduleCompileRecovery(messages);

        internal static void NoteCompilationSucceededForTests()
            => NoteCompilationSucceeded();

        internal static void ResetCompileRecoveryForTests()
        {
            BusyOverrideForTests = null;
            PlayingOverrideForTests = null;
            JobInFlightOverrideForTests = null;
            ClockOverrideForTests = null;
            CompileStartCountOverrideForTests = null;
            RequestCompileOverrideForTests = null;

            _compileRecoveryAttempts = 0;
        }

        // --- Helper Methods ---

        /// <summary>
        /// Gets the SerializedObject for the TagManager asset.
        /// </summary>
        private static SerializedObject GetTagManager()
        {
            try
            {
                // Load the TagManager asset from the ProjectSettings folder
                UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath(
                    "ProjectSettings/TagManager.asset"
                );
                if (tagManagerAssets == null || tagManagerAssets.Length == 0)
                {
                    CodelyLogger.LogError("[ManageEditor] TagManager.asset not found in ProjectSettings.");
                    return null;
                }
                // The first object in the asset file should be the TagManager
                return new SerializedObject(tagManagerAssets[0]);
            }
            catch (Exception e)
            {
                CodelyLogger.LogError($"[ManageEditor] Error accessing TagManager.asset: {e.Message}");
                return null;
            }
        }
    }

    /// <summary>
    /// Brings the Unity Editor application window to the OS foreground.
    /// On Windows uses Win32 (SetForegroundWindow with the AttachThreadInput trick to
    /// bypass the foreground-lock restriction). On macOS calls
    /// [[NSApplication sharedApplication] activateIgnoringOtherApps:YES] via the Obj-C runtime.
    /// </summary>
    internal static class NativeWindowFocus
    {
        public static void BringUnityToFront()
        {
#if UNITY_EDITOR_WIN
            BringToFrontWin();
#elif UNITY_EDITOR_OSX
            BringToFrontMac();
#endif
        }

#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        private const int SW_RESTORE = 9;

        private static void BringToFrontWin()
        {
            try
            {
                var hwnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if (hwnd == IntPtr.Zero) return;

                if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);

                var foreHwnd = GetForegroundWindow();
                uint foreThread = GetWindowThreadProcessId(foreHwnd, out _);
                uint thisThread = GetCurrentThreadId();

                bool attached = false;
                if (foreThread != 0 && foreThread != thisThread)
                {
                    attached = AttachThreadInput(foreThread, thisThread, true);
                }
                SetForegroundWindow(hwnd);
                if (attached)
                {
                    AttachThreadInput(foreThread, thisThread, false);
                }
            }
            catch (Exception e)
            {
                CodelyLogger.LogWarning($"[NativeWindowFocus] Windows bring-to-front failed: {e.Message}");
            }
        }
#endif

#if UNITY_EDITOR_OSX
        private const string LibObjC = "/usr/lib/libobjc.dylib";

        [System.Runtime.InteropServices.DllImport(LibObjC)]
        private static extern IntPtr objc_getClass(string name);

        [System.Runtime.InteropServices.DllImport(LibObjC)]
        private static extern IntPtr sel_registerName(string name);

        [System.Runtime.InteropServices.DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);

        [System.Runtime.InteropServices.DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern void objc_msgSend_bool(IntPtr receiver, IntPtr selector, bool arg);

        private static void BringToFrontMac()
        {
            try
            {
                // Equivalent of: [[NSApplication sharedApplication] activateIgnoringOtherApps:YES];
                var nsAppClass = objc_getClass("NSApplication");
                if (nsAppClass == IntPtr.Zero) return;

                var sharedSel = sel_registerName("sharedApplication");
                var nsApp = objc_msgSend(nsAppClass, sharedSel);
                if (nsApp == IntPtr.Zero) return;

                var activateSel = sel_registerName("activateIgnoringOtherApps:");
                objc_msgSend_bool(nsApp, activateSel, true);
            }
            catch (Exception e)
            {
                CodelyLogger.LogWarning($"[NativeWindowFocus] macOS bring-to-front failed: {e.Message}");
            }
        }
#endif
    }

    // Helper class to get custom tool names (remains the same)
    internal static class EditorTools
    {
        public static string GetActiveToolName()
        {
            // This is a placeholder. Real implementation depends on how custom tools
            // are registered and tracked in the specific Unity project setup.
            // It might involve checking static variables, calling methods on specific tool managers, etc.
            if (UnityEditor.Tools.current == Tool.Custom)
            {
                // Example: Check a known custom tool manager
                // if (MyCustomToolManager.IsActive) return MyCustomToolManager.ActiveToolName;
                return "Unknown Custom Tool";
            }
            return UnityEditor.Tools.current.ToString();
        }
    }
}

