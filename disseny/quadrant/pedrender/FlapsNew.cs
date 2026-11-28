using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

/// <summary>
/// Prova (només URL) de la palanca FLAPS nova, segons la captura de Pere: dues guies d'alumini raspallat a banda i banda
/// d'una ranura fosca amb raspalls, marques 1 / 2 / 3 / FULL a cada guia, i pom negre brillant (cares de dalt i davant,
/// lleugerament cònic, sense ombra projectada) amb una forquilla curta que entra a la ranura.
/// Coordenades lògiques del pedestal (les mateixes que l'element de l'app).
/// </summary>
static class FlapsNew
{
    static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // ── còpia de l'estil de l'SPEED BRAKE (OhSpeedBrake.Draw) ──
    static readonly Color PlateHi = Color.FromArgb(144, 156, 168);
    static void SbSlot(Graphics g, RectangleF slot, float cx, float hw)
    {
        using var sp = Round(slot, hw * 0.8f);
        using (var sb = new LinearGradientBrush(new RectangleF(slot.X - 0.01f, 0, slot.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
        { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(10, 11, 12), Color.FromArgb(46, 48, 50), Color.FromArgb(30, 31, 33), Color.FromArgb(46, 48, 50), Color.FromArgb(10, 11, 12) }, Positions = new[] { 0f, 0.22f, 0.5f, 0.78f, 1f } } })
            g.FillPath(sb, sp);
        using (var tx = new Pen(Color.FromArgb(28, 0, 0, 0), 0.5f))
            for (float ty = slot.Y + 2f; ty < slot.Bottom - 2f; ty += 1.6f)
                g.DrawLine(tx, slot.X + hw * 0.25f, ty, slot.Right - hw * 0.25f, ty + 0.4f);
        var groove = RectangleF.FromLTRB(cx - hw * 0.25f, slot.Y + hw * 0.5f, cx + hw * 0.25f, slot.Bottom - hw * 0.5f);
        using (var gp0 = Round(groove, hw * 0.35f)) using (var gb0 = new SolidBrush(Color.FromArgb(4, 4, 5))) g.FillPath(gb0, gp0);
        using (var lip = new Pen(Color.FromArgb(120, PlateHi), 0.6f)) { var st0 = g.Save(); g.TranslateTransform(0.5f, 0.5f); g.DrawPath(lip, sp); g.Restore(st0); }
        using (var ep = new Pen(Color.FromArgb(220, 8, 10, 12), 0.8f)) g.DrawPath(ep, sp);
    }
    static void SbNeck(Graphics g, RectangleF slot, float cx, float hw, float shw, float stemTop, float stemBot, float gw)
    {
        var stem = RectangleF.FromLTRB(cx - shw, stemTop, cx + shw, stemBot);
        float entryY = stem.Bottom - shw * 0.7f;
        var lens = new RectangleF(cx - shw * 1.3f, entryY - shw * 1.5f, shw * 2.6f, shw * 3.0f);
        using var slotPath = Round(slot, hw * 0.8f);
        var grooveR = RectangleF.FromLTRB(cx - hw * 0.25f, slot.Y, cx + hw * 0.25f, slot.Bottom);
        float ecx = cx, ecy = lens.Y + lens.Height / 2f, gwh = hw * 0.25f, fr = gwh * 2f * 0.45f;
        List<PointF> Side(float a, float b, int sg)
        {
            var pts = new List<PointF>();
            if (gwh >= a * 0.98f) return pts;
            float ti = MathF.Acos(gwh / a);
            PointF E(float t) => new(ecx + sg * a * MathF.Cos(t), ecy + b * MathF.Sin(t));
            float sp = MathF.Sqrt(a * a * MathF.Sin(ti) * MathF.Sin(ti) + b * b * MathF.Cos(ti) * MathF.Cos(ti));
            float dt = Math.Min(fr / Math.Max(sp, 0.01f), ti * 0.8f);
            void Fillet(PointF p0, PointF c, PointF p1)
            { for (int i = 0; i <= 8; i++) { float u = i / 8f, v = 1 - u; pts.Add(new PointF(v * v * p0.X + 2 * u * v * c.X + u * u * p1.X, v * v * p0.Y + 2 * u * v * c.Y + u * u * p1.Y)); } }
            var cTop = E(-ti); var cBot = E(ti);
            Fillet(new PointF(cTop.X, cTop.Y - fr), cTop, E(-ti + dt));
            for (int i = 1; i < 24; i++) { float t = -ti + dt + (2 * (ti - dt)) * i / 24f; pts.Add(E(t)); }
            Fillet(E(ti - dt), cBot, new PointF(cBot.X, cBot.Y + fr));
            return pts;
        }
        void Run(Pen pen, List<PointF> pts, Func<PointF, bool> keep)
        {
            var run = new List<PointF>();
            foreach (var q in pts) { if (keep(q)) run.Add(q); else { if (run.Count > 1) g.DrawLines(pen, run.ToArray()); run.Clear(); } }
            if (run.Count > 1) g.DrawLines(pen, run.ToArray());
        }
        float la = lens.Width / 2f, lb2 = lens.Height / 2f;
        var sR = Side(la, lb2, 1); var sL = Side(la, lb2, -1);
        var stClip = g.Save();
        g.SetClip(slotPath, CombineMode.Intersect);
        g.SetClip(grooveR, CombineMode.Exclude);
        if (sR.Count > 2)
        {
            var hole = new List<PointF>(sR); var rl = new List<PointF>(sL); rl.Reverse(); hole.AddRange(rl);
            using (var lp = new GraphicsPath()) { lp.AddPolygon(hole.ToArray()); using var lb = new SolidBrush(Color.FromArgb(4, 4, 5)); g.FillPath(lb, lp); }
            using (var rp = new Pen(Color.FromArgb(150, 92, 96, 102), shw * 0.18f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            { Run(rp, sR, q => q.Y <= ecy - lb2 * 0.34f); Run(rp, sL, q => q.Y <= ecy - lb2 * 0.34f); }
            using (var rp2 = new Pen(Color.FromArgb(200, 8, 8, 9), shw * 0.12f) { LineJoin = LineJoin.Round })
            { g.DrawLines(rp2, sR.ToArray()); g.DrawLines(rp2, sL.ToArray()); }
        }
        g.Restore(stClip);
        float sry = shw * lb2 / la;
        using (var stp = new GraphicsPath())
        {
            float rr = Math.Min(gw * 0.14f, shw);
            stp.AddArc(stem.X, stem.Y, rr * 2, rr * 2, 180, 90);
            stp.AddArc(stem.Right - rr * 2, stem.Y, rr * 2, rr * 2, 270, 90);
            stp.AddArc(new RectangleF(stem.X, entryY - sry, stem.Width, sry * 2), 0, 180);
            stp.CloseFigure();
            using (var stb = new LinearGradientBrush(new RectangleF(stem.X - 0.01f, 0, stem.Width + 0.02f, 1), Color.FromArgb(10, 10, 12), Color.FromArgb(50, 52, 56), 0f)) g.FillPath(stb, stp);
            var fade = RectangleF.FromLTRB(stem.X - 0.3f, entryY - shw * 0.6f, stem.Right + 0.3f, entryY + sry + 0.3f);
            var stF = g.Save(); g.SetClip(stp, CombineMode.Intersect);
            using (var fb = new LinearGradientBrush(new RectangleF(fade.X, fade.Y - 0.01f, fade.Width, fade.Height + 0.02f), Color.FromArgb(0, 4, 4, 5), Color.FromArgb(235, 4, 4, 5), 90f))
                g.FillRectangle(fb, fade);
            g.Restore(stF);
        }
        var stClip2 = g.Save();
        g.SetClip(slotPath, CombineMode.Intersect);
        g.SetClip(grooveR, CombineMode.Exclude);
        using (var lip = new Pen(Color.FromArgb(220, 40, 42, 45), shw * 0.22f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
        { Run(lip, sR, q => q.Y >= ecy + lb2 * 0.42f); Run(lip, sL, q => q.Y >= ecy + lb2 * 0.42f); }
        using (var lipHi = new Pen(Color.FromArgb(120, 110, 114, 120), shw * 0.08f) { LineJoin = LineJoin.Round })
        {
            var iR = Side(la - shw * 0.08f, lb2 - shw * 0.08f, 1); var iL = Side(la - shw * 0.08f, lb2 - shw * 0.08f, -1);
            Run(lipHi, iR, q => q.Y >= ecy + lb2 * 0.64f); Run(lipHi, iL, q => q.Y >= ecy + lb2 * 0.64f);
        }
        g.Restore(stClip2);
    }

    /// <summary>
    /// Voltant de la hucha: peça rectangular (cantonades vives) del color del pedestal, bombada com un tros de cilindre:
    /// la part més alta (més a prop de la vista) a l'alçada del 2; 0 i FULL gairebé a l'alçada del pedestal.
    /// Només amb llum/ombra i unes parets laterals que s'eixamplen on la peça és més alta.
    /// </summary>
    static void DrawSurround(Graphics g, RectangleF r, float peakY)
    {
        LastSurround = r;
        float span = Math.Max(peakY - r.Top, r.Bottom - peakY);
        float H(float yy) { float t = (yy - peakY) / span; return MathF.Sqrt(Math.Max(0f, 1f - t * t)); }   // 0..1 alçada
        const float wallMax = 3.2f;
        // parets laterals (es veuen més gruixudes on la peça és més alta)
        foreach (int sg in new[] { -1, 1 })
        {
            float ex = sg < 0 ? r.Left : r.Right;
            var pts = new List<PointF>();
            for (int i = 0; i <= 40; i++) { float yy = r.Top + r.Height * i / 40f; pts.Add(new PointF(ex, yy)); }
            for (int i = 40; i >= 0; i--) { float yy = r.Top + r.Height * i / 40f; pts.Add(new PointF(ex + sg * wallMax * (0.15f + 0.85f * H(yy)), yy)); }
            using var wp = new GraphicsPath(); wp.AddPolygon(pts.ToArray());
            using var wb = new SolidBrush(sg < 0 ? Color.FromArgb(58, 70, 82) : Color.FromArgb(44, 54, 64));
            g.FillPath(wb, wp);
        }
        // ombra curta a sota (sobre el pedestal)
        // cara de dalt: color del pedestal; més clara on és més alta (al 2), més fosca cap a 0 i FULL
        using (var fb = new LinearGradientBrush(new RectangleF(r.X, r.Top - 0.01f, r.Width, r.Height + 0.02f), Color.Black, Color.Black, 90f))
        {
            var cols = new List<Color>(); var pos = new List<float>();
            for (int i = 0; i <= 16; i++)
            {
                float u = i / 16f, h = H(r.Top + r.Height * u);
                // la llum ve de dalt (cap al morro): la banda de dalt del bony una mica més clara que la de baix
                float side = (r.Top + r.Height * u) < peakY ? 1f : 0.85f;
                float k = 0.80f + 0.30f * h * side;
                cols.Add(Color.FromArgb(Math.Min(255, (int)(96 * k)), Math.Min(255, (int)(114 * k)), Math.Min(255, (int)(130 * k))));
                pos.Add(u);
            }
            fb.InterpolationColors = new ColorBlend { Colors = cols.ToArray(), Positions = pos.ToArray() };
            g.FillRectangle(fb, r);
        }
        // arestes: dalt clara (rep llum), baix fosca
        using (var hp = new Pen(Color.FromArgb(140, 150, 168, 184), 0.6f)) g.DrawLine(hp, r.Left, r.Top + 0.3f, r.Right, r.Top + 0.3f);
        // baix: la mateixa unió que a dalt (sense ratlla fosca)
        using (var hp2 = new Pen(Color.FromArgb(140, 150, 168, 184), 0.6f)) g.DrawLine(hp2, r.Left, r.Bottom - 0.3f, r.Right, r.Bottom - 0.3f);
    }

    public static int Layer;
    public static float LastGripCy;
    public static RectangleF LastSurround;
    public static float EarCy(float y, float gh) => y + gh / 2 - gh * 0.015f;

    public static void Draw(Graphics g, RectangleF gate, float[] det, string[] lab, float gw, float gh, float y)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        float cx = gate.X + gate.Width / 2, W = gate.Width;
        float slotW = W * 0.22f, plateW = W * 0.30f, gap = W * 0.015f;
        float top = det[0] - W * 0.27f, bot = det[^1] + W * 0.16f;
        // conjunt més baix: es retalla per baix (27 px a 4K) perquè la distància fins a la vora de baix del mòdul sigui
        // la mateixa que a dalt; tot (ratlles, forat, pom) s'escala proporcionalment des de dalt
        {
            float cut = 27f / 3.072f, kk = (bot - top - cut) / (bot - top), t0 = top;
            float M(float v) => t0 + (v - t0) * kk;
            det = det.Select(M).ToArray(); y = M(y); bot = M(bot);
        }
        // la posició la marca el coll dins la hucha (com a l'SPEED BRAKE): el forat queda a la ratlla, el pom a sobre
        y -= gh / 2 + gh * 0.44f - slotW * 0.28f * 0.7f;
        LastGripCy = y;

        if (Layer == 2 || Layer == 3) goto knob;
        // ── ranura: idèntica a la de l'SPEED BRAKE (goma amb textura, vores amb relleu, regata central negra) ──
        var slot = RectangleF.FromLTRB(cx - slotW / 2, top + W * 0.04f, cx + slotW / 2, bot - W * 0.02f);

        // ── voltant de la hucha: una sola peça del color del pedestal, cantonades vives, bombada (la part més alta al 2) ──
        DrawSurround(g, RectangleF.FromLTRB(cx - slotW / 2 - gap - plateW, top, cx + slotW / 2 + gap + plateW, bot), det[2]);
        SbSlot(g, slot, cx, slotW / 2);
        foreach (int sg in new[] { -1, 1 })
        {
            float inner = cx + sg * (slotW / 2 + gap);

            // marques: línia vertical a prop de la ranura, ratlletes cap enfora, números; FULL acaba en L
            float lineX = inner + sg * plateW * 0.18f, tickL = plateW * 0.16f;
            using var wp = new Pen(Color.FromArgb(240, 244, 247), 0.9f);
            using var sp2 = new Pen(Color.FromArgb(120, 20, 26, 34), 0.9f);
            void Ln(Pen p, float x0, float y0, float x1, float y1) => g.DrawLine(p, x0, y0, x1, y1);
            Ln(sp2, lineX + 0.4f, det[0] - 1.5f + 0.4f, lineX + 0.4f, det[^1] + 0.4f);
            Ln(wp, lineX, det[0] - 1.5f, lineX, det[^1]);
            using var font = new Font("Arial", 6.4f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fontS = new Font("Arial", 4.8f, FontStyle.Bold, GraphicsUnit.Pixel);
            for (int i = 0; i < det.Length; i++)
            {
                float ty = det[i];
                Ln(sp2, lineX + 0.4f, ty + 0.4f, lineX + sg * tickL + 0.4f, ty + 0.4f);
                Ln(wp, lineX, ty, lineX + sg * tickL, ty);
                var f = lab[i].Length > 2 ? fontS : font;
                var sz = g.MeasureString(lab[i], f);
                float tx = sg > 0 ? lineX + tickL + 0.8f : lineX - tickL - 0.8f - sz.Width;
                float tyy = ty - sz.Height / 2;
                using (var shb = new SolidBrush(Color.FromArgb(150, 20, 26, 34))) g.DrawString(lab[i], f, shb, tx + 0.4f, tyy + 0.4f);
                using (var wb = new SolidBrush(Color.FromArgb(244, 247, 250))) g.DrawString(lab[i], f, wb, tx, tyy);
            }
        }

        knob:
        // ── pom ──
        var grip = new RectangleF(cx - gw / 2, y - gh / 2, gw, gh);
        // forquilla: coll curt fosc amb dues orelles que entra a la ranura
        // capes per a la URL: 0 tot, 1 fons+coll+llengüetes, 2 només subpom, 3 només pom
        if (Layer <= 1) {
        SbNeck(g, RectangleF.FromLTRB(cx - slotW / 2, top + W * 0.04f, cx + slotW / 2, bot - W * 0.02f), cx, slotW / 2, slotW * 0.28f, grip.Bottom - gh * 0.12f, grip.Bottom + gh * 0.44f, gw);
        }
        if (Layer <= 1)
        foreach (int sg in new[] { -1, 1 })
        {
            var ear = new RectangleF(cx + sg * slotW * 0.28f - (sg > 0 ? 0 : slotW * 0.42f), grip.Bottom - gh * 0.02f, slotW * 0.42f, gh * 0.07f);
            using var ep = Round(ear, gh * 0.03f);
            using var eb = new LinearGradientBrush(new RectangleF(0, ear.Y - 0.01f, 1, ear.Height + 0.02f), Color.FromArgb(70, 72, 76), Color.FromArgb(12, 12, 14), 90f);
            g.FillPath(eb, ep);
        }
        // ── subpom: gallet pla i més quadrat, sota el pom, en sobresurt cap a la cua ──
        if (Layer == 0 || Layer == 2)
        {
            var sp = RectangleF.FromLTRB(cx - gw * 0.39f, grip.Bottom - gh * 0.25f, cx + gw * 0.39f, grip.Bottom + gh * 0.22f);
            using var spp = Round(sp, gw * 0.09f);
            using (var sb = new LinearGradientBrush(new RectangleF(sp.X - 0.01f, 0, sp.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(10, 11, 13), Color.FromArgb(30, 33, 40), Color.FromArgb(24, 26, 32), Color.FromArgb(8, 8, 10) }, Positions = new[] { 0f, 0.35f, 0.7f, 1f } } })
                g.FillPath(sb, spp);
            // cara del davant (gruix) a baix
            var fr = RectangleF.FromLTRB(sp.X, sp.Bottom - gh * 0.07f, sp.Right, sp.Bottom);
            var st = g.Save(); g.SetClip(spp, CombineMode.Intersect);
            using (var fb = new SolidBrush(Color.FromArgb(200, 3, 3, 4))) g.FillRectangle(fb, fr);
            using (var lp = new Pen(Color.FromArgb(90, 120, 135, 160), 0.5f)) g.DrawLine(lp, sp.X + gw * 0.06f, fr.Y, sp.Right - gw * 0.06f, fr.Y);
            g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(230, 2, 2, 3), 0.6f)) g.DrawPath(pe, spp);
        }
        if (Layer == 1 || Layer == 2) return;
        // cos del pom: tot arrodonit; cap a la cua gairebé sense relleu (cara del davant molt prima)
        float rad = gw * 0.24f, tap = 0f, fh = gh * 0.10f;
        // forma "squircle": cap costat pla, tot arrodonit
        const float SqN = 3.0f;
        PointF[] SqPts(float y0, float y1)
        {
            float ax = grip.Width / 2, ay = (y1 - y0) / 2, mx = grip.X + ax, my = y0 + ay;
            var pts = new PointF[96];
            for (int i = 0; i < pts.Length; i++)
            {
                double a = i * 2 * Math.PI / pts.Length, c = Math.Cos(a), sn = Math.Sin(a);
                pts[i] = new PointF(mx + ax * (float)(Math.Sign(c) * Math.Pow(Math.Abs(c), 2 / SqN)), my + ay * (float)(Math.Sign(sn) * Math.Pow(Math.Abs(sn), 2 / SqN)));
            }
            return pts;
        }
        GraphicsPath Cone(float y0, float y1) { var pth = new GraphicsPath(); pth.AddPolygon(SqPts(y0, y1)); return pth; }
        float faceTop = grip.Bottom - fh;
        using (var whole = Cone(grip.Y, grip.Bottom))
        {
            using (var fb = new LinearGradientBrush(new RectangleF(grip.X, faceTop - 0.01f, grip.Width, fh + 0.02f), Color.FromArgb(28, 30, 36), Color.FromArgb(4, 4, 6), 90f)) g.FillPath(fb, whole);
            using (var side = new LinearGradientBrush(new RectangleF(grip.X - 0.01f, 0, grip.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(120, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(140, 0, 0, 0) }, Positions = new[] { 0f, 0.25f, 0.72f, 1f } } })
                g.FillPath(side, whole);
            using (var pe = new Pen(Color.FromArgb(230, 2, 2, 3), 0.6f)) g.DrawPath(pe, whole);
        }
        using (var tp = Cone(grip.Y, faceTop))
        {
            // negre brillant: reflex blavós fosc a dalt i al centre (com a la captura), sense blanc
            using (var tb = new LinearGradientBrush(new RectangleF(grip.X - 0.01f, 0, grip.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(8, 9, 12), Color.FromArgb(26, 30, 40), Color.FromArgb(40, 46, 60), Color.FromArgb(22, 25, 33), Color.FromArgb(6, 6, 8) },
                    Positions = new[] { 0f, 0.3f, 0.5f, 0.74f, 1f }
                }
            }) g.FillPath(tb, tp);
            using (var hb = new LinearGradientBrush(new RectangleF(grip.X, grip.Y - 0.01f, grip.Width, faceTop - grip.Y + 0.02f), Color.FromArgb(60, 120, 140, 170), Color.FromArgb(0, 120, 140, 170), 90f))
                g.FillPath(hb, tp);
            using (var pe = new Pen(Color.FromArgb(230, 2, 2, 3), 0.6f)) g.DrawPath(pe, tp);
        }
        // aresta entre les dues cares: llum fina
        {
            var ep = SqPts(grip.Y, faceTop); var low = new PointF[33];
            Array.Copy(ep, 8, low, 0, 33);
            using var ap = new Pen(Color.FromArgb(120, 140, 160, 185), 0.5f); g.DrawLines(ap, low);
        }
    }
}

