param([string]$Img, [string]$Cols = "", [string]$Rows = "", [int]$Thr = 35)
# Imprimeix trams de píxels verds al llarg de columnes (x) o files (y)
Add-Type -AssemblyName System.Drawing
$b = New-Object System.Drawing.Bitmap $Img
function IsG($c) { ($c.G - $c.R) -gt $Thr -and ($c.G - $c.B) -gt ($Thr - 10) }
function Runs($n, $get) { $o = @(); $s = -1; for ($i = 0; $i -lt $n; $i++) { $g = IsG (& $get $i); if ($g -and $s -lt 0) { $s = $i } elseif (-not $g -and $s -ge 0) { $o += "$s-$($i-1)($($i-$s))"; $s = -1 } }; if ($s -ge 0) { $o += "$s-$($n-1)" }; $o -join ' ' }
if ($Cols) { foreach ($x in $Cols -split ',') { $xx = [int]$x; "x=${xx}: " + (Runs $b.Height { param($i) $b.GetPixel($xx, $i) }) } }
if ($Rows) { foreach ($y in $Rows -split ',') { $yy = [int]$y; "y=${yy}: " + (Runs $b.Width { param($i) $b.GetPixel($i, $yy) }) } }
"size $($b.Width)x$($b.Height)"
$b.Dispose()
