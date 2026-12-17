# A320: el que no hem pogut arreglar

Llista viva: s'hi afegeix cada cosa que no es pot arreglar (o que queda a mitges) en algun dels 5 avions.
Servirà per fer la taula final de què va i què no va. Primera versió: 9 de desembre del 2026.

Avions: **FBW** (A32NX, MSFS) · **Fenix** (MSFS) · **ToLiss** (X-Plane 12) · **FF** (FlightFactor, X-Plane 12) · **v2** (A320neo d'iniBuilds, per defecte a l'MSFS).

Tipus:
- **Avió**: l'avió no ho simula o no ho deixa fer des de fora; no té arreglo a l'app.
- **VC**: error del propi avió a la cabina 3D; l'app mostra l'estat real.
- **App**: limitació o decisió de l'app.

## Tots els avions

| Què | Tipus | Detall |
|---|---|---|
| ANN LT a TEST encén totes les llegendes de l'app | App | Fins i tot amb l'avió sense corrent. Pere: no és greu, es deixa així. |
| Pop-outs restaurades en tancar l'app | App | Només una idea, no s'ha fet. |
| Tecles del DCDU | App | No programades en cap dels 5 avions. |

## FBW

| Què | Tipus | Detall |
|---|---|---|
| Tapes IDG, EMER GEN TEST, MAN ON, RAT MAN ON, MASK MAN ON, EVAC COMMAND | Avió | No tenen cap variable: a l'app només es mouen a l'app. |
| Tapes ELEC PUMP, RAM AIR, DITCHING, ENG MAN START 1 i 2, EMER de CALLS (`_LOCK`) | Avió | MSFS 2020 i 2024. Un clic al VC mou la tapa de l'app. Al revés no: la tapa tocada a l'app s'obre només a l'app, perquè la posició de la del VC és una variable interna de la peça (`O:SwitchState`) i el FBW no dona cap ordre per moure-la. Acceptat per Pere (14 de desembre): l'interruptor de sota respon igual amb la tapa del VC tancada. |
| Polsador APU START | Avió | Des de l'app funciona, però al VC el polsador no s'enfonsa. |
| Botons rodons que es mantenen premuts (EVAC HORN SHUT OFF, CVR ERASE / TEST, CALLS, RAIN RPLNT, interruptor de la porta) | Avió | Des de l'app funcionen, però al VC el botó no s'enfonsa. |
| Palanca MAN V/S | Avió | Funciona, però la palanca 3D del VC no es mou. |
| ACP3 | Avió | Inoperatiu al FBW: a l'app no fa res. |
| PA i CARGO AFT ISOL | Avió | No simulats. |
| INT / RAD de l'ACP | Avió | No fa res; al VC la palanca és sempre a RAD i a l'app també. |
| Codi de l'ATC escrit al VC | Avió | Les xifres que es teclegen al VC arriben a l'app quan el codi és complet (al revés, l'app ja les mostra mentre s'escriuen). |
| Llum APPR del FCU | Pendent | Només s'encén en una aproximació ILS de debò: sense comprovar (al VC tampoc s'encenia en les proves). |
| Matrícula | App | Al VC és la del decal de la llivrea (D-AFBW); l'app mostra FBW320. |
| MCDU (SimBridge) | Avió | Cal que SimBridge estigui obert i que l'avió s'hi connecti en els 5 minuts després de carregar-lo; si no, al flyPad: Settings > Sim Options > SimBridge Connection > Auto. L'app ja ho explica a la pantalla de la MCDU. |
| Mode curs (C-xxx) de l'RMP | Avió | No és en cap variable. L'app el segueix amb els seus ↔ i amb el que canvien els ↔ del VC; un ↔ fet al VC que no canvia cap variable (freqüències ja iguals i curs ja enviat) l'app no el veu, i en obrir l'app se suposa freqüència. Si no coincideixen, passar a l'altre mode (VOR → LS → VOR) els torna a posar iguals, tots dos en freqüència. |
| BRT / DIM de la MCDU | App | Només canvia la pantalla del VC; la de l'app queda igual (com als altres avions). |

## Fenix

| Què | Tipus | Detall |
|---|---|---|
| PA SYS i CKPT DOOR BKUP | Avió | No són als fitxers del Fenix. |
| NAV de l'RMP3 | Avió | La pulsació arriba al Fenix, però l'avió no hi reacciona (MSFS 2024, 14 de desembre). |
| LOC sol, sense APPR | Avió | Amb l'ILS posat a RAD NAV, APPR s'arma i LOC no. El botó del VC fa el mateix (vol de prova a l'MSFS 2024, 14 de desembre). |

## ToLiss

| Què | Tipus | Detall |
|---|---|---|
| RCDR GND CTL | Avió | No s'hi pot escriure; no se sap quina és la llum. |
| VOICE, RESET i PA de l'ACP | Avió | Inoperatius al ToLiss: a l'app no es poden prémer. |
| Rètols de l'ACP3 (LS / MLS, sense VOICE / RESET) | Pendent | No en vam tornar a parlar. |

## FF

| Què | Tipus | Detall |
|---|---|---|
| Tot | Pendent | Repàs en curs (des del 9 de desembre): main panel i mòdul inferior central de l'overhead, fets; pedestal repassat sencer el 12 de desembre (tot va des de l'app, excepte el que surt en aquesta llista); la resta, pendent. |
| publish.txt del FF | App | EVAC i RCDR només van de l'app a la VC amb les línies …/Target al publish.txt del FF. L'app les afegeix sola en connectar (arrel i data/) i avisa que cal reiniciar X-Plane (10 de desembre). Si la carpeta d'X-Plane és protegida (p.ex. Program Files), no podrà escriure-hi. |
| Tecles NAV … BFO de l'RMP | Avió | Al VC del FF no fan res (cap llum; amb la tapa NAV oberta, la tecla del VC no va). Des de l'app el FF les accepta i s'enfonsen (Pere, 10 de desembre). |
| DISCH d'AGENT 2 de l'ENG 2 encès a l'app | VC | Després d'estirar i tornar els FIRE, el FF publica aquest DISCH encès (0,95) i l'app l'encén; al VC es veu apagat (Pere, 10 de desembre). |
| Signe "-" en lletra petita a la MCDU | VC | El FF envia el "-" (p. ex. "-875NM" a DUPLICATE NAMES, "-38°" a CRZ TEMP, "---° /---.-" a PROG, "-15 -10 -5" a PREDICTIVE GPS) i l'app el pinta; el VC no el dibuixa perquè a la seva lletra (data/font/MCDU.ttf) el "-" petit és buit (comprovat el 12 de desembre; el "+" petit sí que hi és). L'app mostra el correcte. |
| Llum OVRD de VENT EXTRACT | VC | El FF el publica encès (polsador fora) i l'app l'encén, com a l'avió real; la VC del FF no l'encén mai (Pere, 10 de desembre). |
| CARGO SMOKE: SMOKE s'apaga més tard a l'app | Pendent | Amb un clic a TEST, la VC l'apaga abans que l'app. L'app segueix la intensitat del llum del FF (0 / 1, sense retard). Afegits State / Target / Scale d'aquests llums al publish.txt per comparar-los després del pròxim reinici d'X-Plane. |
| Pantalles amb output.cfg | Avió | Surten negres a X-Plane 12 amb Vulkan: es fan servir les pop-out del FF. |
| Velocitat del trim de profunditat | Avió | El FF va com a molt a ~2°/s (només es mou girant la roda de la VC). Si el dit gira més de pressa, el FF arriba més tard, però s'atura a l'objectiu sense passar-se'n. A prop de l'objectiu va més a poc a poc (la lectura del FF arriba cada ~140 ms) (12 de desembre). |
| Roda del trim: 2°/volta a l'app, ~2,2°/volta a la VC | Avió | La roda de la VC del FF té un pas una mica diferent: les dues rodes no giren exactament igual; l'indicador sí que coincideix (12 de desembre). |
| Llum FAIL de l'ATC | Avió | El FF la publica encesa (1) mentre a la VC es veu apagada: a l'app no està connectada (12 de desembre). |
| AIDS PRINT, DFDR EVENT | Avió | El FF no hi té cap ordre: a l'app no fan res (12 de desembre). |
| MULTISCAN, GCS, PWS del radar | Avió | No fan res al FF (12 de desembre). Amb el FF, l'app els deixa quiets al mig i no responen al toc. |
| TILT del radar | Avió | El FF va de 1,5° en 1,5° (21 posicions) i l'app d'1° en 1° (31): cada toc de l'app mou un pas del FF i l'app mostra la posició més propera (12 de desembre). El pom de la VC gira igual a cada pas i la serigrafia no és regular: entre 0 i 15 no apunta al grau exacte; l'app el copia. |
| GRAVITY GEAR EXTN | Avió | Al FF és un sol clic: en prémer la maneta, el FF fa sol l'animació (tomba la maneta i 3 voltes, ~5 s) i la manovella de l'app la segueix (12 de desembre). |
| Codi de l'XPDR | Avió | Al FF (com a la VC) una xifra només entra si hi ha lloc: per posar un codi nou cal prémer CLR (esborra l'última xifra) fins a buidar-lo. Un codi a mitges el FF el torna a l'anterior al cap d'uns segons (12 de desembre). |
| Xifra de dècimes del RUD TRIM | Avió | Si el trim queda just entre dues dècimes (p. ex. 3,75), el FF canvia la xifra sol (3,7 ↔ 3,8); l'app copia el que mostra el FF (12 de desembre). |

## v2 (A320neo d'iniBuilds)

A l'MSFS 2020, des de fora, l'app no pot enviar els esdeveniments `B:` del v2 (no fan res); només funcionen les variables `L:`. Tot el que al VC només es mou amb `B:` no ho pot moure l'app. A l'MSFS 2024 sí que n'accepta alguns (ELEVN i porta, comprovats el 14 de desembre).

| Què | Tipus | Detall |
|---|---|---|
| Tapes EMER GEN TEST, MAN ON, MASK MAN ON, EMER de CALLS | Avió | No funcionen al v2: a l'app quietes (decisió del Pere). Igual a l'MSFS 2024 (14 de desembre). |
| GEN 1 LINE i RAT & EMER GEN (EMER ELEC PWR) | Avió | Inoperatius al VC del v2 (Pere, 9 de desembre). A l'app només llum, no es poden prémer. |
| CARGO SMOKE (TEST, SMOKE, DISCH) | Avió | No funciona ni al VC del v2 (Pere, 9 de desembre): no s'hi dona importància. A l'app, DISCH amb polsador rodó com el VC. |
| RAT MAN ON | Avió | No fa res al v2, ni des del VC ni des de l'app (provat a terra el 9 de desembre i en vol a 10.000 ft el 14): la RAT no surt. |
| AGENT 1 / 2 de FIRE (ENG i APU) | Avió | L'app fa el mateix que el VC (L:INI_ENGn_AGENTn_DISCH = 1, que el v2 torna a 0 de seguida; comprovat), però al v2 no es veu cap efecte: SQUIB / DISCH només s'encenen amb el TEST. |
| GRAVITY GEAR | Avió | No fa res al v2, ni des del VC: a l'app sense funció. |
| Pom ELEVN del WXR | Avió | Només a l'MSFS 2020: decoratiu; l'app el gira quan el gires al VC, però des de l'app no el pot girar. A l'MSFS 2024, resolt en els dos sentits (14 de desembre). |
| Palanca de la porta | Avió | MSFS 2020: la funció va (UNLOCK desbloqueja), però la palanca del VC no es mou quan la mou l'app. MSFS 2024: sí que es mou (14 de desembre), però si la mantens premuda a l'app, al VC tremola: la seva molla la torna cada ~0,3 s. |
| Llums NAV, ADF del F/O i SEL de l'RMP | VC | No s'encenen mai al VC; l'app mostra l'estat real. |
| ISIS | App | El v2 no en té pop-out: la pinta l'app amb les dades del v2 (actitud, velocitat, altitud, metres, BARO, LS). Sense els menús ni la pàgina BUGS (Pere, 9 de desembre: es deixa així). Per a la llista de compatibilitats: als altres 4 avions cal fer pop-out de l'ISIS i no de les MCDU; al v2, al revés. |
| Finestra STBY/CRS en mode curs ("C-000") | Avió | El v2 no publica el número del curs: només és a la memòria interna de la pantalla de la VC, no en cap variable (comprovat el 14 de desembre). MSFS 2024: l'app sap quan hi ha el mode curs i mostra "C----" (14 de desembre). MSFS 2020: no publica tampoc quan la mostra, i l'app hi deixa la freqüència. |
| Codi de l'XPDR | Avió | El v2 només el publica sencer (4 xifres). Mentre s'escriu, l'app imita el VC i després fa cas del v2. Comprovat igual que la cabina amb un CLR, dos CLR i una xifra sense CLR (14 de desembre); un codi a mitges torna a l'anterior amb 1 o 2 s de diferència. |
| CHR / ET del rellotge | Avió | El v2 no publica els temps: els compta l'app (pot diferir del v2). L'app no pot engegar l'ET del v2. |
| Valor del trim de timó | Avió | El v2 no el publica: l'app el calcula de la posició del timó (× 32,5 − 0,1, mesurat a l'MSFS 2024): pot diferir del VC en una dècima. |
| Trim de timó lent | Avió | Uns 0,08° per segon: és el v2. |
| A/THR amb les palanques ja a CL | Avió | El primer toc només l'arma (A/THR en blau); s'activa tornant-lo a prémer amb la palanca una mica per sota de CL (en vol, 14 de desembre). |
| GND CTL del RCDR | Avió | S'encén i s'apaga sol de seguida, també des de la cabina. |
| Diagnosi | App | Treure abans de distribuir: ini_cmd.flag, ini_state.txt, ini_names_*.txt, ini_cmd_log.txt, *_render.flag. |

## C172 G1000 (X-Plane 12, fora dels A320)

Afegit el 17 de desembre. El cockpit de l'app és el del C172 de l'MSFS 2020; el codi d'X-Plane és a part (Form1.XpC172.cs).

| Què | Tipus | Detall |
|---|---|---|
| AVIONICS BUS 1 / BUS 2 | Avió | L'X-Plane només té un interruptor d'aviònica: els dos de l'app fan el mateix i es mouen junts. |
| SPKR (àudio) | Avió | L'X-Plane no té l'altaveu: a l'app no fa res. |
| RECOG (llums) | Avió | El C172 no en té: a l'app no fa res. |
| START de la clau | App | Una pulsació a l'app manté la clau a START 3 s (X-Plane la torna sola a BOTH). L'ordre del motor d'arrencada no fa girar el motor d'aquest avió: es fa amb laminar/c172/ignition_up. Sense provar arrencant de debò des de l'app. |
| Trim de timó | Avió | Es mou molt poc a cada pas (el C172 gairebé no en té). |
| RotAIR (maquinari) | App | Els botons i rodes físics del RotAIR encara van només a l'MSFS. |

## Baron 58 G1000 (X-Plane 12, fora dels A320)

Afegit el 17 de desembre. El cockpit de l'app és el del Baron 58 de l'MSFS 2020; el codi d'X-Plane és a part (Form1.XpG58.cs). Provat amb el dit tot el panell de baix (estat tornat com estava).

| Què | Tipus | Detall |
|---|---|---|
| AVIONICS BUS 1 / BUS 2 | Avió | L'X-Plane només té un interruptor d'aviònica: els dos de l'app fan el mateix. |
| RECOGN (llums) | Avió | El Baron d'X-Plane no en té: a l'app no fa res. |
| LAND (llums) | Avió | Un sol interruptor a l'app encén i apaga els dos llums d'aterratge de l'X-Plane alhora. |
| PITOT | Avió | Un sol interruptor a l'app encén i apaga els dos pitots (pilot i copilot) alhora. |
| Selectors de combustible | Avió | El model 3D de l'X-Plane no té selectors clicables; l'app els mou amb les ordres de l'X-Plane (OFF / ON / XFEED) i es veuen bé a l'app. |
| START de la clau | App | Provat només amb el motor en marxa (el motor d'arrencada gira 3 s i la clau torna a BOTH). Sense provar arrencant un motor aturat. |
| RotAIR (maquinari) | App | Els botons i rodes físics del RotAIR encara van només a l'MSFS. |
