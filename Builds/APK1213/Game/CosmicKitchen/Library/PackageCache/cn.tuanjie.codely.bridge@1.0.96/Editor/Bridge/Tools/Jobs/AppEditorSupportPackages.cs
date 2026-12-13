using System;
using System.Linq;
using System.Text.RegularExpressions;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor.PackageManager;
using UnityTcp.Editor.Helpers;

namespace UnityTcp.Editor.Tools.Jobs
{
    internal static class AppEditorSupportPackages
    {
        internal static object ListRegistered(JObject parameters)
        {
            var names = parameters["packageNames"] as JArray;
            if (names == null || names.Any(name => name.Type != JTokenType.String || !ValidPackageName((string)name)))
                return Response.ErrorWithCode("invalid_params", "packageNames must be an array of valid package names.");

            var registered = names.Values<string>().Distinct().Select(ReadRegisteredPackage)
                .Where(package => package != null).ToArray();
            return Response.Success("Registered App packages.", registered);
        }

        internal static bool ValidPackageName(string name)
            => !string.IsNullOrEmpty(name) && Regex.IsMatch(name, @"^[a-z0-9][a-z0-9._-]*$");

        // Reads the Editor's registered package, without starting another UPM Client operation.
        internal static JObject ReadRegisteredPackage(string name)
        {
            var package = PackageInfo.FindForAssetPath($"Packages/{name}/package.json");
            if (package == null || package.name != name) return null;
            if (package.errors != null && package.errors.Length > 0)
                throw new InvalidOperationException(string.Join("; ", package.errors.Select(e => e.message)));
            return JObject.FromObject(new
            {
                name = package.name, version = package.version,
                source = package.source.ToString(), resolvedPath = package.resolvedPath,
            });
        }

    }
}
