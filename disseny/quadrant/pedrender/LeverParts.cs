using System.Drawing;
using System.Drawing.Drawing2D;

/// <summary>
/// (prova a la URL) Còpia exacta d'OhThrottle.Lever de l'app, partida en dues peces perquè la URL pugui moure
/// la base (mosca) respecte el pom: plate = base amb la mosca i la seva ombra; knob = pom (cilindre, caps, llum vermella).
/// </summary>
static class LeverParts
{
    static readonly Color Red = Color.FromArgb(232, 67, 47);
    static LinearGradientBrush Grad(float x0, float y0, float x1, float y1, params (float o, Color c)[] st)
    {
        var b = new LinearGradientBrush(new PointF(x0, y0), new PointF(x1, y1), st[0].c, st[^1].c);
        b.InterpolationColors = new ColorBlend(st.Length) { Positions = st.Select(s => s.o).ToArray(), Colors = st.Select(s => s.c).ToArray() };
        b.WrapMode = WrapMode.TileFlipXY;
        return b;
    }
    static LinearGradientBrush VG(float y0, float y1, params (float, Color)[] st) => Grad(0, y0, 0, y1, st);
    static LinearGradientBrush HG(float x0, float x1, params (float, Color)[] st) => Grad(x0, 0, x1, 0, st);
    static void Line(Graphics g, float x1, float y1, float x2, float y2, float w, Color c) { using var p = new Pen(c, w); g.DrawLine(p, x1, y1, x2, y2); }
    static GraphicsPath RoundRect(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.01f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void Draw(Graphics g, float xc, float y, int side, bool plateOn, bool knobOn)
    {
        if (plateOn)
        {
            const float OUT = 78, n = 16, h = 11, rad = 10;
            float pl = side < 0 ? OUT : xc - 42, pr = side < 0 ? xc + 42 : 451 - OUT, pt = y - 50, pb = y + 50;
            using var plate = new GraphicsPath();
            plate.AddLine(pl + rad, pt, pr - rad, pt);
            plate.AddArc(pr - 2 * rad, pt, 2 * rad, 2 * rad, 270, 90);
            if (side > 0) plate.AddLines(new[] { new PointF(pr, y - h), new PointF(pr - n, y), new PointF(pr, y + h) });
            plate.AddArc(pr - 2 * rad, pb - 2 * rad, 2 * rad, 2 * rad, 0, 90);
            plate.AddArc(pl, pb - 2 * rad, 2 * rad, 2 * rad, 90, 90);
            if (side < 0) plate.AddLines(new[] { new PointF(pl, y + h), new PointF(pl + n, y), new PointF(pl, y - h) });
            plate.AddArc(pl, pt, 2 * rad, 2 * rad, 180, 90);
            plate.CloseFigure();
            var s0 = g.Save();
            g.TranslateTransform(3, 5);
            using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, plate);
            g.Restore(s0);
            using (var b = new SolidBrush(Color.FromArgb(22, 25, 29))) g.FillPath(b, plate);
            using (var b = VG(pt, pb, (0, Color.FromArgb(26, 255, 255, 255)), (0.25f, Color.FromArgb(0, 255, 255, 255)), (0.8f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(90, 0, 0, 0)))) g.FillPath(b, plate);
            using (var pe = new Pen(Color.FromArgb(77, 160, 175, 190), 1.2f)) g.DrawPath(pe, plate);
            float ox = side < 0 ? pl : pr, d = side < 0 ? 1 : -1;
            using (var pe = new Pen(Color.FromArgb(190, 230, 236, 242), 1.3f))
                g.DrawLines(pe, new[] { new PointF(ox, y - h), new PointF(ox + d * n, y), new PointF(ox, y + h) });
        }
        if (knobOn)
        {
            float hx = side < 0 ? xc - 90 : xc - 77, hw = 172, hh = 150, hy = y - 26 - hh;
            (float, Color)[] cyl = { (0, Color.FromArgb(20, 21, 24)), (0.18f, Color.FromArgb(42, 44, 48)), (0.3f, Color.FromArgb(141, 145, 150)),
                                    (0.36f, Color.FromArgb(201, 205, 209)), (0.42f, Color.FromArgb(85, 89, 95)), (0.6f, Color.FromArgb(35, 37, 40)),
                                    (0.85f, Color.FromArgb(18, 19, 21)), (1, Color.FromArgb(6, 6, 7)) };
            using (var body = RoundRect(new RectangleF(hx + 22, hy + 4, hw - 44, hh - 8), 6))
            {
                var s1 = g.Save(); g.TranslateTransform(5, 10);
                using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, body);
                g.Restore(s1);
                using var b = VG(hy, hy + hh, cyl); g.FillPath(b, body);
            }
            foreach (float cx in new[] { hx + 15, hx + hw - 15 })
            {
                using var cap = RoundRect(new RectangleF(cx - 15, hy - 2, 30, hh + 4), 10);
                using (var b = VG(hy, hy + hh, cyl)) g.FillPath(b, cap);
                using (var b = HG(cx - 15, cx + 15, (0, Color.FromArgb(140, 0, 0, 0)), (0.3f, Color.FromArgb(0, 0, 0, 0)), (0.7f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(153, 0, 0, 0)))) g.FillPath(b, cap);
            }
            Line(g, hx + 30, hy + 2, hx + 30, hy + hh - 2, 1.5f, Color.FromArgb(153, 0, 0, 0));
            Line(g, hx + hw - 30, hy + 2, hx + hw - 30, hy + hh - 2, 1.5f, Color.FromArgb(153, 0, 0, 0));
            float rx = side < 0 ? hx - 9 : hx + hw - 1;
            using (var rl = RoundRect(new RectangleF(rx, hy + 50, 10, 46), 2))
            using (var b = VG(hy + 50, hy + 96, (0, Color.FromArgb(255, 138, 106)), (0.4f, Red), (1, Color.FromArgb(158, 36, 20)))) g.FillPath(b, rl);
        }
    }
}
