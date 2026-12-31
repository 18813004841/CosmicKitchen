using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SharedMotionBuild
{
    const string Art = "Assets/Art/StickmanV5/Stickman";
    const string Hero = "Assets/Prefabs/Heroes/Stickman";
    const string Scene = "Assets/Scenes/LocomotionPreview.scene";
    static readonly string[] Kinds = { "" };
    static readonly string[] States = { "Idle", "Walk", "Run" };

    public static void Build()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Art + ".controller");
        if (!controller.parameters.Any(p => p.name == "Gait"))
            controller.AddParameter("Gait", AnimatorControllerParameterType.Int);
        var machine = controller.layers[0].stateMachine;
        var states = States.Select(name => machine.states.Single(s => s.state.name == name).state).ToArray();
        machine.defaultState = states[0];
        foreach (var source in states)
        {
            for (int i = 0; i < states.Length; i++)
            {
                if (source == states[i] || source.transitions.Any(t => t.destinationState == states[i])) continue;
                var transition = source.AddTransition(states[i]);
                transition.hasExitTime = false;
                transition.hasFixedDuration = true;
                transition.duration = .15f;
                transition.AddCondition(AnimatorConditionMode.Equals, i, "Gait");
            }
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        foreach (string kind in Kinds)
        {
            RuntimeAnimatorController shared = controller;
            if (kind.Length > 0)
            {
                // Each Blender rig has its own hip height, foot clearance and elbow limits.
                var clips = AssetDatabase.LoadAllAssetsAtPath(Art + kind + ".fbx").OfType<AnimationClip>();
                string path = Art + kind + ".overrideController";
                var mapping = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
                if (!mapping)
                {
                    mapping = new AnimatorOverrideController(controller);
                    AssetDatabase.CreateAsset(mapping, path);
                }
                mapping.runtimeAnimatorController = controller;
                foreach (var clip in controller.animationClips.Where(c => AssetDatabase.GetAssetPath(c) == Art + ".fbx"))
                    mapping[clip.name] = clips.Single(c => c.name == clip.name && c.isLooping);
                EditorUtility.SetDirty(mapping);
                shared = mapping;
            }
            string file = Hero + kind + ".prefab";
            using (var scope = new PrefabUtility.EditPrefabContentsScope(file))
            {
                var root = scope.prefabContentsRoot;
                root.GetComponent<Animator>().runtimeAnimatorController = shared;
                if (!root.GetComponent<StickmanLocomotion>()) root.AddComponent<StickmanLocomotion>();
            }
        }
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var camera = new GameObject("Preview Camera").AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 1.32f;
        camera.backgroundColor = new Color(.71f,.76f,.82f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.transform.position = new Vector3(0,1.75f,9);
        camera.transform.LookAt(Vector3.up);
        var samples = new Transform[Kinds.Length];
        for (int i = 0; i < samples.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Hero + Kinds[i] + ".prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            root.transform.position = new Vector3(0,0,0);
            root.transform.rotation = Quaternion.Euler(0,-40,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);
            samples[i] = root.transform;
        }
        Assign(camera.gameObject.AddComponent<StickmanPreview>(), "samples", samples);
        AddCycle(camera);
        EditorSceneManager.SaveScene(scene, Scene);
        var elements = EditorSceneManager.OpenScene("Assets/Scenes/ElementPreview.scene");
        AddCycle(Object.FindObjectOfType<Camera>());
        EditorSceneManager.SaveScene(elements);
    }

    static void AddCycle(Camera camera)
    {
        var cycle = camera.GetComponent<StickmanMotionPreview>();
        if (!cycle) cycle = camera.gameObject.AddComponent<StickmanMotionPreview>();
        Assign(cycle, "actors", Object.FindObjectsOfType<StickmanLocomotion>());
    }

    static void Assign(Component target, string name, Object[] values)
    {
        var serialized = new SerializedObject(target);
        var property = serialized.FindProperty(name);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
