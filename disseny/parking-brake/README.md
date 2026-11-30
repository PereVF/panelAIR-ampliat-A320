# PARKING BRK — disseny del pom

- `parking-brake.html`: pàgina de propostes (també publicada a https://claude.ai/artifact/PBRqTncsyiXfbfywCzXnb3).
  Fons = mòdul dibuixat per l'app a 4K sense pom ni arc; a sobre, pom (nivell 1 i nivell 2) i arc en SVG, amb lliscants.
- `plantilla.html`: la mateixa pàgina amb `__BG__`, `__R1__`, `__R2__` en lloc de les imatges (base64 de `fons.png`,
  `referencia-off.png` i `referencia-on.png`).
- `fons.png`: retall 660×446 (x 1462, y 4832) del render 4K del pedestal (pedrender, amplada 3840, `PEDR_HIDE_PB=1`).
- Eix de gir a la imatge: (437, 262). Els valors finals dels lliscants encara s'han d'ajustar.
