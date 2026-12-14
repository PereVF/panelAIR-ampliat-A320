// Peces del RADAR (WX) nou (aprovat pel Pere a la URL, 2026-12-02): les dibuixa el codi de A320WxProposal.cs.
using System.Drawing;

namespace panelAIR1000;

/// <summary>Element amb posicions que el simulador pot fixar (SetPosition) sense enviar cap ordre.</summary>
internal interface IOhSetIndex { bool SetIndex(int index); }

/// <summary>
/// Rotatiu amb zones esquerra / dreta automàtiques: el panell (AutoZones) els dona l'amplada de cada meitat, quadrada si
/// no xoca amb res. ZCenter = centre, ZHeight = alçada de les zones, ZMinHalf = amplada mínima de cada meitat.
/// </summary>
internal interface IOhAutoZones
{
    bool AutoEnabled { get; }
    PointF ZCenter { get; }
    float ZHeight { get; }
    float ZMinHalf { get; }
    float AutoHalfW { get; set; }
}

/// <summary>Serigrafia del radar nou (cargols, rètols i escales).</summary>
internal sealed class OhWxSilk : OhSilk
{
    public OhWxSilk() { const float k = 0.625f; Bounds = RectangleF.FromLTRB(62 * k, 1682 * k, 595 * k, 1930 * k); }
    public override void Draw(Graphics g) => A320OverheadControl.DrawWxSilk(g);
}

/// <summary>
/// Rotatiu del radar (faldó amb l'osca en U i pom estriat; MODE amb el punt i la cua). L'osca apunta a la posició.
/// Meitat esquerra = un pas enrere, meitat dreta = un pas endavant; envia "POS:n".
/// </summary>
internal sealed class OhWxKnob : OhElement, IOhSetIndex, IOhAutoZones
{
    public bool AutoEnabled => true;
    public PointF ZCenter => _c;
    public float ZHeight => _rs * 2.16f;
    public float ZMinHalf => _rs * 1.08f;
    public float AutoHalfW { get; set; }
    readonly PointF _c; readonly float _rs, _rk, _rt; readonly float[] _angles; readonly bool _mode;
    public int Index; float _ang;
    /// <summary>(FlightFactor carregat) angles propis del FF; si és null, els de sempre.</summary>
    public float[]? FfAngles;
    /// <summary>(Fenix carregat) angles propis del Fenix; si és null, els de sempre.</summary>
    public float[]? FxAngles;
    /// <summary>Hi ha el Fenix carregat (A320OverheadControl.SetWxFenix).</summary>
    public static bool Fenix;
    float[] A => OhWxToggle.Ff && FfAngles != null ? FfAngles : Fenix && FxAngles != null ? FxAngles : _angles;
    public OhWxKnob(string id, PointF c, float rs, float rk, float rt, float[] angles, int index, bool mode)
    {
        Id = id; _c = c; _rs = rs; _rk = rk; _rt = rt; _angles = angles; Index = index; _mode = mode; _ang = angles[index];
        Bounds = new RectangleF(c.X - rs, c.Y - rs, rs * 2, rs * 2);
    }
    RectangleF Zone { get { float h = _rs * 1.08f, w = AutoHalfW > 0 ? AutoHalfW : h; return RectangleF.FromLTRB(_c.X - w, _c.Y - h, _c.X + w, _c.Y + h); } }
    public override bool HitTest(PointF p) => Zone.Contains(p);
    public override IEnumerable<RectangleF> HitAreas
    {
        get { var z = Zone; yield return RectangleF.FromLTRB(z.Left, z.Top, _c.X, z.Bottom); yield return RectangleF.FromLTRB(_c.X, z.Top, z.Right, z.Bottom); }
    }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, _rs * 0.16f + 3, _rs * 0.16f + 3);
    public override int State => Index;
    public override bool Animating => Math.Abs(_ang - A[Index]) > 0.05f;
    public override void Tick(float dt) => _ang = Approach(_ang, A[Index], dt * 120f);   // a poc a poc: que es vegi girar l'estriat
    public override void Tap(PointF p)
    {
        int ni = Math.Clamp(Index + (p.X < _c.X ? -1 : 1), 0, _angles.Length - 1);
        if (ni == Index) return;
        if (Owner.SimDriven) { Owner.RaiseCommand(Id, "POS:" + ni); return; }   // (regla d'or: la posició la confirma l'avió)
        Index = ni; Owner.RaiseCommand(Id, "POS:" + ni); Changed();
    }
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, _angles.Length - 1); if (Index == i) return false; Index = i; return true; }
    public override void Draw(Graphics g) => A320OverheadControl.WxSkirtKnob(g, _c, _rs, _rk, _rt, _ang, _mode);
}

/// <summary>
/// Interruptor de palanca del radar (bola cromada, coll cònic). n = 2: 0 esquerra, 1 dreta (un toc el canvia);
/// n = 3 (SYS): 0 esquerra (1), 1 al mig (OFF), 2 dreta (2), tocant a l'esquerra o a la dreta del centre. Envia "POS:n".
/// </summary>
internal sealed class OhWxToggle : OhElement, IOhSetIndex
{
    readonly PointF _c; readonly float _rb; readonly int _n;
    public int Index; float _d;
    public OhWxToggle(string id, PointF c, float rb, int n, int index)
    {
        Id = id; _c = c; _rb = rb; _n = n; Index = index; _d = Dir;
        Bounds = RectangleF.FromLTRB(c.X - rb * 1.8f, c.Y - rb * 1.25f, c.X + rb * 1.8f, c.Y + rb * 1.25f);
    }
    /// <summary>Hi ha el FlightFactor carregat (A320OverheadControl.SetWxFf).</summary>
    public static bool Ff;
    /// <summary>(MULTISCAN, GCS, PWS) al FF no fan res: palanca quieta al mig, sense zona de toc ni ordres.</summary>
    public bool FfFrozen;
    bool Frozen => Ff && FfFrozen;
    public override bool HitTest(PointF p) => !Frozen && base.HitTest(p);
    float Dir => Frozen ? 0 : Index * 2f / (_n - 1) - 1f;
    public override IEnumerable<RectangleF> HitAreas
    {
        get { if (Frozen) yield break; var z = Bounds; yield return RectangleF.FromLTRB(z.Left, z.Top, _c.X, z.Bottom); yield return RectangleF.FromLTRB(_c.X, z.Top, z.Right, z.Bottom); }
    }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, _rb * 0.2f + 3, _rb * 0.6f + 3);
    public override int State => Index;
    /// <summary>(GCS) palanca amb molla: un toc la porta a OFF (0) i torna sola a AUTO (1) al cap de SpringTime; envia
    /// "POS:0" i, en tornar, "POS:1". (Fenix: polsador momentani; ToLiss: "WX_GCS_HoldToOff".)</summary>
    public bool Spring;
    bool SpringOn => Spring && A320OverheadControl.OvhdSim != 1;   // (al FBW el GCS és un interruptor normal, sense molla)
    const float SpringTime = 0.35f;
    float _spring;
    public override bool Animating => Math.Abs(_d - Dir) > 0.001f || _spring > 0;
    public override void Tick(float dt)
    {
        _d = Approach(_d, Dir, dt * 9f);
        if (_spring > 0 && (_spring -= dt) <= 0) { _spring = 0; if (Index != 1) { Index = 1; Owner.RaiseCommand(Id, "POS:1"); Changed(); } }
    }
    public override void Tap(PointF p)
    {
        if (Frozen) return;
        if (SpringOn) { if (Index == 1) { Index = 0; Owner.RaiseCommand(Id, "POS:0"); } _spring = SpringTime; Changed(); return; }
        int ni = _n == 2 ? 1 - Index : Math.Clamp(Index + (p.X < _c.X ? -1 : 1), 0, _n - 1);
        if (ni == Index) return;
        if (Owner.SimDriven) { Owner.RaiseCommand(Id, "POS:" + ni); return; }   // (regla d'or: la posició la confirma l'avió)
        Index = ni; Owner.RaiseCommand(Id, "POS:" + ni); Changed();
    }
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, _n - 1); if (Index == i) return false; Index = i; return true; }
    public override void Draw(Graphics g) => A320OverheadControl.WxToggle(g, _c, _rb, _d);
}
