# Run from Windows PowerShell. Reuse the same sprites and level order as HomeBuilder.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$world = Join-Path $root 'Assets/Art/Resources/World'
$design = Join-Path $root 'Design'
$homeSource = Get-Content (Join-Path $root 'Assets/Scripts/Home/HomeScene.cs') -Raw -Encoding UTF8
$names = [regex]::Matches(($homeSource -split 'string\[\] Names = ')[1].Split(';')[0], '"([^"]+)"')
$palette = (Get-Content (Join-Path $root 'Assets/Scripts/Home/WarehouseUI.cs') -Raw) -split 'LevelColors = '
$colors = [regex]::Matches($palette[1].Split(';')[0], '0x[0-9A-F]{6}|White|Gold|Green|Blue') | ForEach-Object {
    $hex = $_.Value
    if ($hex -notlike '0x*') { $hex = [regex]::Match($homeSource, "$hex = ColorOf\((0x[0-9A-F]{6})\)").Groups[1].Value }
    [Drawing.ColorTranslator]::FromHtml($hex.Replace('0x','#'))
}
if ($colors.Count -ne 15 -or $names.Count -ne 16) { throw 'Check shelter levels in HomeScene and WarehouseUI' }
function New-CanvasGraphics($bitmap) {
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g
}
function Write-CardText($g,$value,$x,$y,$size,$color,$family='Arial Black') {
    $font = [Drawing.Font]::new($family,$size,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
    $brush = [Drawing.SolidBrush]::new($color)
    $format = [Drawing.StringFormat]::new()
    $format.Alignment = $format.LineAlignment = 'Center'
    $g.DrawString([string]$value,$font,$brush,[Drawing.PointF]::new($x,$y),$format)
    $font.Dispose(); $format.Dispose(); $brush.Dispose()
}
function Draw-CardPlate($g,$brush,$inset) {
    $l=6+$inset; $r=234-$inset; $t=6+$inset; $b=314-$inset
    $g.FillPolygon($brush,[Drawing.Point[]]@(
        [Drawing.Point]::new(($l+17),$t),[Drawing.Point]::new(($r-17),$t),
        [Drawing.Point]::new($r,($t+17)),[Drawing.Point]::new($r,($b-17)),
        [Drawing.Point]::new(($r-17),$b),[Drawing.Point]::new(($l+17),$b),
        [Drawing.Point]::new($l,($b-17)),[Drawing.Point]::new($l,($t+17))))
}
$atlas = [Drawing.Bitmap]::new(1200,960)
$sheet = New-CanvasGraphics $atlas
$board = [Drawing.Bitmap]::new(1200,1190)
$view = New-CanvasGraphics $board
$ink = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#0A1121'))
$view.Clear($ink.Color)
$meta = Get-Content (Join-Path $world 'CityWrecks.png.meta') -Raw
$meta = $meta -replace '(?m)^guid: .*','guid: 3fdac61ea34a47abac7229b83c64f967'
$meta = $meta.Replace('spriteMode: 0','spriteMode: 2').Replace('textureType: 0','textureType: 8').Replace('spritePixelsToUnits: 100','spritePixelsToUnits: 200').Replace('spriteGenerateFallbackPhysicsShape: 1','spriteGenerateFallbackPhysicsShape: 0').Replace('spriteMeshType: 1','spriteMeshType: 0')
$sprites='    sprites:'
$table='    nameFileIdTable:'
foreach ($group in 0..2) {
    $source = @('ShelterMiniatures','ShelterIndustry','ShelterOrbit')[$group]
    $path = Join-Path $root "Assets/Art/Home/$source.png"
    $art = [Drawing.Bitmap]::FromFile($path)
    $rects = Get-Content "$path.meta" -Raw
    foreach ($col in 0..4) {
        $level = 5*$group+$col+1
        $match = [regex]::Match($rects,"name: Shelter$level\s+rect:\s+serializedVersion: \d+\s+x: (\d+)\s+y: (\d+)\s+width: (\d+)\s+height: (\d+)")
        if (!$match.Success) { throw "Missing Shelter$level" }
        $sx,$sy,$sw,$sh = $match.Groups[1..4] | ForEach-Object { [int]$_.Value }
        $accent = $colors[$level-1]
        $trim = [Drawing.SolidBrush]::new($accent)
        $card = [Drawing.Bitmap]::new(240,320)
        $g = New-CanvasGraphics $card
        $panel = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,18),[Drawing.Point]::new(0,240),[Drawing.ColorTranslator]::FromHtml('#18253C'),[Drawing.Color]::FromArgb(($accent.R/3),($accent.G/3),($accent.B/3)))
        Draw-CardPlate $g $ink 0
        Draw-CardPlate $g $trim 5
        Draw-CardPlate $g $ink 13
        $g.SetClip([Drawing.Rectangle]::new(0,0,240,230))
        Draw-CardPlate $g $panel 13
        $g.ResetClip()
        $g.FillRectangle($trim,19,228,202,4)
        foreach ($mark in 0..$group) {
            $cx=120+($mark-$group/2)*30
            $g.FillPolygon($trim,[Drawing.Point[]]@([Drawing.Point]::new(($cx-9),24),[Drawing.Point]::new(($cx+11),24),[Drawing.Point]::new(($cx+6),34),[Drawing.Point]::new(($cx-14),34)))
        }
        $h=[int](194*$sh/$sw)
        $g.DrawImage($art,[Drawing.Rectangle]::new(23,(132-$h/2),194,$h),$sx,($art.Height-$sy-$sh),$sw,$sh,[Drawing.GraphicsUnit]::Pixel)
        Write-CardText $g 'Lv.' (83-14*($level -ge 10)) 269 34 $accent
        Write-CardText $g $level 148 263 66 $accent
        $g.Dispose(); $panel.Dispose(); $trim.Dispose()
        $sheet.DrawImageUnscaled($card,($col*240),($group*320))
        $cx=136+$col*232; $top=18+$group*292
        $view.DrawImage($card,($cx-90),$top,180,240)
        Write-CardText $view $names[$level].Groups[1].Value $cx ($top+257) 20 ([Drawing.Color]::White) 'Microsoft YaHei'
        $card.Dispose()
        $id=21440000+$level
        $sid=([convert]::ToString($id,16).PadLeft(16,'0')).ToCharArray()
        [array]::Reverse($sid)
        $sprites+="`n"+@"
    - serializedVersion: 2
      name: ShelterDrop$level
      rect:
        serializedVersion: 2
        x: $($col*240)
        y: $((2-$group)*320)
        width: 240
        height: 320
      alignment: 0
      pivot: {x: 0.5, y: 0.5}
      border: {x: 0, y: 0, z: 0, w: 0}
      outline: []
      physicsShape: []
      tessellationDetail: -1
      bones: []
      spriteID: $(-join $sid)0800000000000000
      internalID: $id
      vertices: []
      indices:
      edges: []
      weights: []
"@
        $table+="`n      ShelterDrop${level}: $id"
    }
    $art.Dispose()
}
$sheet.Dispose()
$out = Join-Path $world 'ShelterDrops.png'
$atlas.Save($out,[Drawing.Imaging.ImageFormat]::Png)
$meta=$meta.Replace('    sprites: []',$sprites).Replace('    nameFileIdTable: {}',$table)
Set-Content "$out.meta" -Value ($meta.Replace("`r`n","`n").TrimEnd()) -Encoding ascii
foreach ($i in 0..2) {
    $bg=[Drawing.Bitmap]::FromFile((Join-Path $design 'battle-live.png'))
    $view.DrawImage($bg,[Drawing.Rectangle]::new(($i*400),890,400,300),70,191,400,300,[Drawing.GraphicsUnit]::Pixel)
    $bg.Dispose()
    foreach ($j in 0..1) {
        $x=$i*400+95+$j*210
        $view.FillEllipse($ink,($x-17),1060,34,8)
        $view.DrawImage($atlas,[Drawing.Rectangle]::new(($x-18),1011,36,48),(($j*3+$i%2)*240),($i*320),240,320,[Drawing.GraphicsUnit]::Pixel)
    }
}
$view.Dispose(); $atlas.Dispose(); $ink.Dispose()
$board.Save((Join-Path $design 'ShelterDrops.png'),[Drawing.Imaging.ImageFormat]::Png)
$board.Dispose()
