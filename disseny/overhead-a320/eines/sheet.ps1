param([string]$Dir, [string]$Out, [int]$Cols = 6, [int]$Cell = 300, [string]$Since = "", [string]$Until = "")
# Full de miniatures numerades de les imatges d'una carpeta (opcional: només entre dues dates)
Add-Type -AssemblyName System.Drawing
$files = Get-ChildItem (Join-Path $Dir '*') -Include *.jpg, *.png | Sort-Object LastWriteTime, Name
if ($Since) { $files = $files | Where-Object { $_.LastWriteTime -ge [datetime]$Since } }
if ($Until) { $files = $files | Where-Object { $_.LastWriteTime -lt [datetime]$Until } }
$files = @($files)
$rows = [math]::Ceiling($files.Count / $Cols)
$ch = [int]($Cell * 0.7) + 18
$bmp = New-Object System.Drawing.Bitmap ($Cols * $Cell), ($rows * $ch)
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.Clear([System.Drawing.Color]::Black); $g.InterpolationMode = 'HighQualityBicubic'
$font = New-Object System.Drawing.Font 'Arial', 11, ([System.Drawing.FontStyle]::Bold)
$i = 0
foreach ($f in $files) {
    $im = [System.Drawing.Image]::FromFile($f.FullName)
    $x = ($i % $Cols) * $Cell; $y = [math]::Floor($i / $Cols) * $ch
    $s = [math]::Min(($Cell - 6) / $im.Width, ($ch - 22) / $im.Height)
    $g.DrawImage($im, $x + 3, $y + 18, [int]($im.Width * $s), [int]($im.Height * $s))
    $g.DrawString(($f.BaseName -replace '^img_', '' -replace '^Captura de pantalla ', ''), $font, [System.Drawing.Brushes]::Yellow, $x + 3, $y + 1)
    $im.Dispose(); $i++
}
$g.Dispose(); $bmp.Save($Out); $bmp.Dispose()
