using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
#if UNITY_2021_2_OR_NEWER
using UnityEditor.Build;
#endif
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Centralized state composition for Unity Editor state.
    /// State is always computed fresh from the live editor, and only when a
    /// client explicitly asks for it (manage_editor.get_state). There is no
    /// revision counter, dirty tracking, delta generation, or staleness
    /// notification.
    /// </summary>
    public static class StateComposer
    {
        /// <summary>
        /// Most console errors kept for <c>console.lastErrors</c>. get_state is read by a
        /// structured client that needs the whole reply, and a broken build can log hundreds of
        /// distinct errors; without a bound those alone push the reply over the response size cap,
        /// which replaces it with a file pointer and loses isPlaying/isCompiling with it. The
        /// newest are kept because they are the ones the caller's last action produced; the full
        /// list stays available from read_console.
        /// </summary>
        public const int MaxLastConsoleErrors = 20;

        // Console state tracking (shared with ReadConsole)
        private static int _consoleUnreadCount = 0;
        private static readonly List<object> _lastConsoleErrors = new List<object>();
        private static readonly object _consoleLock = new object();

        // Touched assets tracking
        private static readonly List<object> _touchedAssets = new List<object>();
        private static readonly object _assetsLock = new object();

        /// <summary>
        /// Builds a complete, up-to-date Unity state snapshot.
        /// </summary>
        public static object BuildFullState()
        {
            var state = new
            {
                editor = BuildEditorState(),
                project = BuildProjectState(),
                scene = BuildSceneState(),
                selection = BuildSelectionState(),
                console = BuildConsoleState(),
                assets = BuildAssetsState()
            };

            return state;
        }

        /// <summary>
        /// Builds editor-specific state.
        /// </summary>
        public static object BuildEditorState()
        {
            var playMode = EditorApplication.isPaused ? "paused" :
                          (EditorApplication.isPlaying ? "playing" : "stopped");

            // Get focused window
            string focusedWindow = null;
            if (EditorWindow.focusedWindow != null)
            {
                focusedWindow = EditorWindow.focusedWindow.GetType().Name;
            }

            // Determine if operations require focus
            // This is a heuristic - some operations need the editor to be focused
            bool requiresFocusForOperations = DetermineIfFocusRequired();

            return new
            {
                playMode = playMode,
                focusedWindow = focusedWindow,
                requiresFocusForOperations = requiresFocusForOperations,
                isCompiling = EditorApplication.isCompiling,
                isUpdating = EditorApplication.isUpdating,
                lastCompilation = BuildLastCompilationState(),
                timeSinceStartup = (float)EditorApplication.timeSinceStartup
            };
        }

        /// <summary>
        /// Builds last compilation state.
        ///
        /// NOTE:
        /// - This is intentionally minimal and only reports whether Unity is
        ///   currently compiling ("started" vs "idle").
        /// - It is NOT a per-compilation snapshot and does NOT expose error/
        ///   warning counts for any specific pipeline.
        /// - For accurate diagnostics (including error/warning counts), callers
        ///   must use the start_compilation_pipeline response data and the
        ///   Unity console (read_console / unity_console).
        /// </summary>
        private static object BuildLastCompilationState()
        {
            var status = EditorApplication.isCompiling ? "started" : "idle";

            return new
            {
                status = status
            };
        }

        /// <summary>
        /// Determines if current operations require focus.
        /// </summary>
        private static bool DetermineIfFocusRequired()
        {
            // Heuristic: Some operations need focus, especially during Play mode
            // or when performing visual operations like scene manipulation
            if (EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                return true;
            }

            // Check if SceneView needs focus for certain operations
            var sceneView = EditorWindow.focusedWindow as SceneView;
            if (sceneView != null)
            {
                return false; // Already focused
            }

            return false; // Default: focus not strictly required
        }

        /// <summary>
        /// Builds project-specific state.
        ///
        /// There is no <c>dirty</c> field: the editor exposes no reliable signal for "project
        /// settings/serialized project data modified", and a permanently <c>false</c> placeholder
        /// reads as a verified clean state. Document dirtiness is reported where it is real
        /// (<c>scene.dirty</c>).
        /// <c>packagesSource</c> says how complete the package list is: <c>registered</c> and
        /// <c>lock</c> list direct and indirect packages; <c>manifest</c> lists direct
        /// dependencies only, so absence there does not mean a package is uninstalled.
        /// </summary>
        public static object BuildProjectState()
        {
            return new
            {
                srp = DetectRenderPipeline(),
                defineSymbols = GetScriptingDefineSymbols(),
                packages = GetInstalledPackages(out string packagesSource),
                packagesSource = packagesSource
            };
        }

        private static string DetectRenderPipeline()
        {
            var currentRP = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            return currentRP == null ? "builtin" : ClassifyRenderPipeline(currentRP.GetType());
        }

        /// <summary>
        /// Known official pipeline asset type names and their assemblies, matched as complete
        /// identities (whole name, ordinal equality — never a substring). String names keep the
        /// SRP packages optional: this classifier compiles whether or not URP/HDRP is installed,
        /// and a missing package cannot break the lookup. Early-preview namespaces are listed so
        /// an old editor running a preview pipeline still resolves.
        /// </summary>
        private static readonly string[] HdrpAssetTypeNames =
        {
            "UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset",
            "UnityEngine.Experimental.Rendering.HDPipeline.HDRenderPipelineAsset",
        };
        private static readonly string[] HdrpAssemblyNames =
        {
            "Unity.RenderPipelines.HighDefinition.Runtime",
        };
        private static readonly string[] UrpAssetTypeNames =
        {
            "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset",
            "UnityEngine.Rendering.LWRP.LightweightRenderPipelineAsset",
            "UnityEngine.Experimental.Rendering.LightweightPipeline.LightweightRenderPipelineAsset",
        };
        private static readonly string[] UrpAssemblyNames =
        {
            "Unity.RenderPipelines.Universal.Runtime",
            "Unity.RenderPipelines.Lightweight.Runtime",
        };

        /// <summary>
        /// Maps a render-pipeline asset type onto <c>builtin</c> / <c>urp</c> / <c>hdrp</c>.
        /// The pipeline is identified by the asset's identity, not by its spelling: the base
        /// chain is walked and each level must match a known official pipeline asset type name
        /// or assembly name as a complete identity, so a project namespace like
        /// <c>Acme.YourProject</c> cannot classify as URP through a coincidental substring,
        /// and a project type deriving from a known pipeline asset still resolves. Anything the
        /// bridge does not recognize falls back to the <c>builtin</c> compatibility value.
        /// Internal: tests pin the classifier against representative type names.
        /// </summary>
        internal static string ClassifyRenderPipeline(Type pipelineAssetType)
        {
            if (pipelineAssetType == null)
                return "builtin";

            for (Type type = pipelineAssetType;
                 type != null && type != typeof(UnityEngine.Rendering.RenderPipelineAsset);
                 type = type.BaseType)
            {
                string classified = ClassifyPipelineIdentity(
                    type.FullName, type.Assembly.GetName().Name);
                if (classified != null)
                    return classified;
            }

            return "builtin";
        }

        /// <summary>
        /// Matches one level of the base chain against the known official pipeline assets.
        /// Exact whole-name comparison only — a bare substring lookup would misread unrelated
        /// project names (e.g. <c>YourProject</c> contains <c>urp</c>). Returns <c>null</c> for
        /// any identity the bridge does not know.
        /// Internal: tests pin the identity matcher directly.
        /// </summary>
        internal static string ClassifyPipelineIdentity(string typeFullName, string assemblyName)
        {
            if (ContainsExact(HdrpAssetTypeNames, typeFullName) ||
                ContainsExact(HdrpAssemblyNames, assemblyName))
                return "hdrp";

            if (ContainsExact(UrpAssetTypeNames, typeFullName) ||
                ContainsExact(UrpAssemblyNames, assemblyName))
                return "urp";

            return null;
        }

        private static bool ContainsExact(string[] knownNames, string name)
            => name != null && Array.IndexOf(knownNames, name) >= 0;

        private static string[] GetScriptingDefineSymbols()
        {
            // Get scripting define symbols for current build target
            var buildTargetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
#if UNITY_2021_2_OR_NEWER
            var symbols = PlayerSettings.GetScriptingDefineSymbols(
                NamedBuildTarget.FromBuildTargetGroup(buildTargetGroup));
#else
            var symbols = PlayerSettings.GetScriptingDefineSymbolsForGroup(buildTargetGroup);
#endif
            return string.IsNullOrEmpty(symbols) ?
                new string[0] :
                symbols.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>
        /// Names of the packages registered in the project, direct and indirect, sorted so a
        /// repeated read is comparable. Empty only when the package manager cannot answer.
        /// <paramref name="source"/> reports how the list was obtained and how complete it is.
        /// </summary>
        private static string[] GetInstalledPackages(out string source)
        {
            try
            {
#if UNITY_2021_2_OR_NEWER
                // Local, synchronous lookup — no network round-trip.
                var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
                source = "registered";
                return SortPackageNames(packages.Select(package => package.name));
#else
                // Older editors only expose the asynchronous Client.List, and this read runs on
                // the editor's main thread: waiting for a UPM request there freezes the editor
                // whenever the request is slow, with no timeout. Read the files UPM itself keeps
                // up to date instead — no request, no wait.
                return ReadPackageNamesFromPackageFiles(null, out source);
#endif
            }
            catch (Exception e)
            {
                // A state read is diagnostic: a package-manager hiccup must not fail get_state
                // or invent package names.
                CodelyLogger.LogWarning(
                    $"[StateComposer] Could not list installed packages: {e.Message}");
                source = "unavailable";
                return new string[0];
            }
        }

        /// <summary>
        /// Reads package names from the project's package files: <c>packages-lock.json</c> lists
        /// every resolved package (direct and indirect), <c>manifest.json</c> at least the direct
        /// dependencies. Used where the registered-package API is unavailable.
        /// <paramref name="source"/> reports which file answered, so a caller can tell a partial
        /// manifest listing from a complete one.
        /// Internal: only reachable on editors older than 2021.2, so tests pin the reader directly.
        /// </summary>
        /// <param name="packagesFolder">Project <c>Packages</c> folder; resolved when null.</param>
        /// <param name="source">One of <c>lock</c>, <c>manifest</c>, <c>unavailable</c>.</param>
        internal static string[] ReadPackageNamesFromPackageFiles(
            string packagesFolder, out string source)
        {
            if (string.IsNullOrEmpty(packagesFolder))
            {
                string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
                packagesFolder = System.IO.Path.Combine(projectRoot ?? string.Empty, "Packages");
            }

            // Most-resolved first: the lock file covers indirect packages the manifest omits.
            foreach (string fileName in new[] { "packages-lock.json", "manifest.json" })
            {
                string path = System.IO.Path.Combine(packagesFolder, fileName);
                if (!System.IO.File.Exists(path))
                    continue;

                try
                {
                    var root = Codely.Newtonsoft.Json.Linq.JObject.Parse(
                        System.IO.File.ReadAllText(path));
                    if (root["dependencies"] is Codely.Newtonsoft.Json.Linq.JObject dependencies)
                    {
                        source = fileName == "packages-lock.json" ? "lock" : "manifest";
                        return SortPackageNames(
                            dependencies.Properties().Select(property => property.Name));
                    }
                }
                catch (Exception e)
                {
                    // A half-written file must not fail the whole state read; try the next one.
                    CodelyLogger.LogWarning(
                        $"[StateComposer] Could not read {fileName}: {e.Message}");
                }
            }

            source = "unavailable";
            return new string[0];
        }

        private static string[] SortPackageNames(IEnumerable<string> names)
            => names.Where(name => !string.IsNullOrEmpty(name))
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray();

        /// <summary>
        /// Builds scene-specific state.
        /// </summary>
        public static object BuildSceneState()
        {
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            return new
            {
                activeScenePath = activeScene.path,
                dirty = activeScene.isDirty,
                hasNavMeshData = HasNavMeshData(),
                hasLightingData = HasLightingData()
            };
        }

        private static bool HasNavMeshData()
        {
            // Check if current scene has NavMesh data using runtime reflection
            try
            {
                // First, try to check NavMeshSurface components (com.unity.ai.navigation package)
                Type navMeshSurfaceType = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");
                if (navMeshSurfaceType == null)
                {
                    // Fallback: search in loaded assemblies
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        navMeshSurfaceType = assembly.GetType("Unity.AI.Navigation.NavMeshSurface");
                        if (navMeshSurfaceType != null) break;
                    }
                }

                if (navMeshSurfaceType != null)
                {
                    // Check NavMeshSurface components for navMeshData
                    var activeSurfacesProperty = navMeshSurfaceType.GetProperty("activeSurfaces", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (activeSurfacesProperty != null)
                    {
                        var activeSurfaces = activeSurfacesProperty.GetValue(null);
                        if (activeSurfaces is System.Collections.IList surfaceList && surfaceList.Count > 0)
                        {
                            var navMeshDataProperty = navMeshSurfaceType.GetProperty("navMeshData");
                            if (navMeshDataProperty != null)
                            {
                                foreach (var surface in surfaceList)
                                {
                                    if (surface != null)
                                    {
                                        var navMeshData = navMeshDataProperty.GetValue(surface);
                                        if (navMeshData != null)
                                        {
                                            return true;
                                        }
                                    }
                                }
                            }
                        }
                    }

                    // Also check all NavMeshSurface components in the scene (including inactive)
                    var allSurfaces = Resources.FindObjectsOfTypeAll(navMeshSurfaceType);
                    if (allSurfaces != null && allSurfaces.Length > 0)
                    {
                        var navMeshDataProperty = navMeshSurfaceType.GetProperty("navMeshData");
                        if (navMeshDataProperty != null)
                        {
                            foreach (var surface in allSurfaces)
                            {
                                if (surface != null)
                                {
                                    var navMeshData = navMeshDataProperty.GetValue(surface);
                                    if (navMeshData != null)
                                    {
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }

                // Fallback: Try to find NavMesh type using reflection (for built-in NavMesh)
                Type navMeshType = Type.GetType("UnityEngine.AI.NavMesh, UnityEngine.AIModule");
                if (navMeshType == null)
                {
                    // Fallback: search in loaded assemblies
                    foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        navMeshType = assembly.GetType("UnityEngine.AI.NavMesh");
                        if (navMeshType != null) break;
                    }
                }

                if (navMeshType == null)
                    return false;

                // Get CalculateTriangulation method
                MethodInfo calculateTriangulationMethod = navMeshType.GetMethod("CalculateTriangulation", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (calculateTriangulationMethod == null)
                    return false;

                // Call CalculateTriangulation using reflection
                var triangulation = calculateTriangulationMethod.Invoke(null, null);
                if (triangulation == null)
                    return false;

                // NavMeshTriangulation exposes vertices as a public field.
                var verticesField = triangulation.GetType().GetField("vertices", BindingFlags.Public | BindingFlags.Instance);
                if (verticesField == null)
                    return false;

                var vertices = verticesField.GetValue(triangulation) as Array;
                return vertices != null && vertices.Length > 0;
            }
            catch
            {
                // If any error occurs, assume no NavMesh data
                return false;
            }
        }

        private static bool HasLightingData()
        {
            // Check if current scene has baked lighting
            return Lightmapping.lightingDataAsset != null;
        }

        /// <summary>
        /// Builds selection state.
        /// </summary>
        public static object BuildSelectionState()
        {
            var activeObject = Selection.activeGameObject;
            object activeObjectInfo = null;

            if (activeObject != null)
            {
                activeObjectInfo = new
                {
                    id = activeObject.FormatStableInstanceId(),
                    name = activeObject.name,
                    hierarchy_path = GetHierarchyPath(activeObject)
                };
            }

            return new
            {
                activeObject = activeObjectInfo
            };
        }

        private static string GetHierarchyPath(GameObject go)
        {
            if (go == null) return "";

            var path = go.name;
            var parent = go.transform.parent;

            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }

        /// <summary>
        /// Builds console state with real tracking data.
        /// </summary>
        public static object BuildConsoleState()
        {
            lock (_consoleLock)
            {
                return new
                {
                    unreadCount = _consoleUnreadCount,
                    lastErrors = _lastConsoleErrors.ToArray()
                };
            }
        }

        /// <summary>
        /// Updates console state tracking. Called by ReadConsole with errors ordered oldest
        /// first; only the newest <see cref="MaxLastConsoleErrors"/> are kept.
        /// </summary>
        public static void UpdateConsoleState(int unreadCount = 0, object[] lastErrors = null)
        {
            lock (_consoleLock)
            {
                _consoleUnreadCount = unreadCount;
                _lastConsoleErrors.Clear();
                if (lastErrors != null)
                {
                    int skip = Math.Max(0, lastErrors.Length - MaxLastConsoleErrors);
                    for (int i = skip; i < lastErrors.Length; i++)
                        _lastConsoleErrors.Add(lastErrors[i]);
                }
            }
        }

        /// <summary>
        /// Builds assets state with tracked touched assets.
        /// </summary>
        public static object BuildAssetsState()
        {
            lock (_assetsLock)
            {
                return new
                {
                    touched = _touchedAssets.ToArray()
                };
            }
        }

        /// <summary>
        /// Adds a touched asset to tracking. Called by asset operations.
        /// </summary>
        public static void AddTouchedAsset(string path, bool imported = false, bool hasMeta = true)
        {
            lock (_assetsLock)
            {
                _touchedAssets.Add(new { path, imported, hasMeta });
                // Keep only last 100 entries
                while (_touchedAssets.Count > 100)
                {
                    _touchedAssets.RemoveAt(0);
                }
            }
        }

        /// <summary>
        /// Clears touched assets list.
        /// </summary>
        public static void ClearTouchedAssets()
        {
            lock (_assetsLock)
            {
                _touchedAssets.Clear();
            }
        }
    }
}
