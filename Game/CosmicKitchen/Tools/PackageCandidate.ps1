param(
    [string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor',
    [string]$BuildToolsVersion='34.0.0',
    [ValidateSet("Release","Dungeon")][string]$Channel="Release"
)
$ErrorActionPreference='Stop'
$src=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$root=[IO.Path]::GetFullPath((Join-Path $src '../../Builds/Optimization'))
$release=Join-Path $root $Channel
$proof=Join-Path $root $(if($Channel -eq 'Release'){'Evidence'}else{'DungeonEvidence'})
New-Item -ItemType Directory -Force -Path $release,$proof | Out-Null
$apk=Join-Path $root 'Android/Builds/Android/CosmicKitchen-arm64.apk'
$win=Join-Path $root 'Windows/Builds/Orbit'
$preview=Join-Path $root 'OrbitPreview'
$tools=Join-Path $Editor "Data/PlaybackEngines/AndroidPlayer/SDK/build-tools/$BuildToolsVersion"
$javaHome=$env:JAVA_HOME
try {
    $env:JAVA_HOME=(Resolve-Path (Join-Path $Editor 'Data/PlaybackEngines/AndroidPlayer/OpenJDK')).Path
    & (Join-Path $tools 'apksigner.bat') verify --verbose --print-certs $apk | Set-Content "$proof/signature.txt"
    if($LASTEXITCODE){throw 'Android signature did not verify'}
    & (Join-Path $tools 'aapt.exe') dump badging $apk | Set-Content "$proof/package.txt"
    if($LASTEXITCODE -or !(Select-String -LiteralPath "$proof/package.txt" -SimpleMatch 'arm64-v8a')){throw 'APK ABI mismatch'}
} finally { $env:JAVA_HOME=$javaHome }
foreach($platform in 'Android','Windows'){
    $staged=Join-Path $root "$platform/Game/CosmicKitchen"
    $latest=Get-ChildItem (Join-Path $root $platform) -Filter 'build-*.log' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if(!$latest -or !(Select-String -LiteralPath $latest.FullName -SimpleMatch 'ORBIT VALIDATED') -or
        !(Select-String -LiteralPath $latest.FullName -SimpleMatch 'return code 0')){throw "$platform validation incomplete"}
    $artifact=if($platform -eq 'Android'){$apk}else{Join-Path $win 'CosmicKitchen_Data/Managed/Assembly-CSharp.dll'}
    if((Get-Item $artifact).LastWriteTimeUtc -lt $latest.CreationTimeUtc){throw "Stale $platform package"}
    Select-String -LiteralPath $latest.FullName -Pattern 'ORBIT VALIDATED|return code 0|Build completed with a result' |
        Select-Object -ExpandProperty Line | Set-Content (Join-Path $proof "$platform.log")
    foreach($subdir in 'Assets/Scripts','Assets/Editor','Assets/Configs','Assets/Scenes'){
        foreach($file in Get-ChildItem -LiteralPath (Join-Path $src $subdir) -File -Recurse){
            $rel=$file.FullName.Substring($src.Length+1)
            $copy=Join-Path $staged $rel
            if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash){throw "Rebuild $platform after $rel changed"}
        }
    }
}
if(!(Select-String -LiteralPath "$preview/PreviewCheck.txt" -Pattern '^PASS$') -or
    !(Select-String -LiteralPath "$root/test.log" -Pattern '^PASS$')){throw 'Run TestOrbit and BuildOrbitPreview before packaging'}
$log=Join-Path $root 'Windows/smokeGraphics.log'
$player=Start-Process -FilePath (Join-Path $win 'CosmicKitchen.exe') -WindowStyle Hidden -ArgumentList @('-batchmode','-starSmoke','-logFile',('"{0}"' -f $log)) -PassThru
if(!$player.WaitForExit(90000) -or $player.ExitCode -or !(Select-String -LiteralPath $log -SimpleMatch 'STAR SMOKE PASS')){throw 'Windows smoke test failed'}
Copy-Item -LiteralPath $apk -Destination $release
Copy-Item -LiteralPath "$preview/CosmicKitchen.exe" -Destination "$release/CosmicKitchen-Preview.exe"
Copy-Item -LiteralPath "$preview/PreviewCheck.txt","$preview/StarCombat.txt","$root/test.log",$log -Destination $proof
Copy-Item -Path "$src/Library/OrbitEvidence/*.csv" -Destination $proof
Compress-Archive -Path "$win/*" -DestinationPath "$release/CosmicKitchen-Windows.zip" -Force
$bundle=[IO.Compression.ZipFile]::OpenRead("$release/CosmicKitchen-Windows.zip")
try{
    foreach($required in 'CosmicKitchen.exe','TuanjiePlayer.dll','CosmicKitchen_Data/Managed/Assembly-CSharp.dll'){
        if(!$bundle.GetEntry($required)){throw "Missing $required in ZIP"}
    }
} finally { $bundle.Dispose() }
$files=Get-ChildItem $release -File | Where-Object Extension -in '.apk','.exe','.zip'
$hashes=foreach($f in $files){(Get-FileHash $f.FullName).Hash+'  '+$f.Name}
$hashes | Set-Content "$release/SHA256.txt"
$hashes
