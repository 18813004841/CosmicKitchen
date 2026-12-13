using System;
using System.IO;
using UnityEngine;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Confines tool output files to the current Unity project.
    ///
    /// Every screenshot / recording write funnels through <see cref="TryResolveFile"/>, so a
    /// caller-supplied directory or file name can never resolve outside the project root: an
    /// absolute path elsewhere and a "../" traversal are rejected before anything is created on
    /// disk. Resolving with <see cref="Path.GetFullPath(string)"/> first means the check runs on
    /// the exact string the file APIs will use, so separator and relative-segment variations
    /// cannot slip past it.
    ///
    /// Containment is a string check on the normalized path: symbolic links and junctions are not
    /// resolved, so whether a linked directory points outside the project is out of scope here.
    /// Rejecting links is deliberately not attempted — a project may legitimately place its own
    /// folders behind links, and only the caller can decide whether a given link is acceptable.
    /// </summary>
    internal static class ProjectOutputPath
    {
        /// <summary>Folder used when the caller supplies no directory.</summary>
        internal const string DefaultScreenshotsFolder = "screenshots";

        /// <summary>Absolute path of the current Unity project (the parent of Assets).</summary>
        internal static string ProjectRoot =>
            Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));

        /// <summary>
        /// Resolves an output directory and asserts it stays inside the project.
        /// </summary>
        /// <param name="requested">Caller-supplied directory. A relative path resolves against the
        /// project root; null/empty selects <paramref name="defaultFolder"/>.</param>
        /// <param name="defaultFolder">Project-relative folder used when
        /// <paramref name="requested"/> is empty.</param>
        /// <param name="resolved">Absolute directory path on success, otherwise null.</param>
        /// <param name="error">Actionable message when the path is rejected.</param>
        internal static bool TryResolveDirectory(
            string requested, string defaultFolder, out string resolved, out string error)
        {
            resolved = null;
            error = null;
            try
            {
                string root = ProjectRoot;
                string candidate = (requested ?? string.Empty).Trim().Trim('"');
                if (string.IsNullOrEmpty(candidate))
                    candidate = defaultFolder;
                if (!Path.IsPathRooted(candidate))
                    candidate = Path.Combine(root, candidate);

                candidate = Path.GetFullPath(candidate);
                if (!IsInside(candidate, root))
                {
                    error = BuildContainmentError(candidate, root, requested, PathComparison);
                    return false;
                }

                resolved = candidate;
                return true;
            }
            catch (Exception e)
            {
                error = $"Invalid output path '{requested}': {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Resolves the full path of an output file, asserting that both the directory and the
        /// file name stay inside the project.
        /// </summary>
        /// <param name="requestedDirectory">Caller-supplied directory; see
        /// <see cref="TryResolveDirectory"/>.</param>
        /// <param name="fileName">Bare file name (no directory component).</param>
        /// <param name="defaultFolder">Project-relative folder used when
        /// <paramref name="requestedDirectory"/> is empty.</param>
        /// <param name="savePath">Absolute file path on success, otherwise null.</param>
        /// <param name="error">Actionable message when the path is rejected.</param>
        internal static bool TryResolveFile(
            string requestedDirectory, string fileName, string defaultFolder,
            out string savePath, out string error)
        {
            savePath = null;

            // Validate the name before combining: ".." on its own would otherwise resolve to the
            // parent directory and pass the containment check below.
            if (!TryValidateFileName(fileName, out error))
                return false;

            if (!TryResolveDirectory(requestedDirectory, defaultFolder, out string directory, out error))
                return false;

            string candidate;
            try
            {
                candidate = Path.GetFullPath(Path.Combine(directory, fileName));
            }
            catch (Exception e)
            {
                error = $"Invalid output path '{fileName}': {e.Message}";
                return false;
            }

            // Second pass, so the guarantee holds locally even for a directory that did not come
            // from TryResolveDirectory.
            if (!IsInside(candidate, ProjectRoot))
            {
                error = BuildContainmentError(candidate, ProjectRoot, candidate, PathComparison);
                return false;
            }

            savePath = candidate;
            return true;
        }

        /// <summary>
        /// True when <paramref name="fileName"/> is a bare file name: no directory component, no
        /// root, and not "." or "..".
        /// </summary>
        internal static bool TryValidateFileName(string fileName, out string error)
        {
            error = null;
            string value = (fileName ?? string.Empty).Trim();

            bool invalid = value.Length == 0
                || value == "."
                || value == ".."
                || Path.IsPathRooted(value)
                || !string.Equals(value, Path.GetFileName(value), StringComparison.Ordinal)
                || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;

            if (!invalid)
                return true;

            error = "'filename' must be a file name only, without a directory, absolute path, or '..': " +
                    $"'{fileName}'.";
            return false;
        }

        /// <summary>
        /// Builds the rejection message for a path outside the project. On a case-sensitive file
        /// system a caller reaches this branch when the project prefix is cased differently from
        /// the on-disk name; that is a fixable mistake, so say so instead of implying an escape.
        /// The primary comparison stays fail-closed either way.
        /// </summary>
        internal static string BuildContainmentError(
            string candidate, string root, string requested, StringComparison comparison)
        {
            if (comparison != StringComparison.OrdinalIgnoreCase &&
                IsInside(candidate, root, StringComparison.OrdinalIgnoreCase))
            {
                return "'path' is inside the project but its casing differs from the on-disk name; " +
                       $"pass the exact casing or a project-relative path: '{requested}'.";
            }

            return $"'path' must stay inside the current Unity project: '{requested}'.";
        }

        private static bool IsInside(string candidate, string root)
            => IsInside(candidate, root, PathComparison);

        private static bool IsInside(string candidate, string root, StringComparison comparison)
        {
            if (string.Equals(candidate, root, comparison))
                return true;

            string rootWithSeparator =
                root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            return candidate.StartsWith(rootWithSeparator, comparison);
        }

        /// <summary>
        /// Comparison used for the containment check. Only Windows ignores case: NTFS resolves
        /// names case-insensitively, so a legitimate path whose drive or folder casing differs must
        /// not be rejected there. macOS and Linux stay ordinal (fail-closed), because a false
        /// accept writes outside the project while a false reject is reported with a casing hint
        /// from <see cref="BuildContainmentError"/>.
        /// </summary>
        private static StringComparison PathComparison
        {
            get
            {
#if UNITY_EDITOR_WIN
                return StringComparison.OrdinalIgnoreCase;
#else
                return StringComparison.Ordinal;
#endif
            }
        }
    }
}
