// Peces de l'RMP nou (disseny de Pere sobre la seva captura): indicador SEL.
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

/// <summary>
/// SEL de l'RMP: no és un polsador, és una indicació. Encesa: "SEL" taronja amb resplendor i un punt gran taronja a sota;
/// apagada: "SEL" gris difuminat i el punt gris fosc.
/// </summary>
internal sealed class OhSelInd : OhElement
{
    readonly float _cx, _cy, _sz;
    public bool On;
    public OhSelInd(string id, float cx, float cy, float size)
    {
        Id = id; _cx = cx; _cy = cy; _sz = size;
        Bounds = new RectangleF(cx - size * 1.6f, cy - size * 0.9f, size * 3.2f, size * 2.6f);
    }
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
    public override int State => On ? 1 : 0;

    public override void Draw(Graphics g)
    {
        var orange = Color.FromArgb(255, 150, 40);
        float dotR = _sz * 0.34f, dotY = _cy + _sz * 1.05f;
        if (On)
        {
            // resplendor
            for (int i = 3; i >= 1; i--)
            {
                var st = g.Save();
                g.TranslateTransform(_cx, _cy); g.ScaleTransform(1 + i * 0.04f, 1 + i * 0.06f); g.TranslateTransform(-_cx, -_cy);
                Oh.Text(g, "SEL", _cx, _cy, _sz, Color.FromArgb(45, 255, 140, 30));
                g.Restore(st);
            }
            Oh.Text(g, "SEL", _cx, _cy, _sz, orange);
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(_cx - dotR * 2, dotY - dotR * 2, dotR * 4, dotR * 4);
                using var pb = new PathGradientBrush(gp) { CenterColor = Color.FromArgb(120, 255, 140, 30), SurroundColors = new[] { Color.FromArgb(0, 255, 140, 30) } };
                g.FillPath(pb, gp);
            }
            using (var db = new SolidBrush(orange)) g.FillEllipse(db, _cx - dotR, dotY - dotR, dotR * 2, dotR * 2);
        }
        else
        {
            // gris difuminat: el text repetit una mica desplaçat i transparent
            foreach (var (dx, dy) in new[] { (-0.35f, 0f), (0.35f, 0f), (0f, -0.35f), (0f, 0.35f) })
                Oh.Text(g, "SEL", _cx + dx, _cy + dy, _sz, Color.FromArgb(60, 120, 126, 132));
            Oh.Text(g, "SEL", _cx, _cy, _sz, Color.FromArgb(130, 112, 118, 124));
            using (var db = new SolidBrush(Color.FromArgb(70, 76, 82))) g.FillEllipse(db, _cx - dotR, dotY - dotR, dotR * 2, dotR * 2);
            using (var pe = new Pen(Color.FromArgb(120, 20, 24, 28), 0.5f)) g.DrawEllipse(pe, _cx - dotR, dotY - dotR, dotR * 2, dotR * 2);
        }
    }
}
