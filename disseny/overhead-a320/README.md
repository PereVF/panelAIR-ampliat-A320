# Overhead A320: propostes per a Fenix, FBW i ToLiss

Material de treball de la proposta d'overhead (desembre 2026). El codi és a
`panelAIR1000/CSharpSimConnect/A320Overhead.cs`, darrere el flag `FenixOvhd`. `OvhdSim` tria el simulador:
0 = Fenix, 1 = FBW, 2 = ToLiss. Encara no és a l'app.

## Carpetes
- `captures/toliss/`: captures HD de l'overhead del ToLiss A320neo (lliurea per defecte, motor CFM LEAP), de dalt i de baix.
- `captures/fbw/`: imatges de la documentació del FBW (docs.flybywiresim.com, flight deck).
- `pagines/fenix|fbw|toliss/`: les pàgines de revisió (index.html) amb els retalls del simulador (`m_*_fenix|sim.jpg`) i de la proposta (`m_*_prop.jpg`).
- `eines/`: scripts de PowerShell i node per retallar, mesurar i comparar.

## Com es renderitza
1. Compila l'app (x64, Debug).
2. Compila `disseny/quadrant/pedrender`.
3. Executa:

```
PEDR_FENIXOVH=1 PEDR_OVHSIM=<0|1|2> PEDR_TOGLOOK=2 pedrender.exe 3840 prop_ovhd.png ovhd
```

L'overhead fa 1250 × 1275 unitats. A 3840 px d'amplada, k = 3,072 px per unitat.

## Eines (PowerShell: `powershell -ExecutionPolicy Bypass -File ...`)
- `crops.ps1 -Render <png> -OutDir <dir> [-Only a,b]`: retalla els mòduls (m_*_prop.jpg) i full_prop.jpg, amb els rectangles del Fenix.
- `cropmany.ps1 -Spec <txt>`: retalls lliures. Cada línia és `fitxer|x|y|w|h|amplada|sortida`.
- `gruns.ps1 -Img <img> -Cols x,.. -Rows y,..`: trams de píxels verds en columnes o files, per mesurar el gruix de les ratlles.
- `zoom.ps1`: amplia un rectangle d'una imatge.
- `pdiff.ps1 -PathA -PathB`: compta els píxels diferents entre dos renders.
- `stack.ps1`: carrega'l amb `.`; `New-Stack` apila imatges.
- `sheet.ps1`: full de contactes d'una carpeta d'imatges.
- `pdfimg.js` (node): extreu els JPEG d'un PDF.
