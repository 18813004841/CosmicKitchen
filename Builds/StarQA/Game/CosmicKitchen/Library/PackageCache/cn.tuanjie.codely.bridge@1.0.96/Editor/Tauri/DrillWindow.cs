#if UNITY_EDITOR_OSX || UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.InternalBridge;
using UnityEditor;
using UnityEngine;
using UnityTcp.Editor.Helpers;
namespace Cn.Tuanjie.Codely.Editor
{
    /// <summary>
    /// Walkthrough window that opens the Tauri server at the / route.
    /// Manages the Tauri process independently via SessionState; when CodelyWindow is
    /// already running it will naturally reuse the same process through the shared
    /// SESSION_STATE_TAURI_PORT_KEY / SESSION_STATE_TAURI_PID_KEY values.
    /// </summary>
    public class DrillWindow : EditorWindow
    {
        #region Constants

        private const string DRILL_ROUTE = "/?route=/drill";

        /// <summary>
        /// SessionState key tracking whether the auto-open-on-load check has already run
        /// this editor session. Without this guard every domain reload (script recompile)
        /// would re-pop the walkthrough window for users who haven't completed it yet.
        /// </summary>
        private const string SESSION_STATE_DRILL_AUTO_OPENED_KEY = "Codely_DrillAutoOpened";

        #endregion

        #region Auto-Open On Load

        /// <summary>
        /// On editor load (startup / domain reload), open the walkthrough once per editor
        /// session if <c>~/.codely/data.json</c> reports <c>drillCompleted: false</c>.
        /// Skipped when the cowork runnable is missing, when a CodelyWindow or DrillWindow
        /// is already open, or when this session has already attempted the auto-open.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void AutoOpenOnLoadIfDrillIncomplete()
        {
            // Never auto-pop the walkthrough during unattended editor runs (batch mode / -nographics
            // CI / QA automation). Opening the window there triggers a native 'SUCCEEDED(hr)'
            // assertion that flips otherwise-passing test runs to FAIL.
            if (TauriUtils.IsAutomatedEditorRun())
                return;

            if (SessionState.GetBool(SESSION_STATE_DRILL_AUTO_OPENED_KEY, false))
                return;
            // Defer until the editor's first idle tick so EditorWindow operations are safe.
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(SESSION_STATE_DRILL_AUTO_OPENED_KEY, false))
                    return;
                SessionState.SetBool(SESSION_STATE_DRILL_AUTO_OPENED_KEY, true);
                if (string.IsNullOrEmpty(TauriUtils.GetCodelyRunnable()))
                    return;

                if (HasOpenInstances<DrillWindow>())
                    return;

                if (TauriUtils.IsDrillCompleted())
                    return;

                OpenWalkThrough();
            };
        }

        #endregion

        #region Fields

        private Process _tauriProcess;
        private Task<TauriConnection.Endpoint> _pendingConnection;
        private int _previousCoworkPid;
        private int _previousCoworkPort;
        private int     _tauriServerPort = -1;
        private bool    _serverReady     = false;
        private bool    _isWindowVisible = true;
        private IntPtr  _lastWindowParentHandle = IntPtr.Zero;

        private string _ipcOwnerId;
        private bool _ipcAcquired;
        private bool _ipcEventsSubscribed;

        [SerializeField] private bool _eventTrackedOnEnable = false;
        private bool _windowClosedEventSent;
        private bool _drillCompletionHandled;

#if UNITY_EDITOR_WIN
        private WebView2Host _webView2Host;
        [SerializeField] private long _serializedWebView2Handle;
        private IntPtr _currentGUIViewHWND  = IntPtr.Zero;
        private bool   _webView2Initializing = false;
        private bool   _webView2Initialized  = false;
        private int    _lastTopInsetPx       = -1;
        private int    _cachedTopInsetPx     = -1;
#endif

#if UNITY_EDITOR_OSX
        private MacOSWebViewBridge _webViewBridge;
        private Vector2 _lastWindowSize;
        private bool    _webViewInitialized = false;
        [SerializeField] private long _serializedWebViewHandle      = 0;
        [SerializeField] private bool _serializedWebViewInitialized = false;
#endif

        #endregion

        #region Menu Command
        [MenuItem("AI/Open Walkthrough", priority = 997)]
        public static void OpenWalkThrough()
        {
            // Guard the actual window-creation call site: under batch mode / -nographics automation,
            // GetWindow forces native window + graphics-surface creation that fails with a
            // 'SUCCEEDED(hr)' native assertion. Stay closed regardless of which caller reached here.
            if (TauriUtils.IsAutomatedEditorRun())
                return;

            // Without the cowork runnable the DrillWindow WebView has nothing to
            // load and would sit forever on "Loading WalkThrough...". Fall back to
            // CodelyWindow, which surfaces the install/setup UI instead.
            if (string.IsNullOrEmpty(TauriUtils.GetCodelyRunnable()))
            {
                CodelyWindow.ShowWindow();
                return;
            }

            var window = GetWindow<DrillWindow>("Tuanjie AI WalkThrough", true);
            window.minSize = new Vector2(1200, 800);
            window.ApplyTitleIcon();
            window.Show();
        }

        #endregion

        #region EditorWindow Lifecycle

        private static Texture2D LoadIcon(string fileName) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(TauriUtils.TAURI_ICONS_BASE_PATH + fileName);

        private void ApplyTitleIcon()
        {
            // Unity title bar uses fixed icon size; use theme-specific asset for visibility.
            var icon = EditorGUIUtility.isProSkin
                ? LoadIcon("title_icon.png")
                : LoadIcon("title_icon_light_theme.png");

            if (icon == null)
                return;

            titleContent = new GUIContent(" Tuanjie AI WalkThrough", icon);
        }

        private void OnEnable()
        {
            if (TauriUtils.IsAutomatedEditorRun()) return;

            _serverReady = false;
            _tauriServerPort = -1;
            if (!_eventTrackedOnEnable)
            {
                _eventTrackedOnEnable = true;
                CodelyEventTracker.Track(CodelyEventTracker.WelcomeWindowShown);
            }

            ApplyTitleIcon();
            _lastWindowParentHandle = GetEditorWindowHandle();

            AcquireIpcClient();
            ConnectTauri(startIfMissing: true);

#if UNITY_EDITOR_OSX
            if (_webViewBridge == null)
            {
                _webViewBridge     = new MacOSWebViewBridge();
                _webViewInitialized = false;
            }

            if (_serializedWebViewInitialized && _serializedWebViewHandle != 0)
            {
                var savedHandle = new IntPtr(_serializedWebViewHandle);
                try
                {
                    if (_webViewBridge.RestoreFromHandle(savedHandle))
                    {
                        _webViewInitialized        = true;
                        _serializedWebViewHandle      = 0;
                        _serializedWebViewInitialized = false;
                        _webViewBridge.SetHidden(true);
                        UpdateWebViewFrame();
                    }
                    else
                    {
                        _serializedWebViewHandle      = 0;
                        _serializedWebViewInitialized = false;
                    }
                }
                catch (Exception ex)
                {
                    CodelyLogger.LogError($"DrillWindow: Exception restoring WebView: {ex.Message}");
                    _serializedWebViewHandle      = 0;
                    _serializedWebViewInitialized = false;
                }
            }
            else if (_webViewBridge.IsInitialized)
            {
                _webViewInitialized = true;
                _webViewBridge.SetHidden(true);
                UpdateWebViewFrame();
            }

            if (_serverReady && !_webViewInitialized)
            {
                InitializeWebView();
            }
#else
            bool webView2Restored = false;
            if (_serializedWebView2Handle != 0)
            {
                IntPtr savedHandle = new IntPtr(_serializedWebView2Handle);
                try
                {
                    var host = new WebView2Host();
                    AttachWebView2Callbacks(host);
                    if (host.RestoreFromHandle(savedHandle))
                    {
                        _webView2Host = host;
                        _webView2Initialized = true;
                        _currentGUIViewHWND = NativeWindowHelper.GetHWND(this);
                        host.SetVisible(false);
                        webView2Restored = true;
                        CodelyLogger.Log($"[DrillWindow] WebView2 restored after Domain Reload, handle=0x{savedHandle:X}");
                    }
                }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"DrillWindow: Failed to restore WebView2: {ex.Message}");
                    if (NativeBrowserAPI.NB_IsHandleValid(savedHandle))
                        NativeBrowserAPI.NB_Destroy(savedHandle);
                }
                finally
                {
                    _serializedWebView2Handle = 0;
                }
            }

            if (!webView2Restored)
            {
                _webView2Initialized = false;
                _currentGUIViewHWND = IntPtr.Zero;
                if (_serverReady) TryInitializeWebView2();
            }
#endif

            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            _pendingConnection = null;
            EditorApplication.update -= OnEditorUpdate;

            // Must fire before ReleaseIpcClient: OnDisable runs before OnDestroy and
            // tears down the IPC client when DrillWindow is the last owner.
            TryNotifyWindowClosed();

            ReleaseIpcClient();

#if UNITY_EDITOR_WIN
            var host = _webView2Host;
            if (host != null && host.IsReady)
            {
                host.SetVisible(false);
                host.SuspendCallbacks();
                _serializedWebView2Handle = host.Handle.ToInt64();
                CodelyLogger.Log($"[DrillWindow] WebView2 suspended for Domain Reload, handle=0x{host.Handle:X}");
                _webView2Host = null;
                _webView2Initialized = false;
            }
#endif

#if UNITY_EDITOR_OSX
            if (_webViewBridge != null && _webViewBridge.IsInitialized)
            {
                try
                {
                    IntPtr handle = _webViewBridge.Handle;
                    if (handle != IntPtr.Zero)
                    {
                        _serializedWebViewHandle      = handle.ToInt64();
                        _serializedWebViewInitialized = true;
                    }
                }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"DrillWindow: Failed to serialize WebView handle: {ex.Message}");
                }
            }
#endif
        }

        private void OnDestroy()
        {
            TryNotifyWindowClosed();
            ReleaseIpcClient();

#if UNITY_EDITOR_WIN
            DisposeWebView2Host();
#endif

#if UNITY_EDITOR_OSX
            _serializedWebViewHandle      = 0;
            _serializedWebViewInitialized = false;

            var webViewToDestroy = _webViewBridge;
            _webViewBridge = null;

            if (webViewToDestroy != null && webViewToDestroy.IsInitialized)
            {
                EditorApplication.delayCall += () =>
                {
                    try { webViewToDestroy.Destroy(); }
                    catch (Exception ex)
                    {
                        CodelyLogger.LogWarning($"DrillWindow: Error destroying WebView: {ex.Message}");
                    }
                };
            }
#endif

            // DrillWindow does not kill the Tauri process on close; CodelyWindow owns process lifecycle.
            _tauriProcess?.Dispose();
            _tauriProcess    = null;
            _tauriServerPort = -1;

            CodelyLogger.Log("DrillWindow: OnDestroy called");
        }

        internal void PrepareForPackageRemovalOrUpgrade()
        {
            ReleaseIpcClient();

#if UNITY_EDITOR_WIN
            DisposeWebView2Host();
#endif

#if UNITY_EDITOR_OSX
            if (_webViewBridge != null && _webViewBridge.IsInitialized)
            {
                _webViewBridge.Destroy();
            }
            _webViewBridge = null;
            _webViewInitialized = false;
            _serializedWebViewHandle = 0;
            _serializedWebViewInitialized = false;
#endif
        }

        private void OnGUI()
        {
            // Layout stays active when Unity throttles editor update callbacks in the background.
            if (Event.current.type == EventType.Layout)
                ApplyCompletedConnection();

#if UNITY_EDITOR_OSX
            var webViewRect = GUILayoutUtility.GetRect(
                GUIContent.none, GUIStyle.none,
                GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            if (_webViewBridge == null || !_webViewBridge.IsInitialized)
            {
                GUI.Box(webViewRect, "Loading WalkThrough...");
            }
#else
            var embedRect = GUILayoutUtility.GetRect(
                GUIContent.none, GUIStyle.none,
                GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            Vector2 contentOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            int insetPx = Mathf.Max(0, Mathf.RoundToInt(
                (contentOrigin.y - position.y) * EditorGUIUtility.pixelsPerPoint));
            _cachedTopInsetPx = insetPx;

            if (CodelyIpcClient.ConsumePendingDrillCompleted())
            {
                CompleteDrillFromOnGUI();
                return;
            }

            if (!_webView2Initialized)
            {
                GUI.Box(embedRect, "Loading WalkThrough...");

                if (Event.current.type == EventType.Layout && !_webView2Initializing && _serverReady)
                {
                    TryInitializeWebView2();
                }
            }

            if (_webView2Host != null && _webView2Host.IsReady)
            {
                if (insetPx != _lastTopInsetPx)
                {
                    _lastTopInsetPx = insetPx;
                    _webView2Host.SetTopInset(insetPx);
                }
            }
#endif
        }

        private void OnEditorUpdate()
        {
            ApplyCompletedConnection();
#if UNITY_EDITOR_OSX || UNITY_EDITOR_WIN
            // Flush pending metrics as soon as the HTTP port becomes available.
            if (_tauriServerPort > 0)
            {
                CodelyEventTracker.FlushPending(_tauriServerPort);
            }
#endif
#if UNITY_EDITOR_OSX
            if (_webViewBridge == null)
            {
                _webViewBridge      = new MacOSWebViewBridge();
                _webViewInitialized = false;
            }

            // Skip update when window is not visible on any platform.
            if (!_isWindowVisible) return;

            if (!_webViewInitialized)
            {
                InitializeWebView();
            }
            else if (_webViewBridge.IsInitialized)
            {
                IntPtr currentHandle = GetEditorWindowHandle();
                if (currentHandle != _lastWindowParentHandle && currentHandle != IntPtr.Zero)
                {
                    _lastWindowParentHandle = currentHandle;
                    UpdateWebViewFrame();
                }

                Vector2 currentSize = new Vector2(position.width, position.height);
                if (currentSize != _lastWindowSize)
                {
                    _lastWindowSize = currentSize;
                    UpdateWebViewFrame();
                }
            }
#else
            if (!_isWindowVisible) return;

            if (!_webView2Initialized)
            {
                try
                {
                    IntPtr currentHWND = NativeWindowHelper.GetHWND(this);
                    if (currentHWND != IntPtr.Zero && currentHWND != _currentGUIViewHWND)
                    {
                        _currentGUIViewHWND = currentHWND;

                        if (_webView2Host != null)
                        {
                            _webView2Host.Dispose();
                            _webView2Host        = null;
                            _webView2Initialized = false;
                        }

                        if (_serverReady)
                        {
                            TryInitializeWebView2();
                        }
                    }
                }
                catch (Exception ex)
                {
                    CodelyLogger.LogWarning($"DrillWindow: OnEditorUpdate GetHWND failed: {ex.Message}");
                }
            }
#endif
        }

        protected virtual void OnBecameInvisible()
        {
            _isWindowVisible = false;
#if UNITY_EDITOR_OSX
            _webViewBridge?.SetHidden(true);
#else
            _webView2Host?.SetVisible(false);
#endif
        }

        protected virtual void OnBecameVisible()
        {
            _isWindowVisible = true;
#if UNITY_EDITOR_OSX
            if (_webViewBridge != null && _webViewBridge.IsInitialized)
            {
                _webViewBridge.SetHidden(!_serverReady);
                UpdateWebViewFrame();
            }
#else
            if (_webView2Host != null && _webView2Host.IsReady)
            {
                _webView2Host.SetVisible(_serverReady);
            }
            else if (!_webView2Initialized && _serverReady)
            {
                TryInitializeWebView2();
            }
#endif
        }

        protected virtual void OnBeforeRemovedAsTab()
        {
#if UNITY_EDITOR_WIN
            DisposeWebView2Host();
#endif
        }

        #endregion

        #region IPC

        private void AcquireIpcClient()
        {
            if (!_ipcAcquired)
            {
                if (_ipcOwnerId == null) _ipcOwnerId = $"DrillWindow:{this.GetStableInstanceId()}";
                CodelyIpcManager.Acquire(_ipcOwnerId);
                _ipcAcquired = true;
            }

            if (_ipcEventsSubscribed)
            {
                return;
            }

            CodelyIpcManager.OnServerReady += OnTauriServerReady;
            CodelyIpcManager.OnDrillCompleted += OnDrillCompleted;
            _ipcEventsSubscribed = true;
        }

        private void ReleaseIpcClient()
        {
            if (_ipcEventsSubscribed)
            {
                CodelyIpcManager.OnServerReady -= OnTauriServerReady;
                CodelyIpcManager.OnDrillCompleted -= OnDrillCompleted;
                _ipcEventsSubscribed = false;
            }

            if (_ipcAcquired && !string.IsNullOrEmpty(_ipcOwnerId))
            {
                CodelyIpcManager.Release(_ipcOwnerId);
                _ipcAcquired = false;
            }
        }

        private void OnTauriServerReady(string url)
        {
            if (_serverReady)
                ConnectTauri(startIfMissing: false);
        }

        private void OnDrillCompleted()
        {
            CodelyIpcClient.ConsumePendingDrillCompleted();
            if (!BeginDrillCompletion())
                return;

            EditorApplication.delayCall += CompleteDrillTransition;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private bool BeginDrillCompletion()
        {
            if (_drillCompletionHandled)
                return false;

            _drillCompletionHandled = true;
            CodelyEventTracker.Track(CodelyEventTracker.WelcomeButtonClick, "drillCompleted", _tauriServerPort);
            CodelyLogger.Log("DrillWindow: Drill completed, switching to Codely layout and opening CodelyWindow");
            return true;
        }

        private void CompleteDrillFromOnGUI()
        {
            if (!BeginDrillCompletion())
                return;

            Close();
            EditorApplication.delayCall += OpenCodelyAfterDrill;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void CompleteDrillTransition()
        {
            Close();
            OpenCodelyAfterDrill();
        }

        private static void OpenCodelyAfterDrill()
        {
            CodelyLayoutInstaller.ApplyCodelyLayout();
            CodelyWindow.ShowWindow();
        }

        #endregion

        #region Walkthrough lifecycle metrics

        private void TryNotifyWindowClosed()
        {
            CodelyEventTracker.TryTrackClose(
                CodelyEventTracker.WelcomeWindowClosed,
                _tauriServerPort,
                ref _windowClosedEventSent);
        }

        #endregion

        #region Tauri Process Management

        private void ConnectTauri(bool startIfMissing)
        {
            if (_pendingConnection != null) return;

            _previousCoworkPid = _tauriProcess == null
                ? SessionState.GetInt(TauriUtils.SESSION_STATE_TAURI_PID_KEY, -1)
                : _tauriProcess.Id;
            _previousCoworkPort = _tauriServerPort > 0
                ? _tauriServerPort : SessionState.GetInt(TauriUtils.SESSION_STATE_TAURI_PORT_KEY, -1);
            _pendingConnection = startIfMissing
                ? TauriConnection.ConnectAsync(UnityConnectSession.GetAccessToken(), UnityConnectSession.GetUserId())
                : TauriConnection.ObserveAsync();
        }

        private void ApplyCompletedConnection()
        {
            var pending = _pendingConnection;
            if (pending == null || !pending.IsCompleted) return;
            _pendingConnection = null;

            try
            {
                var endpoint = pending.GetAwaiter().GetResult();
                if (endpoint == null) return;

                var process = endpoint.OpenProcess();
                if (process == null)
                {
                    ConnectTauri(startIfMissing: false);
                    return;
                }

                bool changed = _previousCoworkPid != endpoint.Pid || _previousCoworkPort != endpoint.Port;
                _tauriProcess?.Dispose();
                _tauriProcess = process;
                _tauriServerPort = endpoint.Port;
                _serverReady = true;
                endpoint.Remember();
                CodelyEventTracker.FlushPending(_tauriServerPort);

#if UNITY_EDITOR_WIN
                if (_webView2Initialized && _webView2Host != null)
                {
                    if (changed) _webView2Host.Navigate(GetWebViewUrl());
                    _webView2Host.SetVisible(_isWindowVisible);
                }
                else if (!_webView2Initialized)
                    TryInitializeWebView2();
#elif UNITY_EDITOR_OSX
                if (!_webViewInitialized)
                    InitializeWebView();
                else if (_webViewBridge != null && _webViewBridge.IsInitialized)
                {
                    if (changed || !_webViewBridge.HasValidContent())
                        _webViewBridge.LoadURL(GetWebViewUrl());
                    _webViewBridge.SetHidden(!_isWindowVisible);
                }
#endif
                Repaint();
            }
            catch (Exception ex)
            {
                CodelyLogger.LogError($"DrillWindow: Failed to connect to Cowork: {ex.Message}");
            }
        }

        #endregion

        #region WebView URL

        private string GetWebViewUrl()
        {
            // Include workspaceDir + mode=embedded so the Tauri server injects
            // window.__CODELY_WORKSPACE_DIR__ and the shell can route this
            // Editor-embedded WebView's invokes (drill/getProgress,
            // drill/updateProgress, drill/drillCompleted, …) to the correct
            // workspace — this WebView has no Tauri window label. Without
            // workspaceDir the backend rejects every invoke with "Missing
            // workspace routing info", so drill/drillCompleted never reaches its
            // handler and Unity never receives the drillCompleted IPC.
            // Walkthrough open/close metrics are sent via CodelyEventTracker in
            // DrillWindow.cs, not the WebView.
            // DRILL_ROUTE already carries a leading "?", so append with "&".
            string workspaceDir = TauriUtils.GetWorkspaceDirectory();
            string encodedDir    = Uri.EscapeDataString(workspaceDir ?? string.Empty);
            string themeMode     = EditorGUIUtility.isProSkin ? "dark" : "light";
            return $"http://127.0.0.1:{_tauriServerPort}{DRILL_ROUTE}&workspaceDir={encodedDir}&theme={themeMode}&mode=embedded";
        }

        #endregion

        #region WebView2 (Windows)

#if UNITY_EDITOR_WIN
        internal void SuspendWebView2Callbacks() => _webView2Host?.SuspendCallbacks();

        private void AttachWebView2Callbacks(WebView2Host host)
        {
            host.OnParentDestroyed += () =>
            {
                var destroyedHost    = _webView2Host;
                _webView2Host        = null;
                _webView2Initialized = false;
                _currentGUIViewHWND  = IntPtr.Zero;
                _lastTopInsetPx      = -1;
                EditorApplication.delayCall += () =>
                {
                    destroyedHost?.Dispose();
                    TryInitializeWebView2();
                };
            };
        }

        private void TryInitializeWebView2()
        {
            // Unity can call OnBecameVisible before OnEnable restores the saved handle.
            if (_serializedWebView2Handle != 0) return;
            if (_webView2Initializing || _webView2Initialized) return;
            if (_cachedTopInsetPx < 0)
            {
                Repaint();
                return;
            }
            _webView2Initializing = true;

            CodelyLogger.Log("[DrillWindow] TryInitializeWebView2: started");

            try
            {
                if (_tauriServerPort <= 0)
                {
                    CodelyLogger.LogWarning("[DrillWindow] TryInitializeWebView2: skipped — port not available");
                    return;
                }

                // 单次尝试：Sleep 阻塞主线程在失焦场景下毫无收益。GUIView HWND 不可用时退出，
                // OnGUI backstop / OnEditorUpdate 会在下一次 paint / tick 自动重试。
                IntPtr hwnd = NativeWindowHelper.GetHWND(this);

                if (hwnd == IntPtr.Zero)
                {
                    CodelyLogger.LogWarning("[DrillWindow] TryInitializeWebView2: GUIView HWND not yet available, will retry from OnGUI/OnEditorUpdate");
                    return;
                }

                _currentGUIViewHWND = hwnd;

                var host = new WebView2Host();
                AttachWebView2Callbacks(host);

                string url = GetWebViewUrl();
                // Separate profile folder from the Codely panel: this window loads the
                // same SPA on the same origin, and a shared browser profile would let
                // two live persisted Redux stores clobber the same localStorage key.
                host.Init(hwnd, url, WebView2Host.DrillProfileFolder);

                _webView2Host        = host;
                _webView2Initialized = true;
                if (_cachedTopInsetPx >= 0)
                {
                    _webView2Host.SetTopInset(_cachedTopInsetPx);
                    _lastTopInsetPx = _cachedTopInsetPx;
                }
                _webView2Host.SetVisible(_isWindowVisible);
                CodelyLogger.Log($"[DrillWindow] WebView2 initialized at {url} (HWND: 0x{hwnd:X})");
                Repaint();
            }
            catch (Exception ex)
            {
                CodelyLogger.LogError($"[DrillWindow] TryInitializeWebView2 exception: {ex.GetType().Name}: {ex.Message}");
            }
            finally
            {
                _webView2Initializing = false;
            }
        }

        private void DisposeWebView2Host()
        {
            if (_serializedWebView2Handle != 0)
            {
                NativeBrowserAPI.NB_Destroy(new IntPtr(_serializedWebView2Handle));
                _serializedWebView2Handle = 0;
            }
            if (_webView2Host != null)
            {
                try { _webView2Host.Dispose(); }
                catch (Exception ex) { CodelyLogger.LogWarning($"DrillWindow: Error disposing WebView2Host: {ex.Message}"); }
                _webView2Host = null;
            }
            _webView2Initialized = false;
            _currentGUIViewHWND  = IntPtr.Zero;
            _lastTopInsetPx      = -1;
        }

        /// <summary>
        /// Editor 退出时由 CodelyWindow.OnEditorQuitting 调用：清空 native handle 引用，
        /// 不再调用 NB_Destroy（NB_ShutdownAll 已同步关闭 native 端）。
        /// </summary>
        internal void ClearWebView2OnQuit()
        {
            _webView2Host        = null;
            _serializedWebView2Handle = 0;
            _webView2Initialized = false;
            _currentGUIViewHWND  = IntPtr.Zero;
            _lastTopInsetPx      = -1;
        }
#endif

        #endregion

        #region WKWebView (macOS)

#if UNITY_EDITOR_OSX
        private void InitializeWebView()
        {
            if (_webViewBridge == null || _webViewInitialized) return;

            IntPtr guiViewHandle = GetEditorWindowHandle();
            if (guiViewHandle == IntPtr.Zero || _tauriServerPort <= 0) return;

            string url = GetWebViewUrl();
            if (_webViewBridge.Create(guiViewHandle, url, 0, 0, position.width, position.height))
            {
                _lastWindowSize               = new Vector2(position.width, position.height);
                _webViewInitialized           = true;
                _serializedWebViewHandle      = _webViewBridge.Handle.ToInt64();
                _serializedWebViewInitialized = true;
                CodelyLogger.Log($"DrillWindow: WKWebView initialized at {url}");
                Repaint();
            }
            else
            {
                CodelyLogger.LogError("DrillWindow: Failed to initialize WKWebView");
            }
        }

        private void UpdateWebViewFrame()
        {
            if (_webViewBridge == null || !_webViewBridge.IsInitialized) return;

            IntPtr guiViewHandle = GetEditorWindowHandle();
            if (guiViewHandle == IntPtr.Zero) return;

            _webViewBridge.UpdateParentAndFrame(guiViewHandle, 0, 0, position.width, position.height);
        }
#endif

        #endregion

        #region Utilities

        private IntPtr GetEditorWindowHandle()
        {
            return EditorWindowNativeHandleHelper.GetGUIViewHandle(this);
        }

        /// <summary>
        /// Thin wrapper kept for binary compatibility: <see cref="CodelyWindow"/> references this as
        /// <c>DrillWindow.GetCodelyCliRunnable()</c>. The implementation lives in <see cref="TauriUtils"/>.
        /// </summary>
        internal static string GetCodelyCliRunnable() => TauriUtils.GetCodelyCliRunnable();

        #endregion
    }
}
#endif
