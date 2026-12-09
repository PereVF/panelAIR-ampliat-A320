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

    static readonly Color Sky = Color.FromArgb(0, 122, 210), Gnd = Color.FromArgb(132, 82, 36);
    static readonly Color Yel = Color.FromArgb(255, 222, 0), Cyan = Color.FromArgb(40, 220, 255), Mag = Color.FromArgb(255, 80, 255);
    static readonly Color Tape = Color.FromArgb(200, 70, 72, 78);

    public override void Draw(Graphics g)
    {
        var d = Data;
        if (d == null) return;
        var b = Bounds;
        var st = g.Save();
        g.SetClip(b);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var bk = new SolidBrush(Color.Black)) g.FillRectangle(bk, b);
        if (!d.Power) { g.Restore(st); return; }

        float w = b.Width, h = b.Height;
        float tapeL = w * 0.21f, tapeR = w * 0.25f;
        var c = new PointF(b.X + tapeL + (w - tapeL - tapeR) / 2f, b.Y + h * 0.47f);
        float fs = h * 0.062f;   // mida del text
        var white = Brushes.White;

        if (d.InitLeft >= 0 || d.Fail)
        {
            // alineació (captura del Pere: banderes grogues ATT / SPD / ALT i "INIT 43S")
            Flag(g, "ATT", c.X, c.Y - h * 0.08f, fs * 1.3f, d.Fail ? Oh.Red : Yel);
            Flag(g, "SPD", b.X + tapeL / 2f, c.Y, fs * 1.1f, d.Fail ? Oh.Red : Yel);
            Flag(g, "ALT", b.Right - tapeR / 2f, c.Y, fs * 1.1f, d.Fail ? Oh.Red : Yel);
            if (d.InitLeft >= 0)
                g.DrawString($"INIT {d.InitLeft}S", Oh.F(fs * 1.2f), new SolidBrush(Yel), c.X, c.Y + h * 0.12f, Oh.Center);
            g.Restore(st);
            return;
        }

        // ── actitud: cel i terra (tot el vidre; les cintes van a sobre, semitransparents) ──
        float ppd = h / 52f;   // píxels per grau de cabrejada
        double pitch = Math.Clamp(d.Pitch, -90, 90);
        var sa = g.Save();
        g.TranslateTransform(c.X, c.Y);
        g.RotateTransform((float)-d.Bank);
        g.TranslateTransform(0, (float)(pitch * ppd));
        float big = Math.Max(w, h) * 3f;
        using (var sb = new SolidBrush(Sky)) g.FillRectangle(sb, -big, -big, big * 2, big);
        using (var gb = new SolidBrush(Gnd)) g.FillRectangle(gb, -big, 0, big * 2, big);
        using (var hp = new Pen(Color.White, h * 0.008f)) g.DrawLine(hp, -big, 0, big, 0);
        // escala de cabrejada: 2,5° curta, 5° mitjana, 10° llarga amb xifres
        using (var lp = new Pen(Color.White, h * 0.007f))
        {
            var lsave = g.Save();
            g.SetClip(new RectangleF(-w * 0.26f, (float)(-pitch * ppd) - h * 0.30f, w * 0.52f, h * 0.60f));
            for (int i = -36; i <= 36; i++)
            {
                if (i == 0) continue;
                float deg = i * 2.5f, y = -deg * ppd;
                float half = i % 4 == 0 ? w * 0.10f : i % 2 == 0 ? w * 0.055f : w * 0.028f;
                g.DrawLine(lp, -half, y, half, y);
                if (i % 4 == 0)
                {
                    string t = Math.Abs(deg).ToString("0");
                    g.DrawString(t, Oh.F(fs * 0.85f), white, -half - fs * 0.9f, y, Oh.Center);
                    g.DrawString(t, Oh.F(fs * 0.85f), white, half + fs * 0.9f, y, Oh.Center);
                }
            }
            g.Restore(lsave);
        }
        g.Restore(sa);

        // ── escala d'inclinació (fixa) i índex groc que gira amb l'avió ──
        float rr = h * 0.33f;
        using (var sp = new Pen(Color.White, h * 0.008f))
            foreach (int a in new[] { -60, -45, -30, -20, -10, 10, 20, 30, 45, 60 })
            {
                double ra = (a - 90) * Math.PI / 180;
                float l = Math.Abs(a) is 30 or 60 ? h * 0.05f : h * 0.03f;
                g.DrawLine(sp, c.X + (float)Math.Cos(ra) * rr, c.Y + (float)Math.Sin(ra) * rr,
                               c.X + (float)Math.Cos(ra) * (rr + l), c.Y + (float)Math.Sin(ra) * (rr + l));
            }
        {
            float tw = h * 0.028f;
            var top = new PointF(c.X, c.Y - rr);
            using var yb = new SolidBrush(Yel);
            g.FillPolygon(yb, new[] { new PointF(top.X - tw, top.Y - tw * 1.6f), new PointF(top.X + tw, top.Y - tw * 1.6f), top });
            var sr = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform((float)-d.Bank);
            using var wp = new Pen(Color.White, h * 0.007f);
            var ptr = new[] { new PointF(-tw, -rr + tw * 1.6f), new PointF(tw, -rr + tw * 1.6f), new PointF(0, -rr) };
            g.DrawPolygon(wp, ptr);
            // bola (relliscament): rectangle sota l'índex
            float bx = (float)Math.Clamp(d.Ball, -1, 1) * tw * 2.5f;
            g.DrawRectangle(wp, bx - tw, -rr + tw * 1.9f, tw * 2, tw * 0.7f);
            g.Restore(sr);
        }

        // ── LS: desviacions (rombes magenta) ──
        if (d.Ls)
        {
            using var dp = new Pen(Color.White, h * 0.006f);
            float dot = h * 0.012f;
            float ly = b.Bottom - h * 0.17f, gx = b.Right - tapeR - w * 0.05f;
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                g.DrawEllipse(dp, c.X + i * w * 0.06f - dot, ly - dot, dot * 2, dot * 2);
                g.DrawEllipse(dp, gx - dot, c.Y + i * h * 0.07f - dot, dot * 2, dot * 2);
            }
            using var mb = new SolidBrush(Mag);
            float dm = h * 0.022f;
            if (d.HasLoc) { float x = c.X + (float)Math.Clamp(d.Loc, -2.5, 2.5) * w * 0.06f; g.FillPolygon(mb, Diamond(x, ly, dm)); }
            if (d.HasGs) { float y = c.Y - (float)Math.Clamp(d.Gs, -2.5, 2.5) * h * 0.07f; g.FillPolygon(mb, Diamond(gx, y, dm)); }
        }

        // ── avió (fix, groc amb vora negra) ──
        {
            using var yb = new SolidBrush(Yel);
            using var kp = new Pen(Color.Black, h * 0.006f);
            float t = h * 0.022f, wl = w * 0.16f, gap = w * 0.06f;
            foreach (int s in new[] { -1, 1 })
            {
                float x0 = s < 0 ? c.X - gap - wl : c.X + gap;
                var r1 = new RectangleF(x0, c.Y - t / 2, wl, t);
                var r2 = new RectangleF(s < 0 ? c.X - gap - t : c.X + gap, c.Y - t / 2, t, t * 2.4f);
                g.FillRectangle(yb, r1); g.DrawRectangle(kp, r1.X, r1.Y, r1.Width, r1.Height);
                g.FillRectangle(yb, r2); g.DrawRectangle(kp, r2.X, r2.Y, r2.Width, r2.Height);
            }
            var cs = new RectangleF(c.X - t / 2, c.Y - t / 2, t, t);
            g.FillRectangle(Brushes.Black, cs); g.DrawRectangle(new Pen(Yel, h * 0.006f), cs.X, cs.Y, cs.Width, cs.Height);
        }

        // ── cinta de velocitat (esquerra) ──
        {
            var tr = new RectangleF(b.X, b.Y, tapeL, h);
            using (var tb = new SolidBrush(Tape)) g.FillRectangle(tb, tr);
            double ias = Math.Max(30, d.Ias);
            float ppk = h / 90f;   // ±45 kt a la vista
            using var tp = new Pen(Color.White, h * 0.007f);
            var ts = g.Save(); g.SetClip(tr);
            for (int k = (int)(ias - 50) / 10 * 10; k <= ias + 50; k += 10)
            {
                if (k < 30) continue;
                float y = c.Y - (float)(k - ias) * ppk;
                g.DrawLine(tp, tr.Right - w * 0.035f, y, tr.Right, y);
                if (k % 20 == 0) g.DrawString(k.ToString(), Oh.F(fs), white, tr.Right - w * 0.045f, y, RightMid);
            }
            g.Restore(ts);
            using var yp = new Pen(Yel, h * 0.012f);
            g.DrawLine(yp, tr.X + w * 0.01f, c.Y, tr.Right + w * 0.03f, c.Y);
            if (d.Mach >= 0.45)
                g.DrawString("M." + Math.Round(d.Mach * 100).ToString("00"), Oh.F(fs * 0.95f), new SolidBrush(Color.FromArgb(60, 240, 120)), tr.X + tapeL / 2f, b.Bottom - fs * 0.9f, Oh.Center);
        }

        // ── cinta d'altitud (dreta), finestra groga amb l'altitud (de 20 en 20 peus, com l'ISIS) ──
        {
            var tr = new RectangleF(b.Right - tapeR, b.Y, tapeR, h);
            using (var tb = new SolidBrush(Tape)) g.FillRectangle(tb, tr);
            double alt = d.Alt;
            float ppf = h / 1100f;   // ±550 peus a la vista
            using var tp = new Pen(Color.White, h * 0.007f);
            var ts = g.Save(); g.SetClip(new RectangleF(tr.X, tr.Y, tr.Width, h * 0.86f));
            for (int k = (int)Math.Floor((alt - 700) / 100) * 100; k <= alt + 700; k += 100)
            {
                float y = c.Y - (float)(k - alt) * ppf;
                g.DrawLine(tp, tr.X, y, tr.X + w * 0.03f, y);
                if (k % 500 == 0) g.DrawString(k.ToString(), Oh.F(fs * 0.85f), white, tr.X + w * 0.04f, y, LeftMid);
            }
            g.Restore(ts);
            var box = new RectangleF(tr.X - w * 0.01f, c.Y - fs * 0.85f, tapeR + w * 0.01f, fs * 1.7f);
            g.FillRectangle(Brushes.Black, box);
            using (var yp = new Pen(Yel, h * 0.009f)) g.DrawRectangle(yp, box.X, box.Y, box.Width, box.Height);
            int shown = (int)(Math.Round(alt / 20.0) * 20);
            g.DrawString(shown.ToString(), Oh.F(fs * 1.05f), new SolidBrush(Color.FromArgb(60, 240, 120)), box.Right - w * 0.015f, c.Y, RightMid);
            // BARO a sota (STD o hPa)
            string baro = d.Std ? "STD" : Math.Round(d.BaroMb).ToString("0");
            g.DrawString(baro, Oh.F(fs * 1.0f), new SolidBrush(Cyan), tr.X + tapeR / 2f, b.Bottom - fs * 0.9f, Oh.Center);
        }
        g.Restore(st);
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
