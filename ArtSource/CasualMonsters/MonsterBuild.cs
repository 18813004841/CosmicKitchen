using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using System.IO;
public static class MonsterBuild
{
    const string D="Assets/Monsters/", A="Assets/Art/StickmanV5/";
    static readonly string[] Names={"Golem","Ghost","Slime","RoundBat","CaveBat"};
    static Material MaterialFor(string name)=>AssetDatabase.LoadAssetAtPath<Material>(A+name+".mat");
    static Bounds BoundsOf(GameObject model)
    {
        var bounds=new Bounds();
        bool first=true;
        foreach(var r in model.GetComponentsInChildren<Renderer>())
        {
            var skin=r as SkinnedMeshRenderer;
            Mesh mesh=skin?new Mesh():r.GetComponent<MeshFilter>().sharedMesh;
            if(skin)skin.BakeMesh(mesh);
            foreach(var v in mesh.vertices)
            {
                var p=skin ? r.transform.position+r.transform.rotation*v : r.transform.TransformPoint(v);
                if(first){bounds=new Bounds(p,Vector3.zero);first=false;}
                bounds.Encapsulate(p);
            }
            if(skin)Object.DestroyImmediate(mesh);
        }
        return bounds;
    }

    public static void Build()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var cam=new GameObject("Monster Camera").AddComponent<Camera>();
        cam.transform.position=new Vector3(0,1.65f,9);
        cam.transform.LookAt(Vector3.up*.92f);
        cam.orthographic=true;
        cam.orthographicSize=2.36f;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.15f,.2f,.28f);
        var preview=new SerializedObject(cam.gameObject.AddComponent<MonsterPreview>());
        var actors=preview.FindProperty("actors");actors.arraySize=5;
        for(int i=0;i<5;i++)
        {
            string name=Names[i],path=D+name;
            var imp=(ModelImporter)AssetImporter.GetAtPath(path+".fbx");
            imp.animationType=ModelImporterAnimationType.Generic;
            imp.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importCameras=imp.importLights=false;
            imp.importTangents=ModelImporterTangents.None;
            imp.materialImportMode=ModelImporterMaterialImportMode.None;
            imp.animationCompression=ModelImporterAnimationCompression.KeyframeReduction;
            imp.isReadable=false;
            var defs=imp.defaultClipAnimations;
            foreach(var d in defs)
            {
                d.name=d.takeName.Split('|').Last();
                d.loopTime=new[]{"Idle","Walk","Flying","Flying_Idle","Fast_Flying"}.Contains(d.name);
                d.lockRootRotation=d.lockRootHeightY=d.lockRootPositionXZ=true;
            }
            imp.clipAnimations=defs;
            imp.SaveAndReimport();
            var clips=AssetDatabase.LoadAllAssetsAtPath(path+".fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
            Debug.Log("MCLIP "+name+" "+string.Join(",",clips.Select(c=>c.name)));
            var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(path+".controller");
            if(!ctrl)ctrl=AnimatorController.CreateAnimatorControllerAtPath(path+".controller");
            var sm=ctrl.layers[0].stateMachine;
            int n=0;
            foreach(var c in clips)
            {
                var state=sm.states.Select(x=>x.state).FirstOrDefault(s=>s.name==c.name)??sm.AddState(c.name,new Vector3(340,50+n*70,0));
                n++;
                state.motion=c;
                if(c.name=="Idle"||c.name=="Flying_Idle"||c.name=="Flying")sm.defaultState=state;
            }
            var root=new GameObject(name);
            var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx"),root.transform);
            model.name="Model";
            var anim=model.GetComponent<Animator>()??model.AddComponent<Animator>();
            anim.runtimeAnimatorController=ctrl;
            anim.applyRootMotion=false;
            anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            anim.Rebind();anim.Update(.32f);
            var parts=model.GetComponentsInChildren<Renderer>();
            foreach(var r in parts)
            {
                r.sharedMaterials=new[]{MaterialFor("Stickman")};
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;
            }
            model.transform.rotation=Quaternion.AngleAxis(i==2?13:0,Vector3.right)*Quaternion.Euler(0,i==2?89:i==4?18:-10,0);
            model.transform.localScale=Vector3.Scale(model.transform.localScale,i==3?new Vector3(1.23f,.73f,1.1f):i==4?new Vector3(1.48f,.79f,1):Vector3.one);
            var b=BoundsOf(model); Debug.Log("MB "+name+" "+b);
            float size=new[]{1.47f,1.40f,1.36f,1.58f,1.58f}[i];
            model.transform.localScale*=size/Mathf.Max(b.size.x,b.size.y);
            b=BoundsOf(model); Debug.Log("MB2 "+name+" "+b);
            var center=Vector3.up*(i==2?b.extents.y+.16f:1.02f);
            model.transform.position+=center-b.center;
            anim.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            var fx=new GameObject("Element FX");
            fx.transform.SetParent(root.transform,false);
            fx.transform.localScale=Vector3.one*(i==2?.62f:.87f);
            fx.AddComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(A+"ElementQuads.asset");
            var overlay=fx.AddComponent<MeshRenderer>();
            overlay.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            overlay.receiveShadows=false;
            var skin=root.AddComponent<MonsterSkin>();
            var so=new SerializedObject(skin);
            var list=so.FindProperty("parts");list.arraySize=parts.Length;
            for(int j=0;j<parts.Length;j++)list.GetArrayElementAtIndex(j).objectReferenceValue=parts[j];
            so.FindProperty("effects").objectReferenceValue=overlay;
            so.FindProperty("center").vector3Value=center;
            var mats=so.FindProperty("materials"); var overlays=so.FindProperty("overlays");
            mats.arraySize=overlays.arraySize=8;
            for(int j=0;j<8;j++)
            {
                string key=j==0?"Stickman":((StickmanSkin.Style)j).ToString();
                mats.GetArrayElementAtIndex(j).objectReferenceValue=MaterialFor(key);
                if(j>=1)overlays.GetArrayElementAtIndex(j).objectReferenceValue=MaterialFor(j==1?"VoidFX":key+"FX");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            skin.Skin=StickmanSkin.Style.Original;
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,path+".prefab");
            Object.DestroyImmediate(root);
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            actor.transform.position=new Vector3((i<3?1-i:3.5f-i)*2.3f,i<3?1.1f:-1.1f,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
            actors.GetArrayElementAtIndex(i).objectReferenceValue=actor.GetComponent<MonsterSkin>();
        }
        preview.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/MonsterPreview.scene");
        Check();
    }

    public static void Check()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MonsterPreview.scene");
        var cam=Object.FindObjectOfType<Camera>();
        var monsters=Object.FindObjectsOfType<MonsterSkin>();
        if(monsters.Length!=5)throw new System.Exception("Missing monsters");
        foreach(var s in monsters)
        {
            var anim=s.GetComponentInChildren<Animator>();
            anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;anim.Rebind();anim.Update(.32f);
            var m=anim.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh=new Mesh();m.BakeMesh(mesh);var before=mesh.vertices;
            anim.Update(.32f);m.BakeMesh(mesh);
            float delta=mesh.vertices.Select((p,j)=>(p-before[j]).magnitude).Max();
            Debug.Log("MCHECK "+s.name+" "+anim.GetCurrentAnimatorClipInfo(0)[0].clip.name+" motion "+delta+" verts "+before.Length);
            Object.DestroyImmediate(mesh);
        }
        cam.targetTexture=new RenderTexture(1770,1152,24){antiAliasing=4};
        var tex=new Texture2D(1770,1152,TextureFormat.RGB24,false);
        for(int i=0;i<8;i++)
        {
            foreach(var s in monsters)s.Skin=(StickmanSkin.Style)i;
            foreach(var actor in monsters)
                foreach(var part in actor.GetComponentsInChildren<Renderer>())
                    if(part.enabled && (!part.sharedMaterial || ShaderUtil.ShaderHasError(part.sharedMaterial.shader))) throw new System.Exception("Material failure "+actor.name);
            cam.Render();RenderTexture.active=cam.targetTexture;
            tex.ReadPixels(new Rect(0,0,1770,1152),0,0);tex.Apply();
            File.WriteAllBytes("mon"+i+".png",tex.EncodeToPNG());
        }
    }
}






