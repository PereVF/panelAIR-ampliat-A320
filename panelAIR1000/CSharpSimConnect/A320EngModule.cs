// Mòdul ENG MASTER del panell principal (botó ENG MASTER): el panell ENG del pedestal (ENG MASTER 1 i 2, MODE i
// FIRE / FAULT), dibuixat amb les coordenades del pedestal i portat al seu rectangle (Box), com els mòduls FLAP i
// SPEED BRAKE. Els elements són els mateixos del pedestal (mateixos id): el panell principal els registra perquè les
// posicions i els llums del simulador hi arribin, i les ordres van a l'avió igual que des del pedestal.
using System.Drawing;

namespace panelAIR1000;

internal sealed class OhEngModule : OhElement, IOhModule
{
    const float K = 0.625f;
    public readonly OhElement[] Parts;
    readonly OhPanel _plate;
    readonly List<OhSilk> _silk = new();
    public readonly RectangleF Src;
    public static float Ratio => s_ratio;
    static float s_ratio = 1.4f;
    RectangleF _box;
    public RectangleF Box
    {
        get => _box;
        set { float h = value.Height > 0 ? value.Height : value.Width / Ratio; _box = new RectangleF(value.X, value.Y, h * Ratio, h); Bounds = RectangleF.Inflate(_box, 6, 6); }
    }
    public bool Shown, Calib;
    public bool IsShown => Shown;
    public float Aspect => Ratio;
    public OhElement Elem => this;
    OhElement? _pressed;

    public OhEngModule(string id)
    {
        Id = id;
        RectangleF R(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * K, y0 * K, x1 * K, y1 * K);
        void Lb(string t, float x, float y, float size) => _silk.Add(new OhLabel(t, x * K, y * K, size, Oh.Silk, true));
        // el mateix que el pedestal (BuildPedestal, panell ENG)
        var ry = new[] { 1713 * K, 1928 * K };
        _plate = new OhPanel(R(799, 1683, 1185, 1956), Array.Empty<float>(), Array.Empty<float>(), 1.5f, 2.5f, ry, ry);
        Lb("ENG", 1003, 1700, 15f);
        Lb("MASTER 1", 917, 1702, 9f); Lb("MASTER 2", 1095, 1702, 9f);
        Lb("ON", 850, 1748, 9f); Lb("OFF", 852, 1800, 9f);
        Lb("ON", 1158, 1748, 9f); Lb("OFF", 1158, 1800, 9f);
        Lb("MODE", 997, 1783, 9f); Lb("NORM", 997, 1798, 9f);
        Lb("CRANK", 920, 1834, 9f); Lb("IGN", 1062, 1815, 9f); Lb("START", 1066, 1830, 9f);
        _silk.Add(new OhArcDial(995 * K, 1886 * K, 60 * K, -55, 55, new float[] { -50, 0, 50 }, false));
        Lb("1", 880, 1932, 10f); Lb("2", 1110, 1932, 10f);
        var mode = new OhKnob("PED_ENG_MODE", 995 * K, 1886 * K, 30f, 1, new float[] { -50, 0, 50 }, KnobStyle.Pointer)
        { ZoneHalfWidth = 1.5f, ZoneUp = 1.1f, ZoneDown = 1.3f };
        Parts = new OhElement[]
        {
            new OhAnnunciator("PED_ENG_FIRE_1", R(848, 1846, 912, 1914), "FIRE", "FAULT"),
            new OhAnnunciator("PED_ENG_FIRE_2", R(1078, 1846, 1142, 1914), "FIRE", "FAULT"),
            mode,
            new OhEngMaster("PED_ENG_MASTER_1", R(865, 1714, 965, 1788), "1"),
            new OhEngMaster("PED_ENG_MASTER_2", R(1043, 1714, 1143, 1788), "2"),
        };
        foreach (var p in Parts) p.Host = this;
        Src = _plate.Bounds;
        s_ratio = Src.Width / Src.Height;
    }

    float Sc => _box.Width / Src.Width;
    PointF ToSrc(PointF p) => new(Src.X + (p.X - _box.X) / Sc, Src.Y + (p.Y - _box.Y) / Sc);
    RectangleF ToBox(RectangleF r) => new(_box.X + (r.X - Src.X) * Sc, _box.Y + (r.Y - Src.Y) * Sc, r.Width * Sc, r.Height * Sc);
    OhElement? PartAt(PointF p) { var s = ToSrc(p); for (int i = Parts.Length - 1; i >= 0; i--) if (Parts[i].HitTest(s)) return Parts[i]; return null; }

    public override RectangleF DirtyBounds => Bounds;
    public override bool HitTest(PointF p) => Shown && PartAt(p) != null;
    public override IEnumerable<RectangleF> HitAreas { get { if (Shown) foreach (var e in Parts) foreach (var r in e.HitAreas) yield return ToBox(r); } }
    public override int ZoneSign(int index)
    {
        foreach (var e in Parts)
        {
            int n = e.HitAreas.Count();
            if (index < n) return e.ZoneSign(index);
            index -= n;
        }
        return 0;
    }
    public override int State => 0;
    public override bool Animating => Parts.Any(e => e.Animating);
    public override void Tick(float dt) { foreach (var e in Parts) if (e.Animating) e.Tick(dt); }
    public override void Tap(PointF p) => PartAt(p)?.Tap(ToSrc(p));
    public override void PressStart(PointF p) { _pressed = PartAt(p); _pressed?.PressStart(ToSrc(p)); }
    public override void PressEnd() { _pressed?.PressEnd(); _pressed = null; }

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
        foreach (var e in Parts) e.Draw(g);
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
