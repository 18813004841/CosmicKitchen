using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using WeChatWASM;

public static class WXExport
{
#if CK_WX_PACKS
    static void BuildDeferred(string output)
    {
        var builds=new System.Collections.Generic.List<AssetBundleBuild>();
        var foods=JsonUtility.FromJson<CosmicKitchen.Pantry>(Resources.Load<TextAsset>("RestaurantConfig/Ingredients").text);
        var ingredients=foods.rows.Select(f=>Path.GetFileName(f.icon)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var group in new[]{"lobby","crew","menu","homebgm","daybgm"})
        {
            var files=Directory.GetFiles("Assets/CKDeferred/"+group)
                .Where(f=>!f.EndsWith(".meta")).Select(f=>f.Replace('\\','/')).OrderBy(f=>f).ToArray();
            if(files.Length==0) throw new Exception("Empty pack "+group);
            foreach(var f in files.Where(f=>f.EndsWith(".bytes")))
            {
                var name=Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(f));
                var prefix=group=="crew"?"Stars/":group!="menu" || name=="MenuBoard"?"":ingredients.Contains(name)?"Restaurant/Ingredients/":"Restaurant/Orders/";
                var texture=CosmicKitchen.RestaurantMainScene.LoadArt(prefix+name);
                UnityEngine.Object.DestroyImmediate(texture);
            }
            builds.Add(new AssetBundleBuild { assetBundleName=group+".bin",assetNames=files,
                addressableNames=files.Select(f=>Path.GetFileNameWithoutExtension(f).ToLowerInvariant()).ToArray() });
        }
        var dir=Path.Combine(output,"deferred");
        Directory.CreateDirectory(dir);
        var manifest=BuildPipeline.BuildAssetBundles(dir,builds.ToArray(),
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
            EditorUserBuildSettings.activeBuildTarget);
        if(!manifest || manifest.GetAllAssetBundles().Length!=builds.Count)
            throw new Exception("Failed to build deferred WeChat resources");
        foreach(var b in builds)
        {
            if(manifest.GetAllDependencies(b.assetBundleName).Length!=0) throw new Exception("Unexpected dependency "+b.assetBundleName);
            var bundle=AssetBundle.LoadFromFile(Path.Combine(dir,b.assetBundleName));
            if(!bundle) throw new Exception("Unreadable bundle "+b.assetBundleName);
            try
            {
                for(int i=0;i<b.assetNames.Length;i++)
                {
                    var file=b.assetNames[i];
                    var key=b.addressableNames[i];
                    if(file.EndsWith(".bytes"))
                    {
                        var packed=bundle.LoadAsset<TextAsset>(key);
                        if(!packed || !packed.bytes.SequenceEqual(File.ReadAllBytes(file))) throw new Exception("Packed art mismatch "+key);
                    }
                    else
                    {
                        var clip=bundle.LoadAsset<AudioClip>(key);
                        if(!clip || clip.samples<=0) throw new Exception("Invalid packaged clip "+key);
                    }
                }
                Debug.Log("Validated "+b.assetBundleName+": "+b.assetNames.Length);
            }
            finally { bundle.Unload(true); }
        }
    }
#endif
    public static void Build()
    {
#if !CK_PACKED_ART
        throw new Exception("Use Tools/BuildWeChat.ps1 to prepare packed art");
#else
        var font=Resources.Load<Font>("NotoSC");
        if (!font || !font.HasCharacter('厨') || !font.HasCharacter('餐'))
            throw new Exception("WeChat Chinese UI font missing");
        int count=0;
        const string root="Assets/Art/Resources/";
        foreach(var file in Directory.GetFiles(root,"*.png.bytes",SearchOption.AllDirectories))
        {
            var name=file.Replace('\\','/').Substring(root.Length);
            var texture=CosmicKitchen.RestaurantMainScene.LoadArt(name.Substring(0,name.Length-10));
            UnityEngine.Object.DestroyImmediate(texture);
            count++;
        }
        if(count==0 || Directory.GetFiles(root,"*.png",SearchOption.AllDirectories).Length!=0)
            throw new Exception("Invalid packed art set");
        Debug.Log("WX decoded textures: "+count);
        OrbitBuild.Validate();
        string output = Path.GetFullPath(Environment.GetEnvironmentVariable("CK_WX_OUTPUT") ?? "../../../../Builds/WeChat").Replace('\\','/');
        Directory.CreateDirectory(output);
        const string path="Assets/CosmicKitchenWX.asset";
        var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
        if (!profile) profile = BuildProfile.CreateInstance(BuildTarget.MiniGame, MiniGameBuildSubtarget.WeChat);
        profile.name = "CosmicKitchenWX";
        profile.buildPath = output;
        var wx = (WeixinMiniGameSettings)profile.miniGameSettings;
        wx.ProjectConf = new WXProjectConf {
            projectName="CosmicKitchen", Appid="wx4d0797dc944ba5d2", CDN="https://professional-lemur-d6cb0bad33167-1566952428.tcloudbaseapp.com/wxgame",
            assetLoadType=0, compressDataPackage=true, Orientation=WXScreenOritation.Portrait, MemorySize=256,
            DST=output,relativeDST=Path.GetRelativePath(Directory.GetCurrentDirectory(),output)
        };
        wx.SDKOptions = new SDKOptions { PreloadWXFont=true };
        wx.CompileOptions = new CompileOptions { Il2CppOptimizeSize=true, Webgl2=true, showMonitorSuggestModal=false, CustomNodePath=Environment.GetEnvironmentVariable("CK_NODE") };
        wx.CompressTexture = new CompressTexture();
        wx.FontOptions = new FontOptions();
        if(!AssetDatabase.Contains(profile)) AssetDatabase.CreateAsset(profile,path);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        Debug.Log("WX EXPORT " + output);
#if CK_WX_PACKS
        BuildDeferred(output);
#endif
        var error = BuildPipeline.BuildMiniGame(profile);
        if(error != BuildMiniGameError.Succeeded) throw new Exception("WX export: "+error);
        Debug.Log("WX EXPORT OK");
#endif
    }
}
