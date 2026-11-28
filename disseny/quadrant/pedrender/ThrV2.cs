using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;

/// <summary>
/// Quadrant de gasos, segona prova (només URL), peça a peça. Cada pas és un bloc amb interruptor: THR2="1" activa el pas 1;
/// sense el pas, es dibuixa exactament el codi de l'app (per reflexió), així es pot revertir sol.
///  pas 1: tambors laterals i cos central (forma de barril, volum, gra metàl·lic)
/// </summary>
static class ThrV2
{
    public static HashSet<int> Steps = new();
    static bool S(int n) => Steps.Contains(n);
    static Type OhT = null!, ThrT = null!;
    static Color PlateA, PlateB, PlateHi, PlateLo, Frame;
    const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags IF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Color Col(string n) => (Color)(OhT.GetProperty(n, SF)?.GetValue(null) ?? OhT.GetField(n, SF)!.GetValue(null)!);
    public static void Init(Assembly asm)
    {
        OhT = asm.GetType("panelAIR1000.Oh")!; ThrT = asm.GetType("panelAIR1000.OhThrottle")!;
        PlateA = Col("PlateA"); PlateB = Col("PlateB"); PlateHi = Col("PlateHi"); PlateLo = Col("PlateLo"); Frame = Col("Frame");
    }
    static object? ThrS(string m, params object[] a) => ThrT.GetMethod(m, SF)!.Invoke(null, a);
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

    public static void Quadrant(Graphics g, object thr)
    {
        var tt = thr.GetType();
        var bounds = (RectangleF)(tt.GetProperty("Bounds", IF)?.GetValue(thr) ?? tt.GetField("Bounds", IF)!.GetValue(thr)!);
        float sc = bounds.Height / 830f;
        float posL = (float)tt.GetField("PosL", IF)!.GetValue(thr)!, posR = (float)tt.GetField("PosR", IF)!.GetValue(thr)!;
        bool linked = (bool)tt.GetField("Linked", IF)!.GetValue(thr)!;
        var st = g.Save();
        g.TranslateTransform(bounds.X + (bounds.Width - 451 * sc) / 2f, bounds.Y + 110 * sc);
        g.ScaleTransform(sc, sc);
        if (S(1)) Barrel(g); else tt.GetMethod("Housing", IF)!.Invoke(thr, new object[] { g });
        ThrS("Channel", g, 90f, 190f); ThrS("Channel", g, 258f, 358f);
        ThrS("Scale", g);
        ThrS("Marks", g, -1); ThrS("Marks", g, 1);
        ThrS("FootBar", g);
        ThrS("Padlock", g, linked);
        ThrS("Lever", g, 140f, posL, -1); ThrS("Lever", g, 308f, posR, 1);
        g.Restore(st);
    }

    // ═════════ pas 1: barril (tambors laterals + cos central) ═════════
    const float BX0 = 8, BX1 = 443, BY0 = 12, BY1 = 716, Bulge = 9, Arch = 7;
    // contorn del barril: costats bombats cap enfora, dalt i baix lleugerament arquejats
    static GraphicsPath BarrelPath(float inset = 0)
    {
        var pts = new List<PointF>();
        int n = 48;
        float x0 = BX0 + inset, x1 = BX1 - inset, y0 = BY0 + inset, y1 = BY1 - inset;
        for (int i = 0; i <= n; i++) { float t = i / (float)n; pts.Add(new PointF(x0 + (x1 - x0) * t, y0 - Arch * MathF.Sin(MathF.PI * t) + Arch)); }          // dalt
        for (int i = 0; i <= n; i++) { float t = i / (float)n; pts.Add(new PointF(x1 + Bulge * MathF.Sin(MathF.PI * t), y0 + Arch + (y1 - y0 - 2 * Arch) * t)); } // dreta
        for (int i = 0; i <= n; i++) { float t = i / (float)n; pts.Add(new PointF(x1 - (x1 - x0) * t, y1 + Arch * MathF.Sin(MathF.PI * t) - Arch)); }          // baix
        for (int i = 0; i <= n; i++) { float t = i / (float)n; pts.Add(new PointF(x0 - Bulge * MathF.Sin(MathF.PI * t), y1 - Arch - (y1 - y0 - 2 * Arch) * t)); } // esquerra
        var p = new GraphicsPath(); p.AddPolygon(pts.ToArray()); return p;
    }
    // vora interior de cada tambor (on es troba amb el cos central): lleugerament corbada
    static PointF[] DrumEdge(int side, float y0, float y1)
    {
        var a = new PointF[41];
        for (int i = 0; i <= 40; i++) { float t = i / 40f, y = y0 + (y1 - y0) * t, x = 89 - 3 * MathF.Sin(MathF.PI * t); a[i] = new PointF(side < 0 ? x : 451 - x, y); }
        return a;
    }
    static TextureBrush? _grain;
    static TextureBrush Grain()
    {
        if (_grain != null) return _grain;
        var bmp = new Bitmap(96, 96, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var rnd = new Random(31);
        for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++)
            {
                int n = rnd.Next(-1, 2) * rnd.Next(0, 9);
                bmp.SetPixel(x, y, n >= 0 ? Color.FromArgb(n, 255, 255, 255) : Color.FromArgb(-n * 2, 0, 0, 0));
            }
        // fibres verticals molt suaus (raspallat)
        using (var gg = Graphics.FromImage(bmp))
            for (int i = 0; i < 40; i++) { int x = rnd.Next(96); using var p = new Pen(Color.FromArgb(rnd.Next(2, 6), rnd.Next(2) == 0 ? Color.White : Color.Black), 1); gg.DrawLine(p, x, 0, x, 95); }
        _grain = new TextureBrush(bmp) { WrapMode = WrapMode.Tile };
        _grain.ScaleTransform(0.5f, 0.5f);
        return _grain;
    }
    static void Barrel(Graphics g)
    {
        // marc fosc i ombra al voltant
        using (var outer = BarrelPath(-5)) using (var b = new SolidBrush(Frame)) g.FillPath(b, outer);
        using var body = BarrelPath();
        using (var b = VG(BY0, BY1, (0, PlateA), (1, PlateB))) g.FillPath(b, body);
        // volum horitzontal: tambors (clars al mig de la franja, foscos a la vora exterior), solc fosc entre tambor i cos, cos amb llum suau
        using (var b = HG(BX0 - Bulge, BX1 + Bulge,
                   (0f, Color.FromArgb(190, 0, 0, 0)), (0.035f, Color.FromArgb(70, 0, 0, 0)), (0.10f, A(120, PlateHi)), (0.16f, A(30, PlateHi)), (0.195f, Color.FromArgb(110, 0, 0, 0)),
                   (0.23f, A(50, PlateHi)), (0.5f, A(90, PlateHi)), (0.77f, A(40, PlateHi)),
                   (0.805f, Color.FromArgb(110, 0, 0, 0)), (0.84f, A(20, PlateHi)), (0.90f, A(100, PlateHi)), (0.965f, Color.FromArgb(80, 0, 0, 0)), (1f, Color.FromArgb(200, 0, 0, 0))))
            g.FillPath(b, body);
        // volum vertical del cilindre: fosc a dalt i a baix, llum cap al 40 %
        using (var b = VG(BY0, BY1, (0, Color.FromArgb(90, 0, 0, 0)), (0.1f, Color.FromArgb(10, 0, 0, 0)), (0.4f, A(80, PlateHi)), (0.75f, A(20, PlateHi)), (0.92f, Color.FromArgb(30, 0, 0, 0)), (1, Color.FromArgb(100, 0, 0, 0))))
            g.FillPath(b, body);
        // gra metàl·lic
        var st = g.Save(); g.SetClip(body, CombineMode.Intersect); g.FillPath(Grain(), body); g.Restore(st);
        // solcs entre els tambors i el cos central
        foreach (int side in new[] { -1, 1 })
        {
            var e = DrumEdge(side, BY0 + 10, BY1 - 10);
            using (var p = new Pen(Color.FromArgb(150, 10, 14, 18), 2.4f)) g.DrawLines(p, e);
            using (var p = new Pen(A(90, PlateHi), 1.2f)) g.DrawLines(p, e.Select(q => new PointF(q.X - side * 2f, q.Y)).ToArray());
        }
        using (var p = new Pen(PlateLo, 2f)) g.DrawPath(p, body);
        using (var p = new Pen(A(120, PlateHi), 1.2f)) g.DrawPath(p, BarrelPath(2));
    }
}
