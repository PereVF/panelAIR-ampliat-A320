// (proposta a la URL, Pere 2026-12-02) panell del RADAR (WX) refet a partir de la captura del Pere (1190 × 543 px): la
// distribució i les peces de la captura (rotatius amb faldó i osca en U i pom estriat amb la cara negra, MODE amb el punt
// i la cua punxeguda, interruptors de palanca amb bola cromada) sobre la planxa, la serigrafia i els cargols de l'app.
// Posicions mesurades a la captura i passades a unitats de referència del pedestal:
// x = 328,5 + (px − 595)·0,448, y = 1806 + (py − 271,5)·0,457 (× 0,625 per passar a unitats lògiques).
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    internal static PointF WxP(float px, float py) => new((328.5f + (px - 595f) * 0.448f) * PedK, (1806f + (py - 271.5f) * 0.457f) * PedK);
    const float WxL = 0.4525f * PedK;   // px de la captura → unitats lògiques

    // posicions de les peces (aprovades a la URL) i les posicions de cada rotatiu (angle de l'osca, des de dalt en sentit horari)
    internal static PointF WxGainC => WxP(264.3f, 229.3f);
    internal static PointF WxTiltC => WxP(923.3f, 225);
    internal static PointF WxModeC => WxP(596.7f, 383.3f);
    internal static readonly float[] WxGainA = { -141.5f, -106, -79, -46.5f, -18.6f, 14, 46.7f, 75, 104, 137 };   // MIN … CAL (5) … MAX
    static readonly float[] WxTiltUp = { -90, -74.8f, -59.6f, -44.4f, -29.2f, -14, -5.1f, 3.8f, 12.8f, 21.7f, 30.6f };
    /// <summary>TILT d'1 en 1 grau (com el simulador): 0 = 15 DN … 15 = 0 … 30 = 15 UP. L'escala va d'1 en 1 fins a 5 i
    /// de 2 en 2 fins a 15: els graus senars de més de 5 queden entre dues marques.</summary>
    internal static readonly float[] WxTiltA = Enumerable.Range(-15, 31).Select(t =>
    {
        int a = Math.Abs(t); float i = a <= 5 ? a : 5 + (a - 5) / 2f;
        int i0 = (int)MathF.Floor(i); float f = i - i0;
        float up = i0 >= 10 ? WxTiltUp[10] : WxTiltUp[i0] + f * (WxTiltUp[i0 + 1] - WxTiltUp[i0]);
        return t < 0 ? -180 - up : up;
    }).ToArray();
    /// <summary>TILT del FF: el pom de la VC gira sempre igual a cada pas d'1,5° (model/controls/wr_tilt, lineal) encara que
    /// la serigrafia no ho sigui; els 31 graus de l'app passats a aquest gir, amb els extrems a les marques de 15.</summary>
    internal static readonly float[] WxTiltFfA = Enumerable.Range(-15, 31).Select(t =>
        -90 + Math.Clamp((float)Math.Round(t / 1.5, MidpointRounding.AwayFromZero), -10, 10) * 12.06f).ToArray();
    /// <summary>TILT del Fenix (Pere 2026-12-13): el gir del pom al model 3D, igual al 2020 i al 2024 (claus de WX_Tilt_Knob a
    /// -15, -7,5, 0, 7,5 i 15: -120, -75, 0, 75 i 120°): 10° per grau fins a 7,5 i 6° per grau fins a 15.</summary>
    internal static readonly float[] WxTiltFxA = Enumerable.Range(-15, 31).Select(t =>
        -90 + Math.Sign(t) * (Math.Min(Math.Abs(t), 7.5f) * 10 + Math.Max(0, Math.Abs(t) - 7.5f) * 6)).ToArray();
    internal static readonly float[] WxModeA = { -90, -54, 0, 53 };   // WX, WX+T, WX+T+HZD, MAP
    internal const float WxRs = 92.5f * WxL, WxRb = 31 * WxL;

    internal static void DrawWxProposal(Graphics g)
    {
        const float k = PedK;
        var dz = new[] { 1730 * k, 1875 * k };
        new OhPanel(RectangleF.FromLTRB(SideL0 * k, 1682 * k, SideL1 * k, 1930 * k), dz, dz, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>()).Draw(g);
        DrawWxSilk(g);
        WxSkirtKnob(g, WxGainC, WxRs, 57 * WxL, 44 * WxL, 14, false);
        WxSkirtKnob(g, WxTiltC, WxRs, 57 * WxL, 44 * WxL, 28, false);
        WxSkirtKnob(g, WxModeC, WxRs, 52 * WxL, 40 * WxL, 0, true);
        WxToggle(g, WxP(461, 102.5f), WxRb, 1);
        WxToggle(g, WxP(712, 101), WxRb, 1);
        WxToggle(g, WxP(366, 423.8f), WxRb, 0);
        WxToggle(g, WxP(823.8f, 420), WxRb, -1);
    }

    /// <summary>Serigrafia del radar nou: els quatre cargols de creu, els rètols i les escales dels rotatius.</summary>
    internal static void DrawWxSilk(Graphics g)
    {
        foreach (var (px, py) in new[] { (140f, 98f), (1045f, 98f), (140f, 440f), (1045f, 440f) })
        { var p = WxP(px, py); new OhScrew(PedScrewKind.Plus, p.X, p.Y, 6.2f).Draw(g); }
        void T(string t, float px, float py, float size) { var p = WxP(px, py); Oh.Text(g, t, p.X, p.Y, size, Oh.Silk); }

        // rètols
        T("GAIN", 262, 72, 11f); T("MULTISCAN", 462, 48, 11f); T("GCS", 718, 48, 11f); T("TILT", 918, 64, 11f);
        T("MAN", 392, 100, 9f); T("AUTO", 556, 100, 9f); T("OFF", 648, 100, 9f); T("AUTO", 810, 100, 9f);
        T("OFF", 366, 370, 9f); T("1", 312, 425, 9f); T("2", 425, 425, 9f); T("SYS", 366, 492, 11f);
        T("OFF", 734, 423, 9f); T("AUTO", 905, 423, 9f); T("PWS", 830, 492, 11f);

        // GAIN: escala (marques i rètols) i rotatiu amb l'osca a CAL
        var gc = WxP(264.3f, 229.3f);
        (string t, float a)[] gainSc = { ("MIN", -141.5f), ("-12", -106), ("-9", -79), ("-6", -46.5f), ("-3", -18.6f), ("CAL", 14), ("+4", 46.7f), ("+8", 75), ("+12", 104), ("MAX", 137) };
        foreach (var (t, a) in gainSc) { WxTick(g, gc, 92.5f * WxL, a, false); WxLabelAt(g, gc, 122f * WxL, a, t); }

        // TILT: escala UP (a dalt) i DN (a baix, mirall), 0 a l'esquerra; rotatiu amb l'osca a 15 UP
        var tc = WxP(923.3f, 225);
        float[] upA = { -90, -74.8f, -59.6f, -44.4f, -29.2f, -14, -5.1f, 3.8f, 12.8f, 21.7f, 30.6f };
        for (int i = 0; i < upA.Length; i++)
        {
            bool major = i == 0 || i == 5 || i == 10;
            WxTick(g, tc, 92.5f * WxL, upA[i], major);
            if (i > 0) WxTick(g, tc, 92.5f * WxL, -180 - upA[i], major);
        }
        WxLabelAt(g, tc, 126f * WxL, -90, "0");
        WxLabelAt(g, tc, 126f * WxL, -14, "5"); WxLabelAt(g, tc, 126f * WxL, 30.6f, "15");
        WxLabelAt(g, tc, 126f * WxL, -166, "5"); WxLabelAt(g, tc, 126f * WxL, -210.6f, "15");
        T("UP", 1035, 197, 9f); T("DN", 1035, 250, 9f);

        // MODE: WX, WX+T, WX+T+HZD, MAP; rotatiu amb el punt i la cua, l'osca a WX+T+HZD
        var mc = WxP(596.7f, 383.3f);
        (string t, float a)[] modeSc = { ("WX", -90), ("WX+T", -54), ("WX+T+HZD", 0), ("MAP", 53) };
        foreach (var (t, a) in modeSc) { WxTick(g, mc, 92.5f * WxL, a, false); WxLabelAt(g, mc, (a == -90 ? 124f : a == 0 ? 116f : 124f) * WxL, a, t); }
    }

    /// <summary>Marca de l'escala d'un rotatiu: la part de fora (de la vora del faldó cap enfora) i una de llarga que el
    /// faldó tapa i que només es veu per l'osca (com a la captura).</summary>
    static void WxTick(Graphics g, PointF c, float rs, float aDeg, bool major)
    {
        float a = aDeg * MathF.PI / 180f, sx = MathF.Sin(a), cy = -MathF.Cos(a);
        // la marca continua per sota del faldó: per l'osca (oberta, transparent) se'n veu el tros de dins, com a la captura
        float r0 = rs * 0.62f, r1 = rs * (major ? 1.16f : 1.11f);
        using var pe = new Pen(Oh.Silk, major ? 1.0f : 0.8f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat };
        g.DrawLine(pe, c.X + sx * r0, c.Y + cy * r0, c.X + sx * r1, c.Y + cy * r1);
    }

    static void WxLabelAt(Graphics g, PointF c, float r, float aDeg, string t)
    {
        float a = aDeg * MathF.PI / 180f;
        Oh.Text(g, t, c.X + MathF.Sin(a) * r, c.Y - MathF.Cos(a) * r, 9f, Oh.Silk);
    }

    /// <summary>
    /// Rotatiu de la captura: faldó pla gran amb una osca en U a la vora (en la direcció aDeg, des de dalt en sentit horari),
    /// i a sobre un pom estriat: el costat estriat es veu cap a baix a l'esquerra (la llum ve de dalt a la dreta), anell
    /// clar a dalt i cara negra. mode: punt clar a la cara (cap a l'osca) i cua punxeguda al costat contrari.
    /// </summary>
    internal static void WxSkirtKnob(Graphics g, PointF c, float rs, float rk, float rt, float aDeg, bool mode)
    {
        float a = aDeg * MathF.PI / 180f;
        PointF Dir(float r, float ang) => new(c.X + MathF.Sin(ang) * r, c.Y - MathF.Cos(ang) * r);
        // faldó amb l'osca: cercle menys una U (amplada 0,34·r, des de 0,64·r fins a fora)
        using var skirt = new GraphicsPath(); skirt.AddEllipse(c.X - rs, c.Y - rs, rs * 2, rs * 2);
        using var notch = new GraphicsPath();
        {
            // mesurat a la captura: amplada 0,36·rs, fons arrodonit a 0,645·rs del centre (just fora de l'estriat del pom)
            float w = rs * 0.18f, r0 = rs * 0.825f, r1 = rs * 1.1f;
            notch.AddArc(-w, -r0 - w, w * 2, w * 2, 0, 180);   // fons arrodonit (cap al centre)... dibuixat amb y cap amunt negatiu
            notch.Reset();
            notch.AddLine(-w, -r1, -w, -r0);
            notch.AddArc(-w, -r0 - w, w * 2, w * 2, 180, -180);
            notch.AddLine(w, -r0, w, -r1);
            notch.CloseFigure();
            using var m = new Matrix(); m.Translate(c.X, c.Y); m.Rotate(aDeg); notch.Transform(m);
        }
        using var reg = new Region(skirt); reg.Exclude(notch);
        // ombra del faldó
        using (var sreg = reg.Clone())
        {
            sreg.Translate(0.9f, 1.6f);
            using var sb = new SolidBrush(Color.FromArgb(90, 10, 16, 24)); g.FillRegion(sb, sreg);
        }
        var sbr = new RectangleF(c.X - rs, c.Y - rs, rs * 2, rs * 2);
        using (var fb = new LinearGradientBrush(sbr, Color.FromArgb(116, 132, 150), Color.FromArgb(82, 96, 114), 60f)) g.FillRegion(fb, reg);
        {
            var st = g.Save(); g.SetClip(reg, CombineMode.Intersect);
            using (var pe = new Pen(Color.FromArgb(110, 200, 214, 228), 0.5f)) g.DrawArc(pe, RectangleF.Inflate(sbr, -0.3f, -0.3f), 200, 120);
            using (var pe = new Pen(Color.FromArgb(150, 28, 36, 46), 0.6f)) g.DrawArc(pe, RectangleF.Inflate(sbr, -0.3f, -0.3f), 20, 140);
            g.Restore(st);
        }
        // vores de l'osca (fosques, és un tall)
        // només dins del faldó: l'osca és oberta cap enfora (sense cap línia que la tanqui)
        {
            var st = g.Save(); g.SetClip(skirt, CombineMode.Intersect);
            using (var pe = new Pen(Color.FromArgb(170, 20, 26, 34), 0.5f)) g.DrawPath(pe, notch);
            g.Restore(st);
        }

        // cua punxeguda (MODE): part del pom, del mateix material que el faldó, cap al costat contrari de l'osca
        if (mode)
        {
            float b = a + MathF.PI;
            var tail = new[] { Dir(rk * 0.75f, b - 0.62f), Dir(rs * 1.12f, b), Dir(rk * 0.75f, b + 0.62f) };
            using var tp = new GraphicsPath(); tp.AddPolygon(tail);
            using (var sb = new SolidBrush(Color.FromArgb(110, 10, 16, 24))) { var st = g.Save(); g.TranslateTransform(0.8f, 1.6f); g.FillPath(sb, tp); g.Restore(st); }
            using (var tb = new LinearGradientBrush(RectangleF.Inflate(tp.GetBounds(), 0.5f, 0.5f), Color.FromArgb(118, 134, 152), Color.FromArgb(78, 92, 110), 60f)) g.FillPath(tb, tp);
            using (var pe = new Pen(Color.FromArgb(150, 30, 38, 48), 0.45f)) g.DrawPath(pe, tp);
        }
        // pom vist des de dalt, perpendicular i concèntric amb el faldó (Pere): vora exterior estriada (dents fines a tot el
        // voltant), anell llis clar i cara negra; només l'ombra es desplaça (la llum ve de dalt a l'esquerra)
        using (var sb = new SolidBrush(Color.FromArgb(120, 8, 12, 18))) g.FillEllipse(sb, c.X - rk + 0.6f, c.Y - rk + 1.1f, rk * 2, rk * 2);
        {
            const int N = 72;
            var teeth = new PointF[N * 2];
            for (int i = 0; i < teeth.Length; i++)
            {
                float ang = i * MathF.PI / N + a, rr = i % 2 == 0 ? rk : rk * 0.965f;   // (l'estriat gira amb el pom)
                teeth[i] = new PointF(c.X + MathF.Cos(ang) * rr, c.Y + MathF.Sin(ang) * rr);
            }
            var kb = new RectangleF(c.X - rk, c.Y - rk, rk * 2, rk * 2);
            using (var b = new LinearGradientBrush(kb, Color.FromArgb(92, 104, 118), Color.FromArgb(34, 40, 48), 45f)) g.FillPolygon(b, teeth);
            using (var kp = new Pen(Color.FromArgb(140, 160, 172, 186), 0.2f))
            using (var kd = new Pen(Color.FromArgb(160, 12, 16, 22), 0.2f))
                for (int i = 0; i < N; i++)
                {
                    float ang = i * MathF.PI * 2 / N + a, ca = MathF.Cos(ang), sa = MathF.Sin(ang);
                    g.DrawLine(i % 2 == 0 ? kp : kd, c.X + ca * rk * 0.85f, c.Y + sa * rk * 0.85f, c.X + ca * rk * 0.985f, c.Y + sa * rk * 0.985f);
                }
            using (var pe = new Pen(Color.FromArgb(170, 10, 14, 20), 0.35f)) g.DrawPolygon(pe, teeth);
        }
        // anell llis clar (entre l'estriat i la cara)
        var top = new RectangleF(c.X - rk * 0.85f, c.Y - rk * 0.85f, rk * 1.7f, rk * 1.7f);
        using (var rb = new LinearGradientBrush(top, Color.FromArgb(140, 160, 180), Color.FromArgb(72, 88, 106), 45f)) g.FillEllipse(rb, top);
        var face = new RectangleF(c.X - rt, c.Y - rt, rt * 2, rt * 2);
        using (var fp = new GraphicsPath())
        {
            fp.AddEllipse(face);
            using var pb = new PathGradientBrush(fp) { CenterColor = Color.FromArgb(22, 28, 38), SurroundColors = new[] { Color.FromArgb(8, 11, 16) }, CenterPoint = new PointF(c.X + rt * 0.15f, c.Y - rt * 0.2f) };
            g.FillPath(pb, fp);
        }
        using (var pe = new Pen(Color.FromArgb(180, 6, 8, 12), 0.5f)) g.DrawEllipse(pe, face);
        if (mode)
        {
            var dp = Dir(rt * 0.62f, a);
            float dr = rk * 0.11f;
            using var db = new SolidBrush(Color.FromArgb(120, 140, 168)); g.FillEllipse(db, dp.X - dr, dp.Y - dr, dr * 2, dr * 2);
        }
    }

    /// <summary>
    /// Interruptor de palanca de la captura: sòcol negre rodó amb les osques de guia a dalt i a baix, palanca fosca (bronze
    /// fosc) i bola cromada a la punta. dir: −1 esquerra, 0 al mig (vist de cara: només la bola, més gran), +1 dreta.
    /// </summary>
    internal static void WxToggle(Graphics g, PointF c, float rb, float dir)
    {
        var o = new RectangleF(c.X - rb, c.Y - rb, rb * 2, rb * 2);
        using (var sb = new SolidBrush(Color.FromArgb(80, 8, 12, 18))) g.FillEllipse(sb, o.X + 0.5f, o.Y + 0.9f, o.Width, o.Height);
        using (var b = new LinearGradientBrush(o, Color.FromArgb(34, 38, 44), Color.FromArgb(10, 12, 15), 70f)) g.FillEllipse(b, o);
        using (var pe = new Pen(Color.FromArgb(120, 120, 130, 140), 0.35f)) g.DrawArc(pe, RectangleF.Inflate(o, -0.3f, -0.3f), 200, 120);
        var hole = RectangleF.Inflate(o, -rb * 0.3f, -rb * 0.3f);
        using (var b = new SolidBrush(Color.FromArgb(20, 22, 26))) g.FillEllipse(b, hole);
        using (var pe = new Pen(Color.FromArgb(4, 5, 7), 0.45f)) g.DrawEllipse(pe, hole);
        // osques de guia (a dalt i a baix)
        using (var nb = new SolidBrush(Color.FromArgb(52, 56, 62)))
        {
            g.FillRectangle(nb, c.X - rb * 0.12f, c.Y - rb * 0.86f, rb * 0.24f, rb * 0.22f);
            g.FillRectangle(nb, c.X - rb * 0.12f, c.Y + rb * 0.64f, rb * 0.24f, rb * 0.22f);
        }
        float ad = Math.Abs(dir);
        // palanca (només quan està inclinada)
        var tipC = new PointF(c.X + dir * rb * 1.1f, c.Y);
        if (ad > 0.05f)
        {
            // (Pere) coll cònic: estret a la base i s'eixampla fins al diàmetre de la bola
            float w0 = rb * 0.4f, w1 = rb * 1.2f;
            using var lp = new GraphicsPath();
            lp.AddPolygon(new[] { new PointF(c.X, c.Y - w0 / 2), new PointF(tipC.X, tipC.Y - w1 / 2), new PointF(tipC.X, tipC.Y + w1 / 2), new PointF(c.X, c.Y + w0 / 2) });
            lp.AddEllipse(c.X - w0 / 2, c.Y - w0 / 2, w0, w0);
            lp.FillMode = FillMode.Winding;
            using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) { var st = g.Save(); g.TranslateTransform(0.5f, 1.3f); g.FillPath(sb, lp); g.Restore(st); }
            var lb = lp.GetBounds();
            using (var b = new LinearGradientBrush(RectangleF.Inflate(lb, 0, 0.3f), Color.Black, Color.Black, 90f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(58, 54, 40), Color.FromArgb(96, 90, 66), Color.FromArgb(40, 37, 27), Color.FromArgb(20, 19, 14) }, Positions = new[] { 0f, 0.3f, 0.65f, 1f } } })
                g.FillPath(b, lp);
        }
        // bola cromada (més gran com més de cara)
        float br = rb * 0.6f;   // (Pere: la bola fa la mateixa mida inclinada que de cara)
        var bo = new RectangleF(tipC.X - br, tipC.Y - br, br * 2, br * 2);
        if (ad <= 0.05f)
        {
            // de cara: un anell de bronze fosc al voltant (la palanca vista des de la punta)
            var ring = RectangleF.Inflate(bo, br * 0.16f, br * 0.16f);
            using var rb2 = new SolidBrush(Color.FromArgb(70, 66, 48)); g.FillEllipse(rb2, ring);
        }
        using (var bp = new GraphicsPath())
        {
            bp.AddEllipse(bo);
            using var pb = new PathGradientBrush(bp)
            {
                CenterPoint = new PointF(tipC.X - br * 0.3f, tipC.Y - br * 0.35f),
                CenterColor = Color.FromArgb(236, 240, 244),
                SurroundColors = new[] { Color.FromArgb(92, 102, 114) },
                FocusScales = new PointF(0.15f, 0.15f)
            };
            g.FillPath(pb, bp);
        }
        using (var pe = new Pen(Color.FromArgb(170, 30, 34, 40), 0.35f)) g.DrawEllipse(pe, bo);
    }
}
