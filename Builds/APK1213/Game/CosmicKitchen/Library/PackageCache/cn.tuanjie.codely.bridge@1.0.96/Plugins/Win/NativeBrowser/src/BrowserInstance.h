#pragma once
#include <windows.h>
#include <wrl/client.h>
#include <WebView2.h>
#include <string>
#include <memory>
#include <atomic>
#include <cstdint>
#include <mutex>
#include <unordered_map>
#include <unordered_set>
#include <vector>
#include "../include/NativeBrowser.h"
#include "STAThread.h"
#include "StaSync.h"
#include "WndProcHook.h"
#include "CallbackRegistry.h"

// ── Park 结果诊断（thread-local，非导出）────────────────────────────────
// Park()/NB_Park 在调用线程返回前写入；宿主经导出的 NB_ParkResult 在同一线程
// 紧邻读取（拼进失败日志）。一次调用一写，下一次 park 覆盖，无持久状态。
// STA 工作内部的原因（hr 等）先写进调用方提供的 shared wstring、由调用线程
// 回填——工作线程不能直接写：缓冲区按调用线程隔离。
void SetParkResult(const wchar_t* fmt, ...);
const wchar_t* GetParkResult();   // 本线程最近一次 Park 的结果文本（"none"=未发生）


class BrowserInstance {
public:
    BrowserInstance(HWND            parentHwnd,
                    std::wstring    userDataFolder,
                    std::wstring    initialUrl,
                    NB_Callbacks    callbacks);
    ~BrowserInstance();

    // ── 跨 Domain Reload 恢复支持 ─────────────────────────────────────────
    // 用于验证一个 void* 是否仍指向活跃的 BrowserInstance，避免野指针崩溃
    static bool IsLive(void* handle);
    // 替换托管回调函数指针（Domain Reload 后旧指针已失效，必须在 OnEnable 中调用）
    void SetCallbacks(const NB_Callbacks& callbacks);

    // ── 跨窗口销毁保活（Maximize/Unmaximize 重建布局时不重载页面）────────
    // Park: move the WebView2 to a hidden keeper window (created on this
    // instance's STA thread, so it dies with the instance's STA thread — no
    // cross-instance lifetime coupling) so it survives the parent GUIView
    // being destroyed. MUST be called on the Unity main thread BEFORE the
    // old parent is destroyed; blocks (pumping posted messages only) until
    // the re-parent completes on the STA thread. Returns false when the
    // instance cannot be parked (not ready / already parked / shutting down /
    // STA sync timeout) — the caller must fall back to NB_Destroy.
    bool Park();

    // Attach: re-parent a parked WebView2 to the new GUIView via
    // put_ParentWindow, reinstall the WndProcHook (main thread) and the
    // WinEventHook (STA thread), and sync bounds. MUST be called on the Unity
    // main thread that owns newParentHwnd (SetWindowSubclass is thread-affine).
    // Returns false when the instance is dead / not parked — the caller falls
    // back to creating a fresh WebView2 (page reloads, i.e. the legacy path).
    bool Attach(HWND newParentHwnd);

    bool IsParked() const { return m_parked.load(); }

    // 活跃实例注册表（供 NativeBrowser.cpp 的 NB_IsHandleValid 使用）
    static std::unordered_set<BrowserInstance*> s_liveInstances;
    static std::mutex                           s_liveSetMutex;

    BrowserInstance(const BrowserInstance&)            = delete;
    BrowserInstance& operator=(const BrowserInstance&) = delete;

    void Navigate    (const wchar_t* url);
    void GoBack      ();
    void GoForward   ();
    void Reload      ();
    void Stop        ();
    void Resize      (int x, int y, int w, int h);
    void SetVisible  (bool v);
    void SetTopInset (int px);
    void ExecuteScript  (const wchar_t* js);
    void PostWebMessage (const wchar_t* json);
    void OpenDevTools   ();
    void MoveFocus      ();

    bool PrepareShutdown();

    // 关停收尾：投递 close 工作与 WM_QUIT，并等待 STA 线程退出（最多 timeoutMs）。
    // 返回线程是否在超时内退出。线程退出路径含最终 DrainQueue，观察到退出即是
    // 「队列已确定性排空」的证明；返回 false（线程 wedge）时调用方绝不可释放
    // 实例内存——必须放弃 delete、任其泄漏，否则队列残余任务对已释放内存 UAF。
    bool FinalizeShutdown(DWORD timeoutMs = 5000);

    // 拆分版 FinalizeShutdown：仅投递 close 工作和 WM_QUIT 到 STA 线程，不等待。
    // 调用方需通过 GetStaThreadHandle() 自行等待——通常用 MsgWaitForMultipleObjects
    // pump 消息，避免 WebView2 的 cross-apartment marshaling 在父 HWND 所属线程上死锁。
    void PostFinalizeShutdown();
    HANDLE GetStaThreadHandle() const;

    void PostResizeBounds(int w, int h);

private:
    // Test seam (see BrowserInstanceTestAccess): builds the real STA thread and
    // subclass hook but skips WebView2 initialization, so failure-path tests are
    // deterministic and the thread exits promptly.
    explicit BrowserInstance(HWND parentHwnd);

    void InitOnSTAThread();
    void SyncBounds(HWND parent = nullptr);
    void RegisterWinEventHook(HWND parent = nullptr);

    static void CALLBACK WinEventProc(HWINEVENTHOOK hook, DWORD event,
                                      HWND hwnd, LONG objId, LONG childId,
                                      DWORD idEventThread, DWORD dwmsEventTime);

    static std::mutex                                  s_mapMutex;
    static std::unordered_map<HWND, BrowserInstance*> s_hwndMap;

    void FireNavigationStarting (const std::wstring& url);
    void FireLoadCompleted      (bool success);
    void FireTitleChanged       (const std::wstring& title);
    void FireWebMessageReceived (const std::wstring& json);
    void FireParentDestroyed    ();

    // Direct child frames only (the shell's gui iframe). Nested frames are
    // not tracked. Touched only on the STA thread.
    struct LiveChildFrame
    {
        Microsoft::WRL::ComPtr<ICoreWebView2Frame2> frame;
        EventRegistrationToken destroyedToken{};
    };
    void TrackChildFrame(ICoreWebView2Frame* frame);
    void ReleaseChildFrames();

    // Parking state: m_parked marks a WebView2 sitting on m_keeperHwnd.
    // m_keeperHwnd is owned by (created on) m_staThread, so a leaked parked
    // instance's keeper window is destroyed together with the STA thread.
    std::atomic<bool> m_parked     { false };
    HWND              m_keeperHwnd  = nullptr;

    HWND         m_parentHwnd;
    std::wstring m_userDataFolder;
    std::wstring m_initialUrl;
    CallbackRegistry m_callbacks;

    std::unique_ptr<STAThread>    m_staThread;
    std::unique_ptr<WndProcHook>  m_wndProcHook;

    // Lifetime fence shared with queued Park/Attach work (see StaSync.h). A task
    // that outlives its caller must not touch this instance: destruction clears
    // `alive` under the same mutex the task holds while running.
    std::shared_ptr<nb::WorkGate> m_workGate = std::make_shared<nb::WorkGate>();

    // Test-only fault injection (tests/ParkStateTests.cpp links this translation
    // unit directly). Always 0 in production, so the branches never fire.
    std::atomic<uint32_t> m_injectedFailureMask { 0 };
    friend struct BrowserInstanceTestAccess;

    Microsoft::WRL::ComPtr<ICoreWebView2Environment> m_env;
    Microsoft::WRL::ComPtr<ICoreWebView2Controller>  m_controller;
    Microsoft::WRL::ComPtr<ICoreWebView2>            m_webview;
    Microsoft::WRL::ComPtr<ICoreWebView2_4>          m_webview4;
    std::vector<LiveChildFrame>                      m_frames;
    bool                                             m_frameHooked = false;

    EventRegistrationToken m_navigationToken  = {};
    EventRegistrationToken m_titleToken       = {};
    EventRegistrationToken m_messageToken     = {};
    EventRegistrationToken m_loadToken        = {};
    EventRegistrationToken m_frameCreatedToken = {};

    std::atomic<HWINEVENTHOOK> m_winEventHook { nullptr };

    std::atomic<LONG> m_pendingW       { 0 };
    std::atomic<LONG> m_pendingH       { 0 };
    std::atomic<bool> m_resizePending  { false };

    std::atomic<bool> m_ready     { false };
    std::atomic<bool> m_shutdown  { false };
    std::atomic<bool> m_finalized { false };
    std::atomic<int>  m_topInset  { 0 };

};

// White-box access used only by tests/ParkStateTests.cpp, which compiles this
// translation unit directly instead of linking the shipped DLL. Nothing in
// production calls it; without a shipped export there is no ABI surface added.
struct BrowserInstanceTestAccess
{
    static constexpr uint32_t FailMove    = 1u << 0;   // put_ParentWindow fails
    static constexpr uint32_t FailNotify  = 1u << 1;   // NotifyParentWindowPositionChanged fails
    static constexpr uint32_t FailVisible = 1u << 2;   // put_IsVisible fails

    static std::unique_ptr<BrowserInstance> Create(HWND parent)
    {
        return std::unique_ptr<BrowserInstance>(new BrowserInstance(parent));
    }

    static void SetReady(BrowserInstance& inst, bool ready)  { inst.m_ready.store(ready); }
    static void SetParked(BrowserInstance& inst, bool v)    { inst.m_parked.store(v); }
    static void SetFailureMask(BrowserInstance& inst, uint32_t mask)
    {
        inst.m_injectedFailureMask.store(mask);
    }

    // Reproduces the bookkeeping a ready instance owns (map entry + subclass
    // hook) without a WebView2 controller, so a failed Park can be checked for
    // restoring it.
    static void SimulateAttached(BrowserInstance& inst, HWND parent)
    {
        inst.m_parentHwnd = parent;
        {
            std::lock_guard<std::mutex> lk(BrowserInstance::s_mapMutex);
            BrowserInstance::s_hwndMap[parent] = &inst;
        }
        inst.m_wndProcHook = std::make_unique<WndProcHook>(
            parent, [](int, int) {}, [] {});
    }

    // Reproduces the state a successful Park leaves behind: no parent, no map
    // entry, no subclass hook, parked=true.
    static void SimulateParked(BrowserInstance& inst)
    {
        inst.m_wndProcHook.reset();
        {
            std::lock_guard<std::mutex> lk(BrowserInstance::s_mapMutex);
            if (inst.m_parentHwnd) BrowserInstance::s_hwndMap.erase(inst.m_parentHwnd);
        }
        inst.m_parentHwnd = nullptr;
        inst.m_parked.store(true);
    }

    // NB_Destroy wedge test (ParkStateTests): occupies the instance's STA queue
    // so the close-work posted later by PostFinalizeShutdown cannot run until
    // the test releases it.
    static void PostToSta(BrowserInstance& inst, std::function<void()> work)
    {
        inst.m_staThread->Post(std::move(work));
    }

    // Fake-controller rollback tests (ParkStateTests): the NotifyParentWindow-
    // PositionChanged / put_IsVisible failure branches sit behind a successful
    // put_ParentWindow, so they need a controller to run at all. The fake
    // records the calls and fails on demand, exercising the REAL HRESULT
    // rollback branches (not the test-only m_injectedFailureMask ones).
    static void SetController(BrowserInstance& inst, ICoreWebView2Controller* controller)
    {
        inst.m_controller = controller;
    }
    static void SetKeeper(BrowserInstance& inst, HWND keeper)
    {
        inst.m_keeperHwnd = keeper;
    }

    static bool IsParked(const BrowserInstance& inst) { return inst.m_parked.load(); }
    static HWND Parent(const BrowserInstance& inst)   { return inst.m_parentHwnd; }
    static bool HookInstalled(const BrowserInstance& inst)
    {
        return inst.m_wndProcHook && inst.m_wndProcHook->IsInstalled();
    }
    static bool Mapped(HWND hwnd)
    {
        std::lock_guard<std::mutex> lk(BrowserInstance::s_mapMutex);
        return BrowserInstance::s_hwndMap.count(hwnd) > 0;
    }
};
