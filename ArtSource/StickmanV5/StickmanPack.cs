using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;
using System.IO;
public static class StickmanPack {
 const string Dir="Assets/Art/StickmanV5/";
 const string PrefabPath="Assets/Prefabs/Heroes/Stickman.prefab";
 static void Check(bool ok,string msg){if(!ok)throw new System.Exception(msg);}
 public static void Build(){
  var path=Dir+"Stickman.fbx";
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
  var model=Object.Instantiate(fbx);model.name="Stickman";
  var skin=model.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
  var mesh=skin.sharedMesh;
  Debug.Log("MOBILE verts="+mesh.vertexCount+" tris="+mesh.GetIndexCount(0)/3+" submeshes="+mesh.subMeshCount+" bones="+skin.bones.Length+" bounds="+skin.bounds);
  Check(mesh.subMeshCount==1 && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color),"missing mask or wrong mesh");
  var shader=AssetDatabase.LoadAssetAtPath<Shader>(Dir+"Stickman.shader");
  Check(!ShaderUtil.ShaderHasError(shader),"shader error");
  var mat=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Stickman.mat");
  if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,Dir+"Stickman.mat");}
  skin.sharedMaterials=new[]{mat};skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;skin.receiveShadows=false;
  skin.skinnedMotionVectors=false;skin.localBounds=new Bounds(new Vector3(0,1,0),new Vector3(1.65f,2.6f,2.35f));
  var anim=model.GetComponent<Animator>()??model.AddComponent<Animator>();
  var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(Dir+"Stickman.controller");
  if(!ctrl)ctrl=AnimatorController.CreateAnimatorControllerAtPath(Dir+"Stickman.controller");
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
  PrefabUtility.SaveAsPrefabAsset(model,PrefabPath);
  Object.DestroyImmediate(model);
  Verify();
 }
 public static void Verify(){
  var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
  var anim=model.GetComponent<Animator>();anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;anim.Rebind();
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var m=new Mesh();
  skin.enabled=false;var proxy=new GameObject("Preview");proxy.transform.SetParent(skin.transform,false);proxy.AddComponent<MeshFilter>().sharedMesh=m;proxy.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
  var cam=new GameObject("Check").AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=1.24f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.72f,.73f,.78f);
  model.transform.position=new Vector3(100,0,0);
  cam.transform.position=model.transform.position+new Vector3(3,1.1f,5);cam.transform.LookAt(model.transform.position+Vector3.up);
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
     File.WriteAllBytes("ArtSource/StickmanV5/Unity"+name+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);RenderTexture.active=null;
    }
   }
   Debug.Log("MOBILE "+name+" arm movement="+delta+" "+m.bounds+" "+skin.bounds);Check(delta>.0001f,name+" static");
  }
  Debug.Log("MOBILE PASS");
 }
}
