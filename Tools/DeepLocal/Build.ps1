param([string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor/Tuanjie.exe')
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot
$work=[IO.Path]::GetFullPath("$tools/../Builds/DeepLocal")
$project="$work/Game"
$env:PS_WX_NODE=(Get-Command node.exe).Source
$targetConfig=(& node "$tools/WeChatTarget.mjs") | ConvertFrom-Json
$env:PS_WX_APP=$targetConfig.app
$env:PS_WX_CDN=$targetConfig.cdn
$env:PS_WX_OUTPUT="$work/Export"
if (Test-Path "$work/Export/version.txt") {throw 'Existing local export. Preserve it before rebuilding.'}
foreach ($attempt in 1,2) {
    $log="$work/build-$attempt.log"
    $process=Start-Process -FilePath $Editor -ArgumentList "-batchmode -nographics -quit -forgetProjectPath -projectPath `"$project`" -buildTarget MiniGame -minigamesubplatform weixin -executeMethod WXExport.Build -logFile `"$log`"" -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if (!$process.ExitCode -and (Select-String -LiteralPath $log -SimpleMatch 'WX EXPORT OK' -Quiet)) {break}
    if ($attempt -eq 1 -and (Select-String -LiteralPath $log -SimpleMatch 'BuildProfile.subtarget: WeChat is not Unknown platform!' -Quiet)) {continue}
    Get-Content $log -Tail 12
    throw "Export failed: $log"
}
if (!(Select-String -LiteralPath $log -SimpleMatch 'LOCAL ATLAS OK' -Quiet)) {throw 'Atlas scene check missing'}
& "$tools/PackageWeChat.ps1" -Label 'LOCAL LOSSLESS'
Copy-Item "$work/libwebp-1.6.0/COPYING" "$work/Export/minigame/libwebp-LICENSE.txt"
