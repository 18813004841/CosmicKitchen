using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityTcp.Editor.Tools
{
    // Adds actionable diagnostics for common script authoring failures.
    static class ReplGuard
    {
        // Appends actionable hints to a failure's error message when it matches one of a handful of
        // recurring patterns that ScriptFix cannot fix (compile-time residue) or that only show up at
        // runtime. Never removes or replaces the original error text -- the hint is additive so the
        // raw diagnostic/exception message is always still there for anyone who wants it verbatim.
        // Takes the actual exception (not just its message) so the AmbiguousMatchException check
        // below can match on the real runtime type -- AmbiguousMatchException.Message is just the
        // literal string "Ambiguous match found." and never contains its own type name, so a
        // substring check against the message text alone can never fire.
        public static string EnhanceError(Exception exception)
        {
            string error = exception?.Message;
            if (string.IsNullOrEmpty(error))
                return error;

            var hints = new List<string>();

            if (error.Contains("does not contain a definition for") ||
                error.Contains("does not exist in the current context"))
            {
                hints.Add("The member or name you used may not exist. Don't guess -- query the real " +
                    "signature with Repl.ApiHelper.Find(package, \"name\").Get() (indexed, faster and " +
                    "more reliable than reflection), or fall back to typeof(T).GetMembers() if the " +
                    "package isn't indexed, then retry with the correct name.");
            }

            if (error.Contains("Cannot modify a value type return value") ||
                error.Contains("Cannot modify the return value of"))
            {
                hints.Add("You are assigning into a nested struct property chain. Take a local " +
                    "variable first: `var m = ps.main; m.duration = 3f;` instead of " +
                    "`ps.main.duration = 3f;`");
            }

            if (exception is AmbiguousMatchException)
            {
                hints.Add("Reflection matched a same-named member on both a base and derived type. " +
                    "Use BindingFlags.DeclaredOnly and walk BaseType manually instead of a single " +
                    "GetMember/GetProperty/GetField call.");
            }

            return hints.Count == 0
                ? error
                : error + "\n\n[SCRIPT HINT] " + string.Join(" ", hints);
        }
    }
}
