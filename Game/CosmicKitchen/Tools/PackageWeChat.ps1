param([switch]$CheckRemote)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$build = Join-Path $root 'Builds/WeChat-Jinjin'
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
if ($data.Length -ne $kit.launch.data.fileSize) { throw 'Data length mismatch' }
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
$project | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $projectFile -Encoding utf8NoBOM
$cover = Join-Path $root 'Game/CosmicKitchen/Assets/Art/Resources/JinjinLoading.jpg'
Copy-Item -LiteralPath $cover -Destination (Join-Path $game $kit.loadingPage.materialConfig.backgroundImage) -Force
$kit.loadingPage.iconConfig.visible = $false
$kit | ConvertTo-Json -Depth 40 | Set-Content -LiteralPath $kitFile -Encoding utf8NoBOM
@(
    '宇宙厨房 · 微信小游戏真机预览'
    "AppID  $($project.appid)"
    "上传文件  $dest"
    "目标网址  $url"
    "字节数  $($data.Length)"
    "SHA256  $hash"
    "微信 downloadFile 合法域名  $(([Uri]$cdn).GetLeftPart([UriPartial]::Authority))"
    '将文件上传到静态托管根目录下的 wxgame 文件夹，保留原文件名。无需替换网页首页。'
    '在微信开发者工具中导入本目录下的 minigame。上传后运行 PackageWeChat.ps1 -CheckRemote 校验内容。'
) | Set-Content -LiteralPath (Join-Path $build 'README.txt') -Encoding utf8BOM
Get-Content -LiteralPath (Join-Path $build 'README.txt')
