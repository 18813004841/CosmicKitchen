using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using Sanctuary.World;
using Object=UnityEngine.Object;

public static class RoundedHeroTests
{
    public static void VerifyProject()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch editor for scene tests");
        Run();
        foreach (var scene in new[]{"LocomotionPreview","ElementPreview"})
        {
            var loaded=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/"+scene+".scene");
            var actors=loaded.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RoundedHero>(true)).ToArray();
            if(actors.Length!=(scene=="LocomotionPreview"?1:7)) throw new Exception(scene+" reference count");
            foreach(var preview in loaded.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<StickmanMotionPreview>(true)))
            {
                var refs=new SerializedObject(preview).FindProperty("actors");
                for(int i=0;i<refs.arraySize;i++)
                    if(!refs.GetArrayElementAtIndex(i).objectReferenceValue) throw new Exception(scene+" missing actor");
            }
            Debug.Log(scene+" verified");
        }
        Sanctuary.Home.Editor.HomeTests.Run();
    }

    [MenuItem("Tools/Sanctuary/Test rounded heroes")]
    public static void Run()
    {
        var parent=new GameObject("Hero test");
        try
        {
            VerifyRestPose("Assets/Art/Rounded/Heroes.fbx",false);
            VerifyRestPose("Assets/Prefabs/Heroes/RoundedHero.prefab",true);
            var data=BattleData.Load();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Heroes/RoundedHero.prefab").GetComponent<RoundedHero>();
            string[] skills={"Punch","Slash","Fireball","Heal","Shoot","Bless"};
            for(int i=0;i<6;i++)
            {
                var unit=data.units.First(u=>u.kind=="Hero" && (i==0?u.id==1001:u.job==((StickmanEquipment.Role)(i-1)).ToString()));
                var driver=Object.Instantiate(prefab,Vector3.right*(i-2.5f)*1.98f,Quaternion.Euler(0,180,0),parent.transform);
                var tr=driver.transform;
                tr.GetComponent<StickmanSkin>().Configure(StickmanModel.Load(StickmanType.Hero));
                if(i>0)driver.Equip((StickmanEquipment.Role)(i-1));
                if(!driver || driver.outfits.Count(r=>r.enabled)!=(i==0?0:1) ||
                    (i>0 && !driver.outfits[i-1].enabled)) throw new Exception("Outfit "+unit.name);
                if(driver.Skill!=skills[i]) throw new Exception("Incorrect skill "+unit.name);
                if(i>0)
                {
                    var variant=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Heroes/Rounded"+unit.job+".prefab").GetComponent<RoundedHero>();
                    if(variant.Skill!=driver.Skill || !variant.outfits[i-1].enabled) throw new Exception("Variant "+unit.job);
                }
                tr.GetComponent<StickmanSkin>().Skin=StickmanSkin.Style.Original;
                var a=tr.GetComponent<Animator>();
                a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                a.Rebind();
                a.Update(0);
                var prefix = i==1 || i==3 ? "Right" : i==4 ? "Bow" : "";
                var fingers = tr.GetComponentsInChildren<Transform>().Where(t =>
                    new[]{"Thumb","Index","Middle","Ring","Little"}.Any(n=>t.name.StartsWith(n,StringComparison.Ordinal))).ToArray();
                if(fingers.Length!=30) throw new Exception("Missing phalanges on "+unit.name);
                foreach(var gait in new[]{1,2,0})
                {
                    a.SetInteger("Gait",gait);
                    for(int k=0;k<10;k++)a.Update(.025f);
                    if(!a.GetCurrentAnimatorStateInfo(0).IsName(((StickmanLocomotion.Motion)gait).ToString()))
                        throw new Exception("Gait "+gait);
                    if(a.GetCurrentAnimatorClipInfo(0)[0].clip.name!=prefix+(StickmanLocomotion.Motion)gait)
                        throw new Exception("Grip clip "+unit.name);
                }
                var initial=fingers.Select(t=>t.localRotation).ToArray();
                a.CrossFadeInFixedTime(skills[i],.055f,0,0);
                for(int k=0;k<5;k++)a.Update(.025f);
                if(!a.GetCurrentAnimatorStateInfo(0).IsName(skills[i]))throw new Exception(skills[i]);
                a.Update(.22f);
                if(!fingers.Where((t,j)=>Quaternion.Angle(initial[j],t.localRotation)>3).Any())
                    throw new Exception("Finger curves "+unit.name);
                Debug.Log("Finger rig verified "+skills[i]+" "+prefix+"Idle");
                for(int k=0;k<50;k++)a.Update(.025f);
                if(!a.GetCurrentAnimatorStateInfo(0).IsName("Idle"))throw new Exception("Recovery");
                var body=tr.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name=="Body");
                if(body.sharedMaterial.shader.name!="Sanctuary/Rounded" || !body.sharedMaterial.mainTexture)
                    throw new Exception("Material binding");
                var bake=new Mesh();
                body.BakeMesh(bake,true);
                var points=bake.vertices.Select(p=>tr.InverseTransformPoint(body.transform.TransformPoint(p))).ToArray();
                Object.DestroyImmediate(bake);
                float top=points.Max(p=>p.y),low=points.Min(p=>p.y);
                Debug.Log("Hero verified "+skills[i]+" vertical "+low+" to "+top);
                if(Mathf.Abs(low)>.04f || Mathf.Abs(top-2)>.08f)throw new Exception("Scale");
                tr.rotation=Quaternion.Euler(0,164,0);
                var pose=Object.Instantiate(tr,parent.transform);
                pose.position+=Vector3.down*2.9f;
                pose.rotation=Quaternion.Euler(0,130,0);
                var action=pose.GetComponent<Animator>();
                action.Rebind();
                action.Play(skills[i],0,.5f);
                action.Update(0);
            }
            Sanctuary.Home.Editor.BattleTests.Run();
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                Render(parent.transform);
        }
        finally {Object.DestroyImmediate(parent);}
        Debug.Log("ROUNDED HERO TESTS PASSED");
    }

    static void VerifyRestPose(string path,bool preview)
    {
        // Inspect the serialized pose before an Animator evaluates Idle.
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var root=Object.Instantiate(prefab);
        try
        {
            var bones=root.GetComponentsInChildren<Transform>(true);
            foreach(var side in new[]{"L","R"})
            {
                var joints=new[]{"Arm","Forearm","Hand"}.Select(n=>
                    root.transform.InverseTransformPoint(bones.Single(t=>t.name==n+"."+side).position)).ToArray();
                if(joints.Any(p=>Mathf.Abs(p.y-1.29f)>.001f || Mathf.Abs(p.z)>.001f)
                    || Mathf.Abs(joints[2].x-joints[0].x)<.619f)
                    throw new Exception("Invalid T-pose "+path+" "+side+" "+string.Join(", ",joints.Select(p=>p.ToString("F4"))));
            }
            Debug.Log("T-pose verified before Idle "+path);
            if(preview && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                Render(root.transform,true);
            if(preview) VerifyArmSections(root);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void VerifyArmSections(GameObject root)
    {
        var body=root.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name=="Body");
        var baked=new Mesh();
        try
        {
            body.BakeMesh(baked,true);
            var points=baked.vertices;
            var joints=new[]{"Bend06","Arm"}
                .SelectMany(n=>new[]{".L",".R"}.Select(side=>body.bones.Single(t=>t.name==n+side))).ToArray();
            // Sample the straight arm at the first elbow ring, 0.18 from the pivot.
            var elbows=new[]{"Forearm.L","Forearm.R"}.Select(n=>body.bones.Single(t=>t.name==n)).ToArray();
            Vector3 Center(int j) => j<2 ? joints[j].position :
                Vector3.MoveTowards(elbows[j-2].position,joints[j].position,.18f);
            var rings=Enumerable.Range(0,joints.Length).Select(j=>Enumerable.Range(0,points.Length).Where(i=>{
                var delta=body.transform.TransformPoint(points[i])-Center(j);
                return Mathf.Abs(delta.x)<.002f && delta.magnitude<.085f && (j<2 || delta.y>=-.0001f);
            }).ToArray()).ToArray();
            if(rings.Any(r=>r.Length<22)) throw new Exception("Missing arm section");
            float[] min={1,1},max={0,0};
            var names=new[]{"Idle","Walk","Run","BowIdle","BowWalk","BowRun","RightIdle","RightWalk","RightRun",
                             "Shoot","Heal","Punch","Bless","Fireball","Slash"};
            var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Rounded/Heroes.fbx").OfType<AnimationClip>()
                .Where(c=>names.Contains(c.name)).ToArray();
            if(names.Except(clips.Select(c=>c.name)).Any()) throw new Exception("Missing movement clips");
            foreach(var clip in clips)
            for(int frame=0;frame<=Mathf.RoundToInt(clip.length*clip.frameRate);frame++)
            {
                clip.SampleAnimation(root,frame/clip.frameRate);
                body.BakeMesh(baked,true);
                points=baked.vertices;
                for(int j=0;j<joints.Length;j++)
                foreach(int i in rings[j])
                {
                    float radius=Vector3.Distance(body.transform.TransformPoint(points[i]),Center(j));
                    int k=j<2?0:1;
                    min[k]=Mathf.Min(min[k],radius);
                    max[k]=Mathf.Max(max[k],radius);
                }
            }
            Debug.Log("Elbow radius range "+min[0]+" to "+max[0]);
            Debug.Log("Outer upper arm radius range "+min[1]+" to "+max[1]);
            if(min.Min()<.071f || max.Max()>.080f) throw new Exception("Arm section deformed");
        }
        finally { Object.DestroyImmediate(baked); }
    }

    static void Render(Transform root,bool rest=false)
    {
        var cam=new GameObject("Camera").AddComponent<Camera>();
        cam.transform.SetParent(root);
        cam.transform.position=new Vector3(0,rest?1f:-.2f,rest?10:-10);
        if(rest) cam.transform.rotation=Quaternion.Euler(0,180,0);
        cam.orthographic=true;
        cam.orthographicSize=rest?1.1f:3.12f;
        cam.backgroundColor=new Color(.69f,.81f,.94f);
        cam.clearFlags=CameraClearFlags.SolidColor;
        foreach(var t in root.GetComponentsInChildren<Transform>())t.gameObject.layer=30;
        cam.cullingMask=1<<30;
        int width=rest?960:1800;
        var rt=RenderTexture.GetTemporary(width,900,24);
        var prev=RenderTexture.active;
        var image=new Texture2D(width,900,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,width,900),0,0);
            System.IO.File.WriteAllBytes(rest?"Library/RoundedRest.png":"Library/RoundedPreview.png",image.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture=null;
            RenderTexture.active=prev;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(image);
        }
    }
}
