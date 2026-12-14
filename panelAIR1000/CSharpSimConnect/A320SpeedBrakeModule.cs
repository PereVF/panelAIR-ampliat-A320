// Mòdul SPEED BRAKE del panell principal (en preparació): el mòdul del pedestal amb la banda dreta intacta (perímetre i
// cargols) i l'esquerra en mirall; les escales RET / 1/2 / FULL a tots dos costats com al pedestal i el rètol
// SPEED BRAKE en vertical a la banda esquerra. Es dibuixa amb les coordenades del pedestal i es porta al seu
// rectangle (Box), com el mòdul FLAP.
using System.Drawing;

namespace panelAIR1000;

internal sealed class OhSpeedBrakeModule : OhElement, IOhDraggable, IOhModule, IOhCloseCorner
{
    /// <summary>Cantonada de dalt a la dreta de la planxa (creu de tancar).</summary>
    public PointF CloseCorner { get { var b = ToBox(RectangleF.Inflate(_plate.Bounds, -3, -3)); return new(b.Right, b.Top); } }
    const float K = 0.625f;
    /// <summary>Rètol: 0 = lletres apilades (una columna), 1 = paraules girades (de dalt a baix).</summary>
    public static int TextMode = 0;   // (Pere: lletres apilades)
    public readonly OhSpeedBrake Lever;
    readonly OhPanel _plate;
    readonly List<OhSilk> _silk = new();
    public readonly RectangleF Src;
    public static float Ratio => s_ratio;
    static float s_ratio = 0.7f;
    RectangleF _box;
    public RectangleF Box
    {
        get => _box;
        set { float h = value.Height > 0 ? value.Height : value.Width / Ratio; _box = new RectangleF(value.X, value.Y, h * Ratio, h); Bounds = RectangleF.Inflate(_box, 6, 6); }
    }
    public bool Shown, Calib;
    public bool IsShown => Shown;
    public RectangleF Solid => ToBox(RectangleF.Inflate(_plate.Bounds, -3, -3));
    public float Aspect => Ratio;
    public OhElement Elem => this;
    // pedestal: Pp(272, 1966, 797, 2330, lc 2015/2290, rc 2030/2290), ranura al centre x = 672.
    // Aquí la banda esquerra és el mirall de la dreta: 2·672 − 797 = 547.
    const float Cx = 672, Left = 2 * Cx - 797;

    public OhSpeedBrakeModule(string id, string leverId)
    {
        Id = id;
        RectangleF R(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * K, y0 * K, x1 * K, y1 * K);
        PointF Pt(float x, float y) => new(x * K, y * K);
        var ry = new[] { 2030 * K, 2290 * K };
        _plate = new OhPanel(R(Left, 1966, 797, 2330), Array.Empty<float>(), Array.Empty<float>(), 1.5f, 2.5f, ry, ry);
        // cargols de ranura: els dos de la dreta del pedestal i el seu mirall a l'esquerra
        foreach (float x in new[] { 767f, 2 * Cx - 767 })
        {
            _silk.Add(new OhScrew(PedScrewKind.Slot, x * K, 2110 * K, 6.2f));
            _silk.Add(new OhScrew(PedScrewKind.Slot, x * K, 2218 * K, 6.2f));
        }
        _silk.Add(new OhBoxLabel("GND SPLRS ARMED", Cx * K, 1993 * K, 9f, Oh.Silk));
        const float sbY0 = 1970, sbY1 = 2170, sbEntry = 76.2f;
        float yRet = sbY0 + sbEntry, yFull = sbY1 + sbEntry, yHalf = (yRet + yFull) / 2;
        void Wl(params float[] xy) { var p = new PointF[xy.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = Pt(xy[2 * i], xy[2 * i + 1]); _silk.Add(new OhLine(Oh.Silk, 1.3f, p)); }
        foreach (int sg in new[] { -1, 1 })
        {
            float X(float d) => Cx + sg * d;
            Wl(X(40), 2010, X(40), yRet, X(45), yRet, X(45), yFull, X(31), yFull);
            Wl(X(45), yHalf, X(32), yHalf);
            Wl(X(45), (yRet + yHalf) / 2, X(36), (yRet + yHalf) / 2);
            Wl(X(45), (yHalf + yFull) / 2, X(36), (yHalf + yFull) / 2);
            _silk.Add(new OhArrow(X(40) * K, 2008 * K, -90, 3.2f, Oh.Silk));
            _silk.Add(new OhLabel("RET", X(70) * K, yRet * K, 11f, Oh.Silk, true));
            _silk.Add(new OhLabel("1/2", X(65) * K, yHalf * K, 11f, Oh.Silk, true));
            _silk.Add(new OhLabel("FULL", X(71) * K, yFull * K, 11f, Oh.Silk, true));
        }
        Lever = new OhSpeedBrake(leverId, Cx * K, 2015 * K, 2290 * K, 26 * K, sbY0 * K, sbY1 * K, 92 * K, 92 * K) { Host = this };
        var pl = _plate.Bounds;
        Src = RectangleF.FromLTRB(pl.Left, MathF.Min(pl.Top, Lever.Bounds.Top - 2), pl.Right, MathF.Max(pl.Bottom, Lever.Bounds.Bottom));
        s_ratio = Src.Width / Src.Height;
    }

    float Sc => _box.Width / Src.Width;
    PointF ToSrc(PointF p) => new(Src.X + (p.X - _box.X) / Sc, Src.Y + (p.Y - _box.Y) / Sc);
    RectangleF ToBox(RectangleF r) => new(_box.X + (r.X - Src.X) * Sc, _box.Y + (r.Y - Src.Y) * Sc, r.Width * Sc, r.Height * Sc);

    public override RectangleF DirtyBounds => Bounds;
    public override bool HitTest(PointF p) => Shown && Lever.HitTest(ToSrc(p));
    public override IEnumerable<RectangleF> HitAreas { get { if (Shown) foreach (var r in Lever.HitAreas) yield return ToBox(r); } }
    public override int State => Lever.State;
    public override bool Animating => Lever.Animating;
    public override void Tick(float dt) => Lever.Tick(dt);
    public override void Tap(PointF p) => Lever.Tap(ToSrc(p));
    public override void PressStart(PointF p) => Lever.PressStart(ToSrc(p));
    public override void PressEnd() => Lever.PressEnd();
    public bool Grabbing => Shown && Lever.Grabbing;
    public void DragTo(PointF p) => Lever.DragTo(ToSrc(p));

    /// <summary>Rètol SPEED BRAKE vertical a la banda esquerra (entre la vora i l'escala de l'esquerra).</summary>
    static void DrawTitle(Graphics g)
    {
        float x = (Left + 13) * K, yc = 2160 * K;
        if (TextMode == 0)
        {
            const string t = "SPEED BRAKE"; const float size = 10f, step = size * 1.08f;
            float y0 = yc - (t.Length - 1) * step / 2f;
            for (int i = 0; i < t.Length; i++) if (t[i] != ' ') Oh.Text(g, t[i].ToString(), x, y0 + i * step, size, Oh.Silk);
        }
        else
        {
            var st = g.Save();
            g.TranslateTransform(x, yc); g.RotateTransform(90);
            Oh.Text(g, "SPEED BRAKE", 0, 0, 11f, Oh.Silk);
            g.Restore(st);
        }
    }

    public override void Draw(Graphics g)
    {
        if (!Shown || _box.Width <= 0) return;
        var st = g.Save();
        g.TranslateTransform(_box.X, _box.Y);
        g.ScaleTransform(Sc, Sc);
        g.TranslateTransform(-Src.X, -Src.Y);
        float ps = Oh.PixelScale; Oh.PixelScale = ps * Sc;
        _plate.Draw(g);
        foreach (var s in _silk) s.Draw(g);
        DrawTitle(g);
        Lever.Draw(g);
        Oh.PixelScale = ps;
        g.Restore(st);
        if (Calib)
        {
            float w = 2f / MathF.Max(0.01f, ps), hs = MathF.Max(_box.Width, _box.Height) * 0.12f;
            using var pe = new Pen(Color.FromArgb(230, 255, 140, 0), w) { DashPattern = new[] { 4f, 3f } };
            g.DrawRectangle(pe, _box.X, _box.Y, _box.Width, _box.Height);
            using var hb = new SolidBrush(Color.FromArgb(200, 255, 140, 0));
            g.FillPolygon(hb, new[] { new PointF(_box.Right, _box.Bottom - hs), new PointF(_box.Right, _box.Bottom), new PointF(_box.Right - hs, _box.Bottom) });
        }
    }
}
