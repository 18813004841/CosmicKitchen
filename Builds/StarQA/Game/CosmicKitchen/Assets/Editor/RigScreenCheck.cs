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
               !game.elevatorManager||!game.staffManager.firstChef||game.panels.Length!=6||!game.panels[5]||
               game.panels[0].navigation.Length!=4||game.panels[0].navigation.Any(b=>!b))
                throw new Exception("Scene references incomplete");
            foreach(var floor in new[]{game.groundFloor,game.diningPrefab})
            {
                if(!floor.door||!floor.overview||!floor.detailWall||floor.tables.Length!=(floor.kitchen?3:4))
                    throw new Exception("Invalid floor layout");
                foreach(var t in floor.tables)
                    if(!t.seat||!t.chair||!t.servicePoint||(!floor.kitchen&&!t.desk))throw new Exception("Broken table "+t.name);
            }
            var cast=JsonUtility.FromJson<RestaurantMainScene.Cast>(Resources.Load<TextAsset>("KitchenRigs/Cast").text);
            int count=0;
            for(int i=0;i<cast.rigs.Length;i++)
            {
                var rig=cast.rigs[i];
                var actor=Object.Instantiate(game.staffManager.prefabs[i]);
                try
                {
                    var player=actor.GetComponent<Animation>();
                    if(actor.bones.Length!=rig.bones.Length||actor.GetComponentsInChildren<SpriteRenderer>(true).Count(r=>r.sprite)!=rig.parts.Length)
                        throw new Exception("Incomplete skeleton "+rig.id);
                    foreach(var action in rig.clips)
                    {
                        var clip=player.GetClip(action.name);
                        if(!clip||clip.length<=0)throw new Exception(rig.id+"/"+action.name);
                        count++;
                        // Authoring keys are rounded to 0.1 ms. Evaluate the exact
                        // stored time, especially at rapid elbow direction changes.
                        var keys=action.tracks.First(t=>t.times.Length==25).times;
                        for(int j=0;j<24;j++)
                        {
                            float phase=keys[j]/keys[24];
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
            Debug.Log($"PASS {cast.rigs.Length} native skeletons, {count} animation clips, {count*24} poses");
        }
        finally { if(close)EditorSceneManager.CloseScene(scene,true); }
    }
}
