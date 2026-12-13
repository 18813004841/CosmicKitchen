#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codely.Newtonsoft.Json;
using Codely.Newtonsoft.Json.Linq;
using UnityEditor;

namespace Cn.Tuanjie.Codely.Editor
{
    internal sealed class TauriConnection
    {
        private static readonly TauriConnection Shared =
            new TauriConnection(new HttpClient(new HttpClientHandler { UseProxy = false }));
        private readonly HttpClient _http;
        private static Endpoint _verifiedEndpoint;

        private readonly Dictionary<string, Task<Endpoint>> _pending =
            new Dictionary<string, Task<Endpoint>>(Environment.OSVersion.Platform == PlatformID.Win32NT
                ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        internal TauriConnection(HttpClient http)
        {
            _http = http;
        }

        internal sealed class Endpoint
        {
            internal int Pid { get; }
            internal int Port { get; }
            internal bool HasStandaloneWindow { get; }
            internal bool SingleInstance { get; }
            private readonly DateTime _startedAt;
            private readonly string _workspace;
            private readonly string _projectMeta;

            internal Endpoint(Process process, int port, JObject status, string workspace, string projectMeta)
            {
                Pid = process.Id;
                Port = port;
                _startedAt = process.StartTime;
                _workspace = workspace;
                _projectMeta = projectMeta;
                HasStandaloneWindow = status.TryGetValue("has_standalone_window", out var standalone)
                    ? (bool?)standalone == true
                    : (bool?)status["embed_mode"] == false;
                SingleInstance = (bool?)status["single_instance"] == true;
            }

            internal Process OpenProcess()
            {
                var current = ReadProjectMetadata(_workspace, _projectMeta);
                if (ReadPid(current) != Pid || ReadPort(current) != Port) return null;

                var process = OpenLiveProcess(Pid);
                if (process == null) return null;
                try
                {
                    if (!process.HasExited && process.StartTime == _startedAt) return process;
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                process.Dispose();
                return null;
            }

            internal void Remember()
            {
                _verifiedEndpoint = this;
                SessionState.SetInt(TauriUtils.SESSION_STATE_TAURI_PID_KEY, Pid);
                SessionState.SetInt(TauriUtils.SESSION_STATE_TAURI_PORT_KEY, Port);
                SessionState.SetString(TauriUtils.SESSION_STATE_TAURI_SINGLE_INSTANCE_KEY, SingleInstance ? "1" : "0");
            }
        }

        internal static int GetVerifiedPort()
        {
            var endpoint = _verifiedEndpoint;
            using (var process = endpoint?.OpenProcess())
                return process == null ? -1 : endpoint.Port;
        }

        internal static Task<Endpoint> ConnectAsync(string unityAccessToken, string unityUserId)
        {
            string workspace = TauriUtils.GetWorkspaceDirectory();
            string editorType = TauriUtils.GetEditorType();
            string projectMeta = Path.Combine(TauriUtils.GetLockDirForWorkspace(workspace) ?? workspace, ".codely.lock.meta.json");
            string globalMeta = TauriUtils.GetGlobalAppMetaPath();

            return Shared.JoinAsync(workspace, () => Shared.WaitForEndpointAsync(workspace, projectMeta, globalMeta,
                editorType, () => StartCowork(TauriUtils.GetCodelyRunnable(), workspace, editorType, unityAccessToken, unityUserId),
                TimeSpan.FromSeconds(30)));
        }

        internal Task<Endpoint> JoinAsync(string workspace, Func<Task<Endpoint>> connect)
        {
            lock (_pending)
            {
                if (_pending.TryGetValue(workspace, out var pending) && !pending.IsCompleted)
                    return pending;

                // Store the entire operation, including the wait for workspace registration.
                pending = Task.Run(connect);
                _pending[workspace] = pending;
                return pending;
            }
        }

        internal static async Task<Endpoint> ObserveAsync()
        {
            string workspace = TauriUtils.GetWorkspaceDirectory();
            string projectMeta = Path.Combine(TauriUtils.GetLockDirForWorkspace(workspace) ?? workspace, ".codely.lock.meta.json");
            return await Task.Run(() => Shared.ObserveAsync(workspace, projectMeta, TauriUtils.GetGlobalAppMetaPath()))
                .ConfigureAwait(false);
        }

        private async Task<Endpoint> ObserveAsync(string workspace, string projectMeta, string globalMeta)
        {
            using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
            {
                try
                {
                    while (true)
                    {
                        var endpoint = await ReadEndpointAsync(workspace, projectMeta, globalMeta, deadline.Token).ConfigureAwait(false);
                        if (endpoint != null) return endpoint;
                        await Task.Delay(100, deadline.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (deadline.IsCancellationRequested)
                {
                    return null;
                }
            }
        }

        internal async Task<Endpoint> WaitForEndpointAsync(string workspace, string projectMeta,
            string globalMeta, string editorType, Func<Process> start, TimeSpan timeout)
        {
            using (var deadline = new CancellationTokenSource(timeout))
            {
                var token = deadline.Token;
                Process child = null;
                int attachRequestedFor = 0;
                try
                {
                    while (true)
                    {
                        token.ThrowIfCancellationRequested();
                        var endpoint = await ReadEndpointAsync(workspace, projectMeta, globalMeta, token).ConfigureAwait(false);
                        if (endpoint != null) return endpoint;

                        // An existing project owner can still be between binding and registration.
                        var project = ReadProjectMetadata(workspace, projectMeta);
                        using (var owner = OpenMetadataProcess(project))
                        {
                            if (owner == null && (child == null || child.HasExited))
                            {
                                var app = ReadMetadata(globalMeta);
                                using (var running = OpenMetadataProcess(app))
                                {
                                    int port = ReadPort(app);
                                    if (running != null && port > 0 && (bool?)app["single_instance"] == true)
                                    {
                                        if (attachRequestedFor != running.Id &&
                                            await TryAttachAsync(workspace, editorType, port, token).ConfigureAwait(false))
                                            attachRequestedFor = running.Id;
                                    }
                                    else if (child == null)
                                    {
                                        child = start() ?? throw new InvalidOperationException("Cowork did not start.");
                                    }
                                }
                            }
                        }

                        await Task.Delay(100, token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw new TimeoutException("Cowork did not publish a registered endpoint for this project.");
                }
                finally
                {
                    child?.Dispose();
                }
            }
        }

        private static Process StartCowork(string executable, string workspace, string editorType,
            string unityAccessToken, string unityUserId)
        {
            if (string.IsNullOrEmpty(executable))
                throw new FileNotFoundException("Cowork executable not found.");

            return Process.Start(BuildStartInfo(executable, workspace, editorType, unityAccessToken, unityUserId));
        }

        internal static ProcessStartInfo BuildStartInfo(string executable, string workspace, string editorType,
            string unityAccessToken, string unityUserId)
        {
            string arguments = $"\"{workspace}\" --embed --editor-type \"{editorType}\"";
            if (!string.IsNullOrEmpty(unityAccessToken) && !string.IsNullOrEmpty(unityUserId))
                arguments += $" --unity-access-token \"{unityAccessToken}\" --unity-user-id \"{unityUserId}\"";

            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            TauriUtils.SanitizePkgEnvironment(startInfo);
            return startInfo;
        }

        private async Task<Endpoint> ReadEndpointAsync(string workspace, string projectMeta, string globalMeta, CancellationToken token)
        {
            var meta = ReadProjectMetadata(workspace, projectMeta);
            if (meta != null)
                return await ReadRegisteredEndpointAsync(workspace, workspace, projectMeta, meta, token).ConfigureAwait(false);

            // Cowork canonicalizes the workspace before hashing it. Discover the
            // canonical lock through the live app for projects opened via an alias.
            var app = ReadMetadata(globalMeta);
            int port = ReadPort(app);
            using (var process = OpenMetadataProcess(app))
            {
                if (process == null || port == 0) return null;
                var status = await GetWorkspaceStatusAsync(workspace, port, token).ConfigureAwait(false);
                if (status?["coreStatus"]?.Type != JTokenType.Object) return null;
                string canonicalWorkspace = (string)status["workspace_dir"];
                if (string.IsNullOrEmpty(canonicalWorkspace)) return null;
                string canonicalLockDir = TauriUtils.GetLockDirForWorkspace(canonicalWorkspace);
                if (canonicalLockDir == null) return null;
                string canonicalMeta = Path.Combine(canonicalLockDir, ".codely.lock.meta.json");
                var canonical = ReadProjectMetadata(canonicalWorkspace, canonicalMeta);
                if (ReadPid(canonical) != process.Id || ReadPort(canonical) != port) return null;
                return await ReadRegisteredEndpointAsync(workspace, canonicalWorkspace, canonicalMeta, canonical, token)
                    .ConfigureAwait(false);
            }
        }

        private async Task<Endpoint> ReadRegisteredEndpointAsync(string workspace, string ownerWorkspace,
            string projectMeta, JObject meta, CancellationToken token)
        {
            int port = ReadPort(meta);
            if (port == 0) return null;

            using (var process = OpenMetadataProcess(meta))
            {
                if (process == null) return null;
                var status = await GetWorkspaceStatusAsync(workspace, port, token).ConfigureAwait(false);

                // Status can return 200 and echo workspace_dir before the workspace is registered.
                if (status?["coreStatus"]?.Type != JTokenType.Object || !MatchesWorkspace(status, ownerWorkspace))
                    return null;

                var current = ReadProjectMetadata(ownerWorkspace, projectMeta);
                if (ReadPid(current) != process.Id || ReadPort(current) != port || process.HasExited)
                    return null;

                token.ThrowIfCancellationRequested();
                try { return new Endpoint(process, port, status, ownerWorkspace, projectMeta); }
                catch (InvalidOperationException) { return null; }
                catch (System.ComponentModel.Win32Exception) { return null; }
            }
        }

        private Task<JObject> GetWorkspaceStatusAsync(string workspace, int port, CancellationToken token) =>
            GetStatusAsync($"http://127.0.0.1:{port}/api/tauri/status?workspaceDir={Uri.EscapeDataString(workspace)}", token);

        private async Task<bool> TryAttachAsync(string workspace, string editorType, int port, CancellationToken token)
        {
            string origin = $"http://127.0.0.1:{port}";
            var status = await GetStatusAsync(origin + "/api/tauri/status", token).ConfigureAwait(false);
            if ((bool?)status?["single_instance"] != true) return false;

            string payload = new JObject { ["path"] = workspace, ["editorType"] = editorType }.ToString(Formatting.None);
            using (var request = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (var content = new StringContent(payload, Encoding.UTF8, "application/json"))
            {
                request.CancelAfter(TimeSpan.FromSeconds(3));
                try
                {
                    using (var response = await _http.PostAsync(origin + "/api/tauri/attach-embed-workspace",
                        content, request.Token).ConfigureAwait(false))
                        return response.IsSuccessStatusCode;
                }
                catch (HttpRequestException) { return false; }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { return false; }
            }
        }

        private async Task<JObject> GetStatusAsync(string url, CancellationToken token)
        {
            using (var request = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                request.CancelAfter(TimeSpan.FromSeconds(1));
                try
                {
                    using (var response = await _http.GetAsync(url, request.Token).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode) return null;
                        return JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    }
                }
                catch (HttpRequestException) { return null; }
                catch (JsonException) { return null; }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
            }
        }

        private static JObject ReadProjectMetadata(string workspace, string projectMeta)
        {
            var metadata = ReadMetadata(projectMeta) ?? ReadMetadata(Path.Combine(workspace, ".codely.lock.meta.json"));
            return MatchesWorkspace(metadata, workspace) ? metadata : null;
        }

        private static JObject ReadMetadata(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(path))))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    return JObject.Load(reader);
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (JsonException) { return null; }
        }

        private static int ReadPid(JObject meta) =>
            int.TryParse((string)meta?["pid"], out int pid) ? pid : 0;

        private static int ReadPort(JObject meta)
        {
            return int.TryParse((string)meta?["http_port"], out int port) && port > 0 && port <= ushort.MaxValue ? port : 0;
        }

        private static bool MatchesWorkspace(JObject metadata, string workspace)
        {
            string path = (string)metadata?["workspace_dir"];
            if (string.IsNullOrEmpty(path)) return false;
            return string.Equals(path.Replace('\\', '/').TrimEnd('/'), workspace.Replace('\\', '/').TrimEnd('/'),
                Environment.OSVersion.Platform == PlatformID.Win32NT ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }

        private static Process OpenMetadataProcess(JObject meta)
        {
            int pid = ReadPid(meta);
            if (pid <= 0) return null;

            var process = OpenLiveProcess(pid);
            if (process == null) return null;
            try
            {
                if (!process.HasExited && (!DateTimeOffset.TryParse((string)meta["created_at"], out var createdAt)
                    || process.StartTime.ToUniversalTime() <= createdAt.UtcDateTime))
                    return process;
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            process.Dispose();
            return null;
        }

        private static Process OpenLiveProcess(int pid)
        {
            try
            {
                var process = Process.GetProcessById(pid);
                if (!process.HasExited) return process;
                process.Dispose();
            }
            catch (ArgumentException) { }
            return null;
        }
    }
}
#endif
