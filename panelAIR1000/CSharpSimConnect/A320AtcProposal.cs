// (proposta a la URL, Pere 2026-12-03) panell ATC / TCAS refet a partir de la captura del Pere (1148 × 439 px): la
// distribució i les peces de la captura (tres rotatius de barra a l'esquerra, teclat rodó negre, llum ATC FAIL, pantalla de
// cristall líquid amb marc de metall i quatre cargols, IDENT amb anella, dos rotatius punxeguts del TCAS) sobre la planxa,
// la serigrafia i els DZUS de l'app. Rotatius vistos des de dalt i concèntrics (Pere).
// Posicions mesurades a la captura i passades a unitats de referència del pedestal (escala igual en x i y):
// x = 1662,5 + (px − 574)·0,458, y = 1806 + (py − 219,5)·0,53 (les mides de les peces, amb 0,458) (× 0,625 per passar a unitats lògiques).
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    internal static PointF AtcP(float px, float py) => new((1662.5f + (px - 574f) * 0.458f) * PedK, (1806f + (py - 219.5f) * 0.53f) * PedK);   // (en vertical, una mica més separat: la planxa de l'app és més alta que la captura)
    const float AtcL = 0.458f * PedK;   // px de la captura → unitats lògiques

    // angles dels rotatius: la punta de dins de cada ratlleta de la serigrafia (DrawAtcSilk) vista des del centre del pom
    static readonly float[] AtcModeA = { -20, 0, 27.6f }, AtcSysA = { -17.5f, 25 }, AtcAltA = { -14.6f, 22.8f },
        TcasTrafA = { -39, -14, 11.4f, 35.6f }, TcasModeA = { -22.5f, -2.6f, 19.6f };

    internal static void DrawAtcProposal(Graphics g)
    {
        const float k = PedK;
        var dz = new[] { 1735 * k, 1880 * k };
        new OhPanel(RectangleF.FromLTRB(SideR0 * k, 1682 * k, SideR1 * k, 1930 * k), dz, dz, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>()).Draw(g);
        DrawAtcSilk(g);
        AtcLamp(g, AtcP(441, 39), 22.5f * AtcL, false);   // (llum ATC FAIL de la captura, no el LED de l'app)
        // rotatius de barra (MODE a AUTO, SYS a 1, ALT RPTG a ON) i els del TCAS (ABV, TA/RA)
        AtcBarKnob(g, AtcP(179, 92), 41 * AtcL, 0);
        AtcBarKnob(g, AtcP(181, 219), 41 * AtcL, AtcSysA[0]);
        AtcBarKnob(g, AtcP(181, 348), 41 * AtcL, AtcAltA[1]);
        AtcPointerKnob(g, AtcP(731, 372), 33 * AtcL, TcasTrafA[2]);
        AtcPointerKnob(g, AtcP(957, 380), 33 * AtcL, TcasModeA[2]);
        // teclat: tecles rodones negres de l'app
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "0", "CLR" };
        float[] kx = { 325, 443, 562 }, ky = { 126, 243, 360 };
        for (int i = 0; i < 9; i++) { var p = AtcP(kx[i % 3], ky[i / 3]); new OhRoundKey("", p.X, p.Y, 40 * AtcL, keys[i]).Draw(g); }
        // IDENT: anella de metall i polsador negre enfonsat
        AtcIdent(g, AtcP(761, 230), 31 * AtcL);
        // pantalla del codi
        AtcDisplay(g, "2000");
    }

    /// <summary>Serigrafia: rètols, ratlletes de les posicions dels rotatius, rètols verticals ATC i TCAS i el llum ATC FAIL.</summary>
    internal static void DrawAtcSilk(Graphics g)
    {
        void T(string t, float px, float py, float size = 9f) { var p = AtcP(px, py); Oh.Text(g, t, p.X, p.Y, size, Oh.Silk); }
        using var pe = new Pen(Oh.Silk, 1.0f) { LineJoin = LineJoin.Round };
        void Lead(params float[] xy) { var pts = new PointF[xy.Length / 2]; for (int i = 0; i < pts.Length; i++) pts[i] = AtcP(xy[i * 2], xy[i * 2 + 1]); g.DrawLines(pe, pts); }
        // ATC: MODE, SYS i ALT RPTG
        T("STBY", 100, 41); T("AUTO", 180, 22); T("ON", 251, 41);
        Lead(139, 41, 152, 41, 163, 54); Lead(180, 33, 180, 48); Lead(226, 41, 212, 41, 202, 54);
        T("1", 132, 165); T("2", 236, 165);
        Lead(142, 163, 155, 163, 166, 178); Lead(226, 163, 214, 163, 203, 178);
        T("OFF", 117, 290); T("ON", 246, 290); T("ALT RPTG", 186, 415);
        Lead(145, 290, 158, 290, 168, 305); Lead(225, 290, 213, 290, 202, 305);
        // rètols verticals a les vores
        { var p = AtcP(35, 220); new OhVText("ATC", p.X, p.Y, 9f).Draw(g); }
        { var p = AtcP(1125, 210); new OhVText("TCAS", p.X, p.Y, 9f).Draw(g); }
        // llum ATC FAIL
        T("ATC", 378, 40); T("FAIL", 507, 40);
        T("IDENT", 839, 230);
        // TCAS: trànsit (THRT, ALL, ABV, BLW) i mode (STBY, TA, TA/RA)
        T("THRT", 628, 325); T("ALL", 689, 292); T("ABV", 769, 292); T("BLW", 807, 325);
        Lead(668, 326, 685, 326, 703, 342); Lead(710, 305, 719, 330); Lead(747, 303, 741, 329); Lead(780, 326, 760, 337);   // (Pere: ABV completa, fins sota el pom)
        T("STBY", 890, 291); T("TA", 953, 287); T("TA/RA", 1025, 291);
        Lead(906, 309, 920, 309, 934, 332); Lead(954, 304, 954, 322); Lead(1001, 309, 988, 309, 978, 329);   // (Pere: completa, fins sota el pom)
    }

    /// <summary>
    /// Rotatiu de barra (captura: MODE, SYS, ALT RPTG) vist des de dalt i concèntric: disc de metall clar i, a sobre, una
    /// barra més clara que el travessa de banda a banda en la direcció triada (aDeg, des de dalt en sentit horari), amb una
    /// ratlla fosca a la punta que assenyala la posició.
    /// </summary>
    internal static void AtcBarKnob(Graphics g, PointF c, float r, float aDeg)
    {
        var o = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        using (var sb = new SolidBrush(Color.FromArgb(110, 8, 12, 18))) g.FillEllipse(sb, o.X + 0.8f, o.Y + 1.5f, o.Width, o.Height);
        using (var db = new LinearGradientBrush(o, Color.FromArgb(196, 202, 210), Color.FromArgb(104, 112, 124), 55f)) g.FillEllipse(db, o);
        using (var pe = new Pen(Color.FromArgb(150, 40, 46, 54), 0.45f)) g.DrawEllipse(pe, o);
        var st = g.Save();
        using (var clip = new GraphicsPath()) { clip.AddEllipse(o); g.SetClip(clip, CombineMode.Intersect); }
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(aDeg);
        float bw = r * 0.52f;
        var bar = new RectangleF(-bw / 2, -r - 1, bw, r * 2 + 2);
        // ombra de la barra (puja per sobre del disc) i la cara de dalt, clara amb el costat de la llum més blanc
        using (var sh = new SolidBrush(Color.FromArgb(90, 20, 26, 34))) g.FillRectangle(sh, bar.X + 0.7f, bar.Y, bar.Width, bar.Height);
        using (var bb = new LinearGradientBrush(new RectangleF(bar.X - 0.1f, bar.Y, bar.Width + 0.2f, bar.Height), Color.FromArgb(246, 248, 250), Color.FromArgb(176, 184, 194), 0f)) g.FillRectangle(bb, bar);
        using (var pe = new Pen(Color.FromArgb(120, 70, 78, 88), 0.35f)) { g.DrawLine(pe, bar.Left, bar.Top, bar.Left, bar.Bottom); g.DrawLine(pe, bar.Right, bar.Top, bar.Right, bar.Bottom); }
        // índex a la punta
        using (var ip = new Pen(Color.FromArgb(200, 40, 44, 50), r * 0.09f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(ip, 0, -r * 0.92f, 0, -r * 0.55f);
        g.Restore(st);
    }

    /// <summary>
    /// Rotatiu punxegut del TCAS vist des de dalt: cos rectangular de metall clar acabat en punta cap a la posició triada,
    /// amb l'aresta del mig; cada meitat amb la seva llum (la llum ve de dalt a l'esquerra). r = mitja amplada del cos.
    /// </summary>
    internal static void AtcPointerKnob(Graphics g, PointF c, float r, float aDeg)
    {
        // (Pere 2026-12-03, refet de zero mirant la captura de prop) vist des de dalt: punta de dues cares que es troben a
        // l'aresta del mig, costats rectes i el darrere en arc concèntric amb l'eix; teulada molt suau a banda i banda de
        // l'aresta. Metall gris blavós mat; cada cara amb la seva llum (ve de dalt a l'esquerra, fixa encara que giri).
        float w = r, tip = -1.6f * w, sh = -0.45f * w, R = 1.45f * w, yb = MathF.Sqrt(R * R - w * w);
        PointF[] Arc(float x0, float x1)
        {
            var l = new List<PointF>();
            float a0 = MathF.Atan2(x0 == 0 ? R : yb, x0), a1 = MathF.Atan2(x1 == 0 ? R : yb, x1);
            for (int i = 0; i <= 12; i++) { float t = a0 + (a1 - a0) * i / 12f; l.Add(new PointF(R * MathF.Cos(t), R * MathF.Sin(t))); }
            return l.ToArray();
        }
        var bodyL = new List<PointF> { new(-w, sh), new(0, sh) }; bodyL.AddRange(Arc(0, -w));
        var bodyR = new List<PointF> { new(0, sh), new(w, sh) }; bodyR.AddRange(Arc(w, 0));
        var tipL = new[] { new PointF(0, tip), new PointF(-w, sh), new PointF(0, sh) };
        var tipR = new[] { new PointF(0, tip), new PointF(0, sh), new PointF(w, sh) };
        var outline = new List<PointF> { new(0, tip), new(w, sh) }; outline.AddRange(Arc(w, -w)); outline.Add(new PointF(-w, sh));

        double a = aDeg * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
        // llum del món: de dalt a l'esquerra i força alta
        double Lx = -0.5, Ly = -0.6, Lz = 0.62, Ln = Math.Sqrt(Lx * Lx + Ly * Ly + Lz * Lz); Lx /= Ln; Ly /= Ln; Lz /= Ln;
        Color Shade(double nx, double ny, double nz)
        {
            double wx = nx * ca - ny * sa, wy = nx * sa + ny * ca, n = Math.Sqrt(wx * wx + wy * wy + nz * nz);
            double d = Math.Max(0, (wx * Lx + wy * Ly + nz * Lz) / n), bri = 0.42 + 0.58 * d;
            int v = (int)Math.Clamp(62 + 150 * bri, 0, 255);   // (gris blavós de la captura)
            return Color.FromArgb(v, Math.Min(255, v + 9), Math.Min(255, v + 22));
        }
        var st = g.Save();
        g.TranslateTransform(c.X, c.Y);
        // ombra (desplaçada en el món, no amb el pom)
        { var s2 = g.Save(); g.TranslateTransform(0.8f, 1.7f); g.RotateTransform(aDeg); using var sp = new GraphicsPath(); sp.AddPolygon(outline.ToArray()); using var sb = new SolidBrush(Color.FromArgb(105, 8, 12, 18)); g.FillPath(sb, sp); g.Restore(s2); }
        g.RotateTransform(aDeg);
        const double s = 0.28, tSl = 0.85;   // pendent de la teulada i de les cares de la punta
        using (var b = new SolidBrush(Shade(-s, 0, 1))) g.FillPolygon(b, bodyL.ToArray());
        using (var b = new SolidBrush(Shade(s, 0, 1))) g.FillPolygon(b, bodyR.ToArray());
        using (var b = new SolidBrush(Shade(-s, -tSl, 1))) g.FillPolygon(b, tipL);
        using (var b = new SolidBrush(Shade(s, -tSl, 1))) g.FillPolygon(b, tipR);
        // aresta del mig (clara) i línia on la punta es troba amb el cos (fina i fosca)
        using (var rp = new Pen(Color.FromArgb(200, 236, 242, 250), Math.Max(0.35f, w * 0.055f))) g.DrawLine(rp, 0, tip + w * 0.06f, 0, R - w * 0.08f);
        using (var lp = new Pen(Color.FromArgb(70, 30, 36, 44), Math.Max(0.25f, w * 0.03f))) g.DrawLine(lp, -w, sh, w, sh);
        // vores: arrodonides (fil de llum a la cara que mira la llum, fosc a l'altra) i contorn
        using (var gp = new GraphicsPath())
        {
            gp.AddPolygon(outline.ToArray());
            using var op = new Pen(Color.FromArgb(185, 34, 40, 48), 0.45f) { LineJoin = LineJoin.Round };
            g.DrawPath(op, gp);
        }
        g.Restore(st);
    }

    /// <summary>
    /// Llum ATC FAIL com a la captura: lent rodona mat, sense marc, de color gris rosat quan és apagada (mesurat: 168,151,148,
    /// una mica més fosca a baix); encesa, ambre.
    /// </summary>
    internal static void AtcLamp(Graphics g, PointF c, float r, bool lit)
    {
        var o = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        // vora fina on la lent entra a la planxa
        using (var sb = new SolidBrush(Color.FromArgb(90, 20, 24, 30))) g.FillEllipse(sb, RectangleF.Inflate(o, 0.35f, 0.35f));
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(o);
            using var pb = new PathGradientBrush(gp)
            {
                CenterPoint = new PointF(c.X - r * 0.15f, c.Y - r * 0.2f),
                CenterColor = lit ? Color.FromArgb(255, 214, 120) : Color.FromArgb(174, 157, 154),
                SurroundColors = new[] { lit ? Color.FromArgb(236, 150, 40) : Color.FromArgb(156, 142, 136) },
                FocusScales = new PointF(0.5f, 0.5f)
            };
            g.FillPath(pb, gp);
        }
    }

    /// <summary>IDENT: anella de metall clar i polsador negre enfonsat a dins (r = radi exterior de l'anella).</summary>
    internal static void AtcIdent(Graphics g, PointF c, float r)
    {
        var o = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        using (var rb = new LinearGradientBrush(o, Color.FromArgb(232, 236, 240), Color.FromArgb(120, 128, 138), 55f)) g.FillEllipse(rb, o);
        using (var pe = new Pen(Color.FromArgb(150, 40, 46, 54), 0.4f)) g.DrawEllipse(pe, o);
        float ri = r * 0.62f;
        var i = new RectangleF(c.X - ri, c.Y - ri, ri * 2, ri * 2);
        using (var ib = new LinearGradientBrush(i, Color.FromArgb(14, 16, 18), Color.FromArgb(52, 56, 60), 60f)) g.FillEllipse(ib, i);
        using (var pe = new Pen(Color.FromArgb(220, 6, 7, 8), 0.5f)) g.DrawEllipse(pe, i);
    }

    /// <summary>Pantalla del codi: marc de metall clar amb quatre cargols i vidre fosc amb xifres de 7 segments grises.</summary>
    internal static void AtcDisplay(Graphics g, string code)
    {
        var a = AtcP(612, 32); var b = AtcP(1031, 183);
        var bez = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
        using (var bp = Oh.RoundRect(bez, 2.4f))
        {
            Oh.SoftShadow(g, bp, 0.8f, 1.4f, 1.8f, 110);
            using (var fb = new LinearGradientBrush(bez, Color.FromArgb(208, 214, 222), Color.FromArgb(124, 132, 144), 75f)) g.FillPath(fb, bp);
            using var pe = new Pen(Color.FromArgb(150, 44, 50, 58), 0.45f); g.DrawPath(pe, bp);
        }
        foreach (var (px, py) in new[] { (628f, 46f), (1015f, 46f), (628f, 169f), (1015f, 169f) })
        { var p = AtcP(px, py); new OhScrew(PedScrewKind.Plus, p.X, p.Y, 4.2f).Draw(g); }
        var s0 = AtcP(661, 58); var s1 = AtcP(978, 152);
        var scr = RectangleF.FromLTRB(s0.X, s0.Y, s1.X, s1.Y);
        // (Pere) embut: el forat del marc baixa fins al vidre amb quatre parets inclinades; dalt i esquerra a l'ombra, baix i
        // dreta il·luminades (la llum ve de dalt a l'esquerra). Vora de dalt del forat amb un fil de llum.
        {
            float d = 14 * AtcL;   // (Pere: més destacat)
            var h = RectangleF.Inflate(scr, d, d);
            void Wall(Color c0, Color c1, params PointF[] p)
            {
                using var gp = new GraphicsPath(); gp.AddPolygon(p);
                var bb = gp.GetBounds();
                using var br = new LinearGradientBrush(RectangleF.Inflate(bb, 0.1f, 0.1f), c0, c1, p[0].Y == p[1].Y ? 90f : 0f);
                g.FillPath(br, gp);
            }
            PointF P(float x, float y) => new(x, y);
            Wall(Color.FromArgb(70, 76, 86), Color.FromArgb(14, 16, 20), P(h.Left, h.Top), P(h.Right, h.Top), P(scr.Right, scr.Top), P(scr.Left, scr.Top));        // dalt
            Wall(Color.FromArgb(84, 90, 100), Color.FromArgb(20, 22, 26), P(h.Left, h.Top), P(scr.Left, scr.Top), P(scr.Left, scr.Bottom), P(h.Left, h.Bottom));      // esquerra
            Wall(Color.FromArgb(176, 182, 190), Color.FromArgb(250, 251, 253), P(scr.Left, scr.Bottom), P(scr.Right, scr.Bottom), P(h.Right, h.Bottom), P(h.Left, h.Bottom)); // baix
            Wall(Color.FromArgb(164, 170, 180), Color.FromArgb(240, 243, 247), P(scr.Right, scr.Top), P(h.Right, h.Top), P(h.Right, h.Bottom), P(scr.Right, scr.Bottom)); // dreta
            using (var hp = Oh.RoundRect(h, 1.4f))
            {
                // llavi arrodonit a la vora del forat (clar) i ratlla fosca on les parets toquen el vidre
                using (var pe = new Pen(Color.FromArgb(235, 246, 248, 251), 0.7f)) g.DrawPath(pe, hp);
                using (var pd = new Pen(Color.FromArgb(120, 30, 34, 40), 0.3f)) g.DrawRectangle(pd, h.X - 0.45f, h.Y - 0.45f, h.Width + 0.9f, h.Height + 0.9f);
            }
        }
        using (var sp = Oh.RoundRect(scr, 1.6f))
        {
            using (var sb = new LinearGradientBrush(scr, Color.FromArgb(30, 33, 36), Color.FromArgb(14, 16, 18), 90f)) g.FillPath(sb, sp);
            using var pe = new Pen(Color.FromArgb(200, 4, 5, 6), 0.6f); g.DrawPath(pe, sp);
        }
        var area = RectangleF.Inflate(scr, -scr.Width * 0.06f, -scr.Height * 0.16f);
        float cw = area.Width / 4;
        for (int i = 0; i < 4; i++)
            OhSeg7.Digit(g, area.X + i * cw, area.Y, cw, area.Height, i < code.Length ? code[i] : ' ', false, 0.16f, false, 0.1f, Color.FromArgb(196, 204, 210));
    }
}
