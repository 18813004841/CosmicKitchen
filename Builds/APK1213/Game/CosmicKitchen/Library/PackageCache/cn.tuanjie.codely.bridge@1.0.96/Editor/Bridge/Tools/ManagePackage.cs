using System;
using System.Collections.Generic;
using Codely.Newtonsoft.Json.Linq;
using UnityTcp.Editor.Helpers;
using UnityTcp.Editor.Tools.Jobs;

namespace UnityTcp.Editor.Tools
{
    /// <summary>
    /// [EXPERIMENTAL] Handles Unity Package Manager (UPM) operations.
    /// Supports installing, removing, and querying packages.
    /// Compatible with Unity 2022.3 LTS.
    ///
    /// Every action runs as a <see cref="StepJob"/> and answers only when the operation has
    /// actually finished — see <see cref="UpmJob"/> for why installing and removing cannot be
    /// tracked any other way (UPM reloads the domain, which used to destroy the in-flight request
    /// and its update callback and strand the job as Pending).
    /// </summary>
    public static class ManagePackage
    {
        // UPM resolution reloads the domain, so the whole operation runs as a StepJob and answers
        // once it has actually finished. 300s covers a registry fetch plus the reload it triggers.
        private const int DefaultTimeoutSeconds = 300;

        private static object Run(StepJob job, JObject @params)
            => StepJobRunner.Start(
                CommandContext.RequestId, CommandContext.CommandType, job,
                @params["timeoutSeconds"]?.ToObject<int?>() ?? DefaultTimeoutSeconds);

        private static readonly Dictionary<string, Func<JObject, object>> ActionHandlers =
            new Dictionary<string, Func<JObject, object>>
            {
                { "install_package", InstallPackage },
                { "remove_package", RemovePackage },
                { "list_packages", p => Run(new ListPackagesJob(), p) },
            };

        public static object HandleCommand(JObject @params)
            => ActionRouter.Route(@params, ActionHandlers);

        private static object InstallPackage(JObject @params)
        {
            string idOrUrl = @params["id_or_url"]?.ToString();
            string version = @params["version"]?.ToString();

            if (!TryBuildInstallTarget(idOrUrl, version, out string target, out string error))
                return Response.Error(error);

            return Run(new UpmJob
            {
                Remove = false,
                Target = target,
                PackageName = UpmJob.RegistryNameOf(target),
            }, @params);
        }

        /// <summary>
        /// Resolves the UPM target for install_package. A version can only be appended to a
        /// plain package id: a URL carries its revision itself, and an id that already
        /// contains '@' is pinned already. In both cases the caller's version is reported
        /// instead of being dropped silently.
        /// </summary>
        internal static bool TryBuildInstallTarget(
            string idOrUrl,
            string version,
            out string target,
            out string error)
        {
            target = idOrUrl;
            error = null;

            if (string.IsNullOrEmpty(version))
                return true;

            if (string.IsNullOrEmpty(idOrUrl))
            {
                error = "'id_or_url' is required.";
                return false;
            }

            // URLs carry their own revision; a version suffix has no meaning there. Cover
            // every scheme Unity's package manager accepts, not just http(s): git+https and
            // git+ssh are documented forms and would otherwise fall through to the '@' check.
            if (IsPackageUrl(idOrUrl))
            {
                error =
                    "'version' cannot be applied to a URL. Pin the revision in the URL " +
                    "(for example #v1.2.3) or omit 'version'.";
                return false;
            }

            int at = idOrUrl.LastIndexOf('@');
            if (at >= 0)
            {
                string pinned = idOrUrl.Substring(at + 1);
                if (string.Equals(pinned, version, StringComparison.Ordinal))
                {
                    // The CLI appends @version to id_or_url itself and leaves `version` in
                    // the payload. An identical duplicate is its normal request.
                    return true;
                }

                error =
                    $"'id_or_url' pins a different version ('{idOrUrl}') than 'version' " +
                    $"('{version}'). Pass one of them.";
                return false;
            }

            target = $"{idOrUrl}@{version}";
            return true;
        }

        private static bool IsPackageUrl(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("git+http://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("git+https://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("git+ssh://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("git+file://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("git://", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
        }

        private static object RemovePackage(JObject @params)
        {
            string packageName = @params["package_name"]?.ToString();
            return Run(new UpmJob
            {
                Remove = true,
                Target = packageName,
                PackageName = packageName,
            }, @params);
        }
    }
}
