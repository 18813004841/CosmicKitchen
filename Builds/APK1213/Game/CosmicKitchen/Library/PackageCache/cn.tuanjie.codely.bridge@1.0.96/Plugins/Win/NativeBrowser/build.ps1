#Requires -Version 5.1
<#
.SYNOPSIS
    Build NativeBrowser.dll and copy to Plugins/Win/

.PARAMETER Config
    Build configuration: Release (default) or Debug

.PARAMETER Clean
    Remove build directory before configuring

.PARAMETER Test
    Configure with BUILD_TESTING=ON, build, then run the NativeBrowser CTest
    targets listed in requiredTests. Missing tests fail. A skipped test also fails: ParkAttach exits 77
    when the WebView2 Evergreen runtime is absent, and CI must not count that
    as a pass.

.EXAMPLE
    .\build.ps1
    .\build.ps1 -Config Debug
    .\build.ps1 -Clean
    .\build.ps1 -Test
#>
param(
    [ValidateSet("Release", "Debug")]
    [string]$Config = "Release",

    [switch]$Clean,

    [switch]$Test
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$ScriptDir = $PSScriptRoot
$BuildDir  = Join-Path $ScriptDir "build"

# ── Tool detection ─────────────────────────────────────────────────────────────

function Find-CMake {
    $cmake = Get-Command cmake -ErrorAction SilentlyContinue
    if ($cmake) { return $cmake.Source }

    $candidates = @(
        "$env:ProgramFiles\CMake\bin\cmake.exe",
        "${env:ProgramFiles(x86)}\CMake\bin\cmake.exe"
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) { return $c }
    }
    throw "cmake not found. Install CMake 3.20+ and add it to PATH.`nhttps://cmake.org/download/"
}

function Find-VSGenerator {
    $generators = @(
        @{ Name = "Visual Studio 17 2022"; MinVer = "17" },
        @{ Name = "Visual Studio 16 2019"; MinVer = "16" },
        @{ Name = "Visual Studio 15 2017"; MinVer = "15" }
    )

    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        foreach ($g in $generators) {
            $found = & $vswhere -version "[$($g.MinVer),)" -products * `
                -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 `
                -property installationPath 2>$null
            if ($found) { return $g.Name }
        }
    }

    return "Visual Studio 17 2022"
}

# ── Main ───────────────────────────────────────────────────────────────────────

Write-Host ""
Write-Host "=======================================" -ForegroundColor Cyan
Write-Host "  NativeBrowser Build  [$Config]" -ForegroundColor Cyan
Write-Host "=======================================" -ForegroundColor Cyan
Write-Host ""

# 1. Check CMake
Write-Host "[1/5] Checking CMake..." -ForegroundColor Yellow
$cmake = Find-CMake
$cmakeVer = (& $cmake --version 2>&1 | Select-Object -First 1) -replace "cmake version ", ""
Write-Host "      $cmake  (v$cmakeVer)"

# 2. Check WebView2 SDK
Write-Host "[2/5] Checking WebView2 SDK..." -ForegroundColor Yellow
$webview2Header = Join-Path $ScriptDir "vendor\webview2\include\WebView2.h"
if (-not (Test-Path $webview2Header)) {
    Write-Host ""
    Write-Host "ERROR: WebView2 SDK not found at:" -ForegroundColor Red
    Write-Host "       $webview2Header" -ForegroundColor Red
    Write-Host ""
    Write-Host "Run the following to fetch it from NuGet cache:" -ForegroundColor Yellow
    Write-Host '  $src = (Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.web.webview2" | Sort-Object Name -Desc | Select -First 1).FullName'
    Write-Host '  Copy-Item "$src\build\native\include\WebView2.h"            "vendor\webview2\include\" -Force'
    Write-Host '  Copy-Item "$src\build\native\x64\WebView2LoaderStatic.lib"  "vendor\webview2\lib\x64\" -Force'
    exit 1
}
Write-Host "      OK ($webview2Header)"

# 3. Clean (optional)
if ($Clean -and (Test-Path $BuildDir)) {
    Write-Host "[3/5] Cleaning build directory..." -ForegroundColor Yellow
    Remove-Item $BuildDir -Recurse -Force
    Write-Host "      Removed: $BuildDir"
} else {
    Write-Host "[3/5] Clean skipped (use -Clean to force)" -ForegroundColor DarkGray
}

# 4. CMake configure
$generator = Find-VSGenerator
Write-Host "[4/5] CMake configure [Generator: $generator]..." -ForegroundColor Yellow

$configureArgs = @("-B", $BuildDir, "-G", $generator, "-A", "x64", "-S", $ScriptDir)
if ($Test) {
    # include(CTest) defaults BUILD_TESTING to ON, but say it here so a stale
    # cache cannot drop the required test targets before CI runs them.
    $configureArgs += "-DBUILD_TESTING=ON"
}
& $cmake @configureArgs
if ($LASTEXITCODE -ne 0) {
    Write-Host "ERROR: CMake configure failed (exit $LASTEXITCODE)" -ForegroundColor Red
    exit $LASTEXITCODE
}

# 5. Build
Write-Host ""
Write-Host "[5/5] Building [$Config]..." -ForegroundColor Yellow

# Capture the build output on disk and echo it once it finishes: when the
# runner kills the step, the buffered tail (the [5/5] banner and the early
# msbuild lines) is lost, and this file — collected as a CI artifact — is then
# the only evidence of how far the build got. LASTEXITCODE is read back
# immediately, before any other command runs, for the same Windows PowerShell
# 5.1 reason the ctest section documents below.
$buildLog = Join-Path $BuildDir "build-log.txt"
Write-Host "      (output is captured to $buildLog and echoed when the build finishes)"
& $cmake --build $BuildDir --config $Config --parallel > $buildLog
$buildExit = $LASTEXITCODE
Get-Content -LiteralPath $buildLog
if ($buildExit -ne 0) {
    Write-Host "ERROR: Build failed (exit $buildExit)" -ForegroundColor Red
    exit $buildExit
}

if ($Test) {
    Write-Host ""
    Write-Host "[test] CTest [$Config]..." -ForegroundColor Yellow

    $ctest = Join-Path (Split-Path -Parent $cmake) "ctest.exe"
    if (-not (Test-Path -LiteralPath $ctest)) {
        throw "ctest.exe not found next to cmake ($ctest). Install CMake 3.20+."
    }

    $requiredTests = @(
        "NativeBrowserCallbackTests",
        "NativeBrowserParkAttachTests",
        "NativeBrowserStaSyncTests",
        "NativeBrowserParkStateTests",
        "NativeBrowserBoolAbiInterop"
    )
    # Assign LASTEXITCODE before any other command. Piping into Out-String
    # clears it on Windows PowerShell 5.1.
    $listed = & $ctest --test-dir $BuildDir -N
    $listExit = $LASTEXITCODE
    $listed | ForEach-Object { Write-Host $_ }
    if ($listExit -ne 0) {
        Write-Host "ERROR: ctest -N failed (exit $listExit)" -ForegroundColor Red
        exit $listExit
    }
    $listedText = $listed -join "`n"
    foreach ($name in $requiredTests) {
        if ($listedText -notlike "*$name*") {
            throw "CTest did not register $name. Configure the build directory with BUILD_TESTING=ON."
        }
    }

    $logDir = Join-Path $BuildDir "Testing"
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $logFile = Join-Path $logDir "ci-ctest-output.txt"
    & $ctest --test-dir $BuildDir -C $Config --output-on-failure > $logFile
    $testExit = $LASTEXITCODE
    Get-Content -LiteralPath $logFile
    if ($testExit -ne 0) {
        Write-Host "ERROR: CTest failed (exit $testExit)" -ForegroundColor Red
        exit $testExit
    }
    $logText = Get-Content -LiteralPath $logFile -Raw
    if ($logText -match '\*\*\*(Skipped|Not Run)') {
        Write-Host "ERROR: a NativeBrowser CTest was skipped. ParkAttach exits 77 when the WebView2 Evergreen runtime is missing; CI does not treat that as a pass." -ForegroundColor Red
        exit 1
    }
}

# Verify output
$outputDll = [IO.Path]::GetFullPath((Join-Path $ScriptDir "..\NativeBrowser.dll"))

Write-Host ""
if (Test-Path $outputDll) {
    $sizeKB = [math]::Round((Get-Item $outputDll).Length / 1KB, 1)
    Write-Host "Build succeeded!" -ForegroundColor Green
    Write-Host "  Output : $outputDll"
    Write-Host "  Size   : $sizeKB KB"
} else {
    Write-Host "ERROR: Build finished but output DLL not found: $outputDll" -ForegroundColor Red
    exit 1
}

Write-Host ""
