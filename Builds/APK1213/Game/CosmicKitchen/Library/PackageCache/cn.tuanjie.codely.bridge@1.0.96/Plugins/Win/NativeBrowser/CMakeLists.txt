cmake_minimum_required(VERSION 3.20)
project(NativeBrowser CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)


# Statically link the MSVC runtime so users' VC++ Redistributable version
# does not affect us. An outdated MSVCP140.dll on the host (e.g. VS 2017's
# 14.11.x) ships an older _Mtx_internal_imp_t layout than the one this DLL
# was compiled against, and std::mutex::lock SIGSEGVs on first call.
# Requires CMP0091 NEW (default since CMake 3.15).
if(MSVC)
    set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
endif()
# ── WebView2 SDK ──────────────────────────────────────────────────────────────
set(WEBVIEW2_DIR "${CMAKE_SOURCE_DIR}/vendor/webview2")

if(NOT EXISTS "${WEBVIEW2_DIR}/include/WebView2.h")
    message(FATAL_ERROR "WebView2 SDK not found at ${WEBVIEW2_DIR}. "
        "Run: nuget install Microsoft.Web.WebView2 -OutputDirectory vendor/nuget "
        "and copy include/ and lib/x64/ to vendor/webview2/")
endif()

# ── 目标 DLL ─────────────────────────────────────────────────────────────────
add_library(NativeBrowser SHARED
    src/NativeBrowser.cpp
    src/BrowserInstance.cpp
    src/STAThread.cpp
    src/WndProcHook.cpp
)

target_include_directories(NativeBrowser PRIVATE
    include/
    ${WEBVIEW2_DIR}/include/
)

target_compile_definitions(NativeBrowser PRIVATE
    NATIVEBROWSER_EXPORTS
    UNICODE
    _UNICODE
    WIN32_LEAN_AND_MEAN
    NOMINMAX
)

target_compile_options(NativeBrowser PRIVATE
    /EHsc      # callback completion guard must unwind on C++ exceptions
    /W3
    /WX-       # 不把警告当错误（方便迭代）
    /MP        # 并行编译
)

target_link_libraries(NativeBrowser PRIVATE
    ${WEBVIEW2_DIR}/lib/x64/WebView2LoaderStatic.lib
    shlwapi.lib        # WebView2Loader 依赖
    version.lib        # WebView2Loader 依赖
    comctl32.lib       # SetWindowSubclass
    ole32.lib          # CoInitializeEx
    oleaut32.lib
)

include(CTest)
if(BUILD_TESTING)
    add_executable(NativeBrowserCallbackTests tests/CallbackRegistryTests.cpp)
    target_include_directories(NativeBrowserCallbackTests PRIVATE include/ src/)
    target_compile_options(NativeBrowserCallbackTests PRIVATE /EHsc)
    add_test(NAME NativeBrowserCallbackTests COMMAND NativeBrowserCallbackTests)

    # Park/Attach lifecycle, driven through the exported C API against real Win32
    # host windows. Needs the WebView2 Evergreen runtime (exits 77 => CTest SKIP).
    add_executable(NativeBrowserParkAttachTests tests/ParkAttachTests.cpp)
    target_include_directories(NativeBrowserParkAttachTests PRIVATE include/)
    target_compile_options(NativeBrowserParkAttachTests PRIVATE /EHsc)
    target_link_libraries(NativeBrowserParkAttachTests PRIVATE NativeBrowser ole32.lib)
    add_test(NAME NativeBrowserParkAttachTests COMMAND NativeBrowserParkAttachTests)
    set_tests_properties(NativeBrowserParkAttachTests PROPERTIES
        SKIP_RETURN_CODE 77
        TIMEOUT 120)

    # Synchronous STA round-trip fence: blocks the real STA queue and times out,
    # so an abandoned task is proven not to touch work/completion afterwards.
    add_executable(NativeBrowserStaSyncTests tests/StaSyncTests.cpp src/STAThread.cpp)
    target_include_directories(NativeBrowserStaSyncTests PRIVATE include/ src/)
    target_compile_options(NativeBrowserStaSyncTests PRIVATE /EHsc)
    add_test(NAME NativeBrowserStaSyncTests COMMAND NativeBrowserStaSyncTests)
    set_tests_properties(NativeBrowserStaSyncTests PROPERTIES TIMEOUT 60)

    # White-box Park/Attach failure paths: compiles BrowserInstance.cpp directly
    # (no DLL) so s_hwndMap / hook / parked can be inspected after a failure.
    # NativeBrowser.cpp is compiled in too, so the NB_Destroy wedge test drives
    # the REAL production deleter; NATIVEBROWSER_EXPORTS matches the in-exe
    # NB_API definitions to the header's declarations.
    add_executable(NativeBrowserParkStateTests
        tests/ParkStateTests.cpp
        src/NativeBrowser.cpp
        src/BrowserInstance.cpp
        src/STAThread.cpp
        src/WndProcHook.cpp)
    target_include_directories(NativeBrowserParkStateTests PRIVATE
        include/ src/ ${WEBVIEW2_DIR}/include/)
    target_compile_definitions(NativeBrowserParkStateTests PRIVATE NATIVEBROWSER_EXPORTS)
    target_compile_options(NativeBrowserParkStateTests PRIVATE /EHsc)
    target_link_libraries(NativeBrowserParkStateTests PRIVATE
        ${WEBVIEW2_DIR}/lib/x64/WebView2LoaderStatic.lib
        shlwapi.lib version.lib comctl32.lib ole32.lib oleaut32.lib)
    add_test(NAME NativeBrowserParkStateTests COMMAND NativeBrowserParkStateTests)
    set_tests_properties(NativeBrowserParkStateTests PROPERTIES TIMEOUT 120)

    # 1-byte bool window: EAX low byte is 0 while the rest is nonzero.
    add_library(NativeBrowserBoolProbe SHARED tests/BoolAbiInterop~/bool_probe.cpp)
    add_test(NAME NativeBrowserBoolAbiInterop
        COMMAND dotnet run
            --project "${CMAKE_CURRENT_SOURCE_DIR}/tests/BoolAbiInterop~/BoolAbiInterop.csproj"
            -- $<TARGET_FILE_DIR:NativeBrowserBoolProbe>
               "${CMAKE_CURRENT_SOURCE_DIR}/../../../Editor/Tauri/NativeBrowserAPI.cs")
    set_tests_properties(NativeBrowserBoolAbiInterop PROPERTIES TIMEOUT 180)
endif()

# ── 构建后复制到 Plugins/Win/ 目录
set(PLUGIN_OUTPUT_DIR "${CMAKE_SOURCE_DIR}/..")
add_custom_command(TARGET NativeBrowser POST_BUILD
    COMMAND ${CMAKE_COMMAND} -E make_directory "${PLUGIN_OUTPUT_DIR}"
    COMMAND ${CMAKE_COMMAND} -E copy_if_different
        "$<TARGET_FILE:NativeBrowser>"
        "${PLUGIN_OUTPUT_DIR}/NativeBrowser.dll"
    COMMENT "Copying NativeBrowser.dll → Plugins/Win/"
)
