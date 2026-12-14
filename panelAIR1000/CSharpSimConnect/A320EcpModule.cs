// Mòdul ECAM CP del panell principal (botó ECAM CP): les tecles de l'ECAM del pedestal (T.O CONFIG, EMER CANC, pàgines,
// ALL, CLR, STS, RCL), dibuixades amb les coordenades del pedestal i portades al seu rectangle (Box), com el mòdul ENG
// MASTER. Sense la columna de tapes cegues de la dreta (com la captura de referència del Pere, 2026-12-02). Els elements
// tenen els mateixos id que els del pedestal: el panell principal els registra perquè els llums del simulador hi arribin.
using System.Drawing;

namespace panelAIR1000;

internal sealed class OhEcpModule : OhElement, IOhModule
{
    const float K = 0.625f;
    public readonly OhElement[] Parts;
    readonly OhPanel _plate;
    readonly List<OhSilk> _silk = new();
    public readonly RectangleF Src;
    public static float Ratio => s_ratio;
    static float s_ratio = 1.6f;
    RectangleF _box;
    public RectangleF Box
    {
        get => _box;
        set { float h = value.Height > 0 ? value.Height : value.Width / Ratio; _box = new RectangleF(value.X, value.Y, h * Ratio, h); Bounds = RectangleF.Inflate(_box, 6, 6); }
    }
    public bool Shown, Calib;
    public bool IsShown => Shown;
    public RectangleF Solid => _box;
    public float Aspect => Ratio;
    public OhElement Elem => this;
    OhElement? _pressed;
    OhElement? _guarded;   // tecla dins d'una tapa (EMER CANC)

    public OhEcpModule(string id)
    {
        Id = id;
        RectangleF R(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * K, y0 * K, x1 * K, y1 * K);
        // (Pere 2026-12-02, com la seva captura) planxa just al voltant de les tecles, sense cargols als laterals: marge de
        // 5 a l'esquerra i a la dreta, i només el cargol "+" de dalt, al forat entre T.O CONFIG i EMER CANC
        const float X0 = 845 - 25.2f - 5, X1 = 845 + 5 * 68 + 25.2f + 5;
        _plate = new OhPanel(R(X0, 288, X1, 553), Array.Empty<float>(), Array.Empty<float>(), 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>());
        _silk.Add(new OhScrew(PedScrewKind.Plus, 1070 * K, 300 * K, 6.2f));
        string?[,] grid =
        {
            { "", "T.O|CONFIG", "", null, "EMER|CANC", null },
            { "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL" },
            { "APU", "COND", "DOOR", "WHEEL", "F/CTL", "ALL" },
            { "CLR", "", "STS", "RCL", "", "CLR" }
        };
        float[] gy = { 325, 393, 455, 516 };
        string[] page = { "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL", "APU", "COND", "DOOR", "WHEEL", "F/CTL", "STS" };
        var keys = new List<OhElement>();
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 6; c++)
            {
                var s = grid[r, c];
                if (s == null) continue;
                float x = 845 + c * 68, y = gy[r];
                if (s == "") { _silk.Add(new OhBlankCap(R(x - 25.2f, y - 20, x + 25.2f, y + 20))); continue; }
                // (el mateix que BuildPedestal, panell de control de l'ECAM)
                var parts = s.Split('|');
                string kid = "PED_ECP_" + parts[0].Replace("/", "").Replace(".", "") + (parts.Length > 1 ? parts[1] : "") + (s == "CLR" ? (c == 0 ? "_L" : "_R") : "");
                bool isPage = page.Contains(s);
                var kk = new OhKey(kid, R(x - 25.2f, y - 20, x + 25.2f, y + 20), parts[0])
                {
                    Label2 = parts.Length > 1 ? parts[1] : null, MaxText = 11f, Momentary = !isPage,
                    Mip = true, LedColor = Color.FromArgb(255, 222, 168),
                    Red = s == "EMER|CANC", Bezel = s == "CLR" || s == "STS",   // (EMER CANC sense bisell: Pere 2026-12-08)
                };
                if (isPage || s == "CLR" || s == "ALL" || s == "RCL" || s == "T.O|CONFIG") { kk.Led = true; kk.LedWide = true; }   // (EMER CANC: sense barreta, s'il·lumina tota la cara)
                if (isPage) kk.Group = "ECAM_PAGE";
                keys.Add(kk);
                // (Pere 2026-12-08) tapa de l'EMER CANC, com la del pedestal (mateix id: PED_ECP_EMERCANC_GUARD). Amagada fins
                // que es carrega un dels A320 (tots 5 en tenen). La tecla la dibuixa la tapa (no es dibuixa dues vegades).
                if (s == "EMER|CANC")
                {
                    var eg = new OhGuard(kk, Color.FromArgb(170, 180, 190), 38) { HingeLeft = true, OpenDeg = 85f, Hidden = true, SimConfirmed = true };
                    keys.Add(eg);
                    _guarded = kk;
                }
            }
        Parts = keys.ToArray();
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
    public override int ZoneSign(int index) => 0;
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
        foreach (var e in Parts) if (e != _guarded) e.Draw(g);   // (l'EMER CANC la dibuixa la seva tapa)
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
