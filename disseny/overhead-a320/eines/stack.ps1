# Funcions per muntar les imatges del simulador: New-Stack apila trossos (fitxer + rectangle opcional) a una amplada comuna
Add-Type -AssemblyName System.Drawing
$script:enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
function Save-Jpg($bmp, $out) {
    $ep = New-Object System.Drawing.Imaging.EncoderParameters 1
    $ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]90)
    $bmp.Save($out, $script:enc, $ep)
}
# $parts: llista de @(fitxer, x, y, w, h) o @(fitxer) per a la imatge sencera
function New-Stack($parts, [int]$width, [string]$out, [int]$gap = 6) {
    $imgs = @(); $rects = @(); $hs = @()
    foreach ($p in $parts) {
        $im = [System.Drawing.Image]::FromFile($p[0])
        $r = if ($p.Count -ge 5) { New-Object System.Drawing.Rectangle $p[1], $p[2], $p[3], $p[4] } else { New-Object System.Drawing.Rectangle 0, 0, $im.Width, $im.Height }
        $imgs += $im; $rects += $r; $hs += [int]($width * $r.Height / $r.Width)
    }
    $total = ($hs | Measure-Object -Sum).Sum + $gap * ($parts.Count - 1)
    $bmp = New-Object System.Drawing.Bitmap $width, $total
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.Clear([System.Drawing.Color]::Black); $g.InterpolationMode = 'HighQualityBicubic'
    $y = 0
    for ($i = 0; $i -lt $imgs.Count; $i++) {
        $g.DrawImage($imgs[$i], (New-Object System.Drawing.Rectangle 0, $y, $width, $hs[$i]), $rects[$i], 'Pixel')
        $y += $hs[$i] + $gap; $imgs[$i].Dispose()
    }
    $g.Dispose(); Save-Jpg $bmp $out; $bmp.Dispose()
}
