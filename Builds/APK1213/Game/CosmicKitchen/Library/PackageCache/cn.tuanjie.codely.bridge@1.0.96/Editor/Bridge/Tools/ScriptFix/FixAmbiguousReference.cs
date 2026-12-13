using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Codely.Microsoft.CodeAnalysis;
using Codely.Microsoft.CodeAnalysis.CSharp;
using Codely.Microsoft.CodeAnalysis.CSharp.Syntax;
using CodelySyntaxTree = Codely.Microsoft.CodeAnalysis.SyntaxTree;

namespace UnityTcp.Editor.Tools
{
    internal class FixAmbiguousReference : ScriptFixProvider
    {
        // Only static UnityEngine.Object calls have a known safe resolution.
        // A script-wide using alias can move #define directives and multiply errors.
        public override bool CanFix(Diagnostic diagnostic) => IsUnityObjectAmbiguity(diagnostic);

        internal static bool IsUnityObjectAmbiguity(Diagnostic diagnostic)
        {
            if (diagnostic?.Id != "CS0104") return false;
            var quoted = Regex.Matches(diagnostic.GetMessage(), "'([^']+)'")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            if (quoted.Length != 3 || quoted[0] != "Object") return false;
            return (quoted[1] == "UnityEngine.Object" && IsSystemObject(quoted[2]))
                || (quoted[2] == "UnityEngine.Object" && IsSystemObject(quoted[1]));
        }

        static bool IsSystemObject(string name) => name == "object" || name == "System.Object";

        public override bool ApplyFix(ref CodelySyntaxTree tree, Diagnostic diagnostic, ScriptFixContext context)
        {
            if (!IsUnityObjectAmbiguity(diagnostic) || !diagnostic.Location.IsInSource)
                return false;

            var span = diagnostic.Location.SourceSpan;
            var node = tree.GetRoot().FindToken(span.Start).Parent;
            var identifier = node?.AncestorsAndSelf().OfType<IdentifierNameSyntax>()
                .FirstOrDefault(n => n.Span.Start == span.Start && n.Span.Length == span.Length
                    && n.Identifier.ValueText == "Object");
            if (identifier == null || !(identifier.Parent is MemberAccessExpressionSyntax access)
                || access.Expression != identifier || !(access.Parent is InvocationExpressionSyntax call)
                || call.Expression != access)
                return false;

            string methodName = access.Name.Identifier.ValueText;
            bool existsOnUnityObject = typeof(UnityEngine.Object)
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                .Any(m => m.Name == methodName);
            if (!existsOnUnityObject) return false;

            var source = tree.GetText().ToString();
            tree = SyntaxFactory.ParseSyntaxTree(source.Insert(identifier.SpanStart, "UnityEngine."));
            return true;
        }
    }
}
