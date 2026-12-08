// (Pere 2026-12-08) panell WXR de l'A320neo v2 d'MSFS (iniBuilds), fet a partir de la seva captura (678 × 295 px). Només
// amb el v2: SetWxV2 el posa en lloc del radar de l'app (com el XPDR / TCAS del ToLiss). Planxa i DZUS de l'app (els DZUS
// de la planxa cauen on la captura té els cargols); rotatius de l'ATC de l'app (de barra i punxegut).
// Posicions mesurades a la captura i passades a unitats de referència del pedestal:
// x = 62 + (px − 7)·0,829, y = 1682 + (py − 12)·0,899 (× 0,625 per passar a unitats lògiques).
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    internal static PointF W2P(float px, float py) => new((62f + (px - 7f) * 0.829f) * PedK, (1682f + (py - 12f) * 0.899f) * PedK);
    internal const float W2L = 0.86f * PedK;   // px de la captura → unitats lògiques (mides)

    // centres (px de la captura)
    internal static readonly PointF W2CptC = new(137.5f, 112.5f), W2FoC = new(522, 100), W2GainC = new(331, 220);
    internal static readonly PointF W2ElCptC = new(140, 220), W2ElFoC = new(522, 212), W2LeverC = new(356, 55);
    internal static readonly RectangleF W2TurbKey = RectangleF.FromLTRB(244, 126, 307, 165), W2HzdKey = RectangleF.FromLTRB(351, 126, 416, 165);
    internal static readonly RectangleF W2TurbLed = RectangleF.FromLTRB(255, 96, 297, 111), W2HzdLed = RectangleF.FromLTRB(362, 96, 404, 111);
    /// <summary>CAPT / F/O DISPLAY (L:A320_WXR_MODE_x): 0 OFF, 1 ALL WX, 2 PATH WX, 3 ELEVN, 4 MAP (angle des de dalt, horari).</summary>
    internal static readonly float[] W2SelA = { 0, 55, 110, 180, 235 };
    /// <summary>GAIN (L:INI_WXR_GAIN 0 … 10): 0 MIN, 5 AUTO, 10 MAX.</summary>
    internal static readonly float[] W2GainA = Enumerable.Range(0, 11).Select(i => -140f + i * 28f).ToArray();
    static readonly Color W2Arc = Color.FromArgb(214, 142, 108);   // (escales color salmó de la captura)

    internal static RectangleF W2R(RectangleF px) { var a = W2P(px.Left, px.Top); var b = W2P(px.Right, px.Bottom); return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y); }

    /// <summary>Serigrafia: rètols, escales (arcs i ratlletes), ratlles del requadre del mig, finestres dels LED, fletxes UP.</summary>
    internal static void DrawWxV2Silk(Graphics g)
    {
        void T(string t, float px, float py, float size = 9f) { var p = W2P(px, py); Oh.Text(g, t, p.X, p.Y, size, Oh.Silk); }
        using var pe = new Pen(Oh.Silk, 1.0f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat };
        void L(float x0, float y0, float x1, float y1) { var a = W2P(x0, y0); var b = W2P(x1, y1); g.DrawLine(pe, a, b); }

        // requadre del mig (WXR/PWS, TURB / HZD, GAIN)
        L(224, 17, 224, 189); L(431, 17, 431, 189); L(224, 86, 431, 86); L(224, 170, 431, 170);

        // rètols
        T("CAPT DISPLAY", 66, 31); T("F/O DISPLAY", 594, 18);
        T("WXR/PWS", 274, 25); T("OFF", 303, 55); T("1", 400, 36); T("2", 402, 76);
        T("GAIN", 252, 185); T("AUTO", 331, 179, 8f); T("MIN", 286, 272); T("MAX", 381, 271);
        // selectors (OFF, ALL WX, PATH WX, MAP; la posició ELEVN és la ratlleta de baix, sobre el rètol ELEVN)
        T("OFF", 136, 50); T("ALL", 192, 66); T("WX", 193, 84); T("PATH", 201, 129); T("WX", 202, 146); T("MAP", 90, 143); T("ELEVN", 140, 165);
        T("OFF", 520, 41); T("ALL", 576, 57); T("WX", 577, 75); T("PATH", 585, 120); T("WX", 586, 137); T("MAP", 472, 134); T("ELEVN", 524, 157);
        T("UP", 70, 221); T("UP", 452, 214);
        // WXR vertical a les dues vores
        foreach (var (x, ys) in new[] { (30f, new[] { 133f, 161f, 189f }), (629f, new[] { 121f, 148f, 176f }) })
            for (int i = 0; i < 3; i++) T("WXR"[i].ToString(), x, ys[i], 15f);

        // escales dels selectors: arc d'OFF a MAP passant per la dreta i per baix, i ratlletes a cada posició
        using var ap = new Pen(W2Arc, 1.1f);
        foreach (var c in new[] { W2CptC, W2FoC })
        {
            var cc = W2P(c.X, c.Y); float r = 40 * W2L;
            g.DrawArc(ap, cc.X - r, cc.Y - r, r * 2, r * 2, -90, 235);
            foreach (var a in W2SelA) Tick(g, ap, cc, r, 6.5f * W2L, a);
        }
        // GAIN: arc de MIN a MAX passant per dalt; ratlletes a MIN, AUTO i MAX
        {
            var cc = W2P(W2GainC.X, W2GainC.Y); float r = 39 * W2L;
            g.DrawArc(ap, cc.X - r, cc.Y - r, r * 2, r * 2, -230, 280);
            foreach (var a in new[] { -140f, 0, 140 }) Tick(g, ap, cc, r, 6.5f * W2L, a);
        }
        // ratlleta del rètol ELEVN cap al rotatiu de sota
        L(140, 175, 140, 182); L(522, 167, 522, 175);
        // fletxes UP (corba cap amunt a la dreta)
        foreach (var (x, y) in new[] { (95f, 206f), (477f, 205f) })
        {
            using var arw = new Pen(Oh.Silk, 1.0f) { CustomEndCap = new AdjustableArrowCap(2.6f, 3.2f, true) };
            var p0 = W2P(x - 4, y + 9); var p1 = W2P(x - 3, y + 1); var p2 = W2P(x + 3, y - 6);
            g.DrawBezier(arw, p0, p1, p1, p2);
        }

        // finestres dels LED (el triangle el dibuixa la tecla) i la ranura entre TURB i HZD
        foreach (var lr in new[] { W2TurbLed, W2HzdLed })
        {
            var r = W2R(lr);
            using var bb = new SolidBrush(Color.FromArgb(14, 18, 24)); FillRound(g, bb, r, 1.2f);
            using var hp = new Pen(Color.FromArgb(70, 120, 132, 150), 0.4f); DrawRound(g, hp, r, 1.2f);
        }
        {
            var r = W2R(RectangleF.FromLTRB(323.5f, 124, 337.5f, 165));
            using var sb = new SolidBrush(Color.FromArgb(22, 30, 42)); FillRound(g, sb, r, r.Width / 2);
            using var ip = new Pen(Color.FromArgb(90, 150, 164, 182), 0.5f); DrawRound(g, ip, RectangleF.Inflate(r, -0.6f, -0.6f), r.Width / 2 - 0.6f);
            using var op = new Pen(Color.FromArgb(160, 8, 12, 18), 0.5f); DrawRound(g, op, r, r.Width / 2);
        }
    }

    static void Tick(Graphics g, Pen pe, PointF c, float r, float len, float aDeg)
    {
        float a = aDeg * MathF.PI / 180f, sx = MathF.Sin(a), cy = -MathF.Cos(a);
        g.DrawLine(pe, c.X + sx * r, c.Y + cy * r, c.X + sx * (r + len), c.Y + cy * (r + len));
    }

    static GraphicsPath RoundPath(RectangleF r, float rad)
    {
        rad = Math.Max(0.1f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2));
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    static void FillRound(Graphics g, Brush b, RectangleF r, float rad) { using var p = RoundPath(r, rad); g.FillPath(b, p); }
    static void DrawRound(Graphics g, Pen pe, RectangleF r, float rad) { using var p = RoundPath(r, rad); g.DrawPath(pe, p); }

    /// <summary>
    /// Rotatiu ELEVN vist des de dalt: pom gris de metall amb lòbuls a la vora (com la captura), cara una mica més clara;
    /// aDeg = gir (els lòbuls giren amb el pom). Sense índex: no mostra cap posició.
    /// </summary>
    internal static void WxV2LobedKnob(Graphics g, PointF c, float r, float aDeg)
    {
        const int N = 8;
        var pts = new PointF[N * 12];
        float a0 = aDeg * MathF.PI / 180f;
        for (int i = 0; i < pts.Length; i++)
        {
            float t = i * MathF.PI * 2 / pts.Length, rr = r * (0.93f + 0.07f * MathF.Cos(N * t));
            pts[i] = new PointF(c.X + MathF.Sin(t + a0) * rr, c.Y - MathF.Cos(t + a0) * rr);
        }
        using (var sp = new GraphicsPath())
        {
            sp.AddPolygon(pts);
            using (var sb = new SolidBrush(Color.FromArgb(110, 8, 12, 18))) { var st = g.Save(); g.TranslateTransform(0.8f, 1.5f); g.FillPath(sb, sp); g.Restore(st); }
            var o = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
            using (var b = new LinearGradientBrush(o, Color.FromArgb(200, 206, 214), Color.FromArgb(100, 108, 120), 55f)) g.FillPath(b, sp);
            using (var pe = new Pen(Color.FromArgb(150, 40, 46, 54), 0.45f)) g.DrawPath(pe, sp);
        }
        // cara de dalt (llisa, una mica abombada) i el reflex de la llum (de dalt a l'esquerra)
        var f = new RectangleF(c.X - r * 0.74f, c.Y - r * 0.74f, r * 1.48f, r * 1.48f);
        using (var fp = new GraphicsPath())
        {
            fp.AddEllipse(f);
            using var pb = new PathGradientBrush(fp) { CenterColor = Color.FromArgb(206, 212, 220), SurroundColors = new[] { Color.FromArgb(150, 158, 170) }, CenterPoint = new PointF(c.X - r * 0.2f, c.Y - r * 0.25f) };
            g.FillPath(pb, fp);
        }
        using (var pe = new Pen(Color.FromArgb(90, 60, 66, 76), 0.4f)) g.DrawEllipse(pe, f);
    }

    /// <summary>Tecla TURB / HZD: quadrada negra amb el rètol gris clar, dins un marc fosc; s'enfonsa en prémer.</summary>
    internal static void WxV2Key(Graphics g, RectangleF r, string text, bool down)
    {
        using (var sb = new SolidBrush(Color.FromArgb(90, 6, 8, 12))) FillRound(g, sb, new RectangleF(r.X + 0.6f, r.Y + 1.2f, r.Width, r.Height), r.Height * 0.12f);
        using (var bb = new SolidBrush(Color.FromArgb(24, 28, 34))) FillRound(g, bb, r, r.Height * 0.12f);
        var k = RectangleF.Inflate(r, -r.Height * 0.07f, -r.Height * 0.07f);
        if (down) k.Offset(0, 0.5f);
        using (var kb = new LinearGradientBrush(k, Color.FromArgb(down ? 20 : 34, down ? 22 : 38, down ? 26 : 44), Color.FromArgb(10, 12, 15), 90f)) FillRound(g, kb, k, r.Height * 0.09f);
        using (var hp = new Pen(Color.FromArgb(down ? 40 : 80, 150, 160, 175), 0.4f)) DrawRound(g, hp, RectangleF.Inflate(k, -0.3f, -0.3f), r.Height * 0.08f);
        Oh.Text(g, text, k.X + k.Width / 2, k.Y + k.Height / 2, 10f, Color.FromArgb(226, 228, 232));
    }

    /// <summary>LED de la tecla: triangle verd cap avall dins la finestra fosca (encès, verd viu; apagat, verd fosc).</summary>
    internal static void WxV2Led(Graphics g, RectangleF win, bool lit)
    {
        float cx = win.X + win.Width / 2, cy = win.Y + win.Height / 2, h = win.Height * 0.5f, w = h * 1.25f;
        var tri = new[] { new PointF(cx - w / 2, cy - h / 2), new PointF(cx + w / 2, cy - h / 2), new PointF(cx, cy + h / 2) };
        using var b = new SolidBrush(lit ? Color.FromArgb(150, 236, 70) : Color.FromArgb(46, 62, 40));
        g.FillPolygon(b, tri);
    }
}

/// <summary>Serigrafia del panell WXR del v2.</summary>
internal sealed class OhWxV2Silk : OhSilk
{
    public OhWxV2Silk() { const float k = 0.625f; Bounds = RectangleF.FromLTRB(62 * k, 1682 * k, 595 * k, 1930 * k); }
    public override void Draw(Graphics g) => A320OverheadControl.DrawWxV2Silk(g);
}

/// <summary>Tecla TURB / HZD del v2 amb el seu LED (triangle verd a sobre). Envia "PUSH"; el LED l'encén el simulador (SetLight).</summary>
internal sealed class OhWxV2Key : OhElement
{
    readonly RectangleF _key, _led; readonly string _text; float _hold;
    public bool Lit;
    public OhWxV2Key(string id, RectangleF key, RectangleF led, string text)
    {
        Id = id; _key = key; _led = led; _text = text;
        Bounds = RectangleF.Union(key, led);
    }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    public override IEnumerable<RectangleF> HitAreas { get { yield return RectangleF.Inflate(_key, 2, 2); } }
    public override bool HitTest(PointF p) => RectangleF.Inflate(_key, 2, 2).Contains(p);
    public override int State => Lit ? 1 : 0;
    public override bool Animating => _hold > 0;
    public override void Tick(float dt) => _hold = Math.Max(0, _hold - dt);
    public override void Tap(PointF p) { Owner.RaiseCommand(Id, "PUSH"); _hold = 0.18f; Changed(); }
    public override void Draw(Graphics g)
    {
        A320OverheadControl.WxV2Key(g, _key, _text, _hold > 0);
        A320OverheadControl.WxV2Led(g, _led, Lit);
    }
}

/// <summary>
/// Rotatiu ELEVN del v2 (sense posicions): meitat esquerra = "DEC", dreta = "INC". Només gira quan el simulador ho
/// confirma: la posició (SetPosition) és l'angle del pom del v2 en graus (L:__KNOB_WER_x_ELEVN).
/// </summary>
internal sealed class OhWxV2Elevn : OhElement, IOhSetIndex, IOhAutoZones
{
    readonly PointF _c; readonly float _r; int _deg; float _ang;
    public OhWxV2Elevn(string id, PointF c, float r) { Id = id; _c = c; _r = r; Bounds = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2); }
    public bool AutoEnabled => true;
    public PointF ZCenter => _c;
    public float ZHeight => _r * 2 + 4;
    public float ZMinHalf => _r + 2;
    public float AutoHalfW { get; set; }
    RectangleF Zone { get { float h = ZHeight / 2, w = AutoHalfW > 0 ? AutoHalfW : h; return RectangleF.FromLTRB(_c.X - w, _c.Y - h, _c.X + w, _c.Y + h); } }
    public override bool HitTest(PointF p) => Zone.Contains(p);
    public override IEnumerable<RectangleF> HitAreas
    {
        get { var z = Zone; yield return RectangleF.FromLTRB(z.Left, z.Top, _c.X, z.Bottom); yield return RectangleF.FromLTRB(_c.X, z.Top, z.Right, z.Bottom); }
    }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
    public override int State => _deg;
    public override bool Animating => Math.Abs(_ang - _deg) > 0.05f;
    public override void Tick(float dt) => _ang = Approach(_ang, _deg, dt * 120f);
    public override void Tap(PointF p) => Owner.RaiseCommand(Id, p.X < _c.X ? "DEC" : "INC");
    public bool SetIndex(int i)
    {
        i = ((i % 360) + 360) % 360;
        if (i == _deg) return false;
        // camí curt (p.ex. de 355 a 5 graus: +10, no −350)
        float d = i - _ang; while (d > 180) d -= 360; while (d < -180) d += 360;
        _deg = i; _ang = i - d;
        return true;
    }
    public override void Draw(Graphics g) => A320OverheadControl.WxV2LobedKnob(g, _c, _r, _ang);
}

/// <summary>
/// Palanca WXR/PWS del v2 (vertical, 3 posicions): 0 = a dalt (1), 1 = al mig (OFF), 2 = a baix (2), com L:INI_WX_SYS_SWITCH.
/// Tocar a sobre del centre = un pas amunt, a sota = un pas avall. Envia "POS:n"; amb simulador, només es mou quan ho confirma.
/// </summary>
internal sealed class OhWxV2Lever : OhElement, IOhSetIndex
{
    readonly PointF _c; readonly float _rb;
    public int Index; float _d;
    public OhWxV2Lever(string id, PointF c, float rb, int index)
    {
        Id = id; _c = c; _rb = rb; Index = index; _d = Dir;
        Bounds = RectangleF.FromLTRB(c.X - rb * 1.25f, c.Y - rb * 1.8f, c.X + rb * 1.25f, c.Y + rb * 1.8f);
    }
    float Dir => 1f - Index;   // (+1 amunt)
    public override IEnumerable<RectangleF> HitAreas
    {
        get { var z = Bounds; yield return RectangleF.FromLTRB(z.Left, z.Top, z.Right, _c.Y); yield return RectangleF.FromLTRB(z.Left, _c.Y, z.Right, z.Bottom); }
    }
    public override int ZoneSign(int index) => index == 0 ? 1 : -1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, _rb * 0.6f + 3, _rb * 0.2f + 3);
    public override int State => Index;
    public override bool Animating => Math.Abs(_d - Dir) > 0.001f;
    public override void Tick(float dt) => _d = Approach(_d, Dir, dt * 9f);
    public override void Tap(PointF p)
    {
        int ni = Math.Clamp(Index + (p.Y < _c.Y ? -1 : 1), 0, 2);
        if (ni == Index) return;
        if (Owner.SimDriven) { Owner.RaiseCommand(Id, "POS:" + ni); return; }   // (regla d'or: la posició la confirma l'avió)
        Index = ni; Owner.RaiseCommand(Id, "POS:" + ni); Changed();
    }
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, 2); if (Index == i) return false; Index = i; return true; }
    public override void Draw(Graphics g)
    {
        // la palanca de l'app (horitzontal) girada 90°: +X passa a ser amunt
        var st = g.Save();
        g.TranslateTransform(_c.X, _c.Y); g.RotateTransform(-90); g.TranslateTransform(-_c.X, -_c.Y);
        A320OverheadControl.WxToggle(g, _c, _rb, _d);
        g.Restore(st);
    }
}
