// (Pere 2026-12-03) part estreta del pedestal refeta a partir de la seva captura del Fenix (1877 × 1116 px), sense tocar
// SPEED BRAKE, FLAPS ni PARKING BRK: RUD TRIM (pantalla, RESET, rotatiu de barra), COCKPIT DOOR (llum, palanca amb guardes,
// VIDEO), dues tires i el panell de la impressora, sortida del paper, nansa en U, SLEW i pom, GRAVITY GEAR, reposapeus
// d'alumini i el pom vermell de baix. Planxes, serigrafia i DZUS de l'app; peces, posicions i colors de la captura.
// Captura → pedestal (px de referència): x = 272 + (px − 265)·1,045; y = 1966 + (py − 15)·1,104 fins a py 725 (2750) i
// 2750 + (py − 725)·0,98 més avall; cada panell es lliga a la vora de dalt de la seva planxa de l'app.
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    const float LwK = PedK;
    /// <summary>Mida de la captura (px) → unitats lògiques.</summary>
    const float LwL = 1.045f * PedK;
    internal static float LwX(float px) => (272f + (px - 265f) * 1.045f) * PedK;
    internal static float LwY(float py) => (py <= 725f ? 1966f + (py - 15f) * 1.104f : 2750f + (py - 725f) * 0.98f) * PedK;
    internal static PointF LwP(float px, float py) => new(LwX(px), LwY(py));
    /// <summary>Panell COCKPIT DOOR: la vora de dalt de la captura (py 345) a la de la planxa de l'app (2345).</summary>
    internal static PointF DoorP(float px, float py) => new(LwX(px), (2345f + (py - 345f) * 1.104f) * PedK);
    /// <summary>(Pere 2026-12-03) captura del COCKPIT DOOR vista des de dalt (760 × 292 px; planxa de x 5 a 757 i de y 2 a
    /// 282) → planxa de l'app (272..797 × 2345..2547 px de referència).</summary>
    internal static PointF DrP(float x, float y) => new((272f + (x - 5f) * 0.698f) * PedK, (2345f + (y - 2f) * 0.721f) * PedK);

    /// <summary>Serigrafia i peces fixes de la part estreta nova (dibuixades sobre les planxes de l'app).</summary>
    internal static void DrawLowerSilk(Graphics g)
    {
        const float k = PedK;
        void T(string t, PointF p, float size, bool bold = true) => Oh.Text(g, t, p.X, p.Y, size, Oh.Silk, bold);
        using var sp = new Pen(Oh.Silk, 1.3f);

        // ── RUD TRIM ──
        g.DrawLine(sp, LwX(790), LwY(195), LwX(1100), LwY(195));
        g.DrawLine(sp, LwX(790), LwY(393), LwX(1100), LwY(393));
        // (Pere 2026-12-03, 2a volta) mides de lletra mesurades a la captura: ~1,25 × les d'abans
        T("+ −", LwP(797, 240), 11f); T("20°", LwP(798, 259), 11.5f);
        T("RESET", LwP(875, 300), 12.5f);
        T("RUD  TRIM", LwP(1001, 212), 17.5f);
        T("NOSE", LwP(962, 241), 10.5f); T("NOSE", LwP(1050, 241), 10.5f);
        T("L", LwP(957, 262), 12f); T("R", LwP(1054, 262), 12f);
        // (Pere 2026-12-03, captura de detall) entre NOSE L i NOSE R: fletxa de dues puntes amb un cercle ple al mig
        {
            float ay = LwY(236), ax0 = LwX(986), ax1 = LwX(1024), am = LwX(1005);
            float hl = 5.2f * LwL, hw = 3.2f * LwL;
            using (var ap = new Pen(Oh.Silk, 1.4f)) g.DrawLine(ap, ax0 + hl * 0.8f, ay, ax1 - hl * 0.8f, ay);
            using var ab = new SolidBrush(Oh.Silk);
            g.FillEllipse(ab, am - 3.9f * LwL, ay - 3.9f * LwL, 7.8f * LwL, 7.8f * LwL);
            g.FillPolygon(ab, new[] { new PointF(ax0, ay), new PointF(ax0 + hl, ay - hw), new PointF(ax0 + hl * 0.75f, ay), new PointF(ax0 + hl, ay + hw) });
            g.FillPolygon(ab, new[] { new PointF(ax1, ay), new PointF(ax1 - hl, ay - hw), new PointF(ax1 - hl * 0.75f, ay), new PointF(ax1 - hl, ay + hw) });
        }
        // (captura) marquetes de L i R: ratlletes gruixudes inclinades cap a fora, a tocar del disc del rotatiu
        using (var tp = new Pen(Color.FromArgb(200, 196, 204, 214), 2.2f))
        {
            g.DrawLine(tp, LwX(965), LwY(255), LwX(973), LwY(264));   // (radials: apunten al centre del rotatiu)
            g.DrawLine(tp, LwX(1037), LwY(264), LwX(1045), LwY(255));
        }
        // ── COCKPIT DOOR (Pere 2026-12-03, 3a volta: refet de la captura vista des de dalt, 760 × 292 px; DrP) ──
        {
            T("COCKPIT DOOR", DrP(319, 28), 16.3f);
            T("UNLOCK", DrP(402, 119), 11f); T("NORM", DrP(390, 172), 11f); T("LOCK", DrP(385.5f, 226), 11f);   // (alineats a l'esquerra a x 357)
            T("VIDEO", DrP(499, 105), 11f);
            { var p = DrP(722, 18); Oh.Text(g, "119VU", p.X, p.Y, 6.5f, Color.FromArgb(46, 84, 170), false); }
            foreach (var (px, py) in new[] { (84f, 22f), (674f, 22f), (450f, 268f) }) { var p = DrP(px, py); new OhScrew(PedScrewKind.Slot, p.X, p.Y, 6.8f).Draw(g); }

            void Recess(RectangleF r, float rad)
            {
                // forat fosc a la planxa: ombra a dalt / esquerra i cantell clar a baix / dreta
                using var p = Oh.RoundRect(r, rad);
                using (var b = new LinearGradientBrush(r, Color.FromArgb(24, 30, 42), Color.FromArgb(32, 40, 54), 90f)) g.FillPath(b, p);
                var s2 = g.Save(); g.SetClip(p, CombineMode.Intersect);
                using (var ib = new LinearGradientBrush(new RectangleF(r.X, r.Y - 0.1f, r.Width, 3.4f), Color.FromArgb(170, 6, 8, 12), Color.FromArgb(0, 6, 8, 12), 90f)) g.FillRectangle(ib, r.X, r.Y, r.Width, 3.2f);
                using (var ib = new LinearGradientBrush(new RectangleF(r.X - 0.1f, r.Y, 3.4f, r.Height), Color.FromArgb(140, 6, 8, 12), Color.FromArgb(0, 6, 8, 12), 0f)) g.FillRectangle(ib, r.X, r.Y, 3.2f, r.Height);
                g.Restore(s2);
                using (var pe = new Pen(Color.FromArgb(150, 150, 168, 190), 0.5f)) { g.DrawLine(pe, r.X + rad, r.Bottom, r.Right - rad, r.Bottom); g.DrawLine(pe, r.Right, r.Y + rad, r.Right, r.Bottom - rad); }
                using (var pe = new Pen(Color.FromArgb(200, 8, 10, 14), 0.45f)) g.DrawPath(pe, p);
            }
            RectangleF DR(float x0, float y0, float x1, float y1) { var a = DrP(x0, y0); var b = DrP(x1, y1); return RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y); }
            Recess(DR(70, 120, 190, 230), 1.2f);    // marc del llum (s'ajunta amb l'allotjament)
            Recess(DR(186, 94, 348, 256), 1.6f);    // allotjament de la palanca

            // guardes: dues barres de metall verticals de tota l'alçada de l'allotjament
            foreach (var (x0, x1) in new[] { (190f, 208f), (322f, 340f) })
            {
                var gr = DR(x0, 99, x1, 252);
                using var gp = Oh.RoundRect(gr, gr.Width * 0.3f);
                Oh.SoftShadow(g, gp, 0.5f, 1f, 1.4f, 120);
                using (var gb = new LinearGradientBrush(new RectangleF(gr.X - 0.1f, gr.Y, gr.Width + 0.2f, gr.Height), Color.Black, Color.Black, 0f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(70, 80, 98), Color.FromArgb(176, 190, 208), Color.FromArgb(206, 216, 230), Color.FromArgb(132, 146, 166), Color.FromArgb(62, 72, 90) }, Positions = new[] { 0f, 0.22f, 0.45f, 0.75f, 1f } } })
                    g.FillPath(gb, gp);
                // extrems una mica més foscos (la barra es doblega cap avall)
                {
                    var s2 = g.Save(); g.SetClip(gp, CombineMode.Intersect);
                    using (var eb = new LinearGradientBrush(new RectangleF(gr.X, gr.Y - 0.1f, gr.Width, 3.2f), Color.FromArgb(130, 20, 24, 32), Color.FromArgb(0, 20, 24, 32), 90f)) g.FillRectangle(eb, gr.X, gr.Y, gr.Width, 3f);
                    using (var eb = new LinearGradientBrush(new RectangleF(gr.X, gr.Bottom - 3.1f, gr.Width, 3.2f), Color.FromArgb(0, 20, 24, 32), Color.FromArgb(130, 20, 24, 32), 90f)) g.FillRectangle(eb, gr.X, gr.Bottom - 3f, gr.Width, 3f);
                    g.Restore(s2);
                }
                using var pe = new Pen(Color.FromArgb(170, 22, 28, 38), 0.4f); g.DrawPath(pe, gp);
            }
        }

        // ── dues tires i el panell de la impressora ──
        {
            // cada tira porta una barra elevada entre els dos DZUS (com a la captura)
            foreach (var (y0, y1) in new[] { (2555f, 2581f), (2587f, 2613f) })
            {
                var bar = RectangleF.FromLTRB(LwX(297), (y0 + 4) * k, LwX(718), (y1 - 4) * k);
                using var bp = Oh.RoundRect(bar, bar.Height * 0.3f);
                Oh.SoftShadow(g, bp, 0.5f, 1f, 1.4f, 110);
                using (var bb = new LinearGradientBrush(new RectangleF(bar.X, bar.Y - 0.1f, bar.Width, bar.Height + 0.2f), Color.FromArgb(124, 140, 160), Color.FromArgb(84, 98, 116), 90f)) g.FillPath(bb, bp);
                using (var pe = new Pen(Color.FromArgb(140, 196, 208, 222), 0.45f)) g.DrawLine(pe, bar.X + 1.5f, bar.Y + 0.4f, bar.Right - 1.5f, bar.Y + 0.4f);
                using (var pe = new Pen(Color.FromArgb(170, 24, 30, 40), 0.45f)) g.DrawPath(pe, bp);
            }
            // finestreta de la impressora: marc fosc i vidre verdós enfonsat (més fosc a dalt i a l'esquerra)
            var a = LwP(379, 652); var b = LwP(617, 726);
            var win = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            using (var wp = Oh.RoundRect(win, 1.0f))
            {
                using (var fb = new SolidBrush(Color.FromArgb(22, 26, 32))) g.FillPath(fb, wp);
                var gl = RectangleF.Inflate(win, -2.2f, -2.2f);
                using (var gb = new LinearGradientBrush(gl, Color.FromArgb(50, 62, 58), Color.FromArgb(74, 90, 82), 60f)) g.FillRectangle(gb, gl);
                using (var ib = new LinearGradientBrush(new RectangleF(gl.X, gl.Y - 0.1f, gl.Width, 3.2f), Color.FromArgb(150, 10, 12, 14), Color.FromArgb(0, 10, 12, 14), 90f)) g.FillRectangle(ib, gl.X, gl.Y, gl.Width, 3f);
                using var pe = new Pen(Color.FromArgb(200, 110, 124, 140), 0.45f); g.DrawLine(pe, win.X + 1, win.Bottom - 0.2f, win.Right - 1, win.Bottom - 0.2f);
            }
            // tapa del paper: del color de la planxa, amb el llavi arrodonit a dalt (més clar), l'osca suau al mig i
            // dues pestanyes a baix
            float l = LwX(268), r = LwX(723), t = LwY(739), bt = LwY(957), n0 = LwX(412), n1 = LwX(581), nd = 9 * LwL;
            using var lid = new GraphicsPath();
            lid.AddLines(new[] { new PointF(l + 2, t), new PointF(n0, t), new PointF(n0 + nd * 1.6f, t + nd), new PointF(n1 - nd * 1.6f, t + nd), new PointF(n1, t), new PointF(r - 2, t), new PointF(r, t + 2), new PointF(r, bt), new PointF(l, bt), new PointF(l, t + 2) });
            lid.CloseFigure();
            Oh.SoftShadow(g, lid, 0.9f, 1.8f, 2.6f, 130);
            using (var lb = new LinearGradientBrush(RectangleF.FromLTRB(l, t, r, bt), Color.FromArgb(108, 124, 144), Color.FromArgb(92, 107, 126), 90f)) g.FillPath(lb, lid);
            float lip = LwY(771) - t;
            var s3 = g.Save(); g.SetClip(lid, CombineMode.Intersect);
            using (var lb = new LinearGradientBrush(new RectangleF(l, t - 0.1f, r - l, lip + 0.2f), Color.Black, Color.Black, 90f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(150, 168, 190), Color.FromArgb(128, 146, 168), Color.FromArgb(100, 116, 136), Color.FromArgb(70, 82, 100) }, Positions = new[] { 0f, 0.35f, 0.8f, 1f } } })
                g.FillRectangle(lb, l, t, r - l, lip);
            using (var pe = new Pen(Color.FromArgb(140, 30, 36, 46), 0.5f)) g.DrawLine(pe, l, t + lip, r, t + lip);
            g.Restore(s3);
            using (var pe = new Pen(Color.FromArgb(180, 26, 32, 40), 0.5f)) g.DrawPath(pe, lid);
            foreach (var hx in new[] { (270f, 288f), (705f, 722f) })
            {
                var h0 = LwP(hx.Item1, 943); var h1 = LwP(hx.Item2, 957);
                var hr = RectangleF.FromLTRB(h0.X, h0.Y, h1.X, h1.Y);
                using (var hb = new LinearGradientBrush(hr, Color.FromArgb(132, 148, 168), Color.FromArgb(88, 102, 120), 90f)) g.FillRectangle(hb, hr);
                using var pe = new Pen(Color.FromArgb(170, 26, 32, 40), 0.4f); g.DrawRectangle(pe, hr.X, hr.Y, hr.Width, hr.Height);
            }
        }

        // ── sortida del paper (sota els FLAPS) ──
        {
            var box = RectangleF.FromLTRB(LwX(1145), LwY(362), LwX(1595), LwY(507));
            using (var bp = Oh.RoundRect(box, 1.4f))
            {
                using (var bb = new LinearGradientBrush(box, Color.FromArgb(14, 16, 22), Color.FromArgb(34, 40, 50), 90f)) g.FillPath(bb, bp);
                using var pe = new Pen(Color.FromArgb(220, 6, 8, 10), 0.6f); g.DrawPath(pe, bp);
            }
            var blk = RectangleF.FromLTRB(LwX(1164), LwY(410), LwX(1582), LwY(453));
            using (var kb = new LinearGradientBrush(blk, Color.FromArgb(66, 76, 92), Color.FromArgb(40, 48, 60), 90f)) g.FillRectangle(kb, blk);
            var bar = RectangleF.FromLTRB(LwX(1155), LwY(455), LwX(1590), LwY(502));
            using (var brp = Oh.RoundRect(bar, 1.2f))
            {
                Oh.SoftShadow(g, brp, 0.6f, 1.2f, 1.6f, 120);
                using (var bb = new LinearGradientBrush(bar, Color.FromArgb(74, 84, 100), Color.FromArgb(38, 44, 56), 90f)) g.FillPath(bb, brp);
                using var pe = new Pen(Color.FromArgb(200, 10, 12, 16), 0.5f); g.DrawPath(pe, brp);
            }
            var slot = RectangleF.FromLTRB(LwX(1170), LwY(472), LwX(1575), LwY(482));
            using (var spth = Oh.RoundRect(slot, slot.Height / 2))
            using (var sb = new SolidBrush(Color.FromArgb(10, 12, 14))) g.FillPath(sb, spth);
        }

        // ── nansa en U (tub negre) (Pere 2026-12-03): surt perpendicular de la planxa i es tomba cap endavant (amunt a la
        // pantalla). Vista des de dalt: als peus es veu el colze de cara (rodó i clar a dalt), les potes s'aclareixen a mesura
        // que pugen i l'ombra a la planxa s'allunya més com més alt és el tub ──
        {
            float w = 20 * LwL, x0 = LwX(1212), x1 = LwX(1592), yt = LwY(786), yb = LwY(852), rr = 44 * LwL;
            using var hp = new GraphicsPath();
            hp.AddLine(x0, yb, x0, yt + rr); hp.AddArc(x0, yt, rr * 2, rr * 2, 180, 90); hp.AddLine(x0 + rr, yt, x1 - rr, yt); hp.AddArc(x1 - rr * 2, yt, rr * 2, rr * 2, 270, 90); hp.AddLine(x1, yt + rr, x1, yb);
            // ombra projectada: el desplaçament creix de 1 (als peus) a 3,5 (a la barra de dalt)
            using (var sh = (GraphicsPath)hp.Clone())
            {
                sh.Flatten(null, 0.25f);
                var pts = sh.PathPoints;
                for (int i = 0; i < pts.Length; i++) { float t = Math.Clamp((yb - pts[i].Y) / (yb - yt), 0, 1); pts[i] = new PointF(pts[i].X + 0.6f + t * 3f, pts[i].Y + 1.2f + t * 9f); }
                using var shp = new Pen(Color.FromArgb(85, 6, 10, 16), w * 1.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(shp, pts);
                using var shp2 = new Pen(Color.FromArgb(60, 6, 10, 16), w * 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(shp2, pts);
            }
            // (Pere: com que puja vertical i es tomba, des de dalt els peus no es veuen: el tub acaba arrodonit, sense cercles)
            using (var dp = new Pen(Color.FromArgb(18, 20, 26), w) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(dp, hp);
            using (var mp = new Pen(Color.FromArgb(52, 58, 72), w * 0.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { var s2 = g.Save(); g.TranslateTransform(-w * 0.06f, -w * 0.12f); g.DrawPath(mp, hp); g.Restore(s2); }
            using (var lp = new Pen(Color.FromArgb(170, 140, 154, 176), w * 0.13f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { var s2 = g.Save(); g.TranslateTransform(-w * 0.12f, -w * 0.24f); g.DrawPath(lp, hp); g.Restore(s2); }
            // potes: més fosques a baix (tram vertical, a l'ombra) i més clares a mesura que pugen
            using (var tube = (GraphicsPath)hp.Clone())
            {
                using (var wpn = new Pen(Color.Black, w)) tube.Widen(wpn);
                var s2 = g.Save(); g.SetClip(tube, CombineMode.Intersect);
                foreach (var x in new[] { x0, x1 })
                {
                    var lr = new RectangleF(x - w * 0.6f, yt + rr, w * 1.2f, yb - yt - rr);
                    using var lb = new LinearGradientBrush(new RectangleF(lr.X, lr.Y - 0.1f, lr.Width, lr.Height + w * 0.6f + 0.2f), Color.FromArgb(0, 8, 10, 14), Color.FromArgb(110, 8, 10, 14), 90f);
                    g.FillRectangle(lb, lr.X, lr.Y, lr.Width, lr.Height + w * 0.6f);
                }
                g.Restore(s2);
            }
        }

        // ── pom del SLEW: vist des de dalt, negre, cara plana i cantell estriat (concèntric) ──
        {
            var c = LwP(1395, 912); float rk = 25 * LwL;
            var o = new RectangleF(c.X - rk, c.Y - rk, rk * 2, rk * 2);
            Oh.SoftShadowEllipse(g, o, rk * 0.12f, rk * 0.22f, rk * 0.3f, 130);
            using (var b = new SolidBrush(Color.FromArgb(16, 18, 22))) g.FillEllipse(b, o);
            using (var kp = new Pen(Color.FromArgb(120, 70, 76, 86), 0.35f))
                for (int i = 0; i < 40; i++)
                {
                    float an = i * MathF.PI * 2 / 40f, ca = MathF.Cos(an), sa = MathF.Sin(an);
                    g.DrawLine(kp, c.X + ca * rk * 0.84f, c.Y + sa * rk * 0.84f, c.X + ca * rk * 0.98f, c.Y + sa * rk * 0.98f);
                }
            var f = RectangleF.Inflate(o, -rk * 0.18f, -rk * 0.18f);
            using (var fb = new LinearGradientBrush(f, Color.FromArgb(52, 58, 68), Color.FromArgb(18, 20, 24), 60f)) g.FillEllipse(fb, f);
            using (var pe = new Pen(Color.FromArgb(110, 140, 150, 166), 0.4f)) g.DrawArc(pe, RectangleF.Inflate(f, -0.4f, -0.4f), 200, 110);
        }

        // ── GRAVITY GEAR: planxes dels costats retallades al voltant del disc, rètols i fletxes ──
        {
            var c = LwP(946, 843); float rd = 89 * LwL;
            using (var dk = new SolidBrush(Color.FromArgb(200, 14, 18, 26)))
            {
                g.FillEllipse(dk, c.X - rd - 3.2f, c.Y - rd - 3.2f, (rd + 3.2f) * 2, (rd + 3.2f) * 2);
                // juntes: planxa de dalt (sota el PARK BRK) i vores de les dues planxes laterals
                g.FillRectangle(dk, LwX(871) - 0.7f, 2755 * k, 1.4f, c.Y - 2755 * k);
                g.FillRectangle(dk, LwX(1021) - 0.7f, 2755 * k, 1.4f, c.Y - 2755 * k);
                g.FillRectangle(dk, LwX(871), LwY(758) - 0.7f, LwX(1021) - LwX(871), 1.4f);
            }
            new OhVText("GEAR", LwX(814), LwY(842), 11.5f).Draw(g);
            new OhVText("GEAR", LwX(1077), LwY(842), 11.5f).Draw(g);
            new OhArrowArc(c.X, c.Y, 115 * LwL, 250, 290) { Thick = 1.45f }.Draw(g);   // (captura: fletxes gruixudes)
            new OhArrowArc(c.X, c.Y, 115 * LwL, 70, 110) { Thick = 1.45f }.Draw(g);
            foreach (var (px, py) in new[] { (841f, 753f), (1047f, 751f), (856f, 943f), (1035f, 943f) }) { var p = LwP(px, py); new OhScrew(PedScrewKind.Slot, p.X, p.Y, 6.2f).Draw(g); }
        }
        _ = k;
    }

    /// <summary>
    /// Rotatiu del RUD TRIM vist des de dalt: disc clar i, a sobre, una barra allargada (com un taüt) de plàstic clar amb la
    /// ratlla blanca a la punta; cada meitat amb la seva llum. aDeg = gir (−35 L, 0 al mig, 35 R).
    /// </summary>
    internal static void RudTrimKnob(Graphics g, PointF c, float rd, float w, float len, float aDeg)
    {
        var o = new RectangleF(c.X - rd, c.Y - rd, rd * 2, rd * 2);
        using (var sb = new SolidBrush(Color.FromArgb(110, 8, 12, 18))) g.FillEllipse(sb, o.X + 0.8f, o.Y + 1.6f, o.Width, o.Height);
        using (var db = new LinearGradientBrush(o, Color.FromArgb(222, 226, 232), Color.FromArgb(150, 158, 170), 55f)) g.FillEllipse(db, o);
        using (var pe = new Pen(Color.FromArgb(150, 40, 46, 56), 0.45f)) g.DrawEllipse(pe, o);
        var st = g.Save();
        g.TranslateTransform(c.X, c.Y);
        // (captura) taüt: estret a dalt, el més ample a un 40 % de la punta i s'estreny fins a baix
        var pts = new[]
        {
            new PointF(-0.52f * w, -len), new PointF(0.52f * w, -len), new PointF(w, -0.2f * len),
            new PointF(0.6f * w, len), new PointF(-0.6f * w, len), new PointF(-w, -0.2f * len)
        };
        { var s2 = g.Save(); g.TranslateTransform(0.9f, 1.8f); g.RotateTransform(aDeg); using var shp = new GraphicsPath(); shp.AddPolygon(pts); using var sbr = new SolidBrush(Color.FromArgb(120, 8, 12, 18)); g.FillPath(sbr, shp); g.Restore(s2); }
        g.RotateTransform(aDeg);
        using var gp = new GraphicsPath(); gp.AddPolygon(pts);
        // meitat esquerra més clara (la llum ve de dalt a l'esquerra), dreta més fosca
        using (var lb = new LinearGradientBrush(new RectangleF(-w - 0.1f, -len, 2 * w + 0.2f, 2 * len), Color.Black, Color.Black, 0f)
        { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(198, 204, 212), Color.FromArgb(226, 230, 236), Color.FromArgb(186, 192, 202), Color.FromArgb(142, 150, 162) }, Positions = new[] { 0f, 0.42f, 0.52f, 1f } } })
            g.FillPath(lb, gp);
        using (var pe = new Pen(Color.FromArgb(190, 50, 56, 66), 0.45f) { LineJoin = LineJoin.Round }) g.DrawPath(pe, gp);
        // ratlla blanca amb vora fosca a la punta
        using (var bp = new Pen(Color.FromArgb(220, 20, 22, 26), w * 0.2f)) g.DrawLine(bp, 0, -len * 0.95f, 0, -len * 0.35f);
        using (var wp = new Pen(Color.FromArgb(250, 252, 254), w * 0.1f)) g.DrawLine(wp, 0, -len * 0.93f, 0, -len * 0.37f);
        g.Restore(st);
    }

    /// <summary>Reposapeus d'alumini de la captura: barra cilíndrica estriada al llarg, amb els extrems arrodonits.</summary>
    internal static void Footrest(Graphics g, RectangleF r)
    {
        using var p = Oh.RoundRect(r, r.Height * 0.3f);
        Oh.SoftShadow(g, p, 1f, 2f, 3f, 140);
        using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 0.1f, r.Width, r.Height + 0.2f), Color.Black, Color.Black, 90f)
        { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(120, 130, 146), Color.FromArgb(226, 232, 240), Color.FromArgb(170, 180, 196), Color.FromArgb(96, 106, 122), Color.FromArgb(54, 60, 72) }, Positions = new[] { 0f, 0.25f, 0.55f, 0.85f, 1f } } })
            g.FillPath(b, p);
        var st = g.Save();
        g.SetClip(p, CombineMode.Intersect);
        float step = r.Height / 12f;
        using (var dp = new Pen(Color.FromArgb(110, 40, 46, 58), step * 0.35f))
        using (var lp = new Pen(Color.FromArgb(120, 250, 252, 255), step * 0.15f))
            for (float y = r.Y + step * 0.7f; y < r.Bottom - step * 0.3f; y += step)
            {
                g.DrawLine(dp, r.X, y, r.Right, y);
                g.DrawLine(lp, r.X, y + step * 0.3f, r.Right, y + step * 0.3f);
            }
        // extrems arrodonits: més foscos
        using (var eb = new LinearGradientBrush(new RectangleF(r.X - 0.1f, r.Y, r.Height * 0.5f + 0.2f, r.Height), Color.FromArgb(120, 20, 24, 30), Color.FromArgb(0, 20, 24, 30), 0f)) g.FillRectangle(eb, r.X, r.Y, r.Height * 0.5f, r.Height);
        using (var eb = new LinearGradientBrush(new RectangleF(r.Right - r.Height * 0.5f - 0.1f, r.Y, r.Height * 0.5f + 0.2f, r.Height), Color.FromArgb(0, 20, 24, 30), Color.FromArgb(120, 20, 24, 30), 0f)) g.FillRectangle(eb, r.Right - r.Height * 0.5f, r.Y, r.Height * 0.5f, r.Height);
        g.Restore(st);
        using var pe = new Pen(Color.FromArgb(160, 30, 36, 46), 0.5f); g.DrawPath(pe, p);
    }
}

/// <summary>Serigrafia i peces fixes de la part estreta nova del pedestal.</summary>
internal sealed class OhLowerSilk : OhSilk
{
    public OhLowerSilk() { const float k = 0.625f; Bounds = RectangleF.FromLTRB(262 * k, 1960 * k, 1710 * k, 3110 * k); }
    public override void Draw(Graphics g) => A320OverheadControl.DrawLowerSilk(g);
}

/// <summary>Reposapeus d'alumini (silk).</summary>
internal sealed class OhFootrest : OhSilk
{
    readonly RectangleF _r;
    public OhFootrest(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 4, 4); }
    public override void Draw(Graphics g) => A320OverheadControl.Footrest(g, _r);
}

/// <summary>
/// Rotatiu del RUD TRIM: mentre es manté premuda la meitat esquerra / dreta, va a L / R (envia "POS:0" / "POS:2") i en deixar
/// anar torna al mig ("POS:1"), com el de debò (amb molla). Dues zones quadrades si no xoquen.
/// </summary>
internal sealed class OhRudTrimKnob : OhElement, IOhSetIndex, IOhAutoZones
{
    readonly PointF _c; readonly float _rd, _w, _len;
    static readonly float[] Ang = { -35, 0, 35 };
    public int Index = 1; float _ang, _hold, _minT;
    bool _down;
    public OhRudTrimKnob(string id, PointF c, float rd, float w, float len)
    {
        Id = id; _c = c; _rd = rd; _w = w; _len = len;
        float e = Math.Max(rd, len);
        Bounds = new RectangleF(c.X - e, c.Y - e, e * 2, e * 2);
    }
    public bool AutoEnabled => true;
    public PointF ZCenter => _c;
    public float ZHeight => _rd * 2 + 6;
    public float ZMinHalf => _rd + 3;
    public float AutoHalfW { get; set; }
    RectangleF Zone { get { float h = _rd + 3, w = AutoHalfW > 0 ? AutoHalfW : h; return RectangleF.FromLTRB(_c.X - w, _c.Y - h, _c.X + w, _c.Y + h); } }
    public override bool HitTest(PointF p) => Zone.Contains(p);
    public override IEnumerable<RectangleF> HitAreas { get { var z = Zone; yield return RectangleF.FromLTRB(z.Left, z.Top, _c.X, z.Bottom); yield return RectangleF.FromLTRB(_c.X, z.Top, z.Right, z.Bottom); } }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
    public override int State => Index;
    public override bool Animating => Math.Abs(_ang - Ang[Index]) > 0.05f || _minT > 0 || (!_down && Index != 1);
    public override void Tick(float dt)
    {
        _ang = Approach(_ang, Ang[Index], dt * 300f);
        if (_minT > 0) _minT = Math.Max(0, _minT - dt);
        if (!_down && Index != 1 && _minT <= 0) { Index = 1; Owner.RaiseCommand(Id, "POS:1"); Changed(); }
    }
    public override void PressStart(PointF p)
    {
        if (!Zone.Contains(p)) return;
        _down = true;
        // un toc curt: el pom es veu girat 0,12 s; el temps mínim d'ordre (0,1°) el fixa cada enllaç (Pere 2026-12-04: abans 0,35 s → 0,3°)
        Index = p.X < _c.X ? 0 : 2; _minT = 0.12f;
        Owner.RaiseCommand(Id, "POS:" + Index); Changed();
    }
    public override void PressEnd() { _down = false; Changed(); }
    public override void Tap(PointF p) { }
    /// <summary>El pom té molla: la seva animació és només de l'app (Pere 2026-12-04: esperant el simulador feia rebots).</summary>
    public bool SetIndex(int i) => false;
    public override void Draw(Graphics g) => A320OverheadControl.RudTrimKnob(g, _c, _rd, _w, _len, _ang);
}

/// <summary>Pantalla de cristall líquid amb marc fosc (RUD TRIM): xifres grises de 7 segments; "." s'enganxa a la xifra d'abans.</summary>
internal sealed class OhLcdDisplay : OhElement
{
    public string Text; readonly RectangleF _bez, _scr; readonly int _cells;
    public OhLcdDisplay(string id, RectangleF bezel, RectangleF screen, string text, int cells)
    {
        Id = id; _bez = bezel; _scr = screen; Text = text; _cells = cells; Bounds = bezel;
    }
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 3, 3);
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
    public override void Draw(Graphics g)
    {
        // (captura) marc del color de la planxa, una mica més fosc, amb un filet fosc al voltant
        using (var bp = Oh.RoundRect(_bez, 1.2f))
        {
            using (var bb = new LinearGradientBrush(_bez, Color.FromArgb(84, 98, 118), Color.FromArgb(70, 83, 102), 90f)) g.FillPath(bb, bp);
            using var pe = new Pen(Color.FromArgb(230, 12, 14, 18), 1.0f); g.DrawPath(pe, bp);
        }
        using (var sp = Oh.RoundRect(_scr, 1.0f))
        {
            using (var sb = new LinearGradientBrush(_scr, Color.FromArgb(26, 28, 32), Color.FromArgb(12, 13, 15), 90f)) g.FillPath(sb, sp);
            using var pe = new Pen(Color.FromArgb(220, 4, 5, 6), 0.5f); g.DrawPath(pe, sp);
        }
        var cells = new List<(char c, bool dp)>();
        foreach (char ch in Text) { if (ch == '.' && cells.Count > 0) cells[^1] = (cells[^1].c, true); else cells.Add((ch, false)); }
        var area = RectangleF.Inflate(_scr, -_scr.Width * 0.05f, -_scr.Height * 0.16f);
        float cw = area.Width / _cells; int start = _cells - cells.Count;
        for (int i = 0; i < _cells; i++)
        {
            var c = i >= start && i - start < cells.Count ? cells[i - start] : (' ', false);
            OhSeg7.Digit(g, area.X + i * cw, area.Y, cw, area.Height, c.Item1, c.Item2, 0.16f, false, 0.1f, Color.FromArgb(196, 204, 210));
        }
    }
}

/// <summary>
/// Palanca de la porta de la cabina (UNLOCK / NORM / LOCK): amb molla, torna sola a NORM en deixar-la anar (com al Fenix).
/// Mentre es manté premuda la meitat de dalt va a UNLOCK ("POS:0"), la de baix a LOCK ("POS:2"); en deixar anar, "POS:1".
/// </summary>
internal sealed class OhDoorSwitch : OhElement, IOhSetIndex
{
    readonly PointF _c; readonly float _rb;
    public int Index = 1; float _d, _minT; bool _down, _simHeld;   // (_simHeld: el simulador la té fora de NORM; la torna ell)
    public OhDoorSwitch(string id, PointF c, float rb)
    {
        Id = id; _c = c; _rb = rb; Bounds = new RectangleF(c.X - rb * 1.4f, c.Y - rb * 2.2f, rb * 2.8f, rb * 4.4f);
        _look = new OhToggle(id + "#look", c.X, c.Y, 3, 1, ToggleStyle.LeverLock, 16.5f);
    }
    /// <summary>(Pere 2026-12-08) aspecte: la palanca d'EMER EXIT LT (LeverLock); el comportament (molla a NORM) és el d'aquí.</summary>
    readonly OhToggle _look;
    float Dir => Index - 1f;
    public override IEnumerable<RectangleF> HitAreas { get { var z = Bounds; yield return RectangleF.FromLTRB(z.Left, z.Top, z.Right, _c.Y); yield return RectangleF.FromLTRB(z.Left, _c.Y, z.Right, z.Bottom); } }
    public override int ZoneSign(int index) => index == 0 ? -1 : 1;
    public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
    public override int State => Index;
    public override bool Animating => Math.Abs(_d - Dir) > 0.001f || _minT > 0 || (!_down && !_simHeld && Index != 1) || _look.Index != Index || _look.Animating;
    public override void Tick(float dt)
    {
        _d = Approach(_d, Dir, dt * 9f);
        _look.Index = Index; _look.Tick(dt);
        if (_minT > 0) _minT = Math.Max(0, _minT - dt);
        if (!_down && !_simHeld && Index != 1 && _minT <= 0) { Index = 1; Owner.RaiseCommand(Id, "POS:1"); _sent.Restart(); Changed(); }
    }
    public override void PressStart(PointF p)
    {
        if (!Bounds.Contains(p)) return;
        _down = true; _simHeld = false; Index = p.Y < _c.Y ? 0 : 2; _minT = 0.4f;
        Owner.RaiseCommand(Id, "POS:" + Index); _sent.Restart(); Changed();
    }
    public override void PressEnd() { _down = false; Changed(); }
    public override void Tap(PointF p) { }
    // (Pere 2026-12-08) un clic curt la deixava encallada: la lectura endarrerida de la pròpia ordre (UNLOCK / LOCK) arribava
    // just després de deixar-la anar i es prenia com "el simulador la manté". Durant 1,5 s després de cada ordre no es llegeix.
    readonly System.Diagnostics.Stopwatch _sent = new();
    public bool SetIndex(int i) { i = Math.Clamp(i, 0, 2); if (_down || (_sent.IsRunning && _sent.ElapsedMilliseconds < 1500)) return false; _simHeld = i != 1; if (Index == i) return false; Index = i; return true; }
    /// <summary>(captura) femella hexagonal fosca i, a sobre, la palanca platejada vista des de dalt: a NORM només el capçal
    /// rodó; a UNLOCK / LOCK el coll cònic surt cap amunt / avall i el capçal queda a la punta.</summary>
    public override void Draw(Graphics g) { _look.Owner = Owner; _look.Draw(g); }
    /// <summary>(aspecte anterior, la femella des de dalt; ja no es fa servir)</summary>
    void DrawOld(Graphics g)
    {
        float rn = _rb, rc = _rb * 0.6f;   // (captura des de dalt: femella de punta a punta 96 px, capçal 58 px)
        // femella hexagonal
        var hex = new PointF[6];
        for (int i = 0; i < 6; i++) { float a = (i * 60 + 30) * MathF.PI / 180f; hex[i] = new PointF(_c.X + MathF.Cos(a) * rn, _c.Y + MathF.Sin(a) * rn); }
        using (var hp = new GraphicsPath()) { hp.AddPolygon(hex);
            using (var sb = new SolidBrush(Color.FromArgb(110, 4, 6, 10))) { var s2 = g.Save(); g.TranslateTransform(0.5f, 1f); g.FillPath(sb, hp); g.Restore(s2); }
            using (var hb = new LinearGradientBrush(RectangleF.Inflate(hp.GetBounds(), 0.1f, 0.1f), Color.FromArgb(58, 64, 76), Color.FromArgb(18, 21, 28), 60f)) g.FillPath(hb, hp);
            using var pe = new Pen(Color.FromArgb(200, 6, 8, 12), 0.4f); g.DrawPath(pe, hp); }
        // triangle petit en relleu a la punta de dalt de la femella (marca d'UNLOCK)
        using (var tb = new SolidBrush(Color.FromArgb(150, 150, 164, 184)))
        {
            float ty = _c.Y - rn * 0.9f, ts = rn * 0.13f;
            g.FillPolygon(tb, new[] { new PointF(_c.X, ty - ts), new PointF(_c.X + ts * 1.2f, ty + ts * 0.6f), new PointF(_c.X - ts * 1.2f, ty + ts * 0.6f) });
        }
        // coll (quan no és a NORM)
        var tip = new PointF(_c.X, _c.Y + _d * _rb * 1.15f);
        if (Math.Abs(_d) > 0.05f)
        {
            float w0 = rc * 0.55f, w1 = rc * 1.5f;
            using var lp = new GraphicsPath();
            lp.AddPolygon(new[] { new PointF(_c.X - w0 / 2, _c.Y), new PointF(tip.X - w1 / 2, tip.Y), new PointF(tip.X + w1 / 2, tip.Y), new PointF(_c.X + w0 / 2, _c.Y) });
            using (var sb = new SolidBrush(Color.FromArgb(100, 0, 0, 0))) { var s2 = g.Save(); g.TranslateTransform(0.5f, 1.2f); g.FillPath(sb, lp); g.Restore(s2); }
            using (var b = new LinearGradientBrush(RectangleF.Inflate(lp.GetBounds(), 0.3f, 0), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(90, 98, 110), Color.FromArgb(196, 204, 214), Color.FromArgb(120, 128, 140), Color.FromArgb(60, 66, 78) }, Positions = new[] { 0f, 0.35f, 0.7f, 1f } } })
                g.FillPath(b, lp);
        }
        // capçal platejat (captura): anell exterior clar, solc fosc, anell clar, cara grisa i el centre concèntric
        var o = new RectangleF(tip.X - rc, tip.Y - rc, rc * 2, rc * 2);
        using (var sb = new SolidBrush(Color.FromArgb(120, 4, 6, 10))) g.FillEllipse(sb, o.X + 0.6f, o.Y + 1.2f, o.Width, o.Height);
        RectangleF Ri(float f) => RectangleF.Inflate(o, -rc * (1 - f), -rc * (1 - f));
        using (var b = new LinearGradientBrush(o, Color.FromArgb(224, 230, 238), Color.FromArgb(120, 130, 146), 55f)) g.FillEllipse(b, o);
        using (var b = new SolidBrush(Color.FromArgb(70, 78, 92))) g.FillEllipse(b, Ri(0.8f));
        using (var b = new LinearGradientBrush(Ri(0.72f), Color.FromArgb(206, 214, 226), Color.FromArgb(132, 142, 158), 55f)) g.FillEllipse(b, Ri(0.72f));
        using (var b = new LinearGradientBrush(Ri(0.5f), Color.FromArgb(112, 122, 138), Color.FromArgb(160, 170, 184), 55f)) g.FillEllipse(b, Ri(0.5f));
        using (var pe = new Pen(Color.FromArgb(120, 60, 68, 80), 0.3f)) g.DrawEllipse(pe, Ri(0.26f));
        using (var pe = new Pen(Color.FromArgb(150, 40, 46, 56), 0.35f)) g.DrawEllipse(pe, o);
    }
}
