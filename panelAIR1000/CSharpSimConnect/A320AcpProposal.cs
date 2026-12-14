// (proposta a la URL, Pere 2026-12-02) ACP refet a partir de la captura del Pere: la distribució i les peces de la
// captura (rotatius de volum estriats amb la cara lavanda, tecles CALL amb el llum de tres ratlles, palanca INT/RAD,
// VOICE / RESET, PA amb la tecla emmarcada) sobre la planxa, la serigrafia i els cargols de l'app. Encara no és a
// l'app: només el dibuixa l'eina de proves (pedrender) per a la pàgina de comparació.
// Posicions mesurades amb codi a la captura (697 × 395 px) i passades a unitats de referència del pedestal:
// x = 328,5 + (px − 348,5)·0,765, y = 1343 + (py − 197,5)·0,765.
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    internal static void DrawAcpProposal(Graphics g)
    {
        const float k = PedK;
        PointF P(float x, float y) => new(x * k, y * k);
        // planxa (la mateixa de l'ACP de l'app, amb els DZUS de les osques)
        var dz = new[] { 1265 * k, 1440 * k };
        new OhPanel(RectangleF.FromLTRB(SideL0 * k, 1190 * k, SideL1 * k, 1496 * k), dz, dz, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>()).Draw(g);
        void Lb(string t, float x, float y, float size) => Oh.Text(g, t, x * k, y * k, size, Oh.Silk);

        // ── fila de dalt: CALL ×5, MECH, ATT (la primera CALL encesa, com a la captura)
        float[] keyX = { 141.5f, 202, 262, 323, 384, 444, 503.6f };
        string[] keyT = { "CALL", "CALL", "CALL", "CALL", "CALL", "MECH", "ATT" };
        for (int i = 0; i < 7; i++) AcpCallKey(g, RectAt(keyX[i], 1230, 50, 35), keyT[i], i == 0);

        // ── rotatius de volum: fila de dalt (VHF 1 i INT estirats = cara il·luminada) i fila de baix
        float[] knX = { 135, 198, 259.5f, 321.5f, 382, 443.5f, 505.5f };
        string[] top = { "VHF 1", "VHF 2", "VHF 3", "HF 1", "HF 2", "INT", "CAB" };
        string[] bot = { "VOR1", "VOR2", "MKR", "ILS", "", "ADF1", "ADF2" };
        for (int i = 0; i < 7; i++)
        {
            Lb(top[i], knX[i], 1272, 9f);
            AcpVolKnob(g, P(knX[i], 1302), i == 0 || i == 5);
            if (bot[i].Length > 0) Lb(bot[i], knX[i], 1421.5f, 9f);
            AcpVolKnob(g, P(knX[i], 1449), false);
        }

        // ── INT / RAD: palanca amb anell, al mig (horitzontal, cap a l'esquerra)
        Lb("INT", 169, 1350, 9f); Lb("RAD", 169, 1408, 9f);
        AcpIntRad(g, P(169, 1379), AcpIntRadPos);

        // ── VOICE (amb ON petit apagat) i RESET
        AcpTextKey(g, RectAt(266.5f, 1375, 54, 37), "VOICE", "ON");
        AcpTextKey(g, RectAt(327.4f, 1375, 54, 37), "RESET", null);

        // ── PA: rotatiu, rètol "– PA –" i tecla gran amb el llum de tres ratlles dins un requadre serigrafiat
        AcpVolKnob(g, P(415.3f, 1372.5f), false);
        Lb("PA", 458, 1371, 9f);
        using (var sp = new Pen(Oh.Silk, 1.0f))
        {
            g.DrawLine(sp, P(440, 1371), P(446.5f, 1371));
            g.DrawLine(sp, P(468.5f, 1371), P(473.5f, 1371));
            using var fp = Oh.RoundRect(RectangleF.FromLTRB(473.5f * k, 1346.5f * k, 538.5f * k, 1395.5f * k), 2.2f);
            g.DrawPath(sp, fp);
        }
        AcpCallKey(g, RectAt(506, 1371, 52, 37), "", false);

        static RectangleF RectAt(float cx, float cy, float w, float h) => new((cx - w / 2) * k, (cy - h / 2) * k, w * k, h * k);
    }

    /// <summary>Tecla negra de l'ACP (captura): cara negra brillant, vora fina clara, llum de tres ratlles a dalt i rètol gris fosc.</summary>
    internal static void AcpCallKey(Graphics g, RectangleF r, string label, bool lit, bool callLit = false, bool bars = true)
    {
        float rad = Math.Min(2.2f, r.Height * 0.12f);
        using (var sp = Oh.RoundRect(r, rad)) Oh.SoftShadow(g, sp, 0.6f, 1.2f, 1.4f, 140);
        using (var bp = Oh.RoundRect(r, rad))
        {
            using (var bb = new LinearGradientBrush(RectangleF.Inflate(r, 0, 0.5f), Color.FromArgb(26, 32, 40), Color.FromArgb(12, 16, 21), 90f)) g.FillPath(bb, bp);
            using (var pe = new Pen(Color.FromArgb(150, 92, 102, 116), 0.45f)) g.DrawPath(pe, bp);
        }
        // llum: tres ratlles horitzontals
        float bw = r.Width * 0.5f, bh = r.Height * 0.075f, gap = r.Height * 0.12f, y0 = r.Y + r.Height * 0.17f;
        for (int i = 0; bars && i < 3; i++)
        {
            var bar = new RectangleF(r.X + (r.Width - bw) / 2, y0 + i * gap, bw, bh);
            if (lit)
            {
                using (var gl = new SolidBrush(Color.FromArgb(80, 80, 228, 68))) g.FillRectangle(gl, RectangleF.Inflate(bar, 0.8f, 0.6f));
                using (var lb = new SolidBrush(Color.FromArgb(84, 232, 70))) g.FillRectangle(lb, bar);
            }
            else using (var lb = new SolidBrush(Color.FromArgb(52, 60, 72))) g.FillRectangle(lb, bar);
        }
        if (label.Length > 0) Oh.Text(g, label, r.X + r.Width / 2, r.Y + r.Height * 0.72f, r.Height * 0.36f, callLit ? Color.FromArgb(255, 186, 52) : Color.FromArgb(62, 72, 84), false);   // (CALL encès: ambre)
    }

    /// <summary>Tecla negra amb el rètol blanc gruixut (VOICE, RESET); opcionalment una llegenda petita apagada a dalt (ON).</summary>
    internal static void AcpTextKey(Graphics g, RectangleF r, string label, string? small, bool smallLit = false, bool threeBars = false)
    {
        float rad = Math.Min(2.2f, r.Height * 0.12f);
        using (var sp = Oh.RoundRect(r, rad)) Oh.SoftShadow(g, sp, 0.6f, 1.2f, 1.4f, 140);
        using (var bp = Oh.RoundRect(r, rad))
        {
            using (var bb = new LinearGradientBrush(RectangleF.Inflate(r, 0, 0.5f), Color.FromArgb(26, 32, 40), Color.FromArgb(12, 16, 21), 90f)) g.FillPath(bb, bp);
            using (var pe = new Pen(Color.FromArgb(150, 92, 102, 116), 0.45f)) g.DrawPath(pe, bp);
        }
        if (small == null && smallLit && threeBars)
        {
            // (A320neo v2, 2026-12-14) RESET amb la prova de llums: les tres ratlles verdes de les tecles CALL
            float bw = r.Width * 0.5f, bh = r.Height * 0.075f, gap = r.Height * 0.12f;
            for (int i = 0; i < 3; i++)
            {
                var bar = new RectangleF(r.X + (r.Width - bw) / 2, r.Y + r.Height * 0.1f + i * gap, bw, bh);
                using (var gl = new SolidBrush(Color.FromArgb(80, 80, 228, 68))) g.FillRectangle(gl, RectangleF.Inflate(bar, 0.8f, 0.6f));
                using (var lb = new SolidBrush(Color.FromArgb(84, 232, 70))) g.FillRectangle(lb, bar);
            }
        }
        else if (small == null && smallLit)
        {
            // RESET encès (captura del ToLiss, Pere 2026-12-04): barreta verda a dalt, centrada, amb una mica de resplendor
            var bar = new RectangleF(r.X + r.Width * 0.33f, r.Y + r.Height * 0.13f, r.Width * 0.34f, r.Height * 0.11f);
            using (var gb = new SolidBrush(Color.FromArgb(70, Oh.Green))) g.FillRectangle(gb, RectangleF.Inflate(bar, 1.2f, 1.0f));
            using (var lb = new SolidBrush(Oh.Green)) g.FillRectangle(lb, bar);
        }
        if (small != null) Oh.Text(g, small, r.X + r.Width / 2, r.Y + r.Height * 0.27f, r.Height * 0.24f, smallLit ? Oh.Green :Color.FromArgb(62, 72, 84), false);
        Oh.Text(g, label, r.X + r.Width / 2, r.Y + r.Height * (small != null ? 0.67f : threeBars ? 0.7f : 0.58f), r.Height * (small == null && threeBars ? 0.36f : 0.4f), Color.FromArgb(232, 234, 240), true);
    }

    /// <summary>Rotatiu de volum de l'ACP (captura): anell exterior negre estriat amb un reflex daurat, cara plana lavanda
    /// amb la ratlla blanca cap amunt; estirat (encès), la cara s'il·lumina de blanc.</summary>
    /// <param name="rot">gir del pom en graus (0 = ratlla amunt): l'estriat i la ratlla giren amb el volum</param>
    internal static void AcpVolKnob(Graphics g, PointF c, bool lit, float rot = 0)
    {
        float ro = 12.4f, rf = 8.6f, ra = rot * MathF.PI / 180f;
        // ombra
        using (var sb = new SolidBrush(Color.FromArgb(110, 8, 12, 18))) g.FillEllipse(sb, c.X - ro + 0.8f, c.Y - ro + 1.4f, ro * 2, ro * 2);
        // anell estriat: vora ondulada (20 estries)
        const int N = 20;
        var pts = new PointF[N * 8];
        for (int i = 0; i < pts.Length; i++)
        {
            float a = i * MathF.PI * 2 / pts.Length + ra;
            float rr = ro * (1f - 0.045f * (0.5f + 0.5f * MathF.Cos((a - ra) * N)));   // (les estries giren amb el pom)
            pts[i] = new PointF(c.X + rr * MathF.Cos(a), c.Y + rr * MathF.Sin(a));
        }
        var ob = new RectangleF(c.X - ro, c.Y - ro, ro * 2, ro * 2);
        using (var gp = new GraphicsPath())
        {
            gp.AddPolygon(pts);
            using (var b = new LinearGradientBrush(ob, Color.FromArgb(46, 46, 50), Color.FromArgb(8, 9, 11), 60f)) g.FillPath(b, gp);
            // reflex daurat a la vora de dalt a l'esquerra (com a la captura)
            using (var pe = new Pen(Color.FromArgb(120, 150, 125, 70), 0.55f)) g.DrawArc(pe, RectangleF.Inflate(ob, -0.4f, -0.4f), 150, 140);
            using (var pe = new Pen(Color.FromArgb(160, 0, 0, 0), 0.4f)) g.DrawPath(pe, gp);
        }
        // cara plana
        var fr = new RectangleF(c.X - rf, c.Y - rf, rf * 2, rf * 2);
        if (lit)
        {
            // il·luminat per dins (no és blanc): la llum surt del centre de la cara (gairebé blanca), es fa lavanda i blava cap
            // a la vora, i vessa una mica cap a l'anell fosc com un halo
            for (int i = 6; i >= 1; i--)
            {
                float e = rf * (0.08f + 0.07f * i);
                using var hb = new SolidBrush(Color.FromArgb(16, 150, 160, 255));
                g.FillEllipse(hb, RectangleF.Inflate(fr, e, e));
            }
            using (var fp = new GraphicsPath())
            {
                fp.AddEllipse(fr);
                using var pb = new PathGradientBrush(fp)
                {
                    CenterPoint = new PointF(c.X - rf * 0.1f, c.Y - rf * 0.12f),
                    CenterColor = Color.FromArgb(248, 249, 255),
                    SurroundColors = new[] { Color.FromArgb(150, 158, 236) },
                    FocusScales = new PointF(0.55f, 0.55f)
                };
                g.FillPath(pb, fp);
            }
            // vora interior una mica més blava a l'esquerra (com a la captura) i un lleuger brill
            using (var pe = new Pen(Color.FromArgb(120, 110, 120, 230), rf * 0.12f)) g.DrawArc(pe, RectangleF.Inflate(fr, -rf * 0.06f, -rf * 0.06f), 110, 140);
        }
        else
        {
            using var b = new LinearGradientBrush(fr, Color.FromArgb(78, 80, 86), Color.FromArgb(50, 52, 57), 70f); g.FillEllipse(b, fr);   // (Pere: gris fosc com al ToLiss i al FBW; abans lavanda del Fenix)
        }
        using (var pe = new Pen(Color.FromArgb(150, 10, 12, 16), 0.45f)) g.DrawEllipse(pe, fr);
        // ratlla blanca del centre cap amunt
        using (var lp = new Pen(lit ? Color.FromArgb(150, 156, 170) : Color.FromArgb(214, 218, 226), rf * 0.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(lp, c.X + MathF.Sin(ra) * rf * 0.82f, c.Y - MathF.Cos(ra) * rf * 0.82f, c.X + MathF.Sin(ra) * rf * 0.05f, c.Y - MathF.Cos(ra) * rf * 0.05f);
    }

    /// <summary>(proves) posició de la palanca INT / RAD: −1 INT (amunt), 0 al mig, +1 RAD (avall); entremig = animació.</summary>
    internal static float AcpIntRadPos;

    /// <summary>
    /// Palanca INT / RAD vista de front (captures del Pere, al mig i a INT). Mides en unitats, a partir de l'anell
    /// serigrafiat (r 11): sòcol fosc r 8,25 amb una osca negra a l'esquerra; la canya de llautó (9 d'ample a la base,
    /// 9,9 a la punta) surt del mig del forat; la punta blava ovalada (10 × 4,4 al mig, 3,3 d'alt inclinada) queda a
    /// 13 unitats del centre a INT / RAD (sobresurt de l'anell) i a sobre del centre al mig (només es veu la punta i el
    /// llautó al voltant).
    /// </summary>
    internal static void AcpIntRad(Graphics g, PointF c, float s)
    {
        s = Math.Clamp(s, -1f, 1f);
        float a = Math.Abs(s);
        // 1) anell serigrafiat
        using (var pe = new Pen(Oh.Silk, 0.9f)) g.DrawEllipse(pe, c.X - 11f, c.Y - 11f, 22f, 22f);
        // 2) sòcol fosc, vora negra, llavi clar a dalt i osca negra a l'esquerra
        var so = new RectangleF(c.X - 8.25f, c.Y - 8.25f, 16.5f, 16.5f);
        using (var b = new LinearGradientBrush(so, Color.FromArgb(44, 56, 78), Color.FromArgb(22, 28, 42), 90f)) g.FillEllipse(b, so);
        using (var pe = new Pen(Color.FromArgb(6, 8, 12), 0.9f)) g.DrawEllipse(pe, so);
        using (var pe = new Pen(Color.FromArgb(90, 130, 145, 170), 0.4f)) g.DrawArc(pe, RectangleF.Inflate(so, -0.7f, -0.7f), 200, 140);
        using (var pe = new Pen(Color.FromArgb(10, 12, 16), 0.7f)) g.DrawEllipse(pe, RectangleF.Inflate(so, -2.1f, -2.1f));
        using (var nb = new SolidBrush(Color.FromArgb(4, 5, 8))) g.FillRectangle(nb, c.X - 6.4f, c.Y - 1.3f, 1.0f, 2.6f);
        // 3) canya de llautó (mesurat a la captura d'INT: 0,43 del diàmetre de l'anell d'ample, la mateixa amplada de dalt a
        //    baix, i comença al centre del sòcol, on fa un extrem arrodonit; vista de cara, la secció és una el·lipse 9,6 × 6,8)
        // (a la captura del mig, el llautó que es veu darrere la punta és més estret, 7,2: la canya s'eixampla cap a la punta)
        const float W = 9.6f, Wc = 7.2f, Hs = 6.8f;
        float tipY = c.Y + s * 13.6f;
        // ombra de la palanca (més llarga com més inclinada)
        using (var sb = new SolidBrush(Color.FromArgb((int)(70 + 50 * a), 0, 0, 0)))
            g.FillEllipse(sb, c.X - W / 2 + 0.6f + 1.0f * a, Math.Min(tipY, c.Y) - Hs / 2 + 1.0f + 1.2f * a, W, Math.Abs(tipY - c.Y) + Hs * a);
        using (var sp = new GraphicsPath())
        {
            // extrem del centre (el·lipse) + trapezi fins a la punta
            // (l'el·lipse i el trapezi es pinten com a dues figures separades: si es sumen en un sol camí, a RAD el sentit
            //  del trapezi és el contrari del de l'el·lipse i es menjaven l'un a l'altre: sortia un semicercle negre)
            sp.AddEllipse(c.X - Wc / 2, c.Y - Hs / 2, Wc, Hs);
            sp.StartFigure();
            if (Math.Abs(tipY - c.Y) > 0.2f)
            {
                var poly = new[] { new PointF(c.X - Wc / 2, c.Y), new PointF(c.X - W / 2, tipY), new PointF(c.X + W / 2, tipY), new PointF(c.X + Wc / 2, c.Y) };
                if (s > 0) Array.Reverse(poly);   // mateix sentit de gir a INT i a RAD
                sp.AddPolygon(poly);
            }
            sp.FillMode = FillMode.Winding;
            var br = sp.GetBounds();
            using (var b = new LinearGradientBrush(RectangleF.Inflate(br, 0.3f, 0), Color.Black, Color.Black, 0f)
            { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(104, 94, 64), Color.FromArgb(178, 166, 120), Color.FromArgb(150, 138, 98), Color.FromArgb(88, 78, 52) }, Positions = new[] { 0f, 0.35f, 0.65f, 1f } } })
                g.FillPath(b, sp);
            using (var pe = new Pen(Color.FromArgb(120, 40, 34, 20), 0.35f))
            {
                if (a > 0.01f) { g.DrawLine(pe, c.X - Wc / 2, c.Y, c.X - W / 2, tipY); g.DrawLine(pe, c.X + Wc / 2, c.Y, c.X + W / 2, tipY); }
                if (s <= 0) g.DrawArc(pe, c.X - Wc / 2, c.Y - Hs / 2, Wc, Hs, 0, 180); else g.DrawArc(pe, c.X - Wc / 2, c.Y - Hs / 2, Wc, Hs, 180, 180);
            }
        }
        // 4) punta blava ovalada (la mateixa mida a totes les posicions: 0,46 × 0,22 del diàmetre de l'anell)
        float th = 4.8f, tw = 10f;
        var tip = new RectangleF(c.X - tw / 2, tipY - th / 2, tw, th);
        using (var tp = Oh.RoundRect(tip, th / 2))
        {
            using (var b = new LinearGradientBrush(RectangleF.Inflate(tip, 0, 0.3f), Color.FromArgb(112, 146, 200), Color.FromArgb(62, 92, 142), 90f)) g.FillPath(b, tp);
            using (var pe = new Pen(Color.FromArgb(210, 160, 186, 228), 0.4f)) g.DrawPath(pe, tp);
        }
    }
}
