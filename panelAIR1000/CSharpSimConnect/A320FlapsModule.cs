// Mòdul FLAPS del panell principal (botó FLAP): el mòdul de flaps del pedestal fet simètric (la dreta és el mirall de
// l'esquerra, perímetre i cargols) i el rètol FLAPS en vertical entre els dos cargols petits de la dreta.
// Disseny: disseny/flaps-switch. Es dibuixa amb les coordenades del pedestal i es porta al seu rectangle del panell
// principal (Box), que es pot moure i redimensionar amb F12 sense canviar la proporció.
using System.Drawing;

namespace panelAIR1000;

/// <summary>Mòdul del panell principal que es pot moure i redimensionar amb F12 (sense canviar la proporció).</summary>
/// <summary>Solid (Pere 2026-12-14): la planxa del mòdul, opaca. El que queda a sota no es pot tocar ni s'hi veuen les àrees.</summary>
internal interface IOhModule { RectangleF Box { get; set; } bool IsShown { get; } float Aspect { get; } OhElement Elem { get; } RectangleF Solid { get; }
    /// <summary>El que tapa de la pantalla que té a sota: la caixa sencera, si no és que el mòdul ho afina (planxa i palanca).</summary>
    IEnumerable<RectangleF> Covers { get { yield return Box; } } }

internal sealed class OhFlapsModule : OhElement, IOhDraggable, IOhModule, IOhCloseCorner
{
    /// <summary>Cantonada de dalt a la dreta de la planxa (creu de tancar).</summary>
    public PointF CloseCorner { get { var b = ToBox(RectangleF.Inflate(_plate.Bounds, -3, -3)); return new(b.Right, b.Top); } }
    const float K = 0.625f;   // px de referència del pedestal → unitats del pedestal
    /// <summary>La palanca de flaps (la mateixa del pedestal, en coordenades del pedestal; Host = aquest mòdul).</summary>
    public readonly OhFlapsLever Lever;
    readonly OhPanel _plate;
    readonly OhSilk[] _silk;
    /// <summary>Rectangle del mòdul en coordenades del pedestal (placa + pom de la palanca a dalt de tot).</summary>
    public readonly RectangleF Src;
    public static float Ratio => s_ratio;   // amplada / alçada
    static float s_ratio = 0.6f;
    RectangleF _box;
    /// <summary>Rectangle del mòdul al panell principal (sempre amb la proporció de Src).</summary>
    public RectangleF Box
    {
        get => _box;
        set { float h = value.Height > 0 ? value.Height : value.Width / Ratio; _box = new RectangleF(value.X, value.Y, h * Ratio, h); Bounds = RectangleF.Inflate(_box, 6, 6); }
    }
    public bool Shown;
    public bool IsShown => Shown;
    public RectangleF Solid => ToBox(RectangleF.Inflate(_plate.Bounds, -3, -3));
    /// <summary>La planxa i la columna del pom: el buit que queda a banda i banda del pom no tapa la pantalla (última línia de l'ND).</summary>
    public IEnumerable<RectangleF> Covers
    {
        get
        {
            var lv = ToBox(RectangleF.Inflate(Lever.TopGrip, 2, 2)); float top = Solid.Top - 3 * Sc;
            yield return RectangleF.FromLTRB(_box.Left, top, _box.Right, _box.Bottom);
            yield return RectangleF.FromLTRB(Math.Max(_box.Left, lv.Left), _box.Top, Math.Min(_box.Right, lv.Right), top);
        }
    }
    public float Aspect => Ratio;
    public OhElement Elem => this;

    public OhFlapsModule(string id, string leverId)
    {
        Id = id;
        RectangleF R(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * K, y0 * K, x1 * K, y1 * K);
        // pedestal: Pp(1154, 1975, 1690, 2336, lc 2025/2305, rc 2025/2305); palanca a R(1204, 2030, 1364, 2322) (centre 1284).
        // Aquí la vora dreta és el mirall de l'esquerra respecte del centre de la palanca: 2·1284 − 1154 = 1414.
        Lever = new OhFlapsLever(leverId, R(1204, 2030, 1364, 2322), new[] { 2046f, 2108f, 2166f, 2230f, 2292f }.Select(y => y * K).ToArray(),
                                 new[] { "0", "1", "2", "3", "FULL" }, 112 * K, 128 * K) { Host = this };
        var y2 = new[] { 2025 * K, 2305 * K };
        _plate = new OhPanel(R(1154, 1975, 1414, 2336), Array.Empty<float>(), Array.Empty<float>(), 1.5f, 2.5f, y2, y2);
        _silk = new OhSilk[]
        {
            new OhScrew(PedScrewKind.Plus, 1183 * K, 2080 * K, 6.2f), new OhScrew(PedScrewKind.Plus, 1183 * K, 2220 * K, 6.2f),
            new OhScrew(PedScrewKind.Plus, 1385 * K, 2080 * K, 6.2f), new OhScrew(PedScrewKind.Plus, 1385 * K, 2220 * K, 6.2f),
            new OhVText("FLAPS", 1385 * K, 2150 * K, 13f),
        };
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

    public override void Draw(Graphics g)
    {
        if (!Shown || _box.Width <= 0) return;
        var st = g.Save();
        g.TranslateTransform(_box.X, _box.Y);
        g.ScaleTransform(Sc, Sc);
        g.TranslateTransform(-Src.X, -Src.Y);
        float ps = Oh.PixelScale; Oh.PixelScale = ps * Sc;   // (gruixos mínims de línia: escala real de pantalla)
        _plate.Draw(g);
        foreach (var s in _silk) s.Draw(g);
        Lever.Draw(g);
        Oh.PixelScale = ps;
        g.Restore(st);
        if (Calib)
        {
            // (F12) marc taronja per moure'l i cantonada de baix a la dreta per canviar-ne la mida
            float w = 2f / MathF.Max(0.01f, ps), hs = MathF.Max(_box.Width, _box.Height) * 0.12f;
            using var pe = new Pen(Color.FromArgb(230, 255, 140, 0), w) { DashPattern = new[] { 4f, 3f } };
            g.DrawRectangle(pe, _box.X, _box.Y, _box.Width, _box.Height);
            using var hb = new SolidBrush(Color.FromArgb(200, 255, 140, 0));
            g.FillPolygon(hb, new[] { new PointF(_box.Right, _box.Bottom - hs), new PointF(_box.Right, _box.Bottom), new PointF(_box.Right - hs, _box.Bottom) });
        }
    }
    /// <summary>(F12) Es mostra el marc per moure'l i redimensionar-lo.</summary>
    public bool Calib;
}
