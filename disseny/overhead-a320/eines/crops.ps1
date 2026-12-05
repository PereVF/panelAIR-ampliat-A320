param([string]$Render, [string]$OutDir, [string]$Only = "")
# Retalla l'overhead renderitzat (1250 x 1275 unitats) en mòduls: m_<nom>_prop.jpg i full_prop.jpg
Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Image]::FromFile($Render)
$k = $src.Width / 1250.0
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1
$ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]90)
function Save-Crop($x0, $y0, $x1, $y1, $w, $out) {
    $r = New-Object System.Drawing.Rectangle ([int]($x0 * $k)), ([int]($y0 * $k)), ([int](($x1 - $x0) * $k)), ([int](($y1 - $y0) * $k))
    $h = [int]($w * $r.Height / $r.Width)
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'
    $g.DrawImage($src, (New-Object System.Drawing.Rectangle 0, 0, $w, $h), $r, 'Pixel'); $g.Dispose()
    $bmp.Save($out, $enc, $ep); $bmp.Dispose()
}
$mods = [ordered]@{
    pa     = @(26, 14, 308, 126, 900)
    adirs  = @(26, 200, 308, 462, 900);   ckpt   = @(314, 14, 940, 144, 1600)
    fire   = @(314, 150, 940, 284, 1600); hyd    = @(314, 290, 940, 556, 1600)
    acp    = @(946, 14, 1226, 174, 1300); rmp    = @(946, 180, 1226, 350, 1300)
    video  = @(946, 357, 1226, 443, 1300); fltctl = @(946, 450, 1226, 544, 1300)
    left   = @(26, 562, 308, 1248, 800);  elec   = @(314, 562, 940, 758, 1600)
    air    = @(314, 764, 940, 992, 1600); right  = @(946, 550, 1226, 1248, 800)
    bottom = @(314, 998, 940, 1254, 1600)
}
foreach ($n in $mods.Keys) {
    if ($Only -and ($Only -split ',') -notcontains $n) { continue }
    $m = $mods[$n]; Save-Crop $m[0] $m[1] $m[2] $m[3] $m[4] (Join-Path $OutDir "m_${n}_prop.jpg")
}
Save-Crop 0 0 1250 1275 1900 (Join-Path $OutDir "full_prop.jpg")
$src.Dispose()
