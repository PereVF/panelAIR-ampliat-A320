// PARKING BRK del pedestal: pom de dos nivells calcat per Pere sobre la seva captura (pàgina de calca) i el relleu de la
// pàgina "Parking Brake relleu" (disseny/parking-brake). Es dibuixa en píxels de la captura (667×443) i es porta al
// pedestal amb una translació i una escala (mesurades sobre el rètol OFF i la placa de l'app).
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

/// <summary>
/// PARKING BRK: pom en T de dos nivells (nivell 2 a sota, una mica més gran i més clar; nivell 1 a sobre amb "PARK BRK"
/// gravat i la punta en bec de lloro), arc de serigrafia amb ratlletes a OFF i ON. Tocar-lo fa PULL &amp; TURN: s'estira
/// (creix i l'ombra s'allarga), gira 90° i es deixa anar. Posició: 0 = OFF, 1 = ON (POS:n cap al simulador).
/// </summary>
internal sealed class OhParkBrake : OhElement, IOhAutoZones
{
    // ── forma calcada (píxels de la captura) ──
    static readonly PointF[] L1 = P(207, 240, 335, 240, 360, 239, 381, 236, 394.5f, 222, 401.5f, 201, 407, 140.5f, 409.5f, 100.5f,
        420.5f, 100.5f, 425, 140, 436, 200.5f, 446.5f, 223, 462.5f, 235, 478.5f, 239.5f, 501, 240, 628, 240, 628, 338, 207, 338);
    static readonly PointF[] L2 = P(198, 231, 325, 231, 350.5f, 224, 370.5f, 204.5f, 378.5f, 171, 389, 126, 399, 96.5f, 414.5f, 93,
        432, 96.5f, 442.5f, 125, 453, 169, 464, 203.5f, 482.5f, 222.5f, 505, 231, 638, 231, 638, 348, 198, 348);
    static PointF[] P(params float[] v) { var r = new PointF[v.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new PointF(v[2 * i], v[2 * i + 1]); return r; }
    // valors triats per Pere a la pàgina del relleu (brillantor 0…100, 50 = neutre; radis en píxels de la captura)
    const float B1 = 45, R1 = 15.5f, B2 = 49, R2 = 24;
    /// <summary>Reflexos de "bec de lloro" a la punta (es poden treure posant-ho a false).</summary>
    const bool Beak = true;
    // eix de gir (sota la fletxa) i arc de serigrafia, en píxels de la captura
    const float Px = 415, Py = 270, ArcR = 168, TickR = 190;
    // captura → pedestal: x = 511.28 + px/3.072, y = 1568.29 + py/3.072
    const float Ox = 511.28f, Oy = 1568.29f, Sc = 1 / 3.072f;
    public static PointF ToPanel(float x, float y) => new(Ox + x * Sc, Oy + y * Sc);

    public bool On;
    float _ang, _pull, _from, _to, _t = -1;
    double _hold;
    readonly PointF _piv;

    public OhParkBrake(string id)
    {
        Id = id;
        _piv = ToPanel(Px, Py);
        const float e = 92;   // pom girat i estirat + ombra
        Bounds = new RectangleF(_piv.X - e, _piv.Y - e, e * 2, e * 2);
    }
    public override RectangleF DirtyBounds => Bounds;
    const float HitR = 75;
    // (Pere 2026-12-03: tot rotatiu té com a mínim dues zones, quadrades si no xoquen) meitat esquerra = OFF, dreta = ON
    public bool AutoEnabled => true;
    public PointF ZCenter => _piv;
    public float ZHeight => HitR * 2;
    public float ZMinHalf => HitR;
    public float AutoHalfW { get; set; }
    float HalfW => AutoHalfW > 0 ? AutoHalfW : HitR;
    public override bool HitTest(PointF p) => Math.Abs(p.X - _piv.X) <= HalfW && Math.Abs(p.Y - _piv.Y) <= HitR;
    public override IEnumerable<RectangleF> HitAreas
    {
        get
        {
            yield return new RectangleF(_piv.X - HalfW, _piv.Y - HitR, HalfW, HitR * 2);
            yield return new RectangleF(_piv.X, _piv.Y - HitR, HalfW, HitR * 2);
        }
    }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override int State => On ? 1 : 0;
    public override bool Animating => _t >= 0;

    void Start() { _from = _ang; _to = On ? 90 : 0; _t = 0; }
    public override void Tap(PointF p)
    {
        bool want = p.X >= _piv.X;
        if (want == On) return;
        On = want; Start();
        _hold = OhThrottle.Now + 2.0;   // el simulador triga una mica a tornar el valor nou
        Owner.RaiseCommand(Id, "POS:" + (On ? 1 : 0));
        Changed();
    }
    /// <summary>Posició llegida del simulador (0 OFF, 1 ON). Retorna true si canvia (i comença l'animació).</summary>
    public bool SetIndex(int i)
    {
        bool on = i == 1;
        if (on == On || OhThrottle.Now < _hold) return false;
        On = on; Start();
        return true;
    }
    const float T1 = 0.22f, T2 = 0.45f, T3 = 0.22f, Pull = 0.04f;   // creix un 4 % en estirar-lo (Pere)
    static float Ease(float u) => u < .5f ? 2 * u * u : 1 - 2 * (1 - u) * (1 - u);
    public override void Tick(float dt)
    {
        if (_t < 0) return;
        _t += dt;
        if (_t < T1) { _pull = Ease(_t / T1); _ang = _from; }
        else if (_t < T1 + T2) { _pull = 1; _ang = _from + (_to - _from) * Ease((_t - T1) / T2); }
        else if (_t < T1 + T2 + T3) { _ang = _to; _pull = 1 - Ease((_t - T1 - T2) / T3); }
        else { _ang = _to; _pull = 0; _t = -1; }
    }

    static Color Shade(int rgb, float f)
    {
        float t = (50 - f) / 50;
        int C(int c) => (int)Math.Round(Math.Clamp(t > 0 ? c + (160 - c) * t * 0.8f : c * (1 + t * 0.9f), 0, 255));
        return Color.FromArgb(C(rgb >> 16 & 255), C(rgb >> 8 & 255), C(rgb & 255));
    }
    /// <summary>Polígon amb les cantonades arrodonides (radi limitat a la meitat de cada costat).</summary>
    static GraphicsPath Rounded(PointF[] P, float r)
    {
        var gp = new GraphicsPath();
        int n = P.Length; PointF? prev = null;
        for (int i = 0; i < n; i++)
        {
            PointF a = P[(i - 1 + n) % n], b = P[i], c = P[(i + 1) % n];
            float l1 = MathF.Max(1e-3f, MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)));
            float l2 = MathF.Max(1e-3f, MathF.Sqrt((c.X - b.X) * (c.X - b.X) + (c.Y - b.Y) * (c.Y - b.Y)));
            float k = MathF.Min(r, MathF.Min(l1 / 2, l2 / 2));
            var p1 = new PointF(b.X + (a.X - b.X) * k / l1, b.Y + (a.Y - b.Y) * k / l1);
            var p2 = new PointF(b.X + (c.X - b.X) * k / l2, b.Y + (c.Y - b.Y) * k / l2);
            if (prev is PointF pv) gp.AddLine(pv, p1);
            // corba quadràtica (p1, b, p2) com a Bézier cúbica
            gp.AddBezier(p1, new PointF(p1.X + (b.X - p1.X) * 2 / 3, p1.Y + (b.Y - p1.Y) * 2 / 3),
                new PointF(p2.X + (b.X - p2.X) * 2 / 3, p2.Y + (b.Y - p2.Y) * 2 / 3), p2);
            prev = p2;
        }
        gp.CloseFigure();
        return gp;
    }
    static GraphicsPath? _p1, _p2;
    static LinearGradientBrush VGrad(RectangleF r, params (float pos, Color c)[] st)
    {
        var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 0.5f, r.Width, r.Height + 1), Color.Black, Color.Black, 90f);
        b.InterpolationColors = new ColorBlend { Colors = st.Select(s => s.c).ToArray(), Positions = st.Select(s => s.pos).ToArray() };
        return b;
    }

    public override void Draw(Graphics g)
    {
        _p1 ??= Rounded(L1, R1);
        _p2 ??= Rounded(L2, R2);
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(Ox, Oy);
        g.ScaleTransform(Sc, Sc);
        // arc de serigrafia, de OFF (dalt) a ON (90°), amb una ratlleta a cada extrem cap enfora
        var silk = Color.FromArgb(230, 232, 234);
        using (var pe = new Pen(silk, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawArc(pe, Px - ArcR, Py - ArcR, ArcR * 2, ArcR * 2, -90, 90);
            g.DrawLine(pe, Px, Py - ArcR, Px, Py - TickR);
            g.DrawLine(pe, Px + ArcR, Py, Px + TickR, Py);
        }
        // pom: gira i, mentre s'estira, creix al voltant de l'eix
        g.TranslateTransform(Px, Py);
        g.RotateTransform(_ang);
        float sc = 1 + Pull * _pull;
        g.ScaleTransform(sc, sc);
        g.TranslateTransform(-Px, -Py);
        float p = _pull;

        // nivell 2 (a sota)
        Oh.SoftShadow(g, _p2, 5 + 7 * p, 8 + 11 * p, 5 + 5 * p, (int)(105 * (1 - 0.27f * p)));
        var b2 = _p2.GetBounds();
        using (var b = VGrad(b2, (0, Shade(0x3c424a, B2)), (0.6f, Shade(0x272b31, B2)), (1, Shade(0x171a1e, B2)))) g.FillPath(b, _p2);
        using (var eb = VGrad(b2, (0, Shade(0x7d8792, B2)), (0.5f, Shade(0x454c55, B2)), (1, Shade(0x0e1013, B2))))
        using (var pe = new Pen(eb, 1.6f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, _p2);

        // nivell 1 (a sobre)
        Oh.SoftShadow(g, _p1, 1.5f + 1.5f * p, 3 + 3 * p, 2 + 1.5f * p, 150);
        var b1 = _p1.GetBounds();
        using (var b = VGrad(b1, (0, Shade(0x2c3035, B1)), (0.55f, Shade(0x16181c, B1)), (1, Shade(0x090a0c, B1)))) g.FillPath(b, _p1);
        using (var hb = new LinearGradientBrush(new RectangleF(b1.X - 0.5f, b1.Y, b1.Width + 1, b1.Height), Color.Black, Color.Black, 0f))
        {
            hb.InterpolationColors = new ColorBlend
            {
                Colors = new[] { Color.FromArgb(115, 0, 0, 0), Color.FromArgb(15, 255, 255, 255), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(115, 0, 0, 0) },
                Positions = new[] { 0f, 0.4f, 0.6f, 1f }
            };
            g.FillPath(hb, _p1);
        }
        using (var eb = VGrad(b1, (0, Shade(0xa7b0ba, B1)), (0.5f, Shade(0x59616b, B1)), (1, Shade(0x1b1e22, B1))))
        using (var pe = new Pen(eb, 1.5f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, _p1);

        if (Beak)
        {
            // bec de lloro: coll cada cop més il·luminat cap a la punta, ombra on el bec sobresurt, brillantor i mitja lluna
            var cs = g.Save();
            g.SetClip(_p1, CombineMode.Intersect);
            using (var lb = VGrad(new RectangleF(380, 95, 70, 140), (0, Color.FromArgb(41, 255, 255, 255)), (0.55f, Color.FromArgb(8, 255, 255, 255)), (1, Color.FromArgb(0, 255, 255, 255))))
                g.FillRectangle(lb, 380, 95, 70, 140);
            Glow(g, 415, 130, 14, 17, Color.FromArgb(150, 0, 0, 0));
            Glow(g, 415, 108, 11, 9, Color.FromArgb(128, 255, 255, 255));
            using (var cp = new GraphicsPath())
            {
                cp.AddBezier(407.5f, 115, 408.5f, 105.7f, 411, 100.7f, 415, 100);
                cp.AddBezier(415, 100, 419, 100.7f, 421.5f, 105.7f, 422.5f, 115);
                using var pe = new Pen(Color.FromArgb(153, 255, 255, 255), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(pe, cp);
            }
            g.Restore(cs);
        }

        // PARK BRK gravat (Arial negreta, alçada 0,6 de la barra, una mica d'espai entre lletres)
        float barT = L1[0].Y, barB = L1.Max(q => q.Y), bh = barB - barT, cx = (L1.Min(q => q.X) + L1.Max(q => q.X)) / 2;
        float em = bh * 0.6f, sp = bh * 0.05f, baseY = barT + bh / 2 + bh * 0.22f;
        using (var ff = new FontFamily("Arial"))
        using (var tp = new GraphicsPath())
        {
            float asc = em * ff.GetCellAscent(FontStyle.Bold) / ff.GetEmHeight(FontStyle.Bold);
            const string txt = "PARK BRK";
            var adv = new float[txt.Length]; float tot = 0;
            using (var f = new Font(ff, em, FontStyle.Bold, GraphicsUnit.Pixel))
                for (int i = 0; i < txt.Length; i++)
                {
                    adv[i] = g.MeasureString(txt[i].ToString(), f, PointF.Empty, StringFormat.GenericTypographic).Width;
                    if (txt[i] == ' ') adv[i] = em * 0.28f;
                    tot += adv[i] + (i < txt.Length - 1 ? sp : 0);
                }
            float x = cx - tot / 2;
            for (int i = 0; i < txt.Length; i++)
            {
                if (txt[i] != ' ') tp.AddString(txt[i].ToString(), ff, (int)FontStyle.Bold, em, new PointF(x, baseY - asc), StringFormat.GenericTypographic);
                x += adv[i] + sp;
            }
            var ts = g.Save();
            g.TranslateTransform(1.5f, 2);
            using (var sb = new SolidBrush(Color.FromArgb(204, 0, 0, 0))) g.FillPath(sb, tp);
            g.Restore(ts);
            using (var pe = new Pen(Color.FromArgb(0x59, 0x60, 0x6a), 1.2f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, tp);
            using (var fb = new SolidBrush(Color.FromArgb(0xc9, 0xce, 0xd3))) g.FillPath(fb, tp);
        }
        // índex blanc a la punta
        using (var pe = new Pen(Color.FromArgb(0xf2, 0xf3, 0xf4), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(pe, Px, L1[7].Y + 1, Px, L1[7].Y + 16);
        g.Restore(st);
    }

    /// <summary>El·lipse difuminada: color al centre que s'esvaeix cap a la vora.</summary>
    static void Glow(Graphics g, float cx, float cy, float rx, float ry, Color c)
    {
        using var gp = new GraphicsPath();
        gp.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        using var pb = new PathGradientBrush(gp) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) }, CenterPoint = new PointF(cx, cy) };
        g.FillPath(pb, gp);
    }
}
