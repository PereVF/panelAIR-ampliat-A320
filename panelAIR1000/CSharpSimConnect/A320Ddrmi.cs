// (Pere 2026-12-11) DDRMI del FlightFactor A320 (X-Plane): l'app el pinta al forat enfonsat de sota l'ISIS del panell principal,
// només amb el FF carregat i si l'opció del menú AUX (OPTIONS) està activada. Regla d'or: tot surt de la lectura del FF
// (XPlaneLink.Ff.cs, text "rumb;agulla1;agulla2;banderes;dme1;dme2" a l'element MIP_DDRMI).
// Dibuix copiat de la captura de la VC de Pere (258 x 300 px): cos de x 25 … 240, y 50 … 285; centre de la rosa (135, 197).
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace panelAIR1000;

internal sealed class OhDdrmi : OhElement
{
    /// <summary>Es pinta (FF carregat i opció activada).</summary>
    public bool Shown;
    /// <summary>Ja ha arribat alguna lectura del FF (sense dades no es pinta res a dins).</summary>
    bool _has;
    float _hdg, _c1, _c2; int _flags; string _dme1 = "", _dme2 = "";

    public OhDdrmi(string id, RectangleF r) { Id = id; Bounds = r; Z = 5; }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 2, 2);
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }

    /// <summary>Lectura del FF. Retorna true si ha canviat alguna cosa.</summary>
    public bool SetData(string t)
    {
        var p = t.Split(';');
        if (p.Length < 6) return false;
        var ci = CultureInfo.InvariantCulture;
        if (!float.TryParse(p[0], NumberStyles.Float, ci, out var h) || !float.TryParse(p[1], NumberStyles.Float, ci, out var c1)
            || !float.TryParse(p[2], NumberStyles.Float, ci, out var c2) || !int.TryParse(p[3], NumberStyles.Integer, ci, out var f)) return false;
        if (_has && h == _hdg && c1 == _c1 && c2 == _c2 && f == _flags && p[4] == _dme1 && p[5] == _dme2) return false;
        _has = true; _hdg = h; _c1 = c1; _c2 = c2; _flags = f; _dme1 = p[4]; _dme2 = p[5];
        return true;
    }

    // colors mesurats de la captura (la VC és fosca: els grisos, una mica més clars perquè es llegeixin a la pantalla de l'app)
    static readonly Color Body = Color.FromArgb(24, 26, 22), BodyEdge = Color.FromArgb(8, 9, 7), Face = Color.FromArgb(20, 22, 18);
    static readonly Color Mark = Color.FromArgb(150, 160, 175), Tri = Color.FromArgb(78, 86, 90), Lbl = Color.FromArgb(105, 110, 110);
    static readonly Color Needle = Color.FromArgb(140, 156, 172), NeedleDark = Color.FromArgb(30, 34, 38);
    static readonly Color DmeFrame = Color.FromArgb(96, 102, 103), DmeAmber = Color.FromArgb(240, 200, 80), Gold = Color.FromArgb(110, 100, 66);
    static readonly Color Lever = Color.FromArgb(78, 88, 96), LeverHi = Color.FromArgb(120, 130, 138);
    const float Cx = 135, Cy = 197;

    public override void Draw(Graphics g)
    {
        if (!Shown) return;
        const float W = 215, H = 235, X0 = 25, Y0 = 50;
        float s = Math.Min(Bounds.Width / W, Bounds.Height / H);
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(Bounds.X + (Bounds.Width - W * s) / 2f - X0 * s, Bounds.Y + (Bounds.Height - H * s) / 2f - Y0 * s);
        g.ScaleTransform(s, s);

        // cos
        using (var bp = Oh.RoundRect(new RectangleF(X0, Y0, W, H), 9f))
        {
            using (var bb = new LinearGradientBrush(new RectangleF(X0, Y0, W, H), Color.FromArgb(30, 32, 28), Body, 90f)) g.FillPath(bb, bp);
            using var pe = new Pen(BodyEdge, 1.6f); g.DrawPath(pe, bp);
        }
        // "orelles" dels costats (bisell), amb la vora daurada de dalt
        foreach (int sd in new[] { -1, 1 })
        {
            float x0 = sd < 0 ? 27 : 238, x1 = sd < 0 ? 50 : 215;
            var ear = new[] { new PointF(x0, 97), new PointF(x1, 97), new PointF(x1, 158), new PointF(x0, 162) };
            using (var eb = new SolidBrush(Color.FromArgb(30, 32, 28))) g.FillPolygon(eb, ear);
            using var gp = new Pen(Gold, 1.1f);
            g.DrawLine(gp, x0, 97, x1, 97);
        }

        // finestres del DME
        DmeWindow(g, new RectangleF(41, 53, 77, 31), _has ? _dme1 : "");
        DmeWindow(g, new RectangleF(149, 53, 77, 31), _has ? _dme2 : "");
        Oh.Text(g, "DME-1", 80, 89.5f, 8.5f, Lbl, false);
        Oh.Text(g, "DME-2", 187, 89.5f, 8.5f, Lbl, false);
        Dot(g, 133, 63, 3f);
        Dot(g, 65, 117, 4f); Dot(g, 199, 113, 4f);

        // rosa (gira amb el rumb: el rumb queda a dalt)
        using (var fb = new SolidBrush(Face)) g.FillEllipse(fb, Cx - 85, Cy - 85, 170, 170);
        using (var tp = new Pen(Mark, 2.1f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
        using (var tps = new Pen(Mark, 1.5f))
            for (int d = 0; d < 360; d += 5)
            {
                float a = (d - _hdg) * MathF.PI / 180f;
                bool lng = d % 10 == 0;
                float r0 = lng ? 69 : 75, r1 = 83;
                g.DrawLine(lng ? tp : tps, Cx + r0 * MathF.Sin(a), Cy - r0 * MathF.Cos(a), Cx + r1 * MathF.Sin(a), Cy - r1 * MathF.Cos(a));
            }
        for (int d = 0; d < 360; d += 30)
        {
            var s2 = g.Save();
            g.TranslateTransform(Cx, Cy); g.RotateTransform(d - _hdg); g.TranslateTransform(0, -58);
            Oh.Text(g, (d / 10).ToString(CultureInfo.InvariantCulture), 0, 0, d % 90 == 0 ? 16f : 14.5f, Mark, false);
            g.Restore(s2);
        }
        // índexs fixos al voltant de la rosa (el de dalt, més gran)
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45 * MathF.PI / 180f, ri = i == 0 ? 87 : 85, ro = i == 0 ? 99 : 91.5f, hw = i == 0 ? 7.5f : 4.5f;
            float sx = MathF.Sin(a), cy = -MathF.Cos(a), px = MathF.Cos(a), py = MathF.Sin(a);
            var tri = new[] { new PointF(Cx + ri * sx, Cy + ri * cy), new PointF(Cx + ro * sx + hw * px, Cy + ro * cy + hw * py), new PointF(Cx + ro * sx - hw * px, Cy + ro * cy - hw * py) };
            using var tb = new SolidBrush(Tri); g.FillPolygon(tb, tri);
        }
        // botó central (fosc, amb l'anell de punts)
        using (var hb = new SolidBrush(Color.FromArgb(24, 27, 23))) g.FillEllipse(hb, Cx - 27, Cy - 27, 54, 54);
        using (var hp = new Pen(Color.FromArgb(70, 66, 44), 0.9f) { DashStyle = DashStyle.Dot }) g.DrawEllipse(hp, Cx - 27, Cy - 27, 54, 54);

        if (_has)
        {
            // agulles: 2 (doble) a sota, 1 (simple) a sobre; angle a la pantalla = −nav_course·360
            DoubleNeedle(g, -_c2);
            SingleNeedle(g, -_c1);
            using (var cb = new SolidBrush(Color.FromArgb(40, 44, 40))) g.FillEllipse(cb, Cx - 5, Cy - 5, 10, 10);
            // banderes (vermelles) si el FF les mostra
            if ((_flags & 1) != 0) Flag(g, "1", 100, 222);
            if ((_flags & 2) != 0) Flag(g, "2", 170, 222);
            if ((_flags & 4) != 0) Flag(g, "HDG", Cx, 166);
        }

        // VOR (vertical) als costats, ADF a baix
        for (int i = 0; i < 3; i++)
        {
            string ch = "VOR"[i].ToString();
            Oh.Text(g, ch, 37.5f, 200 + i * 11.5f, 9.5f, Lbl, false);
            Oh.Text(g, ch, 230.5f, 200 + i * 11.5f, 9.5f, Lbl, false);
        }
        foreach (var (x, rot) in new[] { (92f, 24f), (180f, -24f) })
        {
            var s3 = g.Save(); g.TranslateTransform(x, 267); g.RotateTransform(rot);
            Oh.Text(g, "ADF", 0, 0, 7.5f, Lbl, false);
            g.Restore(s3);
        }
        // selectors VOR / ADF (palanquetes; el FF no els anima: sempre a VOR)
        foreach (float x in new[] { 37.5f, 229.5f })
        {
            var lv = new[] { new PointF(x - 3.5f, 239), new PointF(x + 3.5f, 239), new PointF(x + 8.5f, 283), new PointF(x - 8.5f, 283) };
            using (var lb = new LinearGradientBrush(new RectangleF(x - 9, 238, 18, 46), LeverHi, Lever, 0f)) g.FillPolygon(lb, lv);
            using (var lp = new Pen(Color.FromArgb(25, 28, 30), 0.9f)) g.DrawPolygon(lp, lv);
        }
        g.Restore(st);
    }

    static void Dot(Graphics g, float x, float y, float r)
    {
        using var b = new SolidBrush(Color.FromArgb(16, 18, 15)); g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        using var p = new Pen(Color.FromArgb(44, 48, 42), 0.8f); g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r);
    }

    static void DmeWindow(Graphics g, RectangleF r, string txt)
    {
        using (var fp = Oh.RoundRect(r, 3f))
        {
            using (var fb = new SolidBrush(DmeFrame)) g.FillPath(fb, fp);
        }
        var win = RectangleF.Inflate(r, -2.2f, -2.2f);
        using (var wb = new SolidBrush(Color.FromArgb(8, 8, 6))) g.FillRectangle(wb, win);
        // 4 xifres i el punt (que va enganxat a la xifra d'abans): "000.9"
        var cells = new List<(char c, bool dp)>();
        foreach (char ch in txt)
        {
            if (ch == '.' && cells.Count > 0) cells[^1] = (cells[^1].c, true);
            else cells.Add((ch, false));
        }
        const int n = 4;
        int start = n - cells.Count;
        var area = RectangleF.Inflate(win, -3f, -3.2f);
        float cw = area.Width / n;
        for (int i = 0; i < n; i++)
        {
            (char c, bool dp) cell = i >= start && i - start < cells.Count ? cells[i - start] : (' ', false);
            OhSeg7.Digit(g, area.X + i * cw, area.Y, cw, area.Height, cell.c, cell.dp, thick: 0.2f, ghost: false, color: DmeAmber);
        }
    }

    static PointF P(float ang, float r) { float a = ang * MathF.PI / 180f; return new PointF(Cx + r * MathF.Sin(a), Cy - r * MathF.Cos(a)); }
    static PointF Off(PointF p, float ang, float d) { float a = ang * MathF.PI / 180f; return new PointF(p.X + d * MathF.Cos(a), p.Y + d * MathF.Sin(a)); }

    /// <summary>Agulla 1: tija plena amb punta de fletxa plena; cua curta amb dues aletes.</summary>
    static void SingleNeedle(Graphics g, float ang)
    {
        var st = g.Save();
        g.TranslateTransform(Cx, Cy); g.RotateTransform(ang);
        var path = new GraphicsPath();
        path.AddPolygon(new[]
        {
            new PointF(0, -80), new PointF(7, -60), new PointF(1.8f, -60), new PointF(1.8f, 66), new PointF(6, 78), new PointF(0, 74),
            new PointF(-6, 78), new PointF(-1.8f, 66), new PointF(-1.8f, -60), new PointF(-7, -60)
        });
        using (var b = new SolidBrush(Needle)) g.FillPath(b, path);
        using (var p = new Pen(NeedleDark, 0.9f)) g.DrawPath(p, path);
        path.Dispose();
        g.Restore(st);
    }

    /// <summary>Agulla 2: dues línies paral·leles amb la punta de fletxa buida; cua oberta.</summary>
    static void DoubleNeedle(Graphics g, float ang)
    {
        var st = g.Save();
        g.TranslateTransform(Cx, Cy); g.RotateTransform(ang);
        using (var shadow = new Pen(NeedleDark, 3.4f))
        using (var p = new Pen(Needle, 1.9f) { LineJoin = LineJoin.Round })
        {
            var head = new[] { new PointF(-4.5f, -52), new PointF(-11, -52), new PointF(0, -81), new PointF(11, -52), new PointF(4.5f, -52) };
            foreach (var pen in new[] { shadow, p })
            {
                g.DrawLine(pen, -4.5f, -52, -4.5f, 70); g.DrawLine(pen, 4.5f, -52, 4.5f, 70);
                g.DrawLines(pen, head);
                g.DrawLine(pen, -4.5f, 70, -9, 79); g.DrawLine(pen, 4.5f, 70, 9, 79);
            }
        }
        g.Restore(st);
    }

    static void Flag(Graphics g, string t, float x, float y)
    {
        float w = t.Length > 1 ? 24 : 12, h = 11;
        using (var b = new SolidBrush(Color.FromArgb(215, 40, 35))) g.FillRectangle(b, x - w / 2, y - h / 2, w, h);
        Oh.Text(g, t, x, y, 8f, Color.White, true);
    }
}

public sealed partial class A320OverheadControl
{
    OhDdrmi? _ddrmi;
    bool _ddrmiShown;
    /// <summary>(FF) Es pinta el DDRMI al forat de sota l'ISIS (FF carregat i opció del menú AUX activada).</summary>
    public bool DdrmiVisible
    {
        get => _ddrmiShown;
        set
        {
            if (_ddrmiShown == value) return;
            _ddrmiShown = value;
            if (_ddrmi != null) { _ddrmi.Shown = value; Redraw(_ddrmi.DirtyBounds); }
        }
    }
    /// <summary>Lectura del DDRMI (text de MIP_DDRMI).</summary>
    void SetDdrmi(string text)
    {
        if (_isOverlay || _ddrmi == null) return;
        if (_ddrmi.SetData(text) && _ddrmi.Shown) Redraw(_ddrmi.DirtyBounds);
    }
}
