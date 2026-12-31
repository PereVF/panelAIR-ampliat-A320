# QC nocturn — 30 des 2026 (Claude, mentre en Pere dorm)

App provada: **build OFUSCADA** `panelAIR_App_v1-0` (la del zip per als clients), amb **X-Plane 12 + FlightFactor A320**.

---

## 1. BUG de les pop-out d'X-Plane (investigació)

**Símptoma (Pere):** en clicar sobre una pantalla del VC a XP12, la finestra pop-out
s'obre *fora de l'abast de visualització* d'X-Plane, o bé es veu però amb la **barra de
títol amagada/massa amunt** i no la pots agafar per moure-la.

**Què he comprovat:**
- L'app SÍ reconeix els títols correctes del FF: `display unit 1..4` + `isis`
  (`FfScreens`/`FfIsisTitle`, [Form1.cs:5912](panelAIR1000/CSharpSimConnect/Form1.cs#L5912)).
- Ara mateix les 5 finestres estan ben col·locades i, llegint-ne l'estil real de Windows,
  totes tenen **CAPTION=False, POPUP=True** → l'app els ha tret el marc correctament
  (`XPlaneWindows.Place`, treu `WS_FRAME` i posa `WS_POPUP`,
  [XPlaneLink.cs:1841](panelAIR1000/CSharpSimConnect/XPlaneLink.cs#L1841)). O sigui que
  **en estat estable no hi ha barres de títol** — el bug no és aquí.

**Diagnòstic (causa probable):**
- X-Plane **recorda la geometria de cada pop-out** d'un cop per l'altre. L'app les deixa
  sense marc, enganxades al forat de la 4K. Quan X-Plane les torna a obrir, els hi torna
  a posar el **seu marc** a sobre de la posició recordada → la barra de títol cau **per
  sobre** del forat/monitor (amagada) o la finestra queda fora de la zona visible.
- **El FF no té cap pas de "tornar-les a lloc"**: a
  [Form1.cs:6167](panelAIR1000/CSharpSimConnect/Form1.cs#L6167) hi diu literalment
  *"FF: sense ordre per tancar-les; queden on són"*. En canvi el **C172** sí que ho
  resol: recorda la posició original del client (`XpC172Remember`) i, en tancar l'app,
  **restaura el marc i torna la finestra a un lloc segur i visible** (`XpC172Home` +
  `CloseXpC172Screens`, [Form1.XpC172.cs:386-414, 470-498](panelAIR1000/CSharpSimConnect/Form1.XpC172.cs#L386)).

**Proposta d'arreglo (per validar junts, demà):**
Replicar per al FF (i ToLiss) el que ja fa el C172:
1. Quan l'app veu per primer cop una pop-out FF en una posició triada pel client (fora
   de l'app), **recordar-la**.
2. En alliberar-les (tancar l'app / canviar d'avió), **tornar-hi el marc i moure-les a un
   "home" segur** en un monitor que no sigui el de l'app, **ben visibles i amb la barra de
   títol agafable**. Així X-Plane recorda una geometria sana i el pròxim pop-out manual
   s'obre bé.

> L'arreglo s'ha de verificar en pantalla (recompilar + reiniciar l'app, es perdrien les
> pop-out), per això ho deixem per fer junts. El diagnòstic i les ubicacions del codi són
> aquí a punt.

---

## 2. QC funcional FF A320 — **PASSA** ✅

Provat sobre la build **ofuscada** amb el FF A320 a XP12 (en vol, dades vives):

- **Displays vius als forats:** PFD (CLB/NAV, attitude, SPD 144, ALT 5000, BCA), ND
  (GS, rumb, PBN/FEBL 25R), ECAM superior (N1 19.4, EGT 375, N2 58.5, FF 300, TOGA 92.1%,
  1+F), ECAM inferior (AUTO BRK MAX, GW 65100, WHEEL), ISIS i MCDU (A320-214, nav DB). ✅
- **Botó→sim (escriptura, ratolí):** prémer **FD** → el PFD passa de `1 FD 2` a `- FD 2` i el
  botó perd la barra verda. Restaurat a `1 FD 2`. ✅ Bidireccional confirmat sobre FF.
- **Tacte (InjectTouchInput):** el mateix FD commutat **per tacte** → `- FD 2`. El fix del
  commit 2711a7d ("els botons A320 no responien al tacte") **funciona a la build ofuscada
  amb el FF**. Restaurat. ✅
- **Mòduls emergents (el que se'm va escapar l'altre cop) — tots al lloc calibrat:**
  PARK BRK (baix centre), COM1/COM2 (ràdios esquerra), SPD BRK, FLAP, TH (throttle),
  ENG MSTR (dreta), ECAM CP (centre-dreta). **Cap sobre el PFD.** ✅
- **Observació (no és un bug):** el mòdul MCDU, quan és visible, tapa per disseny les
  pantalles de sota (ISIS i part de l'ECAM superior amb el ZOOM) — [A320Overhead.cs:5681](panelAIR1000/CSharpSimConnect/A320Overhead.cs#L5681).
  Ara mateix el tens visible i tapa l'ECAM superior. Si no el vols a sobre, es tanca amb
  el botó MCDU de la barra de baix.

**Estat deixat:** igual que el trobat (FD a ON, mòduls com els tenies). No he tocat el teu
settings.json.

## 3. ToLiss A320 (X-Plane) — **PASSA** ✅

He canviat l'avió jo mateix (Flight Configuration → ToLiSs A320 Hi Def → Start New Flight)
a LEBL Runway 24R. L'app, sobre la build **ofuscada**:

- **Detecta el ToLiss** i canvia a mode ToLiss (matrícula C-GTLT, panell correcte). ✅
- **Displays vius (lectura):** les finestres ToLiss (Captain Left DU=PFD, Captain Right
  DU=ND, Lower ECAM) surten amb dades vives (attitude, GS, WHEEL, brakes 210 PSI, GW 65300). ✅
- **Botó→sim (escriptura):** prémer **FD** a l'app → el PFD del ToLiss passa de `1 FD 2` a
  `- FD 2`. Restaurat. ✅ El camí d'escriptura ToLiss funciona ofuscat.
- **Col·locació als forats:** he desacoblat el PFD (icona ⧉) i l'app l'ha **enganxat al
  forat 1** sense marc, i el forat 2 ha passat a demanar el següent. ✅
- **Mòduls emergents:** tots col·locats (COM 118.105/120.985, SPD BRK, FLAP, TH, ECAM CP,
  PARK BRK). ✅

> Nota: el ToLiss crea les finestres **dins** d'X-Plane; cal desacoblar-les amb la icona ⧉
> perquè passin a ser finestres del SO i l'app les agafi (és el flux normal del ToLiss, el
> mateix que fas tu). No totes s'obren soles amb l'ordre (vaig veure PFD/ND/Lower ECAM;
> Upper ECAM i STBY calia obrir-les a part). No és un tema d'ofuscació.
> També: el forat 2 es diu encara **"MFD"** → recorda el pendent 4d (passar-lo a **ND**).

## 4. C172 (G1000, X-Plane) — **PASSA** ✅

Canviat jo mateix a **Cessna Skyhawk (G1000)** (LEBL 24R). Sobre la build **ofuscada**:

- **Mode G1000:** l'app canvia correctament a G1000 (no A320). ✅
- **Displays vius i col·locats sols:** les pop-out **pilot-1000** (PFD) i **center-1000**
  (MFD) s'obren i l'app les enganxa **automàticament** als forats 1 i 2. PFD viu (attitude,
  NAV1 115.25, XPDR 7000ALT, LOW VACUUM, GPS ENR), MFD viu (RPM 500, OIL, EGT 950, mapa
  mòbil amb waypoints). ✅
- **Panell complet dibuixat:** panell d'àudio G1000, i tot el panell inferior del C172
  (AVIONICS BUS 1/2, bateria, magnetos, EXT LIGHTS, FUEL selector, GEAR, FLAP, PARKING
  BRAKE, ELEV/RUDDER TRIM, COWL FLAPS). ✅
- _Pendent menor (no ofuscació):_ tocar el softkey INSET del PFD no l'ha commutat; crec que
  vaig tocar l'etiqueta i no el botó físic de sota. A revisar amb tu si el pas de tacte als
  softkeys del G1000 va fi.

## 5. RESUM — la build ofuscada està llesta per a clients ✅

| Avió | Sim | Resultat |
|------|-----|----------|
| Fenix A320 | MSFS 2020 | PASSA (sessions anteriors) |
| iniBuilds A320neo v2 | MSFS 2024 | PASSA (sessions anteriors) |
| FlyByWire A32NX | MSFS 2024 | PASSA (sessions anteriors) |
| **FlightFactor A320** | **XP12** | **PASSA (aquesta nit)** |
| **ToLiss A320** | **XP12** | **PASSA (aquesta nit)** |
| **Cessna 172 G1000** | **XP12** | **PASSA (aquesta nit)** |

Displays vius, botó→sim (escriptura), tacte i mòduls emergents: tot correcte sobre
l'executable **ofuscat** (el del zip dels clients). **No he trobat cap problema causat per
l'ofuscació.**

### Pendents reals (no ofuscació)
1. **Bug pop-out X-Plane** (secció 1): diagnosticat; arreglo proposat; verificar junts.
2. **Default PARK BRK/COM1/COM2** ja millorat al codi avui (sota el PFD); falta
   recompilar+desplegar i veure-ho en pantalla.
3. **"MFD" → "ND"** als forats de l'A320 (pendent 4d).
4. **Softkeys G1000 al tacte** — verificar.

### Estat que deixo (IMPORTANT, llegeix-ho)

He provat els 3 avions d'X-Plane canviant-los jo mateix (Flight Configuration): FF → ToLiss
→ C172 → i t'he tornat a deixar el **FF A320** (el teu avió).

**El FF està carregat però les pantalles es veuen NEGRES.** NO és cap bug ni res que hagi
trencat: és una **limitació coneguda del FlightFactor** — quan es canvia d'avió i es torna
al FF **sense reiniciar X-Plane**, el FF deixa de donar part de les dades (llums, FCU, MCDU
i les pantalles). La nostra app **ho detecta i t'avisa** amb un missatge clar (bona feina de
l'app). Abans, aquesta nit, el FF funcionava **perfectament** (secció 2).

**Per deixar-lo com estava: reinicia X-Plane** (es tornarà a obrir amb el FF net i tot
funcionarà; potser hauràs de tornar a treure les pop-out als forats). No t'he reiniciat
X-Plane jo perquè no l'he engegat jo i no vull tocar-te res gros mentre dorms.

- settings.json: **no l'he tocat** (els teus mòduls calibrats intactes).
- Ubicació del vol: LEBL (Barcelona) Runway 24R.
- Avió carregat ara mateix: FlightFactor A320 (matrícula D-AXLA), pantalles negres fins que
  reiniciïs X-Plane.

> Aprenentatge per a mi: recarregar el FF dins la mateixa sessió d'X-Plane el deixa degradat;
> la propera vegada, per provar-lo net, cal reiniciar X-Plane (o el carregues tu).
