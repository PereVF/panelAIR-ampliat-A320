// (Pere 2026-12-09) ISIS de l'A320neo v2 (iniBuilds): el v2 no en té pop-out, així que l'app la pinta al forat de l'ISIS del
// panell principal (vidre 4) amb el que llegeix del v2. Regla d'or: tot surt de la lectura (cap estat propi de l'app).
// Dades: actitud (A:PLANE PITCH / BANK), velocitat (A:AIRSPEED INDICATED), altitud i BARO de l'altímetre 3 (A:INDICATED
// ALTITUDE:3, A:KOHLSMAN SETTING MB:3: comprovat, el pom BARO de l'ISIS del v2 mou el 3; prémer-lo posa 29,92 inHg = STD),
// bola (A:TURN COORDINATOR BALL), Mach, LS (L:INI_ISIS_LS_ACTIVE + NAV 3) i alineació (L:INI_ISIS_TIMER < 90 s).
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

/// <summary>Dades de l'ISIS del v2 (null a SetIsisV2: l'ISIS no es pinta i el forat torna a ser per a una pop-out).</summary>
internal sealed record IsisData(bool Power, double Pitch, double Bank, double Ias, double Alt, double BaroMb, bool Std,
    double Mach, double Ball, int InitLeft, bool Ls, bool HasLoc, double Loc, bool HasGs, double Gs, bool Fail);

internal sealed class OhIsis : OhElement
{
    public IsisData? Data;
    public OhIsis(string id, RectangleF glass) { Id = id; Bounds = glass; Z = 5; }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 1, 1);
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }

    // (Pere 2026-12-09, captura del VC del v2) proporcions mesurades de la captura, sobre el vidre de l'ISIS
    static readonly Color Sky = Color.FromArgb(40, 118, 214), Gnd = Color.FromArgb(168, 72, 40);
    static readonly Color Yel = Color.FromArgb(255, 210, 0), Cyan = Color.FromArgb(60, 200, 230), Mag = Color.FromArgb(240, 90, 230);
    static readonly Color Grn = Color.FromArgb(60, 230, 110);

    public override void Draw(Graphics g)
    {
        var d = Data;
        if (d == null) return;
        var b = Bounds;
        var st = g.Save();
        g.SetClip(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.FillRectangle(Brushes.Black, b);
        if (!d.Power) { g.Restore(st); return; }

        float w = b.Width, h = b.Height;
        float X(float fx) => b.X + fx * w;
        float Y(float fy) => b.Y + fy * h;
        var c = new PointF(X(0.495f), Y(0.527f));
        float lw = h * 0.007f;
        var white = Brushes.White;

        if (d.InitLeft >= 0 || d.Fail)
        {
            // alineació (captura del Pere: banderes grogues ATT / SPD / ALT i "INIT 43S")
            var fc = d.Fail ? Oh.Red : Yel;
            Flag(g, "ATT", c.X, c.Y - h * 0.08f, h * 0.08f, fc);
            Flag(g, "SPD", X(0.08f), c.Y, h * 0.065f, fc);
            Flag(g, "ALT", X(0.91f), c.Y, h * 0.065f, fc);
            if (d.InitLeft >= 0) using (var yb = new SolidBrush(Yel)) g.DrawString($"INIT {d.InitLeft}S", Oh.F(h * 0.07f), yb, c.X, c.Y + h * 0.12f, Oh.Center);
            g.Restore(st);
            return;
        }

        // ── actitud: requadre amb les cantonades de baix arrodonides ──
        var box = RectangleF.FromLTRB(X(0.15f), Y(0.14f), X(0.817f), Y(0.84f));
        using (var bp = BottomRound(box, w * 0.07f))
        {
            var sa = g.Save();
            g.SetClip(bp, CombineMode.Intersect);
            float ppd = h * 0.0112f;   // (captura: 10° = 0,112 de l'alçada)
            double pitch = Math.Clamp(d.Pitch, -90, 90);
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform((float)-d.Bank);
            g.TranslateTransform(0, (float)(pitch * ppd));
            float big = Math.Max(w, h) * 3f;
            using (var sb = new SolidBrush(Sky)) g.FillRectangle(sb, -big, -big, big * 2, big);
            using (var gb = new SolidBrush(Gnd)) g.FillRectangle(gb, -big, 0, big * 2, big);
            using (var hp = new Pen(Color.White, lw)) g.DrawLine(hp, -big, 0, big, 0);
            using (var lp = new Pen(Color.White, lw))
            {
                var ls = g.Save();
                g.SetClip(new RectangleF(-w * 0.3f, (float)(-pitch * ppd) - h * 0.22f, w * 0.6f, h * 0.44f), CombineMode.Intersect);
                for (int i = -36; i <= 36; i++)
                {
                    if (i == 0) continue;
                    float deg = i * 2.5f, y = -deg * ppd;
                    float half = i % 4 == 0 ? w * 0.075f : i % 2 == 0 ? w * 0.032f : w * 0.016f;
                    g.DrawLine(lp, -half, y, half, y);
                    if (i % 4 == 0) g.DrawString(Math.Abs(deg).ToString("0"), Oh.F(h * 0.06f), white, -w * 0.125f, y, Oh.Center);
                }
                g.Restore(ls);
            }
            g.Restore(sa);
        }

        // ── escala d'inclinació: arc fix, índex groc fix a dalt i triangle blanc que gira amb l'avió ──
        float rr = h * 0.333f;
        using (var sp = new Pen(Color.White, lw))
        {
            g.DrawArc(sp, c.X - rr, c.Y - rr, rr * 2, rr * 2, -120, 60);
            foreach (int a in new[] { -45, -30, -20, -10, 10, 20, 30, 45 })
            {
                double ra = (a - 90) * Math.PI / 180;
                float l = Math.Abs(a) == 30 ? h * 0.045f : h * 0.028f;
                g.DrawLine(sp, c.X + (float)Math.Cos(ra) * rr, c.Y + (float)Math.Sin(ra) * rr,
                               c.X + (float)Math.Cos(ra) * (rr + l), c.Y + (float)Math.Sin(ra) * (rr + l));
            }
        }
        {
            float tw = h * 0.026f;
            using (var yb = new SolidBrush(Yel))
                g.FillPolygon(yb, new[] { new PointF(c.X - tw, c.Y - rr - tw * 1.5f), new PointF(c.X + tw, c.Y - rr - tw * 1.5f), new PointF(c.X, c.Y - rr) });
            var sr = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform((float)-d.Bank);
            using var wp = new Pen(Color.White, lw);
            g.DrawPolygon(wp, new[] { new PointF(-tw, -rr + tw * 1.5f), new PointF(tw, -rr + tw * 1.5f), new PointF(0, -rr) });
            float bx = (float)Math.Clamp(d.Ball, -1, 1) * tw * 2.5f;
            g.DrawRectangle(wp, bx - tw, -rr + tw * 1.75f, tw * 2, tw * 0.6f);
            g.Restore(sr);
        }

        // ── LS: escales negres amb punts i rombes magenta (captura) ──
        if (d.Ls)
        {
            float dot = h * 0.009f, dm = h * 0.02f;
            using var dp = new Pen(Color.White, lw * 0.8f);
            using var mb = new SolidBrush(Mag);
            var gsr = RectangleF.FromLTRB(c.X + w * 0.16f, c.Y - h * 0.207f, c.X + w * 0.205f, c.Y + h * 0.193f);
            var lcr = RectangleF.FromLTRB(c.X - w * 0.215f, c.Y + h * 0.24f, c.X + w * 0.215f, c.Y + h * 0.275f);
            g.FillRectangle(Brushes.Black, gsr); g.FillRectangle(Brushes.Black, lcr);
            float gx = gsr.X + gsr.Width / 2, ly = lcr.Y + lcr.Height / 2;
            foreach (int i in new[] { -2, -1, 1, 2 })
            {
                g.DrawEllipse(dp, gx - dot, c.Y + i * h * 0.082f - dot, dot * 2, dot * 2);
                g.DrawEllipse(dp, c.X + i * w * 0.086f - dot, ly - dot, dot * 2, dot * 2);
            }
            using (var yp = new Pen(Yel, lw)) g.DrawLine(yp, c.X, ly - lcr.Height * 0.35f, c.X, ly + lcr.Height * 0.35f);
            if (d.HasGs) { float y = c.Y - (float)Math.Clamp(d.Gs, -2.4, 2.4) * h * 0.082f; g.FillEllipse(mb, gx - dm * 0.6f, y - dm, dm * 1.2f, dm * 2); }
            if (d.HasLoc) { float x = c.X + (float)Math.Clamp(d.Loc, -2.4, 2.4) * w * 0.086f; g.FillEllipse(mb, x - dm, ly - dm * 0.6f, dm * 2, dm * 1.2f); }
        }

        // ── avió (fix): ales en L i quadrat al mig, negres amb vora groga ──
        using (var yp = new Pen(Yel, h * 0.007f))
        {
            float t = h * 0.022f, wl = w * 0.105f, gap = w * 0.095f;
            foreach (int s in new[] { -1, 1 })
            {
                float xo = c.X + s * (gap + wl), xi = c.X + s * gap;
                var pts = new[] { new PointF(xo, c.Y - t / 2), new PointF(xi, c.Y - t / 2), new PointF(xi, c.Y + t * 1.5f),
                                  new PointF(xi - s * t, c.Y + t * 1.5f), new PointF(xi - s * t, c.Y + t / 2), new PointF(xo, c.Y + t / 2) };
                g.FillPolygon(Brushes.Black, pts); g.DrawPolygon(yp, pts);
            }
            var cs = new RectangleF(c.X - t * 0.6f, c.Y - t * 0.6f, t * 1.2f, t * 1.2f);
            g.FillRectangle(Brushes.Black, cs); g.DrawRectangle(yp, cs.X, cs.Y, cs.Width, cs.Height);
        }

        float fsT = h * 0.058f;   // xifres de les cintes
        // ── cinta de velocitat (esquerra, sobre negre): xifres cada 20 kt, marques cada 10 ──
        {
            double ias = Math.Max(30, d.Ias);
            float ppk = h * 0.00726f;
            using var tp = new Pen(Color.White, lw);
            var ts = g.Save(); g.SetClip(RectangleF.FromLTRB(b.X, Y(0.17f), X(0.15f), Y(0.86f)), CombineMode.Intersect);
            for (int k = (int)(ias - 60) / 10 * 10; k <= ias + 60; k += 10)
            {
                if (k < 30) continue;
                float y = c.Y - (float)(k - ias) * ppk;
                g.DrawLine(tp, X(0.12f), y, X(0.148f), y);
                if (k % 20 == 0) g.DrawString(k.ToString(), Oh.F(fsT), white, X(0.122f), y, RightMid);
            }
            g.Restore(ts);
            using var yb = new SolidBrush(Yel);
            g.FillPolygon(yb, new[] { new PointF(X(0.155f), c.Y), new PointF(X(0.2f), c.Y - h * 0.025f), new PointF(X(0.2f), c.Y + h * 0.025f) });
        }

        // ── cinta d'altitud (dreta, sobre negre): marques cada 100 peus, xifres en centenars cada 500 ("050") ──
        double alt = d.Alt;
        {
            float ppf = h * 0.000447f;
            using var tp = new Pen(Color.White, lw);
            var ts = g.Save(); g.SetClip(RectangleF.FromLTRB(X(0.817f), Y(0.12f), b.Right, Y(0.86f)), CombineMode.Intersect);
            for (int k = (int)Math.Floor((alt - 900) / 100) * 100; k <= alt + 900; k += 100)
            {
                float y = c.Y - (float)(k - alt) * ppf;
                g.DrawLine(tp, X(0.825f), y, X(0.86f), y);
                if (k % 500 == 0) g.DrawString(Math.Abs(k / 100).ToString("000"), Oh.F(fsT), white, X(0.86f), y, LeftMid);
            }
            g.Restore(ts);
        }
        // finestra de l'altitud: fletxa groga; centenars grans i les dues últimes xifres en un tambor de 20 en 20 peus. (2026-12-14,
        // mesurat al v2 de l'MSFS 2024) Per sota de zero, les mateixes xifres sense signe (el tambor creix cap avall i a dalt surt
        // "NEG"); amb menys de 100 peus, els centenars queden en blanc
        {
            float bh = h * 0.065f;
            var pts = new[] { new PointF(X(0.70f), c.Y), new PointF(X(0.72f), c.Y - bh), new PointF(b.Right - w * 0.004f, c.Y - bh),
                              new PointF(b.Right - w * 0.004f, c.Y + bh), new PointF(X(0.72f), c.Y + bh) };
            g.FillPolygon(Brushes.Black, pts);
            using (var yp = new Pen(Yel, h * 0.007f)) g.DrawPolygon(yp, pts);
            using var gb = new SolidBrush(Grn);
            double a = Math.Round(Math.Abs(alt));
            float dir = alt < 0 ? -1 : 1;
            long hund = (long)Math.Floor(a / 100);
            double m = a - hund * 100;   // 0 … 99
            if (hund > 0) g.DrawString(hund.ToString(), Oh.F(h * 0.085f), gb, X(0.838f), c.Y, RightMid);
            var ds = g.Save();
            g.SetClip(RectangleF.FromLTRB(X(0.835f), c.Y - bh + lw, b.Right - w * 0.01f, c.Y + bh - lw), CombineMode.Intersect);
            float step = bh;   // (captura: un tambor de 20 peus = mitja finestra)
            int b20 = (int)Math.Floor(m / 20) * 20;
            for (int k = -1; k <= 2; k++)
            {
                int val = b20 + 20 * k;
                if (val < 0 && hund == 0) continue;
                float y = c.Y - dir * (float)((val - m) / 20.0) * step;
                g.DrawString(((val % 100 + 100) % 100).ToString("00"), Oh.F(h * 0.05f), gb, X(0.84f), y, LeftMid);
            }
            g.Restore(ds);
        }

        // ── altitud en metres a dalt (de 10 en 10; "NEG" blanc per sota de zero) i BARO a baix (captura: "1440 M", "1013/29.92";
        //    les polzades es tallen, no s'arrodoneixen: 1026 hPa = 30.29) ──
        double mts = Math.Round(Math.Abs(alt) * 0.3048 / 10) * 10;
        using (var gb = new SolidBrush(Grn)) g.DrawString(mts.ToString("0"), Oh.F(h * 0.062f), gb, X(0.725f), Y(0.09f), RightMid);
        if (alt < 0 && mts > 0) g.DrawString("NEG", Oh.F(h * 0.062f), white, X(0.575f), Y(0.09f), RightMid);
        using (var cb = new SolidBrush(Cyan))
        {
            g.DrawString("M", Oh.F(h * 0.062f), cb, X(0.745f), Y(0.09f), LeftMid);
            string baro = d.Std ? "STD" : $"{Math.Round(d.BaroMb):0}/{(Math.Floor(d.BaroMb * 2.95300 + 1e-6) / 100).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
            g.DrawString(baro, Oh.F(h * 0.062f), cb, X(0.55f), Y(0.94f), Oh.Center);
        }
        g.Restore(st);
    }

    static GraphicsPath BottomRound(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        p.AddLine(r.Left, r.Top, r.Right, r.Top);
        p.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
        p.AddArc(r.Left, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
        p.CloseFigure();
        return p;
    }

    static readonly StringFormat RightMid = new() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
    static readonly StringFormat LeftMid = new() { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
    static PointF[] Diamond(float x, float y, float r) => new[] { new PointF(x, y - r), new PointF(x + r, y), new PointF(x, y + r), new PointF(x - r, y) };

    static void Flag(Graphics g, string t, float x, float y, float fs, Color col)
    {
        var f = Oh.F(fs);
        var sz = g.MeasureString(t, f);
        var r = new RectangleF(x - sz.Width / 2 - 2, y - sz.Height / 2, sz.Width + 4, sz.Height);
        using var b = new SolidBrush(col);
        g.FillRectangle(b, r);
        g.DrawString(t, f, Brushes.Black, x, y, Oh.Center);
    }
}

public sealed partial class A320OverheadControl
{
    OhIsis? _isisV2;
    double _isisPaintT;
    System.Windows.Forms.Timer? _isisTimer;
    /// <summary>(A320neo v2) ISIS pintada per l'app al forat de l'ISIS; null = no (el forat torna a ser per a una pop-out).</summary>
    internal void SetIsisV2(IsisData? d)
    {
        if (_isOverlay || _isisV2 == null) return;
        bool was = _isisV2.Data != null;
        if (d == null) { if (was) { _isisV2.Data = null; Redraw(_isisV2.DirtyBounds); HolesChanged?.Invoke(); } return; }
        if (d == _isisV2.Data) return;
        _isisV2.Data = d;
        if (!was) { Redraw(_isisV2.DirtyBounds); HolesChanged?.Invoke(); return; }
        double now = OhThrottle.Now;
        if (now - _isisPaintT < 0.05)   // (com a molt 20 cops per segon; l'últim valor es pinta igualment, una mica més tard)
        {
            if (_isisTimer == null) { _isisTimer = new System.Windows.Forms.Timer { Interval = 60 }; _isisTimer.Tick += (_, _) => { _isisTimer!.Stop(); _isisPaintT = OhThrottle.Now; if (_isisV2?.Data != null) Redraw(_isisV2.DirtyBounds); }; }
            if (!_isisTimer.Enabled) _isisTimer.Start();
            return;
        }
        _isisPaintT = now;
        Redraw(_isisV2.DirtyBounds);
    }
    /// <summary>L'app pinta l'ISIS (v2): el seu vidre no és un forat.</summary>
    bool IsisDrawn => _isisV2?.Data != null;
}

public sealed partial class A320OverheadControl
{
    /// <summary>
    /// (Pere 2026-12-09) LED dels rotatius de l'ACP tornen a seguir l'estirat (sense llum llegida): en canviar a un avió que no
    /// els llegeix, que no es quedin com els havia deixat el v2 (el Fenix els torna a posar amb la seva lectura).
    /// </summary>
    internal void ClearAcpLitSim()
    {
        if (!AcpLitV2) return;   // (es crida a cada lectura dels altres avions: només el primer cop després del v2)
        AcpLitV2 = false;
        ClearAcpLitAll();
    }
    /// <summary>El v2 ha posat els LED dels rotatius de l'ACP (IniApplyAcp).</summary>
    internal bool AcpLitV2;
    void ClearAcpLitAll()
    {
        foreach (var e in _els) if (e is OhAcpVol v && v.LitSim != null) { v.LitSim = null; Redraw(TopDirty(v)); }
        _ov?.ClearAcpLitAll(); _ped?.ClearAcpLitAll();
    }
}
