param([string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor')
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $mono=Join-Path $Editor 'Data/MonoBleedingEdge'
    $dotnet=Join-Path $mono 'bin/mono.exe'
    $compiler=Join-Path $mono 'lib/mono/4.5/csc.exe'
    $refs=Get-ChildItem "$Editor/Data/Managed/UnityEngine" -Filter 'UnityEngine*.dll' | ForEach-Object { '-r:'+$_.FullName }
    $refs+=@("-r:Library/ScriptAssemblies/UnityEngine.UI.dll","-r:$Editor/Data/Managed/UnityEditor.dll","-r:$mono/lib/mono/4.5/Facades/netstandard.dll")
    New-Item -ItemType Directory -Force -Path Library | Out-Null
    & $dotnet $compiler -nologo -define:UNITY_EDITOR -target:library -out:Library/OrbitCheck.dll $refs Assets/Scripts/Restaurant/*.cs Assets/Scripts/Startup/*.cs Assets/Editor/*.cs
    if($LASTEXITCODE){throw 'Engine assembly compilation failed'}
    & node Tools/CheckRestaurantRigs.mjs
    if($LASTEXITCODE){throw 'Character rig checks failed'}
    & $dotnet $compiler -nologo -optimize+ -r:System.Web.Extensions.dll -out:Library/DinerCheck.exe Assets/Scripts/Restaurant/ProgressFile.cs Assets/Scripts/Restaurant/Diner.cs Assets/Scripts/Restaurant/Expedition.cs Assets/Scripts/Restaurant/DayService.cs Assets/Scripts/Restaurant/DayCrew.cs Tools/DayServiceChecks.cs Tools/DinerCheck.cs
    if($LASTEXITCODE){throw 'Tests did not compile'}
    & $dotnet Library/DinerCheck.exe
    if($LASTEXITCODE -ne 0){ throw 'Simulation failed' }
} finally { Pop-Location }
