$Host.UI.RawUI.WindowTitle = 'Fenix FLAPS - lectura en directe'
$f = 'C:\Users\usuario\Desktop\panelAIR1000-j - copia\panelAIR1000\CSharpSimConnect\bin\x64\Debug\net6.0-windows7.0\panelAIR_App_crash.txt'
Write-Host 'Mou la palanca FLAPS del Fenix (cabina 3D) per 0, 1, 2, 3 i FULL. Surt una linia a cada canvi.' -ForegroundColor Cyan
Write-Host ''
Get-Content -LiteralPath $f -Tail 0 -Wait | ForEach-Object {
    if ($_ -match 'FENIX FLAPS (\d\d:\d\d:\d\d)\] (\S+) = (.+)$') {
        $v = [double]::Parse($Matches[3], [Globalization.CultureInfo]::InvariantCulture)
        Write-Host ('{0}    {1,-12} {2:0.000}' -f $Matches[1], $Matches[2], $v)
    }
}
