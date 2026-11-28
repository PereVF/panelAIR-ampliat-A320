using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;

/// <summary>
/// Prova (només URL) del quadrant de gasos segons la captura de Pere. Cada punt de la llista és un bloc amb interruptor
/// (variable d'entorn THR_OFF="1,6" desactiva els punts 1 i 6) per poder revertir-lo sol:
///  1 rodes de trim en arc · 2 escala del THS en tambor · 3 cos central bombat · 5 marques sobre la superfície corbada
///  6 REV dins una fletxa · 7 tira pròpia per a l'escala 0–45 · 8 sense cadenat · 9 placa-tope a baix · 10 sense la placa "1 2"
/// (el 4, les palanques, no es toca)
/// </summary>
static class ThrNew
{
    public static HashSet<int> Off = new();
    public static bool On(int n) => !Off.Contains(n);

    static Type OhT = null!, ThrT = null!;
    static Color Silk, PlateA, PlateB, PlateHi, PlateLo, Frame;
    const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags IF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Color Col(string n) => (Color)(OhT.GetProperty(n, SF)?.GetValue(null) ?? OhT.GetField(n, SF)!.GetValue(null)!);
    public static void Init(Assembly asm)
    {
        OhT = asm.GetType("panelAIR1000.Oh")!; ThrT = asm.GetType("panelAIR1000.OhThrottle")!;
        Silk = Col("Silk"); PlateA = Col("PlateA"); PlateB = Col("PlateB"); PlateHi = Col("PlateHi"); PlateLo = Col("PlateLo"); Frame = Col("Frame");
    }
    static void Text(Graphics g, string s, float cx, float cy, float size, Color c) =>
        OhT.GetMethod("Text", SF)!.Invoke(null, new object[] { g, s, cx, cy, size, c, true });
    static GraphicsPath RR(RectangleF r, float rad) => (GraphicsPath)OhT.GetMethod("RoundRect", SF, new[] { typeof(RectangleF), typeof(float) })!.Invoke(null, new object[] { r, rad })!;
    static object? ThrS(string m, params object[] a) => ThrT.GetMethod(m, SF)!.Invoke(null, a);
    static float YOf(float p) => (float)ThrS("YOf", p)!;
    static Color Mul(Color c, float k) => Color.FromArgb(c.A, Math.Clamp((int)(c.R * k), 0, 255), Math.Clamp((int)(c.G * k), 0, 255), Math.Clamp((int)(c.B * k), 0, 255));
    static Color A(int a, Color c) => Color.FromArgb(a, c);
    static LinearGradientBrush HG(float x0, float x1, params (float o, Color c)[] st)
    {
        var b = new LinearGradientBrush(new PointF(x0 - 0.01f, 0), new PointF(x1 + 0.01f, 0), st[0].c, st[^1].c) { WrapMode = WrapMode.TileFlipXY };
        b.InterpolationColors = new ColorBlend { Positions = st.Select(s => s.o).ToArray(), Colors = st.Select(s => s.c).ToArray() }; return b;
    }
    static LinearGradientBrush VG(float y0, float y1, params (float o, Color c)[] st)
    {
        var b = new LinearGradientBrush(new PointF(0, y0 - 0.01f), new PointF(0, y1 + 0.01f), st[0].c, st[^1].c) { WrapMode = WrapMode.TileFlipXY };
        b.InterpolationColors = new ColorBlend { Positions = st.Select(s => s.o).ToArray(), Colors = st.Select(s => s.c).ToArray() }; return b;
    }
    static void Line(Graphics g, float x1, float y1, float x2, float y2, float w, Color c) { using var p = new Pen(c, w); g.DrawLine(p, x1, y1, x2, y2); }
    static void Tri(Graphics g, Color c, params PointF[] pts) { using var b = new SolidBrush(c); g.FillPolygon(b, pts); }

    // ═════════ 1 · roda de trim en arc ═════════
    public static void TrimWheel(Graphics g, RectangleF r, bool left)
    {
        int sg = left ? -1 : 1;
        float w = r.Width * 0.68f, B = r.Width * 0.34f;
        float xe = left ? r.Right - w * 0.6f : r.X + w * 0.6f;   // x a les puntes
        float top = r.Y + w * 0.5f, bot = r.Bottom - w * 0.5f;
        PointF P(float t) => new(xe + sg * B * MathF.Sin(MathF.PI * t), top + (bot - top) * t);
        PointF[] Seg(float t0, float t1, int n = 48) { var a = new PointF[n + 1]; for (int i = 0; i <= n; i++) a[i] = P(t0 + (t1 - t0) * i / n); return a; }
        var all = Seg(0, 1, 96);
        // ombra
        var st = g.Save(); g.TranslateTransform(sg * 1.5f + 1f, 3f);
        using (var sp = new Pen(Color.FromArgb(70, 0, 0, 0), w + 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(sp, all);
        g.Restore(st);
        // cos negre (cilindre): base fosca, franja de llum desplaçada cap a la llum, vores més fosques
        using (var p = new Pen(Color.FromArgb(10, 10, 11), w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, all);
        using (var p = new Pen(Color.FromArgb(38, 40, 43), w * 0.62f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, all);
        var hi = all.Select(q => new PointF(q.X - w * 0.16f, q.Y)).ToArray();
        using (var p = new Pen(Color.FromArgb(110, 150, 154, 160), w * 0.12f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, hi);
        // marques blanques al llarg de l'arc (mides diferents, com a la captura)
        (float t0, float t1, float wf)[] marks = { (0.005f, 0.04f, 0.94f), (0.17f, 0.21f, 0.6f), (0.42f, 0.52f, 0.94f), (0.75f, 0.79f, 0.6f), (0.96f, 0.995f, 0.94f) };
        foreach (var (t0, t1, wf) in marks)
        {
            var seg = Seg(t0, t1, 12);
            using (var p = new Pen(Color.FromArgb(200, 204, 208), w * wf) { LineJoin = LineJoin.Round }) g.DrawLines(p, seg);
            using (var p = new Pen(Color.FromArgb(246, 247, 248), w * wf * 0.55f) { LineJoin = LineJoin.Round }) g.DrawLines(p, seg.Select(q => new PointF(q.X - w * 0.08f, q.Y)).ToArray());
        }
        using (var e = new Pen(Color.FromArgb(160, 0, 0, 0), 0.6f)) { }
    }

    // ═════════ 2 · escala del THS en tambor ═════════
    public static void ThsDrum(Graphics g, RectangleF r, bool left, float k)
    {
        int sg = left ? -1 : 1;
        float cy = r.Y + r.Height / 2, H = r.Height / 2, amax = 1.0f, B = r.Width * 0.32f;
        // projecció del cilindre: a dalt i a baix les marques s'apropen
        float Y(float y) { float a = (y - cy) / H * amax; return cy + H * MathF.Sin(a) / MathF.Sin(amax); }
        float Bul(float y) { float t = (y - r.Y) / r.Height; return B * MathF.Sin(MathF.PI * Math.Clamp(t, 0, 1)); }
        float outer0 = left ? r.X : r.Right, inner = left ? r.Right : r.X;
        var poly = new List<PointF>();
        for (int i = 0; i <= 40; i++) { float y = r.Y + r.Height * i / 40f; poly.Add(new PointF(outer0 + sg * Bul(y), y)); }
        poly.Add(new PointF(inner, r.Bottom)); poly.Add(new PointF(inner, r.Y));
        using var gp = new GraphicsPath(); gp.AddPolygon(poly.ToArray());
        float xo = outer0 + sg * B;
        using (var b = HG(Math.Min(xo, inner), Math.Max(xo, inner),
                   left ? new[] { (0f, Color.FromArgb(96, 108, 120)), (0.45f, Color.FromArgb(214, 224, 232)), (0.75f, Color.FromArgb(190, 202, 212)), (1f, Color.FromArgb(132, 146, 158)) }
                        : new[] { (0f, Color.FromArgb(132, 146, 158)), (0.25f, Color.FromArgb(190, 202, 212)), (0.55f, Color.FromArgb(214, 224, 232)), (1f, Color.FromArgb(96, 108, 120)) }))
            g.FillPath(b, gp);
        using (var b = VG(r.Y, r.Bottom, (0, Color.FromArgb(120, 20, 26, 32)), (0.22f, Color.FromArgb(0, 0, 0, 0)), (0.78f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(120, 20, 26, 32)))) g.FillPath(b, gp);
        using (var pe = new Pen(Color.FromArgb(160, PlateLo), 0.8f)) g.DrawPath(pe, gp);
        // contingut desplaçat amb el bombat (la meitat)
        float Sx(float x, float y) => x + sg * Bul(y) * 0.55f;
        float lineX = left ? r.Right - 20 * k : r.X + 20 * k, greenX = left ? r.Right - 13 * k : r.X + 13 * k;
        PointF[] VLine(float x, float y0, float y1) { var a = new PointF[31]; for (int i = 0; i <= 30; i++) { float y = Y(y0 + (y1 - y0) * i / 30f); a[i] = new PointF(Sx(x, y), y); } return a; }
        using (var gpn = new Pen(Color.FromArgb(40, 190, 90), 6 * k)) g.DrawLines(gpn, VLine(greenX, r.Y + 8 * k, r.Bottom - 8 * k));
        using (var wp = new Pen(Color.White, 1.3f)) g.DrawLines(wp, VLine(lineX, r.Y + 30 * k, r.Bottom - 20 * k));
        (float y, string n, string d, string cg)[] m =
        {
            (948, "", "UP", ""), (1010, "3", "UP", "15"), (1085, "2", "UP", "20"), (1185, "1", "UP", "25"), (1280, "0", "", "30"),
            (1385, "1", "DN", "35"), (1475, "2", "DN", ""), (1545, "3", "DN", "41")
        };
        var dark = Color.FromArgb(70, 84, 98);
        using var tp = new Pen(Color.White, 1.2f);
        foreach (var (yr, n, d, cg) in m)
        {
            float y0 = yr * k, y = Y(y0), sq = MathF.Cos((y0 - cy) / H * amax);
            float lx = Sx(lineX, y);
            g.DrawLine(tp, lx, y, lx + (left ? -7 : 7) * k, y);
            float numX = Sx(left ? lineX - 14 * k : lineX + 14 * k, y), cgX = Sx(left ? r.X + 22 * k : r.Right - 22 * k, y);
            void T(string s, float x, float dy, Color c)
            {
                var st = g.Save(); g.TranslateTransform(x, y + dy * sq); g.ScaleTransform(1, Math.Max(0.35f, sq)); Text(g, s, 0, 0, 8.2f, c); g.Restore(st);
            }
            if (n != "") T(n, numX, -5 * k, Color.White);
            if (d != "") T(d, numX, (n != "" ? 7 : 0) * k, Color.White);
            if (cg != "") { T("CG", cgX, -6 * k, dark); T(cg, cgX, 7 * k, dark); }
        }
    }

    // ═════════ quadrant (punts 3, 5, 6, 7, 8, 9, 10; palanques com ara) ═════════
    public static void Quadrant(Graphics g, object thr)
    {
        var bounds = (RectangleF)(thr.GetType().GetProperty("Bounds", IF)?.GetValue(thr) ?? thr.GetType().GetField("Bounds", IF)!.GetValue(thr)!);
        float sc = bounds.Height / 830f;
        float posL = Convert.ToSingle(thr.GetType().GetField("PosL", IF)?.GetValue(thr) ?? thr.GetType().GetProperty("PosL", IF)!.GetValue(thr)!);
        float posR = Convert.ToSingle(thr.GetType().GetField("PosR", IF)?.GetValue(thr) ?? thr.GetType().GetProperty("PosR", IF)!.GetValue(thr)!);
        bool linked = (bool)(thr.GetType().GetField("Linked", IF)?.GetValue(thr) ?? thr.GetType().GetProperty("Linked", IF)!.GetValue(thr)!);
        var st = g.Save();
        g.TranslateTransform(bounds.X + (bounds.Width - 451 * sc) / 2f, bounds.Y + 110 * sc);
        g.ScaleTransform(sc, sc);
        float bottom = On(10) ? 876f : 718f;
        Housing(g, bottom);
        ThrS("Channel", g, 90f, 190f); ThrS("Channel", g, 258f, 358f);
        if (On(7)) ScaleStrip(g);
        ThrS("Scale", g);
        if (On(5)) { DrumBand(g, -1); DrumBand(g, 1); }
        Marks(g, -1); Marks(g, 1);
        if (On(9)) StopPlate(g); else ThrS("FootBar", g);
        if (!On(8)) ThrS("Padlock", g, linked);
        ThrS("Lever", g, 140f, posL, -1); ThrS("Lever", g, 308f, posR, 1);
        g.Restore(st);
    }

    static void Housing(Graphics g, float bottom)
    {
        using (var fp = RR(new RectangleF(5, 10, 441, bottom - 10), 24)) using (var b = new SolidBrush(Frame)) g.FillPath(b, fp);
        using var pl = RR(new RectangleF(12, 14, 427, bottom - 18), 18);
        using (var b = VG(14, bottom - 4, (0, PlateA), (1, PlateB))) g.FillPath(b, pl);
        if (On(3))
        {
            // bombat: els costats (on hi ha les marques) i el mig fan de tambor; el punt més alt cap al ralentí
            using (var b = HG(12, 439, (0, Color.FromArgb(150, 0, 0, 0)), (0.06f, Color.FromArgb(0, 0, 0, 0)), (0.11f, A(110, PlateHi)), (0.18f, Color.FromArgb(60, 0, 0, 0)),
                                       (0.5f, A(40, PlateHi)), (0.82f, Color.FromArgb(60, 0, 0, 0)), (0.89f, A(90, PlateHi)), (0.94f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(170, 0, 0, 0))))
                g.FillPath(b, pl);
            using (var b = VG(14, bottom - 4, (0, Color.FromArgb(110, 0, 0, 0)), (0.12f, Color.FromArgb(20, 0, 0, 0)), (0.5f, A(50, PlateHi)), (0.85f, Color.FromArgb(20, 0, 0, 0)), (1, Color.FromArgb(120, 0, 0, 0))))
                g.FillPath(b, pl);
        }
        else
        {
            using (var b = VG(14, 714, (0, A(0, PlateHi)), (0.22f, A(0, PlateHi)), (0.36f, A(90, PlateHi)), (0.5f, A(0, PlateHi)), (1, A(0, PlateHi)))) g.FillPath(b, pl);
            using (var b = HG(12, 439, (0, Color.FromArgb(72, 0, 0, 0)), (0.05f, Color.FromArgb(0, 0, 0, 0)), (0.95f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(100, 0, 0, 0)))) g.FillPath(b, pl);
        }
        using (var p = new Pen(PlateLo, 2f)) g.DrawPath(p, pl);
        Line(g, 30, 15.5f, 421, 15.5f, 1.2f, A(140, PlateHi));
    }

    // 5 · franja corbada sota les marques de cada costat (tambor)
    static void DrumBand(Graphics g, int side)
    {
        float X(float x) => side < 0 ? x : 451 - x;
        float x0 = Math.Min(X(14), X(88)), x1 = Math.Max(X(14), X(88)), y0 = 30, y1 = 668;
        var poly = new List<PointF>();
        for (int i = 0; i <= 40; i++) { float y = y0 + (y1 - y0) * i / 40f, b = 6 * MathF.Sin(MathF.PI * i / 40f); poly.Add(new PointF(side < 0 ? x0 - b + 6 : x1 + b - 6, y)); }
        for (int i = 40; i >= 0; i--) { float y = y0 + (y1 - y0) * i / 40f; poly.Add(new PointF(side < 0 ? x1 : x0, y)); }
        using var gp = new GraphicsPath(); gp.AddPolygon(poly.ToArray());
        using (var b = HG(x0, x1, side < 0
                   ? new[] { (0f, Mul(PlateA, 0.7f)), (0.35f, Mul(PlateHi, 1.05f)), (0.7f, PlateA), (1f, Mul(PlateA, 0.8f)) }
                   : new[] { (0f, Mul(PlateA, 0.8f)), (0.3f, PlateA), (0.65f, Mul(PlateHi, 1.05f)), (1f, Mul(PlateA, 0.7f)) }))
            g.FillPath(b, gp);
        using (var b = VG(y0, y1, (0, Color.FromArgb(120, 0, 0, 0)), (0.2f, Color.FromArgb(0, 0, 0, 0)), (0.8f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(120, 0, 0, 0)))) g.FillPath(b, gp);
        using (var pe = new Pen(A(180, PlateLo), 1.4f)) g.DrawPath(pe, gp);
    }

    static readonly Color Yel = Color.FromArgb(242, 210, 27);
    static void Marks(Graphics g, int side)
    {
        float X(float x) => side < 0 ? x : 451 - x;
        int dir = side < 0 ? 1 : -1;
        float lx = X(70);
        Line(g, lx, 142, lx, 433, 2.2f, Silk);
        Line(g, lx, 433, X(84), 433, 2.2f, Silk);
        foreach (float yy in new float[] { 72, 150, 236 }) Tri(g, Silk, new PointF(lx, yy - 8), new PointF(lx, yy + 8), new PointF(X(86), yy));
        Text(g, "TO", X(42), 66, 12, Silk); Text(g, "GA", X(42), 79, 12, Silk);
        Text(g, "FLX", X(40), 143, 13, Silk); Text(g, "MCT", X(40), 158, 13, Silk);
        Text(g, "CL", X(44), 236, 15, Silk);
        string[] athr = { "A", "/", "T", "H", "R" };
        for (int i = 0; i < athr.Length; i++) Text(g, athr[i], X(46), 280 + i * 28, 26, Silk);
        Text(g, "0", X(47), 433, 22, Silk);
        Tri(g, Silk, new PointF(X(6), 432), new PointF(X(24), 421), new PointF(X(24), 443));
        if (On(6))
        {
            // 6 · REV dins una fletxa groga que apunta avall, ratllada per dins; FULL a sota
            var pts = new[] { new PointF(X(26), 468), new PointF(X(84), 468), new PointF(X(84), 598), new PointF(X(55), 630), new PointF(X(26), 598) };
            using var ap = new GraphicsPath(); ap.AddPolygon(pts);
            var s0 = g.Save(); g.SetClip(ap, CombineMode.Intersect);
            using (var hp = new Pen(A(220, Yel), 2.0f)) for (int kq = -8; kq < 20; kq++) { float yy = 430 + kq * 12; g.DrawLine(hp, X(10), yy, X(100), yy + 60); }
            // espai net per a les lletres
            using (var cb = new SolidBrush(PlateA)) g.FillRectangle(cb, Math.Min(X(43), X(67)), 488, 24, 104);
            g.Restore(s0);
            using (var op = new Pen(Yel, 2.4f) { LineJoin = LineJoin.Miter }) g.DrawPolygon(op, pts);
            string[] rev = { "R", "E", "V" };
            for (int i = 0; i < 3; i++) Text(g, rev[i], X(55), 506 + i * 34, 26, Yel);
            Text(g, "FULL", X(55), 648, 13, Yel);
        }
        else
        {
            var s1 = g.Save();
            using (var clip = new Region(new RectangleF(Math.Min(X(20), X(52)), 462, 32, 150)))
            {
                clip.Union(new RectangleF(Math.Min(X(20), X(86)), 462, 66, 22));
                g.SetClip(clip, CombineMode.Intersect);
                using var hp = new Pen(Yel, 2.4f);
                for (int kq = -6; kq < 16; kq++) { float yy = 448 + kq * 14; g.DrawLine(hp, X(16), yy, X(90), yy + 70); }
            }
            g.Restore(s1);
            string[] rev = { "R", "E", "V" };
            for (int i = 0; i < 3; i++) Text(g, rev[i], X(60), 506 + i * 34, 26, Yel);
            float bx = X(80), yFull = YOf(-1);
            using (var yb = new SolidBrush(Yel)) g.FillRectangle(yb, bx - 2.5f, 488, 5, yFull - 488);
            Line(g, bx + 2.5f * dir, 489, X(90), 489, 3, Yel);
            Tri(g, Yel, new PointF(bx - 2.5f * dir, yFull - 9), new PointF(X(92), yFull), new PointF(bx - 2.5f * dir, yFull + 9));
            Text(g, "FULL", X(56), 648, 13, Yel);
        }
    }

    // 7 · tira estreta pròpia per a l'escala 0–45
    static void ScaleStrip(Graphics g)
    {
        var r = RectangleF.FromLTRB(193, 212, 255, 622);
        using var p = RR(r, 6);
        using (var b = HG(r.X, r.Right, (0, Mul(PlateB, 0.78f)), (0.3f, PlateB), (0.7f, PlateB), (1, Mul(PlateA, 1.05f)))) g.FillPath(b, p);
        using (var pe = new Pen(PlateLo, 1.6f)) g.DrawPath(pe, p);
        Line(g, r.Right - 1.5f, r.Y + 6, r.Right - 1.5f, r.Bottom - 6, 1, A(110, PlateHi));
    }

    // 9 · placa-tope central a sota de les palanques
    static void StopPlate(Graphics g)
    {
        var pts = new[] { new PointF(118, 684), new PointF(333, 684), new PointF(352, 752), new PointF(99, 752) };
        using var gp = new GraphicsPath(); gp.AddPolygon(pts);
        var s0 = g.Save(); g.TranslateTransform(2, 4);
        using (var sb = new SolidBrush(Color.FromArgb(80, 0, 0, 0))) g.FillPath(sb, gp);
        g.Restore(s0);
        using (var b = VG(684, 752, (0, Mul(PlateHi, 1.05f)), (0.35f, PlateA), (1, Mul(PlateB, 0.85f)))) g.FillPath(b, gp);
        using (var b = HG(99, 352, (0, Color.FromArgb(70, 0, 0, 0)), (0.12f, Color.FromArgb(0, 0, 0, 0)), (0.88f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(70, 0, 0, 0)))) g.FillPath(b, gp);
        Line(g, 119, 685, 332, 685, 1.4f, Color.FromArgb(150, 255, 255, 255));
        using (var pe = new Pen(PlateLo, 1.6f)) g.DrawPath(pe, gp);
    }
}
