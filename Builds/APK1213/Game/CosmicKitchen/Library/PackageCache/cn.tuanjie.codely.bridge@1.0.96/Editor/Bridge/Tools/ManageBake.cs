using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// [EXPERIMENTAL] Handles baking operations (NavMesh, Lighting, etc.).
    /// Compatible with Unity 2022.3 LTS.
    /// </summary>
    public static class ManageBake
    {
        // Runtime check for AI Navigation package availability
        private static bool? _hasAINavigation = null;
        private static Type _navMeshSurfaceType = null;
        private static MethodInfo _buildNavMeshMethod = null;
        private static MethodInfo _updateNavMeshMethod = null;
        private static PropertyInfo _activeSurfacesProperty = null;
        private static Type _navMeshType = null;
        private static MethodInfo _calculateTriangulationMethod = null;
        private static MethodInfo _removeAllNavMeshDataMethod = null;

        /// <summary>
        /// Test seam: replaces the editor-side dirty marking so the bake job tests can assert it
        /// without dirtying whatever scene the developer has open. Null in production.
        /// </summary>
        internal static Action MarkScenesDirtyOverride;

        /// <summary>
        /// Test seam: resolves the editor's "the bake finished" event. A null-returning resolver
        /// stands for an editor build that exposes none, where a cancellation and a completion
        /// look exactly alike.
        /// </summary>
        internal static Func<EventInfo> CompletionEventResolver = ResolveCompletionEvent;

        /// <summary>
        /// The bake-finished event of the running editor. Tuanjie calls it <c>bakeCompleted</c>;
        /// the older Unity name is <c>completed</c>. Missing on builds that expose neither.
        /// </summary>
        internal static EventInfo ResolveCompletionEvent()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            var type = typeof(Lightmapping);
            return type.GetEvent("bakeCompleted", flags) ?? type.GetEvent("completed", flags);
        }

        /// <summary>
        /// Test seam: whether this editor raises the bake-finished event for a bake we asked for
        /// (true), never does (false), or cannot be told (null).
        ///
        /// The condition is version dependent. Unity 2020.1+ decides it per scene through
        /// <c>LightingSettings.autoGenerate</c> (documented: the event is raised only with it off).
        /// Unity 2019.4 has no per-scene settings at all — its manual bakes run in
        /// <c>Lightmapping.giWorkflowMode == OnDemand</c>, which does raise the event. Neither
        /// member may be referenced directly: the assembly has to compile on every version.
        /// </summary>
        internal static Func<bool?> ManualCompletionResolver = ResolveManualCompletion;

        /// <summary>
        /// Test seam: whether a bake is running right now.
        /// </summary>
        internal static Func<bool> IsBakingResolver = () => Lightmapping.isRunning;

        /// <summary>
        /// Test seam: asks the editor to start a bake; false when it refuses. Replaced by the tests
        /// so the branches that do not start one can be driven without baking the developer's scene.
        /// </summary>
        internal static Func<bool> BakeRequestResolver = RequestBake;

        internal static bool RequestBake() => Lightmapping.BakeAsync();

        /// <summary>
        /// Test seam: the 2020.1+ answer — "auto-generate is off, so Unity signals a manual bake".
        /// Null when this editor has no per-scene settings or none is assigned.
        /// </summary>
        internal static Func<bool?> AutoGenerateAnswerResolver = ReadAutoGenerateAnswer;

        /// <summary>
        /// Test seam: the 2019.4 answer — "the GI workflow is on demand", the mode that signals a
        /// manual bake there. Null when the member is absent or unreadable.
        /// </summary>
        internal static Func<bool?> WorkflowModeAnswerResolver = ReadWorkflowModeAnswer;

        internal static bool? ResolveManualCompletion()
        {
            // The two answers are read on their own: on 2020.1+ the lighting-settings getter throws
            // when the scene has no settings asset, and one unreadable member must not hide the
            // answer the same editor does expose.
            bool? fromSettings = TryRead(AutoGenerateAnswerResolver);
            if (fromSettings.HasValue) return fromSettings;
            return TryRead(WorkflowModeAnswerResolver);
        }

        private static bool? TryRead(Func<bool?> read)
        {
            try
            {
                return read?.Invoke();
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static bool? ReadAutoGenerateAnswer()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            var settingsProperty = typeof(Lightmapping).GetProperty("lightingSettings", flags);
            if (settingsProperty == null) return null;

            var settings = settingsProperty.GetValue(null);
            if (settings == null) return null;

            var autoGenerate = settings.GetType().GetProperty("autoGenerate");
            if (autoGenerate == null || !(autoGenerate.GetValue(settings) is bool auto))
                return null;
            return !auto;
        }

        internal static bool? ReadWorkflowModeAnswer()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            var lightmapping = typeof(Lightmapping);
            var workflowProperty = lightmapping.GetProperty("giWorkflowMode", flags);
            object workflow = workflowProperty != null
                ? workflowProperty.GetValue(null)
                : lightmapping.GetField("giWorkflowMode", flags)?.GetValue(null);
            if (workflow == null) return null;
            return string.Equals(workflow.ToString(), "OnDemand", StringComparison.OrdinalIgnoreCase);
        }
        /// Test seam: replaces <see cref="EditorApplication.isCompiling"/> for the capability probe,
        /// so the cache tests can drive the transient branch without an actual compile. Null in
        /// production.
        /// </summary>
        internal static Func<bool> IsCompilingOverride;

        private static bool IsCompilingNow()
            => IsCompilingOverride != null ? IsCompilingOverride() : EditorApplication.isCompiling;

        /// <summary>
        /// Marks every loaded scene dirty after a bake or a clear. The baked lightmap bindings and
        /// <c>NavMeshSurface.navMeshData</c> are serialized into the scene, so a result that is not
        /// dirty is discarded when the editor quits — silently, because Unity only prompts for
        /// scenes it knows have unsaved changes. Saving stays the user's decision: this marks, it
        /// never writes. Preview scenes (Prefab Stage, material preview) are skipped — they are not
        /// the user's scene to save, and marking them would prompt for something they cannot keep.
        /// </summary>
        internal static void MarkBakedScenesDirty()
        {
            var mark = MarkScenesDirtyOverride;
            if (mark != null) { mark(); return; }

            // Walk the loaded-scene list, taking the count and the index from the same API so the
            // indices cannot drift apart. sceneCount also counts scenes that are still loading and
            // is available on every supported Editor, unlike the Editor-only loadedSceneCount the
            // API updater points at; the guards below skip anything not fully loaded or a preview.
            try
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene))
                        continue;

                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
            catch (Exception e)
            {
                // A failed mark must not turn a finished bake into a failed job; the result is
                // still in memory, and the user can save it by hand.
                CodelyLogger.LogWarning($"[ManageBake] Could not mark the baked scenes dirty: {e.Message}");
            }
        }

        /// <summary>
        /// Starts a bake-related <see cref="StepJob"/> on the current request; the response is held
        /// until the job finishes. Lighting bakes run for minutes, and any script edit in that
        /// window reloads the domain — which used to strand the bake's update callback and leave
        /// its job Pending forever.
        /// </summary>
        private static object RunToCompletion(StepJob job, JObject @params, int defaultTimeoutSeconds)
            => StepJobRunner.Start(
                CommandContext.RequestId, CommandContext.CommandType, job,
                @params["timeoutSeconds"]?.ToObject<int?>() ?? defaultTimeoutSeconds);

        /// <summary>
        /// True when a NavMesh has actually been produced. Checks <c>navMeshData</c> on the given
        /// surfaces (or on every active surface when <paramref name="surfaces"/> is null), then
        /// falls back to the global triangulation.
        /// </summary>
        internal static bool HasAnyNavMeshData(IList surfaces = null)
        {
            try
            {
                var navMeshDataProperty = _navMeshSurfaceType?.GetProperty("navMeshData");
                if (navMeshDataProperty != null)
                {
                    var toCheck = surfaces ?? _activeSurfacesProperty?.GetValue(null) as IList;
                    if (toCheck != null)
                    {
                        foreach (var surface in toCheck)
                        {
                            if (surface != null && navMeshDataProperty.GetValue(surface) != null)
                                return true;
                        }
                    }
                }

                if (_calculateTriangulationMethod != null)
                {
                    var triangulation = _calculateTriangulationMethod.Invoke(null, null);
                    var vertices = triangulation?.GetType()
                        .GetProperty("vertices")?.GetValue(triangulation) as Array;
                    return vertices != null && vertices.Length > 0;
                }
            }
            catch
            {
                // Reflection against an optional package — if we cannot tell, report no data
                // rather than claiming a bake produced something.
            }
            return false;
        }

        /// <summary>
        /// Runs a lighting bake to completion. <c>Lightmapping.BakeAsync</c> does not reload the domain
        /// itself, but a bake runs for minutes and any script edit in that window does — which used to
        /// strand the bake's update callback and leave its job Pending forever. Progress is read from
        /// <c>Lightmapping.isRunning</c>, editor-global state that is still true after a reload, so the
        /// job simply picks the wait back up.
        /// </summary>
        internal class BakeLightingJob : StepJob
        {
            public bool Started;

            /// <summary>
            /// How long to let the bake start before concluding it finished (or never began).
            /// Wall-clock rather than a frame count: Lightmapping.isRunning goes true only once
            /// Unity has finished preparing the scene, which is far more than a handful of frames
            /// on a real scene. Giving up early reports "baking completed" for a bake that never
            /// ran, against whatever lighting data happened to be on disk already.
            /// </summary>
            public double SettleSeconds = 30;

            /// <summary>
            /// Session-clock deadline for the detect phase, pushed forward for as long as the
            /// editor is updating so the window only counts down against an idle editor.
            /// </summary>
            public double SettleUntil;

            public bool SawRunning;

            /// <summary>True when Unity accepted the bake request; false when it refused one.</summary>
            public bool BakeRequested;

            /// <summary>
            /// Unity refused the request because another bake already runs. Everything the editor
            /// reports from here on belongs to that bake, not to this call: it must not be waited
            /// for, counted, or claimed.
            /// </summary>
            public bool AdmissionRefused;

            /// <summary>How many times the bake-finished event fired; 0 means none was observed.</summary>
            public int CompletionSignals;

            /// <summary>
            /// A domain reload dropped the completion watch after Unity had already stopped
            /// baking, so "finished" and "cancelled" can no longer be told apart.
            /// </summary>
            public bool CompletionUnverified;

            protected override JobStep[] BuildSteps() => new[]
            {
                new JobStep("start-bake", () =>
                {
                    if (Started) return;
                    Started = true;
                    // A manual bake already running belongs to someone else: Unity refuses on some
                    // versions and accepts without starting a second one on others, and in both
                    // cases nothing it reports from here is ours. An auto-generate bake is not
                    // another request's work — that mode owns the lightmapper, so the request is
                    // still observed and reported as unverified rather than refused.
                    if (IsBakingResolver() && ManualCompletionResolver?.Invoke() != false)
                    {
                        AdmissionRefused = true;
                        BakeRequested = false;
                        return;
                    }

                    // Subscribe before requesting: a bake small enough to finish inside the call
                    // would otherwise complete before anything is listening for the signal.
                    AttachCompletionSignal();
                    BakeRequested = BakeRequestResolver?.Invoke() ?? false;
                    // A false return with nothing running is Unity refusing a manual bake (for
                    // example because auto-generate owns the lightmapper). That is not another
                    // request's bake, so it is reported from what is observed, not as a refusal.
                }),

                // Do not report "done" in the gap between requesting the bake and Unity starting it.
                new JobStep("detect-bake",
                    () =>
                    {
                        // The window does not count down while the editor is still refreshing —
                        // see SettleWindow.
                        SettleUntil = SettleWindow.Advance(
                            SettleUntil, EditorApplication.timeSinceStartup, SettleSeconds,
                            EditorApplication.isUpdating);
                        if (!AdmissionRefused && IsBakingResolver()) SawRunning = true;
                    },
                    () => AdmissionRefused
                          || SawRunning
                          // The bake can start and finish between two editor frames; the completion
                          // signal is proof it ran even though no poll saw isRunning.
                          || CompletionSignals > 0
                          // A refused request has nothing to wait for. An accepted one may still be
                          // queued, so only a refusal ends the wait early.
                          || (!BakeRequested && !IsBakingResolver())
                          || SettleWindow.Expired(SettleUntil, EditorApplication.timeSinceStartup,
                                                  EditorApplication.isUpdating)),

                new JobStep("await-bake", null, () => !IsBakingResolver(),
                    skip: () => AdmissionRefused),

                new JobStep("report", Report),
            };

            [JsonIgnore] private EventInfo _completionEvent;
            [JsonIgnore] private Action _completionHandler;

            /// <summary>
            /// Starts listening for the editor's bake-finished event. Missing on a build that
            /// exposes neither name leaves <see cref="CompletionSignals"/> untouched, which keeps
            /// the older "an observed bake is a finished bake" behaviour there.
            /// </summary>
            private void AttachCompletionSignal()
            {
                if (_completionEvent != null) return;

                // A signal is only attributable when this editor raises it for a manual bake: with
                // auto-generate on (or a mode that does not signal), Unity bakes on its own and
                // the same event would describe someone else's work.
                if (ManualCompletionResolver?.Invoke() != true) return;

                var evt = CompletionEventResolver?.Invoke();
                if (evt == null) return;

                if (_completionHandler == null)
                    _completionHandler = () => CompletionSignals++;
                evt.AddEventHandler(null, _completionHandler);
                _completionEvent = evt;
            }

            private void DetachCompletionSignal()
            {
                if (_completionEvent == null) return;

                try
                {
                    _completionEvent.RemoveEventHandler(null, _completionHandler);
                }
                catch (Exception e)
                {
                    CodelyLogger.LogWarning(
                        $"[ManageBake] Could not release the bake-finished handler: {e.Message}");
                }
                _completionEvent = null;
                _completionHandler = null;
            }

            public override void OnRestored()
            {
                if (!Started || CompletionSignals > 0) return;

                // Still baking: keep watching. Losing the subscription to the reload is not
                // evidence that the bake stopped. A refused job owns no bake to watch.
                if (!AdmissionRefused && IsBakingResolver())
                {
                    AttachCompletionSignal();
                    return;
                }

                // Unity stopped baking while the previous domain was being torn down, so the
                // signal, if any, went to a subscriber that no longer exists.
                if (SawRunning) CompletionUnverified = true;
            }

            public override void OnTerminated() => DetachCompletionSignal();

            /// <summary>
            /// True only when this editor can actually prove a bake we asked for finished: the
            /// event exists and this editor raises it for manual bakes (see
            /// <see cref="ResolveManualCompletion"/>).
            /// </summary>
            private static bool IsCompletionObservable()
                => CompletionEventResolver?.Invoke() != null
                   && ManualCompletionResolver?.Invoke() == true;

            internal void Report()
            {
                // A refused request never owned the bake the editor is running, so nothing it
                // reported — running, signals, baked data — describes this call.
                if (AdmissionRefused)
                {
                    DetachCompletionSignal();
                    FailWith(Response.ErrorWithCode("bake_not_started",
                        "[EXPERIMENTAL] Lighting bake was not started: another bake is already " +
                        "running, so Unity refused this request. That bake belongs to whoever " +
                        "started it; wait for it and re-run this call afterwards. Any lighting " +
                        "data reported elsewhere predates this call."));
                    return;
                }

                // A completion signal proves a bake ran even when no poll saw isRunning: a small
                // scene can start and finish between two editor frames.
                bool observed = SawRunning || CompletionSignals > 0;

                // Only an observed bake changed the scene's lightmap bindings; marking dirty when
                // Unity never started one would prompt the user to save nothing. An interrupted
                // bake can still have written partial data, so it counts as observed.
                if (observed)
                    MarkBakedScenesDirty();

                // The subscription only has to live as long as the job does.
                DetachCompletionSignal();

                if (!observed)
                {
                    string reason = BakeRequested
                        ? "Unity accepted the request but never began baking within the wait window."
                        : ManualCompletionResolver?.Invoke() == false
                            ? "Unity refused the manual request because auto-generate owns the " +
                              "lightmapper (LightingSettings.autoGenerate is on). Turn it off to " +
                              "bake on demand."
                            : "Unity refused the request (nothing to bake, or the lightmapper is busy).";

                    FailWith(Response.ErrorWithCode("bake_not_started",
                        "[EXPERIMENTAL] Lighting bake was not started: " + reason +
                        " Any lighting data reported below predates this call."));
                    return;
                }

                // Unity raises the bake-completed event only when LightingSettings.autoGenerate is
                // false. With auto-generate on, or with no settings assigned, a perfectly good
                // bake finishes in silence, so silence there is not evidence of a cancellation.
                bool completionObservable = IsCompletionObservable();
                if (completionObservable && CompletionSignals == 0)
                {
                    FailWith(CompletionUnverified
                        ? Response.ErrorWithCode("bake_unverified",
                            "[EXPERIMENTAL] Lighting bake completion could not be verified: a domain " +
                            "reload ended the watch after Unity had already stopped baking. Check the " +
                            "Lighting window before relying on these lightmaps.")
                        : Response.ErrorWithCode("bake_interrupted",
                            "[EXPERIMENTAL] Lighting bake was interrupted: Unity started baking but " +
                            "stopped before completing (cancelled or shut down). Lightmap data may be " +
                            "partial; rebake before relying on it."));
                    return;
                }

                Complete(Response.Success(
                    "[EXPERIMENTAL] Lighting baking completed",
                    new Dictionary<string, object>
                    {
                        ["type"] = "lighting",
                        ["hasLightingData"] = Lightmapping.lightingDataAsset != null,
                        ["bake_observed"] = observed,
                        // "unverified" means this editor cannot prove the bake finished (no event
                        // on this build, or auto-generate suppressing it), not that it failed.
                        // A stray signal from an unrelated auto-bake is not evidence either.
                        ["bake_completion"] = completionObservable && CompletionSignals > 0
                            ? "signalled"
                            : "unverified",
                    }));
            }
        }

        /// <summary>
        /// Waits out the asynchronous <c>UpdateNavMesh</c> operations started by
        /// <c>bake_navmesh</c>. The operations themselves cannot be persisted, so if a domain
        /// reload takes them the job falls back to waiting for the editor to settle and then
        /// reports on the NavMesh data that actually exists.
        /// </summary>
        internal class NavMeshBakeJob : StepJob
        {
            public int SurfaceCount;

            [JsonIgnore] public List<AsyncOperation> Operations;

            /// <summary>
            /// True once the operations have been lost to a domain reload. An idle editor says
            /// nothing about whether they finished, so from here the baked data is the only
            /// evidence there is.
            /// </summary>
            public bool OperationsLost;

            public override void OnRestored() => OperationsLost = true;

            protected override JobStep[] BuildSteps() => new[]
            {
                new JobStep("await-surfaces", null, () =>
                    Operations == null
                        ? !EditorApplication.isCompiling && !EditorApplication.isUpdating
                        : Operations.All(op => op == null || op.isDone)),

                new JobStep("report", Report),
            };

            internal void Report()
            {
                bool hasData = HasAnyNavMeshData();

                // Waiting for the editor to go idle only proves the editor is idle. Without the
                // operations to ask, unbaked surfaces mean the bake either never finished or
                // produced nothing, and "completed" would be a guess.
                if (OperationsLost && !hasData)
                {
                    Fail("[EXPERIMENTAL] NavMesh baking could not be confirmed: a domain reload " +
                         "took the bake operations and no NavMesh data is present. Check the " +
                         "NavMesh surfaces and re-bake if needed.");
                    return;
                }

                // The surface's navMeshData reference is serialized into the scene: without this
                // the bake is discarded on the next quit, with no save prompt.
                MarkBakedScenesDirty();

                Complete(Response.Success(
                    "[EXPERIMENTAL] NavMesh baking completed",
                    new Dictionary<string, object>
                    {
                        ["type"] = "navmesh",
                        ["hasNavMeshData"] = hasData,
                        ["surfacesBaked"] = SurfaceCount,
                        // True when the outcome rests on the baked data alone, the bake operations
                        // themselves having been lost to a domain reload.
                        ["verified_after_reload"] = OperationsLost,
                    }));
            }
        }

        /// <summary>
        /// Reset the AI Navigation package cache. Call this after installing the package
        /// to force re-checking for available types.
        /// </summary>
        private static void ResetAINavigationCache()
        {
            _hasAINavigation = null;
            _navMeshSurfaceType = null;
            _buildNavMeshMethod = null;
            _updateNavMeshMethod = null;
            _activeSurfacesProperty = null;
            _navMeshType = null;
            _calculateTriangulationMethod = null;
            _removeAllNavMeshDataMethod = null;
        }

        private static bool HasAINavigation()
        {
            if (_hasAINavigation.HasValue)
                return _hasAINavigation.Value;

            // While the editor is compiling, the package assemblies may not be loaded yet (or may be
            // about to be replaced), so what this probe sees is transient. A probe that throws says
            // nothing about whether the package is installed either. Only a settled answer is
            // remembered; anything else is re-probed on the next call instead of becoming a
            // permanent "the project has no AI Navigation" for the rest of the domain.
            bool settled = !IsCompilingNow();
            bool resolved;
            try
            {
                // First, check if the package is installed via PackageManager
                bool packageInstalled = false;
                try
                {
#if UNITY_2021_2_OR_NEWER
                    // Use GetAllRegisteredPackages for Unity 2021.2+
                    var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
                    packageInstalled = packages.Any(p => p.name == "com.unity.ai.navigation");
#else
                    // Fallback for older Unity versions
                    var listRequest = Client.List(true, false);
                    while (!listRequest.IsCompleted)
                    {
                        System.Threading.Thread.Sleep(50);
                    }
                    if (listRequest.Status == StatusCode.Success)
                    {
                        packageInstalled = listRequest.Result.Any(p => p.name == "com.unity.ai.navigation");
                    }
#endif
                }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"[ManageBake] Error checking package installation: {ex.Message}");
                    // Continue with type checking as fallback
                }

                // Try to find NavMeshSurface type (Unity.AI.Navigation namespace from com.unity.ai.navigation package)
                // Try multiple methods to find the type
                _navMeshSurfaceType = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");
                
                if (_navMeshSurfaceType == null)
                {
                    // Try with full assembly qualified name variations
                    _navMeshSurfaceType = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null");
                }
                
                if (_navMeshSurfaceType == null)
                {
                    // Fallback: search in loaded assemblies by name first
                    System.Reflection.Assembly targetAssembly = null;
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var assemblyName = assembly.GetName().Name;
                        if (assemblyName == "Unity.AI.Navigation" || assemblyName.Contains("Unity.AI.Navigation"))
                        {
                            targetAssembly = assembly;
                            break;
                        }
                    }
                    
                    if (targetAssembly != null)
                    {
                        _navMeshSurfaceType = targetAssembly.GetType("Unity.AI.Navigation.NavMeshSurface");
                    }
                }
                
                if (_navMeshSurfaceType == null)
                {
                    // Last resort: search all assemblies
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        _navMeshSurfaceType = assembly.GetType("Unity.AI.Navigation.NavMeshSurface");
                        if (_navMeshSurfaceType != null) break;
                    }
                }

                if (_navMeshSurfaceType != null)
                {
                    _buildNavMeshMethod = _navMeshSurfaceType.GetMethod("BuildNavMesh", BindingFlags.Public | BindingFlags.Instance);
                    _updateNavMeshMethod = _navMeshSurfaceType.GetMethod("UpdateNavMesh", BindingFlags.Public | BindingFlags.Instance);
                    _activeSurfacesProperty = _navMeshSurfaceType.GetProperty("activeSurfaces", BindingFlags.Public | BindingFlags.Static);
                }

                // Try to find NavMesh type (UnityEngine.AI namespace - still used by the package)
                _navMeshType = Type.GetType("UnityEngine.AI.NavMesh, UnityEngine.AIModule");
                if (_navMeshType == null)
                {
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        _navMeshType = assembly.GetType("UnityEngine.AI.NavMesh");
                        if (_navMeshType != null) break;
                    }
                }

                if (_navMeshType != null)
                {
                    _calculateTriangulationMethod = _navMeshType.GetMethod("CalculateTriangulation", BindingFlags.Public | BindingFlags.Static);
                    _removeAllNavMeshDataMethod = _navMeshType.GetMethod("RemoveAllNavMeshData", BindingFlags.Public | BindingFlags.Static);
                }

                // Check both package installation and required types/methods
                bool hasRequiredTypes = _navMeshSurfaceType != null && _buildNavMeshMethod != null && _navMeshType != null;

                // If package is installed but types are missing, check compilation status
                if (packageInstalled && !hasRequiredTypes)
                {
                    bool isCompiling = IsCompilingNow();
                    string compilationStatus = isCompiling ? "compiling" : "idle";
                    
                    // Collect diagnostic information
                    var loadedAssemblies = System.AppDomain.CurrentDomain.GetAssemblies()
                        .Where(a => a.GetName().Name.Contains("AI") || a.GetName().Name.Contains("Navigation"))
                        .Select(a => a.GetName().Name)
                        .ToList();
                    
                    string diagnosticInfo = "";
                    if (loadedAssemblies.Count > 0)
                    {
                        diagnosticInfo = $" Found related assemblies: {string.Join(", ", loadedAssemblies)}.";
                    }
                    else
                    {
                        diagnosticInfo = " No AI/Navigation assemblies found in loaded assemblies.";
                    }
                    
                    string typeStatus = "";
                    if (_navMeshSurfaceType == null)
                    {
                        typeStatus += " NavMeshSurface type not found.";
                    }
                    else
                    {
                        typeStatus += $" NavMeshSurface found, but methods missing: BuildNavMesh={_buildNavMeshMethod != null}, UpdateNavMesh={_updateNavMeshMethod != null}, activeSurfaces={_activeSurfacesProperty != null}.";
                    }
                    
                    if (_navMeshType == null)
                    {
                        typeStatus += " NavMesh type not found.";
                    }
                    
                    CodelyLogger.LogWarning(
                        $"[ManageBake] com.unity.ai.navigation package is installed but required types/methods are not available. " +
                        $"Editor is currently {compilationStatus}.{diagnosticInfo}{typeStatus} " +
                        (isCompiling 
                            ? "Please wait for compilation to complete, then call 'unity_editor { \"action\": \"wait_for_idle\" }' before retrying."
                            : "The package may need to be reloaded. Try restarting Unity or wait a moment and retry.")
                    );
                }

                // Package installation check is primary, but we also need the types to be available.
                // Compiling still refuses the operation (the reflected handles cannot be trusted
                // across the reload that is coming), but that refusal is not a fact about the
                // project and must not be cached.
                resolved = packageInstalled && hasRequiredTypes;
                if (settled)
                    _hasAINavigation = resolved;
            }
            catch (Exception ex)
            {
                CodelyLogger.LogWarning($"[ManageBake] Error checking for AI Navigation package: {ex.Message}");
                resolved = false;
            }

            return resolved && settled;
        }

        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "bake_navmesh", BakeNavMesh },
                { "bake_lighting", p => RunToCompletion(new BakeLightingJob(), p, 600) },
                { "clear_navmesh", _ => ClearNavMesh() },
                { "clear_baked_data", _ => ClearBakedData() },
            };

        public static object HandleCommand(JObject @params)
            => ActionRouter.Route(@params, ActionHandlers);

        private static object BakeNavMesh(JObject @params)
        {
            try
            {
                // Reset cache and re-check if first check fails (in case package was just installed)
                if (!HasAINavigation())
                {
                    ResetAINavigationCache();
                    if (!HasAINavigation())
                    {
                        // Check if package is installed but types are not available
                        bool packageInstalled = false;
                        try
                        {
#if UNITY_2021_2_OR_NEWER
                            var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
                            packageInstalled = packages.Any(p => p.name == "com.unity.ai.navigation");
#else
                            var listRequest = Client.List(true, false);
                            while (!listRequest.IsCompleted)
                            {
                                System.Threading.Thread.Sleep(50);
                            }
                            if (listRequest.Status == StatusCode.Success)
                            {
                                packageInstalled = listRequest.Result.Any(p => p.name == "com.unity.ai.navigation");
                            }
#endif
                        }
                        catch { }
                        
                        bool isCompiling = IsCompilingNow();
                        
                        string errorMessage;
                        if (packageInstalled && isCompiling)
                        {
                            errorMessage = 
                                "[EXPERIMENTAL] NavMesh baking requires AI Navigation package types to be loaded. " +
                                "The package is installed but Unity is currently compiling. " +
                                "Please wait for compilation to complete by calling 'unity_editor { \"action\": \"wait_for_idle\" }', then retry.";
                        }
                        else if (packageInstalled)
                        {
                            errorMessage = 
                                "[EXPERIMENTAL] NavMesh baking requires AI Navigation package types to be loaded. " +
                                "The package 'com.unity.ai.navigation' is installed but required types are not available. " +
                                "This may happen if: (1) compilation is in progress, (2) the package needs to be reloaded, or (3) Unity needs to be restarted. " +
                                "Try: (1) Call 'unity_editor { \"action\": \"wait_for_idle\" }' to ensure compilation is complete, " +
                                "(2) Wait a few seconds and retry, or (3) Restart Unity.";
                        }
                        else
                        {
                            errorMessage = 
                                "[EXPERIMENTAL] NavMesh baking requires AI Navigation package. " +
                                "Install 'com.unity.ai.navigation' via Package Manager using: " +
                                "'unity_package { \"action\": \"install_package\", \"id_or_url\": \"com.unity.ai.navigation\" }', " +
                                "then wait for installation and compilation to complete using 'unity_editor { \"action\": \"wait_for_idle\" }'.";
                        }
                        
                        return Response.Error(errorMessage);
                    }
                }

                // Get all active NavMeshSurface components in the scene
                List<object> surfaces = new List<object>();
                if (_activeSurfacesProperty != null)
                {
                    var activeSurfaces = _activeSurfacesProperty.GetValue(null);
                    if (activeSurfaces is System.Collections.IList surfaceList)
                    {
                        foreach (var surface in surfaceList)
                        {
                            surfaces.Add(surface);
                        }
                    }
                }

                if (surfaces.Count == 0)
                {
                    // Fallback: find all NavMeshSurface components using Resources.FindObjectsOfTypeAll
                    if (_navMeshSurfaceType != null)
                    {
                        var allObjects = Resources.FindObjectsOfTypeAll(_navMeshSurfaceType);
                        foreach (var obj in allObjects)
                        {
                            if (obj != null)
                            {
                                surfaces.Add(obj);
                            }
                        }
                    }
                }

                if (surfaces.Count == 0)
                {
                    return Response.Error("[EXPERIMENTAL] No NavMeshSurface components found in the scene. Add a NavMeshSurface component to a GameObject to bake NavMesh.");
                }

                // Check if we should use async baking (UpdateNavMesh) or sync baking (BuildNavMesh)
                bool useAsync = @params["async"]?.ToObject<bool?>() ?? false;
                List<AsyncOperation> asyncOps = new List<AsyncOperation>();

                if (useAsync && _updateNavMeshMethod != null)
                {
                    // Use async UpdateNavMesh for each surface that has existing data
                    foreach (var surface in surfaces)
                    {
                        try
                        {
                            var navMeshDataProperty = _navMeshSurfaceType.GetProperty("navMeshData");
                            if (navMeshDataProperty != null)
                            {
                                var navMeshData = navMeshDataProperty.GetValue(surface);
                                if (navMeshData != null)
                                {
                                    var asyncOp = _updateNavMeshMethod.Invoke(surface, new object[] { navMeshData }) as AsyncOperation;
                                    if (asyncOp != null)
                                    {
                                        asyncOps.Add(asyncOp);
                                    }
                                }
                            }
                        }
                        catch
                        {
                            // If UpdateNavMesh fails, fall back to BuildNavMesh
                        }
                    }
                }

                // If no async operations were started, use synchronous BuildNavMesh, which has
                // already finished by the time it returns.
                if (asyncOps.Count == 0)
                {
                    foreach (var surface in surfaces)
                    {
                        _buildNavMeshMethod?.Invoke(surface, null);
                    }

                    // The surface's navMeshData reference is serialized into the scene: without this
                    // the bake is discarded on the next quit, with no save prompt.
                    MarkBakedScenesDirty();

                    return Response.Success("[EXPERIMENTAL] NavMesh baking completed", new
                    {
                        type = "navmesh",
                        hasNavMeshData = HasAnyNavMeshData(surfaces),
                        surfacesBaked = surfaces.Count,
                    });
                }

                // Async surfaces: run to completion instead of answering "pending" and leaving the
                // client to poll a callback that would not survive an incidental domain reload.
                return RunToCompletion(
                    new NavMeshBakeJob { Operations = asyncOps, SurfaceCount = surfaces.Count },
                    @params, 600);
            }
            catch (Exception e)
            {
                return Response.Error($"[EXPERIMENTAL] Failed to start NavMesh baking: {e.Message}");
            }
        }

        private static object ClearNavMesh()
        {
            try
            {
                if (!HasAINavigation())
                {
                    return Response.Error("[EXPERIMENTAL] NavMesh operations require AI Navigation package.");
                }

                // The global clear unregisters the running NavMesh instances and changes no
                // serialized data, so it is never counted as a cleared surface.
                if (_removeAllNavMeshDataMethod != null)
                {
                    _removeAllNavMeshDataMethod.Invoke(null, null);
                }

                int clearedCount = 0;
                if (_activeSurfacesProperty != null && _navMeshSurfaceType != null)
                {
                    var activeSurfaces = _activeSurfacesProperty.GetValue(null);
                    if (activeSurfaces is System.Collections.IList surfaceList)
                    {
                        var navMeshDataProperty = _navMeshSurfaceType.GetProperty("navMeshData");
                        var removeDataMethod = _navMeshSurfaceType.GetMethod("RemoveData", BindingFlags.Public | BindingFlags.Instance);
                        foreach (var surface in surfaceList)
                        {
                            try
                            {
                                // A Prefab Stage scene is the prefab asset, not the user's scene;
                                // clearing there would edit the source behind their back.
                                if (surface is Component owner && !IsEditableScene(owner.gameObject.scene))
                                    continue;

                                // Drops the runtime instance. RemoveData deliberately leaves the
                                // serialized reference alone, so on its own it neither persists nor
                                // proves a clear; it is only the runtime half of the operation.
                                removeDataMethod?.Invoke(surface, null);

                                // A surface that holds no data has nothing serialized to clear:
                                // counting it would mark a clean scene as changed.
                                if (navMeshDataProperty == null || navMeshDataProperty.GetValue(surface) == null)
                                    continue;

                                // Persist the clear: null the serialized binding and dirty only the
                                // object that owns it. The NavMeshData asset itself is left alone;
                                // another surface may still reference it.
                                ClearSurfaceDataReference(surface, navMeshDataProperty);
                                MarkClearedSurfaceDirty(surface);
                                clearedCount++;
                            }
                            catch { }
                        }
                    }
                }

                return Response.Success($"[EXPERIMENTAL] NavMesh data cleared ({clearedCount} surfaces).");
            }
            catch (Exception e)
            {
                return Response.Error($"[EXPERIMENTAL] Failed to clear NavMesh: {e.Message}");
            }
        }

        /// <summary>
        /// Nulls the surface's serialized <c>navMeshData</c> reference. A C# property write is
        /// invisible to Unity's prefab override system, so a Prefab instance would re-inherit the
        /// prefab's binding on the next load; writing through <see cref="SerializedObject"/> records
        /// the instance override. The property write is the fallback for a stand-in surface or a
        /// package whose serialized field is renamed, where the override is recorded explicitly.
        /// </summary>
        private static void ClearSurfaceDataReference(object surface, PropertyInfo navMeshDataProperty)
        {
            if (surface is Component component)
            {
                var serialized = new SerializedObject(component);
                var data = serialized.FindProperty("m_NavMeshData");
                if (data != null && data.propertyType == SerializedPropertyType.ObjectReference)
                {
                    data.objectReferenceValue = null;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }

            navMeshDataProperty.SetValue(surface, null);
            if (surface is Component instance)
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
        }

        /// <summary>
        /// True for a scene the user owns: loaded, valid, and not a preview scene (Prefab Stage,
        /// material preview), whose contents belong to an asset rather than to the open scene.
        /// </summary>
        private static bool IsEditableScene(Scene scene)
            => scene.IsValid() && scene.isLoaded && !EditorSceneManager.IsPreviewScene(scene);

        /// <summary>
        /// Marks the object owning a surface this call cleared, and the scene it lives in, as
        /// modified so the nulled <c>navMeshData</c> reference is written when the user saves. Only
        /// the scenes the clear actually changed are touched; the bake paths cannot tell which scene
        /// a bake wrote to and mark them all instead.
        /// </summary>
        private static void MarkClearedSurfaceDirty(object surface)
        {
            if (surface is UnityEngine.Object owner)
                EditorUtility.SetDirty(owner);

            if (surface is Component component && IsEditableScene(component.gameObject.scene))
                EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
        }

        private static object ClearBakedData()
        {
            try
            {
                // Lightmapping.Clear only drops the in-memory bindings; the scene still serializes
                // them, so it has to be marked dirty or the clear is undone by the next quit.
                bool hadData = Lightmapping.lightingDataAsset != null;
                Lightmapping.Clear();
                if (hadData)
                    MarkBakedScenesDirty();

                return Response.Success("[EXPERIMENTAL] Baked lighting data cleared.");
            }
            catch (Exception e)
            {
                return Response.Error($"[EXPERIMENTAL] Failed to clear baked data: {e.Message}");
            }
        }
    }
}

