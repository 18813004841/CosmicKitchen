param(
    [string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor/Tuanjie.exe',
    [string]$Report,
    [string]$Python="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe",
    [string]$Sdk=$env:CK_WX_SDK,
    [int]$ReleasePid=0
)
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/..").Path
$root=(Resolve-Path "$src/../..").Path
if (!$Sdk) { $Sdk="$root/Builds/WXBuild/SDK" }
if (!(Test-Path "$Sdk/Editor/WXConvertCore.cs")) { throw 'Set CK_WX_SDK to the WeChat SDK directory' }
$node=Get-Command node.exe -ErrorAction SilentlyContinue
if (!$node) {
    $env:Path+=";$env:ProgramFiles/Tuanjie/Tuanjie AI/Tuanjie Cowork/cli/bin/win32-x64"
}
$env:CK_NODE=(Get-Command node.exe).Source
$work=[IO.Path]::GetFullPath("$root/Builds/Optimization/WXOptimized")
$project="$work/Game/CosmicKitchen"
New-Item -ItemType Directory -Force -Path $project | Out-Null
$lock=[IO.File]::Open("$work/build.lock",'OpenOrCreate','ReadWrite','None')
try {
    $releaseLock="$root/Builds/Releases/release.lock"
    if ((Test-Path $releaseLock) -and [int](Get-Content $releaseLock -Raw) -ne $ReleasePid) {
        throw 'Release workflow is busy. Use the release window to resume.'
    }
    foreach ($dir in @($work,"$work/Game",$project)) {
        if ((Get-Item -LiteralPath $dir).LinkType) { throw "Linked staging path: $dir" }
    }
    if ((Test-Path "$project/Temp/TuanjieLockfile") -or (Test-Path "$project/Temp/UnityLockfile")) {
        throw "Staging editor is already open: $project"
    }
    $pack="$root/.agents/skills/cosmic-kitchen-art/scripts/pack.py"
    $sourceArt="$src/Assets/Art/Resources"
    $key=@((Get-FileHash -LiteralPath $pack).Hash
        foreach ($png in (Get-ChildItem $sourceArt -Recurse -File -Filter '*.png' | Sort-Object FullName)) {
            $png.FullName + ':' + (Get-FileHash -LiteralPath $png.FullName).Hash
        }
    ) -join "`n"
    $cache="$work/art-cache.json"
    if (!$Report -and (Test-Path $cache)) {
        $last=Get-Content $cache -Raw | ConvertFrom-Json
        if ($last.key -ceq $key -and (Test-Path -LiteralPath $last.report)) {
            $Report=$last.report
            Write-Host 'Reusing unchanged art'
        }
    }
    if (!$Report) {
        Write-Host 'Optimizing art...'
        $result=& $Python $pack --all
        if ($LASTEXITCODE) { throw 'Art optimization failed' }
        $Report=Join-Path $result[0] 'report.json'
    }
    Write-Host "Art report: $Report"
    $Report=(Resolve-Path -LiteralPath $Report).Path
    $batch=Split-Path $Report
    $rows=(Get-Content -Raw -LiteralPath $Report | ConvertFrom-Json).files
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
            if ($resolved -ne [IO.Path]::GetFullPath("$work/Game/CosmicKitchen/$part") -or
                (Get-Content "$work/generated-stage" -Raw).Trim() -cne 'Disposable WeChat build inputs') {
                throw "Unrecognized staging directory: $dest"
            }
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
        Copy-Item -LiteralPath "$src/$part" -Destination $dest -Recurse
    }
    $versionLine=Select-String -LiteralPath "$project/ProjectSettings/ProjectSettings.asset" -Pattern '^\s*bundleVersion:\s*(\d+\.\d+\.\d+)\s*$'
    if (!$versionLine) { throw 'Expected a game version such as 0.1.0' }
    $version=$versionLine.Matches[0].Groups[1].Value
    $counter="$PSScriptRoot/WeChatBuild.txt"
    $number=1 + [int](Get-Content -LiteralPath $counter -Raw)
    $label="v$version (Build {0:D3})" -f $number
    Write-Host $label
    $art="$project/Assets/Art/Resources"
    Copy-Item "$PSScriptRoot/WeChatPacks.cs" "$project/Assets/Scripts/Restaurant/"
    & $Python "$PSScriptRoot/WeChatFont.py" "$project/Assets"
    if ($LASTEXITCODE) { throw 'WeChat font generation failed' }
    Copy-Item "$PSScriptRoot/NotoSC-OFL.txt" "$art/NotoSC-OFL.txt"
    Set-Content -LiteralPath "$art/WeChatBuildLabel.txt" -Value $label -Encoding utf8NoBOM -NoNewline
    $images=Get-ChildItem -LiteralPath $art -Filter '*.png' -File -Recurse
    # Keep existing bundle addresses. Only the disposable stage receives the active art.
    $theme=Get-Content "$project/Assets/Scripts/Restaurant/SpringFestival.cs" -Raw
    if ($theme -cnotmatch 'public static readonly bool SpringFestival\s*=\s*(true|false);') {
        throw 'Cannot determine the SpringFestival setting'
    }
    $spring=$Matches[1] -eq 'true'
    $variants='DinerLobby.png','CrewClipboard.png','MenuBoard.png','DayGuests.png','NobleDuke.png','DinerStaffA.png','DinerStaffB.png'
    foreach ($file in $images) {
        $rel=[IO.Path]::GetRelativePath($art,$file.FullName).Replace('\','/')
        $row=@($rows.Where({$_.source -ceq $rel -and $_.output -ceq "Resources/$rel.bytes"}))
        if ($row.Count -ne 1 -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne $row[0].sha256) {
            throw "Missing or stale art report: $rel"
        }
        $packed=Get-Item -LiteralPath "$batch/Resources/$rel.bytes"
        if ($packed.Length -ne $row[0].after) { throw "Invalid packed file: $rel" }
        $key=$rel
        if ((!$spring -and $rel -match '^Stars/RecruitSpring([AB]|Back)\.png$') -or
            ($spring -and $rel -match '^Stars/(Recruit(Back|Luma|Yan|Jinjin|Bobo|AuntGu|Motuan|Rongqiu|Taoyu)|UpgradeLuma)\.png$')) {
            $key=$null
        } elseif ($rel.StartsWith('Spring') -and $rel.Substring(6) -in $variants) {
            $key=if ($spring) { $rel.Substring(6) } else { $null }
        } elseif (($spring -and $rel -in $variants) -or (!$spring -and $rel -in 'SpringFestival.png','SpringSky.png','SpringCouplets.png')) {
            $key=$null
        }
        if ($key) { Copy-Item -LiteralPath $packed.FullName -Destination "$art/$key.bytes" }
        Rename-Item -LiteralPath ($file.FullName+'.meta') -NewName ($file.Name+'.meta~')
        Rename-Item -LiteralPath $file.FullName -NewName ($file.Name+'.source~')
    }
    # Only move files inside the disposable staging copy. Keep Unity GUIDs for audio.
    $deferred="$project/Assets/CKDeferred"
    function Move-KitchenPackInput([string]$path,[string]$group) {
        $folder=New-Item -ItemType Directory -Force -Path "$deferred/$group"
        Move-Item -LiteralPath $path -Destination $folder.FullName
        if (Test-Path -LiteralPath "$path.meta") { Move-Item -LiteralPath "$path.meta" -Destination $folder.FullName }
    }
    foreach($name in 'DinerStaffA','DinerStaffB','DinerLedger','DinerLobby','DinerStations','DinerMenu','DinerDorm','DinerTrophy','DinerOpen') {
        Move-KitchenPackInput "$art/$name.png.bytes" 'lobby'
    }
    Move-KitchenPackInput "$art/MenuBoard.png.bytes" 'menu'
    $menu=(Get-Content "$project/Assets/Configs/Resources/RestaurantConfig/Menu.json" -Raw | ConvertFrom-Json).rows
    $starters='salad','burger','pizza','ramen','moon_potato_soup'
    $initialFoods=($menu | Where-Object id -in $starters).ingredients.ingredientId
    foreach($dish in ($menu | Where-Object id -notin $starters)) {
        if ($dish.icon -notmatch '^Restaurant/Orders/[a-zA-Z0-9_]+$') { throw "Unexpected recipe icon: $($dish.icon)" }
        Move-KitchenPackInput "$art/$($dish.icon).png.bytes" 'menu'
    }
    $pantry=(Get-Content "$project/Assets/Configs/Resources/RestaurantConfig/Ingredients.json" -Raw | ConvertFrom-Json).rows
    foreach($food in ($pantry | Where-Object id -notin $initialFoods)) {
        if ($food.icon -notmatch '^Restaurant/Ingredients/[a-zA-Z0-9_]+$') { throw "Unexpected ingredient icon: $($food.icon)" }
        Move-KitchenPackInput "$art/$($food.icon).png.bytes" 'menu'
    }
    foreach($file in Get-ChildItem "$art/Stars" -Filter '*.png.bytes') {
        if ($file.Name -notin 'RecruitSpark.png.bytes','RecruitHalo.png.bytes') {
            Move-KitchenPackInput $file.FullName 'crew'
        }
    }
    function Select-KitchenMusic([string]$group,[string]$regular,[string]$seasonal) {
        $audio="$project/Assets/Audio/Resources"
        $selected,$inactive=$regular,$seasonal
        if ($spring -and (Test-Path -LiteralPath "$audio/$seasonal")) {
            $selected,$inactive=$seasonal,$regular
        } elseif ($spring) {
            Write-Warning "Missing $seasonal. Using $regular for $group."
        }
        Move-KitchenPackInput "$audio/$selected" $group
        # Exclude the other track from the startup data in this disposable copy.
        foreach ($file in $inactive,"$inactive.meta") {
            if (Test-Path -LiteralPath "$audio/$file") {
                Rename-Item -LiteralPath "$audio/$file" -NewName "$file~"
            }
        }
    }
    Select-KitchenMusic 'homebgm' 'PicnicOrbit.wav' 'SpringClementine.ogg'
    Select-KitchenMusic 'daybgm' 'BounceBean-Full-Loop.ogg' 'SpringFolkChinese.ogg'
    Add-Content "$project/Assets/csc.rsp" "`n-define:CK_PACKED_ART`n-define:CK_WX_PACKS" -Encoding utf8NoBOM
    Copy-Item "$PSScriptRoot/WXExport.cs" "$project/Assets/Editor/"
    New-Item -ItemType Directory -Force -Path "$project/Assets/Plugins/WebGL" | Out-Null
    Copy-Item "$PSScriptRoot/WeChatProgress.jslib","$PSScriptRoot/WeChatProgress.jslib.meta" "$project/Assets/Plugins/WebGL/"
    Copy-Item "$PSScriptRoot/WeChatPacks.jslib" "$project/Assets/Plugins/WebGL/"
    $pkg="$project/Packages"
    $target="$pkg/com.qq.weixin.minigame"
    New-Item -ItemType Directory -Path $target | Out-Null
    Get-ChildItem -LiteralPath $Sdk -Force | Where-Object Name -ne '.git' | Copy-Item -Destination $target -Recurse
    $manifest=Get-Content "$pkg/manifest.json" -Raw | ConvertFrom-Json -AsHashtable
    $manifest.dependencies['com.qq.weixin.minigame']='file:com.qq.weixin.minigame'
    $manifest | ConvertTo-Json -Depth 30 | Set-Content "$pkg/manifest.json" -Encoding utf8NoBOM
    $env:CK_WX_OUTPUT="$root/Builds/WeChat-Optimized"
    Write-Host "Building $($images.Count) textures. Log: $log"
    for ($attempt=1; $attempt -le 2; $attempt++) {
        $process=Start-Process -FilePath $Editor -ArgumentList "-batchmode -nographics -quit -forgetProjectPath -projectPath `"$project`" -buildTarget MiniGame -minigamesubplatform weixin -executeMethod WXExport.Build -logFile `"$log`"" -WindowStyle Hidden -PassThru
        $process.WaitForExit()
        if (!$process.ExitCode -and (Select-String -LiteralPath $log -SimpleMatch 'WX EXPORT OK' -Quiet)) { break }
        # The first import can finish before the SDK registers its subplatform.
        if ($attempt -eq 1 -and (Select-String -LiteralPath $log -SimpleMatch 'BuildProfile.subtarget: WeChat is not Unknown platform!' -Quiet)) {
            $log="$work/$stamp-retry.log"
            Write-Host "Reopening imported WeChat project. Log: $log"
            continue
        }
        throw "Export failed: $log"
    }
    @{key=$key; report=$Report} | ConvertTo-Json | Set-Content $cache
    & "$PSScriptRoot/PackageWeChat.ps1" -BuildName WeChat-Optimized -Label $label
    Set-Content -LiteralPath $counter -Value $number -Encoding ascii
} finally { $lock.Dispose() }
