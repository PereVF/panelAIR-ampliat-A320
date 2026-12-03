// (proposta a la URL, Pere 2026-12-03) panells FLOOD LT PED / AIDS PRINT / DFDR EVENT (primer oficial) i FLOOD LT MAIN PNL
// / INTEG LT (capità) refets a partir de les captures del Pere: la distribució i les peces de la captura (rotatiu estriat
// amb la fletxa en arc, polsadors negres rodons amb anella de quatre osques, cargols de ranura, ratlles separadores) sobre
// la planxa, la serigrafia i els DZUS de l'app. Rotatius vistos des de dalt i concèntrics.
// Posicions mesurades a la captura i passades a unitats de referència del pedestal:
//   PED (1127 × 368 px): x = 1399,6 + px·0,4666, y = 1504 + py·0,4565
//   MAIN (1114 × 356 px): x = 66,6 + px·0,470, y = 1504 + py·0,472
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

public sealed partial class A320OverheadControl
{
    internal static PointF LtpP(float px, float py) => new((SideR0 + px * 0.4666f) * PedK, (1504f + py * 0.4565f) * PedK);
    internal static PointF LtmP(float px, float py) => new((SideL0 + px * 0.470f) * PedK, (1504f + py * 0.472f) * PedK);
    const float LtL = 0.468f * PedK;   // px de la captura → unitats lògiques (mitjana de les dues)

    /// <summary>Rotatiu de lluminositat de la captura: el rotatiu estriat de l'app (base 86 px de radi a la captura) i la fletxa en arc.</summary>
    internal const float LtKnobR = 78f * LtL / 1.16f, LtArcR = 92f * LtL;   // (la base visible de l'app és més gran que el radi: així la fletxa queda per fora, com a la captura)
    internal static readonly float[] LtBrt = { -140, -105, -70, -35, 0, 35, 70, 105, 140 };

    internal static void DrawLtPedProposal(Graphics g)
    {
        const float k = PedK;
        new OhPanel(RectangleF.FromLTRB(SideR0 * k, 1504 * k, SideR1 * k, 1672 * k), new[] { 1545 * k }, new[] { 1615 * k }, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>()).Draw(g);
        DrawLtPedSilk(g);
        var c = LtpP(255, 197);
        new OhKnob("", c.X, c.Y, LtKnobR, 0, LtBrt, KnobStyle.Fluted).Draw(g);
        LtGuardedButton(g, LtpP(562, 202), 72 * LtL);
        LtGuardedButton(g, LtpP(866, 202), 72 * LtL);
    }

    internal static void DrawLtPedSilk(Graphics g)
    {
        void T(string t, float px, float py, float size) { var p = LtpP(px, py); Oh.Text(g, t, p.X, p.Y, size, Oh.Silk); }
        T("FLOOD LT", 283, 45, 14f); T("PED", 255, 82, 10f);
        T("AIDS", 582, 45, 13f); T("PRINT", 582, 82, 10f);
        T("DFDR", 884, 45, 13f); T("EVENT", 884, 82, 10f);
        T("OFF", 168, 298, 10f); T("BRT", 344, 298, 10f);   // (Pere: com PED, i més avall per no tocar l'arc)
        var c = LtpP(255, 197);
        new OhArrowArc(c.X, c.Y, LtArcR, -140, 140).Draw(g);
        using (var pe = new Pen(Oh.Silk, 1.3f))
        {
            g.DrawLine(pe, LtpP(430, 45), LtpP(430, 322));
            g.DrawLine(pe, LtpP(732, 45), LtpP(732, 322));
        }
        foreach (var (px, py) in new[] { (122f, 62f), (565f, 318f), (985f, 170f) })
        { var p = LtpP(px, py); new OhScrew(PedScrewKind.Slot, p.X, p.Y, 25 * LtL).Draw(g); }
    }

    internal static void DrawLtMainProposal(Graphics g)
    {
        const float k = PedK;
        new OhPanel(RectangleF.FromLTRB(SideL0 * k, 1504 * k, SideL1 * k, 1672 * k), new[] { 1545 * k }, new[] { 1615 * k }, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>()).Draw(g);
        DrawLtMainSilk(g);
        var c1 = LtmP(255, 201); var c2 = LtmP(565, 201);
        new OhKnob("", c1.X, c1.Y, LtKnobR, 0, LtBrt, KnobStyle.Fluted).Draw(g);
        new OhKnob("", c2.X, c2.Y, LtKnobR, 3, LtBrt, KnobStyle.Fluted).Draw(g);
    }

    internal static void DrawLtMainSilk(Graphics g)
    {
        void T(string t, float px, float py, float size) { var p = LtmP(px, py); Oh.Text(g, t, p.X, p.Y, size, Oh.Silk); }
        T("FLOOD LT", 283, 42, 14f); T("MAIN PNL", 255, 80, 10f);
        T("INTEG LT", 560, 42, 14f); T("MAIN PNL & PED", 560, 80, 10f);
        T("OFF", 168, 300, 10f); T("BRT", 342, 300, 10f);   // (Pere: com MAIN PNL, i més avall per no tocar l'arc)
        T("OFF", 478, 300, 10f); T("BRT", 652, 300, 10f);
        foreach (var (px, py) in new[] { (255f, 201f), (565f, 201f) })
        { var c = LtmP(px, py); new OhArrowArc(c.X, c.Y, LtArcR, -140, 140).Draw(g); }
        foreach (var (px, py) in new[] { (122f, 58f), (978f, 228f) })
        { var p = LtmP(px, py); new OhScrew(PedScrewKind.Slot, p.X, p.Y, 25 * LtL).Draw(g); }
    }

    /// <summary>
    /// Polsador AIDS PRINT / DFDR EVENT de la captura, vist des de dalt: disc negre gran, anella amb quatre osques (dalt,
    /// baix, esquerra, dreta), disc del mig una mica més clar i un punt al centre. r = radi exterior.
    /// </summary>
    internal static void LtGuardedButton(Graphics g, PointF c, float r, bool pressed = false)
    {
        RectangleF E(float rr) => new(c.X - rr, c.Y - rr, rr * 2, rr * 2);
        // vora on entra a la planxa i ombra
        using (var sb = new SolidBrush(Color.FromArgb(110, 8, 12, 18))) g.FillEllipse(sb, E(r).X + 0.6f, E(r).Y + 1.1f, r * 2, r * 2);
        using (var ob = new LinearGradientBrush(E(r), Color.FromArgb(40, 46, 58), Color.FromArgb(14, 17, 22), 60f)) g.FillEllipse(ob, E(r));
        using (var pe = new Pen(Color.FromArgb(150, 120, 136, 160), 0.4f)) g.DrawArc(pe, RectangleF.Inflate(E(r), -0.3f, -0.3f), 200, 120);
        // anella amb les quatre osques
        float r1 = r * 0.78f, r0 = r * 0.6f;
        using (var rp = new GraphicsPath())
        {
            rp.AddEllipse(E(r1)); rp.AddEllipse(E(r0)); rp.FillMode = FillMode.Alternate;
            using var rb = new LinearGradientBrush(E(r1), Color.FromArgb(46, 52, 64), Color.FromArgb(22, 26, 34), 60f);
            g.FillPath(rb, rp);
        }
        using (var gp = new Pen(Color.FromArgb(220, 8, 10, 14), r * 0.11f))
            for (int i = 0; i < 4; i++)
            {
                float a = i * MathF.PI / 2;
                g.DrawLine(gp, c.X + MathF.Cos(a) * r0, c.Y + MathF.Sin(a) * r0, c.X + MathF.Cos(a) * r1, c.Y + MathF.Sin(a) * r1);
            }
        using (var pe = new Pen(Color.FromArgb(200, 8, 10, 14), 0.4f)) { g.DrawEllipse(pe, E(r1)); g.DrawEllipse(pe, E(r0)); }
        // disc del mig i punt central
        float rd = r * (pressed ? 0.4f : 0.42f);
        using (var db = new LinearGradientBrush(E(rd), Color.FromArgb(44, 52, 68), Color.FromArgb(22, 28, 38), 70f)) g.FillEllipse(db, E(rd));
        using (var pe = new Pen(Color.FromArgb(200, 6, 8, 12), 0.35f)) g.DrawEllipse(pe, E(rd));
        float rp2 = r * 0.06f;
        using (var pb = new SolidBrush(Color.FromArgb(96, 108, 126))) g.FillEllipse(pb, E(rp2));
        if (pressed) using (var db = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(db, E(r0));
    }
}
