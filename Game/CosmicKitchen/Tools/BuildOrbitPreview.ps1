param([string]$Editor='D:/WorkSpace/GAPEN/Tools/Tuanjie/1.11.1/Editor',[string]$OutputPath='../../Builds/OrbitPreview',[string]$JourneyPath)
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $mono=Join-Path $Editor 'Data/MonoBleedingEdge'
    $output=$OutputPath
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    $art=(Resolve-Path Assets/Art/Resources).Path
    $resources=Get-ChildItem $art -Recurse -Include '*.png','*.jpg' -File | ForEach-Object {

        $name=$_.FullName.Substring($art.Length+1).Replace('\','/')
        "-resource:$($_.FullName),$name"
    }
    $resources+="-win32icon:Tools/CosmicKitchen.ico"
    $resources+="-resource:$art/KitchenRigs/Cast.json,Cast.json"
    $resources+="-resource:$art/CrewWalk/TrayMotion.json,CrewWalk/TrayMotion.json"
    foreach($file in 'Menu','Ingredients','Expedition'){
        $resources+="-resource:Assets/Configs/Resources/RestaurantConfig/$file.json,$file.json"
    }
    $rsp=Join-Path $output 'art.rsp'
    $resources | ForEach-Object { '"'+$_+'"' } | Set-Content -LiteralPath $rsp -Encoding utf8
    $source='Assets/Scripts/Restaurant'
    $exe="$output/CosmicKitchen.exe"
    & "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" -nologo -define:ORBIT_DESKTOP -target:winexe -out:$exe -r:System.Runtime.Serialization.dll -r:System.Web.Extensions.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "@$rsp" "$source/ProgressFile.cs" "$source/ServiceRules.cs" "$source/Diner.cs" "$source/Expedition.cs" "$source/StarRun.cs" "$source/StarSkills.cs" "$source/StarDraft.cs" "$source/StarCheckpoint.cs" "$source/StarCombat.cs" "$source/StarBoss.cs" "$source/StarView.cs" "$source/OrbitView.cs" "$source/CharacterMotion.cs" "$source/OrbitPanels.cs" "$source/ServiceFeedback.cs" "$source/PlayerKitchen.cs" "$source/KitchenTour.cs" "$source/TourBoard.cs" "$source/TourView.cs" Tools/TourPreviewChecks.cs "$source/ShipFlight.cs" "$source/RoomStyles.cs" Tools/OrbitDesktop.cs Tools/Journey.cs -resource:Tools/Replay.html,Replay.html
    if($LASTEXITCODE -ne 0){throw "Compilation failed"}
    $fixtures=New-Item -ItemType Directory -Path (Join-Path $output 'RegressionFixtures') -Force
    Copy-Item -LiteralPath 'Tools/Fixtures/preview-v2.json','Tools/Fixtures/preview-v2.json.bak' -Destination $fixtures.FullName
    $check=Start-Process -FilePath $exe -ArgumentList '--verify',('"{0}"' -f (Resolve-Path $output).Path) -WindowStyle Hidden -Wait -PassThru
    Get-Content "$output/PreviewCheck.txt"
    if($check.ExitCode -ne 0){throw "Preview check failed"}
    if($JourneyPath){
        $directory=(New-Item -ItemType Directory -Force -Path $JourneyPath).FullName
        $replay=Start-Process -FilePath $exe -ArgumentList '--journey',('"{0}"' -f $directory) -WindowStyle Hidden -PassThru
        $replay.WaitForExit()
        if($replay.ExitCode -ne 0){throw "Recording failed. Check $directory/PreviewCheck.txt"}
    }
} finally { Pop-Location }
