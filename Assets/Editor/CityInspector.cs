using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Sanctuary.City.Editor
{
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

            if(GUILayout.Button("返回全图"))city.ResetView();
            EditorGUILayout.HelpBox("运行时按 1–9 查看原建筑，0 农贸市场，减号 机车检修库，E 进出，F 全图，R 重新生成。",MessageType.Info);
            EditorGUILayout.HelpBox("数量为 0 的大型款式可在同尺寸地块上替换预览。重新生成会恢复随机布局。",MessageType.Info);
            for(int n=0;n<CityPlan.BuildingCount;n++)
            {
                int i=CityPlan.Style(n/10,n%10);
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(CityBuildings.Names[i]+" × "+city.Plan.counts[i]);
                if(GUILayout.Button("外观",GUILayout.Width(48)))city.Visit(i);
                if(GUILayout.Button("室内",GUILayout.Width(48)))
                {
                    city.Visit(i);
                    city.Cabin.Move(Vector2.up*3.5f);
                    city.Frame();
                }
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}

