using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class BuildElementGallery
{
    const string Art="Assets/Art/StickmanV5/";
    const string Dest="ArtSource/StickmanV5/Equipment/";
    static readonly string[] Skins={"Stickman","Phantom","Water","Sunlight","Forest","Gold","Fire","Earth"};
    static readonly string[] Labels={"ORIGINAL","VOID","WATER","AURORA","FOREST","GOLD","FIRE","EARTH"};
    static readonly string[] Colors={"D4DEEB","B399FF","64CAFF","FFF4AD","80E6AB","FFCF65","FF8964","D4AE87"};

    static T Load<T>(string path) where T:UnityEngine.Object =>
        AssetDatabase.LoadAssetAtPath<T>(Art+path) ?? throw new FileNotFoundException(path);

    static GameObject Node(string name,Transform parent=null)
    {
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        return go;
    }

    static void Part(Transform parent,string name,Mesh mesh,Material material)
    {
        var go=Node(name,parent);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>();
        r.sharedMaterial=material;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows=false;
    }

    [MenuItem("Tools/Element Gallery/Build preview")]
    public static void Build()
    {
        var scene=SceneManager.GetActiveScene();
        var previous=UnityEngine.Object.FindObjectOfType<ElementGallery>();

        if(scene.path!="Assets/Scenes/ElementPreview.scene" || scene.isDirty || EditorApplication.isPlaying)
            throw new InvalidOperationException("Open a saved ElementPreview in edit mode.");
        string path=Art+"Equipment/Heroes.wardrobe";
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var models=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m=>m.name);
        models["WarriorBody"]=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(WardrobeImporter.Roles.Any(role=>!models.ContainsKey(role+"Body") || !models.ContainsKey(role+"Gear"))) throw new InvalidDataException("Expected 10 meshes");
        var surfaces=Skins.Select(n=>Load<Material>(n+".mat")).ToArray();
        var overlays=Skins.Select((n,i)=>i==0 ? null : Load<Material>((i==1?"Void":n)+"FX.mat")).ToArray();
        var quads=Load<Mesh>("ElementQuads.asset");
        var gear=AssetDatabase.LoadAssetAtPath<Material>(Art+"Equipment/Wardrobe.mat");
        if(!gear)
        {
            gear=new Material(Load<Shader>("Equipment/Wardrobe.shader"));
            AssetDatabase.CreateAsset(gear,Art+"Equipment/Wardrobe.mat");
        }
        GameObject motion;
        if(previous)
        {
            motion=previous.motionPreview;
            foreach(var g in previous.groups) if(g) UnityEngine.Object.DestroyImmediate(g.gameObject);
            UnityEngine.Object.DestroyImmediate(previous.gameObject);
        }
        else
        {
            var roots=scene.GetRootGameObjects();
            if(roots.Length!=8 || !roots.Any(r=>r.GetComponent<StickmanPreview>()))
                throw new InvalidOperationException("Unexpected scene roots");
            motion=Node("Motion preview [M]");
            foreach(var r in roots) r.transform.SetParent(motion.transform,true);
        }
        motion.SetActive(false);
        var cam=Node("Equipment gallery").AddComponent<Camera>();
        cam.orthographic=true;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.11f,.15f,.214f);
        cam.transform.rotation=Quaternion.Euler(7,180,0);
        cam.transform.position=-cam.transform.forward*16;
        var gallery=cam.gameObject.AddComponent<ElementGallery>();
        gallery.motionPreview=motion;
        gallery.groups=new Transform[8];
        for(int i=0;i<8;i++)
        {
            Transform group=gallery.groups[i]=Node((i+1)+" "+Labels[i]).transform;
            foreach(string role in WardrobeImporter.Roles)
            {
                var actor=Node(role,group).transform;
                Part(actor,"Body",models[role+"Body"],surfaces[i]);
                Part(actor,"Gear",models[role+"Gear"],gear);
                if(i>0) Part(actor,"Effects",quads,overlays[i]);
            }
            var label=Node("Label",group).AddComponent<TextMesh>();
            label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
            label.text=Labels[i];
            label.anchor=TextAnchor.MiddleCenter;
            label.fontSize=72;
            label.characterSize=.033f;
            label.fontStyle=FontStyle.Bold;
            label.transform.rotation=cam.transform.rotation;
            ColorUtility.TryParseHtmlString("#"+Colors[i],out var color);
            label.color=color;
        }
        gallery.Layout(16f/9,-1);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Save failed");
        AssetDatabase.SaveAssets();
        Capture(cam,"ElementPreview",1920,1080);
        gallery.Layout(16f/9,6);
        Capture(cam,"FirePreview",1280,720);
        gallery.Layout(9f/16,3);
        Capture(cam,"PortraitPreview",540,960);
        gallery.Layout(16f/9,-1);
        EditorSceneManager.SaveScene(scene);
        SceneView.lastActiveSceneView?.Frame(new Bounds(Vector3.zero,new Vector3(18,12,1)),true);
    }

    public static void Capture(Camera cam,string name,int w,int h)
    {
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
        var old=RenderTexture.active;
        var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,w,h),0,0);
            tex.Apply();
            File.WriteAllBytes(Dest+name+".png",tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture=null;
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}


