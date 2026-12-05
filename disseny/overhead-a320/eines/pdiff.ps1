param([string]$PathA, [string]$PathB)
# Compta píxels diferents entre dues imatges (mostreig cada 2 px)
Add-Type -AssemblyName System.Drawing
$ia = New-Object System.Drawing.Bitmap $PathA; $ib = New-Object System.Drawing.Bitmap $PathB
$n = 0; for ($y = 0; $y -lt $ia.Height; $y += 2) { for ($x = 0; $x -lt $ia.Width; $x += 2) { if ($ia.GetPixel($x,$y).ToArgb() -ne $ib.GetPixel($x,$y).ToArgb()) { $n++ } } }
"diff $n of $([int]($ia.Width*$ia.Height/4))"; $ia.Dispose(); $ib.Dispose()
