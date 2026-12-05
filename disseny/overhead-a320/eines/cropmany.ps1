param([string]$Spec)
# Cada línia: fitxer|x|y|w|h|ampladaSortida|sortida (píxels). Desa JPEG qualitat 90.
Add-Type -AssemblyName System.Drawing
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1
$ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]90)
$cache = @{}
foreach ($line in Get-Content $Spec) {
  if (-not $line.Trim()) { continue }
  $f = $line -split '\|'
  if (-not $cache.ContainsKey($f[0])) { $cache[$f[0]] = [System.Drawing.Image]::FromFile($f[0]) }
  $src = $cache[$f[0]]
  $r = New-Object System.Drawing.Rectangle ([int]$f[1]), ([int]$f[2]), ([int]$f[3]), ([int]$f[4])
  $w = [int]$f[5]; $h = [int]($w * $r.Height / $r.Width)
  $bmp = New-Object System.Drawing.Bitmap $w, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'
  $g.DrawImage($src, (New-Object System.Drawing.Rectangle 0, 0, $w, $h), $r, 'Pixel'); $g.Dispose()
  $bmp.Save($f[6], $enc, $ep); $bmp.Dispose()
}
foreach ($v in $cache.Values) { $v.Dispose() }
