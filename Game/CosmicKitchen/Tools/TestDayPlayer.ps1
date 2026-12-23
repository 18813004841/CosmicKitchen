param(
    [int]$Width=504,
    [int]$Height=980,
    [switch]$NoScreens,
    [switch]$Cutout
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../../Builds/Optimization/Windows')).Path
$player=Join-Path $root 'Builds/Orbit/CosmicKitchen.exe'
$suffix=if($Cutout){'-Cutout'}else{''}
$directory=(New-Item -ItemType Directory -Force -Path (Join-Path $root "Day-$Width-$Height$suffix")).FullName
$log=Join-Path $directory 'DaySmoke.log'
$options=@('-batchmode','-daySmoke','-screen-fullscreen','0','-screen-width',"$Width",'-screen-height',"$Height",'-logFile',('"{0}"' -f $log))
if($Cutout){$options+='-dayCutout'}
if($NoScreens){$options+='-nographics'}else{$options+=@('-dayScreens',('"{0}"' -f $directory))}
$process=Start-Process -FilePath $player -ArgumentList $options -WindowStyle Hidden -PassThru
if(!$process.WaitForExit(90000)){throw "Player did not exit. Check $log"}
Select-String -LiteralPath $log -Pattern 'DAY SCREEN|DAY SMOKE|Exception|Error:' | ForEach-Object Line
if($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'DAY SMOKE PASS') -or
    (Select-String -LiteralPath $log -Pattern 'Exception(:|$)|DAY SMOKE FAILED')){throw "Day check failed. Check $log"}
