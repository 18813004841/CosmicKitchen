using System;
using System.Collections.Generic;
using System.Reflection;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools
{
    public static class AppEditorActions
    {
        private static Dictionary<string, MethodInfo> actions;

        public static void InvalidateCache() => actions = null;

        private static void EnsureInitialized()
        {
            if (actions != null) return;
            actions = new Dictionary<string, MethodInfo>(StringComparer.Ordinal);
            var conflicts = new HashSet<string>(StringComparer.Ordinal);
            foreach (var method in TypeCache.GetMethodsWithAttribute<AppEditorActionAttribute>())
            {
                var attr = method.GetCustomAttribute<AppEditorActionAttribute>();
                var parameters = method.GetParameters();
                if (string.IsNullOrWhiteSpace(attr.Name) || !method.IsPublic || !method.IsStatic ||
                    method.ContainsGenericParameters || method.ReturnType != typeof(object) ||
                    parameters.Length != 1 || parameters[0].ParameterType != typeof(JObject))
                {
                    CodelyLogger.LogWarning($"[AppEditorActions] Invalid signature or name: {method}");
                    continue;
                }
                if (conflicts.Contains(attr.Name)) continue;
                if (actions.ContainsKey(attr.Name))
                {
                    actions.Remove(attr.Name);
                    conflicts.Add(attr.Name);
                    CodelyLogger.LogWarning($"[AppEditorActions] Duplicate action name: {attr.Name}");
                }
                else actions.Add(attr.Name, method);
            }
        }

        public static object GetActionsInfo()
        {
            InvalidateCache();
            EnsureInitialized();
            var info = new List<object>();
            foreach (var entry in actions)
                info.Add(new
                {
                    name = entry.Key,
                    description = entry.Value.GetCustomAttribute<AppEditorActionAttribute>().Description ?? "",
                    method = $"{entry.Value.DeclaringType?.FullName}.{entry.Value.Name}"
                });
            return new { action_count = info.Count, actions = info };
        }

        public static object HandleCommand(JObject parameters)
        {
            var name = parameters?["action_name"];
            if (name?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)name))
                return Response.Error("'action_name' parameter is required.");
            var args = parameters["parameters"];
            if (args != null && args.Type != JTokenType.Object)
                return Response.Error("'parameters' must be an object.");
            EnsureInitialized();
            if (!actions.TryGetValue((string)name, out var method))
                return Response.ErrorWithCode("app_editor_action_not_found", "App Editor action not found.");
            var displayName = $"App Editor action '{name}'";
            try
            {
                CodelyLogger.Log($"Executing {displayName}");
                var result = method.Invoke(null, new object[] { (JObject)args ?? new JObject() });
                if (result is Dictionary<string, object> response && response.ContainsKey("success"))
                    return result;
                return new { success = true, message = $"{displayName} executed successfully.", data = result };
            }
            catch (Exception exception)
            {
                var cause = exception is TargetInvocationException ? exception.InnerException ?? exception : exception;
                CodelyLogger.LogError($"{displayName} failed: {cause}");
                return Response.Error($"{displayName} execution failed: {cause.Message}");
            }
        }
    }
}
