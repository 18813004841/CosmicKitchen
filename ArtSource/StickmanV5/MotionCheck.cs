using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.IO;
public static class MotionCheck
{
    public static void Check()
    {
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/StickmanV5/Stickman.controller");
        foreach (string scene in new[]{"ElementPreview","LocomotionPreview"})
        {
            EditorSceneManager.OpenScene("Assets/Scenes/"+scene+".scene");
            var actors = Object.FindObjectsOfType<StickmanLocomotion>();
            var demo = Object.FindObjectOfType<StickmanMotionPreview>();
            if (actors.Length != (scene=="ElementPreview"?7:1) ||
                new SerializedObject(demo).FindProperty("actors").arraySize != actors.Length) throw new System.Exception(scene);
            Invoke(demo,"Start");
            foreach (var actor in actors)
            {
                var anim = actor.GetComponent<Animator>();
                var map = anim.runtimeAnimatorController as AnimatorOverrideController;
                if ((map ? map.runtimeAnimatorController : anim.runtimeAnimatorController)!=controller)
                    throw new System.Exception("Wrong controller");
                anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                anim.Rebind();
                Invoke(actor,"OnEnable");
                anim.Update(0);
                string[] states={"Idle","Walk","Run"};
                var arm=actor.GetComponentsInChildren<Transform>().First(t=>t.name.StartsWith("Forearm"));
                foreach(int i in new[]{0,1,2,0,2,1,0})
                {
                    actor.motion=(StickmanLocomotion.Motion)i;
                    Invoke(actor,"Update");
                    for(int j=0;j<12;j++)anim.Update(.025f);
                    var clip=anim.GetCurrentAnimatorClipInfo(0).First().clip;
                    if (!anim.GetCurrentAnimatorStateInfo(0).IsName(states[i]) || clip.name!=states[i] || !clip.isLooping ||
                        !AssetDatabase.GetAssetPath(clip).EndsWith(actor.name.Replace(" (Clone)","")+".fbx") && scene!="ElementPreview")
                        throw new System.Exception(actor.name+" failed "+states[i]+" "+AssetDatabase.GetAssetPath(clip));
                    var start=arm.position;
                    float delta=0;
                    for(int j=0;j<16;j++){
                        anim.Update(clip.length/16);delta=Mathf.Max(delta,(arm.position-start).magnitude);
                    }
                    if(delta<.0001f)throw new System.Exception(actor.name+" static "+clip.name);
                }
                actor.motion=StickmanLocomotion.Motion.Automatic;
                foreach (int i in new[]{0,1,2})
                {
                    typeof(StickmanLocomotion).GetField("speed",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(actor,i==0?0f:i==1?1f:5f);
                    Invoke(actor,"UpdateGait");
                    if(anim.GetInteger("Gait")!=i)throw new System.Exception("Auto "+i);
                }
                actor.zombie=true;
                actor.motion=StickmanLocomotion.Motion.Run;
                Invoke(actor,"UpdateGait");
                for (int j=0;j<15;j++) anim.Update(.03f);
                if(!anim.GetCurrentAnimatorStateInfo(0).IsName("ZombieWalk") || anim.GetFloat("ZombieRate")<1.5f) throw new System.Exception("Fast");
                anim.SetTrigger("ZombieScratch");
                for (int j=0;j<12;j++) anim.Update(.03f);
                if(!anim.GetCurrentAnimatorStateInfo(0).IsName("ZombieScratch")) throw new System.Exception("Attack");
                for (int j=0;j<65;j++) anim.Update(.03f);
                if(!anim.GetCurrentAnimatorStateInfo(0).IsName("ZombieWalk")) throw new System.Exception("Resume");
                actor.zombie=false;
                Invoke(actor,"UpdateGait");
                for(int j=0;j<15;j++) anim.Update(.03f);
                if(!anim.GetCurrentAnimatorStateInfo(0).IsName("Run")) throw new System.Exception("Human");
                Debug.Log("MOTION PASS "+actor.name);
            }
        }
    }
    static void Invoke(MonoBehaviour item,string method) => item.GetType().GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(item,null);
}

