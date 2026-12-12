// Trim de profunditat del quadrant nou: taques de les rodes i part cònica (escala del trim, escala CG i banda verda) que giren.
// Portat de la pàgina de peces (disseny/quadrant/pagina-peces/index.html). Coordenades del calc (píxels de la captura del
// Fenix, roda i con drets; l'esquerra és el mirall, eix 466) → pedestal amb ThrArt.MapCalc.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace panelAIR1000;

internal static class TrimArt
{
    const float D2R = MathF.PI / 180f;

    // ═════ rodes: les taques llisquen per un cilindre y = 600,5 + 498·sin θ entre la separació i la vora exterior ═════
    const float YC = 600.5f, RW = 498f, LIMW = 89.5f * D2R;
    static readonly PointF[] OuterEdge = { new(862.5f, 194), new(872, 250), new(886.5f, 354), new(891.5f, 452), new(894.5f, 562), new(895.5f, 664), new(891, 760), new(883.5f, 881), new(877.5f, 934), new(870, 980), new(858, 1022) };
    static readonly List<PointF> Cw = new();
    static readonly PointF[] Sep;
    static readonly PointF[] Cyl;
    static readonly float YMin, YMax;
    static readonly List<PointF[]> MarksRest = new();
    static readonly List<(float th, float u)[]> MarksTU = new();
    /// <summary>Radi del cilindre de les rodes (px del calc): per passar d'un arrossegament a graus de gir.</summary>
    internal const float WheelRadius = RW;

    static TrimArt()
    {
        using (var doc = JsonDocument.Parse(ThrData.Calc))
        {
            var L = doc.RootElement;
            var per = ThrArt.Raw(ThrArt.Layer(L, "Roda de trim: per")[0]);
            Sep = ThrArt.Raw(ThrArt.Layer(L, "Roda de trim: sep")[0]).Select(p => new PointF(p.x, p.y)).ToArray();
            var cw = per.Where(p => !(p.x < 760 && p.y < 300)).Select(p => new PointF(p.x, p.y)).ToList();
            for (int it = 0; it < 4; it++)
            {
                var nx = new List<PointF>();
                for (int i = 0; i < cw.Count; i++)
                {
                    PointF a = cw[i], b = cw[(i + 1) % cw.Count];
                    nx.Add(new(a.X * .75f + b.X * .25f, a.Y * .75f + b.Y * .25f));
                    nx.Add(new(a.X * .25f + b.X * .75f, a.Y * .25f + b.Y * .75f));
                }
                cw = nx;
            }
            Cw.AddRange(cw);
        }
        YMin = Cw.Min(p => p.Y); YMax = Cw.Max(p => p.Y);
        Cyl = Sep.Concat(new[] { new PointF(Sep[^1].X - 103.4f, Sep[^1].Y + 34.5f), new PointF(Sep[0].X - 103.4f, Sep[0].Y - 34.5f) }).ToArray();
        using (var md = JsonDocument.Parse(ThrData.Marks))
            foreach (var m in md.RootElement.EnumerateArray())
            {
                var pts = m.EnumerateArray().Select(p => new PointF(p[0].GetSingle(), p[1].GetSingle())).ToArray();
                MarksRest.Add(pts);
                MarksTU.Add(pts.Select(ToTU).ToArray());
            }
        BuildCone();
    }

    internal static float LineX(PointF[] pl, float y)
    {
        if (y <= pl[0].Y) return pl[0].X + (pl[1].X - pl[0].X) * (y - pl[0].Y) / (pl[1].Y - pl[0].Y);
        for (int i = 0; i < pl.Length - 1; i++)
            if (y <= pl[i + 1].Y) return pl[i].X + (pl[i + 1].X - pl[i].X) * (y - pl[i].Y) / (pl[i + 1].Y - pl[i].Y);
        PointF a = pl[^2], b = pl[^1]; return a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
    }
    static float XAt(float y, bool max)
    {
        y = Math.Clamp(y, YMin + 0.5f, YMax - 0.5f);
        float best = max ? float.MinValue : float.MaxValue;
        for (int i = 0; i < Cw.Count; i++)
        {
            PointF a = Cw[i], b = Cw[(i + 1) % Cw.Count];
            if ((a.Y - y) * (b.Y - y) > 0 || Math.Abs(b.Y - a.Y) < 1e-4f) continue;
            float x = a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
            best = max ? Math.Max(best, x) : Math.Min(best, x);
        }
        return best;
    }
    static float SepX(float y)
    {
        for (int i = 0; i < Sep.Length - 1; i++)
            if ((Sep[i].Y - y) * (Sep[i + 1].Y - y) <= 0) return Sep[i].X + (Sep[i + 1].X - Sep[i].X) * (y - Sep[i].Y) / (Sep[i + 1].Y - Sep[i].Y);
        return y < Sep[0].Y ? Sep[0].X : Sep[^1].X;
    }
    static float XIn(float y) => (y >= Sep[0].Y && y <= Sep[^1].Y) ? SepX(y) : XAt(y, false);
    static float XOut(float y) => XAt(y, true);
    static float XInT(float y) => LineX(Sep, y);
    static float XOutT(float y) => LineX(OuterEdge, y);
    static (float th, float u) ToTU(PointF p)
    {
        float th = MathF.Asin(Math.Clamp((p.Y - YC) / RW, -1f, 1f));
        return (th, (p.X - XInT(p.Y)) / (XOutT(p.Y) - XInT(p.Y)));
    }
    static PointF Proj(float th, float u)
    {
        th = Math.Clamp(th, -LIMW, LIMW);
        float y = YC + RW * MathF.Sin(th), a = XInT(y), b = XOutT(y);
        return new(a + u * (b - a), y);
    }
    /// <summary>Costats curts en U (0,13·llargada); la U canvia de sentit suaument a prop del centre de la roda.</summary>
    static List<PointF> Bow(IReadOnlyList<PointF> q)
    {
        int n = q.Count; var o = new List<PointF>();
        float Len(int i) { var a = q[i]; var b = q[(i + 1) % n]; return MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }
        bool pair0 = n == 4 && Len(0) + Len(2) <= Len(1) + Len(3);
        for (int i = 0; i < n; i++)
        {
            o.Add(q[i]);
            if (!(n == 4 && ((i % 2 == 0) == pair0))) continue;
            var a = q[i]; var b = q[(i + 1) % n]; float my = (a.Y + b.Y) / 2;
            float bw = Math.Clamp((my - YC) / 60f, -1f, 1f) * Len(i) * 0.13f;
            for (int k = 0; k <= 6; k++) { float t = 0.22f + 0.56f * k / 6f; o.Add(new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t + bw * MathF.Sin(MathF.PI * t))); }
        }
        return o;
    }
    static PointF[]? CornersAt((float th, float u)[] tu, PointF[]? raw, float d)
    {
        if (raw != null && Math.Abs(d) < 1e-6f) return raw;
        if (tu.All(c => Math.Abs(c.th + d) > MathF.PI / 2)) return null;
        return tu.Select(c => Proj(c.th + d, c.u)).ToArray();
    }

    static void CalcTransform(Graphics g)
    {
        var o = ThrArt.MapCalc(0, 0); float s = ThrArt.MapCalc(1, 0).X - o.X;
        g.TranslateTransform(o.X, o.Y); g.ScaleTransform(s, s);
    }

    /// <summary>Taques de les dues rodes amb la roda girada phiDeg graus (positiu: la superfície baixa).</summary>
    internal static void DrawMarks(Graphics g, float phiDeg)
    {
        float ph = phiDeg * D2R;
        var cen = MarksTU.Select(m => m.Average(c => c.th)).ToArray();
        float P = cen[6] - cen[0];
        ph -= P * MathF.Floor(ph / P);   // el patró es repeteix cada P: n'hi ha prou amb un període (la roda pot fer 8,75 voltes)
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 1;
            var st = g.Save();
            CalcTransform(g);
            if (left) { g.TranslateTransform(932, 0); g.ScaleTransform(-1, 1); }
            using var outline = new GraphicsPath(); outline.AddPolygon(Cw.ToArray());
            using var cyl = new GraphicsPath(); cyl.AddPolygon(Cyl);
            g.SetClip(outline, CombineMode.Intersect);
            g.SetClip(cyl, CombineMode.Exclude);
            using var all = new GraphicsPath();
            for (int nn = -4; nn <= 4; nn++)
                for (int k = 0; k < 6; k++)
                {
                    float d = ph + nn * P;
                    PointF[]? cs;
                    if (k == 0)
                    {
                        // cap: de la forma de dalt (taca 0) a la de baix (taca 6) segons on és
                        if (Math.Abs(d) < 1e-6f) cs = MarksRest[0];
                        else if (Math.Abs(d - P) < 1e-6f) cs = MarksRest[6];
                        else
                        {
                            var a = MarksTU[0]; var b = MarksTU[6].Select(c => (c.th - P, c.u)).ToArray();
                            float w = Math.Clamp(d / P, 0f, 1f); w = w * w * (3 - 2 * w);
                            if (a.Length != b.Length) w = w < 0.5f ? 0 : 1;
                            var m = w == 0 ? a : w == 1 ? b : a.Select((q, i) => (q.th + (b[i].Item1 - q.th) * w, q.u + (b[i].u - q.u) * w)).ToArray();
                            cs = CornersAt(m, null, d);
                        }
                    }
                    else cs = CornersAt(MarksTU[k], MarksRest[k], d);
                    if (cs == null) continue;
                    var shp = Bow(cs);
                    float l = shp.Min(q => q.X), r = shp.Max(q => q.X), t = shp.Min(q => q.Y), bt = shp.Max(q => q.Y);
                    if (bt - t < 0.3f) continue;
                    float R = Math.Clamp(Math.Min(r - l, bt - t) * 0.28f, 2.07f, 5.52f);
                    using var mp = ThrArt.Poly(shp, R);
                    float yc = (t + bt) / 2, xi = XIn(yc), xo = XOut(yc);
                    if (Math.Abs(xo - xi) < 1) { xi = l; xo = r; }
                    using (var lb = new LinearGradientBrush(new PointF(xi, yc), new PointF(xo, yc), Color.Black, Color.Black) { WrapMode = WrapMode.TileFlipXY })
                    {
                        const int N = 16; var pos = new float[N]; var col = new Color[N];
                        for (int i = 0; i < N; i++)
                        {
                            float u = i / (N - 1f); pos[i] = u;
                            float f = 0.56f + 0.44f * MathF.Exp(-MathF.Pow((u - 0.4f) / 0.34f, 2));
                            col[i] = Color.FromArgb((int)(214 * f + 22), (int)(218 * f + 22), (int)(224 * f + 22));
                        }
                        lb.InterpolationColors = new ColorBlend { Positions = pos, Colors = col };
                        g.FillPath(lb, mp);
                    }
                    using (var pe = new Pen(Color.FromArgb(70, 30, 32, 36), 0.78f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, mp);
                    using (var pe = new Pen(Color.FromArgb(40, 255, 255, 255), 0.43f) { LineJoin = LineJoin.Round }) { var s2 = g.Save(); g.TranslateTransform(0, 0.43f); g.DrawPath(pe, mp); g.Restore(s2); }
                    all.AddPath(mp, false);
                }
            // volum de dalt a baix i contorn negre, només sobre les taques
            g.SetClip(all, CombineMode.Intersect);
            using (var vg = new LinearGradientBrush(new PointF(0, YMin - 0.01f), new PointF(0, YMax + 0.01f), Color.Black, Color.Black) { WrapMode = WrapMode.TileFlipXY })
            {
                vg.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0f, 0.15f, 0.85f, 1f },
                    Colors = new[] { Color.FromArgb(60, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(80, 0, 0, 0) }
                };
                g.FillPath(vg, outline);
            }
            using (var pe = new Pen(Color.FromArgb(230, 0, 0, 0), 1.03f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, outline);
            g.Restore(st);
        }
    }

    // ═════ part cònica: y = 596 + 360·sin θ, 18° per unitat de trim; θ = 0 a k = 0,65 (ajustat a la captura) ═════
    const float CY = 596, CR = 360, CD = 18 * D2R, CK0 = 0.65f, CLIM = 88 * D2R;
    static readonly PointF[] XA = { new(672, 240), new(679, 300), new(683, 400), new(685, 560), new(684, 720), new(680, 850), new(670, 955) };
    static readonly PointF[] XP = { new(754.5f, 285), new(759.5f, 320), new(763.5f, 379), new(768, 450), new(771, 560), new(770, 680), new(765.5f, 793), new(756.5f, 880), new(750.5f, 907) };
    static readonly PointF[] CClip = { new(672, 240), new(675.5f, 236), new(706.5f, 253), new(754.5f, 285), new(759.5f, 320), new(763.5f, 379), new(768, 450), new(771, 560), new(770, 680), new(765.5f, 793), new(756.5f, 880), new(750.5f, 907), new(701.5f, 938), new(674.5f, 958), new(670, 955), new(680, 850), new(684, 720), new(685, 560), new(683, 400), new(679, 300) };
    static float Cxa(float y) => LineX(XA, y);
    static float Cxp(float y) => LineX(XP, y);
    static (float th, float u) CTU(float x, float y) { float th = MathF.Asin(Math.Clamp((y - CY) / CR, -1f, 1f)); return (th, (x - Cxa(y)) / (Cxp(y) - Cxa(y))); }
    static PointF CP(float th, float u) { th = Math.Clamp(th, -CLIM, CLIM); float y = CY + CR * MathF.Sin(th), a = Cxa(y), b = Cxp(y); return new(a + u * (b - a), y); }
    static float ThOf(float k) => (CK0 - k) * CD;
    static float Interp(List<(float th, float v)> tab, float th)
    {
        if (th <= tab[0].th) return tab[0].v;
        for (int i = 0; i < tab.Count - 1; i++)
            if (th <= tab[i + 1].th) return tab[i].v + (tab[i + 1].v - tab[i].v) * (th - tab[i].th) / (tab[i + 1].th - tab[i].th);
        return tab[^1].v;
    }
    sealed class CTick { public float th, u, L; }
    sealed class CText
    {
        public string t = ""; public float th, u, s, a, th0; public List<(float th, float v)>? tab;
        GraphicsPath? _glyph; RectangleF _gb;
        /// <summary>Contorn de les lletres (fet un sol cop: AddString és lent) i el seu rectangle.</summary>
        public (GraphicsPath path, RectangleF bounds) Glyph(FontFamily ff)
        {
            if (_glyph == null)
            {
                _glyph = new GraphicsPath(FillMode.Winding);
                _glyph.AddString(t, ff, (int)FontStyle.Regular, s, new PointF(0, 0), StringFormat.GenericTypographic);
                _gb = _glyph.GetBounds();
            }
            return (_glyph, _gb);
        }
    }
    static readonly List<CTick> Ticks = new();
    static readonly List<CText> Texts = new();
    static List<(float th, float v)> TT = new(), TA = new();
    static readonly List<(float th, float u)> Main = new();
    static readonly List<(float th, float u)[]> CgLines = new();
    static readonly List<(float th, float u)[]> Green = new();

    static void BuildCone()
    {
        using var d = JsonDocument.Parse(ThrData.Silk);
        JsonElement? trim = null, cg = null, gr = null;
        foreach (var l in d.RootElement.EnumerateArray())
        {
            var n = l.GetProperty("name").GetString()!;
            if (n.Contains("trim")) trim = l; else if (n.Contains("CG")) cg = l; else if (n.Contains("verda")) gr = l;
        }
        if (trim == null || cg == null || gr == null) return;
        static PointF Pt(JsonElement p) => new(p[0].GetSingle(), p[1].GetSingle());
        static (float th, float u)[] Conv(JsonElement pl) => pl.EnumerateArray().Select(p => CTU(p[0].GetSingle(), p[1].GetSingle())).ToArray();
        CText Txt(JsonElement t)
        {
            var (th, u) = CTU(t.GetProperty("x").GetSingle(), t.GetProperty("y").GetSingle());
            return new CText { t = t.GetProperty("t").GetString()!, th = th, u = u, s = t.GetProperty("s").GetSingle(), a = t.GetProperty("a").GetSingle(), th0 = th };
        }
        var lines = trim.Value.GetProperty("lines").EnumerateArray().ToList();
        // marques: ordre del calc 4 UP, 3 UP, 2 UP, 1 UP, 0, 1 DN, 2 DN, 3 DN (k = 4 … -3)
        var tickByK = new Dictionary<int, (CTick tk, float ang)>();
        for (int i = 1; i < lines.Count; i++)
        {
            var s = Pt(lines[i][0]); var e = Pt(lines[i][1]); var (th, u) = CTU(s.X, s.Y);
            var tk = new CTick { th = th, u = u, L = MathF.Sqrt((e.X - s.X) * (e.X - s.X) + (e.Y - s.Y) * (e.Y - s.Y)) };
            float ang = MathF.Atan2(e.Y - s.Y, e.X - s.X);
            Ticks.Add(tk); TT.Add((th, ang)); tickByK[5 - i] = (tk, ang);
        }
        TT = TT.OrderBy(q => q.th).ToList();
        var texts = trim.Value.GetProperty("texts").EnumerateArray().Select(Txt).ToList();
        TA = texts.Select(t => (t.th, t.a)).OrderBy(q => q.th).ToList();
        bool IsNum(CText t) => char.IsDigit(t.t[0]);
        var SN = texts.Where(IsNum).Select(t => (t.th, t.s)).OrderBy(q => q.th).ToList();
        var SL = texts.Where(t => !IsNum(t)).Select(t => (t.th, t.s)).OrderBy(q => q.th).ToList();
        foreach (var t in texts) t.tab = IsNum(t) ? SN : SL;
        Texts.AddRange(texts);
        // número i etiqueta de cada k
        var byK = new Dictionary<int, (CText num, CText? lab)>(); int ki = 4;
        foreach (var t in texts) { if (IsNum(t)) { byK[ki] = (t, null); ki--; } else if (byK.TryGetValue(ki + 1, out var v)) byK[ki + 1] = (v.num, t); }
        // allargament: 5 … 13 UP i 13,5 (plantilla 1 UP) i 4 DN (plantilla 1 DN)
        void AddK(float k, int tk, string txt)
        {
            var t0 = tickByK[tk].tk; float dd = ThOf(k) - t0.th;
            Ticks.Add(new CTick { th = t0.th + dd, u = t0.u, L = t0.L });
            var tpl = byK[tk];
            Texts.Add(new CText { t = txt, th = tpl.num.th + dd, u = tpl.num.u, s = tpl.num.s, a = tpl.num.a, th0 = tpl.num.th, tab = tpl.num.tab });
            if (tpl.lab != null) Texts.Add(new CText { t = tpl.lab.t, th = tpl.lab.th + dd, u = tpl.lab.u, s = tpl.lab.s, a = tpl.lab.a, th0 = tpl.lab.th, tab = tpl.lab.tab });
        }
        for (int k = 5; k <= 13; k++) AddK(k, 1, k.ToString());
        AddK(13.5f, 1, "13.5");
        AddK(-4, -1, "4");
        // línia principal, allargada per dalt i per baix
        var ml = Conv(lines[0]);
        Main.Add((ThOf(13.9f), ml[0].u)); Main.AddRange(ml); Main.Add((ThOf(-4.4f), ml[^1].u));
        foreach (var pl in cg.Value.GetProperty("lines").EnumerateArray()) CgLines.Add(Conv(pl));
        Texts.AddRange(cg.Value.GetProperty("texts").EnumerateArray().Select(Txt));   // (sense taula: mida segons cos θ)
        foreach (var pl in gr.Value.GetProperty("lines").EnumerateArray()) Green.Add(Conv(pl));
    }
    static List<(float th, float u)> Dens(IReadOnlyList<(float th, float u)> pl, float step = 0.6f * D2R)
    {
        var o = new List<(float th, float u)>();
        for (int i = 0; i < pl.Count - 1; i++)
        {
            var a = pl[i]; var b = pl[i + 1]; int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(b.th - a.th) / step));
            for (int j = 0; j < n; j++) o.Add((a.th + (b.th - a.th) * j / n, a.u + (b.u - a.u) * j / n));
        }
        o.Add(pl[^1]); return o;
    }

    /// <summary>Part cònica girada segons el trim (graus, el valor de l'indicador: + UP, − DN). La fletxa ► és fixa al calc.</summary>
    internal static void DrawCone(Graphics g, float trimDeg)
    {
        float d = trimDeg * CD;
        var wh = Color.FromArgb(236, 226, 232, 238); var gn = Color.FromArgb(225, 38, 148, 72);
        var ff = ThrArt.SilkFont();
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 1;
            float MX(float x) => left ? 932 - x : x;
            PointF P(float th, float u) { var p = CP(th + d, u); return new(MX(p.X), p.Y); }
            bool Vis(float th) => Math.Abs(th + d) < CLIM;
            var st = g.Save();
            CalcTransform(g);
            using (var cp = new GraphicsPath()) { cp.AddPolygon(CClip.Select(q => new PointF(MX(q.X), q.Y)).ToArray()); g.SetClip(cp, CombineMode.Intersect); }
            // banda verda
            using (var br = new SolidBrush(gn))
                foreach (var pl in Green) { var pts = Dens(pl).Select(q => P(q.th, q.u)).ToArray(); if (pts.Length > 2) g.FillPolygon(br, pts); }
            void Poly(IReadOnlyList<(float th, float u)> pl, float w)
            {
                var pts = Dens(pl).Where(q => Vis(q.th)).Select(q => P(q.th, q.u)).ToArray();
                if (pts.Length < 2) return;
                using var pe = new Pen(wh, w) { LineJoin = LineJoin.Round };
                g.DrawLines(pe, pts);
            }
            Poly(Main, 1.5f);
            foreach (var t in Ticks)
            {
                if (!Vis(t.th)) continue;
                var p = P(t.th, t.u); float ang = Interp(TT, t.th + d); if (left) ang = MathF.PI - ang;
                using var pe = new Pen(wh, 3f);
                g.DrawLine(pe, p, new PointF(p.X + t.L * MathF.Cos(ang), p.Y + t.L * MathF.Sin(ang)));
            }
            foreach (var pl in CgLines) Poly(pl, pl.Length == 2 ? 2.2f : 1.5f);
            using var tb = new SolidBrush(wh);
            foreach (var t in Texts)
            {
                if (!Vis(t.th)) continue;
                float th = t.th + d, f;
                if (t.tab != null)
                {
                    var tab = t.tab;
                    float Sz(float q) { float lo = tab[0].th, hi = tab[^1].th, v = Interp(tab, q); return q < lo ? v * MathF.Cos(q) / MathF.Cos(lo) : q > hi ? v * MathF.Cos(q) / MathF.Cos(hi) : v; }
                    f = Sz(th) / Sz(t.th0);
                }
                else f = MathF.Cos(th) / MathF.Cos(t.th0);
                if (f <= 0.05f) continue;
                float a = t.a + (Interp(TA, th) - Interp(TA, t.th0)); if (left) a = -a;
                var p = P(t.th, t.u);
                var (glyph, bb) = t.Glyph(ff);
                using var gp = (GraphicsPath)glyph.Clone();
                using var mx = new Matrix();
                mx.Translate(p.X, p.Y);
                using (var sh = new Matrix(1, MathF.Tan(a * D2R), 0, 1, 0, 0)) mx.Multiply(sh);
                mx.Scale(f, f);
                mx.Translate(-(bb.Left + bb.Width / 2), -(bb.Top + bb.Height / 2));
                gp.Transform(mx);
                g.FillPath(tb, gp);
            }
            g.Restore(st);
        }
    }
}

/// <summary>
/// Trim de profunditat del pedestal: rodes que es poden arrossegar (envien el trim al simulador: 1 volta = 2°) i la part
/// cònica, que gira amb el que es llegeix del simulador. Si el trim es mou fora de l'app (joystick, cabina 3D), les rodes
/// també segueixen la lectura.
/// </summary>
internal sealed class OhTrimWheels : OhElement, IOhDraggable
{
    /// <summary>Graus de gir de la roda per grau de trim (1 volta = 2°).</summary>
    public const float WheelPerTrim = 180f;
    public const float TrimMin = -4f, TrimMax = 13.5f;
    /// <summary>Trim llegit del simulador (graus de l'indicador: + UP, − DN).</summary>
    public float Trim;
    /// <summary>Gir de les rodes (graus).</summary>
    public float WheelDeg;
    readonly RectangleF _wl, _wr;
    bool _grab; float _y0, _w0; double _hold, _lastSend;

    public OhTrimWheels(string id)
    {
        Id = id;
        var a = ThrArt.MapCalc(20, 110); var b = ThrArt.MapCalc(912, 1070);
        Bounds = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
        var r0 = ThrArt.MapCalc(752, 140); var r1 = ThrArt.MapCalc(900, 1052);
        _wr = RectangleF.FromLTRB(r0.X, r0.Y, r1.X, r1.Y);
        var l0 = ThrArt.MapCalc(932 - 900, 140); var l1 = ThrArt.MapCalc(932 - 752, 1052);
        _wl = RectangleF.FromLTRB(l0.X, l0.Y, l1.X, l1.Y);
    }
    public override RectangleF DirtyBounds => Bounds;
    /// <summary>Franges que canvien amb el trim (roda i con de cada costat): per repintar només això.</summary>
    public IEnumerable<RectangleF> SideRects
    {
        get
        {
            var a = ThrArt.MapCalc(660, 110); var b = ThrArt.MapCalc(912, 1070);
            yield return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            var c = ThrArt.MapCalc(932 - 912, 110); var d = ThrArt.MapCalc(932 - 660, 1070);
            yield return RectangleF.FromLTRB(c.X, c.Y, d.X, d.Y);
        }
    }
    public override bool HitTest(PointF p) => _wl.Contains(p) || _wr.Contains(p);
    public override IEnumerable<RectangleF> HitAreas { get { yield return _wl; yield return _wr; } }
    public bool Grabbing => _grab;

    static float CalcScale => ThrArt.MapCalc(1, 0).X - ThrArt.MapCalc(0, 0).X;

    public override void PressStart(PointF p)
    {
        _grab = HitTest(p);
        _y0 = p.Y; _w0 = WheelDeg;
        _trim0 = _reachPending ? _reachTarget : Trim;
        if (_grab) Owner.RaiseCommand(Id, "BEGIN");
    }
    /// <summary>
    /// (FlightFactor, 2026-12-12) El simulador va més lent que el dit (el FF, ~1,7°/s): en deixar la roda, el trim encara es mou
    /// uns segons cap a on l'ha deixat el dit. Mentrestant, aquest moviment és el de la mateixa roda i no l'ha de tornar a girar.
    /// Només per al FF (Form1 ho activa), perquè als altres avions no canviï res.
    /// </summary>
    public static bool WaitSimReach;
    float _trim0, _reachTarget; bool _reachPending; double _reachUntil;
    /// <summary>Graus de trim girats des que s'ha començat a arrossegar (1 volta = 2°); el simulador hi suma el seu punt de partida.</summary>
    float Delta => (WheelDeg - _w0) / WheelPerTrim;
    public void DragTo(PointF p)
    {
        if (!_grab) return;
        // la superfície de la roda segueix el dit: arc = radi · angle
        float deg = (p.Y - _y0) / (TrimArt.WheelRadius * CalcScale) * 180f / MathF.PI;
        float w = _w0 + deg;   // (la roda gira lliure: el trim el limita el simulador)
        if (Math.Abs(w - WheelDeg) < 0.2f) return;
        WheelDeg = w;
        if (!Owner.SimDriven) Trim = w / WheelPerTrim;   // sense simulador, l'indicador segueix la roda
        Changed();
        if (OhThrottle.Now - _lastSend >= 0.05) Send();
    }
    void Send()
    {
        _lastSend = OhThrottle.Now;
        Owner.RaiseCommand(Id, "DELTA:" + Delta.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
    }
    public override void PressEnd()
    {
        if (!_grab) return;
        _grab = false;
        if (_bTrim != Trim) Changed();   // (el con s'havia quedat enrere per no alentir la roda)
        Send();
        _hold = OhThrottle.Now + 2.0;   // fins 2 s després, el que canvia el simulador ho ha demanat aquesta roda
        if (WaitSimReach)
        {
            _reachTarget = Math.Clamp(_trim0 + Delta, TrimMin, TrimMax);
            _reachPending = Math.Abs(_reachTarget - Trim) > 0.03f;
            _reachUntil = OhThrottle.Now + 12.0;
        }
    }
    /// <summary>Trim llegit del simulador. Retorna true si cal repintar.
    /// La roda segueix els canvis del simulador (roda de la cabina 3D, joystick...) girant el mateix que ha canviat el trim
    /// (1 volta = 2°), però mai mentre s'arrossega amb el dit ni fins 2 s després de deixar-la: aleshores el canvi és el que
    /// ha demanat la mateixa roda.</summary>
    public bool SetFromSim(float deg)
    {
        bool ch = Math.Abs(deg - Trim) > 0.005f;
        Trim = deg;
        if (_reachPending && (!WaitSimReach || OhThrottle.Now >= _reachUntil || Math.Abs(deg - _reachTarget) <= 0.03f)) _reachPending = false;
        if (!_grab && OhThrottle.Now >= _hold && !_reachPending && !float.IsNaN(_simRef))
        {
            float dw = (deg - _simRef) * WheelPerTrim;
            if (Math.Abs(dw) > 0.2f) { WheelDeg += dw; ch = true; _simRef = deg; }
        }
        else _simRef = deg;
        return ch;
    }
    float _simRef = float.NaN;

    // dues imatges separades: taques de les rodes i con (arrossegant la roda, només es refan les taques)
    double _coneT;
    Bitmap? _bmpC; float _bs, _bTrim = float.NaN, _bWheel = float.NaN;
    Bitmap Layer(Bitmap? b, float s)
    {
        if (b != null && Math.Abs(_bs - s) <= 0.001f) return b;
        b?.Dispose();
        return new Bitmap(Math.Max(1, (int)Math.Ceiling(Bounds.Width * s)), Math.Max(1, (int)Math.Ceiling(Bounds.Height * s)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
    }
    Graphics Begin(Bitmap b, float s)
    {
        var bg = Graphics.FromImage(b);
        bg.Clear(Color.Transparent);
        bg.SmoothingMode = SmoothingMode.AntiAlias;
        bg.ScaleTransform(s, s);
        bg.TranslateTransform(-Bounds.X, -Bounds.Y);
        return bg;
    }
    /// <summary>Darrer cop que s'ha dibuixat (OhThrottle.Now).</summary>
    public double LastPaint;
    public override void Draw(Graphics g)
    {
        LastPaint = OhThrottle.Now;
        float s = g.Transform.Elements[0];
        // taques de les rodes: directament (uns 4 ms). Abans anaven a una imatge intermèdia de tot el quadrant que
        // s'esborrava i es reescalava a cada moviment del dit (uns 20 ms més): era el que feia anar la roda a batzegades
        var st0 = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        TrimArt.DrawMarks(g, WheelDeg);
        g.Restore(st0);
        // con: a una imatge (només es refà quan canvia el trim), copiada píxel a píxel sense reescalar
        bool rs = _bmpC == null || Math.Abs(_bs - s) > 0.001f;
        if (rs) { _bmpC = Layer(_bmpC, s); _bs = s; }
        // (arrossegant la roda, el con es refà com a molt cada 60 ms: que no alenteixi el gir de la roda)
        if (rs || (_bTrim != Trim && (!_grab || OhThrottle.Now - _coneT >= 0.06)))
        { _bTrim = Trim; _coneT = OhThrottle.Now; using var bg = Begin(_bmpC!, s); TrimArt.DrawCone(bg, Trim); }
        var pts = new[] { new PointF(Bounds.X, Bounds.Y) };
        g.Transform.TransformPoints(pts);
        var st = g.Save();
        g.ResetTransform();
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.None;
        g.DrawImage(_bmpC!, new Rectangle((int)MathF.Round(pts[0].X), (int)MathF.Round(pts[0].Y), _bmpC!.Width, _bmpC.Height));
        g.Restore(st);
    }
    /// <summary>(sense efecte: només perquè les zones de les rodes surtin en gris amb el botó del dit)</summary>
    public override void Tap(PointF p) { }
}
