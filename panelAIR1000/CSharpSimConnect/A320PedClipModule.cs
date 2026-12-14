// (Pere 2026-12-04) Mòduls del panell principal fets amb un tros del pedestal tal qual: RMP 1 (botó COM1), RMP 2 (botó
// COM2) i la palanca del PARKING BRK sense el RUD TRIM (botó PARK BRK). Les peces són les mateixes que construeix el
// pedestal (es construeix un pedestal de mostra i se n'agafen les que cauen dins el rectangle Src): mateixos id, el panell
// principal les registra perquè les posicions, els llums i les pantalles del simulador hi arribin, i les ordres van a
// l'avió igual que des del pedestal. Es dibuixen amb les coordenades del pedestal i es porten al rectangle Box, com els
// mòduls ENG MASTER i ECAM CP; es mouen i es redimensionen amb F12.
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

/// <summary>Mòdul el rectangle del qual va més amunt que la planxa (p.ex. pel pom de la palanca): on va la creu de tancar.</summary>
internal interface IOhCloseCorner { PointF CloseCorner { get; } }

/// <summary>
/// (Pere 2026-12-04) Creu blanca de tancar a la cantonada de dalt a la dreta de cada mòdul del pedestal que es mostra al
/// panell principal (TH, FLAP, SPD BRK, ENG MSTR, ECAM CP, PARK BRK, COM1, COM2): tocar-la amaga el mòdul, com el seu botó.
/// És un sol element per sobre de tots els mòduls.
/// </summary>
internal sealed class OhModuleCloser : OhElement
{
    // (Pere 2026-12-04: un 25% més petita que la primera, de radi 10, i transparent; la zona de toc es manté de 15)
    // (Pere 2026-12-04: la creu dins d'un quadrat que no surt del mòdul: el quadrat toca la cantonada per dins)
    const float R = 7.5f;   // mig costat del quadrat (unitats lògiques del panell principal)
    const float HitHalf = 15f;
    const float Inset = 1.5f;   // marge entre el quadrat i la vora del mòdul
    readonly Func<IEnumerable<IOhModule>> _mods;
    readonly Action<IOhModule> _close;
    readonly Func<float> _scale;
    /// <param name="scale">unitats lògiques d'aquest control per cada unitat del panell principal (perquè es vegi igual de gran)</param>
    public OhModuleCloser(string id, Func<IEnumerable<IOhModule>> mods, Action<IOhModule> close, Func<float>? scale = null)
    {
        Id = id; _mods = mods; _close = close; _scale = scale ?? (() => 1f);
        Bounds = new RectangleF(-10000, -10000, 20000, 20000);   // (es dibuixa sempre: les creus es mouen amb els mòduls)
    }
    float Sc { get { float s = _scale(); return s > 0.01f ? s : 1f; } }
    /// <summary>Centre de la creu: el quadrat a la cantonada de dalt a la dreta (de la planxa, si el mòdul la diu), per dins.</summary>
    PointF C(IOhModule m)
    {
        var k = m is IOhCloseCorner cc ? cc.CloseCorner : new PointF(m.Box.Right, m.Box.Top);
        float d = (R + Inset) * Sc;
        return new(k.X - d, k.Y + d);
    }
    IOhModule? At(PointF p)
    {
        foreach (var m in _mods())
            if (m.IsShown && m.Box.Width > 0) { var c = C(m); float hr = HitHalf * Sc; if (Math.Abs(p.X - c.X) <= hr && Math.Abs(p.Y - c.Y) <= hr) return m; }
        return null;
    }
    public override RectangleF DirtyBounds => Bounds;
    public override bool HitTest(PointF p) => At(p) != null;
    public override IEnumerable<RectangleF> HitAreas
    {
        get { foreach (var m in _mods()) if (m.IsShown && m.Box.Width > 0) { var c = C(m); float hr = HitHalf * Sc; yield return new RectangleF(c.X - hr, c.Y - hr, hr * 2, hr * 2); } }
    }
    public override void Tap(PointF p) { if (At(p) is IOhModule m) _close(m); }
    public override void Draw(Graphics g)
    {
        float sc = Sc, r = R * sc;
        foreach (var m in _mods())
        {
            if (!m.IsShown || m.Box.Width <= 0) continue;
            var c = C(m);
            var sq = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
            // (transparent: es veu el panell a través)
            using (var bb = new SolidBrush(Color.FromArgb(70, 18, 20, 24))) g.FillRectangle(bb, sq);
            using (var rp = new Pen(Color.FromArgb(120, 255, 255, 255), 0.9f * sc)) g.DrawRectangle(rp, sq.X, sq.Y, sq.Width, sq.Height);
            float a = r * 0.5f;
            using var xp = new Pen(Color.FromArgb(150, 255, 255, 255), 1.7f * sc) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(xp, c.X - a, c.Y - a, c.X + a, c.Y + a);
            g.DrawLine(xp, c.X - a, c.Y + a, c.X + a, c.Y - a);
        }
    }
}

/// <summary>(Mòdul MCDU) Rectangle fix de la MCDU sencera, només perquè hi vagi la creu de tancar.</summary>
internal sealed class OhFixedModule : IOhModule
{
    public OhFixedModule(RectangleF box) => Box = box;
    public RectangleF Box { get; set; }
    public bool IsShown => true;
    public RectangleF Solid => Box;
    public float Aspect => Box.Width / Math.Max(1f, Box.Height);
    public OhElement Elem => null!;
}

internal sealed class OhPedClipModule : OhElement, IOhModule
{
    public readonly OhElement[] Parts;
    readonly OhSilk[] _silk;
    readonly OhSilk? _plate;
    /// <summary>Tros del pedestal que es mostra (unitats lògiques del pedestal).</summary>
    public readonly RectangleF Src;
    readonly float _ratio;
    RectangleF _box;
    public RectangleF Box
    {
        get => _box;
        set { float h = value.Height > 0 ? value.Height : value.Width / _ratio; _box = new RectangleF(value.X, value.Y, h * _ratio, h); Bounds = RectangleF.Inflate(_box, 6, 6); }
    }
    public bool Shown, Calib;
    public bool IsShown => Shown;
    public RectangleF Solid => _box;
    public float Aspect => _ratio;
    public OhElement Elem => this;
    OhElement? _pressed;

    /// <param name="plate">planxa pròpia del mòdul (null = la del pedestal, si cau dins Src, ja és a <paramref name="silk"/>)</param>
    public OhPedClipModule(string id, RectangleF src, OhSilk? plate, IEnumerable<OhSilk> silk, IEnumerable<OhElement> parts)
    {
        Id = id; Src = src; _plate = plate;
        _silk = silk.ToArray();
        Parts = parts.ToArray();
        foreach (var p in Parts) p.Host = this;
        _ratio = Src.Width / Src.Height;
    }

    /// <summary>Peces (elements) del pedestal el centre de les quals cau dins <paramref name="src"/>.</summary>
    public static List<OhElement> TakeParts(IEnumerable<OhElement> els, RectangleF src) =>
        els.Where(e => src.Contains(e.Bounds.X + e.Bounds.Width / 2, e.Bounds.Y + e.Bounds.Height / 2)).ToList();
    /// <summary>Serigrafia (i planxes) del pedestal que caben senceres dins <paramref name="src"/>.</summary>
    public static List<OhSilk> TakeSilk(IEnumerable<OhSilk> silk, RectangleF src)
    {
        var lim = RectangleF.Inflate(src, 3.5f, 3.5f);   // (la planxa té els límits 3 més grans que el rectangle)
        return silk.Where(s => lim.Contains(s.Bounds)).ToList();
    }

    /// <summary>Desplaçament d'una peça només dins el mòdul (unitats lògiques del pedestal; el pedestal no canvia).</summary>
    public readonly Dictionary<OhElement, PointF> Shift = new();
    PointF Off(OhElement e) => Shift.TryGetValue(e, out var o) ? o : PointF.Empty;

    float Sc => _box.Width / Src.Width;
    PointF ToSrc(PointF p) => new(Src.X + (p.X - _box.X) / Sc, Src.Y + (p.Y - _box.Y) / Sc);
    /// <summary>Punt del mòdul → coordenades pròpies de la peça (sense el seu desplaçament).</summary>
    PointF ToPart(OhElement e, PointF p) { var s = ToSrc(p); var o = Off(e); return new(s.X - o.X, s.Y - o.Y); }
    RectangleF ToBox(RectangleF r) => new(_box.X + (r.X - Src.X) * Sc, _box.Y + (r.Y - Src.Y) * Sc, r.Width * Sc, r.Height * Sc);
    RectangleF ToBox(OhElement e, RectangleF r) { var o = Off(e); r.Offset(o.X, o.Y); return ToBox(r); }
    OhElement? PartAt(PointF p) { for (int i = Parts.Length - 1; i >= 0; i--) if (Parts[i].HitTest(ToPart(Parts[i], p))) return Parts[i]; return null; }

    public override RectangleF DirtyBounds => Bounds;
    public override bool HitTest(PointF p) => Shown && _box.Contains(p) && PartAt(p) != null;
    public override IEnumerable<RectangleF> HitAreas
    {
        get
        {
            if (!Shown) yield break;
            foreach (var e in Parts) foreach (var r in e.HitAreas) { var b = ToBox(e, r); b.Intersect(_box); if (b.Width > 0 && b.Height > 0) yield return b; }
        }
    }
    public override int ZoneSign(int index)
    {
        // (el mateix ordre que HitAreas, amb les zones que queden fora del mòdul descomptades)
        foreach (var e in Parts)
        {
            int zi = -1;
            foreach (var r in e.HitAreas)
            {
                zi++;
                var b = ToBox(e, r); b.Intersect(_box);
                if (b.Width <= 0 || b.Height <= 0) continue;
                if (index-- == 0) return e.ZoneSign(zi);
            }
        }
        return 0;
    }
    public override int State => 0;
    public override bool Animating => Parts.Any(e => e.Animating);
    public override void Tick(float dt) { foreach (var e in Parts) if (e.Animating) e.Tick(dt); }
    public override void Tap(PointF p) { if (PartAt(p) is OhElement e) e.Tap(ToPart(e, p)); }
    public override void PressStart(PointF p) { _pressed = PartAt(p); _pressed?.PressStart(ToPart(_pressed, p)); }
    public override void PressEnd() { _pressed?.PressEnd(); _pressed = null; }

    public override void Draw(Graphics g)
    {
        if (!Shown || _box.Width <= 0) return;
        var st = g.Save();
        g.TranslateTransform(_box.X, _box.Y);
        g.ScaleTransform(Sc, Sc);
        g.TranslateTransform(-Src.X, -Src.Y);
        // (el que sobresurt de la planxa, com l'ombra del pom, no surt del mòdul)
        g.SetClip(Src, CombineMode.Intersect);
        float ps = Oh.PixelScale; Oh.PixelScale = ps * Sc;
        _plate?.Draw(g);
        foreach (var s in _silk) s.Draw(g);
        foreach (var e in Parts)
        {
            var o = Off(e);
            if (o.IsEmpty) { e.Draw(g); continue; }
            var es = g.Save(); g.TranslateTransform(o.X, o.Y); e.Draw(g); g.Restore(es);
        }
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
