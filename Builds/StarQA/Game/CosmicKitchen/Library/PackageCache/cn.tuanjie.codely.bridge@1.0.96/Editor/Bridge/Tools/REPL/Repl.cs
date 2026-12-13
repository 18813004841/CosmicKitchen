using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityTcp.Editor.Tools
{
    // Static host class exposed to script code via an unconditional imports entry (HandleCommand
    // always adds this namespace, even when the caller overrides `imports`). No globals/preamble
    // injection is used -- the API is stateless (Id/ById), so a plain static class is sufficient
    // and has zero injection cost.
    // partial: the ApiHelper nested class (ported from cn.tuanjie.csharp-repl, reflection signature
    // lookup with a disk-cached index) lives in Repl.ApiHelper.cs to keep this file to the
    // Id/ById surface.
    public static partial class Repl
    {
        // Creates a stable handle for `obj`, built on GlobalObjectId, so a later one-shot script can
        // recover the object without re-resolving it by name/path (which breaks on duplicate names
        // or objects with no stable path).
        public static string Id(UnityEngine.Object obj)
        {
            if (obj == null)
                return "OBJECT <null>  NOT FOUND (missing or destroyed)";

            // "Unsaved" cannot be determined from GlobalObjectId.targetObjectId == 0 alone: a
            // brand-new GameObject in an already-saved scene gets a nonzero targetObjectId
            // immediately (predictive local-file-id assignment) and round-trips fine even before
            // its own save. Two checks instead: (1) a scene GameObject/Component whose containing
            // scene has never been saved has nothing on disk to resolve against after a real
            // scene close/reopen, even though it round-trips within the current in-memory session;
            // (2) a round-trip through the same resolver ById() uses, which also catches a pure
            // in-memory object with no scene and no asset path (e.g. an unsaved ScriptableObject).
            if (!EditorUtility.IsPersistent(obj))
            {
                var transform = AsTransform(obj);
                if (transform != null && string.IsNullOrEmpty(transform.gameObject.scene.path))
                    return "UNSAVED " + PathFor(obj) + "  (id does not survive reload -- save the scene first)";
            }

            var gid = GlobalObjectId.GetGlobalObjectIdSlow(obj);
            var resolved = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid);
            if (resolved != obj)
                return "UNSAVED " + PathFor(obj) + "  (id does not survive reload -- save the scene first)";

            return gid.ToString();
        }

        // Returns null and logs a Debug.LogWarning with the reason on failure (missing/malformed
        // token, scene not loaded, object deleted). Deliberately Debug.LogWarning rather than the
        // internal CodelyLogger -- this bridge's log capture surfaces Application.logMessageReceived
        // output in the response's `logs` field, so the reason for a null comes back with the call
        // instead of requiring a separate console read.
        public static UnityEngine.Object ById(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                Debug.LogWarning("Repl.ById('') NOT FOUND: empty token");
                return null;
            }

            if (!GlobalObjectId.TryParse(token, out var gid))
            {
                Debug.LogWarning($"Repl.ById('{token}') NOT FOUND: malformed token");
                return null;
            }

            var obj = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid);
            if (obj == null)
            {
                Debug.LogWarning(
                    $"Repl.ById('{token}') NOT FOUND: object not resolvable (its scene may not be loaded, or it was deleted)");
                return null;
            }

            return obj;
        }

        static Transform AsTransform(UnityEngine.Object obj)
        {
            switch (obj)
            {
                case GameObject go:
                    return go.transform;
                case Component comp:
                    return comp.transform;
                default:
                    return null;
            }
        }

        static string PathFor(UnityEngine.Object obj)
        {
            if (EditorUtility.IsPersistent(obj))
            {
                var path = AssetDatabase.GetAssetPath(obj);
                return string.IsNullOrEmpty(path) ? obj.name : path;
            }

            var transform = AsTransform(obj);
            return transform != null ? GetPath(transform) : obj.name;
        }

        static string GetPath(Transform transform)
        {
            if (transform == null)
                return string.Empty;

            var stack = new Stack<string>();
            var cur = transform;
            while (cur != null)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack.ToArray());
        }
    }
}
