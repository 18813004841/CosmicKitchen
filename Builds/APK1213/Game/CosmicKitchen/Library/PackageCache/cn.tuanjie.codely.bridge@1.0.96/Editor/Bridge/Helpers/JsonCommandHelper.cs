using System;
using System.Linq;
using Codely.Newtonsoft.Json.Linq;

namespace UnityTcp.Editor.Helpers
{
    /// <summary>
    /// Helper class for JSON command processing utilities
    /// </summary>
    public static class JsonCommandHelper
    {
        /// <summary>
        /// Parses text whose body must be a JSON object or array, returning the tree so callers
        /// can inspect it (root kind, members) without parsing again.
        ///
        /// A bare number, string, or trailing garbage returns false: that keeps the single
        /// "not JSON" classification <see cref="IsValidJson"/> callers already rely on, instead
        /// of turning those inputs into a different kind of error.
        /// </summary>
        public static bool TryParseJson(string text, out JToken token)
        {
            token = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            text = text.Trim();
            if (
                (text.StartsWith("{") && text.EndsWith("}"))
                || // Object
                (text.StartsWith("[") && text.EndsWith("]"))
            ) // Array
            {
                try
                {
                    token = JToken.Parse(text);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Helper method to check if a string is valid JSON
        /// </summary>
        public static bool IsValidJson(string text) => TryParseJson(text, out _);

        /// <summary>
        /// Helper method to get a summary of parameters for error reporting
        /// </summary>
        public static string GetParamsSummary(JObject @params)
        {
            try
            {
                return @params == null || !@params.HasValues
                    ? "No parameters"
                    : string.Join(
                        ", ",
                        @params
                            .Properties()
                            .Select(p =>
                            {
                                string s = p.Value?.ToString();
                                if (s == null) return $"{p.Name}: ";
                                int take = Math.Min(20, s.Length);
                                return $"{p.Name}: {s.Substring(0, take)}";
                            })
                    );
            }
            catch
            {
                return "Could not summarize parameters";
            }
        }
    }
}
