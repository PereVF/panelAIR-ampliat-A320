// Peces de l'ACP nou (aprovat pel Pere a la URL, 2026-12-02): les dibuixa el codi de A320AcpProposal.cs.
using System.Drawing;

namespace panelAIR1000;

/// <summary>Tecla de l'ACP: CALL / MECH / ATT / PA (llum de tres ratlles i rètol apagat) o VOICE / RESET (rètol blanc gruixut).</summary>
internal sealed class OhAcpKey : OhElement, IOhSetIndex
{
    /// <summary>(FF, Pere 2026-12-10) VOICE enclavat al simulador: queda enfonsada (SetIndex 1) fins que el simulador la treu.</summary>
    bool _in;
    public bool SetIndex(int index) { bool n = index == 1; if (n == _in) return false; _in = n; return true; }
    public readonly string Label; readonly string? _small; readonly bool _text;
    /// <summary>Llum encès (tecles CALL: verd; VOICE: la llegenda ON).</summary>
    public bool Lit;
    /// <summary>Rètol CALL / MECH / ATT encès (ambre: una trucada que arriba). El simulador el fixa amb SetLight("id#CALL").</summary>
    public bool CallLit;
    /// <summary>VOICE: es queda encesa / apagada a cada toc (sense simulador); la resta, polsadors.</summary>
    public bool Toggle;
    /// <summary>(A320neo v2, 2026-12-14) tecla sense les ratlles del llum (PA de l'ACP de l'overhead).</summary>
    public bool NoBars;
    float _hold;
    public OhAcpKey(string id, RectangleF r, string label, bool text = false, string? small = null) { Id = id; Bounds = r; Label = label; _text = text; _small = small; }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    /// <summary>ToLiss: VOICE, RESET i PA hi són inoperatives (Pere 2026-12-04): a l'app tampoc no es poden prémer.</summary>
    public static bool InopVoiceResetPa;
    bool Inop => InopVoiceResetPa && (Label == "VOICE" || Label == "RESET" || Id.EndsWith("_PA"));
    public override bool HitTest(PointF p) => !Inop && base.HitTest(p);
    public override IEnumerable<RectangleF> HitAreas => Inop ? Array.Empty<RectangleF>() : base.HitAreas;
    public override int State => Lit ? 1 : 0;
    public override bool Animating => _hold > 0;
    public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
    public override void Tap(PointF p)
    {
        Owner.RaiseCommand(Id, "PUSH");
        if (!Owner.SimDriven) { if (Toggle) Lit = !Lit; else if (!_text && Label != "") Owner.AcpSelectTx(this); }   // (sense simulador: la tecla de transmissió triada s'encén)
        _hold = 0.16f; Changed();
    }
    public override void Draw(Graphics g)
    {
        bool down = _hold > 0 || _in;
        var r = down ? RectangleF.Inflate(Bounds, -0.4f, -0.4f) : Bounds;
        if (_text) A320OverheadControl.AcpTextKey(g, r, Label, _small, Lit, A320OverheadControl.OvhdSim == 4);
        else A320OverheadControl.AcpCallKey(g, r, Label, Lit, CallLit, !NoBars);
        if (down) using (var db = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillRectangle(db, r);
    }
}

/// <summary>
/// Rotatiu de volum de l'ACP. Tres zones: a dalt = estirar-lo (s'il·lumina i es fa més gran: escolta) o empènyer-lo; a
/// sota, esquerra = baixa el volum i dreta = el puja. Envia "ON" / "OFF" i "VOL:n" (n = 0 … 20, passos de 0,05).
/// El simulador fixa l'estat amb SetIndex (1 = estirat) i el volum amb SetVol.
/// </summary>
internal sealed class OhAcpVol : OhElement, IOhSetIndex
{
    public const int Steps = 20;
    readonly PointF _c; public bool Out; float _o;
    public int Vol = Steps / 2; float _rot;
    // zones fixades pel Pere a la URL (2026-12-02), respecte del centre de la roda (y + = avall): a dalt, el mig
    // (estirar / empènyer); a sota, esquerra (−) i dreta (+)
    static readonly RectangleF ZL = RectangleF.FromLTRB(-19f, 4f, -0.25f, 23.25f);
    static readonly RectangleF ZC = RectangleF.FromLTRB(-12f, -19.75f, 12f, 2.75f);
    static readonly RectangleF ZR = RectangleF.FromLTRB(0.25f, 4f, 19f, 23.25f);
    RectangleF At(RectangleF z) => new(_c.X + z.X * _s, _c.Y + z.Y * _s, z.Width * _s, z.Height * _s);
    /// <summary>Escala (1 = la del pedestal; l'ACP de l'overhead del Fenix és el mateix, més petit).</summary>
    readonly float _s = 1f;
    public OhAcpVol(string id, PointF c, float s = 1f) { Id = id; _c = c; _s = s; Bounds = new RectangleF(c.X - 13.5f * s, c.Y - 13.5f * s, 27 * s, 27 * s); _rot = Angle(Vol); }
    /// <summary>Recorregut del pom (graus des de dalt, horari): FBW / Fenix de −135° (37 min, volum 0) a +135° (22 min); el
    /// ToLiss el té girat, de 47 min (−78°) a 32 min (+192°): 270°, com el seu dataref (Pere, 2026-12-04). L'app el canvia en connectar-se al ToLiss.</summary>
    public static float AngMin = -135f, AngMax = 135f;
    static float Angle(int v) => AngMin + (AngMax - AngMin) * v / Steps;
    public override bool HitTest(PointF p) => At(ZL).Contains(p) || At(ZC).Contains(p) || At(ZR).Contains(p);
    public override IEnumerable<RectangleF> HitAreas { get { yield return At(ZL); yield return At(ZC); yield return At(ZR); } }
    public override int ZoneSign(int index) => index == 0 ? -1 : index == 2 ? 1 : 0;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 6 * _s, 6 * _s);
    public override int State => Out ? 1 : 0;
    public override bool Animating => Math.Abs(_o - (Out ? 1 : 0)) > 0.001f || Math.Abs(_rot - Angle(Vol)) > 0.05f;
    public override void Tick(float dt) { _o = Approach(_o, Out ? 1 : 0, dt * 9f); _rot = Approach(_rot, Angle(Vol), dt * 120f); }
    public override void Tap(PointF p)
    {
        // REGLA D'OR: amb simulador, estirat / empès i volum només canvien quan l'avió ho confirma (SetIndex / SetVol);
        // si l'avió no té aquest rotatiu (p.ex. HF, INT, CAB al FBW), no es mou ni s'encén.
        bool sim = Owner.SimDriven;
        if (At(ZC).Contains(p)) { Owner.RaiseCommand(Id, Out ? "OFF" : "ON"); if (!sim) { Out = !Out; Changed(); } return; }
        int dir = At(ZL).Contains(p) ? -1 : At(ZR).Contains(p) ? 1 : 0;
        if (dir == 0) return;
        int nv = Math.Clamp(Vol + dir, 0, Steps);
        if (nv == Vol) return;
        Owner.RaiseCommand(Id, "VOL:" + nv);
        if (!sim) { Vol = nv; Changed(); }
    }
    /// <summary>Posa el pom a l'angle del volum actual (després de canviar AngMin / AngMax).</summary>
    public void SnapAngle() => _rot = Angle(Vol);
    /// <summary>Estat llegit del simulador (1 = estirat); true si ha canviat.</summary>
    public bool SetIndex(int i) { bool v = i == 1; if (Out == v) return false; Out = v; return true; }
    /// <summary>Volum llegit del simulador (0 … 20); true si ha canviat.</summary>
    /// <summary>Llum llegida del simulador (Fenix ACP3: I_ASP3_x_REC); null = s'encén amb l'estirat.</summary>
    public bool? LitSim;
    public bool SetVol(int v) { v = Math.Clamp(v, 0, Steps); if (Vol == v) return false; Vol = v; return true; }
    public override void Draw(Graphics g)
    {
        // estirat: el pom puja cap a l'observador (un 14 % més gran) i la cara s'il·lumina
        float s = (1f + 0.14f * _o) * _s;
        var st = g.Save();
        g.TranslateTransform(_c.X, _c.Y); g.ScaleTransform(s, s); g.TranslateTransform(-_c.X, -_c.Y);
        A320OverheadControl.AcpVolKnob(g, _c, LitSim ?? _o > 0.5f, _rot);
        g.Restore(st);
    }
}

/// <summary>Palanca INT / RAD de l'ACP (vista de front): 0 INT, 1 al mig, 2 RAD. Tocar a dalt la puja, a baix la baixa.</summary>
internal sealed class OhAcpIntRad : OhElement, IOhSetIndex
{
    readonly PointF _c; public int Index = 1; float _p; readonly float _s = 1f;
    public OhAcpIntRad(string id, PointF c, float s = 1f) { Id = id; _c = c; _s = s; Bounds = new RectangleF(c.X - 12 * s, c.Y - 16 * s, 24 * s, 32 * s); _p = 0; }
    public override RectangleF DirtyBounds => new(_c.X - 14 * _s, _c.Y - 18 * _s, 28 * _s, 36 * _s);
    public override int State => Index;
    float Target => Index - 1;
    public override bool Animating => Math.Abs(_p - Target) > 0.001f;
    public override void Tick(float dt) => _p = Approach(_p, Target, dt * 8f);
    /// <summary>ToLiss: només INT i RAD (sense posició al mig); cada toc, a qualsevol punt, la canvia (Pere 2026-12-04).</summary>
    public static bool TwoPos;
    public override void Tap(PointF p)
    {
        int ni = TwoPos ? (Index == 0 ? 2 : 0) : Math.Clamp(Index + (p.Y < _c.Y ? -1 : 1), 0, 2);
        if (ni == Index) return;
        Owner.RaiseCommand(Id, "POS:" + ni);
        if (!Owner.SimDriven) { Index = ni; Changed(); }   // (regla d'or: amb simulador, la posició la confirma l'avió)
    }
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, 2); if (Index == i) return false; Index = i; return true; }
    /// <summary>Posa la palanca directament a la posició, sense animació (renders de la proposta).</summary>
    public void Snap(int i) { Index = Math.Clamp(i, 0, 2); _p = Target; }
    public override void Draw(Graphics g)
    {
        if (_s == 1f) { A320OverheadControl.AcpIntRad(g, _c, _p); return; }
        var st = g.Save();
        g.TranslateTransform(_c.X, _c.Y); g.ScaleTransform(_s, _s); g.TranslateTransform(-_c.X, -_c.Y);
        A320OverheadControl.AcpIntRad(g, _c, _p);
        g.Restore(st);
    }
}

/// <summary>Serigrafia del PA: "– PA –" i el requadre de la tecla (coordenades de referència del pedestal, desplaçades dx).</summary>
internal sealed class OhAcpPaSilk : OhSilk
{
    // punt de referència (x, y) del pedestal → (x · k + ox, y · k + oy)
    readonly float _ox, _oy, _k, _s;
    public OhAcpPaSilk(float dx) : this(dx * 0.625f, 0f, 0.625f) { }
    /// <summary>A qualsevol lloc i mida (l'ACP de l'overhead del Fenix): k = escala de referència, s = k / 0,625.</summary>
    public OhAcpPaSilk(float ox, float oy, float k)
    {
        _ox = ox; _oy = oy; _k = k; _s = k / 0.625f;
        Bounds = RectangleF.FromLTRB(436 * k + ox, 1344 * k + oy, 541 * k + ox, 1398 * k + oy);
    }
    public override void Draw(Graphics g)
    {
        PointF P(float x, float y) => new(x * _k + _ox, y * _k + _oy);
        var pa = P(458, 1371);
        Oh.Text(g, "PA", pa.X, pa.Y, 9f * _s, Oh.Silk);
        using var sp = new Pen(Oh.Silk, 1.0f * _s);
        g.DrawLine(sp, P(440, 1371), P(446.5f, 1371));
        g.DrawLine(sp, P(468.5f, 1371), P(473.5f, 1371));
        PointF a = P(473.5f, 1346.5f), b = P(538.5f, 1395.5f);
        using var fp = Oh.RoundRect(RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y), 2.2f * _s);
        g.DrawPath(sp, fp);
    }
}
