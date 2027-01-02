using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Process = System.Diagnostics.Process;

namespace Sanctuary
{
    // Only intercept the synchronous loads converted by Tools/release.py.
    [InitializeOnLoad]
    public sealed class LosslessPreview : ResourcesAPI, Home.HomeScene.IArtPreview
    {
        public const string MenuPath = "余烬小屋/无损资源预览";
        const string Preference = "PatternSanctuary.LosslessPreview";
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Cache => Path.Combine(Root, "Library/LosslessPreview");
        static bool Enabled => SessionState.GetBool(Preference, false);

        static LosslessPreview()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) ResetPreview();
            };
            EditorApplication.delayCall += () => Menu.SetChecked(MenuPath, Enabled);
        }

        [MenuItem(MenuPath, true)]
        static bool CanToggle()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
        }

        [MenuItem(MenuPath, false, 2)]
        public static void Toggle()
        {
            if (!CanToggle()) return;
            bool enable = !Enabled;
            if (enable)
            {
                try
                {
                    EditorUtility.DisplayProgressBar("无损资源预览", "正在解码并核对本地试包…", .5f);
                    Prepare();
                }
                catch (Exception e)
                {
                    Debug.LogError("无法开启无损预览，仍使用原始资源。"+e.Message);
                    return;
                }
                finally { EditorUtility.ClearProgressBar(); }
            }
            SessionState.SetBool(Preference, enable);
            Menu.SetChecked(MenuPath, enable);
            Debug.Log(enable ? "下次 Play 使用本地无损试包。取消勾选可恢复原始资源。" : "下次 Play 使用原始资源。");
        }

        static void Prepare()
        {
            var work = Path.Combine(Root, "Builds/DeepLocal");
            if (!File.Exists(Path.Combine(work, "check.wasm")) || !File.Exists(Path.Combine(work, "decoded.json")))
                throw new FileNotFoundException("找不到 Builds/DeepLocal 试包，请先按 Tools/DeepLocal/README.md 生成资源。");
            var node = Environment.GetEnvironmentVariable("PS_WX_NODE");
            if (string.IsNullOrEmpty(node))
            {
                node = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    "Tuanjie/Tuanjie AI/Tuanjie Cowork/cli/bin/win32-x64/node.exe");
                if (!File.Exists(node)) node = "node";
            }
            using var process = Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = node, Arguments = "../../Tools/DeepLocal/verify.cjs --preview",
                WorkingDirectory = work, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardError = true
            });
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidDataException("试包校验失败，请核对源图与试包版本。\n"+error);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartPreview()
        {
            if (!Enabled) return;
            if (overrideAPI != null)
                throw new InvalidOperationException("已有资源加载器，无法启用无损预览。");
            var preview = new LosslessPreview();
            overrideAPI = preview;
            Debug.Log($"无损预览已启用，共 {preview.entries.Count} 张试包图片。");
        }

        static void ResetPreview()
        {
            if (!(overrideAPI is LosslessPreview preview)) return;
            overrideAPI = null;
            foreach (var item in preview.created) if (item) Object.DestroyImmediate(item);
        }

#pragma warning disable 0649
        [Serializable] class Index { public Entry[] entries; }
        [Serializable] class Entry
        {
            public string key;
            public int w, h, mip, filter, u, v, aniso;
            public bool webp;
        }
#pragma warning restore 0649
        readonly Dictionary<string,Entry> entries = JsonUtility.FromJson<Index>(
            File.ReadAllText(Path.Combine(Cache, "index.json"))).entries.ToDictionary(e => e.key);
        readonly Dictionary<string,Texture2D> textures = new Dictionary<string,Texture2D>();
        readonly Dictionary<Sprite,Sprite> replacements = new Dictionary<Sprite,Sprite>();
        readonly List<Object> created = new List<Object>();

        protected override Object Load(string path, Type type)
        {
            if (type != typeof(Texture2D) || !entries.TryGetValue(path, out var e)) return base.Load(path, type);
            if (textures.TryGetValue(path, out var existing) && existing) return existing;
            // A preview can stay enabled across art reimports. Old atlas dimensions
            // invalidate the map crop and expose the navigation painted into the image.
            if (path == "Home/TownRuins" || path == "Home/TownComplete")
            {
                var source = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Resources/"+path+".png");
                if (source && (source.width != e.w || source.height != e.h))
                    return textures[path] = source;
            }
            var bytes = File.ReadAllBytes(Path.Combine(Cache, path+".bin"));
            var t = new Texture2D(e.w, e.h, TextureFormat.RGBA32, e.mip != 0);
            created.Add(t);
            if (e.webp)
            {
                if (bytes.Length != checked(e.w*e.h*4)) throw new InvalidDataException(path);
                t.SetPixelData(bytes, 0);
                t.Apply(true, true);
            }
            else if (!t.LoadImage(bytes, true) || t.width != e.w || t.height != e.h)
                throw new InvalidDataException(path);
            t.name = Path.GetFileName(path);
            t.hideFlags = HideFlags.DontSave;
            t.filterMode = (FilterMode)e.filter;
            t.wrapModeU = (TextureWrapMode)e.u;
            t.wrapModeV = (TextureWrapMode)e.v;
            t.anisoLevel = e.aniso;
            return textures[path] = t;
        }

        protected override Object[] LoadAll(string path, Type type)
        {
            var originals = base.LoadAll(path, type);
            if (type != typeof(Sprite) || (path!="World/EmberChest" && path!="World/ShelterDrops"))
                return originals;
            return originals.Cast<Sprite>().Select(s => Replace(s, path, false)).ToArray();
        }

        Sprite Replace(Sprite source, string key, bool mesh)
        {
            if (replacements.TryGetValue(source, out var result) && result) return result;
            if (!entries.ContainsKey(key)) throw new InvalidDataException(key);
            var texture = (Texture2D)Load(key, typeof(Texture2D));
            var r = source.rect;
            var pivot = new Vector2(source.pivot.x/r.width, source.pivot.y/r.height);
            // This editor rejects OverrideGeometry. Recreate each atlas slice with its imported mesh type.
            var mode = mesh && source.vertices.Length > 4 ? SpriteMeshType.Tight : SpriteMeshType.FullRect;
            result = Sprite.Create(texture, r, pivot, source.pixelsPerUnit, 0, mode, source.border);
            created.Add(result);
            result.name = source.name;
            result.hideFlags = HideFlags.DontSave;
            return replacements[source] = result;
        }

        void Home.HomeScene.IArtPreview.Bind(Home.HomeScene home)
        {
            if (!Application.isPlaying || home.shelters == null) return;
            var map = home.shelters.Where(s => s && AssetDatabase.Contains(s)).Distinct()
                .ToDictionary(s => s, s => Replace(s, "LocalAtlas/"+s.texture.name, true));
            if (map.Count == 0) return;
            foreach (var root in home.gameObject.scene.GetRootGameObjects())
            {
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                    if (img.sprite && map.TryGetValue(img.sprite, out var icon)) img.sprite = icon;
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (sr.sprite && map.TryGetValue(sr.sprite, out var sprite)) sr.sprite = sprite;
            }
            home.shelters = home.shelters.Select(s => s && map.TryGetValue(s, out var next) ? next : s).ToArray();
        }
    }
}
