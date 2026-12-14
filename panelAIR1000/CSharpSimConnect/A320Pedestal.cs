using System.Drawing.Drawing2D;

namespace panelAIR1000
{
    // ═════════════════════════════════════════════════════════════════════════════════════════
    //  PEDESTAL A320 — capa independent que puja des de baix (botó PED), com l'overhead.
    //  Coordenades de referència: la imatge del pedestal girada en vertical (1998 x 3216 px),
    //  × 0,625 = unitats lògiques (amplada 1250, com l'overhead i el panell principal).
    //  Fase 1: dibuix i elements tocables i animats a l'app (sense enllaç amb el simulador, menys el
    //  quadrant de gas, que és el mateix element MIP_THROTTLE del panell principal).
    // ═════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>Element que s'arrossega amb el dit (el panell no es desplaça mentre s'arrossega).</summary>
    internal interface IOhDraggable { bool Grabbing { get; } void DragTo(PointF p); }

    public sealed partial class A320OverheadControl
    {
        /// <summary>(prova, disseny de l'RMP nou) true = es dibuixa l'RMP nou; l'app encara fa servir l'antic.</summary>
        internal static bool RmpV2 = true;   // (Pere 2026-12-01: aprovat, ja és el de l'app)
        internal static bool AcpNew = true;   // (Pere 2026-12-02: ACP nou, fet a partir de la seva captura)
        internal static bool LowerNew = true;   // (Pere 2026-12-03: part estreta del pedestal refeta a partir de la seva captura del Fenix)
        internal static bool LtNew = true;    // (Pere 2026-12-03: FLOOD LT / INTEG LT / AIDS / DFDR nous, fets a partir de les seves captures)
        internal static bool AtcNew = true;   // (Pere 2026-12-03: ATC / TCAS nou, fet a partir de la seva captura; false = l'antic)
        internal static bool WxNew = true;    // (Pere 2026-12-02: radar nou, fet a partir de la seva captura; false = l'antic)
        internal static bool EngNew = true;   // (Pere 2026-12-01: aprovat) panell ENG retallat, placa "1 2" estreta sota el gas i ENG MASTER nous
        const float PedK = 0.625f;
        /// <summary>Escala de px de referència a unitats lògiques (per als elements del pedestal).</summary>
        public const float PedKPublic = PedK;
        /// <summary>Alçada lògica del pedestal (inclou el pom de la GRAVITY GEAR, que sobresurt per baix).</summary>
        public const float PedLH = 3216f * PedK;

        /// <summary>Vidre de la MCDU de l'esquerra (unitats lògiques): on va la finestra pop-out de la MCDU.</summary>
        /// <summary>Desplaçament de la MCDU dreta respecte de l'esquerra (px de referència).</summary>
        const float PedMcdu2Dx = 1334f;
        static readonly RectangleF PedMcdu1Glass = RectangleF.FromLTRB(155 * PedK, (65 + McduScrDy) * PedK, 495 * PedK, (360 + McduScrDy) * PedK);
        /// <summary>
        /// MCDU esquerra: pantalla i 12 tecles laterals baixades fins que la vora de baix de l'embut queda a 5 de la planxa
        /// de les tecles de control (aquesta comença a 372 + 3/4 de l'alçada d'una tecla de control, 36 × 0,95 × 0,75).
        /// </summary>
        const float McduScrDy = 36f * 0.95f * 0.75f - 5f;

        // ── Graella de text de la pantalla de la MCDU (la mateixa per a ToLiss, FBW i Fenix): 14 files iguals dins el
        //    vidre, amb un marge de 4 (px de referència) a dalt i a baix. Les línies de dades (files 2, 4 … 12) queden
        //    a l'alçada de les ratlles de les tecles laterals. ──
        public const float McduTextInsetY = 4f;
        const float McduRowH = (295f - 2 * McduTextInsetY) / 14f;
        /// <summary>Centre vertical d'una fila de text de la MCDU (0 títol … 13 scratchpad), en px de referència.</summary>
        static float McduRowY(int row) => 65 + McduScrDy + McduTextInsetY + (row + 0.5f) * McduRowH;

        static readonly PointF[] PedFramePoly = MakePedFrame();
        /// <summary>Racons a banda i banda on el pedestal s'estreny (sota la part ampla, fins a baix): s'hi pinta la paret.</summary>
        static readonly RectangleF[] PedWells =
        {
            RectangleF.FromLTRB(SideL0 * PedK - 14f, 1930 * PedK + 14f, 272 * PedK - 14f, 3100 * PedK + 14f),
            RectangleF.FromLTRB(1696 * PedK + 14f, 1930 * PedK + 14f, SideR1 * PedK + 14f, 3100 * PedK + 14f),
        };
        /// <summary>
        /// Escala i desplaçament amb què es mostra el pedestal perquè el seu marc (de SideL0 − 14 a SideR1 + 14, unitats
        /// lògiques) ocupi a la pantalla el mateix que el de l'overhead (de 12 a 1238).
        /// </summary>
        // (2026-11-28, Pere: el pedestal ocupa tota l'amplada de la pantalla; abans igual que l'overhead, 12 … 1238)
        const float OvhFrameL = 0f, OvhFrameR = LW;
        const float PedFrameL = SideL0 * PedK - 14f, PedFrameR = SideR1 * PedK + 14f;
        const float PedA = (OvhFrameR - OvhFrameL) / (PedFrameR - PedFrameL);
        const float PedShiftX = PedFrameL - OvhFrameL / PedA;
        static PointF[] MakePedFrame()
        {
            // Com l'overhead: marc de gruix constant (14 unitats lògiques entre la vora dels panells i la vora del
            // marc) i cantonades de radi 2,5 (el mateix que els panells). Envolupant dels panells (px de referència):
            //   part ampla x 66.6..1925.4, y 30..1930 · part estreta x 272..1696, fins a y 2987 (tires estriades fins a 3100)
            const float gap = 14f;
            float L = SideL0 * PedK - gap, Rr = SideR1 * PedK + gap, T = 30 * PedK - gap, Yw = 1930 * PedK + gap;
            float NL = 272 * PedK - gap, NR = 1696 * PedK + gap, B = 3100 * PedK + gap;   // a baix, sota les tires estriades
            return Oh.RoundAll(new PointF[]
            {
                new(L, T), new(Rr, T), new(Rr, Yw), new(NR, Yw), new(NR, B), new(NL, B), new(NL, Yw), new(L, Yw)
            }, 2.5f);
        }

        // Columnes laterals (MCDU, RMP, ACP...): estretes perquè quedin a 6 unitats lògiques (9,6 px de referència) de
        // la columna central, com l'espai entre panells de l'overhead; el mateix retall a la vora exterior (simètric).
        //   esquerra: 62..595 → 66.6..590.4 · dreta: 1396..1929 → 1399.6..1925.4
        const float SideL0 = 66.6f, SideL1 = 590.4f, SideR0 = 1399.6f, SideR1 = 1925.4f;
        static float SideX(float x) => x switch { 62f => SideL0, 595f => SideL1, 1396f => SideR0, 1929f => SideR1, _ => x };

        /// <summary>Pom de la GRAVITY GEAR (sobresurt per sota del marc; la capa no el retalla).</summary>
        static readonly PointF[] PedGearKnob =
        {
            new(946 * PedK, 3108 * PedK), new(1006 * PedK, 3108 * PedK), new(1056 * PedK, 3168 * PedK),
            new(1046 * PedK, 3206 * PedK), new(908 * PedK, 3206 * PedK), new(898 * PedK, 3168 * PedK)
        };

        // ── Mòdul MCDU del panell principal (botó MCDU): la MCDU esquerra sencera, desplaçada perquè quedi centrada a
        //    l'amplada lògica (així el control del mòdul la mostra sencera amb el mateix mecanisme de dibuix) ──
        /// <summary>Desplaçament (px de referència) de la MCDU del mòdul: el centre de la MCDU al centre de l'amplada lògica.</summary>
        const float McduModDx = LW / PedK / 2f - (SideL0 + SideL1) / 2f;
        /// <summary>Amplada i alçada lògiques de la MCDU sencera (planxa de sota: 66,6..590,4 × 30..856 px de referència).</summary>
        public const float McduUnitLW = (SideL1 - SideL0) * PedK, McduUnitLH = (856f - 30f) * PedK;
        /// <summary>Contorn de la MCDU del mòdul (unitats lògiques), per retallar-ne la finestra.</summary>
        static readonly PointF[] McduModFrame = Oh.RoundAll(new PointF[]
        {
            new((SideL0 + McduModDx) * PedK, 30 * PedK), new((SideL1 + McduModDx) * PedK, 30 * PedK),
            new((SideL1 + McduModDx) * PedK, 856 * PedK), new((SideL0 + McduModDx) * PedK, 856 * PedK)
        }, 2.5f);

        void BuildPedestal(bool mcduOnly = false)
        {
            const float k = PedK;
            RectangleF R(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * k, y0 * k, x1 * k, y1 * k);
            PointF Pt(float x, float y) => new(x * k, y * k);
            void Lb(string t, float x, float y, float size, bool bold = true) => _silk.Add(new OhLabel(t, x * k, y * k, size, Oh.Silk, bold));
            void Vt(string t, float x, float y, float size) => _silk.Add(new OhVText(t, x * k, y * k, size));
            // DZUS (mida i osca com a l'overhead) només on n'hi ha a la imatge de referència: l = alçades a la vora esquerra, r = a la dreta
            // lc / rc = alçades dels cargols d'estrella grans que van a la mateixa osca que un DZUS
            float[] Sk(float[]? v) => (v ?? Array.Empty<float>()).Select(y => y * k).ToArray();
            void Pp(float x0, float y0, float x1, float y1, float[]? l = null, float[]? r = null, float[]? lc = null, float[]? rc = null) =>
                _silk.Add(new OhPanel(R(SideX(x0), y0, SideX(x1), y1), Sk(l), Sk(r), 1.5f, 2.5f, Sk(lc), Sk(rc)));
            float[] Y(params float[] v) => v;
            // cargols solts (no DZUS), en px de referència: estrella gran, estrella petit, "+" encastat, ranura petit
            void ScX(params float[] xy) { for (int i = 0; i < xy.Length; i += 2) _silk.Add(new OhScrew(PedScrewKind.Cross, xy[i] * k, xy[i + 1] * k, 8.4f)); }
            void ScP(params float[] xy) { for (int i = 0; i < xy.Length; i += 2) _silk.Add(new OhScrew(PedScrewKind.Plus, xy[i] * k, xy[i + 1] * k, 6.2f)); }
            void ScL(params float[] xy) { for (int i = 0; i < xy.Length; i += 2) _silk.Add(new OhScrew(PedScrewKind.Slot, xy[i] * k, xy[i + 1] * k, 8.4f)); }
            void ScS(params float[] xy) { for (int i = 0; i < xy.Length; i += 2) _silk.Add(new OhScrew(PedScrewKind.Slot, xy[i] * k, xy[i + 1] * k, 6.2f)); }
            void Wl(params float[] xy)
            {
                var pts = new PointF[xy.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = Pt(xy[i * 2], xy[i * 2 + 1]);
                _silk.Add(new OhLine(Oh.Silk, 1.3f, pts));
            }
            OhKey PK(string id, float cx, float cy, float w, float h, string l1, string? l2 = null, float maxText = 13f, bool momentary = true)
            {
                var kk = Key(id, (cx - w / 2) * k, (cy - h / 2) * k, w * k, h * k, l1);
                kk.Label2 = l2; kk.MaxText = maxText; kk.Momentary = momentary;
                return kk;
            }
            OhRoundKey RK(string id, float cx, float cy, float r, string label) => Add(new OhRoundKey(id, cx * k, cy * k, r * k, label));
            OhKnob Kn(string id, float cx, float cy, float r, int index, float[] angles, KnobStyle st = KnobStyle.Pointer) => Knob(id, cx * k, cy * k, r, index, angles, st);
            OhToggle HTog(string id, float cx, float cy, int n, int index)
            {
                var t = TogS(id, cx * k, cy * k, n, index, ToggleStyle.Metal, 8f).MakeHorizontal();
                t.ZoneWidth = 34f; t.ZoneHeight = 20f;
                return t;
            }
            float[] Brt = { -140, -105, -70, -35, 0, 35, 70, 105, 140 };   // (Pere 2026-12-03: com a mínim 8 trams)

            // ═══════════════ MCDU (capità a l'esquerra, primer oficial a la dreta) ═══════════════
            void Mcdu(string p, float dx)
            {
                // L = MCDU refeta segons la imatge de referència i la captura del Fenix. Ara les dues MCDU són iguals
                // (la de la dreta, la mateixa desplaçada dx); la branca antiga (!L) es conserva però ja no s'usa.
                bool L = true;
                // el conjunt de tecles de control i la seva planxa, un 5% més petit (respecte del seu cantó de dalt a
                // l'esquerra, 118 / 372)
                const float CtlK = 0.95f;
                // i desplaçat 5 cap a la dreta i 3/4 de l'alçada d'una tecla de control cap avall (36 × 0,95 × 0,75)
                const float CtlDx = 5f, CtlDy = 36f * CtlK * 0.75f;
                float Cx(float x) => L ? 118 + (x - 118) * CtlK + CtlDx : x;
                float Cy(float y) => L ? 372 + (y - 372) * CtlK + CtlDy : y;
                PointF CP(float x, float y) => Pt(Cx(x) + dx, Cy(y));
                if (L)
                {
                    // 1) planxa de sota: llisa, sense osques (els DZUS hi queden per sobre)
                    // (mòdul MCDU del panell principal: la MCDU es construeix desplaçada; la planxa fa la mateixa amplada)
                    if (dx == 0 || dx == PedMcdu2Dx) Pp(62 + dx, 30, 595 + dx, 856);
                    else Pp(SideL0 + dx, 30, SideL1 + dx, 856);
                    // 2) planxa de la cara (tecles laterals, lletres i números): osques DZUS a la meitat de dalt; a la
                    //    meitat de baix va per dins de la nansa
                    _silk.Add(new OhMcduFace(k, dx));
                    // nansa d'extracció: braços des del capdamunt de les frontisses, desviament als DZUS de baix i tram de baix
                    _silk.Add(new OhMcduHandle(k, dx));
                    // 6 DZUS: 4 a les cantonades i 2 sobre les frontisses
                    foreach (var (sx, sy) in new[] { (83.04f, 75f), (573.96f, 75f), (83.04f, 453f), (573.96f, 453f), (83.04f, 813f), (573.96f, 813f) })
                        _silk.Add(new OhScrew(PedScrewKind.Dzus, (sx + dx) * k, sy * k, 8.4f));
                    // 3) planxa de les tecles de control (DIR…DATA i una tecla buida, F-PLN…MCDU MENU, AIR PORT i una buida,
                    //    fletxes), aixecada sobre la cara (tecles de 52 × 36 a pas de 64 × 48: dues files de 6 i bloc de 2
                    //    columnes a sota)
                    _silk.Add(new OhPanel(Oh.RoundAll(new[] { CP(118, 372), CP(502, 372), CP(502, 470),
                                                              CP(246, 470), CP(246, 616), CP(118, 616) }, 4f * k), Array.Empty<PointF>()));
                    // pantalla enfonsada dins la cara: forat (vora exterior = marc de la MCDU dreta), parets còniques i pantalla de sempre al fons
                    var glass = PedMcdu1Glass; glass.Offset(dx * k, 0);
                    _silk.Add(new OhMcduWell(R(143 + dx, 53 + McduScrDy, 507 + dx, 372 + McduScrDy), glass, 12f * k, 6f * k));
                    // text de la pantalla (ToLiss: llegit dels datarefs; amb el Fenix hi va la finestra pop-out a sobre)
                    Add(new OhMcduText(p + "_SCREEN", glass));
                    // 5 llums d'avís de la part de dalt (apagats: càpsules negres), entre la vora de la cara i l'embut,
                    // repartits per igual entre els dos LED i centrats a la MCDU
                    float ay = (36 + 53 + McduScrDy) / 2f;
                    for (int a = 0; a < 5; a++)
                        _silk.Add(new OhAnnPill(R(195.5f + a * 66 - 25 + dx, ay - 7, 195.5f + a * 66 + 25 + dx, ay + 7)));
                }
                else
                {
                    Pp(62 + dx, 30, 595 + dx, 856, Y(75, 215, 455), Y(75, 455));
                    _silk.Add(new OhScreen(R(143 + dx, 53, 507 + dx, 372), R(155 + dx, 65, 495 + dx, 360), 12f * k, false));
                }
                if (L)
                {
                    // dos cercles blancs encastats (com a la captura), a l'alçada dels llums d'avís i simètrics respecte d'ells
                    float wy = (36 + 53 + McduScrDy) / 2f;
                    _silk.Add(new OhWhiteDome((131 + dx) * k, wy * k, 15f * k));
                    _silk.Add(new OhWhiteDome((524 + dx) * k, wy * k, 15f * k));
                }
                else
                {
                    _silk.Add(new OhLed((131 + dx) * k, 48 * k, 8f * k));
                    _silk.Add(new OhLed((510 + dx) * k, 46 * k, 8f * k));
                }
                for (int i = 0; i < 6; i++)
                {
                    // (MCDU esquerra: + 22,5 perquè la ratlla de la 1a tecla arribi a la pantalla a l'alçada de la part de
                    //  baix de la 1a línia de dades, mesurat sobre la popout del Fenix i ajustat a ull per en Pere)
                    float y = 103 + i * 43.4f + (L ? McduScrDy + 22.5f : 0);
                    if (L)
                    {
                        // tecles com les de la MCDU dreta, una mica més cap a la vora del panell; la ratlla travessa
                        // la planxa i baixa per la paret del con fins a la pantalla (convergeix: la pantalla és més petita)
                        // model del ToLiss: la ratlla va recta de la tecla a la vora de la pantalla, on arriba al centre
                        // de la línia de dades; puja cap a la pantalla 0,5° a la 1a tecla, 1° a la 2a … 3° a la 6a
                        // (la tecla queda una mica més avall que la seva línia)
                        float yd = McduRowY(2 * (i + 1));
                        float rise = (float)Math.Tan((i + 1) * 0.5 * Math.PI / 180) * (155 - 131);
                        float yk = yd + rise;
                        PK(p + "_LSK" + (i + 1) + "L", 111 + dx, yk, 40, 26, "—");
                        PK(p + "_LSK" + (i + 1) + "R", 539 + dx, yk, 40, 26, "—");
                        // horitzontal fins a la vora de l'embut (143 / 507) i, a dins, inclinada fins a la pantalla
                        Wl(131 + dx, yk, 143 + dx, yk, 155 + dx, yd);
                        Wl(519 + dx, yk, 507 + dx, yk, 495 + dx, yd);
                    }
                    else
                    {
                        PK(p + "_LSK" + (i + 1) + "L", 117 + dx, y, 40, 26, "—");
                        PK(p + "_LSK" + (i + 1) + "R", 533 + dx, y, 40, 26, "—");
                    }
                }
                if (L)
                {
                    // BRT i DIM: dues tecles a la planxa de la cara, a la dreta de les tecles de control
                    PK(p + "_BRT", 522 + dx, Cy(398), 40, 36, "BRT");
                    PK(p + "_DIM", 522 + dx, Cy(446), 40, 36, "DIM");
                }
                else
                {
                    Lb("BRT", 533 + dx, 363, 9f);
                    Kn(p + "_BRT", 508 + dx, 393, 8f, 8, Brt, KnobStyle.Round);
                }
                // tecles de funció
                (string a, string? b, float x, float y, float h)[] fk = L
                    ? new (string, string?, float, float, float)[]
                    {
                        // més petites i repartides per igual; separació vertical entre files ×2 (pas de 48). Etiquetes i
                        // ordre com al Fenix: tecla buida a la dreta de DATA i a la dreta d'AIR PORT; fletxes ← ↑ i → ↓
                        ("DIR", null, 148, 398, 36), ("PROG", null, 212, 398, 36), ("PERF", null, 276, 398, 36), ("INIT", null, 340, 398, 36), ("DATA", null, 404, 398, 36), ("", null, 468, 398, 36),
                        ("F-PLN", null, 148, 446, 36), ("RAD", "NAV", 212, 446, 36), ("FUEL", "PRED", 276, 446, 36), ("SEC", "F-PLN", 340, 446, 36), ("ATC", "COMM", 404, 446, 36), ("MCDU", "MENU", 468, 446, 36),
                        ("AIR", "PORT", 148, 494, 36), ("", null, 212, 494, 36),
                        ("←", null, 148, 542, 36), ("↑", null, 212, 542, 36),
                        ("→", null, 148, 590, 36), ("↓", null, 212, 590, 36)
                    }
                    : new (string, string?, float, float, float)[]
                    {
                        ("DIR", null, 152, 403, 40), ("PROG", null, 222, 403, 40), ("PERF", null, 289, 403, 40), ("INIT", null, 359, 403, 40), ("DATA", null, 429, 403, 40),
                        ("F-PLN", null, 152, 455, 44), ("RAD", "NAV", 221, 455, 44), ("FUEL", "PRED", 289, 455, 44), ("SEC", "F-PLN", 360, 455, 44), ("ATC", "COMM", 429, 455, 44), ("MCDU", "MENU", 497, 455, 44),
                        ("AIR", "PORT", 152, 500, 44), ("↑", null, 221, 500, 44), ("NEXT", "PAGE", 152, 552, 44), ("↓", null, 221, 552, 44),
                        ("←", null, 152, 600, 38), ("→", null, 221, 600, 38)
                    };
                foreach (var f in fk)
                {
                    string id = f.a.Length == 0 ? p + "_BLANK" + (f.y < 420 ? "1" : "2")
                              : p + "_" + (f.a + (f.b ?? "")).Replace("-", "").Replace("↑", "UP").Replace("↓", "DOWN").Replace("←", "PREV").Replace("→", "NEXT");
                    bool arrow = f.a is "↑" or "↓" or "←" or "→";
                    var fkey = PK(id, Cx(f.x) + dx, Cy(f.y), L ? 52 * CtlK : 60, L ? f.h * CtlK : f.h, f.a, f.b, L && arrow ? 30f : 12f);
                    if (L && arrow) fkey.ArrowDir = f.a switch { "↑" => 1, "↓" => 2, "←" => 3, _ => 4 };
                }
                // lletres
                string[] rows = { "ABCDE", "FGHIJ", "KLMNO", "PQRST", "UVWXY" };
                float[] lx = { 296, 349, 401, 453, 505 };
                // (MCDU esquerra: les 6 files, de la A…E a la Z…CLR, repartides per igual entre 536 i 809)
                float[] ly = L ? new float[] { 536, 590.6f, 645.2f, 699.8f, 754.4f } : new float[] { 536, 589, 643, 697, 750 };
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 5; c++)
                    {
                        var key = PK(p + "_KEY_" + rows[r][c], lx[c] + dx, ly[r], 42, 40, rows[r][c].ToString(), null, L ? 18f : 15f);
                        if (L) key.TextScale = 1.3f;
                        if (L && "ENSW".Contains(rows[r][c])) { key.BoxLabel = true; key.TextScale = 1.05f; }
                    }
                PK(p + "_KEY_Z", lx[0] + dx, 809, 42, 40, "Z", null, L ? 18f : 15f).TextScale = L ? 1.3f : 1f;
                if (L)
                {
                    // com al Fenix: barra de dividir i SP (espai)
                    PK(p + "_KEY_DIV", lx[1] + dx, 809, 42, 40, "/", null, 18f).TextScale = 1.3f;
                    PK(p + "_KEY_SP", lx[2] + dx, 809, 42, 40, "SP", null, 14f).TextScale = 1.1f;
                }
                else
                {
                    PK(p + "_KEY_SLASH2", lx[1] + dx, 809, 42, 40, "-", null, 15f);   // − (signe)
                    PK(p + "_KEY_PLUS", lx[2] + dx, 809, 42, 40, "+", null, 15f);
                }
                PK(p + "_KEY_OVFY", lx[3] + dx, 809, 42, 40, "OVFY", "Δ", 10f);
                PK(p + "_KEY_CLR", lx[4] + dx, 809, 42, 40, "CLR", null, 11f);
                // xifres (tecles rodones)
                // (MCDU esquerra, com al Fenix: l'última és +/-)
                string[] num = { "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "0", L ? "+/-" : "/" };
                // (MCDU esquerra: més petites, i pujades fins que la fila de baix acaba on acaben les lletres, a 829)
                float[] nx = L ? new float[] { 145, 195, 245 } : new float[] { 142, 195, 247 };
                float[] ny = L ? new float[] { 661, 711, 761, 811 } : new float[] { 659, 713, 765, 818 };
                for (int i = 0; i < 12; i++)
                {
                    string id = num[i] == "." ? "DOT" : num[i] == "/" ? "SLASH" : num[i] == "+/-" ? "PLUSMINUS" : num[i];
                    RK(p + "_KEY_" + id, nx[i % 3] + dx, ny[i / 3], L ? 18 : 21, num[i]);
                }
                // llums FAIL / FMGC i MCDU MENU (franges verticals fosques); a la MCDU esquerra, simètriques respecte del
                // centre de la cara (FAIL/FMGC més a la dreta i MCDU MENU una mica més a la dreta)
                // (MCDU esquerra: gairebé a tocar del braç de la nansa)
                // (i 5 cap endins cadascuna, simètriques: FAIL/FMGC a la dreta amb les tecles de control, MCDU MENU a l'esquerra)
                // (sense text: només la part negra)
                float fx0 = (L ? 84 : 80) + dx, mx0 = (L ? 547 : 536) + dx;
                _silk.Add(new OhBlock(R(fx0, 578, fx0 + 26, 724), Color.FromArgb(44, 48, 53), Color.FromArgb(22, 24, 27), 3f));
                _silk.Add(new OhBlock(R(mx0, 578, mx0 + 26, 724), Color.FromArgb(44, 48, 53), Color.FromArgb(22, 24, 27), 3f));
            }
            // mòdul MCDU del panell principal: només la MCDU esquerra, centrada a l'amplada lògica (veure McduModDx)
            if (mcduOnly)
            {
                Mcdu("PED_MCDU1", McduModDx);
                // la tecla buida de la dreta de DATA és el botó ZOOM (només en aquest mòdul): taronja i amb el rètol
                if (_byId.TryGetValue("PED_MCDU1_BLANK1", out var zk) && zk is OhKey zkey) { zkey.Label = "ZOOM"; zkey.Orange = true; zkey.MaxText = 11f; }
                return;
            }
            Mcdu("PED_MCDU1", 0);
            Mcdu("PED_MCDU2", PedMcdu2Dx);

            // ═══════════════ RMP ═══════════════
            void Rmp(string p, float dx, string act, string stby)
            {
                if (RmpV2) { RmpNew(p, dx, act, stby); return; }
                Pp(62 + dx, 866, 595 + dx, 1182, Y(915, 1130), Y(915, 1130));
                Lb("ACTIVE", 190 + dx, 888, 15f); Lb("STBY/CRS", 452 + dx, 888, 15f);
                Seg(p + "_ACTIVE", (118 + dx) * k, 906 * k, 152 * k, 48 * k, act, 6);
                var xf = Key(p + "_XFER", (288 + dx) * k, 902 * k, 56 * k, 56 * k, "");
                xf.Arrows = true; xf.Momentary = true;
                Seg(p + "_STBY", (383 + dx) * k, 906 * k, 152 * k, 48 * k, stby, 6);
                xf.OnChange = _ =>
                {
                    if (SimDriven) return;   // amb simulador, el canvi el fa l'avió (si no, la pantalla rebota)
                    var a = (OhSeg7)_byId[p + "_ACTIVE"]; var s = (OhSeg7)_byId[p + "_STBY"];
                    string t = a.Text; SetDisplay(p + "_ACTIVE", s.Text); SetDisplay(p + "_STBY", t);
                };
                void RKey(string id, float cx, float cy, string label, string? group, bool on = false)
                {
                    var kk = PK(id, cx + dx, cy, 58, 32, label, null, 12f, false);
                    kk.Led = true; kk.Group = group; kk.On = on;
                }
                RKey(p + "_VHF1", 117, 1000, "VHF1", p + "COM", true);
                RKey(p + "_VHF2", 186, 1000, "VHF2", p + "COM");
                RKey(p + "_VHF3", 259, 1000, "VHF3", p + "COM");
                RKey(p + "_HF1", 117, 1052, "HF1", p + "COM");
                Round(p + "_SEL", (186 + dx) * k, 1048 * k, 9.5f);
                Lb("SEL", 186 + dx, 1030, 8.2f);
                RKey(p + "_HF2", 259, 1052, "HF2", p + "COM");
                RKey(p + "_AM", 328, 1052, "AM", null);
                float[] dk = new float[12];
                for (int i = 0; i < 12; i++) dk[i] = i * 30f;
                Kn(p + "_TUNING_KNOB", 422 + dx, 1036, 28f, 0, dk, KnobStyle.Round).Wrap = true;
                _silk.Add(new OhTitle("STBY NAV", (316 + dx) * k, 1097 * k, (110 + dx) * k, (500 + dx) * k, 9f));
                RKey(p + "_NAV", 137, 1144, "NAV", null);
                RKey(p + "_VOR", 205, 1144, "VOR", p + "NAV");
                RKey(p + "_ILS", 270, 1144, "ILS", p + "NAV");
                RKey(p + "_MLS", 337, 1144, "MLS", p + "NAV");
                RKey(p + "_ADF", 402, 1144, "ADF", p + "NAV");
                RKey(p + "_BFO", 468, 1144, "BFO", null);
                Lb("ON", 532 + dx, 1110, 9f); Lb("OFF", 532 + dx, 1166, 9f);
                TogS(p + "_ON_OFF", (532 + dx) * k, 1138 * k, 2, 0, ToggleStyle.Bat, 10f);
            }
            // RMP nou (disseny de Pere): rètols més petits, pantalles més amunt, LED en triangle a sobre de cada tecla, SEL com a
            // indicació, rotatiu doble estriat, fila de NAV … BFO més avall i tapa a la tecla NAV
            void RmpNew(string p, float dx, string act, string stby)
            {
                Pp(62 + dx, 866, 595 + dx, 1182, Y(915, 1130), Y(915, 1130));
                Lb("ACTIVE", 190 + dx, 884, 11f); Lb("STBY/CRS", 452 + dx, 884, 11f);
                Seg(p + "_ACTIVE", (118 + dx) * k, 896 * k, 152 * k, 48 * k, act, 6);
                var xf = Key(p + "_XFER", (304.5f + dx) * k, 902 * k, 44 * k, 36 * k, "");   // (centrada entre les dues pantalles: 270 … 383)   // més petita, una fletxa amb dues puntes (Pere: +10% ample, -10% alt)
                xf.ArrowDouble = true;
                xf.Arrows = true; xf.Momentary = true;
                Seg(p + "_STBY", (383 + dx) * k, 896 * k, 152 * k, 48 * k, stby, 6);
                xf.OnChange = _ =>
                {
                    if (SimDriven) return;   // amb simulador, el canvi el fa l'avió (si no, la pantalla rebota)
                    var a = (OhSeg7)_byId[p + "_ACTIVE"]; var s = (OhSeg7)_byId[p + "_STBY"];
                    string t = a.Text; SetDisplay(p + "_ACTIVE", s.Text); SetDisplay(p + "_STBY", t);
                };
                OhKey RKey(string id, float cx, float cy, string label, string? group, bool on = false)
                {
                    // (Pere) un 10% més altes només cap amunt (la vora de baix no es mou), cantonades amb la meitat de radi, i tot
                    // (tecles, triangles i SEL) pujat l'alçada d'un triangle (7 px de referència)
                    const float up = 7f, hh = 32 * 1.1f;
                    var kk = PK(id, cx + dx, cy + 16 - hh / 2 - up, 58, hh, label, null, 12f, false);
                    kk.CornerR = 1.25f;
                    kk.LedTri = true; kk.Group = group; kk.On = on;
                    return kk;
                }
                RKey(p + "_VHF1", 117, 1004, "VHF1", p + "COM", true);
                RKey(p + "_VHF2", 186, 1004, "VHF2", p + "COM");
                RKey(p + "_VHF3", 259, 1004, "VHF3", p + "COM");
                // LOAD (només el FBW el té): a la dreta de VHF3; amagada fins que es carrega el FBW
                if (RmpV2) RKey(p + "_LOAD", 328, 1004, "LOAD", null).Hidden = true;
                RKey(p + "_HF1", 117, 1064, "HF1", p + "COM");
                Add(new OhSelInd(p + "_SEL", (186 + dx) * k, (1058 - 7) * k, 9.5f));
                RKey(p + "_HF2", 259, 1064, "HF2", p + "COM");
                RKey(p + "_AM", 328, 1064, "AM", null);
                float[] dk = new float[12];
                for (int i = 0; i < 12; i++) dk[i] = i * 30f;
                // (Pere) mogut cap a la dreta un 20% del diàmetre de l'anell gran (0,4 · 34 = 13,6 → 21,8 px de referència) perquè les
                // zones no toquin la tecla AM. Quatre zones a partir del centre: a dalt − / + dels enters (més grans), a baix
                // − / + dels decimals.
                var tk = Kn(p + "_TUNING_KNOB", 428 + 0.4f * 34f / k + dx, 1036, 34f, 0, dk, KnobStyle.Dual);
                tk.Wrap = true; tk.DualZones = true;
                // sense simulador, la pantalla STBY canvia sola: enters 118 … 136, decimals de 0,025 en 0,025
                tk.OnStep = (dir, fine) =>
                {
                    if (SimDriven || _byId.GetValueOrDefault(p + "_STBY") is not OhSeg7 sd) return;
                    if (!double.TryParse(sd.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double fq)) return;
                    int mhz = (int)Math.Floor(fq), khz = (int)Math.Round((fq - mhz) * 1000);
                    if (fine) khz = ((khz + dir * 25) % 1000 + 1000) % 1000;
                    else mhz = 118 + ((mhz - 118 + dir) % 19 + 19) % 19;
                    SetDisplay(p + "_STBY", $"{mhz}.{khz:000}");
                };
                _silk.Add(new OhTitle("STBY NAV", (316 + dx) * k, 1112 * k, (110 + dx) * k, (500 + dx) * k, 9f));
                var nav = RKey(p + "_NAV", 137, 1160, "NAV", null);
                RKey(p + "_VOR", 205, 1160, "VOR", p + "NAV");
                RKey(p + "_ILS", 270, 1160, "LS", p + "NAV");
                RKey(p + "_MLS", 337, 1160, "GLS", p + "NAV");
                RKey(p + "_ADF", 402, 1160, "ADF", p + "NAV");
                RKey(p + "_BFO", 468, 1160, "BFO", null);
                // tapa de la tecla NAV (es pot obrir i tancar)
                // la tapa cobreix la tecla i el seu LED de sobre
                // (oberta uns 115°: no tant com les de l'overhead, perquè no tapi la tecla HF1 de sobre)
                var ng = Guarded(nav, Color.FromArgb(150, 158, 166), 40);
                ng.Cover = RectangleF.FromLTRB(nav.Bounds.X, nav.Bounds.Y - 11, nav.Bounds.Right, nav.Bounds.Bottom);
                ng.OpenDeg = 115f;   // (Pere: oberta uns 115°)
                Lb("ON", 532 + dx, 1108, 9f); Lb("OFF", 532 + dx, 1170, 9f);
                TogS(p + "_ON_OFF", (532 + dx) * k, 1140 * k, 2, 0, ToggleStyle.Bat, 10f);
            }
            Rmp("PED_RMP1", 0, "123.750", "132.500");
            Rmp("PED_RMP2", 1334, "122.500", "132.750");

            // ═══════════════ ACP ═══════════════
            // ACP nou (Pere 2026-12-02, aprovat a la URL): la distribució i les peces de la seva captura sobre la planxa de l'app
            void AcpV2(string p, float dx)
            {
                Pp(62 + dx, 1190, 595 + dx, 1496, Y(1265, 1440), Y(1265, 1440));
                RectangleF RA(float cx, float cy, float w, float h) => R(cx - w / 2 + dx, cy - h / 2, cx + w / 2 + dx, cy + h / 2);
                float[] keyX = { 141.5f, 202, 262, 323, 384, 444, 503.6f };
                float[] knX = { 135, 198, 259.5f, 321.5f, 382, 443.5f, 505.5f };
                string[] tx = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
                string[] top = { "VHF 1", "VHF 2", "VHF 3", "HF 1", "HF 2", "INT", "CAB" };
                string[] bot = { "VOR1", "VOR2", "MKR", "ILS", "", "ADF1", "ADF2" };
                string[] botId = { "VOR1", "VOR2", "MKR", "ILS", "X5", "ADF1", "ADF2" };
                for (int i = 0; i < 7; i++)
                {
                    Add(new OhAcpKey(p + "_CALL_" + tx[i], RA(keyX[i], 1230, 50, 35), i < 5 ? "CALL" : i == 5 ? "MECH" : "ATT"));
                    Lb(top[i], knX[i] + dx, 1272, 9f);
                    Add(new OhAcpVol(p + "_VOL_" + tx[i], Pt(knX[i] + dx, 1302)));
                    if (bot[i].Length > 0) Lb(bot[i], knX[i] + dx, 1421.5f, 9f);
                    Add(new OhAcpVol(p + "_VOL_" + botId[i], Pt(knX[i] + dx, 1449)));
                }
                Lb("INT", 169 + dx, 1350, 9f); Lb("RAD", 169 + dx, 1408, 9f);
                Add(new OhAcpIntRad(p + "_INT_RAD", Pt(169 + dx, 1379)));
                Add(new OhAcpKey(p + "_VOICE", RA(266.5f, 1375, 54, 37), "VOICE", true, "ON") { Toggle = true });
                Add(new OhAcpKey(p + "_RESET", RA(327.4f, 1375, 54, 37), "RESET", true));
                Add(new OhAcpVol(p + "_VOL_PA", Pt(415.3f + dx, 1372.5f)));
                _silk.Add(new OhAcpPaSilk(dx));
                Add(new OhAcpKey(p + "_PA", RA(506, 1371, 52, 37), ""));
            }
            void Acp(string p, float dx)
            {
                if (AcpNew) { AcpV2(p, dx); return; }   // (l'ACP antic es manté aquí sota per si cal tornar-hi)
                Pp(62 + dx, 1190, 595 + dx, 1496, Y(1265, 1440), Y(1265, 1440));
                float[] xs = { 126, 192, 258, 324, 390, 456, 522 };
                string[] tx = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
                for (int i = 0; i < 7; i++)
                {
                    string cap = i < 5 ? "CALL" : i == 5 ? "MECH" : "ATT";
                    var kk = Key(p + "_CALL_" + tx[i], (xs[i] - 29 + dx) * k, 1207 * k, 58 * k, 30 * k, cap);
                    kk.LitText = true; kk.MaxText = 11f;
                    Lb(tx[i], xs[i] + dx, 1254, 10f);
                    Vol(p + "_VOL_" + tx[i], (xs[i] + dx) * k, 1294 * k, 15f);
                }
                _silk.Add(new OhBlock(R(70 + dx, 1335, 88 + dx, 1398), Color.FromArgb(44, 48, 53), Color.FromArgb(20, 22, 25), 2f));
                Vt("VOICE", 101 + dx, 1366, 8.2f);
                Lb("INT", 128 + dx, 1326, 9f); Lb("RAD", 128 + dx, 1388, 9f);
                TogS(p + "_INT_RAD", (128 + dx) * k, 1356 * k, 3, 1, ToggleStyle.Bat, 10f);
                Vt("LS", 190 + dx, 1362, 8.2f);
                Vol(p + "_VOL_LS", (226 + dx) * k, 1362 * k, 15f);
                Vol(p + "_VOL_MKR", (291 + dx) * k, 1362 * k, 15f);
                Vt("MKR", 330 + dx, 1362, 8.2f);
                foreach (var (id, x) in new[] { ("_CALL_X1", 383f), ("_CALL_X2", 447f) })
                {
                    var kk = Key(p + id, (x - 28 + dx) * k, 1360 * k, 56 * k, 30 * k, "CALL");
                    kk.LitText = true; kk.MaxText = 11f;
                }
                var pa = Key(p + "_PA", (488 + dx) * k, 1358 * k, 52 * k, 32 * k, ""); pa.Momentary = true;
                Vt("RESET", 552 + dx, 1362, 8.2f);
                _silk.Add(new OhBlock(R(563 + dx, 1335, 581 + dx, 1398), Color.FromArgb(44, 48, 53), Color.FromArgb(20, 22, 25), 2f));
                Wl(352 + dx, 1408, 352 + dx, 1400, 480 + dx, 1400, 480 + dx, 1408);
                Wl(488 + dx, 1408, 488 + dx, 1400, 545 + dx, 1400, 545 + dx, 1408);
                Lb("1 - VOR - 2", 158 + dx, 1422, 10f); Lb("1 - ADF - 2", 290 + dx, 1422, 10f);
                Lb("1 - SAT - 2", 420 + dx, 1422, 10f); Lb("PA", 520 + dx, 1422, 10f);
                string[] nav = { "VOR1", "VOR2", "ADF1", "ADF2", "SAT1", "SAT2", "PA" };
                for (int i = 0; i < 7; i++) Vol(p + "_VOL_" + nav[i], (xs[i] + dx) * k, 1456 * k, 15f);
            }
            Acp("PED_ACP1", 0);
            Acp("PED_ACP2", 1334);

            // ═══════════════ FLOOD LT / INTEG LT (capità) i FLOOD LT PED / AIDS / DFDR (primer oficial) ═══════════════
            if (LtNew)
            {
                // panells nous (A320LtProposal.cs); els mateixos Id que els antics
                Pp(62, 1504, 595, 1672, Y(1545), Y(1615));
                _silk.Add(new OhLtMainSilk());
                { var c = LtmP(255, 201); Add(new OhKnob("PED_FLOOD_LT_MAIN", c.X, c.Y, LtKnobR, 0, LtBrt, KnobStyle.Fluted)); }
                { var c = LtmP(565, 201); Add(new OhKnob("PED_INTEG_LT_MAIN", c.X, c.Y, LtKnobR, 0, LtBrt, KnobStyle.Fluted)); }
                Pp(1396, 1504, 1929, 1672, Y(1545), Y(1615));
                _silk.Add(new OhLtPedSilk());
                { var c = LtpP(255, 197); Add(new OhKnob("PED_FLOOD_LT_PED", c.X, c.Y, LtKnobR, 0, LtBrt, KnobStyle.Fluted)); }
                Add(new OhLtButton("PED_AIDS_PRINT", LtpP(562, 202), 72 * LtL));
                Add(new OhLtButton("PED_DFDR_EVENT", LtpP(866, 202), 72 * LtL));
            }
            else
            {
            Pp(62, 1504, 595, 1672, Y(1545), Y(1615));
            Lb("FLOOD LT", 175, 1525, 14f); Lb("MAIN PNL", 175, 1547, 10f);
            Kn("PED_FLOOD_LT_MAIN", 178, 1598, 19f, 0, Brt, KnobStyle.Round);
            Lb("OFF", 138, 1640, 9f); Lb("BRT", 222, 1640, 9f);
            Lb("INTEG LT", 320, 1525, 14f); Lb("MAIN PNL & PED", 325, 1547, 10f);
            Kn("PED_INTEG_LT_MAIN", 320, 1598, 19f, 0, Brt, KnobStyle.Round);
            Lb("OFF", 284, 1640, 9f); Lb("BRT", 368, 1640, 9f);

            Pp(1396, 1504, 1929, 1672, Y(1545), Y(1615));
            Lb("FLOOD LT", 1510, 1522, 14f); Lb("PED", 1510, 1543, 10f);
            Kn("PED_FLOOD_LT_PED", 1513, 1592, 19f, 0, Brt, KnobStyle.Round);
            Lb("OFF", 1474, 1640, 9f); Lb("BRT", 1556, 1640, 9f);
            Wl(1588, 1514, 1588, 1652); Wl(1743, 1514, 1743, 1652);
            Lb("AIDS", 1667, 1522, 13f); Lb("PRINT", 1667, 1545, 10f);
            Round("PED_AIDS_PRINT", 1667 * k, 1606 * k, 13f);
            Lb("DFDR", 1813, 1522, 13f); Lb("EVENT", 1813, 1545, 10f);
            Round("PED_DFDR_EVENT", 1813 * k, 1606 * k, 13f);
            }

            // ═══════════════ RADAR METEOROLÒGIC ═══════════════
            Pp(62, 1682, 595, 1930, Y(1730, 1875), Y(1730, 1875));
            if (WxNew)
            {
                // WXR de l'A320neo v2 (A320WxV2.cs, Pere 2026-12-08): es construeix a part i SetWxV2 el posa en lloc del
                // radar de l'app quan l'avió és el v2
                {
                    _wxV2Els.Clear(); _wxV2Silk.Clear(); _wxFxEls.Clear(); _wxFxSilk.Clear();
                    _wxV2Silk.Add(new OhWxV2Silk());
                    PointF Wp(PointF p) => W2P(p.X, p.Y);
                    _wxV2Els.Add(new OhAtcKnob("PED_WX2_CPT", Wp(W2CptC), 33 * W2L, W2SelA, 1, false));   // OFF, ALL WX, PATH WX, ELEVN, MAP
                    _wxV2Els.Add(new OhAtcKnob("PED_WX2_FO", Wp(W2FoC), 33 * W2L, W2SelA, 2, false));
                    _wxV2Els.Add(new OhAtcKnob("PED_WX2_GAIN", Wp(W2GainC), 17 * W2L, W2GainA, 5, true));  // 0 MIN … 5 AUTO … 10 MAX
                    _wxV2Els.Add(new OhWxV2Elevn("PED_WX2_ELEVN_CPT", Wp(W2ElCptC), 31 * W2L));
                    _wxV2Els.Add(new OhWxV2Elevn("PED_WX2_ELEVN_FO", Wp(W2ElFoC), 31 * W2L));
                    _wxV2Els.Add(new OhWxV2Lever("PED_WX2_SYS", Wp(W2LeverC), 25 * W2L, 0));              // 0 = 1, 1 = OFF, 2 = 2
                    _wxV2Els.Add(new OhWxV2Key("PED_WX2_TURB", W2R(W2TurbKey), W2R(W2TurbLed), "TURB"));
                    _wxV2Els.Add(new OhWxV2Key("PED_WX2_HZD", W2R(W2HzdKey), W2R(W2HzdLed), "HZD"));
                    _wxPage = _pages[_page];
                }
                int wxE0 = _els.Count, wxS0 = _silk.Count;
                // radar nou (A320WxProposal.cs / A320WxParts.cs); els mateixos Id que l'antic
                _silk.Add(new OhWxSilk());
                Add(new OhWxKnob("PED_WX_GAIN", WxGainC, WxRs, 57 * WxL, 44 * WxL, WxGainA, 5, false));
                Add(new OhWxKnob("PED_WX_TILT", WxTiltC, WxRs, 57 * WxL, 44 * WxL, WxTiltA, 15, false) { FfAngles = WxTiltFfA, FxAngles = WxTiltFxA });
                Add(new OhWxKnob("PED_WX_MODE", WxModeC, WxRs, 52 * WxL, 40 * WxL, WxModeA, 2, true));
                Add(new OhWxToggle("PED_WX_MULTISCAN", WxP(461, 102.5f), WxRb, 2, 1) { FfFrozen = true });   // 0 MAN, 1 AUTO
                Add(new OhWxToggle("PED_WX_GCS", WxP(712, 101), WxRb, 2, 1) { Spring = true, FfFrozen = true });   // 0 OFF, 1 AUTO; amb molla (torna a AUTO)
                Add(new OhWxToggle("PED_WX_SYS", WxP(366, 423.8f), WxRb, 3, 1));        // 0 SYS 1, 1 OFF, 2 SYS 2
                Add(new OhWxToggle("PED_WX_PWS", WxP(823.8f, 420), WxRb, 2, 0) { FfFrozen = true });        // 0 OFF, 1 AUTO
                _wxFxEls.AddRange(_els.Skip(wxE0)); _wxFxSilk.AddRange(_silk.Skip(wxS0));   // (el d'ara: el que SetWxV2 treu amb el v2)
            }
            else
            {
            Lb("GAIN", 167, 1698, 11f); Lb("MULTISCAN", 278, 1698, 11f); Lb("GCS", 387, 1698, 11f); Lb("TLT", 467, 1698, 11f);
            Kn("PED_WX_GAIN", 157, 1787, 19f, 4, new float[] { -140, -105, -70, -30, 0, 30, 70, 105, 140 }, KnobStyle.Fluted);
            foreach (var (t, x, y) in new[] { ("CAL", 162f, 1727f), ("-4", 120f, 1740f), ("+4", 205f, 1740f), ("-8", 104f, 1770f), ("+8", 230f, 1770f),
                                              ("-12", 108f, 1806f), ("+12", 236f, 1806f), ("MIN", 126f, 1840f), ("MAX", 212f, 1840f) })
                Lb(t, x, y, 9f);
            Lb("MAN", 214, 1722, 9f); HTog("PED_WX_MULTISCAN", 252, 1722, 2, 1); Lb("AUTO", 297, 1722, 9f);
            Lb("OFF", 348, 1722, 9f); HTog("PED_WX_GCS", 384, 1722, 2, 1); Lb("AUTO", 427, 1722, 9f);
            Lb("MODE", 330, 1756, 10f); Lb("WX+T+HZD", 330, 1774, 9f); Lb("WX+T", 283, 1790, 9f); Lb("MAP", 377, 1790, 9f); Lb("WX", 268, 1836, 9f);
            Kn("PED_WX_MODE", 330, 1830, 22f, 0, new float[] { -90, -40, 0, 40 });
            Kn("PED_WX_TILT", 467, 1787, 19f, 0, new float[] { -90, -15, 15, 45, 135, 165, 195 }, KnobStyle.Fluted);
            foreach (var (t, x, y) in new[] { ("0", 405f, 1788f), ("5", 452f, 1726f), ("10", 488f, 1728f), ("15", 518f, 1742f), ("UP", 527f, 1758f),
                                              ("DN", 527f, 1798f), ("15", 526f, 1818f), ("10", 490f, 1849f), ("5", 452f, 1851f) })
                Lb(t, x, y, 9f);
            Lb("OFF", 219, 1858, 9f); Lb("1", 186, 1884, 9f); HTog("PED_WX_SYS", 219, 1884, 3, 1); Lb("2", 252, 1884, 9f); Lb("SYS", 219, 1910, 9f);
            Lb("OFF", 394, 1884, 9f); HTog("PED_WX_PWS", 438, 1884, 2, 1); Lb("AUTO", 492, 1884, 9f); Lb("PWS", 438, 1910, 9f);
            }

            // ═══════════════ ATC / TCAS ═══════════════
            Pp(1396, 1682, 1929, 1930, Y(1735, 1880), Y(1735, 1880));
            if (AtcNew)
            {
                // XPDR / TCAS del ToLiss (A320AtcToliss.cs): es construeix a part, amb els mateixos Id, i SetAtcToliss el
                // posa en lloc del d'ara quan l'avió és el ToLiss (Pere 2026-12-04)
                {
                    _atcTlEls.Clear(); _atcTlSilk.Clear();
                    _atcTlSilk.Add(new OhAtcSilk(true));
                    PointF Tp(PointF p) => TlP(p.X, p.Y);
                    _atcTlEls.Add(new OhAtcKnob("PED_ATC_MODE", Tp(TlKnobMode), TlKnobR * TlL, TlModeAng, 0, false) { Look = 1 });       // AUTO, ON
                    _atcTlEls.Add(new OhAtcKnob("PED_ATC_SYS", Tp(TlKnobSys), TlKnobR * TlL, TlSysAng, 0, false) { Look = 1 });         // 1, 2
                    _atcTlEls.Add(new OhAtcKnob("PED_TCAS_TRAFFIC", Tp(TlKnobAbv), TlKnobR * TlL, TlAbvAng, 1, false) { Look = 1 });    // ABV, N, BLW
                    _atcTlEls.Add(new OhAtcKnob("PED_TCAS_MODE", Tp(TlTcasC), TlTcasR * TlL, TlTcasAng, 2, false) { Look = 2 });        // STBY, ALT RPTG OFF, XPNDR, TA ONLY, TA/RA
                    string[] tk = { "1", "2", "3", "4", "5", "6", "7", "0", "CLR" };
                    for (int i = 0; i < 9; i++) _atcTlEls.Add(new OhTlKey("PED_ATC_KEY_" + tk[i], TlP(TlKeyX[i % 3], TlKeyY[i / 3]), TlKeyHalf * TlL, tk[i]));
                    _atcTlEls.Add(new OhAtcDisplay("PED_ATC_CODE", "2000", true));
                    _atcTlEls.Add(new OhAtcLamp("PED_ATC_FAIL", Tp(TlLampC), 22.5f * TlL) { Toliss = true });
                    _atcTlEls.Add(new OhAtcIdent("PED_ATC_IDENT", Tp(TlIdentC), 40.5f * TlL) { Toliss = true });
                    _atcPage = _pages[_page];
                    _atcFxEls.Clear(); _atcFxSilk.Clear();
                }
                int atcE0 = _els.Count, atcS0 = _silk.Count;
                // panell nou (A320AtcProposal.cs / A320AtcParts.cs); els mateixos Id que l'antic
                _silk.Add(new OhAtcSilk());
                Add(new OhAtcLamp("PED_ATC_FAIL", AtcP(441, 39), 22.5f * AtcL));
                Add(new OhAtcKnob("PED_ATC_MODE", AtcP(179, 92), 41 * AtcL, AtcModeA, 1, false));      // STBY, AUTO, ON
                Add(new OhAtcKnob("PED_ATC_SYS", AtcP(181, 219), 41 * AtcL, AtcSysA, 0, false));         // 1, 2
                Add(new OhAtcKnob("PED_ATC_ALT_RPTG", AtcP(181, 348), 41 * AtcL, AtcAltA, 1, false));    // OFF, ON
                string[] ak = { "1", "2", "3", "4", "5", "6", "7", "0", "CLR" };
                float[] akx = { 325, 443, 562 }, aky = { 126, 243, 360 };
                for (int i = 0; i < 9; i++) { var p = AtcP(akx[i % 3], aky[i / 3]); Add(new OhRoundKey("PED_ATC_KEY_" + ak[i], p.X, p.Y, 40 * AtcL, ak[i])); }
                Add(new OhAtcDisplay("PED_ATC_CODE", "2000"));
                Add(new OhAtcIdent("PED_ATC_IDENT", AtcP(761, 230), 31 * AtcL));
                Add(new OhAtcKnob("PED_TCAS_TRAFFIC", AtcP(731, 372), 33 * AtcL, TcasTrafA, 2, true));   // THRT, ALL, ABV, BLW
                Add(new OhAtcKnob("PED_TCAS_MODE", AtcP(957, 380), 33 * AtcL, TcasModeA, 2, true));           // STBY, TA, TA/RA
                _atcFxEls.AddRange(_els.Skip(atcE0)); _atcFxSilk.AddRange(_silk.Skip(atcS0));   // (el d'ara: el que SetAtcToliss treu amb el ToLiss)
            }
            else
            {
            Vt("ATC", 1413, 1808, 9f); Vt("TCAS", 1912, 1800, 9f);
            Lb("STBY", 1441, 1705, 9f); Lb("AUTO", 1483, 1694, 9f); Lb("ON", 1523, 1705, 9f);
            Kn("PED_ATC_MODE", 1484, 1738, 12f, 1, new float[] { -40, 0, 40 });
            Lb("1", 1460, 1783, 9f); Lb("2", 1510, 1783, 9f);
            Kn("PED_ATC_SYS", 1485, 1811, 12f, 0, new float[] { -30, 30 });
            Lb("OFF", 1447, 1855, 9f); Lb("ON", 1518, 1855, 9f); Lb("ALT RPTG", 1483, 1914, 9f);
            Kn("PED_ATC_ALT_RPTG", 1485, 1882, 12f, 1, new float[] { -30, 30 });
            Lb("ATC", 1568, 1713, 9f); _silk.Add(new OhLed(1600 * k, 1713 * k, 9f * k, false)); Lb("FAIL", 1634, 1713, 9f);
            string[] atk = { "1", "2", "3", "4", "5", "6", "7", "0", "CLR" };
            for (int i = 0; i < 9; i++) RK("PED_ATC_KEY_" + atk[i], 1545 + (i % 3) * 55, 1757 + (i / 3) * 68, 20, atk[i]);
            Seg("PED_ATC_CODE", 1685 * k, 1705 * k, 181 * k, 68 * k, "4103", 4);
            Round("PED_ATC_IDENT", 1744 * k, 1813 * k, 8.5f); Lb("IDENT", 1792, 1813, 9f);
            Lb("THRT", 1694, 1880, 9f); Lb("ALL", 1718, 1858, 9f); Lb("ABV", 1764, 1858, 9f); Lb("BLW", 1786, 1880, 9f);
            Kn("PED_TCAS_TRAFFIC", 1740, 1890, 12f, 1, new float[] { -60, -20, 20, 60 });
            Lb("STBY", 1802, 1858, 9f); Lb("TA", 1835, 1858, 9f); Lb("TA/RA", 1881, 1858, 9f);
            Kn("PED_TCAS_MODE", 1835, 1890, 12f, 2, new float[] { -40, 0, 40 });
            }

            // ═══════════════ SWITCHING ═══════════════
            Pp(600, 30, 1390, 272, Y(75, 215), Y(75, 215));
            Lb("SWITCHING", 990, 48, 14f);
            string[] swN = { "ATT HDG", "AIR DATA", "EIS DMC", "ECAM / ND XFR" };
            string[] swId = { "ATT_HDG", "AIR_DATA", "EIS_DMC", "ECAM_ND_XFR" };
            float[] swX = { 746, 912, 1079, 1244 };
            for (int i = 0; i < 4; i++)
            {
                float x = swX[i];
                Lb(swN[i], x, 81, 11f); Lb("NORM", x, 99, 11f);
                Lb("CAPT", x - 55, 117, 10f); Lb("F/O", x + 58, 117, 10f);
                if (i < 3) { Lb("3", x - 60, 134, 9f); Lb("3", x + 62, 134, 9f); }
                _silk.Add(new OhArcDial(x * k, 196 * k, 54 * k, -50, 50, new float[] { -45, 0, 45 }, false));
                Kn("PED_SW_" + swId[i], x, 196, 27f, 1, new float[] { -45, 0, 45 });
            }

            // ═══════════════ ECAM: lluminositat de les pantalles i panell de control ═══════════════
            Pp(600, 288, 768, 553, Y(330, 465));
            // (Pere 2026-12-02: tot el contingut d'aquest mòdul, uns 8 px de pantalla més amunt = 4 unitats)
            Lb("ECAM", 695, 318, 14f);
            Lb("UPPER DISPLAY", 697, 340, 9f);
            // (Pere 2026-12-02) el mateix rotatiu que l'OVHD INTEG LT de l'overhead (estriat, amb la fletxa a la mateixa distància)
            // (Pere: rotatius un 15 % més grans; el de dalt una mica més avall i el de baix una mica i mitja, perquè no topin)
            _silk.Add(new OhArrowArc(690 * k, 393 * k, 18.4f * 1.32f, -140, 140));
            Kn("PED_ECAM_UPPER_BRT", 690, 393, 18.4f, 8, Brt, KnobStyle.Fluted);
            Lb("OFF", 643, 421, 9f); Lb("BRT", 742, 421, 9f);   // (OFF una mica a l'esquerra)
            Lb("LOWER DISPLAY", 697, 451, 9f);
            _silk.Add(new OhArrowArc(690 * k, 506 * k, 18.4f * 1.32f, -140, 140));
            Kn("PED_ECAM_LOWER_BRT", 690, 506, 18.4f, 8, Brt, KnobStyle.Fluted);
            Lb("OFF", 643, 533, 9f); Lb("BRT", 742, 533, 9f);

            Pp(775, 288, 1390, 553, null, Y(330, 465));
            {
                string?[,] grid =
                {
                    { "", "T.O|CONFIG", "", null, "EMER|CANC", null, "" },
                    { "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL", "" },
                    { "APU", "COND", "DOOR", "WHEEL", "F/CTL", "ALL", "" },
                    { "CLR", "", "STS", "RCL", "", "CLR", "" }
                };
                float[] gy = { 325, 393, 455, 516 };
                string[] page = { "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL", "APU", "COND", "DOOR", "WHEEL", "F/CTL", "STS" };
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 7; c++)
                    {
                        var s = grid[r, c];
                        if (s == null) continue;
                        float x = 845 + c * 68, y = gy[r];
                        // (Pere 2026-12-02) tecles un 10 % més estretes, igual d'altes
                        if (s == "") { _silk.Add(new OhBlankCap(R(x - 25.2f, y - 20, x + 25.2f, y + 20))); continue; }
                        var parts = s.Split('|');
                        string id = "PED_ECP_" + parts[0].Replace("/", "").Replace(".", "") + (parts.Length > 1 ? parts[1] : "") + (s == "CLR" ? (c == 0 ? "_L" : "_R") : "");
                        bool isPage = page.Contains(s);
                        var kk = PK(id, x, y, 50.4f, 40, parts[0], parts.Length > 1 ? parts[1] : null, 11f, !isPage);
                        // estil de les tecles de l'EFIS (text una mica avall i llum a dalt), però el llum blanc molt càlid
                        kk.Mip = true; kk.LedColor = Color.FromArgb(255, 222, 168);
                        if (s == "EMER|CANC") kk.Red = true;
                        if (s == "CLR" || s == "STS") kk.Bezel = true;   // (foto de Pere: bisell en relleu; EMER CANC sense: Pere 2026-12-08, porta tapa)
                        if (isPage || s == "CLR" || s == "ALL" || s == "RCL" || s == "T.O|CONFIG") { kk.Led = true; kk.LedWide = true; }   // (EMER CANC: sense barreta, s'il·lumina tota la cara)
                        if (isPage) kk.Group = "ECAM_PAGE";
                        // tapa transparent de l'EMER CANC (Pere: el ToLiss en té; frontissa a l'esquerra, s'obre uns 125°). Amagada
                        // fins que es carrega un dels A320 (tots 5 en tenen)
                        if (s == "EMER|CANC")
                        {
                            var eg = Guarded(kk, Color.FromArgb(170, 180, 190), 38);
                            eg.HingeLeft = true; eg.OpenDeg = 85f; eg.Hidden = true; eg.SimConfirmed = true;   // (Pere 2026-12-08: els graus de les de l'overhead)
                        }
                    }
            }

            // planxes llises entre l'ECAM i el quadrant de gas
            Pp(600, 562, 1390, 652, Y(605), Y(605));
            Pp(600, 668, 790, 1960); Pp(1195, 668, 1390, 1960);   // columnes de les rodes del trim: una sola planxa fins a baix
            // (Pere 2026-12-02: com les de sota del gas, separades de les columnes i entre elles, sense tocar-se)
            Pp(799, 668, 1185, 825); Pp(799, 836, 1185, 895);

            // ═══════════════ QUADRANT DE GAS, RODES DEL TRIM I ESCALES DEL THS ═══════════════
            // quadrant nou (estil Fenix, fet a les pàgines de disseny): cos, rodes del trim amb les taques i serigrafies
            // (substitueix OhThsScale i OhTrimWheel; el trim encara no gira: es sincronitzarà amb el Fenix)
            _silk.Add(new OhQuadrant());
            // trim de profunditat: taques de les rodes i part cònica que giren; les rodes s'arrosseguen (envien el trim)
            Add(new OhTrimWheels("PED_TRIM"));
            // mateix element que el quadrant opcional del panell principal (TH): també mou els motors del simulador.
            // Aquí, estil Fenix: només les palanques, sobre el quadrant nou, de TO GA a REV FULL.
            {
                var a = ThrArt.MapCalc(200, -60); var b = ThrArt.MapCalc(732, 1000);
                _throttle = Add(new OhThrottle("MIP_THROTTLE", RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y)) { Shown = true, FenixStyle = true });
            }
            // tot el conjunt (palanques, rodes del trim, escales): dins d'aquest rectangle el dit no desplaça mai el pedestal
            {
                var a = ThrArt.MapCalc(20, 131); var b = ThrArt.MapCalc(912, 1070);   // (dalt i baix simètrics respecte el centre de les rodes, 600.5)
                _noScroll = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            }
            if (EngNew)   // (proposta a la URL) estreta com l'ENG i per sota del quadrant del gas
                _silk.Insert(_silk.FindIndex(e => e is OhQuadrant), new OhPanel(R(SideX(799), 1612, SideX(1185), 1672), Sk(null), Sk(null), 1.5f, 2.5f, Sk(null), Sk(null)));
            else Pp(790, 1612, 1195, 1672);
            Lb("1", 909, 1644, 12f); Lb("2", 1086, 1644, 12f);

            // ═══════════════ ENG ═══════════════
            if (EngNew) Pp(799, 1683, 1185, 1956, null, null, Y(1713, 1928), Y(1713, 1928));   // (proposta a la URL: més marge amb els veïns)
            else Pp(795, 1675, 1192, 1960, null, null, Y(1693, 1941), Y(1693, 1941));   // ENG: estrelles grans

            Lb("ENG", 992, 1700, 15f);
            Lb("MASTER 1", 903, 1695.5f, 9f); Lb("MASTER 2", 1081, 1695.5f, 9f);
            Add(new OhEngMaster("PED_ENG_MASTER_1", R(855.5f, 1709.5f, 950.5f, 1779.8f), "1"));
            Add(new OhEngMaster("PED_ENG_MASTER_2", R(1033.5f, 1709.5f, 1128.5f, 1779.8f), "2"));
            Lb("ON", 836, 1739, 9f); Lb("OFF", 836, 1789, 9f);
            Lb("ON", 1148, 1739, 9f); Lb("OFF", 1148, 1789, 9f);
            Lb("MODE", 992, 1789, 9f); Lb("NORM", 992, 1804, 9f);
            Lb("CRANK", 915, 1848, 9f); Lb("IGN", 1068, 1841, 9f); Lb("START", 1068, 1855, 9f);
            _silk.Add(new OhArcDial(992 * k, 1891 * k, 60 * k, -55, 55, new float[] { -50, 0, 50 }, false));
            { var em = Kn("PED_ENG_MODE", 992, 1891, 30f, 1, new float[] { -50, 0, 50 }); em.ZoneHalfWidth = 1.5f; em.ZoneUp = 1.1f; em.ZoneDown = 1.3f; }   // dues zones: esquerra (CRANK) i dreta (IGN START)
            Add(new OhAnnunciator("PED_ENG_FIRE_1", R(829, 1854, 893, 1922), "FIRE", "FAULT"));
            Add(new OhAnnunciator("PED_ENG_FIRE_2", R(1091, 1854, 1155, 1922), "FIRE", "FAULT"));
            Lb("1", 861, 1938, 10f); Lb("2", 1123, 1938, 10f);

            // racons on el pedestal s'estreny: paret, esglaó, paret i fosc (no es veu el que hi ha a sota)
            _silk.Add(new OhPedSideWell(PedWells[0], true)); _silk.Add(new OhPedSideWell(PedWells[1], false));

            // ═══════════════ SPEED BRAKE ═══════════════
            Pp(272, 1966, 797, 2330, null, null, Y(2015, 2290), Y(2030, 2290));   // SPEED BRAKE: estrelles grans
            // (Pere, 2026-11-28: el rètol, a 15 px de pantalla del "1/2" de l'esquerra)
            Lb("SPEED", 558, 2143, 14f); Lb("BRAKE", 558, 2167, 14f);
            _silk.Add(new OhBoxLabel("GND SPLRS ARMED", 668 * k, 1993 * k, 9f, Oh.Silk));
            // serigrafia com a la foto de Pere: fletxa just sota el rètol; la línia baixa arran de la ranura, a RET fa un graó cap
            // enfora i continua fins a FULL, on acaba en L cap a la ranura. Ratlles cap a dins: RET/4, 1/2 (més llarga), 3/4.
            // RET i FULL cauen just al centre del coll dins la hucha (forat de la goma) amb el pom al límit de dalt / de baix.
            const float sbY0 = 1970, sbY1 = 2170, sbEntry = 76.2f;   // centre del forat de la goma = centre del pom + 76,2
            float yRet = sbY0 + sbEntry, yFull = sbY1 + sbEntry, yHalf = (yRet + yFull) / 2;
            foreach (int sg in new[] { -1, 1 })
            {
                float X(float d) => 672 + sg * d;                 // d = distància al centre de la ranura
                Wl(X(40), 2010, X(40), yRet, X(45), yRet, X(45), yFull, X(31), yFull);
                Wl(X(45), yHalf, X(32), yHalf);
                Wl(X(45), (yRet + yHalf) / 2, X(36), (yRet + yHalf) / 2);
                Wl(X(45), (yHalf + yFull) / 2, X(36), (yHalf + yFull) / 2);
                _silk.Add(new OhArrow(X(40) * k, 2008 * k, -90, 3.2f, Oh.Silk));
                Lb("RET", X(70), yRet, 11f); Lb("1/2", X(65), yHalf, 11f); Lb("FULL", X(71), yFull, 11f);
            }
            // pom quadrat (92 × 92); a RET tapa el rètol GND SPLRS ARMED i el tronc entra a la ranura just a dalt (com a la captura)
            Add(new OhSpeedBrake("PED_SPEEDBRAKE", 672 * k, 2015 * k, 2290 * k, 26 * k, sbY0 * k, sbY1 * k, 92 * k, 92 * k));   // ranura més ampla (26); límits superior (RET) i inferior (FULL) fixats per Pere 2026-11-27

            // ═══════════════ RUD TRIM i PARKING BRK ═══════════════
            Pp(810, 1970, 1145, 2750, Y(2018, 2715), Y(2018, 2715));
            Wl(822, 2525, 1135, 2525);
            if (LowerNew)
            {
                // RUD TRIM nou (A320LowerParts.cs): pantalla grisa, RESET negre enfonsat i rotatiu de barra amb molla
                Add(new OhLcdDisplay("PED_RUD_TRIM_DISP", RectangleF.FromLTRB(LwX(815), LwY(212), LwX(937), LwY(280)), RectangleF.FromLTRB(LwX(832), LwY(229), LwX(919), LwY(264)), "L 0.0", 4));
                Add(new OhLtButton("PED_RUD_TRIM_RESET", LwP(875, 346), 36 * LwL));
                Add(new OhRudTrimKnob("PED_RUD_TRIM", LwP(1005, 319), 61 * LwL, 33 * LwL, 72 * LwL));   // (barra concèntrica, sense passar la ratlla de sota)
            }
            else
            {
            Wl(822, 2155, 1135, 2155); Wl(822, 2390, 1135, 2390);
            Seg("PED_RUD_TRIM_DISP", 850 * k, 2194 * k, 116 * k, 66 * k, "L0.0", 3);
            Lb("+/-", 830, 2216, 9f); Lb("20°", 830, 2240, 9f);
            Lb("RUD TRIM", 1044, 2177, 14f);
            Lb("NOSE", 1000, 2201, 9f); Lb("NOSE", 1088, 2201, 9f);
            Wl(1024, 2201, 1064, 2201);
            Lb("L", 992, 2232, 10f); Lb("R", 1098, 2232, 10f);
            var rt = Kn("PED_RUD_TRIM", 1044, 2310, 38f, 1, new float[] { -35, 0, 35 });
            rt.SpringCenter = true; rt.MomentaryReturn = 1;
            Lb("RESET", 905, 2297, 10f);
            Round("PED_RUD_TRIM_RESET", 907 * k, 2336 * k, 14f);
            }
            Lb("PARKING BRK", 910, 2540, 14f); Lb("PULL & TURN", 893, 2564, 10f);
            // (Pere 2026-12-13) ON sota la ratlleta horitzontal, com a l'avió; OFF una mica més amunt perquè el pom a ON no el tapi
            Lb("OFF", 1033, 2535, 9f); Lb("ON", 1127, 2667, 9f);
            // pom de dos nivells calcat per Pere i arc amb ratlletes a OFF i ON (A320ParkBrake.cs)
            Add(new OhParkBrake("PED_PARK_BRK"));

            // ═══════════════ FLAPS ═══════════════
            Pp(1154, 1975, 1690, 2336, null, null, Y(2025, 2305), Y(2025, 2305));   // FLAPS: estrelles grans
            Lb("FLAPS", 1471 - 137f / 3.072f / k, 2178, 15f);   // la F a 20 px (4K) del voltant de la hucha
            Add(new OhFlapsLever("PED_FLAPS", R(1204, 2030, 1364, 2322), new[] { 2046f, 2108f, 2166f, 2230f, 2292f }.Select(y => y * k).ToArray(),
                                 new[] { "0", "1", "2", "3", "FULL" }, 112 * k, 128 * k));

            // ═══════════════ COCKPIT DOOR ═══════════════
            Pp(272, 2345, 797, 2547, LowerNew ? Y(2393) : Y(2400), LowerNew ? Y(2502) : Y(2400));   // (captura: el DZUS de la dreta és a baix)
            if (LowerNew)
            {
                // COCKPIT DOOR nou (captura des de dalt, DrP): vidre fosc FAULT / OPEN, palanca amb femella i guardes (amb molla a NORM) i VIDEO
                { var a = DrP(82, 132); var b = DrP(166, 218); Add(new OhAnnunciator("PED_COCKPIT_DOOR", RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y), "OPEN", "FAULT") { DarkOff = true, UpperColor = Oh.Amber, LowerColor = Oh.Amber }); }   // (Pere, FBW: OPEN ambre a dalt)
                Add(new OhDoorSwitch("PED_COCKPIT_DOOR_SW", DrP(262, 170), 48f * 0.698f * k));   // (femella: 48 px de la captura del centre a la punta)
                Add(new OhLtButton("PED_COCKPIT_DOOR_VIDEO", DrP(500, 174), 36 * LwL));
                // dues tires i el panell de la impressora
                Pp(272, 2555, 797, 2581, Y(2568), Y(2568));
                Pp(272, 2587, 797, 2613, Y(2600), Y(2600));
                Pp(272, 2620, 797, 2987, Y(2669, 2923), Y(2669, 2923));
            }
            else
            {
            Lb("COCKPIT DOOR", 443, 2384, 14f);
            Add(new OhAnnunciator("PED_COCKPIT_DOOR", R(330, 2437, 392, 2502), "FAULT", "OFF"));
            TogS("PED_COCKPIT_DOOR_SW", 452 * k, 2465 * k, 3, 1, ToggleStyle.Metal, 12f);
            Lb("UNLOCK", 535, 2432, 8.2f); Lb("NORM", 527, 2463, 8.2f); Lb("LOCK", 527, 2494, 8.2f);
            Pp(272, 2555, 800, 2987, Y(2607, 2940), Y(2607, 2940));
            }

            // ═══════════════ GRAVITY GEAR EXTN ═══════════════
            Pp(808, 2755, 1149, 2987);
            // (captura) el disc és més amunt que el centre de la maneta: el disc i el gir al centre del disc
            if (LowerNew) Add(new OhGravityGear("PED_GRAVITY_GEAR", LwX(946), LwY(876), 89 * LwL, k) { FenixLook = true, DiscDy = LwY(876) - LwY(843), CrankMode = true, Z = 40 });   // (CrankMode = false: un toc fa les 3 voltes, com abans)
            else
            {
            Vt("GEAR", 833, 2862, 11f); Vt("GEAR", 1121, 2862, 11f);
            _silk.Add(new OhArrowArc(976 * k, 2878 * k, 124 * k, 245, 295));
            _silk.Add(new OhArrowArc(976 * k, 2878 * k, 124 * k, 65, 115));
            Add(new OhGravityGear("PED_GRAVITY_GEAR", 976 * k, 2878 * k, 104 * k, k));
            }

            // ═══════════════ part de darrere: barra cromada, safata, SLEW ═══════════════
            Pp(1154, 2345, 1696, 2560, Y(2510), Y(2510));
            if (!LowerNew)
            {
            _silk.Add(new OhChromeBar(R(1194, 2352, 1656, 2472)));
            _silk.Add(new OhSlotPlate(R(1196, 2478, 1655, 2546)));
            }
            Pp(1154, 2565, 1696, 2987, Y(2895), Y(2895));
            if (LowerNew)
            {
                PK("PED_SLEW", 1311, 2948, 56, 42, "SLEW", null, 9f);   // (el pom negre es dibuixa a OhLowerSilk, vist des de dalt)
            }
            else
            {
            _silk.Add(new OhPenBar(R(1205, 2836, 1638, 2864)));
            PK("PED_SLEW", 1290, 2953, 56, 34, "SLEW", null, 9f);
            _silk.Add(new OhBall(1430 * k, 2955 * k, 20 * k));
            }

            // sòcols de la part de baix (estriats)
            if (LowerNew)
            {
                // reposapeus d'alumini estriat i la serigrafia i les peces fixes de tota la part estreta nova
                _silk.Add(new OhFootrest(R(262, 2995, 880, 3100)));
                _silk.Add(new OhFootrest(R(1074, 2995, 1695, 3100)));
                _silk.Add(new OhLowerSilk());
            }
            else
            {
            _silk.Add(new OhRibbed(R(262, 2995, 880, 3100)));
            _silk.Add(new OhRibbed(R(1074, 2995, 1695, 3100)));
            }

            // ═══════════════ cargols que no són DZUS (posicions de la imatge de referència) ═══════════════
            // SWITCHING i panell de tecles de l'ECAM
            ScP(1295, 48, 673, 243);
            ScP(802, 300, 1070, 300, 1300, 299, 790, 372, 790, 465);
            // sobre el throttle i a sota de les rodes del trim
            ScP(755, 696, 818, 696, 1166, 696, 1236, 696, 755, 793, 818, 793, 1166, 793, 1236, 793);
            ScP(753, 1668, 1233, 1668, 753, 1766, 1235, 1766);
            // FLOOD LT / INTEG LT i radar
            if (!LtNew) ScP(513, 1622);   // (els panells FLOOD LT nous porten els seus cargols)
            if (!WxNew) ScP(120, 1712, 120, 1878, 520, 1713, 520, 1879);   // (el radar nou porta els seus cargols)
            // franges de sobre el throttle i "1 2": cargols de ranura grans, sense osca
            ScL(829, 865.5f, 1155, 865.5f); if (EngNew) ScL(836, 1642, 1148, 1642); else ScL(820, 1642, 1165, 1642);
            // SPEED BRAKE
            ScS(365, 1992, 375, 2297, 767, 2110, 767, 2218);
            // (Pere, 2026-11-28: sense els 2 cargols "+" de sobre i sota del rètol SPEED BRAKE: abans ScP(522, 2070, 522, 2235))
            // COCKPIT DOOR
            if (!LowerNew) ScS(335, 2375, 583, 2375, 731, 2525);   // (el COCKPIT DOOR nou porta els seus cargols)
            // RUD TRIM / PARK BRK
            ScS(975, 1990, 865, 2410, 1075, 2410, 925, 2722);
            // GRAVITY GEAR: estrelles grans a les quatre cantonades
            if (!LowerNew) ScX(840, 2780, 1105, 2780, 840, 2945, 1105, 2945);   // (el GRAVITY GEAR nou porta cargols de ranura)
            // FLAPS
            ScP(1183, 2080, 1183, 2220, 1604, 2001, 1603, 2318);
        }
    }

    // ═══════════════════════════════ SERIGRAFIA I PECES FIXES ═══════════════════════════════

    /// <summary>Posició buida d'una tecla (ECAM): quadrat del color de la planxa amb el cantell marcat.</summary>
    /// <summary>
    /// Planxa de la cara de la MCDU de l'esquerra (px de referència × k). Meitat de dalt: vores amb les osques DZUS
    /// (completa a la de dalt; a la del mig només la meitat de dalt de l'arc, i des del punt més endins baixa recte per
    /// esquivar la frontissa). Un cop passada la frontissa fa un tomb cap enfora per incloure les tires FAIL/FMGC i
    /// MCDU MENU, i després ressegueix per dins la nansa fins al tram de baix.
    /// </summary>
    internal sealed class OhMcduFace : OhSilk
    {
        // vores de la cara i DZUS (mateixa mida i osca que a l'overhead: radi del vis 8,4, osca ×1,28, arrodoniment fix)
        const float X0 = 72f, X1 = 585f, Top = 36f, Rc = 4f;
        readonly float _k, _dx; readonly RectangleF _rect;
        /// <param name="dx">desplaçament horitzontal en px de referència (0 la MCDU esquerra, 1334 la dreta)</param>
        public OhMcduFace(float k, float dx = 0)
        {
            _k = k; _dx = dx;
            _rect = RectangleF.FromLTRB((X0 + dx) * k, Top * k, (X1 + dx) * k, 842 * k);
            Bounds = RectangleF.Inflate(_rect, 6, 6);
        }
        GraphicsPath MakePath()
        {
            float k = _k;
            float R = 8.4f * 1.28f / k, f = 5.6f * 1.28f / 2f / k, din = (8.4f - 1.5f) / k;   // en px de referència
            float xL = X0 + din, xR = X1 - din, ixL = xL + R, ixR = xR - R;
            const float yT = 75f, yM = 453f;
            var p = new GraphicsPath();
            p.AddArc(X0, Top, 2 * Rc, 2 * Rc, 180, 90);
            p.AddArc(X1 - 2 * Rc, Top, 2 * Rc, 2 * Rc, 270, 90);
            // dreta: osca completa del DZUS de dalt
            p.AddArc(X1 - 2 * f, yT - R - 2 * f, 2 * f, 2 * f, 0, 90);
            p.AddArc(xR - R, yT - R, 2 * R, 2 * R, 270, -180);
            p.AddArc(X1 - 2 * f, yT + R, 2 * f, 2 * f, 270, 90);
            // dreta: DZUS del mig, només la meitat de dalt de l'arc; després recte avall per dins de la frontissa
            p.AddArc(X1 - 2 * f, yM - R - 2 * f, 2 * f, 2 * f, 0, 90);
            p.AddArc(xR - R, yM - R, 2 * R, 2 * R, 270, -90);
            p.AddLine(ixR, yM, ixR, 564f);
            // tomb cap enfora (la tira MCDU MENU queda a dins) i per dins del braç de la nansa
            p.AddLine(ixR, 564f, 578.5f, 572f);
            p.AddLine(578.5f, 572f, 578.5f, 771f);
            p.AddLine(578.5f, 771f, 546.5f, 795f);
            p.AddLine(546.5f, 795f, 546.5f, 834f);
            p.AddArc(546.5f - 2 * Rc, 834f - Rc, 2 * Rc, 2 * Rc, 0, 90);
            // tram de baix (per dins del tram horitzontal de la nansa)
            p.AddArc(110.5f, 834f - Rc, 2 * Rc, 2 * Rc, 90, 90);
            p.AddLine(110.5f, 834f, 110.5f, 795f);
            p.AddLine(110.5f, 795f, 78.5f, 771f);
            p.AddLine(78.5f, 771f, 78.5f, 572f);
            // tomb cap endins (la tira FAIL/FMGC queda a dins) i recte amunt per dins de la frontissa
            p.AddLine(78.5f, 572f, ixL, 564f);
            p.AddLine(ixL, 564f, ixL, yM);
            // esquerra: DZUS del mig, meitat de dalt de l'arc
            p.AddArc(xL - R, yM - R, 2 * R, 2 * R, 0, -90);
            p.AddArc(X0, yM - R - 2 * f, 2 * f, 2 * f, 90, 90);
            // esquerra: osca completa del DZUS de dalt
            p.AddArc(X0, yT + R, 2 * f, 2 * f, 180, 90);
            p.AddArc(xL - R, yT - R, 2 * R, 2 * R, 90, -180);
            p.AddArc(X0, yT - R - 2 * f, 2 * f, 2 * f, 90, 90);
            p.CloseFigure();
            using var m = new Matrix(k, 0, 0, k, _dx * k, 0);
            p.Transform(m);
            return p;
        }
        public override void Draw(Graphics g)
        {
            // el mateix relleu que les planxes: ombra, filet fosc i de llum, degradat i gra
            using var path = MakePath();
            Oh.SoftShadow(g, path, 1.8f, 2.6f, 4f, 140);
            var st = g.Save();
            g.TranslateTransform(1.0f, 1.0f);
            using (var lo = new Pen(Oh.PlateLo, 1.4f)) g.DrawPath(lo, path);
            g.Restore(st); st = g.Save();
            g.TranslateTransform(-0.8f, -0.8f);
            using (var hi = new Pen(Oh.PlateHi, 1.4f)) g.DrawPath(hi, path);
            g.Restore(st);
            using (var fill = new LinearGradientBrush(new RectangleF(_rect.X, _rect.Y - 1, _rect.Width, _rect.Height + 2), Oh.PlateA, Oh.PlateB, 90f))
                g.FillPath(fill, path);
            Oh.Grain(g, path);
        }
    }

    /// <summary>Pantalla de la MCDU enfonsada dins la planxa de la cara: forat, quatre parets còniques i la pantalla al fons.</summary>
    internal sealed class OhMcduWell : OhSilk
    {
        readonly RectangleF _outer, _glass; readonly float _ro, _rg;
        public OhMcduWell(RectangleF outer, RectangleF glass, float rOuter, float rGlass)
        {
            _outer = outer; _glass = glass; _ro = rOuter; _rg = rGlass;
            Bounds = RectangleF.Inflate(outer, 3, 3);
        }
        public override void Draw(Graphics g)
        {
            var o = _outer; var i = _glass;
            using var op = Oh.RoundRect(o, _ro);
            var st = g.Save();
            g.SetClip(op);
            // quatre parets inclinades (trapezis entre la vora del forat i la vora de la pantalla), cadascuna amb la seva llum:
            // la de dalt a l'ombra, la de baix i les dels costats més clares
            void Wall(PointF[] q, Color c0, Color c1, float ang)
            {
                var rb = new RectangleF(q.Min(p => p.X) - 0.5f, q.Min(p => p.Y) - 0.5f, q.Max(p => p.X) - q.Min(p => p.X) + 1f, q.Max(p => p.Y) - q.Min(p => p.Y) + 1f);
                using var b = new LinearGradientBrush(rb, c0, c1, ang);
                g.FillPolygon(b, q);
            }
            PointF oTL = new(o.X, o.Y), oTR = new(o.Right, o.Y), oBR = new(o.Right, o.Bottom), oBL = new(o.X, o.Bottom);
            PointF iTL = new(i.X, i.Y), iTR = new(i.Right, i.Y), iBR = new(i.Right, i.Bottom), iBL = new(i.X, i.Bottom);
            Wall(new[] { oTL, oTR, iTR, iTL }, Oh.T(70, 78, 86, 64, 76, 88), Oh.T(36, 40, 45, 32, 40, 48), 90f);          // dalt
            Wall(new[] { oBL, iBL, iBR, oBR }, Oh.T(150, 160, 170, 140, 160, 178), Oh.T(186, 194, 202, 176, 194, 210), 90f); // baix
            Wall(new[] { oTL, iTL, iBL, oBL }, Oh.T(168, 177, 186, 158, 177, 194), Oh.T(128, 138, 148, 120, 138, 156), 0f);  // esquerra
            Wall(new[] { iTR, oTR, oBR, iBR }, Oh.T(120, 130, 140, 112, 130, 148), Oh.T(150, 160, 170, 140, 160, 178), 0f);  // dreta
            // arestes entre parets (diagonals), molt suaus
            using (var ep = new Pen(Color.FromArgb(50, 20, 24, 28), 0.6f))
            {
                g.DrawLine(ep, oTL, iTL); g.DrawLine(ep, oTR, iTR); g.DrawLine(ep, oBL, iBL); g.DrawLine(ep, oBR, iBR);
            }
            g.Restore(st);
            // vora del forat a la planxa: fil fosc a dalt-esquerra (on la planxa cau) i fil de llum a baix-dreta
            st = g.Save(); g.TranslateTransform(0.7f, 0.7f);
            using (var hp = new Pen(Color.FromArgb(150, Oh.PlateHi), 0.9f)) g.DrawPath(hp, op);
            g.Restore(st);
            using (var lp = new Pen(Color.FromArgb(220, Oh.PlateLo), 0.9f)) g.DrawPath(lp, op);
            // pantalla al fons (mateixa mida i lloc de sempre: hi van els popouts)
            using (var gp = Oh.RoundRect(i, _rg))
            {
                using (var gb = new SolidBrush(Color.FromArgb(6, 7, 8))) g.FillPath(gb, gp);
                st = g.Save(); g.SetClip(gp);
                // pantalla totalment negra (sense reflex: el text ha de quedar sobre negre uniforme)
                g.Restore(st);
                using var pe = new Pen(Color.FromArgb(200, 10, 12, 14), 0.8f); g.DrawPath(pe, gp);
            }
        }
    }

    /// <summary>
    /// Nansa d'extracció de la MCDU de l'esquerra (px de referència × k): frontisses a l'alçada d'AIR PORT, dos braços
    /// que baixen per les vores, es desvien cap a dins per esquivar els DZUS de baix, i un tram horitzontal per sota
    /// de la darrera fila de tecles.
    /// </summary>
    internal sealed class OhMcduHandle : OhSilk
    {
        readonly float _k; readonly PointF[] _line; readonly RectangleF _hl, _hr;
        /// <param name="dx">desplaçament horitzontal en px de referència (0 la MCDU esquerra, 1334 la dreta)</param>
        public OhMcduHandle(float k, float dx = 0)
        {
            _k = k;
            PointF P(float x, float y) => new((x + dx) * k, y * k);
            _line = Oh.RoundAll(new[]
            {
                P(72, 478), P(72, 776), P(104, 800), P(104, 848), P(553, 848), P(553, 800), P(585, 776), P(585, 478)
            }, 10f * k);
            // RoundAll tanca el polígon: es treuen els punts de l'arrodoniment entre l'últim i el primer (no hi ha tram de dalt)
            // (els braços pugen fins al capdamunt de les frontisses)
            _line = TrimClosing(_line, P(72, 478), P(585, 478));
            // frontisses estretes, entre el braç i la vora vertical de la planxa de la cara
            _hl = RectangleF.FromLTRB((77 + dx) * k, 478 * k, (91 + dx) * k, 562 * k);
            _hr = RectangleF.FromLTRB((566 + dx) * k, 478 * k, (580 + dx) * k, 562 * k);
            Bounds = RectangleF.FromLTRB((60 + dx) * k, 470 * k, (598 + dx) * k, 856 * k);
        }
        static PointF[] TrimClosing(PointF[] pts, PointF a, PointF b)
        {
            // es queda amb el tram que va d'a (inici del braç esquerre) fins a b (final del braç dret)
            int ia = Nearest(pts, a), ib = Nearest(pts, b);
            var o = new List<PointF>();
            for (int i = ia; ; i = (i + 1) % pts.Length) { o.Add(pts[i]); if (i == ib) break; }
            o[0] = a; o[^1] = b;
            return o.ToArray();
        }
        static int Nearest(PointF[] pts, PointF p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < pts.Length; i++) { float dx = pts[i].X - p.X, dy = pts[i].Y - p.Y, d = dx * dx + dy * dy; if (d < bd) { bd = d; best = i; } }
            return best;
        }
        public override void Draw(Graphics g)
        {
            float w = 9f * _k;
            using (var path = new GraphicsPath())
            {
                path.AddLines(_line);
                // ombra, vora fosca, cos de la barra i fil de llum a dalt-esquerra
                var st = g.Save(); g.TranslateTransform(1.6f, 2.2f);
                using (var sh = new Pen(Color.FromArgb(90, 0, 0, 0), w + 2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Flat, EndCap = LineCap.Flat }) g.DrawPath(sh, path);
                g.Restore(st);
                using (var ed = new Pen(Oh.PlateLo, w + 1.4f) { LineJoin = LineJoin.Round }) g.DrawPath(ed, path);
                using (var body = new Pen(Oh.T(128, 142, 156, 120, 146, 168), w) { LineJoin = LineJoin.Round }) g.DrawPath(body, path);
                st = g.Save(); g.TranslateTransform(-w * 0.22f, -w * 0.22f);
                using (var hi = new Pen(Color.FromArgb(150, 225, 232, 240), w * 0.18f) { LineJoin = LineJoin.Round }) g.DrawPath(hi, path);
                g.Restore(st);
            }
            // frontisses (blocs aixecats amb el passador)
            foreach (var r in new[] { _hl, _hr })
            {
                using var p = Oh.RoundRect(r, 3f * _k);
                Oh.SoftShadow(g, p, 1.4f, 2f, 3f, 130);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 0.5f, 0.5f), Oh.T(150, 164, 176, 142, 166, 186), Oh.T(100, 114, 128, 94, 118, 140), 0f)) g.FillPath(b, p);
                using (var pe = new Pen(Oh.PlateLo, 0.8f)) g.DrawPath(pe, p);
                float py = r.Y + r.Height * 0.3f;
                using (var pin = new Pen(Color.FromArgb(160, 30, 36, 42), 1f)) g.DrawLine(pin, r.X + 1.5f, py, r.Right - 1.5f, py);
                using (var pinH = new Pen(Color.FromArgb(120, 230, 236, 242), 0.7f)) g.DrawLine(pinH, r.X + 1.5f, py + 1f, r.Right - 1.5f, py + 1f);
            }
        }
    }

    /// <summary>Llum d'avís de la MCDU apagat: càpsula negra (vidre fosc) encastada, amb un reflex suau a dalt.</summary>
    internal sealed class OhAnnPill : OhSilk
    {
        readonly RectangleF _r;
        public OhAnnPill(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 3, 3); }
        public override void Draw(Graphics g)
        {
            using var p = Oh.RoundRect(_r, _r.Height / 2f);
            // cantell: fosc a dalt-esquerra (encastat), llum a baix-dreta
            var st = g.Save(); g.TranslateTransform(0.6f, 0.7f);
            using (var hp = new Pen(Color.FromArgb(140, Oh.PlateHi), 1.0f)) g.DrawPath(hp, p);
            g.Restore(st);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(_r, 0.5f, 0.5f), Color.FromArgb(10, 11, 13), Color.FromArgb(34, 37, 41), 90f)) g.FillPath(b, p);
            using (var pe = new Pen(Color.FromArgb(220, 8, 9, 10), 0.8f)) g.DrawPath(pe, p);
            // reflex del vidre
            var hl = new RectangleF(_r.X + _r.Height * 0.4f, _r.Y + _r.Height * 0.16f, _r.Width - _r.Height * 0.8f, _r.Height * 0.3f);
            using (var hb = new LinearGradientBrush(RectangleF.Inflate(hl, 0.5f, 0.5f), Color.FromArgb(55, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
            using (var hpth = Oh.RoundRect(hl, hl.Height / 2f)) g.FillPath(hb, hpth);
        }
    }

    /// <summary>
    /// Cercle blanc de la part de dalt de la MCDU: encastat a la planxa (no sobresurt, com els llums d'avís): disc
    /// blanc-gris pla amb el cantell fosc a dalt-esquerra i llum a baix-dreta, sense ombra.
    /// </summary>
    internal sealed class OhWhiteDome : OhSilk
    {
        readonly float _cx, _cy, _r;
        public OhWhiteDome(float cx, float cy, float r) { _cx = cx; _cy = cy; _r = r; Bounds = new RectangleF(cx - r - 3, cy - r - 3, r * 2 + 6, r * 2 + 6); }
        public override void Draw(Graphics g)
        {
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            // cantell: llum a baix-dreta (fora), disc, i fil fosc a la vora
            using (var hp = new Pen(Color.FromArgb(140, Oh.PlateHi), 1.0f)) g.DrawEllipse(hp, o.X + 0.6f, o.Y + 0.7f, o.Width, o.Height);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(o, 0.5f, 0.5f), Color.FromArgb(196, 200, 204), Color.FromArgb(236, 238, 240), 70f)) g.FillEllipse(b, o);
            // ombra interior a dalt-esquerra (el disc és enfonsat respecte de la planxa)
            var st = g.Save();
            using (var cp = new GraphicsPath()) { cp.AddEllipse(o); g.SetClip(cp); }
            using (var sp = new Pen(Color.FromArgb(90, 20, 24, 28), _r * 0.18f)) g.DrawEllipse(sp, o.X + _r * 0.08f, o.Y + _r * 0.1f, o.Width, o.Height);
            g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(200, 30, 34, 38), 0.8f)) g.DrawEllipse(pe, o);
        }
    }

    /// <summary>
    /// Text de la pantalla d'una MCDU (14 files × 24 columnes, veure McduScreen), dibuixat a sobre del vidre negre.
    /// Lletra monoespaiada; files de label i scont en lletra petita. "#" és la casella buida (requadre), "`" el símbol de grau.
    /// </summary>
    internal sealed class OhMcduText : OhElement
    {
        readonly RectangleF _r;
        public McduScreen? Screen;
        /// <summary>(A320neo v2) Imatge de la pop-out de la MCDU (amagada darrere l'app): es dibuixa en lloc del text.</summary>
        public Bitmap? Image;
        /// <summary>(A320neo v2) Mentre no hi ha la pop-out d'aquesta MCDU: com treure-la (A320PopHints.cs).</summary>
        public PopHint? Hint;
        public OhMcduText(string id, RectangleF glass) { Id = id; _r = glass; Bounds = glass; }
        public override bool HitTest(PointF p) => false;
        public override RectangleF DirtyBounds => Bounds;

        static Color ColorOf(char c) => c switch
        {
            'g' => Color.FromArgb(40, 230, 90),
            'b' => Color.FromArgb(60, 200, 235),
            'a' => Color.FromArgb(255, 150, 25),
            'y' => Color.FromArgb(250, 240, 60),
            'm' => Color.FromArgb(255, 90, 255),
            'r' => Color.FromArgb(255, 40, 30),   // vermell (Fenix)
            'i' => Color.FromArgb(108, 112, 116),  // inoperatiu (FBW: gris fosc)
            // els símbols ("[ ]" dels camps per omplir) surten en blau, com a la MCDU real
            's' => Color.FromArgb(60, 200, 235),
            _ => Color.FromArgb(240, 242, 244),
        };

        /// <summary>Color del text (no símbol) més proper a la mateixa fila: primer cap a la dreta, després cap a l'esquerra.</summary>
        static char? NeighbourColor(McduScreen s, int row, int col)
        {
            for (int c = col + 1; c < McduScreen.Cols; c++)
            {
                if (s.Ch[row, c] == ' ') break;
                if (s.Col[row, c] != 's') return s.Col[row, c];
            }
            for (int c = col - 1; c >= 0; c--)
            {
                if (s.Ch[row, c] == ' ') break;
                if (s.Col[row, c] != 's') return s.Col[row, c];
            }
            return null;
        }

        public override void Draw(Graphics g)
        {
            if (Image == null && Hint != null) { Hint.Draw(g, _r); return; }
            if (Image is Bitmap img)
            {
                try
                {
                    var st0 = g.Save();
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(img, _r);
                    g.Restore(st0);
                }
                catch { }
                return;
            }
            var s = Screen;
            if (s == null) return;
            // graella: la mateixa que posa les tecles laterals (marge vertical McduTextInsetY, 14 files iguals); marge
            // horitzontal petit perquè el text no toqui la vora del vidre
            float iy = A320OverheadControl.McduTextInsetY * A320OverheadControl.PedKPublic;
            var r = RectangleF.FromLTRB(_r.Left + _r.Width * 0.035f, _r.Top + iy, _r.Right - _r.Width * 0.035f, _r.Bottom - iy);
            float cw = r.Width / McduScreen.Cols, rh = r.Height / McduScreen.Rows;
            var st = g.Save();
            g.SetClip(_r);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            // lletra com la del ToLiss: gruixuda i estreta (negreta, i s'estreny en horitzontal)
            using var big = new Font("Consolas", rh * 1.12f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var small = new Font("Consolas", rh * 0.86f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            for (int row = 0; row < McduScreen.Rows; row++)
                for (int col = 0; col < McduScreen.Cols; col++)
                {
                    char ch = s.Ch[row, col];
                    if (ch == ' ') continue;
                    var color = ColorOf(s.Col[row, col]);
                    bool sm = s.Small[row, col];
                    var cell = new RectangleF(r.X + col * cw, r.Y + row * rh, cw, rh);
                    // símbols del ToLiss (color "s", comprovats a PROG i TAKE OFF): E casella àmbar, A "[", B "]" (blaus)
                    if (s.Col[row, col] == 's' && ch == 'E') { ch = '#'; color = ColorOf('a'); }
                    if (ch == '#')
                    {
                        // casella per omplir: requadre de la mida de la lletra
                        float bh = rh * (sm ? 0.62f : 0.8f), bw = cw * 0.86f;
                        using var bp = new Pen(color, Math.Max(0.8f, rh * 0.07f));
                        g.DrawRectangle(bp, cell.X + (cw - bw) / 2, cell.Y + (rh - bh) / 2, bw, bh);
                        continue;
                    }
                    if (ch == '`') ch = '°';
                    // "|" és el triangle Δ al tipus de lletra del ToLiss (p.ex. "700Δ" a F-PLN, en qualsevol color)
                    if (ch == '|') ch = 'Δ';
                    if (ch == 'Δ')
                    {
                        // triangle dibuixat (no el de la lletra): buit, més baix i ample que una lletra, assegut a la
                        // línia de base, perquè no es pugui confondre mai amb una A (ToLiss "|" i Fenix "&")
                        var fd = sm ? small : big;
                        float capH = fd.Size * 0.64f;
                        float cyc = cell.Y + rh / 2 + (sm ? rh * 0.06f : 0);
                        float yb = cyc + capH * 0.5f, th = capH * 0.55f, tw = cw * 0.78f, xc = cell.X + cw / 2;
                        using var tp = new Pen(color, fd.Size * (sm ? 0.08f : 0.1f)) { LineJoin = LineJoin.Round };
                        g.DrawPolygon(tp, new[] { new PointF(xc - tw / 2, yb), new PointF(xc + tw / 2, yb), new PointF(xc, yb - th) });
                        continue;
                    }
                    // símbols especials del ToLiss (cadenes de color "s"), comprovats a la pàgina PROG: A "[" i B "]"
                    // (els altres, de moment tal com arriben)
                    // (2 i 3: fletxes de canvi de pàgina ← → del títol, en blanc; 4: fletxa ← davant d'un text, p.ex.
                    //  "←UNDO" a F-PLN). Els altres símbols prenen el color del text que tenen al costat (←UNDO àmbar,
                    //  [M] blau); sense text al costat, blau.
                    if (s.Col[row, col] == 's')
                    {
                        if (ch is '2' or '3') color = ColorOf('w');
                        else color = ColorOf(NeighbourColor(s, row, col) ?? 'b');
                        // (0: fletxa ← davant de les SID/STAR, p.ex. "←NO SID" a DEPARTURE)
                        // (1: fletxa → darrere d'un text, p.ex. "ABEAM PTS→" a DIR TO)
                        ch = ch switch { 'A' => '[', 'B' => ']', '0' => '←', '1' => '→', '2' => '←', '3' => '→', '4' => '←', _ => ch };
                    }
                    // la lletra s'estreny si cal perquè hi càpiga a l'amplada de la columna
                    var f = sm ? small : big;
                    var sz = g.MeasureString(ch.ToString(), f, PointF.Empty, sf);
                    float sx = Math.Min(0.84f, sz.Width > 0 ? cw * 0.92f / sz.Width : 1f);
                    var st2 = g.Save();
                    g.TranslateTransform(cell.X + cw / 2, cell.Y + rh / 2 + (sm ? rh * 0.06f : 0));
                    g.ScaleTransform(sx, 1f);
                    if (ch == 'Q')
                    {
                        // Q com la del ToLiss: una O amb un traç curt en diagonal a baix a la dreta (la de Consolas
                        // té una cua que baixa per sota de la línia)
                        using (var b = new SolidBrush(color)) g.DrawString("O", f, b, 0, 0, sf);
                        float em = f.Size;
                        using var qp = new Pen(color, em * (sm ? 0.09f : 0.12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                        // el traç va sobretot per dins de la O i a penes en surt, a baix a la dreta
                        g.DrawLine(qp, em * 0.03f, em * 0.05f, em * 0.25f, em * 0.29f);
                    }
                    else
                        using (var b = new SolidBrush(color)) g.DrawString(ch.ToString(), f, b, 0, 0, sf);
                    g.Restore(st2);
                }
            // fletxes de la cantonada de baix a la dreta (pàgines amb més línies), en blanc i petites. VertSlewKeys
            // (comprovat al ToLiss): 1 ↑↓ (F-PLN), 2 només ↑ (DEPARTURE); 3 = només ↓ (suposat, no vist encara)
            if (s.VertSlew != 0)
            {
                var wb = ColorOf('w');
                var arrows = s.VertSlew switch
                {
                    2 => new[] { ('↑', 23) },
                    3 => new[] { ('↓', 23) },
                    _ => new[] { ('↑', 22), ('↓', 23) },
                };
                foreach (var (ch, col) in arrows)
                {
                    var cell = new RectangleF(r.X + col * cw, r.Y + 13 * rh, cw, rh);
                    var sz = g.MeasureString(ch.ToString(), small, PointF.Empty, sf);
                    float sx = Math.Min(0.84f, sz.Width > 0 ? cw * 0.92f / sz.Width : 1f);
                    var st2 = g.Save();
                    g.TranslateTransform(cell.X + cw / 2, cell.Y + rh / 2 + rh * 0.06f);
                    g.ScaleTransform(sx, 1f);
                    using (var b = new SolidBrush(wb)) g.DrawString(ch.ToString(), small, b, 0, 0, sf);
                    g.Restore(st2);
                }
            }
            g.Restore(st);
        }
    }

    internal sealed class OhBlankCap : OhSilk
    {
        readonly RectangleF _r;
        public OhBlankCap(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 3, 3); }
        public override void Draw(Graphics g)
        {
            using var p = Oh.RoundRect(_r, Math.Min(_r.Width, _r.Height) * 0.12f);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(_r, 0.5f, 0.5f), Oh.PlateB, Oh.PlateA, 90f)) g.FillPath(b, p);
            var st = g.Save(); g.TranslateTransform(0.5f, 0.5f);
            using (var pe = new Pen(Color.FromArgb(150, Oh.PlateHi), 0.7f)) g.DrawPath(pe, p);
            g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(190, Oh.PlateLo), 0.7f)) g.DrawPath(pe, p);
        }
    }

    /// <summary>Llumet rodó (verd encès o fosc apagat).</summary>
    /// <summary>Cargols del pedestal que no són DZUS (imatge de referència): estrella (gran o petit), "+" petit encastat i ranura petit.</summary>
    internal static class PedScrew
    {
        /// <summary>Cargol d'estrella: cap bombat metàl·lic amb una creu en aspa.</summary>
        public static void Cross(Graphics g, float cx, float cy, float r)
        {
            var o = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            Oh.SoftShadowEllipse(g, o, r * 0.1f, r * 0.14f, r * 0.35f, 150);
            using (var lg = new LinearGradientBrush(o, Color.Black, Color.Black, 45f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(0xd6, 0xdb, 0xe0), Color.FromArgb(0x8e, 0x96, 0x9e), Color.FromArgb(0x4a, 0x51, 0x58) },
                    Positions = new[] { 0f, 0.5f, 1f }
                }
            }) g.FillEllipse(lg, o);
            using (var pe = new Pen(Color.FromArgb(217, 15, 20, 25), Math.Max(0.6f, r * 0.06f))) g.DrawEllipse(pe, o);
            // creu en aspa (dues ranures a ±45°), fosca amb el cantell de baix il·luminat
            float L = r * 0.62f, W = Math.Max(0.9f, r * 0.30f);
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            foreach (float a in new[] { 45f, -45f })
            {
                var s2 = g.Save();
                g.RotateTransform(a);
                using (var hb = new SolidBrush(Color.FromArgb(150, 225, 232, 238))) g.FillRectangle(hb, -L, -W / 2 + W * 0.25f, L * 2, W);
                g.Restore(s2);
            }
            foreach (float a in new[] { 45f, -45f })
            {
                var s2 = g.Save();
                g.RotateTransform(a);
                using (var db = new SolidBrush(Color.FromArgb(0x26, 0x2b, 0x30))) g.FillRectangle(db, -L, -W / 2, L * 2, W);
                g.Restore(s2);
            }
            g.Restore(st);
        }

        /// <summary>Cap gris fosc comú als cargols petits interiors (creu i ranura): ombra, cap i cantell.</summary>
        static void DarkHead(Graphics g, RectangleF o, float r)
        {
            Oh.SoftShadowEllipse(g, o, r * 0.08f, r * 0.1f, r * 0.25f, 90);
            using (var lg = new LinearGradientBrush(o, Color.FromArgb(0x6a, 0x71, 0x78), Color.FromArgb(0x33, 0x38, 0x3d), 45f)) g.FillEllipse(lg, o);
            using (var eb = new LinearGradientBrush(RectangleF.Inflate(o, 0.5f, 0.5f), Color.FromArgb(220, 20, 24, 28), Color.FromArgb(200, 150, 160, 170), 45f))
            using (var ep = new Pen(eb, Math.Max(0.6f, r * 0.1f))) g.DrawEllipse(ep, o);
        }

        /// <summary>Cargol de creu interior, gris fosc (mateixa mida que el de ranura).</summary>
        public static void Plus(Graphics g, float cx, float cy, float r)
        {
            var o = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            DarkHead(g, o, r);
            float L = r * 0.62f;
            using (var hp = new Pen(Color.FromArgb(120, 170, 178, 186), Math.Max(0.6f, r * 0.2f)))
            {
                g.DrawLine(hp, cx - L, cy + r * 0.1f, cx + L, cy + r * 0.1f);
                g.DrawLine(hp, cx + r * 0.1f, cy - L, cx + r * 0.1f, cy + L);
            }
            using var pe = new Pen(Color.FromArgb(0x16, 0x19, 0x1c), Math.Max(0.6f, r * 0.22f));
            g.DrawLine(pe, cx - L, cy, cx + L, cy);
            g.DrawLine(pe, cx, cy - L, cx, cy + L);
        }

        /// <summary>Cargol de ranura interior (cap pla), gris fosc, amb la ranura en diagonal.</summary>
        public static void Slot(Graphics g, float cx, float cy, float r)
        {
            var o = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            DarkHead(g, o, r);
            float L = r * 0.8f, W = Math.Max(0.8f, r * 0.22f);
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(-45f);
            using (var hb = new SolidBrush(Color.FromArgb(120, 170, 178, 186))) g.FillRectangle(hb, -L, -W / 2 + W * 0.35f, L * 2, W);
            using (var db = new SolidBrush(Color.FromArgb(0x16, 0x19, 0x1c))) g.FillRectangle(db, -L, -W / 2, L * 2, W);
            g.Restore(st);
        }
    }

    internal enum PedScrewKind { Cross, Plus, Slot, Dzus }

    /// <summary>Cargol solt (no DZUS) dibuixat sobre la planxa.</summary>
    internal sealed class OhScrew : OhSilk
    {
        readonly float _cx, _cy, _r; readonly PedScrewKind _kind;
        public OhScrew(PedScrewKind kind, float cx, float cy, float r)
        {
            _kind = kind; _cx = cx; _cy = cy; _r = r;
            Bounds = new RectangleF(cx - r - 3, cy - r - 3, r * 2 + 7, r * 2 + 7);
        }
        public override void Draw(Graphics g)
        {
            switch (_kind)
            {
                case PedScrewKind.Cross: PedScrew.Cross(g, _cx, _cy, _r); break;
                case PedScrewKind.Plus: PedScrew.Plus(g, _cx, _cy, _r); break;
                case PedScrewKind.Dzus: Oh.DzusRing(g, _cx, _cy, _r); break;
                default: PedScrew.Slot(g, _cx, _cy, _r); break;
            }
        }
    }

    internal sealed class OhLed : OhSilk
    {
        readonly float _cx, _cy, _r; readonly bool _lit;
        public OhLed(float cx, float cy, float r, bool lit = true) { _cx = cx; _cy = cy; _r = r; _lit = lit; Bounds = new RectangleF(cx - r - 3, cy - r - 3, r * 2 + 6, r * 2 + 6); }
        public override void Draw(Graphics g)
        {
            var o = new RectangleF(_cx - _r - 1f, _cy - _r - 1f, _r * 2 + 2f, _r * 2 + 2f);
            using (var b = new SolidBrush(Color.FromArgb(40, 44, 48))) g.FillEllipse(b, o);
            var i = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            if (_lit) Oh.Specular(g, i, Color.FromArgb(190, 240, 120), Color.FromArgb(60, 120, 30));
            else Oh.Specular(g, i, Color.FromArgb(90, 96, 100), Color.FromArgb(20, 22, 24));
        }
    }

    /// <summary>Bola negra (pom de la safata de darrere).</summary>
    internal sealed class OhBall : OhSilk
    {
        readonly float _cx, _cy, _r;
        public OhBall(float cx, float cy, float r) { _cx = cx; _cy = cy; _r = r; Bounds = new RectangleF(cx - r - 4, cy - r - 4, r * 2 + 10, r * 2 + 10); }
        public override void Draw(Graphics g)
        {
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            Oh.SoftShadowEllipse(g, o, _r * 0.25f, _r * 0.3f, _r * 0.4f, 120);
            Oh.Specular(g, o, Color.FromArgb(90, 94, 98), Color.FromArgb(10, 11, 12));
        }
    }

    /// <summary>Roda del trim de profunditat: cilindre negre vertical brillant amb dues franges blanques.</summary>
    internal sealed class OhTrimWheel : OhSilk
    {
        readonly RectangleF _r;
        public OhTrimWheel(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 6, 6); }
        public override void Draw(Graphics g)
        {
            var r = _r; float rad = r.Width / 2f;
            using var p = Oh.RoundRect(r, rad);
            Oh.SoftShadow(g, p, r.Width * 0.12f, r.Width * 0.08f, r.Width * 0.18f, 150);
            using (var b = new LinearGradientBrush(new RectangleF(r.X - 0.01f, r.Y, r.Width + 0.02f, r.Height), Color.Black, Color.Black, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(8, 8, 9), Color.FromArgb(40, 42, 45), Color.FromArgb(150, 154, 158), Color.FromArgb(52, 54, 58), Color.FromArgb(14, 15, 16), Color.FromArgb(4, 4, 5) },
                    Positions = new[] { 0f, 0.18f, 0.32f, 0.46f, 0.8f, 1f }
                }
            }) g.FillPath(b, p);
            // franges blanques (corbades: la roda és un cilindre)
            var st = g.Save();
            g.SetClip(p, CombineMode.Intersect);
            foreach (float f in new[] { 0.28f, 0.66f })
            {
                float y = r.Y + r.Height * f, h = r.Height * 0.07f;
                using var band = new GraphicsPath();
                band.AddArc(r.X, y - r.Width * 0.12f, r.Width, r.Width * 0.24f, 180, -180);
                band.AddArc(r.X, y + h - r.Width * 0.12f, r.Width, r.Width * 0.24f, 0, 180);
                band.CloseFigure();
                using var bb = new LinearGradientBrush(new RectangleF(r.X - 0.01f, r.Y, r.Width + 0.02f, r.Height), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(120, 124, 128), Color.FromArgb(225, 228, 230), Color.FromArgb(250, 250, 250), Color.FromArgb(205, 208, 212), Color.FromArgb(110, 114, 118) },
                        Positions = new[] { 0f, 0.25f, 0.38f, 0.7f, 1f }
                    }
                };
                g.FillPath(bb, band);
            }
            g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(200, 0, 0, 0), 0.6f)) g.DrawPath(pe, p);
        }
    }

    /// <summary>Escala del THS al costat de cada roda del trim: franja clara, línia blanca, ratlla verda i les marques CG / UP / DN.</summary>
    internal sealed class OhThsScale : OhSilk
    {
        readonly RectangleF _r; readonly bool _left; readonly float _k;
        public OhThsScale(RectangleF r, bool left, float k) { _r = r; _left = left; _k = k; Bounds = RectangleF.Inflate(r, 4, 4); }
        public override void Draw(Graphics g)
        {
            var r = _r;
            // franja metàl·lica clara, més clara cap a la roda
            using (var b = new LinearGradientBrush(new RectangleF(r.X - 0.01f, r.Y, r.Width + 0.02f, r.Height),
                       _left ? Color.FromArgb(150, 165, 178) : Color.FromArgb(214, 224, 232), _left ? Color.FromArgb(214, 224, 232) : Color.FromArgb(150, 165, 178), 0f))
                g.FillRectangle(b, r);
            using (var pe = new Pen(Color.FromArgb(160, Oh.PlateLo), 0.8f)) g.DrawRectangle(pe, r.X, r.Y, r.Width, r.Height);
            float k = _k;
            float lineX = _left ? r.Right - 20 * k : r.X + 20 * k;     // línia blanca vertical
            float greenX = _left ? r.Right - 13 * k : r.X + 13 * k;    // ratlla verda
            using (var gp = new Pen(Color.FromArgb(40, 190, 90), 6 * k)) g.DrawLine(gp, greenX, r.Y + 8 * k, greenX, r.Bottom - 8 * k);
            using (var wp = new Pen(Color.White, 1.3f)) g.DrawLine(wp, lineX, r.Y + 30 * k, lineX, r.Bottom - 20 * k);
            // (y de referència, número, UP/DN, CG)
            (float y, string n, string d, string cg)[] m =
            {
                (948, "", "UP", ""), (1010, "3", "UP", "15"), (1085, "2", "UP", "20"), (1185, "1", "UP", "25"), (1280, "0", "", "30"),
                (1385, "1", "DN", "35"), (1475, "2", "DN", ""), (1545, "3", "DN", "41")
            };
            var dark = Color.FromArgb(70, 84, 98);
            float numX = _left ? lineX - 14 * k : lineX + 14 * k, cgX = _left ? r.X + 22 * k : r.Right - 22 * k;
            using var tp = new Pen(Color.White, 1.2f);
            foreach (var (yr, n, d, cg) in m)
            {
                float y = yr * k;
                g.DrawLine(tp, lineX, y, lineX + (_left ? -7 : 7) * k, y);
                if (n != "") Oh.Text(g, n, numX, y - 5 * k, 8.2f, Color.White);
                if (d != "") Oh.Text(g, d, numX, y + (n != "" ? 7 : 0) * k, 8.2f, Color.White);
                if (cg != "") { Oh.Text(g, "CG", cgX, y - 6 * k, 8.2f, dark); Oh.Text(g, cg, cgX, y + 7 * k, 8.2f, dark); }
            }
        }
    }

    /// <summary>Barra cromada horitzontal (part de darrere del pedestal).</summary>
    internal sealed class OhChromeBar : OhSilk
    {
        readonly RectangleF _r;
        public OhChromeBar(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 5, 5); }
        public override void Draw(Graphics g)
        {
            var r = _r;
            using var p = Oh.RoundRect(r, 3f);
            Oh.SoftShadow(g, p, 1f, 2f, 3f, 120);
            using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 0.01f, r.Width, r.Height + 0.02f), Color.Black, Color.Black, 90f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(120, 126, 132), Color.FromArgb(240, 242, 244), Color.FromArgb(190, 196, 202), Color.FromArgb(100, 108, 116), Color.FromArgb(70, 80, 90) },
                    Positions = new[] { 0f, 0.18f, 0.4f, 0.55f, 1f }
                }
            }) g.FillPath(b, p);
            using var pe = new Pen(Color.FromArgb(160, 30, 36, 42), 0.7f); g.DrawPath(pe, p);
        }
    }

    /// <summary>Placa clara amb una ranura negra i cinc cargolets (sota la barra cromada).</summary>
    internal sealed class OhSlotPlate : OhSilk
    {
        readonly RectangleF _r;
        public OhSlotPlate(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 4, 4); }
        public override void Draw(Graphics g)
        {
            var r = _r;
            using var p = Oh.RoundRect(r, r.Height * 0.15f);
            Oh.SoftShadow(g, p, 0.8f, 1.5f, 2f, 110);
            using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 0.01f, r.Width, r.Height + 0.02f), Color.FromArgb(226, 230, 234), Color.FromArgb(170, 176, 182), 90f)) g.FillPath(b, p);
            using (var pe = new Pen(Color.FromArgb(120, 40, 46, 52), 0.6f)) g.DrawPath(pe, p);
            var slot = new RectangleF(r.X + r.Width * 0.05f, r.Y + r.Height * 0.18f, r.Width * 0.9f, r.Height * 0.24f);
            using (var sb = new SolidBrush(Color.FromArgb(14, 15, 16))) g.FillRectangle(sb, slot);
            for (int i = 0; i < 5; i++)
            {
                float cx = r.X + r.Width * (0.06f + 0.22f * i), cy = r.Y + r.Height * 0.7f, sr = r.Height * 0.11f;
                Oh.Screw(g, cx, cy, sr, 45f);
            }
        }
    }

    /// <summary>Barra negra arrodonida (porta-llapis) amb la seva ombra.</summary>
    internal sealed class OhPenBar : OhSilk
    {
        readonly RectangleF _r;
        public OhPenBar(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 10, 14); }
        public override void Draw(Graphics g)
        {
            var r = _r;
            using var p = Oh.RoundRect(r, r.Height / 2f);
            Oh.SoftShadow(g, p, r.Height * 0.3f, r.Height * 0.8f, r.Height * 0.5f, 140);
            using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 0.01f, r.Width, r.Height + 0.02f), Color.Black, Color.Black, 90f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(70, 72, 76), Color.FromArgb(120, 124, 128), Color.FromArgb(30, 31, 34), Color.FromArgb(6, 6, 7) },
                    Positions = new[] { 0f, 0.25f, 0.6f, 1f }
                }
            }) g.FillPath(b, p);
        }
    }

    /// <summary>Sòcol estriat de baix (franges horitzontals fosques).</summary>
    internal sealed class OhRibbed : OhSilk
    {
        readonly RectangleF _r;
        public OhRibbed(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 4, 4); }
        public override void Draw(Graphics g)
        {
            var r = _r;
            using var p = Oh.RoundRect(r, 3f);
            Oh.SoftShadow(g, p, 0.8f, 1.6f, 2.4f, 120);
            using (var b = new SolidBrush(Color.FromArgb(52, 56, 62))) g.FillPath(b, p);
            var st = g.Save();
            g.SetClip(p, CombineMode.Intersect);
            float step = Math.Max(2.2f, r.Height / 16f);
            using (var dp = new Pen(Color.FromArgb(28, 30, 34), step * 0.45f))
            using (var lp = new Pen(Color.FromArgb(110, 116, 124), step * 0.18f))
                for (float y = r.Y + step * 0.6f; y < r.Bottom; y += step)
                {
                    g.DrawLine(dp, r.X, y, r.Right, y);
                    g.DrawLine(lp, r.X, y + step * 0.35f, r.Right, y + step * 0.35f);
                }
            g.Restore(st);
            using var pe = new Pen(Color.FromArgb(150, 160, 175, 190), 0.6f); g.DrawPath(pe, p);
        }
    }

    // ═══════════════════════════════ ELEMENTS INTERACTIUS DEL PEDESTAL ═══════════════════════════════

    /// <summary>Tecla rodona fosca amb el rètol blanc (xifres del MCDU, teclat de l'ATC).</summary>
    internal sealed class OhRoundKey : OhElement
    {
        readonly float _cx, _cy, _r; readonly string _label; float _hold;
        public OhRoundKey(string id, float cx, float cy, float r, string label)
        {
            Id = id; _cx = cx; _cy = cy; _r = r; _label = label;
            Bounds = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        }
        public override bool Animating => _hold > 0;
        public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
        public override void Tap(PointF p) { _hold = 0.16f; Owner.RaiseCommand(Id, "PUSH"); Changed(); }
        public override void Draw(Graphics g)
        {
            bool pr = _hold > 0;
            float r = pr ? _r * 0.96f : _r;
            var o = new RectangleF(_cx - r, _cy - r, r * 2, r * 2);
            using (var sb = new SolidBrush(Color.FromArgb(110, 15, 25, 35))) g.FillEllipse(sb, o.X + r * 0.08f, o.Y + r * 0.14f, o.Width, o.Height);
            using (var lg = new LinearGradientBrush(o, Color.FromArgb(78, 82, 86), Color.FromArgb(16, 18, 20), 70f)) g.FillEllipse(lg, o);
            var i = RectangleF.Inflate(o, -r * 0.12f, -r * 0.12f);
            using (var ib = new LinearGradientBrush(i, Color.FromArgb(50, 53, 57), Color.FromArgb(28, 30, 33), 90f)) g.FillEllipse(ib, i);
            using (var pe = new Pen(Color.FromArgb(10, 10, 12), 0.6f)) g.DrawEllipse(pe, o);
            float size = Math.Min(r * 0.95f, r * 2.4f / Math.Max(1, _label.Length * 0.62f + 0.3f));
            Oh.Text(g, _label, _cx, _cy + r * 0.04f, size, Color.FromArgb(240, 242, 244));
        }
    }

    /// <summary>Llum de dues llegendes que no es pot prémer (FIRE / FAULT de l'ENG, FAULT / OFF de la porta).</summary>
    internal sealed class OhAnnunciator : OhElement, IOhTestable
    {
        public string Upper, Lower; public Color UpperColor, LowerColor; public float UpperLevel, LowerLevel;
        public bool Test { get; set; }
        public OhAnnunciator(string id, RectangleF r, string upper, string lower)
        {
            Id = id; Bounds = r; Upper = upper; Lower = lower;
            UpperColor = upper == "FIRE" ? Oh.Red : Oh.LegendColor(upper);
            LowerColor = Oh.LegendColor(lower);
        }
        public override bool HitTest(PointF p) => false;
        public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
        public override void Draw(Graphics g)
        {
            var r = Bounds;
            if (DarkOff)
            {
                // (captura del COCKPIT DOOR, des de dalt) només el vidre quadrat, fosc i blavós, dins el forat de la planxa:
                // cantell una mica més clar i les llegendes només quan s'encenen
                using (var gb = new LinearGradientBrush(r, Color.FromArgb(30, 38, 56), Color.FromArgb(12, 16, 26), 70f)) g.FillRectangle(gb, r);
                using (var pe = new Pen(Color.FromArgb(150, 92, 108, 136), 0.6f)) g.DrawRectangle(pe, r.X + 0.3f, r.Y + 0.3f, r.Width - 0.6f, r.Height - 0.6f);
                using (var pe = new Pen(Color.FromArgb(70, 120, 140, 170), 0.35f)) g.DrawRectangle(pe, r.X + 2f, r.Y + 2f, r.Width - 4f, r.Height - 4f);
                var fi = RectangleF.Inflate(r, -r.Width * 0.08f, -r.Height * 0.08f);
                float hh = fi.Height / 2f, u = Owner.Level(UpperLevel, Test), lo = Owner.Level(LowerLevel, Test);
                if (u > 0.02f) Oh.Legend(g, new RectangleF(fi.X, fi.Y, fi.Width, hh), Upper, UpperColor, u, false);
                if (lo > 0.02f) Oh.Legend(g, new RectangleF(fi.X, fi.Y + hh, fi.Width, hh), Lower, LowerColor, lo, true);
                return;
            }
            using (var sp = Oh.RoundRect(r, 3f)) Oh.SoftShadow(g, sp, 1f, 1.6f, 2.2f, 110);
            using (var bp = Oh.RoundRect(r, 3f))
            {
                using (var bb = new LinearGradientBrush(r, Color.FromArgb(98, 104, 110), Color.FromArgb(28, 31, 34), 90f)) g.FillPath(bb, bp);
                using var pe = new Pen(Color.FromArgb(24, 26, 28), 0.7f); g.DrawPath(pe, bp);
            }
            var f = RectangleF.Inflate(r, -r.Width * 0.09f, -r.Width * 0.09f);
            using (var fb = new SolidBrush(Color.FromArgb(18, 20, 22))) g.FillRectangle(fb, f);
            float half = f.Height / 2f;
            float lu = Owner.Level(UpperLevel, Test), ll = Owner.Level(LowerLevel, Test);
            Oh.Legend(g, new RectangleF(f.X, f.Y, f.Width, half), Upper, UpperColor, lu, false);
            Oh.Legend(g, new RectangleF(f.X, f.Y + half, f.Width, half), Lower, LowerColor, ll, true);
        }
        /// <summary>Apagat no es veu cap llegenda (vidre fosc), com al Fenix.</summary>
        public bool DarkOff;
    }

    /// <summary>ENG MASTER: palanca quadrada fosca amb "ENG 1/2" que s'aixeca (ON) o s'abaixa (OFF) dins el seu sòcol.</summary>
    internal sealed class OhEngMaster : OhElement
    {
        /// <summary>(proposta a la URL, Pere 2026-12-01) aspecte com la foto: pala quadrada translúcida amb vora clara, tija i sòcol rodó metàl·lic.</summary>
        public static bool NewLook => A320OverheadControl.EngNew;
        void DrawNew(Graphics g)
        {
            // Proporcions preses de la foto de Pere: el sòcol (forat negre amb l'anell estriat) és més ample que la pala;
            // a ON la pala queda a sobre, tapant la part de dalt del forat, i la tija gruixuda baixa fins al mig del forat.
            var r = Bounds; float w = r.Width, cx = r.X + w / 2;
            float rb = w * 0.42f, cy = r.Y + r.Height * 0.78f;                // sòcol
            float ps = 1 + Pull * _pull;                                        // (s'estira: es fa una mica més gran)
            float pw = w * 0.74f * ps, ph = w * 0.68f * ps;                     // pala
            // angle del coll (des de la vertical): la pala surt del mig del forat a una distància L·sin(angle), amunt a ON i avall a OFF
            float L = w * 0.72f, off = L * MathF.Sin(Ang * MathF.PI / 180f);
            float pc = (cy + off) + ((cy - off) - (cy + off)) * _o, top = pc - ph / 2;
            float bot = top + ph;

            // ── sòcol: ombra, forat negre, vora i anell estriat de dins
            var hole = new RectangleF(cx - rb, cy - rb, 2 * rb, 2 * rb);
            using (var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(sh, RectangleF.Inflate(hole, w * 0.025f, w * 0.025f));
            using (var b = new SolidBrush(Color.FromArgb(10, 11, 13))) g.FillEllipse(b, hole);
            using (var pe = new Pen(Color.FromArgb(150, 70, 76, 86), w * 0.012f)) g.DrawArc(pe, hole, 200, 140);      // vora de dalt, una mica de llum
            float r1 = rb * 0.70f, r2 = rb * 0.90f;
            for (int i = 0; i < 6; i++)
            {
                float a0 = i * 60 + 8, sw = 44;
                using var seg = new GraphicsPath();
                seg.AddArc(cx - r2, cy - r2, 2 * r2, 2 * r2, a0, sw);
                seg.AddArc(cx - r1, cy - r1, 2 * r1, 2 * r1, a0 + sw, -sw);
                seg.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(24, 26, 29))) g.FillPath(b, seg);
                using (var pe = new Pen(Color.FromArgb(80, 62, 66, 74), w * 0.006f)) g.DrawPath(pe, seg);
            }
            using (var b = new SolidBrush(Color.FromArgb(6, 6, 7))) g.FillEllipse(b, cx - r1 * 0.96f, cy - r1 * 0.96f, 2 * r1 * 0.96f, 2 * r1 * 0.96f);

            // ── tija: cilindre gruixut, gris fosc amb llum a dalt, acabat en rodó dins del forat (només a ON i entremig)
            {
                // tija: del mig del forat a la pala; l'extrem del forat és rodó i s'enfosqueix (entra al forat)
                float tw = pw * 0.62f; bool up = pc < cy;
                float hEnd = up ? cy + rb * 0.22f : cy - rb * 0.22f;
                var tr = RectangleF.FromLTRB(cx - tw / 2, Math.Min(pc, hEnd), cx + tw / 2, Math.Max(pc, hEnd));
                if (tr.Height > tw * 0.5f)
                {
                    using var tp = new GraphicsPath();
                    if (up)
                    {
                        tp.AddLine(tr.Left, tr.Top, tr.Right, tr.Top);
                        tp.AddLine(tr.Right, tr.Top, tr.Right, tr.Bottom - tw / 2);
                        tp.AddArc(tr.Left, tr.Bottom - tw, tw, tw, 0, 180);
                    }
                    else
                    {
                        tp.AddArc(tr.Left, tr.Top, tw, tw, 180, 180);
                        tp.AddLine(tr.Right, tr.Top + tw / 2, tr.Right, tr.Bottom);
                        tp.AddLine(tr.Right, tr.Bottom, tr.Left, tr.Bottom);
                    }
                    tp.CloseFigure();
                    using (var b = new LinearGradientBrush(tr, Color.Black, Color.Black, 0f)
                    { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(22, 24, 27), Color.FromArgb(72, 77, 85), Color.FromArgb(92, 97, 106), Color.FromArgb(52, 56, 62), Color.FromArgb(16, 17, 19) }, Positions = new[] { 0f, 0.25f, 0.45f, 0.75f, 1f } } })
                        g.FillPath(b, tp);
                    using (var b = new LinearGradientBrush(RectangleF.Inflate(tr, 0, 0.01f), up ? Color.FromArgb(0, 0, 0, 0) : Color.FromArgb(120, 0, 0, 0), up ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(0, 0, 0, 0), 90f)) g.FillPath(b, tp);
                    float my = up ? hEnd + rb * 0.06f : hEnd - rb * 0.10f;
                    using (var b = new SolidBrush(Color.FromArgb(140, 150, 156, 164))) g.FillRectangle(b, cx - tw * 0.08f, my, tw * 0.16f, rb * 0.04f);
                }
            }
            // ── pala: marc gris amb cantells aixamfranats i cara gairebé negra; text clar
            var lr = new RectangleF(cx - pw / 2, top, pw, ph);
            using var lp = Oh.RoundRect(lr, pw * 0.07f);
            Oh.SoftShadow(g, lp, w * 0.015f * (1 + 2 * _pull), w * 0.035f * (1 + 2 * _pull), w * 0.05f * (1 + _pull), 170);
            using (var b = new LinearGradientBrush(lr, Color.FromArgb(92, 97, 105), Color.FromArgb(52, 55, 61), 90f)) g.FillPath(b, lp);
            using (var pe = new Pen(Color.FromArgb(8, 9, 10), w * 0.01f)) g.DrawPath(pe, lp);
            float ins = pw * 0.065f;
            var face = RectangleF.FromLTRB(lr.Left + ins, lr.Top + ins, lr.Right - ins, lr.Bottom - ins * 1.35f);
            using (var fp = Oh.RoundRect(face, pw * 0.04f))
            {
                using (var b = new LinearGradientBrush(face, Color.FromArgb(30, 32, 35), Color.FromArgb(16, 17, 19), 90f)) g.FillPath(b, fp);
                using (var pe = new Pen(Color.FromArgb(120, 0, 0, 0), w * 0.008f)) g.DrawPath(pe, fp);
            }
            // llum al cantell de dalt del marc
            using (var pe = new Pen(Color.FromArgb(150, 150, 156, 166), w * 0.008f))
                g.DrawLine(pe, lr.Left + pw * 0.08f, lr.Top + w * 0.008f, lr.Right - pw * 0.08f, lr.Top + w * 0.008f);
            var tc = Color.FromArgb(214, 222, 232);
            Oh.Text(g, "ENG", cx, face.Top + face.Height * 0.30f, face.Height * 0.40f, tc, false);
            Oh.Text(g, _num, cx, face.Top + face.Height * 0.74f, face.Height * 0.38f, tc, false);
        }
        readonly string _num; public bool On; float _o;
        public static bool TestOn;   // (proves: dibuixar-les a ON)
        public static float Ang = 25f;   // (Pere 2026-12-01) angle del coll respecte la base
        public OhEngMaster(string id, RectangleF r, string num) { Id = id; Bounds = r; _num = num; if (TestOn) { On = true; _o = 1; } }
        public override RectangleF DirtyBounds => NewLook ? RectangleF.FromLTRB(Bounds.X - Bounds.Width * 0.12f - 4, Bounds.Y - Bounds.Height * 0.6f - 4, Bounds.Right + Bounds.Width * 0.12f + 4, Bounds.Bottom + Bounds.Height * 1.0f + 4) : RectangleF.Inflate(Bounds, Bounds.Width * 0.12f + 4, Bounds.Height * 0.45f + 4);
        public override int State => On ? 1 : 0;
        /// <summary>(Pere 2026-12-01) zona de toc quadrada (costat = amplada) centrada al sòcol rodó, no a la pala.</summary>
        RectangleF Square { get { float w = Bounds.Width, cx = Bounds.X + w / 2, cy = Bounds.Y + Bounds.Height * 0.78f; return new RectangleF(cx - w / 2, cy - w / 2, w, w); } }
        public override bool HitTest(PointF p) => NewLook ? Square.Contains(p) : base.HitTest(p);
        public override IEnumerable<RectangleF> HitAreas { get { if (NewLook) { yield return Square; yield break; } yield return RectangleF.Inflate(Bounds, 3, 3); } }
        // enclavament mecànic (Pere 2026-12-01): primer s'estira (la pala es fa gran), després bascula i en acabat torna a la mida
        const float T1 = 0.18f, T2 = 0.32f, T3 = 0.18f, Pull = 0.03f;   // (Pere: la meitat)
        float _anim = -1, _from, _pull;
        public override bool Animating => _anim >= 0 || Math.Abs(_o - (On ? 1 : 0)) > 0.001f;
        public override void Tick(float dt)
        {
            float tg = On ? 1 : 0;
            if (!NewLook) { _o = Approach(_o, tg, dt * 6f); return; }
            if (_anim < 0) { if (Math.Abs(_o - tg) <= 0.001f) { _o = tg; _pull = 0; return; } _anim = 0; _from = _o; }
            _anim += dt; float t = _anim;
            static float E(float u) => u * u * (3 - 2 * u);
            if (t < T1) { _pull = E(t / T1); }
            else if (t < T1 + T2) { _pull = 1; _o = _from + (tg - _from) * E((t - T1) / T2); }
            else if (t < T1 + T2 + T3) { _o = tg; _pull = 1 - E((t - T1 - T2) / T3); }
            else { _o = tg; _pull = 0; _anim = -1; }
        }
        // (2 s després de tocar-la no se segueix el simulador: no torna enrere mentre l'avió encara no ha canviat)
        long _hold;
        public override void Tap(PointF p) { On = !On; _hold = Environment.TickCount64 + 2000; Owner.RaiseCommand(Id, On ? "POS:1" : "POS:0"); Changed(); }
        /// <summary>Posició llegida del simulador (0 OFF, 1 ON); true si ha canviat.</summary>
        public bool SetIndex(int i) { if (Environment.TickCount64 < _hold) return false; bool v = i == 1; if (On == v) return false; On = v; return true; }
        public override void Draw(Graphics g)
        {
            if (NewLook) { DrawNew(g); return; }
            var r = Bounds;
            // sòcol rodó fosc (es veu per sota de la palanca)
            var sock = new RectangleF(r.X + r.Width * 0.08f, r.Y + r.Height * 0.32f, r.Width * 0.84f, r.Height * 0.95f);
            using (var sb = new LinearGradientBrush(sock, Color.FromArgb(70, 72, 76), Color.FromArgb(14, 15, 16), 90f)) g.FillEllipse(sb, sock);
            using (var pe = new Pen(Color.FromArgb(120, 0, 0, 0), 0.8f)) g.DrawEllipse(pe, sock);
            // palanca: amunt (ON) / avall (OFF)
            float dy = (-0.12f + 0.12f * (1 - _o) * 0.6f) * r.Height - _o * r.Height * 0.05f;
            var lr = new RectangleF(r.X, r.Y + dy, r.Width, r.Height);
            using (var lp = Oh.RoundRect(lr, r.Width * 0.14f))
            {
                Oh.SoftShadow(g, lp, r.Width * 0.02f, r.Height * (0.05f + 0.06f * _o), r.Width * 0.05f, 150);
                using (var lb = new LinearGradientBrush(lr, Color.FromArgb(84 + (int)(14 * _o), 87, 92), Color.FromArgb(26, 27, 30), 90f)) g.FillPath(lb, lp);
                using (var hp = new Pen(Color.FromArgb(90, 255, 255, 255), 0.8f)) g.DrawLine(hp, lr.X + r.Width * 0.12f, lr.Y + 0.8f, lr.Right - r.Width * 0.12f, lr.Y + 0.8f);
                using var pe = new Pen(Color.FromArgb(10, 10, 12), 0.8f); g.DrawPath(pe, lp);
            }
            var tc = Color.FromArgb(160, 163, 168);
            Oh.Text(g, "ENG", lr.X + lr.Width / 2, lr.Y + lr.Height * 0.33f, lr.Height * 0.34f, tc);
            Oh.Text(g, _num, lr.X + lr.Width / 2, lr.Y + lr.Height * 0.72f, lr.Height * 0.38f, tc);
        }
    }

    /// <summary>
    /// Racó on el pedestal s'estreny (a banda i banda, sota la part ampla): en lloc de deixar veure el que hi ha a sota,
    /// la cara vertical de sota la part ampla vista des de la cua: una primera paret curta, un esglaó i una segona paret;
    /// la resta, fosc (el mateix to que la franja de sota la tauleta i els recolzapeus del panell principal).
    /// </summary>
    internal sealed class OhPedSideWell : OhSilk
    {
        // Disseny aprovat per Pere a la URL (2026-11-28), mesures en px de la pantalla 4K convertides a unitats (÷ 3,072):
        //  - fosc, amb la cantonada oberta (on la vora de fora del marc gira cap a l'horitzontal) de radi 12 i la tancada
        //    (on comença la columna estreta) amb el radi original del marc, 2,5;
        //  - paret: cara de sota del tram on la part ampla passa a l'estreta, vista des de la cua. A dalt, la vora del
        //    perímetre (l'arc i l'horitzontal); a l'esquerra, una ratlla inclinada (busca a les 23 minuts) que surt tangent
        //    a l'arc (+1 px, triat amb el lliscador); a baix, una horitzontal a 25 px fins a la columna.
        readonly RectangleF _r; readonly bool _left;
        const float R = 12f, R2 = 2.5f, Px = 1f / 3.072f;
        const float WallH = 25 * Px, Offset = 1 * Px;
        static TextureBrush? _grain;
        public OhPedSideWell(RectangleF r, bool left)
        {
            _r = r; _left = left;
            Bounds = RectangleF.FromLTRB(r.Left - 1, r.Top - R - 1, r.Right + 1, r.Bottom + 1);
        }

        static TextureBrush Grain()
        {
            if (_grain != null) return _grain;
            var bmp = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var rnd = new Random(1234);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    int n = rnd.Next(-5, 6);
                    // (±5 nivells, com a la URL: sobre un to ~45, un blanc / negre a alfa n×1,2 en fa ~±5)
                    bmp.SetPixel(x, y, n >= 0 ? Color.FromArgb((int)(n * 1.2f), 255, 255, 255) : Color.FromArgb((int)(-n * 1.2f) * 6, 0, 0, 0));
                }
            return _grain = new TextureBrush(bmp);
        }

        public override void Draw(Graphics g)
        {
            float T = _r.Top, B = _r.Bottom + 1, sg = _left ? 1 : -1;
            float ox = _left ? _r.Left : _r.Right, ix = _left ? _r.Right : _r.Left;
            float X(float d) => ox + sg * d;
            using var db = new SolidBrush(Color.FromArgb(0x16, 0x1a, 0x1f));
            // 1) el fosc en una sola forma: cantonada oberta (radi gran), vora de dalt, cantonada tancada (radi del marc)
            using (var gp = new GraphicsPath())
            {
                if (_left)
                {
                    gp.AddArc(ox, T - 2 * R, 2 * R, 2 * R, 180, -90);
                    gp.AddLine(ox + R, T, ix - R2, T);
                    gp.AddArc(ix - 2 * R2, T, 2 * R2, 2 * R2, 270, 90);
                    gp.AddLine(ix, T + R2, ix, B);
                    gp.AddLine(ix, B, ox - 1, B);
                    gp.AddLine(ox - 1, B, ox - 1, T - R);
                }
                else
                {
                    gp.AddArc(ox - 2 * R, T - 2 * R, 2 * R, 2 * R, 0, 90);
                    gp.AddLine(ox - R, T, ix + R2, T);
                    gp.AddArc(ix, T, 2 * R2, 2 * R2, 270, -90);
                    gp.AddLine(ix, T + R2, ix, B);
                    gp.AddLine(ix, B, ox + 1, B);
                    gp.AddLine(ox + 1, B, ox + 1, T - R);
                }
                gp.CloseFigure();
                g.FillPath(db, gp);
            }
            // 2) paret
            float ang = 138f * MathF.PI / 180f, tanA = MathF.Sin(ang) / -MathF.Cos(ang);
            float q0x = R - R * MathF.Cos(42f * MathF.PI / 180f), q0y = T - R + R * MathF.Sin(ang);
            float p0 = q0x + Offset, p1 = p0 + (T + WallH - q0y) * tanA, pin = Math.Abs(ix - ox);
            using var wp = new GraphicsPath();
            wp.AddLine(X(p0), q0y, X(p1), T + WallH);
            wp.AddLine(X(p1), T + WallH, X(pin), T + WallH);
            wp.AddLine(X(pin), T + WallH, X(pin), T + R2);
            if (_left) wp.AddArc(ix - 2 * R2, T, 2 * R2, 2 * R2, 0, -90); else wp.AddArc(ix, T, 2 * R2, 2 * R2, 180, 90);
            wp.AddLine(X(pin - R2), T, X(R), T);
            if (_left) wp.AddArc(ox, T - 2 * R, 2 * R, 2 * R, 90, 48); else wp.AddArc(ox - 2 * R, T - 2 * R, 2 * R, 2 * R, 90, -48);
            wp.CloseFigure();
            // ombra curta de la paret cap al fosc
            var shR = RectangleF.FromLTRB(Math.Min(X(p1), X(pin)), T + WallH, Math.Max(X(p1), X(pin)), T + WallH + 12 * Px);
            using (var shb = new LinearGradientBrush(new RectangleF(shR.X, shR.Y - 0.01f, Math.Max(0.1f, shR.Width), shR.Height + 0.02f),
                       Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                g.FillRectangle(shb, shR);
            // cara: to del marc a l'ombra, més clar a dalt i més fosc a baix
            using (var fb = new LinearGradientBrush(new RectangleF(0, q0y - 0.01f, 10, T + WallH - q0y + 0.02f),
                       Color.FromArgb(52, 63, 75), Color.FromArgb(30, 37, 45), 90f))
                g.FillPath(fb, wp);
            // llum suau prop de l'aresta inclinada
            var lrect = RectangleF.FromLTRB(Math.Min(X(p0), X(p1 + 40 * Px)), q0y - 0.5f, Math.Max(X(p0), X(p1 + 40 * Px)), T + WallH + 0.5f);
            using (var lb = new LinearGradientBrush(new RectangleF(lrect.X - 0.01f, lrect.Y, lrect.Width + 0.02f, lrect.Height),
                       Color.FromArgb(_left ? 34 : 0, 170, 185, 200), Color.FromArgb(_left ? 0 : 34, 170, 185, 200), 0f))
            {
                var st = g.Save(); g.SetClip(lrect, CombineMode.Intersect);
                g.FillPath(lb, wp);
                g.Restore(st);
            }
            // textura: gra fi a la mida dels píxels de la pantalla
            var tb = Grain();
            tb.ResetTransform(); tb.ScaleTransform(1f / Math.Max(0.01f, Oh.PixelScale), 1f / Math.Max(0.01f, Oh.PixelScale));
            g.FillPath(tb, wp);
            // lluentors: aresta fina a la ratlla inclinada i, més suau, a la de baix
            using (var e1 = new Pen(Color.FromArgb(150, 125, 140, 156), 1.3f * Px)) g.DrawLine(e1, X(p0), q0y + 0.5f * Px, X(p1), T + WallH);
            using (var e2 = new Pen(Color.FromArgb(90, 110, 124, 140), 1f * Px)) g.DrawLine(e2, X(p1), T + WallH - 0.5f * Px, X(pin) - sg * Px, T + WallH - 0.5f * Px);
        }
    }

    /// <summary>
    /// SPEED BRAKE: palanca que llisca per una ranura (RET a dalt, FULL a baix). S'arrossega amb el dit; tocar el pom a
    /// RET l'arma (GND SPLRS ARMED: el pom puja); tocar per sobre / per sota del pom el mou a RET / 1/2 / FULL.
    /// </summary>
    internal sealed class OhSpeedBrake : OhElement, IOhDraggable
    {
        readonly float _cx, _top, _bot, _hw, _y0, _y1, _gw, _gh;
        public float Pos; public bool Armed;
        float _arm; bool _grab, _moved; float _grabDy, _startPos; double _lastSend = double.NegativeInfinity;   // (no 0: el rellotge comença amb el panell i les lectures dels primers 0,6 s es perdien)
        public OhSpeedBrake(string id, float cx, float slotTop, float slotBot, float slotHalfW, float gripY0, float gripY1, float gripW, float gripH)
        {
            Id = id; _cx = cx; _top = slotTop; _bot = slotBot; _hw = slotHalfW; _y0 = gripY0; _y1 = gripY1; _gw = gripW; _gh = gripH;
            Bounds = RectangleF.FromLTRB(cx - gripW / 2 - 2, gripY0 - gripH / 2 - 2, cx + gripW / 2 + 2, Math.Max(slotBot, gripY1 + gripH / 2) + 2);
        }
        // (de costat només 2: si no, en repintar el pom es menjava un tros dels rètols RET / 1/2 / FULL de la dreta)
        public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 2, 12);
        /// <summary>Zona lliscant (Pere): la de sempre, allargada un 15% per sota.</summary>
        RectangleF Zone { get { var b = RectangleF.Inflate(Bounds, 3, 3); return RectangleF.FromLTRB(b.Left, b.Top, b.Right, b.Bottom + b.Height * 0.15f); } }
        public override bool HitTest(PointF p) => Zone.Contains(p);
        public override IEnumerable<RectangleF> HitAreas { get { yield return Zone; } }
        float Y(float p) => _y0 + (_y1 - _y0) * p;
        RectangleF Grip(float p) => new(_cx - _gw / 2, Y(p) - _gh / 2, _gw, _gh);
        public override int State => (int)Math.Round(Pos * 100);
        public override bool Animating => Math.Abs(_arm - (Armed ? 1 : 0)) > 0.001f;
        public override void Tick(float dt) => _arm = Approach(_arm, Armed ? 1 : 0, dt * 8f);
        // tota l'àrea del recorregut és de la palanca: un toc-i-arrossegar a qualsevol lloc d'aquesta àrea no mou el pedestal
        public bool Grabbing => _grab || _hold;
        bool _hold; float _holdY;
        /// <summary>
        /// Posició (0 RET … 1 FULL) i armat llegits del simulador. No es toca mentre l'usuari l'arrossega ni just després
        /// d'enviar-ne una (el simulador encara pot tornar el valor d'abans). Retorna true si ha canviat.
        /// </summary>
        public bool SetFromSim(float pos, bool armed)
        {
            if (_grab || OhThrottle.Now - _lastSend < 0.6) return false;
            pos = Math.Clamp(pos, 0f, 1f);
            if (Math.Abs(pos - Pos) < 0.005f && armed == Armed) return false;
            Pos = pos; Armed = armed;
            return true;
        }
        /// <summary>(només per a renders de prova) no dibuixa l'anell blanc.</summary>
        internal static bool HideRing;

        public override void PressStart(PointF p)
        {
            _grab = RectangleF.Inflate(Grip(Pos), 4, 4).Contains(p);
            _hold = !_grab && Zone.Contains(p); _holdY = p.Y;
            _moved = false; _grabDy = p.Y - Y(Pos); _startPos = Pos;
        }
        public void DragTo(PointF p)
        {
            // (fora del pom però dins l'àrea) no mou res; si el dit es desplaça, ja no compta com a toc
            if (_hold) { if (Math.Abs(p.Y - _holdY) > 3f) _moved = true; return; }
            if (!_grab) return;
            float v = Math.Clamp((p.Y - _grabDy - _y0) / (_y1 - _y0), 0f, 1f);
            // zona morta petita (com el FLAPS, 3 unitats): abans era un 3% del recorregut i els moviments curts no comptaven
            if (!_moved && Math.Abs(v - _startPos) * (_y1 - _y0) < 3f) return;
            _moved = true;
            if (Math.Abs(v - Pos) < 0.002f) return;
            Pos = v;
            if (Pos > 0.01f) Armed = false;
            Changed();
            if (OhThrottle.Now - _lastSend >= 0.05) Send();
        }
        void Send() { _lastSend = OhThrottle.Now; Owner.RaiseCommand(Id, "POS:" + Pos.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); }
        public override void PressEnd()
        {
            _hold = false;
            if (!_grab) return;
            _grab = false;
            if (!_moved) return;
            // palanca contínua: es queda exactament on la deixes (sense enganxar-se a RET / 1/2 / FULL). Només el final de
            // recorregut (l'últim 1%, uns píxels) és RET o FULL de debò: un 0,2% deixava l'ECAM amb SPEED BRK encès
            if (Pos < 0.01f) Pos = 0f; else if (Pos > 0.99f) Pos = 1f;
            Send(); Changed();
        }
        public override void Tap(PointF p)
        {
            if (_moved) { _moved = false; return; }
            if (RectangleF.Inflate(Grip(Pos), 4, 4).Contains(p))
            {
                if (Pos > 0.02f) return;
                Armed = !Armed;
                _lastSend = OhThrottle.Now;
                Owner.RaiseCommand(Id, Armed ? "ARM" : "DISARM");
                Changed();
                return;
            }
            // cada toc mou un 25% (a la ratlla de serigrafia següent: RET, 1/4, 1/2, 3/4, FULL)
            Pos = p.Y < Y(Pos)
                ? Math.Max(0f, MathF.Ceiling(Pos * 4f - 0.01f) / 4f - 0.25f)
                : Math.Min(1f, MathF.Floor(Pos * 4f + 0.01f) / 4f + 0.25f);
            Armed = false;
            Send(); Changed();
        }

        public override void Draw(Graphics g)
        {
            // ranura (com a la captura del Fenix): fosca, amb textura, vores amb relleu i una regata central més fosca per
            // on baixa la tija (sembla que la tija hi entra)
            var slot = new RectangleF(_cx - _hw, _top, _hw * 2, _bot - _top);
            using (var sp = Oh.RoundRect(slot, _hw * 0.8f))
            {
                using (var sb = new LinearGradientBrush(new RectangleF(slot.X - 0.01f, 0, slot.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(10, 11, 12), Color.FromArgb(46, 48, 50), Color.FromArgb(30, 31, 33), Color.FromArgb(46, 48, 50), Color.FromArgb(10, 11, 12) }, Positions = new[] { 0f, 0.22f, 0.5f, 0.78f, 1f } } })
                    g.FillPath(sb, sp);
                // textura: ratlletes horitzontals molt suaus (com el raspallat de la captura)
                using (var tx = new Pen(Color.FromArgb(28, 0, 0, 0), 0.5f))
                    for (float ty = slot.Y + 2f; ty < slot.Bottom - 2f; ty += 1.6f)
                        g.DrawLine(tx, slot.X + _hw * 0.25f, ty, slot.Right - _hw * 0.25f, ty + 0.4f);
                // regata central
                var groove = RectangleF.FromLTRB(_cx - _hw * 0.25f, slot.Y + _hw * 0.5f, _cx + _hw * 0.25f, slot.Bottom - _hw * 0.5f);   // (la mateixa amplada que abans)
                using (var gp0 = Oh.RoundRect(groove, _hw * 0.35f))
                using (var gb0 = new LinearGradientBrush(new RectangleF(groove.X - 0.01f, 0, groove.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(4, 4, 5), Color.FromArgb(4, 4, 5), Color.FromArgb(4, 4, 5) }, Positions = new[] { 0f, 0.5f, 1f } } })
                    g.FillPath(gb0, gp0);   // tan fosca com el forat de la goma
                using (var lip = new Pen(Color.FromArgb(120, Oh.PlateHi), 0.6f)) { var st0 = g.Save(); g.TranslateTransform(0.5f, 0.5f); g.DrawPath(lip, sp); g.Restore(st0); }
                using (var ep = new Pen(Color.FromArgb(220, 8, 10, 12), 0.8f)) g.DrawPath(ep, sp);
            }
            // armat (GND SPLRS ARMED): el pom puja una mica
            float lift = _arm * _gh * 0.1f;
            var grip = Grip(Pos); grip.Offset(0, -lift);
            // coll: exactament com el del FLAPS (fosc, arrodonit), el doble de llarg per sota del pom
            var stem = new RectangleF(_cx - _gw * 0.16f, grip.Y + _gh * 0.6f, _gw * 0.32f, _gh * 0.84f + lift);
            float shw = stem.Width / 2f;
            // on el coll entra a la ranura, la goma s'obre (es deforma) al seu voltant; la deformació va amb el coll
            float entryY = stem.Bottom - shw * 0.7f;
            var lens = new RectangleF(_cx - shw * 1.3f, entryY - shw * 1.5f, shw * 2.6f, shw * 3.0f);
            // (la goma és dins la ranura: la deformació no en surt; i a la regata interior no hi ha goma: allà el cercle es
            //  trenca i es veu el coll que hi baixa)
            var slotPath = Oh.RoundRect(slot, _hw * 0.8f);
            var grooveR = RectangleF.FromLTRB(_cx - _hw * 0.25f, slot.Y, _cx + _hw * 0.25f, slot.Bottom);
            // contorn de la goma oberta, a cada costat de la regata: vora vertical de la goma (a tocar de la regata) → acord
            // arrodonit → arc del cercle → acord → vora vertical. L'acord fa que la goma, rígida, ja s'obri abans d'arribar
            // al cercle (sense cantonada viva)
            float ecx = _cx, ecy = lens.Y + lens.Height / 2f, gwh = _hw * 0.25f, fr = gwh * 2f * 0.45f;
            List<PointF> Side(float a, float b, int sg)
            {
                var pts = new List<PointF>();
                if (gwh >= a * 0.98f) return pts;
                float ti = MathF.Acos(gwh / a);                       // angle on el cercle toca la vora de la regata
                PointF E(float t) => new(ecx + sg * a * MathF.Cos(t), ecy + b * MathF.Sin(t));
                float sp = MathF.Sqrt(a * a * MathF.Sin(ti) * MathF.Sin(ti) + b * b * MathF.Cos(ti) * MathF.Cos(ti));
                float dt = Math.Min(fr / Math.Max(sp, 0.01f), ti * 0.8f);
                void Fillet(PointF p0, PointF c, PointF p1)
                { for (int i = 0; i <= 8; i++) { float u = i / 8f, v = 1 - u; pts.Add(new PointF(v * v * p0.X + 2 * u * v * c.X + u * u * p1.X, v * v * p0.Y + 2 * u * v * c.Y + u * u * p1.Y)); } }
                var cTop = E(-ti); var cBot = E(ti);
                Fillet(new PointF(cTop.X, cTop.Y - fr), cTop, E(-ti + dt));
                for (int i = 1; i < 24; i++) { float t = -ti + dt + (2 * (ti - dt)) * i / 24f; pts.Add(E(t)); }
                Fillet(E(ti - dt), cBot, new PointF(cBot.X, cBot.Y + fr));
                return pts;
            }
            void Run(Pen pen, List<PointF> pts, Func<PointF, bool> keep)
            {
                var run = new List<PointF>();
                foreach (var q in pts) { if (keep(q)) run.Add(q); else { if (run.Count > 1) g.DrawLines(pen, run.ToArray()); run.Clear(); } }
                if (run.Count > 1) g.DrawLines(pen, run.ToArray());
            }
            float la = lens.Width / 2f, lb2 = lens.Height / 2f;
            var sR = Side(la, lb2, 1); var sL = Side(la, lb2, -1);
            var stClip = g.Save();
            g.SetClip(slotPath, CombineMode.Intersect);
            g.SetClip(grooveR, CombineMode.Exclude);
            if (sR.Count > 2)
            {
                var hole = new List<PointF>(sR); var rl = new List<PointF>(sL); rl.Reverse(); hole.AddRange(rl);
                using (var lp = new GraphicsPath())
                {
                    lp.AddPolygon(hole.ToArray());
                    // forat: tot negre, com la regata estreta del mig
                    using (var lb = new SolidBrush(Color.FromArgb(4, 4, 5))) g.FillPath(lb, lp);
                }
                // vora de la goma bombada (clara a dalt, on rep llum)
                using (var rp = new Pen(Color.FromArgb(150, 92, 96, 102), shw * 0.18f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                { Run(rp, sR, q => q.Y <= ecy - lb2 * 0.34f); Run(rp, sL, q => q.Y <= ecy - lb2 * 0.34f); }
                using (var rp2 = new Pen(Color.FromArgb(200, 8, 8, 9), shw * 0.12f) { LineJoin = LineJoin.Round })
                { g.DrawLines(rp2, sR.ToArray()); g.DrawLines(rp2, sL.ToArray()); }
            }
            g.Restore(stClip);
            // coll: a baix no acaba tallat recte, acaba arrodonit (mitja el·lipse amb la proporció del forat de la goma);
            // la part de baix s'enfosqueix dins el forat
            float sry = shw * lb2 / la;
            using (var stp = new GraphicsPath())
            {
                float rr = _gw * 0.14f;
                stp.AddArc(stem.X, stem.Y, rr * 2, rr * 2, 180, 90);
                stp.AddArc(stem.Right - rr * 2, stem.Y, rr * 2, rr * 2, 270, 90);
                stp.AddArc(new RectangleF(stem.X, entryY - sry, stem.Width, sry * 2), 0, 180);   // final arrodonit
                stp.CloseFigure();
                using (var stb = new LinearGradientBrush(new RectangleF(stem.X - 0.01f, 0, stem.Width + 0.02f, 1), Color.FromArgb(10, 10, 12), Color.FromArgb(50, 52, 56), 0f)) g.FillPath(stb, stp);
                var fade = RectangleF.FromLTRB(stem.X - 0.3f, entryY - shw * 0.6f, stem.Right + 0.3f, entryY + sry + 0.3f);
                var stF = g.Save();
                g.SetClip(stp, CombineMode.Intersect);
                // anell blanc: U suau i simètrica envoltant el coll (vores paral·leles). Desarmat queda gairebé dins el forat
                // (posició triada per Pere al lliscador: 0,825 del tram base del pom → fons del forat); armat puja amb el pom
                if (!HideRing)
                {
                    float gb0 = grip.Bottom + lift;
                    float mid = gb0 + 0.825f * (entryY - gb0 + sry) - lift, bh = shw * 0.4f, ud = shw * 0.45f;
                    float t = mid - bh / 2f;
                    using var bp = new GraphicsPath();
                    bp.AddArc(new RectangleF(stem.X, t - ud, stem.Width, ud * 2), 180, -180);        // vora de dalt
                    bp.AddArc(new RectangleF(stem.X, t + bh - ud, stem.Width, ud * 2), 0, 180);      // vora de baix
                    bp.CloseFigure();
                    using var wb = new LinearGradientBrush(new RectangleF(stem.X - 0.01f, 0, stem.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                    {
                        InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(150, 150, 150), Color.FromArgb(250, 250, 248), Color.FromArgb(225, 225, 222), Color.FromArgb(120, 120, 120) },
                            Positions = new[] { 0f, 0.4f, 0.7f, 1f }
                        }
                    };
                    g.FillPath(wb, bp);
                }
                // (dins el forat s'enfosqueix tot: coll i anell)
                using (var fb = new LinearGradientBrush(new RectangleF(fade.X, fade.Y - 0.01f, fade.Width, fade.Height + 0.02f), Color.FromArgb(0, 4, 4, 5), Color.FromArgb(235, 4, 4, 5), 90f))
                    g.FillRectangle(fb, fade);
                g.Restore(stF);
            }
            var stClip2 = g.Save();
            g.SetClip(slotPath, CombineMode.Intersect);
            g.SetClip(grooveR, CombineMode.Exclude);
            using (var lip = new Pen(Color.FromArgb(220, 40, 42, 45), shw * 0.22f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            { Run(lip, sR, q => q.Y >= ecy + lb2 * 0.42f); Run(lip, sL, q => q.Y >= ecy + lb2 * 0.42f); }
            using (var lipHi = new Pen(Color.FromArgb(120, 110, 114, 120), shw * 0.08f) { LineJoin = LineJoin.Round })
            {
                var iR = Side(la - shw * 0.08f, lb2 - shw * 0.08f, 1); var iL = Side(la - shw * 0.08f, lb2 - shw * 0.08f, -1);
                Run(lipHi, iR, q => q.Y >= ecy + lb2 * 0.64f); Run(lipHi, iL, q => q.Y >= ecy + lb2 * 0.64f);
            }
            g.Restore(stClip2);
            slotPath.Dispose();            // pom arrodonit amb relleu: el mirem des de la part de baix de la pantalla; es veu la cara de dalt (clara) i, a
            // sota, la cara frontal del bloc (més fosca)
            float fh = _gh * 0.26f;   // alçada visible de la cara frontal
            float rad = _gw * 0.2f;   // radi de les cantonades
            var topF = RectangleF.FromLTRB(grip.X, grip.Y, grip.Right, grip.Bottom - fh);
            // una mica cònic de dalt a baix (com a la captura): a baix, un 12% més estret
            float tap = _gw * 0.06f;
            GraphicsPath Cone(float y0, float y1)
            {
                float d0 = tap * (y0 - grip.Y) / _gh, d1 = tap * (y1 - grip.Y) / _gh;
                var gpth = new GraphicsPath();
                gpth.AddPolygon(Oh.RoundAll(new[] { new PointF(grip.X + d0, y0), new PointF(grip.Right - d0, y0), new PointF(grip.Right - d1, y1), new PointF(grip.X + d1, y1) }, rad));
                return gpth;
            }
            using (var whole = Cone(grip.Y, grip.Bottom))
            {
                // cara frontal (tot el bloc, la cara de dalt hi va a sobre)
                using (var fb = new LinearGradientBrush(new RectangleF(grip.X, topF.Bottom - rad - 0.01f, grip.Width, fh + rad + 0.02f), Color.FromArgb(28, 30, 36), Color.FromArgb(4, 4, 6), 90f)) g.FillPath(fb, whole);   // (colors del pom del FLAPS)
                using (var fs = new LinearGradientBrush(new RectangleF(grip.X - 0.01f, 0, grip.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(130, 0, 0, 0) }, Positions = new[] { 0f, 0.25f, 0.7f, 1f } } })
                    g.FillPath(fs, whole);
                using (var pe = new Pen(Color.FromArgb(220, 4, 4, 5), 0.7f)) g.DrawPath(pe, whole);
            }
            // cara de dalt
            using (var tp = Cone(topF.Y, topF.Bottom))
            {
                using (var gb = new LinearGradientBrush(new RectangleF(topF.X - 0.01f, 0, topF.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(8, 9, 12), Color.FromArgb(26, 30, 40), Color.FromArgb(40, 46, 60), Color.FromArgb(22, 25, 33), Color.FromArgb(6, 6, 8) },
                        Positions = new[] { 0f, 0.3f, 0.5f, 0.74f, 1f }
                    }
                }) g.FillPath(gb, tp);
                using (var hb = new LinearGradientBrush(new RectangleF(topF.X, topF.Y - 0.01f, topF.Width, topF.Height + 0.02f), Color.FromArgb(60 + (int)(30 * _arm), 120, 140, 170), Color.FromArgb(0, 120, 140, 170), 90f)) g.FillPath(hb, tp);
                using (var pe = new Pen(Color.FromArgb(220, 4, 4, 5), 0.7f)) g.DrawPath(pe, tp);
            }            // aresta entre les dues cares: llum fina
            using (var ep = new Pen(Color.FromArgb(120, 140, 160, 185), 0.5f)) g.DrawLine(ep, grip.X + rad + tap * 0.7f, topF.Bottom, grip.Right - rad - tap * 0.7f, topF.Bottom);
        }
    }
    /// <summary>
    /// FLAPS: palanca dins una guia metàl·lica amb cinc posicions (0, 1, 2, 3, FULL). S'arrossega amb el dit i en deixar-la
    /// s'enganxa a la posició més propera; tocar per sobre / per sota del pom la mou una posició.
    /// </summary>
    internal sealed class OhFlapsLever : OhElement, IOhDraggable
    {
        readonly float[] _det; readonly string[] _lab;
        readonly FlapsArt.Geo _q;   // dibuix nou (A320FlapsArt.cs); _y / _det = alçada del coll dins la hucha
        public int Index; float _y; bool _grab, _moved; float _grabDy;
        public OhFlapsLever(string id, RectangleF gate, float[] detents, string[] labels, float gripW, float gripH)
        {
            Id = id; _lab = labels;
            _q = FlapsArt.Build(gate, detents, gripW, gripH);
            _det = _q.Det;
            _y = _det[0];
            Bounds = FlapsArt.Extent(_q);
        }
        public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 2, 2);
        /// <summary>Zona lliscant (Pere): la meitat d'ampla (centrada) i allargada un 15% per sota.</summary>
        RectangleF Zone { get { var b = RectangleF.Inflate(Bounds, 3, 3); float hw = b.Width * 0.25f, cx = b.X + b.Width / 2; return RectangleF.FromLTRB(cx - hw, b.Top, cx + hw, b.Bottom + b.Height * 0.15f); } }
        public override bool HitTest(PointF p) => Zone.Contains(p);
        public override IEnumerable<RectangleF> HitAreas { get { yield return Zone; } }
        RectangleF Grip(float y) => FlapsArt.PomRect(_q, y);
        /// <summary>El pom a la posició 0 (la més alta).</summary>
        public RectangleF TopGrip => Grip(_det[0]);
        public override int State => Index;
        public override bool Animating => !_grab && Math.Abs(_y - _det[Index]) > 0.05f;
        public override void Tick(float dt) => _y = Approach(_y, _det[Index], dt * 260f);
        // tota l'àrea de la palanca és seva: un toc-i-arrossegar a qualsevol lloc d'aquesta àrea no mou el pedestal
        public bool Grabbing => _grab || _hold;
        bool _hold; float _holdY; double _lastSend = double.NegativeInfinity;   // (no 0: veure OhSpeedBrake)
        public override void PressStart(PointF p)
        {
            _grab = RectangleF.Inflate(Grip(_y), 4, 4).Contains(p);
            _hold = !_grab && Zone.Contains(p); _holdY = p.Y;
            _moved = false; _grabDy = p.Y - _y;
        }
        /// <summary>Posició (0 … 4) llegida del simulador. No es toca mentre l'usuari l'arrossega ni just després
        /// d'enviar-ne una (el simulador encara pot tornar la d'abans). Retorna true si ha canviat.</summary>
        public bool SetFromSim(int i)
        {
            if (_grab || OhThrottle.Now - _lastSend < 0.6) return false;
            i = Math.Clamp(i, 0, _det.Length - 1);
            if (i == Index) return false;
            Index = i;
            return true;
        }
        public void DragTo(PointF p)
        {
            // (fora del pom però dins l'àrea) no mou res; si el dit es desplaça, ja no compta com a toc
            if (_hold) { if (Math.Abs(p.Y - _holdY) > 3f) _moved = true; return; }
            if (!_grab) return;
            float y = Math.Clamp(p.Y - _grabDy, _det[0], _det[^1]);
            if (!_moved && Math.Abs(y - _y) < 3f) return;
            _moved = true;
            if (Math.Abs(y - _y) < 0.2f) return;
            _y = y;
            Changed();
        }
        public override void PressEnd()
        {
            _hold = false;
            if (!_grab) return;
            _grab = false;
            if (!_moved) return;
            int best = 0;
            for (int i = 1; i < _det.Length; i++) if (Math.Abs(_det[i] - _y) < Math.Abs(_det[best] - _y)) best = i;
            SetTo(best);
        }
        void SetTo(int i)
        {
            bool ch = i != Index;
            Index = i;
            if (ch) { _lastSend = OhThrottle.Now; Owner.RaiseCommand(Id, "POS:" + i); }
            Changed();
        }
        public override void Tap(PointF p)
        {
            if (_moved) { _moved = false; return; }
            if (RectangleF.Inflate(Grip(_y), 4, 4).Contains(p)) return;
            int ni = Math.Clamp(Index + (p.Y < _y ? -1 : 1), 0, _det.Length - 1);
            if (ni != Index) SetTo(ni);
        }

        public override void Draw(Graphics g) => FlapsArt.Draw(g, _q, _lab, _y);
    }

    /// <summary>
    /// GRAVITY GEAR EXTN: disc fosc amb la placa vermella i, a sota, la maneta negra en T. Tocar-la la fa girar tres voltes
    /// (PULL &amp; TURN) i, tornant-la a tocar, tres voltes enrere.
    /// </summary>
    internal sealed class OhGravityGear : OhElement, IOhSetIndex
    {
        readonly float _cx, _cy, _r, _k; public bool Extended; float _rot;
        public OhGravityGear(string id, float cx, float cy, float r, float k)
        {
            Id = id; _cx = cx; _cy = cy; _r = r; _k = k;
            Bounds = RectangleF.FromLTRB(cx - r * 1.05f, cy - r * 1.05f, cx + r * 1.05f, 3205 * k);
        }
        public override bool HitTest(PointF p)
        {
            if (CrankMode && _fold > 0.5f) return CrankHit(p);
            float dx = p.X - _cx, dy = p.Y - _cy;
            return dx * dx + dy * dy <= _r * _r * 1.1f || (Math.Abs(dx) < 100 * _k && p.Y > _cy && p.Y < 3200 * _k);
        }
        public override IEnumerable<RectangleF> HitAreas
        {
            get
            {
                if (CrankMode && Deployed)
                {
                    // manovella fora: − (gira enrere) a l'esquerra, + (gira endavant) a la dreta, i el pom (guardar-la)
                    float a = CrankZone, py = _cy - _discDy;
                    yield return new RectangleF(_cx - 2 * a, py - a, 2 * a, 2 * a);
                    yield return new RectangleF(_cx, py - a, 2 * a, 2 * a);
                    var kc = KnobCenter(_crankRot); float kr = KnobR * U;
                    yield return new RectangleF(kc.X - kr, kc.Y - kr, kr * 2, kr * 2);
                    yield break;
                }
                yield return new RectangleF(_cx - _r, _cy - _r, _r * 2, 3200 * _k - (_cy - _r));
            }
        }
        public override int ZoneSign(int index) => CrankMode && Deployed ? (index == 0 ? -1 : index == 1 ? 1 : 0) : 0;
        public override int State => CrankMode ? (Deployed ? 1000 : 0) + (int)Math.Round(Turns * 100) : Extended ? 1 : 0;
        public override bool Animating => CrankMode
            ? Math.Abs(_fold - (Deployed ? 1 : 0)) > 0.001f || Math.Abs(_crankRot - Turns * 360f) > 0.1f || _rpDir != 0
            : Math.Abs(_rot - (Extended ? 1080 : 0)) > 0.1f;
        public override RectangleF DirtyBounds
        {
            get
            {
                if (!CrankMode) return base.DirtyBounds;
                // la manovella escombra un cercle al voltant del disc (fins al pom)
                float R = (KnobY + 88) * U, py = _cy - _discDy;
                return RectangleF.Union(base.DirtyBounds, RectangleF.FromLTRB(_cx - R, py - R, _cx + R, py + R));
            }
        }
        public override void Tick(float dt)
        {
            if (!CrankMode) { _rot = Approach(_rot, Extended ? 1080 : 0, dt * 900f); return; }
            RepeatTick();
            _fold = Approach(_fold, Deployed ? 1 : 0, dt * 2.5f);
            if ((_fold < 0.5f) != _overStowed) { _overStowed = _fold < 0.5f; Owner.RefreshOverlayRegion(); }
            _crankRot = Approach(_crankRot, Turns * 360f, dt * 720f);
        }
        public override void Tap(PointF p)
        {
            if (A320OverheadControl.OvhdSim == 4) return;   // (Pere 2026-12-08: al v2 el GRAVITY GEAR no fa res: sense animació ni ordres)
            if (!CrankMode) { Extended = !Extended; Owner.RaiseCommand(Id, Extended ? "DOWN" : "UP"); Changed(); return; }
            if (!Deployed)
            {
                // (captura 215) en prémer, la maneta es tomba 90° i surt la manovella
                Deployed = true; _local.Restart();
                Owner.RaiseCommand(Id, "HANDLE:1"); Changed();
                return;
            }
            if (_rpSkip) { _rpSkip = false; return; }   // ja ha anat girant mentre es mantenia el dit
            // el pom: només es pot tornar a guardar amb la manovella a un extrem (0 o 3 voltes)
            var kc = KnobCenter(_crankRot); float kr = KnobR * U, kx = p.X - kc.X, ky = p.Y - kc.Y;
            bool atEnd = Turns < 0.001f || Turns > MaxTurns - 0.001f;
            if (kx * kx + ky * ky <= kr * kr * 1.2f && atEnd)
            {
                Deployed = false; _local.Restart();
                Owner.RaiseCommand(Id, "HANDLE:0"); Changed();
                return;
            }
            Step(p.X < _cx ? -1 : 1);
        }

        // ─── Manovella (Pere 2026-12-03, captura 215) ───
        /// <summary>
        /// true: en prémer, la maneta es tomba 90° i surt la manovella negra, que gira al voltant del centre del disc
        /// (3 voltes = tren estès); tornant a prémer el pom amb la manovella a un extrem (0 o 3 voltes) torna a l'aspecte
        /// guardat. false = comportament anterior (un toc fa les 3 voltes de cop).
        /// </summary>
        public bool CrankMode;
        public bool Deployed;
        /// <summary>Voltes de la manovella (0 … 3; en el sentit de les agulles = estendre).</summary>
        public float Turns;
        public const float MaxTurns = 3f;
        const float TurnStep = 0.125f;   // (8 passos per volta)
        /// <summary>Distància del centre del disc al pom i radi del pom, en px de la captura 215 (allà 404 i 60). (Pere
        /// 2026-12-03) res de la manovella pot sortir per sota del marc del pedestal (taparia les tecles del panell
        /// principal): el pom queda just a sobre de la vora de baix. (Abans:
        /// el pom on hi havia el bolet, KnobY 320.)</summary>
        const float KnobY = 226f, KnobR = 52f;
        float _fold, _crankRot;
        bool _overStowed = true;   // (forma de la capa: amb el bolet o sense)
        /// <summary>
        /// Part que surt per sota del marc del pedestal (unitats del panell): amb la maneta guardada, la silueta del bolet
        /// (i la seva ombra); amb la manovella fora, res.
        /// </summary>
        public PointF[][] Overhang()
        {
            if (_fold >= 0.5f) return Array.Empty<PointF[]>();
            float k = _k, cx = 976f, y0 = 3093f, s = 0.564f;
            PointF[] Poly(float dx, float dy) => new (float x, float y)[]
            {
                (42, 0), (185, 0), (185, 45), (227, 104), (227, 114), (190, 142), (160, 151), (67, 151), (40, 142), (0, 114), (0, 104), (42, 45)
            }.Select(q => new PointF((cx + (q.x - 113.5f) * s) * k + dx, (y0 + q.y * s) * k + dy)).ToArray();
            return new[] { Poly(0, 0), Poly(2.5f, 4.5f) };   // (+ l'ombra, desplaçada)
        }
        readonly System.Diagnostics.Stopwatch _local = new();   // (darrer canvi fet a l'app: les lectures endarrerides no el desfan)
        float U => 0.910f * _k;          // 1 px de la captura 215 en unitats del panell
        float CrankZone => 125 * U;      // mig costat de les zones quadrades − / +
        PointF KnobCenter(float rotDeg)
        {
            double a = rotDeg * Math.PI / 180;
            float x = 4 * U, y = KnobY * U, py = _cy - _discDy;
            return new PointF(_cx + (float)(x * Math.Cos(a) - y * Math.Sin(a)), py + (float)(x * Math.Sin(a) + y * Math.Cos(a)));
        }
        bool CrankHit(PointF p)
        {
            float a = CrankZone, py = _cy - _discDy;
            if (Math.Abs(p.X - _cx) <= 2 * a && Math.Abs(p.Y - py) <= a) return true;
            // la manovella girada (cos + braç + pom)
            double r = -_crankRot * Math.PI / 180;
            float dx = p.X - _cx, dy = p.Y - py;
            float lx = (float)(dx * Math.Cos(r) - dy * Math.Sin(r)) / U, ly = (float)(dx * Math.Sin(r) + dy * Math.Cos(r)) / U;
            if (lx >= -120 && lx <= 120 && ly >= -190 && ly <= 158) return true;
            if (lx >= -57 && lx <= 66 && ly >= 150 && ly <= KnobY + KnobR + 4) return true;
            float kx = lx - 4, ky = ly - KnobY;
            return kx * kx + ky * ky <= (KnobR + 6) * (KnobR + 6);
        }
        void Step(int dir)
        {
            float nt = Math.Clamp((float)Math.Round((Turns + dir * TurnStep) / TurnStep) * TurnStep, 0, MaxTurns);
            if (Math.Abs(nt - Turns) < 0.0001f) return;
            Turns = nt; _local.Restart();
            Owner.RaiseCommand(Id, "TURNS:" + Turns.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            Changed();
        }
        // mantenint el dit a − / + més de 0,6 s: passos seguits, 10 per segon (com els poms del FCU)
        static readonly System.Diagnostics.Stopwatch s_rpClock = System.Diagnostics.Stopwatch.StartNew();
        int _rpDir, _rpDone; bool _rpSkip; double _rpStart;
        public override void PressStart(PointF p)
        {
            _rpDir = 0; _rpDone = 0; _rpSkip = false;   // (si no, el comptador de l'última repetició es menjava el toc del pom i no es podia guardar)
            if (!CrankMode || !Deployed || !HitTest(p)) return;
            if (A320OverheadControl.OvhdSim == 4) return;
            var kc = KnobCenter(_crankRot); float kx = p.X - kc.X, ky = p.Y - kc.Y, kr = KnobR * U;
            if (kx * kx + ky * ky <= kr * kr * 1.2f && (Turns < 0.001f || Turns > MaxTurns - 0.001f)) return;   // (el pom guarda)
            _rpDir = p.X < _cx ? -1 : 1; _rpStart = s_rpClock.Elapsed.TotalSeconds; _rpDone = 0; _rpSkip = false;
        }
        public override void PressEnd() { if (_rpDone > 0) _rpSkip = true; _rpDir = 0; }
        void RepeatTick()
        {
            if (_rpDir == 0) return;
            double t = s_rpClock.Elapsed.TotalSeconds - _rpStart - 0.6;
            if (t < 0) return;
            int due = 1 + (int)Math.Floor(t * 10);
            while (_rpDone < due) { _rpDone++; Step(_rpDir); }
        }
        /// <summary>Manovella llegida del simulador (fora o guardada, voltes). true si canvia.</summary>
        public bool SetCrank(bool deployed, float turns)
        {
            if (!CrankMode) { bool ext = turns >= MaxTurns - 0.05f; if (Extended == ext) return false; Extended = ext; return true; }
            if (_local.IsRunning && _local.ElapsedMilliseconds < 800) return false;
            turns = Math.Clamp(turns, 0, MaxTurns);
            if (Deployed == deployed && Math.Abs(Turns - turns) < 0.004f) return false;
            Deployed = deployed; Turns = turns;
            return true;
        }
        /// <summary>Posició llegida del simulador (1 = estesa); true si canvia. (Amb la manovella, mana SetCrank.)</summary>
        public bool SetIndex(int i) { if (CrankMode) return false; bool v = i == 1; if (Extended == v) return false; Extended = v; return true; }
        /// <summary>(Pere 2026-12-03) aspecte de la captura del Fenix: disc metàl·lic, maneta granat, ranura fosca amb la
        /// tira de llautó entre els reposapeus i el pom vermell a baix.</summary>
        public bool FenixLook;
        /// <summary>
        /// (Pere 2026-12-03, captura de detall 227 × 163 px) pom vermell de baix de tot, de cara: tija fosca amb una cara
        /// clara, s'eixampla en diagonal fins a la vora ampla, cara de dalt més clara (violeta), i a baix la part il·luminada
        /// (salmó) amb els caires aixamfranats i la base corba. 1 px de la captura = 0,564 px de referència.
        /// </summary>
        void DrawRedKnob(Graphics g)
        {
            float k = _k, cx = 976f, y0 = 3093f, s = 0.564f;
            PointF P(float px, float py) => new((cx + (px - 113.5f) * s) * k, (y0 + py * s) * k);
            RectangleF RR(float x0, float yA, float x1, float yB) { var a = P(x0, yA); var b = P(x1, yB); return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y); }
            // cos: de la tija s'eixampla fins a la vora i baixa aixamfranat fins a la base corba
            using var body = new GraphicsPath();
            body.AddLine(P(42, 45), P(185, 45));
            body.AddLine(P(185, 45), P(227, 104));
            body.AddLine(P(227, 104), P(227, 114));
            body.AddLine(P(227, 114), P(190, 142));
            body.AddBezier(P(190, 142), P(160, 151), P(67, 151), P(40, 142));
            body.AddLine(P(40, 142), P(0, 114));
            body.AddLine(P(0, 114), P(0, 104));
            body.CloseFigure();
            Oh.SoftShadow(g, body, 1.2f, 2.2f, 3f, 150);
            var bb = RR(0, 45, 227, 151);
            using (var b = new LinearGradientBrush(new RectangleF(bb.X, bb.Y - 0.1f, bb.Width, bb.Height + 0.2f), Color.Black, Color.Black, 90f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(104, 30, 40), Color.FromArgb(150, 56, 68), Color.FromArgb(176, 84, 92), Color.FromArgb(214, 136, 130), Color.FromArgb(196, 112, 110), Color.FromArgb(170, 86, 90) }, Positions = new[] { 0f, 0.42f, 0.56f, 0.66f, 0.88f, 1f } } })
                g.FillPath(b, body);
            // cara de dalt de la vora (violeta clar) amb el cantell de baix més clar
            var face = RR(35, 73, 197, 106);
            using (var fp = Oh.RoundRect(face, face.Height * 0.25f))
            {
                using (var fb = new LinearGradientBrush(new RectangleF(face.X, face.Y - 0.1f, face.Width, face.Height + 0.2f), Color.FromArgb(132, 70, 96), Color.FromArgb(156, 98, 128), 90f)) g.FillPath(fb, fp);
                using var pe = new Pen(Color.FromArgb(150, 176, 160, 210), 0.5f); g.DrawLine(pe, face.X + 2, face.Bottom - 0.3f, face.Right - 2, face.Bottom - 0.3f);
            }
            // reflex de la vora baixa (aixamfranat) i la línia corba de la base
            using (var pe = new Pen(Color.FromArgb(170, 236, 186, 160), 0.55f))
            {
                g.DrawLine(pe, P(2, 116), P(42, 143));
                g.DrawLine(pe, P(225, 116), P(188, 143));
                using var arc = new GraphicsPath(); arc.AddBezier(P(48, 140), P(80, 134), P(150, 134), P(182, 140)); g.DrawPath(pe, arc);
            }
            using (var pe = new Pen(Color.FromArgb(170, 40, 8, 14), 0.5f)) g.DrawPath(pe, body);
            // tija (sota el llautó) amb la seva cara clara
            var stem = RR(42, 0, 185, 46);
            using (var sb = new LinearGradientBrush(new RectangleF(stem.X - 0.1f, stem.Y, stem.Width + 0.2f, stem.Height), Color.FromArgb(92, 26, 36), Color.FromArgb(120, 36, 46), 0f)) g.FillRectangle(sb, stem);
            var sf = RR(63, 0, 162, 38);
            using (var sp = Oh.RoundRect(sf, 1.2f))
            using (var sb = new SolidBrush(Color.FromArgb(120, 150, 110, 140))) g.FillPath(sb, sp);
        }
        float _discDy;
        /// <summary>Quant més amunt que el centre de la maneta és el centre del disc (el gir es fa al centre del disc).</summary>
        public float DiscDy { get => _discDy; set { _discDy = value; Bounds = RectangleF.FromLTRB(_cx - _r * 1.05f, _cy - value - _r * 1.05f, _cx + _r * 1.05f, 3205 * _k); } }
        void DrawFenix(Graphics g)
        {
            float k = _k, dcy = _cy - _discDy;
            var o = new RectangleF(_cx - _r, dcy - _r, _r * 2, _r * 2);
            // disc metàl·lic gris blavós, pla (el forat fosc del voltant el dibuixa la serigrafia)
            using (var db = new LinearGradientBrush(o, Color.FromArgb(150, 166, 188), Color.FromArgb(92, 106, 126), 60f)) g.FillEllipse(db, o);
            using (var pe = new Pen(Color.FromArgb(160, 210, 220, 232), 0.6f)) g.DrawArc(pe, RectangleF.Inflate(o, -0.5f, -0.5f), 200, 120);
            using (var pe = new Pen(Color.FromArgb(160, 20, 24, 32), 0.5f)) g.DrawEllipse(pe, o);
            // ranura fosca cap avall i la tira de llautó entre els reposapeus
            var slot = RectangleF.FromLTRB(_cx - 47 * k, dcy, _cx + 47 * k, 3093 * k);
            using (var sb = new LinearGradientBrush(new RectangleF(slot.X - 0.1f, slot.Y, slot.Width + 0.2f, slot.Height), Color.FromArgb(8, 10, 14), Color.FromArgb(30, 34, 42), 0f)) g.FillRectangle(sb, slot);
            var brass = RectangleF.FromLTRB(882 * k, 3059 * k, 1074 * k, 3093 * k);
            using (var bb = new LinearGradientBrush(brass, Color.FromArgb(150, 132, 84), Color.FromArgb(92, 80, 50), 90f)) g.FillRectangle(bb, brass);
            using (var bb = new SolidBrush(Color.FromArgb(14, 16, 20))) g.FillRectangle(bb, RectangleF.FromLTRB(882 * k, 3020 * k, 1074 * k, 3059 * k));
            if (CrankMode)
            {
                // (captura 215) primera meitat: la maneta es tomba (s'aprima); segona: surt la manovella
                if (_fold < 0.5f) { DrawRedKnob(g); DrawPlate(g, dcy, 0, 1 - 2 * _fold); }
                else
                {
                    // (res de la manovella per sota del marc del pedestal: allà hi ha el panell principal)
                    var cs = g.Save();
                    g.IntersectClip(RectangleF.FromLTRB(-100000, -100000, 100000, 3100 * k + 14));
                    DrawCrank(g, dcy, 2 * _fold - 1);
                    g.Restore(cs);
                }
                return;
            }
            DrawRedKnob(g);
            DrawPlate(g, dcy, _rot, 1);
        }
        /// <summary>Manovella negra de la captura 215 vista des de dalt: cos ample amb el requadre del centre (on gira),
        /// braç cap avall i pom vermell rodó; sy = 0 … 1 mentre surt (es tomba 90°).</summary>
        void DrawCrank(Graphics g, float py, float sy)
        {
            if (sy < 0.02f) return;
            float u = U;
            using var m = new Matrix();
            m.Translate(_cx, py); m.Rotate(_crankRot); m.Scale(1, sy);
            GraphicsPath Loc(Action<GraphicsPath> add) { var gp = new GraphicsPath(); add(gp); gp.Transform(m); return gp; }
            RectangleF L(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * u, y0 * u, x1 * u, y1 * u);
            // silueta: cos ample + braç (una sola peça)
            using var shape = Loc(gp =>
            {
                gp.FillMode = FillMode.Winding;
                using (var a = Oh.RoundRect(L(-117, -186, 117, 156), 12 * u)) gp.AddPath(a, false);
                using (var b = Oh.RoundRect(L(-53, 140, 62, KnobY + KnobR + 2), 14 * u)) gp.AddPath(b, false);
            });
            Oh.SoftShadow(g, shape, 2.2f, 4.5f, 5f, 175);
            var bb = shape.GetBounds();
            using (var b = new LinearGradientBrush(RectangleF.Inflate(bb, 1, 1), Color.FromArgb(40, 45, 56), Color.FromArgb(12, 13, 19), 65f)) g.FillPath(b, shape);
            // cap de dalt arrodonit (més clar a la captura) i cantell esquerre del braç
            using (var top = Loc(gp => { using var a = Oh.RoundRect(L(-117, -186, 117, -168), 9 * u); gp.AddPath(a, false); }))
            using (var tb = new SolidBrush(Color.FromArgb(45, 120, 134, 156))) g.FillPath(tb, top);
            using (var pe = new Pen(Color.FromArgb(150, 78, 86, 102), 0.6f)) g.DrawPath(pe, shape);
            using (var edge = Loc(gp => gp.AddLine(-51 * u, 160 * u, -51 * u, (KnobY + KnobR) * u)))
            using (var pe = new Pen(Color.FromArgb(90, 120, 132, 150), 0.7f)) g.DrawPath(pe, edge);
            // requadre del centre (eix de gir): ranura fosca amb el cantell clar
            using (var box = Loc(gp => gp.AddRectangle(L(-55, -89, 55, 89))))
            {
                using (var pe = new Pen(Color.FromArgb(230, 3, 4, 7), 1.1f)) g.DrawPath(pe, box);
            }
            using (var box2 = Loc(gp => gp.AddRectangle(L(-52, -86, 52, 86))))
            using (var pe = new Pen(Color.FromArgb(110, 70, 78, 94), 0.5f)) g.DrawPath(pe, box2);
            // pom vermell rodó, de dalt (concèntric): vora fosca, cara bombada i reflex a dalt a l'esquerra
            var kps = new[] { new PointF(4 * u, KnobY * u) }; m.TransformPoints(kps);
            var kc = kps[0];
            float kr = KnobR * u * (0.35f + 0.65f * sy);
            var ko = new RectangleF(kc.X - kr, kc.Y - kr, kr * 2, kr * 2);
            using (var kp = new GraphicsPath()) { kp.AddEllipse(ko); Oh.SoftShadow(g, kp, 1.6f, 3f, 3.5f, 160); }
            using (var rb = new SolidBrush(Color.FromArgb(98, 30, 46))) g.FillEllipse(rb, ko);
            var face = RectangleF.Inflate(ko, -kr * 0.1f, -kr * 0.1f);
            using (var fp = new GraphicsPath())
            {
                fp.AddEllipse(face);
                using var pb = new PathGradientBrush(fp) { CenterColor = Color.FromArgb(198, 98, 118), SurroundColors = new[] { Color.FromArgb(146, 58, 80) }, CenterPoint = new PointF(kc.X - kr * 0.15f, kc.Y - kr * 0.2f) };
                g.FillPath(pb, fp);
            }
            using (var pe = new Pen(Color.FromArgb(200, 236, 178, 200), Math.Max(0.6f, kr * 0.07f))) g.DrawArc(pe, RectangleF.Inflate(ko, -kr * 0.06f, -kr * 0.06f), 200, 110);
            using (var pe = new Pen(Color.FromArgb(160, 60, 14, 26), 0.6f)) g.DrawEllipse(pe, ko);
            // (captura) cara de dalt plana: un cercle concèntric una mica més fosc a baix a la dreta
            var inner = RectangleF.Inflate(ko, -kr * 0.3f, -kr * 0.3f);
            using (var pe = new Pen(Color.FromArgb(120, 110, 40, 60), Math.Max(0.5f, kr * 0.04f))) g.DrawArc(pe, inner, 330, 180);
            using (var pe = new Pen(Color.FromArgb(90, 236, 190, 210), Math.Max(0.4f, kr * 0.03f))) g.DrawArc(pe, inner, 150, 180);
        }
        /// <summary>Maneta granat amb el marc fosc (gira amb el disc, al voltant del centre del disc); sy &lt; 1 mentre es tomba.</summary>
        void DrawPlate(Graphics g, float dcy, float rot, float sy)
        {
            float k = _k;
            if (sy < 0.02f) return;
            var st = g.Save();
            g.TranslateTransform(_cx, dcy);
            g.RotateTransform(rot);
            g.TranslateTransform(0, _discDy);
            if (sy < 1) g.ScaleTransform(1, sy);
            var frame = RectangleF.FromLTRB(-49 * k, -82 * k, 49 * k, 137 * k);
            using (var fp = Oh.RoundRect(frame, 4 * k))
            {
                Oh.SoftShadow(g, fp, 1.5f, 2.5f, 3f, 150);
                using (var fb = new SolidBrush(Color.FromArgb(24, 26, 32))) g.FillPath(fb, fp);
            }
            var plate = RectangleF.Inflate(frame, -6 * k, -6 * k);
            using (var pp = Oh.RoundRect(plate, 3 * k))
            {
                using (var b = new LinearGradientBrush(plate, Color.FromArgb(132, 36, 44), Color.FromArgb(96, 22, 30), 90f)) g.FillPath(b, pp);
                using var pe = new Pen(Color.FromArgb(160, 200, 150, 156), 0.5f); g.DrawPath(pe, pp);
            }
            // (captura) lletres gruixudes que omplen l'amplada de la placa
            var tc = Color.FromArgb(226, 206, 212);
            Oh.Text(g, "GRAVITY", 0, -49 * k, 10f, tc, true);
            Oh.Text(g, "GEAR", 0, -16 * k, 14.5f, tc, true);
            Oh.Text(g, "EXTN", 0, 9 * k, 14.5f, tc, true);
            Oh.Text(g, "PULL", 0, 71 * k, 10.5f, tc, true);
            Oh.Text(g, "&", 0, 86 * k, 10.5f, tc, true);
            Oh.Text(g, "TURN", 0, 103 * k, 10.5f, tc, true);
            g.Restore(st);
        }
        public override void Draw(Graphics g)
        {
            if (FenixLook) { DrawFenix(g); return; }
            float k = _k;
            // disc fosc amb vora grisa
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            using (var rb = new LinearGradientBrush(RectangleF.Inflate(o, 4 * k, 4 * k), Color.FromArgb(200, 206, 212), Color.FromArgb(90, 98, 106), 60f)) g.FillEllipse(rb, RectangleF.Inflate(o, 4 * k, 4 * k));
            using (var db = new LinearGradientBrush(o, Color.FromArgb(48, 50, 54), Color.FromArgb(10, 10, 12), 70f)) g.FillEllipse(db, o);
            // maneta en T (fixa) sota el disc
            void Dark(RectangleF r, float rad)
            {
                using var p = Oh.RoundRect(r, rad);
                Oh.SoftShadow(g, p, 2f, 3f, 4f, 140);
                using var b = new LinearGradientBrush(new RectangleF(r.X - 0.01f, r.Y, r.Width + 0.02f, r.Height), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(8, 8, 9), Color.FromArgb(46, 48, 52), Color.FromArgb(70, 73, 78), Color.FromArgb(18, 19, 21), Color.FromArgb(4, 4, 5) },
                        Positions = new[] { 0f, 0.3f, 0.42f, 0.75f, 1f }
                    }
                };
                g.FillPath(b, p);
            }
            Dark(RectangleF.FromLTRB(938 * k, 2985 * k, 1012 * k, 3118 * k), 6 * k);
            Dark(RectangleF.FromLTRB(880 * k, 3006 * k, 1072 * k, 3074 * k), 10 * k);
            // pom de bolet a baix de tot
            var mush = RectangleF.FromLTRB(904 * k, 3112 * k, 1050 * k, 3200 * k);
            using (var mp = new GraphicsPath())
            {
                mp.AddPolygon(new[] { new PointF(950 * k, 3112 * k), new PointF(1002 * k, 3112 * k), new PointF(1050 * k, 3168 * k), new PointF(1040 * k, 3200 * k), new PointF(914 * k, 3200 * k), new PointF(904 * k, 3168 * k) });
                Oh.SoftShadow(g, mp, 2f, 3f, 4f, 140);
                using var mb = new LinearGradientBrush(new RectangleF(mush.X - 0.01f, mush.Y, mush.Width + 0.02f, mush.Height), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(10, 10, 12), Color.FromArgb(60, 62, 66), Color.FromArgb(150, 154, 158), Color.FromArgb(40, 42, 46), Color.FromArgb(6, 6, 7) },
                        Positions = new[] { 0f, 0.3f, 0.48f, 0.72f, 1f }
                    }
                };
                g.FillPath(mb, mp);
            }
            // placa vermella (gira amb la maneta)
            var st = g.Save();
            g.TranslateTransform(_cx, _cy);
            g.RotateTransform(_rot);
            var plate = RectangleF.FromLTRB(-38 * k, -66 * k, 38 * k, 114 * k);
            using (var pp = Oh.RoundRect(plate, 6 * k))
            {
                Oh.SoftShadow(g, pp, 1.5f, 2.5f, 3f, 150);
                using (var b = new LinearGradientBrush(plate, Color.FromArgb(244, 104, 74), Color.FromArgb(214, 70, 46), 90f)) g.FillPath(b, pp);
                using var pe = new Pen(Color.White, 1.2f); g.DrawPath(pe, pp);
            }
            Oh.Text(g, "GRAVITY", 0, -46 * k, 8.2f, Color.White, false);
            Oh.Text(g, "GEAR", 0, -17 * k, 12f, Color.White, false);
            Oh.Text(g, "EXTN", 0, 9 * k, 12f, Color.White, false);
            Oh.Text(g, "PULL", 0, 71 * k, 8.2f, Color.White, false);
            Oh.Text(g, "&", 0, 88 * k, 8.2f, Color.White, false);
            Oh.Text(g, "TURN", 0, 104 * k, 8.2f, Color.White, false);
            g.Restore(st);
        }
    }
}
