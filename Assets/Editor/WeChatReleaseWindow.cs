using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Process = System.Diagnostics.Process;

namespace Sanctuary.EditorTools
{
    public sealed class WeChatReleaseWindow : EditorWindow
    {
        [Serializable] class Request
        {
            public bool incremental, bundles;
            public string action, mode, id, role, key, version, note, editor;
        }
#pragma warning disable 0649
        [Serializable] class Release
        {
            public string app, envId, id, label, note, role, status, key, updated;
            public long bytes, codeBytes, artBytes, startBytes, deltaBytes, updateBytes;
            public int bundleCount, reused;
            public string baseline;
        }
        [Serializable] class Resource
        {
            public string key, ids, reason;
            public long size;
        }
        [Serializable] class Scan { public string time; public Resource[] rows; }
#pragma warning restore 0649
        [Serializable] class Target { public string app = "", envId = "", origin = ""; }
        static string TargetFile => Path.Combine(Project,"Tools/WeChatTarget.json");
        Target target = new Target();
        bool configuring;
        static string Project => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Home => Path.GetFullPath(Path.Combine(Project, "Builds/Releases"));
        static readonly string[] Tabs = { "构建与上传", "历史与回滚", "云端资源" };
        static readonly string[] Roles = { "测试", "体验", "审核", "正式", "退役" };
        readonly List<Release> history = new List<Release>();
        readonly ConcurrentQueue<string> output = new ConcurrentQueue<string>();
        string version, note = "", log = "", selected, requestedRole;
        Vector2 scroll, logScroll;
        Scan report;
        Process task;
        int tab;
        bool failed;
        int buildMode, reservedNumber;
        static readonly string[] BuildModes = { "AssetBundle 按需加载 · 增量 CDN", "整包资源", "图片增量 CDN（旧版）" };
        static string MB(long n) => (n/1000000d).ToString("F3")+" MB";
        string qrId;
        bool Busy => task != null;

        [MenuItem("余烬小屋/微信发布管理", false, 1)]
        [MenuItem("Tools/Pattern Sanctuary/WeChat Release")]
        public static void Open()
        {
            GetWindow<WeChatReleaseWindow>("微信发布管理").Show();
        }

        void OnEnable()
        {
            minSize = new Vector2(590, 480);
            version = PlayerSettings.bundleVersion;
            Refresh();
        }

        void Refresh()
        {
            configuring = !File.Exists(TargetFile);
            try
            {
                target = configuring ? new Target() : JsonUtility.FromJson<Target>(File.ReadAllText(TargetFile)) ?? new Target();
            }
            catch
            {
                target = new Target();
                configuring = true;
                log += "\n请检查 Tools/WeChatTarget.json 格式";
            }
            history.Clear();
            report = null;
            try
            {
                reservedNumber=0;
                foreach(var folder in new[]{Path.Combine(Project,"Builds"),Path.Combine(Project,"Builds/Baselines"),Home})
                {
                    if(!Directory.Exists(folder)) continue;
                    foreach(var entry in Directory.EnumerateDirectories(folder))
                    {
                        var match=Regex.Match(Path.GetFileName(entry),@"^(?:AsyncTrial-|\d+\.\d+\.\d+_)(\d+)$");
                        if(match.Success && int.TryParse(match.Groups[1].Value,out var n))
                            reservedNumber=Math.Max(reservedNumber,n);
                    }
                }
                if (!Directory.Exists(Home)) return;
                foreach (string dir in Directory.GetDirectories(Home))
                {
                    if (!Regex.IsMatch(Path.GetFileName(dir), @"^\d+\.\d+\.\d+_\d{3,}$")) continue;
                    var item = JsonUtility.FromJson<Release>(File.ReadAllText(Path.Combine(dir, "manifest.json")));
                    if (item.id != Path.GetFileName(dir)) throw new InvalidDataException(dir);
                    if (item.envId == "offline") item.status = "离线包 · " + item.status;
                    history.Add(item);
                }
                history.Sort((a,b) => int.Parse(b.id.Split('_')[1]).CompareTo(int.Parse(a.id.Split('_')[1])));
                string file = Path.Combine(Home,"scan.json");
                if (File.Exists(file)) report = JsonUtility.FromJson<Scan>(File.ReadAllText(file));
            }
            catch (Exception e) { failed = true; log += "\n读取记录失败 " + e.Message; }
        }

        void Capture(object sender, System.Diagnostics.DataReceivedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(e.Data)) output.Enqueue(e.Data);
        }
        void Update()
        {
            if (!Busy) return;
            bool done = task.HasExited;
            if (done) task.WaitForExit();
            while (output.TryDequeue(out string line))
            {
                log += line + "\n";
                if (log.Length > 16000) log = log.Substring(log.Length-16000);
                logScroll.y = 99999;
            }
            if (done)
            {
                failed = task.ExitCode != 0;
                task.Dispose();
                task = null;
                Refresh();
                if (!failed && qrId != null)
                {
                    var id = qrId.Length > 0 ? qrId : history.OrderByDescending(m=>m.updated).FirstOrDefault()?.id;
                    string file = Path.Combine(Home,id ?? "", "preview.png");
                    if (!File.Exists(file)) file = Path.ChangeExtension(file,".jpg");
                    if (File.Exists(file)) EditorUtility.OpenWithDefaultApp(file);
                }
            }
            Repaint();
        }

        void Run(string action, string mode = "", string id = "", string role = "", string key = "")
        {
            if (Busy) return;
            bool build = action == "new";
            if (build && (note.Length > 120 || Regex.IsMatch(note, @"[""%\r\n^&|<>]")))
            {
                EditorUtility.DisplayDialog("更新说明格式错误", "请填写不超过 120 字的单行文字，避免英文双引号、百分号和命令符。", "确定");
                return;
            }
            if (build && !Regex.IsMatch(version, @"^\d+\.\d+\.\d+$"))
            {
                EditorUtility.DisplayDialog("版本号格式错误", "请填写三段数字，例如 0.1.4。", "确定");
                return;
            }
            if (mode == "preview" && !EditorUtility.DisplayDialog("生成微信预览码",
                "将同步缺失的腾讯云资源并调用微信预览。只需本地检查时请选择仅本地构建。","同步并预览","取消")) return;
            if (mode == "upload" && !EditorUtility.DisplayDialog("上传微信开发版本",
                (build ? version : id) + " 将同步腾讯云资源并上传开发版。可能更新此开发者关联的体验版。不会提交审核或公开发布。",
                "上传开发版", "取消")) return;
            try
            {
                Directory.CreateDirectory(Home);
                if (build)
                {
                    if (PlayerSettings.bundleVersion != version) PlayerSettings.bundleVersion = version;
                    AssetDatabase.SaveAssets();
                }
                var request = new Request {action=action,mode=mode,id=id,role=role,key=key,incremental=buildMode==2,bundles=buildMode==0,
                    version=version, note=build ? note.Trim() : "", editor=EditorApplication.applicationPath};
                string input = Path.Combine(Home,"request-"+Guid.NewGuid().ToString("N")+".json");
                File.WriteAllText(input, JsonUtility.ToJson(request), new UTF8Encoding(false));
                string node = Environment.GetEnvironmentVariable("PS_WX_NODE");
                if (string.IsNullOrEmpty(node))
                {
                    node = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        "Tuanjie/Tuanjie AI/Tuanjie Cowork/cli/bin/win32-x64/node.exe");
                    if (!File.Exists(node)) node = "node.exe";
                }
                string script = Path.Combine(Project,"Tools/WeChatRelease.mjs");
                var start = new System.Diagnostics.ProcessStartInfo(node, "\""+script+"\" \""+input+"\"")
                {
                    WorkingDirectory = Project, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                if (Path.IsPathRooted(node))
                    start.EnvironmentVariables["PATH"] = Path.GetDirectoryName(node)+";"+Environment.GetEnvironmentVariable("PATH");
                qrId = mode == "preview" ? id : null;
                log = action == "login" ? "请在浏览器完成腾讯云授权。\n" : "启动任务…\n";
                failed = false;
                task = new Process {StartInfo=start};
                task.OutputDataReceived += Capture;
                task.ErrorDataReceived += Capture;
                task.Start();
                task.BeginOutputReadLine();
                task.BeginErrorReadLine();
                if (action == "role") selected = null;
            }
            catch (Exception e) { failed=true; log=e.Message; task?.Dispose(); task=null; }
        }

        void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("余烬小屋    /    微信小游戏", EditorStyles.boldLabel);
            if (!File.Exists(TargetFile))
                EditorGUILayout.HelpBox("离线模式，仅可本地构建。保存发布配置后请重新构建。", MessageType.Warning);
            using (new EditorGUI.DisabledScope(Busy))
            {
                configuring = EditorGUILayout.Foldout(configuring, "发布配置", true);
                if (configuring)
                {
                    target.app = EditorGUILayout.TextField("微信小游戏 AppID",target.app).Trim();
                    target.envId = EditorGUILayout.TextField("CloudBase 环境 ID",target.envId).Trim();
                    target.origin = EditorGUILayout.TextField("托管 HTTPS 域名",target.origin).Trim().TrimEnd('/');
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("微信公众平台")) Application.OpenURL("https://mp.weixin.qq.com/");
                    if (GUILayout.Button("腾讯云开发控制台")) Application.OpenURL("https://console.cloud.tencent.com/tcb");
                    if (GUILayout.Button("保存配置")) SaveTarget();
                    if (GUILayout.Button("取消编辑")) Refresh();
                    EditorGUILayout.EndHorizontal();
                }
                else if (File.Exists(TargetFile))
                {
                    EditorGUILayout.LabelField(target.app+"    ·    "+target.envId);
                    EditorGUILayout.LabelField(target.origin+"/wxgame/PatternSanctuary");
                }
            }
            tab = GUILayout.Toolbar(tab,Tabs);
            using (new EditorGUI.DisabledScope(Busy || (configuring && File.Exists(TargetFile)) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("检查连接")) Run("check");
                if (GUILayout.Button("腾讯云登录")) Run("login");
                if (GUILayout.Button("打开归档")) { Directory.CreateDirectory(Home); EditorUtility.RevealInFinder(Home); }
                if (GUILayout.Button("刷新记录")) Refresh();
                EditorGUILayout.EndHorizontal();
                scroll = EditorGUILayout.BeginScrollView(scroll);
                if (tab == 0) DrawBuild();
                if (tab == 1) DrawHistory();
                if (tab == 2) DrawResources();
                EditorGUILayout.EndScrollView();
            }
            GUILayout.Label(Busy ? "执行中，请保持窗口打开" : failed ? "任务未完成" : "任务日志",EditorStyles.boldLabel);
            logScroll = EditorGUILayout.BeginScrollView(logScroll,GUILayout.Height(126));
            GUILayout.Label(log,EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        void SaveTarget()
        {
            if (!Regex.IsMatch(target.app, "^wx[0-9a-f]{16}$") || target.app == "wx0000000000000000" ||
                !Regex.IsMatch(target.envId, "^[a-z0-9][a-z0-9-]+$") || target.envId == "offline" ||
                !Regex.IsMatch(target.origin, @"^https://[a-z0-9-]+(\.[a-z0-9-]+)+$") || target.origin.EndsWith(".invalid"))
            {
                EditorUtility.DisplayDialog("请检查发布配置","请填写小游戏 AppID、环境 ID 和 https:// 开头的托管域名。域名不含路径。","确定");
                return;
            }
            File.WriteAllText(TargetFile, JsonUtility.ToJson(target,true),new UTF8Encoding(false));
            Refresh();
            log = "配置已保存。请检查连接并重新构建。";
        }

        void DrawBuild()
        {
            string counter = Path.Combine(Project,"Tools/WeChatBuild.txt");
            int.TryParse(File.Exists(counter)? File.ReadAllText(counter).Trim() : "0", out int last);
            last=Math.Max(last,reservedNumber);
            GUILayout.Space(10);
            GUILayout.Label($"项目版本   {PlayerSettings.bundleVersion}       下次构建   Build {last+1:000}",EditorStyles.boldLabel);
            version = EditorGUILayout.TextField("新版本号",version);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("保持项目版本")) version = PlayerSettings.bundleVersion;
            if (Version.TryParse(version,out var v) && v.Build >= 0)
            {
                if (GUILayout.Button("修复升级")) version = $"{v.Major}.{v.Minor}.{v.Build+1}";
                if (GUILayout.Button("功能升级")) version = $"{v.Major}.{v.Minor+1}.0";
            }
            EditorGUILayout.EndHorizontal();
            note = EditorGUILayout.TextField("更新说明",note);
            buildMode=EditorGUILayout.Popup("资源方案",buildMode,BuildModes);
            if (buildMode==0)
            {
                bool hasBaseline=File.Exists(Path.Combine(Project,"Builds/Baselines/1.0.0_017/ps-art.json"));
                EditorGUILayout.HelpBox("无损编码、按功能分包、Boss 按关卡加载。仅本地构建不会连接发布平台。"+
                    (hasBaseline?" 构建后与 Build 017 对比，实际上传按云端缺失文件计算。":" 缺少 Build 017 本地基准，无法估算增量。"),
                    hasBaseline?MessageType.Info:MessageType.Warning);
            }
            if (buildMode==2) EditorGUILayout.HelpBox("旧版图片增量模式，首次进入前下载大图，更新时复用本机缓存。", MessageType.Info);
            EditorGUILayout.HelpBox("构建时会保存项目版本号，在工程副本中导出、校验并归档。预览和上传会先检查授权，再同步腾讯云并校验公网文件。微信登录请在开发者工具中完成。", MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("仅本地构建",GUILayout.Height(34))) Run("new","local");
            if (GUILayout.Button("构建并生成预览码",GUILayout.Height(34))) Run("new","preview");
            if (GUILayout.Button("构建并上传开发版",GUILayout.Height(34))) Run("new","upload");
            EditorGUILayout.EndHorizontal();
            GUILayout.Label("已有归档可直接重试，无需重新构建。微信后台的体验版、审核和发布仍由管理员确认。",EditorStyles.wordWrappedLabel);
        }

        void DrawHistory()
        {
            EditorGUILayout.HelpBox("状态仅在本机记录。请按微信后台实际情况标记。回滚会重新上传历史开发包，不会切换正式线上版本。", MessageType.Info);
            if (GUILayout.Button("导入现有 WeChat-Optimized 构建（不覆盖历史）")) Run("import");
            if (!history.Any(m=>m.id=="1.0.0_017") && File.Exists(Path.Combine(Project,"Builds/AsyncTrial-017/Export/version.txt")) &&
                GUILayout.Button("导入 Build 017 本地基准")) Run("import017","local");
            if (history.Count==0) GUILayout.Label("暂无归档");
            foreach (var m in history)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(m.label+"   ["+m.role+"]   "+m.status,EditorStyles.boldLabel);
                if(m.bundleCount>0) GUILayout.Label($"{m.note}    微信代码 {MB(m.codeBytes)}    基础数据 {MB(m.bytes)}",EditorStyles.wordWrappedLabel);
                else GUILayout.Label($"{m.note}    代码目录 {m.codeBytes/1048576f:F2} MiB    云资源 {(m.bytes+m.artBytes)/1048576f:F2} MiB",EditorStyles.wordWrappedLabel);
                if(m.bundleCount>0)
                {
                    GUILayout.Label($"{m.bundleCount} 个 AB    首屏 {MB(m.startBytes)}    CDN 全量 {MB(m.bytes+m.artBytes)}",EditorStyles.wordWrappedLabel);
                    if(!string.IsNullOrEmpty(m.baseline))
                        GUILayout.Label($"对比 {m.baseline}    复用 {m.reused} 个 AB    预计增量 {MB(m.deltaBytes)}    旧缓存首屏 CDN {MB(m.updateBytes)}",EditorStyles.wordWrappedLabel);
                    EditorGUILayout.BeginHorizontal();
                    using(new EditorGUI.DisabledScope(m.envId=="offline" || m.app!=target.app || m.envId!=target.envId))
                        if(GUILayout.Button("查看待上传（只读）")) Run("plan","",m.id);
                    if(GUILayout.Button("打开包体报告")) EditorUtility.OpenWithDefaultApp(Path.Combine(Home,m.id,"包体报告.md"));
                    if(!string.IsNullOrEmpty(m.baseline) && GUILayout.Button("打开增量对比")) EditorUtility.OpenWithDefaultApp(Path.Combine(Home,m.id,"更新对比.md"));
                    EditorGUILayout.EndHorizontal();
                }
                else GUILayout.Label(m.key);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("校验归档")) Run("reuse","local",m.id);
                using (new EditorGUI.DisabledScope(m.envId=="offline" || m.app!=target.app || m.envId!=target.envId))
                {
                    if (GUILayout.Button(m.bundleCount>0?"增量同步 CDN":"仅同步云资源") && EditorUtility.DisplayDialog("同步腾讯云资源",
                        m.label+" 将上传缺失资源并校验公网文件。不会上传微信代码。","同步","取消"))
                        Run("reuse","cloud",m.id);
                    if (GUILayout.Button("重新预览")) Run("reuse","preview",m.id);
                    if (GUILayout.Button("重试上传 / 回滚")) Run("reuse","upload",m.id);
                }
                if (GUILayout.Button("查看报告")) EditorUtility.RevealInFinder(Path.Combine(Home,m.id,"manifest.json"));
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                string role = selected==m.id ? requestedRole : m.role;
                int index = EditorGUILayout.Popup("本地状态",Array.IndexOf(Roles,role),Roles);
                if (index>=0 && Roles[index]!=role) { selected=m.id; requestedRole=Roles[index]; }
                using (new EditorGUI.DisabledScope(selected!=m.id || requestedRole==m.role))
                {
                    if (GUILayout.Button("记录状态") && (requestedRole!="退役" || EditorUtility.DisplayDialog("确认退役",
                        "请确认体验版、审核版、线上版及仍在使用的客户端均不依赖 "+m.id+"。退役保护期结束后才可手动清理。","记录退役","取消")))
                        Run("role",id:m.id,role:requestedRole);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
            }
        }

        void DrawResources()
        {
            EditorGUILayout.HelpBox("仅扫描 wxgame/PatternSanctuary 中的游戏资源。未知文件、未退役版本和最近两个退役稳定版本受保护。普通包退役至少 7 天，正式包至少 30 天。删除前重新检查引用及备份。", MessageType.Info);
            if (GUILayout.Button("扫描腾讯云资源（只读）")) Run("scan");
            if (report?.rows==null) return;
            long size = report.rows.Sum(r=>r.size);
            long free = report.rows.Where(r=>r.reason=="可清理").Sum(r=>r.size);
            GUILayout.Label($"{report.time}    共 {size/1048576f:F2} MiB    可释放 {free/1048576f:F2} MiB");
            foreach (var r in report.rows)
            {
                GUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label($"{r.key}   {r.size/1048576f:F2} MiB   {r.ids}");
                GUILayout.Label(r.reason);
                if (r.reason=="可清理" && GUILayout.Button("删除这一份云端资源") &&
                    EditorUtility.DisplayDialog("确认删除腾讯云文件",r.key+"\n请再次确认微信后台和旧客户端均不再引用该文件。删除后旧客户端可能无法启动。本地归档将保留。","确认删除","取消"))
                    Run("delete",key:r.key);
                GUILayout.EndVertical();
            }
        }
    }
}
