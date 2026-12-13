using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    internal static class ManageScene
    {
        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "get_hierarchy", _ => GetSceneHierarchy() },
            };

        // Cowork calls these directly. Keep the agent's scene context catalog read-only.
        private static readonly Dictionary<string, Func<JObject, object>> StreamActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "prepare_editor_stream", args => HandleStreamScene("prepare_editor_stream", args) },
                { "list_stream_scenes", args => HandleStreamScene("list_stream_scenes", args) },
                { "inspect_stream_scene", args => HandleStreamScene("inspect_stream_scene", args) },
                { "open_stream_scene", args => HandleStreamScene("open_stream_scene", args) },
            };

        public static object HandleCommand(JObject @params)
        {
            string action = @params?["action"]?.ToString().ToLowerInvariant();
            var handlers = action != null && StreamActionHandlers.ContainsKey(action)
                ? StreamActionHandlers
                : ActionHandlers;
            return ActionRouter.Route(@params, handlers);
        }

        private static string GetStreamSceneEditState(string targetGuid, Scene active, Scene[] loaded)
        {
            var scenes = new JArray();
            foreach (var scene in loaded)
                scenes.Add(new JArray(scene.GetStableSceneHandle(), scene.path, scene.isDirty,
                    scene.isDirty ? GetDirtySceneFingerprint(scene) : null));

            // The Undo group also invalidates confirmation after an editor interaction
            // that does not edit objects in the scene hierarchy (e.g. Lighting settings).
            return new JArray(targetGuid, active.GetStableSceneHandle(), Undo.GetCurrentGroup(), scenes)
                .ToString(Codely.Newtonsoft.Json.Formatting.None);
        }

        private static string GetDirtySceneFingerprint(Scene scene)
        {
            var revisions = new StringBuilder();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                {
                    AppendObjectRevision(revisions, transform.gameObject);
                    foreach (var component in transform.GetComponents<Component>())
                        AppendObjectRevision(revisions, component);
                }
            }

            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(revisions.ToString())));
        }

        private static void AppendObjectRevision(StringBuilder revisions, UnityEngine.Object obj)
        {
            // Keep missing scripts in the snapshot without asking EditorUtility about a null object.
            if (obj == null)
                revisions.Append("missing;");
            else
                revisions.Append(obj.GetStableInstanceId()).Append(':')
                    .Append(EditorUtility.GetDirtyCount(obj)).Append(';');
        }

        private static bool IsStreamSceneExtension(string path) =>
            path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".scene", StringComparison.OrdinalIgnoreCase);

        private static bool IsStreamScenePath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)
                || !IsStreamSceneExtension(path) || path.Contains("\\") || path.Contains(":")
                || path.Split('/').Any(part => part == "." || part == ".." || part.Length == 0))
                return false;
            var project = Path.GetDirectoryName(Application.dataPath);
            var current = project;
            foreach (var part in path.Split('/'))
            {
                current = Path.Combine(current, part);
                if ((File.Exists(current) || Directory.Exists(current)) &&
                    (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return false;
            }
            return File.Exists(current) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
        }

        private static object StreamSceneInfo(string path)
            => new { guid = AssetDatabase.AssetPathToGUID(path), path, title = Path.GetFileNameWithoutExtension(path) };

        private static object HandleStreamScene(string action, JObject args)
        {
            var active = SceneManager.GetActiveScene();
            var activeGuid = AssetDatabase.AssetPathToGUID(active.path);
            if (action == "list_stream_scenes")
            {
                var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                    .Select(AssetDatabase.GUIDToAssetPath).Where(IsStreamScenePath)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).Select(StreamSceneInfo).ToArray();
                return Response.Success("Saved scenes", new { scenes, activeGuid });
            }

            if (action == "prepare_editor_stream")
            {
                var view = args["view"]?.ToString() ?? "scene_view";
                if (view != "scene_view" && view != "game_view")
                    return Response.Error("Use scene_view or game_view.");
                var scenePath = args["scenePath"]?.ToString();
                var title = args["title"]?.ToString().Trim();
                if (view == "game_view" && scenePath == null)
                {
                    return Response.Success("Game View ready for delivery", new {
                        sceneStream = string.IsNullOrEmpty(title) ? (object)new { view } : new { view, title }
                    });
                }
                if (!IsStreamScenePath(scenePath))
                    return Response.Error("The saved scene could not be found in this project.");
                return Response.Success("Scene ready for delivery", new {
                    sceneStream = new {
                        view, guid = AssetDatabase.AssetPathToGUID(scenePath), path = scenePath,
                        title = string.IsNullOrEmpty(title) ? Path.GetFileNameWithoutExtension(scenePath) : title
                    }
                });
            }

            var guid = args["guid"]?.ToString();
            var resolvedScenePath = !string.IsNullOrEmpty(guid) && System.Text.RegularExpressions.Regex.IsMatch(guid, "^[a-fA-F0-9]{32}$")
                ? AssetDatabase.GUIDToAssetPath(guid) : null;
            if (!IsStreamScenePath(resolvedScenePath))
                return Response.Error("The saved scene could not be found in this project.");
            guid = AssetDatabase.AssetPathToGUID(resolvedScenePath);

            var loaded = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            bool dirty = loaded.Any(scene => scene.isDirty || string.IsNullOrEmpty(scene.path));
            var editState = GetStreamSceneEditState(guid, active, loaded);
            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            if (action == "inspect_stream_scene")
                return Response.Success("Scene inspected", new { scene = StreamSceneInfo(resolvedScenePath), activeGuid, dirty, playing, editState });
            if (activeGuid == guid)
                return Response.Success("Scene already active", new { scene = StreamSceneInfo(resolvedScenePath) });
            if (playing || args["editState"]?.ToString() != editState)
                return Response.Error("Editor state changed. Check the scene and try again.");
            if (dirty)
            {
                if (args["save"]?.Value<bool>() != true)
                    return Response.Error("Save confirmation is required.");
                // A Save As dialog would keep the TCP command on the main thread
                // past the caller's deadline. Reject before writing any other scene.
                if (loaded.Any(scene => string.IsNullOrEmpty(scene.path)))
                    return Response.Error("Save untitled scenes in the editor before switching.");
                foreach (var scene in loaded.Where(scene => scene.isDirty))
                    if (!EditorSceneManager.SaveScene(scene, scene.path))
                        return Response.Error("Scene save failed.");
            }
            resolvedScenePath = AssetDatabase.GUIDToAssetPath(guid);
            if (!IsStreamScenePath(resolvedScenePath) || EditorApplication.isPlayingOrWillChangePlaymode)
                return Response.Error("The target scene or editor state changed before loading.");
            EditorSceneManager.OpenScene(resolvedScenePath, OpenSceneMode.Single);
            return Response.Success("Scene opened", new { scene = StreamSceneInfo(resolvedScenePath) });
        }

        private static object GetSceneHierarchy()
        {
            try
            {
                Scene activeScene = EditorSceneManager.GetActiveScene();
                if (!activeScene.IsValid() || !activeScene.isLoaded)
                {
                    return Response.Error(
                        "No valid and loaded scene is active to get hierarchy from."
                    );
                }

                GameObject[] rootObjects = activeScene.GetRootGameObjects();
                
                // Count total GameObjects to avoid massive responses
                int totalObjectCount = 0;
                foreach (var rootObj in rootObjects)
                {
                    totalObjectCount += CountGameObjectsRecursive(rootObj);
                }
                
                // If too many objects would be serialized, return a shallow root-only tree with hints.
                if (totalObjectCount > 500)
                {
                    var roots = rootObjects
                        .Where(go => go != null)
                        .Select(go => new Dictionary<string, object>
                        {
                            { "name", go.name },
                            { "instanceID", go.FormatStableInstanceId() },
                            { "activeSelf", go.activeSelf },
                            { "activeInHierarchy", go.activeInHierarchy },
                            { "tag", go.tag },
                            { "layer", go.layer },
                            { "isStatic", go.isStatic },
                            { "childCount", go.transform != null ? go.transform.childCount : 0 },
                            { "children", new List<object>() }, // Keep tree shape (shallow)
                        })
                        .ToList();

                    return Response.Success(
                        $"Scene hierarchy is large ({totalObjectCount} GameObjects). Returned root objects only (children omitted).",
                        new
                        {
                            partial = true,
                            mode = "roots_only",
                            totalObjectCount = totalObjectCount,
                            rootCount = roots.Count,
                            roots = roots,
                            hints = new[]
                            {
                                "Use exec_editor_script to inspect the descendants of a specific root GameObject."
                            }
                        }
                    );
                }
                
                var hierarchy = rootObjects.Select(go => BuildGameObjectTree(go)).ToList();

                return Response.Success(
                    $"Retrieved hierarchy for scene '{activeScene.name}'.",
                    hierarchy
                );
            }
            catch (Exception e)
            {
                return Response.Error($"Error getting scene hierarchy: {e.Message}");
            }
        }

        /// <summary>
        /// Counts total GameObjects in a hierarchy. Uses an iterative traversal to avoid stack overflows on deep hierarchies.
        /// </summary>
        private static int CountGameObjectsRecursive(GameObject go)
        {
            if (go == null) return 0;
            int count = 0;
            var stack = new Stack<Transform>();
            if (go.transform != null)
            {
                stack.Push(go.transform);
            }

            while (stack.Count > 0)
            {
                var tr = stack.Pop();
                if (tr == null) continue;
                count++;
                int cc = tr.childCount;
                for (int i = 0; i < cc; i++)
                {
                    var child = tr.GetChild(i);
                    if (child != null) stack.Push(child);
                }
            }

            return count;
        }

        /// <summary>
        /// Builds a tree representation of a GameObject and its descendants iteratively,
        /// so deeply nested hierarchies (e.g. UI layouts hundreds of levels deep) cannot
        /// blow the managed stack regardless of total object count.
        /// </summary>
        private static object BuildGameObjectTree(GameObject root)
        {
            if (root == null) return null;
            var rootTransform = root.transform;
            if (rootTransform == null) return null;

            var nodes = new Dictionary<Transform, Dictionary<string, object>>();
            var stack = new Stack<Transform>();
            stack.Push(rootTransform);

            while (stack.Count > 0)
            {
                var tr = stack.Pop();
                if (tr == null || nodes.ContainsKey(tr)) continue;
                nodes[tr] = BuildGameObjectNode(tr.gameObject);
                int cc = tr.childCount;
                for (int i = 0; i < cc; i++)
                {
                    var child = tr.GetChild(i);
                    if (child != null) stack.Push(child);
                }
            }

            // Second pass: link children in original sibling order.
            foreach (var kv in nodes)
            {
                var tr = kv.Key;
                var children = (List<object>)kv.Value["children"];
                int cc = tr.childCount;
                for (int i = 0; i < cc; i++)
                {
                    var child = tr.GetChild(i);
                    if (child != null && nodes.TryGetValue(child, out var childNode))
                        children.Add(childNode);
                }
            }

            return nodes[rootTransform];
        }

        private static Dictionary<string, object> BuildGameObjectNode(GameObject go)
        {
            var tr = go.transform;
            return new Dictionary<string, object>
            {
                { "name", go.name },
                { "activeSelf", go.activeSelf },
                { "activeInHierarchy", go.activeInHierarchy },
                { "tag", go.tag },
                { "layer", go.layer },
                { "isStatic", go.isStatic },
                { "instanceID", go.FormatStableInstanceId() },
                {
                    "transform",
                    new
                    {
                        position = new
                        {
                            x = tr.localPosition.x,
                            y = tr.localPosition.y,
                            z = tr.localPosition.z,
                        },
                        rotation = new
                        {
                            x = tr.localRotation.eulerAngles.x,
                            y = tr.localRotation.eulerAngles.y,
                            z = tr.localRotation.eulerAngles.z,
                        },
                        scale = new
                        {
                            x = tr.localScale.x,
                            y = tr.localScale.y,
                            z = tr.localScale.z,
                        },
                    }
                },
                { "children", new List<object>() },
            };
        }
    }
}

