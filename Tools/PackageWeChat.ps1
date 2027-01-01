param([Parameter(Mandatory)][string]$Label)
$ErrorActionPreference='Stop'
$build=$env:PS_WX_OUTPUT
if (!$build) { throw 'Run BuildWeChat.ps1 to select the export directory' }
$game = Join-Path $build 'minigame'
$projectFile = Join-Path $game 'project.config.json'
$kitFile = Join-Path $game 'wx-game-kit/config.json'
$project = Get-Content -LiteralPath $projectFile -Raw | ConvertFrom-Json
$kit = Get-Content -LiteralPath $kitFile -Raw | ConvertFrom-Json
$cdn=$env:PS_WX_CDN
if ($project.compileType -ne 'game' -or $project.appid -cne $env:PS_WX_APP -or
    $project.appid -cne $kit.project.app.appID) { throw 'Check WeChat AppID and game type' }
if ($kit.network.dataFileCDN.TrimEnd('/') -cne $cdn -or $kit.launch.data.subPrefix -or
    $kit.launch.data.loadFromSubpackage -or $kit.launch.data.fileMD5 -notmatch '^[0-9a-f]{16,32}$') {
    throw 'Unexpected WXGameKit data configuration'
}
$name = $kit.launch.data.fileMD5 + '.data.bin'
$data = Get-Item -LiteralPath (Join-Path $build "webgl/$name")
$expected = if ($kit.launch.data.isCompressed) { $kit.launch.data.optFileSize } else { $kit.launch.data.fileSize }
if ($data.Length -ne $expected) { throw 'Data length mismatch' }
if ($kit.launch.data.isCompressed) {
    & node -e "const raw=require('zlib').brotliDecompressSync(require('fs').readFileSync(process.argv[1])); if(raw.length!==Number(process.argv[2]) || !raw.toString('ascii',0,17).startsWith('TuanjieWebData')) process.exit(1)" $data.FullName $kit.launch.data.fileSize
    if ($LASTEXITCODE) { throw 'Brotli verification failed' }
}
$hash = (Get-FileHash -LiteralPath $data.FullName -Algorithm SHA256).Hash
$url = "$cdn/$name"
$project.setting.urlCheck = $true
$project | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $projectFile -Encoding utf8NoBOM
$kit.loadingPage.textConfig.downloadingText = @("正在加载资源  $Label")
$kit.loadingPage.textConfig.initText = "初始化中  $Label"
$kit.develop.monitor.showSuggestModal=$false
$kit.develop.monitor.showResultAfterLaunch=$false
$kit | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $kitFile -Encoding utf8NoBOM
Set-Content "$build/version.txt" $Label -Encoding utf8NoBOM
Write-Host "$url  $($data.Length) bytes  SHA256 $hash"
