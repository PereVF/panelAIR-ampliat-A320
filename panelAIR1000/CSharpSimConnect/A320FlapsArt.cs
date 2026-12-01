using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace panelAIR1000
{
    /// <summary>
    /// Dibuix de la palanca FLAPS (dissenyat amb Pere a la URL de proves):
    /// voltant de la hucha del color del pedestal, bombat (el punt més alt al 2) i amb ombra als costats;
    /// ranura, hucha i coll idèntics als de l'SPEED BRAKE; subpom (gallet) i pom negres a sobre.
    /// Totes les mides en unitats lògiques del pedestal (1 px a 4K = 1/3,072).
    /// </summary>
    internal static class FlapsArt
    {
        const float Px = 1f / 3.072f;
        // ajustos de Pere (lliscants de la URL)
        const float PomDy = 1f * Px;          // pom respecte el coll
        const float PomCut = 0.80f;           // alçada del pom (retallat des de dalt)
        const float SubScale = 1.01f;         // mida subpom
        const float SubDy = -8f * Px;         // subpom eix Y
        const float SubRound = 0.83f;         // arrodonit subpom
        const float Shadow = 50f;             // ombra del voltant (0..100)

        public struct Geo
        {
            public float Cx, W, SlotW, PlateW, Gap, Top, Bot, Gw, Gh;
            public float[] Det;
            public RectangleF Surround => RectangleF.FromLTRB(Cx - SlotW / 2 - Gap - PlateW, Top, Cx + SlotW / 2 + Gap + PlateW, Bot);
            public RectangleF Slot => RectangleF.FromLTRB(Cx - SlotW / 2, Top + W * 0.04f, Cx + SlotW / 2, Bot - W * 0.02f);
            /// <summary>centre del pom (sense l'ajust de Pere) quan el coll és a l'alçada y de la hucha</summary>
            public float GripCy(float y) => y - (Gh / 2 + Gh * 0.44f - SlotW * 0.28f * 0.7f);
        }

        /// <summary>Geometria a partir de la guia i les ratlles originals: el conjunt es retalla 27 px per baix i tot
        /// s'escala des de dalt (mateixa distància a la vora del mòdul a dalt i a baix).</summary>
        public static Geo Build(RectangleF gate, float[] det0, float gw, float gh)
        {
            float W = gate.Width, cx = gate.X + W / 2;
            float top = det0[0] - W * 0.27f, bot = det0[^1] + W * 0.16f;
            float cut = 27f * Px, kk = (bot - top - cut) / (bot - top);
            float M(float v) => top + (v - top) * kk;
            return new Geo
            {
                Cx = cx, W = W, SlotW = W * 0.22f, PlateW = W * 0.30f, Gap = W * 0.015f,
                Top = top, Bot = M(bot), Gw = gw, Gh = gh, Det = det0.Select(M).ToArray()
            };
        }

        /// <summary>Rectangle del pom (per tocar-lo) amb el coll a l'alçada y.</summary>
        public static RectangleF PomRect(Geo q, float y)
        {
            float gBottom = q.GripCy(y) + PomDy + q.Gh / 2, h = q.Gh * PomCut;
            return RectangleF.FromLTRB(q.Cx - q.Gw / 2, gBottom - h, q.Cx + q.Gw / 2, gBottom + q.Gh * 0.22f * SubScale);
        }

        /// <summary>Tot el que es pot pintar (inclosa l'ombra i el pom a 0).</summary>
        public static RectangleF Extent(Geo q)
        {
            var s = q.Surround;
            float side = 3.2f + 40f * Px * 0.35f + 40f * Px * 1.3f + 2f;
            var p0 = PomRect(q, q.Det[0]);
            return RectangleF.FromLTRB(s.Left - side, Math.Min(s.Top, p0.Top) - 2, s.Right + side, Math.Max(s.Bottom, PomRect(q, q.Det[^1]).Bottom) + 2);
        }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.01f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        public static void Draw(Graphics g, Geo q, string[] lab, float y)
        {
            var sm = g.SmoothingMode; var th = g.TextRenderingHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            var sr = q.Surround; float peak = q.Det[2];
            DrawShadow(g, sr, peak);
            DrawSurround(g, sr, peak);
            SbSlot(g, q.Slot, q.Cx, q.SlotW / 2);
            DrawMarks(g, q, lab);
            float gcy = q.GripCy(y), gBottom0 = gcy + q.Gh / 2;   // (coll i llengüetes: sense l'ajust del pom)
            // indicador de posició: primer la peça i a sobre el coll (la peça surt de sota el coll, una ala a cada costat)
            if (PointerStyle == 0) DrawPointers(g, q, y);
            SbNeck(g, q.Slot, q.Cx, q.SlotW / 2, q.SlotW * 0.28f, gBottom0 - q.Gh * 0.12f, gBottom0 + q.Gh * 0.44f, q.Gw);
            foreach (int sg in new[] { -1, 1 })
            {
                var ear = new RectangleF(q.Cx + sg * q.SlotW * 0.28f - (sg > 0 ? 0 : q.SlotW * 0.42f), gBottom0 - q.Gh * 0.02f, q.SlotW * 0.42f, q.Gh * 0.07f);
                using var ep = Round(ear, q.Gh * 0.03f);
                using var eb = new LinearGradientBrush(new RectangleF(0, ear.Y - 0.01f, 1, ear.Height + 0.02f), Color.FromArgb(70, 72, 76), Color.FromArgb(12, 12, 14), 90f);
                g.FillPath(eb, ep);
            }
            if (PointerStyle == 1) DrawCollar(g, q, y);   // (proposta: la peça forma part del coll)
            if (PointerStyle == 2) DrawWings(g, q, y, gBottom0 + q.Gh * 0.44f);    // (proposta 2: només les ales, el coll igual)
            if (PointerStyle == 3) DrawCustomWings(g, q, y);   // (proposta 3: l'aleta dibuixada pel Pere a la calca)
            float gBottom = gBottom0 + PomDy;
            DrawSub(g, q, gBottom);
            DrawPom(g, q, gBottom);
            g.SmoothingMode = sm; g.TextRenderingHint = th;
        }

        /// <summary>
        /// Indicador de posició (foto de Pere): una peça plana i fosca que surt del coll cap als dos costats, per sobre de la
        /// ranura, amb una mosca (osca en V) a cada extrem a l'alçada exacta de la posició (la de les ratlletes de l'escala).
        /// Es pot treure posant-ho a false.
        /// </summary>
        public static bool Pointers = true;
        /// <summary>0 = la peça surt de sota el coll (el que hi ha a l'app); 1 = proposta: forma part del coll (en prova a la URL).</summary>
        public static int PointerStyle = 3;   // 3: l'aleta de la calca del Pere (0: la primera versió)

        /// <summary>
        /// Proposta: la peça forma part del coll. Per sobre de les gomes de la ranura, dues ales planes surten del coll (una a cada
        /// costat, amb la mosca a l'extrem); al mig, la peça abraça el coll com un collaret i en segueix la forma rodona (vores
        /// corbades i la mateixa llum de cilindre que el coll).
        /// </summary>
        /// <summary>
        /// Proposta 2 (Pere): només dues ales que surten dels costats del coll, per sobre de les gomes; el coll queda igual. La
        /// punta de dins de cada ala entra una mica dins del coll amb un arrodoniment a dalt i a baix (sense cap línia: semblen
        /// la mateixa peça) i la de fora porta la mosca.
        /// </summary>
        public static Action<PointF[]>? WingDump;   // (proves: contorn de les ales en píxels)
        static void DrawWings(Graphics g, Geo q, float y, float stemBot)
        {
            if (!Pointers) return;
            float s = q.SlotW * 0.28f;                                     // mig ample del coll
            float half = q.SlotW / 2 + q.Gap + q.PlateW * 0.10f;
            float h = q.SlotW * 0.34f, rad = h * 0.22f, n = h * 0.32f, nh = h * 0.22f, f = h * 0.5f, fb2 = h * 0.7f;   // f, fb2: arrodoniment de la unió (dalt, baix), gran com a la foto
            float t = y - h / 2, b = y + h / 2;
            float wT = s * 1.4f, wB = s * 1.4f;   // (a l'alçada de l'indicador el coll és la tija recta)
            foreach (int sg in new[] { -1, 1 })
            {
                float xin = q.Cx + sg * s * 1.28f, xn = q.Cx + sg * wT, xnb = q.Cx + sg * wB, xo = q.Cx + sg * half;   // dins del coll, vora del coll, punta
                PointF P(float x, float yy) => new(x, yy);
                // contorn: unió amb el coll (arrodonida cap enfora a dalt i a baix), vora de dalt, punta amb la mosca, vora de baix
                var top = new List<PointF> { P(xin, t - f) };
                for (int i = 1; i <= 8; i++) { float u = i / 8f; float a = u * MathF.PI / 2; top.Add(P(xn + sg * f * (1 - MathF.Cos(a)), t - f + f * MathF.Sin(a))); }
                top.Add(P(xo - sg * rad, t));
                var outer = new List<PointF>();
                for (int i = 0; i <= 4; i++) { float a = i / 4f * MathF.PI / 2; outer.Add(P(xo - sg * rad + sg * rad * MathF.Sin(a), t + rad - rad * MathF.Cos(a))); }
                for (int i = 0; i <= 8; i++) { float a = -MathF.PI / 2 + i / 8f * MathF.PI; outer.Add(P(xo - sg * n * MathF.Cos(a), y + nh * MathF.Sin(a))); }   // mosca: osca arrodonida (foto)
                for (int i = 0; i <= 4; i++) { float a = i / 4f * MathF.PI / 2; outer.Add(P(xo - sg * rad + sg * rad * MathF.Cos(a), b - rad + rad * MathF.Sin(a))); }
                var bot = new List<PointF> { P(xo - sg * rad, b) };
                for (int i = 0; i <= 8; i++) { float u = i / 8f; float a = (1 - u) * MathF.PI / 2; bot.Add(P(xnb + sg * fb2 * (1 - MathF.Cos(a)), b + fb2 - fb2 * MathF.Sin(a))); }
                bot.Add(P(xin, b + fb2));
                var all = new List<PointF>(top); all.AddRange(outer); all.AddRange(bot);
                using var gp = new GraphicsPath(); gp.AddPolygon(all.ToArray());
                if (WingDump != null && sg < 0) { var dp = all.ToArray(); g.Transform.TransformPoints(dp); WingDump(dp); }
                var st = g.Save(); g.TranslateTransform(0.8f, 1.4f);
                using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, gp);
                g.Restore(st);
                // mateixos colors que el coll: a la unió, el to de la vora del coll; cap a fora, fosc amb una mica de llum a dalt
                using (var fb = new LinearGradientBrush(new RectangleF(Math.Min(xin, xo) - 0.01f, t - f, Math.Abs(xo - xin) + 0.02f, h + f + fb2), Color.FromArgb(36, 38, 43), Color.FromArgb(12, 13, 16), 90f)) g.FillPath(fb, gp);   // el to de la tija del coll
                // vora clara només per fora (la unió amb el coll no porta cap línia)
                var edge = new List<PointF>(top.Skip(5)); edge.AddRange(outer); edge.AddRange(bot.Take(bot.Count - 5));
                using (var ep = new Pen(Color.FromArgb(55, 150, 165, 180), 0.5f) { LineJoin = LineJoin.Round }) g.DrawLines(ep, edge.ToArray());
            }
        }

        /// <summary>Proposta 3: contorn de l'aleta esquerra (calca del Pere) relatiu a (Cx, y) en unitats lògiques; la dreta és el mirall.</summary>
        public static PointF[]? CustomWingRel = { new(-5.913f, -1.462f), new(-5.995f, -2.479f), new(-5.954f, -3.659f), new(-12.359f, -3.732f), new(-13.856f, -3.732f), new(-14.491f, -3.618f), new(-15.012f, -3.260f), new(-15.370f, -2.723f), new(-15.500f, -2.088f), new(-15.500f, -1.649f), new(-14.589f, -1.518f), new(-13.807f, -1.160f), new(-13.286f, -0.623f), new(-13.107f, -0.005f), new(-13.286f, 0.630f), new(-13.807f, 1.167f), new(-14.589f, 1.525f), new(-15.500f, 1.639f), new(-15.500f, 2.095f), new(-15.370f, 2.730f), new(-15.012f, 3.250f), new(-14.491f, 3.609f), new(-13.856f, 3.739f), new(-12.831f, 3.836f), new(0.027f, 4.276f), new(-1.315f, 4.072f), new(-2.455f, 3.665f), new(-3.309f, 3.096f), new(-4.123f, 2.485f), new(-4.774f, 1.712f), new(-5.466f, 0.573f), new(-5.710f, -0.444f) };
        /// <summary>(proves) el mateix contorn en píxels de dispositiu de la captura; es converteix a CustomWingRel al primer dibuix.</summary>
        public static PointF[]? CustomWingDev;
        static void DrawCustomWings(Graphics g, Geo q, float y)
        {
            if (!Pointers) return;
            if (CustomWingRel == null && CustomWingDev != null)
            {
                var pts = (PointF[])CustomWingDev.Clone();
                using var inv = g.Transform.Clone(); inv.Invert(); inv.TransformPoints(pts);
                for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(pts[i].X - q.Cx, pts[i].Y - y);
                CustomWingRel = pts;
                WingDump?.Invoke(pts);
            }
            if (CustomWingRel == null) return;
            float s = q.SlotW * 0.28f;
            using var gp = new GraphicsPath(FillMode.Winding);
            var left = CustomWingRel.Select(p => new PointF(q.Cx + p.X, y + p.Y)).ToArray();
            var right = CustomWingRel.Select(p => new PointF(q.Cx - p.X, y + p.Y)).ToArray();
            gp.AddPolygon(left); gp.AddPolygon(right);
            var b = gp.GetBounds();
            var st = g.Save(); g.TranslateTransform(0.8f, 1.4f);
            using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, gp);
            g.Restore(st);
            using (var fb = new LinearGradientBrush(new RectangleF(b.X, b.Y - 0.01f, b.Width, b.Height + 0.02f), Color.FromArgb(36, 38, 43), Color.FromArgb(12, 13, 16), 90f)) g.FillPath(fb, gp);
            // vora suau només a la part de fora del coll
            using var ep = new Pen(Color.FromArgb(55, 150, 165, 180), 0.5f) { LineJoin = LineJoin.Round };
            foreach (var poly in new[] { left, right })
                for (int i = 0; i < poly.Length; i++)
                {
                    var a = poly[i]; var c = poly[(i + 1) % poly.Length];
                    if (Math.Abs(a.X - q.Cx) > s * 1.3f && Math.Abs(c.X - q.Cx) > s * 1.3f) g.DrawLine(ep, a, c);
                }
        }

        static void DrawCollar(Graphics g, Geo q, float y)
        {
            if (!Pointers) return;
            float s = q.SlotW * 0.28f;                                     // mig ample del coll
            float half = q.SlotW / 2 + q.Gap + q.PlateW * 0.10f;
            float h = q.SlotW * 0.34f, rad = h * 0.22f, n = h * 0.32f, nh = h * 0.22f, bow = h * 0.28f;   // bow: corba del collaret
            float l = q.Cx - half, r = q.Cx + half, t = y - h / 2, b = y + h / 2;
            // contorn sencer: ales rectes i, damunt del coll, vores de dalt i de baix corbades cap avall (forma rodona vista des de dalt)
            using var gp = new GraphicsPath();
            gp.AddLine(l + rad, t, q.Cx - s, t);
            gp.AddBezier(q.Cx - s, t, q.Cx - s * 0.45f, t + bow, q.Cx + s * 0.45f, t + bow, q.Cx + s, t);
            gp.AddLine(q.Cx + s, t, r - rad, t);
            gp.AddArc(r - 2 * rad, t, 2 * rad, 2 * rad, 270, 90);
            gp.AddLines(new[] { new PointF(r, y - nh), new PointF(r - n, y), new PointF(r, y + nh) });
            gp.AddArc(r - 2 * rad, b - 2 * rad, 2 * rad, 2 * rad, 0, 90);
            gp.AddLine(r - rad, b, q.Cx + s, b);
            gp.AddBezier(q.Cx + s, b, q.Cx + s * 0.45f, b + bow, q.Cx - s * 0.45f, b + bow, q.Cx - s, b);
            gp.AddLine(q.Cx - s, b, l + rad, b);
            gp.AddArc(l, b - 2 * rad, 2 * rad, 2 * rad, 90, 90);
            gp.AddLines(new[] { new PointF(l, y + nh), new PointF(l + n, y), new PointF(l, y - nh) });
            gp.AddArc(l, t, 2 * rad, 2 * rad, 180, 90);
            gp.CloseFigure();
            var st = g.Save(); g.TranslateTransform(0.8f, 1.4f);
            using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, gp);
            g.Restore(st);
            // ales: fosc amb una mica de llum a dalt
            using (var fb = new LinearGradientBrush(new RectangleF(l, t - 0.01f, r - l, h + bow + 0.02f), Color.FromArgb(52, 55, 61), Color.FromArgb(10, 11, 13), 90f)) g.FillPath(fb, gp);
            // collaret: llum de cilindre com el coll (fosc als costats, reflex a l'esquerra del mig)
            var cs = g.Save();
            g.SetClip(gp, CombineMode.Intersect);
            g.SetClip(RectangleF.FromLTRB(q.Cx - s, t - 1, q.Cx + s, b + bow + 1), CombineMode.Intersect);
            using (var cb = new LinearGradientBrush(new RectangleF(q.Cx - s - 0.01f, t, 2 * s + 0.02f, h + bow), Color.Black, Color.Black, 0f))
            {
                cb.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(8, 9, 11), Color.FromArgb(46, 49, 55), Color.FromArgb(96, 101, 108), Color.FromArgb(34, 36, 41), Color.FromArgb(6, 7, 8) },
                    Positions = new[] { 0f, 0.25f, 0.38f, 0.62f, 1f }
                };
                g.FillRectangle(cb, q.Cx - s, t - 1, 2 * s, h + bow + 2);
            }
            g.Restore(cs);
            using (var ep = new Pen(Color.FromArgb(90, 160, 175, 190), 0.6f) { LineJoin = LineJoin.Round }) g.DrawPath(ep, gp);
            using var np = new Pen(Color.FromArgb(200, 230, 236, 242), 0.8f) { LineJoin = LineJoin.Round };
            g.DrawLines(np, new[] { new PointF(r, y - nh), new PointF(r - n, y), new PointF(r, y + nh) });
            g.DrawLines(np, new[] { new PointF(l, y - nh), new PointF(l + n, y), new PointF(l, y + nh) });
        }
        static void DrawPointers(Graphics g, Geo q, float y)
        {
            if (!Pointers) return;
            float half = q.SlotW / 2 + q.Gap + q.PlateW * 0.10f;   // dels dos costats, fins a tocar les ratlletes de l'escala
            float h = q.SlotW * 0.34f, rad = h * 0.22f, n = h * 0.32f, nh = h * 0.22f;   // alçada, cantonades, fondària i mig alt de la mosca
            float l = q.Cx - half, r = q.Cx + half, t = y - h / 2, b = y + h / 2;
            using var gp = new GraphicsPath();
            gp.AddLine(l + rad, t, r - rad, t);
            gp.AddArc(r - 2 * rad, t, 2 * rad, 2 * rad, 270, 90);
            gp.AddLines(new[] { new PointF(r, y - nh), new PointF(r - n, y), new PointF(r, y + nh) });   // mosca dreta
            gp.AddArc(r - 2 * rad, b - 2 * rad, 2 * rad, 2 * rad, 0, 90);
            gp.AddArc(l, b - 2 * rad, 2 * rad, 2 * rad, 90, 90);
            gp.AddLines(new[] { new PointF(l, y + nh), new PointF(l + n, y), new PointF(l, y - nh) });   // mosca esquerra
            gp.AddArc(l, t, 2 * rad, 2 * rad, 180, 90);
            gp.CloseFigure();
            // ombra sobre la placa, peça fosca amb una mica de llum a dalt, vora clara fina i les mosques marcades
            var st = g.Save(); g.TranslateTransform(0.8f, 1.4f);
            using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, gp);
            g.Restore(st);
            using (var fb = new LinearGradientBrush(new RectangleF(l, t - 0.01f, r - l, h + 0.02f), Color.FromArgb(52, 55, 61), Color.FromArgb(10, 11, 13), 90f)) g.FillPath(fb, gp);   // (els colors del coll)
            using (var ep = new Pen(Color.FromArgb(90, 160, 175, 190), 0.6f) { LineJoin = LineJoin.Round }) g.DrawPath(ep, gp);
            using var np = new Pen(Color.FromArgb(200, 230, 236, 242), 0.8f) { LineJoin = LineJoin.Round };
            g.DrawLines(np, new[] { new PointF(r, y - nh), new PointF(r - n, y), new PointF(r, y + nh) });
            g.DrawLines(np, new[] { new PointF(l, y - nh), new PointF(l + n, y), new PointF(l, y + nh) });
        }

        // ── ombra del voltant: només als costats (ni a dalt ni a baix), més ampla on el bombat és més alt ──
        static void DrawShadow(Graphics g, RectangleF r, float peak)
        {
            if (Shadow <= 0) return;
            float L = Shadow / 100f * 40f * Px, span = Math.Max(peak - r.Top, r.Bottom - peak);
            float H(float yy) { float t = (yy - peak) / span; return MathF.Sqrt(Math.Max(0f, 1f - t * t)); }
            var st = g.Save();
            g.SetClip(RectangleF.FromLTRB(r.Left - 100, r.Top, r.Right + 100, r.Bottom), CombineMode.Intersect);
            // difuminat (com el shadowBlur del navegador): capes cada cop més amples i més fluixes
            const int N = 14; float spread = L * 1.0f, dx = L * 0.25f;
            for (int k = N; k >= 1; k--)
            {
                float e0 = spread * k / N;
                var pts = new List<PointF>();
                for (int i = 0; i <= 40; i++) { float yy = r.Top + r.Height * i / 40f, e = 3.2f * (0.15f + 0.85f * H(yy)) + L * 0.35f * H(yy) + e0; pts.Add(new PointF(r.Right + e + dx, yy)); }
                for (int i = 40; i >= 0; i--) { float yy = r.Top + r.Height * i / 40f, e = 3.2f * (0.15f + 0.85f * H(yy)) + L * 0.35f * H(yy) + e0; pts.Add(new PointF(r.Left - e + dx, yy)); }
                using var b = new SolidBrush(Color.FromArgb((int)(0.55f * 255 / N * 1.15f), 0, 0, 0));
                g.FillPolygon(b, pts.ToArray());
            }
            g.Restore(st);
        }

        // ── voltant: peça rectangular del color del pedestal, bombada (més alta al 2) ──
        static void DrawSurround(Graphics g, RectangleF r, float peakY)
        {
            float span = Math.Max(peakY - r.Top, r.Bottom - peakY);
            float H(float yy) { float t = (yy - peakY) / span; return MathF.Sqrt(Math.Max(0f, 1f - t * t)); }
            const float wallMax = 3.2f;
            foreach (int sg in new[] { -1, 1 })
            {
                float ex = sg < 0 ? r.Left : r.Right;
                var pts = new List<PointF>();
                for (int i = 0; i <= 40; i++) pts.Add(new PointF(ex, r.Top + r.Height * i / 40f));
                for (int i = 40; i >= 0; i--) { float yy = r.Top + r.Height * i / 40f; pts.Add(new PointF(ex + sg * wallMax * (0.15f + 0.85f * H(yy)), yy)); }
                using var wb = new SolidBrush(sg < 0 ? Color.FromArgb(58, 70, 82) : Color.FromArgb(44, 54, 64));
                g.FillPolygon(wb, pts.ToArray());
            }
            using (var fb = new LinearGradientBrush(new RectangleF(r.X, r.Top - 0.01f, r.Width, r.Height + 0.02f), Color.Black, Color.Black, 90f))
            {
                var cols = new Color[17]; var pos = new float[17];
                for (int i = 0; i <= 16; i++)
                {
                    float u = i / 16f, yy = r.Top + r.Height * u, h = H(yy), side = yy < peakY ? 1f : 0.85f, k = 0.80f + 0.30f * h * side;
                    cols[i] = Color.FromArgb(Math.Min(255, (int)(96 * k)), Math.Min(255, (int)(114 * k)), Math.Min(255, (int)(130 * k))); pos[i] = u;
                }
                fb.InterpolationColors = new ColorBlend { Colors = cols, Positions = pos };
                g.FillRectangle(fb, r);
            }
            using var hp = new Pen(Color.FromArgb(140, 150, 168, 184), 0.6f);
            g.DrawLine(hp, r.Left, r.Top + 0.3f, r.Right, r.Top + 0.3f);
            g.DrawLine(hp, r.Left, r.Bottom - 0.3f, r.Right, r.Bottom - 0.3f);
        }

        // ── serigrafia: ratlla vertical, ratlletes i 0 / 1 / 2 / 3 / FULL a cada costat ──
        // (Pere: mateixa mida que l'escala de l'SPEED BRAKE: lletres de 11 i ratlles d'1,3; FULL més petit perquè càpiga a
        // la pletina. A 0 i a FULL la ratlleta i la vertical són un sol traç amb la cantonada tancada.)
        static void DrawMarks(Graphics g, Geo q, string[] lab)
        {
            var det = q.Det;
            using var wp = new Pen(Oh.Silk, 1.3f) { LineJoin = LineJoin.Miter };
            using var sp2 = new Pen(Color.FromArgb(120, 20, 26, 34), 1.3f) { LineJoin = LineJoin.Miter };
            const float size = 11f, sizeFull = 8.5f;
            foreach (int sg in new[] { -1, 1 })
            {
                float inner = q.Cx + sg * (q.SlotW / 2 + q.Gap);
                float lineX = inner + sg * q.PlateW * 0.18f, tickL = q.PlateW * 0.16f;
                var frame = new[] { new PointF(lineX + sg * tickL, det[0]), new PointF(lineX, det[0]), new PointF(lineX, det[^1]), new PointF(lineX + sg * tickL, det[^1]) };
                var st = g.Save(); g.TranslateTransform(0.4f, 0.4f); g.DrawLines(sp2, frame); g.Restore(st);
                g.DrawLines(wp, frame);
                for (int i = 0; i < det.Length; i++)
                {
                    float ty = det[i];
                    if (i > 0 && i < det.Length - 1)
                    {
                        g.DrawLine(sp2, lineX + 0.4f, ty + 0.4f, lineX + sg * tickL + 0.4f, ty + 0.4f);
                        g.DrawLine(wp, lineX, ty, lineX + sg * tickL, ty);
                    }
                    float sz = lab[i].Length > 2 ? sizeFull : size;
                    float w = g.MeasureString(lab[i], Oh.F(sz), PointF.Empty, StringFormat.GenericTypographic).Width * Oh.Condense;
                    float cx = sg > 0 ? lineX + tickL + 1.5f + w / 2 : lineX - tickL - 1.5f - w / 2;
                    Oh.Text(g, lab[i], cx, ty, sz, Oh.Silk);
                }
            }
        }

        // ── ranura, hucha i coll: còpia de l'SPEED BRAKE ──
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
            using (var lip = new Pen(Color.FromArgb(120, Oh.PlateHi), 0.6f)) { var st0 = g.Save(); g.TranslateTransform(0.5f, 0.5f); g.DrawPath(lip, sp); g.Restore(st0); }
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
                float spd = MathF.Sqrt(a * a * MathF.Sin(ti) * MathF.Sin(ti) + b * b * MathF.Cos(ti) * MathF.Cos(ti));
                float dt = Math.Min(fr / Math.Max(spd, 0.01f), ti * 0.8f);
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
                foreach (var p in pts) { if (keep(p)) run.Add(p); else { if (run.Count > 1) g.DrawLines(pen, run.ToArray()); run.Clear(); } }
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
                using (var lb = new SolidBrush(Color.FromArgb(4, 4, 5))) g.FillPolygon(lb, hole.ToArray());
                using (var rp = new Pen(Color.FromArgb(150, 92, 96, 102), shw * 0.18f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                { Run(rp, sR, p => p.Y <= ecy - lb2 * 0.34f); Run(rp, sL, p => p.Y <= ecy - lb2 * 0.34f); }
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
            { Run(lip, sR, p => p.Y >= ecy + lb2 * 0.42f); Run(lip, sL, p => p.Y >= ecy + lb2 * 0.42f); }
            using (var lipHi = new Pen(Color.FromArgb(120, 110, 114, 120), shw * 0.08f) { LineJoin = LineJoin.Round })
            {
                var iR = Side(la - shw * 0.08f, lb2 - shw * 0.08f, 1); var iL = Side(la - shw * 0.08f, lb2 - shw * 0.08f, -1);
                Run(lipHi, iR, p => p.Y >= ecy + lb2 * 0.64f); Run(lipHi, iL, p => p.Y >= ecy + lb2 * 0.64f);
            }
            g.Restore(stClip2);
        }

        // ── subpom: gallet pla i quadrat, sota el pom; el gruix (cara del davant) segueix l'arrodonit ──
        static void DrawSub(Graphics g, Geo q, float gBottom)
        {
            float sc = SubScale, w = q.Gw * 0.78f * sc, top = gBottom - q.Gh * 0.25f * sc, bot = gBottom + q.Gh * 0.22f * sc;
            float h = bot - top, cy = (top + bot) / 2 + SubDy;
            var r = new RectangleF(q.Cx - w / 2, cy - h / 2, w, h);
            float rad = Math.Min(w, h) / 2 * SubRound, band = q.Gh * 0.07f * sc;
            var rt = new RectangleF(r.X, r.Y, r.Width, h - band); float radT = Math.Min(rad, rt.Height / 2);
            using var outer = Round(r, rad);
            using (var b = new LinearGradientBrush(new RectangleF(r.X - 0.01f, 0, r.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(2, 2, 3), Color.FromArgb(8, 9, 11), Color.FromArgb(6, 7, 9), Color.FromArgb(1, 1, 2) }, Positions = new[] { 0f, 0.35f, 0.7f, 1f } } })
                g.FillPath(b, outer);
            var st = g.Save(); g.SetClip(outer, CombineMode.Intersect);
            using (var tp = Round(rt, radT))
            {
                using (var b = new LinearGradientBrush(new RectangleF(r.X - 0.01f, 0, r.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(10, 11, 13), Color.FromArgb(30, 33, 40), Color.FromArgb(24, 26, 32), Color.FromArgb(8, 8, 10) }, Positions = new[] { 0f, 0.35f, 0.7f, 1f } } })
                    g.FillPath(b, tp);
                g.SetClip(RectangleF.FromLTRB(r.X - 1, rt.Bottom - Math.Max(radT, 1f), r.Right + 1, r.Bottom + 1), CombineMode.Intersect);
                using var lp = new Pen(Color.FromArgb(90, 120, 135, 160), 0.5f); g.DrawPath(lp, tp);
            }
            g.Restore(st);
            using (var pe = new Pen(Color.FromArgb(230, 2, 2, 3), 0.6f)) g.DrawPath(pe, outer);
        }

        // ── pom: forma arrodonida (cap costat pla), retallat des de dalt; reflexos fixos com el pom sencer ──
        static PointF[] Squircle(float x0, float y0, float x1, float y1, float bh)
        {
            float ax = (x1 - x0) / 2, ay = bh / 2, mx = x0 + ax, my = (y0 + y1) / 2, d = ((y1 - y0) - bh) / 2;
            var pts = new PointF[96];
            for (int i = 0; i < 96; i++)
            {
                double a = i * 2 * Math.PI / 96, co = Math.Cos(a), si = Math.Sin(a);
                float u = ay * (float)(Math.Sign(si) * Math.Pow(Math.Abs(si), 2 / 3.0));
                float u2 = Math.Sign(u) * Math.Max(0, Math.Abs(u) + d);
                pts[i] = new PointF(mx + ax * (float)(Math.Sign(co) * Math.Pow(Math.Abs(co), 2 / 3.0)), my + u2);
            }
            return pts;
        }
        static void DrawPom(Graphics g, Geo q, float gBottom)
        {
            float GH0 = q.Gh, gh = GH0 * PomCut, x0 = q.Cx - q.Gw / 2, x1 = q.Cx + q.Gw / 2, y1 = gBottom, y0 = y1 - gh;
            float fh = GH0 * 0.10f, faceTop = y1 - fh;
            var whole = Squircle(x0, y0, x1, y1, GH0);
            using (var b = new LinearGradientBrush(new RectangleF(x0, faceTop - 0.01f, q.Gw, fh + 0.02f), Color.FromArgb(28, 30, 36), Color.FromArgb(4, 4, 6), 90f)) g.FillPolygon(b, whole);
            using (var b = new LinearGradientBrush(new RectangleF(x0 - 0.01f, 0, q.Gw + 0.02f, 1), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(120, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(140, 0, 0, 0) }, Positions = new[] { 0f, 0.25f, 0.72f, 1f } } })
                g.FillPolygon(b, whole);
            using var pe = new Pen(Color.FromArgb(230, 2, 2, 3), 0.6f) { LineJoin = LineJoin.Round };
            g.DrawPolygon(pe, whole);
            var top = Squircle(x0, y0, x1, faceTop, GH0 - fh);
            using (var b = new LinearGradientBrush(new RectangleF(x0 - 0.01f, 0, q.Gw + 0.02f, 1), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(8, 9, 12), Color.FromArgb(26, 30, 40), Color.FromArgb(40, 46, 60), Color.FromArgb(22, 25, 33), Color.FromArgb(6, 6, 8) }, Positions = new[] { 0f, 0.3f, 0.5f, 0.74f, 1f } } })
                g.FillPolygon(b, top);
            float hy0 = y1 - GH0;   // reflex calculat sobre el pom sencer (no canvia en retallar)
            using (var b = new LinearGradientBrush(new RectangleF(x0, hy0 - 0.01f, q.Gw, faceTop - hy0 + 0.02f), Color.FromArgb(60, 120, 140, 170), Color.FromArgb(0, 120, 140, 170), 90f))
                g.FillPolygon(b, top);
            g.DrawPolygon(pe, top);
            var low = new PointF[33]; Array.Copy(top, 8, low, 0, 33);
            using var ap = new Pen(Color.FromArgb(120, 140, 160, 185), 0.5f); g.DrawLines(ap, low);
        }
    }
}
