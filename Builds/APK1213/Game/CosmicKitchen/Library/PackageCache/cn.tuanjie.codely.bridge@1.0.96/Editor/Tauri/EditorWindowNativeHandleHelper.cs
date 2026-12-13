#if UNITY_EDITOR_OSX || UNITY_EDITOR_WIN
using System;
using System.Reflection;
using UnityEditor;

namespace Cn.Tuanjie.Codely.Editor
{
    public static class EditorWindowNativeHandleHelper
    {
        private const BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public static IntPtr GetGUIViewHandle(EditorWindow window)
        {
            if (window == null)
            {
                return IntPtr.Zero;
            }

            try
            {
                var parentField = typeof(EditorWindow).GetField("m_Parent", InstanceFlags);
                object guiView = parentField?.GetValue(window);
                if (guiView == null)
                {
                    return IntPtr.Zero;
                }

                IntPtr nativeHandle = TryGetNativeHandleProperty(guiView);
                if (nativeHandle != IntPtr.Zero)
                {
                    return nativeHandle;
                }

                return TryGetViewPtrField(guiView);
            }
            catch
            {
                // Callers treat Zero as "fall back to the next strategy"
                // (coordinate search, WebView fallback, reopen, ...), and the
                // hot paths (CodelyWindow.OnEnable, ToggleCodely) are not
                // wrapped in try/catch — so this helper must never throw.
                return IntPtr.Zero;
            }
        }

        private static IntPtr TryGetNativeHandleProperty(object guiView)
        {
            var nativeHandleProperty = guiView.GetType().GetProperty("nativeHandle", InstanceFlags);
            if (nativeHandleProperty == null)
            {
                return IntPtr.Zero;
            }

            // Tuanjie/Unity 6000.6 ships nativeHandle as a ref-returning
            // property (getter returns IntPtr&). Reflection Invoke refuses
            // ByRef-returning getters on that runtime before the getter body
            // even runs, while permissive runtimes (.NET 8+ CoreCLR) would
            // return the dereferenced copy instead. Skip both so the m_ViewPtr
            // field fallback engages uniformly on every runtime.
            if (nativeHandleProperty.PropertyType.IsByRef)
            {
                return IntPtr.Zero;
            }

            try
            {
                return TryConvertToIntPtr(nativeHandleProperty.GetValue(guiView, null));
            }
            catch
            {
                // Getter tore down mid-read or the member was reshaped in an
                // engine build we have not seen — degrade, never propagate.
                return IntPtr.Zero;
            }
        }

        private static IntPtr TryGetViewPtrField(object guiView)
        {
            var viewPtrField = GetFieldInTypeHierarchy(guiView.GetType(), "m_ViewPtr");
            if (viewPtrField == null)
            {
                return IntPtr.Zero;
            }

            return TryConvertToIntPtr(viewPtrField.GetValue(guiView));
        }

        private static IntPtr TryConvertToIntPtr(object value)
        {
            if (value == null)
            {
                return IntPtr.Zero;
            }

            if (value is IntPtr ptr)
            {
                return ptr;
            }

            Type valueType = value.GetType();
            foreach (string memberName in new[] { "m_IntPtr", "m_Ptr", "m_Value", "value" })
            {
                var field = GetFieldInTypeHierarchy(valueType, memberName);
                if (field != null && field.FieldType == typeof(IntPtr))
                {
                    return (IntPtr)field.GetValue(value);
                }

                var property = valueType.GetProperty(memberName, InstanceFlags);
                if (property != null && property.PropertyType == typeof(IntPtr))
                {
                    return (IntPtr)property.GetValue(value, null);
                }
            }

            foreach (var field in valueType.GetFields(InstanceFlags))
            {
                if (field.FieldType == typeof(IntPtr))
                {
                    return (IntPtr)field.GetValue(value);
                }
            }

            return IntPtr.Zero;
        }

        private static FieldInfo GetFieldInTypeHierarchy(Type type, string name)
        {
            while (type != null)
            {
                var field = type.GetField(name, InstanceFlags);
                if (field != null)
                {
                    return field;
                }

                type = type.BaseType;
            }

            return null;
        }
    }
}
#endif
