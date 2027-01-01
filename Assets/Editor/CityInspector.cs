using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Sanctuary.City.Editor
{
    [CustomEditor(typeof(Home.HomeScene))]
    public class ShelterCityInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var sizes=serializedObject.FindProperty("citySizes");
            sizes.isExpanded=EditorGUILayout.Foldout(sizes.isExpanded,"避难所等级地图面积",true);
            if(sizes.isExpanded)
            {
                var uniform=serializedObject.FindProperty("overrideCitySize");
                EditorGUILayout.PropertyField(uniform);
                if(uniform.boolValue)EditorGUILayout.PropertyField(serializedObject.FindProperty("citySize"));
                else
                {
                    EditorGUILayout.HelpBox("1 级使用固定尺寸。2–15 级以 X × Y 设定目标面积，每次出战随机分配长宽。",MessageType.Info);
                    int previous=0;
                    for(int i=0;i<sizes.arraySize;i++)
                    {
                        var entry=sizes.GetArrayElementAtIndex(i);
                        EditorGUILayout.BeginHorizontal();
                        GUILayout.Label($"Lv.{i+1}",GUILayout.Width(42));
                        EditorGUILayout.PropertyField(entry,GUIContent.none);
                        var size=entry.vector2IntValue;
                        int area=size.x*size.y;
                        GUILayout.Label(area.ToString("N0"),GUILayout.Width(65));
                        EditorGUILayout.EndHorizontal();
                        if(area<=previous)EditorGUILayout.HelpBox($"Lv.{i+1} 面积未超过上一级。",MessageType.Warning);
                        previous=area;
                    }
                }
            }
            DrawPropertiesExcluding(serializedObject,"citySizes","overrideCitySize","citySize");
            serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomEditor(typeof(CityPrototype))]
    public class CityInspector : UnityEditor.Editor
    {
        public const string Path="Assets/Scenes/CityPrototype.scene";
        [MenuItem("Sanctuary/City Whitebox")]
        static void Open()
        {
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(Path);
        }
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var city=(CityPrototype)target;
            if(GUILayout.Button("随机生成新城市",GUILayout.Height(34)))
            {
                Undo.RecordObject(city,"Randomize City");
                city.Randomize();
                EditorUtility.SetDirty(city);
                SceneView.RepaintAll();
            }
            if(city.Plan==null)return;
            EditorGUILayout.HelpBox($"当前地形 {city.Plan.Width} × {city.Plan.Depth}，每轴可设 50–520。较小的地图可能放不下部分建筑。",MessageType.Info);

            if(GUILayout.Button("返回全图"))city.ResetView();
            EditorGUILayout.HelpBox("运行时按 1–9 查看原建筑，0 农贸市场，减号 机车检修库，E 进出，F 全图，R 重新生成。",MessageType.Info);
            EditorGUILayout.HelpBox("数量为 0 的建筑款式可在同尺寸地块上替换预览。重新生成会恢复随机布局。",MessageType.Info);
            for(int n=0;n<CityPlan.BuildingCount;n++)
            {
                int i=CityPlan.Style(n/10,n%10);
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(CityBuildings.Names[i]+" × "+city.Plan.counts[i]);
                bool available=city.Plan.counts[i]>0 || city.Plan.lots.Exists(l=>
                    l.type>0 && l.type<CityPlan.BuildingCount && CityPlan.Size(l.type)==CityPlan.Size(i));
                EditorGUI.BeginDisabledGroup(!available);
                if(GUILayout.Button("外观",GUILayout.Width(48)))city.Visit(i);
                if(GUILayout.Button("室内",GUILayout.Width(48)))
                {
                    city.Visit(i);
                    city.Cabin.Move(Vector2.up*3.5f);
                    city.Frame();
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}

