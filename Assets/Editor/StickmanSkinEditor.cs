using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(StickmanSkin)), CanEditMultipleObjects]
public class StickmanSkinEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("modelType"),new GUIContent("模型类型"));
        bool change=EditorGUI.EndChangeCheck();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("skin"),new GUIContent("皮肤材质"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("size"),new GUIContent("脚底缩放"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("tint"),new GUIContent("皮肤染色"));
        if (!serializedObject.ApplyModifiedProperties()) return;
        foreach (StickmanSkin item in targets)
        {
            var parts=item.GetComponentsInChildren<Component>(true);
            Undo.RecordObjects(parts,"Change stickman");
            if (change) item.Configure(StickmanModel.Load(item.ModelType));
            else item.Apply();
            foreach(var p in parts)
                if (PrefabUtility.IsPartOfPrefabInstance(p)) PrefabUtility.RecordPrefabInstancePropertyModifications(p);
        }
    }
}