using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;
using System.IO;
public static class StickmanPack {
 const string Dir="Assets/Art/StickmanV5/";
 static string id; static string PrefabPath=>"Assets/Prefabs/Heroes/"+id+".prefab"; static float scale;
 static void Check(bool ok,string msg){if(!ok)throw new System.Exception(msg);}
 public static void Build(){foreach(string kind in new[]{"Scout","Titan","Round","Ape"}){id="Stickman"+kind;scale=kind=="Titan"?1.5f:kind=="Scout"?.68f:kind=="Ape"?.91f:1;Pack(kind);}Debug.Log("VARIANTS VERIFIED");} static void Pack(string kind){
  var path=Dir+id+".fbx";
  var imp=(ModelImporter)AssetImporter.GetAtPath(path);
  imp.animationType=ModelImporterAnimationType.Generic;
  imp.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
  imp.isReadable=false;
  imp.importCameras=imp.importLights=imp.importBlendShapes=false;
  imp.importTangents=ModelImporterTangents.None;
  imp.materialImportMode=ModelImporterMaterialImportMode.None;
  imp.animationCompression=ModelImporterAnimationCompression.KeyframeReduction;
  imp.removeConstantScaleCurves=true;
  var clips=imp.defaultClipAnimations;
  Debug.Log("MOBILE "+string.Join(",",clips.Select(c=>c.name+"="+c.takeName)));
  foreach(var c in clips){
   c.name=c.takeName.Split('|').Last().Replace("Stickman_","");
   c.loopTime=true;c.lockRootRotation=true;c.lockRootHeightY=true;c.lockRootPositionXZ=true;
  }
  imp.clipAnimations=clips;imp.SaveAndReimport();
  var fbx=AssetDatabase.LoadAssetAtPath<GameObject>(path);
  var model=Object.Instantiate(fbx);model.name=id;
  var skin=model.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
  var mesh=skin.sharedMesh;
  Debug.Log("MOBILE verts="+mesh.vertexCount+" tris="+mesh.GetIndexCount(0)/3+" submeshes="+mesh.subMeshCount+" bones="+skin.bones.Length+" bounds="+skin.bounds);
  Check(mesh.subMeshCount==1 && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color),"missing mask or wrong mesh");
  var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Stickman.shader");
  Check(!ShaderUtil.ShaderHasError(shader),"shader error");
  var mat=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Stickman.mat");
  if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,Dir+"Stickman.mat");}
  skin.sharedMaterials=new[]{mat};skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;skin.receiveShadows=false;
  skin.skinnedMotionVectors=false;skin.localBounds=new Bounds(new Vector3(0,scale,0),new Vector3(kind=="Ape"?2.9f:2.1f*scale,2.6f*scale,2.9f*scale));
  var anim=model.GetComponent<Animator>()??model.AddComponent<Animator>();
  var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(Dir+id+".controller");
  if(!ctrl)ctrl=AnimatorController.CreateAnimatorControllerAtPath(Dir+id+".controller");
  var sm=ctrl.layers[0].stateMachine;
  var all=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(a=>!a.name.StartsWith("__")).ToArray();
  Debug.Log("MOBILE clips="+string.Join(",",all.Select(a=>a.name+" "+a.length)));
  int i=0;
  foreach(var name in new[]{"Idle","Walk","Run","Sprint","Formal"}){
   var clip=all.Single(a=>a.name==name);Check(clip.isLooping && clip.length>.5f,name);
   var state=sm.states.Select(x=>x.state).FirstOrDefault(x=>x.name==name)??sm.AddState(name,new Vector3(330,60+i++*65,0));
   state.motion=clip;if(name=="Idle")sm.defaultState=state;
  }
  anim.runtimeAnimatorController=ctrl;anim.applyRootMotion=false;
  EditorUtility.SetDirty(ctrl);AssetDatabase.SaveAssets();
  Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
    var original=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Heroes/Stickman.prefab");
  var fx=Object.Instantiate(original.transform.Find("Element FX").gameObject,model.transform,false);
  fx.name="Element FX";fx.transform.localScale*=scale;
  var component=model.AddComponent<StickmanSkin>();
  EditorUtility.CopySerialized(original.GetComponent<StickmanSkin>(),component);
  var serialized=new SerializedObject(component);
  serialized.FindProperty("body").objectReferenceValue=skin;
  serialized.FindProperty("effects").objectReferenceValue=fx.GetComponent<MeshRenderer>();
  serialized.FindProperty("head").objectReferenceValue=skin.bones.Single(t=>t.name=="Head");
  serialized.FindProperty("headCenter").vector3Value=Vector3.up*.24f*(kind=="Titan"?1.24f:kind=="Scout"?1.03f:kind=="Ape"?1.02f:1.06f);
  serialized.ApplyModifiedPropertiesWithoutUndo();
  foreach(StickmanSkin.Style style in System.Enum.GetValues(typeof(StickmanSkin.Style))){
    component.Skin=style;Check(skin.sharedMaterial!=null,id+" missing "+style);
  }
  component.Skin=StickmanSkin.Style.Original;
  PrefabUtility.SaveAsPrefabAsset(model,PrefabPath);
  Object.DestroyImmediate(model);
  Verify();
 }
 public static void Verify(){
  var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
  var anim=model.GetComponent<Animator>();anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;anim.Rebind();
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var m=new Mesh();
  skin.enabled=false;var proxy=new GameObject("Preview");proxy.transform.SetParent(skin.transform,false);proxy.AddComponent<MeshFilter>().sharedMesh=m;proxy.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
  var cam=new GameObject("Check").AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=1.29f*scale;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.72f,.73f,.78f);
  model.transform.position=new Vector3(100,0,0);
  cam.transform.position=model.transform.position+new Vector3(1.2f,1.1f*scale,5);cam.transform.LookAt(model.transform.position+Vector3.up*scale);
  var rt=new RenderTexture(440,520,24);cam.targetTexture=rt;
  foreach(var name in new[]{"Idle","Walk","Run","Sprint","Formal"}){
   Vector3 first=Vector3.zero;float delta=0;
   for(int j=0;j<12;j++){
    anim.Play(name,0,j/12f);anim.Update(0);skin.BakeMesh(m);
    var p=skin.bones.First(x=>x.name.StartsWith("Forearm")).position;
    if(j==0)first=p;delta=Mathf.Max(delta,Vector3.Distance(p,first));
    if(j==0){
     var colors=m.colors32;Debug.Log("MASK "+colors.Length+" white="+colors.Count(x=>x.r>150)+" meanZ="+m.vertices.Where((v,k)=>colors[k].r>150).Average(v=>skin.transform.TransformPoint(v).z));cam.Render();RenderTexture.active=rt;var tex=new Texture2D(440,520,TextureFormat.RGB24,false);
     tex.ReadPixels(new Rect(0,0,440,520),0,0);tex.Apply();
     File.WriteAllBytes("ArtSource/StickmanV5/"+id+name+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);RenderTexture.active=null;
    }
   }
   Debug.Log("MOBILE "+name+" arm movement="+delta+" "+m.bounds+" "+skin.bounds);Check(delta>.0001f,name+" static");
  }
  Debug.Log("MOBILE PASS "+id);Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(model);Object.DestroyImmediate(m);rt.Release();
 }
}

