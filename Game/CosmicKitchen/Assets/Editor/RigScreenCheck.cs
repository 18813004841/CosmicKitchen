using System;
using System.Linq;
using CosmicKitchen;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Run against the serialized scene and native clips, not a substitute UI renderer.
public static class RigScreenCheck
{
    [MenuItem("Tools/Cosmic Kitchen/Validate restaurant hierarchy")]
    public static void Validate()
    {
        const string path="Assets/Scenes/MainScene.scene";
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Validate in edit mode");
        var scene=SceneManager.GetSceneByPath(path);
        bool close=!scene.isLoaded;
        if(close)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            var game=scene.GetRootGameObjects().Select(g=>g.GetComponent<RestaurantMainScene>()).Single(g=>g);
            if(!game.mainCamera.orthographic||game.mainCamera.cullingMask==0||!game.restaurant||
               !game.servicePanel || !game.groundFloor || !game.groundFloor.detailWall ||
               game.groundFloor.tables.Length!=3 || game.groundFloor.tables.Any(t=>!t || !t.chair))
                throw new Exception("Kitchen references incomplete");
            var cast=JsonUtility.FromJson<RestaurantMainScene.Cast>(Resources.Load<TextAsset>("KitchenRigs/Cast").text);
            int count=0,poses=0;
            for(int i=0;i<cast.rigs.Length;i++)
            {
                var rig=cast.rigs[i];
                var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KitchenRigs/"+rig.id+"/"+rig.id+".prefab").GetComponent<RestaurantActor>());
                try
                {
                    var player=actor.GetComponent<Animation>();
                    if(actor.bones.Length!=rig.bones.Length||actor.GetComponentsInChildren<SpriteRenderer>(true).Count(r=>r.sprite)!=rig.parts.Length)
                        throw new Exception("Incomplete skeleton "+rig.id);
                    if(rig.id.StartsWith("Bar"))
                    {
                        var sprites=actor.GetComponentsInChildren<SpriteRenderer>(true);
                        int body=sprites.Single(r=>r.transform.parent.name=="body").sortingOrder;
                        if(actor.bones.Any(b=>b.name=="Spoon") ||
                           sprites.Count(r=>r.transform.parent.name.StartsWith("arm") && r.sortingOrder<body)!=2)
                            throw new Exception("Rear occlusion failed "+rig.id);
                    }
                    foreach(var action in rig.clips)
                    {
                        var clip=player.GetClip(action.name);
                        if(!clip||clip.length<=0)throw new Exception(rig.id+"/"+action.name);
                        count++;
                        // Authoring keys are rounded to 0.1 ms. Evaluate the exact
                        // stored time, especially at rapid elbow direction changes.
                        var keys=action.tracks.OrderByDescending(t=>t.times.Length).First().times;
                        poses+=keys.Length-1;
                        for(int j=0;j<keys.Length-1;j++)
                        {
                            float phase=keys[j]/keys[keys.Length-1];
                            clip.SampleAnimation(actor.gameObject,keys[j]);
                            foreach(var tr in action.tracks)
                            {
                                Transform bone=actor.bones[tr.joint];
                                float target=tr.Sample(phase);
                                float actual=tr.axis==0?100*bone.localPosition.x:
                                    tr.axis==1?100*bone.localPosition.y:
                                    tr.axis==2?bone.localEulerAngles.z:
                                    tr.axis==3?bone.localScale.x:bone.localScale.y;
                                float error=tr.axis==2?Mathf.Abs(Mathf.DeltaAngle(actual,target)):Mathf.Abs(actual-target);
                                if(!(error<.05f))throw new Exception($"{rig.id}/{action.name} {bone.name} axis {tr.axis} expected {target} got {actual}");
                            }
                        }
                    }
                }
                finally{Object.DestroyImmediate(actor.gameObject);}
            }
            Debug.Log($"PASS {cast.rigs.Length} native skeletons, {count} animation clips, {poses} poses");
        }
        finally { if(close)EditorSceneManager.CloseScene(scene,true); }
    }
}
