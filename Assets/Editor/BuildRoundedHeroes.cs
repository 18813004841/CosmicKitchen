using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BuildRoundedHeroes
{
    const string Folder = "Assets/Art/Rounded/";
    const string Model = Folder + "Heroes.fbx";
    const string Prefab = "Assets/Prefabs/Heroes/RoundedHero.prefab";
    static readonly string[] Gaits = { "Idle", "Walk", "Run" };
    static bool IsGait(string name) => Gaits.Any(g => name==g || name=="Right"+g || name=="Bow"+g);
    static readonly string[] Skills = { "Punch", "Slash", "Fireball", "Shoot", "Heal", "Bless" };

    [MenuItem("Tools/Sanctuary/Rebuild rounded heroes")]
    public static void Build()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        importer.importAnimation = true;
        importer.SaveAndReimport();
        var takes = importer.defaultClipAnimations;
        foreach (var clip in takes)
        {
            Debug.Log("Hero take " + clip.name);
            clip.name = clip.name.Split('|').Last();
            clip.loopTime = IsGait(clip.name);
        }
        importer.clipAnimations = takes;
        importer.SaveAndReimport();
        var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>()
            .Where(c => IsGait(c.name) || Skills.Contains(c.name)).ToDictionary(c => c.name);
        var path = Folder + "Rounded.controller";
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (!ctrl) ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        if(ctrl.layers.Length==0) ctrl.AddLayer("Base Layer");
        if(ctrl.layers[0].stateMachine.states.Length==0)
        {
            ctrl.AddParameter("Gait", AnimatorControllerParameterType.Int);
            var sm = ctrl.layers[0].stateMachine;
            var states = Gaits.Concat(Skills).Select((name,i) =>
                sm.AddState(name,new Vector3(270+i%3*240, 80+i/3*140))).ToArray();
            sm.defaultState = states[0];
            for(int i=0;i<states.Length;i++)
            for(int j=0;j<3;j++)
            {
                if(i==j) continue;
                var tr = states[i].AddTransition(states[j]);
                tr.hasExitTime = i>=3;
                tr.exitTime = .87f;
                tr.hasFixedDuration = true;
                tr.duration = .09f;
                tr.AddCondition(AnimatorConditionMode.Equals,j,"Gait");
            }
        }
        foreach(var item in ctrl.layers[0].stateMachine.states)
        {
            item.state.motion = clips[item.state.name];
            EditorUtility.SetDirty(item.state);
        }
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder+"Atlas.mat");
        if(!mat)
        {
            mat = new Material(Shader.Find("Sanctuary/Rounded"));
            AssetDatabase.CreateAsset(mat,Folder+"Atlas.mat");
        }
        mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"HeroAtlas.png");
        EditorUtility.SetDirty(mat);
        var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        try
        {
            go.name="RoundedHero";
            var anim=go.GetComponent<Animator>();
            if(!anim) anim=go.AddComponent<Animator>();
            anim.runtimeAnimatorController=ctrl;
            anim.applyRootMotion=false;
            go.AddComponent<StickmanLocomotion>();
            var hero=go.AddComponent<RoundedHero>();
            AnimatorOverrideController Grip(string prefix)
            {
                var file=Folder+prefix+"Grip.overrideController";
                var result=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(file);
                if(!result)
                {
                    result=new AnimatorOverrideController(ctrl);
                    AssetDatabase.CreateAsset(result,file);
                }
                foreach(var gait in Gaits) result[clips[gait]]=clips[prefix+gait];
                EditorUtility.SetDirty(result);
                return result;
            }
            hero.unarmed=ctrl;
            hero.rightGrip=Grip("Right");
            hero.bowGrip=Grip("Bow");
            var parts=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach(var part in parts)
            {
                Debug.Log("Hero mesh "+part.name+" "+part.bounds+" root "+part.rootBone);
                part.sharedMaterial=mat;
                part.quality=SkinQuality.Bone4;
                part.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                part.enabled=part.name=="Body";
                if(part.sharedMesh.uv.Length!=part.sharedMesh.vertexCount || part.bones.Any(x=>!x))
                    throw new Exception("Invalid UV or bone "+part.name);
            }
            var body=parts.Single(x=>x.name=="Body");
            hero.outfits=Enum.GetNames(typeof(StickmanEquipment.Role)).Select(n=>parts.Single(x=>x.name==n)).ToArray();
            var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Heroes/Stickman.prefab");
            var old=new SerializedObject(src.GetComponent<StickmanSkin>());
            var fx=Object.Instantiate(((MeshRenderer)old.FindProperty("effects").objectReferenceValue).gameObject,go.transform,false);
            fx.name="Element FX";
            var skin=go.AddComponent<StickmanSkin>();
            var data=new SerializedObject(skin);
            data.CopyFromSerializedProperty(old.FindProperty("materials"));
            data.CopyFromSerializedProperty(old.FindProperty("overlays"));
            data.FindProperty("materials").GetArrayElementAtIndex(0).objectReferenceValue=mat;
            data.FindProperty("effects").objectReferenceValue=fx.GetComponent<MeshRenderer>();
            data.FindProperty("body").objectReferenceValue=body;
            data.FindProperty("original").objectReferenceValue=body.sharedMesh;
            var head=body.bones.Single(x=>x.name=="Head");
            data.FindProperty("head").objectReferenceValue=head;
            data.FindProperty("headCenter").vector3Value=head.InverseTransformPoint(go.transform.TransformPoint(Vector3.up*1.696f));
            data.ApplyModifiedPropertiesWithoutUndo();
            skin.Apply();
            var foot=body.bones.Single(x=>x.name=="Foot.L");
            Debug.Log("Hero axes "+head.position+" foot "+foot.position+" toe "+foot.TransformDirection(Vector3.up)+" "+go.transform.localScale);
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,Prefab);
            foreach(StickmanEquipment.Role role in Enum.GetValues(typeof(StickmanEquipment.Role)))
            {
                var variant=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    variant.name="Rounded"+role;
                    var actor=variant.GetComponent<RoundedHero>();
                    actor.Equip(role);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(variant.GetComponent<Animator>());
                    PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
                    foreach(var part in actor.outfits) PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                    PrefabUtility.SaveAsPrefabAsset(variant,"Assets/Prefabs/Heroes/"+variant.name+".prefab");
                }
                finally {Object.DestroyImmediate(variant);}
            }
            AssetDatabase.SaveAssets();
            foreach(var clip in clips.Values)
            {
                clip.SampleAnimation(go,0);
                Vector3[] initial=body.bones.Select(x=>x.position).ToArray();
                clip.SampleAnimation(go,clip.length*.5f);
                float delta=body.bones.Select((x,i)=>Vector3.Distance(initial[i],x.position)).Max();
                Debug.Log("Hero sample "+clip.name+" "+clip.length+" delta "+delta+" head "+head.position);
                if(delta<.001f || head.position.y<1 || head.position.y>2) throw new Exception("Animation "+clip.name);
            }
        }
        finally {Object.DestroyImmediate(go);}
        Debug.Log("Hero build passed");
    }
}
