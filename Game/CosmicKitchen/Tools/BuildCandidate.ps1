param(
    [ValidateSet('Android','Windows')][string]$Target='Android',
    [string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor',
    [switch]$ValidateOnly
)
$ErrorActionPreference='Stop'
$src=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$root=[IO.Path]::GetFullPath((Join-Path $src "../../Builds/Optimization/$Target"))
$project=Join-Path $root 'Game/CosmicKitchen'
$log=Join-Path $root ("build-" + (Get-Date -Format yyyyMMdd-HHmmss) + ".log")
New-Item -ItemType Directory -Force -Path $project | Out-Null
# Reuse the import cache, but never open the user's working project in batch mode.
foreach($part in 'Assets','Packages','ProjectSettings'){
    $source=Join-Path $src $part
    $dest=Join-Path $project $part
    if(![IO.Path]::GetFullPath($dest).StartsWith($project+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "Invalid staging path"}
    if(Test-Path $dest){
        if((Get-Item -LiteralPath $dest).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refusing to move a linked directory"}
        $backup=Join-Path $root ('Snapshots/'+(Get-Date -Format yyyyMMdd-HHmmssfff)+'/'+$part)
        New-Item -ItemType Directory -Path (Split-Path $backup) -Force | Out-Null
        Move-Item -LiteralPath $dest -Destination $backup
    }
    Copy-Item -LiteralPath $source -Destination $dest -Recurse
}
$method=if($ValidateOnly){'Validate'}else{$Target}
$platform=if($Target -eq 'Android'){'Android'}else{'Win64'}
$process=Start-Process -FilePath (Join-Path $Editor 'Tuanjie.exe') -ArgumentList @('-batchmode','-nographics','-quit','-forgetProjectPath','-projectPath',('"{0}"' -f $project),'-buildTarget',$platform,'-executeMethod',"OrbitBuild.$method",'-logFile',('"{0}"' -f $log)) -WindowStyle Hidden -PassThru
$process.WaitForExit()
Get-Content -LiteralPath $log -Tail 15
if($process.ExitCode -ne 0 -or !(Select-String -Path $log -SimpleMatch 'ORBIT VALIDATED')){throw "Build failed. Check $log"}
if(!$ValidateOnly){
    $name=if($Target -eq 'Android'){'Android/CosmicKitchen-arm64.apk'}else{'Orbit/CosmicKitchen.exe'}
    $output=Join-Path $root "Builds/$name"
    Get-FileHash -LiteralPath $output
}
