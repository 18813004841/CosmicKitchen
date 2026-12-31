using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class HeadBuild
{
    const string Hero="Assets/Prefabs/Heroes/Stickman.prefab";
    const string Art="Assets/Art/StickmanV5/Heads/";
    const string Config="Assets/Configs/Resources/Stickmen/";
    static readonly string[] names=Enum.GetNames(typeof(StickmanType));
    static void Require(bool pass,string message){if(!pass)throw new Exception(message);}
    static Vector3 V(BinaryReader data)=>new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());

    static Mesh Save(Mesh mesh,string id)
    {
        string path=Art+id+".asset";
        mesh.name=id;
        var previous=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(previous){EditorUtility.CopySerialized(mesh,previous);EditorUtility.SetDirty(previous);return previous;}
        AssetDatabase.CreateAsset(mesh,path);
        return mesh;
    }
    static Mesh Head(string id)
    {
        using var reader=new BinaryReader(File.OpenRead("Heads/"+id+".bin"));
        int n=reader.ReadInt32(),count=reader.ReadInt32();
        var v=new Vector3[n]; var normals=new Vector3[n];var colors=new Color32[n];var triangles=new int[count];
        for(int i=0;i<n;i++){
            v[i]=V(reader);normals[i]=V(reader);
            colors[i]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
        }
        for(int i=0;i<count;i++)triangles[i]=reader.ReadUInt16();
        Require(v.All(p=>p.sqrMagnitude<.2f),id+" bounds");
        return Save(new Mesh{vertices=v,normals=normals,colors32=colors,triangles=triangles},id);
    }
    static void Ref(SerializedObject so,string key,Object o)=>so.FindProperty(key).objectReferenceValue=o;
    static void Split()
    {
        using var scope=new PrefabUtility.EditPrefabContentsScope(Hero);
        var root=scope.prefabContentsRoot;
        var skin=root.GetComponent<StickmanSkin>();
        var so=new SerializedObject(skin);
        var renderer=root.GetComponentInChildren<SkinnedMeshRenderer>();
        var mesh=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/StickmanV5/Stickman.fbx").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
        var vertices=mesh.vertices;var colors=mesh.colors32;var normals=mesh.normals;var weights=mesh.boneWeights;
        var bones=renderer.bones;var bind=mesh.bindposes;
        int head=Array.FindIndex(bones,t=>t.name=="Head");
        var keep=Enumerable.Range(0,vertices.Length).Where(i=>weights[i].boneIndex0!=head).ToArray();
        int[] map=Enumerable.Repeat(-1,vertices.Length).ToArray();
        for(int i=0;i<keep.Length;i++)map[keep[i]]=i;
        var triangles=mesh.triangles;
        for(int k=0;k<triangles.Length;k+=3)
            Require((map[triangles[k]]<0)==(map[triangles[k+1]]<0) && (map[triangles[k]]<0)==(map[triangles[k+2]]<0),"mixed head triangle");
        var index=triangles.Select(i=>map[i]).Where(i=>i>=0).ToArray();
        Require(index.Length%3==0 && keep.Length>1000 && keep.Length<1600,"split failed");
        var torso=new Mesh{vertices=keep.Select(i=>vertices[i]).ToArray(),normals=keep.Select(i=>normals[i]).ToArray(),
            colors32=keep.Select(i=>colors[i]).ToArray(),bindposes=bind,boneWeights=keep.Select(i=>weights[i]).ToArray(),triangles=index};
        Ref(so,"original",mesh);Ref(so,"torso",Save(torso,"Body"));
        var parent=bones[head];
        var socket=parent.Find("Head Socket");
        if(!socket){
            socket=new GameObject("Head Socket",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            socket.SetParent(parent,false);
        }
        socket.localPosition=so.FindProperty("headCenter").vector3Value;
        var face=socket.GetComponent<MeshRenderer>();face.shadowCastingMode=ShadowCastingMode.Off;face.receiveShadows=false;
        face.enabled=false;face.sharedMaterials=Array.Empty<Material>();
        Ref(so,"socket",socket.GetComponent<MeshFilter>());Ref(so,"face",face);
        Ref(so,"rig",renderer.rootBone.parent);
        foreach(string side in new[]{"left","right"}){
            int foot=Array.FindIndex(bones,t=>t.name==(side=="left"?"Foot.L":"Foot.R"));
            Ref(so,side,bones[foot]);
            var points=keep.Where(i=>weights[i].boneIndex0==foot && weights[i].weight0>.999f)
                           .Select(i=>bind[foot].MultiplyPoint3x4(vertices[i])).ToArray();
            Require(points.Length>10,"sole");
            var prop=so.FindProperty(side+"Sole");prop.arraySize=points.Length;
            for(int i=0;i<points.Length;i++)prop.GetArrayElementAtIndex(i).vector3Value=points[i];
            Debug.Log("SOLE "+side+" "+points.Length+" "+renderer.rootBone.parent.name);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static Texture2D Wear()
    {
        const int size=256;
        string path=Art+"Wear.png";
        if(!File.Exists(path)){
            var random=new System.Random(178);
            var grid=new float[128,128];
            for(int i=0;i<128;i++) for(int j=0;j<128;j++) grid[i,j]=(float)random.NextDouble();
            float Noise(float u,float v,int scale){
                float x=u*scale,y=v*scale;
                int a=(int)x,b=(int)y,c=(a+1)%scale,d=(b+1)%scale;
                float fx=Mathf.SmoothStep(0,1,x-a),fy=Mathf.SmoothStep(0,1,y-b);
                return Mathf.Lerp(Mathf.Lerp(grid[a,b],grid[c,b],fx),Mathf.Lerp(grid[a,d],grid[c,d],fx),fy);
            }
            var tex=new Texture2D(size,size,TextureFormat.RGB24,false,true);
            for(int j=0;j<size;j++)for(int i=0;i<size;i++){
                float x=i/(float)size,y=j/(float)size;
                float fine=Noise(x,y,20)*.55f+Noise(x,y,55)*.3f+Noise(x,y,128)*.15f;
                float broad=Noise(x,y,7)*.59f+Noise(x,y,16)*.26f+Noise(x,y,36)*.15f;
                tex.SetPixel(i,j,new Color(fine,broad,0));
            }
            tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.sRGBTexture=false;imp.wrapMode=TextureWrapMode.Repeat;imp.mipmapEnabled=true;
            imp.textureCompression=TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Mesh PaintedFang(Mesh source)
    {
        var pts=source.vertices.ToList();var normals=source.normals.ToList();
        var colors=source.colors32.ToList();var indices=source.triangles.ToList();
        // Two low-poly ellipsoids in the socket mesh, no extra renderer.
        foreach(int side in new[]{-1,1}){
            int start=pts.Count;
            const int slices=12,rings=8;
            for(int j=0;j<=rings;j++){
                float a=Mathf.PI*j/rings;
                for(int i=0;i<slices;i++){
                    float b=2*Mathf.PI*i/slices;
                    var n=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                    pts.Add(new Vector3(.123f*side,-.012f,.108f)+Vector3.Scale(n,new Vector3(.0855f,.0755f,.0635f)));
                    normals.Add(n);colors.Add(new Color32(0,0,0,255));
                    if(j==0)continue;
                    int l=start+(j-1)*slices+i,r=start+(j-1)*slices+(i+1)%slices;
                    if(j>1)indices.AddRange(new[]{l,r,l+slices});
                    if(j<rings)indices.AddRange(new[]{r,r+slices,l+slices});
                }
            }
        }
        return Save(new Mesh{vertices=pts.ToArray(),normals=normals.ToArray(),colors32=colors.ToArray(),triangles=indices.ToArray()},"FangPaint");
    }

    static void Paint()
    {
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"ZombiePaint.shader");
        foreach(var msg in ShaderUtil.GetShaderMessages(shader))Debug.Log("PAINT MSG "+msg.line+" "+msg.message);
        Require(shader && !ShaderUtil.ShaderHasError(shader),"paint shader");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"ZombiePaint.mat");
        if(!material){
            material=new Material(shader);
            AssetDatabase.CreateAsset(material,Art+"ZombiePaint.mat");
        }
        material.SetTexture("_Wear",Wear());EditorUtility.SetDirty(material);
        var body=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"Body.asset");
        body.SetUVs(1,body.vertices.Select(p=>new Vector3(p.x,p.z,-p.y)).ToList());
        EditorUtility.SetDirty(body);
        foreach(StickmanType type in Enum.GetValues(typeof(StickmanType))){
            if(type==StickmanType.Hero)continue;
            var model=StickmanModel.Load(type);model.defaultMaterial=material;
            if(type==StickmanType.Fang)model.defaultHead=PaintedFang(model.headMesh);
            EditorUtility.SetDirty(model);
        }
        AssetDatabase.SaveAssets();
    }

    public static void UpdateSkins(){
        Paint();
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/ZombiePreview.scene");
        var actors=Object.FindObjectsOfType<StickmanSkin>().Where(s=>s.Skin==StickmanSkin.Style.Original).ToArray();
        Require(actors.Length==6,"six originals");
        foreach(var actor in actors){
            actor.Apply();
            foreach(var c in actor.GetComponentsInChildren<Component>(true))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
        EditorSceneManager.SaveScene(scene);
        Verify();
    }

    public static void Build()
    {
        Directory.CreateDirectory(Art);Directory.CreateDirectory(Config);AssetDatabase.Refresh();
        Split();
        AddElements();
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Hero).GetComponent<StickmanSkin>();
        for(int i=0;i<names.Length;i++){
            var path=Config+names[i]+".asset";
            var data=AssetDatabase.LoadAssetAtPath<StickmanModel>(path);
            if(!data){
                data=ScriptableObject.CreateInstance<StickmanModel>();data.zombie=i>0;
                data.scale=new[]{1f,1f,.96f,1.08f,.94f,1.11f,1f}[i];
                AssetDatabase.CreateAsset(data,path);
            }
            data.type=(StickmanType)i;data.prefab=prefab;
            data.headMesh=i==0?null:Head(names[i]);EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
        Paint();
        Preview();
        Verify();
    }
    static Material CreateStyle(string name, int value, bool fx)
    {
        string folder="Assets/Art/StickmanV5/";
        string path=folder+name+(fx?"FX":"")+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){
            m=new Material(AssetDatabase.LoadAssetAtPath<Material>(folder+(fx?"WaterFX":"Water")+".mat"));
            AssetDatabase.CreateAsset(m,path);
        }
        m.SetFloat("_Element",value);
        if(!fx) m.SetColor("_Eyes",value==5?new Color(.18f,.065f,.01f):value==6?new Color(1,1,.75f):new Color(1,.89f,.52f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static void AddElements()
    {
        using(var scope=new PrefabUtility.EditPrefabContentsScope(Hero)){
            var so=new SerializedObject(scope.prefabContentsRoot.GetComponent<StickmanSkin>());
            foreach(string key in new[]{"materials","overlays"}){
                var field=so.FindProperty(key);
                field.arraySize=8;
                if(key=="overlays") field.GetArrayElementAtIndex(1).objectReferenceValue=CreateStyle("Void",1,true);
                for(int i=5;i<=7;i++)
                    field.GetArrayElementAtIndex(i).objectReferenceValue=CreateStyle(((StickmanSkin.Style)i).ToString(),i,key=="overlays");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/ElementPreview.scene");
        var camera=Object.FindObjectOfType<Camera>();
        var all=Object.FindObjectsOfType<StickmanSkin>().OrderBy(a=>a.Skin).ToList();
        for(int i=all.Count+1;i<=7;i++){
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Hero));
            root.name=((StickmanSkin.Style)i).ToString();
            root.transform.rotation=all[0].transform.rotation;
            var skin=root.GetComponent<StickmanSkin>();
            skin.Skin=(StickmanSkin.Style)i;
            all.Add(skin);
        }
        for(int i=0;i<all.Count;i++){
            var actor=all[i];
            actor.Apply();
            if(actor.Skin==StickmanSkin.Style.Phantom)actor.name="Void";
            if(actor.Skin==StickmanSkin.Style.Sunlight)actor.name="Aurora";
            int count=i<4?4:3;
            actor.transform.position=camera.transform.right*((i%4-(count-1)*.5f)*1.38f)+camera.transform.up*(i<4?1.39f:-1.39f);
            foreach(var c in actor.GetComponentsInChildren<Component>(true))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.gameObject);
        }
        Assign(camera.GetComponent<StickmanPreview>(),"samples",all.Select(s=>s.transform).ToArray());
        Assign(camera.GetComponent<StickmanMotionPreview>(),"actors",all.Select(s=>s.GetComponent<StickmanLocomotion>()).ToArray());
        camera.orthographicSize=2.82f;
        EditorSceneManager.SaveScene(scene);
    }
    public static void Gallery(){ AddElements(); Preview(); Verify(); }
    static void Preview()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/ZombiePreview.scene");
        var camera=Object.FindObjectOfType<Camera>();
        var layout=camera.GetComponent<StickmanPreview>();
        var old=new SerializedObject(layout).FindProperty("monsterGroups");
        for(int k=0;k<old.arraySize;k++){
            var t=old.GetArrayElementAtIndex(k).objectReferenceValue as Transform;
            if(t) Object.DestroyImmediate(t.gameObject);
        }
        foreach(var o in Object.FindObjectsOfType<StickmanLocomotion>())Object.DestroyImmediate(o.gameObject);
        var groups=new List<Transform>();var actors=new List<StickmanLocomotion>();
        string[] labels={"","方块僵尸","空眼幽骨","裂齿骷髅","缝线独眼","熔裂感染","绷带亡灵"};
        string[] styles={"原色","虚空","水","极光","森林","金","火","土"};
        for(int i=1;i<7;i++){
            var group=new GameObject("0"+i+" "+labels[i]+" "+names[i]).transform;
            groups.Add(group);
            for(int j=0;j<styles.Length;j++){
                var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Hero),group);
                root.name=styles[j]+" "+(StickmanSkin.Style)j;
                root.transform.rotation=Quaternion.Euler(0,-10,0);
                var skin=root.GetComponent<StickmanSkin>();
                skin.Configure(StickmanModel.Load((StickmanType)i),style:(StickmanSkin.Style)j);
                actors.Add(root.GetComponent<StickmanLocomotion>());
            }
        }
        Assign(layout,"samples",Array.Empty<Transform>());
        Assign(layout,"monsterGroups",groups.ToArray());
        Assign(camera.GetComponent<StickmanMotionPreview>(),"actors",actors.ToArray());
        camera.transform.position=new Vector3(0,1.92f,9);
        camera.backgroundColor=new Color(.31f,.365f,.44f);
        layout.LayoutGroups(16f/9,-1);
        foreach(var actor in actors){
            foreach(var c in actor.GetComponentsInChildren<Component>(true))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.gameObject);
        }
        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
    }
    static void Assign(Component target,string key,Object[] items){
        var so=new SerializedObject(target);var field=so.FindProperty(key);field.arraySize=items.Length;
        for(int i=0;i<items.Length;i++)field.GetArrayElementAtIndex(i).objectReferenceValue=items[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Verify()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var cam=new GameObject().AddComponent<Camera>();
        cam.orthographic=true;cam.orthographicSize=.505f;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.49f,.54f,.63f);
        cam.targetTexture=new RenderTexture(420,420,24){antiAliasing=4};
        var image=new Texture2D(420,420,TextureFormat.RGB24,false);
        var baked=new Mesh();
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        float worst=0;
        for(int i=0;i<7;i++){
            var s=StickmanModel.Spawn((StickmanType)i,new Vector3(2,3,-4),Quaternion.Euler(0,-6,0));
            var a=s.GetComponent<Animator>();a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.Rebind();
            var r=s.GetComponentInChildren<SkinnedMeshRenderer>();
            var h=s.GetComponentsInChildren<Transform>().Single(t=>t.name=="Head Socket");
            typeof(StickmanSkin).GetField("animator",flags).SetValue(s,a);
            s.Apply();
            void Tick()=>typeof(StickmanSkin).GetMethod("LateUpdate",flags).Invoke(s,null);
            foreach(float size in new[]{.55f,1f,1.8f}){
                s.Size=size;
                foreach(string state in i==0?new[]{"Idle","Walk","Run"}:new[]{"ZombieIdle","ZombieWalk","ZombieScratch"}){
                    Require(a.HasState(0,Animator.StringToHash(state)),state);
                    for(int k=0;k<12;k++){
                        a.Play(state,0,k/12f);a.Update(0);Tick();r.BakeMesh(baked);
                        var matrix=s.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
                        float y=baked.vertices.Min(v=>matrix.MultiplyPoint3x4(v).y);
                        worst=Mathf.Max(worst,(state=="Run"?Mathf.Max(-y,0):Mathf.Abs(y))*size);
                    }
                }
            }
            Debug.Log("HEAD "+names[i]+" worst "+worst+" position "+s.transform.InverseTransformPoint(h.position));
            s.Size=1;a.Play(i==0?"Idle":"ZombieIdle",0,0);a.Update(0);Tick();
            var target=h.position-Vector3.up*.065f;
            cam.transform.position=target+new Vector3(.55f,-.44f,5);cam.transform.LookAt(target);
            foreach(StickmanSkin.Style style in Enum.GetValues(typeof(StickmanSkin.Style)).Cast<StickmanSkin.Style>().Concat(new[]{StickmanSkin.Style.Original})){
                s.Skin=style;Tick();
                var profile=StickmanModel.Load((StickmanType)i);
                bool paint=i>0 && style==StickmanSkin.Style.Original;
                Require((r.sharedMaterial.shader.name=="Sanctuary/ZombiePaint")==paint,"material "+i);
                Require(h.GetComponent<MeshFilter>().sharedMesh==(paint && profile.defaultHead ? profile.defaultHead : profile.headMesh),"head reset");
                if(paint) Require(r.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1) && r.sharedMaterial.GetTexture("_Wear"),"paint mapping");
                Require(!ShaderUtil.ShaderHasError(r.sharedMaterial.shader),"shader");
                var overlay=s.GetComponentsInChildren<MeshRenderer>().Single(m=>m.name=="Element FX");
                if((int)style>=1){
                    Require(overlay.enabled && overlay.sharedMaterial.GetFloat("_Element")== (int)style && r.sharedMaterial.GetFloat("_Element")== (int)style,"element pairing");
                    Require(!ShaderUtil.ShaderHasError(overlay.sharedMaterial.shader),"FX shader");
                }
                Require(h.GetComponent<MeshRenderer>().enabled==(i>0),"socket");
                cam.Render();RenderTexture.active=cam.targetTexture;
                image.ReadPixels(new Rect(0,0,420,420),0,0);image.Apply();RenderTexture.active=null;
                File.WriteAllBytes("Heads/"+names[i]+style+".png",image.EncodeToPNG());
            }
            foreach(var type in new[]{StickmanType.Moss,StickmanType.Hero,StickmanType.Linen}){
                s.Configure(StickmanModel.Load(type),1.2f,Color.cyan,StickmanSkin.Style.Forest);
                Tick();
                Require(s.ModelType==type && h.GetComponent<MeshFilter>().sharedMesh==StickmanModel.Load(type).headMesh,"pool");
                Require(s.Tint==Color.cyan && s.transform.position==new Vector3(2,3,-4),"reset");
            }
            Object.DestroyImmediate(s.gameObject);
        }
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/ZombiePreview.scene");
        Require(Object.FindObjectsOfType<StickmanSkin>().Count(s=>s.ModelType!=StickmanType.Hero)==48,"scene");
        var camera=Object.FindObjectOfType<Camera>();
        var groups=Object.FindObjectsOfType<StickmanSkin>().GroupBy(s=>s.ModelType).ToArray();
        Require(groups.Length==6 && groups.All(g=>g.Select(s=>s.Skin).Distinct().Count()==8),"styles");
        foreach(var s in Object.FindObjectsOfType<StickmanSkin>()){
            var a=s.GetComponent<Animator>();a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.Rebind();
            a.SetInteger("Gait",3);a.Play("ZombieIdle",0,.2f);a.Update(0);
            typeof(StickmanSkin).GetField("animator",flags).SetValue(s,a);
            s.Apply();
            typeof(StickmanSkin).GetMethod("LateUpdate",flags).Invoke(s,null);
            Require(s.GetComponent<StickmanLocomotion>().zombie,"zombie mode");
        }
        void Capture(int w,int h,int focus,string file){
            camera.targetTexture=new RenderTexture(w,h,24){antiAliasing=4};
            camera.GetComponent<StickmanPreview>().LayoutGroups((float)w/h,focus);
            var active=Object.FindObjectsOfType<StickmanSkin>();
            Require(active.Length==(focus<0?48:8),"visibility");
            foreach(var skin in active){
                skin.Apply();
                foreach(var point in new[]{Vector3.zero,Vector3.up*2.15f}){
                    var p=camera.WorldToViewportPoint(skin.transform.TransformPoint(point));
                    Require(p.x>0 && p.x<1 && p.y>0 && p.y<1,"crop "+file+" "+p);
                }
            }
            camera.Render();RenderTexture.active=camera.targetTexture;
            var sheet=new Texture2D(w,h,TextureFormat.RGB24,false);
            sheet.ReadPixels(new Rect(0,0,w,h),0,0);sheet.Apply();RenderTexture.active=null;
            File.WriteAllBytes("Heads/"+file+".png",sheet.EncodeToPNG());
            camera.targetTexture.Release();camera.targetTexture=null;
        }
        Capture(1920,1080,-1,"MonsterGallery");
        Capture(720,1280,-1,"Portrait");
        Capture(720,1280,3,"Focused");
        Capture(2240,600,4,"EmberStyles");
        Capture(1600,900,3,"MossStyles");
        camera.GetComponent<StickmanPreview>().LayoutGroups(1.7f,-1);
        camera.backgroundColor=new Color(.108f,.133f,.19f);
        var showcase=Object.FindObjectsOfType<StickmanSkin>();
        foreach(var s in showcase){
            bool show=(s.ModelType==StickmanType.Moss && s.Skin==StickmanSkin.Style.Gold) ||
                (s.ModelType==StickmanType.Ember && s.Skin==StickmanSkin.Style.Sunlight) ||
                (s.ModelType==StickmanType.Hero || s.ModelType==StickmanType.Moss && s.Skin==StickmanSkin.Style.Phantom);
            s.gameObject.SetActive(show);
            if(!show)continue;
            s.transform.position=new Vector3((3-(int)s.Skin)*.81f,0,0);
            s.Size=1;
            var a=s.GetComponent<Animator>();a.Rebind();a.Play("ZombieIdle",0,.23f);a.Update(0);s.Apply();
        }
        camera.orthographicSize=1.33f;
        camera.targetTexture=new RenderTexture(1650,900,24){antiAliasing=4};
        camera.Render();RenderTexture.active=camera.targetTexture;
        var selected=new Texture2D(1650,900,TextureFormat.RGB24,false);
        selected.ReadPixels(new Rect(0,0,1650,900),0,0);selected.Apply();RenderTexture.active=null;
        File.WriteAllBytes("Heads/Selected.png",selected.EncodeToPNG());
        camera.targetTexture.Release();camera.targetTexture=null;
        Debug.Log("GALLERY PASS");
        foreach(string name in new[]{"LocomotionPreview","ElementPreview"}){
            EditorSceneManager.OpenScene("Assets/Scenes/"+name+".scene");
            var actors=Object.FindObjectsOfType<StickmanSkin>();
            Require(actors.Length>0 && actors.All(s=>s.ModelType==StickmanType.Hero),"legacy "+name);
            if(name=="ElementPreview") Require(actors.Select(s=>s.Skin).Distinct().Count()==7,"hero elements");
            foreach(var s in actors)s.Apply();
            if(name=="ElementPreview"){
                var heroCam=Object.FindObjectOfType<Camera>();
                heroCam.orthographicSize=1.38f;
                heroCam.backgroundColor=new Color(.31f,.365f,.44f);
                heroCam.transform.position+=heroCam.transform.up*(-1.39f+.12f);
                heroCam.targetTexture=new RenderTexture(1200,740,24){antiAliasing=4};
                foreach(var s in actors){
                    var anim=s.GetComponent<Animator>();anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;anim.Rebind();
                    anim.Play("Idle",0,.25f);anim.Update(0);s.Apply();
                }
                heroCam.Render();RenderTexture.active=heroCam.targetTexture;
                var heroImage=new Texture2D(1200,740,TextureFormat.RGB24,false);
                heroImage.ReadPixels(new Rect(0,0,1200,740),0,0);heroImage.Apply();RenderTexture.active=null;
                File.WriteAllBytes("Heads/GoldFireEarth.png",heroImage.EncodeToPNG());
                heroCam.targetTexture.Release();heroCam.targetTexture=null;
            }
        }
        Require(worst<.001f,"grounding "+worst);
        Debug.Log("PASS 56 styles and 756 foot samples "+worst);
    }
}