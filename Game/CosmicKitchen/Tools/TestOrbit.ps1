param([string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor',[string]$LegacyPreview='Tools/Fixtures/preview-v2.json')
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $mono=Join-Path $Editor 'Data/MonoBleedingEdge'
    $dotnet=Join-Path $mono 'bin/mono.exe'
    $compiler=Join-Path $mono 'lib/mono/4.5/csc.exe'
    $refs=Get-ChildItem "$Editor/Data/Managed/UnityEngine" -Filter 'UnityEngine*.dll' | ForEach-Object { '-r:'+$_.FullName }
    $refs+=@("-r:Library/ScriptAssemblies/UnityEngine.UI.dll","-r:$Editor/Data/Managed/UnityEditor.dll","-r:$mono/lib/mono/4.5/Facades/netstandard.dll")
    New-Item -ItemType Directory -Force -Path Library | Out-Null
    & $dotnet $compiler -nologo -target:library -out:Library/OrbitCheck.dll $refs Assets/Scripts/Restaurant/*.cs Assets/Scripts/Startup/*.cs Assets/Editor/OrbitBuild.cs Assets/Editor/KitchenRig.cs Assets/Editor/RestaurantBuilder.cs Assets/Editor/RigScreenCheck.cs
    if($LASTEXITCODE -ne 0){ throw 'Engine assembly compilation failed' }
    & node Tools/CheckRestaurantRigs.mjs
    if($LASTEXITCODE -ne 0){throw 'Rig checks failed'}
    & $dotnet $compiler -nologo -optimize+ -r:System.Web.Extensions.dll -out:Library/DinerCheck.exe Assets/Scripts/Restaurant/ProgressFile.cs Assets/Scripts/Restaurant/ServiceRules.cs Assets/Scripts/Restaurant/TourBoard.cs Assets/Scripts/Restaurant/KitchenTour.cs Assets/Scripts/Restaurant/Diner.cs Assets/Scripts/Restaurant/Expedition.cs Assets/Scripts/Restaurant/StarRun.cs Assets/Scripts/Restaurant/StarSkills.cs Assets/Scripts/Restaurant/StarDraft.cs Assets/Scripts/Restaurant/StarCheckpoint.cs Assets/Scripts/Restaurant/StarCombat.cs Assets/Scripts/Restaurant/StarBoss.cs Assets/Scripts/Restaurant/DayService.cs Assets/Scripts/Restaurant/DayCrew.cs Tools/DayServiceChecks.cs Tools/DinerCheck.cs Tools/TourChecks.cs Tools/StarChecks.cs Tools/ProgressChecks.cs
    if($LASTEXITCODE -ne 0){ throw 'Tests did not compile' }
    if($LegacyPreview){
        & $dotnet $compiler -nologo -r:System.Web.Extensions.dll -r:System.Runtime.Serialization.dll -r:Library/DinerCheck.exe -out:Library/CheckPreviewSave.exe Tools/CheckPreviewSave.cs
        if($LASTEXITCODE){throw 'Preview migration check could not compile'}
        $samples=@($LegacyPreview)
        if(Test-Path -LiteralPath "$LegacyPreview.bak"){$samples+="$LegacyPreview.bak"}
        & $dotnet Library/CheckPreviewSave.exe $samples
        if($LASTEXITCODE){throw 'Preview save migration failed'}
    }
    & $dotnet Library/DinerCheck.exe
    if($LASTEXITCODE -ne 0){ throw 'Simulation failed' }
} finally { Pop-Location }
