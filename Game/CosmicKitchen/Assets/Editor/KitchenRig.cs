using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Collections.Generic;

public static class KitchenRig
{
    [Serializable] class Rig { public Bone[] bones; public Part[] parts; public Clip[] clips; }
    [Serializable] class Bone { public string name,parent; public float x,y,rotation; }
    [Serializable] class Part { public string name,bone,image; public float x,y,rotation,width,height; }
    [Serializable] class Clip { public string name; public Track[] tracks; }
    [Serializable] class Track { public string bone,property; public float[] times,values; }

    [MenuItem("Tools/Cosmic Kitchen/Build Kitchen Rigs")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles("Assets/KitchenRigs", "*.rig.json", SearchOption.AllDirectories))
            Bake(path.Replace('\\','/'));
        AssetDatabase.SaveAssets();
    }

    public static void Bake(string path)
    {
        var rig = JsonUtility.FromJson<Rig>(File.ReadAllText(path));
        var dir = path.Substring(0,path.LastIndexOf('/')+1);
        var root = new GameObject(Path.GetFileName(dir.TrimEnd('/')));
        try
        {
            var bones = new Dictionary<string,Transform>();
            foreach (var b in rig.bones)
            {
                var t = new GameObject(b.name).transform;
                t.SetParent(string.IsNullOrEmpty(b.parent) ? root.transform : bones[b.parent],false);
                t.localPosition = new Vector3(b.x,b.y)/100f;
                t.localRotation = Quaternion.Euler(0,0,b.rotation);
                bones.Add(b.name,t);
            }
            bool restaurant=File.Exists("Assets/Art/Resources/KitchenRigs/"+root.name+".png");
            int order = 0;
            foreach (var p in rig.parts)
            {
                var file = dir+p.image+".png";
                var importer = AssetImporter.GetAtPath(file) as TextureImporter;
                if (!importer) throw new FileNotFoundException(file);
                if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    bool front=root.name.StartsWith("Guest");
                    bool painted=restaurant && (front || root.name.StartsWith("Bar")) &&
                        (p.image=="head" || p.image=="body" || p.image=="crown");
                    importer.mipmapEnabled = painted;
                    if(painted)
                    {
                        // Match the existing prefabs when importing a newly baked part.
                        importer.spritePixelsPerUnit = front || p.image=="head" ? 200 : 100;
                        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                        importer.filterMode = FilterMode.Trilinear;
                        importer.mipMapBias = -.35f;
                        importer.wrapMode = TextureWrapMode.Clamp;
                    }
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                var sr = new GameObject("@"+p.name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(bones[p.bone],false);
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(file);
                sr.sortingOrder = order++;
                sr.transform.localPosition = new Vector3(p.x,p.y)/100f;
                sr.transform.localRotation = Quaternion.Euler(0,0,p.rotation);
                var s = sr.sprite.bounds.size;
                sr.transform.localScale = new Vector3(p.width/(100*s.x),p.height/(100*s.y),1);
            }
            root.AddComponent<UnityEngine.Rendering.SortingGroup>();
            var player = root.AddComponent<Animation>();
            foreach(var c in rig.clips)
            {
                var file = dir+c.name+".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
                if (!clip)
                {
                    clip = new AnimationClip {legacy=true};
                    AssetDatabase.CreateAsset(clip,file);
                }
                clip.ClearCurves();
                clip.wrapMode = WrapMode.Loop;
                string bind(Transform t)=>AnimationUtility.CalculateTransformPath(t,root.transform);
                if(restaurant)
                {
                    // SampleAnimation does not reset channels absent from the next clip.
                    foreach(var b in rig.bones)
                    {
                        string target=bind(bones[b.name]);
                        void Rest(string property,float value)=>clip.SetCurve(target,typeof(Transform),property,AnimationCurve.Constant(0,0,value));
                        Rest("localPosition.x",b.x/100);
                        Rest("localPosition.y",b.y/100);
                        Rest("localScale.x",1);
                        Rest("localScale.y",1);
                        Rest("localRotation.x",0);
                        Rest("localRotation.y",0);
                        Rest("localRotation.z",0);
                        Rest("localRotation.w",1);
                    }
                }
                foreach(var tr in c.tracks)
                {
                    var t = bones[tr.bone];
                    if(restaurant && tr.property=="localEulerAngles.z")
                    {
                        var z=new AnimationCurve();
                        var w=new AnimationCurve();
                        for(int i=0;i<tr.times.Length;i++)
                        {
                            float a=tr.values[i]*Mathf.Deg2Rad*.5f;
                            z.AddKey(tr.times[i],Mathf.Sin(a));
                            w.AddKey(tr.times[i],Mathf.Cos(a));
                            foreach(var channel in new[]{z,w})
                            {
                                AnimationUtility.SetKeyLeftTangentMode(channel,i,AnimationUtility.TangentMode.Linear);
                                AnimationUtility.SetKeyRightTangentMode(channel,i,AnimationUtility.TangentMode.Linear);
                            }
                        }
                        clip.SetCurve(bind(t),typeof(Transform),"localRotation.z",z);
                        clip.SetCurve(bind(t),typeof(Transform),"localRotation.w",w);
                        continue;
                    }
                    var curve = new AnimationCurve();
                    for(int i=0;i<tr.times.Length;i++)
                        curve.AddKey(new Keyframe(tr.times[i],tr.values[i]));
                    for(int i=0;i<curve.length;i++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Linear);
                    }
                    clip.SetCurve(AnimationUtility.CalculateTransformPath(t,root.transform),typeof(Transform),tr.property,curve);
                }
                if(restaurant)clip.EnsureQuaternionContinuity();
                EditorUtility.SetDirty(clip);
                player.AddClip(clip,c.name);
                if (!player.clip) player.clip=clip;
            }
            player.playAutomatically=!restaurant;
            if(restaurant)
            {
                var actor=root.AddComponent<CosmicKitchen.RestaurantActor>();
                actor.bones=Array.ConvertAll(rig.bones,b=>bones[b.name]);
                if(bones.TryGetValue("Tray",out var tray))
                {
                    actor.tray=tray;
                    actor.meal=new GameObject("Dish").AddComponent<SpriteRenderer>();
                    actor.meal.transform.SetParent(tray,false);
                    actor.meal.transform.localPosition=new Vector3(-.05f,.24f,0);
                    actor.meal.sortingOrder=order+1;
                }
                player.clip.SampleAnimation(root,0);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root,dir+root.name+".prefab");
            if (!prefab || !prefab.GetComponent<Animation>().clip) throw new Exception("Missing default clip");
            var test = UnityEngine.Object.Instantiate(prefab);
            try
            {
                foreach(var clip in test.GetComponent<Animation>().GetClipsForRig())
                {
                    if(clip.length<=0) throw new Exception("Empty clip");
                    clip.SampleAnimation(test,clip.length/2);
                    if(!restaurant)Debug.Log("KitchenRig sampled "+clip.name+" position="+test.transform.GetChild(0).localPosition+" angle="+test.transform.GetChild(0).localEulerAngles);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(test); }
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static IEnumerable<AnimationClip> GetClipsForRig(this Animation player)
    {
        foreach(AnimationState state in player) yield return state.clip;
    }
}
