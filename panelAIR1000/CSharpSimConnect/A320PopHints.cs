// (Pere 2026-12-13) Instruccions de pop-out dins dels forats buits. Mentre falta la finestra d'una pantalla, l'app tapa el seu
// forat i hi escriu quina pantalla cal treure i com (número fix per pantalla; la que toca, en verd; les altres, en gris). Quan
// la finestra hi és, el forat es torna a obrir. Substitueix el missatge "Pop out the A320 displays": així es veu també si un
// clic ha fallat, encara que les pantalles siguin negres (cold & dark). Qui decideix què falta: Form1.PopHints.cs.
using System.Drawing;
using System.Drawing.Drawing2D;

namespace panelAIR1000;

/// <summary>Text d'un forat buit. Icon: al final de la segona línia hi va la icona de pop-out d'X-Plane.</summary>
/// Detected: la finestra ja s'ha trobat i s'espera que es col·loqui (Pere 2026-12-26): sense número ni nom, i el missatge
/// a dalt, on hi havia el nom, perquè es vegi d'un cop d'ull que ja l'ha detectada.
internal sealed record PopHint(int Num, string Name, string Line1, string Line2, bool Active, bool Icon = false, bool Detected = false)
{
    static readonly StringFormat s_sf = new(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };

    public void Draw(Graphics g, RectangleF r)
    {
        var st = g.Save();
        g.SetClip(r, CombineMode.Intersect);
        using (var b = new SolidBrush(Color.FromArgb(6, 8, 11))) g.FillRectangle(b, r);
        Color cA = Active ? Color.FromArgb(0, 230, 118) : Color.FromArgb(104, 114, 127);
        Color cT = Active ? Color.White : Color.FromArgb(138, 148, 161);
        Color cS = Active ? Color.FromArgb(205, 214, 224) : Color.FromArgb(112, 122, 135);
        bool small = r.Width < 130;                         // (forat de l'STBY)
        float u = r.Width * (small ? 1.25f : 1f), cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2 + u * 0.075f;
        // lletra de mida px (es redueix si no hi cap); amb icona, el text i la icona van centrats junts
        void T(string s, float px, Color col, float y, bool bold, bool icon = false)
        {
            var f = new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            float w = g.MeasureString(s, f, PointF.Empty, s_sf).Width, iw = icon ? px * 1.75f : 0, max = r.Width * 0.94f;
            if (w + iw > max)
            {
                float k = max / (w + iw); f.Dispose(); px *= k; w *= k; iw *= k;
                f = new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            }
            using (var b = new SolidBrush(col)) g.DrawString(s, f, b, cx - iw / 2, y, s_sf);
            f.Dispose();
            if (!icon) return;
            // icona de pop-out d'X-Plane: dos quadrats encavalcats
            float q = px * 0.72f, d = px * 0.26f, x = cx + (w - iw) / 2 + px * 0.65f, y0 = y - (q + d) / 2;
            using var pe = new Pen(col, px * 0.10f);
            g.DrawRectangle(pe, x + d, y0, q, q);
            using (var bg = new SolidBrush(Color.FromArgb(6, 8, 11))) g.FillRectangle(bg, x, y0 + d, q, q);
            g.DrawRectangle(pe, x, y0 + d, q, q);
        }
        if (Detected)
        {
            T(Line1, u * 0.070f, cA, cy - u * 0.06f, true);
            T(Line2, u * 0.050f, cS, cy + u * 0.03f, false);
        }
        else
        {
            float dc = u * 0.17f, yc = cy - u * 0.235f;
            using (var pe = new Pen(cA, u * 0.010f)) g.DrawEllipse(pe, cx - dc / 2, yc - dc / 2, dc, dc);
            T(Num.ToString(), u * 0.095f, cA, yc, true);
            T(Name, u * (Name.Length > 6 ? 0.095f : 0.12f), cT, cy - u * 0.06f, true);
            T(Line1, u * 0.050f, Active ? cA : cS, cy + u * 0.055f, true);
            T(Line2, u * 0.050f, cS, cy + u * 0.135f, false, Icon);
        }
        if (Active)
            using (var pe = new Pen(Color.FromArgb(150, cA), u * 0.006f))
                g.DrawRectangle(pe, r.X + u * 0.02f, r.Y + u * 0.02f, r.Width - u * 0.04f, r.Height - u * 0.04f);
        g.Restore(st);
    }
}

/// <summary>El text d'un forat del panell principal (només es dibuixa quan n'hi ha; no es toca).</summary>
internal sealed class OhPopHint : OhElement
{
    public PopHint? Hint;
    public OhPopHint(string id, RectangleF glass) { Id = id; Bounds = glass; }
    public override bool HitTest(PointF p) => false;
    public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
    public override RectangleF DirtyBounds => Bounds;
    public override void Draw(Graphics g) => Hint?.Draw(g, Bounds);
}

public sealed partial class A320OverheadControl
{
    readonly OhPopHint?[] _popHint = new OhPopHint?[5];   // un per vidre (_screenGlass)
    void AddPopHints()
    {
        for (int i = 0; i < _popHint.Length && i < _screenGlass.Count; i++) _popHint[i] = Add(new OhPopHint("MIP_POPHINT_" + i, _screenGlass[i]));
    }
    /// <summary>Aquest forat està tapat amb la instrucció de pop-out.</summary>
    bool PopHinted(int glass) => glass < _popHint.Length && _popHint[glass]?.Hint != null;

    /// <summary>
    /// Instruccions de pop-out: 0-4 els vidres del panell principal (PFD, MFD, ECAM superior, ECAM inferior, STBY), 5 i 6 les
    /// pantalles de la MCDU esquerra i dreta (pedestal i mòdul MCDU). null = cap. Es crida cada segon: només dibuixa el que
    /// canvia, i així també hi arriben el pedestal i el mòdul MCDU acabats d'obrir.
    /// </summary>
    internal void SetPopHints(PopHint?[]? hints)
    {
        if (_isOverlay) return;
        bool holes = false;
        for (int i = 0; i < _popHint.Length; i++)
        {
            if (_popHint[i] is not OhPopHint e) continue;
            var h = hints?[i];
            if (e.Hint == h) continue;
            if ((e.Hint == null) != (h == null)) holes = true;
            e.Hint = h;
            Redraw(e.DirtyBounds);
        }
        for (int unit = 1; unit <= 2; unit++)
        {
            var h = hints?[4 + unit];
            ApplyMcduHint(unit, h);
            _ped?.ApplyMcduHint(unit, h);
            if (unit == 1) _mcduMod?.ApplyMcduHint(unit, h);
        }
        if (holes) HolesChanged?.Invoke();
    }
    void ApplyMcduHint(int unit, PopHint? h)
    {
        if (!_byId.TryGetValue("PED_MCDU" + unit + "_SCREEN", out var e) || e is not OhMcduText t || t.Hint == h) return;
        t.Hint = h;
        Redraw(t.DirtyBounds);
    }
}
