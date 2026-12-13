using System;

namespace UnityTcp.Editor.Tools
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class AppEditorActionAttribute : Attribute
    {
        public string Name { get; }
        public string Description { get; }
        public AppEditorActionAttribute(string name, string description = null)
        {
            Name = name;
            Description = description;
        }
    }
}
