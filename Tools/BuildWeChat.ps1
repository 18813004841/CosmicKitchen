param(
    [string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor/Tuanjie.exe',
    [string]$Sdk=$env:PS_WX_SDK,
    [int]$ReleasePid=0,
    [int]$MinimumBuildNumber=1,
    [switch]$Incremental
)
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/..").Path
$root=$src
if (!$Sdk) { $Sdk="$root/Builds/WXBuild/SDK" }
if (!(Get-Command node.exe -ErrorAction SilentlyContinue)) {
    $env:Path+=";$env:ProgramFiles/Tuanjie/Tuanjie AI/Tuanjie Cowork/cli/bin/win32-x64"
}
$env:PS_WX_NODE=(Get-Command node.exe).Source
$config=& node "$PSScriptRoot/WeChatTarget.mjs"
if ($LASTEXITCODE) { throw 'Invalid WeChat target' }
$targetConfig=$config | ConvertFrom-Json
$env:PS_WX_APP=$targetConfig.app
$env:PS_WX_CDN=$targetConfig.cdn
if (!(Test-Path "$Sdk/Editor/WXConvertCore.cs")) { throw 'Set PS_WX_SDK to the WeChat SDK directory' }
$work=[IO.Path]::GetFullPath("$root/Builds/Optimization/WXOptimized")
$project="$work/PatternSanctuary"
New-Item -ItemType Directory -Force -Path $project | Out-Null
$lock=[IO.File]::Open("$work/build.lock",'OpenOrCreate','ReadWrite','None')
try {
    $releaseLock="$root/Builds/Releases/release.lock"
    if ((Test-Path $releaseLock) -and [int](Get-Content $releaseLock -Raw) -ne $ReleasePid) {
        throw 'Release workflow is busy. Use the release window to resume.'
    }
    foreach ($dir in @($work,$project)) {
        if ((Get-Item -LiteralPath $dir).LinkType) { throw "Linked staging path: $dir" }
    }
    if ((Test-Path "$project/Temp/TuanjieLockfile") -or (Test-Path "$project/Temp/UnityLockfile")) {
        throw "Staging editor is already open: $project"
    }
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
    $log="$work/$stamp.log"
    # Reuse Library only. Stage from a clean snapshot to exclude retired assets.
    if (!(Test-Path "$work/generated-stage")) {
        if (Get-ChildItem -LiteralPath $project -Force) { throw "Unrecognized staging directory: $project" }
        Set-Content "$work/generated-stage" 'Disposable WeChat build inputs'
    }
    foreach ($part in 'Assets','Packages','ProjectSettings') {
        $dest="$project/$part"
        if (Test-Path -LiteralPath $dest) {
            if ((Get-Item -LiteralPath $dest).LinkType) { throw "Linked directory: $dest" }
            $resolved=(Resolve-Path -LiteralPath $dest).Path
            if ($resolved -ne [IO.Path]::GetFullPath("$work/PatternSanctuary/$part") -or
                (Get-Content "$work/generated-stage" -Raw).Trim() -cne 'Disposable WeChat build inputs') {
                throw "Unrecognized staging directory: $dest"
            }
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
        if ($part -eq 'Assets') {
            $python = $env:PS_ART_PYTHON
            if (!$python) { $python = "$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe" }
            if (!(Test-Path -LiteralPath $python)) { $python = 'python' }
            & $python "$PSScriptRoot/release.py" --wechat
            if ($LASTEXITCODE) { throw 'Release art processing failed. Check Tools/release.py dependencies.' }
            Copy-Item "$work/report.json" "$work/$stamp-art.json"
        } else {
            Copy-Item -LiteralPath "$src/$part" -Destination $dest -Recurse
        }
    }
    $versionLine=Select-String -LiteralPath "$project/ProjectSettings/ProjectSettings.asset" -Pattern '^\s*bundleVersion:\s*(\d+\.\d+\.\d+)\s*$'
    if (!$versionLine) { throw 'Expected a game version such as 0.1.0' }
    $version=$versionLine.Matches[0].Groups[1].Value
    $counter="$PSScriptRoot/WeChatBuild.txt"
    $number=[Math]::Max($MinimumBuildNumber,1 + [int](Get-Content -LiteralPath $counter -Raw))
    $label="v$version (Build {0:D3})" -f $number
    Write-Host $label
    $art="$project/Assets/Art/Resources"
    if ($Incremental) {
        & $python "$PSScriptRoot/cdn_art.py" $project $label
        if ($LASTEXITCODE) { throw 'CDN art staging failed' }
    } else {
        Set-Content -LiteralPath "$art/WeChatBuildLabel.txt" -Value $label -Encoding utf8NoBOM -NoNewline
    }
    Add-Content "$project/Assets/csc.rsp" "`n-define:SANCTUARY_WECHAT_SDK" -Encoding utf8NoBOM
    Copy-Item "$PSScriptRoot/WXExport.cs" "$project/Assets/Editor/"
    $pkg="$project/Packages"
    $target="$pkg/com.qq.weixin.minigame"
    New-Item -ItemType Directory -Path $target | Out-Null
    Get-ChildItem -LiteralPath $Sdk -Force | Where-Object Name -ne '.git' | Copy-Item -Destination $target -Recurse
    $manifest=Get-Content "$pkg/manifest.json" -Raw | ConvertFrom-Json -AsHashtable
    $manifest.dependencies['com.qq.weixin.minigame']='file:com.qq.weixin.minigame'
    $manifest | ConvertTo-Json -Depth 30 | Set-Content "$pkg/manifest.json" -Encoding utf8NoBOM
    $env:PS_WX_OUTPUT="$root/Builds/WeChat-Optimized"
    if (Test-Path $env:PS_WX_OUTPUT) {
        try { Rename-Item -LiteralPath $env:PS_WX_OUTPUT -NewName "Previous-$stamp" -ErrorAction Stop }
        catch {
            $env:PS_WX_OUTPUT="$root/Builds/WeChat-Optimized-$stamp"
            if (Test-Path $env:PS_WX_OUTPUT) { throw }
            Write-Warning "Previous export busy. Using $env:PS_WX_OUTPUT"
        }
    }
    Write-Host "Building WeChat game. Log: $log"
    for ($attempt=1; $attempt -le 2; $attempt++) {
        $process=Start-Process -FilePath $Editor -ArgumentList "-batchmode -nographics -quit -forgetProjectPath -projectPath `"$project`" -buildTarget MiniGame -minigamesubplatform weixin -executeMethod WXExport.Build -logFile `"$log`"" -WindowStyle Hidden -PassThru
        $process.WaitForExit()
        if (!(Test-Path -LiteralPath $log)) { throw "Tuanjie exited before writing the build log (exit $($process.ExitCode))" }
        if (!$process.ExitCode -and (Select-String -LiteralPath $log -SimpleMatch 'WX EXPORT OK' -Quiet)) { break }
        # The first import can finish before the SDK registers its subplatform.
        if (!(Test-Path -LiteralPath $log)) { throw "Editor exited with code $($process.ExitCode) before writing $log" }
        if ($attempt -eq 1 -and (Select-String -LiteralPath $log -SimpleMatch 'BuildProfile.subtarget: WeChat is not Unknown platform!' -Quiet)) {
            $log="$work/$stamp-retry.log"
            Write-Host "Reopening imported WeChat project. Log: $log"
            continue
        }
        throw "Export failed: $log"
    }
    & "$PSScriptRoot/PackageWeChat.ps1" -Label $label
    if ($Incremental) {
        Copy-Item "$project/CdnStaging/ps-art.json" "$env:PS_WX_OUTPUT/minigame/"
        New-Item -ItemType Directory "$env:PS_WX_OUTPUT/art" | Out-Null
        $catalog=Get-Content "$project/CdnStaging/ps-art.json" -Raw | ConvertFrom-Json
        foreach ($entry in $catalog.files) {
            Copy-Item "$project/CdnStaging/art/$($entry.hash).bin" "$env:PS_WX_OUTPUT/art/"
        }
    }
    Copy-Item "$work/$stamp-art.json" "$env:PS_WX_OUTPUT/art-report.json"
    Set-Content "$root/Builds/WeChatLatest.txt" ([IO.Path]::GetFileName($env:PS_WX_OUTPUT)) -Encoding ascii
    Set-Content -LiteralPath $counter -Value $number -Encoding ascii
} finally { $lock.Dispose() }
