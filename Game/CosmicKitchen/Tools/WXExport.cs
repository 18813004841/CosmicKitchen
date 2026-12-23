using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using WeChatWASM;

public static class WXExport
{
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
        wx.CompileOptions = new CompileOptions { Il2CppOptimizeSize=true, Webgl2=true, CustomNodePath=Environment.GetEnvironmentVariable("CK_NODE") };
        wx.CompressTexture = new CompressTexture();
        wx.FontOptions = new FontOptions();
        if(!AssetDatabase.Contains(profile)) AssetDatabase.CreateAsset(profile,path);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        Debug.Log("WX EXPORT " + output);
        var error = BuildPipeline.BuildMiniGame(profile);
        if(error != BuildMiniGameError.Succeeded) throw new Exception("WX export: "+error);
        Debug.Log("WX EXPORT OK");
#endif
    }
}
