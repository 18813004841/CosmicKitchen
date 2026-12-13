#include "BrowserInstance.h"
#include <wrl/event.h>        // Microsoft::WRL::Callback
#include <shlwapi.h>
#include <stdarg.h>
#include <stdio.h>

// ── 静态成员定义 ──────────────────────────────────────────────────────────────
std::mutex                                  BrowserInstance::s_mapMutex;
std::unordered_map<HWND, BrowserInstance*> BrowserInstance::s_hwndMap;

std::unordered_set<BrowserInstance*>       BrowserInstance::s_liveInstances;
std::mutex                                  BrowserInstance::s_liveSetMutex;

// ── Park 结果诊断（thread-local）─────────────────────────────────────────────
// 按调用线程隔离：NB_Park 的调用方（Unity 主线程）在紧随其后经 NB_ParkResult
// 读取。STA 工作内部产生的原因经 shared wstring 带回调用线程后再写入这里。
namespace
{
thread_local wchar_t t_parkReason[128] = L"none";
}

void SetParkResult(const wchar_t* fmt, ...)
{
    va_list args;
    va_start(args, fmt);
    _vsnwprintf_s(t_parkReason, _TRUNCATE, fmt, args);
    va_end(args);
}

const wchar_t* GetParkResult() { return t_parkReason; }


// ── WinEvent 回调（WINEVENT_INCONTEXT → 在 Unity 主线程同步调用）────────────
void CALLBACK BrowserInstance::WinEventProc(
    HWINEVENTHOOK /*hook*/, DWORD /*event*/,
    HWND hwnd, LONG objId, LONG childId,
    DWORD /*idEventThread*/, DWORD /*dwmsEventTime*/)
{
    if (objId != 0 /*OBJID_WINDOW*/ || childId != 0 /*CHILDID_SELF*/) return;

    BrowserInstance* inst = nullptr;
    {
        std::lock_guard<std::mutex> lk(s_mapMutex);
        auto it = s_hwndMap.find(hwnd);
        if (it == s_hwndMap.end()) return;
        inst = it->second;
    }
    if (!inst || inst->m_shutdown.load()) return;

    RECT rc = {};
    if (!GetClientRect(hwnd, &rc)) return;
    inst->PostResizeBounds(rc.right, rc.bottom);
}

// ── Constructor / Destructor ──────────────────────────────────────────────────

BrowserInstance::BrowserInstance(HWND parentHwnd,
                                 std::wstring userDataFolder,
                                 std::wstring initialUrl,
                                 NB_Callbacks callbacks)
    : m_parentHwnd(parentHwnd)
    , m_userDataFolder(std::move(userDataFolder))
    , m_initialUrl(std::move(initialUrl))
    , m_callbacks(callbacks)
{
    {
        std::lock_guard<std::mutex> lk(s_liveSetMutex);
        s_liveInstances.insert(this);
    }

    m_staThread = std::make_unique<STAThread>(L"NativeBrowser-STA");

    m_wndProcHook = std::make_unique<WndProcHook>(
        parentHwnd,
        [this](int w, int h) { PostResizeBounds(w, h); },
        [this] { FireParentDestroyed(); }
    );

    m_staThread->Post([this] { InitOnSTAThread(); });
}

// Test-only constructor: real STA thread and subclass hook, no WebView2 init.
BrowserInstance::BrowserInstance(HWND parentHwnd)
    : m_parentHwnd(parentHwnd)
{
    {
        std::lock_guard<std::mutex> lk(s_liveSetMutex);
        s_liveInstances.insert(this);
    }

    m_staThread = std::make_unique<STAThread>(L"NativeBrowser-STA-Test");
    m_wndProcHook = std::make_unique<WndProcHook>(
        parentHwnd,
        [this](int w, int h) { PostResizeBounds(w, h); },
        [this] { FireParentDestroyed(); });
}

BrowserInstance::~BrowserInstance()
{
    // Fence first: a Park/Attach task that is already inside the critical
    // section finishes before we proceed; one that arrives later sees alive
    // == false and never dereferences this instance.
    {
        std::lock_guard<std::mutex> lk(m_workGate->m);
        m_workGate->alive = false;
    }

    {
        std::lock_guard<std::mutex> lk(s_liveSetMutex);
        s_liveInstances.erase(this);
    }

    // 析构时确保两阶段都完成。生产释放方 NB_Destroy 已观察到 STA 线程退出后
    // 才 delete（超时未退出则放弃 delete、任其泄漏），走到这里时两阶段均幂等；
    // 直连 C++ delete 的调用方（测试）由此处的有界等待兜底——析构无法自我泄漏。
    PrepareShutdown();
    FinalizeShutdown();
}

// ── 两阶段关闭 ────────────────────────────────────────────────────────────────

bool BrowserInstance::PrepareShutdown()
{
    // m_shutdown 保证幂等：只有第一次调用执行实际逻辑
    if (m_shutdown.exchange(true)) return false;

    // 1. 从全局映射删除 → WinEvent/WM_SIZE 回调立即找不到此实例（线程安全）
    {
        std::lock_guard<std::mutex> lk(s_mapMutex);
        s_hwndMap.erase(m_parentHwnd);
    }

    // 2. 卸载 WndProcHook（调用 RemoveWindowSubclass，必须在 Unity 主线程）
    m_wndProcHook.reset();

    // WinEvent 的 UnhookWinEvent 需在 STA 线程（与 SetWinEventHook 同线程），
    // 留给 FinalizeShutdown 通过 STA Post 完成。

    return true;
}

void BrowserInstance::PostFinalizeShutdown()
{
    // m_finalized 保证幂等
    if (m_finalized.exchange(true)) return;

    // 确保 PrepareShutdown 已完成（若直接调用 FinalizeShutdown 而未先 Prepare）
    PrepareShutdown();

    // 捕获 WinEvent hook 供 STA 线程卸载（原子交换，避免与 RegisterWinEventHook 竞争）
    HWINEVENTHOOK hook = m_winEventHook.exchange(nullptr);

    // 向 STA 线程投递：卸载 WinEvent hook + 关闭 WebView2 COM 对象
    m_staThread->Post([this, hook] {
        if (hook) UnhookWinEvent(hook);   // 与 SetWinEventHook 同线程（STA）

        ReleaseChildFrames();
        if (m_webview)
        {
            m_webview->remove_NavigationStarting(m_navigationToken);
            m_webview->remove_DocumentTitleChanged(m_titleToken);
            m_webview->remove_WebMessageReceived(m_messageToken);
            m_webview->remove_NavigationCompleted(m_loadToken);
        }
        if (m_controller) m_controller->Close();
        m_webview.Reset();
        m_controller.Reset();
        m_env.Reset();
    });

    // 投递 WM_QUIT，让 STA 线程在处理完上述 close 工作后退出。
    // 不在此函数内等待——由调用方负责（NB_ShutdownAll 用 pumped wait 避免死锁）。
    m_staThread->RequestQuit();
}

HANDLE BrowserInstance::GetStaThreadHandle() const
{
    return m_staThread ? m_staThread->ThreadHandle() : nullptr;
}

bool BrowserInstance::FinalizeShutdown(DWORD timeoutMs)
{
    PostFinalizeShutdown();   // 幂等
    if (!m_staThread)
        return true;
    // RequestQuit 已发；这里只是 WaitForSingleObject。返回值 = 线程是否退出
    //（= 队列是否确定性排空），NB_Destroy 据此决定能否安全 delete。
    return m_staThread->Shutdown(timeoutMs);
}

// ── 跨 Domain Reload 恢复 ─────────────────────────────────────────────────────

bool BrowserInstance::IsLive(void* handle)
{
    if (!handle) return false;
    std::lock_guard<std::mutex> lk(s_liveSetMutex);
    return s_liveInstances.count(static_cast<BrowserInstance*>(handle)) > 0;
}

void BrowserInstance::SetCallbacks(const NB_Callbacks& callbacks)
{
    m_callbacks.Set(callbacks);
}

// ── Park / Attach（跨 Maximize/Unmaximize 保活）────────────────────────────

// Generous upper bound for the synchronous Park/Attach round-trip to the STA
// thread. Both normally complete in single-digit milliseconds; the timeout only
// exists so a wedged STA thread degrades to the legacy destroy/recreate path
// instead of hanging the editor's window teardown.
static constexpr DWORD kParkAttachSyncTimeoutMs = 3000;

bool BrowserInstance::Park()
{
    // Guards: instance must be alive, fully initialized and still attached to
    // a parent. A timed-out/never-initialized instance cannot be parked — the
    // caller falls back to NB_Destroy (legacy reload behavior). Each refusal
    // records its reason so the host log can tell the branches apart.
    if (m_shutdown.load()) { SetParkResult(L"shutdown"); return false; }
    if (!m_ready.load())   { SetParkResult(L"not-ready"); return false; }
    if (m_parked.load())   { SetParkResult(L"already-parked"); return false; }
    if (!m_parentHwnd)     { SetParkResult(L"no-parent"); return false; }

    const HWND parent = m_parentHwnd;

    // 1. Main-thread bookkeeping: drop the dying parent from the WinEvent map
    //    and uninstall the subclass hook while still on the parent's thread
    //    (RemoveWindowSubclass is thread-affine — hence the main-thread rule).
    {
        std::lock_guard<std::mutex> lk(s_mapMutex);
        s_hwndMap.erase(parent);
    }
    m_wndProcHook.reset();

    // 2. Synchronous STA work. This MUST complete before the caller returns:
    //    the WebView2 child window dies with its parent HWND, so leaving the
    //    re-parent queued-but-unfinished would destroy the very page we are
    //    trying to save. put_ParentWindow is the officially supported way to
    //    move an existing WebView2 to another parent.
    //    Reasons produced INSIDE the work travel via workReason (shared
    //    wstring): the work runs on the STA thread while the diagnostic buffer
    //    (t_parkReason) is thread-local to the caller, so the caller writes it.
    auto workReason = std::make_shared<std::wstring>();
    const nb::SyncOutcome outcome = nb::RunOnStaSync(*m_staThread, m_workGate, [this, parent, workReason] {
        if (m_shutdown.load()) { *workReason = L"shutdown-in-work"; return false; }

        const uint32_t mask = m_injectedFailureMask.load();
        if (mask & BrowserInstanceTestAccess::FailMove) { *workReason = L"injected-fail-move"; return false; }
        if (!m_controller) { *workReason = L"controller-null"; return false; }

        if (!m_keeperHwnd)
        {
            // Hidden parking window owned by this instance's STA thread: dies
            // with the thread, so an unclaimed parked instance leaks nothing.
            m_keeperHwnd = CreateWindowExW(
                0, L"STATIC", L"CodelyWebView2Keeper",
                WS_POPUP, 0, 0, 0, 0,
                nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
        }
        if (!m_keeperHwnd) { *workReason = L"keeper-create-failed"; return false; }

        const HRESULT reparentHr = m_controller->put_ParentWindow(m_keeperHwnd);
        if (FAILED(reparentHr))
        {
            wchar_t reason[48];
            swprintf_s(reason, L"reparent-failed hr=0x%08X", static_cast<unsigned>(reparentHr));
            *workReason = reason;
            return false;   // never left the old parent: caller keeps destroy semantics
        }

        const HRESULT hideHr = (mask & BrowserInstanceTestAccess::FailVisible)
            ? E_FAIL   // test scaffold: production mask is always 0
            : m_controller->put_IsVisible(FALSE);
        if (FAILED(hideHr))
        {
            wchar_t reason[48];
            swprintf_s(reason, L"hide-failed hr=0x%08X", static_cast<unsigned>(hideHr));
            *workReason = reason;
            // Half-moved: put the page back so a failed park leaves no trace.
            m_controller->put_ParentWindow(parent);
            return false;
        }

        // Unhook WinEvent on the STA thread that registered it (same-thread rule).
        if (HWINEVENTHOOK hook = m_winEventHook.exchange(nullptr))
            UnhookWinEvent(hook);
        return true;
    }, kParkAttachSyncTimeoutMs);

    if (outcome != nb::SyncOutcome::Ok)
    {
        if (outcome == nb::SyncOutcome::Abandoned)
            SetParkResult(L"sta-abandoned");
        else if (!workReason->empty())
            SetParkResult(L"%s", workReason->c_str());
        else
            SetParkResult(L"sta-work-failed");
        // Restore exactly what step 1 dropped: the instance is still attached to
        // `parent`, so it must stay mapped and hooked. (Abandoned reads the same:
        // the page may still be moving, and the caller will destroy the instance.)
        if (IsWindow(parent))
        {
            m_wndProcHook = std::make_unique<WndProcHook>(
                parent,
                [this](int w, int h) { PostResizeBounds(w, h); },
                [this] { FireParentDestroyed(); });
            std::lock_guard<std::mutex> lk(s_mapMutex);
            s_hwndMap[parent] = this;
        }
        return false;
    }

    m_parked.store(true);
    m_parentHwnd = nullptr;   // no parent while parked; SyncBounds guards on null
    SetParkResult(L"ok");
    return true;
}

bool BrowserInstance::Attach(HWND newParentHwnd)
{
    if (m_shutdown.load() || !m_ready.load())
        return false;
    if (!newParentHwnd || !IsWindow(newParentHwnd))
        return false;

    // Already live on the requested parent (e.g. domain-reload restore, same
    // window): the attach is trivially satisfied — lets the C# side call this
    // unconditionally after any handle restore.
    if (m_parentHwnd == newParentHwnd && !m_parked.load())
        return true;

    // Only a parked instance can be moved to a new parent.
    if (!m_parked.load())
        return false;

    // SetWindowSubclass must run on the window-owning thread: only the Unity
    // main thread may call this with a GUIView HWND.
    DWORD parentTid = GetWindowThreadProcessId(newParentHwnd, nullptr);
    if (parentTid == 0 || parentTid != GetCurrentThreadId())
        return false;

    // Keeper was written by the STA thread during Park and observed through the
    // completed sync, so it is safe to read here.
    const HWND keeper = m_keeperHwnd;

    // 1. Synchronous STA work FIRST: move the WebView2, refresh its position
    //    cache, re-register the WinEventHook and sync bounds to the new client
    //    area. Any failure is rolled back inside the task, so the instance stays
    //    parked exactly as before and the caller may fall back to recreate.
    const nb::SyncOutcome outcome = nb::RunOnStaSync(*m_staThread, m_workGate,
        [this, newParentHwnd, keeper] {
            if (m_shutdown.load()) return false;

            const uint32_t mask = m_injectedFailureMask.load();
            if (mask & BrowserInstanceTestAccess::FailMove) return false;
            if (!m_controller) return false;

            if (FAILED(m_controller->put_ParentWindow(newParentHwnd)))
                return false;

            auto rollback = [&] {
                if (keeper)
                {
                    m_controller->put_ParentWindow(keeper);
                    m_controller->put_IsVisible(FALSE);
                }
            };

            if ((mask & BrowserInstanceTestAccess::FailNotify) ||
                FAILED(m_controller->NotifyParentWindowPositionChanged()))
            {
                rollback();
                return false;
            }

            if ((mask & BrowserInstanceTestAccess::FailVisible) ||
                FAILED(m_controller->put_IsVisible(TRUE)))   // C# re-applies real visibility next
            {
                rollback();
                return false;
            }

            RegisterWinEventHook(newParentHwnd);
            SyncBounds(newParentHwnd);
            return true;
        }, kParkAttachSyncTimeoutMs);

    if (outcome != nb::SyncOutcome::Ok)
        return false;   // state untouched: still parked, keeper still alive

    // 2. Commit main-thread state only now that the page really moved.
    m_parentHwnd = newParentHwnd;
    {
        std::lock_guard<std::mutex> lk(s_mapMutex);
        s_hwndMap[newParentHwnd] = this;
    }
    m_wndProcHook = std::make_unique<WndProcHook>(
        newParentHwnd,
        [this](int w, int h) { PostResizeBounds(w, h); },
        [this] { FireParentDestroyed(); });

    if (!m_wndProcHook || !m_wndProcHook->IsInstalled())
    {
        // The hook is the only part that can still refuse (thread-affine
        // SetWindowSubclass). Move the page back and leave the instance parked
        // so the caller's recreate fallback sees consistent state.
        m_wndProcHook.reset();
        {
            std::lock_guard<std::mutex> lk(s_mapMutex);
            s_hwndMap.erase(newParentHwnd);
        }
        m_parentHwnd = nullptr;

        nb::RunOnStaSync(*m_staThread, m_workGate, [this, keeper] {
            if (m_shutdown.load() || !m_controller || !keeper) return false;
            if (FAILED(m_controller->put_ParentWindow(keeper))) return false;
            m_controller->put_IsVisible(FALSE);
            return true;
        }, kParkAttachSyncTimeoutMs);
        return false;
    }

    m_parked.store(false);
    return true;
}

// ── Public API ────────────────────────────────────────────────────────────────

void BrowserInstance::Navigate(const wchar_t* url)
{
    std::wstring u(url ? url : L"");
    m_staThread->Post([this, u = std::move(u)] {
        if (m_webview) m_webview->Navigate(u.c_str());
    });
}

void BrowserInstance::GoBack()    { m_staThread->Post([this] { if (m_webview) m_webview->GoBack(); }); }
void BrowserInstance::GoForward() { m_staThread->Post([this] { if (m_webview) m_webview->GoForward(); }); }
void BrowserInstance::Reload()    { m_staThread->Post([this] { if (m_webview) m_webview->Reload(); }); }
void BrowserInstance::Stop()      { m_staThread->Post([this] { if (m_webview) m_webview->Stop(); }); }

void BrowserInstance::Resize(int x, int y, int w, int h)
{
    m_staThread->Post([this, x, y, w, h] {
        if (m_controller) m_controller->put_Bounds({ x, y, x + w, y + h });
    });
}

void BrowserInstance::SetVisible(bool v)
{
    m_staThread->Post([this, v] {
        if (m_controller) m_controller->put_IsVisible(v ? TRUE : FALSE);
    });
}

void BrowserInstance::ExecuteScript(const wchar_t* js)
{
    std::wstring s(js ? js : L"");
    m_staThread->Post([this, s = std::move(s)] {
        if (m_webview) m_webview->ExecuteScript(s.c_str(), nullptr);
        // ponytail: every direct child frame, not only the top document.
        // Split a top-only entry if a caller must not touch iframes.
        std::vector<Microsoft::WRL::ComPtr<ICoreWebView2Frame2>> frames;
        frames.reserve(m_frames.size());
        for (const auto& live : m_frames) frames.push_back(live.frame);
        for (const auto& frame : frames)
        {
            if (frame) frame->ExecuteScript(s.c_str(), nullptr);
        }
    });
}

void BrowserInstance::TrackChildFrame(ICoreWebView2Frame* frame)
{
    if (!frame || m_shutdown.load()) return;

    Microsoft::WRL::ComPtr<ICoreWebView2Frame2> frame2;
    if (FAILED(frame->QueryInterface(IID_ICoreWebView2Frame2,
            reinterpret_cast<void**>(frame2.GetAddressOf()))) || !frame2) return;

    ICoreWebView2Frame2* key = frame2.Get();
    EventRegistrationToken token{};
    HRESULT hr = frame2->add_Destroyed(
        Microsoft::WRL::Callback<ICoreWebView2FrameDestroyedEventHandler>(
            [this, key](ICoreWebView2Frame*, IUnknown*) -> HRESULT
            {
                for (auto it = m_frames.begin(); it != m_frames.end(); ++it)
                {
                    if (it->frame.Get() == key)
                    {
                        m_frames.erase(it);
                        break;
                    }
                }
                return S_OK;
            }).Get(),
        &token);
    if (FAILED(hr)) return;
    m_frames.push_back(LiveChildFrame{ std::move(frame2), token });
}

void BrowserInstance::ReleaseChildFrames()
{
    for (auto& live : m_frames)
    {
        if (live.frame) live.frame->remove_Destroyed(live.destroyedToken);
    }
    m_frames.clear();
    if (m_frameHooked && m_webview4)
        m_webview4->remove_FrameCreated(m_frameCreatedToken);
    m_frameHooked = false;
    m_webview4.Reset();
}

void BrowserInstance::PostWebMessage(const wchar_t* json)
{
    std::wstring s(json ? json : L"");
    m_staThread->Post([this, s = std::move(s)] {
        if (m_webview) m_webview->PostWebMessageAsJson(s.c_str());
    });
}

void BrowserInstance::OpenDevTools()
{
    m_staThread->Post([this] {
        if (m_webview) m_webview->OpenDevToolsWindow();
    });
}

void BrowserInstance::MoveFocus()
{
    // 必须在拥有 controller 的 STA 线程上调用。PROGRAMMATIC 让 WebView2 取得 Win32 焦点，
    // 内容文档随之获得系统焦点，挂起的 autofocus / 已聚焦元素的光标得以显示并接收键盘输入。
    m_staThread->Post([this] {
        if (m_controller && !m_shutdown.load())
            m_controller->MoveFocus(COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC);
    });
}

void BrowserInstance::SetTopInset(int px)
{
    m_topInset.store(px < 0 ? 0 : px);
    m_staThread->Post([this] { SyncBounds(); });
}

// ── Resize 合并投递（主线程调用）─────────────────────────────────────────────
void BrowserInstance::PostResizeBounds(int w, int h)
{
    m_pendingW.store((LONG)w);
    m_pendingH.store((LONG)h);

    bool expected = false;
    if (m_resizePending.compare_exchange_strong(expected, true))
    {
        m_staThread->Post([this] {
            m_resizePending.store(false);
            if (!m_controller || m_shutdown.load()) return;
            LONG w     = m_pendingW.load();
            LONG h     = m_pendingH.load();
            int  inset = m_topInset.load();
            m_controller->put_Bounds({ 0, inset, (int)w, (int)h });
        });
    }
}

// ── WinEvent Hook ─────────────────────────────────────────────────────────────

void BrowserInstance::RegisterWinEventHook(HWND parent)
{
    HWND target = parent ? parent : m_parentHwnd;
    if (!target) return;

    HMODULE hMod = nullptr;
    GetModuleHandleExW(
        GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        reinterpret_cast<LPCWSTR>(&BrowserInstance::WinEventProc),
        &hMod);

    DWORD parentThreadId = GetWindowThreadProcessId(target, nullptr);
    m_winEventHook = SetWinEventHook(
        EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE,
        hMod,
        WinEventProc,
        0,
        parentThreadId,
        WINEVENT_INCONTEXT
    );
}

// ── WebView2 Initialization (runs on STA thread) ──────────────────────────────

void BrowserInstance::InitOnSTAThread()
{
    using namespace Microsoft::WRL;

    HRESULT hr = CreateCoreWebView2EnvironmentWithOptions(
        nullptr,
        m_userDataFolder.c_str(),
        nullptr,
        Callback<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler>(
            [this](HRESULT result, ICoreWebView2Environment* env) -> HRESULT
            {
                if (FAILED(result) || !env) { FireLoadCompleted(false); return result; }
                m_env = env;

                return env->CreateCoreWebView2Controller(
                    m_parentHwnd,
                    Callback<ICoreWebView2CreateCoreWebView2ControllerCompletedHandler>(
                        [this](HRESULT result, ICoreWebView2Controller* controller) -> HRESULT
                        {
                            if (FAILED(result) || !controller) { FireLoadCompleted(false); return result; }
                            m_controller = controller;
                            m_controller->get_CoreWebView2(&m_webview);

                            SyncBounds();

                            ComPtr<ICoreWebView2Settings> settings;
                            if (SUCCEEDED(m_webview->get_Settings(&settings)))
                            {
                                settings->put_IsStatusBarEnabled(FALSE);
                                settings->put_AreDevToolsEnabled(TRUE);
                            }

                            m_webview->add_NavigationStarting(
                                Callback<ICoreWebView2NavigationStartingEventHandler>(
                                    [this](ICoreWebView2*, ICoreWebView2NavigationStartingEventArgs* args) -> HRESULT
                                    {
                                        LPWSTR uri = nullptr;
                                        args->get_Uri(&uri);
                                        if (uri) { FireNavigationStarting(uri); CoTaskMemFree(uri); }
                                        return S_OK;
                                    }).Get(), &m_navigationToken);

                            m_webview->add_DocumentTitleChanged(
                                Callback<ICoreWebView2DocumentTitleChangedEventHandler>(
                                    [this](ICoreWebView2* wv, IUnknown*) -> HRESULT
                                    {
                                        LPWSTR title = nullptr;
                                        wv->get_DocumentTitle(&title);
                                        if (title) { FireTitleChanged(title); CoTaskMemFree(title); }
                                        return S_OK;
                                    }).Get(), &m_titleToken);

                            m_webview->add_WebMessageReceived(
                                Callback<ICoreWebView2WebMessageReceivedEventHandler>(
                                    [this](ICoreWebView2*, ICoreWebView2WebMessageReceivedEventArgs* args) -> HRESULT
                                    {
                                        LPWSTR json = nullptr;
                                        args->get_WebMessageAsJson(&json);
                                        if (json) { FireWebMessageReceived(json); CoTaskMemFree(json); }
                                        return S_OK;
                                    }).Get(), &m_messageToken);

                            m_webview->add_NavigationCompleted(
                                Callback<ICoreWebView2NavigationCompletedEventHandler>(
                                    [this](ICoreWebView2*, ICoreWebView2NavigationCompletedEventArgs* args) -> HRESULT
                                    {
                                        BOOL success = FALSE;
                                        args->get_IsSuccess(&success);
                                        FireLoadCompleted(success == TRUE);
                                        return S_OK;
                                    }).Get(), &m_loadToken);

                            // Before Navigate, so the shell's gui iframe is observed
                            // when it is created. Direct children only.
                            if (SUCCEEDED(m_webview.As(&m_webview4)) && m_webview4)
                            {
                                HRESULT frameHr = m_webview4->add_FrameCreated(
                                    Callback<ICoreWebView2FrameCreatedEventHandler>(
                                        [this](ICoreWebView2*, ICoreWebView2FrameCreatedEventArgs* args) -> HRESULT
                                        {
                                            Microsoft::WRL::ComPtr<ICoreWebView2Frame> frame;
                                            if (args && SUCCEEDED(args->get_Frame(frame.GetAddressOf())) && frame)
                                                TrackChildFrame(frame.Get());
                                            return S_OK;
                                        }).Get(),
                                    &m_frameCreatedToken);
                                m_frameHooked = SUCCEEDED(frameHr);
                            }

                            m_ready = true;

                            {
                                std::lock_guard<std::mutex> lk(s_mapMutex);
                                s_hwndMap[m_parentHwnd] = this;
                            }
                            RegisterWinEventHook();

                            m_webview->Navigate(m_initialUrl.c_str());
                            return S_OK;
                        }).Get());
            }).Get());

    if (FAILED(hr))
        FireLoadCompleted(false);
}

void BrowserInstance::SyncBounds(HWND parent)
{
    HWND target = parent ? parent : m_parentHwnd;
    if (!m_controller || !target) return;
    RECT rc = {};
    GetClientRect(target, &rc);
    int inset = m_topInset.load();
    m_controller->put_Bounds({ 0, inset, rc.right, rc.bottom });
}

// ── Callbacks ─────────────────────────────────────────────────────────────────

void BrowserInstance::FireNavigationStarting(const std::wstring& url)
{
    m_callbacks.Invoke(&NB_Callbacks::onNavigationStarting,
        [&url](auto cb, void* ctx) { cb(url.c_str(), ctx); });
}

void BrowserInstance::FireLoadCompleted(bool success)
{
    m_callbacks.Invoke(&NB_Callbacks::onLoadCompleted,
        [success](auto cb, void* ctx) { cb(success, ctx); });
}

void BrowserInstance::FireTitleChanged(const std::wstring& title)
{
    m_callbacks.Invoke(&NB_Callbacks::onTitleChanged,
        [&title](auto cb, void* ctx) { cb(title.c_str(), ctx); });
}

void BrowserInstance::FireWebMessageReceived(const std::wstring& json)
{
    m_callbacks.Invoke(&NB_Callbacks::onWebMessageReceived,
        [&json](auto cb, void* ctx) { cb(json.c_str(), ctx); });
}

void BrowserInstance::FireParentDestroyed()
{
    m_callbacks.Invoke(&NB_Callbacks::onParentDestroyed,
        [](auto cb, void* ctx) { cb(ctx); });
}
