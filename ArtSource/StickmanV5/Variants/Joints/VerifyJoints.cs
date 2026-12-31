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
  Verify(); }
 public static void Verify(){
  var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
  var anim=model.GetComponent<Animator>();anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;anim.Rebind();
  var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();var m=new Mesh();Check(skin.sharedMesh,id+" missing mesh");Debug.Log("VERTS "+skin.sharedMesh.vertexCount+" bones="+skin.bones.Length);Check(skin.sharedMesh.GetIndexCount(0)==4112*3 && skin.bones.Length==15,id+" mesh");Debug.Log("JOINTS "+id+" triangles="+skin.sharedMesh.GetIndexCount(0)/3);Check(anim.runtimeAnimatorController!=null && anim.runtimeAnimatorController.animationClips.Length>=3,id+" controller");
  skin.enabled=false;var proxy=new GameObject("Preview");proxy.transform.SetParent(skin.transform,false);proxy.AddComponent<MeshFilter>().sharedMesh=m;proxy.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
  var cam=new GameObject("Check").AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=1.29f*scale;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.72f,.73f,.78f);
  model.transform.position=new Vector3(100,0,0);
  cam.transform.position=model.transform.position+new Vector3(1.2f,1.1f*scale,5);cam.transform.LookAt(model.transform.position+Vector3.up*scale);
  var rt=new RenderTexture(440,520,24);cam.targetTexture=rt;
  foreach(var name in new[]{"Idle","Walk","Run"}){
   Vector3 first=Vector3.zero;float delta=0;
   for(int j=0;j<12;j++){
    anim.SetInteger("Gait",name=="Idle"?0:name=="Walk"?1:2);anim.Play(name,0,j/12f);anim.Update(0);skin.BakeMesh(m);
    var p=skin.bones.First(x=>x.name.StartsWith("Forearm")).position;
    if(j==0)first=p;delta=Mathf.Max(delta,Vector3.Distance(p,first));
    if(j==(name=="Run"?3:0)){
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



