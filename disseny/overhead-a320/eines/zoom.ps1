param([string]$Img, [int]$X, [int]$Y, [int]$W, [int]$H, [double]$S, [string]$Out)
Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Image]::FromFile($Img)
$bmp = New-Object System.Drawing.Bitmap ([int]($W*$S)), ([int]($H*$S))
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'
$g.DrawImage($src, (New-Object System.Drawing.Rectangle 0,0,$bmp.Width,$bmp.Height), (New-Object System.Drawing.Rectangle $X,$Y,$W,$H), 'Pixel')
$g.Dispose(); $bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $src.Dispose()
