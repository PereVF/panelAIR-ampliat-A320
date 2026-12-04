// Peces del panell ATC / TCAS nou (aprovat pel Pere a la URL, 2026-12-03): les dibuixa el codi de A320AtcProposal.cs.
using System.Drawing;

namespace panelAIR1000;

/// <summary>
/// Rotatiu de l'ATC / TCAS: de barra (MODE, SYS, ALT RPTG) o punxegut (TCAS). Meitat esquerra = un pas enrere, dreta = un
/// pas endavant (zones automàtiques, quadrades si no xoquen). Envia "POS:n".
/// </summary>
internal sealed class OhAtcKnob : OhElement, IOhSetIndex, IOhAutoZones
{
    readonly PointF _c; readonly float _r; readonly float[] _angles; readonly bool _pointer;
    public int Index; float _ang;
    /// <summary>Aspecte: 0 = el de l'app (barra / punxegut), 1 = de barra del ToLiss, 2 = el gran del TCAS del ToLiss (r = radi de la base).</summary>
    public int Look;
    public OhAtcKnob(string id, PointF c, float r, float[] angles, int index, bool pointer)
    {
        Id = id; _c = c; _r = r; _angles = angles; Index = index; _pointer = pointer; _ang = angles[index];
        float e = pointer ? r * 1.6f : r;
        Bounds = new RectangleF(c.X - e, c.Y - e, e * 2, e * 2);
    }
    public bool AutoEnabled => true;
    public PointF ZCenter => _c;
    public float ZHeight => (_pointer ? _r * 1.6f : _r) * 2 + 4;
    public float ZMinHalf => (_pointer ? _r * 1.6f : _r) + 2;
    public float AutoHalfW { get; set; }
    RectangleF Zone { get { float h = ZHeight / 2, w = AutoHalfW > 0 ? AutoHalfW : h; return RectangleF.FromLTRB(_c.X - w, _c.Y - h, _c.X + w, _c.Y + h); } }
    public override bool HitTest(PointF p) => Zone.Contains(p);
    public override IEnumerable<RectangleF> HitAreas
    {
        get { var z = Zone; yield return RectangleF.FromLTRB(z.Left, z.Top, _c.X, z.Bottom); yield return RectangleF.FromLTRB(_c.X, z.Top, z.Right, z.Bottom); }
    }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
    public override int State => Index;
    public override bool Animating => Math.Abs(_ang - _angles[Index]) > 0.05f;
    public override void Tick(float dt) => _ang = Approach(_ang, _angles[Index], dt * 300f);
    public override void Tap(PointF p)
    {
        int ni = Math.Clamp(Index + (p.X < _c.X ? -1 : 1), 0, _angles.Length - 1);
        if (ni == Index) return;
        if (Owner.SimDriven) { Owner.RaiseCommand(Id, "POS:" + ni); return; }   // (regla d'or: la posició la confirma l'avió)
        Index = ni; Owner.RaiseCommand(Id, "POS:" + ni); Changed();
    }
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, _angles.Length - 1); if (Index == i) return false; Index = i; return true; }
    public override void Draw(Graphics g)
    {
        if (Look == 1) A320OverheadControl.TlBarKnob(g, _c, _r, _ang);
        else if (Look == 2) A320OverheadControl.TlTcasKnob(g, _c, _ang);
        else if (_pointer) A320OverheadControl.AtcPointerKnob(g, _c, _r, _ang);
        else A320OverheadControl.AtcBarKnob(g, _c, _r, _ang);
    }
}

/// <summary>Serigrafia del panell ATC / TCAS nou (rètols, ratlletes, rètols verticals).</summary>
internal sealed class OhAtcSilk : OhSilk
{
    readonly bool _tl;
    public OhAtcSilk(bool toliss = false) { _tl = toliss; const float k = 0.625f; Bounds = RectangleF.FromLTRB(1396 * k, 1682 * k, 1929 * k, 1930 * k); }
    public override void Draw(Graphics g) { if (_tl) A320OverheadControl.DrawAtcTlSilk(g); else A320OverheadControl.DrawAtcSilk(g); }
}

/// <summary>IDENT: polsador negre dins l'anella (s'enfonsa en prémer). Envia "PUSH".</summary>
internal sealed class OhAtcIdent : OhElement
{
    readonly PointF _c; readonly float _r; float _hold;
    /// <summary>Aspecte del ToLiss (anella serigrafiada i polsador en cúpula).</summary>
    public bool Toliss;
    public OhAtcIdent(string id, PointF c, float r) { Id = id; _c = c; _r = r; Bounds = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2); }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    public override IEnumerable<RectangleF> HitAreas { get { yield return RectangleF.Inflate(Bounds, 4, 4); } }
    public override bool HitTest(PointF p) => RectangleF.Inflate(Bounds, 4, 4).Contains(p);
    public override bool Animating => _hold > 0;
    public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
    public override void Tap(PointF p) { Owner.RaiseCommand(Id, "PUSH"); _hold = 0.18f; Changed(); }
    public override void Draw(Graphics g)
    {
        if (Toliss) { A320OverheadControl.TlIdent(g, _c, _r, _hold > 0); return; }
        A320OverheadControl.AtcIdent(g, _c, _r);
        if (_hold > 0) using (var db = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(db, _c.X - _r * 0.62f, _c.Y - _r * 0.62f, _r * 1.24f, _r * 1.24f);
    }
}

/// <summary>Pantalla del codi ATC (marc amb embut i xifres grises). El simulador hi posa el text amb SetDisplay.</summary>
internal sealed class OhAtcDisplay : OhElement
{
    public string Text; readonly bool _tl;
    public OhAtcDisplay(string id, string text, bool toliss = false)
    {
        Id = id; Text = text; _tl = toliss;
        var a = toliss ? A320OverheadControl.TlP(782, 59) : A320OverheadControl.AtcP(612, 32);
        var b = toliss ? A320OverheadControl.TlP(1130, 276) : A320OverheadControl.AtcP(1031, 183);
        Bounds = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
    }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
    public override void Draw(Graphics g) { if (_tl) A320OverheadControl.TlDisplay(g, Text); else A320OverheadControl.AtcDisplay(g, Text); }
}

/// <summary>Llum ATC FAIL (lent mat; encès, ambre). El simulador l'encén amb SetLight.</summary>
internal sealed class OhAtcLamp : OhElement
{
    readonly PointF _c; readonly float _r; public bool Lit;
    /// <summary>Aspecte del ToLiss (lent ambre fosc).</summary>
    public bool Toliss;
    public OhAtcLamp(string id, PointF c, float r) { Id = id; _c = c; _r = r; Bounds = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2); }
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
    public override int State => Lit ? 1 : 0;
    public override void Draw(Graphics g) { if (Toliss) A320OverheadControl.TlLamp(g, _c, _r, Lit); else A320OverheadControl.AtcLamp(g, _c, _r, Lit); }
}

/// <summary>Serigrafia del panell FLOOD LT PED / AIDS PRINT / DFDR EVENT nou (rètols, fletxa en arc, ratlles, cargols).</summary>
internal sealed class OhLtPedSilk : OhSilk
{
    public OhLtPedSilk() { const float k = 0.625f; Bounds = RectangleF.FromLTRB(1396 * k, 1504 * k, 1929 * k, 1672 * k); }
    public override void Draw(Graphics g) => A320OverheadControl.DrawLtPedSilk(g);
}

/// <summary>Serigrafia del panell FLOOD LT MAIN PNL / INTEG LT nou (rètols, fletxes en arc, cargols).</summary>
internal sealed class OhLtMainSilk : OhSilk
{
    public OhLtMainSilk() { const float k = 0.625f; Bounds = RectangleF.FromLTRB(62 * k, 1504 * k, 595 * k, 1672 * k); }
    public override void Draw(Graphics g) => A320OverheadControl.DrawLtMainSilk(g);
}

/// <summary>Polsador AIDS PRINT / DFDR EVENT (negre, anella de quatre osques): s'enfonsa en prémer i envia "PUSH".</summary>
internal sealed class OhLtButton : OhElement
{
    readonly PointF _c; readonly float _r; float _hold;
    public OhLtButton(string id, PointF c, float r) { Id = id; _c = c; _r = r; Bounds = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2); }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    public override bool Animating => _hold > 0;
    public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
    public override void Tap(PointF p) { Owner.RaiseCommand(Id, "PUSH"); _hold = 0.18f; Changed(); }
    public override void Draw(Graphics g) => A320OverheadControl.LtGuardedButton(g, _c, _r, _hold > 0);
}

/// <summary>Tecla quadrada negra del teclat ATC del ToLiss (captura del Pere, 2026-12-04): s'enfonsa en prémer i envia "PUSH".</summary>
internal sealed class OhTlKey : OhElement
{
    readonly PointF _c; readonly float _h; readonly string _label; float _hold;
    public OhTlKey(string id, PointF c, float half, string label) { Id = id; _c = c; _h = half; _label = label; Bounds = new RectangleF(c.X - half, c.Y - half, half * 2, half * 2); }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
    public override bool Animating => _hold > 0;
    public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
    public override void Tap(PointF p) { _hold = 0.16f; Owner.RaiseCommand(Id, "PUSH"); Changed(); }
    public override void Draw(Graphics g) => A320OverheadControl.TlKey(g, _c, _h, _label, _hold > 0);
}