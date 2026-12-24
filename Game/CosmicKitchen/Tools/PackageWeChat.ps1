param([switch]$CheckRemote, [ValidateSet('WeChat-Jinjin','WeChat-Optimized')][string]$BuildName='WeChat-Optimized', [string]$Label)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$build = Join-Path $root "Builds/$BuildName"
$game = Join-Path $build 'minigame'
$projectFile = Join-Path $game 'project.config.json'
$kitFile = Join-Path $game 'wx-game-kit/config.json'
$project = Get-Content -LiteralPath $projectFile -Raw | ConvertFrom-Json
$kit = Get-Content -LiteralPath $kitFile -Raw | ConvertFrom-Json
$cdn = 'https://professional-lemur-d6cb0bad33167-1566952428.tcloudbaseapp.com/wxgame'
if ($project.compileType -ne 'game' -or $project.appid -cne 'wx4d0797dc944ba5d2' -or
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
if ($CheckRemote) {
    $tmp = [IO.Path]::GetTempFileName()
    try {
        Invoke-WebRequest -Uri $url -OutFile $tmp -TimeoutSec 300 -MaximumRedirection 0
        if ((Get-FileHash -LiteralPath $tmp).Hash -cne $hash) { throw 'Remote data mismatch' }
        "Verified $url"
    } finally { [IO.File]::Delete($tmp) }
    return
}
$output = Join-Path $root 'Builds/CloudBase/wxgame'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$dest = Join-Path $output $name
Copy-Item -LiteralPath $data.FullName -Destination $dest -Force
if ((Get-FileHash -LiteralPath $dest).Hash -cne $hash) { throw 'Upload copy mismatch' }
$project.setting.urlCheck = $true
$gameFile = Join-Path $game 'game.json'
$settings = Get-Content -LiteralPath $gameFile -Raw | ConvertFrom-Json -AsHashtable
$settings['openDataContext'] = 'friend-rank'
$rankDir = Join-Path $game 'friend-rank'
New-Item -ItemType Directory -Force -Path $rankDir | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot/FriendRank.js" -Destination "$rankDir/index.js" -Force
Copy-Item -LiteralPath "$PSScriptRoot/WeChatArt/FriendCakes.packed.png" -Destination "$rankDir/cakes.png" -Force
Copy-Item -LiteralPath "$PSScriptRoot/WeChatArt/HonorCharms.packed.png" -Destination "$rankDir/honors.png" -Force
$settings | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $gameFile -Encoding utf8NoBOM
$project | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $projectFile -Encoding utf8NoBOM
$cover = Join-Path $PSScriptRoot 'WeChatArt/JinjinSplash.packed.png'
$kit.loadingPage.materialConfig.backgroundImage = 'wx-game-kit/images/JinjinSplash.png'
Copy-Item -LiteralPath $cover -Destination (Join-Path $game $kit.loadingPage.materialConfig.backgroundImage) -Force
$kit.loadingPage.designWidth = 450
$kit.loadingPage.designHeight = 900
$kit.loadingPage.scaleMode = 'NO_BORDER'
# Drop only the redundant generated background, never the Unity resource.
$oldBackground = Join-Path $game 'wx-game-kit/images/background.jpg'
if ((Test-Path -LiteralPath $oldBackground) -and
    ((Get-FileHash -LiteralPath $oldBackground).Hash -eq (Get-FileHash -LiteralPath "$root/Game/CosmicKitchen/Assets/Art/Resources/JinjinLoading.jpg").Hash)) {
    Remove-Item -LiteralPath $oldBackground
}
$kit.loadingPage.iconConfig.visible = $false
if (!$Label -and (Test-Path "$build/version.txt")) { $Label=(Get-Content "$build/version.txt" -Raw).Trim() }
if ($Label) {
    $kit.loadingPage.textConfig.downloadingText = @("正在加载资源  $Label")
    $kit.loadingPage.textConfig.initText = "初始化中  $Label"
    Set-Content "$build/version.txt" $Label -Encoding utf8NoBOM
}
$kit | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $kitFile -Encoding utf8NoBOM
@(
    '宇宙厨房 · 微信小游戏真机预览'
    $Label
    "AppID  $($project.appid)"
    "上传文件  $dest"
    "目标网址  $url"
    "字节数  $($data.Length)"
    "SHA256  $hash"
    "微信 downloadFile 合法域名  $(([Uri]$cdn).GetLeftPart([UriPartial]::Authority))"
    '将文件上传到静态托管根目录下的 wxgame 文件夹，保留原文件名。无需替换网页首页。'
    "在微信开发者工具中导入本目录下的 minigame。上传后运行 PackageWeChat.ps1 -BuildName $BuildName -CheckRemote 校验内容。"
) | Set-Content -LiteralPath (Join-Path $build 'README.txt') -Encoding utf8BOM
Get-Content -LiteralPath (Join-Path $build 'README.txt')
