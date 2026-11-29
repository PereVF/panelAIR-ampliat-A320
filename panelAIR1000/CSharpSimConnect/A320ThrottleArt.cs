// Quadrant de gas nou (estil Fenix), portat de disseny/quadrant/pedrender/ThrBody.cs.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace panelAIR1000;

/// <summary>
/// Quadrant de gasos, peça 1 (només URL): el cos construït amb el calc de línies de Pere (calc/linies de la URL de disseny).
/// Costats: part cònica (on va l'escala del trim), xamfrà i tambor (on va REV…TO GA). Centre: huches, regates, franja
/// central i placa-tope. Sense serigrafia ni palanques (peces següents).
/// Coordenades del calc = píxels de la captura; Map() les passa a unitats lògiques del pedestal.
/// </summary>
internal static class ThrArt
{
    // captura → referència del pedestal: centre 466 ↔ 992,5; dalt del cos 235 ↔ 895; 1 px = 0,9286 unitats de referència
    const float K = 0.625f, Sc = 0.9286f;
    static PointF Map(float x, float y) => new((992.5f + (x - 466f) * Sc) * K, (895f + (y - 235f) * Sc) * K);
    static PointF[] Pts(JsonElement pl) => pl.EnumerateArray().Select(p => Map(p[0].GetSingle(), p[1].GetSingle())).ToArray();

    static TextureBrush? _grain;
    static TextureBrush Grain()
    {
        if (_grain != null) return _grain;
        var bmp = new Bitmap(96, 96, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var rnd = new Random(41);
        for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++)
            {
                int n = rnd.Next(-6, 7);
                bmp.SetPixel(x, y, n >= 0 ? Color.FromArgb(n * 2, 255, 255, 255) : Color.FromArgb(-n * 3, 0, 0, 0));
            }
        _grain = new TextureBrush(bmp) { WrapMode = WrapMode.Tile };
        _grain.ScaleTransform(0.35f, 0.35f);
        return _grain;
    }
    static LinearGradientBrush HG(RectangleF r, bool flip, params (float o, Color c)[] st)
    {
        var b = new LinearGradientBrush(new PointF(r.Left - 0.01f, 0), new PointF(r.Right + 0.01f, 0), Color.Black, Color.Black) { WrapMode = WrapMode.TileFlipXY };
        var s = flip ? st.Select(q => (1 - q.o, q.c)).Reverse().ToArray() : st;
        b.InterpolationColors = new ColorBlend { Positions = s.Select(q => q.Item1).ToArray(), Colors = s.Select(q => q.Item2).ToArray() };
        return b;
    }
    static LinearGradientBrush VG(RectangleF r, params (float o, Color c)[] st)
    {
        var b = new LinearGradientBrush(new PointF(0, r.Top - 0.01f), new PointF(0, r.Bottom + 0.01f), Color.Black, Color.Black) { WrapMode = WrapMode.TileFlipXY };
        b.InterpolationColors = new ColorBlend { Positions = st.Select(q => q.o).ToArray(), Colors = st.Select(q => q.c).ToArray() };
        return b;
    }
    /// <summary>Polígon amb totes les cantonades arrodonides (radi R, o menys si el tram és curt): els trams rectes
    /// queden rectes i els angles, corbes suaus (res de xamfrans).</summary>
    internal static GraphicsPath Poly(IEnumerable<PointF> pts0, float R = 2.6f)
    {
        var src = pts0.ToList(); var pts = new List<PointF>();
        foreach (var q in src) if (pts.Count == 0 || Math.Abs(pts[^1].X - q.X) + Math.Abs(pts[^1].Y - q.Y) > 0.05f) pts.Add(q);
        if (pts.Count > 2 && Math.Abs(pts[0].X - pts[^1].X) + Math.Abs(pts[0].Y - pts[^1].Y) < 0.05f) pts.RemoveAt(pts.Count - 1);
        var p = new GraphicsPath(); int n = pts.Count;
        if (n < 3) { p.AddPolygon(pts.ToArray()); return p; }
        PointF Lerp(PointF a, PointF b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        float D(PointF a, PointF b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        PointF? last = null;
        for (int i = 0; i < n; i++)
        {
            PointF p0 = pts[(i - 1 + n) % n], p1 = pts[i], p2 = pts[(i + 1) % n];
            float d1 = D(p0, p1), d2 = D(p1, p2), r = Math.Min(R, Math.Min(d1, d2) * 0.5f);
            PointF a = Lerp(p1, p0, r / d1), b = Lerp(p1, p2, r / d2);
            if (last is PointF l) p.AddLine(l, a);
            p.AddBezier(a, Lerp(a, p1, 2f / 3f), Lerp(b, p1, 2f / 3f), b);
            last = b;
        }
        p.CloseFigure();
        return p;
    }

    // ═════════ peça 2: rodes de trim (perímetre i separació del calc; l'esquerra és el mirall de la dreta, eix 466) ═════════
    internal static JsonElement Layer(JsonElement L, string start)
    {
        foreach (var l in L.EnumerateArray()) if (l.GetProperty("name").GetString()!.StartsWith(start)) return l.GetProperty("lines");
        throw new InvalidOperationException("falta la capa " + start);
    }
    internal static (float x, float y)[] Raw(JsonElement pl) => pl.EnumerateArray().Select(p => (p[0].GetSingle(), p[1].GetSingle())).ToArray();
    // marques blanques de la roda dreta (píxels de la captura): cap de dalt, interiors, exteriors, gran del mig, cap de baix
    static readonly (float x, float y)[][] Marks =
    {
        new[] { (791f, 160f), (852f, 158f), (856f, 210f), (826f, 205f), (797f, 212f) },
        new[] { (792f, 302f), (802f, 299f), (809f, 420f), (796f, 428f) },
        new[] { (876f, 300f), (884f, 297f), (890f, 416f), (881f, 420f) },
        new[] { (824f, 532f), (878f, 530f), (880f, 668f), (822f, 670f) },
        new[] { (793f, 777f), (806f, 772f), (810f, 896f), (798f, 900f) },
        new[] { (877f, 782f), (887f, 778f), (890f, 894f), (882f, 898f) },
        new[] { (795f, 990f), (824f, 985f), (853f, 988f), (849f, 1040f), (798f, 1042f) },
    };
    // ═════════ peça 3: serigrafies (calc de la URL de disseny; les capes «mirror» es dibuixen també a l'esquerra, textos sense girar) ═════════
    internal static FontFamily SilkFont()
    {
        foreach (var n in new[] { "Bahnschrift SemiBold", "Bahnschrift", "Arial" })
            try { return new FontFamily(n); } catch { }
        return FontFamily.GenericSansSerif;
    }
    public static void DrawSilk(Graphics g, string json, Func<string, bool>? only = null)
    {
        using var d = JsonDocument.Parse(json);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var ff = SilkFont();
        const float U = Sc * K;   // 1 px del calc en unitats lògiques
        var white = Color.FromArgb(236, 226, 232, 238);
        foreach (var l in d.RootElement.EnumerateArray())
        {
            string name = l.GetProperty("name").GetString()!;
            if (only != null && !only(name)) continue;
            bool mir = l.TryGetProperty("mirror", out var mv) && mv.GetBoolean();
            bool green = name.Contains("verda"), rev = name.Contains("REV"), ctr = name.Contains("central"), trim = name.Contains("trim"), cg = name.Contains("CG");
            var col = green ? Color.FromArgb(225, 38, 148, 72) : rev ? Color.FromArgb(242, 214, 160, 42) : white;
            using var br = new SolidBrush(col);
            foreach (bool m in mir ? new[] { false, true } : new[] { false })
            {
                PointF P(JsonElement p) => Map(m ? 932f - p[0].GetSingle() : p[0].GetSingle(), p[1].GetSingle());
                foreach (var pl in l.GetProperty("lines").EnumerateArray())
                {
                    var pts = pl.EnumerateArray().Select(P).ToArray();
                    if (pts.Length < 2) continue;
                    bool closed = pts.Length > 3 && Math.Abs(pts[0].X - pts[^1].X) + Math.Abs(pts[0].Y - pts[^1].Y) < 0.01f;
                    if (closed) { g.FillPolygon(br, pts); continue; }
                    float w;
                    if (pts.Length == 2)
                    {
                        float len = MathF.Sqrt((pts[0].X - pts[1].X) * (pts[0].X - pts[1].X) + (pts[0].Y - pts[1].Y) * (pts[0].Y - pts[1].Y)) / U;
                        w = trim ? 3.0f : cg ? 2.2f : ctr ? (len > 7 ? 2.0f : 1.6f) : rev ? 2.2f : 1.6f;
                    }
                    else w = rev ? 2.2f : 1.5f;
                    using var pen = new Pen(col, w * U) { LineJoin = LineJoin.Round, StartCap = LineCap.Flat, EndCap = LineCap.Flat };
                    g.DrawLines(pen, pts);
                }
                if (!l.TryGetProperty("texts", out var tx)) continue;
                foreach (var t in tx.EnumerateArray())
                {
                    string s = t.GetProperty("t").GetString()!;
                    float x = t.GetProperty("x").GetSingle(), y = t.GetProperty("y").GetSingle(), sz = t.GetProperty("s").GetSingle(), a = t.GetProperty("a").GetSingle();
                    using var gp = new GraphicsPath(FillMode.Winding);   // (contorns de la font que se solapen: sense forats)
                    gp.AddString(s, ff, (int)FontStyle.Regular, sz * U, new PointF(0, 0), StringFormat.GenericTypographic);
                    var bb = gp.GetBounds();
                    var c = Map(m ? 932f - x : x, y);
                    using var mx = new Matrix();
                    mx.Translate(c.X, c.Y);
                    // biaix (perspectiva del tambor): la línia de base s'inclina, els pals verticals queden verticals
                    using (var sh = new Matrix(1, MathF.Tan((m ? -a : a) * MathF.PI / 180f), 0, 1, 0, 0)) mx.Multiply(sh);
                    mx.Translate(-(bb.Left + bb.Width / 2), -(bb.Top + bb.Height / 2));
                    gp.Transform(mx);
                    g.FillPath(br, gp);
                }
            }
        }
    }
    static RectangleF Bounds(List<PointF> p) { float l = p.Min(q => q.X), t = p.Min(q => q.Y); return new(l, t, p.Max(q => q.X) - l, p.Max(q => q.Y) - t); }
    /// <summary>Taques de Pere (env THR_MARKS = fitxer amb camp "json"): llista de polígons de la roda dreta en píxels del calc.</summary>
    static List<(float x, float y)[]>? UserMarks()
    {
        using var a = JsonDocument.Parse(ThrData.Marks);

        return a.RootElement.EnumerateArray().Select(Raw).ToList();
    }
    /// <summary>Costats curts en forma de U: per sota del centre de la roda (y 600,5) la U cap avall, per sobre invertida.</summary>
    static List<(float x, float y)> Bow((float x, float y)[] q)
    {
        var o = new List<(float x, float y)>();
        int n = q.Length;
        float Len(int i) { var a = q[i]; var b = q[(i + 1) % n]; return MathF.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y)); }
        bool shortPair0 = n == 4 && Len(0) + Len(2) <= Len(1) + Len(3);
        for (int i = 0; i < n; i++)
        {
            o.Add(q[i]);
            bool isShort = n == 4 && ((i % 2 == 0) == shortPair0);
            if (!isShort) continue;
            var a = q[i]; var b = q[(i + 1) % n];
            float len = Len(i), my = (a.y + b.y) / 2, bow = (my < 600.5f ? -1 : 1) * len * 0.13f;
            for (int k = 0; k <= 6; k++)
            {
                float t = 0.22f + 0.56f * k / 6f;
                o.Add((a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t + bow * MathF.Sin(MathF.PI * t)));
            }
        }
        return o;
    }
    public static void DrawWheels(Graphics g, string calcJson, bool marks = true)
    {
        using var doc = JsonDocument.Parse(calcJson);
        var L = doc.RootElement;
        var perR = Raw(Layer(L, "Roda de trim: per")[0]);
        var sepR = Raw(Layer(L, "Roda de trim: sep")[0]);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 1;
            float X(float x) => left ? 932f - x : x;
            PointF M(float x, float y) => Map(X(x), y);
            // contorn suavitzat (tall de cantonades, 4 passades): sense punxes ni xamfrans
            // (fora el vèrtex de la punxa de dalt a l'esquerra, x < 760 i y < 300: feia un angle massa agut)
            var cw = perR.Where(p => !(p.x < 760 && p.y < 300)).Select(p => M(p.x, p.y)).ToList();
            for (int it = 0; it < 4; it++)
            {
                var nx = new List<PointF>();
                for (int i = 0; i < cw.Count; i++)
                {
                    PointF a = cw[i], b = cw[(i + 1) % cw.Count];
                    nx.Add(new PointF(a.X * 0.75f + b.X * 0.25f, a.Y * 0.75f + b.Y * 0.25f));
                    nx.Add(new PointF(a.X * 0.25f + b.X * 0.75f, a.Y * 0.25f + b.Y * 0.75f));
                }
                cw = nx;
            }
            using var whole = new GraphicsPath(); whole.AddPolygon(cw.ToArray());   // contorn amb les cantonades arrodonides (sense punxes)
            var bb = whole.GetBounds();
            // ombra sobre el pedestal
            var s0 = g.Save(); g.TranslateTransform(left ? -0.8f : 0.8f, 1.6f);
            using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, whole);
            g.Restore(s0);
            // roda: negre amb una brillantor suau a un terç (llum de dalt a l'esquerra)
            using (var b = new SolidBrush(Color.FromArgb(30, 30, 33))) g.FillPath(b, whole);
            var st = g.Save(); g.SetClip(whole, CombineMode.Intersect);
            var sp = sepR.Select(p => M(p.x, p.y)).ToList();
            // ── forma abombada (tub): la llum i la foscor segueixen la corba de la roda, no una franja recta ──
            // vores fosques seguint el contorn (el tub s'allunya de la llum cap a les vores)
            for (int i = 0; i < 28; i++)   // progressió contínua (emborronat), sense escalons
            {
                float t = i / 28f;
                using (var ep = new Pen(Color.FromArgb(9, 0, 0, 0), 10f * (float)Math.Pow(1 - t, 1.4) + 0.3f) { LineJoin = LineJoin.Round }) g.DrawPath(ep, whole);
            }
            // línia de la llum: a cada alçada, entre la separació i la vora exterior (un 40 % des de dins), seguint l'arc
            float XAt(List<PointF> poly, float y, bool max)
            {
                float best = max ? float.MinValue : float.MaxValue;
                for (int i = 0; i < poly.Count; i++)
                {
                    PointF a = poly[i], b2 = poly[(i + 1) % poly.Count];
                    if ((a.Y - y) * (b2.Y - y) > 0 || Math.Abs(b2.Y - a.Y) < 1e-4f) continue;
                    float x = a.X + (b2.X - a.X) * (y - a.Y) / (b2.Y - a.Y);
                    best = max ? Math.Max(best, x) : Math.Min(best, x);
                }
                return best;
            }
            float SepX(float y)
            {
                for (int i = 0; i < sp.Count - 1; i++)
                    if ((sp[i].Y - y) * (sp[i + 1].Y - y) <= 0 && Math.Abs(sp[i + 1].Y - sp[i].Y) > 1e-4f)
                        return sp[i].X + (sp[i + 1].X - sp[i].X) * (y - sp[i].Y) / (sp[i + 1].Y - sp[i].Y);
                return y < sp[0].Y ? sp[0].X : sp[^1].X;
            }
            var hl = new List<PointF>(); float wsum = 0;
            for (float y = bb.Top + bb.Height * 0.04f; y <= bb.Bottom - bb.Height * 0.04f; y += 1f)
            {
                float xo = XAt(cw, y, !left), xi = (y >= sp[0].Y && y <= sp[^1].Y) ? SepX(y) : XAt(cw, y, left);
                if (xo == float.MinValue || xo == float.MaxValue) continue;
                hl.Add(new PointF(xi + (xo - xi) * 0.4f, y)); wsum += Math.Abs(xo - xi);
            }
            if (hl.Count > 3)
            {
                float W = wsum / hl.Count;
                for (int i = 0; i < 40; i++)   // progressió de grisos tipus gaussiana (emborronat), sense tons separats
                {
                    float t = i / 40f;
                    float wf = 0.6f * (float)Math.Sqrt(-Math.Log(0.02 + 0.98 * t) / -Math.Log(0.02));
                    using (var hp = new Pen(Color.FromArgb(3, 170, 172, 178), Math.Max(0.3f, W * wf)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawCurve(hp, hl.ToArray(), 0.5f);
                }
            }
            // cilindre (de la vora interior fins a la separació): més fosc i mat
            float dx = left ? 60 : -60;
            var cyl = new List<PointF>(sp) { new(sp[^1].X + dx, sp[^1].Y + 20), new(sp[0].X + dx, sp[0].Y - 20) };
            using (var cp = Poly(cyl))
            {
                using (var b = new SolidBrush(Color.FromArgb(7, 7, 8))) g.FillPath(b, cp);
                using (var b = HG(cp.GetBounds(), left, (0f, Color.FromArgb(0, 0, 0, 0)), (0.85f, Color.FromArgb(0, 0, 0, 0)), (1f, Color.FromArgb(40, 120, 124, 130)))) g.FillPath(b, cp);
            }
            // vora entre cilindre i roda: fil de llum molt fi
            using (var hp = new Pen(Color.FromArgb(70, 140, 146, 154), 0.4f)) g.DrawCurve(hp, sp.ToArray(), 0.4f);
            // taques blanques de Pere (URL de peces, db taques/roda): rectangles arrodonits sobre la roda, amb el volum del tub
            var umk = marks ? UserMarks() : null;   // (marks = false: les taques les dibuixa TrimArt, que les fa girar)
            if (umk != null)
            {
                var stM = g.Save();
                using (var cyP = Poly(cyl)) g.SetClip(cyP, CombineMode.Exclude);
                foreach (var mk in umk)
                {
                    var shp = Bow(mk).Select(p => M(p.x, p.y)).ToList();
                    var mbb = Bounds(shp);
                    float big = Math.Min(mbb.Width, mbb.Height);
                    using var mp = Poly(shp, Math.Clamp(big * 0.28f, 1.2f, 3.2f));
                    float yc = mbb.Top + mbb.Height / 2;
                    float xo = XAt(cw, yc, !left), xi = (yc >= sp[0].Y && yc <= sp[^1].Y) ? SepX(yc) : XAt(cw, yc, left);
                    if (Math.Abs(xo - xi) < 1f) { xi = mbb.Left; xo = mbb.Right; }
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
                    // gruix de la pintura: vora fina i suau
                    using (var pe = new Pen(Color.FromArgb(70, 30, 32, 36), 0.45f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, mp);
                    using (var pe = new Pen(Color.FromArgb(40, 255, 255, 255), 0.25f) { LineJoin = LineJoin.Round }) { var s2 = g.Save(); g.TranslateTransform(0, 0.25f); g.DrawPath(pe, mp); g.Restore(s2); }
                }
                g.Restore(stM);
            }
            // volum de dalt a baix: més fosc als extrems
            using (var b = VG(bb, (0f, Color.FromArgb(60, 0, 0, 0)), (0.15f, Color.FromArgb(0, 0, 0, 0)), (0.85f, Color.FromArgb(0, 0, 0, 0)), (1f, Color.FromArgb(80, 0, 0, 0)))) g.FillPath(b, whole);
            // marques blanques
            if (false) foreach (var mk in Marks)   // (marques blanques tretes, Pere)
            {
                using var mp = new GraphicsPath(); mp.AddClosedCurve(mk.Select(p => M(p.x, p.y)).ToArray(), 0.28f);   // cantonades arrodonides
                var mb = mp.GetBounds();
                using (var b = HG(mb, left, (0f, Color.FromArgb(222, 226, 232)), (0.5f, Color.FromArgb(206, 212, 220)), (1f, Color.FromArgb(168, 174, 182)))) g.FillPath(b, mp);
                using (var pe = new Pen(Color.FromArgb(120, 150, 156, 164), 0.4f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, mp);
            }
            g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(230, 0, 0, 0), 0.6f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, whole);
        }
    }

    public static void Draw(Graphics g, string calcJson, bool sides = true)
    {
        using var doc = JsonDocument.Parse(calcJson);
        var L = doc.RootElement;   // capes: 0 perímetre, 1 xamfrà, 2 huches, 3 regates, 4 entre huches, 5 poms, 6 placa-tope
        var per = L[0].GetProperty("lines"); var xam = L[1].GetProperty("lines");
        var hu = L[2].GetProperty("lines"); var reg = L[3].GetProperty("lines"); var cen = L[4].GetProperty("lines"); var tope = L[6].GetProperty("lines");
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // ── centre: franja entre huches i fons del conjunt ──
        var cenP = Pts(cen[0]);
        // ── costats (dret = índex 0 de cada capa, esquerre = mirall) ──
        for (int side = 0; side < 2 && sides; side++)   // (sides = false: només el centre, per al TH del panell principal)
        {
            bool left = side == 1;
            var P = Pts(per[side]);
            var outer = Pts(xam[left ? 2 : 0]);   // línia del xamfrà del costat de la part cònica
            var inner = Pts(xam[left ? 3 : 1]);   // línia del xamfrà del costat del tambor
            // perímetre: 0..4 pugen per la vora de la huca, 5 = inici de la corba exterior, …, n-2 = final de la corba, n-1 = baix
            int n = P.Length;
            var whole = Poly(P, 7f);
            var bb = whole.GetBounds();
            // base
            using (var b = new SolidBrush(Color.FromArgb(104, 122, 142))) g.FillPath(b, whole);
            // part cònica (entre la vora exterior i el xamfrà): fosca a fora, més clara cap al xamfrà
            var cone = new List<PointF>(); for (int i = 5; i <= n - 2; i++) cone.Add(P[i]); cone.AddRange(outer.Reverse());
            using (var cp = Poly(cone, 7f))
            {
                var cb = cp.GetBounds();
                using (var b = HG(cb, left, (0f, Color.FromArgb(150, 168, 188)), (0.45f, Color.FromArgb(124, 143, 164)), (0.8f, Color.FromArgb(84, 100, 118)), (1f, Color.FromArgb(46, 56, 68)))) g.FillPath(b, cp);
            }
            // xamfrà: franja estreta i fosca, amb un fil de llum al costat del tambor
            var ch = new List<PointF>(inner); ch.AddRange(outer.Reverse());
            using (var chp = Poly(ch, 7f))
            using (var b = HG(chp.GetBounds(), left, (0f, Color.FromArgb(40, 48, 58)), (0.6f, Color.FromArgb(70, 84, 100)), (1f, Color.FromArgb(58, 70, 84)))) g.FillPath(b, chp);
            using (var hp = new Pen(Color.FromArgb(150, 200, 214, 228), 0.5f)) g.DrawCurve(hp, inner, 0.4f);
            // tambor (cara on va REV … TO GA): la cara més clara, llum cap al centre
            var face = new List<PointF>(); for (int i = 0; i <= 4; i++) face.Add(P[i]);
            face.AddRange(inner); face.Add(P[n - 1]);
            using (var fp = Poly(face, 7f))
            using (var b = HG(fp.GetBounds(), left, (0f, Color.FromArgb(118, 138, 160)), (0.45f, Color.FromArgb(162, 180, 198)), (1f, Color.FromArgb(128, 147, 168)))) g.FillPath(b, fp);
            // volum del cilindre (gira sobre un eix horitzontal): fosc a dalt i a baix
            using (var b = VG(bb, (0f, Color.FromArgb(120, 10, 16, 24)), (0.14f, Color.FromArgb(25, 10, 16, 24)), (0.4f, Color.FromArgb(0, 0, 0, 0)), (0.8f, Color.FromArgb(20, 10, 16, 24)), (1f, Color.FromArgb(130, 10, 16, 24)))) g.FillPath(b, whole);
            var st = g.Save(); g.SetClip(whole, CombineMode.Intersect); g.FillPath(Grain(), whole); g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(200, 22, 28, 36), 0.8f)) g.DrawPath(pe, whole);
            whole.Dispose();
        }
        // ── franja entre huches ──
        using (var cp = Poly(cenP))
        {
            var cb = cp.GetBounds();
            using (var b = HG(cb, false, (0f, Color.FromArgb(96, 114, 134)), (0.5f, Color.FromArgb(150, 168, 188)), (1f, Color.FromArgb(96, 114, 134)))) g.FillPath(b, cp);
            using (var b = VG(cb, (0f, Color.FromArgb(110, 10, 16, 24)), (0.12f, Color.FromArgb(10, 10, 16, 24)), (0.9f, Color.FromArgb(10, 10, 16, 24)), (1f, Color.FromArgb(110, 10, 16, 24)))) g.FillPath(b, cp);
            var st = g.Save(); g.SetClip(cp, CombineMode.Intersect); g.FillPath(Grain(), cp); g.Restore(st);
        }
        // ── huches (canal de cada palanca, enfonsat) i regates (fosques, amb el fons arrodonit) ──
        for (int i = 0; i < 2; i++)
        {
            using var hp = Poly(Pts(hu[i]));
            var hb = hp.GetBounds();
            using (var b = HG(hb, false, (0f, Color.FromArgb(56, 68, 82)), (0.15f, Color.FromArgb(84, 100, 118)), (0.85f, Color.FromArgb(92, 108, 126)), (1f, Color.FromArgb(62, 74, 88)))) g.FillPath(b, hp);
            using (var b = VG(hb, (0f, Color.FromArgb(150, 0, 0, 0)), (0.05f, Color.FromArgb(30, 0, 0, 0)), (0.9f, Color.FromArgb(10, 0, 0, 0)), (1f, Color.FromArgb(120, 0, 0, 0)))) g.FillPath(b, hp);
            var st = g.Save(); g.SetClip(hp, CombineMode.Intersect); g.FillPath(Grain(), hp); g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(220, 20, 26, 32), 0.9f)) g.DrawPath(pe, hp);
            // regata
            var rp = Pts(reg[i]).ToList();
            using var gp = Poly(rp);
            using (var b = new SolidBrush(Color.FromArgb(10, 12, 15))) g.FillPath(b, gp);
            // tapa interna (Pere): superfície grisa arrodonida dins la regata, que es mou amb la maneta i la tapa sempre
            {
                var rb = gp.GetBounds();
                var inner = new RectangleF(rb.Left + 1.6f, rb.Top + 0.9f, rb.Width - 3.2f, rb.Height - 0.9f);
                using var ip = Poly(new[] { new PointF(inner.Left, inner.Top), new PointF(inner.Right, inner.Top), new PointF(inner.Right, inner.Bottom), new PointF(inner.Left, inner.Bottom) }, 1.2f);
                var sc = g.Save(); g.SetClip(gp, CombineMode.Intersect);
                // bombada: vores fosques, franja central més clara
                using (var b = HG(inner, false, (0f, Color.FromArgb(34, 44, 56)), (0.18f, Color.FromArgb(62, 76, 94)), (0.5f, Color.FromArgb(88, 106, 128)), (0.82f, Color.FromArgb(64, 78, 96)), (1f, Color.FromArgb(36, 46, 58)))) g.FillPath(b, ip);
                // de dalt (llum, prop de la maneta) a baix (més fosc), amb l'ombra de la vora de la regata a dalt
                using (var b = VG(inner, (0f, Color.FromArgb(150, 0, 0, 0)), (0.025f, Color.FromArgb(0, 0, 0, 0)), (0.35f, Color.FromArgb(0, 0, 0, 0)), (1f, Color.FromArgb(110, 0, 0, 0)))) g.FillPath(b, ip);
                var s2 = g.Save(); g.SetClip(ip, CombineMode.Intersect); g.FillPath(Grain(), ip); g.Restore(s2);
                using (var pe = new Pen(Color.FromArgb(160, 8, 10, 14), 0.5f)) g.DrawPath(pe, ip);
                g.Restore(sc);
            }
            using (var pe = new Pen(Color.FromArgb(140, 120, 138, 158), 0.5f)) g.DrawPath(pe, gp);
        }
        // ── placa-tope ──
        using (var tp = Poly(Pts(tope[0])))
        {
            var tb = tp.GetBounds();
            var s0 = g.Save(); g.TranslateTransform(0.6f, 1.4f);
            using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, tp);
            g.Restore(s0);
            using (var b = VG(tb, (0f, Color.FromArgb(170, 186, 204)), (0.3f, Color.FromArgb(132, 150, 170)), (1f, Color.FromArgb(92, 108, 126)))) g.FillPath(b, tp);
            var st = g.Save(); g.SetClip(tp, CombineMode.Intersect); g.FillPath(Grain(), tp); g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(200, 22, 28, 36), 0.8f)) g.DrawPath(pe, tp);
            using (var hp = new Pen(Color.FromArgb(160, 220, 230, 240), 0.5f)) g.DrawLine(hp, tb.Left + 1, tb.Top + 0.4f, tb.Right - 1, tb.Top + 0.4f);
        }
    }

    // ── per a l'app ──
    /// <summary>Calc (píxels de la captura) → unitats lògiques del pedestal.</summary>
    internal static PointF MapCalc(float x, float y) => Map(x, y);
    /// <summary>Tot el quadrant fix: rodes amb les taques, cos i serigrafies (repòs: trim 0, rodes 0).</summary>
    /// <summary>Només el centre (huches amb les tapes, franja central amb l'escala 0–45 i placa-tope): TH del panell principal.</summary>
    internal static void DrawCentre(Graphics g)
    {
        // centre i tambors (on van les escales REV … TO GA), tallat pel xamfrà: sense la part cònica ni el trim
        var a = Map(244, -100); var b = Map(688, 1100);
        var st = g.Save();
        g.SetClip(RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y), CombineMode.Intersect);
        Draw(g, ThrData.Calc);
        DrawSilk(g, ThrData.Silk, n => n.Contains("central") || n.Contains("TO GA") || n.Contains("REV"));
        g.Restore(st);
    }
    /// <summary>Part fixa del quadrant del pedestal: rodes sense taques, cos i serigrafies que no giren (les del trim les fa TrimArt).</summary>
    internal static void DrawBase(Graphics g)
    {
        DrawWheels(g, ThrData.Calc, marks: false);
        Draw(g, ThrData.Calc);
        DrawSilk(g, ThrData.Silk, n => !(n.Contains("trim") || n.Contains("CG") || n.Contains("verda")));
    }
    internal static void DrawAll(Graphics g)
    {
        DrawWheels(g, ThrData.Calc);
        Draw(g, ThrData.Calc);
        DrawSilk(g, ThrData.Silk);
    }
}
/// <summary>
/// Quadrant de gas nou del pedestal (cos, rodes de trim amb les taques i serigrafies), dibuixat amb ThrArt.
/// Es guarda en una imatge a l'escala de pantalla: el dibuix és pesat i les palanques el fan repintar sovint.
/// </summary>
internal sealed class OhQuadrant : OhSilk
{
    Bitmap? _bmp; float _bs;
    public OhQuadrant()
    {
        var a = ThrArt.MapCalc(20, 110); var b = ThrArt.MapCalc(912, 1070);
        Bounds = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
    }
    public override void Draw(Graphics g)
    {
        float s = g.Transform.Elements[0];
        if (_bmp == null || Math.Abs(_bs - s) > 0.001f)
        {
            _bmp?.Dispose();
            _bs = s;
            _bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling(Bounds.Width * s)), Math.Max(1, (int)Math.Ceiling(Bounds.Height * s)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using var bg = Graphics.FromImage(_bmp);
            bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bg.ScaleTransform(s, s);
            bg.TranslateTransform(-Bounds.X, -Bounds.Y);
            ThrArt.DrawBase(bg);   // (taques i part cònica: OhTrimWheels, que les fa girar)
        }
        var st = g.Save();
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        g.DrawImage(_bmp, Bounds);
        g.Restore(st);
    }
}