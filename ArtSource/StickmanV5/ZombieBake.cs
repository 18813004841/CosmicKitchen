using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Run in an isolated editor copy with the three zombie_sample.py text files at project root.
public static class ZombieBake
{
    const string Art = "Assets/Art/StickmanV5/";
    const string Hero = "Assets/Prefabs/Heroes/Stickman";
    static readonly string[] Names = { "ZombieIdle", "ZombieWalk", "ZombieScratch" };
    static readonly string[] Bodies = { "" };

    public static void Build()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        if (!AssetDatabase.IsValidFolder(Art+"Zombie"))
            AssetDatabase.CreateFolder(Art.TrimEnd('/'),"Zombie");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Art+"Stickman.controller");
        var clips = new AnimationClip[3];
        foreach (string kind in Bodies)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Hero+kind+".prefab"));
            var anim = model.GetComponent<Animator>();
            anim.enabled = false;
            var map = anim.runtimeAnimatorController as AnimatorOverrideController;
            for (int i=0; i<Names.Length; i++)
            {
                var clip = Bake(model,kind,Names[i]);
                if (kind=="") clips[i]=clip;
                else map[clips[i].name]=clip;
            }
            if (map) EditorUtility.SetDirty(map);
            else Connect(controller,clips);
            Object.DestroyImmediate(model);
        }
        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/LocomotionPreview.scene");
        foreach (var actor in Object.FindObjectsOfType<StickmanLocomotion>())
        {
            actor.zombie=true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
        }
        var demo = new SerializedObject(Object.FindObjectOfType<StickmanMotionPreview>());
        demo.FindProperty("zombieDemo").boolValue=true;
        demo.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/ZombiePreview.scene");
    }

    static void Connect(AnimatorController ctrl, AnimationClip[] clips)
    {
        var sm=ctrl.layers[0].stateMachine;
        if (sm.states.Any(s=>s.state.name=="ZombieIdle")) return;
        ctrl.AddParameter("ZombieScratch", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter(new AnimatorControllerParameter { name="ZombieRate", type=AnimatorControllerParameterType.Float, defaultFloat=1 });
        var states=new List<AnimatorState>();
        foreach (var name in new[]{"Idle","Walk","Run"})
            states.Add(sm.states.Single(x=>x.state.name==name).state);
        for(int i=0;i<3;i++)
        {
            var state=sm.AddState(Names[i],new Vector3(680,60+110*i));
            state.motion=clips[i];
            states.Add(state);
        }
        states[4].speedParameter="ZombieRate";
        states[4].speedParameterActive=true;
        for (int i=0;i<states.Count;i++)
        {
            if (i==3 || i==4)
            {
                var attack=states[i].AddTransition(states[5]);
                attack.duration=.09f;
                attack.hasFixedDuration=true;
                attack.hasExitTime=false;
                attack.AddCondition(AnimatorConditionMode.If,0,"ZombieScratch");
            }
            for(int j=0;j<5;j++)
            {
                if (i==j || (i<3 && j<3)) continue;
                var t=states[i].AddTransition(states[j]);
                t.duration=.14f;
                t.hasFixedDuration=true;
                t.hasExitTime=i==5;
                t.exitTime=.91f;
                t.AddCondition(AnimatorConditionMode.Equals,j,"Gait");
            }
        }
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
    }

    static AnimationClip Bake(GameObject model,string kind,string name)
    {
        var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
        var bones=skin.bones.ToDictionary(t=>t.name);
        var bind=skin.sharedMesh.bindposes;
        var rest=new Dictionary<string,Matrix4x4>();
        for(int i=0;i<bind.Length;i++)
            rest[skin.bones[i].name]=skin.transform.localToWorldMatrix * bind[i].inverse;
        Vector3 Pos(string k) => rest[k].GetColumn(3);
        Vector3 Dir(string a,string b) => (Pos(b)-Pos(a)).normalized;
        void Aim(string key, Vector3 from, Vector3 to)
        {
            bones[key].rotation=Quaternion.FromToRotation(from,to)*rest[key].rotation;
        }
        var hip=bones["Hips"];
        float scale=Pos("Hips").y/.93f;
        float left=Mathf.Sign(Pos("Thigh.L").x);
        bool ape=kind=="Ape";
        var keys=bones.Keys.Where(k=>k!="Root" && k!="Ground").ToArray();
        var curves=keys.ToDictionary(k=>k,k=>Enumerable.Range(0,k=="Hips"?7:4).Select(_=>new AnimationCurve()).ToArray());
        var lines=File.ReadAllLines(name+".txt");
        var mesh=new Mesh();
        var vertices=new List<Vector3>();
        for(int f=0;f<lines.Length;f++)
        {
            int sample=f==lines.Length-1 && name!="ZombieScratch" ? 0 : f;
            var values=lines[sample].Split(' ').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            var p=Enumerable.Range(0,17).Select(i=>new Vector3(left*values[3*i],values[3*i+1],values[3*i+2])).ToArray();
            hip.position=Pos("Hips")+new Vector3(p[0].x,0,p[0].z)*scale;
            hip.rotation=Quaternion.FromToRotation(Vector3.right*left,p[3]-p[10])*rest["Hips"].rotation;
            Vector3 up=(p[1]-p[0]).normalized;
            Vector3 right=(p[7]-p[14]).normalized*left;
            Quaternion chest=Quaternion.LookRotation(Vector3.Cross(right,up),up);
            bones["Spine"].rotation=Quaternion.Slerp(Quaternion.identity,chest,ape?.52f:.8f)*rest["Spine"].rotation;
            bones["Head"].rotation=Quaternion.Slerp(Quaternion.identity,chest,.34f)*rest["Head"].rotation;
            for(int side=0;side<2;side++)
            {
                int a=3+7*side;
                string s=side==0?".L":".R";
                float sign=side==0?left:-left;
                string thigh="Thigh"+s, shin="Shin"+s, foot="Foot"+s, arm="Arm"+s, fore="Forearm"+s;
                Vector3 Leg(Vector3 v)
                {
                    v=v.normalized;
                    v.x+=sign*(ape?.17f:kind=="Scout"?.1f:.045f);
                    return Vector3.Slerp(v,Vector3.down,ape?.35f:.12f);
                }
                Aim(thigh,Dir(thigh,shin),Leg(p[a+1]-p[a]));
                Aim(shin,Dir(shin,foot),Leg(p[a+2]-p[a+1]));
                var toe=Quaternion.FromToRotation(new Vector3(0,-.49f,1),p[a+3]-p[a+2]);
                bones[foot].rotation=Quaternion.Slerp(Quaternion.identity,toe,ape?.36f:.68f)*rest[foot].rotation;
                Vector3 upper=(p[a+5]-p[a+4]).normalized;
                Vector3 lower=(p[a+6]-p[a+5]).normalized;
                upper.x=sign*Mathf.Max(upper.x*sign,ape?.39f:kind=="Round"?.32f:.14f);
                if(ape) lower.y=Mathf.Max(lower.y,-.64f);
                Aim(arm,Dir(arm,fore),upper);
                Aim(fore,Dir(arm,fore),lower);
            }
            // Plant the lowest shoe using the actual skinned vertices of each body.
            skin.BakeMesh(mesh);
            mesh.GetVertices(vertices);
            var world=skin.transform.localToWorldMatrix;
            float floor=float.MaxValue;
            foreach(var v in vertices) floor=Mathf.Min(floor,world.MultiplyPoint3x4(v).y);
            hip.position-=Vector3.up*floor;
            foreach(string k in keys)
            {
                var t=bones[k];
                var q=t.localRotation;
                var channels=curves[k];
                if(f>0 && Enumerable.Range(0,4).Sum(j=>channels[j][f-1].value*q[j])<0)
                    q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                for(int j=0;j<channels.Length;j++)
                    channels[j].AddKey(f/30f,j<4?q[j]:t.localPosition[j-4]);
            }
        }
        Object.DestroyImmediate(mesh);
        string path=Art+"Zombie/Stickman"+kind+"_"+name+".anim";
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (!clip)
        {
            clip=new AnimationClip { name=name, frameRate=30 };
            AssetDatabase.CreateAsset(clip,path);
        }
        clip.ClearCurves();
        foreach(string k in keys)
        {
            var pathToBone=AnimationUtility.CalculateTransformPath(bones[k],model.transform);
            for(int j=0;j<curves[k].Length;j++)
                clip.SetCurve(pathToBone,typeof(Transform),j<4?"localRotation."+"xyzw"[j]:"localPosition."+"xyz"[j-4],curves[k][j]);
        }
        clip.EnsureQuaternionContinuity();
        var settings=AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime=name!="ZombieScratch";
        AnimationUtility.SetAnimationClipSettings(clip,settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }
}
