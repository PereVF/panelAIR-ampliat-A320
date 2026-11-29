$Host.UI.RawUI.WindowTitle = 'MSFS TRIM - lectura en directe'
$f = 'C:\Users\usuario\Desktop\panelAIR1000-j - copia\panelAIR1000\CSharpSimConnect\bin\x64\Debug\net6.0-windows7.0\panelAIR_App_crash.txt'
Write-Host 'Mou la roda de trim de l''A320 (cabina 3D). Surt una linia cada 0,05 graus de canvi.' -ForegroundColor Cyan
Write-Host ''
Get-Content -LiteralPath $f -Tail 0 -Wait | ForEach-Object {
    if ($_ -match 'MSFS TRIM (\d\d:\d\d:\d\d)\] (.+)$') {
        Write-Host ('{0}    {1}' -f $Matches[1], $Matches[2])
    }
}
