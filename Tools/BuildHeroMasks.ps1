Add-Type -AssemblyName System.Drawing
$atlas=[Drawing.Bitmap]::new(2048,2048)
$g=[Drawing.Graphics]::FromImage($atlas)
$g.InterpolationMode='HighQualityBicubic'
for($i=0;$i -lt 36;$i++){
 $img=[Drawing.Image]::FromFile((Resolve-Path "Design/HeroCards/Custom/Heroes/$($i+1001).png"))
 $g.DrawImage($img,[int](2+($i%8)*256),[int](2+[math]::Floor($i/8)*372),252,368)
 $img.Dispose()
}
$g.Dispose()
$bits=$atlas.LockBits([Drawing.Rectangle]::new(0,0,2048,2048),'ReadWrite','Format32bppArgb')
$buf=[byte[]]::new(2048*2048*4)
[Runtime.InteropServices.Marshal]::Copy($bits.Scan0,$buf,0,$buf.Length)
for($i=0;$i -lt $buf.Length;$i+=4){
 $buf[$i]=255;$buf[$i+1]=255;$buf[$i+2]=255
 $buf[$i+3]=[math]::Clamp(([int]$buf[$i+3]-205)*8,0,255)
}
[Runtime.InteropServices.Marshal]::Copy($buf,0,$bits.Scan0,$buf.Length)
$atlas.UnlockBits($bits)
$atlas.Save("$pwd/Assets/Art/Resources/Home/HeroMasks.png",[Drawing.Imaging.ImageFormat]::Png)
$atlas.Dispose()
