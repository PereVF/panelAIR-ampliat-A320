// (proposta a la URL, Pere 2026-12-04) panell XPDR / TCAS del ToLiss refet a partir de la captura del Pere (1339 × 523 px):
// tres rotatius de barra a l'esquerra (AUTO / ON, SYS 1 / 2, ABV / N / BLW), teclat de tecles quadrades negres, pantalla
// fosca amb xifres de 7 segments beix, llum ATC FAIL, IDENT amb anella i el rotatiu gran del TCAS (STBY, ALT RPTG OFF,
// XPNDR, TA ONLY, TA/RA), sobre la planxa, la serigrafia i els DZUS de l'app. Rotatius vistos des de dalt i concèntrics.
// Posicions mesurades a la captura i passades a unitats de referència del pedestal: x = 1396 + px·0,398,
// y = 1682 + py·0,474; el teclat, uns 18 px a la dreta perquè ABV / N / BLW no el toquin (la planxa de l'app és més alta en proporció: s'escampen les posicions, no les mides, amb 0,398).
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    internal static PointF TlP(float px, float py) => new((1396f + px * 0.398f) * PedK, (1682f + py * 0.474f) * PedK);
    const float TlL = 0.398f * PedK;   // px de la captura → unitats lògiques

    // ── mesures de la captura (px) ──
    internal static readonly PointF TlKnobMode = new(190, 131), TlKnobSys = new(193, 267), TlKnobAbv = new(193, 398), TlTcasC = new(961, 398);
    internal const float TlKnobR = 47, TlTcasR = 86;
    internal static readonly float[] TlModeAng = { -19, 19 }, TlSysAng = { -16, 16 }, TlAbvAng = { 60, 90, 120 }, TlTcasAng = { 30, 60, 90, 120, 150 };
    internal static readonly float[] TlKeyX = { 375, 522, 666 }, TlKeyY = { 111, 259, 402 };
    internal const float TlKeyHalf = 50;
    internal static readonly PointF TlLampC = new(788.5f, 395.5f), TlIdentC = new(1197.5f, 242f);

    internal static void DrawAtcTolissProposal(Graphics g)
    {
        const float k = PedK;
        var dz = new[] { 1735 * k, 1880 * k };
        new OhPanel(RectangleF.FromLTRB(SideR0 * k, 1682 * k, SideR1 * k, 1930 * k), dz, dz, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>()).Draw(g);
        DrawAtcTlSilk(g);
        TlBarKnob(g, TlP(TlKnobMode.X, TlKnobMode.Y), TlKnobR * TlL, TlModeAng[0]);
        TlBarKnob(g, TlP(TlKnobSys.X, TlKnobSys.Y), TlKnobR * TlL, TlSysAng[0]);
        TlBarKnob(g, TlP(TlKnobAbv.X, TlKnobAbv.Y), TlKnobR * TlL, TlAbvAng[1]);
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "0", "CLR" };
        for (int i = 0; i < 9; i++) TlKey(g, TlP(TlKeyX[i % 3], TlKeyY[i / 3]), TlKeyHalf * TlL, keys[i], false);
        TlDisplay(g, "5214");
        TlLamp(g, TlP(TlLampC.X, TlLampC.Y), 22.5f * TlL, false);
        TlIdent(g, TlP(TlIdentC.X, TlIdentC.Y), 40.5f * TlL, false);
        TlTcasKnob(g, TlP(TlTcasC.X, TlTcasC.Y), TlTcasAng[1]);
    }

    /// <summary>Punt a l'angle a (graus des de dalt, horari) i radi r (unitats lògiques) del centre c.</summary>
    static PointF TlRad(PointF c, float a, float r) { float t = a * MathF.PI / 180f; return new(c.X + r * MathF.Sin(t), c.Y - r * MathF.Cos(t)); }

    /// <summary>Serigrafia: rètols, ratlletes radials dels rotatius, rètols verticals ATC / SYS / TCAS, ATC FAIL i IDENT.</summary>
    internal static void DrawAtcTlSilk(Graphics g)
    {
        void T(string t, float px, float py, float size = 9f) { var p = TlP(px, py); Oh.Text(g, t, p.X, p.Y, size, Oh.Silk); }
        using var pe = new Pen(Oh.Silk, 1.0f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        void Tick(PointF cpx, float a, float r0, float r1) { var c = TlP(cpx.X, cpx.Y); g.DrawLine(pe, TlRad(c, a, r0 * TlL), TlRad(c, a, r1 * TlL)); }
        void Lead(params float[] xy) { var pts = new PointF[xy.Length / 2]; for (int i = 0; i < pts.Length; i++) pts[i] = TlP(xy[i * 2], xy[i * 2 + 1]); g.DrawLines(pe, pts); }
        // text alineat a l'esquerra a partir d'un punt (unitats lògiques)
        void TL(string t, PointF at, float dy = 0) => Oh.Text(g, t, at.X + Oh.TextW(t, 9f) / 2 + 1.6f, at.Y + dy, 9f, Oh.Silk);

        // AUTO / ON
        T("AUTO", 136, 39); T("ON", 224, 38);
        foreach (var a in TlModeAng) Tick(TlKnobMode, a, 50, 70);
        // SYS 1 / 2 (ratlletes en escaire, com a la captura)
        T("1", 143, 205); T("2", 243, 204);
        Lead(158, 203, 176, 203, 180, 220); Lead(230, 203, 213, 203, 207, 220);
        // ABV / N / BLW
        var ca = TlP(TlKnobAbv.X, TlKnobAbv.Y);
        string[] an = { "ABV", "N", "BLW" };
        for (int i = 0; i < 3; i++) { Tick(TlKnobAbv, TlAbvAng[i], 51, 64); TL(an[i], TlRad(ca, TlAbvAng[i], 65 * TlL), i == 0 ? -2.2f : i == 2 ? 2.2f : 0); }
        // rètols verticals
        { var p = TlP(36, 273); new OhVText("ATC", p.X, p.Y, 9f).Draw(g); }
        { var p = TlP(117, 270); new OhVText("SYS", p.X, p.Y, 9f).Draw(g); }
        { var p = TlP(1297, 258); new OhVText("TCAS", p.X, p.Y, 9f).Draw(g); }
        // ATC FAIL i IDENT
        T("ATC", 788, 338); T("FAIL", 788, 452);
        T("IDENT", 1196, 178);
        // TCAS: ratlletes radials (l'índex de la base el dibuixa el pom: gira amb la posició)
        var ct = TlP(TlTcasC.X, TlTcasC.Y);
        string[] tn = { "STBY", "ALT RPTG OFF", "XPNDR", "TA ONLY", "TA/RA" };
        for (int i = 0; i < 5; i++)
        {
            Tick(TlTcasC, TlTcasAng[i], 90, 104);
            var e = TlRad(ct, TlTcasAng[i], 105 * TlL);
            TL(tn[i], e, i == 0 ? -2.6f : i == 4 ? 2.6f : 0);
        }
    }

    /// <summary>
    /// Rotatiu de barra del ToLiss vist des de dalt (captura: AUTO / ON, SYS, ABV / N / BLW): disc gris clar i, a sobre, una
    /// barra que el travessa en la direcció triada (aDeg, des de dalt, horari) amb la cara de la dreta a l'ombra i, a
    /// l'esquerra de la barra, la ranura negra de l'índex cap a la posició.
    /// </summary>
    internal static void TlBarKnob(Graphics g, PointF c, float r, float aDeg)
    {
        var o = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        using (var sb = new SolidBrush(Color.FromArgb(120, 8, 12, 18))) g.FillEllipse(sb, o.X + 0.9f, o.Y + 1.7f, o.Width, o.Height);
        using (var db = new LinearGradientBrush(o, Color.FromArgb(160, 164, 170), Color.FromArgb(92, 102, 114), 50f)) g.FillEllipse(db, o);
        var st = g.Save();
        using (var clip = new GraphicsPath()) { clip.AddEllipse(o); g.SetClip(clip, CombineMode.Intersect); }
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(aDeg);
        // barra: cara de dalt clara i, a la dreta, la paret a l'ombra
        float bl = -r * 0.40f, brx = r * 0.16f, wall = r * 0.16f;
        using (var bb = new LinearGradientBrush(new RectangleF(bl - 0.1f, -r, brx - bl + 0.2f, r * 2), Color.FromArgb(178, 182, 188), Color.FromArgb(146, 152, 160), 0f)) g.FillRectangle(bb, bl, -r - 1, brx - bl, r * 2 + 2);
        using (var wb = new SolidBrush(Color.FromArgb(86, 94, 106))) g.FillRectangle(wb, brx, -r - 1, wall, r * 2 + 2);
        using (var ep = new Pen(Color.FromArgb(200, 214, 218, 224), 0.35f)) g.DrawLine(ep, brx, -r, brx, r);
        using (var dp = new Pen(Color.FromArgb(110, 60, 66, 76), 0.3f)) g.DrawLine(dp, bl, -r, bl, r);
        // ranura de l'índex (negra, arrodonida) a la meitat de davant
        using (var ip = new Pen(Color.FromArgb(235, 14, 15, 17), r * 0.11f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(ip, -r * 0.16f, -r * 0.74f, -r * 0.16f, -r * 0.05f);
        g.Restore(st);
        using (var pe = new Pen(Color.FromArgb(150, 36, 42, 50), 0.45f)) g.DrawEllipse(pe, o);
    }

    /// <summary>
    /// Rotatiu del TCAS del ToLiss vist des de dalt: base fosca gran, faldilla estriada grisa (les estries giren amb el pom),
    /// tapa negra amb un cèrcol gris i un punt blanc que assenyala la posició.
    /// </summary>
    internal static void TlTcasKnob(Graphics g, PointF c, float aDeg)
    {
        float rb = TlTcasR * TlL, rk = 61 * TlL, rr = 50 * TlL, rc = 45 * TlL;
        RectangleF E(float r) => new(c.X - r, c.Y - r, r * 2, r * 2);
        using (var sb = new SolidBrush(Color.FromArgb(120, 8, 12, 18))) g.FillEllipse(sb, E(rb).X + 1.0f, E(rb).Y + 2.0f, rb * 2, rb * 2);
        using (var bb = new LinearGradientBrush(E(rb), Color.FromArgb(84, 92, 98), Color.FromArgb(40, 46, 52), 60f)) g.FillEllipse(bb, E(rb));
        using (var pe = new Pen(Color.FromArgb(150, 20, 24, 28), 0.5f)) g.DrawEllipse(pe, E(rb));
        // índex de la base: lòbul fosc que sobresurt de la vora, amb un punt clar, a la mateixa posició que el punt blanc
        {
            var b = TlRad(c, aDeg, 82 * TlL); float br = 9f * TlL;
            using (var bb = new SolidBrush(Color.FromArgb(10, 11, 12))) g.FillEllipse(bb, b.X - br, b.Y - br, br * 2, br * 2);
            var w = TlRad(c, aDeg, 85 * TlL); float wr = 3.6f * TlL;
            using (var wb = new SolidBrush(Color.FromArgb(226, 214, 200))) g.FillEllipse(wb, w.X - wr, w.Y - wr, wr * 2, wr * 2);
        }
        // faldilla estriada
        using (var kb = new LinearGradientBrush(E(rk), Color.FromArgb(142, 150, 156), Color.FromArgb(64, 72, 80), 55f)) g.FillEllipse(kb, E(rk));
        {
            var st = g.Save();
            g.TranslateTransform(c.X, c.Y); g.RotateTransform(aDeg);
            using var sp = new Pen(Color.FromArgb(90, 20, 24, 30), 0.45f);
            for (int i = 0; i < 36; i++) { float t = i * 10f * MathF.PI / 180f; g.DrawLine(sp, rr * MathF.Sin(t), -rr * MathF.Cos(t), rk * MathF.Sin(t), -rk * MathF.Cos(t)); }
            g.Restore(st);
        }
        using (var pe = new Pen(Color.FromArgb(160, 24, 28, 34), 0.45f)) g.DrawEllipse(pe, E(rk));
        // cèrcol gris i tapa negra
        using (var rb2 = new LinearGradientBrush(E(rr), Color.FromArgb(168, 174, 184), Color.FromArgb(92, 98, 110), 60f)) g.FillEllipse(rb2, E(rr));
        using (var cb = new LinearGradientBrush(E(rc), Color.FromArgb(40, 44, 48), Color.FromArgb(16, 18, 20), 70f)) g.FillEllipse(cb, E(rc));
        using (var pe = new Pen(Color.FromArgb(200, 8, 9, 10), 0.45f)) g.DrawEllipse(pe, E(rc));
        // punt blanc de l'índex
        var d = TlRad(c, aDeg, 29 * TlL); float dr = 6.5f * TlL;
        using (var wb = new SolidBrush(Color.FromArgb(214, 218, 226))) g.FillEllipse(wb, d.X - dr, d.Y - dr, dr * 2, dr * 2);
    }

    /// <summary>Tecla quadrada negra del ToLiss (captura): cos arrodonit amb vora fosca, cara còncava rodona i el rètol.</summary>
    internal static void TlKey(Graphics g, PointF c, float h, string label, bool pressed)
    {
        if (pressed) h *= 0.97f;
        var o = new RectangleF(c.X - h, c.Y - h, h * 2, h * 2);
        float rad = h * 0.2f;
        using (var sp = Oh.RoundRect(o, rad)) Oh.SoftShadow(g, sp, 0.8f, 1.6f, 1.6f, 150);
        using (var bp = Oh.RoundRect(o, rad))
        {
            using (var bb = new LinearGradientBrush(RectangleF.Inflate(o, 0, 0.5f), Color.FromArgb(40, 44, 46), Color.FromArgb(14, 16, 17), 90f)) g.FillPath(bb, bp);
            using var pe = new Pen(Color.FromArgb(230, 6, 7, 8), 0.5f); g.DrawPath(pe, bp);
        }
        // cara còncava: anell una mica més clar a dalt i ombra a sota
        float ri = h * 0.8f;
        var ci = new RectangleF(c.X - ri, c.Y - ri, ri * 2, ri * 2);
        using (var cb = new LinearGradientBrush(RectangleF.Inflate(ci, 0.2f, 0.2f), Color.FromArgb(14, 15, 16), Color.FromArgb(30, 33, 35), 90f)) g.FillEllipse(cb, ci);
        using (var cp = new Pen(Color.FromArgb(90, 70, 76, 80), 0.35f)) g.DrawEllipse(cp, ci);
        float size = label.Length > 1 ? h * 0.62f : h * 0.86f;
        Oh.Text(g, label, c.X, c.Y + h * 0.04f, size, Color.FromArgb(239, 213, 195));
        if (pressed) using (var db = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) using (var dp = Oh.RoundRect(o, rad)) g.FillPath(db, dp);
    }

    /// <summary>Pantalla del codi del ToLiss (captura): vidre fosc sense marc de metall, cantonades arrodonides, filet interior i xifres beix.</summary>
    internal static void TlDisplay(Graphics g, string code)
    {
        var a = TlP(782, 59); var b = TlP(1130, 276);
        var scr = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
        using (var sp = Oh.RoundRect(scr, 9 * TlL))
        {
            Oh.SoftShadow(g, sp, 0.6f, 1.2f, 1.4f, 120);
            using (var sb = new SolidBrush(Color.FromArgb(21, 24, 22))) g.FillPath(sb, sp);
            using var pe = new Pen(Color.FromArgb(170, 90, 96, 100), 0.5f); g.DrawPath(pe, sp);
        }
        // filet interior (vora del vidre)
        var i0 = TlP(797, 77); var i1 = TlP(1118, 262);
        using (var ip = Oh.RoundRect(RectangleF.FromLTRB(i0.X, i0.Y, i1.X, i1.Y), 5 * TlL))
        using (var pe = new Pen(Color.FromArgb(120, 44, 48, 46), 0.5f)) g.DrawPath(pe, ip);
        // xifres: caselles de 58 px (més amples que les de la captura, 48 px, a petició del Pere) amb el mateix buit entre xifres
        // que abans (pas de 80,5 px en lloc de 72,5), centrades on eren, de y 132 a 208
        for (int i = 0; i < 4; i++)
        {
            var p0 = TlP(810 + i * 80.5f, 132); var p1 = TlP(868 + i * 80.5f, 208);
            OhSeg7.Digit(g, p0.X, p0.Y, p1.X - p0.X, p1.Y - p0.Y, i < code.Length ? code[i] : ' ', false, 0.23f, false, 0.08f, Color.FromArgb(192, 182, 134));
        }
    }

    /// <summary>Llum ATC FAIL del ToLiss: lent rodona ambre fosc (apagada, 96,47,6 al centre); encesa, ambre viu.</summary>
    internal static void TlLamp(Graphics g, PointF c, float r, bool lit)
    {
        var o = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        using (var sb = new SolidBrush(Color.FromArgb(200, 6, 7, 8))) g.FillEllipse(sb, RectangleF.Inflate(o, 0.45f, 0.45f));
        using var gp = new GraphicsPath(); gp.AddEllipse(o);
        using var pb = new PathGradientBrush(gp)
        {
            CenterPoint = new PointF(c.X - r * 0.25f, c.Y - r * 0.1f),
            CenterColor = lit ? Color.FromArgb(255, 196, 70) : Color.FromArgb(108, 56, 10),
            SurroundColors = new[] { lit ? Color.FromArgb(226, 128, 20) : Color.FromArgb(62, 30, 3) },
            FocusScales = new PointF(0.3f, 0.3f)
        };
        g.FillPath(pb, gp);
    }

    /// <summary>IDENT del ToLiss: anella serigrafiada i polsador negre en cúpula (r = radi exterior de l'anella).</summary>
    internal static void TlIdent(Graphics g, PointF c, float r, bool pressed)
    {
        using (var pe = new Pen(Oh.Silk, 5f * TlL)) g.DrawEllipse(pe, c.X - r + 2.5f * TlL, c.Y - r + 2.5f * TlL, (r - 2.5f * TlL) * 2, (r - 2.5f * TlL) * 2);
        float rb = 24 * TlL * (pressed ? 0.95f : 1f);
        var b = new RectangleF(c.X - rb, c.Y - rb, rb * 2, rb * 2);
        using (var sb = new SolidBrush(Color.FromArgb(120, 4, 6, 8))) g.FillEllipse(sb, b.X + 0.5f, b.Y + 1f, b.Width, b.Height);
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(b);
            using var pb = new PathGradientBrush(gp) { CenterPoint = new PointF(c.X - rb * 0.2f, c.Y - rb * 0.3f), CenterColor = Color.FromArgb(70, 76, 82), SurroundColors = new[] { Color.FromArgb(12, 14, 16) } };
            g.FillPath(pb, gp);
        }
        using (var pe = new Pen(Color.FromArgb(220, 4, 5, 6), 0.4f)) g.DrawEllipse(pe, b);
    }
}
