using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    public static class ServerPathResolver
    {
#if !UNITY_2021_2_OR_NEWER
        /// <summary>
        /// The package list query the resolver observes. Package Manager answers asynchronously on
        /// these editors, so the retry algorithm needs a seam: tests drive the request through the
        /// public entry point and control when it is incomplete, when it fails, and when it
        /// finishes.
        /// </summary>
        internal interface IPackageListRequest
        {
            bool IsCompleted { get; }
            bool Succeeded { get; }
            IEnumerable<UnityEditor.PackageManager.PackageInfo> Packages { get; }
        }

        private sealed class PackageManagerListRequest : IPackageListRequest
        {
            private readonly UnityEditor.PackageManager.Requests.ListRequest request;

            public PackageManagerListRequest(UnityEditor.PackageManager.Requests.ListRequest request)
            {
                this.request = request;
            }

            public bool IsCompleted => request.IsCompleted;
            public bool Succeeded => request.Status == UnityEditor.PackageManager.StatusCode.Success;
            public IEnumerable<UnityEditor.PackageManager.PackageInfo> Packages => request.Result;
        }

        private static IPackageListRequest pendingList;
        private static int listRequestCount;
        private static Func<IPackageListRequest> listRequestFactory = StartPackageManagerRequest;

        /// <summary>Starts the next query. Tests replace it to control the request lifecycle.</summary>
        internal static Func<IPackageListRequest> ListRequestFactory
        {
            get => listRequestFactory;
            set => listRequestFactory = value ?? StartPackageManagerRequest;
        }

        /// <summary>How many queries this resolver has started, including test-provided ones.</summary>
        internal static int ListRequestCount => listRequestCount;

        internal static bool HasPendingRequest => pendingList != null;

        /// <summary>Drops test overrides and any observed request. Test-only.</summary>
        internal static void ResetForTests()
        {
            pendingList = null;
            listRequestCount = 0;
            listRequestFactory = StartPackageManagerRequest;
        }

        private static IPackageListRequest StartPackageManagerRequest()
            => new PackageManagerListRequest(UnityEditor.PackageManager.Client.List());
#endif

        /// <summary>
        /// Attempts to locate the package root directory for cn.tuanjie.codely.bridge.
        /// Returns true if found and sets packagePath to the package root folder.
        ///
        /// This is the signature shipped in 1.0.94 and earlier. <paramref name="warnOnLegacyPackageId"/>
        /// is kept for source and binary compatibility; legacy package ids are no longer
        /// recognized, so the flag controls nothing today.
        ///
        /// A false return means "not known right now". On editors older than 2021.2 the lookup
        /// is asynchronous, so use the overload that also returns <c>pending</c> if you need to
        /// tell "still in flight" apart from "not installed".
        /// </summary>
        public static bool TryFindPackageRoot(out string packagePath, bool warnOnLegacyPackageId = true)
        {
            _ = warnOnLegacyPackageId;
            return TryFindPackageRoot(out packagePath, out _);
        }

        /// <summary>
        /// Attempts to locate the package root directory for cn.tuanjie.codely.bridge.
        ///
        /// Returns true when the root is known and <paramref name="packagePath"/> points at an
        /// existing directory. Returns false otherwise, and then <paramref name="pending"/>
        /// distinguishes the two reasons:
        /// <list type="bullet">
        /// <item><c>pending == true</c>: a Package Manager query is still in flight. Nothing is
        /// wrong; call again on a later editor tick. Never block the editor thread waiting for
        /// it, because the Package Manager needs the editor loop to make progress.</item>
        /// <item><c>pending == false</c>: the lookup finished and the package was not found, or
        /// the query failed. Calling again starts a fresh query.</item>
        /// </list>
        ///
        /// On editors 2021.2 and newer the lookup is synchronous and never reports pending.
        /// On older editors the first call after a domain reload usually reports pending, so
        /// callers that need the root in one shot should poll across frames with a bounded
        /// deadline rather than treat the first false as "not installed".
        /// </summary>
        public static bool TryFindPackageRoot(out string packagePath, out bool pending)
        {
            pending = false;

            // Resolve via local package info (no network). Fall back to Client.List on older editors.
            try
            {
#if UNITY_2021_2_OR_NEWER
                // Primary: the package that owns this assembly
                var owner = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ServerPathResolver).Assembly);
                if (owner != null)
                {
                    if (TryResolvePackage(owner, out packagePath))
                    {
                        return true;
                    }
                }

                // Secondary: scan all registered packages locally
                foreach (var p in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
                {
                    if (TryResolvePackage(p, out packagePath))
                    {
                        return true;
                    }
                }
#else
                // Older Unity versions: Client.List completes asynchronously, so this call can
                // only start or observe the query. Polling it is what lets Package Manager run;
                // spinning here would deadlock the editor thread.
                var list = pendingList;
                if (list == null)
                {
                    list = listRequestFactory();
                    pendingList = list;
                    listRequestCount++;
                }

                if (!list.IsCompleted)
                {
                    packagePath = null;
                    pending = true;
                    return false;
                }

                // Terminal state, success or failure. Release it before judging the outcome so
                // a retry starts a fresh query instead of replaying the dead one.
                pendingList = null;

                if (list.Succeeded)
                {
                    foreach (var pkg in list.Packages)
                    {
                        if (TryResolvePackage(pkg, out packagePath))
                        {
                            return true;
                        }
                    }
                }
#endif
            }
            catch { /* ignore */ }

            packagePath = null;
            return false;
        }

        private static bool TryResolvePackage(UnityEditor.PackageManager.PackageInfo p, out string packagePath)
        {
            const string CurrentId = "cn.tuanjie.codely.bridge";

            packagePath = null;
            if (p == null || p.name != CurrentId)
            {
                return false;
            }

            packagePath = p.resolvedPath;
            return !string.IsNullOrEmpty(packagePath) && Directory.Exists(packagePath);
        }
    }
}
