param(
    [string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor/Tuanjie.exe',
    [string]$Python='python',
    [ValidateRange(1,999999)][int]$BuildNumber=16,
    [switch]$PackageOnly
)
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot
$work=[IO.Path]::GetFullPath("$tools/../Builds/AsyncTrial-$($BuildNumber.ToString('000'))")
$project="$work/Game"
$env:PS_WX_NODE=(Get-Command node.exe).Source
$config=(& node "$tools/WeChatTarget.mjs") | ConvertFrom-Json
if (!$config.cdn) {throw 'Missing target'}
$env:PS_WX_APP=$config.app
$env:PS_WX_CDN=$config.cdn
$env:PS_WX_OUTPUT="$work/Export"
function Invoke-BundleEditor([string]$step,[string]$flags) {
    $log="$work/$step.log"
    $process=Start-Process -FilePath $Editor -ArgumentList "-batchmode -nographics -forgetProjectPath -projectPath `"$project`" -buildTarget MiniGame -minigamesubplatform weixin $flags -logFile `"$log`"" -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode) {throw "Failed at $step. See $log"}
}
if (!$PackageOnly) {
    if (Test-Path $work) {throw "Preserve the previous directory before building again: $work"}
    & $Python "$tools/DeepLocal/stage.py" $Editor --bundles $BuildNumber
    if ($LASTEXITCODE) {throw 'Lossless preparation failed'}
    Invoke-BundleEditor import '-quit'
    & $Python "$PSScriptRoot/prepare.py" $BuildNumber
    if ($LASTEXITCODE) {throw 'Bundle preparation failed'}
    Invoke-BundleEditor build '-quit -executeMethod WXExport.Build'
    Copy-Item "$PSScriptRoot/OfflinePrefs.cs.txt" "$project/Assets/Scripts/OfflinePrefs.cs"
    Copy-Item "$PSScriptRoot/ABChecks.cs.txt" "$project/Assets/Editor/ABChecks.cs"
    Invoke-BundleEditor check '-executeMethod ABChecks.Run'
    Invoke-BundleEditor saved '-executeMethod ABChecks.Saved'
}
foreach ($marker in 'WX EXPORT OK','LOCAL ATLAS OK','BUNDLES OK') {
    if (!(Select-String -LiteralPath "$work/build.log" -SimpleMatch $marker -Quiet)) {throw "Missing $marker"}
}
if (!(Select-String -LiteralPath "$work/check.log" -SimpleMatch 'AB CHECK OK' -Quiet)) {throw 'Bundle checks failed'}
if (!(Select-String -LiteralPath "$work/saved.log" -SimpleMatch 'AB SAVE OK' -Quiet)) {throw 'Saved game checks failed'}
$catalog=Get-Content "$project/CdnStaging/ps-art.json" -Raw|ConvertFrom-Json
& "$tools/PackageWeChat.ps1" -Label $catalog.label
[IO.Directory]::CreateDirectory("$work/Symbols") | Out-Null
foreach ($file in Get-ChildItem -LiteralPath "$work/Export/minigame" -File -Filter '*.symbols.unityweb*') {
    Move-Item -LiteralPath $file.FullName -Destination "$work/Symbols"
}
Copy-Item "$work/libwebp-1.6.0/COPYING" "$work/Export/minigame/libwebp-LICENSE.txt"
Copy-Item "$project/CdnStaging/ps-art.json" "$work/Export/minigame/"
Copy-Item "$work/report.json" "$work/Export/art-report.json"
[IO.Directory]::CreateDirectory("$work/Export/art") | Out-Null
foreach ($item in $catalog.files) {
    Copy-Item "$project/CdnStaging/art/$($item.hash).bin" "$work/Export/art/"
}
& node "$PSScriptRoot/measure.mjs" $work
if ($LASTEXITCODE) {throw 'Measurement failed'}
& $Python "$PSScriptRoot/package.py" $BuildNumber
if ($LASTEXITCODE) {throw 'Zip failed'}
