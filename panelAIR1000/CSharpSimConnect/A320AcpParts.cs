// Peces de l'ACP nou (aprovat pel Pere a la URL, 2026-12-02): les dibuixa el codi de A320AcpProposal.cs.
using System.Drawing;

namespace panelAIR1000;

/// <summary>Tecla de l'ACP: CALL / MECH / ATT / PA (llum de tres ratlles i rètol apagat) o VOICE / RESET (rètol blanc gruixut).</summary>
internal sealed class OhAcpKey : OhElement
{
    public readonly string Label; readonly string? _small; readonly bool _text;
    /// <summary>Llum encès (tecles CALL: verd; VOICE: la llegenda ON).</summary>
    public bool Lit;
    /// <summary>VOICE: es queda encesa / apagada a cada toc (sense simulador); la resta, polsadors.</summary>
    public bool Toggle;
    float _hold;
    public OhAcpKey(string id, RectangleF r, string label, bool text = false, string? small = null) { Id = id; Bounds = r; Label = label; _text = text; _small = small; }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    public override int State => Lit ? 1 : 0;
    public override bool Animating => _hold > 0;
    public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
    public override void Tap(PointF p)
    {
        Owner.RaiseCommand(Id, "PUSH");
        if (Toggle && !Owner.SimDriven) Lit = !Lit;
        _hold = 0.16f; Changed();
    }
    public override void Draw(Graphics g)
    {
        var r = _hold > 0 ? RectangleF.Inflate(Bounds, -0.4f, -0.4f) : Bounds;
        if (_text) A320OverheadControl.AcpTextKey(g, r, Label, _small, Lit);
        else A320OverheadControl.AcpCallKey(g, r, Label, Lit);
        if (_hold > 0) using (var db = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillRectangle(db, r);
    }
}

/// <summary>Rotatiu de volum de l'ACP: es toca per estirar-lo (encès: la cara s'il·lumina) o empènyer-lo.</summary>
internal sealed class OhAcpVol : OhElement, IOhSetIndex
{
    readonly PointF _c; public bool Out; float _o;
    public OhAcpVol(string id, PointF c) { Id = id; _c = c; Bounds = new RectangleF(c.X - 13.5f, c.Y - 13.5f, 27, 27); }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
    public override int State => Out ? 1 : 0;
    public override bool Animating => Math.Abs(_o - (Out ? 1 : 0)) > 0.001f;
    public override void Tick(float dt) => _o = Approach(_o, Out ? 1 : 0, dt * 9f);
    public override void Tap(PointF p) { Out = !Out; Owner.RaiseCommand(Id, Out ? "ON" : "OFF"); Changed(); }
    /// <summary>Estat llegit del simulador (1 = estirat); true si ha canviat.</summary>
    public bool SetIndex(int i) { bool v = i == 1; if (Out == v) return false; Out = v; return true; }
    public override void Draw(Graphics g) => A320OverheadControl.AcpVolKnob(g, _c, _o > 0.5f);
}

/// <summary>Palanca INT / RAD de l'ACP (vista de front): 0 INT, 1 al mig, 2 RAD. Tocar a dalt la puja, a baix la baixa.</summary>
internal sealed class OhAcpIntRad : OhElement, IOhSetIndex
{
    readonly PointF _c; public int Index = 1; float _p;
    public OhAcpIntRad(string id, PointF c) { Id = id; _c = c; Bounds = new RectangleF(c.X - 12, c.Y - 16, 24, 32); _p = 0; }
    public override RectangleF DirtyBounds => new(_c.X - 14, _c.Y - 18, 28, 36);
    public override int State => Index;
    float Target => Index - 1;
    public override bool Animating => Math.Abs(_p - Target) > 0.001f;
    public override void Tick(float dt) => _p = Approach(_p, Target, dt * 8f);
    public override void Tap(PointF p)
    {
        int ni = Math.Clamp(Index + (p.Y < _c.Y ? -1 : 1), 0, 2);
        if (ni == Index) return;
        Index = ni; Owner.RaiseCommand(Id, "POS:" + ni); Changed();
    }
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, 2); if (Index == i) return false; Index = i; return true; }
    public override void Draw(Graphics g) => A320OverheadControl.AcpIntRad(g, _c, _p);
}

/// <summary>Serigrafia del PA: "– PA –" i el requadre de la tecla (coordenades de referència del pedestal, desplaçades dx).</summary>
internal sealed class OhAcpPaSilk : OhSilk
{
    readonly float _dx;
    public OhAcpPaSilk(float dx) { _dx = dx; const float k = 0.625f; Bounds = RectangleF.FromLTRB((436 + dx) * k, 1344 * k, (541 + dx) * k, 1398 * k); }
    public override void Draw(Graphics g)
    {
        const float k = 0.625f;
        PointF P(float x, float y) => new((x + _dx) * k, y * k);
        Oh.Text(g, "PA", (458 + _dx) * k, 1371 * k, 9f, Oh.Silk);
        using var sp = new Pen(Oh.Silk, 1.0f);
        g.DrawLine(sp, P(440, 1371), P(446.5f, 1371));
        g.DrawLine(sp, P(468.5f, 1371), P(473.5f, 1371));
        using var fp = Oh.RoundRect(RectangleF.FromLTRB((473.5f + _dx) * k, 1346.5f * k, (538.5f + _dx) * k, 1395.5f * k), 2.2f);
        g.DrawPath(sp, fp);
    }
}
