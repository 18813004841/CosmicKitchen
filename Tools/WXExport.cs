using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using WeChatWASM;

public static class WXExport
{
    public static void Build()
    {
        ReleaseBuild.VerifyArt();
        var font = Sanctuary.World.Supplies.Font;
        if (!font) throw new Exception("Missing Home/GameUI font");
        var sources = Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
            .Concat(new[]{"Assets/Configs/Resources/Battle.json"});
        var missing = sources.SelectMany(file => File.ReadAllText(file))
            .Where(c => c >= 0x4e00 && c <= 0x9fff).Distinct().Where(c => !font.HasCharacter(c)).ToArray();
        if (missing.Length != 0)
            throw new Exception("Rebuild with Tools/BuildGameFont.py. Missing glyphs: " + new string(missing));
        Debug.Log("WX UI FONT OK: " + font.name);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (!scenes.SequenceEqual(new[]{"Assets/Scenes/FirstScene.scene","Assets/Scenes/ShelterHome.unity"}))
            throw new Exception("Check startup and home scenes");
        string output = Environment.GetEnvironmentVariable("PS_WX_OUTPUT");
        if (string.IsNullOrEmpty(output)) throw new Exception("Run BuildWeChat.ps1");
        Directory.CreateDirectory(output);
        const string path="Assets/PatternSanctuaryWX.asset";
        var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
        if (!profile) profile = BuildProfile.CreateInstance(BuildTarget.MiniGame, MiniGameBuildSubtarget.WeChat);
        profile.name = "PatternSanctuaryWX";
        profile.buildPath = output;
        var wx = (WeixinMiniGameSettings)profile.miniGameSettings;
        wx.ProjectConf = new WXProjectConf {
            projectName="PatternSanctuary", Appid=Environment.GetEnvironmentVariable("PS_WX_APP"), CDN=Environment.GetEnvironmentVariable("PS_WX_CDN"),
            // Android WeChat BrotliUtil allocates a contiguous Java buffer for the
            // entire expanded file. Avoid that extra allocation on fragmented heaps.
            assetLoadType=0, compressDataPackage=false, Orientation=WXScreenOritation.Portrait, MemorySize=256,
            DST=output,relativeDST=Path.GetRelativePath(Directory.GetCurrentDirectory(),output)
        };
        wx.SDKOptions = new SDKOptions { PreloadWXFont=true };
        wx.CompileOptions = new CompileOptions { Il2CppOptimizeSize=true, Webgl2=true, showMonitorSuggestModal=false, CustomNodePath=Environment.GetEnvironmentVariable("PS_WX_NODE") };
        wx.CompressTexture = new CompressTexture();
        wx.FontOptions = new FontOptions();
        if(!AssetDatabase.Contains(profile)) AssetDatabase.CreateAsset(profile,path);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        Debug.Log("WX EXPORT " + output);
        var error = BuildPipeline.BuildMiniGame(profile);
        if(error != BuildMiniGameError.Succeeded) throw new Exception("WX export: "+error);
        Debug.Log("WX EXPORT OK");

    }
}
