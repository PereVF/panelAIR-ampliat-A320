# Quadrant de gasos A320: feina de disseny (fora de l'app)

Còpia de seguretat de la feina feta a les pàgines de claude.ai. No forma part de l'app i no es compila amb `panelAIR1000.sln`.

| Carpeta | Què és |
|---|---|
| `pedrender/` | Renderitzador de proves (C#, .NET 6). Fa servir l'assemblat de l'app per reflexió i dibuixa les peces noves: cos (`ThrBody.cs`), rodes de trim, serigrafies (`DrawSilk`) i palanques (`LeverParts.cs`). |
| `pagina-disseny/` | Pàgina del calc editable (línies i serigrafies sobre la captura del Fenix, `ref.png`). |
| `pagina-peces/` | Pàgina de peces: base renderitzada + rodes, taques, part cònica (trim) i palanques dibuixades en directe. |
| `pagina-flaps/` | Pàgina de proves dels flaps (ja passats a l'app). |
| `dades/` | Dades desades a les pàgines (calc de línies, taques de la roda, ajustos de palanques i flaps). |
| `scripts/` | Consola del Fenix per als flaps. |

## Tornar a generar la base de la pàgina de peces

Des de `pedrender/` (cal l'app compilada en x64 Debug):

```
set THR_WHEELS=1
set THR_SILK=..\pagina-peces\seri.json
set THR_SILK_SKIP=trim,CG,verda
dotnet run -c Debug -- 3840 x thr3 ..\pagina-peces\peca4base.png ..\dades\calc\linies.json
```

Palanques (base i pom per separat): `dotnet run -c Debug -- 3840 x lever <sortida.png> <-1|1> 2.0 <plate|knob>`.

## Ajustos fixats

- Palanques: amplada 110 %, ajuntar 0 px, base ↔ pom 26,5 px; recorregut TO GA = 22 %, REV FULL = 95 %.
- Part cònica: cilindre y = 596 + 360·sin θ, 18° per unitat de trim, escala de 4 DN a 13,5 UP; la fletxa ► marca el valor.
- La relació de gir roda ↔ con es calibrarà a l'app llegint el Fenix.
