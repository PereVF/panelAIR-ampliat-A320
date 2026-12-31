using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace panelAIR1000
{
    // ═════════════════════════════════════════════════════════════════════════════════════════
    //  OVERHEAD A320 — dibuixat 100% vectorial (sense cap PNG).
    //
    //  Coordenades lògiques: 1250 x 1275 (proporció de la imatge de referència). Tot s'escala a
    //  l'amplada real del control. Estratègia per no gastar recursos:
    //   • Tot el panell es pinta UN cop en un Bitmap (mida = amplada pantalla x alçada escalada).
    //   • En tocar un element només es repinta el seu rectangle (base + serigrafia + elements que
    //     hi intersequen, filtrats per bounds) i s'invalida només aquella zona de la pantalla.
    //   • El desplaçament amunt/avall només copia píxels del Bitmap (sense escalat ni vectors).
    //   • El Timer d'animació només corre mentre hi ha alguna cosa animant-se; després s'atura.
    //   • En amagar el control (sortir del mode A320) s'allibera el Bitmap.
    // ═════════════════════════════════════════════════════════════════════════════════════════

    internal static class Oh
    {
        // To gris blavós mat (més proper a la fotografia de referència)
        // To de la planxa: barreja entre la paleta grisa (0) i la blava (1)
        public static float Tint = 0.30f;   // valor triat per en Pere (2026-11-20)
        public static Color T(int r0, int g0, int b0, int r1, int g1, int b1) => Color.FromArgb(
            Math.Clamp((int)Math.Round(r0 + (r1 - r0) * Tint), 0, 255),
            Math.Clamp((int)Math.Round(g0 + (g1 - g0) * Tint), 0, 255),
            Math.Clamp((int)Math.Round(b0 + (b1 - b0) * Tint), 0, 255));
        public static Color Frame   => T(46, 55, 64, 42, 58, 74);
        public static Color PlateA  => T(102, 115, 129, 104, 134, 158);
        public static Color PlateB  => T(86, 99, 113, 86, 115, 139);
        public static Color PlateHi => T(144, 156, 168, 150, 176, 196);
        public static Color PlateLo => T(36, 44, 52, 32, 46, 60);

        /// <summary>
        /// Fixació Dzus (quart de volta) del perímetre de cada panell: forat enfonsat a la planxa, anell
        /// metàl·lic, cúpula amb reflex i ranura ampla de tornavís pla.
        /// </summary>
        public static void Dzus(Graphics g, float cx, float cy, float r, float angleDeg)
        {
            var outer = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            // el forat a la planxa: vora fosca a dalt-esquerra, llum a baix-dreta
            var recess = RectangleF.Inflate(outer, 1.2f, 1.2f);
            using (var rb = new LinearGradientBrush(recess, Color.FromArgb(22, 26, 30), Color.FromArgb(150, 162, 174), 50f)) g.FillEllipse(rb, recess);
            // anell
            using (var lg = new LinearGradientBrush(outer, Color.FromArgb(70, 76, 82), Color.FromArgb(150, 156, 162), 50f)) g.FillEllipse(lg, outer);
            // cúpula
            var dome = RectangleF.Inflate(outer, -r * 0.16f, -r * 0.16f);
            SoftShadowEllipse(g, dome, 0.5f, 0.8f, 0.9f, 110);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(dome);
                using var pg = new PathGradientBrush(path)
                {
                    CenterColor = Color.FromArgb(214, 218, 222),
                    SurroundColors = new[] { Color.FromArgb(78, 84, 90) },
                    CenterPoint = new PointF(dome.X + dome.Width * 0.36f, dome.Y + dome.Height * 0.32f)
                };
                g.FillPath(pg, path);
            }
            using (var pe = new Pen(Color.FromArgb(40, 44, 48), 0.6f)) g.DrawEllipse(pe, dome);
            // ranura
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angleDeg);
            using (var sb = new SolidBrush(Color.FromArgb(24, 26, 30))) g.FillRectangle(sb, -r * 0.74f, -r * 0.15f, r * 1.48f, r * 0.3f);
            using (var hp = new Pen(Color.FromArgb(150, 255, 255, 255), 0.45f)) g.DrawLine(hp, -r * 0.7f, r * 0.19f, r * 0.7f, r * 0.19f);
            using (var dp = new Pen(Color.FromArgb(120, 0, 0, 0), 0.45f)) g.DrawLine(dp, -r * 0.7f, -r * 0.19f, r * 0.7f, -r * 0.19f);
            g.Restore(st);
        }

        /// <summary>
        /// Vis DZUS (maqueta "Visos DZUS", v3): anell gruixut en relleu (llum a dalt-esquerra), cara plana enfonsada
        /// una mica més fosca i una sola ranura recta vertical amb un fil de llum. Va dins una osca de la planxa.
        /// </summary>
        public static void DzusRing(Graphics g, float cx, float cy, float r)
        {
            var outer = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            SoftShadowEllipse(g, outer, r * 0.1f, r * 0.14f, r * 0.35f, 150);
            using (var lg = new LinearGradientBrush(outer, Color.Black, Color.Black, 45f))
            {
                lg.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(0x8b, 0x98, 0xa5), Color.FromArgb(0x66, 0x72, 0x7e), Color.FromArgb(0x46, 0x50, 0x5a) },
                    Positions = new[] { 0f, 0.5f, 1f }
                };
                g.FillEllipse(lg, outer);
            }
            using (var pe = new Pen(Color.FromArgb(217, 15, 20, 25), Math.Max(0.6f, r * 0.05f))) g.DrawEllipse(pe, outer);
            float ri = r * 0.70f;
            var face = new RectangleF(cx - ri, cy - ri, ri * 2, ri * 2);
            using (var fb = new LinearGradientBrush(face, Color.FromArgb(0x4c, 0x56, 0x61), Color.FromArgb(0x5b, 0x66, 0x71), 45f)) g.FillEllipse(fb, face);
            // graó anell→cara: fosc a dalt-esquerra, llum a baix-dreta
            using (var eb = new LinearGradientBrush(RectangleF.Inflate(face, 0.5f, 0.5f), Color.Black, Color.Black, 45f))
            {
                eb.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(204, 10, 14, 18), Color.FromArgb(51, 10, 14, 18), Color.FromArgb(140, 190, 205, 220) },
                    Positions = new[] { 0f, 0.5f, 1f }
                };
                using var ep = new Pen(eb, Math.Max(0.6f, r * 0.07f));
                g.DrawEllipse(ep, face);
            }
            // ranura recta
            float L = ri * 0.86f, W = Math.Max(1f, r * 0.11f), lw = Math.Max(0.5f, r * 0.045f);
            using (var sb = new SolidBrush(Color.FromArgb(0x16, 0x1b, 0x20))) g.FillRectangle(sb, cx - W / 2f, cy - L, W, L * 2);
            using (var hp = new Pen(Color.FromArgb(140, 200, 214, 228), lw))
                g.DrawLine(hp, cx + W / 2f + lw / 2f, cy - L * 0.95f, cx + W / 2f + lw / 2f, cy + L * 0.95f);
        }

        /// <summary>Escala lògic→píxel del dibuix actual (perquè el gra de pintura sigui d'1 píxel real).</summary>
        public static float PixelScale = 1f;

        /// <summary>Mida mínima de qualsevol serigrafia (no llegendes de polsadors): 25 px a 4K al 100% (25 / 3,072).</summary>
        public const float MinSilk = 8.15f;
        static TextureBrush? _grainFine, _grainCoarse;

        /// <summary>Soroll procedural (sense PNG): píxels clars/foscos aleatoris de baixa opacitat, llavor fixa.</summary>
        static Bitmap MakeNoise(int size, int seed, int amp)
        {
            var rnd = new Random(seed);
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    double v = rnd.NextDouble() * 2 - 1;
                    bmp.SetPixel(x, y, v >= 0
                        ? Color.FromArgb((int)(v * amp), 255, 255, 255)
                        : Color.FromArgb((int)(-v * amp * 1.3), 0, 0, 0));
                }
            return bmp;
        }

        /// <summary>Gra de pintura mat + taques suaus (desgast) dins el camí donat.</summary>
        public static void Grain(Graphics g, GraphicsPath area)
        {
            if (_grainFine == null || _grainCoarse == null) RebuildGrain();
            if (Texture < 0.98f)
            {
                _grainCoarse!.ResetTransform(); _grainCoarse.ScaleTransform(7f / PixelScale, 7f / PixelScale);
                g.FillPath(_grainCoarse, area);
            }
            _grainFine!.ResetTransform(); _grainFine.ScaleTransform(1f / PixelScale, 1f / PixelScale);
            g.FillPath(_grainFine, area);
        }

        /// <summary>
        /// Homogeneïtat de la textura de la planxa (provisional): 0 = granelluda (taques grosses + gra),
        /// 1 = molt fina (sense taques i gra gairebé imperceptible).
        /// </summary>
        public static float Texture = 0.75f;   // valor triat per en Pere (2026-11-20)

        /// <summary>Regenera els patrons de soroll segons Texture (cridar només des del fil de la UI).</summary>
        public static void RebuildGrain()
        {
            _grainFine?.Dispose(); _grainCoarse?.Dispose();
            float t = Math.Clamp(Texture, 0f, 1f);
            _grainFine = new TextureBrush(MakeNoise(128, 7, Math.Max(1, (int)Math.Round(20 * (1 - 0.75f * t)))), WrapMode.Tile);
            _grainCoarse = new TextureBrush(MakeNoise(64, 11, Math.Max(1, (int)Math.Round(16 * (1 - t)))), WrapMode.Tile);
        }

        /// <summary>Ombra difusa: el camí repetit amb traços cada cop més estrets i opacs (vora esvaïda).</summary>
        public static void SoftShadow(Graphics g, GraphicsPath path, float dx, float dy, float blur, int alpha)
        {
            var st = g.Save();
            g.TranslateTransform(dx, dy);
            const int n = 6;
            for (int i = n; i >= 1; i--)
            {
                using var p = new Pen(Color.FromArgb(Math.Max(1, alpha / n), 0, 0, 0), blur * 2f * i / n) { LineJoin = LineJoin.Round };
                g.DrawPath(p, path);
            }
            using (var b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0))) g.FillPath(b, path);
            g.Restore(st);
        }

        public static void SoftShadowEllipse(Graphics g, RectangleF r, float dx, float dy, float blur, int alpha)
        {
            using var p = new GraphicsPath();
            p.AddEllipse(r);
            SoftShadow(g, p, dx, dy, blur, alpha);
        }

        /// <summary>Esfera/pom amb reflex especular (llum des de dalt a l'esquerra).</summary>
        public static void Specular(Graphics g, RectangleF r, Color baseLight, Color baseDark)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(r);
            using (var pg = new PathGradientBrush(path)
            {
                CenterColor = baseLight,
                SurroundColors = new[] { baseDark },
                CenterPoint = new PointF(r.X + r.Width * 0.38f, r.Y + r.Height * 0.32f)
            }) g.FillPath(pg, path);
            using (var hb = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                g.FillEllipse(hb, r.X + r.Width * 0.26f, r.Y + r.Height * 0.18f, r.Width * 0.24f, r.Height * 0.2f);
            using var pe = new Pen(Color.FromArgb(150, 20, 18, 16), 0.6f);
            g.DrawEllipse(pe, r);
        }
        public static readonly Color Silk    = Color.FromArgb(244, 243, 236);
        public static readonly Color SilkGreen = Color.FromArgb(118, 226, 146);
        public static readonly Color Amber   = Color.FromArgb(255, 158, 28);
        public static readonly Color White   = Color.FromArgb(255, 255, 255);
        public static readonly Color Blue    = Color.FromArgb(70, 196, 255);
        public static readonly Color Green   = Color.FromArgb(60, 240, 120);
        public static readonly Color Red     = Color.FromArgb(255, 48, 28);
        public static readonly Color Unlit   = Color.FromArgb(74, 78, 83);
        public static readonly Color SegAmber = Color.FromArgb(255, 150, 20);
        public static readonly Color GuardRed  = Color.FromArgb(226, 62, 40);
        public static readonly Color GuardGray = Color.FromArgb(150, 156, 162);

        static readonly Dictionary<int, Font> _fonts = new();
        public static Font F(float size, bool bold = true)
        {
            int key = (int)(size * 10) * 2 + (bold ? 1 : 0);
            if (!_fonts.TryGetValue(key, out var f))
            {
                f = new Font("Arial", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                _fonts[key] = f;
            }
            return f;
        }

        public static readonly StringFormat Center = new()
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
        };

        /// <summary>Compressió horitzontal de tota la tipografia (imita la lletra estreta d'Airbus).</summary>
        public const float Condense = 0.84f;

        public static void Text(Graphics g, string s, float cx, float cy, float size, Color c, bool bold = true)
        {
            using var b = new SolidBrush(c);
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(Condense, 1f);
            // gruix de pintura: ombra mínima avall-dreta sota la lletra
            using (var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                g.DrawString(s, F(size, bold), sh, 0.35f, 0.45f, Center);
            g.DrawString(s, F(size, bold), b, 0, 0, Center);
            g.Restore(st);
        }

        public static float TextW(string s, float size) => s.Length * size * 0.62f * Condense;

        public static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Shade(Color c, float f) =>
            Color.FromArgb(c.A, Math.Clamp((int)(c.R * f), 0, 255), Math.Clamp((int)(c.G * f), 0, 255), Math.Clamp((int)(c.B * f), 0, 255));

        public static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.2f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Screw(Graphics g, float cx, float cy, float r, float angleDeg)
        {
            var rect = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
            SoftShadowEllipse(g, rect, 0.7f, 1.1f, 1.6f, 110);
            using (var lg = new LinearGradientBrush(rect, Color.FromArgb(238, 242, 246), Color.FromArgb(112, 120, 128), 45f))
                g.FillEllipse(lg, rect);
            using (var p = new Pen(Color.FromArgb(70, 78, 86), 0.7f)) g.DrawEllipse(p, rect);
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angleDeg);
            using (var b = new SolidBrush(Color.FromArgb(52, 58, 64)))
                g.FillRectangle(b, -r * 0.9f, -r * 0.17f, r * 1.8f, r * 0.34f);
            using (var p = new Pen(Color.FromArgb(170, 255, 255, 255), 0.45f))
                g.DrawLine(p, -r * 0.86f, r * 0.21f, r * 0.86f, r * 0.21f);
            g.Restore(st);
        }

        /// <summary>
        /// Botó/tecla del panell principal (model validat a la pàgina de botons): marc exterior tirant a negre amb fil
        /// de llum, cara fosca enfonsada (ombra a dalt, fil clar a baix). Retorna el rectangle de la cara.
        /// </summary>
        public static RectangleF MipFrame(Graphics g, RectangleF r)
        {
            const float U = 0.625f;
            float r0 = Math.Min(3.5f * U, r.Height * 0.2f);
            using (var sp = RoundRect(r, r0)) SoftShadow(g, sp, 1.2f * U, 2.2f * U, 2.2f * U, 140);
            using (var bp = RoundRect(r, r0))
            using (var bb = new LinearGradientBrush(RectangleF.Inflate(r, 0, 0.5f), Color.FromArgb(61, 65, 71), Color.FromArgb(20, 22, 25), 90f)) g.FillPath(bb, bp);
            using (var ip = RoundRect(RectangleF.Inflate(r, -0.25f, -0.25f), r0 * 0.9f))
            using (var pe = new Pen(Color.FromArgb(115, 150, 160, 170), 0.4f)) g.DrawPath(pe, ip);
            float rim = Math.Min(2.4f * U, Math.Min(r.Width, r.Height) * 0.14f);
            var f = RectangleF.Inflate(r, -rim, -rim);
            float r1 = Math.Min(2.2f * U, f.Height * 0.2f);
            using (var fp = RoundRect(f, r1))
            {
                using (var fb = new LinearGradientBrush(RectangleF.Inflate(f, 0, 0.5f), Color.FromArgb(62, 66, 72), Color.FromArgb(34, 37, 41), 90f)) g.FillPath(fb, fp);
                var st = g.Save();
                g.SetClip(fp, CombineMode.Intersect);
                float sh = Math.Min(3f * U, f.Height * 0.2f);
                using (var tb = new LinearGradientBrush(new RectangleF(f.X, f.Y - 0.1f, f.Width, sh + 0.2f), Color.FromArgb(153, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                    g.FillRectangle(tb, f.X, f.Y, f.Width, sh);
                g.Restore(st);
            }
            return f;
        }

        /// <summary>Arrodoneix el vèrtex i d'una polilínia amb un arc de radi r (mostrejat amb 32 punts).</summary>
        public static PointF[] RoundAt(PointF[] pts, int i, float r)
        {
            if (r <= 0.3f || i <= 0 || i >= pts.Length - 1) return pts;
            var p = pts[i]; var a = pts[i - 1]; var b = pts[i + 1];
            float ux = a.X - p.X, uy = a.Y - p.Y, vx = b.X - p.X, vy = b.Y - p.Y;
            float lu = MathF.Sqrt(ux * ux + uy * uy), lv = MathF.Sqrt(vx * vx + vy * vy);
            ux /= lu; uy /= lu; vx /= lv; vy /= lv;
            float theta = MathF.Acos(Math.Clamp(ux * vx + uy * vy, -1f, 1f));
            float d = Math.Min(r / MathF.Tan(theta / 2), Math.Min(lu, lv) * 0.9f);
            float rr = d * MathF.Tan(theta / 2);
            var A = new PointF(p.X + ux * d, p.Y + uy * d); var B = new PointF(p.X + vx * d, p.Y + vy * d);
            float bx = ux + vx, by = uy + vy, lb = MathF.Sqrt(bx * bx + by * by); bx /= lb; by /= lb;
            float cd = rr / MathF.Sin(theta / 2);
            var C = new PointF(p.X + bx * cd, p.Y + by * cd);
            double a0 = Math.Atan2(A.Y - C.Y, A.X - C.X), a1 = Math.Atan2(B.Y - C.Y, B.X - C.X), da = a1 - a0;
            while (da > Math.PI) da -= 2 * Math.PI; while (da < -Math.PI) da += 2 * Math.PI;
            var arc = new List<PointF>();
            for (int k = 0; k <= 32; k++) { double t = a0 + da * k / 32; arc.Add(new PointF(C.X + (float)Math.Cos(t) * rr, C.Y + (float)Math.Sin(t) * rr)); }
            return pts.Take(i).Concat(arc).Concat(pts.Skip(i + 1)).ToArray();
        }

        /// <summary>Arrodoneix totes les cantonades d'un polígon tancat amb radi r.</summary>
        public static PointF[] RoundAll(PointF[] pts, float r)
        {
            if (r <= 0.3f) return pts;
            var o = new List<PointF>();
            for (int i = 0; i < pts.Length; i++)
            {
                var tri = RoundAt(new[] { pts[(i + pts.Length - 1) % pts.Length], pts[i], pts[(i + 1) % pts.Length] }, 1, r);
                o.AddRange(tri.Skip(1).Take(tri.Length - 2));
            }
            return o.ToArray();
        }

        public static bool Boxed(string s) => s is "OFF" or "ON" or "MAN" or "ALTN" or "OVRD" or "ALIGN";

        public static Color LegendColor(string s) => s switch
        {
            "FAULT" or "SMOKE" or "DISCH" or "CALL" => Amber,
            "AVAIL" or "OPEN" => Green,
            "ON" => Blue,
            "EVAC" => Red,
            _ => White
        };

        /// <summary>Llegenda d'un polsador (meitat superior o inferior). level 0 = apagada, 1 = plena.</summary>
        public static void Legend(Graphics g, RectangleF area, string text, Color lit, float level, bool boxed, bool glow = true)
        {
            if (string.IsNullOrEmpty(text)) return;
            float cx = area.X + area.Width / 2f, cy = area.Y + area.Height / 2f;
            if (text == "••")
            {
                using var db = new SolidBrush(Lerp(Color.FromArgb(96, 100, 104), lit, level));
                float dr = Math.Max(1.2f, area.Height * 0.11f);
                g.FillEllipse(db, cx - 5.5f - dr, cy - dr, dr * 2, dr * 2);
                g.FillEllipse(db, cx + 5.5f - dr, cy - dr, dr * 2, dr * 2);
                return;
            }
            float size = Math.Min(area.Height * 0.55f, (area.Width - 5f) / (text.Length * 0.66f + 0.2f));
            size = Math.Min(size, 8.6f);
            if (glow && level > 0.02f)
            {
                using var gb = new SolidBrush(Color.FromArgb((int)(48 * level), lit));
                g.FillRectangle(gb, RectangleF.Inflate(area, -1.5f, -1.2f));
            }
            var c = Lerp(Unlit, lit, level);
            Text(g, text, cx, cy + 0.3f, size, c);
            if (boxed)
            {
                float w = TextW(text, size) + 4f, h = size * 1.3f;
                using var p = new Pen(c, Math.Max(0.8f, size * 0.11f));
                g.DrawRectangle(p, cx - w / 2f, cy - h / 2f + 0.3f, w, h);
            }
        }
    }

    // ═══════════════════════ BASE: planxa, serigrafia (no interactiva) ═══════════════════════

    internal abstract class OhSilk
    {
        public RectangleF Bounds;
        public abstract void Draw(Graphics g);
    }

    internal sealed class OhPanel : OhSilk
    {
        readonly PointF[]? _poly;
        readonly RectangleF _rect;
        readonly PointF[] _screws;

        public OhPanel(RectangleF r)
        {
            _rect = r; Bounds = RectangleF.Inflate(r, 3, 3);
            // Dzus a les vores laterals, una mica per sota/sobre de les cantonades (com a l'avió real)
            const float ix = 8f, iy = 20f;
            _screws = new[] { new PointF(r.X + ix, r.Y + iy), new PointF(r.Right - ix, r.Y + iy),
                              new PointF(r.X + ix, r.Bottom - iy), new PointF(r.Right - ix, r.Bottom - iy) };
        }

        /// <summary>
        /// Panell amb visos DZUS dins osques en U a les vores laterals (maqueta "Visos DZUS" v3). L'osca envolta el vis
        /// amb una mitja lluna de radi DzR i s'uneix a la vora amb un arrodoniment de radi DzR/2.
        /// </summary>
        /// <param name="shortH">per sota d'aquesta alçada, un sol vis a cada costat (a mitja alçada)</param>
        /// <param name="dzScale">mida dels visos DZUS (1 = normal; 1.5 = un 50% més grans)</param>
        public OhPanel(RectangleF r, bool dzusNotch, float shortH = 50f, float dzScale = 1f, float corner = 5f) : this(r)
        {
            if (!dzusNotch) return;
            _dzus = true; _dzS = dzScale; _corner = corner;
            // panell baix (no hi caben dues osques per costat): un sol vis a cada costat, a mitja alçada
            _screws = r.Height < shortH
                ? new[] { new PointF(r.X + DzIn, r.Y + r.Height / 2f), new PointF(r.Right - DzIn, r.Y + r.Height / 2f) }
                : new[] { new PointF(r.X + DzIn, r.Y + 20f), new PointF(r.Right - DzIn, r.Y + 20f),
                          new PointF(r.X + DzIn, r.Bottom - 20f), new PointF(r.Right - DzIn, r.Bottom - 20f) };
        }
        /// <summary>Panell amb visos DZUS només a les alçades indicades de la vora esquerra i de la dreta (pot no tenir-ne cap).</summary>
        /// <param name="leftX">alçades (vora esquerra) dels cargols d'estrella grans, a la mateixa osca que un DZUS</param>
        /// <param name="rightX">ídem a la vora dreta</param>
        public OhPanel(RectangleF r, float[] leftY, float[] rightY, float dzScale, float corner, float[]? leftX = null, float[]? rightX = null) : this(r)
        {
            _dzus = true; _dzS = dzScale; _corner = corner;
            leftX ??= Array.Empty<float>(); rightX ??= Array.Empty<float>();
            _screws = leftY.Select(y => new PointF(r.X + DzIn, y))
                .Concat(rightY.Select(y => new PointF(r.Right - DzIn, y)))
                .Concat(leftX.Select(y => new PointF(r.X + DzIn, y)))
                .Concat(rightX.Select(y => new PointF(r.Right - DzIn, y))).ToArray();
            _firstCross = leftY.Length + rightY.Length;
        }
        /// <summary>Els visos a partir d'aquest índex són d'estrella (no DZUS).</summary>
        int _firstCross = int.MaxValue;
        bool _dzus;
        float _dzS = 1f, _corner = 5f;   // _corner: radi de les cantonades del panell
        float DzScrewR => 5.6f * _dzS;
        float DzR => DzScrewR * 1.28f;
        const float DzFillet = 5.6f * 1.28f / 2f;   // arrodoniment osca-vora: fix, no creix amb dzScale
        float DzIn => DzScrewR - 1.5f;   // 1,5 = gruix del filet de llum/ombra de la vora: la cara exterior del vis queda en línia amb la vora del panell

        /// <summary>Contorn: rectangle de cantonades arrodonides amb les osques (sentit horari).</summary>
        GraphicsPath MakeNotchedPath()
        {
            var r = _rect; float rad = _corner, d = rad * 2, f = DzFillet;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            // vora dreta, baixant
            foreach (var s in _screws.Where(s => s.X > r.X + r.Width / 2).OrderBy(s => s.Y))
            {
                float x1 = r.Right, cy = s.Y;
                p.AddArc(x1 - 2 * f, cy - DzR - 2 * f, 2 * f, 2 * f, 0, 90);
                p.AddArc(s.X - DzR, cy - DzR, 2 * DzR, 2 * DzR, 270, -180);
                p.AddArc(x1 - 2 * f, cy + DzR, 2 * f, 2 * f, 270, 90);
            }
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            // vora esquerra, pujant
            foreach (var s in _screws.Where(s => s.X <= r.X + r.Width / 2).OrderByDescending(s => s.Y))
            {
                float x0 = r.X, cy = s.Y;
                p.AddArc(x0, cy + DzR, 2 * f, 2 * f, 180, 90);
                p.AddArc(s.X - DzR, cy - DzR, 2 * DzR, 2 * DzR, 90, -180);
                p.AddArc(x0, cy - DzR - 2 * f, 2 * f, 2 * f, 90, 90);
            }
            p.CloseFigure();
            return p;
        }

        /// <summary>Panell poligonal (sense arrodonir) amb visos DZUS en osques a les vores verticals.</summary>
        public OhPanel(PointF[] poly, PointF[] screws, bool dzusNotch, float dzScale = 1f, float corner = 0f) : this(Oh.RoundAll(poly, corner), screws) { _dzus = dzusNotch; _dzS = dzScale; }

        /// <summary>Contorn d'un polígon amb osques a les vores verticals (arcs mostrejats, sentit horari).</summary>
        GraphicsPath MakeNotchedPoly()
        {
            var poly = _poly!; float f = DzFillet;
            var pts = new List<PointF>();
            void Arc(float cx, float cy, float rad, float a0, float a1)
            {
                int n = Math.Max(8, (int)(Math.Abs(a1 - a0) / 6f));
                for (int i = 0; i <= n; i++)
                {
                    double t = (a0 + (a1 - a0) * i / n) * Math.PI / 180.0;
                    pts.Add(new PointF(cx + rad * (float)Math.Cos(t), cy + rad * (float)Math.Sin(t)));
                }
            }
            for (int i = 0; i < poly.Length; i++)
            {
                PointF a = poly[i], b = poly[(i + 1) % poly.Length];
                pts.Add(a);
                if (Math.Abs(a.X - b.X) > 0.5f) continue;
                float lo = Math.Min(a.Y, b.Y), hi = Math.Max(a.Y, b.Y), x = a.X;
                var on = _screws.Where(s => Math.Abs(s.X - x) <= DzIn + 1f && s.Y > lo && s.Y < hi);
                if (b.Y > a.Y)   // vora dreta, baixant
                    foreach (var s in on.OrderBy(s => s.Y))
                    {
                        float cy = s.Y, cx = x - DzIn;
                        Arc(x - f, cy - DzR - f, f, 0, 90);
                        Arc(cx, cy, DzR, 270, 90);
                        Arc(x - f, cy + DzR + f, f, 270, 360);
                    }
                else             // vora esquerra, pujant
                    foreach (var s in on.OrderByDescending(s => s.Y))
                    {
                        float cy = s.Y, cx = x + DzIn;
                        Arc(x + f, cy + DzR + f, f, 180, 270);
                        Arc(cx, cy, DzR, 90, -90);
                        Arc(x + f, cy - DzR - f, f, 90, 180);
                    }
            }
            var p = new GraphicsPath(); p.AddPolygon(pts.ToArray()); return p;
        }

        public OhPanel(PointF[] poly, PointF[] screws)
        {
            _poly = poly; _screws = screws;
            float l = poly.Min(p => p.X), t = poly.Min(p => p.Y), r = poly.Max(p => p.X), b = poly.Max(p => p.Y);
            _rect = RectangleF.FromLTRB(l, t, r, b);
            Bounds = RectangleF.Inflate(_rect, 3, 3);
        }

        GraphicsPath MakePath()
        {
            if (_dzus) return _poly == null ? MakeNotchedPath() : MakeNotchedPoly();
            if (_poly == null) return Oh.RoundRect(_rect, 5f);
            var p = new GraphicsPath(); p.AddPolygon(_poly); return p;
        }

        public override void Draw(Graphics g)
        {
            using var path = MakePath();
            // relleu: ombra difosa avall-dreta, llum amunt-esquerra, i la planxa a sobre
            Oh.SoftShadow(g, path, 1.8f, 2.6f, 4f, 140);
            var st = g.Save();
            g.TranslateTransform(1.0f, 1.0f);
            using (var lo = new Pen(Oh.PlateLo, 1.4f)) g.DrawPath(lo, path);
            g.Restore(st); st = g.Save();
            g.TranslateTransform(-0.8f, -0.8f);
            using (var hi = new Pen(Oh.PlateHi, 1.4f)) g.DrawPath(hi, path);
            g.Restore(st);
            using (var fill = new LinearGradientBrush(new RectangleF(_rect.X, _rect.Y - 1, _rect.Width, _rect.Height + 2), Oh.PlateA, Oh.PlateB, 90f))
                g.FillPath(fill, path);
            Oh.Grain(g, path);
            for (int i = 0; i < _screws.Length; i++)
            {
                var s = _screws[i];
                if (_dzus && i >= _firstCross) PedScrew.Cross(g, s.X, s.Y, DzScrewR);
                else if (_dzus) Oh.DzusRing(g, s.X, s.Y, DzScrewR);
                else Oh.Dzus(g, s.X, s.Y, 5.6f, 20f + (s.X * 7.3f + s.Y * 3.1f) % 50f);
            }
        }
    }

    /// <summary>
    /// Panell empotrat (maqueta "Panells LDG GEAR i rellotge"): la cara queda al nivell del panell principal i només
    /// l'envolta una ranura fosca amb un fil de llum. Contorn poligonal amb un radi per a cada vèrtex (0 = cantonada viva).
    /// Mateixos colors, gra i cargols Dzus que OhPanel.
    /// </summary>
    internal sealed class OhInsetPanel : OhSilk
    {
        readonly PointF[] _pts; readonly float[] _r; readonly PointF[] _screws; readonly RectangleF _rect;
        /// <summary>Colors de la cara (null = els de la planxa); p.ex. el cos fosc de l'ISIS.</summary>
        public Color? FillTop, FillBottom;
        public OhInsetPanel(PointF[] pts, float[] radii, PointF[] screws)
        {
            _pts = pts; _r = radii; _screws = screws;
            _rect = RectangleF.FromLTRB(pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
            Bounds = RectangleF.Inflate(_rect, 3, 3);
        }

        /// <summary>Polígon tancat amb cada vèrtex arrodonit amb el seu radi (corba de Bézier; exacta per a 90°).</summary>
        GraphicsPath MakePath()
        {
            var path = new GraphicsPath();
            int n = _pts.Length;
            PointF? first = null; PointF last = default;
            for (int i = 0; i < n; i++)
            {
                var p = _pts[i]; var a = _pts[(i + n - 1) % n]; var b = _pts[(i + 1) % n];
                float r = _r[i];
                PointF A = p, B = p;
                if (r > 0.05f)
                {
                    float ux = a.X - p.X, uy = a.Y - p.Y, vx = b.X - p.X, vy = b.Y - p.Y;
                    float lu = MathF.Sqrt(ux * ux + uy * uy), lv = MathF.Sqrt(vx * vx + vy * vy);
                    ux /= lu; uy /= lu; vx /= lv; vy /= lv;
                    float theta = MathF.Acos(Math.Clamp(ux * vx + uy * vy, -1f, 1f));
                    float d = Math.Min(r / MathF.Tan(theta / 2), Math.Min(lu, lv) * 0.49f);
                    A = new PointF(p.X + ux * d, p.Y + uy * d); B = new PointF(p.X + vx * d, p.Y + vy * d);
                }
                if (first == null) first = A; else path.AddLine(last, A);
                if (A != B)
                {
                    const float c = 0.5523f;
                    path.AddBezier(A, new PointF(A.X + (p.X - A.X) * c, A.Y + (p.Y - A.Y) * c),
                                      new PointF(B.X + (p.X - B.X) * c, B.Y + (p.Y - B.Y) * c), B);
                }
                last = B;
            }
            path.AddLine(last, first!.Value);
            path.CloseFigure();
            return path;
        }

        public override void Draw(Graphics g)
        {
            using var path = MakePath();
            using (var fill = new LinearGradientBrush(new RectangleF(_rect.X, _rect.Y - 1, _rect.Width, _rect.Height + 2), FillTop ?? Oh.PlateA, FillBottom ?? Oh.PlateB, 90f))
                g.FillPath(fill, path);
            Oh.Grain(g, path);
            // ranura: fil de llum a la paret de baix-dreta i la ranura fosca a sobre
            var st = g.Save();
            g.TranslateTransform(0.55f, 0.55f);
            using (var hi = new Pen(Color.FromArgb(150, Oh.PlateHi), 0.6f) { LineJoin = LineJoin.Round }) g.DrawPath(hi, path);
            g.Restore(st);
            using (var groove = new Pen(Color.FromArgb(230, 12, 16, 20), 1.3f) { LineJoin = LineJoin.Round }) g.DrawPath(groove, path);
            foreach (var s in _screws)
                Oh.Dzus(g, s.X, s.Y, 5.6f, 20f + (s.X * 7.3f + s.Y * 3.1f) % 50f);
        }
    }

    /// <summary>
    /// Forat enfonsat a la planxa (polígon amb les cantonades aixamfranades): fons una mica més fosc, ombra interior a
    /// les parets de dalt i de l'esquerra i fil de llum a la vora de baix i de la dreta (llum de dalt a l'esquerra).
    /// </summary>
    internal sealed class OhRecess : OhSilk
    {
        readonly PointF[] _pts; readonly RectangleF _rect; readonly float _depth;
        public OhRecess(PointF[] pts, float depth)
        {
            _pts = pts; _depth = depth;
            _rect = RectangleF.FromLTRB(pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y));
            Bounds = RectangleF.Inflate(_rect, 3, 3);
        }
        public override void Draw(Graphics g)
        {
            using var path = new GraphicsPath(); path.AddPolygon(_pts);
            using (var fill = new LinearGradientBrush(new RectangleF(_rect.X, _rect.Y - 1, _rect.Width, _rect.Height + 2), Oh.Shade(Oh.PlateA, 0.86f), Oh.Shade(Oh.PlateB, 0.92f), 90f))
                g.FillPath(fill, path);
            Oh.Grain(g, path);
            var st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            // ombra interior: la paret de dalt-esquerra fa ombra cap a dins
            for (int i = 5; i >= 1; i--)
            {
                var s2 = g.Save();
                g.TranslateTransform(_depth * i / 5f, _depth * i / 5f);
                using var p = new Pen(Color.FromArgb(28, 0, 0, 0), _depth * 2.2f) { LineJoin = LineJoin.Round };
                g.DrawPath(p, path);
                g.Restore(s2);
            }
            g.Restore(st);
            // fil de llum a la paret de baix-dreta (vista des de dins) i vora fosca
            var s3 = g.Save(); g.TranslateTransform(-0.6f, -0.6f);
            using (var hi = new Pen(Color.FromArgb(140, Oh.PlateHi), 0.7f) { LineJoin = LineJoin.Round }) g.DrawPath(hi, path);
            g.Restore(s3);
            using (var ep = new Pen(Color.FromArgb(200, 14, 18, 22), 1.0f) { LineJoin = LineJoin.Round }) g.DrawPath(ep, path);
        }
    }

    /// <summary>Placa metàl·lica clara (matrícula) amb dos cargolets: lleugerament en relleu sobre la planxa.</summary>
    internal sealed class OhRegPlate : OhSilk
    {
        readonly RectangleF _r; readonly float _rad;
        public string Text = "";
        public OhRegPlate(RectangleF r, float radius) { _r = r; _rad = radius; Bounds = RectangleF.Inflate(r, 4, 4); }
        public override void Draw(Graphics g)
        {
            using var p = Oh.RoundRect(_r, _rad);
            Oh.SoftShadow(g, p, 0.5f, 0.9f, 1.2f, 90);
            using (var b = new LinearGradientBrush(_r, Color.FromArgb(168, 174, 180), Color.FromArgb(128, 134, 140), 80f)) g.FillPath(b, p);
            using (var hl = new LinearGradientBrush(_r, Color.FromArgb(50, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) g.FillPath(hl, p);
            using (var pe = new Pen(Color.FromArgb(150, 60, 66, 72), 0.6f)) g.DrawPath(pe, p);
            float sr = _r.Height * 0.07f, sy = _r.Y + _r.Height / 2;
            foreach (float sx in new[] { _r.X + _r.Width * 0.055f, _r.Right - _r.Width * 0.055f })
                using (var sb = new SolidBrush(Color.FromArgb(70, 70, 66))) g.FillEllipse(sb, sx - sr, sy - sr, sr * 2, sr * 2);
            // com la placa real: matrícula a l'esquerra | SELCAL a la dreta (el simulador no el dona: "- -")
            var ink = Color.FromArgb(40, 44, 48);
            float dx = _r.X + _r.Width * 0.55f;
            using (var dp = new Pen(Color.FromArgb(150, 60, 66, 72), 0.6f)) g.DrawLine(dp, dx, _r.Y + _r.Height * 0.18f, dx, _r.Bottom - _r.Height * 0.18f);
            if (Text.Length > 0)
            {
                float avail = dx - (_r.X + _r.Width * 0.11f);   // entre el cargol i la ratlla
                float size = Math.Min(_r.Height * 0.42f, avail / (Text.Length * 0.62f + 0.2f));
                Oh.Text(g, Text, (_r.X + _r.Width * 0.08f + dx) / 2, sy, size, ink);
            }
            float rx = (dx + _r.Right - _r.Width * 0.08f) / 2;
            Oh.Text(g, "SELCAL CODE", rx, _r.Y + _r.Height * 0.3f, Math.Max(Oh.MinSilk, _r.Height * 0.2f), ink);
            Oh.Text(g, "- -", rx, _r.Y + _r.Height * 0.66f, _r.Height * 0.32f, ink);
        }
    }

    /// <summary>
    /// Zona dels genolls sota el PFD i l'ND (dibuix de la maqueta aprovada, centrat): a dalt la taula plegable (marc fosc,
    /// barra amb dos reflexos i una frontissa a cada punta); a sota, la franja fosca amb els dos recolzapeus estriats i
    /// la caixa central. La caixa central té volum: una cara de dalt curta (com la dels recolzapeus) i la resta vertical,
    /// amb un reflex suau al doblec que es talla a les juntes de la tapa interior.
    /// Es dibuixa en les coordenades de la imatge de referència (1068 d'ample) i s'escala a l'amplada donada.
    /// </summary>
    internal sealed class OhKneeConsole : OhSilk
    {
        const float W = 1068f, H = 264f;
        readonly float _x, _y, _s;
        readonly RectangleF _band;   // franja fosca (coordenades del panell): de la vora de dalt fins a baix de tot
        public RectangleF Band => _band;
        /// <param name="bandLeft">vora esquerra de la franja fosca</param><param name="bandRight">vora dreta</param>
        /// <param name="bandBottom">vora de baix (la del panell)</param>
        public OhKneeConsole(float x, float y, float width, float bandLeft, float bandRight, float bandBottom)
        {
            _x = x; _y = y; _s = width / W;
            _band = RectangleF.FromLTRB(bandLeft, y + 64 * _s, bandRight, bandBottom);
            Bounds = RectangleF.Union(new RectangleF(x - 2, y - 2, width + 4, H * _s + 4), RectangleF.Inflate(_band, 1, 1));
        }

        static Color C(int rgb, float a = 1f) => Color.FromArgb((int)Math.Round(a * 255), (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

        /// <summary>Rectangle (arrodonit si rx > 0) amb un degradat vertical o horitzontal de diverses parades.</summary>
        static void Grad(Graphics g, RectangleF r, float rx, bool vertical, params (float p, Color c)[] stops)
        {
            var br = vertical ? new RectangleF(r.X, r.Y - 0.01f, r.Width, r.Height + 0.02f) : new RectangleF(r.X - 0.01f, r.Y, r.Width + 0.02f, r.Height);
            using var b = new LinearGradientBrush(br, Color.Black, Color.Black, vertical ? 90f : 0f)
            {
                InterpolationColors = new ColorBlend { Colors = stops.Select(s => s.c).ToArray(), Positions = stops.Select(s => s.p).ToArray() }
            };
            if (rx > 0) { using var p = Oh.RoundRect(r, rx); g.FillPath(b, p); }
            else g.FillRectangle(b, r);
        }
        static void Fill(Graphics g, RectangleF r, float rx, Color c)
        {
            using var b = new SolidBrush(c);
            if (rx > 0) { using var p = Oh.RoundRect(r, rx); g.FillPath(b, p); }
            else g.FillRectangle(b, r);
        }
        static void Line(Graphics g, Color c, float w, float x0, float y0, float x1, float y1)
        {
            using var p = new Pen(c, w);
            g.DrawLine(p, x0, y0, x1, y1);
        }

        public override void Draw(Graphics g)
        {
            // franja fosca de baix: tota l'amplada de la planxa i fins a la vora de baix del panell, d'un sol to
            Fill(g, _band, 0, C(0x161a1f));

            var st = g.Save();
            g.TranslateTransform(_x, _y);
            g.ScaleTransform(_s, _s);

            // taula plegable: marc fosc, barra amb dos reflexos, frontisses a les puntes
            Grad(g, new RectangleF(130, 10, 808, 56), 0, true, (0, C(0x2a3139)), (1, C(0x14181c)));
            Line(g, C(0x4a545e), 1.6f, 130, 10.8f, 938, 10.8f);
            Grad(g, new RectangleF(168, 22, 732, 30), 0, true,
                (0, C(0x5c6670)), (0.18f, C(0x3a424b)), (0.5f, C(0x2b3239)), (0.62f, C(0x6a747e)), (0.72f, C(0x3a424b)), (1, C(0x20262c)));
            Line(g, C(0xc9cdd8, 0.55f), 1.2f, 170, 24, 898, 24);
            Line(g, C(0xd7dbe4, 0.6f), 1.4f, 170, 40.5f, 898, 40.5f);
            foreach (float cx in new[] { 140f, 896f })
                Grad(g, new RectangleF(cx, 18, 32, 40), 3, false, (0, C(0x0e1114)), (0.5f, C(0x2a3139)), (1, C(0x0e1114)));
            foreach (var (dx, dy) in new[] { (146f, 27f), (146f, 46f), (915f, 27f), (915f, 46f) })
                Fill(g, new RectangleF(dx, dy, 7, 3), 1.5f, C(0xe8ebf2));

            // recolzapeus (mirall): cara estriada clara i caixa fosca amb el bisell cap a la caixa del mig
            var ribs = new (float, Color)[]
            {
                (0, C(0xd9dce3)), (0.08f, C(0x9da2ae)), (0.16f, C(0xd2d5dc)), (0.24f, C(0x9da2ae)), (0.32f, C(0xcfd2d9)),
                (0.40f, C(0x999eaa)), (0.48f, C(0xcdd0d8)), (0.56f, C(0x979ca8)), (0.64f, C(0xcacdd5)), (0.72f, C(0x959aa6)),
                (0.80f, C(0xc8cbd3)), (0.90f, C(0x8d929e)), (1, C(0x6b7080)),
            };
            foreach (bool left in new[] { true, false })
            {
                float ox = left ? 0 : 772;   // el dret és el mateix desplaçat (simètric respecte del mig)
                Fill(g, new RectangleF(10 + ox, 88, 276, 112), 6, C(0x15191d));
                Grad(g, new RectangleF((left ? 15 : 791), 93, 262, 44), 2, true, ribs);
                float bx = left ? 8 : 778;
                Grad(g, new RectangleF(bx, 142, 282, 56), 8, true, (0, C(0x2c333b)), (0.55f, C(0x23292f)), (1, C(0x171b20)));
                Line(g, C(0x6f7a85, 0.7f), 1.6f, bx + 8, 150, bx + 274, 150);
                var bev = new RectangleF(left ? 262 : 778, 142, 28, 56);
                if (left) Grad(g, bev, 8, false, (0, C(0x23292f, 0f)), (1, C(0x5d6873, 0.8f)));
                else Grad(g, bev, 8, false, (0, C(0x5d6873, 0.8f)), (1, C(0x23292f, 0f)));
            }

            // caixa central: cara de dalt curta, la resta vertical; tapa interior amb les mateixes dues cares
            Grad(g, new RectangleF(366, 86, 336, 44), 0, true, (0, C(0x2e353d)), (1, C(0x3d4650)));
            Grad(g, new RectangleF(366, 130, 336, 90), 0, true, (0, C(0x2a3138)), (1, C(0x181c21)));
            Grad(g, new RectangleF(400, 92, 268, 38), 0, true, (0, C(0x333b44)), (1, C(0x434c57)));
            Grad(g, new RectangleF(400, 130, 268, 87), 0, true, (0, C(0x2e353d)), (1, C(0x1b2025)));
            // reflex del doblec: franja suau i discreta, tallada a les juntes de la tapa
            foreach (var (gx, gw) in new[] { (368f, 29f), (403f, 262f), (671f, 29f) })
                Grad(g, new RectangleF(gx, 125, gw, 10), 0, true,
                    (0, C(0xeef1f6, 0f)), (0.38f, C(0xeef1f6, 0.12f)), (0.5f, C(0xf4f6fa, 0.45f)), (0.62f, C(0xeef1f6, 0.1f)), (1, C(0xeef1f6, 0f)));
            using (var p = new Pen(C(0x56616c), 1.6f)) g.DrawRectangle(p, 400, 92, 268, 125);
            Line(g, C(0x14181c), 1f, 399, 93, 399, 216);
            Line(g, C(0x14181c), 1f, 669, 93, 669, 216);

            g.Restore(st);
        }
    }

    /// <summary>Requadre de línia fina amb les cantonades arrodonides (p.ex. la placa LIMIT SPD) i línies horitzontals opcionals.</summary>
    internal sealed class OhRoundOutline : OhSilk
    {
        readonly RectangleF _r; readonly float _rad; readonly float[] _hLines;
        public OhRoundOutline(RectangleF r, float radius, params float[] hLines) { _r = r; _rad = radius; _hLines = hLines; Bounds = RectangleF.Inflate(r, 2, 2); }
        public override void Draw(Graphics g)
        {
            using var p = Oh.RoundRect(_r, _rad);
            using var pe = new Pen(Color.FromArgb(200, Oh.Silk), 0.6f);
            g.DrawPath(pe, p);
            foreach (float y in _hLines) g.DrawLine(pe, _r.X + 1.5f, y, _r.Right - 1.5f, y);
        }
    }

    internal sealed class OhLabel : OhSilk
    {
        readonly string _t; readonly float _x, _y, _size; readonly Color _c; readonly bool _bold;
        /// <param name="allowBelowMin">true només per a serigrafia diminuta real (p.ex. la blava del dial del rellotge)</param>
        public OhLabel(string t, float x, float y, float size, Color c, bool bold, bool allowBelowMin = false)
        {
            if (!allowBelowMin) size = Math.Max(size, Oh.MinSilk);
            _t = t; _x = x; _y = y; _size = size; _c = c; _bold = bold;
            float w = Oh.TextW(t, size) + 6, h = size * 1.5f;
            Bounds = new RectangleF(x - w / 2, y - h / 2, w, h);
        }
        public override void Draw(Graphics g) => Oh.Text(g, _t, _x, _y, _size, _c, _bold);
    }

    /// <summary>Text vertical (lletres apilades), p.ex. "HYD", "FUEL", "AUTO".</summary>
    internal sealed class OhVText : OhSilk
    {
        readonly string _t; readonly float _x, _y, _size;
        public OhVText(string t, float x, float y, float size)
        {
            size = Math.Max(size, Oh.MinSilk); _t = t; _x = x; _y = y; _size = size;
            float h = t.Length * size * 1.08f;
            Bounds = new RectangleF(x - size, y - h / 2 - 2, size * 2, h + 4);
        }
        public override void Draw(Graphics g)
        {
            float step = _size * 1.08f;
            float y0 = _y - (_t.Length - 1) * step / 2f;
            for (int i = 0; i < _t.Length; i++)
                Oh.Text(g, _t[i].ToString(), _x, y0 + i * step, _size, Oh.Silk);
        }
    }

    internal sealed class OhBoxLabel : OhSilk
    {
        readonly string _t; readonly float _x, _y, _size; readonly Color _c;
        /// <summary>Fons una mica més clar dins el requadre (Fenix: sense, del color del panell).</summary>
        public bool Fill = true;
        public OhBoxLabel(string t, float x, float y, float size, Color c)
        {
            size = Math.Max(size, Oh.MinSilk); _t = t; _x = x; _y = y; _size = size; _c = c;
            float w = Oh.TextW(t, size) + 8, h = size * 1.75f;
            Bounds = new RectangleF(x - w / 2 - 2, y - h / 2 - 2, w + 4, h + 4);
        }
        public override void Draw(Graphics g)
        {
            float w = Oh.TextW(_t, _size) + 8, h = _size * 1.75f;
            if (Fill) using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillRectangle(b, _x - w / 2, _y - h / 2, w, h);
            using (var p = new Pen(_c, 0.9f)) g.DrawRectangle(p, _x - w / 2, _y - h / 2, w, h);
            Oh.Text(g, _t, _x, _y + 0.2f, _size, _c);
        }
    }

    /// <summary>Títol amb línies a banda i banda: "——— GPWS ———".</summary>
    internal sealed class OhTitle : OhSilk
    {
        readonly string _t; readonly float _cx, _y, _x0, _x1, _size;
        public OhTitle(string t, float cx, float y, float x0, float x1, float size)
        {
            size = Math.Max(size, Oh.MinSilk); _t = t; _cx = cx; _y = y; _x0 = x0; _x1 = x1; _size = size;
            Bounds = RectangleF.FromLTRB(x0 - 2, y - size, x1 + 2, y + size);
        }
        public override void Draw(Graphics g)
        {
            float hw = Oh.TextW(_t, _size) / 2f + 5f;
            using var p = new Pen(Oh.Silk, 1.1f);
            if (_cx - hw > _x0) g.DrawLine(p, _x0, _y, _cx - hw, _y);
            if (_cx + hw < _x1) g.DrawLine(p, _cx + hw, _y, _x1, _y);
            Oh.Text(g, _t, _cx, _y, _size, Oh.Silk);
        }
    }

    internal sealed class OhLine : OhSilk
    {
        readonly PointF[] _pts; readonly Color _c; readonly float _w;
        public OhLine(Color c, float w, PointF[] pts)
        {
            _pts = pts; _c = c; _w = w;
            Bounds = RectangleF.Inflate(RectangleF.FromLTRB(pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y)), w + 2, w + 2);
        }
        public override void Draw(Graphics g)
        {
            using var p = new Pen(_c, _w) { LineJoin = LineJoin.Miter };
            g.DrawLines(p, _pts);
        }
    }

    internal sealed class OhArrow : OhSilk
    {
        readonly float _x, _y, _dir, _s; readonly Color _c;
        public OhArrow(float x, float y, float dirDeg, float size, Color c)
        {
            _x = x; _y = y; _dir = dirDeg; _s = size; _c = c;
            Bounds = new RectangleF(x - size - 2, y - size - 2, size * 2 + 4, size * 2 + 4);
        }
        public override void Draw(Graphics g)
        {
            var st = g.Save();
            g.TranslateTransform(_x, _y); g.RotateTransform(_dir);
            using var b = new SolidBrush(_c);
            g.FillPolygon(b, new[] { new PointF(_s, 0), new PointF(-_s * 0.8f, -_s * 0.8f), new PointF(-_s * 0.8f, _s * 0.8f) });
            g.Restore(st);
        }
    }

    /// <summary>Finestra del QNH a l'EFIS: mode (QNH/QFE) en petit a dalt i valor en 7 segments taronja; "Std" en estàndard.</summary>
    internal sealed class OhBaroWindow : OhElement
    {
        readonly RectangleF _r;
        bool _on; int _mode = 1; string _val = "";
        public OhBaroWindow(string id, RectangleF r) { Id = id; _r = r; Bounds = RectangleF.Inflate(r, 3, 3); }
        /// <summary>Actualitza el que mostra; retorna true si ha canviat.</summary>
        public bool Set(bool powered, int mode, double value, bool inHg)
        {
            // el format es tria pel valor (no per la unitat): en canviar d'unitat, la unitat i el valor poden arribar
            // en lectures diferents i, per un instant, es dibuixaria "1016.00" (desquadrat) en lloc de 1016
            string v = !powered ? "" : mode == 3 ? "8.8.8.8." : mode == 0 ? "Std" : value < 100 ? value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : Math.Round(value).ToString("0");
            if (powered == _on && mode == _mode && v == _val) return false;
            _on = powered; _mode = mode; _val = v;
            return true;
        }
        public override bool HitTest(PointF p) => false;
        public override void Draw(Graphics g)
        {
            using (var p = Oh.RoundRect(RectangleF.Inflate(_r, 2, 2), 2)) using (var b = new SolidBrush(Color.FromArgb(46, 50, 54))) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.FromArgb(10, 12, 14))) g.FillRectangle(b, _r);
            if (!_on) return;
            // com a l'avió: QNH petit a la dreta i QFE a l'esquerra, a dalt; dígits baixos i amples, sense segments apagats
            // (mode 3: prova de llums, ANN LT a TEST: 8.8.8.8. i els dos rètols)
            if (_mode == 3) { Oh.Text(g, "QFE", _r.X + _r.Width * 0.30f, _r.Y + _r.Height * 0.2f, _r.Height * 0.24f, Color.FromArgb(240, 242, 244)); Oh.Text(g, "QNH", _r.X + _r.Width * 0.70f, _r.Y + _r.Height * 0.2f, _r.Height * 0.24f, Color.FromArgb(240, 242, 244)); }
            else if (_mode != 0) Oh.Text(g, _mode == 2 ? "QFE" : "QNH", _r.X + _r.Width * (_mode == 2 ? 0.30f : 0.70f), _r.Y + _r.Height * 0.2f, _r.Height * 0.24f, Color.FromArgb(240, 242, 244));
            var cells = new List<(char c, bool dp)>();
            foreach (char ch in _val)
            {
                if (ch == '.' && cells.Count > 0) cells[^1] = (cells[^1].c, true);
                else cells.Add((ch, false));
            }
            const int n = 4;
            if (cells.Count > n) cells.RemoveRange(0, cells.Count - n);
            var area = RectangleF.FromLTRB(_r.X + _r.Width * 0.035f, _r.Y + _r.Height * 0.40f, _r.Right - _r.Width * 0.02f, _r.Y + _r.Height * 0.90f);
            float cw = area.Width / n;
            int start = n - cells.Count;
            for (int i = 0; i < cells.Count; i++)
                OhSeg7.Digit(g, area.X + (start + i) * cw, area.Y, cw, area.Height, cells[i].c, cells[i].dp, thick: 0.22f, ghost: false, padF: 0.05f, color: Color.FromArgb(240, 242, 244));
        }
    }

    /// <summary>Estat de la pantalla del FCU (llegit del simulador).</summary>
    public sealed record FcuState(
        bool On,
        double Spd, bool SpdMach, bool SpdDashed, bool SpdManaged,
        double Hdg, bool HdgDashed, bool HdgManaged, bool TrkFpa,
        double Alt, bool AltManaged,
        double Vs, double Fpa, bool VsDashed,
        bool FbwStyle = false,
        bool Test = false);   // true = prova de llums (ANN LT a TEST): tots els segments i rètols   // true = dades del FlyByWire (MSFS): alguns formats propis (p.ex. FPA amb guions "--.-")

    /// <summary>
    /// Pantalla del FCU: dígits de 7 segments clars (amb els segments apagats lleugerament visibles) i rètols.
    /// Mode HDG-V/S o TRK-FPA canvia els rètols i el format del V/S (+12oo) o FPA (+0.8). Punt de "managed" a la dreta
    /// de SPD, HDG i ALT. Posicions preses de la pantalla del ToLiss (fraccions de l'amplada / alçada de la finestra).
    /// </summary>
    internal sealed class OhFcuDisplay : OhElement
    {
        readonly RectangleF _r;
        public FcuState? State0;
        static readonly Color Lit = Color.FromArgb(232, 234, 226);
        public OhFcuDisplay(string id, RectangleF r) { Id = id; _r = r; Bounds = RectangleF.Inflate(r, 3, 3); }
        public override bool HitTest(PointF p) => false;
        float X(float f) => _r.X + _r.Width * f;
        float Y(float f) => _r.Y + _r.Height * f;

        public override void Draw(Graphics g)
        {
            using (var p = Oh.RoundRect(RectangleF.Inflate(_r, 2, 2), 2)) using (var b = new SolidBrush(Color.FromArgb(46, 50, 54))) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.FromArgb(10, 12, 14))) g.FillRectangle(b, _r);
            var s = State0;
            if (s == null || !s.On) return;
            if (s.Test) { DrawTest(g); return; }
            float lh = _r.Height * 0.20f;              // mida dels rètols
            float ly = Y(0.24f);                       // fila dels rètols
            float dy = Y(0.40f), dh = _r.Height * 0.50f; // dígits
            float cw = _r.Width * 0.031f;              // amplada de cada dígit
            var ic = System.Globalization.CultureInfo.InvariantCulture;

            // ── rètols ──
            Oh.Text(g, s.SpdMach ? "MACH" : "SPD", X(0.040f), ly, lh, Lit);
            Oh.Text(g, s.TrkFpa ? "TRK" : "HDG", X(s.TrkFpa ? 0.268f : 0.235f), ly, lh, Lit);
            Oh.Text(g, "LAT", X(0.322f), ly, lh, Lit);   // (mesurat sobre la pantalla del ToLiss)
            // a sobre dels rètols HDG/TRK (x 1586) i V/S/FPA (x 1668) del botó que els commuta
            Oh.Text(g, s.TrkFpa ? "TRK" : "HDG", X((1586f - 1345f) / 605f), Y(0.80f), lh, Lit);
            Oh.Text(g, s.TrkFpa ? "FPA" : "V/S", X((1668f - 1345f) / 605f), Y(0.80f), lh, Lit);
            Oh.Text(g, "ALT", X(0.725f), ly, lh, Lit);
            // ┌── LVL/CH ──┐
            using (var lp = new Pen(Lit, Math.Max(0.5f, lh * 0.12f)))
            {
                float bx0 = X(0.757f), bx1 = X(0.906f), tw = _r.Width * 0.075f, cx = X(0.8315f), by = ly - lh * 0.05f;
                g.DrawLines(lp, new[] { new PointF(bx0, by + lh * 0.45f), new PointF(bx0, by), new PointF(cx - tw / 2, by) });
                g.DrawLines(lp, new[] { new PointF(cx + tw / 2, by), new PointF(bx1, by), new PointF(bx1, by + lh * 0.45f) });
            }
            Oh.Text(g, "LVL/CH", X(0.8315f), ly, lh, Lit);
            Oh.Text(g, s.TrkFpa ? "FPA" : "V/S", X(s.TrkFpa ? 0.962f : 0.950f), ly, lh, Lit);

            // ── valors ──
            string spd = s.SpdDashed ? "---" : s.SpdMach ? s.Spd.ToString("0.00", ic) : Math.Round(s.Spd).ToString("0", ic);
            Cells(g, X(0.043f), dy, cw, dh, 3, spd);   // 3 dígits (Mach: 0.78 amb el punt al primer)
            if (s.SpdManaged) Dot(g, X(0.150f), dy + dh * 0.5f, dh);
            string hdg = s.HdgDashed ? "---" : (((int)Math.Round(s.Hdg) % 360 + 360) % 360).ToString("000", ic);
            Cells(g, X(0.218f), dy, cw, dh, 3, hdg);
            if (s.HdgManaged) Dot(g, X(0.328f), dy + dh * 0.5f, dh);
            Cells(g, X(0.638f), dy, cw, dh, 5, Math.Max(0, Math.Round(s.Alt)).ToString("00000", ic));
            if (s.AltManaged) Dot(g, X(0.809f), dy + dh * 0.5f, dh);
            float vx = X(0.840f);
            if (s.VsDashed && s.TrkFpa && s.FbwStyle)
            {
                // FlyByWire en mode FPA: "--.-" (guió al lloc del signe i "-.-" al format de l'FPA)
                Sign(g, vx, dy, cw * 0.75f, dh, true);
                Cells(g, vx + cw * 0.8f, dy, cw, dh, 2, "-.-");
            }
            else if (s.VsDashed) Cells(g, vx, dy, cw, dh, 5, "-----");
            else
            {
                double v = s.TrkFpa ? s.Fpa : s.Vs;
                Sign(g, vx, dy, cw * 0.75f, dh, v < -0.0001);
                string body = s.TrkFpa ? Math.Min(9.9, Math.Abs(s.Fpa)).ToString("0.0", ic)
                                       : Math.Min(99, Math.Round(Math.Abs(s.Vs) / 100.0)).ToString("00", ic) + "oo";
                Cells(g, vx + cw * 0.8f, dy, cw, dh, s.TrkFpa ? 2 : 4, body);
            }
        }

        /// <summary>(Pere 2026-12-06) prova de llums: tots els rètols (els dos de cada parella), 8 a tots els dígits amb els punts i els punts de managed.</summary>
        void DrawTest(Graphics g)
        {
            float lh = _r.Height * 0.20f, ly = Y(0.24f), dy = Y(0.40f), dh = _r.Height * 0.50f, cw = _r.Width * 0.031f;
            Oh.Text(g, "SPD", X(0.040f), ly, lh, Lit); Oh.Text(g, "MACH", X(0.105f), ly, lh, Lit);
            Oh.Text(g, "HDG", X(0.215f), ly, lh, Lit); Oh.Text(g, "TRK", X(0.268f), ly, lh, Lit); Oh.Text(g, "LAT", X(0.322f), ly, lh, Lit);
            float mx0 = X((1586f - 1345f) / 605f), mx1 = X((1668f - 1345f) / 605f);
            Oh.Text(g, "HDG", mx0, Y(0.58f), lh, Lit); Oh.Text(g, "V/S", mx1, Y(0.58f), lh, Lit);
            Oh.Text(g, "TRK", mx0, Y(0.82f), lh, Lit); Oh.Text(g, "FPA", mx1, Y(0.82f), lh, Lit);
            Oh.Text(g, "ALT", X(0.725f), ly, lh, Lit);
            using (var lp = new Pen(Lit, Math.Max(0.5f, lh * 0.12f)))
            {
                float bx0 = X(0.757f), bx1 = X(0.906f), tw = _r.Width * 0.075f, cx = X(0.8315f), by = ly - lh * 0.05f;
                g.DrawLines(lp, new[] { new PointF(bx0, by + lh * 0.45f), new PointF(bx0, by), new PointF(cx - tw / 2, by) });
                g.DrawLines(lp, new[] { new PointF(cx + tw / 2, by), new PointF(bx1, by), new PointF(bx1, by + lh * 0.45f) });
            }
            Oh.Text(g, "LVL/CH", X(0.8315f), ly, lh, Lit);
            Oh.Text(g, "V/S", X(0.935f), ly, lh, Lit); Oh.Text(g, "FPA", X(0.975f), ly, lh, Lit);
            Cells(g, X(0.043f), dy, cw, dh, 3, "8.8.8.");
            Dot(g, X(0.150f), dy + dh * 0.5f, dh);
            Cells(g, X(0.218f), dy, cw, dh, 3, "8.8.8.");
            Dot(g, X(0.328f), dy + dh * 0.5f, dh);
            Cells(g, X(0.638f), dy, cw, dh, 5, "8.8.8.8.8.");
            Dot(g, X(0.809f), dy + dh * 0.5f, dh);
            float vx = X(0.840f);
            Sign(g, vx, dy, cw * 0.75f, dh, false);
            Cells(g, vx + cw * 0.8f, dy, cw, dh, 4, "8.8.8.8.");
        }
        static void Cells(Graphics g, float x, float y, float cw, float h, int n, string text)
        {
            var cells = new List<(char c, bool dp)>();
            foreach (char ch in text)
            {
                if (ch == '.' && cells.Count > 0) cells[^1] = (cells[^1].c, true);
                else cells.Add((ch, false));
            }
            if (cells.Count > n) cells.RemoveRange(0, cells.Count - n);
            int start = n - cells.Count;
            for (int i = 0; i < n; i++)
            {
                var c = i >= start ? cells[i - start] : (' ', false);
                OhSeg7.Digit(g, x + i * cw, y, cw, h, c.Item1, c.Item2, thick: 0.2f, ghost: true, padF: 0.08f, color: Lit);
            }
        }
        static void Dot(Graphics g, float x, float cy, float h)
        {
            float d = h * 0.32f;   // punt de managed ben visible
            using var b = new SolidBrush(Lit);
            g.FillEllipse(b, x - d / 2, cy - d / 2, d, d);
        }
        static void Sign(Graphics g, float x, float y, float w, float h, bool minus)
        {
            float t = Math.Max(0.5f, w * 0.17f), cy = y + h * 0.5f, cx = x + w * 0.5f, a = w * 0.36f;
            using var b = new SolidBrush(Lit);
            g.FillRectangle(b, cx - a, cy - t / 2, a * 2, t);
            if (!minus) g.FillRectangle(b, cx - t / 2, cy - a, t, a * 2);
        }
    }

    /// <summary>
    /// Quadrant de gas (mòdul opcional del pedestal, es mostra al panell principal amb el botó TH).
    /// Dibuix vectorial de la maqueta "Marques del quadrant A320": canals, escala 0-45, TO GA, FLX MCT, CL, A/THR, 0,
    /// REV / FULL i les dues palanques (pom cilíndric + base plana amb la mosca). Coordenades internes: 451 x 830
    /// unitats (de y = -110 a 720), escalades al rectangle de l'element.
    /// </summary>
    internal sealed class OhThrottle : OhElement, IOhDraggable, IOhModule, IOhCloseCorner
    {
        /// <summary>(TH del panell principal) cantonada de dalt a la dreta de la caixa (Housing, com a FxDraw): creu de tancar.</summary>
        public PointF CloseCorner { get { float sc = Bounds.Height / 830f; return new(Bounds.X + (Bounds.Width - 451 * sc) / 2f + 446 * sc, Bounds.Y + 110 * sc + 10 * sc); } }
        public bool Shown;
        // (panell principal, Compact) es pot moure i redimensionar amb F12 com els mòduls FLAP i SPEED BRAKE
        public bool Calib;
        float _aspect;
        public RectangleF Box
        {
            get => Bounds;
            set { if (_aspect <= 0) _aspect = Bounds.Width / Math.Max(1e-3f, Bounds.Height); float h = value.Height > 0 ? value.Height : value.Width / _aspect; Bounds = new RectangleF(value.X, value.Y, h * _aspect, h); }
        }
        public bool IsShown => Shown && Compact;
        /// <summary>(TH del panell principal) la caixa, sense el tros de palanca que en surt.</summary>
        public RectangleF Solid { get { float sc = Bounds.Height / 830f; return new(Bounds.X + (Bounds.Width - 451 * sc) / 2f + 5 * sc, Bounds.Y + 120 * sc, 441 * sc, 706 * sc); } }
        public float Aspect { get { if (_aspect <= 0) _aspect = Bounds.Width / Math.Max(1e-3f, Bounds.Height); return _aspect; } }
        /// <summary>(TH del panell principal) el que tapa de la pantalla de sobre: la caixa i, per sobre del CL, el pom de cada palanca on és ara.</summary>
        public IEnumerable<RectangleF> Covers
        {
            get
            {
                float top = Solid.Top - 12 * Bounds.Height / 830f;
                yield return RectangleF.FromLTRB(Bounds.Left, top, Bounds.Right, Bounds.Bottom);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var k = RectangleF.Inflate(FxKnob(sd < 0 ? PosL : PosR, sd), 3, 0);
                    k = RectangleF.FromLTRB(k.Left, k.Top + k.Height * 0.065f, k.Right, k.Bottom);   // (el dibuix comença una mica més avall que el rectangle)
                    if (k.Top < top) yield return RectangleF.FromLTRB(k.Left, k.Top, k.Right, top);
                }
            }
        }
        /// <summary>El pom és per sobre de la caixa (FLX / TO GA): pot tapar la pantalla.</summary>
        public bool KnobHigh(float p) => FxKnob(p, -1).Top < Solid.Top - 12 * Bounds.Height / 830f;
        public OhElement Elem => this;
        /// <summary>Posició de cada palanca: -1 REV FULL … 0 ralentí … 1 TO GA.</summary>
        public float PosL, PosR;
        /// <summary>true (per defecte): arrossegant una palanca es mouen les dues juntes. Només afecta el que s'envia al simulador.</summary>
        public bool Linked = true;
        public OhThrottle(string id, RectangleF r) { Id = id; Bounds = r; }

        // ═════ estil Fenix: palanques noves sobre el quadrant de ThrArt (pedestal) o sobre el seu centre (TH del panell principal) ═════
        /// <summary>true: palanques noves (base i pom de l'app amb els ajustos de Pere) sobre el quadrant nou.</summary>
        public bool FenixStyle;
        /// <summary>Amb FenixStyle: true = TH del panell principal (caixa + centre del quadrant dins Bounds); false = pedestal (el quadrant és OhQuadrant).</summary>
        public bool Compact;
        // ajustos de Pere (pàgina de peces): amplada 110 %, base ↔ pom 26,5 px del calc; 1 unitat interna = 1,122 px del calc
        const float FxLK = 1.122f, FxW = 1.10f, FxBase = 26.5f;
        // detents (y del calc): TO GA, FLX MCT i CL a les fletxes de la serigrafia, ralentí a la mosca al «0» de l'A/THR, REV FULL
        static readonly (float p, float y)[] FxDet = { (1f, 353.5f), (0.8f, 412f), (0.58f, 489f), (0f, 680f), (-1f, 827.5f) };
        static float FxCalcY(float p)
        {
            if (p >= FxDet[0].p) return FxDet[0].y;
            for (int i = 0; i < FxDet.Length - 1; i++)
                if (p >= FxDet[i + 1].p) return FxDet[i].y + (FxDet[i].p - p) / (FxDet[i].p - FxDet[i + 1].p) * (FxDet[i + 1].y - FxDet[i].y);
            return FxDet[^1].y;
        }
        static float FxPFromCalcY(float y)
        {
            if (y <= FxDet[0].y) return FxDet[0].p;
            for (int i = 0; i < FxDet.Length - 1; i++)
                if (y <= FxDet[i + 1].y) return FxDet[i].p + (y - FxDet[i].y) / (FxDet[i + 1].y - FxDet[i].y) * (FxDet[i + 1].p - FxDet[i].p);
            return FxDet[^1].p;
        }
        // calc (píxels de la captura) → panell: x = Ox + x·Sc. Pedestal: la mateixa que ThrArt; TH: el centre (x 225…707, y 130…1010) encabit a Bounds
        float FxSc => Compact ? Math.Min(Bounds.Width / 482f, Bounds.Height / 880f) : ThrArt.MapCalc(1, 0).X - ThrArt.MapCalc(0, 0).X;
        float FxOx => Compact ? Bounds.X + (Bounds.Width - 482 * FxSc) / 2f - 225 * FxSc : ThrArt.MapCalc(0, 0).X;
        float FxOy => Compact ? Bounds.Y + (Bounds.Height - 880 * FxSc) / 2f - 130 * FxSc : ThrArt.MapCalc(0, 0).Y;
        PointF FxMap(float x, float y) => new(FxOx + x * FxSc, FxOy + y * FxSc);
        float FxY(float p) => FxOy + FxCalcY(p) * FxSc;
        float FxPFromY(float y) => FxPFromCalcY((y - FxOy) / FxSc);
        float FxKnobX(int side) => FxOx + (side < 0 ? 353.5f : 578.5f) * FxSc;
        static float FxKnobC(int side) => side < 0 ? 136 : 317;   // centre del pom (unitats internes)
        float FxSx => FxLK * FxW * FxSc;
        float FxSy => FxLK * FxSc;
        float FxPlateDx(int side) => (side < 0 ? 1 : -1) * FxBase * FxSc;
        RectangleF FxRect(float ix0, float iy0, float ix1, float iy1, float p, int side, float dx = 0)
        {
            float cx = FxKnobX(side) + dx, cy = FxY(p), c = FxKnobC(side);
            return RectangleF.FromLTRB(cx + (ix0 - c) * FxSx, cy + (iy0 - 433) * FxSy, cx + (ix1 - c) * FxSx, cy + (iy1 - 433) * FxSy);
        }
        /// <summary>Pom (botó vermell + pom) aixecat respecte la base amb la mosca: 10 px de la captura (unitats internes = 1,122 px).</summary>
        const float FxKnobLift = 10f / 1.122f;
        RectangleF FxKnob(float p, int side) { float hx = side < 0 ? 50 : 231; return FxRect(hx - 14, 249 - FxKnobLift, hx + 186, 415 - FxKnobLift, p, side); }
        RectangleF FxLever(float p, int side)
        {
            float x0 = side < 0 ? 28 : 217, x1 = side < 0 ? 234 : 426;
            var r = RectangleF.Union(FxRect(x0, 240 - FxKnobLift, x1, 512, p, side), FxRect(x0, 240 - FxKnobLift, x1, 512, p, side, FxPlateDx(side)));
            r.Inflate(2, 2); return r;
        }
        /// <summary>Zona lliscant d'una palanca: tota la seva vertical (de TO GA a REV FULL). Tocar-hi no arrossega el pedestal;
        /// un toc per sobre / per sota del pom puja / baixa un detent (com els flaps i l'speed brake).</summary>
        RectangleF FxSlide(int side)
        {
            var r = RectangleF.Union(FxLever(1, side), FxLever(-1, side));
            var k = FxKnob(0, side); return RectangleF.FromLTRB(k.Left, r.Top, k.Right, r.Bottom);
        }
        /// <summary>Enllaç de les palanques (baula de cadena) a la placa-tope.</summary>
        RectangleF FxLink { get { var c = FxMap(466, 968); float w = 64 * FxSc, h = 30 * FxSc; return new RectangleF(c.X - w / 2, c.Y - h / 2, w, h); } }
        /// <summary>Zona clicable de la cadena: molt més gran que el dibuix (tota l'amplada central de la placa, sense tocar les zones de les palanques).</summary>
        RectangleF FxLinkHit { get { var c = FxMap(466, 968); float w = 170 * FxSc, h = 90 * FxSc; return new RectangleF(c.X - w / 2, c.Y - h / 2, w, h); } }
        bool _fxHold, _fxMoved; int _fxSide; float _fxHoldY;
        int FxSideAt(PointF p)
        {
            bool l = FxSlide(-1).Contains(p), r = FxSlide(1).Contains(p);
            if (l && r) return Math.Abs(p.X - FxKnobX(-1)) <= Math.Abs(p.X - FxKnobX(1)) ? -1 : 1;
            return l ? -1 : r ? 1 : 0;
        }
        /// <summary>Puja (dir = 1) o baixa (dir = -1) un detent la palanca del costat (o les dues, si estan enllaçades).</summary>
        void FxStep(int side, int dir)
        {
            float p0 = side < 0 ? PosL : PosR, np = p0;
            const float eps = 0.004f;
            if (dir > 0) { np = 1f; foreach (var d in FxDet) if (d.p > p0 + eps) np = Math.Min(np, d.p); }
            else { np = -1f; foreach (var d in FxDet) if (d.p < p0 - eps) np = Math.Max(np, d.p); }
            if (Math.Abs(np - p0) < eps) return;
            bool both = Linked;
            float l = side < 0 || both ? np : PosL, r = side > 0 || both ? np : PosR;
            if (!Owner.SimDriven) Owner.MoveThrottle(l, r);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            _lastSend = Now;
            Owner.RaiseCommand(Id, (both ? "BOTH:" : side < 0 ? "LEFT:" : "RIGHT:") + np.ToString("0.###", ci));
            double until = Now + 0.8;
            if (side < 0 || both) HoldL = until;
            if (side > 0 || both) HoldR = until;
        }
        static void FxChain(Graphics g, RectangleF r, bool linked)
        {
            // dues baules de cadena: enllaçades = encavalcades i clares; deslligades = separades, inclinades i apagades
            float h = r.Height * 0.62f, w = r.Width * 0.46f, cy = r.Y + r.Height / 2, cx = r.X + r.Width / 2;
            float off = linked ? w * 0.32f : w * 0.62f, tilt = linked ? 0 : 14;
            var col = linked ? Color.FromArgb(236, 220, 228, 236) : Color.FromArgb(170, 150, 160, 172);
            using var pen = new Pen(col, Math.Max(1f, h * 0.2f));
            using var sh = new Pen(Color.FromArgb(120, 0, 0, 0), Math.Max(1f, h * 0.2f));
            for (int i = 0; i < 2; i++)
            {
                float x = cx + (i == 0 ? -off : off);
                var st = g.Save();
                g.TranslateTransform(x, cy); g.RotateTransform(i == 0 ? -tilt : tilt);
                using (var lp = Oh.RoundRect(new RectangleF(-w / 2, -h / 2, w, h), h / 2))
                {
                    var s2 = g.Save(); g.TranslateTransform(0.6f, 0.9f); g.DrawPath(sh, lp); g.Restore(s2);
                    g.DrawPath(pen, lp);
                }
                g.Restore(st);
            }
        }
        Bitmap? _fxArt; float _fxArtS; RectangleF _fxArtR;
        void FxDraw(Graphics g)
        {
            if (Compact)
            {
                // TH del panell principal: caixa de sempre i, a dins, el centre del quadrant nou (guardat en una imatge)
                var hs = g.Save();
                float sc = Bounds.Height / 830f;
                g.TranslateTransform(Bounds.X + (Bounds.Width - 451 * sc) / 2f, Bounds.Y + 110 * sc);
                g.ScaleTransform(sc, sc);
                Housing(g);
                g.Restore(hs);
                float s = g.Transform.Elements[0];
                var ar = RectangleF.FromLTRB(FxMap(225, 130).X, FxMap(225, 130).Y, FxMap(707, 1010).X, FxMap(707, 1010).Y);
                if (_fxArt == null || Math.Abs(_fxArtS - s) > 0.001f || _fxArtR != ar)
                {
                    _fxArt?.Dispose(); _fxArtS = s; _fxArtR = ar;
                    _fxArt = new Bitmap(Math.Max(1, (int)Math.Ceiling(ar.Width * s)), Math.Max(1, (int)Math.Ceiling(ar.Height * s)), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using var bg = Graphics.FromImage(_fxArt);
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    bg.ScaleTransform(s, s);
                    bg.TranslateTransform(-ar.X, -ar.Y);
                    // ThrArt dibuixa en unitats del pedestal: es porta al rectangle del TH
                    var o = ThrArt.MapCalc(0, 0); float pk = ThrArt.MapCalc(1, 0).X - o.X, k2 = FxSc / pk;
                    bg.TranslateTransform(FxOx - o.X * k2, FxOy - o.Y * k2);
                    bg.ScaleTransform(k2, k2);
                    ThrArt.DrawCentre(bg);
                }
                var st0 = g.Save();
                float hx0 = Bounds.X + (Bounds.Width - 451 * sc) / 2f, hy0 = Bounds.Y + 110 * sc;
                g.SetClip(new RectangleF(hx0 + 12 * sc, hy0 + 14 * sc, 427 * sc, 700 * sc), CombineMode.Intersect);   // dins la caixa
                g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_fxArt, ar);
                g.Restore(st0);
            }
            FxChain(g, FxLink, Linked);
            foreach (var (p, side) in new[] { (PosL, -1), (PosR, 1) })
            {
                float xc = side < 0 ? 140 : 308;
                for (int part = 0; part < 2; part++)   // primer la base, després el pom
                {
                    var st = g.Save();
                    g.TranslateTransform(FxKnobX(side) + (part == 0 ? FxPlateDx(side) : 0), FxY(p));
                    g.ScaleTransform(FxSx, FxSy);
                    g.TranslateTransform(-FxKnobC(side), -433);
                    if (part == 0) LeverPlate(g, xc, 433, side); else LeverKnob(g, xc, 433, side, FxKnobLift);
                    g.Restore(st);
                }
            }
        }

        // ── geometria (coordenades internes ↔ panell) ──
        float Sc => Bounds.Height / 830f;
        float Ox => Bounds.X + (Bounds.Width - 451 * Sc) / 2f;
        float Oy => Bounds.Y + 110 * Sc;
        PointF ToInt(PointF p) => new((p.X - Ox) / Sc, (p.Y - Oy) / Sc);
        RectangleF ToPanel(RectangleF r) => new(Ox + r.X * Sc, Oy + r.Y * Sc, r.Width * Sc, r.Height * Sc);
        /// <summary>Pom (amb la llum vermella i una mica de marge) de la palanca a la posició p.</summary>
        static RectangleF KnobInt(float p, int side)
        {
            float xc = side < 0 ? 140 : 308, hx = side < 0 ? xc - 90 : xc - 77, hy = YOf(p) - 176;
            return RectangleF.FromLTRB(hx - 14, hy - 8, hx + 172 + 14, hy + 150 + 8);
        }
        static readonly RectangleF LockInt = new(196, 604, 56, 70);

        public override bool HitTest(PointF p)
        {
            if (!Shown) return false;
            // tota la vertical de cada palanca és seva (no mou el pedestal) i la baula d'enllaç
            if (FenixStyle) return FxSlide(-1).Contains(p) || FxSlide(1).Contains(p) || FxLinkHit.Contains(p);
            var q = ToInt(p);
            return KnobInt(PosL, -1).Contains(q) || KnobInt(PosR, 1).Contains(q) || LockInt.Contains(q);
        }
        public override IEnumerable<RectangleF> HitAreas
        {
            get
            {
                if (!Shown) yield break;
                if (FenixStyle) { yield return FxSlide(-1); yield return FxSlide(1); yield return FxLinkHit; yield break; }
                yield return ToPanel(KnobInt(PosL, -1)); yield return ToPanel(KnobInt(PosR, 1)); yield return ToPanel(LockInt);
            }
        }
        public RectangleF LockRect => FenixStyle ? RectangleF.Union(RectangleF.Inflate(FxLink, 4, 4), FxLinkHit) : RectangleF.Inflate(ToPanel(LockInt), 2, 2);

        /// <summary>Toc al cadenat: enllaça / desenllaça les palanques.</summary>
        public override void Tap(PointF p)
        {
            if (!Shown) return;
            if (FenixStyle)
            {
                if (_fxMoved) { _fxMoved = false; return; }
                if (FxLinkHit.Contains(p)) { Linked = !Linked; Owner.ThrottleLinkChanged(this); return; }
                int side = FxSideAt(p);
                if (side == 0) return;
                var k = FxKnob(side < 0 ? PosL : PosR, side);
                if (k.Contains(p)) return;
                FxStep(side, p.Y < k.Y + k.Height / 2 ? 1 : -1);   // per sobre del pom: un detent amunt; per sota: avall
                return;
            }
            if (!LockInt.Contains(ToInt(p))) return;
            Linked = !Linked;
            Owner.ThrottleLinkChanged(this);
        }

        // ── arrossegament amb el dit ──
        static readonly System.Diagnostics.Stopwatch s_clock = System.Diagnostics.Stopwatch.StartNew();
        public static double Now => s_clock.Elapsed.TotalSeconds;
        int _grab;                 // 0 cap, -1 esquerra, 1 dreta
        bool _grabBoth;            // enllaçades en començar l'arrossegament
        float _grabDy, _lo, _hi, _last = float.NaN;
        double _lastSend;
        /// <summary>Fins quan no s'han de fer cas les lectures del simulador per a cada palanca (acabada d'arrossegar).</summary>
        public double HoldL, HoldR;
        public bool Grabbing => _grab != 0 || _fxHold;
        // amb el simulador connectat, les palanques només les mou el que es llegeix del simulador (mai el dit)
        public bool HeldL(double now) => !Owner.SimDriven && ((_grab != 0 && (_grab < 0 || _grabBoth)) || now < HoldL);
        public bool HeldR(double now) => !Owner.SimDriven && ((_grab != 0 && (_grab > 0 || _grabBoth)) || now < HoldR);

        public override void PressStart(PointF p)
        {
            _grab = 0;
            if (!Shown) return;
            var q = ToInt(p);
            int side = FenixStyle ? (FxKnob(PosL, -1).Contains(p) ? -1 : FxKnob(PosR, 1).Contains(p) ? 1 : 0)
                                  : (KnobInt(PosL, -1).Contains(q) ? -1 : KnobInt(PosR, 1).Contains(q) ? 1 : 0);
            _fxHold = FenixStyle && side == 0 && HitTest(p);   // fora dels poms però dins la zona: quiet (el toc es fa a Tap)
            _fxMoved = false; _fxHoldY = p.Y;
            if (side == 0) return;
            _grab = side; _grabBoth = Linked; _last = float.NaN;
            float p0 = side < 0 ? PosL : PosR;
            _grabDy = FenixStyle ? p.Y - FxY(p0) : q.Y - YOf(p0);
            // topalls: el detent següent cap amunt i cap avall des d'on es comença (cal aixecar el dit per passar-lo)
            const float eps = 0.004f;
            _hi = 1f; _lo = -1f;
            foreach (var d in Det)
            {
                if (d.p > p0 + eps) _hi = Math.Min(_hi, d.p);
                if (d.p < p0 - eps) _lo = Math.Max(_lo, d.p);
            }
        }

        public void DragTo(PointF p)
        {
            if (_fxHold) { if (Math.Abs(p.Y - _fxHoldY) > 3f) _fxMoved = true; return; }
            if (_grab == 0) return;
            float v = Math.Clamp(FenixStyle ? FxPFromY(p.Y - _grabDy) : PFromY(ToInt(p).Y - _grabDy), _lo, _hi);
            if (MathF.Abs(v - _last) < 0.001f) return;
            _last = v;
            float l = _grab < 0 || _grabBoth ? v : PosL, r = _grab > 0 || _grabBoth ? v : PosR;
            if (!Owner.SimDriven) Owner.MoveThrottle(l, r);   // amb simulador: només s'envia; es mourà amb la lectura
            if (Now - _lastSend >= 0.04) Send();
        }

        void Send()
        {
            _lastSend = Now;
            if (float.IsNaN(_last)) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string cmd = _grabBoth ? "BOTH:" + _last.ToString("0.###", ci)
                       : (_grab < 0 ? "LEFT:" : "RIGHT:") + _last.ToString("0.###", ci);
            Owner.RaiseCommand(Id, cmd);
        }

        public override void PressEnd()
        {
            _fxHold = false;
            if (_grab == 0) return;
            Send();   // posició final
            double until = Now + 0.8;   // el simulador triga una mica a tornar el valor nou
            if (_grab < 0 || _grabBoth) HoldL = until;
            if (_grab > 0 || _grabBoth) HoldR = until;
            _grab = 0;
        }

        /// <summary>Inversa de YOf: posició de la palanca per a una y interna.</summary>
        static float PFromY(float y)
        {
            if (y <= Det[0].y) return Det[0].p;
            for (int i = 0; i < Det.Length - 1; i++)
                if (y >= Det[i].y && y <= Det[i + 1].y)
                    return Det[i].p + (y - Det[i].y) / (Det[i + 1].y - Det[i].y) * (Det[i + 1].p - Det[i].p);
            return Det[^1].p;
        }

        /// <summary>Rectangle (coordenades del panell) que ocupa una palanca a la posició p: pom, base, llum i ombres.</summary>
        public RectangleF LeverRect(float p, int side)
        {
            if (FenixStyle) return FxLever(p, side);
            float sc = Bounds.Height / 830f, ox = Bounds.X + (Bounds.Width - 451 * sc) / 2f, oy = Bounds.Y + 110 * sc;
            float y = YOf(p);
            float u0 = side < 0 ? 36 : 225, u1 = side < 0 ? 226 : 418;
            float v0 = y - 26 - 150 - 8, v1 = y + 50 + 12;
            return RectangleF.FromLTRB(ox + u0 * sc - 2, oy + v0 * sc - 2, ox + u1 * sc + 2, oy + v1 * sc + 2);
        }

        static readonly Color Yel = Color.FromArgb(242, 210, 27), Red = Color.FromArgb(232, 67, 47);
        static readonly (float y, float p)[] Det = { (72, 1f), (150, 0.8f), (236, 0.58f), (433, 0f), (628, -1f) };
        static float YOf(float p)
        {
            for (int i = 0; i < Det.Length - 1; i++)
                if (p <= Det[i].p && p >= Det[i + 1].p)
                {
                    float t = (Det[i].p - p) / (Det[i].p - Det[i + 1].p);
                    return Det[i].y + t * (Det[i + 1].y - Det[i].y);
                }
            return p > 0 ? Det[0].y : Det[^1].y;
        }

        static LinearGradientBrush Grad(float x0, float y0, float x1, float y1, params (float o, Color c)[] st)
        {
            var b = new LinearGradientBrush(new PointF(x0, y0), new PointF(x1, y1), st[0].c, st[^1].c);
            var cb = new ColorBlend(st.Length) { Positions = st.Select(s => s.o).ToArray(), Colors = st.Select(s => s.c).ToArray() };
            b.InterpolationColors = cb;
            b.WrapMode = WrapMode.TileFlipXY;
            return b;
        }
        static LinearGradientBrush VG(float y0, float y1, params (float, Color)[] st) => Grad(0, y0, 0, y1, st);
        static LinearGradientBrush HG(float x0, float x1, params (float, Color)[] st) => Grad(x0, 0, x1, 0, st);
        static Color A(int a, Color c) => Color.FromArgb(a, c);
        static void Line(Graphics g, float x1, float y1, float x2, float y2, float w, Color c) { using var p = new Pen(c, w); g.DrawLine(p, x1, y1, x2, y2); }
        static void Tri(Graphics g, Color c, params PointF[] pts) { using var b = new SolidBrush(c); g.FillPolygon(b, pts); }

        /// <summary>(F12) marc taronja per moure'l i cantonada de baix a la dreta per canviar-ne la mida.</summary>
        void DrawCalib(Graphics g)
        {
            if (!Calib || !Compact) return;
            float ps = Math.Max(0.01f, Oh.PixelScale), w = 2f / ps, hs = Math.Max(Bounds.Width, Bounds.Height) * 0.12f;
            using var pe = new Pen(Color.FromArgb(230, 255, 140, 0), w) { DashPattern = new[] { 4f, 3f } };
            g.DrawRectangle(pe, Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height);
            using var hb = new SolidBrush(Color.FromArgb(200, 255, 140, 0));
            g.FillPolygon(hb, new[] { new PointF(Bounds.Right, Bounds.Bottom - hs), new PointF(Bounds.Right, Bounds.Bottom), new PointF(Bounds.Right - hs, Bounds.Bottom) });
        }
        public override void Draw(Graphics g)
        {
            if (!Shown) return;
            if (FenixStyle) { FxDraw(g); DrawCalib(g); return; }
            var st = g.Save();
            float sc = Bounds.Height / 830f;
            g.TranslateTransform(Bounds.X + (Bounds.Width - 451 * sc) / 2f, Bounds.Y + 110 * sc);
            g.ScaleTransform(sc, sc);
            Housing(g);
            Channel(g, 90, 190); Channel(g, 258, 358);
            Scale(g);
            Marks(g, -1); Marks(g, 1);
            FootBar(g);
            Padlock(g, Linked);
            Lever(g, 140, PosL, -1); Lever(g, 308, PosR, 1);
            g.Restore(st);
        }

        void Housing(Graphics g)
        {
            using (var fp = Oh.RoundRect(new RectangleF(5, 10, 441, 708), 24)) using (var b = new SolidBrush(Oh.Frame)) g.FillPath(b, fp);
            using var pl = Oh.RoundRect(new RectangleF(12, 14, 427, 700), 18);
            using (var b = VG(14, 714, (0, Oh.PlateA), (1, Oh.PlateB))) g.FillPath(b, pl);
            using (var b = VG(14, 714, (0, A(0, Oh.PlateHi)), (0.22f, A(0, Oh.PlateHi)), (0.36f, A(90, Oh.PlateHi)), (0.5f, A(0, Oh.PlateHi)), (1, A(0, Oh.PlateHi)))) g.FillPath(b, pl);
            using (var b = HG(12, 439, (0, Color.FromArgb(72, 0, 0, 0)), (0.05f, Color.FromArgb(0, 0, 0, 0)), (0.95f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(100, 0, 0, 0)))) g.FillPath(b, pl);
            using (var p = new Pen(Oh.PlateLo, 2f)) g.DrawPath(p, pl);
            Line(g, 30, 15.5f, 421, 15.5f, 1.2f, A(140, Oh.PlateHi));
        }

        static void Channel(Graphics g, float x0, float x1)
        {
            using var outer = Oh.RoundRect(new RectangleF(x0, 12, x1 - x0, 668), 10);
            using (var b = VG(12, 680, (0, Oh.PlateB), (1, Oh.PlateA))) g.FillPath(b, outer);
            using (var b = HG(x0, x1, (0, Color.FromArgb(90, 0, 0, 0)), (0.15f, Color.FromArgb(0, 0, 0, 0)), (0.85f, A(0, Oh.PlateHi)), (1, A(64, Oh.PlateHi)))) g.FillPath(b, outer);
            using (var p = new Pen(Oh.PlateLo, 2.4f)) g.DrawPath(p, outer);
            using var inner = Oh.RoundRect(new RectangleF(x0 + 10, 26, x1 - x0 - 20, 640), 7);
            using (var b = VG(26, 666, (0, Color.FromArgb(52, 65, 78)), (1, Color.FromArgb(70, 84, 98)))) g.FillPath(b, inner);
            using (var p = new Pen(Oh.PlateLo, 1.6f)) g.DrawPath(p, inner);
            Line(g, x1 - 11.5f, 34, x1 - 11.5f, 660, 1, A(115, Oh.PlateHi));
            Line(g, x0 + 14, 665.5f, x1 - 14, 665.5f, 1, A(115, Oh.PlateHi));
        }

        static void Scale(Graphics g)
        {
            const float y0 = 604, y45 = 228;
            for (int v = 0; v <= 45; v++)
            {
                float y = y0 + (y45 - y0) * v / 45f; bool major = v % 5 == 0; float w = major ? 13 : 9;
                Line(g, 197, y, 197 + w, y, major ? 2.4f : 2f, Oh.Silk);
                Line(g, 250 - w, y, 250, y, major ? 2.4f : 2f, Oh.Silk);
                if (major) Oh.Text(g, v.ToString(), 223, y, 16, Oh.Silk);
            }
        }

        static void Marks(Graphics g, int side)
        {
            float X(float x) => side < 0 ? x : 451 - x;
            int dir = side < 0 ? 1 : -1;
            float lx = X(70);
            Line(g, lx, 142, lx, 433, 2.2f, Oh.Silk);
            Line(g, lx, 433, X(84), 433, 2.2f, Oh.Silk);
            foreach (float yy in new float[] { 72, 150, 236 })
                Tri(g, Oh.Silk, new PointF(lx, yy - 8), new PointF(lx, yy + 8), new PointF(X(86), yy));
            Oh.Text(g, "TO", X(42), 66, 12, Oh.Silk); Oh.Text(g, "GA", X(42), 79, 12, Oh.Silk);
            Oh.Text(g, "FLX", X(40), 143, 13, Oh.Silk); Oh.Text(g, "MCT", X(40), 158, 13, Oh.Silk);
            Oh.Text(g, "CL", X(44), 236, 15, Oh.Silk);
            string[] athr = { "A", "/", "T", "H", "R" };
            for (int i = 0; i < athr.Length; i++) Oh.Text(g, athr[i], X(46), 280 + i * 28, 26, Oh.Silk);
            Oh.Text(g, "0", X(47), 433, 22, Oh.Silk);   // a l'alçada de la ratlleta horitzontal del ralentí
            Tri(g, Oh.Silk, new PointF(X(6), 432), new PointF(X(24), 421), new PointF(X(24), 443));

            // REV: ratlles només al costat exterior i per sobre de les lletres
            var st = g.Save();
            using (var clip = new Region(new RectangleF(Math.Min(X(20), X(52)), 462, 32, 150)))
            {
                clip.Union(new RectangleF(Math.Min(X(20), X(86)), 462, 66, 22));
                g.SetClip(clip, CombineMode.Intersect);
                using var hp = new Pen(Yel, 2.4f);
                for (int k = -6; k < 16; k++) { float yy = 448 + k * 14; g.DrawLine(hp, X(16), yy, X(90), yy + 70); }
            }
            g.Restore(st);
            string[] rev = { "R", "E", "V" };
            for (int i = 0; i < 3; i++) Oh.Text(g, rev[i], X(60), 506 + i * 34, 26, Yel);
            float bx = X(80), yFull = YOf(-1);
            using (var yb = new SolidBrush(Yel)) g.FillRectangle(yb, bx - 2.5f, 488, 5, yFull - 488);
            Line(g, bx + 2.5f * dir, 489, X(90), 489, 3, Yel);
            Tri(g, Yel, new PointF(bx - 2.5f * dir, yFull - 9), new PointF(X(92), yFull), new PointF(bx - 2.5f * dir, yFull + 9));
            Oh.Text(g, "FULL", X(56), 648, 13, Yel);
        }

        /// <summary>Cadenat sota l'escala: tancat = palanques enllaçades, obert = independents.</summary>
        static void Padlock(Graphics g, bool closed)
        {
            const float cx = 224, by = 642, bw = 26, bh = 21, sr = 8;
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Oh.Silk, 3.4f))
            {
                // arc de la nansa; oberta: aixecada i amb la pota dreta fora del cos
                float lift = closed ? 0 : 9, top = by - 2 - 2 * sr - 6 - lift;
                g.DrawArc(p, cx - sr, top, 2 * sr, 2 * sr, 180, 180);
                g.DrawLine(p, cx - sr, top + sr, cx - sr, by + 1);
                g.DrawLine(p, cx + sr, top + sr, cx + sr, closed ? by + 1 : top + sr + 4);
            }
            using (var body = Oh.RoundRect(new RectangleF(cx - bw / 2, by, bw, bh), 3))
            using (var b = new SolidBrush(Oh.Silk)) g.FillPath(b, body);
            using (var kb = new SolidBrush(Oh.PlateB))
            {
                g.FillEllipse(kb, cx - 3, by + 5, 6, 6);
                g.FillRectangle(kb, cx - 1.3f, by + 9, 2.6f, 7);
            }
            g.SmoothingMode = sm;
        }

        static void FootBar(Graphics g)
        {
            using (var b = VG(680, 700, (0, Oh.PlateHi), (1, Oh.PlateB))) g.FillRectangle(b, 76, 680, 300, 20);
            Line(g, 76, 680.5f, 376, 680.5f, 1, Color.FromArgb(90, 255, 255, 255));
            Line(g, 76, 699.5f, 376, 699.5f, 1, Oh.PlateLo);
        }

        static void Lever(Graphics g, float xc, float p, int side) => LeverAt(g, xc, YOf(p), side, true, true);

        /// <summary>Palanca a la y interna donada; plateOn = base amb la mosca, knobOn = pom (l'estil Fenix les dibuixa per separat).</summary>
        static void LeverAt(Graphics g, float xc, float y, int side, bool plateOn, bool knobOn)
        {
            if (plateOn) LeverPlate(g, xc, y, side);
            if (knobOn) LeverKnob(g, xc, y, side);
        }

        static void LeverPlate(Graphics g, float xc, float y, int side)
        {
            // base plana amb la mosca (osca en V a la vora exterior, a mitja fletxa lateral)
            const float OUT = 78, n = 16, h = 11, rad = 10;
            float pl = side < 0 ? OUT : xc - 42, pr = side < 0 ? xc + 42 : 451 - OUT, pt = y - 50, pb = y + 50;
            using var plate = new GraphicsPath();
            plate.AddLine(pl + rad, pt, pr - rad, pt);
            plate.AddArc(pr - 2 * rad, pt, 2 * rad, 2 * rad, 270, 90);
            if (side > 0) plate.AddLines(new[] { new PointF(pr, y - h), new PointF(pr - n, y), new PointF(pr, y + h) });
            plate.AddArc(pr - 2 * rad, pb - 2 * rad, 2 * rad, 2 * rad, 0, 90);
            plate.AddArc(pl, pb - 2 * rad, 2 * rad, 2 * rad, 90, 90);
            if (side < 0) plate.AddLines(new[] { new PointF(pl, y + h), new PointF(pl + n, y), new PointF(pl, y - h) });
            plate.AddArc(pl, pt, 2 * rad, 2 * rad, 180, 90);
            plate.CloseFigure();
            var s0 = g.Save();
            g.TranslateTransform(3, 5);
            using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, plate);
            g.Restore(s0);
            using (var b = new SolidBrush(Color.FromArgb(22, 25, 29))) g.FillPath(b, plate);
            using (var b = VG(pt, pb, (0, Color.FromArgb(26, 255, 255, 255)), (0.25f, Color.FromArgb(0, 255, 255, 255)), (0.8f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(90, 0, 0, 0)))) g.FillPath(b, plate);
            using (var pe = new Pen(Color.FromArgb(77, 160, 175, 190), 1.2f)) g.DrawPath(pe, plate);
            float ox = side < 0 ? pl : pr, d = side < 0 ? 1 : -1;
            using (var pe = new Pen(Color.FromArgb(190, 230, 236, 242), 1.3f))
                g.DrawLines(pe, new[] { new PointF(ox, y - h), new PointF(ox + d * n, y), new PointF(ox, y + h) });
        }

        static void LeverKnob(Graphics g, float xc, float y, int side, float lift = 0)
        {
            // pom: cilindre negre brillant amb caps als extrems i llum vermella al costat exterior
            float hx = side < 0 ? xc - 90 : xc - 77, hw = 172, hh = 150, hy = y - 26 - hh - lift;
            (float, Color)[] cyl = { (0, Color.FromArgb(20, 21, 24)), (0.18f, Color.FromArgb(42, 44, 48)), (0.3f, Color.FromArgb(141, 145, 150)),
                                    (0.36f, Color.FromArgb(201, 205, 209)), (0.42f, Color.FromArgb(85, 89, 95)), (0.6f, Color.FromArgb(35, 37, 40)),
                                    (0.85f, Color.FromArgb(18, 19, 21)), (1, Color.FromArgb(6, 6, 7)) };
            using (var body = Oh.RoundRect(new RectangleF(hx + 22, hy + 4, hw - 44, hh - 8), 6))
            {
                var s1 = g.Save(); g.TranslateTransform(5, 10);
                using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPath(sb, body);
                g.Restore(s1);
                using var b = VG(hy, hy + hh, cyl); g.FillPath(b, body);
            }
            foreach (float cx in new[] { hx + 15, hx + hw - 15 })
            {
                using var cap = Oh.RoundRect(new RectangleF(cx - 15, hy - 2, 30, hh + 4), 10);
                using (var b = VG(hy, hy + hh, cyl)) g.FillPath(b, cap);
                using (var b = HG(cx - 15, cx + 15, (0, Color.FromArgb(140, 0, 0, 0)), (0.3f, Color.FromArgb(0, 0, 0, 0)), (0.7f, Color.FromArgb(0, 0, 0, 0)), (1, Color.FromArgb(153, 0, 0, 0)))) g.FillPath(b, cap);
            }
            Line(g, hx + 30, hy + 2, hx + 30, hy + hh - 2, 1.5f, Color.FromArgb(153, 0, 0, 0));
            Line(g, hx + hw - 30, hy + 2, hx + hw - 30, hy + hh - 2, 1.5f, Color.FromArgb(153, 0, 0, 0));
            float rx = side < 0 ? hx - 9 : hx + hw - 1;
            using (var rl = Oh.RoundRect(new RectangleF(rx, hy + 50, 10, 46), 2))
            using (var b = VG(hy + 50, hy + 96, (0, Color.FromArgb(255, 138, 106)), (0.4f, Red), (1, Color.FromArgb(158, 36, 20)))) g.FillPath(b, rl);
        }
    }

    /// <summary>(Fenix, Pere 2026-12-06) rètol ON BAT de l'ADIRS: només el text ambre quan s'encén (llum o TEST).</summary>
    internal sealed class OhLitText : OhElement, IOhTestable
    {
        public string Text; public Color Col; public float Level; public bool Test { get; set; }
        public OhLitText(string id, RectangleF r, string text, Color col) { Id = id; Bounds = r; Text = text; Col = col; }
        public override bool HitTest(PointF p) => false;
        public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
        public override void Draw(Graphics g)
        {
            float lv = Owner.Level(Level, Test);
            if (lv > 0.02f) Oh.Legend(g, Bounds, Text, Col, lv, false, false);
        }
    }

    internal sealed class OhDarkWindow : OhSilk
    {
        readonly RectangleF _r;
        public OhDarkWindow(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 3, 3); }
        public override void Draw(Graphics g)
        {
            using (var p = Oh.RoundRect(RectangleF.Inflate(_r, 2, 2), 2)) using (var b = new SolidBrush(Color.FromArgb(46, 50, 54))) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.FromArgb(10, 12, 14))) g.FillRectangle(b, _r);
        }
    }

    /// <summary>Marques d'escala al voltant d'un rotatiu (amb etiquetes opcionals).</summary>
    internal sealed class OhDial : OhSilk
    {
        readonly float _cx, _cy, _r; readonly float[] _angles; readonly string[]? _labels; readonly float _size;
        public OhDial(float cx, float cy, float r, float[] angles, string[]? labels, float size)
        {
            size = Math.Max(size, Oh.MinSilk); _cx = cx; _cy = cy; _r = r; _angles = angles; _labels = labels; _size = size;
            float ext = r + (labels != null ? size * 2.2f : 4f);
            Bounds = new RectangleF(cx - ext, cy - ext, ext * 2, ext * 2);
        }
        /// <summary>(Fenix) Arc fi que uneix les marques, just fora de la base del pom (angles des de dalt, horari).</summary>
        public bool Arc; public float ArcFrom, ArcTo;
        public override void Draw(Graphics g)
        {
            using var p = new Pen(Oh.Silk, 1.0f);
            if (Arc) g.DrawArc(p, _cx - _r, _cy - _r, _r * 2, _r * 2, ArcFrom - 90, ArcTo - ArcFrom);
            for (int i = 0; i < _angles.Length; i++)
            {
                double a = (_angles[i] - 90) * Math.PI / 180.0;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                g.DrawLine(p, _cx + c * _r, _cy + s * _r, _cx + c * (_r + 3.2f), _cy + s * (_r + 3.2f));
                if (_labels != null && i < _labels.Length && _labels[i] != "")
                {
                    float lr = _r + 4.5f + _size * 0.9f;
                    Oh.Text(g, _labels[i], _cx + c * lr, _cy + s * lr, _size, Oh.Silk);
                }
            }
        }
    }

    /// <summary>Escala en arc blanc al voltant d'un rotatiu, amb marques i (opcional) triangle verd a dalt.</summary>
    internal sealed class OhArcDial : OhSilk
    {
        readonly float _cx, _cy, _r, _a0, _a1; readonly float[] _ticks; readonly bool _tri;
        public OhArcDial(float cx, float cy, float r, float a0, float a1, float[] ticks, bool triangle)
        {
            _cx = cx; _cy = cy; _r = r; _a0 = a0; _a1 = a1; _ticks = ticks; _tri = triangle;
            Bounds = new RectangleF(cx - r - 12, cy - r - 12, (r + 12) * 2, (r + 12) * 2);
        }
        public override void Draw(Graphics g)
        {
            var rect = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            using (var sh = new Pen(Color.FromArgb(80, 0, 0, 0), 2.2f)) { var st = g.Save(); g.TranslateTransform(0.4f, 0.5f); g.DrawArc(sh, rect, _a0 - 90, _a1 - _a0); g.Restore(st); }
            using (var p = new Pen(Oh.Silk, 2.0f)) g.DrawArc(p, rect, _a0 - 90, _a1 - _a0);
            using (var tp = new Pen(Oh.Silk, 1.4f))
                foreach (var a in _ticks)
                {
                    double ra = (a - 90) * Math.PI / 180.0;
                    float c = (float)Math.Cos(ra), s = (float)Math.Sin(ra);
                    g.DrawLine(tp, _cx + c * (_r - 0.5f), _cy + s * (_r - 0.5f), _cx + c * (_r + 4.5f), _cy + s * (_r + 4.5f));
                }
            if (_tri)
            {
                float y0 = _cy - _r - 2.5f;
                using var b = new SolidBrush(Oh.SilkGreen);
                g.FillPolygon(b, new[] { new PointF(_cx - 4f, y0 - 6f), new PointF(_cx + 4f, y0 - 6f), new PointF(_cx, y0) });
            }
        }
    }

    /// <summary>Arc blanc amb punta de fletxa al final (p.ex. OFF → BRT de l'OVHD INTEG LT). Angles des de dalt, en sentit horari.</summary>
    internal sealed class OhArrowArc : OhSilk
    {
        readonly float _cx, _cy, _r, _a0, _a1;
        public OhArrowArc(float cx, float cy, float r, float a0, float a1)
        {
            _cx = cx; _cy = cy; _r = r; _a0 = a0; _a1 = a1;
            Bounds = new RectangleF(cx - r - 6, cy - r - 6, (r + 6) * 2, (r + 6) * 2);
        }
        /// <summary>Escala del gruix i de la punta (1 = com sempre).</summary>
        public float Thick = 1f;
        public override void Draw(Graphics g)
        {
            float head = 3.2f * Thick;
            float dir = _a1 >= _a0 ? 1f : -1f;                     // sentit de la fletxa (horari / antihorari)
            float aStop = _a1 - dir * head / _r * 180f / MathF.PI;      // l'arc acaba on comença la punta
            var rect = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            using (var p = new Pen(Oh.Silk, 2.2f * Thick)) g.DrawArc(p, rect, _a0 - 90, aStop - _a0);
            double ae = (_a1 - 90) * Math.PI / 180.0;
            float tx = -(float)Math.Sin(ae) * dir, ty = (float)Math.Cos(ae) * dir;   // tangent en el sentit de la fletxa
            float nx = (float)Math.Cos(ae), ny = (float)Math.Sin(ae);
            float px = _cx + nx * _r, py = _cy + ny * _r;
            using var b = new SolidBrush(Oh.Silk);
            g.FillPolygon(b, new[]
            {
                new PointF(px + tx * 2.2f * Thick, py + ty * 2.2f * Thick),
                new PointF(px - tx * head + nx * 2.8f * Thick, py - ty * head + ny * 2.8f * Thick),
                new PointF(px - tx * head - nx * 2.8f * Thick, py - ty * head - ny * 2.8f * Thick)
            });
        }
    }

    /// <summary>Cercle buit verd (vàlvula) sobre una línia del sinòptic.</summary>
    internal sealed class OhValve : OhSilk
    {
        readonly float _cx, _cy, _r;
        public OhValve(float cx, float cy, float r) { _cx = cx; _cy = cy; _r = r; Bounds = new RectangleF(cx - r - 3, cy - r - 3, r * 2 + 6, r * 2 + 6); }
        public override void Draw(Graphics g)
        {
            using var p = new Pen(Oh.SilkGreen, 2.0f);
            g.DrawEllipse(p, _cx - _r, _cy - _r, _r * 2, _r * 2);
        }
    }

    /// <summary>Separador gravat (línia fosca + línia clara) per dividir zones dins una planxa.</summary>
    internal sealed class OhGroove : OhSilk
    {
        readonly float _x0, _y0, _x1, _y1;
        public OhGroove(float x0, float y0, float x1, float y1)
        {
            _x0 = x0; _y0 = y0; _x1 = x1; _y1 = y1;
            Bounds = RectangleF.Inflate(RectangleF.FromLTRB(Math.Min(x0, x1), Math.Min(y0, y1), Math.Max(x0, x1), Math.Max(y0, y1)), 3, 3);
        }
        public override void Draw(Graphics g)
        {
            using (var d = new Pen(Oh.PlateLo, 1.2f)) g.DrawLine(d, _x0, _y0, _x1, _y1);
            using (var l = new Pen(Oh.PlateHi, 0.9f)) g.DrawLine(l, _x0 + 1.1f, _y0 + 1.1f, _x1 + 1.1f, _y1 + 1.1f);
        }
    }

    // ═══════════════════════════════ ELEMENTS INTERACTIUS ═══════════════════════════════════

    internal interface IOhTestable { bool Test { get; set; } }

    internal abstract class OhElement
    {
        public string Id = "";
        public RectangleF Bounds;
        public int Z;
        public A320OverheadControl Owner = null!;
        /// <summary>Element que el conté i el dibuixa (p.ex. la palanca de flaps dins el mòdul FLAP); null = cap.</summary>
        public OhElement? Host;
        public Action<OhElement>? OnChange;
        public virtual RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4, 4);
        public virtual bool HitTest(PointF p) => RectangleF.Inflate(Bounds, 3, 3).Contains(p);
        public abstract void Draw(Graphics g);
        public virtual void Tap(PointF p) { }
        /// <summary>El dit es posa a sobre de l'element (abans del Tap) / s'aixeca o comença a arrossegar.</summary>
        public virtual void PressStart(PointF p) { }
        public virtual void PressEnd() { }
        /// <summary>Zones clicables (coordenades del panell) que es ressalten amb el botó "mostrar àrees".</summary>
        public virtual IEnumerable<RectangleF> HitAreas { get { yield return RectangleF.Inflate(Bounds, 3, 3); } }
        /// <summary>Què fa cada zona de HitAreas (en el mateix ordre): -1 decrementa, +1 incrementa, 0 una altra cosa.</summary>
        public virtual int ZoneSign(int index) => 0;
        public virtual bool Animating => false;
        public virtual void Tick(float dt) { }
        public virtual int State => 0;
        protected void Changed() { OnChange?.Invoke(this); Owner.NotifyChanged(this); }
        protected static float Approach(float v, float target, float maxStep) =>
            v < target ? Math.Min(target, v + maxStep) : Math.Max(target, v - maxStep);
    }

    /// <summary>Polsador A320 amb dues llegendes (superior/inferior) d'intensitat regulable.</summary>
    internal sealed class OhPushButton : OhElement, IOhTestable, IOhSetIndex
    {
        /// <summary>Polsador enfonsat (1) o fora (0) llegit del simulador (p.ex. Fenix). Els momentanis no en fan cas.</summary>
        public bool SetIndex(int index)
        {
            if (Momentary) return false;
            bool v = index == 1;
            if (In == v) return false;
            In = v;
            return true;
        }
        public string Upper, Lower;
        public Color UpperColor, LowerColor;
        public bool Momentary;
        public bool LowerLitWhenIn;
        public bool LowerFollowsState = true;
        public bool In;
        public float UpperLevel, LowerLevel;
        public bool Test { get; set; }
        float _depth, _hold;

        public OhPushButton(string id, RectangleF r, string upper, string lower, bool momentary)
        {
            Id = id; Bounds = r; Upper = upper; Lower = lower; Momentary = momentary;
            UpperColor = Oh.LegendColor(upper); LowerColor = Oh.LegendColor(lower);
            // Cockpit fosc: OFF s'il·lumina amb el polsador fora; ON/MAN/ALTN/OVRD amb el polsador dins.
            LowerLitWhenIn = lower != "OFF";
            In = !momentary && lower == "OFF";
            _depth = In ? 1 : 0;
        }

        public override int State => In ? 1 : 0;
        float TargetDepth => (In || _hold > 0 || SimHeld) ? 1f : 0f;
        /// <summary>Premut ara mateix al simulador (p.ex. polsador momentani del Fenix llegit: comptador senar).</summary>
        public bool SimHeld;
        /// <summary>
        /// (Pere 2026-12-06) Momentani a l'avió però enfonsat a l'app segons el llum (RCDR GND CTL del Fenix): en tocar-lo
        /// torna de seguida, sense esperar que l'avió canviï l'estat.
        /// </summary>
        public bool SimMomentary;
        /// <summary>Polsador momentani (no queda enfonsat; només els llums de l'avió).</summary>
        public void MakeMomentary() { Momentary = true; In = false; _depth = 0; }
        /// <summary>
        /// (Pere 2026-12-05) Overhead nou: en enfonsar-se, la cara es fa petita però el bisell no canvia (ombra fosca entre
        /// tots dos), i la llegenda encesa no il·lumina el fons de la seva meitat.
        /// </summary>
        public bool OvNew;
        public override bool Animating => Math.Abs(_depth - TargetDepth) > 0.001f || _hold > 0;

        public override void Tick(float dt)
        {
            // (simulador) el polsador queda enfonsat fins que l'avió canvia l'estat (sense rebot: no puja i torna a baixar)
            if (_holdTillChange && In != _holdFrom) { _hold = 0; _holdTillChange = false; }
            if (_hold > 0) _hold = Math.Max(0, _hold - dt);
            if (_hold <= 0) _holdTillChange = false;
            _depth = Approach(_depth, TargetDepth, dt * 14f);
        }
        bool _holdTillChange, _holdFrom;

        /// <summary>(Pere 2026-12-06, FBW) Només llum: tocar-lo no fa res i no s'enfonsa (SIGNS EMER EXIT LT OFF).</summary>
        public bool NoTap;

        public override void Tap(PointF p)
        {
            if (NoTap) return;
            Owner.RaiseCommand(Id, "PUSH");
            if (!Momentary && Owner.SimDriven && OvNew && !SimMomentary && !Owner.ShortPress(Id)) { _hold = 1.2f; _holdTillChange = true; _holdFrom = In; Changed(); return; }
            if (Momentary || Owner.SimDriven) { _hold = 0.16f; Changed(); return; }
            In = !In;
            if (LowerFollowsState) LowerLevel = (In == LowerLitWhenIn) ? 1f : 0f;
            Changed();
        }

        /// <summary>Estil del panell principal (marc fosc, cara enfonsada).</summary>
        public bool Mip;
        /// <summary>Requadre de la llegenda de baix (null = segons el text: OFF, ON, MAN…).</summary>
        public bool? LowerBoxed;

        public override void Draw(Graphics g)
        {
            var r = Bounds;
            if (Mip)
            {
                var mf = Oh.MipFrame(g, r);
                if (_depth > 0.01f) using (var db = new SolidBrush(Color.FromArgb((int)(40 * _depth), 0, 0, 0))) g.FillRectangle(db, mf);
                float mh = mf.Height / 2f;
                using (var sep = new Pen(Color.FromArgb(140, 0, 0, 0), 0.35f)) g.DrawLine(sep, mf.X + mf.Width * 0.12f, mf.Y + mh, mf.Right - mf.Width * 0.12f, mf.Y + mh);
                // (FBW, 2026-12-14) com la cabina 3D: BRK FAN ON blanc, TERR ON ND ON verd, CAPT requadrat i AUTO LAND amb el fons vermell
                Color uc = UpperColor, lc = LowerColor; bool lb = Oh.Boxed(Lower);
                if (A320OverheadControl.OvhdSim == 1)
                {
                    if (Id == "MIP_BRK_FAN") lc = Oh.White;
                    else if (Id is "MIP_TERR_ON_ND_1" or "MIP_TERR_ON_ND_2") lc = Oh.Green;
                    else if (Id == "MIP_SIDESTICK_PRIORITY") lb = true;
                    else if (Id == "MIP_AUTO_LAND" && Owner.Level(UpperLevel, Test) is float al && al > 0.02f)
                    {
                        using (var rb = new SolidBrush(Oh.Lerp(Color.FromArgb(60, 18, 20), Oh.Red, al))) g.FillRectangle(rb, RectangleF.Inflate(mf, -mf.Width * 0.08f, -mf.Height * 0.08f));
                        uc = lc = Color.FromArgb(30, 8, 10);
                    }
                }
                // (Pere 2026-12-05) només s'encén el text: la meitat del botó es queda del mateix color
                Oh.Legend(g, new RectangleF(mf.X, mf.Y + mf.Height * 0.05f, mf.Width, mh), Upper, uc, Owner.Level(UpperLevel, Test), false, false);
                Oh.Legend(g, new RectangleF(mf.X, mf.Y + mh - mf.Height * 0.05f, mf.Width, mh), Lower, lc, Owner.Level(LowerLevel, Test), lb, false);
                return;
            }
            using (var sp = Oh.RoundRect(r, 3f)) Oh.SoftShadow(g, sp, 1.2f, 2f, 2.6f, 120);
            using (var bp = Oh.RoundRect(r, 3f))
            {
                using (var bb = new LinearGradientBrush(r, Color.FromArgb(104, 110, 116), Color.FromArgb(28, 31, 34), 90f)) g.FillPath(bb, bp);
                using (var pe = new Pen(Color.FromArgb(24, 26, 28), 0.8f)) g.DrawPath(pe, bp);
            }
            if (OvNew) { DrawOvNew(g, r); return; }
            float inset = 3.2f + _depth * 0.7f;
            var f = RectangleF.Inflate(r, -inset, -inset);
            f.Offset(0, _depth * 0.7f);
            using (var fp = Oh.RoundRect(f, 2f))
            {
                using (var fb = new SolidBrush(Color.FromArgb(18, 20, 22))) g.FillPath(fb, fp);
                using (var pe = new Pen(Color.FromArgb((int)(80 - 60 * _depth), 255, 255, 255), 0.6f)) g.DrawPath(pe, fp);
            }
            float half = f.Height / 2f;
            var up = new RectangleF(f.X, f.Y, f.Width, half);
            var lo = new RectangleF(f.X, f.Y + half, f.Width, half);
            using (var sep = new Pen(Color.FromArgb(40, 44, 48), 0.6f)) g.DrawLine(sep, f.X + 2, f.Y + half, f.Right - 2, f.Y + half);
            Oh.Legend(g, up, Upper, UpperColor, Owner.Level(UpperLevel, Test), false);
            Oh.Legend(g, lo, Lower, LowerColor, Owner.Level(LowerLevel, Test), Oh.Boxed(Lower));
        }

        /// <summary>
        /// (overhead nou, Pere 2026-12-05) Cara gris fosca (no negra) dins una vora clara fina que no es mou. En enfonsar-se,
        /// entre la vora clara i la tecla queda un marc negre, i la tecla es fa més petita i una mica més fosca. Els textos
        /// no canvien ni de mida ni de lloc.
        /// </summary>
        void DrawOvNew(Graphics g, RectangleF r)
        {
            // forat de la tecla (mida fixa), negre
            var well = RectangleF.Inflate(r, -2.6f, -2.6f);
            using (var wp = Oh.RoundRect(well, 2.2f))
                using (var wb = new SolidBrush(Color.FromArgb(3, 3, 4))) g.FillPath(wb, wp);
            // tecla
            var f = RectangleF.Inflate(well, -0.7f - _depth * 2.4f, -0.7f - _depth * 2.4f);
            int fc = (int)(54 - 16 * _depth);
            using (var fp = Oh.RoundRect(f, 1.8f))
            {
                using (var fb = new LinearGradientBrush(RectangleF.Inflate(f, 0.5f, 0.5f), Color.FromArgb(fc + 4, fc + 7, fc + 10), Color.FromArgb(fc - 8, fc - 6, fc - 4), 90f)) g.FillPath(fb, fp);
                // ombra de dalt quan és enfonsada (la vora del forat li fa ombra)
                if (_depth > 0.01f)
                    using (var ib = new LinearGradientBrush(new RectangleF(f.X, f.Y - 0.5f, f.Width, f.Height * 0.3f + 1f), Color.FromArgb((int)(170 * _depth), 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                    { var st = g.Save(); g.SetClip(fp, CombineMode.Intersect); g.FillRectangle(ib, f.X, f.Y, f.Width, f.Height * 0.3f); g.Restore(st); }
                using (var pe = new Pen(Color.FromArgb((int)(150 - 110 * _depth), 0, 0, 0), 0.5f)) g.DrawPath(pe, fp);
            }
            // vora clara fina (fixa): el petit bisell blanc de la tecla
            using (var rp = Oh.RoundRect(well, 2.2f))
            using (var hb = new LinearGradientBrush(RectangleF.Inflate(well, 0.5f, 0.5f), Color.FromArgb(150, 225, 230, 235), Color.FromArgb(60, 200, 205, 210), 90f))
            using (var pe = new Pen(hb, 0.6f)) g.DrawPath(pe, rp);
            // separador i llegendes: els de la tecla fora, encongits en la mateixa proporció que la tecla quan s'enfonsa
            // (Pere 2026-12-06: un petit canvi, proporcional al marc negre)
            var fr = RectangleF.Inflate(r, -3.3f, -3.3f);
            float fh = fr.Height / 2f, cy = fr.Y + fh, fcx = fr.X + fr.Width / 2f;
            float k = f.Height / fr.Height;
            var lst = g.Save();
            g.TranslateTransform(fcx, cy); g.ScaleTransform(k, k); g.TranslateTransform(-fcx, -cy);
            using (var sep = new Pen(Color.FromArgb(70, 0, 0, 0), 0.6f)) g.DrawLine(sep, fr.X + 2, cy, fr.Right - 2, cy);
            Oh.Legend(g, new RectangleF(fr.X, fr.Y, fr.Width, fh), Upper, UpperColor, Owner.Level(UpperLevel, Test), false, false);
            Oh.Legend(g, new RectangleF(fr.X, cy, fr.Width, fh), Lower, LowerColor, Owner.Level(LowerLevel, Test), LowerBoxed ?? Oh.Boxed(Lower), false);
            g.Restore(lst);
        }
    }

    /// <summary>Polsador gran de FIRE (motor/APU).</summary>
    internal sealed class OhFireButton : OhElement, IOhTestable, IOhSetIndex
    {
        public bool In;
        public float Lit;
        public bool Test { get; set; }
        float _depth;
        public OhFireButton(string id, RectangleF r) { Id = id; Bounds = r; }
        public override int State => In ? 1 : 0;
        // (Fenix, Pere 2026-12-06) en prémer s'enfonsa una mica (−0,5) i després surt del forat (estirat = +1) o torna a
        // repòs (0); el polsador queda enfonsat fins que l'avió confirma el canvi
        float _hold, _held; bool _holdFrom;
        float Target => _hold > 0 ? (Fenix ? -0.5f : 1f) : (In ? 1f : 0f);
        public override bool Animating => Math.Abs(_depth - Target) > 0.001f || _hold > 0;
        public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 10, 10);
        public override void Tick(float dt)
        {
            if (_hold > 0)
            {
                _held += dt; _hold = Math.Max(0, _hold - dt);
                if (In != _holdFrom && _held >= 0.18f) _hold = 0;   // (es veu l'enfonsat abans de sortir / tornar)
            }
            _depth = Approach(_depth, Target, dt * (Fenix ? 7f : 10f));
        }
        /// <summary>Amb simulador (Fenix), el toc només envia l'ordre: el polsador canvia quan l'avió ho confirma (regla d'or).</summary>
        public bool SimConfirmed;
        public override void Tap(PointF p)
        {
            Owner.RaiseCommand(Id, "PUSH");
            if (Fenix) { _hold = 1.2f; _held = 0; _holdFrom = In; }
            if (SimConfirmed && Owner.SimDriven) { Changed(); return; }
            In = !In; Changed();
        }
        /// <summary>Estat llegit del simulador (1 = estirat / disparat).</summary>
        public bool SetIndex(int index) { bool v = index == 1; if (In == v) return false; In = v; return true; }

        /// <summary>(Proposta Fenix) placa vermella fosca amb FIRE / PUSH i dos cargols, sense marc gris.</summary>
        public bool Fenix;
        void DrawFenix(Graphics g)
        {
            float lvl = Owner.Level(Lit, Test);
            float up = Math.Max(0, _depth), dn = Math.Max(0, -_depth);
            // forat de la planxa (mida de repòs): es veu quan el polsador és enfonsat
            using (var hp = Oh.RoundRect(RectangleF.Inflate(Bounds, 0.6f, 0.6f), 3.4f))
            using (var hb = new SolidBrush(Color.FromArgb(8, 6, 6))) g.FillPath(hb, hp);
            // estirat: més gran (cap a l'observador) i amb ombra al voltant; enfonsat: més petit
            float k = 1f + 0.10f * up - 0.06f * dn;
            var b = Bounds; float cxB = b.X + b.Width / 2, cyB = b.Y + b.Height / 2;
            var r = new RectangleF(cxB - b.Width * k / 2, cyB - b.Height * k / 2, b.Width * k, b.Height * k);
            using (var sp = Oh.RoundRect(r, 3f)) Oh.SoftShadow(g, sp, 0.8f + 2.2f * up, 1.2f + 2.4f * up, 1.6f + 3.4f * up, (int)(120 + 90 * up));
            // halo vermell al voltant quan és encès
            if (lvl > 0.02f)
                for (int i = 4; i >= 1; i--)
                    using (var gp = Oh.RoundRect(RectangleF.Inflate(r, i * 1.4f, i * 1.4f), 3f + i))
                    using (var gb = new SolidBrush(Color.FromArgb((int)(22 * lvl), 255, 60, 40))) g.FillPath(gb, gp);
            using (var fp = Oh.RoundRect(r, 3f))
            {
                var top = Oh.Lerp(Color.FromArgb(122, 28, 24), Color.FromArgb(255, 92, 84), lvl);
                var bot = Oh.Lerp(Color.FromArgb(72, 12, 10), Color.FromArgb(232, 40, 34), lvl);
                using (var fb = new LinearGradientBrush(RectangleF.Inflate(r, 0.5f, 0.5f), top, bot, 90f)) g.FillPath(fb, fp);
                // encès: sis bombetes que es veuen a través del vidre (com al Fenix)
                if (lvl > 0.02f)
                {
                    var st = g.Save(); g.SetClip(fp, CombineMode.Intersect);
                    float br = r.Height * 0.26f;
                    foreach (float fx in new[] { 0.2f, 0.5f, 0.8f })
                        foreach (float fy in new[] { 0.3f, 0.72f })
                        {
                            float bx = r.X + r.Width * fx, by = r.Y + r.Height * fy;
                            using var ep = new GraphicsPath(); ep.AddEllipse(bx - br, by - br, br * 2, br * 2);
                            using var pb = new PathGradientBrush(ep) { CenterColor = Color.FromArgb((int)(235 * lvl), 255, 236, 170), SurroundColors = new[] { Color.FromArgb(0, 255, 120, 90) } };
                            g.FillPath(pb, ep);
                        }
                    g.Restore(st);
                }
                if (lvl < 0.98f) Oh.Grain(g, fp);
                using (var hp = new Pen(Color.FromArgb(80, 255, 170, 160), 0.6f)) g.DrawLine(hp, r.X + 3, r.Y + 0.8f, r.Right - 3, r.Y + 0.8f);
                using var pe = new Pen(Color.FromArgb(200, 30, 6, 4), 0.7f); g.DrawPath(pe, fp);
            }
            // rètols: blancs apagat (Pere 2026-12-06); encès, foscos sobre la llum (com al Fenix)
            var txt = Oh.Lerp(Color.FromArgb(232, 230, 226), Color.FromArgb(80, 14, 10), lvl);
            float cx = r.X + r.Width / 2;
            foreach (var (t, fy, fs) in new[] { ("FIRE", 0.42f, 0.42f), ("PUSH", 0.80f, 0.16f) })
            {
                if (lvl < 0.5f) Oh.Text(g, t, cx + 0.3f, r.Y + r.Height * fy + 0.5f, r.Height * fs, Color.FromArgb((int)(120 * (1 - lvl)), 20, 4, 2));
                Oh.Text(g, t, cx, r.Y + r.Height * fy, r.Height * fs, txt);
            }
            // dos cargols de cap pla amb ranura
            float sr = r.Height * 0.075f, sy = r.Y + r.Height * 0.5f;
            foreach (float sx in new[] { r.X + r.Width * 0.09f, r.Right - r.Width * 0.09f })
            {
                var sc = new RectangleF(sx - sr, sy - sr, sr * 2, sr * 2);
                using (var sb2 = new LinearGradientBrush(RectangleF.Inflate(sc, 0.4f, 0.4f), Color.FromArgb(96, 28, 24), Color.FromArgb(40, 8, 6), 60f)) g.FillEllipse(sb2, sc);
                using var e = new Pen(Color.FromArgb(220, 24, 6, 4), 0.45f);
                g.DrawEllipse(e, sc);
                g.DrawLine(e, sx - sr * 0.7f, sy + sr * 0.35f, sx + sr * 0.7f, sy - sr * 0.35f);
            }
        }
        public override void Draw(Graphics g)
        {
            if (Fenix) { DrawFenix(g); return; }
            var r = Bounds;
            using (var sp = Oh.RoundRect(new RectangleF(r.X + 1.5f, r.Y + 2.2f, r.Width, r.Height), 4f))
            using (var sb = new SolidBrush(Color.FromArgb(120, 15, 25, 35))) g.FillPath(sb, sp);
            using (var bp = Oh.RoundRect(r, 4f))
            using (var bb = new LinearGradientBrush(r, Color.FromArgb(96, 100, 104), Color.FromArgb(26, 28, 30), 90f)) g.FillPath(bb, bp);
            float lvl = Owner.Level(Lit, Test);
            var f = RectangleF.Inflate(r, -5f - _depth, -5f - _depth);
            f.Offset(0, _depth * 1.2f);
            using (var fp = Oh.RoundRect(f, 3f))
            {
                using (var fb = new LinearGradientBrush(f, Oh.Lerp(Color.FromArgb(92, 18, 14), Color.FromArgb(255, 70, 40), lvl),
                                                          Oh.Lerp(Color.FromArgb(52, 8, 6), Color.FromArgb(200, 20, 10), lvl), 90f))
                    g.FillPath(fb, fp);
                using var pe = new Pen(Color.FromArgb(30, 6, 4), 0.8f); g.DrawPath(pe, fp);
            }
            var tc = Oh.Lerp(Color.FromArgb(150, 44, 34), Color.FromArgb(255, 236, 220), lvl);
            Oh.Text(g, "FIRE", f.X + f.Width / 2, f.Y + f.Height * 0.43f, f.Height * 0.42f, tc);
            Oh.Text(g, "PUSH", f.X + f.Width / 2, f.Y + f.Height * 0.82f, f.Height * 0.16f, tc);
        }
    }

    /// <summary>Guarda abatible (vermella/grisa) sobre un altre element. S'obre i es tanca animada.</summary>
    internal sealed class OhGuard : OhElement
    {
        public readonly OhElement Inner;
        readonly Color _col; readonly int _centerAlpha;
        public bool Open;
        float _a;

        public OhGuard(OhElement inner, Color col, int centerAlpha)
        {
            Inner = inner; _col = col; _centerAlpha = centerAlpha;
            Id = inner.Id + "_GUARD"; Z = 10; Bounds = G;
        }

        RectangleF? _cover;
        /// <summary>Zona que tapa (null = la tecla). P.ex. la tecla NAV de l'RMP: tecla + el seu LED de sobre.</summary>
        public RectangleF? Cover { get => _cover; set { _cover = value; Bounds = G; } }
        /// <summary>Angle d'obertura (168 = gairebé plana a sobre; la del NAV de l'RMP s'atura 5° abans de quedar dreta).</summary>
        public float OpenDeg = 168f;
        /// <summary>Frontissa a l'esquerra (s'obre cap a l'esquerra; p.ex. la tapa de l'EMER CANC del ToLiss). Per defecte, a dalt.</summary>
        public bool HingeLeft;
        /// <summary>Amagada: només es veu i es toca la tecla de sota (p.ex. tapa que només té un dels avions).</summary>
        public bool Hidden;
        /// <summary>Amb simulador, obrir / tancar només envia l'ordre: la tapa es mou quan l'avió ho confirma (regla d'or).</summary>
        public bool SimConfirmed;
        /// <summary>(Proposta Fenix) tapa de reixa: marc amb una creu de barres al mig.</summary>
        public bool Grid;
        RectangleF G => RectangleF.Inflate(_cover ?? Inner.Bounds, 3.5f, 3.5f);
        /// <summary>
        /// (Pere 2026-12-06) tapa oberta: es toca només on es veu la tapa aixecada (la mida que fa oberta, amb la pestanya),
        /// no tota l'alçada de sobre: abans se sobreposava amb el polsador del damunt
        /// </summary>
        /// <summary>
        /// (Pere 2026-12-07, ToLiss) tapa oberta: la zona per tancar-la fa 3 vegades l'alçada, creixent només cap amunt
        /// (mai cap avall, per no tocar el polsador de sota). Les de frontissa a l'esquerra no canvien.
        /// </summary>
        public bool TallClose;
        /// <summary>
        /// (Pere 2026-12-14) frontissa a l'esquerra (EMER CANC): oberta només se'n veu el cantell i costava de tocar; la zona
        /// per tancar-la creix cap a l'esquerra, només, aquesta fracció de l'amplada (allà no hi ha cap botó)
        /// </summary>
        const float LeftClose = 1.25f;
        RectangleF OpenRect
        {
            get
            {
                var r = OpenRect1;
                if (TallClose && !HingeLeft) r = RectangleF.FromLTRB(r.Left, r.Top - 2f * r.Height, r.Right, r.Bottom);
                // (Pere 2026-12-14) tapes de FIRE: el doble d'alçada, cap amunt; als costats, només la tapa (tocava els AGENT)
                if (FireFrame) r = RectangleF.FromLTRB(G.Left, r.Top - r.Height, G.Right, r.Bottom);
                return r;
            }
        }
        RectangleF OpenRect1
        {
            get
            {
                var g = G;
                double th = OpenDeg * Math.PI / 180.0;
                float c = (float)Math.Cos(th), s = (float)Math.Sin(th);
                float tab = FireFrame ? 17f * Math.Abs(c) : 3f;   // pestanya (la dels FIRE s'escurça amb l'angle)
                if (HingeLeft)
                {
                    float hh = g.Height * (1f + 0.12f * s), y0 = g.Top + (g.Height - hh) / 2f;
                    float x0 = c < 0 ? g.Left + g.Width * c - tab : g.Left;
                    return RectangleF.FromLTRB(Math.Min(x0 - 1, g.Left - g.Width * LeftClose), y0, c < 0 ? g.Left : g.Left + g.Width * c, y0 + hh);
                }
                float w = g.Width * (1f + 0.12f * s), xl = g.X + (g.Width - w) / 2f;
                return c < 0 ? RectangleF.FromLTRB(xl, g.Top + g.Height * c - tab - 1, xl + w, g.Top)
                             : RectangleF.FromLTRB(xl, g.Top, xl + w, g.Top + g.Height * c + tab);
            }
        }

        public override RectangleF DirtyBounds
        {
            get
            {
                var g = G;
                if (HingeLeft) { float mh = g.Height * 0.14f + 4f; return RectangleF.FromLTRB(g.Left - g.Width * LeftClose - 6, g.Top - mh, Math.Max(g.Right + 5, ClosedRect.Right + 3), g.Bottom + mh); }
                float m = g.Width * 0.14f + 4f;
                // (inclou l'àrea tancada, un 20% més avall: si no, en tancar-la el perímetre de l'àrea no es repintava a baix)
                return RectangleF.FromLTRB(g.Left - m, g.Top - g.Height - 6 - (FireFrame ? 22 : 0), g.Right + m, Math.Max(g.Bottom + 5 + (FireFrame ? 22 : 0), ClosedRect.Bottom + 3));
            }
        }
        public override int State => Open ? 1 : 0;
        /// <summary>
        /// (Pere 2026-12-06) tapa tancada: es toca a tota la tapa i un 20% més cap avall (de natural s'obre des de baix;
        /// les de frontissa a l'esquerra, un 20% més cap a la dreta)
        /// </summary>
        RectangleF ClosedRect
        {
            get
            {
                var g = G;
                return HingeLeft ? RectangleF.FromLTRB(g.Left, g.Top, g.Right + g.Width * 0.2f, g.Bottom)
                                 : RectangleF.FromLTRB(g.Left, g.Top, g.Right, g.Bottom + g.Height * 0.2f);
            }
        }
        public override bool HitTest(PointF p) => Inner.HitTest(p) || (!Hidden && (_a > 0.5f ? OpenRect.Contains(p) : ClosedRect.Contains(p)));
        public override IEnumerable<RectangleF> HitAreas
        {
            get
            {
                if (Hidden) { foreach (var r in Inner.HitAreas) yield return r; yield break; }
                if (_a <= 0.5f) { yield return ClosedRect; yield break; }
                foreach (var r in Inner.HitAreas) yield return r;
                yield return OpenRect;
            }
        }
        public override bool Animating => Math.Abs(_a - (Open ? 1 : 0)) > 0.001f;
        public override void Tick(float dt) => _a = Approach(_a, Open ? 1 : 0, dt * 3.4f);

        /// <summary>
        /// (Pere 2026-12-07) polsador que es manté amb el dit (Hold) dins la tapa oberta: el dit arriba al de dins
        /// (si no, no s'enfonsava ni enviava DOWN / UP)
        /// </summary>
        bool _innerPress;
        public override void PressStart(PointF p)
        {
            if (!(Hidden || _a > 0.5f) || !Inner.HitTest(p)) return;
            if (!Hidden && OpenDeg < 90f && OpenRect.Contains(p)) return;   // (allà es toca la tapa)
            _innerPress = true; Inner.PressStart(p);
            if (Inner.Animating) Owner.NotifyChanged(Inner);   // (s'anima el de dins: la tapa no és la que s'enfonsa)
        }
        public override void PressEnd() { if (!_innerPress) return; _innerPress = false; Inner.PressEnd(); }

        public override void Tap(PointF p)
        {
            if (Hidden) { Inner.Tap(p); return; }
            // (v2) també les tapes del pedestal que el v2 publica (NAV de l'RMP): el pedestal no es reconstrueix per avió
            bool wait = (SimConfirmed || (A320OverheadControl.OvhdSim == 4 && A320OverheadControl.IniSimGuards.Contains(Inner.Id))) && Owner.SimDriven;
            if (!Open) { Owner.RaiseCommand(Id, "OPEN"); if (!wait) { Open = true; Changed(); } return; }
            // (Pere 2026-12-06) oberta a menys de 90° la tapa queda per sobre de la part de dalt de la tecla: tocar on es veu
            // la tapa la tanca (la resta de la tecla, la prem)
            bool onCover = OpenDeg < 90f ? OpenRect.Contains(p) : OpenRect.Contains(p) && !Inner.HitTest(p);
            if (onCover) { Owner.RaiseCommand(Id, "CLOSE"); if (!wait) { Open = false; Changed(); } return; }
            Inner.Tap(p);
        }

        public override void Draw(Graphics g)
        {
            Inner.Draw(g);
            if (Hidden) return;
            var gr = G;
            if (HingeLeft)
            {
                // la mateixa tapa (frontissa a dalt) dibuixada girada −90°: el cantell de dalt queda a l'esquerra
                var st = g.Save();
                float cx = gr.X + gr.Width / 2f, cy = gr.Y + gr.Height / 2f;
                g.TranslateTransform(cx, cy); g.RotateTransform(-90f); g.TranslateTransform(-cx, -cy);
                DrawCover(g, new RectangleF(cx - gr.Height / 2f, cy - gr.Width / 2f, gr.Height, gr.Width));
                g.Restore(st);
                return;
            }
            DrawCover(g, gr);
        }

        void DrawCover(Graphics g, RectangleF gr)
        {
            double th = _a * OpenDeg * Math.PI / 180.0;
            float c = (float)Math.Cos(th), s = (float)Math.Sin(th);
            float w = gr.Width * (1f + 0.12f * s);
            float x = gr.X + (gr.Width - w) / 2f;
            RectangleF cover = c >= 0
                ? new RectangleF(x, gr.Top, w, Math.Max(0.6f, gr.Height * c))
                : new RectangleF(x, gr.Top + gr.Height * c, w, -gr.Height * c);
            bool underside = c < 0;
            var col = underside ? Oh.Shade(_col, 0.62f) : _col;
            if (FireFrame) { DrawFireFrame(g, gr, cover, c, s, col); return; }

            // ombra projectada
            using (var sp = Oh.RoundRect(new RectangleF(cover.X + 1.5f + 2.5f * s, cover.Y + 2f, cover.Width, cover.Height), 3f))
            using (var sb = new SolidBrush(Color.FromArgb(70, 10, 15, 20))) g.FillPath(sb, sp);

            using (var path = Oh.RoundRect(cover, 3f))
            {
                using (var cb = new SolidBrush(Color.FromArgb(_centerAlpha, col))) g.FillPath(cb, path);
                float fw = Math.Min(3.6f, Math.Min(cover.Width, cover.Height) / 3f);
                using (var fp = new Pen(col, fw) { Alignment = PenAlignment.Inset }) g.DrawPath(fp, path);
                using (var hp = new Pen(Color.FromArgb(120, 255, 255, 255), 0.7f)) g.DrawLine(hp, cover.X + 3, cover.Y + 1.2f, cover.Right - 3, cover.Y + 1.2f);
                // (proposta Fenix) tapa de reixa: creu de barres al mig; també oberta, vista de sota en perspectiva (Pere 2026-12-05)
                if (Grid && cover.Height > 6f)
                    using (var gp = new Pen(col, fw * 0.75f))
                    {
                        g.DrawLine(gp, cover.X + cover.Width / 2f, cover.Y + fw, cover.X + cover.Width / 2f, cover.Bottom - fw);
                        g.DrawLine(gp, cover.X + fw, cover.Y + cover.Height / 2f, cover.Right - fw, cover.Y + cover.Height / 2f);
                    }
            }
            // pestanya per aixecar-la
            float tabW = gr.Width * 0.34f, tabH = 4f;
            float tabY = c >= 0 ? cover.Bottom - 1 : cover.Top - tabH + 1;
            if (Math.Abs(c) > 0.25f)
                using (var tb = new SolidBrush(col)) g.FillRectangle(tb, gr.X + (gr.Width - tabW) / 2f, tabY, tabW, tabH);
            // frontissa
            using (var hb = new SolidBrush(Color.FromArgb(48, 52, 56))) g.FillRectangle(hb, gr.X + 1, gr.Top - 1.6f, gr.Width - 2, 3.2f);
        }

        /// <summary>
        /// (Proposta Fenix) tapa dels FIRE: marc vermell amb finestra (es veu la placa de sota), eix negre de la frontissa a la
        /// barra de dalt i pestanya amb forat a sota. G = el marc; la finestra és la tecla una mica més gran.
        /// </summary>
        public bool FireFrame;
        void DrawFireFrame(Graphics g, RectangleF gr, RectangleF cover, float c, float s, Color col)
        {
            // y del marc pla (gr) → y de la tapa girada (cover); de cap per avall quan passa de 90°
            float My(float y) => c >= 0 ? cover.Top + (y - gr.Top) / gr.Height * cover.Height : cover.Bottom - (y - gr.Top) / gr.Height * cover.Height;
            float sx = cover.Width / gr.Width;
            float Mx(float x) => cover.X + (x - gr.X) * sx;
            var win0 = RectangleF.Inflate(Inner.Bounds, 1.2f, 1.2f);
            float wy0 = My(win0.Top), wy1 = My(win0.Bottom);
            var win = RectangleF.FromLTRB(Mx(win0.Left), Math.Min(wy0, wy1), Mx(win0.Right), Math.Max(wy0, wy1));
            // pestanya: trapezi arrodonit sota el marc, amb un forat
            float tw = gr.Width * 0.31f, tb = gr.Width * 0.18f, th = 17f;
            float tcx = gr.X + gr.Width / 2;
            using var tab = new GraphicsPath();
            if (Math.Abs(c) > 0.2f)
            {
                float y0 = My(gr.Bottom - 1), y1 = My(gr.Bottom + th);
                tab.AddPolygon(new[] { new PointF(Mx(tcx - tw / 2), y0), new PointF(Mx(tcx + tw / 2), y0), new PointF(Mx(tcx + tb / 2), y1), new PointF(Mx(tcx - tb / 2), y1) });
            }
            using var ring = new GraphicsPath(FillMode.Alternate);
            ring.AddPath(Oh.RoundRect(cover, 3f), false);
            if (win.Height > 1f) ring.AddPath(Oh.RoundRect(win, 2f), false);
            // ombra projectada
            // (l'ombra respecta la finestra: abans la omplia i el FIRE de sota es veia enfosquit; tab buida a prop dels 90°)
            Oh.SoftShadow(g, ring, 1.5f + 2.5f * s, 2.2f, 2.6f, 140);
            if (tab.PointCount > 0) Oh.SoftShadow(g, tab, 1.5f + 2.5f * s, 2.2f, 2.6f, 140);
            var bounds = RectangleF.Union(cover, tab.PointCount > 0 ? tab.GetBounds() : cover);
            using (var fb = new LinearGradientBrush(RectangleF.Inflate(bounds, 0.5f, 0.5f), Oh.Lerp(col, Color.White, 0.08f), Oh.Shade(col, 0.66f), 90f))
            {
                g.FillPath(fb, ring);
                if (tab.PointCount > 0) g.FillPath(fb, tab);
            }
            Oh.Grain(g, ring);
            using (var ep = new Pen(Color.FromArgb(200, 70, 10, 8), 0.6f))
            {
                g.DrawPath(ep, ring);
                if (tab.PointCount > 0) g.DrawPath(ep, tab);
            }
            if (tab.PointCount > 0)
            {
                float hy = My(gr.Bottom + th * 0.5f), hr = Math.Abs(My(gr.Bottom + 3.2f) - My(gr.Bottom));
                using var hb = new SolidBrush(Color.FromArgb(24, 18, 18)); g.FillEllipse(hb, Mx(tcx) - 2.6f, hy - hr, 5.2f, hr * 2);
            }
            using (var hp = new Pen(Color.FromArgb(110, 255, 190, 180), 0.6f)) g.DrawLine(hp, cover.X + 3, cover.Y + 1, cover.Right - 3, cover.Y + 1);
            // eix negre de la frontissa a la barra de dalt
            float ry0 = My(gr.Top + 2.6f), ry1 = My(gr.Top + 6.6f);
            var rod = RectangleF.FromLTRB(Mx(gr.X + gr.Width * 0.27f), Math.Min(ry0, ry1), Mx(gr.Right - gr.Width * 0.27f), Math.Max(ry0, ry1));
            if (rod.Height > 0.6f)
                using (var rb = new LinearGradientBrush(RectangleF.Inflate(rod, 0.5f, 0.5f), Color.FromArgb(70, 72, 76), Color.FromArgb(8, 8, 10), 90f))
                using (var rp = Oh.RoundRect(rod, Math.Min(2f, rod.Height / 2)))
                    g.FillPath(rb, rp);
        }
    }

    /// <summary>Arrow: només una fletxa allargada sense base rodona (selectors GPS / RUN del rellotge).</summary>
    internal enum KnobStyle { Pointer, Round, Fluted, Arrow, Dual }

    /// <summary>Rotatiu amb posicions discretes. Tocar la meitat esquerra = gira a l'esquerra; dreta = a la dreta.</summary>
    internal sealed class OhKnob : OhElement, IOhAutoZones
    {
        readonly float _cx, _cy, _r; readonly float[] _angles;
        public int Index; public bool Wrap; public KnobStyle Style;
        float _ang;
        /// <summary>
        /// Zones de toc grans (en radis; 0 = només el rotatiu): mig ample, alçada per sobre i per sota del centre.
        /// Meitat esquerra = un pas enrere, meitat dreta = un pas endavant.
        /// </summary>
        public float ZoneHalfWidth, ZoneUp, ZoneDown;
        /// <summary>Tres zones en lloc de dues: − (terç esquerre), PUSH (terç del mig, envia "PUSH") i + (terç dret).</summary>
        public bool PushZone;
        /// <summary>
        /// Quatre zones (rotatiu doble de l'RMP): a dalt − / + dels enters (més grans), a baix − / + dels decimals, totes a partir
        /// del centre. Envia "DEC" / "INC" (enters) i "DEC_FINE" / "INC_FINE" (decimals). Mides en radis.
        /// </summary>
        public bool DualZones; public float IntHalfW = 1.43f, IntUp = 1.43f, DecHalfW = 1.155f, DecDown = 1.1f;   // (Pere: un 10% més grans)
        /// <summary>(DualZones) pas fet: direcció (−1 / +1) i si és dels decimals (per actualitzar la pantalla sense simulador).</summary>
        public Action<int, bool>? OnStep;
        RectangleF ZIntL => RectangleF.FromLTRB(_cx - _r * IntHalfW, _cy - _r * IntUp, _cx, _cy);
        RectangleF ZIntR => RectangleF.FromLTRB(_cx, _cy - _r * IntUp, _cx + _r * IntHalfW, _cy);
        RectangleF ZDecL => RectangleF.FromLTRB(_cx - _r * DecHalfW, _cy, _cx, _cy + _r * DecDown);
        RectangleF ZDecR => RectangleF.FromLTRB(_cx, _cy, _cx + _r * DecHalfW, _cy + _r * DecDown);
        RectangleF Zone => RectangleF.FromLTRB(_cx - _r * ZoneHalfWidth, _cy - _r * ZoneUp, _cx + _r * ZoneHalfWidth, _cy + _r * ZoneDown);
        float PushHalf => _r * ZoneHalfWidth / 3f;
        public override bool HitTest(PointF p) => DualZones ? ZIntL.Contains(p) || ZIntR.Contains(p) || ZDecL.Contains(p) || ZDecR.Contains(p) : ZoneHalfWidth > 0 ? Zone.Contains(p) : AutoZone.Contains(p);
        // ── zones automàtiques (rotatius sense zones pròpies) ──
        bool IOhAutoZones.AutoEnabled => !DualZones && ZoneHalfWidth <= 0;
        PointF IOhAutoZones.ZCenter => new(_cx, _cy);
        float IOhAutoZones.ZHeight => _r * 2 + 6;
        float IOhAutoZones.ZMinHalf => _r + 3;
        public float AutoHalfW { get; set; }
        /// <summary>Les dues zones juntes: alçada del rotatiu (+3 per banda) i, cada meitat, tan ampla com alta si no toca res.</summary>
        RectangleF AutoZone { get { float h = _r + 3, w = AutoHalfW > 0 ? AutoHalfW : h; return RectangleF.FromLTRB(_cx - w, _cy - h, _cx + w, _cy + h); } }
        public override IEnumerable<RectangleF> HitAreas
        {
            get
            {
                if (DualZones) { yield return ZIntL; yield return ZIntR; yield return ZDecL; yield return ZDecR; yield break; }
                if (ZoneHalfWidth <= 0)
                {
                    // (Pere 2026-12-03: tot rotatiu té com a mínim dues zones, quadrades si no xoquen amb res) esquerra = un
                    // pas enrere, dreta = un pas endavant (com fa Tap)
                    var b = AutoZone;
                    yield return RectangleF.FromLTRB(b.Left, b.Top, _cx, b.Bottom);
                    yield return RectangleF.FromLTRB(_cx, b.Top, b.Right, b.Bottom);
                    yield break;
                }
                var z = Zone;
                if (PushZone)
                {
                    yield return RectangleF.FromLTRB(z.Left, z.Top, _cx - PushHalf, z.Bottom);            // −
                    yield return RectangleF.FromLTRB(_cx - PushHalf, z.Top, _cx + PushHalf, z.Bottom);    // PUSH
                    yield return RectangleF.FromLTRB(_cx + PushHalf, z.Top, z.Right, z.Bottom);           // +
                    yield break;
                }
                yield return RectangleF.FromLTRB(z.Left, z.Top, _cx, z.Bottom);    // −
                yield return RectangleF.FromLTRB(_cx, z.Top, z.Right, z.Bottom);   // +
            }
        }
        public override int ZoneSign(int index) => DualZones ? (index % 2 == 0 ? -1 : 1) : ZoneHalfWidth <= 0 ? (index == 0 ? -1 : 1) : PushZone ? (index == 0 ? -1 : index == 2 ? 1 : 0) : (index == 0 ? -1 : 1);
        public OhKnob(string id, float cx, float cy, float r, int index, float[] angles, KnobStyle style)
        {
            Id = id; _cx = cx; _cy = cy; _r = r; _angles = angles; Index = index; Style = style;
            _ang = angles[index];
            Bounds = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        }
        public override int State => Index;
        /// <summary>Posició amb molla (p.ex. RST del rellotge): en arribar-hi, torna sola a MomentaryReturn al cap d'un moment.</summary>
        public int MomentaryIndex = -1, MomentaryReturn = -1;
        /// <summary>Molla als dos costats (p.ex. RUD TRIM): qualsevol posició que no sigui MomentaryReturn hi torna sola.</summary>
        public bool SpringCenter;
        float _momT;
        /// <summary>
        /// (A320neo v2, 2026-12-14) Rotatiu amb més posicions que marques té l'escala: angle llegit del simulador (null = el de la
        /// posició Index) i cada toc envia "INC" / "DEC" (un pas com el de la cabina); el pom només gira quan l'avió ho confirma.
        /// </summary>
        float? _simAng;
        public bool SetAngle(float a) { if (_simAng is float o && Math.Abs(o - a) < 0.05f) return false; _simAng = a; return true; }
        float TargetAng => _simAng ?? _angles[Index];
        public override bool Animating => Math.Abs(_ang - TargetAng) > 0.05f || Math.Abs(_fine - _fineT) > 0.05f || _momT > 0 || _pushT > 0 || _rpDir != 0;
        // (Dual) el pom petit (decimals) gira pel seu compte; tots dos més a poc a poc perquè es vegi girar l'estriat (Pere)
        float _fine, _fineT;
        public override void Tick(float dt)
        {
            RepeatTick();
            float sp = Style == KnobStyle.Dual ? 90f : 600f;   // (estries de 3,6°: menys de mitja estria per fotograma, si no sembla que giri al revés)
            _ang = Approach(_ang, TargetAng, dt * sp);
            _fine = Approach(_fine, _fineT, dt * sp);
            if (_pushT > 0) _pushT = Math.Max(0, _pushT - dt);
            if (_momT > 0 && (_momT -= dt) <= 0 && (Index == MomentaryIndex || (SpringCenter && Index != MomentaryReturn)) && MomentaryReturn >= 0)
            {
                Index = MomentaryReturn;
                Owner.RaiseCommand(Id, "POS:" + Index);
                Changed();
            }
        }
        // la cua del rotatiu pot sobresortir de la base (fins a Outer radis): cal repintar aquesta zona en girar
        public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, _r * (Outer - 1f) + 5, _r * (Outer - 1f) + 5);

        /// <summary>Envia "INC" / "DEC" (girar un pas) en lloc de "POS:n" (rotatius sense posicions, p.ex. BARO de l'ISIS).</summary>
        public bool SendSteps;
        float _pushT;   // efecte de prémer el pom (zona PUSH): s'empetiteix durant mig segon
        public override void Tap(PointF p)
        {
            if (PushZone && Math.Abs(p.X - _cx) < PushHalf) { Owner.RaiseCommand(Id, "PUSH"); _pushT = 0.5f; Changed(); return; }
            int dir = p.X < _cx ? -1 : 1;
            if (DualZones)
            {
                if (_rpSkip) { _rpSkip = false; return; }   // ja ha anat sumant mentre es mantenia el dit
                DualStep(dir, p.Y >= _cy);                   // a dalt enters, a baix decimals
                return;
            }
            if (_simAng != null && Owner.SimDriven) { Owner.RaiseCommand(Id, dir > 0 ? "INC" : "DEC"); return; }
            if (SendSteps) Owner.RaiseCommand(Id, dir > 0 ? "INC" : "DEC");
            int ni = Index + dir;
            if (Wrap) ni = (ni + _angles.Length) % _angles.Length;
            else ni = Math.Clamp(ni, 0, _angles.Length - 1);
            if (ni == Index) return;
            // REGLA D'OR: amb simulador, el rotatiu només gira quan l'avió confirma la posició (excepte les posicions amb molla)
            if (Owner.SimDriven && !SendSteps && !(ni == MomentaryIndex || (SpringCenter && ni != MomentaryReturn))) { Owner.RaiseCommand(Id, "POS:" + ni); return; }
            if (Wrap && Math.Abs(_angles[ni] - _ang) > 180) _ang += _angles[ni] > _ang ? 360 : -360;
            Index = ni;
            if (ni == MomentaryIndex || (SpringCenter && ni != MomentaryReturn)) _momT = 0.5f;   // posició amb molla: hi és mig segon i torna sola
            if (!SendSteps) Owner.RaiseCommand(Id, "POS:" + ni);   // posició nova cap a l'avió
            Changed();
        }
        /// <summary>(DualZones) Un pas: ordre cap a l'avió, pantalla sense simulador i gir del rotatiu.</summary>
        void DualStep(int dir, bool fine)
        {
            Owner.RaiseCommand(Id, (dir > 0 ? "INC" : "DEC") + (fine ? "_FINE" : ""));
            OnStep?.Invoke(dir, fine);
            if (fine) { _fineT += dir * 30f; Changed(); return; }   // decimals: només el pom petit
            int di = (Index + dir + _angles.Length) % _angles.Length;
            if (Math.Abs(_angles[di] - _ang) > 180) _ang += _angles[di] > _ang ? 360 : -360;
            Index = di; Changed();
        }
        // (DualZones) mantenint el dit a una zona més de 0,6 s: passos seguits, 10 per segon, fins que s'aixeca (com el HDG,
        // el SPD… del FCU). Temps real, no dt.
        static readonly System.Diagnostics.Stopwatch s_rpClock = System.Diagnostics.Stopwatch.StartNew();
        int _rpDir; bool _rpFine, _rpSkip; double _rpStart; int _rpDone;
        const double RpDelay = 0.6, RpRate = 10;
        public override void PressStart(PointF p)
        {
            _rpDir = 0;
            if (!DualZones || !HitTest(p)) return;
            _rpDir = p.X < _cx ? -1 : 1; _rpFine = p.Y >= _cy; _rpStart = s_rpClock.Elapsed.TotalSeconds; _rpDone = 0; _rpSkip = false;
        }
        public override void PressEnd() { if (_rpDone > 0) _rpSkip = true; _rpDir = 0; }
        void RepeatTick()
        {
            if (_rpDir == 0) return;
            double t = s_rpClock.Elapsed.TotalSeconds - _rpStart - RpDelay;
            if (t < 0) return;
            int due = 1 + (int)Math.Floor(t * RpRate);
            while (_rpDone < due) { _rpDone++; DualStep(_rpDir, _rpFine); }
        }

        /// <summary>Posició llegida del simulador (sense enviar cap ordre). Retorna true si ha canviat.</summary>
        public bool SetIndex(int ni)
        {
            ni = Math.Clamp(ni, 0, _angles.Length - 1);
            if (ni == Index) return false;
            if (Wrap && Math.Abs(_angles[ni] - _ang) > 180) _ang += _angles[ni] > _ang ? 360 : -360;
            Index = ni;
            return true;
        }

        // ─── Rotatiu 3D calculat per píxel (sense PNG) ───
        // Model validat a la pàgina "Rotatiu A320": base rodona plana de plàstic blanc trencat (cantell recte
        // amb un arrodoniment mínim) + cos rectangular de cantells arrodonits que acaba en fletxa cap a la
        // selecció. La fletxa baixa en rampa i té els flancs inclinats; la cua és un arc concèntric amb la base
        // que en sobresurt una mica. Indicador blanc amb contorn negre pintat sobre la superfície fins a la
        // punta. Per a cada píxel: alçada → normal → llum (difusa + especular suau), llum fixa a dalt-esquerra.
        Bitmap? _cache;
        float _cacheAng = float.NaN, _cacheScale;

        // Paràmetres del model (els mateixos noms i valors que el requadre de la pàgina web)
        const float KAmplada = 0.44f;     // amplada (mitja amplada del cos)
        const float KFletxa = -0.28f;     // espatlla on comença la fletxa
        const float KPunta = -0.87f;      // punta de la fletxa (abans d'arrodonir)
        const float KPendent = 0.60f;     // pendent de la rampa de la fletxa
        const float KCua = 1.10f;         // radi de l'arc de la cua
        const float KVoraBase = 0.03f;    // arrodoniment de la vora de la base
        const float KArrodon = 0.13f;     // arrodoniment dels cantells del cos
        const float KBlanc = 0.35f;       // 0 = blanc trencat agrisat, 1 = blanc
        const float KBrillantor = 1.00f;  // brillantor general del plàstic

        const float Outer = 1.32f;        // zona dibuixada en radis de la base (la cua en pot sobresortir)
        const float BaseH = 0.20f;
        static readonly PointF[] BodyPoly =
        {
            new(-KAmplada, 1.4f), new(KAmplada, 1.4f), new(KAmplada, KFletxa), new(0f, KPunta), new(-KAmplada, KFletxa)
        };

        static float Smooth(float e0, float e1, float x)
        {
            float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3 - 2 * t);
        }

        // Distància amb signe a un polígon (negatiu a dins)
        static float SdPoly(float px, float py, PointF[] V)
        {
            float d = (px - V[0].X) * (px - V[0].X) + (py - V[0].Y) * (py - V[0].Y), s = 1f;
            for (int i = 0, j = V.Length - 1; i < V.Length; j = i, i++)
            {
                float ex = V[j].X - V[i].X, ey = V[j].Y - V[i].Y;
                float wx = px - V[i].X, wy = py - V[i].Y;
                float t = Math.Clamp((wx * ex + wy * ey) / (ex * ex + ey * ey), 0f, 1f);
                float bx = wx - ex * t, by = wy - ey * t;
                d = Math.Min(d, bx * bx + by * by);
                bool c1 = py >= V[i].Y, c2 = py < V[j].Y, c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * MathF.Sqrt(d);
        }

        // Intersecció suau (cantells arrodonits també on els costats es troben amb l'arc de la cua)
        static float SMax(float a, float b, float k)
        {
            float h = Math.Clamp(0.5f - 0.5f * (b - a) / k, 0f, 1f);
            return a * h + b * (1 - h) + k * h * (1 - h);
        }

        static float SdBody(float u, float v) =>
            SMax(SdPoly(u, v, BodyPoly) - KArrodon, MathF.Sqrt(u * u + v * v) - KCua, Math.Max(0.02f, KArrodon));

        /// <summary>Alçada (unitats del radi) i material. mat: 0 fora, 1 base, 2 cos, 3 indicador blanc, 4 contorn negre.</summary>
        static float KnobHeight(float u, float v, out int mat)
        {
            float d = MathF.Sqrt(u * u + v * v);
            mat = 0;
            float h = 0f;
            if (d <= 1.0f)
            {
                const float be = KVoraBase;
                if (be > 0.001f && d > 1 - be) { float x = d - (1 - be); h = BaseH - be + MathF.Sqrt(Math.Max(0f, be * be - x * x)); }
                else h = BaseH;
                mat = 1;
            }
            float sd = SdBody(u, v);
            if (sd < 0)
            {
                float tipExt = KPunta - KArrodon;
                float f = Smooth(0f, 1f, (KFletxa + 0.10f - v) / Math.Max(0.05f, KFletxa + 0.10f - tipExt));
                float bevel = 0.16f + KPendent * 0.34f * f;
                float t = Math.Min(1f, -sd / bevel);
                float hb = BaseH + 0.42f * MathF.Sqrt(1f - (1f - t) * (1f - t)) * (1f - KPendent * 0.65f * f);
                if (hb > h) { h = hb; mat = 2; }
                if (mat == 2 && v < -0.18f)
                {
                    float au = Math.Abs(u);
                    if (au < 0.026f && v < -0.21f) mat = 3;
                    else if (au < 0.05f) mat = 4;
                }
            }
            return h;
        }

        Bitmap RenderKnob(float pxScale)
        {
            int R = Math.Max(4, (int)MathF.Ceiling(_r * pxScale));
            int size = (int)MathF.Ceiling(R * Outer * 2 + 2);
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            var px = new int[size * size];
            double ar = _ang * Math.PI / 180.0;
            float ca = (float)Math.Cos(ar), sa = (float)Math.Sin(ar);
            float inv = 1f / R;
            float lx = -0.48f, ly = -0.62f, lz = 0.62f;
            float ln = MathF.Sqrt(lx * lx + ly * ly + lz * lz); lx /= ln; ly /= ln; lz /= ln;
            float hx = lx, hy = ly, hz = lz + 1f;
            float hn = MathF.Sqrt(hx * hx + hy * hy + hz * hz); hx /= hn; hy /= hn; hz /= hn;
            float lu = ca * lx + sa * ly, lv = -sa * lx + ca * ly;

            static float White(float c) => (c + (252f - c) * KBlanc) * KBrillantor;
            float bR = White(206), bG = White(203), bB = White(195);     // cos
            float sR = White(192), sG = White(190), sB = White(184);     // base

            float H(float wx, float wy, out int m)
            {
                float u = (ca * wx + sa * wy) * inv, v = (-sa * wx + ca * wy) * inv;
                return KnobHeight(u, v, out m);
            }

            float c0 = size / 2f;
            // files en paral·lel (cada fila escriu píxels diferents)
            Parallel.For(0, size, y => {
                for (int x = 0; x < size; x++)
                {
                    float wx = x + 0.5f - c0, wy = y + 0.5f - c0;
                    float dist = MathF.Sqrt(wx * wx + wy * wy) * inv;
                    if (dist > Outer) continue;
                    H(wx, wy, out int mat);
                    if (mat == 0) continue;
                    float gx = (H(wx + 1, wy, out _) - H(wx - 1, wy, out _)) * 0.5f * R;
                    float gy = (H(wx, wy + 1, out _) - H(wx, wy - 1, out _)) * 0.5f * R;
                    float nx = -gx, ny = -gy, nz = 1f;
                    float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); nx /= nn; ny /= nn; nz /= nn;
                    float diff = Math.Max(0f, nx * lx + ny * ly + nz * lz);
                    float spec = MathF.Pow(Math.Max(0f, nx * hx + ny * hy + nz * hz), 24f);

                    float ar0, ag0, ab0, specK;
                    if (mat == 3) { ar0 = 250; ag0 = 250; ab0 = 246; specK = 0.10f; }
                    else if (mat == 4) { ar0 = 22; ag0 = 22; ab0 = 22; specK = 0.04f; }
                    else if (mat == 2) { ar0 = bR; ag0 = bG; ab0 = bB; specK = 0.20f; }
                    else { ar0 = sR; ag0 = sG; ab0 = sB; specK = 0.10f; }

                    float u = (ca * wx + sa * wy) * inv, v = (-sa * wx + ca * wy) * inv;
                    float sdHere = SdBody(u, v);
                    float shade = 0.36f + 0.78f * diff;
                    if (mat == 1)
                    {
                        shade *= 0.55f + 0.45f * Smooth(0f, 0.14f, sdHere);
                        if (SdBody(u + lu * 0.16f, v + lv * 0.16f) < 0) shade *= 0.62f;
                    }
                    float r = ar0 * shade + 255f * specK * spec;
                    float gg = ag0 * shade + 255f * specK * spec;
                    float bb = ab0 * shade + 255f * specK * spec;
                    // vora antialiasada: la de la base o la del cos (on la cua sobresurt)
                    float alpha = Math.Max(Math.Clamp((1.0f - dist) * R + 0.5f, 0f, 1f), Math.Clamp(-sdHere * R + 0.5f, 0f, 1f));
                    int A = (int)(alpha * 255f);
                    int Rr = (int)(Math.Clamp(r, 0, 255) * alpha), Gg = (int)(Math.Clamp(gg, 0, 255) * alpha), Bb = (int)(Math.Clamp(bb, 0, 255) * alpha);
                    px[y * size + x] = (A << 24) | (Rr << 16) | (Gg << 8) | Bb;
                }
            });
            var data = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(px, 0, data.Scan0, px.Length);
            bmp.UnlockBits(data);
            return bmp;
        }

        // ─── Rotatiu estriat (OVHD INTEG LT), model validat a la pàgina de proposta ───
        // Base cilíndrica plana blanca (FlBase × el radi nominal, arriba a tocar de l'arc amb fletxa) + cos
        // estriat lleugerament cònic amb les estries fins a dalt + línia del dial blanca amb contorn negre del
        // centre de la cara del davant fins a la vora de la base.
        const float FlBase = 1.16f;       // diàmetre de la base respecte al radi nominal del rotatiu
        const float FlBodyR = 0.80f / FlBase, FlBaseH = 0.20f, FlTopH = 0.64f, FlDepth = 0.075f, FlEdge = 0.025f;
        const int FlFlutes = 16;          // estries
        const float FlConic = 0.38f;      // conicitat
        const float FlBright = 1.00f;     // brillantor

        static float FlutedHeight(float u, float v, out int mat, out float r)
        {
            r = MathF.Sqrt(u * u + v * v);
            mat = 0;
            if (r > 1.0f) return 0f;
            float h = r > 1 - FlEdge ? FlBaseH - FlEdge + MathF.Sqrt(Math.Max(0f, FlEdge * FlEdge - (r - 1 + FlEdge) * (r - 1 + FlEdge))) : FlBaseH;
            mat = 1;
            float phi = MathF.Atan2(u, -v);
            float groove = MathF.Pow(0.5f + 0.5f * MathF.Cos(FlFlutes * phi), 3f);
            float q = r / (1 - FlDepth * groove);
            float rt = FlBodyR * (1 - FlConic * 0.45f);
            float hb = -1f;
            if (q <= rt) hb = FlTopH;
            else if (q <= FlBodyR) hb = FlTopH - (FlTopH - FlBaseH) * ((q - rt) / Math.Max(0.005f, FlBodyR - rt));
            if (hb > 0 && q > rt - 0.03f && q <= rt) hb -= 0.03f * Smooth(rt - 0.03f, rt, q);
            if (hb > h) { h = hb; mat = 2; }
            if (v < 0.015f)
            {
                float au = Math.Abs(u);
                if (au < 0.028f) mat = 3; else if (au < 0.05f) mat = 4;
            }
            return h;
        }

        Bitmap RenderFluted(float pxScale)
        {
            int R = Math.Max(4, (int)MathF.Ceiling(_r * FlBase * pxScale));
            int size = R * 2 + 4;
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            var px = new int[size * size];
            double ar = _ang * Math.PI / 180.0;
            float ca = (float)Math.Cos(ar), sa = (float)Math.Sin(ar), inv = 1f / R;
            float lx = -0.48f, ly = -0.62f, lz = 0.62f;
            float ln = MathF.Sqrt(lx * lx + ly * ly + lz * lz); lx /= ln; ly /= ln; lz /= ln;
            float hx = lx, hy = ly, hz = lz + 1f;
            float hn = MathF.Sqrt(hx * hx + hy * hy + hz * hz); hx /= hn; hy /= hn; hz /= hn;
            static float White(float c) => (c + (252f - c) * 0.35f) * FlBright;
            float bR = White(206), bG = White(203), bB = White(195), sR = White(192), sG = White(190), sB = White(184);
            float H(float wx, float wy, out int m, out float rr) =>
                FlutedHeight((ca * wx + sa * wy) * inv, (-sa * wx + ca * wy) * inv, out m, out rr);
            float c0 = size / 2f;
            // files en paral·lel (cada fila escriu píxels diferents)
            Parallel.For(0, size, y => {
                for (int x = 0; x < size; x++)
                {
                    float wx = x + 0.5f - c0, wy = y + 0.5f - c0;
                    if (MathF.Sqrt(wx * wx + wy * wy) > R * 1.02f) continue;
                    H(wx, wy, out int mat, out float r);
                    if (mat == 0) continue;
                    float gx = (H(wx + 1, wy, out _, out _) - H(wx - 1, wy, out _, out _)) * 0.5f * R;
                    float gy = (H(wx, wy + 1, out _, out _) - H(wx, wy - 1, out _, out _)) * 0.5f * R;
                    float nx = -gx, ny = -gy, nz = 1f;
                    float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); nx /= nn; ny /= nn; nz /= nn;
                    float diff = Math.Max(0f, nx * lx + ny * ly + nz * lz);
                    float spec = MathF.Pow(Math.Max(0f, nx * hx + ny * hy + nz * hz), 20f);
                    float cr, cg, cb, sk;
                    if (mat == 3) { cr = 250; cg = 250; cb = 246; sk = 0.18f; }
                    else if (mat == 4) { cr = 22; cg = 22; cb = 22; sk = 0.04f; }
                    else if (mat == 2) { cr = bR; cg = bG; cb = bB; sk = 0.18f; }
                    else { cr = sR; cg = sG; cb = sB; sk = 0.10f; }
                    float sh = 0.32f + 0.8f * diff;
                    if (mat == 1 || (mat >= 3 && r > FlBodyR))
                    {
                        // ombra del cos sobre la base (cap a baix-dreta) i foscor al peu del cos
                        float lr = MathF.Sqrt((wx - R * 0.10f) * (wx - R * 0.10f) + (wy - R * 0.14f) * (wy - R * 0.14f)) * inv;
                        if (lr < FlBodyR * 0.98f) sh *= 0.70f;
                        sh *= 0.7f + 0.3f * Smooth(FlBodyR, FlBodyR + 0.12f, r);
                    }
                    float alpha = Math.Clamp((1.0f - r) * R + 0.5f, 0f, 1f);
                    float sp = 255f * sk * spec;
                    int A = (int)(alpha * 255f);
                    int Rr = (int)(Math.Clamp(cr * sh + sp, 0, 255) * alpha), Gg = (int)(Math.Clamp(cg * sh + sp, 0, 255) * alpha), Bb = (int)(Math.Clamp(cb * sh + sp, 0, 255) * alpha);
                    px[y * size + x] = (A << 24) | (Rr << 16) | (Gg << 8) | Bb;
                }
            });
            var data = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(px, 0, data.Scan0, px.Length);
            bmp.UnlockBits(data);
            return bmp;
        }

        /// <summary>
        /// Fletxa sense base (com els selectors GPS / RUN del rellotge de l'A320): plàstic gris clar, punta llarga,
        /// costats rectes i cua arrodonida, amb una aresta al mig. Cada cara s'il·lumina segons cap on apunta
        /// (llum fixa de dalt a l'esquerra).
        /// </summary>
        void DrawArrow(Graphics g)
        {
            float r = _r;
            using var path = new GraphicsPath();
            path.AddLine(0, -1.55f * r, 0.5f * r, -0.5f * r);
            path.AddLine(0.5f * r, -0.5f * r, 0.45f * r, 0.85f * r);
            path.AddBezier(0.45f * r, 0.85f * r, 0.43f * r, 1.22f * r, -0.43f * r, 1.22f * r, -0.45f * r, 0.85f * r);
            path.AddLine(-0.45f * r, 0.85f * r, -0.5f * r, -0.5f * r);
            path.CloseFigure();
            using var m = new Matrix();
            m.Translate(_cx, _cy); m.Rotate(_ang);
            path.Transform(m);
            Oh.SoftShadow(g, path, 0.8f, 1.2f, 1.4f, 120);
            // il·luminació de cada cara (normals local ∓x, girades amb el pom) amb llum de dalt a l'esquerra
            double a = _ang * Math.PI / 180;
            float nx = (float)Math.Cos(a), ny = (float)Math.Sin(a);        // normal de la cara dreta
            const float lx = -0.6f, ly = -0.8f;
            float bl = 0.55f + 0.45f * (-nx * lx + -ny * ly), br = 0.55f + 0.45f * (nx * lx + ny * ly);
            Color C(float b) { int v = (int)Math.Clamp(110 + 120 * b, 0, 255); return Color.FromArgb(v, v + 2 > 255 ? 255 : v + 2, Math.Min(255, v + 6)); }
            using (var b = new SolidBrush(C(bl))) g.FillPath(b, path);
            var st = g.Save();
            using (var half = new GraphicsPath())
            {
                half.AddRectangle(new RectangleF(0, -2 * r, 2 * r, 4 * r));
                half.Transform(m);
                g.SetClip(half, CombineMode.Intersect);
                using var b = new SolidBrush(C(br));
                g.FillPath(b, path);
            }
            g.Restore(st);
            // aresta del mig (fil de llum) i contorn fosc
            var p0 = new[] { new PointF(0, -1.45f * r), new PointF(0, 1.0f * r) };
            m.TransformPoints(p0);
            using (var rp = new Pen(Color.FromArgb(150, 245, 247, 250), Math.Max(0.3f, r * 0.06f))) g.DrawLine(rp, p0[0], p0[1]);
            using (var op = new Pen(Color.FromArgb(200, 40, 44, 48), Math.Max(0.35f, r * 0.07f)) { LineJoin = LineJoin.Round }) g.DrawPath(op, path);
        }

        public override void Draw(Graphics g)
        {
            if (_pushT <= 0) { DrawKnob(g); return; }
            // premut: més petit (un 12%) al voltant del seu centre
            var st = g.Save();
            g.TranslateTransform(_cx, _cy); g.ScaleTransform(0.88f, 0.88f); g.TranslateTransform(-_cx, -_cy);
            DrawKnob(g);
            g.Restore(st);
        }

        /// <summary>
        /// Rotatiu doble de l'RMP: anell gran i pom petit al mig, de metall clar, sense marques ni serigrafia; tots dos amb
        /// el perímetre estriat (unes 100 estries en U a l'anell gran, 60 al petit). Les estries giren amb el rotatiu.
        /// </summary>
        void DrawDual(Graphics g)
        {
            // perímetre fet de les estries: arcs arrodonits cap enfora i valls estretes (com una "m" a l'inrevés), sense
            // marques ni ratlles; l'anell gran en té 100 i el pom petit 60, i giren amb el rotatiu
            float R = _r, r2 = _r * 0.62f;
            GraphicsPath Knurl(float rr, int n, float depth, float rot)
            {
                var gp = new GraphicsPath();
                int m = n * 10;
                var pts = new PointF[m];
                for (int i = 0; i < m; i++)
                {
                    float a = (i / (float)m) * MathF.PI * 2 + rot * MathF.PI / 180f;
                    float hump = MathF.Sqrt(MathF.Abs(MathF.Sin(a * n / 2f)));   // 0 a la vall, 1 al cim (arrodonit)
                    float rad = rr - depth + depth * hump;
                    pts[i] = new PointF(_cx + rad * MathF.Sin(a), _cy - rad * MathF.Cos(a));
                }
                gp.AddPolygon(pts);
                return gp;
            }
            using (var outer = Knurl(R, 100, R * 0.05f, _ang))
            {
                Oh.SoftShadow(g, outer, 1.6f, 2.4f, 2.8f, 130);
                var rect = new RectangleF(_cx - R, _cy - R, R * 2, R * 2);
                using (var lg = new LinearGradientBrush(rect, Color.FromArgb(240, 242, 244), Color.FromArgb(140, 146, 152), 50f)) g.FillPath(lg, outer);
                using var pe = new Pen(Color.FromArgb(120, 80, 86, 92), 0.4f); g.DrawPath(pe, outer);
            }
            // gorja fosca entre l'anell i el pom petit
            var gap = new RectangleF(_cx - r2 * 1.1f, _cy - r2 * 1.1f, r2 * 2.2f, r2 * 2.2f);
            using (var gb = new SolidBrush(Color.FromArgb(150, 50, 54, 60))) g.FillEllipse(gb, gap);
            using (var inner = Knurl(r2, 60, r2 * 0.07f, _fine))
            {
                Oh.SoftShadow(g, inner, 1.0f, 1.6f, 2f, 120);
                var rect = new RectangleF(_cx - r2, _cy - r2, r2 * 2, r2 * 2);
                using (var lg = new LinearGradientBrush(rect, Color.FromArgb(250, 251, 252), Color.FromArgb(150, 156, 162), 50f)) g.FillPath(lg, inner);
                using var pe = new Pen(Color.FromArgb(120, 80, 86, 92), 0.4f); g.DrawPath(pe, inner);
            }
        }

        void DrawKnob(Graphics g)
        {
            if (Style == KnobStyle.Arrow) { DrawArrow(g); return; }
            if (Style == KnobStyle.Dual) { DrawDual(g); return; }
            var rect = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            if (Style == KnobStyle.Fluted)
            {
                float rb = _r * FlBase;
                Oh.SoftShadowEllipse(g, new RectangleF(_cx - rb, _cy - rb, rb * 2, rb * 2), 1.6f, 2.4f, 2.8f, 130);
            }
            else Oh.SoftShadowEllipse(g, rect, 1.2f, 1.8f, 2.2f, 110);
            if (Style == KnobStyle.Pointer || Style == KnobStyle.Fluted)
            {
                // Rotatiu calculat en 3D (es regenera només si canvia l'angle o l'escala)
                float ps = Oh.PixelScale;
                if (_cache == null || _cacheAng != _ang || _cacheScale != ps)
                {
                    _cache?.Dispose();
                    _cache = Style == KnobStyle.Fluted ? RenderFluted(ps) : RenderKnob(ps);
                    _cacheAng = _ang; _cacheScale = ps;
                }
                float half = (_cache.Width / ps) / 2f;
                var oldIm = g.InterpolationMode; var oldPo = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_cache, new RectangleF(_cx - half, _cy - half, half * 2, half * 2));
                g.InterpolationMode = oldIm; g.PixelOffsetMode = oldPo;
            }
            else
            {
                using (var lg = new LinearGradientBrush(rect, Color.FromArgb(246, 248, 250), Color.FromArgb(150, 156, 162), 50f)) g.FillEllipse(lg, rect);
                using (var p = new Pen(Color.FromArgb(96, 102, 108), 0.8f)) g.DrawEllipse(p, rect);
                var st = g.Save();
                g.TranslateTransform(_cx, _cy); g.RotateTransform(_ang);
                using (var rp = new Pen(Color.FromArgb(120, 126, 132), 0.6f))
                    for (int i = 0; i < 24; i++)
                    {
                        g.RotateTransform(15);
                        g.DrawLine(rp, 0, -_r * 0.98f, 0, -_r * 0.84f);
                    }
                using (var mb = new SolidBrush(Color.FromArgb(40, 44, 48))) g.FillEllipse(mb, -_r * 0.08f, -_r * 0.74f, _r * 0.16f, _r * 0.16f);
                g.Restore(st);
            }
        }
    }

    internal enum ToggleStyle { Bat, Paddle, Land, Metal, LeverLock }

    /// <summary>
    /// Interruptor dins un sòcol fosc. 2 posicions: qualsevol toc el commuta.
    /// 3 posicions: tocar a sobre del centre = puja un pas; a sota = baixa un pas.
    /// Estils: Bat (palanca amb pom), Paddle (pala plana, llums exteriors), Land (càpsula de 3 punts).
    /// </summary>
    internal sealed class OhToggle : OhElement
    {
        readonly float _cx, _cy, _sz; readonly int _n;
        public int Index; public ToggleStyle Style; public bool SpringToCenter;
        float _pos, _spring;
        public OhToggle(string id, float cx, float cy, int positions, int index, ToggleStyle style, float size)
        {
            Id = id; _cx = cx; _cy = cy; _n = positions; Index = index; Style = style; _sz = size;
            _pos = TargetPos;
            float hw = style == ToggleStyle.Land ? size * 1.3f : size * 1.1f;
            Bounds = new RectangleF(cx - hw, cy - size * 1.7f, hw * 2, size * 3.4f);
        }
        /// <summary>
        /// Zona de toc gran (unitats del panell; 0 = la de sempre): amplada total i alçada, centrades a la palanca.
        /// En una palanca horitzontal, meitat esquerra = un pas a l'esquerra i meitat dreta = un pas a la dreta.
        /// </summary>
        public float ZoneWidth, ZoneHeight;
        RectangleF Zone => new(_cx - ZoneWidth / 2, _cy - ZoneHeight / 2, ZoneWidth, ZoneHeight);
        /// <summary>Peça dibuixada entre el sòcol i la palanca (p.ex. una tapa lateral que abraça el sòcol).</summary>
        public OhSilk? Deco;
        public override bool HitTest(PointF p) => (SideGuard != null && SideGuard.Zone.Contains(p)) || (ZoneWidth > 0 ? Zone.Contains(p) : base.HitTest(p));
        /// <summary>Tapa vermella de costat (AGENT de CARGO SMOKE): es dibuixa amb la palanca i s'obre / tanca tocant-la.</summary>
        public OhAgentGuard? SideGuard;
        /// <summary>Amb simulador, la tapa de costat es mou quan l'avió ho confirma (regla d'or).</summary>
        public bool GuardSimConfirmed;
        /// <summary>
        /// (Pere 2026-12-05) Overhead nou: palanca inclinada com la LeverLock: al centre 5° avall, amunt 30° i avall 35°
        /// (des de la perpendicular al panell).
        /// </summary>
        public bool Angled;
        /// <summary>(LeverLock) angle avall de la palanca en repòs (posició del mig); 0 = de cara.</summary>
        public float RestDeg;
        public override IEnumerable<RectangleF> HitAreas
        {
            get
            {
                if (SideGuard != null) yield return SideGuard.Zone;
                if (ZoneWidth <= 0) { yield return RectangleF.Inflate(Bounds, 3, 3); yield break; }
                var z = Zone;
                if (!Horizontal) { yield return z; yield break; }
                yield return RectangleF.FromLTRB(z.Left, z.Top, _cx, z.Bottom);
                yield return RectangleF.FromLTRB(_cx, z.Top, z.Right, z.Bottom);
            }
        }
        /// <summary>Palanca horitzontal: posició 0 a l'esquerra, última a la dreta (p.ex. ADF / OFF / VOR).</summary>
        public bool Horizontal { get; private set; }
        public OhToggle MakeHorizontal()
        {
            Horizontal = true;
            var b = Bounds; float cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2;
            Bounds = new RectangleF(cx - b.Height / 2, cy - b.Width / 2, b.Height, b.Width);
            return this;
        }
        float TargetPos => _n == 2 ? (Index == 0 ? -1f : 1f) : Index - 1f;
        public override int State => Index;
        public override bool Animating => Math.Abs(_pos - TargetPos) > 0.001f || _spring > 0 || _pull > 0.001f;
        public override RectangleF DirtyBounds
        {
            get
            {
                var d = RectangleF.Inflate(Bounds, 4 + (PullOut ? _sz * 0.6f : 0), 4 + (PullOut ? _sz * 0.6f : 0));
                return SideGuard != null ? RectangleF.Union(d, RectangleF.Inflate(SideGuard.Bounds, 4, 4)) : d;
            }
        }

        /// <summary>
        /// (Proposta Fenix) Com es veu la palanca en posició central: 0 = de cara (com sempre); 1 i 2 = la punta una mica
        /// més avall i un pèl del coll per sobre (2, una mica més). Mai cap a un costat.
        /// </summary>
        public static int CenterLook;
        /// <summary>Palanca de les que s'estiren per moure-les (EMER EXIT LT): en moure's es fa gran (surt cap a l'observador).</summary>
        public bool PullOut;
        float _pull;
        const float PullScale = 0f;   // (Pere 2026-12-05: sense canvi de mida mentre s'estira, massa artificial)
        /// <summary>
        /// (Pere 2026-12-06, MAN V/S del FBW) Palanca amb molla que es manté: mentre el dit hi és queda amunt / avall
        /// (envia "HOLD:n") i en aixecar-lo torna al mig (envia "RELEASE"). La lectura no la mou mentre es manté.
        /// </summary>
        public bool SpringHold;
        bool _springHeld;

        public override void PressStart(PointF p)
        {
            if (!SpringHold || _n != 3 || _springHeld) return;
            if (SideGuard != null && (SideGuard.Zone.Contains(p) || !SideGuard.Open)) return;
            bool first = Horizontal ? p.X < _cx : p.Y < _cy;
            int ni = first ? 0 : 2;
            _springHeld = true; _spring = 0; Index = ni;
            Owner.RaiseCommand(Id, "HOLD:" + ni);
            Changed();
        }
        public override void PressEnd()
        {
            if (!_springHeld) return;
            _springHeld = false; Index = 1;
            Owner.RaiseCommand(Id, "RELEASE");
            Changed();
        }

        public override void Tick(float dt)
        {
            // (Pere 2026-12-10) sense canvi de mida (PullScale 0) l'estirada no es veu i només endarreria el moviment
            // (CAPT & PURS semblava que no anés i el segon toc el tornava enrere): es mou com les altres
            if (PullOut && PullScale > 0)
            {
                // primer s'estira, després es mou i, quan arriba, torna a entrar
                if (Math.Abs(_pos - TargetPos) > 0.001f) { _pull = Approach(_pull, 1f, dt * 6f); if (_pull > 0.97f) _pos = Approach(_pos, TargetPos, dt * 4f); }
                else _pull = Approach(_pull, 0f, dt * 6f);
            }
            else _pos = Approach(_pos, TargetPos, dt * 10f);
            if (_spring > 0)
            {
                _spring -= dt;
                if (_spring <= 0) { _spring = 0; Index = 1; Changed(); }
            }
        }

        public override void Tap(PointF p)
        {
            // (Pere 2026-12-06) amb la tapa tancada la palanca no es pot moure: tocar-la obre la tapa
            if (SideGuard != null && (SideGuard.Zone.Contains(p) || !SideGuard.Open))
            {
                bool open = !SideGuard.Open;
                Owner.RaiseCommand(Id + "_GUARD", open ? "OPEN" : "CLOSE");
                if (!(GuardSimConfirmed && Owner.SimDriven)) { SideGuard.Open = open; Changed(); }
                return;
            }
            if (SpringHold && _n == 3) return;   // (es mou amb PressStart / PressEnd)
            bool first = Horizontal ? p.X < _cx : p.Y < _cy;
            int ni = _n == 2 ? 1 - Index : Math.Clamp(Index + (first ? -1 : 1), 0, _n - 1);
            if (ni == Index) return;
            // REGLA D'OR: amb simulador, una posició fixa només es mostra quan l'avió la confirma (llegida → SetIndex);
            // aquí només s'envia l'ordre. (Les posicions amb molla, momentànies, sí que es mouen soles.)
            if (Owner.SimDriven && !(SpringToCenter && _n == 3 && ni != 1)) { Owner.RaiseCommand(Id, "POS:" + ni); return; }
            Index = ni;
            if (SpringToCenter && _n == 3 && ni != 1) _spring = A320OverheadControl.OvhdSim is 1 or 4 ? 0.225f : 0.45f;   // (FBW: retorn a la meitat, Pere 2026-12-06)
            Owner.RaiseCommand(Id, "POS:" + ni);   // posició nova cap a l'avió
            Changed();
        }
        /// <summary>Posició llegida del simulador (sense enviar cap ordre). Retorna true si ha canviat.</summary>
        public bool SetIndex(int ni)
        {
            ni = Math.Clamp(ni, 0, _n - 1);
            if (_springHeld || ni == Index) return false;   // (mentre es manté el dit, la lectura no la mou)
            Index = ni;
            return true;
        }

        public override void Draw(Graphics g)
        {
            SideGuard?.Draw(g);   // (per sota del sòcol: el forat fosc de la tapa queda al voltant)
            if (Horizontal)
            {
                // es dibuixa la palanca vertical girada 90° (amunt → esquerra)
                var st = g.Save();
                g.TranslateTransform(_cx, _cy); g.RotateTransform(-90); g.TranslateTransform(-_cx, -_cy);
                DrawVertical(g);
                g.Restore(st);
            }
            else DrawVertical(g);
        }

        void DrawVertical(Graphics g)
        {
            float R = _sz * 1.02f;
            DrawSocket(g, R);
            Deco?.Draw(g);   // (p.ex. la tapa del CKPT DOOR: per sobre del sòcol i per sota de la palanca)
            float ext = 1f - Math.Abs(_pos);             // 0 = palanca estirada, 1 = apuntant a l'observador
            float dir = _pos >= 0 ? 1f : -1f;
            float realPos = _pos;
            if (Angled && Style != ToggleStyle.LeverLock)
            {
                // angle des de la perpendicular: centre 5° avall, amunt −30°, avall +35°; es dibuixa amb la projecció
                // (sin θ), escalada perquè a 35° la punta quedi on era, i la punta més rodona com més apunta a l'observador
                float th = (5f + (_pos < 0 ? 35f : 30f) * _pos) * MathF.PI / 180f;
                float s35 = MathF.Sin(35f * MathF.PI / 180f), c35 = MathF.Cos(35f * MathF.PI / 180f);
                _pos = MathF.Sin(th) / s35;
                ext = Math.Clamp((MathF.Cos(th) - c35) / (1f - c35), 0f, 1f);
                dir = _pos >= 0 ? 1f : -1f;
            }
            try { DrawLever(g, R, ext, dir); }
            finally { _pos = realPos; }
        }

        void DrawLever(Graphics g, float R, float ext, float dir)
        {
            switch (Style)
            {
                case ToggleStyle.Metal:
                {
                    // palanca metàl·lica cromada (ADF/VOR de l'EFIS)
                    float L = R * 1.15f;
                    var (tipX, tipY) = Tip(L, ext);
                    // doble de gruix i cònica: estreta a la base, ampla a la punta
                    float bw = R * 0.20f, tw = R * 0.44f;
                    Collar(g, R);
                    var pst = PullXform(g);
                    Shaft(g, bw, tw, tipY, Color.FromArgb(70, 74, 80), Color.FromArgb(232, 236, 240), tipX);
                    float br = Math.Max(R * (0.30f + 0.10f * ext), tw * 1.12f);
                    var ball = new RectangleF(tipX - br, tipY - br * (0.9f + 0.1f * ext), br * 2, br * (1.8f + 0.2f * ext));
                    Neck(g, tipX, ball, ext, br * 0.72f, Color.FromArgb(70, 74, 80), Color.FromArgb(232, 236, 240));
                    TipShadow(g, ball, ext, 1.2f, 1.8f, 2f);
                    Oh.Specular(g, ball, Color.FromArgb(250, 252, 255), Color.FromArgb(96, 102, 110));
                    if (pst != null) g.Restore(pst);
                    break;
                }
                case ToggleStyle.Bat:
                {
                    float L = R * 1.05f;
                    var (tipX, tipY) = Tip(L, ext);
                    // cònica: base ampla i la punta segons BatConic (valors de la pàgina de proposta)
                    float bw = R * 0.17f, tw = bw * BatConic;
                    Collar(g, R);
                    var pst = PullXform(g);
                    Shaft(g, bw, tw, tipY, Color.FromArgb(14, 14, 16), Color.FromArgb(118, 118, 122), tipX);
                    float br = Math.Max(R * (0.25f + 0.12f * ext), tw * 1.25f);
                    var ball = new RectangleF(tipX - br, tipY - br * (0.85f + 0.15f * ext), br * 2, br * (1.7f + 0.3f * ext));
                    Neck(g, tipX, ball, ext, br * 0.72f, Color.FromArgb(14, 14, 16), Color.FromArgb(118, 118, 122));
                    TipShadow(g, ball, ext, 1.4f, 2.0f, 2.2f);
                    Oh.Specular(g, ball, Color.FromArgb(240, 236, 226), Color.FromArgb(78, 74, 68));
                    if (pst != null) g.Restore(pst);
                    break;
                }
                case ToggleStyle.LeverLock:
                    DrawLeverLock(g, R, ext, dir);
                    break;
                case ToggleStyle.Paddle:
                {
                    float L = R * 0.95f;
                    float tipY = _cy + _pos * L;
                    float bw = R * 0.36f * PaddleWidth, tw = R * 0.44f * PaddleWidth;
                    Collar(g, R);
                    Shaft(g, bw, tw, tipY, Color.FromArgb(10, 10, 12), Color.FromArgb(70, 70, 74));
                    // cara frontal plana de la pala (clara), més alta com més apunta a l'observador
                    // PaddleCenterH només actua amb la pala centrada (ext = 1) i s'esvaeix en estirar-la
                    float fh = R * (0.24f + 0.55f * ext) * (1f + (PaddleCenterH - 1f) * ext);
                    float fy = tipY - fh * (0.5f - 0.3f * dir * (1 - ext));
                    var face = new RectangleF(_cx - tw - 0.6f, fy, (tw + 0.6f) * 2, fh);
                    using (var fp = Oh.RoundRect(face, 2f))
                    {
                        Oh.SoftShadow(g, fp, 1.3f, 2.0f, 2.4f, 130);
                        using (var fb = new LinearGradientBrush(RectangleF.Inflate(face, 0.5f, 0.5f), Color.FromArgb(226, 220, 204), Color.FromArgb(118, 112, 100), 90f)) g.FillPath(fb, fp);
                        // lleuger desgast/brut de la cara (gra) i aresta superior brillant
                        Oh.Grain(g, fp);
                        using (var hp = new Pen(Color.FromArgb(190, 255, 252, 240), 0.7f)) g.DrawLine(hp, face.X + 1.5f, face.Y + 0.7f, face.Right - 1.5f, face.Y + 0.7f);
                        using var pe = new Pen(Color.FromArgb(36, 34, 30), 0.7f); g.DrawPath(pe, fp);
                    }
                    break;
                }
                case ToggleStyle.Land:
                {
                    // (Pere 2026-12-09) 25% més grans i 25% més inclinades
                    const float k = 1.25f;
                    float L = R * 0.8f * k;
                    float tipY = _cy + _pos * L;
                    Shaft(g, R * 0.3f * k, R * 0.34f * k, tipY, Color.FromArgb(10, 10, 12), Color.FromArgb(70, 70, 74));
                    float pw = R * 1.9f * k, ph = R * (0.62f + 0.25f * ext) * k;
                    var pill = new RectangleF(_cx - pw / 2, tipY - ph / 2, pw, ph);
                    using (var pp = Oh.RoundRect(pill, ph / 2))
                    {
                        Oh.SoftShadow(g, pp, 1.5f, 2.3f, 2.8f, 140);
                        using (var pb = new LinearGradientBrush(RectangleF.Inflate(pill, 0.5f, 0.5f), Color.FromArgb(118, 100, 84), Color.FromArgb(36, 30, 26), 90f)) g.FillPath(pb, pp);
                        Oh.Grain(g, pp);
                        using (var hp = new Pen(Color.FromArgb(110, 255, 230, 200), 0.7f))
                            g.DrawLine(hp, pill.X + ph * 0.5f, pill.Y + 0.8f, pill.Right - ph * 0.5f, pill.Y + 0.8f);
                        using var pe = new Pen(Color.FromArgb(22, 18, 16), 0.8f); g.DrawPath(pe, pp);
                    }
                    float dr = ph * 0.27f;
                    for (int i = -1; i <= 1; i++)
                    {
                        var dot = new RectangleF(_cx + i * pw * 0.27f - dr, tipY - dr, dr * 2, dr * 2);
                        // vidre del llum: anell fosc enfonsat + lent amb reflex
                        using (var rb = new SolidBrush(Color.FromArgb(24, 20, 18))) g.FillEllipse(rb, RectangleF.Inflate(dot, 0.6f, 0.6f));
                        Oh.Specular(g, dot, Color.FromArgb(206, 196, 178), Color.FromArgb(84, 76, 66));
                    }
                    break;
                }
            }
        }

        /// <summary>Sòcol rodó enfonsat: llavi del forat (fosc a dalt, clar a baix), anell coure fosc i forat negre.</summary>
        void DrawSocket(Graphics g, float R)
        {
            var lip = new RectangleF(_cx - R - 1.3f, _cy - R - 1.3f, (R + 1.3f) * 2, (R + 1.3f) * 2);
            // oclusió ambiental: la planxa s'enfosqueix suaument al voltant del forat
            Oh.SoftShadowEllipse(g, RectangleF.Inflate(lip, 0.5f, 0.5f), 0.4f, -0.6f, 2.6f, 90);
            using (var lb = new LinearGradientBrush(lip, Color.FromArgb(30, 34, 40), Color.FromArgb(176, 186, 196), 90f)) g.FillEllipse(lb, lip);
            using (var lh = new Pen(Color.FromArgb(150, 236, 240, 244), 0.7f)) g.DrawArc(lh, RectangleF.Inflate(lip, -0.4f, -0.4f), 25, 130);
            var outer = new RectangleF(_cx - R, _cy - R, R * 2, R * 2);
            using (var rb = new LinearGradientBrush(outer, Color.FromArgb(30, 22, 18), Color.FromArgb(128, 92, 68), 90f)) g.FillEllipse(rb, outer);
            float r2 = R * 0.8f;
            var hole = new RectangleF(_cx - r2, _cy - r2, r2 * 2, r2 * 2);
            using var path = new GraphicsPath();
            path.AddEllipse(hole);
            using (var pg = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb(52, 50, 52),
                SurroundColors = new[] { Color.FromArgb(4, 4, 6) },
                CenterPoint = new PointF(_cx, _cy + r2 * 0.3f)
            }) g.FillEllipse(pg, hole);
            using (var hp = new Pen(Color.FromArgb(90, 210, 170, 140), 0.8f))
                g.DrawArc(hp, RectangleF.Inflate(outer, -0.8f, -0.8f), 30, 120);
        }

        // Valors de la pàgina de proposta d'interruptors (per defecte fins que es passin els definitius)
        const float BatConic = 2.05f;     // conicitat palanca (punta / base)
        const float PaddleWidth = 1.15f;  // amplada de la pala
        const float PaddleCenterH = 0.50f; // alçada del rectangle de la pala, només en posició central
        const float CollarSize = 1.00f;   // mida del cilindre de la base

        /// <summary>
        /// Base comuna de pala i palanca: cilindre fosc dins el forat, amb anelles de rosca a la vora i un
        /// trau allargat al llarg de l'eix de basculament per on surt la palanca.
        /// </summary>
        void Collar(Graphics g, float R)
        {
            if (CollarSize <= 0.01f) return;
            float rc = R * 0.62f * CollarSize;
            var cr = new RectangleF(_cx - rc, _cy - rc, rc * 2, rc * 2);
            Oh.SoftShadowEllipse(g, cr, 0.8f, 1.2f, 1.6f, 120);
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cr);
                using var pg = new PathGradientBrush(path)
                {
                    CenterColor = Color.FromArgb(72, 74, 80),
                    SurroundColors = new[] { Color.FromArgb(12, 12, 14) },
                    CenterPoint = new PointF(_cx - rc * 0.3f, _cy - rc * 0.35f)
                };
                g.FillPath(pg, path);
            }
            for (int i = 0; i < 5; i++)
            {
                float r = rc * (0.97f - i * 0.065f);
                using var p = new Pen(i % 2 == 1 ? Color.FromArgb(150, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255), 0.45f);
                g.DrawEllipse(p, _cx - r, _cy - r, r * 2, r * 2);
            }
            using (var hp = new Pen(Color.FromArgb(110, 255, 255, 255), 0.6f))
                g.DrawArc(hp, RectangleF.Inflate(cr, -rc * 0.04f, -rc * 0.04f), 200, 100);
            float sw = R * 0.36f, sl = rc * 1.45f;
            var slot = new RectangleF(_cx - sw / 2, _cy - sl / 2, sw, sl);
            using (var sp = Oh.RoundRect(slot, sw / 2))
            {
                using (var sb = new SolidBrush(Color.FromArgb(4, 4, 5))) g.FillPath(sb, sp);
                using var lb = new LinearGradientBrush(RectangleF.Inflate(slot, 0.5f, 0.5f), Color.FromArgb(230, 0, 0, 0), Color.FromArgb(140, 200, 205, 210), 90f);
                using var pe = new Pen(lb, 0.6f);
                g.DrawPath(pe, sp);
            }
        }

        /// <summary>Punta de la palanca (amb CenterLook, la palanca centrada té la punta una mica més avall; mai de costat).</summary>
        (float x, float y) Tip(float L, float ext)
        {
            float oy = CenterLook == 1 ? 0.14f : CenterLook == 2 ? 0.22f : 0f;
            return (_cx, _cy + (_pos + oy * ext) * L);
        }
        void TipShadow(Graphics g, RectangleF ball, float ext, float dx, float dy, float blur) => Oh.SoftShadowEllipse(g, ball, dx, dy, blur, 120);
        /// <summary>CenterLook: un pèl del coll de la palanca per sobre de la punta (darrere seu), quan apunta a l'observador.</summary>
        void Neck(Graphics g, float x, RectangleF ball, float ext, float hw, Color dark, Color light)
        {
            if (CenterLook == 0 || ext <= 0.01f) return;
            float nl = (CenterLook == 1 ? 1.5f : 2.5f) * ext * _sz / 14.5f;
            // coll cònic: estret a dalt (cap al pivot) i ample on entra a la punta
            float y0 = ball.Top - nl, yb = ball.Top + ball.Height * 0.5f;
            var poly = new[] { new PointF(x - hw * 0.5f, y0), new PointF(x + hw * 0.5f, y0), new PointF(x + hw, ball.Top + 0.6f), new PointF(x + hw, yb), new PointF(x - hw, yb), new PointF(x - hw, ball.Top + 0.6f) };
            var r = RectangleF.FromLTRB(x - hw, y0, x + hw, yb);
            using var lb = new LinearGradientBrush(RectangleF.Inflate(r, 0.5f, 0.5f), dark, dark, 0f)
            {
                InterpolationColors = new ColorBlend { Colors = new[] { dark, light, Oh.Shade(light, 0.55f), dark }, Positions = new[] { 0f, 0.35f, 0.6f, 1f } }
            };
            g.FillPolygon(lb, poly);
        }

        /// <summary>
        /// (Fenix, EMER EXIT LT) Palanca de les que s'estiren: tija fosca cònica i mànec cilíndric moletejat amb el cap pla.
        /// Al mig (ARM) es veu el cap de cara; a ON i OFF, com a les captures del Fenix però simètric: cap el·líptic a la punta,
        /// anell llis, mànec moletejat i la tija fins al sòcol. (El pas d'una posició a l'altra encara no està fet.)
        /// </summary>
        void DrawLeverLock(Graphics g, float R, float ext, float dir)
        {
            if (Math.Abs(_pos) < 0.5f)
            {
                // (Pere 2026-12-09) amb RestDeg, en repòs també inclinada avall, com les altres palanques
                if (RestDeg > 0) DrawLeverLockSide(g, R, 1f, RestDeg); else DrawLeverLockCenter(g, R);
            }
            else DrawLeverLockSide(g, R, _pos < 0 ? -1f : 1f);
        }

        static readonly ColorBlend LlMetal = new()
        {
            Colors = new[] { Color.FromArgb(52, 58, 68), Color.FromArgb(196, 204, 214), Color.FromArgb(128, 136, 148), Color.FromArgb(44, 50, 58) },
            Positions = new[] { 0f, 0.33f, 0.62f, 1f }
        };

        /// <summary>ARM (aprovat per Pere 2026-12-04): el cap de cara, una mica avall, amb un pèl de coll.</summary>
        void DrawLeverLockCenter(Graphics g, float R)
        {
            var (tipX, tipY) = Tip(R, 1f);
            Collar(g, R);
            var pst = PullXform(g);
            Color dk = Color.FromArgb(46, 52, 60), lt = Color.FromArgb(168, 178, 190);
            Shaft(g, R * 0.24f, R * 0.27f, tipY, dk, lt);
            float gw = R * 0.5f, capH = gw * 2f;
            var cap = new RectangleF(tipX - gw, tipY - capH / 2, gw * 2, capH);
            Neck(g, tipX, cap, 1f, R * 0.27f, dk, lt);
            using (var sh = new GraphicsPath()) { sh.AddEllipse(cap); Oh.SoftShadow(g, sh, 1.6f, 2.3f, 2.4f, 130); }
            // cap del mànec: vora moletejada i disc pla mat
            using (var cb = new LinearGradientBrush(RectangleF.Inflate(cap, 0.5f, 0.5f), Color.Black, Color.Black, 0f) { InterpolationColors = LlMetal }) g.FillEllipse(cb, cap);
            using (var kp = new Pen(Color.FromArgb(140, 20, 22, 26), 0.35f))
                for (int i = 0; i < 48; i++)
                {
                    double a = i * Math.PI * 2 / 48; float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                    g.DrawLine(kp, tipX + c * gw * 0.8f, tipY + s * capH / 2 * 0.8f, tipX + c * gw, tipY + s * capH / 2);
                }
            var disc = RectangleF.Inflate(cap, -gw * 0.2f, -capH * 0.5f * 0.2f);
            using (var db = new LinearGradientBrush(RectangleF.Inflate(disc, 0.5f, 0.5f), Color.FromArgb(206, 204, 196), Color.FromArgb(128, 128, 124), 60f)) g.FillEllipse(db, disc);
            using (var dp = new Pen(Color.FromArgb(150, 40, 42, 44), 0.5f)) g.DrawEllipse(dp, disc);
            var inner = RectangleF.Inflate(disc, -disc.Width * 0.2f, -disc.Height * 0.2f);
            using (var ip = new Pen(Color.FromArgb(70, 60, 60, 58), 0.4f)) g.DrawEllipse(ip, inner);
            using (var hp = new Pen(Color.FromArgb(80, 255, 255, 255), 0.4f)) g.DrawArc(hp, RectangleF.Inflate(inner, 0.4f, 0.4f), 200, 110);
            using (var ep = new Pen(Color.FromArgb(170, 20, 22, 26), 0.6f)) g.DrawEllipse(ep, cap);
            if (pst != null) g.Restore(pst);
        }

        /// <summary>
        /// ON (s = −1, amunt) i OFF (s = +1, avall), com a les captures del Fenix però simètric (R = radi del sòcol).
        /// Palanca vista de cara, inclinada un angle θ des de la perpendicular (Pere 2026-12-05: ARM 5° avall, ON 30° amunt,
        /// OFF 35° avall): cada punt de l'eix a una distància d del pivot cau a d·sin θ del centre, i les seccions (cap, extrems
        /// del mànec) són el·lipses d'alt/ample = cos θ. Mànec d'1,08 R d'ample, de 0,8 R a 2,2 R del pivot.
        /// </summary>
        const float LlOnDeg = 30f, LlOffDeg = 35f, LlGripIn = 0.8f, LlGripOut = 2.2f, LlRing = 0.15f;
        void DrawLeverLockSide(Graphics g, float R, float s, float deg = 0)
        {
            Collar(g, R);
            var pst = PullXform(g);
            float th = (deg > 0 ? deg : s < 0 ? LlOnDeg : LlOffDeg) * MathF.PI / 180f, sn = MathF.Sin(th), cs = MathF.Cos(th);
            float x = _cx, gw = R * 0.48f, eh = gw * 2f * cs;
            float capY = _cy + s * R * LlGripOut * sn, farY = _cy + s * R * LlGripIn * sn, ringY = capY - s * R * LlRing * sn;
            var capE = new RectangleF(x - gw, capY - eh / 2, gw * 2, eh);
            var farE = new RectangleF(x - gw, farY - eh / 2, gw * 2, eh);
            var ringE = new RectangleF(x - gw, ringY - eh / 2, gw * 2, eh);
            float arcFar = s < 0 ? 0 : 180;   // meitat visible de l'extrem de dins (cap al sòcol)

            // tija cònica fosca, del sòcol fins dins el mànec
            float n0 = R * 0.21f, n1 = R * 0.31f, ny0 = _cy - s * R * 0.22f;   // (surt del sòcol per l'altra banda del centre)
            var neck = new[] { new PointF(x - n0, ny0), new PointF(x + n0, ny0), new PointF(x + n1, farY), new PointF(x - n1, farY) };
            using (var np = new GraphicsPath()) { np.AddPolygon(neck); Oh.SoftShadow(g, np, 1.3f, 1.9f, 2f, 120); }
            var nr = RectangleF.FromLTRB(x - n1 - 0.5f, Math.Min(ny0, farY) - 0.5f, x + n1 + 0.5f, Math.Max(ny0, farY) + 0.5f);
            using (var nb = new LinearGradientBrush(nr, Color.Black, Color.Black, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(22, 25, 30), Color.FromArgb(92, 100, 112), Color.FromArgb(54, 60, 70), Color.FromArgb(18, 20, 24) },
                    Positions = new[] { 0f, 0.3f, 0.6f, 1f }
                }
            }) g.FillPolygon(nb, neck);

            // mànec: cilindre (extrem de dins + cos) amb ombra
            using var body = new GraphicsPath(FillMode.Winding);
            body.AddEllipse(farE);
            body.AddRectangle(RectangleF.FromLTRB(x - gw, Math.Min(capY, farY), x + gw, Math.Max(capY, farY)));
            using (var sh = new GraphicsPath(FillMode.Winding)) { sh.AddPath(body, false); sh.AddEllipse(capE); Oh.SoftShadow(g, sh, 1.8f, 2.6f, 2.6f, 140); }
            var steel = new ColorBlend
            {
                Colors = new[] { Color.FromArgb(58, 66, 80), Color.FromArgb(206, 218, 232), Color.FromArgb(126, 138, 156), Color.FromArgb(66, 74, 88), Color.FromArgb(150, 160, 176) },
                Positions = new[] { 0f, 0.2f, 0.48f, 0.82f, 1f }
            };
            var bb0 = body.GetBounds();
            using (var bb = new LinearGradientBrush(RectangleF.Inflate(bb0, 0.5f, 0.5f), Color.Black, Color.Black, 0f) { InterpolationColors = steel }) g.FillPath(bb, body);
            // moletejat en diamant: només els 2/3 de cap al cap; el terç del costat del coll cònic és llis
            float kY = farY + (capY - farY) / 3f;
            var kE = new RectangleF(x - gw, kY - eh / 2, gw * 2, eh);
            var st = g.Save();
            g.SetClip(body, CombineMode.Intersect);
            using (var kz = new GraphicsPath(FillMode.Winding))
            {
                kz.AddEllipse(kE);
                kz.AddRectangle(RectangleF.FromLTRB(x - gw - 1, Math.Min(kY, capY + s * eh), x + gw + 1, Math.Max(kY, capY + s * eh)));
                g.SetClip(kz, CombineMode.Intersect);
            }
            using (var kd = new Pen(Color.FromArgb(105, 10, 14, 20), 0.33f))
            using (var kl = new Pen(Color.FromArgb(55, 255, 255, 255), 0.25f))
                for (float t = -bb0.Width - bb0.Height; t < bb0.Width + bb0.Height; t += 1.2f)
                {
                    g.DrawLine(kd, bb0.Left + t, bb0.Top, bb0.Left + t + bb0.Height, bb0.Bottom);
                    g.DrawLine(kd, bb0.Left + t, bb0.Bottom, bb0.Left + t + bb0.Height, bb0.Top);
                    g.DrawLine(kl, bb0.Left + t + 0.45f, bb0.Top, bb0.Left + t + 0.45f + bb0.Height, bb0.Bottom);
                }
            g.Restore(st);
            using (var kp = new Pen(Color.FromArgb(90, 16, 18, 22), 0.35f)) g.DrawArc(kp, kE, arcFar, 180);   // vora del moletejat
            using (var ep = new Pen(Color.FromArgb(170, 16, 18, 22), 0.5f))
            {
                g.DrawLine(ep, x - gw, capY, x - gw, farY);
                g.DrawLine(ep, x + gw, capY, x + gw, farY);
                g.DrawArc(ep, farE, arcFar, 180);
            }

            // anell llis brillant entre el moletejat i el cap
            using (var rp = new GraphicsPath(FillMode.Winding))
            {
                rp.AddEllipse(ringE);
                rp.AddRectangle(RectangleF.FromLTRB(x - gw, Math.Min(capY, ringY), x + gw, Math.Max(capY, ringY)));
                using var rb = new LinearGradientBrush(RectangleF.Inflate(rp.GetBounds(), 0.5f, 0.5f), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(80, 88, 100), Color.FromArgb(236, 240, 246), Color.FromArgb(160, 168, 180), Color.FromArgb(84, 92, 104), Color.FromArgb(190, 198, 210) },
                        Positions = new[] { 0f, 0.22f, 0.5f, 0.82f, 1f }
                    }
                };
                g.FillPath(rb, rp);
            }
            using (var ep = new Pen(Color.FromArgb(130, 16, 18, 22), 0.4f)) g.DrawArc(ep, ringE, arcFar, 180);

            // cap pla: vora bisellada brillant, disc gris mat i anell interior
            using (var cb = new LinearGradientBrush(RectangleF.Inflate(capE, 0.5f, 0.5f), Color.FromArgb(240, 243, 247), Color.FromArgb(108, 116, 128), 70f)) g.FillEllipse(cb, capE);
            var disc = RectangleF.Inflate(capE, -gw * 0.16f, -eh * 0.5f * 0.16f);
            using (var db = new LinearGradientBrush(RectangleF.Inflate(disc, 0.5f, 0.5f), Color.FromArgb(104, 104, 96), Color.FromArgb(148, 146, 134), 70f)) g.FillEllipse(db, disc);
            using (var dp = new Pen(Color.FromArgb(160, 36, 38, 42), 0.45f)) g.DrawEllipse(dp, disc);
            var inner = RectangleF.Inflate(disc, -disc.Width * 0.18f, -disc.Height * 0.18f);
            using (var ip = new Pen(Color.FromArgb(110, 50, 52, 56), 0.4f)) g.DrawEllipse(ip, inner);
            using (var hp = new Pen(Color.FromArgb(90, 255, 255, 255), 0.35f)) g.DrawArc(hp, RectangleF.Inflate(inner, 0.35f, 0.35f), 20, 120);
            using (var ep = new Pen(Color.FromArgb(180, 16, 18, 22), 0.55f)) g.DrawEllipse(ep, capE);
            if (pst != null) g.Restore(pst);
        }
        /// <summary>Palanca estirada (PullOut): tot el que hi ha per sobre del collar es fa més gran.</summary>
        GraphicsState? PullXform(Graphics g)
        {
            if (_pull <= 0.001f) return null;
            var st = g.Save();
            float k = 1f + PullScale * _pull;
            g.TranslateTransform(_cx, _cy); g.ScaleTransform(k, k); g.TranslateTransform(-_cx, -_cy);
            return st;
        }

        /// <summary>Tija de la palanca (trapezi del centre del sòcol fins a la punta) amb reflex metàl·lic.</summary>
        void Shaft(Graphics g, float bw, float tw, float tipY, Color dark, Color light, float tipX = float.NaN)
        {
            if (float.IsNaN(tipX)) tipX = _cx;
            if (Math.Abs(tipY - _cy) < 0.6f && Math.Abs(tipX - _cx) < 0.6f) return;
            var poly = new[] { new PointF(_cx - bw, _cy), new PointF(_cx + bw, _cy), new PointF(_cx + tw, tipY), new PointF(_cx - tw, tipY) };
            if (tipX != _cx)
            {
                // palanca de biaix: amplades perpendiculars a l'eix
                float dx = tipX - _cx, dy = tipY - _cy, len = MathF.Sqrt(dx * dx + dy * dy), nx = -dy / len, ny = dx / len;
                poly = new[] { new PointF(_cx - nx * bw, _cy - ny * bw), new PointF(_cx + nx * bw, _cy + ny * bw), new PointF(tipX + nx * tw, tipY + ny * tw), new PointF(tipX - nx * tw, tipY - ny * tw) };
            }
            using (var sp = new GraphicsPath()) { sp.AddPolygon(poly); Oh.SoftShadow(g, sp, 1.5f, 2.0f, 2.2f, 120); }
            float hw = Math.Max(bw, tw);
            var lrect = new RectangleF(Math.Min(_cx, tipX) - hw - 0.5f, Math.Min(_cy, tipY) - 1, hw * 2 + 1 + Math.Abs(tipX - _cx), Math.Abs(tipY - _cy) + 2);
            using var lb = new LinearGradientBrush(lrect, dark, dark, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { dark, light, Oh.Shade(light, 0.55f), dark },
                    Positions = new[] { 0f, 0.35f, 0.6f, 1f }
                }
            };
            g.FillPolygon(lb, poly);
        }
    }

    /// <summary>Polsador rodó momentani (TEST, CALLS, RAIN RPLNT...).</summary>
    internal sealed class OhRoundButton : OhElement, IOhSetIndex
    {
        /// <summary>(Fenix) polsador rodó fix (p.ex. RAT MAN ON): queda enfonsat segons el simulador (SetIndex 1 = enfonsat).</summary>
        public bool Latched, In;
        bool _holdTillChange, _holdFrom;
        public bool SetIndex(int index) { if (!Latched) return false; bool v = index == 1; if (In == v) return false; In = v; return true; }
        /// <summary>(Fenix, Pere 2026-12-06) allotjament quadrat (forat fosc amb vora de bronze i femella hexagonal) dins la tapa.</summary>
        public RectangleF? Housing;
        public override RectangleF DirtyBounds => Housing is RectangleF hz ? RectangleF.Union(base.DirtyBounds, RectangleF.Inflate(hz, 2, 2)) : base.DirtyBounds;
        void DrawHousing(Graphics g, RectangleF h)
        {
            var hr = RectangleF.Inflate(h, -2.2f, -2.2f);
            using (var hp = Oh.RoundRect(hr, 1.6f))
            {
                using (var hb = new LinearGradientBrush(RectangleF.Inflate(hr, 0.5f, 0.5f), Color.FromArgb(6, 6, 7), Color.FromArgb(24, 24, 26), 90f)) g.FillPath(hb, hp);
                using (var bp = new Pen(Color.FromArgb(150, 116, 84), 0.7f)) g.DrawPath(bp, hp);
            }
            using (var ip = new Pen(Color.FromArgb(120, 0, 0, 0), 0.8f)) g.DrawLine(ip, hr.X + 1.2f, hr.Y + 1.2f, hr.Right - 1.2f, hr.Y + 1.2f);
            // femella hexagonal al voltant del polsador
            float nr = _r * 1.22f;
            var hex = new PointF[6];
            for (int k = 0; k < 6; k++) { float a = (k * 60f) * MathF.PI / 180f; hex[k] = new PointF(_cx + nr * MathF.Cos(a), _cy + nr * MathF.Sin(a)); }
            using (var nb = new LinearGradientBrush(new RectangleF(_cx - nr, _cy - nr, nr * 2, nr * 2), Color.FromArgb(52, 54, 58), Color.FromArgb(14, 15, 17), 70f)) g.FillPolygon(nb, hex);
            using (var ep = new Pen(Color.FromArgb(200, 4, 4, 5), 0.5f)) g.DrawPolygon(ep, hex);
        }
        readonly float _cx, _cy, _r; float _hold, _depth;
        /// <summary>Marge de la zona de toc al voltant del botó (0 = just el voltant negre).</summary>
        public float HitPad = 3f;
        public override bool HitTest(PointF p) => RectangleF.Inflate(Bounds, HitPad, HitPad).Contains(p);
        public override IEnumerable<RectangleF> HitAreas { get { yield return RectangleF.Inflate(Bounds, HitPad, HitPad); } }
        public OhRoundButton(string id, float cx, float cy, float r)
        {
            Id = id; _cx = cx; _cy = cy; _r = r; Bounds = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        }
        /// <summary>
        /// Botó que es manté (p.ex. DATE del rellotge): en posar el dit envia "DOWN" i en aixecar-lo "UP", i queda
        /// enfonsat mentre el dit hi és. Sense Hold, un toc envia "PUSH".
        /// </summary>
        public bool Hold;
        bool _down;
        /// <summary>Premut ara mateix al simulador (p.ex. polsador momentani del Fenix llegit: comptador senar).</summary>
        public bool SimHeld;
        bool Pressed => _hold > 0 || _down || SimHeld || (Latched && In);
        public override bool Animating => _hold > 0 || _down || SimHeld || Math.Abs(_depth - (Pressed ? 1 : 0)) > 0.001f;
        public override void Tick(float dt)
        {
            if (_holdTillChange && In != _holdFrom) { _hold = 0; _holdTillChange = false; }
            if (_hold > 0) _hold = Math.Max(0, _hold - dt);
            if (_hold <= 0) _holdTillChange = false;
            _depth = Approach(_depth, Pressed ? 1 : 0, dt * 14f);
        }
        public override void Tap(PointF p)
        {
            if (Hold) return;
            Owner.RaiseCommand(Id, "PUSH");
            if (Latched && Owner.SimDriven) { _hold = 1.2f; _holdTillChange = true; _holdFrom = In; }   // (sense rebot fins que l'avió confirma)
            else if (Latched) { In = !In; _hold = 0.18f; }
            else _hold = 0.18f;
            Changed();
        }
        public override void PressStart(PointF p) { if (!Hold || _down) return; _down = true; Owner.RaiseCommand(Id, "DOWN"); }
        public override void PressEnd() { if (!Hold || !_down) return; _down = false; Owner.RaiseCommand(Id, "UP"); Changed(); }
        /// <summary>
        /// (Proposta Fenix) Polsador rodó com el d'AIDS PRINT / DFDR EVENT del pedestal (CALLS, RAIN RPLNT, CVR, HORN SHUT OFF…).
        /// </summary>
        public bool DarkKey;
        /// <summary>(Proposta Fenix) Amb DarkKey: anell blanc fi al voltant (CALLS, RAIN RPLNT, CVR, HORN SHUT OFF…).</summary>
        public bool Ring;
        public override void Draw(Graphics g)
        {
            if (Housing is RectangleF hz) DrawHousing(g, hz);
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            // (el polsador AIDS PRINT / DFDR EVENT del pedestal: disc negre, anella de quatre osques, disc del mig i punt)
            if (DarkKey)
            {
                if (!Ring) { DrawDarkKey(g, _r); return; }
                // (Fenix, Pere 2026-12-05) anell blanc fi a la vora, i el polsador a dins
                float rw = Math.Max(0.9f, _r * 0.075f), rr = _r - rw / 2;
                using (var sh = new Pen(Color.FromArgb(90, 10, 14, 20), rw)) g.DrawEllipse(sh, _cx - rr + 0.3f, _cy - rr + 0.6f, rr * 2, rr * 2);
                using (var rp = new LinearGradientBrush(o, Color.FromArgb(236, 236, 230), Color.FromArgb(150, 156, 160), 60f))
                using (var pen = new Pen(rp, rw)) g.DrawEllipse(pen, _cx - rr, _cy - rr, rr * 2, rr * 2);
                DrawDarkKey(g, _r - rw * 1.15f);
                return;
            }
            if (Plunger) { DrawPlunger(g, o); return; }
            if (DotKey) { DrawDotKey(g, o); return; }
            using (var sb = new SolidBrush(Color.FromArgb(110, 15, 25, 35))) g.FillEllipse(sb, o.X + 1.3f, o.Y + 2, o.Width, o.Height);
            using (var lg = new LinearGradientBrush(o, Color.FromArgb(70, 74, 78), Color.FromArgb(18, 20, 22), 60f)) g.FillEllipse(lg, o);
            float ir = _r * (0.66f - 0.05f * _depth);
            var i = new RectangleF(_cx - ir, _cy - ir + _depth * 0.6f, ir * 2, ir * 2);
            using (var ib = new LinearGradientBrush(i, Oh.Shade(Color.FromArgb(206, 210, 214), 1f - 0.25f * _depth), Color.FromArgb(84, 90, 96), 50f)) g.FillEllipse(ib, i);
            using (var p = new Pen(Color.FromArgb(40, 44, 48), 0.6f)) g.DrawEllipse(p, i);
        }

        /// <summary>(overhead nou, Pere 2026-12-05) Premut es veu clar: forat negre al voltant, botó més petit i fosc.</summary>
        public bool OvNew;
        void DrawDarkKey(Graphics g, float r)
        {
            if (!OvNew) { A320OverheadControl.LtGuardedButton(g, new PointF(_cx, _cy), r, _depth > 0.5f); return; }
            using (var hb = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1f, _depth * 3f)), 2, 2, 3))) g.FillEllipse(hb, _cx - r, _cy - r, r * 2, r * 2);
            float rr = r * (1f - 0.14f * _depth);
            var c = new PointF(_cx, _cy + 0.5f * _depth);
            A320OverheadControl.LtGuardedButton(g, c, rr, _depth > 0.5f);
            if (_depth > 0.01f) using (var db = new SolidBrush(Color.FromArgb((int)(110 * _depth), 0, 0, 0))) g.FillEllipse(db, c.X - rr, c.Y - rr, rr * 2, rr * 2);
        }

        /// <summary>(Proposta Fenix) TEST dels FIRE: botó fosc dins un forat, amb un anell fi i un punt blanc al mig.</summary>
        public bool DotKey;
        void DrawDotKey(Graphics g, RectangleF o)
        {
            Oh.SoftShadowEllipse(g, RectangleF.Inflate(o, 0.5f, 0.5f), 0.4f, -0.6f, 2.2f, 90);
            using (var lb = new LinearGradientBrush(RectangleF.Inflate(o, 0.5f, 0.5f), Color.FromArgb(26, 30, 36), Color.FromArgb(140, 150, 160), 90f)) g.FillEllipse(lb, o);
            var d = RectangleF.Inflate(o, -_r * 0.14f, -_r * 0.14f);
            d.Offset(0, _depth * 0.4f);
            Oh.SoftShadowEllipse(g, d, 0.6f, 1.0f, 1.4f, 140 - (int)(70 * _depth));
            using (var db = new LinearGradientBrush(RectangleF.Inflate(d, 0.5f, 0.5f), Oh.Shade(Color.FromArgb(76, 80, 86), 1f - 0.25f * _depth), Color.FromArgb(14, 15, 17), 60f)) g.FillEllipse(db, d);
            using (var rp = new Pen(Color.FromArgb(90, 160, 166, 174), 0.45f)) g.DrawEllipse(rp, RectangleF.Inflate(d, -_r * 0.2f, -_r * 0.2f));
            using (var ep = new Pen(Color.FromArgb(200, 10, 11, 13), 0.5f)) g.DrawEllipse(ep, d);
            float dr = _r * 0.16f, dcx = _cx, dcy = _cy + _depth * 0.4f;
            using (var wb = new SolidBrush(Color.FromArgb(228, 230, 226))) g.FillEllipse(wb, dcx - dr, dcy - dr, dr * 2, dr * 2);
        }

        /// <summary>(Proposta Fenix) CARGO SMOKE TEST: èmbol fosc dins un forat rodó, amb femella hexagonal, vist de dalt.</summary>
        public bool Plunger;
        void DrawPlunger(Graphics g, RectangleF o)
        {
            // llavi del forat (fosc a dalt, clar a baix) i forat negre
            Oh.SoftShadowEllipse(g, RectangleF.Inflate(o, 0.5f, 0.5f), 0.4f, -0.6f, 2.4f, 90);
            using (var lb = new LinearGradientBrush(RectangleF.Inflate(o, 0.5f, 0.5f), Color.FromArgb(28, 32, 38), Color.FromArgb(150, 160, 170), 90f)) g.FillEllipse(lb, o);
            var hole = RectangleF.Inflate(o, -_r * 0.1f, -_r * 0.1f);
            using (var hb = new LinearGradientBrush(RectangleF.Inflate(hole, 0.5f, 0.5f), Color.FromArgb(4, 4, 6), Color.FromArgb(30, 31, 34), 90f)) g.FillEllipse(hb, hole);
            // femella hexagonal
            float hr = _r * 0.66f;
            var hex = new PointF[6];
            for (int k = 0; k < 6; k++) { float a = (k * 60f + 30f) * MathF.PI / 180f; hex[k] = new PointF(_cx + hr * MathF.Cos(a), _cy + hr * MathF.Sin(a)); }
            using (var hp = new GraphicsPath()) { hp.AddPolygon(hex); Oh.SoftShadow(g, hp, 0.8f, 1.2f, 1.6f, 140); }
            using (var nb = new LinearGradientBrush(new RectangleF(_cx - hr - 0.5f, _cy - hr - 0.5f, hr * 2 + 1, hr * 2 + 1), Color.FromArgb(92, 94, 98), Color.FromArgb(26, 28, 32), 65f)) g.FillPolygon(nb, hex);
            using (var ep = new Pen(Color.FromArgb(200, 10, 11, 13), 0.5f)) g.DrawPolygon(ep, hex);
            using (var lp = new Pen(Color.FromArgb(70, 255, 255, 255), 0.4f)) { g.DrawLine(lp, hex[3], hex[4]); g.DrawLine(lp, hex[4], hex[5]); }
            // casquet clar del peu de l'èmbol
            float pr = _r * (0.47f - 0.03f * _depth);
            var bush = new RectangleF(_cx - pr * 1.12f, _cy - pr * 1.12f, pr * 2.24f, pr * 2.24f);
            using (var bb = new LinearGradientBrush(RectangleF.Inflate(bush, 0.5f, 0.5f), Color.FromArgb(150, 154, 160), Color.FromArgb(46, 48, 52), 60f)) g.FillEllipse(bb, bush);
            using (var be = new Pen(Color.FromArgb(200, 12, 13, 15), 0.45f)) g.DrawEllipse(be, bush);
            // èmbol amb la petita inclinació avall de la resta d'interruptors en repòs (com la mostra 2): el cap una mica
            // més avall i, per sobre, un pèl del cos cilíndric; en prémer-lo el cap torna cap al centre
            float d = _r * 0.16f * (1f - 0.7f * _depth);
            var cap = new RectangleF(_cx - pr, _cy - pr + d, pr * 2, pr * 2);
            float bw = pr * 0.9f;
            using (var body = new GraphicsPath(FillMode.Winding))
            {
                body.AddEllipse(_cx - bw, _cy - bw, bw * 2, bw * 2);
                body.AddRectangle(RectangleF.FromLTRB(_cx - bw, _cy, _cx + bw, _cy + d));
                Oh.SoftShadow(g, body, 0.8f, 1.2f, 1.4f, 120);
                using var cyb = new LinearGradientBrush(new RectangleF(_cx - bw - 0.5f, _cy - bw, bw * 2 + 1, bw * 2 + d), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(14, 15, 17), Color.FromArgb(104, 106, 112), Color.FromArgb(46, 48, 52), Color.FromArgb(16, 17, 19) },
                        Positions = new[] { 0f, 0.32f, 0.62f, 1f }
                    }
                };
                g.FillPath(cyb, body);
            }
            Oh.SoftShadowEllipse(g, cap, 1.0f, 1.5f, 1.8f, 150 - (int)(80 * _depth));
            using (var cb = new LinearGradientBrush(RectangleF.Inflate(cap, 0.5f, 0.5f), Oh.Shade(Color.FromArgb(124, 126, 130), 1f - 0.25f * _depth), Color.FromArgb(36, 38, 42), 60f)) g.FillEllipse(cb, cap);
            var top = RectangleF.Inflate(cap, -pr * 0.2f, -pr * 0.2f);
            using (var tb = new LinearGradientBrush(RectangleF.Inflate(top, 0.5f, 0.5f), Color.FromArgb(70, 72, 76), Color.FromArgb(96, 98, 102), 60f)) g.FillEllipse(tb, top);
            using (var tp = new Pen(Color.FromArgb(120, 20, 22, 25), 0.4f)) g.DrawEllipse(tp, top);
            using (var sp = new Pen(Color.FromArgb(80, 255, 255, 255), 0.4f)) g.DrawArc(sp, RectangleF.Inflate(cap, -0.4f, -0.4f), 200, 110);
            using (var ep = new Pen(Color.FromArgb(200, 14, 15, 18), 0.5f)) g.DrawEllipse(ep, cap);
        }
    }

    /// <summary>
    /// (Proposta Fenix) Tapa vermella de costat dels interruptors AGENT de CARGO SMOKE: forat fosc en "D" i planxa vermella
    /// amb una osca en "U" al voltant del sòcol de la palanca, oberta cap al centre del panell; pius de la frontissa a fora.
    /// Side = -1: la tapa a l'esquerra (FWD); +1: a la dreta (AFT). (cx, cy) = pivot de la palanca.
    /// </summary>
    internal sealed class OhAgentGuard : OhSilk
    {
        readonly float _cx, _cy, _side;
        public OhAgentGuard(float cx, float cy, float side) { _cx = cx; _cy = cy; _side = side; Bounds = new RectangleF(cx - 46, cy - 30, 92, 60); }
        /// <summary>Zona de toc de la tapa: la part de fora de la planxa (no la palanca).</summary>
        public RectangleF Zone => _side < 0 ? RectangleF.FromLTRB(_cx - 33, _cy - 23, _cx - 12, _cy + 23) : RectangleF.FromLTRB(_cx + 12, _cy - 23, _cx + 33, _cy + 23);
        /// <summary>Tapa oberta: girada cap enfora, dreta sobre la frontissa (es veu el cantell vermell, els esquadres i l'eix negre).</summary>
        public bool Open;
        /// <summary>Només per a l'eina de renderitzar (pàgina de proposta): totes les tapes AGENT obertes.</summary>
        public static bool ShowOpen;
        /// <summary>Tapa vermella d'AGENT (amb forat fosc en "D"); false = una altra tapa (p.ex. la fosca del CKPT DOOR, sense forat).</summary>
        public bool Agent = true;
        /// <summary>Mides de la planxa (des del pivot): fins a fora, fins a dins, mitja alçada i radi de l'osca.</summary>
        public float OutW = 30f, InW = 12f, HalfH = 20f, NotchR = 12.5f;
        public Color Col0 = Color.FromArgb(226, 56, 46), Col1 = Color.FromArgb(150, 26, 22), EdgeCol = Color.FromArgb(200, 70, 10, 8), HiCol = Color.FromArgb(120, 255, 170, 160);
        public override void Draw(Graphics g)
        {
            var st = g.Save();
            if (_side > 0) using (var m = new Matrix(-1, 0, 0, 1, 2 * _cx, 0)) g.MultiplyTransform(m);
            float x = _cx, y = _cy;
            if (Agent)
            {
                // forat fosc en "D" (recte a fora, rodó cap al centre)
                using (var rp = new GraphicsPath(FillMode.Winding))
                {
                    rp.AddRectangle(RectangleF.FromLTRB(x - 31, y - 21.5f, x + 2.5f, y + 21.5f));
                    rp.AddEllipse(x + 2.5f - 21.5f, y - 21.5f, 43, 43);
                    using (var ob = new Pen(Color.FromArgb(150, 165, 175, 186), 1.4f)) g.DrawPath(ob, rp);   // llavi clar
                    using (var rb = new LinearGradientBrush(new RectangleF(x - 32, y - 23, 58, 46), Color.FromArgb(4, 4, 6), Color.FromArgb(34, 36, 40), 90f)) g.FillPath(rb, rp);
                }
                if (Open || ShowOpen) { DrawOpen(g, x, y); g.Restore(st); return; }
            }
            // planxa amb l'osca en "U" (oberta cap a dins)
            float o = OutW, i = InW, h = HalfH, n = NotchR, cr = 2.5f;
            using var p = new GraphicsPath();
            p.StartFigure();
            p.AddLine(x + i, y - n, x + i, y - h + cr);
            p.AddArc(x + i - 2 * cr, y - h, 2 * cr, 2 * cr, 0, -90);
            p.AddLine(x + i - cr, y - h, x - o + cr, y - h);
            p.AddArc(x - o, y - h, 2 * cr, 2 * cr, 270, -90);
            p.AddLine(x - o, y - h + cr, x - o, y + h - cr);
            p.AddArc(x - o, y + h - 2 * cr, 2 * cr, 2 * cr, 180, -90);
            p.AddLine(x - o + cr, y + h, x + i - cr, y + h);
            p.AddArc(x + i - 2 * cr, y + h - 2 * cr, 2 * cr, 2 * cr, 90, -90);
            p.AddLine(x + i, y + h - cr, x + i, y + n);
            p.AddLine(x + i, y + n, x, y + n);
            p.AddArc(x - n, y - n, 2 * n, 2 * n, 90, 180);
            p.AddLine(x, y - n, x + i, y - n);
            p.CloseFigure();
            Oh.SoftShadow(g, p, 1.4f, 2.0f, 2.4f, 150);
            using (var pb = new LinearGradientBrush(new RectangleF(x - o - 1, y - h - 1, o + i + 2, 2 * h + 2), Col0, Col1, 90f)) g.FillPath(pb, p);
            Oh.Grain(g, p);
            using (var hp = new Pen(HiCol, 0.6f)) g.DrawLine(hp, x - o + 3, y - h + 0.6f, x + i - 3, y - h + 0.6f);
            using (var ep = new Pen(EdgeCol, 0.6f)) g.DrawPath(ep, p);
            // pius de la frontissa, a dalt i a baix de la banda de fora
            foreach (float py in new[] { y - h - 3f, y + h })
            {
                var pin = new RectangleF(x - o + 3, py, 9, 3);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(pin, 0.5f, 0.5f), Color.FromArgb(214, 218, 222), Color.FromArgb(88, 92, 98), 90f)) g.FillRectangle(b, pin);
                using var e = new Pen(Color.FromArgb(170, 20, 22, 25), 0.4f); g.DrawRectangle(e, pin.X, pin.Y, pin.Width, pin.Height);
            }
            g.Restore(st);
        }

        /// <summary>
        /// Tapa oberta (captura del Fenix): la femella hexagonal del peu de la palanca queda a la vista; a fora, la tapa dreta
        /// (cantell vermell), els dos esquadres vermells de la frontissa amb el seu cargol i l'eix negre entre ells.
        /// </summary>
        void DrawOpen(Graphics g, float x, float y)
        {
            // femella hexagonal fosca al voltant del sòcol de la palanca
            float hr = 15f;
            var hex = new PointF[6];
            for (int k = 0; k < 6; k++) { float a = k * 60f * MathF.PI / 180f; hex[k] = new PointF(x + hr * MathF.Cos(a), y + hr * MathF.Sin(a)); }
            using (var hp = new GraphicsPath()) { hp.AddPolygon(hex); Oh.SoftShadow(g, hp, 0.8f, 1.2f, 1.8f, 140); }
            using (var nb = new LinearGradientBrush(new RectangleF(x - hr - 0.5f, y - hr - 0.5f, hr * 2 + 1, hr * 2 + 1), Color.FromArgb(70, 72, 70), Color.FromArgb(24, 25, 26), 65f)) g.FillPolygon(nb, hex);
            using (var ep = new Pen(Color.FromArgb(200, 8, 9, 10), 0.5f)) g.DrawPolygon(ep, hex);
            using (var lp = new Pen(Color.FromArgb(60, 255, 255, 255), 0.4f)) { g.DrawLine(lp, hex[3], hex[4]); g.DrawLine(lp, hex[4], hex[5]); }

            // eix negre de la frontissa (cilindre vertical)
            var rod = RectangleF.FromLTRB(x - 27, y - 17.5f, x - 21, y + 17.5f);
            using (var rp = Oh.RoundRect(rod, 2.5f))
            {
                Oh.SoftShadow(g, rp, 1.2f, 1.6f, 2f, 150);
                using var rb = new LinearGradientBrush(RectangleF.Inflate(rod, 0.5f, 0.5f), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(8, 8, 10), Color.FromArgb(84, 86, 92), Color.FromArgb(34, 35, 38), Color.FromArgb(10, 10, 12) },
                        Positions = new[] { 0f, 0.32f, 0.62f, 1f }
                    }
                };
                g.FillPath(rb, rp);
            }
            // esquadres vermells de la frontissa (a dalt i a baix) amb el cargol
            foreach (float ty in new[] { y - 23f, y + 17.5f })
            {
                var tab = RectangleF.FromLTRB(x - 34, ty, x - 15, ty + 5.5f);
                using var tp = Oh.RoundRect(tab, 1.2f);
                Oh.SoftShadow(g, tp, 1.0f, 1.4f, 1.8f, 150);
                using (var tb = new LinearGradientBrush(RectangleF.Inflate(tab, 0.5f, 0.5f), Color.FromArgb(226, 56, 46), Color.FromArgb(150, 26, 22), 90f)) g.FillPath(tb, tp);
                using (var te = new Pen(Color.FromArgb(200, 70, 10, 8), 0.5f)) g.DrawPath(te, tp);
                var sc = new RectangleF(x - 20.8f, ty + 1.15f, 3.2f, 3.2f);
                using (var sb = new LinearGradientBrush(RectangleF.Inflate(sc, 0.3f, 0.3f), Color.FromArgb(230, 232, 236), Color.FromArgb(96, 100, 106), 60f)) g.FillEllipse(sb, sc);
                using (var se = new Pen(Color.FromArgb(180, 20, 22, 25), 0.35f)) { g.DrawEllipse(se, sc); g.DrawLine(se, sc.X + 0.5f, sc.Y + sc.Height / 2, sc.Right - 0.5f, sc.Y + sc.Height / 2); }
            }
            // tapa dreta: el cantell vermell a fora, PER SOBRE dels esquadres de la frontissa, amb ombra cap al forat
            var edge = RectangleF.FromLTRB(x - 38, y - 24, x - 31, y + 24);
            using (var epth = Oh.RoundRect(edge, 1.5f))
            {
                Oh.SoftShadow(g, epth, 2.0f, 1.2f, 2.6f, 170);
                using (var eb = new LinearGradientBrush(RectangleF.Inflate(edge, 0.5f, 0.5f), Color.FromArgb(236, 64, 52), Color.FromArgb(132, 20, 18), 0f)) g.FillPath(eb, epth);
                Oh.Grain(g, epth);
                using var ep = new Pen(Color.FromArgb(200, 70, 10, 8), 0.6f); g.DrawPath(ep, epth);
            }
        }
    }

    /// <summary>Pantalla de 7 segments (voltatge bateria, freqüències RMP).</summary>
    /// <summary>
    /// Pantalla del rellotge del panell principal (CHR, UTC o ET): dígits de 7 segments color LCD crema amb ":",
    /// sense segments apagats. SmallTail: els últims n dígits més petits (els segons de l'UTC). Text buit = apagada.
    /// </summary>
    /// <summary>Rètol temporal (p.ex. a sobre del rellotge): es mostra amb ShowNote i desapareix sol.</summary>
    internal sealed class OhNote : OhElement
    {
        public string Text = "";
        public float Left;
        public OhNote(string id, RectangleF r) { Id = id; Bounds = r; Z = 1000; }
        public override bool HitTest(PointF p) => false;
        public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
        public override bool Animating => Left > 0;
        public override void Tick(float dt) => Left = Math.Max(0, Left - dt);
        public override void Draw(Graphics g)
        {
            if (Left <= 0 || Text.Length == 0) return;
            // una línia per cada "\n", la lletra tan gran com hi càpiga
            var lines = Text.Split('\n');
            float h = Bounds.Height, lh = h / lines.Length;
            float longest = lines.Max(l => Oh.TextW(l, 1f));
            float size = Math.Min(lh * 0.78f, Bounds.Width * 0.92f / Math.Max(1, longest));
            float w = Math.Min(Bounds.Width, longest * size + lh * 0.6f);
            var r = new RectangleF(Bounds.X + (Bounds.Width - w) / 2, Bounds.Y, w, h);
            using (var b = new SolidBrush(Color.FromArgb(240, 18, 20, 24))) g.FillRectangle(b, r);
            using (var p = new Pen(Color.FromArgb(255, 190, 60), Math.Max(0.8f, lh * 0.06f))) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
            for (int i = 0; i < lines.Length; i++)
                Oh.Text(g, lines[i], r.X + r.Width / 2, r.Y + lh * (i + 0.5f), size, Color.FromArgb(255, 210, 120));
        }
    }

    internal sealed class OhClockDisplay : OhElement
    {
        public string Text = "";
        /// <summary>Parell de xifres que fa pampallugues (0 = el primer, 1 = el segon, 2 = el tercer; -1 = cap). Un espai = xifra en blanc.</summary>
        public int BlinkPair = -1;
        float _blinkT;
        readonly int _smallTail;
        static readonly Color Lcd = Color.FromArgb(232, 214, 170);
        public OhClockDisplay(string id, RectangleF r, int smallTail = 0) { Id = id; Bounds = r; _smallTail = smallTail; }
        public override bool HitTest(PointF p) => false;
        public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
        public override bool Animating => BlinkPair >= 0 && !string.IsNullOrEmpty(Text);
        public override void Tick(float dt) => _blinkT = (_blinkT + dt) % 1f;

        public override void Draw(Graphics g)
        {
            if (string.IsNullOrEmpty(Text)) return;
            var area = RectangleF.Inflate(Bounds, -Bounds.Height * 0.12f, -Bounds.Height * 0.14f);
            int nDig = Text.Count(c => c != ':');   // posicions de xifra (també les que van en blanc)
            bool blinkOff = BlinkPair >= 0 && _blinkT >= 0.5f;
            // amplades relatives: dígit 1 (o 0,72 si és dels petits), ":" 0,32
            float units = 0; int seen = 0;
            foreach (char c in Text)
                if (c == ':') units += 0.32f;
                else { seen++; units += seen > nDig - _smallTail ? 0.72f : 1f; }
            float dw = Math.Min(area.Width / units, area.Height * 0.74f);   // dígits amples (l'alçada no canvia)
            float x = area.X + (area.Width - dw * units) / 2f, h = area.Height;
            seen = 0;
            using var dot = new SolidBrush(Lcd);
            foreach (char c in Text)
            {
                if (c == ':')
                {
                    float cw = dw * 0.32f, d = Math.Max(0.6f, dw * 0.13f);
                    g.FillRectangle(dot, x + cw / 2 - d / 2, area.Y + h * 0.3f - d / 2, d, d);
                    g.FillRectangle(dot, x + cw / 2 - d / 2, area.Y + h * 0.72f - d / 2, d, d);
                    x += cw;
                    continue;
                }
                seen++;
                bool small = seen > nDig - _smallTail;
                float w = small ? dw * 0.72f : dw, hh = small ? h * 0.72f : h;
                bool hidden = blinkOff && (seen - 1) / 2 == BlinkPair;
                if (!hidden) OhSeg7.Digit(g, x, area.Bottom - hh, w, hh, c, false, 0.17f, ghost: false, color: Lcd);
                x += w;
            }
        }
    }

    internal sealed class OhSeg7 : OhElement
    {
        public string Text;
        readonly int _cells; readonly string _suffix;
        static readonly Dictionary<char, string> Map = new()
        {
            ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc", ['5'] = "afgcd",
            ['6'] = "afgedc", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg", ['-'] = "g", [' '] = "",
            ['S'] = "afgcd", ['t'] = "fged", ['d'] = "bcdeg", ['o'] = "cdeg", ['L'] = "fed", ['r'] = "eg", ['a'] = "abcdeg", ['A'] = "abcefg", ['C'] = "afed", ['R'] = "abefg", ['T'] = "fged"
        };
        public OhSeg7(string id, RectangleF r, string text, int cells, string suffix)
        {
            Id = id; Bounds = r; Text = text; _cells = cells; _suffix = suffix;
        }
        /// <summary>Color dels dígits (null = taronja). (Proposta Fenix: blanc grisós, com el seu LCD.)</summary>
        public Color? Col;
        public override void Draw(Graphics g)
        {
            var r = Bounds;
            using (var bp = Oh.RoundRect(r, 3f))
            using (var bb = new LinearGradientBrush(r, Color.FromArgb(70, 74, 78), Color.FromArgb(22, 24, 26), 90f)) g.FillPath(bb, bp);
            var win = RectangleF.Inflate(r, -3.5f, -3.5f);
            using (var wb = new SolidBrush(Color.FromArgb(10, 8, 6))) g.FillRectangle(wb, win);
            float sw = _suffix.Length > 0 ? win.Height * 0.42f : 0f;
            var area = RectangleF.Inflate(new RectangleF(win.X, win.Y, win.Width - sw, win.Height), -2f, -2f);
            var cells = new List<(char c, bool dp)>();
            foreach (char ch in Text)
            {
                if (ch == '.' && cells.Count > 0) cells[^1] = (cells[^1].c, true);
                else cells.Add((ch, false));
            }
            int start = _cells - cells.Count;
            float cw = area.Width / _cells;
            float hgt = area.Height * 0.86f;
            float y0 = area.Y + (area.Height - hgt) / 2f;
            for (int i = 0; i < _cells; i++)
            {
                var cell = i >= start && i - start < cells.Count ? cells[i - start] : (' ', false);
                Digit(g, area.X + i * cw, y0, cw, hgt, cell.Item1, cell.Item2, color: Col);
            }
            if (sw > 0) Oh.Text(g, _suffix, win.Right - sw / 2f, win.Y + win.Height * 0.3f, win.Height * 0.36f, Col ?? Oh.SegAmber);
        }

        /// <param name="thick">gruix dels segments respecte de l'amplada del dígit</param>
        /// <param name="ghost">dibuixa els segments apagats (lleugerament visibles)</param>
        internal static void Digit(Graphics g, float x, float y, float w, float h, char c, bool dp, float thick = 0.19f, bool ghost = true, float padF = 0.12f, Color? color = null)
        {
            float pad = w * padF;
            float sx = x + pad, swd = w - pad * 2 - w * 0.1f;
            float t = Math.Max(0.9f, swd * thick);
            float hh = h / 2f;
            Map.TryGetValue(c, out var segs);
            segs ??= "";
            var rects = new (char n, RectangleF r)[]
            {
                ('a', new RectangleF(sx + t * 0.6f, y, swd - t * 1.2f, t)),
                ('g', new RectangleF(sx + t * 0.6f, y + hh - t / 2, swd - t * 1.2f, t)),
                ('d', new RectangleF(sx + t * 0.6f, y + h - t, swd - t * 1.2f, t)),
                ('f', new RectangleF(sx, y + t * 0.6f, t, hh - t * 0.9f)),
                // l'1 (només b i c) ocupa tota l'alçada, igual que la resta de dígits
                ('b', c == '1' ? new RectangleF(sx + swd - t, y, t, hh - t * 0.15f) : new RectangleF(sx + swd - t, y + t * 0.6f, t, hh - t * 0.9f)),
                ('e', new RectangleF(sx, y + hh + t * 0.3f, t, hh - t * 0.9f)),
                ('c', c == '1' ? new RectangleF(sx + swd - t, y + hh + t * 0.15f, t, hh - t * 0.15f) : new RectangleF(sx + swd - t, y + hh + t * 0.3f, t, hh - t * 0.9f)),
            };
            var col = color ?? Oh.SegAmber;
            using var on = new SolidBrush(col);
            using var off = new SolidBrush(Color.FromArgb(ghost ? 26 : 0, col));
            foreach (var (n, rr) in rects) if (ghost || segs.IndexOf(n) >= 0) g.FillRectangle(segs.IndexOf(n) >= 0 ? on : off, rr);
            // R majúscula (pantalla del RUD TRIM): la P amb una pota en diagonal del mig fins a baix a la dreta
            if (c == 'R')
            {
                float x0 = sx + swd * 0.42f, y0 = y + hh + t * 0.2f, x1 = sx + swd - t * 0.5f, y1 = y + h;
                g.FillPolygon(on, new[] { new PointF(x0, y0), new PointF(x0 + t * 1.1f, y0), new PointF(x1 + t * 0.5f, y1), new PointF(x1 - t * 0.6f, y1) });
            }
            if (ghost || dp) g.FillRectangle(dp ? on : off, sx + swd + w * 0.03f, y + h - t, t, t);
        }
    }

    /// <summary>Tecla negra petita (RMP/ACP) amb llum de selecció o text il·luminable.</summary>
    internal sealed class OhKey : OhElement
    {
        public string Label; public bool Led; public bool LedWide; public bool On; public string? Group; public bool LitText; public bool Arrows; public bool Momentary;
        /// <summary>LED en triangle apuntant avall a sobre de la tecla (tecles de l'RMP), en lloc del LED dins la tecla.</summary>
        public bool LedTri;
        /// <summary>Tecla amagada (p.ex. LOAD de l'RMP, que només té el FBW): no es dibuixa ni es pot tocar.</summary>
        public bool Hidden;
        public override bool HitTest(PointF p) => !Hidden && base.HitTest(p);
        public override IEnumerable<RectangleF> HitAreas { get { if (!Hidden) foreach (var r in base.HitAreas) yield return r; } }
        /// <summary>Radi de les cantonades de la tecla (2,5 = el de sempre).</summary>
        public float CornerR = 2.5f;
        /// <summary>Una sola fletxa amb dues puntes (tecla de canvi ACTIVE ↔ STBY de l'RMP nou) en lloc de dues fletxes.</summary>
        public bool ArrowDouble;
        public override RectangleF DirtyBounds => LedTri ? RectangleF.FromLTRB(Bounds.X - 4, Bounds.Y - 14, Bounds.Right + 4, Bounds.Bottom + 4) : RectangleF.Inflate(Bounds, Bezel ? 4 + Bounds.Height * 0.13f : 4, Bezel ? 5 + Bounds.Height * 0.13f : 4);
        float _hold;
        public OhKey(string id, RectangleF r, string label) { Id = id; Bounds = r; Label = label; }
        public override int State => On ? 1 : 0;
        // (FBW) CLR de la MCDU: mantenint-la 1 s esborra tota la línia, com a la cabina
        bool _press, _held; long _pressT;
        public override void PressStart(PointF p) { _held = false; _press = A320OverheadControl.OvhdSim == 1 && Id.StartsWith("PED_MCDU") && Id.EndsWith("_KEY_CLR"); _pressT = Environment.TickCount64; }
        public override void PressEnd() => _press = false;
        public override bool Animating => _hold > 0 || _press;
        public override void Tick(float dt)
        {
            _hold = Math.Max(0, _hold - dt);
            if (_press && Environment.TickCount64 - _pressT >= 1000) { _press = false; _held = true; _hold = 0.16f; Owner.RaiseCommand(Id, "HELD"); Changed(); }
        }
        public override void Tap(PointF p)
        {
            if (_held) { _held = false; return; }
            // ordre cap a l'avió; amb el simulador connectat, el llum el decideix l'avió (aquí només l'efecte de prémer)
            Owner.RaiseCommand(Id, "PUSH");
            if (Momentary || Owner.SimDriven) { _hold = 0.16f; Changed(); return; }
            if (Group != null) { if (On) return; On = true; Owner.ClearGroup(Group, this); }
            else On = !On;
            Changed();
        }
        /// <summary>Estil del panell principal (marc fosc, cara enfonsada, barra de llum centrada).</summary>
        public bool Mip;
        /// <summary>Text gran (p.ex. tecles del DCDU): ocupa més alçada de la tecla, sempre sense sortir de l'amplada.</summary>
        public bool BigText;
        /// <summary>Mida màxima del text a l'estil de l'overhead (el pedestal té les tecles més grans).</summary>
        public float MaxText = 7.2f;
        /// <summary>Segona línia del rètol (tecles de dues línies del MCDU: "RAD" / "NAV").</summary>
        public string? Label2;
        /// <summary>Requadre al voltant de l'etiqueta (lletres E, N, S, W de la MCDU).</summary>
        public bool BoxLabel;
        /// <summary>Factor de mida del text d'una sola línia (1 = el de sempre).</summary>
        public float TextScale = 1f;
        /// <summary>Fletxa dibuixada en lloc del text: 1 amunt, 2 avall, 3 esquerra, 4 dreta (0 = text).</summary>
        public int ArrowDir;
        /// <summary>Tecla taronja amb el rètol fosc (tecla ZOOM del mòdul MCDU del panell principal).</summary>
        public bool Orange;
        /// <summary>(estil Mip) color del llum de dalt quan és encès (null = verd). Panell ECAM: blanc molt càlid.</summary>
        public Color? LedColor;
        /// <summary>(estil Mip) cara vermella (EMER CANC del panell ECAM).</summary>
        public bool Red;
        /// <summary>(estil Mip) bisell en relleu al voltant del rètol (CLR, STS, EMER CANC del panell ECAM).</summary>
        public bool Bezel;

        public override void Draw(Graphics g)
        {
            if (Hidden) return;
            var r = Bounds;
            bool pressed = _hold > 0;
            if (Orange && !Mip)
            {
                using (var sp = Oh.RoundRect(new RectangleF(r.X + 1, r.Y + 1.5f, r.Width, r.Height), 2.5f))
                using (var sb = new SolidBrush(Color.FromArgb(100, 15, 25, 35))) g.FillPath(sb, sp);
                var fo = pressed ? RectangleF.Inflate(r, -0.6f, -0.6f) : r;
                using (var bp = Oh.RoundRect(fo, 2.5f))
                {
                    using (var bb = new LinearGradientBrush(fo, Color.FromArgb(255, 170, 60), Color.FromArgb(205, 105, 10), 90f)) g.FillPath(bb, bp);
                    using var pe = new Pen(Color.FromArgb(90, 45, 0), 0.6f); g.DrawPath(pe, bp);
                }
                float osz = Math.Min(fo.Height * 0.48f * TextScale, (fo.Width - 4) / (Label.Length * 0.64f + 0.2f));
                Oh.Text(g, Label, fo.X + fo.Width / 2, fo.Y + fo.Height / 2 + 0.2f, Math.Min(osz, MaxText), Color.FromArgb(30, 20, 10));
                return;
            }
            if (Mip)
            {
                if (Bezel)
                {
                    // bisell en relleu (foto de Pere) per FORA de la tecla: la tecla és igual que les altres i el marc l'envolta,
                    // clar a dalt i fosc a baix (sobresurt de la planxa)
                    float d = r.Height * 0.13f;
                    var bo = RectangleF.Inflate(r, d, d);
                    float br = Math.Min(3.5f * 0.625f, r.Height * 0.2f) + d;
                    using var bp = Oh.RoundRect(bo, br);
                    Oh.SoftShadow(g, bp, 0.6f, 1.2f, 1.6f, 120);
                    using (var fb = new LinearGradientBrush(RectangleF.Inflate(bo, 0, 0.5f), Color.FromArgb(118, 124, 132), Color.FromArgb(26, 28, 31), 90f)) g.FillPath(fb, bp);
                    using (var ip = Oh.RoundRect(RectangleF.Inflate(bo, -0.3f, -0.3f), br - 0.3f))
                    using (var pe = new Pen(Color.FromArgb(150, 205, 212, 220), 0.45f)) g.DrawPath(pe, ip);
                    using (var pe = new Pen(Color.FromArgb(200, 8, 9, 10), 0.5f)) g.DrawPath(pe, bp);
                }
                var mf = Oh.MipFrame(g, r);
                float mr = Math.Min(2.2f * 0.625f, mf.Height * 0.2f);
                if (Red)
                {
                    // cara vermella (EMER CANC), amb la mateixa ombra de dalt que la cara grisa. No té barreta de llum: quan
                    // s'encén (Fenix: I_ECAM_EMER_CANCEL il·lumina tota la tecla) és la cara sencera que brilla
                    using var rp = Oh.RoundRect(mf, mr);
                    if (On)
                    {
                        using (var gl = new SolidBrush(Color.FromArgb(60, 255, 60, 40))) g.FillPath(gl, rp);
                        using var lp = new GraphicsPath(); lp.AddRectangle(RectangleF.Inflate(mf, mf.Width * 0.1f, mf.Height * 0.1f));
                        using (var pb = new PathGradientBrush(new[] { new PointF(mf.Left, mf.Top), new PointF(mf.Right, mf.Top), new PointF(mf.Right, mf.Bottom), new PointF(mf.Left, mf.Bottom) })
                        { CenterColor = Color.FromArgb(255, 112, 88), SurroundColors = new[] { Color.FromArgb(226, 42, 30) } })
                            g.FillPath(pb, rp);
                    }
                    else
                    {
                        using (var rb = new LinearGradientBrush(RectangleF.Inflate(mf, 0, 0.5f), Color.FromArgb(178, 40, 36), Color.FromArgb(112, 20, 18), 90f)) g.FillPath(rb, rp);
                        var rs = g.Save(); g.SetClip(rp, CombineMode.Intersect);
                        float sh = Math.Min(3f * 0.625f, mf.Height * 0.2f);
                        using (var tb = new LinearGradientBrush(new RectangleF(mf.X, mf.Y - 0.1f, mf.Width, sh + 0.2f), Color.FromArgb(140, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                            g.FillRectangle(tb, mf.X, mf.Y, mf.Width, sh);
                        g.Restore(rs);
                    }
                }
                if (pressed) using (var db = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillRectangle(db, mf);
                float ty = mf.Y + mf.Height / 2f;
                if (Led)
                {
                    float bw = mf.Width * 0.62f, bh = Math.Max(1.1f, mf.Height * 0.09f);
                    var bar = new RectangleF(mf.X + (mf.Width - bw) / 2, mf.Y + mf.Height * 0.14f, bw, bh);
                    using (var bk = new SolidBrush(Color.FromArgb(18, 20, 22))) g.FillRectangle(bk, RectangleF.Inflate(bar, 0.35f, 0.35f));
                    var lc = LedColor ?? Color.FromArgb(92, 240, 138);
                    if (On)
                    {
                        using (var gl = new SolidBrush(Color.FromArgb(70, lc))) g.FillRectangle(gl, RectangleF.Inflate(bar, 0.9f, 0.9f));
                        using (var lb = new SolidBrush(lc)) g.FillRectangle(lb, bar);
                    }
                    else using (var lb = new SolidBrush(LedColor != null ? Color.FromArgb(54, 51, 45) : Color.FromArgb(42, 51, 45))) g.FillRectangle(lb, bar);
                    ty = mf.Y + mf.Height * 0.62f;
                }
                if (Label2 != null)
                {
                    // (amb el llum a dalt, les dues línies van més avall, com el text d'una sola línia)
                    int n = Math.Max(Label.Length, Label2.Length);
                    float s2 = Math.Min(mf.Height * (Led ? 0.27f : 0.36f), mf.Width / (n * 0.6f + 0.4f));
                    Oh.Text(g, Label, mf.X + mf.Width / 2, mf.Y + mf.Height * (Led ? 0.49f : 0.31f), s2, Color.FromArgb(240, 242, 244));
                    Oh.Text(g, Label2, mf.X + mf.Width / 2, mf.Y + mf.Height * (Led ? 0.79f : 0.71f), s2, Color.FromArgb(240, 242, 244));
                }
                else if (Label.Length > 0)
                {
                    float avail = Led ? mf.Height * 0.5f : mf.Height * (BigText ? 0.98f : 0.62f);
                    float size = Math.Min(avail, mf.Width / (Label.Length * 0.6f + (BigText ? 0.15f : 0.4f))) * (BigText ? 1.0f : 0.85f);
                    Oh.Text(g, Label, mf.X + mf.Width / 2, ty, size, Color.FromArgb(240, 242, 244));
                }
                return;
            }
            using (var sp = Oh.RoundRect(new RectangleF(r.X + 1, r.Y + 1.5f, r.Width, r.Height), CornerR))
            using (var sb = new SolidBrush(Color.FromArgb(100, 15, 25, 35))) g.FillPath(sb, sp);
            var f = pressed ? RectangleF.Inflate(r, -0.6f, -0.6f) : r;
            using (var bp = Oh.RoundRect(f, CornerR))
            {
                using (var bb = new LinearGradientBrush(f, Color.FromArgb(70, 74, 78), Color.FromArgb(20, 22, 24), 90f)) g.FillPath(bb, bp);
                using var pe = new Pen(Color.FromArgb(12, 12, 12), 0.6f); g.DrawPath(pe, bp);
            }
            if (LedTri)
            {
                // LED de l'RMP: triangle petit apuntant avall, a sobre de la tecla (verd encès, gris fosc apagat)
                float tw = Math.Min(7f, r.Width * 0.2f), th = tw * 0.62f, tx = r.X + r.Width / 2, tyb = r.Y - 3.2f;
                var tri = new[] { new PointF(tx - tw / 2, tyb - th), new PointF(tx + tw / 2, tyb - th), new PointF(tx, tyb) };
                if (On)
                {
                    using (var gl = new Pen(Color.FromArgb(90, 92, 240, 138), 2.2f) { LineJoin = LineJoin.Round }) g.DrawPolygon(gl, tri);
                    using (var lb = new SolidBrush(Color.FromArgb(110, 245, 150))) g.FillPolygon(lb, tri);
                }
                else
                {
                    using (var lb = new SolidBrush(Color.FromArgb(52, 66, 62))) g.FillPolygon(lb, tri);
                    using (var pe = new Pen(Color.FromArgb(120, 20, 24, 26), 0.4f)) g.DrawPolygon(pe, tri);
                }
            }
            if (Led)
            {
                // LedWide: barra de llum a tota l'amplada de dalt (tecles del FCU / EFIS)
                var led = LedWide ? new RectangleF(f.X + 4, f.Y + 2.4f, f.Width - 8, 2.4f)
                                  : new RectangleF(f.X + 3, f.Y + 2.2f, Math.Min(7f, f.Width * 0.25f), 2.6f);
                using var lb = new SolidBrush(On ? Oh.Green : Color.FromArgb(40, 70, 50));
                g.FillRectangle(lb, led);
            }
            if (Arrows && ArrowDouble)
            {
                using var ap = new Pen(Oh.Green, 3.2f);
                float cx = f.X + f.Width / 2, cy = f.Y + f.Height / 2, hw = f.Width * 0.273f;   // (la mateixa llargada que abans de fer la tecla un 10% més ampla)
                using var cap = new AdjustableArrowCap(2.4f, 1.6f);   // (base de cada punta més alta: 2,4; llargada la mateixa)
                ap.CustomStartCap = cap; ap.CustomEndCap = cap;
                g.DrawLine(ap, cx - hw, cy, cx + hw, cy);
            }
            else if (Arrows)
            {
                using var ap = new Pen(Oh.Green, 1.6f);
                float cx = f.X + f.Width / 2, cy = f.Y + f.Height / 2, hw = f.Width * 0.3f;
                using var cap = new AdjustableArrowCap(2.6f, 2.6f);
                ap.CustomEndCap = cap;
                g.DrawLine(ap, cx - hw, cy - 3, cx + hw, cy - 3);
                g.DrawLine(ap, cx + hw, cy + 3, cx - hw, cy + 3);
            }
            if (Label2 != null)
            {
                int n = Math.Max(Label.Length, Label2.Length);
                float s2 = Math.Min(Math.Min(f.Height * 0.34f, (f.Width - 4) / (n * 0.6f + 0.2f)), MaxText);
                Oh.Text(g, Label, f.X + f.Width / 2, f.Y + f.Height * 0.31f, s2, Oh.Silk);
                Oh.Text(g, Label2, f.X + f.Width / 2, f.Y + f.Height * 0.7f, s2, Oh.Silk);
            }
            else if (ArrowDir > 0)
            {
                // fletxa gruixuda dibuixada com a forma (tija + punta), en lloc del caràcter
                float cx = f.X + f.Width / 2, cy = f.Y + f.Height / 2;
                float len = f.Height * 0.62f, sw = f.Height * 0.13f, hw = f.Height * 0.2f, hl = f.Height * 0.24f;
                var st = g.Save();
                g.TranslateTransform(cx, cy);
                g.RotateTransform(ArrowDir switch { 1 => -90f, 2 => 90f, 3 => 180f, _ => 0f });
                using var ab = new SolidBrush(Oh.Silk);
                g.FillRectangle(ab, -len / 2, -sw / 2, len - hl + 0.5f, sw);
                g.FillPolygon(ab, new[] { new PointF(len / 2 - hl, -hw), new PointF(len / 2, 0), new PointF(len / 2 - hl, hw) });
                g.Restore(st);
            }
            else if (Label.Length > 0)
            {
                Color tc = LitText ? Oh.Lerp(Color.FromArgb(96, 100, 104), Oh.Amber, Owner.Level(On ? 1 : 0, false)) : Oh.Silk;
                float size = Math.Min(f.Height * 0.48f * TextScale, (f.Width - 4) / (Label.Length * 0.64f + 0.2f));
                Oh.Text(g, Label, f.X + f.Width / 2, f.Y + f.Height / 2 + (Led ? 1.2f : 0.2f), Math.Min(size, MaxText), tc);
                if (BoxLabel)
                {
                    float bs = Math.Min(size, MaxText) * 1.45f;
                    using var bp = new Pen(tc, Math.Max(0.8f, bs * 0.08f));
                    g.DrawRectangle(bp, f.X + f.Width / 2 - bs / 2, f.Y + f.Height / 2 - bs / 2 + 0.2f, bs, bs);
                }
            }
        }
    }

    /// <summary>Potenciòmetre de volum ACP: es prem per treure'l (anell il·luminat) o tornar-lo a ficar.</summary>
    internal sealed class OhVolKnob : OhElement
    {
        readonly float _cx, _cy, _r; public bool Out; float _o;
        public OhVolKnob(string id, float cx, float cy, float r)
        {
            Id = id; _cx = cx; _cy = cy; _r = r; Bounds = new RectangleF(cx - r - 2, cy - r - 2, r * 2 + 4, r * 2 + 4);
        }
        public override int State => Out ? 1 : 0;
        public override bool Animating => Math.Abs(_o - (Out ? 1 : 0)) > 0.001f;
        public override void Tick(float dt) => _o = Approach(_o, Out ? 1 : 0, dt * 9f);
        public override void Tap(PointF p) { Out = !Out; Changed(); }
        public override void Draw(Graphics g)
        {
            float r = _r * (1f + 0.08f * _o);
            var o = new RectangleF(_cx - r, _cy - r, r * 2, r * 2);
            using (var sb = new SolidBrush(Color.FromArgb((int)(90 + 40 * _o), 15, 25, 35))) g.FillEllipse(sb, o.X + 1.2f + _o, o.Y + 1.8f + _o, o.Width, o.Height);
            using (var lg = new LinearGradientBrush(o, Color.FromArgb(230, 234, 238), Color.FromArgb(110, 116, 122), 50f)) g.FillEllipse(lg, o);
            using (var p = new Pen(Color.FromArgb(70, 76, 82), 0.7f)) g.DrawEllipse(p, o);
            var ring = RectangleF.Inflate(o, -r * 0.3f, -r * 0.3f);
            using (var rp = new Pen(Oh.Lerp(Color.FromArgb(70, 74, 78), Color.FromArgb(255, 255, 255), Owner.Level(_o, false)), Math.Max(1f, r * 0.16f))) g.DrawEllipse(rp, ring);
        }
    }

    // ═══════════════════════════ ELEMENTS DEL PANELL PRINCIPAL ═══════════════════════════════

    /// <summary>Pantalla apagada (PFD, ND, ECAM, ISIS, DCDU…): marc metàl·lic amb relleu i vidre negre.</summary>
    internal sealed class OhScreen : OhSilk
    {
        readonly RectangleF _outer, _glass; readonly float _radius; readonly bool _screws;
        public OhScreen(RectangleF outer, RectangleF glass, float radius, bool screws)
        {
            _outer = outer; _glass = glass; _radius = radius; _screws = screws;
            Bounds = RectangleF.Inflate(outer, 5, 5);
        }
        public override void Draw(Graphics g)
        {
            using (var op = Oh.RoundRect(_outer, _radius))
            {
                Oh.SoftShadow(g, op, 1.6f, 2.4f, 3f, 130);
                using (var ob = new LinearGradientBrush(_outer, Oh.T(132, 146, 160, 128, 156, 178), Oh.T(74, 86, 98, 68, 92, 112), 60f)) g.FillPath(ob, op);
                using var pe = new Pen(Color.FromArgb(40, 48, 56), 0.8f); g.DrawPath(pe, op);
            }
            // llavi interior fosc al voltant del vidre
            var lip = RectangleF.Inflate(_glass, 2.2f, 2.2f);
            using (var lp = Oh.RoundRect(lip, 2.5f))
            using (var lb = new LinearGradientBrush(lip, Oh.T(24, 28, 32, 22, 30, 38), Oh.T(96, 108, 120, 90, 114, 134), 90f)) g.FillPath(lb, lp);
            using (var gb = new SolidBrush(Color.FromArgb(6, 7, 8))) g.FillRectangle(gb, _glass);
            // reflex molt suau del vidre
            using (var rb = new LinearGradientBrush(_glass, Color.FromArgb(22, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 35f))
                g.FillRectangle(rb, new RectangleF(_glass.X, _glass.Y, _glass.Width, _glass.Height * 0.45f));
            if (_screws)
                foreach (var p in new[] { new PointF(_outer.X + 6, _outer.Y + 6), new PointF(_outer.Right - 6, _outer.Y + 6),
                                          new PointF(_outer.X + 6, _outer.Bottom - 6), new PointF(_outer.Right - 6, _outer.Bottom - 6) })
                    Oh.Dzus(g, p.X, p.Y, 3.6f, 30f + (p.X * 3.1f + p.Y * 1.7f) % 40f);
        }
    }

    /// <summary>
    /// Marc de les pantalles grans (PFD, ND, ECAM), model validat a la pàgina "Marcs de pantalla": visera superior
    /// que sobresurt i fa ombra sobre el vidre, muntants laterals amb relleu, vidre enfonsat, topalls amb cargol a
    /// les cantonades de baix. El vidre manté exactament la mida de sempre. Mides de la maqueta en unitats de
    /// referència (×U per passar a unitats del panell).
    /// </summary>
    internal sealed class OhBezel : OhSilk
    {
        // valors triats per en Pere (2026-11-20)
        const float Hood = 2.00f, HoodShadow = 1.00f, Pillars = 1.35f, GlassDepth = 1.00f, Dark = 0.90f, Boss = 1.50f;
        const float U = 0.625f;
        readonly RectangleF _o, _g;

        public OhBezel(RectangleF outer, RectangleF glass)
        {
            _o = outer; _g = glass;
            float m = (2 * Hood + 8) * U;
            Bounds = RectangleF.FromLTRB(outer.Left - m, outer.Top - m, outer.Right + m, outer.Bottom + m + 6);
        }

        static Color C(float r, float g, float b, float f, int a = 255) =>
            Color.FromArgb(a, Math.Clamp((int)(r * f), 0, 255), Math.Clamp((int)(g * f), 0, 255), Math.Clamp((int)(b * f), 0, 255));

        static void VFill(Graphics g, RectangleF r, Color c0, Color c1)
        {
            if (r.Height <= 0.01f || r.Width <= 0.01f) return;
            using var b = new LinearGradientBrush(RectangleF.Inflate(r, 0, 0.5f), c0, c1, 90f);
            g.FillRectangle(b, r);
        }

        public override void Draw(Graphics g)
        {
            const float fr = 92 * Dark, fg = 104 * Dark, fb = 116 * Dark;   // color del marc
            Color F(float f, int a = 255) => C(fr, fg, fb, f, a);
            float ox0 = _o.Left, oy0 = _o.Top, ox1 = _o.Right, oy1 = _o.Bottom;
            float gx0 = _g.Left, gy0 = _g.Top, gx1 = _g.Right, gy1 = _g.Bottom;

            // 1) cos del marc
            using (var body = Oh.RoundRect(_o, 5 * U))
            {
                Oh.SoftShadow(g, body, 1.5f * U, 3f * U, 4.5f * U, 140);
                using (var bb = new LinearGradientBrush(RectangleF.Inflate(_o, 0, 0.5f), F(1.08f), F(0.90f), 90f)) g.FillPath(bb, body);
                Oh.Grain(g, body);
            }
            using (var ip = Oh.RoundRect(RectangleF.Inflate(_o, -0.6f * U, -0.6f * U), 5 * U))
            using (var pe = new Pen(F(1.32f, 178), 0.9f * U)) g.DrawPath(pe, ip);

            // 2) muntants laterals amb relleu
            foreach (var (x0, x1) in new[] { (ox0 + 1.5f * U, gx0 - 1 * U), (gx1 + 1 * U, ox1 - 1.5f * U) })
            {
                var pr = RectangleF.FromLTRB(x0, gy0 - 2 * U, x1, gy1 + 2 * U);
                if (pr.Width <= 0.1f) continue;
                using var lb = new LinearGradientBrush(RectangleF.Inflate(pr, 0.5f, 0), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { F(1 + 0.30f * Pillars), F(1f), F(1 - 0.38f * Pillars) },
                        Positions = new[] { 0f, 0.45f, 1f }
                    }
                };
                g.FillRectangle(lb, pr);
            }

            // 3) vidre enfonsat
            float st = 4 * GlassDepth * U;
            var step = RectangleF.FromLTRB(gx0 - st, gy0 - st, gx1 + st, gy1 + st);
            using (var sb = new SolidBrush(Color.FromArgb(13, 17, 21))) g.FillRectangle(sb, step);
            VFill(g, step, Color.FromArgb(153, 0, 0, 0), Color.FromArgb(89, 110, 128, 146));
            using (var gb = new SolidBrush(Color.FromArgb(5, 7, 10))) g.FillRectangle(gb, _g);
            using (var lp = new Pen(F(1.32f, 204), 0.8f * U)) g.DrawLine(lp, gx0 - st, gy1 + st - 0.4f * U, gx1 + st, gy1 + st - 0.4f * U);

            // 4) visera superior
            float hy0 = oy0 + 1 * U, hy1 = gy0 - st + 1 * U, hx0 = ox0 - 2 * Hood * U, hx1 = ox1 + 2 * Hood * U;
            var hood = RectangleF.FromLTRB(hx0, hy0, hx1, hy1);
            if (hood.Height > 0.3f)
            {
                using (var hp = Oh.RoundRect(hood, 3 * U))
                {
                    Oh.SoftShadow(g, hp, 0, 2.5f * Hood * U, 3f * Hood * U, 150);
                    using (var hb = new LinearGradientBrush(RectangleF.Inflate(hood, 0, 0.5f), F(1.35f), F(0.82f), 90f)) g.FillPath(hb, hp);
                    Oh.Grain(g, hp);
                }
                using (var tl = new Pen(Color.FromArgb(166, 220, 232, 242), 0.9f * U)) g.DrawLine(tl, hx0 + 3 * U, hy0 + 0.7f * U, hx1 - 3 * U, hy0 + 0.7f * U);
                VFill(g, RectangleF.FromLTRB(hx0 + 1 * U, hy1 - 1.6f * U, hx1 - 1 * U, hy1 + 0.6f * U), F(0.62f), Color.FromArgb(230, 0, 0, 0));
            }

            // 5) ombra de la visera sobre el vidre i reflex suau
            float shh = (gy1 - gy0) * 0.09f * HoodShadow * Math.Max(0.4f, Hood);
            VFill(g, RectangleF.FromLTRB(gx0, gy0, gx1, gy0 + shh), Color.FromArgb((int)(255 * Math.Min(0.85f, 0.7f * HoodShadow)), 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
            VFill(g, RectangleF.FromLTRB(gx0, gy0, gx1, gy0 + (gy1 - gy0) * 0.5f), Color.FromArgb(9, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));

            // 6) topalls quadrats amb cargol a les cantonades de baix
            float bsz = 13 * Boss * U, pw = gx0 - ox0;
            foreach (float cx in new[] { ox0 + pw / 2, ox1 - pw / 2 })
            {
                var br = new RectangleF(cx - bsz / 2, oy1 - bsz - 1.5f * U, bsz, bsz);
                using (var bp = Oh.RoundRect(br, 2 * U))
                {
                    Oh.SoftShadow(g, bp, 0.8f * U, 1.4f * U, 1.6f * U, 150);
                    using (var bb = new LinearGradientBrush(RectangleF.Inflate(br, 0, 0.5f), F(1.20f), F(0.78f), 90f)) g.FillPath(bb, bp);
                }
                using (var bp2 = Oh.RoundRect(RectangleF.Inflate(br, -0.5f * U, -0.5f * U), 2 * U))
                using (var pe = new Pen(F(1.32f, 153), 0.6f * U)) g.DrawPath(pe, bp2);
                float r = bsz * 0.26f, cy = br.Y + bsz / 2;
                using (var rb = new SolidBrush(Color.FromArgb(18, 24, 30))) g.FillEllipse(rb, cx - r - 0.9f * U, cy - r - 0.9f * U, (r + 0.9f * U) * 2, (r + 0.9f * U) * 2);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                    using var pgb = new PathGradientBrush(path)
                    {
                        CenterColor = Color.FromArgb(201, 208, 214),
                        SurroundColors = new[] { Color.FromArgb(62, 70, 78) },
                        CenterPoint = new PointF(cx - r * 0.35f, cy - r * 0.4f)
                    };
                    g.FillPath(pgb, path);
                }
                using (var hb = new SolidBrush(Color.FromArgb(27, 32, 38))) g.FillEllipse(hb, cx - r * 0.42f, cy - r * 0.42f, r * 0.84f, r * 0.84f);
            }
        }
    }

    /// <summary>Peça fosca genèrica (zona dels genolls, safates, tubs): degradat vertical i opcionalment reixeta.</summary>
    internal sealed class OhBlock : OhSilk
    {
        readonly RectangleF _r; readonly Color _top, _bottom; readonly float _radius; readonly int _grill;
        public OhBlock(RectangleF r, Color top, Color bottom, float radius, int grill = 0)
        {
            _r = r; _top = top; _bottom = bottom; _radius = radius; _grill = grill;
            Bounds = RectangleF.Inflate(r, 5, 5);
        }
        public override void Draw(Graphics g)
        {
            using var p = Oh.RoundRect(_r, _radius);
            Oh.SoftShadow(g, p, 1.4f, 2.2f, 2.6f, 120);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(_r, 0.5f, 0.5f), _top, _bottom, 90f)) g.FillPath(b, p);
            using (var hp = new Pen(Color.FromArgb(70, 255, 255, 255), 0.6f)) g.DrawLine(hp, _r.X + _radius, _r.Y + 0.6f, _r.Right - _radius, _r.Y + 0.6f);
            for (int i = 0; i < _grill; i++)
            {
                float y = _r.Y + _r.Height * 0.12f + i * 2.4f;
                using var gp = new Pen(Color.FromArgb(150, 150, 154, 160), 0.8f);
                g.DrawLine(gp, _r.X + 3, y, _r.Right - 3, y);
            }
        }
    }

    /// <summary>Polígon fosc amb degradat vertical (vora del glareshield, llavi inferior, etc.).</summary>
    internal sealed class OhPoly : OhSilk
    {
        readonly PointF[] _pts; readonly Color _top, _bottom; readonly bool _shadow;
        public OhPoly(PointF[] pts, Color top, Color bottom, bool shadow)
        {
            _pts = pts; _top = top; _bottom = bottom; _shadow = shadow;
            Bounds = RectangleF.Inflate(RectangleF.FromLTRB(pts.Min(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.X), pts.Max(p => p.Y)), 5, 5);
        }
        public override void Draw(Graphics g)
        {
            using var path = new GraphicsPath();
            path.AddPolygon(_pts);
            if (_shadow) Oh.SoftShadow(g, path, 1.2f, 2.4f, 3f, 120);
            var b = path.GetBounds();
            using var br = new LinearGradientBrush(RectangleF.Inflate(b, 0.5f, 0.5f), _top, _bottom, 90f);
            g.FillPath(br, path);
        }
    }

    /// <summary>
    /// Visera del glareshield de pell negra: segueix una línia trencada (tram inclinat + horitzontal) amb un gruix
    /// vertical; el perfil és arrodonit (com un tub entapissat): reflex de llum a la part alta, fosca a les vores, i
    /// textura de pell (gra irregular). Es dibuixa per franges paral·leles a la línia, perquè el degradat del perfil
    /// segueixi també el tram inclinat.
    /// </summary>
    internal sealed class OhVisor : OhSilk
    {
        /// <summary>
        /// true: perfil quadrat (model D de la pàgina "Visera A320", colors mesurats al simulador: cara de dalt blau
        /// pissarra, plec, front gris fosc i arrugues d'entapissat). false: la visera arrodonida d'abans.
        /// Les ombres (la pròpia i OhVisorShadow) són les mateixes en tots dos casos.
        /// </summary>
        public static bool SquareProfile = true;

        readonly PointF[] _top; readonly float _th;
        static TextureBrush? _leather;

        public OhVisor(PointF[] top, float thickness)
        {
            _top = top; _th = thickness;
            Bounds = RectangleF.Inflate(RectangleF.FromLTRB(top.Min(p => p.X), top.Min(p => p.Y), top.Max(p => p.X), top.Max(p => p.Y) + thickness), 6, 8);
        }

        /// <summary>
        /// Color del perfil per il·luminació real d'una secció arrodonida (mitja canya): t = 0 (dalt) .. 1 (baix).
        /// Pell negra setinada: difusa baixa + especular ampla i suau (no un reflex dur de plàstic).
        /// </summary>
        static (float r, float g, float b) Shade(float t)
        {
            float a = MathF.PI * (Math.Clamp(t, 0f, 1f) - 0.5f);       // -90° (mira amunt) .. +90° (mira avall)
            float ny = MathF.Sin(a), nz = MathF.Cos(a);                  // normal (y avall, z cap a l'observador)
            const float lyy = -0.62f, lz = 0.78f;                         // llum de dalt i de davant
            float diff = Math.Max(0f, ny * lyy + nz * lz);
            float hy = lyy, hz = lz + 1f; float hn = MathF.Sqrt(hy * hy + hz * hz); hy /= hn; hz /= hn;
            float nh = Math.Max(0f, ny * hy + nz * hz);
            float spec = 0.55f * MathF.Pow(nh, 9f) + 0.25f * MathF.Pow(nh, 40f);   // lluentor setinada
            float fres = MathF.Pow(1f - nz, 3f) * 0.18f;                 // vores una mica més clares (llum rasant)
            float baseL = 0.12f + 0.55f * diff;
            float r = 26f * baseL * 2.2f + 175f * spec + 40f * fres;
            float gg = 26f * baseL * 2.2f + 178f * spec + 42f * fres;
            float b = 29f * baseL * 2.2f + 186f * spec + 46f * fres;
            return (r, gg, b);
        }

        /// <summary>Gra de pell: soroll de dues octaves (cèl·lules irregulars) convertit en relleu amb llum de dalt-esquerra.</summary>
        static TextureBrush Leather()
        {
            if (_leather != null) return _leather;
            const int n = 128;
            var rnd = new Random(23);
            float[] Blur(float[] src, int rad)
            {
                var o = new float[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float sum = 0; int c = 0;
                        for (int dy = -rad; dy <= rad; dy++) for (int dx = -rad; dx <= rad; dx++) { sum += src[((y + dy + n) % n) * n + (x + dx + n) % n]; c++; }
                        o[y * n + x] = sum / c;
                    }
                return o;
            }
            var w = new float[n * n];
            for (int i = 0; i < w.Length; i++) w[i] = (float)rnd.NextDouble();
            var lo = Blur(w, 3); var hi = Blur(w, 1);
            var h = new float[n * n];
            for (int i = 0; i < h.Length; i++)
            {
                // "porus" de pell: valls estretes entre petits coixinets
                float v = 0.65f * lo[i] + 0.35f * hi[i];
                h[i] = MathF.Pow(Math.Clamp((v - 0.35f) * 3.3f, 0f, 1f), 0.7f);
            }
            var bmp = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // relleu isòtrop (sense direcció preferent): el punt respecte a la mitjana dels 4 veïns
                    float avg = (h[((y - 1 + n) % n) * n + x] + h[((y + 1) % n) * n + x] + h[y * n + (x - 1 + n) % n] + h[y * n + (x + 1) % n]) / 4f;
                    float d = h[y * n + x] - avg;
                    float cav = 1f - h[y * n + x];
                    int aLight = (int)Math.Clamp(d * 260f, 0f, 34f);
                    int aDark = (int)Math.Clamp(-d * 300f + cav * 26f, 0f, 60f);
                    bmp.SetPixel(x, y, aLight > aDark ? Color.FromArgb(aLight, 255, 255, 255) : Color.FromArgb(aDark, 0, 0, 0));
                }
            _leather = new TextureBrush(bmp, WrapMode.Tile);
            return _leather;
        }

        static TextureBrush? _mottle;
        /// <summary>Variació de to molt suau i gran (la pell no és mai d'un negre uniforme).</summary>
        static TextureBrush Mottle()
        {
            if (_mottle != null) return _mottle;
            var rnd = new Random(5);
            const int n = 32;
            var bmp = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = (float)rnd.NextDouble() * 2 - 1;
                    bmp.SetPixel(x, y, v > 0 ? Color.FromArgb((int)(v * 5), 255, 255, 255) : Color.FromArgb((int)(-v * 8), 0, 0, 0));
                }
            _mottle = new TextureBrush(bmp, WrapMode.Tile);
            return _mottle;
        }

        public override void Draw(Graphics g)
        {
            var bottom = _top.Select(p => new PointF(p.X, p.Y + _th)).ToArray();
            var outline = _top.Concat(bottom.Reverse()).ToArray();
            using var path = new GraphicsPath();
            path.AddPolygon(outline);
            // ombra suau i ampla sobre els panells de sota (la visera sobresurt)
            Oh.SoftShadow(g, path, 0.6f, 3.4f, 4.5f, 170);
            if (SquareProfile) { DrawSquare(g, path, bottom); return; }
            var st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            var oldIm = g.InterpolationMode;
            // perfil arrodonit il·luminat, en franges paral·leles a la línia trencada
            const int N = 64;
            for (int i = 0; i < N; i++)
            {
                float t = (i + 0.5f) / N;
                var (r, gg, b) = Shade(t);
                var line = _top.Select(p => new PointF(p.X, p.Y + _th * t)).ToArray();
                using var pen = new Pen(Color.FromArgb(Math.Clamp((int)r, 0, 255), Math.Clamp((int)gg, 0, 255), Math.Clamp((int)b, 0, 255)), _th / N + 0.5f) { LineJoin = LineJoin.Round };
                g.DrawLines(pen, line);
            }
            // variació de to gran i suau
            var mb = Mottle();
            mb.ResetTransform(); mb.ScaleTransform(14f, 14f);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.FillPath(mb, path);
            // gra de pell fi, escalat a píxels reals
            var lb = Leather();
            lb.ResetTransform(); lb.ScaleTransform(0.9f / Oh.PixelScale, 0.9f / Oh.PixelScale);
            g.FillPath(lb, path);
            g.InterpolationMode = oldIm;
            // costura: punts de fil fosc a prop de la vora de baix, amb el seu petit relleu
            float ty = _th * 0.80f;
            var seam = _top.Select(p => new PointF(p.X, p.Y + ty)).ToArray();
            using (var groove = new Pen(Color.FromArgb(120, 0, 0, 0), _th * 0.10f) { LineJoin = LineJoin.Round })
                g.DrawLines(groove, seam);
            float stitch = Math.Max(0.9f, _th * 0.09f);
            using (var thread = new Pen(Color.FromArgb(150, 92, 92, 96), Math.Max(0.35f, _th * 0.045f)) { DashPattern = new[] { 2.2f, 1.6f }, LineJoin = LineJoin.Round })
                g.DrawLines(thread, seam.Select(p => new PointF(p.X, p.Y - stitch * 0.15f)).ToArray());
            g.Restore(st);
            // vora de dalt: fil de llum rasant; vora de baix: plec fosc on la pell es gira cap a dins
            using (var tp = new Pen(Color.FromArgb(70, 170, 176, 186), 0.6f) { LineJoin = LineJoin.Round })
                g.DrawLines(tp, _top.Select(p => new PointF(p.X, p.Y + 0.4f)).ToArray());
            using (var ep = new Pen(Color.FromArgb(220, 3, 3, 4), 1.0f) { LineJoin = LineJoin.Round })
                g.DrawLines(ep, bottom);
        }

        // ── perfil quadrat (model D) ──
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        /// <summary>Color del perfil quadrat: t = 0 (dalt) .. 1 (baix). Plec al 55% amb un pas suau del 4%.</summary>
        static Color SquareShade(float t)
        {
            const float crease = 0.55f, soft = 0.04f;
            float tu = Math.Min(1f, t / crease), tl = Math.Max(0f, (t - crease) / (1f - crease));
            float ur = Lerp(54, 48, tu), ug = Lerp(64, 58, tu), ub = Lerp(78, 72, tu);   // cara de dalt: blau pissarra
            float lr = Lerp(36, 26, tl), lg = Lerp(37, 27, tl), lb = Lerp(39, 28, tl);   // front: gris fosc neutre
            float u = Math.Clamp((t - (crease - soft / 2)) / soft, 0f, 1f);
            u = u * u * (3 - 2 * u);
            return Color.FromArgb((int)Lerp(ur, lr, u), (int)Lerp(ug, lg, u), (int)Lerp(ub, lb, u));
        }

        static TextureBrush? _wrinkle;
        /// <summary>Arrugues d'entapissat: soroll "ridged" de 4 octaves, allargat en horitzontal, en relleu amb llum de dalt.</summary>
        static TextureBrush Wrinkle()
        {
            if (_wrinkle != null) return _wrinkle;
            const int n = 256;
            var rnd = new Random(77);
            int[] sizes = { 8, 16, 32, 64 }; float[] weights = { 1f, 0.55f, 0.3f, 0.15f };
            var grids = sizes.Select(m => Enumerable.Range(0, m * m).Select(_ => (float)rnd.NextDouble()).ToArray()).ToArray();
            static float Sm(float t) => t * t * (3 - 2 * t);
            float Val(float x, float y, int o)
            {
                int m = sizes[o]; var a = grids[o];
                float fx = x / n * m, fy = y / n * m; int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy);
                float tx = Sm(fx - x0), ty = Sm(fy - y0);
                float A(int i, int j) => a[(((j % m) + m) % m) * m + ((i % m) + m) % m];
                return Lerp(Lerp(A(x0, y0), A(x0 + 1, y0), tx), Lerp(A(x0, y0 + 1), A(x0 + 1, y0 + 1), tx), ty);
            }
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0;
                    for (int o = 0; o < sizes.Length; o++) { float r = 1 - MathF.Abs(2 * Val(x, y * 2.2f, o) - 1); v += weights[o] * r * r; }
                    h[y * n + x] = v;
                }
            const float k = 1.2f;
            var bmp = new Bitmap(n, n, PixelFormat.Format32bppArgb);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = h[y * n + x] - h[((y + 2) % n) * n + (x + 1) % n];
                    bmp.SetPixel(x, y, d > 0 ? Color.FromArgb((int)Math.Min(70, d * 160 * k), 230, 230, 230)
                                             : Color.FromArgb((int)Math.Min(90, -d * 190 * k), 0, 0, 0));
                }
            _wrinkle = new TextureBrush(bmp, WrapMode.Tile);
            return _wrinkle;
        }

        void DrawSquare(Graphics g, GraphicsPath path, PointF[] bottom)
        {
            var st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            const int N = 64;
            for (int i = 0; i < N; i++)
            {
                float t = (i + 0.5f) / N;
                var line = _top.Select(p => new PointF(p.X, p.Y + _th * t)).ToArray();
                using var pen = new Pen(SquareShade(t), _th / N + 0.5f) { LineJoin = LineJoin.Round };
                g.DrawLines(pen, line);
            }
            // arrugues: la rajola fa ~3 gruixos de visera d'ample (com a la mostra)
            var oldIm = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            var wb = Wrinkle();
            wb.ResetTransform(); float s = _th * 3.06f / 256f; wb.ScaleTransform(s, s);
            g.FillPath(wb, path);
            g.InterpolationMode = oldIm;
            g.Restore(st);
            using (var ep = new Pen(Color.FromArgb(220, 3, 3, 4), 1.0f) { LineJoin = LineJoin.Round })
                g.DrawLines(ep, bottom);
        }
    }

    /// <summary>
    /// Ombra que la visera projecta sobre el mòdul esquerre, l'EFIS i el FCU (model validat a la pàgina "Ombra de la
    /// visera"). És un element per sobre dels botons (no rep tocs), perquè l'ombra també els cobreixi.
    /// </summary>
    internal sealed class OhVisorShadow : OhElement
    {
        // valors triats per en Pere (2026-11-20), en unitats de la imatge de referència
        const float Len = 60f, Softness = 1.45f, Offset = 12f;
        readonly float Darkness;   // 0.60 (franja); la visera +25% = 0.75
        readonly PointF[] _edge;   // vora de baix de la visera (unitats del panell)
        readonly float _k;

        public OhVisorShadow(PointF[] edge, float k, string id, float darkness = 0.60f)
        {
            Id = id; Z = 50; _edge = edge; _k = k; Darkness = darkness;
            float ext = (Len + Offset) * k + 2;
            Bounds = RectangleF.FromLTRB(edge.Min(p => p.X), edge.Min(p => p.Y) - 1, edge.Max(p => p.X), edge.Max(p => p.Y) + ext);
        }
        public override bool HitTest(PointF p) => false;
        public override RectangleF DirtyBounds => Bounds;

        PointF[] Strip(float y0, float y1) =>
            _edge.Select(p => new PointF(p.X, p.Y + y0)).Concat(_edge.Reverse().Select(p => new PointF(p.X, p.Y + y1))).ToArray();

        public override void Draw(Graphics g)
        {
            // Degradat continu (sense franges): per a cada tram de la vora, un rectangle amb degradat vertical
            // deformat (shear) perquè segueixi la inclinació del tram.
            float off = Offset * _k, total = (Offset + Len) * _k;
            const int S = 24;
            var cols = new Color[S + 2]; var pos = new float[S + 2];
            int near = (int)(255 * Math.Min(1f, Darkness * 1.1f));
            cols[0] = Color.FromArgb(near, 0, 0, 0); pos[0] = 0f;
            for (int i = 0; i <= S; i++)
            {
                float t = i / (float)S;
                int a = (int)Math.Round(255 * Math.Min(1f, Darkness * MathF.Pow(1 - t, Softness)));
                cols[i + 1] = Color.FromArgb(a, 0, 0, 0);
                pos[i + 1] = (off + Len * _k * t) / total;
            }
            pos[1] = Math.Max(pos[1], 0.0001f);
            // sense suavitzat de vores: els trams s'ajunten píxel a píxel (sense costura vertical), i el patró del
            // degradat en mirall (TileFlipXY) evita que la vora de baix torni a començar fosca (costura horitzontal)
            var old = g.SmoothingMode; var oldPo = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.None;
            for (int i = 0; i < _edge.Length - 1; i++)
            {
                var p0 = _edge[i]; var p1 = _edge[i + 1];
                if (p1.X - p0.X < 0.01f) continue;
                float slope = (p1.Y - p0.Y) / (p1.X - p0.X);
                var st = g.Save();
                using (var m = new Matrix(1, slope, 0, 1, 0, p0.Y - slope * p0.X)) g.MultiplyTransform(m);
                var rect = new RectangleF(p0.X, 0, p1.X - p0.X, total);
                using (var br = new LinearGradientBrush(new RectangleF(rect.X, 0, rect.Width, total), Color.Black, Color.Transparent, 90f)
                       { InterpolationColors = new ColorBlend { Colors = cols, Positions = pos }, WrapMode = WrapMode.TileFlipXY })
                    g.FillRectangle(br, rect);
                g.Restore(st);
            }
            g.SmoothingMode = old; g.PixelOffsetMode = oldPo;
        }
    }

    /// <summary>
    /// Cantell de la carcassa on van encastats els mòduls del glareshield (model validat a la pàgina "Cantell de la
    /// carcassa"): banda blau fosc, fosca a dalt (a l'ombra dels mòduls, no sobresurt), s'aclareix cap a baix i acaba
    /// amb un plec fosc sobre la franja negra.
    /// </summary>
    internal sealed class OhCasingEdge : OhSilk
    {
        // valors per defecte de la maqueta (2026-11-20)
        const float Bright = 0.62f, TopDark = 0.70f, Fold = 0.80f;
        readonly RectangleF _r;
        public OhCasingEdge(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 1, 3); }
        static Color S(float f) => Color.FromArgb(Math.Clamp((int)(78 * Bright * f), 0, 255), Math.Clamp((int)(100 * Bright * f), 0, 255), Math.Clamp((int)(122 * Bright * f), 0, 255));
        public override void Draw(Graphics g)
        {
            using (var b = new LinearGradientBrush(RectangleF.Inflate(_r, 0, 0.5f), Color.Black, Color.Black, 90f)
            {
                InterpolationColors = new ColorBlend { Colors = new[] { S(1 - 0.8f * TopDark), S(1f), S(0.85f) }, Positions = new[] { 0f, 0.55f, 1f } }
            }) g.FillRectangle(b, _r);
            using (var path = new GraphicsPath()) { path.AddRectangle(_r); Oh.Grain(g, path); }
            float fh = 4.5f * 0.625f;
            var fold = new RectangleF(_r.X, _r.Bottom - 1.5f * 0.625f, _r.Width, fh);
            using (var fb = new LinearGradientBrush(RectangleF.Inflate(fold, 0, 0.3f), Color.FromArgb((int)(255 * 0.85f * Fold), 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                g.FillRectangle(fb, fold);
        }
    }

    /// <summary>Cargol Dzus aïllat (fora dels angles d'una planxa).</summary>
    internal sealed class OhScrewSilk : OhSilk
    {
        readonly float _x, _y, _r;
        public OhScrewSilk(float x, float y, float r) { _x = x; _y = y; _r = r; Bounds = new RectangleF(x - r - 4, y - r - 4, r * 2 + 8, r * 2 + 8); }
        public override void Draw(Graphics g) => Oh.Dzus(g, _x, _y, _r, 35f);
    }

    /// <summary>(Proposta Fenix) Marc gris pla al voltant de les pantalles i les tecles BAT de l'ELEC.</summary>
    internal sealed class OhFenixBezel : OhSilk
    {
        readonly RectangleF _r;
        public OhFenixBezel(RectangleF r) { _r = r; Bounds = RectangleF.Inflate(r, 2, 2); }
        public override void Draw(Graphics g)
        {
            using (var p = Oh.RoundRect(_r, 2f))
            {
                using (var b = new SolidBrush(Color.FromArgb(74, 79, 85))) g.FillPath(b, p);
                using (var e = new Pen(Color.FromArgb(150, 20, 22, 25), 0.9f)) g.DrawPath(e, p);
            }
            using var hp = new Pen(Color.FromArgb(70, 255, 255, 255), 0.7f);
            g.DrawLine(hp, _r.X + 2, _r.Y + 0.8f, _r.Right - 2, _r.Y + 0.8f);
        }
    }

    /// <summary>Sortida d'aire del glareshield (petit difusor fosc amb reixeta).</summary>
    /// <summary>
    /// Pom cònic estriat que penja de la part plana de sota del glareshield (model B de la pàgina "Rotatius del llavi",
    /// a partir de la captura del Fenix): més ample a dalt (a baix un 15% més estret), cantells de baix arrodonits,
    /// fosc a dalt (ombra del glareshield) i més clar a baix. És un element sense toc perquè es dibuixi per sobre dels
    /// marcs de les pantalles i de l'ombra del llavi (hi penja per davant).
    /// </summary>
    internal sealed class OhLipKnob : OhElement
    {
        readonly float _cx, _top, _h, _wt, _wb;
        /// <param name="top">on surt de la part plana (a dalt del pom)</param>
        public OhLipKnob(string id, float cx, float top, float h)
        {
            Id = id; _cx = cx; _top = top; _h = h; _wt = h * 1.8f; _wb = _wt * 0.85f;
            Z = 60;   // per sobre de l'ombra del llavi (OhVisorShadow, Z = 50): el pom hi penja per davant
            Bounds = new RectangleF(cx - _wt / 2 - h * 0.4f, top - 1, _wt + h * 0.8f, h * 1.5f);
        }
        public override bool HitTest(PointF p) => false;
        public override IEnumerable<RectangleF> HitAreas { get { yield break; } }

        public override void Draw(Graphics g)
        {
            float h = _h, y1 = _top + h, r = h * 0.16f;
            float XL(float t) => _cx - (_wt + (_wb - _wt) * t) / 2;
            float XR(float t) => _cx + (_wt + (_wb - _wt) * t) / 2;
            using var body = new GraphicsPath();
            body.AddLine(XL(0), _top, XR(0), _top);
            body.AddLine(XR(0), _top, XR(1 - r / h), y1 - r);
            body.AddBezier(XR(1 - r / h), y1 - r, XR(1), y1 - r * 0.45f, XR(1) - r * 0.45f, y1, XR(1) - r, y1);
            body.AddLine(XR(1) - r, y1, XL(1) + r, y1);
            body.AddBezier(XL(1) + r, y1, XL(1) + r * 0.45f, y1, XL(1), y1 - r * 0.45f, XL(1 - r / h), y1 - r);
            body.CloseFigure();
            // ombra sobre el panell del darrere (avall i una mica a la dreta)
            Oh.SoftShadow(g, body, h * 0.06f, h * 0.12f, h * 0.22f, 140);
            var st = g.Save();
            g.SetClip(body, CombineMode.Intersect);
            var box = new RectangleF(_cx - _wt, _top, _wt * 2, h);
            // to de base: fosc a dalt (ombra del glareshield), més clar a baix
            using (var b = new LinearGradientBrush(new PointF(0, _top - 0.01f), new PointF(0, y1 + 0.01f), Color.Black, Color.Black))
            {
                b.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(24, 26, 29), Color.FromArgb(38, 40, 44), Color.FromArgb(62, 65, 70) },
                    Positions = new[] { 0f, 0.25f, 1f }
                };
                g.FillRectangle(b, box);
            }
            // volum del con: vores fosques i llum a l'esquerra del mig
            using (var b = new LinearGradientBrush(new PointF(_cx - _wt / 2 - 0.01f, 0), new PointF(_cx + _wt / 2 + 0.01f, 0), Color.Black, Color.Black))
            {
                b.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(153, 0, 0, 0), Color.FromArgb(64, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(26, 230, 235, 240),
                                     Color.FromArgb(20, 0, 0, 0), Color.FromArgb(89, 0, 0, 0), Color.FromArgb(166, 0, 0, 0) },
                    Positions = new[] { 0f, 0.14f, 0.36f, 0.42f, 0.6f, 0.86f, 1f }
                };
                b.WrapMode = WrapMode.TileFlipX;
                g.FillRectangle(b, box);
            }
            // estries: segueixen el con i són més juntes a les vores
            const int n = 15;
            for (int i = 1; i < n; i++)
            {
                float u = (float)i / n, c = -MathF.Cos(MathF.PI * u), face = MathF.Sin(MathF.PI * u);
                float xa = _cx + c * _wt / 2, xb = _cx + c * _wb / 2;
                using (var p = new Pen(Color.FromArgb((int)(255 * 0.5f * (0.35f + 0.65f * face)), 0, 0, 0), Math.Max(0.3f, h * 0.05f * face)))
                    g.DrawLine(p, xa, _top, xb, y1);
                float d = h * 0.045f * face;
                using (var p = new Pen(Color.FromArgb((int)(255 * 0.16f * face), 190, 196, 204), Math.Max(0.2f, h * 0.025f * face)))
                    g.DrawLine(p, xa + d, _top, xb + d * 0.85f, y1);
            }
            // ombra del glareshield sobre la part de dalt del pom
            using (var b = new LinearGradientBrush(new PointF(0, _top - 0.01f), new PointF(0, _top + h * 0.3f), Color.FromArgb(178, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)))
                g.FillRectangle(b, _cx - _wt, _top, _wt * 2, h * 0.3f);
            g.Restore(st);
            // cantell de baix: fil de llum
            using (var p = new Pen(Color.FromArgb(71, 170, 176, 184), Math.Max(0.3f, h * 0.03f)))
                g.DrawLine(p, XL(1) + r, y1 - 0.3f, _cx + _wb * 0.15f, y1 - 0.3f);
        }
    }

    internal sealed class OhVent : OhSilk
    {
        readonly float _cx, _cy, _w, _h;
        public OhVent(float cx, float cy, float w, float h) { _cx = cx; _cy = cy; _w = w; _h = h; Bounds = new RectangleF(cx - w / 2 - 4, cy - h / 2 - 4, w + 8, h + 8); }
        public override void Draw(Graphics g)
        {
            var poly = new[] { new PointF(_cx - _w / 2, _cy - _h / 2), new PointF(_cx + _w / 2, _cy - _h / 2), new PointF(_cx + _w * 0.32f, _cy + _h / 2), new PointF(_cx - _w * 0.32f, _cy + _h / 2) };
            using (var sp = new GraphicsPath()) { sp.AddPolygon(poly); Oh.SoftShadow(g, sp, 1f, 1.6f, 1.8f, 120); }
            using (var b = new LinearGradientBrush(new RectangleF(_cx - _w / 2, _cy - _h / 2, _w, _h), Color.FromArgb(70, 72, 76), Color.FromArgb(18, 18, 20), 90f)) g.FillPolygon(b, poly);
            using var p = new Pen(Color.FromArgb(120, 150, 152, 156), 0.6f);
            for (int i = 1; i < 4; i++) { float y = _cy - _h / 2 + _h * i / 4f; float hw = _w / 2 - (_w * 0.18f) * i / 4f; g.DrawLine(p, _cx - hw + 1, y, _cx + hw - 1, y); }
        }
    }

    /// <summary>
    /// Rotatiu doble del QNH: base negra estriada de 2 posicions (índex blanc a "in Hg" o "hPa") i, al mig, un pom
    /// blanc "PULL STD" (es prem/estira). Tocar l'anell exterior canvia la unitat; tocar el pom, PULL STD.
    /// </summary>
    internal enum KnobFace { Baro, Alt, Spd, Hdg }

    internal sealed class OhBaroKnob : OhElement
    {
        readonly float _cx, _cy, _r;
        readonly float _zw;     // mig ample de les zones de toc (en radis)
        readonly bool _alt;     // variant ALT del FCU: pom sense lletres amb estriat de 8 ones; anell 100 / 1000
        readonly KnobFace _face;
        /// <summary>Rotatiu simple (SPD / HDG): sense anell negre de selecció; només 4 zones de toc.</summary>
        bool Simple => _face == KnobFace.Spd || _face == KnobFace.Hdg;
        /// <summary>
        /// PUSH i PULL comparteixen una sola zona (la columna del mig). Toc curt = PUSH;
        /// dit quiet més d'1 s = PULL (en complir-se el segon, sense esperar a aixecar el dit). Si el dit es mou
        /// és un arrossegament: no fa res. Les zones de gir (esquerra / dreta) es mantenen igual.
        /// </summary>
        public bool SingleZone = true;
        const float PullHold = 1f;
        bool _pullArmed, _pullDone; double _pullStart;
        RectangleF ZOne => RectangleF.FromLTRB(_cx - _r * (_zw / 3f), _cy - _r * 1.45f, _cx + _r * (_zw / 3f), _cy + _r * 1.31f);
        public bool Hpa = true, Std;
        // pom momentani: repòs al mig (0); PUSH → endins (-1) 0,25 s; PULL → enfora (+1) 0,25 s
        float _ang, _push, _pushTarget, _pushHold;
        const float HoldTime = 0.25f;
        // gir del pom PULL STD: cada toc a les zones de sota in Hg / hPa el gira 10º (esquerra / dreta)
        float _knob, _knobTarget;
        const float KnobStep = 10f;
        // mantenint el dit a les zones de gir més de 0,6 s: gir continu a 50º/s fins que s'aixeca
        // (temps real, no dt: el tic d'animació limita dt i el gir quedaria curt)
        static readonly System.Diagnostics.Stopwatch s_clock = System.Diagnostics.Stopwatch.StartNew();
        int _holdDir; float _holdT, _holdBase; double _holdStart; bool _skipTap;
        int _stepsSent;   // passos de 10º ja enviats a l'avió (cada pas = 1 INC / DEC)

        /// <summary>Envia un INC / DEC per cada pas de 10º que el pom hagi girat des de l'últim enviament.</summary>
        void SendSteps()
        {
            int steps = (int)Math.Floor(_knobTarget / KnobStep + 1e-4f);
            while (_stepsSent < steps) { _stepsSent++; Owner.RaiseCommand(Id, "INC"); }
            while (_stepsSent > steps) { _stepsSent--; Owner.RaiseCommand(Id, "DEC"); }
        }
        const float HoldDelay = 0.6f, HoldSpeed = 100f;
        // zones de toc: "in Hg" i "hPa" (rètols de dalt) giren l'anell; entre els dos rètols = PUSH; meitat de baix del rotatiu = PULL
        // tres franges d'amplada igual (4r / 3 cadascuna)
        // in Hg i hPa: pujades un 50% de la seva alçada (1,45r) respecte de PUSH
        RectangleF ZInHg => RectangleF.FromLTRB(_cx - _r * _zw, _cy - _r * 2.175f, _cx - _r * (_zw / 3f), _cy - _r * 0.725f);
        RectangleF ZHpa => RectangleF.FromLTRB(_cx + _r * (_zw / 3f), _cy - _r * 2.175f, _cx + _r * _zw, _cy - _r * 0.725f);
        RectangleF ZPush => RectangleF.FromLTRB(_cx - _r * (_zw / 3f), _cy - _r * 1.45f, _cx + _r * (_zw / 3f), _cy);
        RectangleF ZPull => Simple ? RectangleF.FromLTRB(_cx - _r * (_zw / 3f), _cy, _cx + _r * (_zw / 3f), _cy + _r * 1.31f)
                                    : RectangleF.FromLTRB(_cx - _r * 0.7f, _cy, _cx + _r * 0.7f, _cy + _r * 1.31f);   // baixa fins al mateix nivell que les zones de gir   // 30% més estreta
        // sota in Hg / hPa (mateixa amplada), fins a les tecles FD / LS: giren el pom 10º a l'esquerra / a la dreta
        // (rotatiu simple: les zones de gir ocupen tota l'alçada, de dalt de PUSH a baix de PULL)
        RectangleF ZLeft => RectangleF.FromLTRB(_cx - _r * _zw, _cy - _r * (Simple ? 1.45f : 0.725f), _cx - _r * (_zw / 3f), _cy + _r * 1.31f);
        RectangleF ZRight => RectangleF.FromLTRB(_cx + _r * (_zw / 3f), _cy - _r * (Simple ? 1.45f : 0.725f), _cx + _r * _zw, _cy + _r * 1.31f);
        public override IEnumerable<RectangleF> HitAreas
        {
            get
            {
                if (SingleZone)
                {
                    if (!Simple) { yield return ZInHg; yield return ZHpa; }
                    yield return ZOne; yield return ZLeft; yield return ZRight; yield break;
                }
                if (!Simple) { yield return ZInHg; yield return ZHpa; }
                yield return ZPush; yield return ZLeft; yield return ZRight; yield return ZPull;
            }
        }
        public override int ZoneSign(int index) { int i = index - (Simple ? 0 : 2); return i == 1 ? -1 : i == 2 ? 1 : 0; }
        public override bool HitTest(PointF p) => SingleZone ? (!Simple && (ZInHg.Contains(p) || ZHpa.Contains(p))) || ZOne.Contains(p) || ZLeft.Contains(p) || ZRight.Contains(p) : (!Simple && (ZInHg.Contains(p) || ZHpa.Contains(p))) || ZPush.Contains(p) || ZPull.Contains(p) || ZLeft.Contains(p) || ZRight.Contains(p);
        const float InHgAng = -38f, HpaAng = 38f;
        public OhBaroKnob(string id, float cx, float cy, float r, bool alt = false, float zoneHalfWidth = 2f, KnobFace face = KnobFace.Baro)
        {
            _face = alt ? KnobFace.Alt : face;
            Id = id; _cx = cx; _cy = cy; _r = r; _ang = HpaAng; _alt = _face == KnobFace.Alt; _zw = zoneHalfWidth;
            Bounds = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        }
        public override int State => (Hpa ? 1 : 0) + (Std ? 2 : 0);
        float TargetAng => Hpa ? HpaAng : InHgAng;
        public override bool Animating => Math.Abs(_ang - TargetAng) > 0.05f || _pushHold > 0 || Math.Abs(_push - _pushTarget) > 0.001f || Math.Abs(_knob - _knobTarget) > 0.05f || _holdDir != 0 || _pullArmed;
        public override void Tick(float dt)
        {
            _ang = Approach(_ang, TargetAng, dt * 400f);
            if (_pushHold > 0) { _pushHold -= dt; if (_pushHold <= 0) { _pushHold = 0; _pushTarget = 0; } }
            if (_pullArmed && s_clock.Elapsed.TotalSeconds - _pullStart >= PullHold)
            {
                _pullArmed = false; _pullDone = true;
                Std = true; _pushTarget = 1; _pushHold = HoldTime;
                Owner.RaiseCommand(Id, "PULL");
            }
            _push = Approach(_push, _pushTarget, dt * 8f);
            if (_holdDir != 0)
            {
                _holdT = (float)(s_clock.Elapsed.TotalSeconds - _holdStart);
                if (_holdT > HoldDelay)
                {
                    _knobTarget = _holdBase + _holdDir * HoldSpeed * (_holdT - HoldDelay);   // només el temps passat d'1 s
                    _knob = _knobTarget;                                                      // continu, sense retard
                    SendSteps();                                                              // 50º/s = 5 passos/s
                }
            }
            _knob = Approach(_knob, _knobTarget, dt * 200f);
        }
        public override void PressStart(PointF p)
        {
            _pullArmed = SingleZone && ZOne.Contains(p); _pullDone = false;
            _pullStart = s_clock.Elapsed.TotalSeconds;
            _holdDir = ZLeft.Contains(p) ? -1 : ZRight.Contains(p) ? 1 : 0;
            _holdT = 0; _skipTap = false;
            _holdStart = s_clock.Elapsed.TotalSeconds; _holdBase = _knobTarget;
        }
        public override void PressEnd()
        {
            _pullArmed = false;
            // si ja ha girat de manera contínua, en aixecar el dit no s'hi suma el pas de 10º
            if (_holdDir != 0 && s_clock.Elapsed.TotalSeconds - _holdStart > HoldDelay)
            {
                _skipTap = true;
                _knobTarget = _holdBase + _holdDir * HoldSpeed * (float)(s_clock.Elapsed.TotalSeconds - _holdStart - HoldDelay);
                _knob = _knobTarget;
                SendSteps();
            }
            _holdDir = 0;
        }
        public override RectangleF DirtyBounds => RectangleF.Inflate(Bounds, 4 + _r * 0.25f, 4 + _r * 0.25f);   // (simple: anell a 1,18r)
        public override void Tap(PointF p)
        {
            if (SingleZone && ZOne.Contains(p))
            {
                if (_pullDone) { _pullDone = false; return; }   // ja ha fet PULL mentre es mantenia el dit
                Std = false; _pushTarget = -1; _pushHold = HoldTime;
                Owner.RaiseCommand(Id, "PUSH");
                Changed();
                return;
            }
            if (!Simple && ZInHg.Contains(p)) { if (!Hpa) return; Hpa = false; Owner.RaiseCommand(Id, _alt ? "STEP100" : "INHG"); }
            else if (!Simple && ZHpa.Contains(p)) { if (Hpa) return; Hpa = true; Owner.RaiseCommand(Id, _alt ? "STEP1000" : "HPA"); }
            else if (ZPull.Contains(p) || ZPush.Contains(p))
            {
                bool pull = ZPull.Contains(p);
                Std = pull;                       // estirar = STD; prémer = torna a QNH
                _pushTarget = pull ? 1 : -1; _pushHold = HoldTime;
                Owner.RaiseCommand(Id, pull ? "PULL" : "PUSH");
            }
            else if (_skipTap) { _skipTap = false; return; }
            else if (ZLeft.Contains(p)) { _knobTarget -= KnobStep; SendSteps(); }   // gira 10º a l'esquerra = 1 DEC
            else if (ZRight.Contains(p)) { _knobTarget += KnobStep; SendSteps(); }  // gira 10º a la dreta = 1 INC
            Changed();
        }
        /// <summary>Pom de l'ALT: sense lletres, contorn amb estriat de 8 ones (gira amb el pom; la llum queda fixa).</summary>
        void DrawLobed(Graphics g, float ir)
        {
            const int N = 128;
            var pts = new PointF[N];
            double rot = _knob * Math.PI / 180.0;
            for (int i = 0; i < N; i++)
            {
                double a = i * 2 * Math.PI / N;
                float rr = ir * (0.93f + 0.07f * (float)Math.Cos(8 * a));
                pts[i] = new PointF(_cx + rr * (float)Math.Sin(a + rot), _cy - rr * (float)Math.Cos(a + rot));
            }
            using var p = new GraphicsPath();
            p.AddPolygon(pts);
            float dk = 1f - 0.18f * Math.Max(0, -_push);
            Color C(int r, int gg, int b) => Color.FromArgb((int)(r * dk), (int)(gg * dk), (int)(b * dk));
            using (var pg = new PathGradientBrush(p) { CenterColor = C(206, 214, 224), SurroundColors = new[] { C(112, 122, 134) }, CenterPoint = new PointF(_cx - ir * 0.3f, _cy - ir * 0.35f) })
                g.FillPath(pg, p);
            // relleu de les ones: llum a les crestes de dalt a l'esquerra i ombra a les de baix a la dreta
            using (var hl = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(0.4f, ir * 0.05f)))
            using (var dl = new Pen(Color.FromArgb(80, 20, 24, 30), Math.Max(0.4f, ir * 0.05f)))
            {
                var st = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                g.DrawArc(hl, _cx - ir * 0.9f, _cy - ir * 0.9f, ir * 1.8f, ir * 1.8f, 180, 110);
                g.DrawArc(dl, _cx - ir * 0.9f, _cy - ir * 0.9f, ir * 1.8f, ir * 1.8f, 0, 110);
                g.Restore(st);
            }
            using (var op = new Pen(Color.FromArgb(120, 70, 78, 88), 0.5f)) g.DrawPath(op, p);
        }

        /// <summary>Rotatiu simple del FCU (SPD / HDG): anell clar fi al voltant, base metàl·lica i el pom a sobre.</summary>
        void DrawSimple(Graphics g)
        {
            float rr = _r * 1.18f;
            var ring = new RectangleF(_cx - rr, _cy - rr, rr * 2, rr * 2);
            using (var db = new SolidBrush(Color.FromArgb(70, 20, 24, 30))) g.FillEllipse(db, ring);
            using (var rp = new Pen(Color.FromArgb(196, 202, 210), Math.Max(0.5f, _r * 0.055f))) g.DrawEllipse(rp, ring);
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            Oh.SoftShadowEllipse(g, o, 1.2f, 1.8f, 2.2f, 130);
            using (var lg = new LinearGradientBrush(o, Color.FromArgb(200, 206, 214), Color.FromArgb(84, 90, 100), 55f)) g.FillEllipse(lg, o);
            using (var ep = new Pen(Color.FromArgb(60, 66, 74), 0.6f)) g.DrawEllipse(ep, o);
            // pom: estirat (+1) més gran i amb més ombra; endinsat (-1) més petit i més fosc. Tot el pom (ombra, cara,
            // estries, triangle) s'escala junt al voltant del centre, perquè l'efecte sigui uniforme
            float ir = _r * 0.72f;
            var i0 = new RectangleF(_cx - ir, _cy - ir, ir * 2, ir * 2);
            var gs = g.Save();
            float sc = 1f + 0.065f * _push;
            g.TranslateTransform(_cx, _cy); g.ScaleTransform(sc, sc); g.TranslateTransform(-_cx, -_cy);
            float sh = Math.Max(0f, 1f + _push);   // 0 endinsat, 1 repòs, 2 estirat
            Oh.SoftShadowEllipse(g, i0, 0.25f + 0.55f * sh, 0.35f + 0.85f * sh, 1.2f + 0.4f * sh, (int)(60 + 80 * Math.Min(1f, sh)));
            if (_push < 0)
            {
                // endinsat: ombra fosca que envolta l'estriat (el pom queda dins el forat)
                float P = -_push;
                using var hp = new GraphicsPath();
                hp.AddPolygon(FacePts(ir));
                using var dp = new Pen(Color.FromArgb((int)(190 * P), 4, 5, 7), ir * 0.16f) { LineJoin = LineJoin.Round };
                g.DrawPath(dp, hp);
            }
            try { DrawSimpleFace(g, ir); } finally { g.Restore(gs); }
        }

        /// <summary>Contorn de la cara del pom simple: 8 ones (HDG) o 40 estries (SPD), girat amb el pom.</summary>
        PointF[] FacePts(float ir)
        {
            const int N = 240;
            var pts = new PointF[N];
            double rot = _knob * Math.PI / 180.0;
            bool hdg = _face == KnobFace.Hdg;
            for (int i = 0; i < N; i++)
            {
                double a = i * 2 * Math.PI / N;
                float q = hdg ? ir * (0.93f + 0.07f * (float)Math.Cos(8 * a)) : ir * (0.975f + 0.025f * (float)Math.Cos(40 * a));
                pts[i] = new PointF(_cx + q * (float)Math.Sin(a + rot), _cy - q * (float)Math.Cos(a + rot));
            }
            return pts;
        }

        void DrawSimpleFace(Graphics g, float ir)
        {
            if (_face == KnobFace.Hdg)
            {
                DrawLobed(g, ir);
                // triangle blau dibuixat a la cara (gira amb el pom)
                var st = g.Save();
                g.TranslateTransform(_cx, _cy); g.RotateTransform(_knob);
                float tr = ir * 0.5f;
                var tri = new[] { new PointF(0, -tr), new PointF(tr * 0.866f, tr * 0.5f), new PointF(-tr * 0.866f, tr * 0.5f) };
                float tdk = 1f - 0.18f * Math.Max(0, -_push);
                using (var tp = new Pen(Color.FromArgb((int)(40 * tdk), (int)(96 * tdk), (int)(210 * tdk)), Math.Max(0.5f, ir * 0.09f)) { LineJoin = LineJoin.Round }) g.DrawPolygon(tp, tri);
                g.Restore(st);
                return;
            }
            // SPD: unes 40 estries al voltant i un cercle blanc molt a tocar del perímetre
            const int N = 240;
            var pts = new PointF[N];
            double rot = _knob * Math.PI / 180.0;
            for (int i = 0; i < N; i++)
            {
                double a = i * 2 * Math.PI / N;
                float q = ir * (0.975f + 0.025f * (float)Math.Cos(40 * a));
                pts[i] = new PointF(_cx + q * (float)Math.Sin(a + rot), _cy - q * (float)Math.Cos(a + rot));
            }
            float dk = 1f - 0.18f * Math.Max(0, -_push);
            Color C(int r, int gg, int b) => Color.FromArgb((int)(r * dk), (int)(gg * dk), (int)(b * dk));
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(pts);
                using (var pg = new PathGradientBrush(p) { CenterColor = C(214, 220, 228), SurroundColors = new[] { C(110, 118, 130) }, CenterPoint = new PointF(_cx - ir * 0.3f, _cy - ir * 0.35f) })
                    g.FillPath(pg, p);
                using (var op = new Pen(Color.FromArgb(120, 60, 66, 76), 0.4f)) g.DrawPath(op, p);
            }
            float wr = ir * 0.86f;
            using (var wp = new Pen(Color.FromArgb(240, 242, 244), Math.Max(0.5f, ir * 0.07f))) g.DrawEllipse(wp, _cx - wr, _cy - wr, wr * 2, wr * 2);
        }

        public override void Draw(Graphics g)
        {
            if (Simple) { DrawSimple(g); return; }
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            Oh.SoftShadowEllipse(g, o, 1.2f, 1.8f, 2.2f, 130);
            // anell exterior negre estriat
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(o);
                using var pg = new PathGradientBrush(p) { CenterColor = Color.FromArgb(58, 60, 64), SurroundColors = new[] { Color.FromArgb(10, 10, 12) }, CenterPoint = new PointF(_cx - _r * 0.3f, _cy - _r * 0.35f) };
                g.FillPath(pg, p);
            }
            var st = g.Save();
            g.TranslateTransform(_cx, _cy); g.RotateTransform(_ang);
            using (var kp = new Pen(Color.FromArgb(150, 0, 0, 0), Math.Max(0.35f, _r * 0.05f)))
            using (var kl = new Pen(Color.FromArgb(70, 160, 165, 170), Math.Max(0.3f, _r * 0.03f)))
                for (int i = 0; i < 36; i++)
                {
                    g.RotateTransform(10);
                    g.DrawLine(kp, 0, -_r * 0.98f, 0, -_r * 0.82f);
                    g.DrawLine(kl, _r * 0.04f, -_r * 0.98f, _r * 0.04f, -_r * 0.84f);
                }
            // índex blanc a l'anell
            using (var ib = new SolidBrush(Color.FromArgb(240, 240, 236))) g.FillRectangle(ib, -_r * 0.05f, -_r * 0.99f, _r * 0.1f, _r * 0.26f);
            g.Restore(st);
            using (var ep = new Pen(Color.FromArgb(5, 5, 6), 0.6f)) g.DrawEllipse(ep, o);
            // pom central "PULL STD": estirat (+1) s'apropa (més gran, més ombra); endinsat (-1) s'allunya (més petit, sense ombra, més fosc)
            float ir = _r * ((_alt ? 0.70f : 0.62f) + 0.045f * _push);
            var i0 = new RectangleF(_cx - ir, _cy - ir, ir * 2, ir * 2);
            float sh = Math.Max(0f, 1f + _push);   // 0 endinsat, 1 repòs, 2 estirat
            if (sh > 0.02f) Oh.SoftShadowEllipse(g, i0, 0.8f * sh, 1.2f * sh, 1.4f + 0.6f * Math.Max(0, _push), (int)(140 * Math.Min(1f, sh)));
            if (_push < 0)
            {
                // forat fosc al voltant quan s'endinsa
                var hole = RectangleF.Inflate(i0, ir * 0.06f * -_push, ir * 0.06f * -_push);
                using var hb = new SolidBrush(Color.FromArgb((int)(200 * -_push), 4, 4, 5));
                g.FillEllipse(hb, hole);
            }
            if (_alt) { DrawLobed(g, ir); return; }
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(i0);
                // cara del pom una mica més fosca perquè les lletres clares es llegeixin bé
                float dk = 1f - 0.18f * Math.Max(0, -_push);
                Color C(int r, int gg, int b) => Color.FromArgb((int)(r * dk), (int)(gg * dk), (int)(b * dk));
                using var pg = new PathGradientBrush(p) { CenterColor = C(182, 187, 192), SurroundColors = new[] { C(104, 110, 116) }, CenterPoint = new PointF(_cx - ir * 0.35f, _cy - ir * 0.4f) };
                g.FillPath(pg, p);
            }
            using (var ip = new Pen(Color.FromArgb(110, 116, 122), 0.5f)) g.DrawEllipse(ip, i0);
            var tc = Color.FromArgb(244, 246, 248);
            // el text gira amb el pom (la llum i l'ombra es queden fixes)
            var ts = g.Save();
            g.TranslateTransform(_cx, _cy); g.RotateTransform(_knob); g.TranslateTransform(-_cx, -_cy);
            Oh.Text(g, "PULL", _cx, _cy - ir * 0.28f, ir * 0.5f, tc);
            Oh.Text(g, "STD", _cx, _cy + ir * 0.3f, ir * 0.5f, tc);
            g.Restore(ts);
        }
    }

    /// <summary>Indicador de tren (LDG GEAR): finestra negra amb "UNLK" vermell a dalt i triangle verd a baix.</summary>
    internal sealed class OhGearInd : OhElement
    {
        public float Unlk, Down;
        public OhGearInd(string id, RectangleF r) { Id = id; Bounds = r; }
        public override void Draw(Graphics g)
        {
            var f = Oh.MipFrame(g, Bounds);
            float half = f.Height / 2f;
            var up = new RectangleF(f.X, f.Y, f.Width, half);
            Oh.Legend(g, up, "UNLK", Oh.Red, Owner.Level(Unlk, false), false, false);
            float lv = Owner.Level(Down, false);
            var c = Oh.Lerp(Color.FromArgb(40, 70, 46), Oh.Green, lv);
            float tw = f.Width * 0.5f, th = half * 0.62f, cx = f.X + f.Width / 2, ty = f.Y + half + (half - th) / 2;
            using var tp = new Pen(c, 1.3f) { LineJoin = LineJoin.Round };
            g.DrawPolygon(tp, new[] { new PointF(cx - tw / 2, ty), new PointF(cx + tw / 2, ty), new PointF(cx, ty + th) });
        }
    }

    /// <summary>
    /// Palanca del tren d'aterratge (com a la captura del Fenix): ranura fosca ampla, pom negre de cilindre amb un
    /// reflex gris a dalt, i la part de la palanca que queda a la vista negra i estriada; puja i baixa animada.
    /// </summary>
    internal sealed class OhGearLever : OhElement
    {
        readonly float _cx, _top, _bottom, _hw, _kh;
        public bool Down = true;
        float _pos = 1f;   // 0 = amunt, 1 = avall
        /// <param name="top">dalt de la ranura</param><param name="bottom">baix de la ranura</param>
        /// <param name="halfWidth">mig ample de la ranura</param><param name="knobH">alçada del pom</param>
        /// Avall, el pom queda just a sota de la ranura (fora); amunt, just a sobre.
        public OhGearLever(string id, float cx, float top, float bottom, float halfWidth, float knobH)
        {
            Id = id; _cx = cx; _top = top; _bottom = bottom; _hw = halfWidth; _kh = knobH;
            Bounds = new RectangleF(cx - halfWidth - 4, top - knobH - 4, halfWidth * 2 + 8, bottom - top + knobH * 2 + 8);
        }
        public override int State => Down ? 1 : 0;
        // En tocar-la fa tot el recorregut lliure (1 s) i envia l'ordre; durant 2 s no fa cas del simulador.
        // Als 2 s mira la palanca del simulador: si no ha fet el canvi, torna enrere; si l'ha fet, es queda.
        float _holdT;      // temps que falta per tornar a fer cas del simulador
        bool? _simDown;    // última posició llegida del simulador
        public override bool Animating => Math.Abs(_pos - (Down ? 1 : 0)) > 0.001f || _holdT > 0;
        public override void Tick(float dt)
        {
            _pos = Approach(_pos, Down ? 1 : 0, dt * 1f);   // recorregut sencer en 1 s
            if (_holdT > 0 && (_holdT -= dt) <= 0)
            {
                if (_simDown is bool s && s != Down) Down = s;
            }
        }
        public override void Tap(PointF p)
        {
            Down = !Down;
            if (Owner.SimDriven) _holdT = 2f;
            Changed();   // l'animació comença abans d'enviar l'ordre
            Owner.RaiseCommand(Id, Down ? "DOWN" : "UP");
        }
        /// <summary>Posició llegida del simulador. Retorna true si la palanca s'ha de moure (fora del segon d'espera).</summary>
        public bool SetFromSim(bool down)
        {
            _simDown = down;
            if (_holdT > 0 || Down == down) return false;
            Down = down;
            return true;
        }

        /// <summary>Cilindre negre vertical (gradient horitzontal) amb un reflex gris a dalt.</summary>
        static void Cylinder(Graphics g, RectangleF r, float kh)
        {
            using (var kb = new LinearGradientBrush(new RectangleF(r.X - 0.01f, 0, r.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(5, 5, 6), Color.FromArgb(44, 46, 50), Color.FromArgb(64, 66, 70), Color.FromArgb(20, 21, 23), Color.FromArgb(4, 4, 5) },
                    Positions = new[] { 0f, 0.3f, 0.42f, 0.72f, 1f }
                }
            }) g.FillRectangle(kb, r);
            var hl = new RectangleF(r.X + r.Width * 0.28f, r.Y + kh * 0.07f, r.Width * 0.24f, kh * 0.32f);
            using (var hp = Oh.RoundRect(hl, r.Width * 0.12f))
            using (var hb = new LinearGradientBrush(hl, Color.FromArgb(160, 205, 208, 212), Color.FromArgb(0, 205, 208, 212), 90f)) g.FillPath(hb, hp);
        }

        public override void Draw(Graphics g)
        {
            float h = _bottom - _top, hw = _hw;
            // ranura: vores amb escombretes estriades i, pel mig, l'obertura totalment negra
            var slot = new RectangleF(_cx - hw, _top, hw * 2, h);
            using (var sp = Oh.RoundRect(slot, hw * 0.6f))
            {
                using (var sb = new LinearGradientBrush(new RectangleF(slot.X - 0.01f, 0, slot.Width + 0.02f, 1), Color.Black, Color.Black, 0f)
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(8, 9, 10), Color.FromArgb(34, 36, 40), Color.FromArgb(8, 9, 10), Color.FromArgb(34, 36, 40), Color.FromArgb(10, 11, 12) }, Positions = new[] { 0f, 0.3f, 0.5f, 0.72f, 1f } } })
                    g.FillPath(sb, sp);
                var st = g.Save();
                g.SetClip(sp, CombineMode.Intersect);
                using (var rp = new Pen(Color.FromArgb(80, 74, 78, 84), 0.35f))
                    for (float x = slot.X + 0.8f; x < slot.Right - 0.4f; x += 1.05f) g.DrawLine(rp, x, slot.Y, x, slot.Bottom);
                g.Restore(st);
                var gap = new RectangleF(_cx - hw * 0.26f, _top + hw * 0.25f, hw * 0.52f, h - hw * 0.5f);
                using (var gp = Oh.RoundRect(gap, hw * 0.26f)) using (var gb = new SolidBrush(Color.Black)) g.FillPath(gb, gp);
                using (var lip = new Pen(Color.FromArgb(120, Oh.PlateHi), 0.5f)) { var st0 = g.Save(); g.TranslateTransform(0.4f, 0.4f); g.DrawPath(lip, sp); g.Restore(st0); }
                using (var ep = new Pen(Color.FromArgb(220, 8, 10, 12), 0.8f)) g.DrawPath(ep, sp);
            }
            // pom: fora de la ranura (avall: just a sota; amunt: just a sobre), partit en dos cilindres
            float kh = _kh, ky = (_top - kh) + (h + kh) * _pos;
            var knob = new RectangleF(_cx - hw, ky, hw * 2, kh);
            // barra del pom cap a l'eix de dins del panell: surt del pom, passa per sobre de la ranura seguint l'obertura
            // negra i s'hi enfonsa en rampa (més ampla i clara a prop del pom, més estreta i fosca fins que es perd en el
            // negre cap a la meitat de la ranura)
            // La barra sempre apunta cap a l'eix (darrere del mig de la ranura): mentre el pom s'hi acosta, el tros visible
            // s'escurça fins a desaparèixer quan el pom hi passa per davant, i després creix cap a l'altre costat
            float pivotY = _top + h / 2f;
            bool down = knob.Y > pivotY, up = knob.Bottom < pivotY;
            if (down || up)
            {
                float edge = down ? knob.Y : knob.Bottom, dir = down ? -1 : 1;
                float y0 = edge - dir * kh * 0.25f;   // (comença amagada sota el pom)
                float y1 = pivotY;
                float f = Math.Clamp(Math.Abs(edge - pivotY) / (h * 0.5f), 0f, 1f);   // 1 a les posicions fixes, 0 a l'eix
                float w0 = hw * (0.3f + 0.32f * f), w1 = hw * 0.3f;
                var bar = new[] { new PointF(_cx - w0, y0), new PointF(_cx + w0, y0), new PointF(_cx + w1, y1), new PointF(_cx - w1, y1) };
                using var bp = new GraphicsPath(); bp.AddPolygon(bar);
                // ombra sobre les escombretes: separada a prop del pom, s'ajunta amb la barra a dins
                var shadow = new[] { new PointF(_cx - w0 + hw * 0.35f, y0), new PointF(_cx + w0 + hw * 0.35f, y0), new PointF(_cx + w1, y1), new PointF(_cx - w1, y1) };
                using (var sb = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillPolygon(sb, shadow);
                // metall: cilindre (gradient de través)
                using (var mb = new LinearGradientBrush(new RectangleF(_cx - w0 - 0.01f, 0, w0 * 2 + 0.02f, 1), Color.Black, Color.Black, 0f)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(40, 42, 46), Color.FromArgb(150, 154, 160), Color.FromArgb(196, 200, 206), Color.FromArgb(96, 100, 106), Color.FromArgb(30, 32, 36) },
                        Positions = new[] { 0f, 0.3f, 0.42f, 0.7f, 1f }
                    }
                }) g.FillPath(mb, bp);
                // rampa: s'enfosqueix fins al negre a mesura que s'endinsa
                using (var fb = new LinearGradientBrush(new PointF(0, y0), new PointF(0, y1 + dir * 0.01f), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(255, 0, 0, 0))
                { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(0, 0, 0, 0), Color.FromArgb(70, 0, 0, 0), Color.FromArgb(255, 0, 0, 0) }, Positions = new[] { 0f, 0.45f, 1f } } })
                    g.FillPath(fb, bp);
            }
            using var kp = Oh.RoundRect(knob, hw * 0.55f);
            Oh.SoftShadow(g, kp, 0.6f, 1.4f, 1.8f, 150);
            var st2 = g.Save();
            g.SetClip(kp, CombineMode.Intersect);
            Cylinder(g, new RectangleF(knob.X, knob.Y, knob.Width / 2, kh), kh);
            Cylinder(g, new RectangleF(knob.X + knob.Width / 2, knob.Y, knob.Width / 2, kh), kh);
            using (var sp2 = new Pen(Color.FromArgb(230, 0, 0, 0), Math.Max(0.4f, hw * 0.06f))) g.DrawLine(sp2, _cx, knob.Y, _cx, knob.Bottom);
            g.Restore(st2);
            using (var pe = new Pen(Color.FromArgb(200, 4, 4, 5), 0.5f)) g.DrawPath(pe, kp);
        }
    }

    /// <summary>Fletxa buida (només el contorn), amunt o avall; opcionalment amb una ratlla dins la tija.</summary>
    internal sealed class OhHollowArrow : OhSilk
    {
        readonly float _cx, _y0, _y1, _hw, _sw, _head; readonly bool _up, _inner;
        /// <param name="y0">extrem de la punta</param><param name="y1">extrem de la cua</param>
        public OhHollowArrow(float cx, float y0, float y1, float halfWidth, float shaftHalf, float head, bool up, bool innerLine)
        {
            _cx = cx; _y0 = y0; _y1 = y1; _hw = halfWidth; _sw = shaftHalf; _head = head; _up = up; _inner = innerLine;
            Bounds = RectangleF.FromLTRB(cx - halfWidth - 2, Math.Min(y0, y1) - 2, cx + halfWidth + 2, Math.Max(y0, y1) + 2);
        }
        public override void Draw(Graphics g)
        {
            float d = _up ? 1 : -1, hb = _y0 + d * _head;   // base de la punta
            var pts = new[]
            {
                new PointF(_cx, _y0), new PointF(_cx + _hw, hb), new PointF(_cx + _sw, hb), new PointF(_cx + _sw, _y1),
                new PointF(_cx - _sw, _y1), new PointF(_cx - _sw, hb), new PointF(_cx - _hw, hb)
            };
            using var p = new Pen(Oh.Silk, 1.0f) { LineJoin = LineJoin.Miter };
            g.DrawPolygon(p, pts);
            if (_inner)
                using (var ip = new Pen(Oh.Silk, Math.Max(0.6f, _sw * 0.5f)))
                    g.DrawLine(ip, _cx, (_y1 + hb) / 2f, _cx, hb + d * 1.5f);
        }
    }

    /// <summary>
    /// Fletxa vermella de la palanca del tren (2026-12-14, FBW): meitat de baix de la fletxa DOWN, encesa quan el FWC ho diu
    /// (tren no estès a l'aproximació) o amb la prova de llums. Apagada no es dibuixa res.
    /// </summary>
    internal sealed class OhRedArrow : OhElement
    {
        readonly float _cx, _y0, _y1, _hw, _sw, _head;
        public float Level;
        public OhRedArrow(string id, float cx, float tip, float tail, float halfWidth, float shaftHalf, float head)
        { Id = id; _cx = cx; _y0 = tip; _y1 = (tip + tail) / 2f; _hw = halfWidth; _sw = shaftHalf; _head = head; Bounds = RectangleF.FromLTRB(cx - halfWidth - 2, _y1 - 2, cx + halfWidth + 2, tip + 2); }
        public override bool HitTest(PointF p) => false;
        public override IEnumerable<RectangleF> HitAreas { get { yield break; } }
        public override void Draw(Graphics g)
        {
            float lv = Owner.Level(Level, false);
            if (lv < 0.02f) return;
            float hb = _y0 - _head;
            var pts = new[] { new PointF(_cx, _y0), new PointF(_cx + _hw, hb), new PointF(_cx + _sw, hb), new PointF(_cx + _sw, _y1), new PointF(_cx - _sw, _y1), new PointF(_cx - _sw, hb), new PointF(_cx - _hw, hb) };
            using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Clamp(lv, 0f, 1f)), Oh.Red))) g.FillPolygon(b, pts);
            using (var p = new Pen(Oh.Silk, 1.0f) { LineJoin = LineJoin.Miter }) g.DrawLines(p, new[] { pts[3], pts[2], pts[1], pts[0], pts[6], pts[5], pts[4] });
        }
    }

    /// <summary>Indicador triple de pressió de frens (ACCU / BRAKES L-R) amb agulles mòbils animades.</summary>
    internal sealed class OhBrakeGauge : OhElement
    {
        readonly float _cx, _cy, _r;
        public float Accu = 3f, Left, Right;           // valors objectiu (×1000 PSI, 0..4)
        float _a = 3f, _l, _rr;                          // valors mostrats (animació)
        public OhBrakeGauge(string id, float cx, float cy, float r)
        {
            Id = id; _cx = cx; _cy = cy; _r = r; Bounds = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        }
        public override int State => (int)Math.Round(Left * 1000);
        public override bool Animating => Math.Abs(_a - Accu) > 0.005f || Math.Abs(_l - Left) > 0.005f || Math.Abs(_rr - Right) > 0.005f;
        public override void Tick(float dt)
        {
            _a = Approach(_a, Accu, dt * 3f); _l = Approach(_l, Left, dt * 3f); _rr = Approach(_rr, Right, dt * 3f);
        }
        // (només és un indicador: no es pot tocar; els valors arriben del simulador)

        // Com a la captura del Fenix: tres eixos amb la seva agulla.
        //  - ACCU PRESS: eix a dalt, l'agulla mira avall; escala 0 (avall-esquerra) … 4 (avall-dreta).
        //  - BRAKES L / R: eixos a baix a l'esquerra i a la dreta; escala 3 (amunt) – 1 – 0 (cap al mig de baix).
        // Angles des de dalt, en sentit horari.
        static float AccuAng(float v) => 180f + 56f - Math.Clamp(v, 0, 4) / 4f * 112f;   // 0 → 236°, 4 → 124°
        static float LAng(float v)
        {
            v = Math.Clamp(v, 0, 3);
            return v >= 1 ? 47f + (1f - v) / 2f * 64f : 102f - v * 55f;   // 3 → -17°, 1 → 47°, 0 → 102°
        }
        static float RAng(float v) => -LAng(v);

        public override void Draw(Graphics g)
        {
            var o = new RectangleF(_cx - _r, _cy - _r, _r * 2, _r * 2);
            Oh.SoftShadowEllipse(g, o, 1.6f, 2.4f, 3f, 140);
            using (var bb = new LinearGradientBrush(o, Color.FromArgb(196, 204, 212), Color.FromArgb(70, 78, 86), 50f)) g.FillEllipse(bb, o);
            var face = RectangleF.Inflate(o, -_r * 0.09f, -_r * 0.09f);
            using (var fb = new SolidBrush(Color.FromArgb(10, 11, 12))) g.FillEllipse(fb, face);
            float fr = face.Width / 2f;
            var tc = Color.FromArgb(235, 235, 230);
            var teal = Color.FromArgb(40, 175, 165);
            var hubA = new PointF(_cx, _cy - fr * 0.64f);
            var hubL = new PointF(_cx - fr * 0.6f, _cy + fr * 0.375f);
            var hubR = new PointF(_cx + fr * 0.6f, _cy + fr * 0.375f);
            PointF At(PointF c, float angDeg, float rad)
            {
                double a = (angDeg - 90) * Math.PI / 180.0;
                return new PointF(c.X + (float)Math.Cos(a) * rad, c.Y + (float)Math.Sin(a) * rad);
            }
            // escala: arc, marques (llargues als valors amb número), números i franja turquesa
            void Scale(PointF c, Func<float, float> ang, float vMax, float rad, (float v, string t)[] labels, float t0, float t1)
            {
                using (var bp = new Pen(teal, fr * 0.07f))
                {
                    float a0 = ang(t0), a1 = ang(t1);
                    g.DrawArc(bp, c.X - rad * 0.9f, c.Y - rad * 0.9f, rad * 1.8f, rad * 1.8f, Math.Min(a0, a1) - 90, Math.Abs(a1 - a0));
                }
                using var p = new Pen(tc, Math.Max(0.5f, fr * 0.025f));
                float s0 = ang(0), s1 = ang(vMax);
                g.DrawArc(p, c.X - rad, c.Y - rad, rad * 2, rad * 2, Math.Min(s0, s1) - 90, Math.Abs(s1 - s0));
                for (float v = 0; v <= vMax + 0.01f; v += 0.5f)
                {
                    bool major = Math.Abs(v - Math.Round(v)) < 0.01f;
                    g.DrawLine(p, At(c, ang(v), rad), At(c, ang(v), rad + fr * (major ? 0.1f : 0.06f)));
                }
                foreach (var (v, t) in labels) { var q = At(c, ang(v), rad + fr * 0.2f); Oh.Text(g, t, q.X, q.Y, fr * 0.15f, tc); }
            }
            Scale(hubA, AccuAng, 4, fr * 0.32f, new[] { (0f, "0"), (4f, "4") }, 2.6f, 3.4f);
            Scale(hubL, LAng, 3, fr * 0.42f, new[] { (0f, "0"), (1f, "1"), (3f, "3") }, 0.05f, 0.9f);
            Scale(hubR, RAng, 3, fr * 0.42f, new[] { (1f, "1"), (3f, "3") }, 0.05f, 0.9f);
            Oh.Text(g, "ACCU", _cx - fr * 0.5f, _cy - fr * 0.68f, fr * 0.15f, tc);
            Oh.Text(g, "PRESS", _cx + fr * 0.52f, _cy - fr * 0.68f, fr * 0.15f, tc);
            Oh.Text(g, "BRAKES", _cx, _cy + fr * 0.72f, fr * 0.14f, tc);
            Oh.Text(g, "PSIx1000", _cx, _cy + fr * 0.86f, fr * 0.1f, Color.FromArgb(70, 130, 215));
            // agulles blanques amb l'eix negre gran (com a la captura)
            void Needle(PointF c, float angDeg, float len)
            {
                var st = g.Save();
                g.TranslateTransform(c.X, c.Y); g.RotateTransform(angDeg);
                var pts = new[] { new PointF(-fr * 0.05f, 0), new PointF(fr * 0.05f, 0), new PointF(fr * 0.018f, -len), new PointF(-fr * 0.018f, -len) };
                using (var sb = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) { var stt = g.Save(); g.TranslateTransform(0.6f, 0.9f); g.FillPolygon(sb, pts); g.Restore(stt); }
                using (var nb = new SolidBrush(Color.FromArgb(250, 250, 246))) g.FillPolygon(nb, pts);
                g.Restore(st);
                float hr = fr * 0.16f;
                var hub = new RectangleF(c.X - hr, c.Y - hr, hr * 2, hr * 2);
                Oh.SoftShadowEllipse(g, hub, 0.5f, 0.8f, 1f, 120);
                using (var hb = new LinearGradientBrush(hub, Color.FromArgb(58, 60, 64), Color.FromArgb(6, 6, 7), 60f)) g.FillEllipse(hb, hub);
            }
            Needle(hubA, AccuAng(_a), fr * 0.34f);
            Needle(hubL, LAng(_l), fr * 0.44f);
            Needle(hubR, RAng(_rr), fr * 0.44f);
            using (var vg = new LinearGradientBrush(face, Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 60f))
                g.FillPie(vg, face.X, face.Y, face.Width, face.Height, 180, 120);
        }
    }

    // ═════════════════════════════════════ EL CONTROL ════════════════════════════════════════

    public sealed partial class A320OverheadControl : Control
    {
        public const float LW = 1250f, LH = 1275f;
        /// <summary>Alçada lògica del panell principal (proporció de la imatge de referència 2286×1362).</summary>
        // Panell principal: pantalla fixa 16:9 (3840×2160 a 4K); el dibuix es retalla per sota
        public const float MainLH = LW * 9f / 16f;
        /// <summary>Espai buit de dalt del dibuix del panell principal que es retalla (la visera toca la vora de dalt).</summary>
        public const float MainTopCut = 14.5f;

        // ── Pàgines: 0 = overhead, 1 = panell principal (glareshield + instruments) ──
        sealed class PageData
        {
            public readonly List<OhSilk> Silk = new();
            public List<OhElement> Els = new();
            public float LH;
            public float Shift;   // unitats lògiques retallades per dalt (el dibuix es desplaça amunt)
            // escala i retall de l'esquerra (pedestal: perquè el seu marc faci la mateixa amplada que el de l'overhead)
            public float ShiftX; public float A = 1f;
            public PointF[] Frame = Array.Empty<PointF>();
            public int ScrollY;
            public bool Visited;
            // superfície guardada mentre la pàgina no és la visible (canvi de pàgina instantani)
            public Bitmap? Bmp; public IntPtr HDib, MemDC, OldObj; public int ContentH; public float S; public int Zoom;
        }
        // 2 = pedestal (només a la seva capa)
        // 3 = mòdul MCDU del panell principal (només a la seva capa)
        readonly PageData[] _pages = { new(), new(), new(), new() };
        int _page;
        List<OhSilk> _silk => _pages[_page].Silk;
        List<OhElement> _els { get => _pages[_page].Els; set => _pages[_page].Els = value; }
        float CurLH => _pages[_page].LH;
        float CurShift => _pages[_page].Shift;
        float CurShiftX => _pages[_page].ShiftX;
        float CurA => _pages[_page].A;
        PointF[] CurFrame => _pages[_page].Frame;
        readonly Dictionary<string, OhElement> _byId = new();
        readonly HashSet<OhElement> _animating = new();
        readonly List<(IOhTestable el, OhElement owner, DateTime until)> _tests = new();

        // El bitmap és una DIB de Windows: GDI+ hi dibuixa (via _bmp, que comparteix la mateixa memòria)
        // i a la pantalla es copia amb BitBlt de GDI, molt més ràpid que Graphics.DrawImage a 4K.
        Bitmap? _bmp;
        IntPtr _hDib, _memDC, _oldObj;
        float _s = 1f;
        int _contentH;
        int _scrollY;
        int _annMode = 1; // 0 TEST, 1 BRT, 2 DIM

        readonly System.Windows.Forms.Timer _anim = new() { Interval = 16 };
        readonly Stopwatch _clock = Stopwatch.StartNew();
        double _lastTick;

        bool _down, _dragging;
        Point _downPt;
        int _downScroll;
        double _lastMoveT;
        int _lastMoveY;
        float _velY, _flingV;
        DateTime _barHideAt = DateTime.MinValue;
        bool _hasPendingScroll;
        int _pendingScroll;
        int _zoom = 100;            // % de l'amplada original (sempre sobre l'original)
        int _offX, _offY;           // origen del panell dins el control (centrat en X, enganxat a baix si hi cap)
        bool _openAtBottom;
        int _btnDrag, _btnPressed;  // 1 = +, 2 = −
        Point _btnDragOff;

        // ─── Win32 ───
        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public uint biSize; public int biWidth; public int biHeight; public ushort biPlanes; public ushort biBitCount;
            public uint biCompression; public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter;
            public uint biClrUsed; public uint biClrImportant;
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr hSection, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr hdc, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
        [DllImport("user32.dll")] static extern int ScrollWindowEx(IntPtr hWnd, int dx, int dy, IntPtr scroll, IntPtr clip, IntPtr hrgnUpdate, IntPtr update, uint flags);
        [StructLayout(LayoutKind.Sequential)] struct WRECT { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern int ScrollWindowEx(IntPtr hWnd, int dx, int dy, ref WRECT scroll, ref WRECT clip, IntPtr hrgnUpdate, IntPtr update, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr hWnd, string name, IntPtr data);
        [DllImport("user32.dll")] static extern bool SetWindowFeedbackSetting(IntPtr hwnd, int feedback, uint flags, uint size, ref int config);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest, IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, uint rop);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr hdc, int mode);
        const int COLORONCOLOR = 3;
        const uint SRCCOPY = 0x00CC0020;
        const uint SW_INVALIDATE = 0x0002;

        /// <summary>Es dispara quan l'usuari canvia un element: (id, estat). Punt d'enganx per a SimConnect.</summary>
        public event Action<string, int>? ElementChanged;
        /// <summary>Ordre d'un element cap a l'avió (id, ordre), p.ex. ("MIP_BARO", "INC").</summary>
        public event Action<string, string>? Command;
        /// <summary>S'ha començat a prémer un element (amb el dit o el ratolí), abans de deixar-lo anar.</summary>
        public event Action<string>? ElementPressed;
        internal void RaiseCommand(string id, string cmd) => Command?.Invoke(id, cmd);

        /// <summary>
        /// QNH del capità llegit del simulador (bidireccional): finestra de l'EFIS i anell in Hg / hPa.
        /// mode: 0 = STD, 1 = QNH, 2 = QFE. Sense corrent la finestra queda apagada.
        /// </summary>
        /// <summary>Posició de l'anell negre d'un rotatiu doble llegida del simulador (QNH: true = hPa; ALT: true = 1000).</summary>
        public void SetKnobRing(string id, bool right)
        {
            if (_byId.TryGetValue(id, out var k) && k is OhBaroKnob bk && bk.Hpa != right)
            {
                bk.Hpa = right;
                Redraw(TopDirty(bk));
                if (bk.Animating) { _animating.Add(bk); StartAnim(); }
            }
            _ov?.SetKnobRing(id, right);
        }

        bool _simDriven;
        /// <summary>
        /// true = hi ha un simulador connectat que governa els llums: les tecles i polsadors no canvien d'estat
        /// en tocar-los (només envien l'ordre i fan l'efecte de prémer); el llum arriba amb SetLight.
        /// </summary>
        public bool SimDriven { get => _simDriven; set { _simDriven = value; if (_ov != null) _ov.SimDriven = value; if (_ped != null) _ped.SimDriven = value; if (_mcduMod != null) _mcduMod.SimDriven = value; if (_modDonor != null) _modDonor.SimDriven = value; } }

        // vidres de les pantalles del panell principal (coordenades del panell): forats de la finestra
        readonly List<RectangleF> _screenGlass = new();
        /// <summary>Els forats de les pantalles han canviat (l'overhead s'ha mogut, obert o tancat, o la mida ha canviat).</summary>
        public event Action? HolesChanged;

        /// <summary>
        /// Forats de les pantalles PFD, ND i ECAM (coordenades de client d'aquest control): el vidre de cada pantalla,
        /// menys la part que tapa l'overhead quan és obert. null si no n'hi ha (overhead a pantalla completa, etc.).
        /// </summary>
        /// <param name="only">Només el vidre amb aquest índex (4 = ISIS), sense les MCDU pop-out.</param>
        public Region? ScreenHoles(int only = -1)
        {
            if (_isOverlay || _page != 1 || _screenGlass.Count == 0 || Width <= 0) return null;
            float s = _s > 0 ? _s : Width / LW;
            float sh = CurShift;
            var rg = new Region(Rectangle.Empty);
            for (int gi = 0; gi < _screenGlass.Count; gi++)
            {
                if (gi == 4 && IsisDrawn) continue;   // (v2: l'ISIS la pinta l'app)
                if (only >= 0 && gi != only) continue;
                if (PopHinted(gi)) continue;          // (falta la finestra: el forat és tapat amb la instrucció de pop-out)
                var gl = _screenGlass[gi];
                var gr = Rectangle.FromLTRB(
                    (int)Math.Round(_offX + gl.Left * s), (int)Math.Round(_offY - _scrollY + (gl.Top - sh) * s),
                    (int)Math.Round(_offX + gl.Right * s), (int)Math.Round(_offY - _scrollY + (gl.Bottom - sh) * s));
                rg.Union(gi < 4 ? FitAspect(gr, GlassAspect) : gr);
            }
            if (_ov != null && _ov.Visible && _ov.Shape != null) rg.Exclude(_ov.Shape);
            if (_ped != null && _ped.Visible && _ped.Shape != null) rg.Exclude(_ped.Shape);
            // el mòdul MCDU tapa les pantalles que té a sota (ISIS, ECAM amb el ZOOM)
            if (McduModOpen) rg.Exclude(_mcduMod!.Bounds);
            // els mòduls del panell principal que es mostren (ENG MASTER, SPEED BRAKE, FLAP, TH) tapen la pantalla que tenen a sota
            foreach (var m in Modules)
                if (m.IsShown && m.Box.Width > 0)
                    foreach (var cv in m.Covers)
                        rg.Exclude(Rectangle.FromLTRB(
                            (int)Math.Floor(_offX + cv.Left * s), (int)Math.Floor(_offY - _scrollY + (cv.Top - sh) * s),
                            (int)Math.Ceiling(_offX + cv.Right * s), (int)Math.Ceiling(_offY - _scrollY + (cv.Bottom - sh) * s)));
            // (A320neo v2) MCDU amb pop-out: forat al vidre de la MCDU del pedestal, o del mòdul MCDU del panell principal
            // (menys el que tapi l'overhead)
            if (_pedMcduPopoutMask != 0 && only < 0)
                for (int side = 0; side < 2; side++)
                    if ((_pedMcduPopoutMask & (1 << side)) != 0 && McduPopoutClientRect(side) is Rectangle mr)
                    {
                        using var mrg = new Region(mr);
                        if (_ov != null && _ov.Visible && _ov.Shape != null) mrg.Exclude(_ov.Shape);
                        rg.Union(mrg);
                    }
            return rg;
        }

        /// <summary>
        /// Vidre de la MCDU de l'esquerra del pedestal en coordenades de client (el pedestal ocupa el mateix rectangle
        /// que el panell principal). null si el pedestal no és a la vista, s'està movent, o la pantalla no hi cap sencera.
        /// </summary>
        /// <param name="side">0 MCDU esquerra, 1 MCDU dreta</param>
        Rectangle? PedMcduClientRect(int side)
        {
            var p = _ped;
            // (no es mira p._anim: també corre en prémer una tecla, i el forat faria pampallugues; el desplaçament avisa amb OverlayMoved)
            if (_isOverlay || p == null || !p.Visible || p._closing || p._opening || !p.IsHandleCreated || p._s <= 0) return null;
            var gl = PedMcdu1Glass;
            if (side == 1) gl.Offset(PedMcdu2Dx * PedK, 0);
            float s = p._s, sh = p.CurShift;
            var rc = Rectangle.FromLTRB(
                (int)Math.Round(p._offX + (gl.Left - p.CurShiftX) * s), (int)Math.Round(-p._scrollY + (gl.Top - sh) * s),
                (int)Math.Round(p._offX + (gl.Right - p.CurShiftX) * s), (int)Math.Round(-p._scrollY + (gl.Bottom - sh) * s));
            return p.ClientRectangle.Contains(rc) ? rc : null;
        }

        /// <summary>Vidre d'una MCDU del pedestal (0 esquerra, 1 dreta) en coordenades de pantalla de Windows (null: no és a la vista).</summary>
        public Rectangle? PedMcduScreenRect(int side = 0) => PedMcduClientRect(side) is Rectangle rc ? _ped!.RectangleToScreen(rc) : null;

        /// <summary>
        /// (A320neo v2) On va la pop-out d'una MCDU (0 esquerra, 1 dreta), en coordenades de client d'aquest control: el vidre
        /// de la MCDU del pedestal si és a la vista; si no, l'esquerra va al vidre del mòdul MCDU del panell principal si és obert.
        /// </summary>
        Rectangle? McduPopoutClientRect(int side)
        {
            if (PedMcduClientRect(side) is Rectangle r) return r;
            if (side != 0 || _isOverlay || !McduModOpen) return null;
            var m = _mcduMod!;
            if (!m.IsHandleCreated || m.Width <= 0) return null;
            float s = m._s > 0 ? m._s : m.Width / McduUnitLW;
            var gl = PedMcdu1Glass;
            gl.Offset(McduModDx * PedK, 0);   // (al mòdul, la MCDU és desplaçada per quedar centrada: McduModFrame)
            var rc = Rectangle.FromLTRB(
                (int)Math.Round(m._offX + (gl.Left - m.CurShiftX) * s), (int)Math.Round(m._offY - m._scrollY + (gl.Top - m.CurShift) * s),
                (int)Math.Round(m._offX + (gl.Right - m.CurShiftX) * s), (int)Math.Round(m._offY - m._scrollY + (gl.Bottom - m.CurShift) * s));
            rc.Offset(m.Location);
            rc.Intersect(m.Bounds);
            return rc.Width > 0 && rc.Height > 0 ? rc : null;
        }
        /// <summary>Com McduPopoutClientRect, en coordenades de pantalla de Windows (null: aquesta MCDU no és a la vista).</summary>
        public Rectangle? McduPopoutScreenRect(int side) => McduPopoutClientRect(side) is Rectangle rc ? RectangleToScreen(rc) : null;

        double _glassAspect;
        /// <summary>
        /// (FF, Pere 2026-12-09) Proporció amplada / alçada de les finestres de les pantalles 0-3 (0 = el vidre sencer). Amb un
        /// valor, el forat de cada pantalla fa l'alçada del vidre i aquesta proporció, centrat: als costats queda el vidre negre.
        /// </summary>
        public double GlassAspect
        {
            get => _glassAspect;
            set { if (Math.Abs(_glassAspect - value) < 1e-6) return; _glassAspect = value; HolesChanged?.Invoke(); }
        }
        /// <summary>Rectangle de la proporció a dins de r (alçada sencera si hi cap; si no, amplada sencera), centrat.</summary>
        static Rectangle FitAspect(Rectangle r, double a)
        {
            if (a <= 0 || r.Height <= 0) return r;
            int w = (int)Math.Round(r.Height * a), h = r.Height;
            if (w > r.Width) { w = r.Width; h = (int)Math.Round(r.Width / a); }
            return new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }
        /// <summary>El forat d'una pantalla 0-3 (vegeu GlassAspect) en coordenades de pantalla de Windows.</summary>
        public Rectangle? GlassFitScreenRect(int index) => GlassScreenRect(index) is Rectangle r ? FitAspect(r, index < 4 ? GlassAspect : 0) : null;

        /// <summary>Vidre d'una pantalla (0 PFD, 1 ND, 2 ECAM superior, 3 ECAM inferior) en coordenades de pantalla de Windows.</summary>
        public Rectangle? GlassScreenRect(int index)
        {
            if (_isOverlay || index < 0 || index >= _screenGlass.Count || Width <= 0 || !IsHandleCreated) return null;
            float s = _s > 0 ? _s : Width / LW;
            var gl = _screenGlass[index];
            var rc = Rectangle.FromLTRB(
                (int)Math.Round(_offX + gl.Left * s), (int)Math.Round(_offY - _scrollY + (gl.Top - CurShift) * s),
                (int)Math.Round(_offX + gl.Right * s), (int)Math.Round(_offY - _scrollY + (gl.Bottom - CurShift) * s));
            return RectangleToScreen(rc);
        }

        /// <summary>Posició d'un selector (rotatiu o palanca) llegida del simulador.</summary>
        public void SetPosition(string id, int index)
        {
            if (!_isOverlay) _pedPos[id] = index;
            // volum d'un rotatiu de l'ACP: "<id>#VOL" (0 … 20)
            if (id.EndsWith("#VOL"))
            {
                if (_byId.TryGetValue(id[..^4], out var ve) && ve is OhAcpVol av && av.SetVol(index))
                { Redraw(TopDirty(av)); if (av.Animating) { _animating.Add(av.Host ?? av); StartAnim(); } }
                _ov?.SetPosition(id, index); _ped?.SetPosition(id, index);
                return;
            }
            // angle d'un rotatiu amb posicions entremig de l'escala: "<id>#ANG" (dècimes de grau)
            if (id.EndsWith("#ANG") && OvhdSim != 4) return;   // (en canviar a un altre avió)
            if (id.EndsWith("#ANG"))
            {
                if (_byId.TryGetValue(id[..^4], out var ae) && ae is OhKnob ak && ak.SetAngle(index / 10f))
                { Redraw(TopDirty(ak)); if (ak.Animating) { _animating.Add(ak.Host ?? ak); StartAnim(); } }
                _ov?.SetPosition(id, index); _ped?.SetPosition(id, index);
                return;
            }
            // polsador premut ara mateix al simulador: "<id>#HELD" (1 = premut)
            if (id.EndsWith("#HELD"))
            {
                if (_byId.TryGetValue(id[..^5], out var he))
                {
                    bool hv = index == 1, hch = false;
                    if (he is OhPushButton hp && hp.SimHeld != hv) { hp.SimHeld = hv; hch = true; }
                    else if (he is OhRoundButton hr && hr.SimHeld != hv) { hr.SimHeld = hv; hch = true; }
                    if (hch) { Redraw(TopDirty(he)); if (he.Animating) { _animating.Add(he.Host ?? he); StartAnim(); } }
                }
                _ov?.SetPosition(id, index); _ped?.SetPosition(id, index);
                return;
            }
            // tapa de costat d'una palanca (AGENT de CARGO SMOKE): "<id>_GUARD", 1 = oberta
            if (id.EndsWith("_GUARD") && _byId.TryGetValue(id[..^6], out var te) && te is OhToggle { SideGuard: not null } stg)
            {
                if (stg.SideGuard.Open != (index == 1)) { stg.SideGuard.Open = index == 1; Redraw(TopDirty(stg)); }
                _ov?.SetPosition(id, index); _ped?.SetPosition(id, index);
                return;
            }
            // FLAPS (FBW i ToLiss el llegeixen com un selector): la palanca té el seu propi camí (pedestal i mòdul FLAP)
            if (id == "PED_FLAPS") { SetFlaps(index); return; }
            // manovella del GRAVITY GEAR: (fora ? 1000 : 0) + voltes × 100
            if (id == "PED_GRAVITY_CRANK")
            {
                if (_byId.TryGetValue("PED_GRAVITY_GEAR", out var gge) && gge is OhGravityGear gg && gg.SetCrank(index >= 1000, (index % 1000) / 100f))
                { Redraw(TopDirty(gg)); if (gg.Animating) { _animating.Add(gg); StartAnim(); } }
                _ov?.SetPosition(id, index); _ped?.SetPosition(id, index);
                return;
            }
            // tapa d'una tecla (p.ex. NAV de l'RMP): 1 = oberta
            if (_byId.TryGetValue(id, out var ge) && ge is OhGuard gd)
            {
                if (gd.Open != (index == 1)) { gd.Open = index == 1; Redraw(TopDirty(gd)); if (gd.Animating) { _animating.Add(gd.Host ?? gd); StartAnim(); } }
                _ov?.SetPosition(id, index); _ped?.SetPosition(id, index);
                return;
            }
            if (_byId.TryGetValue(id, out var e))
            {
                bool ch = e is OhKnob kn ? kn.SetIndex(index) : e is OhParkBrake pk ? pk.SetIndex(index) : e is OhEngMaster em ? em.SetIndex(index) : e is IOhSetIndex si ? si.SetIndex(index) : e is OhToggle tg && tg.SetIndex(index);
                if (ch)
                {
                    Redraw(TopDirty(e));
                    if (e.Animating) { _animating.Add(e.Host ?? e); StartAnim(); }
                }
            }
            _ov?.SetPosition(id, index);
            _ped?.SetPosition(id, index);
        }

        /// <summary>Llum d'una tecla o polsador llegit del simulador.</summary>
        /// <summary>(diagnosi) Estat d'un element tal com es dibuixa: capa overhead si existeix ("ov:"), si no el panell ("main:").</summary>
        internal string DbgState(string id)
        {
            // (diagnosi) la capa amagada rep l'estat igual que quan s'obre; només amb el panell ja creat i visible
            // (abans d'hora, CreateOverlay petava i trencava l'activació de l'A320)
            if (_ov == null && !_isOverlay && IsHandleCreated && Visible) { try { CreateOverlay(); } catch { } }
            var src = _ov ?? this;
            string pre = _ov != null ? $"ov{(_ov.SimDriven ? "+sd" : "")}:" : "main:";
            if (!src._byId.TryGetValue(id, out var e)) return pre + "?";
            return pre + (e switch
            {
                OhPushButton pb => $"in={(pb.In ? 1 : 0)} held={(pb.SimHeld ? 1 : 0)} u={pb.UpperLevel:0.#} l={pb.LowerLevel:0.#}",
                OhRoundButton rb => $"held={(rb.SimHeld ? 1 : 0)}",
                OhToggle tg => $"idx={tg.Index}" + (tg.SideGuard != null ? $" open={(tg.SideGuard.Open ? 1 : 0)}" : ""),
                OhKnob kn => $"idx={kn.State}",
                OhFireButton fb => $"in={(fb.In ? 1 : 0)} lit={fb.Lit:0.#}",
                _ => e.GetType().Name,
            }) + (src._byId.TryGetValue(id + "_GUARD", out var g) && g is OhGuard og ? $" guard={(og.Open ? 1 : 0)}" : "");
        }

        /// <summary>(diagnosi) Dibuixa la capa overhead (animacions acabades) a un PNG.</summary>
        internal void DbgRender(string path, float s = 2f, bool test = false, bool main = false, bool ped = false)
        {
            var o = main ? this : ped ? _ped : _ov; if (o == null) return;
            int am = o._annMode; if (test) o._annMode = 0;
            foreach (var el in o._els) if (el is not OhNote) for (int i = 0; i < 200 && el.Animating; i++) el.Tick(0.05f);
            int w = (int)Math.Ceiling(LW * s), h = (int)Math.Ceiling(o.CurLH * s);
            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            o.DrawContent(bmp, s, new Rectangle(0, 0, w, h), CancellationToken.None, staticLayer: false);
            o._annMode = am;
            bmp.Save(path);
        }

        public void SetLight(string id, bool on)
        {
            if (!_isOverlay) _pedLight[id] = on;
            // rètol CALL / MECH / ATT d'una tecla de l'ACP: "<id>#CALL"
            if (id.EndsWith("#CALL"))
            {
                if (_byId.TryGetValue(id[..^5], out var ce) && ce is OhAcpKey ck && ck.CallLit != on) { ck.CallLit = on; Redraw(TopDirty(ck)); }
                _ov?.SetLight(id, on); _ped?.SetLight(id, on);
                return;
            }
            if (_byId.TryGetValue(id, out var e))
            {
                if (e is OhKey key) { if (key.On != on) { key.On = on; Redraw(TopDirty(key)); } }
                else if (e is OhAcpKey ak) { if (ak.Lit != on) { ak.Lit = on; Redraw(TopDirty(ak)); } }
                else if (e is OhAcpVol avl) { if (avl.LitSim != on) { avl.LitSim = on; Redraw(TopDirty(avl)); } }
                else if (e is OhAtcLamp al) { if (al.Lit != on) { al.Lit = on; Redraw(TopDirty(al)); } }
                else if (e is OhWxV2Key wk) { if (wk.Lit != on) { wk.Lit = on; Redraw(TopDirty(wk)); } }
                else if (e is OhSelInd si) { if (si.On != on) { si.On = on; Redraw(TopDirty(si)); } }
                else if (e is OhPushButton pb)
                {
                    float lv = on ? 1f : 0f;
                    if (pb.Momentary) { if (pb.UpperLevel != lv || pb.LowerLevel != lv) { pb.UpperLevel = lv; pb.LowerLevel = lv; Redraw(TopDirty(pb)); } }
                    else if (pb.LowerLevel != lv || pb.In != on)
                    {
                        pb.LowerLevel = lv; pb.In = on;
                        Redraw(TopDirty(pb));
                        if (pb.Animating) { _animating.Add(pb); StartAnim(); }
                    }
                }
            }
            _ov?.SetLight(id, on);
            _ped?.SetLight(id, on);
        }

        /// <summary>Pantalles del rellotge del panell principal ("" = apagada).</summary>
        /// <param name="utcBlink">parell de xifres de la pantalla UTC que fa pampallugues (mode SET del Fenix; -1 = cap)</param>
        /// <summary>Mostra un rètol temporal (OhNote) durant uns segons.</summary>
        public void ShowNote(string id, string text, float secs = 5f)
        {
            if (!_byId.TryGetValue(id, out var e) || e is not OhNote n) return;
            n.Text = text; n.Left = secs;
            Redraw(n.DirtyBounds);
            _animating.Add(n); StartAnim();
        }

        public void SetClock(string chr, string utc, string et, int utcBlink = -1)
        {
            foreach (var (id, t) in new[] { ("MIP_CLK_CHR_DISP", chr), ("MIP_CLK_UTC_DISP", utc), ("MIP_CLK_ET_DISP", et) })
            {
                if (!_byId.TryGetValue(id, out var e) || e is not OhClockDisplay d) continue;
                int blink = id == "MIP_CLK_UTC_DISP" ? utcBlink : -1;
                if (d.Text == t && d.BlinkPair == blink) continue;
                d.Text = t; d.BlinkPair = blink;
                Redraw(d.DirtyBounds);
                if (d.Animating) { _animating.Add(d); StartAnim(); }
            }
        }

        /// <summary>Indicador de pressió de frens llegit del simulador (milers de PSI: acumulador, fre esquerre, fre dret).</summary>
        public void SetBrakeGauge(float accu, float left, float right)
        {
            if (!_byId.TryGetValue("MIP_BRAKE_GAUGE", out var e) || e is not OhBrakeGauge bg) return;
            if (Math.Abs(bg.Accu - accu) < 0.01f && Math.Abs(bg.Left - left) < 0.01f && Math.Abs(bg.Right - right) < 0.01f) return;
            bg.Accu = accu; bg.Left = left; bg.Right = right;
            if (bg.Animating) { _animating.Add(bg); StartAnim(); }
        }

        /// <summary>Matrícula de l'avió (placa del panell principal), llegida del simulador.</summary>
        public void SetRegistration(string reg)
        {
            reg = (reg ?? "").Trim().ToUpperInvariant();
            foreach (var si in _silk)
                if (si is OhRegPlate rp && rp.Text != reg) { rp.Text = reg; _silkVer++; Redraw(rp.Bounds); }
        }

        /// <summary>SPEED BRAKE llegit del simulador: posició (0 RET … 1 FULL) i GND SPLRS armat (és al pedestal).</summary>
        public void SetSpeedBrake(float pos, bool armed)
        {
            if (_byId.TryGetValue("PED_SPEEDBRAKE", out var e) && e is OhSpeedBrake sb && sb.SetFromSim(pos, armed))
            {
                var h = sb.Host ?? sb;   // (panell principal: la palanca és dins el mòdul SPEED BRAKE)
                DropFast();
                if (h is not OhSpeedBrakeModule sm || sm.Shown) Redraw(h.DirtyBounds);
                if (sb.Animating) { _animating.Add(h); StartAnim(); }
            }
            if (!_isOverlay) _pedSpdBrk = (pos, armed);
            _ped?.SetSpeedBrake(pos, armed);
        }

        /// <summary>Trim de profunditat llegit del simulador (graus de l'indicador: + UP, − DN). És al pedestal.</summary>
        public void SetTrim(float deg)
        {
            if (!_isOverlay) _pedTrim = deg;
            _ped?.SetTrim(deg);
            if (!_byId.TryGetValue("PED_TRIM", out var e) || e is not OhTrimWheels tw) return;
            // arrossegant la roda, el temporitzador no salta fins que el dit para (els moviments del dit passen davant):
            // la lectura s'aplica i es pinta aquí mateix, com a molt cada 30 ms
            if (tw.Grabbing)
            {
                _trimShown = deg;
                bool ch = tw.SetFromSim(deg);
                double now = OhThrottle.Now;
                // (si el dit ja ha fet repintar fa poc, el nou valor sortirà al proper repintat del dit)
                if (ch && now - tw.LastPaint >= 0.05 && now - _trimPaintT >= 0.03) { _trimPaintT = now; RedrawFast(tw); Update(); }
                return;
            }
            // (Pere 2026-12-15) les lectures arriben a batzegades (cada fotograma del simulador, irregular): la roda va cap a l'última
            // de manera contínua (~60 imatges per segon, retard ~0,08 s), així es mou suau quan la mou l'AP. Salts grans: de cop.
            _trimPending = deg;
            if (float.IsNaN(_trimShown) || Math.Abs(deg - _trimShown) > 0.5f || OvhdSim != 1) _trimShown = deg;   // (només el FBW, de moment)
            if (_trimTimer == null)
            {
                _trimTimer = new System.Windows.Forms.Timer { Interval = 15 };
                _trimTimer.Tick += (s, a) =>
                {
                    if (_trimPending is not float v) { _trimTimer!.Stop(); return; }
                    double now = OhThrottle.Now, dt = Math.Clamp(now - _trimTickT, 0.005, 0.1); _trimTickT = now;
                    float d = v - _trimShown;
                    if (Math.Abs(d) < 0.0003f) { _trimShown = v; _trimPending = null; }
                    else _trimShown += d * (float)(1 - Math.Exp(-dt / 0.08));
                    // camí ràpid (com les palanques arrossegades): fons guardat un cop, a cada pas només el trim i el que té a sobre
                    if (_byId.TryGetValue("PED_TRIM", out var e2) && e2 is OhTrimWheels t2 && t2.SetFromSim(_trimShown)) RedrawFast(t2);
                };
            }
            if (!_trimTimer.Enabled) { _trimTickT = OhThrottle.Now; _trimTimer.Start(); }
        }
        float? _trimPending;
        float _trimShown = float.NaN;
        double _trimPaintT, _trimTickT;
        System.Windows.Forms.Timer? _trimTimer;

        /// <summary>Palanca FLAPS llegida del simulador (0 … 4 = 0, 1, 2, 3, FULL).</summary>
        public void SetFlaps(int index)
        {
            if (_byId.TryGetValue("PED_FLAPS", out var e) && e is OhFlapsLever fl && fl.SetFromSim(index))
            {
                var h = fl.Host ?? fl;   // (panell principal: la palanca és dins el mòdul FLAP)
                DropFast();
                if (h is not OhFlapsModule fm || fm.Shown) Redraw(h.DirtyBounds);
                if (fl.Animating) { _animating.Add(h); StartAnim(); }
            }
            _ped?.SetFlaps(index);
        }

        /// <summary>Palanca del tren llegida del simulador (true = avall).</summary>
        public void SetGearLever(bool down)
        {
            if (!_byId.TryGetValue("MIP_GEAR_LEVER", out var e) || e is not OhGearLever gl || !gl.SetFromSim(down)) return;
            if (gl.Animating) { _animating.Add(gl); StartAnim(); }
        }

        /// <summary>Pantalla d'una MCDU del pedestal (1 capità, 2 primer oficial) llegida del simulador (ToLiss).</summary>
        public void SetMcdu(int unit, McduScreen s)
        {
            if (unit is 1 or 2) _mcduCache[unit - 1] = s;
            if (_byId.TryGetValue("PED_MCDU" + unit + "_SCREEN", out var e) && e is OhMcduText t && !s.Equals(t.Screen))
            {
                t.Screen = s;
                Redraw(t.DirtyBounds);
            }
            _ped?.SetMcdu(unit, s);
            if (unit == 1) _mcduMod?.SetMcdu(unit, s);
        }

        /// <summary>
        /// (A320neo v2) Imatge de la pop-out d'una MCDU (1 capità, 2 primer oficial), o null per tornar al text. La mateixa
        /// imatge la fan servir el panell, el pedestal i el mòdul; la nova substitueix l'anterior, que s'allibera aquí.
        /// </summary>
        public void SetMcduImage(int unit, Bitmap? img)
        {
            if (unit is not (1 or 2)) { img?.Dispose(); return; }
            var old = _mcduImg[unit - 1];
            if (ReferenceEquals(old, img)) return;
            _mcduImg[unit - 1] = img;
            ApplyMcduImage(unit, img);
            _ped?.ApplyMcduImage(unit, img);
            if (unit == 1) _mcduMod?.ApplyMcduImage(unit, img);
            old?.Dispose();
        }
        readonly Bitmap?[] _mcduImg = new Bitmap?[2];
        void ApplyMcduImage(int unit, Bitmap? img)
        {
            if (!_byId.TryGetValue("PED_MCDU" + unit + "_SCREEN", out var e) || e is not OhMcduText t) return;
            t.Image = img;
            Redraw(t.DirtyBounds);
        }
        /// <summary>(A320neo v2) Alguna pantalla de MCDU de l'app és a la vista (pedestal o mòdul MCDU obert).</summary>
        public bool McduOnScreen => _ped is { Visible: true } || McduModOpen;

        /// <summary>
        /// MCDU que es veuen per una finestra pop-out (bit 0 esquerra, bit 1 dreta): forat a la pantalla d'aquesta MCDU del
        /// pedestal mentre el pedestal és a la vista. Només l'A320neo v2 (no publica el text de la MCDU); als altres avions
        /// la pantalla la dibuixa l'app. Per defecte, cap.
        /// </summary>
        public int PedMcduPopoutMask
        {
            get => _pedMcduPopoutMask;
            set { if (_pedMcduPopoutMask == value) return; _pedMcduPopoutMask = value; HolesChanged?.Invoke(); }
        }
        int _pedMcduPopoutMask;

        /// <summary>Pantalla del FCU llegida del simulador.</summary>
        public void SetFcu(FcuState s)
        {
            if (_byId.TryGetValue("MIP_FCU_DISP", out var e) && e is OhFcuDisplay d && d.State0 != s) { d.State0 = s; Redraw(d.DirtyBounds); }
            _ov?.SetFcu(s);
        }

        public void SetBaro(bool powered, int mode, double value, bool inHg)
        {
            if (_byId.TryGetValue("MIP_BARO_WIN", out var w) && w is OhBaroWindow bw && bw.Set(powered, mode, value, inHg)) Redraw(bw.DirtyBounds);
            if (_byId.TryGetValue("MIP_BARO", out var k) && k is OhBaroKnob bk && bk.Hpa == inHg)
            {
                bk.Hpa = !inHg;
                Redraw(TopDirty(bk));
                if (bk.Animating) { _animating.Add(bk); StartAnim(); }
            }
            _ov?.SetBaro(powered, mode, value, inHg);
        }

        /// <summary>
        /// Control del mode A320: mostra el panell principal (fix, 4K) i, per sobre, l'overhead com una capa que
        /// penja de dalt de la pantalla (botó OVHD). L'overhead és un control fill retallat amb la seva forma:
        /// on no hi és es veu (i funciona) el panell principal.
        /// </summary>
        public A320OverheadControl() : this(false) { }

        A320OverheadControl(bool overlay, bool pedestal = false, bool mcduModule = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, false); // ja tenim el nostre propi Bitmap
            BackColor = Color.Black;
            _isOverlay = overlay;
            _isPed = pedestal;
            _isMcduMod = mcduModule;
            _anim.Tick += (s, e) => AnimTick();
            Build();
            if (!overlay)
            {
                _page = 1; _pages[1].Visited = true;
                // (Pere 2026-12-23) en canviar les llicències, el menú de mòduls canvia (sense la llicència A320 no hi és)
                Action onLic = () => { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => { _modulesWereHidden = ModulesHidden; Invalidate(Rectangle.Inflate(Rectangle.Union(PbRect, EcpRect), 30, 30)); HolesChanged?.Invoke(); })); } catch { } };
                Licence.Changed += onLic;
                Disposed += (s, e) => Licence.Changed -= onLic;
            }
        }

        // ─────────────── Capa overhead per sobre del panell principal ───────────────
        readonly bool _isOverlay;           // true: aquesta instància és la capa overhead
        A320OverheadControl? _ov;           // (panell principal) la capa overhead
        bool _closing;                      // (capa) animació de tancament en curs
        bool _startAtCut;                   // (capa) el gest ha començat amb l'overhead al topall
        /// <summary>Línia de tall de l'overhead (entre ANTI ICE / CABIN PRESS i EXT LT / APU / INT LT): topall superior.</summary>
        const float OverheadCutY = 1079f;

        event Action? OverlayMoved;
        event Action? OverlayClosed;

        bool OverlayOpen => _ov != null && _ov.Visible && !_ov._closing;

        void CreateOverlay()
        {
            if (_ov != null || _isOverlay || IsDisposed) return;
            _ov = new A320OverheadControl(true) { Visible = false, Bounds = ClientRectangle, SimDriven = _simDriven };
            _ov.ElementChanged += (id, st) => ElementChanged?.Invoke(id, st);
            _ov.Command += (id, c) => Command?.Invoke(id, c);
            _ov.OverlayMoved += OnOverlayMoved;
            _ov.OverlayClosed += () => { InvalidateButtons(); OnOverlayMoved(); };
            Controls.Add(_ov);
            // llums, llegendes, posicions i pantalles de l'overhead que ja han arribat del simulador (p.ex. Fenix), també
            // quan la capa es torna a fer per canvi d'avió (RebuildOverlay)
            static bool OvId(string id) => !id.StartsWith("PED_") && !id.StartsWith("MIP_");
            foreach (var kv in _pedDisp) if (OvId(kv.Key)) _ov.SetDisplay(kv.Key, kv.Value);
            foreach (var kv in _pedLight) if (OvId(kv.Key)) _ov.SetLight(kv.Key, kv.Value);
            foreach (var kv in _pedPos) if (OvId(kv.Key)) _ov.SetPosition(kv.Key, kv.Value);
            foreach (var kv in _pedHidden) if (OvId(kv.Key)) _ov.SetKeyHidden(kv.Key, kv.Value);
            foreach (var kv in _pedLabel) if (OvId(kv.Key)) _ov.SetKeyLabel(kv.Key, kv.Value);
            foreach (var kv in _ovLeg) _ov.SetLegend(kv.Key, kv.Value.u, kv.Value.l);
            // es prepara el dibuix de l'overhead en segon pla, perquè obrir-lo sigui immediat
            BeginInvoke(new Action(() => { if (_ov != null && !_ov.IsDisposed) _ov.EnsureBitmap(); }));
        }

        void ToggleOverlay()
        {
            if (!Licence.UseA320) return;   // (llicència A320, DEMO o prova: Licence.cs)
            CreateOverlay();
            if (_ov == null) return;
            if (OverlayOpen) _ov.BeginClose();
            else { if (PedOpen) _ped!.BeginClose(); _ov.OpenAtCut(); }   // no poden estar oberts tots dos
            InvalidateButtons();
        }

        // ─────────────── Capa pedestal (puja des de baix, independent de l'overhead) ───────────────
        readonly bool _isPed;               // true: aquesta instància és la capa pedestal
        A320OverheadControl? _ped;          // (panell principal) la capa pedestal
        bool PedOpen => _ped != null && _ped.Visible && !_ped._closing;
        bool AnyOverlayOpen => OverlayOpen || PedOpen;
        /// <summary>Capa oberta que governen els botons + / − (el zoom és independent per a cada capa).</summary>
        A320OverheadControl? ZoomTarget => PedOpen ? _ped : _ov;

        // ─────────────── Mòdul MCDU del panell principal (botó MCDU) ───────────────
        readonly bool _isMcduMod;           // true: aquesta instància és el mòdul MCDU
        A320OverheadControl? _mcduMod;      // (panell principal) el mòdul MCDU
        bool _mcduZoom;                     // mida gran (la de la MCDU del pedestal tal com s'obre, 100%)
        bool McduModOpen => _mcduMod != null && _mcduMod.Visible;

        void CreateMcduMod()
        {
            if (_mcduMod != null || _isOverlay || IsDisposed) return;
            _mcduMod = new A320OverheadControl(true, false, true) { Visible = false, SimDriven = _simDriven };
            _mcduMod.ElementChanged += (id, st) => ElementChanged?.Invoke(id, st);
            // la tecla buida de la dreta de DATA és el ZOOM del mòdul (no va al simulador)
            _mcduMod.Command += (id, c) => { if (id == "PED_MCDU1_BLANK1") ToggleMcduZoom(); else Command?.Invoke(id, c); };
            Controls.Add(_mcduMod);
            if (_mcduCache[0] is McduScreen ms) _mcduMod.SetMcdu(1, ms);
            if (_mcduImg[0] != null) _mcduMod.ApplyMcduImage(1, _mcduImg[0]);
        }

        /// <summary>
        /// Lloc del mòdul (coordenades de client): tocant la part baixa del glareshield, tapant la matrícula. Mida petita: entre
        /// la vora esquerra de la planxa central i la del marc de les ECAM. ZOOM: la mida de la MCDU del pedestal al 100%, creixent només
        /// cap a la dreta i avall (la cantonada de dalt a l'esquerra queda fixa); si no hi cap per baix, la més gran que hi cap.
        /// </summary>
        Rectangle McduModRect()
        {
            const float k = 0.625f;
            float s = _s > 0 ? _s : Width / LW;
            // (Pere 2026-12-04) a dalt, tocant la part baixa del glareshield (vora de baix de la franja fosca, 332) i tapant
            // la matrícula; a l'esquerra, on comença la planxa central (880, la de la matrícula i l'ISIS); a la dreta, el
            // marc de les ECAM. Amb el ZOOM, la mateixa cantonada de dalt a l'esquerra.
            // (Pere 2026-12-04: 8 px de pantalla 4K més avall; 1 unitat de referència = 1,92 px a 4K)
            float x0 = 880f * k, x1 = 1254f * k, y0 = (332f + 8f / 1.92f) * k;
            float w = _mcduZoom ? McduUnitLW * PedA : x1 - x0;   // (mida a la que es veu al pedestal)
            float h = w * McduUnitLH / McduUnitLW;
            float left = _offX + x0 * s, top = _offY - _scrollY + (y0 - CurShift) * s;
            float pw = w * s, ph = h * s;
            if (_mcduZoom && top + ph > Height) { ph = Height - top; pw = ph * McduUnitLW / McduUnitLH; }
            return Rectangle.Round(new RectangleF(left, top, pw, ph));
        }

        void LayoutMcduMod()
        {
            if (_mcduMod == null) return;
            var r = McduModRect();
            if (_mcduMod.Bounds != r) _mcduMod.Bounds = r;
            if (_mcduMod.Visible && _mcduMod.EnsureBitmap()) _mcduMod.UpdateOverlayRegion();
            HolesChanged?.Invoke();
        }

        void ToggleMcduMod()
        {
            if (!Licence.UseA320 && !McduModOpen) return;   // (llicència A320, DEMO o prova: Licence.cs)
            CreateMcduMod();
            if (_mcduMod == null) return;
            if (McduModOpen) _mcduMod.Visible = false;
            else
            {
                _mcduMod.Visible = true;
                // per sota de l'overhead i del pedestal: quan s'obren, el tapen
                _mcduMod.SendToBack();
                LayoutMcduMod();
                _mcduMod.Invalidate();
            }
            HolesChanged?.Invoke();
            InvalidateButtons();
        }

        void ToggleMcduZoom()
        {
            _mcduZoom = !_mcduZoom;
            // (la tecla acaba d'animar-se: es redibuixa tot a la mida nova)
            BeginInvoke(new Action(LayoutMcduMod));
        }

        void CreatePed()
        {
            if (_ped != null || _isOverlay || IsDisposed) return;
            _ped = new A320OverheadControl(true, true) { Visible = false, Bounds = ClientRectangle, SimDriven = _simDriven };
            _ped.ElementChanged += (id, st) => ElementChanged?.Invoke(id, st);
            _ped.Command += (id, c) => Command?.Invoke(id, c);
            _ped.OverlayMoved += () => HolesChanged?.Invoke();
            _ped.OverlayClosed += () => { InvalidateButtons(); HolesChanged?.Invoke(); };
            Controls.Add(_ped);
            // pantalles de les MCDU que ja han arribat del simulador abans de crear el pedestal
            for (int u = 0; u < 2; u++) if (_mcduCache[u] is McduScreen ms) _ped.SetMcdu(u + 1, ms);
            for (int u = 0; u < 2; u++) if (_mcduImg[u] != null) _ped.ApplyMcduImage(u + 1, _mcduImg[u]);
            _ped.SetAtcToliss(_pedAtcTl);   // (XPDR / TCAS del ToLiss, abans de posar-hi els valors guardats)
            _ped.SetWxV2(_pedWxV2);         // (WXR de l'A320neo v2)
            // pantalles, llums i posicions que han arribat del simulador abans de crear el pedestal (p.ex. l'RMP)
            foreach (var kv in _pedDisp) _ped.SetDisplay(kv.Key, kv.Value);
            foreach (var kv in _pedLight) _ped.SetLight(kv.Key, kv.Value);
            foreach (var kv in _pedPos) _ped.SetPosition(kv.Key, kv.Value);
            foreach (var kv in _pedHidden) _ped.SetKeyHidden(kv.Key, kv.Value);
            foreach (var kv in _pedLabel) _ped.SetKeyLabel(kv.Key, kv.Value);
            foreach (var kv in _pedLeg) _ped.SetLegend(kv.Key, kv.Value.u, kv.Value.l);
            // (Pere 2026-12-11) palanques que ja havien arribat: sense això, en obrir el pedestal per primer cop es veien a zero
            if (_pedSpdBrk is var (sbp, sba)) _ped.SetSpeedBrake(sbp, sba);
            if (_pedThr is var (thl, thr)) _ped.SetThrottle(thl, thr);
            if (_pedTrim is float ptr) _ped.SetTrim(ptr);
            BeginInvoke(new Action(() => { if (_ped != null && !_ped.IsDisposed) _ped.EnsureBitmap(); }));
        }
        readonly McduScreen?[] _mcduCache = new McduScreen?[2];
        (float pos, bool armed)? _pedSpdBrk;
        (float l, float r)? _pedThr;
        float? _pedTrim;
        readonly Dictionary<string, string> _pedDisp = new();
        readonly Dictionary<string, bool> _pedLight = new();
        readonly Dictionary<string, int> _pedPos = new();
        readonly Dictionary<string, bool> _pedHidden = new();
        readonly Dictionary<string, string> _pedLabel = new();
        readonly Dictionary<string, (float? u, float? l)> _pedLeg = new();
        readonly Dictionary<string, (float? u, float? l)> _ovLeg = new();   // llegendes de l'overhead (capa _ov)

        void TogglePed()
        {
            if (!Licence.UseA320) return;   // (llicència A320, DEMO o prova: Licence.cs)
            CreatePed();
            if (_ped == null) return;
            if (PedOpen) _ped.BeginClose();
            else { if (OverlayOpen) _ov!.BeginClose(); _ped.OpenAtCut(); }
            InvalidateButtons();
        }

        /// <summary>(panell principal) Obre el pedestal amb l'animació de pujada (lliscament des de baix).</summary>
        void OpenPedAnimated()
        {
            CreatePed();
            if (_ped == null || PedOpen) return;
            if (OverlayOpen) _ov!.BeginClose();
            _ped.OpenAnimated();
            InvalidateButtons();
        }

        void InvalidateButtons() { foreach (var gr in BtnGroups) Invalidate(Rectangle.Inflate(gr, 16, 16)); Invalidate(Rectangle.Inflate(AreasRect, 6, 6)); }

        /// <summary>(capa) S'obre amb la línia de tall a la vora de dalt de la pantalla.</summary>
        void OpenAtCut()
        {
            _closing = false;
            if (!EnsureBitmap()) return;
            _scrollY = _isPed ? 0 : MaxScroll;   // pedestal: la vora de dalt (MCDU) a dalt de la pantalla
            UpdateOverlayRegion();
            Visible = true;
            BringToFront();
            Invalidate();
            OverlayMoved?.Invoke();
        }

        bool _opening;                      // (capa) animació d'obertura en curs (baixa des de dalt)
        bool _edgeStart;                    // (panell principal) el gest ha començat a la vora de dalt
        int EdgePx => Math.Max(6, Height / 60);   // franja sensible a dalt de la pantalla (36 px a 4K)

        /// <summary>(capa) Baixa des de dalt de la pantalla, animada, fins a la línia de tall.</summary>
        void OpenAnimated()
        {
            if (!EnsureBitmap()) return;
            _closing = false;
            _opening = true;
            _flingV = 0; _hasPendingScroll = false; _down = false; _dragging = false;
            // overhead: tot per sobre de la pantalla; pedestal: tot per sota
            _scrollY = _isPed ? -Height : (int)Math.Ceiling(LH * _s);
            UpdateOverlayRegion();
            Visible = true;
            BringToFront();
            Invalidate();
            StartAnim();
        }

        /// <summary>(panell principal) Obre l'overhead amb l'animació de baixada (lliscament des de dalt).</summary>
        void OpenOverlayAnimated()
        {
            CreateOverlay();
            if (_ov == null || OverlayOpen) return;
            _ov.OpenAnimated();
            InvalidateButtons();
        }

        /// <summary>(capa) Marxa cap amunt animada i s'amaga.</summary>
        void BeginClose()
        {
            if (_closing) return;
            _closing = true;
            _flingV = 0; _hasPendingScroll = false; _down = false; _dragging = false;
            StartAnim();
        }

        void FinishClose()
        {
            _closing = false;
            Visible = false;
            OverlayClosed?.Invoke();
        }

        /// <summary>(capa) Contorn de l'overhead en coordenades de pantalla.</summary>
        PointF[]? ScreenFrame()
        {
            if (_bmp == null) return null;
            return ToScreen(CurFrame);
        }
        PointF[] ToScreen(PointF[] fr)
        {
            return fr.Select(p => new PointF(_offX + (p.X - CurShiftX) * _s, -_scrollY + (p.Y - CurShift) * _s)).ToArray();
        }

        int OverlayBottom => (int)Math.Ceiling(-_scrollY + LH * _s);

        /// <summary>(capa) Retalla la finestra a la forma de l'overhead (fora d'ella es veu el panell principal).</summary>
        /// <summary>Torna a calcular la forma de la capa (p.ex. quan el bolet de la GRAVITY GEAR es tomba o torna).</summary>
        internal void RefreshOverlayRegion() { if (_isOverlay && Visible && IsHandleCreated) UpdateOverlayRegion(); }
        void UpdateOverlayRegion()
        {
            var frame = ScreenFrame();
            if (frame == null) return;
            using var path = new GraphicsPath();
            path.AddPolygon(frame);
            var rg = new Region(path);
            // pedestal: el pom de la GRAVITY GEAR sobresurt per sota del marc
            if (_isPed)
            {
                // (manovella) només la silueta del bolet quan és guardat; amb la manovella fora, res per sota del marc
                var over = _byId.TryGetValue("PED_GRAVITY_GEAR", out var gge) && gge is OhGravityGear gg && gg.CrankMode
                    ? gg.Overhang() : new[] { PedGearKnob };
                foreach (var poly in over)
                {
                    using var kp = new GraphicsPath();
                    kp.AddPolygon(ToScreen(poly));
                    rg.Union(kp);
                }
                // els racons on s'estreny també són del pedestal (s'hi pinta la paret: no s'hi veu el que hi ha a sota)
                if (_page == 2)
                    foreach (var w in PedWells)
                    {
                        using var wp = new GraphicsPath();
                        wp.AddPolygon(ToScreen(new[] { new PointF(w.Left, w.Top), new PointF(w.Right, w.Top), new PointF(w.Right, w.Bottom), new PointF(w.Left, w.Bottom) }));
                        rg.Union(wp);
                    }
            }
            rg.Intersect(ClientRectangle);
            if (Parent is A320OverheadControl main && !_isMcduMod)
            {
                // (el pedestal tapa els botons de mòduls de l'esquerra: només en deixa a la vista els de capes)
                foreach (var gr in main.BtnGroups)
                    if ((!_isPed || gr == main.LayersGroupRect) && !(gr == main.ModulesGroupRect && main.ModulesHidden))   // (amagats: sense forat)
                        rg.Exclude(Rectangle.Inflate(gr, 12, 12));
            }
            // (Pere 2026-12-17) Control.Region fa repintar tot el que queda a la vista del panell de sota a cada pas mentre
            // s'arrossega (MSFS perdia 6-8 fps): un cop posada, la forma es canvia directament i només es repinta el que canvia
            if (_shape != null && Region != null && IsHandleCreated && Parent != null)
            {
                IntPtr h;
                using (var gr = Graphics.FromHwnd(Handle)) h = rg.GetHrgn(gr);
                if (SetWindowRgn(Handle, h, false) != 0)
                {
                    using (var diff = rg.Clone())
                    {
                        diff.Xor(_shape);
                        Invalidate(diff);                    // (el que ara és de la capa)
                        diff.Translate(Left, Top);
                        // (el que ara es veu del panell de sota, i dels mòduls que hi ha a sobre, com la MCDU: Pere 2026-12-22,
                        //  amb false la MCDU del panell principal quedava amb ratlles de l'overhead en arrossegar-lo per sobre)
                        Parent.Invalidate(diff, true);
                    }
                    _shape.Dispose();
                    _shape = rg;
                    OverlayMoved?.Invoke();
                    return;
                }
                DeleteObject(h);
            }
            var old = Region;
            Region = rg;
            old?.Dispose();
            _shape?.Dispose();
            _shape = rg.Clone();
            OverlayMoved?.Invoke();
        }

        /// <summary>Forma real de la capa (la de Control.Region pot ser antiga: es canvia amb SetWindowRgn).</summary>
        Region? _shape;
        Region? Shape => _shape ?? Region;
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        // Ombra de l'overhead: franges estretes sota les 3 vores de baix (diagonal dreta, base, diagonal esquerra).
        // Només es dibuixen i es repinten aquestes franges (abans es repintava tota l'amplada i era molt lent).
        static readonly byte[] ShadowAlpha = { 70, 46, 28, 14 };
        const int ShadowBand = 7;
        int ShadowDepth => ShadowAlpha.Length * ShadowBand;
        PointF[][]? _shadowEdges;   // (panell principal) vores de l'última ombra dibuixada

        /// <summary>(capa) Les 3 vores de baix de l'overhead en coordenades de pantalla.</summary>
        PointF[][]? BottomEdges()
        {
            var f = ScreenFrame();
            if (f == null || _isPed) return null;
            // FramePoly: 0..1 dalt, 2 dreta-diagonal, 3-4 base, 5 esquerra-diagonal
            return new[] { new[] { f[2], f[3] }, new[] { f[3], f[4] }, new[] { f[4], f[5] } };
        }

        static Region ShadowRegion(PointF[][] edges, int depth)
        {
            using var path = new GraphicsPath();
            foreach (var e in edges)
                path.AddPolygon(new[] { new PointF(e[0].X, e[0].Y - 2), new PointF(e[1].X, e[1].Y - 2), new PointF(e[1].X, e[1].Y + depth + 2), new PointF(e[0].X, e[0].Y + depth + 2) });
            return new Region(path);
        }

        /// <summary>(panell principal) La capa s'ha mogut: es repinten només les franges de l'ombra (vella i nova).</summary>
        /// <summary>
        /// (Pere 2026-12-07) botons de mòduls (PARK BRK, COM1 … ECAM CP) amagats: l'overhead és obert i desplegat més enllà del
        /// primer tram (la línia de tall, on només es veuen EXT LT, APU, INT LT, WIPER…)
        /// </summary>
        bool ModulesHidden => !Licence.UseA320   // (sense la llicència A320 el menú no surt: Licence.cs)
            || _ov != null && _ov.Visible && !_ov._closing && _ov._scrollY < _ov.MaxScroll - 2;
        bool _modulesWereHidden;
        void OnOverlayMoved()
        {
            if (_ov == null) return;
            if (ModulesHidden != _modulesWereHidden) { _modulesWereHidden = ModulesHidden; InvalidateButtons(); }
            HolesChanged?.Invoke();
            var nw = _ov.Visible ? _ov.BottomEdges() : null;
            if (_shadowEdges != null) using (var r = ShadowRegion(_shadowEdges, ShadowDepth)) Invalidate(r);
            if (nw != null) using (var r = ShadowRegion(nw, ShadowDepth)) Invalidate(r);
            _shadowEdges = nw;
        }

        /// <summary>(panell principal) Ombra de l'overhead sobre el panell, sota les seves vores (sense suavitzat: ràpid).</summary>
        void DrawOverlayShadow(Graphics g, Rectangle r, Point origin)
        {
            if (_ov == null || !_ov.Visible) return;
            var edges = _ov.BottomEdges();
            if (edges == null) return;
            var st = g.Save();
            g.TranslateTransform(-origin.X, -origin.Y);
            g.SetClip(r);
            g.SmoothingMode = SmoothingMode.None;
            for (int i = 0; i < ShadowAlpha.Length; i++)
            {
                using var b = new SolidBrush(Color.FromArgb(ShadowAlpha[i], 0, 0, 0));
                float y0 = i * ShadowBand, y1 = (i + 1) * ShadowBand;
                foreach (var e in edges)
                {
                    var q = new[] { new PointF(e[0].X, e[0].Y + y0), new PointF(e[1].X, e[1].Y + y0), new PointF(e[1].X, e[1].Y + y1), new PointF(e[0].X, e[0].Y + y1) };
                    float minY = Math.Min(q[0].Y, q[1].Y), maxY = Math.Max(q[2].Y, q[3].Y);
                    if (maxY < r.Top || minY > r.Bottom) continue;
                    g.FillPolygon(b, q);
                }
            }
            g.Restore(st);
        }

        // ───────────────────────────────── API pública ─────────────────────────────────

        /// <summary>Intensitat (0..1) de les llegendes d'un polsador. null = no tocar.</summary>
        public void SetLegend(string id, float? upper, float? lower)
        {
            // (pedestal: es guarda i es passa al pedestal, que potser encara no s'ha creat)
            if (id.StartsWith("PED_"))
            {
                if (!_isOverlay) { var o = _pedLeg.GetValueOrDefault(id); _pedLeg[id] = (upper ?? o.u, lower ?? o.l); }
                _ped?.SetLegend(id, upper, lower);
            }
            // (overhead: es guarda i es passa a la capa overhead, que potser encara no s'ha creat o es torna a fer)
            else if (!id.StartsWith("MIP_") && !_isOverlay)
            {
                var o = _ovLeg.GetValueOrDefault(id); _ovLeg[id] = (upper ?? o.u, lower ?? o.l);
                _ov?.SetLegend(id, upper, lower);
            }
            if (!_byId.TryGetValue(id, out var el)) return;
            // només es redibuixa si ha canviat alguna cosa (el simulador ho envia a cada lectura)
            bool changed = false;
            void Put(ref float f, float? v) { if (v is float x && (x = Math.Clamp(x, 0f, 1f)) != f) { f = x; changed = true; } }
            if (el is OhPushButton pb)
            {
                float u = pb.UpperLevel, l = pb.LowerLevel; Put(ref u, upper); Put(ref l, lower);
                if (changed) { pb.UpperLevel = u; pb.LowerLevel = l; }
            }
            else if (el is OhFireButton fb && upper.HasValue) { float f = fb.Lit; Put(ref f, upper); if (changed) fb.Lit = f; }
            else if (el is OhRedArrow ra && upper.HasValue) { float f = ra.Level; Put(ref f, upper); if (changed) ra.Level = f; }
            else if (el is OhLitText lt && upper.HasValue) { float f = lt.Level; Put(ref f, upper); if (changed) lt.Level = f; }
            else if (el is OhAnnunciator an)
            {
                float u = an.UpperLevel, l = an.LowerLevel; Put(ref u, upper); Put(ref l, lower);
                if (changed) { an.UpperLevel = u; an.LowerLevel = l; }
            }
            else if (el is OhGearInd gi)
            {
                float u = gi.Unlk, d = gi.Down; Put(ref u, upper); Put(ref d, lower);
                if (changed) { gi.Unlk = u; gi.Down = d; }
            }
            else changed = true;
            if (changed) Redraw(TopDirty(el));
        }

        /// <summary>Amaga o mostra una tecla (p.ex. LOAD de l'RMP segons l'avió).</summary>
        /// <summary>Canvia el rètol d'una tecla (p.ex. les de l'RMP, que diuen coses diferents segons l'avió).</summary>
        public void SetKeyLabel(string id, string label)
        {
            if (!_isOverlay) _pedLabel[id] = label;
            if (_byId.TryGetValue(id, out var el) && el is OhKey k && k.Label != label) { k.Label = label; Redraw(TopDirty(k)); }
            _ov?.SetKeyLabel(id, label);
            _ped?.SetKeyLabel(id, label);
        }

        // XPDR / TCAS: el d'ara (FBW, Fenix) i el del ToLiss (A320AtcToliss.cs), amb els mateixos Id; només un és al panell
        readonly List<OhElement> _atcFxEls = new(), _atcTlEls = new();
        readonly List<OhSilk> _atcFxSilk = new(), _atcTlSilk = new();
        PageData? _atcPage;
        bool _atcTl, _pedAtcTl;

        /// <summary>Radar amb el FlightFactor: TILT amb el gir del FF i MULTISCAN, GCS i PWS quiets al mig (allà no fan res).</summary>
        public void SetWxFf(bool on)
        {
            OhWxToggle.Ff = on;   // (es crida cada segon: les peces que no són on toca, també les d'un panell acabat de crear, hi van)
            foreach (var e in _wxFxEls) if (e.Animating && e.Owner != null && !_animating.Contains(e)) { _animating.Add(e); StartAnim(); }
            _ov?.SetWxFf(on); _ped?.SetWxFf(on);
        }

        /// <summary>Posa el panell XPDR / TCAS del ToLiss (true) o el d'ara (false), al pedestal i al panell principal.</summary>
        public void SetAtcToliss(bool on)
        {
            if (!_isOverlay) _pedAtcTl = on;
            if (_atcPage != null && _atcTl != on && _atcTlEls.Count > 0)
            {
                var (outE, inE) = on ? (_atcFxEls, _atcTlEls) : (_atcTlEls, _atcFxEls);
                var (outS, inS) = on ? (_atcFxSilk, _atcTlSilk) : (_atcTlSilk, _atcFxSilk);
                foreach (var e in outE) { _atcPage.Els.Remove(e); _animating.Remove(e); }
                foreach (var s in outS) _atcPage.Silk.Remove(s);
                foreach (var e in inE) { e.Owner = this; _byId[e.Id] = e; _atcPage.Els.Add(e); }
                _atcPage.Silk.AddRange(inS);
                _silkVer++;
                _atcTl = on;
                if (ReferenceEquals(_pages[_page], _atcPage))
                {
                    AutoZones();
                    const float k = 0.625f;
                    Redraw(RectangleF.FromLTRB(1390 * k, 1676 * k, 1935 * k, 1936 * k));
                }
            }
            _ov?.SetAtcToliss(on); _ped?.SetAtcToliss(on);
            // (el panell nou no té els valors que ja havien arribat del simulador: es tornen a posar)
            if (!_isOverlay && _ped != null)
            {
                bool Atc(string id) => id.StartsWith("PED_ATC_") || id.StartsWith("PED_TCAS_");
                foreach (var kv in _pedPos) if (Atc(kv.Key)) _ped.SetPosition(kv.Key, kv.Value);
                foreach (var kv in _pedDisp) if (Atc(kv.Key)) _ped.SetDisplay(kv.Key, kv.Value);
                foreach (var kv in _pedLight) if (Atc(kv.Key)) _ped.SetLight(kv.Key, kv.Value);
            }
        }

        // WXR: el de l'app (FBW, Fenix, ToLiss, FF) i el de l'A320neo v2 (A320WxV2.cs, ids PED_WX2_*); només un és al panell
        readonly List<OhElement> _wxFxEls = new(), _wxV2Els = new();
        readonly List<OhSilk> _wxFxSilk = new(), _wxV2Silk = new();
        PageData? _wxPage;
        bool _wxV2, _pedWxV2, _wxApplied;

        /// <summary>Posa el panell WXR de l'A320neo v2 (true) o el de l'app (false), al pedestal i al panell principal.</summary>
        public void SetWxV2(bool on)
        {
            if (!_isOverlay) { if (_wxApplied && _pedWxV2 == on) return; _wxApplied = true; _pedWxV2 = on; }   // (es crida cada segon)
            if (_wxPage != null && _wxV2 != on && _wxV2Els.Count > 0)
            {
                var (outE, inE) = on ? (_wxFxEls, _wxV2Els) : (_wxV2Els, _wxFxEls);
                var (outS, inS) = on ? (_wxFxSilk, _wxV2Silk) : (_wxV2Silk, _wxFxSilk);
                foreach (var e in outE) { _wxPage.Els.Remove(e); _animating.Remove(e); }
                foreach (var s in outS) _wxPage.Silk.Remove(s);
                foreach (var e in inE) { e.Owner = this; _byId[e.Id] = e; _wxPage.Els.Add(e); }
                _wxPage.Silk.AddRange(inS);
                _silkVer++;
                _wxV2 = on;
                if (ReferenceEquals(_pages[_page], _wxPage))
                {
                    AutoZones();
                    const float k = 0.625f;
                    Redraw(RectangleF.FromLTRB(56 * k, 1676 * k, 601 * k, 1936 * k));
                }
            }
            _ov?.SetWxV2(on); _ped?.SetWxV2(on);
            // (el panell nou no té els valors que ja havien arribat del simulador: es tornen a posar)
            if (!_isOverlay && _ped != null)
            {
                foreach (var kv in _pedPos) if (kv.Key.StartsWith("PED_WX")) _ped.SetPosition(kv.Key, kv.Value);
                foreach (var kv in _pedLight) if (kv.Key.StartsWith("PED_WX")) _ped.SetLight(kv.Key, kv.Value);
            }
        }

        /// <summary>Recorregut dels rotatius de volum de l'ACP (graus): el ToLiss el té diferent del FBW i del Fenix.</summary>
        public void SetAcpKnobRange(float min, float max)
        {
            if (!_isOverlay) { panelAIR1000.OhAcpVol.AngMin = min; panelAIR1000.OhAcpVol.AngMax = max; }
            foreach (var el in _els) if (el is OhAcpVol av) { av.SnapAngle(); Redraw(av.DirtyBounds); }
            _ov?.SetAcpKnobRange(min, max); _ped?.SetAcpKnobRange(min, max);
        }

        public void SetKeyHidden(string id, bool hidden)
        {
            if (!_isOverlay) _pedHidden[id] = hidden;
            if (_byId.TryGetValue(id, out var el) && el is OhKey k && k.Hidden != hidden) { k.Hidden = hidden; Redraw(TopDirty(k)); }
            else if (el is OhGuard gd && gd.Hidden != hidden) { gd.Hidden = hidden; Redraw(TopDirty(gd)); }
            _ov?.SetKeyHidden(id, hidden);
            _ped?.SetKeyHidden(id, hidden);
        }

        public void SetDisplay(string id, string text)
        {
            if (id == "MIP_DDRMI") { SetDdrmi(text); return; }   // (FF) DDRMI: només el panell principal
            if (_byId.TryGetValue(id, out var el) && el is OhSeg7 s && s.Text != text) { s.Text = text; Redraw(TopDirty(el)); }   // (TopDirty: també dins un mòdul, com l'RMP del panell principal)
            else if (_byId.TryGetValue(id, out var el2) && el2 is OhAtcDisplay ad && ad.Text != text) { ad.Text = text; Redraw(TopDirty(ad)); }
            else if (_byId.TryGetValue(id, out var el3) && el3 is OhLcdDisplay ld && ld.Text != text) { ld.Text = text; Redraw(TopDirty(ld)); }
            // (també a l'overhead i al pedestal, p.ex. les pantalles de l'RMP; si el pedestal encara no existeix, es guarda)
            if (!_isOverlay) _pedDisp[id] = text;
            _ov?.SetDisplay(id, text);
            _ped?.SetDisplay(id, text);
        }

        public int GetState(string id) => _byId.TryGetValue(id, out var el) ? el.State : -1;

        // ─────────────────────────── usat pels elements ───────────────────────────

        internal float Level(float level, bool test)
        {
            // (FBW, 2026-12-14) la prova i el DIM ja venen de l'avió, llegenda per llegenda i segons el corrent (regla d'or)
            if (SimDriven && OvhdSim == 1) return test ? 1f : level;
            if (_annMode == 0 || test) return 1f;
            return _annMode == 2 ? level * 0.55f : level;
        }

        OhElement? _pressEl;   // element amb el dit a sobre (per a accions mantingudes)

        void EndPress()
        {
            var el = _pressEl;
            _pressEl = null;
            el?.PressEnd();
            if (el != null) TouchKnobZones(el);
        }

        // ── Zones de toc d'un rotatiu, visibles mentre s'hi treballa ──
        // En tocar un rotatiu (OhKnob, OhBaroKnob) se'n mostren totes les zones de toc: fins a 2 s després de l'últim toc
        // i després s'esvaeixen en 1 s. Perímetre blanc de 4 px amb cantonades arrodonides i farciment blanc molt poc opac;
        // cada perímetre queda 2 px dins la seva zona, de manera que entre dues zones veïnes hi ha sempre 4 px de separació.
        // (les zones de toc no canvien: només es dibuixen)
        readonly Dictionary<OhElement, double> _knobZones = new();
        const double KnobZonesHold = 2.0;
        /// <summary>
        /// (Pere 2026-12-03) Zones esquerra / dreta dels rotatius: cada meitat tan ampla com alta (quadrada), sempre que no
        /// toqui cap altra zona clicable de la mateixa pàgina; si en toca, s'escurça fins a 1 unitat abans (mai menys que el
        /// rotatiu). Entre dos rotatius automàtics, cadascun fins a la meitat de la distància.
        /// </summary>
        void AutoZones()
        {
            var autos = _els.OfType<IOhAutoZones>().Where(a => a.AutoEnabled).ToList();
            foreach (var a in autos)
            {
                var c = a.ZCenter; float h2 = a.ZHeight / 2, lim = a.ZHeight;
                // mai fora de la planxa on és el rotatiu (la més petita que el conté)
                RectangleF? plate = null;
                foreach (var s in _silk)
                    if (s is OhPanel pn && pn.Bounds.Contains(c) && (plate == null || pn.Bounds.Width * pn.Bounds.Height < plate.Value.Width * plate.Value.Height)) plate = pn.Bounds;
                if (plate is RectangleF pl) lim = Math.Min(lim, Math.Min(c.X - pl.Left, pl.Right - c.X) - 1);
                bool Band(RectangleF r) => Math.Min(r.Bottom, c.Y + h2) - Math.Max(r.Top, c.Y - h2) > 0.5f;
                foreach (var o in _els)
                {
                    if (ReferenceEquals(o, a) || o is IOhModule || o is OhModuleCloser) continue;
                    if (o is IOhAutoZones b && b.AutoEnabled)
                    {
                        var bc = b.ZCenter; float bh = b.ZHeight / 2;
                        if (Math.Min(bc.Y + bh, c.Y + h2) - Math.Max(bc.Y - bh, c.Y - h2) <= 0.5f) continue;
                        float d = Math.Abs(bc.X - c.X);
                        if (d > 0.01f) lim = Math.Min(lim, d / 2 - 1);
                        continue;
                    }
                    foreach (var r in o.HitAreas)
                    {
                        if (!Band(r) || r.Contains(c)) continue;
                        if (r.Left >= c.X) lim = Math.Min(lim, r.Left - c.X - 1);
                        else if (r.Right <= c.X) lim = Math.Min(lim, c.X - r.Right - 1);
                    }
                }
                a.AutoHalfW = Math.Max(lim, a.ZMinHalf);
            }
        }

        static bool IsRotary(OhElement el) => el is OhKnob || el is OhBaroKnob || el is OhWxKnob || el is OhAcpVol || el is OhParkBrake || el is OhAtcKnob || el is OhRudTrimKnob || (el is OhGravityGear gg && gg.CrankMode && gg.Deployed);

        /// <summary>Opció de l'usuari (menú AUX, OPTIONS): mostrar les zones d'un rotatiu en tocar-lo.</summary>
        public static bool ShowKnobZones = true;

        void TouchKnobZones(OhElement el)
        {
            if (!ShowKnobZones || !IsRotary(el)) return;
            _knobZones[el] = _clock.Elapsed.TotalSeconds;
            Invalidate(KnobZonesScreenRect(el));
            StartAnim();
        }

        RectangleF ZoneToScreen(RectangleF r) =>
            new(_offX + (r.X - CurShiftX) * _s, _offY - _scrollY + (r.Y - CurShift) * _s, r.Width * _s, r.Height * _s);

        Rectangle KnobZonesScreenRect(OhElement el)
        {
            var u = RectangleF.Empty;
            foreach (var r in el.HitAreas) { var sr = ZoneToScreen(r); u = u.IsEmpty ? sr : RectangleF.Union(u, sr); }
            return Rectangle.Inflate(Rectangle.Round(u), 4, 4);
        }

        /// <summary>(tic d'animació) Repinta les zones que s'esvaeixen i treu les que ja han acabat. true si n'hi ha d'actives.</summary>
        bool TickKnobZones()
        {
            if (_knobZones.Count == 0) return false;
            double now = _clock.Elapsed.TotalSeconds;
            foreach (var kv in _knobZones.ToArray())
            {
                double age = now - kv.Value;
                if (kv.Key == _pressEl) continue;   // mentre es manté el dit, queden fixes
                if (age >= KnobZonesHold) { _knobZones.Remove(kv.Key); Invalidate(KnobZonesScreenRect(kv.Key)); }
            }
            return _knobZones.Count > 0;
        }

        /// <summary>
        /// Una zona de toc (coordenades de pantalla): perímetre blanc de 4 px amb cantonades arrodonides, 2 px per dins de
        /// la zona (entre dues zones veïnes queden sempre 4 px), farciment blanc suau i, si incrementa / decrementa, un + / −
        /// petit a la cantonada de baix de fora.
        /// </summary>
        static void DrawZone(Graphics g, Rectangle clip, RectangleF zone, int sign)
        {
            const float Stroke = 4f, Inset = 2f + Stroke / 2f;
            var sr = RectangleF.Inflate(zone, -Inset, -Inset);
            if (sr.Width <= 2 || sr.Height <= 2 || !Rectangle.Round(RectangleF.Inflate(sr, 3, 3)).IntersectsWith(clip)) return;
            using var path = Oh.RoundRect(sr, Math.Min(10f, Math.Min(sr.Width, sr.Height) / 4f));
            using (var fb = new SolidBrush(Color.FromArgb(62, 255, 255, 255))) g.FillPath(fb, path);
            using (var pe = new Pen(Color.FromArgb(240, 255, 255, 255), Stroke)) g.DrawPath(pe, path);
            if (sign == 0) return;
            float sz = Math.Max(8f, Math.Min(16f, Math.Min(sr.Width, sr.Height) * 0.22f));
            if (sr.Width < sz + 2 * (Stroke + 4) || sr.Height < sz + 2 * (Stroke + 4)) return;   // zona massa petita per al signe
            float cx = sign < 0 ? sr.Left + Stroke + 4 + sz / 2 : sr.Right - Stroke - 4 - sz / 2;
            float cy = sr.Bottom - Stroke - 4 - sz / 2;
            using var sp = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(2f, sz / 6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(sp, cx - sz / 2, cy, cx + sz / 2, cy);
            if (sign > 0) g.DrawLine(sp, cx, cy - sz / 2, cx, cy + sz / 2);
        }

        void DrawKnobZones(Graphics g, Rectangle clip)
        {
            if (_knobZones.Count == 0 || s_showAreas) return;   // (amb totes les zones a la vista ja hi són)
            double now = _clock.Elapsed.TotalSeconds;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var kv in _knobZones)
            {
                int zi = -1;
                var cst = ClipUnderModules(g, kv.Key);
                foreach (var r in kv.Key.HitAreas) { zi++; DrawZone(g, clip, ZoneToScreen(r), kv.Key.ZoneSign(zi)); }
                g.Restore(cst);
            }
            g.SmoothingMode = oldMode;
        }

        internal void NotifyChanged(OhElement el)
        {
            // arrossegant el SPEED BRAKE: només es redibuixa el pom sobre el fons guardat (fluid, sense repintar tota la zona)
            var hel = el.Host ?? el;   // (un element dins un altre, com la palanca del mòdul FLAP: es redibuixa el contenidor)
            if (el is OhTrimWheels trw && trw.Grabbing) { RedrawFast(el); Update(); }   // amb el dit, es pinta al moment (si no, no es veu fins que el dit para)
            else if ((el is OhSpeedBrake sbk && sbk.Grabbing) || (el is OhFlapsLever flk && flk.Grabbing)) RedrawFast(hel);
            else Redraw(TopDirty(hel));
            if (el.Animating) { _animating.Add(hel); StartAnim(); }
            ElementChanged?.Invoke(el.Id, el.State);
        }

        /// <summary>(sense simulador) tecla de transmissió de l'ACP: s'encén (o s'apaga si ja ho era) i apaga les altres del mateix ACP.</summary>
        internal void AcpSelectTx(OhAcpKey k)
        {
            int i = k.Id.IndexOf("_CALL_", StringComparison.Ordinal);
            string pre = i > 0 ? k.Id[..(i + 6)] : k.Id;
            bool on = !k.Lit;
            foreach (var o in _byId.Values.OfType<OhAcpKey>())
                if (o.Id.StartsWith(pre) || (o == k))
                {
                    bool v = o == k && on;
                    if (o.Lit != v) { o.Lit = v; Redraw(TopDirty(o)); }
                }
        }

        internal void ClearGroup(string group, OhElement keep)
        {
            foreach (var k in _byId.Values.OfType<OhKey>())
                if (k != keep && k.Group == group && k.On) { k.On = false; Redraw(TopDirty(k)); }
        }

        void FlashTest(float seconds, params string[] ids)
        {
            // (Fenix, Pere 2026-12-06) amb simulador, els llums de la prova són els de l'avió (regla d'or)
            if (SimDriven && OvhdSim is 0 or 1 or 2 or 4) return;   // (FBW igual, 2026-12-06; ToLiss igual: els llums del ToLiss ja porten la prova)
            var until = DateTime.UtcNow.AddSeconds(seconds);
            foreach (var id in ids)
                if (_byId.TryGetValue(id, out var el) && el is IOhTestable t)
                {
                    t.Test = true;
                    _tests.Add((t, el, until));
                    Redraw(TopDirty(el));
                }
            StartAnim();
        }

        /// <summary>Si l'element viu dins una guarda, la zona a repintar és la de la guarda.</summary>
        RectangleF TopDirty(OhElement el)
        {
            foreach (var e in _els)
                if (e is OhGuard g && g.Inner == el) return g.DirtyBounds;
            if (el.Host != null) return el.Host.DirtyBounds;   // (p.ex. el mòdul ENG MASTER del panell principal)
            return el.DirtyBounds;
        }

        // ───────────────────────────────── Dibuix ─────────────────────────────────

        bool EnsureBitmap()
        {
            if (_bmp != null) return true;
            if (Width <= 0 || Height <= 0) return false;
            // L'amplada sempre es calcula sobre l'original (amplada de pantalla) i el panell es torna a
            // dibuixar en vectorial a aquesta mida exacta: mai s'escala la imatge anterior.
            int cw = ContentWidth;
            _s = cw / LW * CurA;
            _contentH = (int)Math.Ceiling(CurLH * _s);
            _offX = (Width - cw) / 2;
            _offY = _isOverlay ? 0 : Math.Max(0, Height - _contentH); // si hi cap sencer, queda enganxat a baix
            if (!CreateSurface(cw, _contentH, out _hDib, out _bmp, out _memDC, out _oldObj)) return false;
            ClampScroll();
            if (_openAtBottom) { _scrollY = MaxScroll; _openAtBottom = false; }
            DrawContent(_bmp!, _s, new Rectangle(0, 0, cw, _contentH), CancellationToken.None);
            return true;
        }

        // el panell principal sempre al 100% (sense zoom); l'overhead segons _zoom
        int EffZoom => _page == 1 ? 100 : _zoom;
        // (mòdul MCDU: la MCDU sencera ocupa l'amplada del control)
        int ContentWidth => Math.Max(1, (int)Math.Round(_isMcduMod ? Width * LW / McduUnitLW : Width * EffZoom / 100.0));

        /// <summary>Crea una DIB de Windows (memòria compartida entre GDI+ per dibuixar i GDI per copiar a pantalla).</summary>
        static bool CreateSurface(int w, int h, out IntPtr hDib, out Bitmap? bmp, out IntPtr memDC, out IntPtr oldObj)
        {
            bmp = null; memDC = IntPtr.Zero; oldObj = IntPtr.Zero;
            var bmi = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = w, biHeight = -h, // negatiu = files de dalt a baix
                biPlanes = 1, biBitCount = 32
            };
            hDib = CreateDIBSection(IntPtr.Zero, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (hDib == IntPtr.Zero || bits == IntPtr.Zero) { hDib = IntPtr.Zero; return false; }
            bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            memDC = CreateCompatibleDC(IntPtr.Zero);
            oldObj = SelectObject(memDC, hDib);
            return true;
        }

        static void FreeSurface(Bitmap? bmp, IntPtr memDC, IntPtr oldObj, IntPtr hDib)
        {
            bmp?.Dispose();
            if (memDC != IntPtr.Zero) { SelectObject(memDC, oldObj); DeleteDC(memDC); }
            if (hDib != IntPtr.Zero) DeleteObject(hDib);
        }

        // ── Render en segon pla del zoom ──
        Task<bool>? _bgTask;
        CancellationTokenSource? _bgCts;
        int _bgGen;
        bool _bgRendering;
        readonly List<RectangleF> _bgDirty = new();

        /// <summary>Atura (i espera) un render de zoom en curs; el seu resultat es descarta.</summary>
        void CancelBackgroundRender()
        {
            _bgGen++;
            if (_bgTask != null)
            {
                _bgCts?.Cancel();
                try { _bgTask.Wait(); } catch { }
            }
            _bgTask = null; _bgCts = null;
            _bgRendering = false;
            _bgDirty.Clear();
        }

        void ReleaseCache()
        {
            CancelBackgroundRender();
            // Porta les animacions pendents al seu estat final (sense dibuixar: el bitmap s'allibera)
            var pending = _animating.ToArray();
            FreeSurface(_bmp, _memDC, _oldObj, _hDib);
            _bmp = null; _memDC = IntPtr.Zero; _oldObj = IntPtr.Zero; _hDib = IntPtr.Zero;
            // també les superfícies guardades de l'altra pàgina
            foreach (var p in _pages)
            {
                FreeSurface(p.Bmp, p.MemDC, p.OldObj, p.HDib);
                p.Bmp = null; p.HDib = p.MemDC = p.OldObj = IntPtr.Zero;
            }
            _hasPendingScroll = false;
            foreach (var el in pending) { for (int i = 0; i < 200 && el.Animating; i++) el.Tick(0.05f); }
            foreach (var t in _tests) t.el.Test = false;
            _tests.Clear();
            _animating.Clear();
            _deferDirty.Clear();
            _anim.Stop();
            _flingV = 0;
        }

        // ── Repintat en bloc: entre BeginBatch i EndBatch les zones s'apunten i es repinten juntes (ajuntant les properes) ──
        int _batchN;
        readonly List<RectangleF> _batchDirty = new();
        public void BeginBatch() { _batchN++; _ov?.BeginBatch(); _ped?.BeginBatch(); }
        public void EndBatch()
        {
            _ov?.EndBatch(); _ped?.EndBatch();
            if (_batchN == 0 || --_batchN > 0) return;
            if (_batchDirty.Count == 0) return;
            var rs = new List<RectangleF>(_batchDirty); _batchDirty.Clear();
            // (Pere 2026-12-06) si una palanca s'està movent (p.ex. ANN LT a TEST), el repintat gran dels llums espera que
            // acabi: si no, la palanca es quedava aturada a mig camí mentre es pintava tot
            if (_animating.Any(a => a is OhToggle && a.Animating))
            {
                if (_deferDirty.Count == 0) _deferUntil = _clock.Elapsed.TotalSeconds + 0.4;
                _deferDirty.AddRange(rs);
                StartAnim();
                return;
            }
            FlushDirty(rs);
        }
        readonly List<RectangleF> _deferDirty = new();
        double _deferUntil;
        void FlushDirty(List<RectangleF> rs)
        {
            // s'ajunten les zones que es toquen o són a prop (menys passades de dibuix)
            bool merged = true;
            while (merged && rs.Count > 1)
            {
                merged = false;
                for (int i = 0; i < rs.Count && !merged; i++)
                    for (int j = i + 1; j < rs.Count; j++)
                    {
                        // (només si la unió no afegeix gaire zona: si no, s'acabava repintant tot el panell, rotatius inclosos)
                        if (!RectangleF.Inflate(rs[i], 12, 12).IntersectsWith(rs[j])) continue;
                        var u = RectangleF.Union(rs[i], rs[j]);
                        if (u.Width * u.Height > 1.3f * (rs[i].Width * rs[i].Height + rs[j].Width * rs[j].Height)) continue;
                        rs[i] = u; rs.RemoveAt(j); merged = true; break;
                    }
            }
            foreach (var r in rs) Redraw(r);
        }

        void Redraw(RectangleF logical, bool invalidate = true)
        {
            if (_batchN > 0) { _batchDirty.Add(logical); return; }
            if (_bmp == null) return;
            // mentre es calcula un zoom en segon pla, no es dibuixa res (s'apunta i es repinta en acabar)
            if (_bgRendering) { _bgDirty.Add(logical); return; }
            var px = Rectangle.FromLTRB(
                (int)Math.Floor((logical.Left - CurShiftX) * _s) - 1, (int)Math.Floor((logical.Top - CurShift) * _s) - 1,
                (int)Math.Ceiling((logical.Right - CurShiftX) * _s) + 1, (int)Math.Ceiling((logical.Bottom - CurShift) * _s) + 1);
            px.Intersect(new Rectangle(0, 0, _bmp.Width, _bmp.Height));
            if (px.Width <= 0 || px.Height <= 0) return;
            if (_fastBg != null && px.IntersectsWith(_fastPx)) DropFast();   // el fons guardat ja no val
            DrawContent(_bmp, _s, px, CancellationToken.None);
            if (invalidate) Invalidate(new Rectangle(px.X + _offX, px.Y + _offY - _scrollY, px.Width, px.Height));
        }

        // Animació llarga (palanca del tren): el fons de sota (tot el que es dibuixa abans de l'element, sense la llum
        // global) es guarda un cop i a cada fotograma només es copia i s'hi dibuixa l'element, el que té a sobre i la llum.
        Bitmap? _fastBg, _fastBmp; OhElement? _fastEl; Rectangle _fastPx; float _fastS, _fastShift;
        void DropFast() { _fastBg?.Dispose(); _fastBg = null; _fastEl = null; }
        void RedrawFast(OhElement el)
        {
            if (_bmp == null) return;
            if (_bgRendering) { Redraw(el.DirtyBounds); return; }
            var logical = el.DirtyBounds;
            var px = Rectangle.FromLTRB(
                (int)Math.Floor((logical.Left - CurShiftX) * _s) - 1, (int)Math.Floor((logical.Top - CurShift) * _s) - 1,
                (int)Math.Ceiling((logical.Right - CurShiftX) * _s) + 1, (int)Math.Ceiling((logical.Bottom - CurShift) * _s) + 1);
            px.Intersect(new Rectangle(0, 0, _bmp.Width, _bmp.Height));
            if (px.Width <= 0 || px.Height <= 0) return;
            var dst = new Rectangle(0, 0, px.Width, px.Height);
            if (_fastBg == null || _fastBmp != _bmp || _fastEl != el || _fastPx != px || _fastS != _s || _fastShift != CurShift)
            {
                DropFast();
                DrawContent(_bmp, _s, px, CancellationToken.None, el, false);
                _fastBg = new Bitmap(px.Width, px.Height, PixelFormat.Format32bppPArgb);
                using (var cg = Graphics.FromImage(_fastBg)) { cg.CompositingMode = CompositingMode.SourceCopy; cg.DrawImage(_bmp, dst, px, GraphicsUnit.Pixel); }
                _fastEl = el; _fastBmp = _bmp; _fastPx = px; _fastS = _s; _fastShift = CurShift;
            }
            using (var g = Graphics.FromImage(_bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(_fastBg, px, dst, GraphicsUnit.Pixel);
                g.CompositingMode = CompositingMode.SourceOver;
                float sh = CurShift;
                var lr = RectangleF.FromLTRB(px.Left / _s + CurShiftX, px.Top / _s + sh, px.Right / _s + CurShiftX, px.Bottom / _s + sh);
                PrepareGraphics(g, _s, px, sh, CurShiftX);
                bool after = false;
                foreach (var e in _els)
                {
                    if (e == el) after = true;
                    if (after && e.DirtyBounds.IntersectsWith(lr)) e.Draw(g);
                }
                DrawLighting(g);
            }
            Invalidate(new Rectangle(px.X + _offX, px.Y + _offY - _scrollY, px.Width, px.Height));
        }

        static void PrepareGraphics(Graphics g, float s, Rectangle px, float sh, float shx)
        {
            g.SetClip(px);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.ScaleTransform(s, s);
            g.TranslateTransform(-shx, -sh);
            Oh.PixelScale = s;
        }

        /// <summary>Dibuixa la zona px (píxels del bitmap) del panell a l'escala s. Pot córrer en segon pla.
        /// Amb stopAt, s'atura abans d'aquest element; lighting = false no hi posa la llum global.</summary>
        void DrawContent(Bitmap target, float s, Rectangle px, CancellationToken ct, OhElement? stopAt = null, bool lighting = true, bool staticLayer = true)
        {
            // (2026-12-24) dibuix a la superfície viva: mentre dura, un canvi de mida no la pot alliberar (OnResize espera)
            bool live = ReferenceEquals(target, _bmp);
            if (live) _liveDraw++;
            try { DrawContentCore(target, s, px, ct, stopAt, lighting, staticLayer); }
            finally { if (live) _liveDraw--; }
        }
        /// <summary>
        /// Dibuix a la superfície viva en curs. Els poms es calculen en paral·lel (Parallel.For) i, mentre el fil de la
        /// interfície els espera, Windows hi pot fer arribar missatges enviats d'un altre fil o procés (p.ex. el canvi de
        /// mida en passar la finestra DEMO a una pantalla d'un altre DPI): si aquell canvi alliberava la superfície, el dibuix
        /// continuava sobre memòria alliberada i l'app petava (GDI+, GdipDrawImageRect).
        /// </summary>
        int _liveDraw;
        bool _resizeLater;
        void DrawContentCore(Bitmap target, float s, Rectangle px, CancellationToken ct, OhElement? stopAt, bool lighting, bool staticLayer)
        {
            float sh = CurShift;
            // (també el desplaçament X de la pàgina: al pedestal, sense això, els elements de la dreta d'una zona repintada
            //  quedaven fora i el fons els esborrava — ratlletes i rètols de la dreta del SPEED BRAKE)
            float shx = CurShiftX;
            var lr = RectangleF.FromLTRB(px.Left / s + shx, px.Top / s + sh, px.Right / s + shx, px.Bottom / s + sh);
            // capa fixa (planxa, marc i serigrafia) dibuixada un sol cop i copiada: abans era el 60% del temps de cada
            // repintat i amb ANN LT a TEST els llums trigaven segons a sortir
            var st = staticLayer ? GetStaticLayer(s, sh, shx, target.Width, target.Height, ct) : null;
            if (ct.IsCancellationRequested) return;
            using var g = Graphics.FromImage(target);
            g.SetClip(px);
            if (st != null)
            {
                lock (_stLock)
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImage(st, px, px, GraphicsUnit.Pixel);
                    g.CompositingMode = CompositingMode.SourceOver;
                }
                PrepareGraphics(g, s, px, sh, shx);
            }
            else
            {
                g.FillRectangle(Brushes.Black, px);
                PrepareGraphics(g, s, px, sh, shx);
                DrawFrame(g);
                foreach (var si in _silk)
                {
                    if (ct.IsCancellationRequested) return;
                    if (si.Bounds.IntersectsWith(lr)) si.Draw(g);
                }
            }
            foreach (var e in _els)
            {
                if (ct.IsCancellationRequested) return;
                if (e == stopAt) break;
                if (e.DirtyBounds.IntersectsWith(lr)) e.Draw(g);
            }
            if (lighting) DrawLighting(g);
        }

        // ── Capa fixa: marc + serigrafia de la pàgina, a la mida i escala actuals (es torna a fer si canvia alguna cosa) ──
        readonly object _stLock = new();
        Bitmap? _stBmp;
        object? _stKey;
        int _silkVer;   // s'incrementa quan canvia la serigrafia sense canviar de pàgina (matrícula, XPDR del ToLiss)
        Bitmap? GetStaticLayer(float s, float sh, float shx, int w, int h, CancellationToken ct)
        {
            var silk = _silk;
            var key = (s, sh, shx, w, h, _page, silk, silk.Count, _silkVer, Oh.Tint, Oh.Texture);
            lock (_stLock) if (_stBmp != null && Equals(_stKey, key)) return _stBmp;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var full = new Rectangle(0, 0, w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.FillRectangle(Brushes.Black, full);
                PrepareGraphics(g, s, full, sh, shx);
                DrawFrame(g);
                foreach (var si in silk)
                {
                    if (ct.IsCancellationRequested) { bmp.Dispose(); return null; }
                    si.Draw(g);
                }
            }
            lock (_stLock) { _stBmp?.Dispose(); _stBmp = bmp; _stKey = key; }
            return bmp;
        }

        static readonly PointF[] FramePoly =
        {
            new(12, 5), new(1238, 5), new(1238, 1104), new(950, 1266), new(300, 1266), new(12, 1104)
        };

        /// <summary>Contorn del panell principal: glareshield amb la vora de dalt inclinada a l'esquerra, pedestal
        /// central fins a baix i la zona dels genolls a l'esquerra (coordenades lògiques).</summary>
        static readonly PointF[] MainFramePoly =
        {
            new(7, 124.5f), new(681, 14.5f), new(1241, 14.5f), new(1241, 740), new(519, 740), new(519, 656), new(7, 656)
        };

        /// <summary>Llum global del cockpit: una mica més clar a dalt, més fosc a baix i a les vores laterals.</summary>
        void DrawLighting(Graphics g)
        {
            var full = new RectangleF(0, CurShift, LW, CurLH);
            var FramePoly = CurFrame;
            // la franja fosca de la zona dels genolls queda fora de la llum global (ha de ser d'un sol to, uniforme)
            var stL = g.Save();
            if (_page == 1 && !_kneeRect.IsEmpty) g.ExcludeClip(new Region(_kneeRect));
            using (var v = new LinearGradientBrush(full, Color.Black, Color.Black, 90f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(46, 0, 0, 0) },
                    Positions = new[] { 0f, 0.4f, 0.6f, 1f }
                }
            }) g.FillPolygon(v, FramePoly);
            using (var h = new LinearGradientBrush(full, Color.Black, Color.Black, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(40, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(40, 0, 0, 0) },
                    Positions = new[] { 0f, 0.14f, 0.86f, 1f }
                }
            }) g.FillPolygon(h, FramePoly);
            g.Restore(stL);
        }
        /// <summary>Franja fosca de la zona dels genolls (panell principal), que no rep la llum global.</summary>
        RectangleF _kneeRect;

        void DrawFrame(Graphics g)
        {
            using var b = new LinearGradientBrush(new RectangleF(0, CurShift, LW, CurLH), Oh.T(88, 108, 126, 82, 110, 134), Oh.Frame, 90f);
            g.FillPolygon(b, CurFrame);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (!EnsureBitmap()) { g.Clear(Color.Black); return; }
            if (!_isOverlay && _ov == null) BeginInvoke(new Action(CreateOverlay));
            else if (!_isOverlay && _ped == null) BeginInvoke(new Action(CreatePed));
            // (Pere 2026-12-17) mentre l'overhead es mou, el que cal repintar del panell són franges primes en diagonal (les
            // vores i l'ombra), però el rectangle que les envolta fa tota l'amplada (uns 2 milions de píxels a cada pas): es
            // repinten només els trossos que han canviat
            if (!_isOverlay && SparseParts(g, e.ClipRectangle) is List<Rectangle> parts)
            {
                foreach (var p in parts) PaintClip(g, p);
                return;
            }
            PaintClip(g, e.ClipRectangle);
        }

        [DllImport("gdi32.dll")] static extern int GetRandomRgn(IntPtr hdc, IntPtr hrgn, int i);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);

        /// <summary>
        /// Trossos (rajoles de 64 x 32 ajuntades per files) que cobreixen la zona que de debò cal repintar, si és molt més
        /// petita que el rectangle clip; null si val més la pena pintar-lo sencer.
        /// </summary>
        List<Rectangle>? SparseParts(Graphics g, Rectangle clip)
        {
            if (clip.Width * (long)clip.Height < 400_000) return null;
            RectangleF[] scans;
            IntPtr hdc = g.GetHdc(), hr = CreateRectRgn(0, 0, 0, 0);
            try
            {
                if (GetRandomRgn(hdc, hr, 4) != 1) return null;   // (SYSRGN: coordenades de pantalla)
                using var rg = Region.FromHrgn(hr);
                var o = PointToScreen(Point.Empty);
                rg.Translate(-o.X, -o.Y);
                using var m = new Matrix();
                scans = rg.GetRegionScans(m);
            }
            finally { DeleteObject(hr); g.ReleaseHdc(hdc); }
            if (scans.Length < 2) return null;
            const int TW = 64, TH = 32;
            int c0 = clip.Left / TW, r0 = clip.Top / TH, nc = (clip.Right - 1) / TW - c0 + 1, nr = (clip.Bottom - 1) / TH - r0 + 1;
            var on = new bool[nr, nc];
            foreach (var s in scans)
            {
                var q = Rectangle.Intersect(Rectangle.Round(s), clip);
                if (q.Width <= 0 || q.Height <= 0) continue;
                for (int r = q.Top / TH - r0; r <= (q.Bottom - 1) / TH - r0; r++)
                    for (int c = q.Left / TW - c0; c <= (q.Right - 1) / TW - c0; c++) on[r, c] = true;
            }
            var parts = new List<Rectangle>();
            long area = 0;
            for (int r = 0; r < nr; r++)
                for (int c = 0; c < nc; c++)
                {
                    if (!on[r, c]) continue;
                    int c1 = c; while (c1 + 1 < nc && on[r, c1 + 1]) c1++;
                    var p = Rectangle.Intersect(Rectangle.FromLTRB((c0 + c) * TW, (r0 + r) * TH, (c0 + c1 + 1) * TW, (r0 + r + 1) * TH), clip);
                    if (p.Width > 0 && p.Height > 0) { parts.Add(p); area += p.Width * (long)p.Height; }
                    c = c1;
                }
            return area * 2 < clip.Width * (long)clip.Height ? parts : null;
        }

        void PaintClip(Graphics g, Rectangle clip)
        {

            // La zona dels botons es compon fora de pantalla (panell + botons) i es copia d'un sol cop:
            // així no es veu mai el panell sense els botons a sobre (sense pampallugues). La capa overhead
            // no en dibuixa (els botons són del panell principal i la capa hi deixa un forat).
            var btnArea = _isOverlay ? Rectangle.Empty : Rectangle.Inflate(AllBtnsRect, 14, 14);
            var ov = Rectangle.Intersect(clip, btnArea);

            // zones d'un rotatiu a la vista: aquella part també es compon fora de pantalla (panell + zones) i es copia d'un
            // sol cop; si no, a cada toc es veuria un instant el panell sense les zones (tremolor)
            var zr = Rectangle.Empty;
            foreach (var kz in _knobZones.Keys) { var kr = KnobZonesScreenRect(kz); zr = zr.IsEmpty ? kr : Rectangle.Union(zr, kr); }
            zr = Rectangle.Intersect(clip, zr);
            if (s_showAreas && !_areasHeld) zr = clip;   // amb totes les zones a la vista, tot el que es repinta es compon (sense tremolor)
            if (zr.Width > 0 && zr.Height > 0 && ov.IntersectsWith(zr)) zr = Rectangle.Union(zr, ov);   // (rar: tot junt)

// botons del dit (àrees) i ⚙ (pantalla AUX): transparents, a sobre de tot (també de l'overhead i del pedestal,
            // que els dibuixen ells mateixos a la mateixa posició de pantalla); la seva zona també es compon
            var cornerMain = !_isOverlay ? this : !_isMcduMod ? Parent as A320OverheadControl : null;
            var cr = cornerMain == null ? Rectangle.Empty
                   : Rectangle.Intersect(clip, Rectangle.Inflate(Rectangle.Union(cornerMain.AreasRect, cornerMain.AuxRect), 6, 6));
            bool Has(Rectangle r) => r.Width > 0 && r.Height > 0;
            if (Has(zr) && Has(cr) && zr.IntersectsWith(cr)) { zr = Rectangle.Union(zr, cr); cr = Rectangle.Empty; }
            if (Has(ov) && Has(cr) && ov.IntersectsWith(cr)) { ov = Rectangle.Union(ov, cr); cr = Rectangle.Empty; }
            if (Has(zr) && Has(ov) && ov.IntersectsWith(zr)) { zr = Rectangle.Union(zr, ov); ov = Rectangle.Empty; }

            void Compose(Rectangle r)
            {
                using var buf = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb);
                using (var gb = Graphics.FromImage(buf))
                {
                    PaintBase(gb, r, r.Location);
                    gb.TranslateTransform(-r.X, -r.Y);
                    DrawHitAreas(gb, r);
                    DrawKnobZones(gb, r);
                    if (r.IntersectsWith(btnArea)) DrawZoomButtons(gb, r);
                    if (cornerMain != null)
                    {
                        if (cornerMain.AreasRect.IntersectsWith(r)) cornerMain.DrawAreasButton(gb);
                        if (cornerMain.AuxRect.IntersectsWith(r)) cornerMain.DrawAuxButton(gb);
                    }
                }
                var om = g.CompositingMode;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(buf, r.X, r.Y);
                g.CompositingMode = om;
            }

            // 1) tot el que no es compon, directament a pantalla
            IEnumerable<Rectangle> pieces = new[] { clip };
            foreach (var ex in new[] { ov, zr, cr })
                if (Has(ex)) pieces = pieces.SelectMany(p => Subtract(p, ex)).ToList();
            foreach (var piece in pieces) PaintBase(g, piece, Point.Empty);
            // 2) zones compostes (botons, zones dels rotatius, botons del dit i ⚙): una sola còpia cadascuna
            foreach (var r in new[] { ov, zr, cr }) if (Has(r)) Compose(r);

            // 3) zones clicables ressaltades a la resta
            var stc = g.Save();
            foreach (var r in new[] { ov, zr, cr }) if (Has(r)) g.ExcludeClip(r);
            DrawHitAreas(g, clip);
            DrawKnobZones(g, clip);
            g.Restore(stc);

            if (DateTime.UtcNow < _barHideAt && _contentH > Height)
            {
                var bar = ScrollBarRect();
                if (bar.IntersectsWith(clip))
                {
                    using var bb = new SolidBrush(Color.FromArgb(150, 255, 255, 255));
                    g.FillRectangle(bb, bar);
                }
            }
        }

        /// <summary>
        /// Panell (o negre fora del panell) a la zona r de la pantalla; origin = on comença r dins de g.
        /// (Pere 2026-12-17) Si hi toca l'ombra de l'overhead, es compon en una imatge de memòria i es copia d'un cop: l'ombra
        /// és transparent i, pintada directament a la pantalla, Windows havia de llegir la pantalla a cada pas mentre
        /// s'arrossegava l'overhead (lent, i el MSFS perdia 6-8 fps).
        /// </summary>
        void PaintBase(Graphics g, Rectangle r, Point origin)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            if (!_isOverlay && origin == Point.Empty && ShadowHits(r) && EnsureShadowSurface() && r.Right <= _shW && r.Bottom <= _shH && r.X >= 0 && r.Y >= 0)
            {
                using (var gs = Graphics.FromImage(_shBmp!)) PaintBaseCore(gs, r, r.Location, _shDC);   // (GetHdc d'una imatge la copia sencera: lent)
                IntPtr hdc = g.GetHdc();
                try { BitBlt(hdc, r.X, r.Y, r.Width, r.Height, _shDC, 0, 0, SRCCOPY); }
                finally { g.ReleaseHdc(hdc); }
                return;
            }
            PaintBaseCore(g, r, origin);
        }

        // imatge de memòria per compondre el panell amb l'ombra de l'overhead (de la mida del control, es fa un sol cop)
        Bitmap? _shBmp; IntPtr _shDC, _shOld, _shDib; int _shW, _shH;
        bool EnsureShadowSurface()
        {
            if (_shBmp != null && _shW == Width && _shH == Height) return true;
            FreeShadowSurface();
            if (Width <= 0 || Height <= 0 || !CreateSurface(Width, Height, out _shDib, out _shBmp, out _shDC, out _shOld)) { _shBmp = null; return false; }
            _shW = Width; _shH = Height;
            return true;
        }
        void FreeShadowSurface()
        {
            if (_shBmp == null && _shDib == IntPtr.Zero) return;
            FreeSurface(_shBmp, _shDC, _shOld, _shDib);
            _shBmp = null; _shDC = _shOld = _shDib = IntPtr.Zero; _shW = _shH = 0;
        }
        /// <summary>L'ombra de l'overhead toca la zona r?</summary>
        bool ShadowHits(Rectangle r)
        {
            if (_ov == null || !_ov.Visible) return false;
            var edges = _ov.BottomEdges();
            if (edges == null) return false;
            float top = float.MaxValue, bot = float.MinValue;
            foreach (var e in edges) foreach (var p in e) { top = Math.Min(top, p.Y); bot = Math.Max(bot, p.Y); }
            return r.Bottom > top - 2 && r.Top < bot + ShadowDepth + 2;
        }

        /// <param name="dc">(opcional) DC on copiar el panell directament, el mateix lloc que g (sense GetHdc de GDI+)</param>
        void PaintBaseCore(Graphics g, Rectangle r, Point origin, IntPtr dc = default)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var content = new Rectangle(_offX, _offY - _scrollY, _bmp!.Width, _contentH);
            var vis = Rectangle.Intersect(r, content);
            if (vis.Width > 0 && vis.Height > 0)
            {
                if (dc != IntPtr.Zero)
                {
                    BitBlt(dc, vis.X - origin.X, vis.Y - origin.Y, vis.Width, vis.Height, _memDC, vis.X - _offX, vis.Y - _offY + _scrollY, SRCCOPY);
                    GdiFlush();
                }
                else
                {
                    IntPtr hdc = g.GetHdc();
                    try { BitBlt(hdc, vis.X - origin.X, vis.Y - origin.Y, vis.Width, vis.Height, _memDC, vis.X - _offX, vis.Y - _offY + _scrollY, SRCCOPY); }
                    finally { g.ReleaseHdc(hdc); }
                }
            }
            // franges negres fora del panell (laterals en reduir el zoom, i a dalt si hi cap sencer)
            using (var outside = new Region(r))
            {
                outside.Exclude(content);
                outside.Translate(-origin.X, -origin.Y);
                g.FillRegion(Brushes.Black, outside);
            }
            if (!_isOverlay) DrawOverlayShadow(g, r, origin);
        }

        /// <summary>El rectangle a menys el rectangle b, en fins a 4 rectangles.</summary>
        static IEnumerable<Rectangle> Subtract(Rectangle a, Rectangle b)
        {
            if (b.Width <= 0 || b.Height <= 0 || !a.IntersectsWith(b)) { yield return a; yield break; }
            if (b.Top > a.Top) yield return Rectangle.FromLTRB(a.Left, a.Top, a.Right, b.Top);
            if (b.Bottom < a.Bottom) yield return Rectangle.FromLTRB(a.Left, b.Bottom, a.Right, a.Bottom);
            if (b.Left > a.Left) yield return Rectangle.FromLTRB(a.Left, b.Top, b.Left, b.Bottom);
            if (b.Right < a.Right) yield return Rectangle.FromLTRB(b.Right, b.Top, a.Right, b.Bottom);
        }

        // ─────────────────────────── Zoom i botons + / − ───────────────────────────

        // panell principal: no es desplaça; capa overhead: de "tot desplegat" (0) fins al topall de la línia de tall
        // capa pedestal: de "vora de dalt a dalt de la pantalla" (0) fins a veure'n la part de baix
        int MaxScroll => _page == 1 || _isMcduMod ? 0 : _isPed ? Math.Max(0, _contentH - Height) : _isOverlay ? (int)Math.Round(OverheadCutY * _s) : Math.Max(0, _contentH - Height);
        int ZoomBtnSize => Math.Max(40, (int)(80 * Width / 3840f));
        // columna de botons sota l'indicador de pressió de frens (panell principal 4K)
        Point BtnPos(float x, float y) => new((int)(x * Width / 3840f), (int)(y * Width / 3840f));
        // Dos grups de botons (sota el GEAR i l'indicador de frens):
        //  - mòduls que s'afegeixen al panell principal: TH | MCDU
        //  - capes que pugen o baixen i el tapen: OVHD | PED, amb el seu zoom − | + a sota
        // (posicions fixes: les desades d'abans, d'un sol botó, ja no s'apliquen)
        // (Pere 2026-12-01) mòduls a la cantonada de baix a l'esquerra, d'esquerra a dreta: SPD BRK, FLAP, TH, MCDU;
        // capes a la cantonada de baix a la dreta, de baix a dalt: PED, −, +, OVHD
        // (Pere 2026-12-04) a l'esquerra de tot, PARK BRK, COM1 i COM2; la resta, tres llocs (270) més a la dreta
        Point DefaultThPos => BtnPos(470, 2060);
        Point DefaultMcduPos => BtnPos(560, 2060);
        Point DefaultMinusPos => BtnPos(3740, 1970);
        Point DefaultPlusPos => BtnPos(3740, 1880);
        Rectangle ThRect => new(DefaultThPos, new Size(ZoomBtnSize, ZoomBtnSize));
        Rectangle McduRect => new(DefaultMcduPos, new Size(ZoomBtnSize, ZoomBtnSize));
        // botó FLAP (mòdul de flaps), a l'esquerra del TH
        Point DefaultFlapPos => BtnPos(380, 2060);
        Rectangle FlapRect => new(DefaultFlapPos, new Size(ZoomBtnSize, ZoomBtnSize));
        // botó SPD BRK (mòdul d'speed brake), a l'esquerra del FLAP
        Point DefaultSbPos => BtnPos(290, 2060);
        Rectangle SbRect => new(DefaultSbPos, new Size(ZoomBtnSize, ZoomBtnSize));
        // botons PARK BRK, COM1 i COM2 (mòduls fets amb trossos del pedestal), a l'esquerra del SPD BRK
        Rectangle PbRect => new(BtnPos(20, 2060), new Size(ZoomBtnSize, ZoomBtnSize));
        Rectangle Com1Rect => new(BtnPos(110, 2060), new Size(ZoomBtnSize, ZoomBtnSize));
        Rectangle Com2Rect => new(BtnPos(200, 2060), new Size(ZoomBtnSize, ZoomBtnSize));
        // botó ENG MASTER (mòdul del panell ENG), a la dreta del MCDU
        Point DefaultEngPos => BtnPos(650, 2060);
        Rectangle EngRect => new(DefaultEngPos, new Size(ZoomBtnSize, ZoomBtnSize));
        // botó ECAM CP (mòdul de les tecles de l'ECAM), a la dreta de l'ENG MASTER
        Point DefaultEcpPos => BtnPos(740, 2060);
        Rectangle EcpRect => new(DefaultEcpPos, new Size(ZoomBtnSize, ZoomBtnSize));
        Rectangle ModulesGroupRect => Licence.UseA320 ? Rectangle.Inflate(Rectangle.Union(PbRect, EcpRect), 9, 9)   // (tots en una fila: del primer a l'últim)
                                                  : Rectangle.Inflate(McduRect, 9, 9);   // (sense la llicència A320: només la MCDU)
        Rectangle LayersGroupRect => Rectangle.Inflate(Rectangle.Union(Rectangle.Union(PageRect, PedRect), Rectangle.Union(MinusRect, PlusRect)), 9, 9);
        /// <summary>Posició del botó TH (null = sota d'OVHD).</summary>
        public Point? ThLocation { get; set; }
        // botó PED (pedestal), just a sota de TH
        Point DefaultPedPos => BtnPos(3740, 2060);
        Rectangle PedRect => new(DefaultPedPos, new Size(ZoomBtnSize, ZoomBtnSize));
        // (Pere 2026-12-03) zona de toc del PED més gran: fins a la cantonada de baix a la dreta de la pantalla, i una mica
        // cap a l'esquerra i amunt (sense arribar al botó − de sobre)
        Rectangle PedHit { get { int g = Math.Max(4, (int)(8 * Width / 3840f)), gl = Math.Max(10, (int)(40 * Width / 3840f)); var r = PedRect; return Rectangle.FromLTRB(r.Left - gl, Math.Max(r.Top - g, MinusRect.Bottom + 2), ClientSize.Width, ClientSize.Height); } }
        /// <summary>Posició del botó PED (null = sota de TH).</summary>
        public Point? PedLocation { get; set; }
        OhThrottle? _throttle;
        /// <summary>(pedestal) zona del quadrant de gas i el trim: un gest que hi comença no desplaça mai el pedestal.</summary>
        RectangleF _noScroll;
        bool _downNoScroll;
        bool _throttleShown;
        /// <summary>Si es mostra el quadrant de gas al panell principal (opció de l'usuari, per defecte no).</summary>
        public bool ThrottleVisible
        {
            get => _throttleShown;
            set
            {
                if (_throttleShown == value) return;
                _throttleShown = value; if (!_isOverlay && IsHandleCreated) BeginInvoke(new Action(() => HolesChanged?.Invoke()));
                if (_throttle != null) { _throttle.Shown = value; Redraw(_throttle.DirtyBounds); }
                InvalidateButtons();
            }
        }
        // ── mòdul FLAP del panell principal ──
        OhFlapsModule? _flapMod;
        RectangleF _flapDefault;
        bool _flapShown;
        /// <summary>Si es mostra el mòdul FLAP al panell principal (botó FLAP; opció de l'usuari).</summary>
        public bool FlapsVisible
        {
            get => _flapShown;
            set
            {
                if (_flapShown == value) return;
                _flapShown = value; if (!_isOverlay && IsHandleCreated) BeginInvoke(new Action(() => HolesChanged?.Invoke()));
                if (_flapMod != null) { _flapMod.Shown = value; Redraw(_flapMod.DirtyBounds); }
                InvalidateButtons();
            }
        }
        /// <summary>L'usuari ha premut FLAP (per desar l'opció).</summary>
        public event Action<bool>? FlapsVisibleChanged;
        RectangleF? _flapBox;
        /// <summary>Rectangle del mòdul FLAP (coordenades del panell principal; null = per defecte, a l'esquerra del TH).</summary>
        public RectangleF? FlapModuleBox
        {
            get => _flapBox;
            set
            {
                _flapBox = value;
                if (_flapMod == null) return;
                var old = _flapMod.DirtyBounds;
                _flapMod.Box = value ?? _flapDefault;
                if (_flapMod.Shown) { Redraw(old); Redraw(_flapMod.DirtyBounds); }
            }
        }
        /// <summary>S'ha mogut o redimensionat el mòdul FLAP amb F12 (per desar-ho).</summary>
        public event Action<RectangleF>? FlapModuleMoved;

        // ── mòdul SPEED BRAKE del panell principal (botó SPD BRK), igual que el FLAP ──
        OhSpeedBrakeModule? _sbMod;
        RectangleF _sbDefault;
        bool _sbShown;
        /// <summary>Si es mostra el mòdul SPEED BRAKE al panell principal (botó SPD BRK; opció de l'usuari).</summary>
        public bool SpeedBrakeVisible
        {
            get => _sbShown;
            set
            {
                if (_sbShown == value) return;
                _sbShown = value;
                if (_sbMod != null) { _sbMod.Shown = value; Redraw(_sbMod.DirtyBounds); }
                if (!_isOverlay) HolesChanged?.Invoke();
                InvalidateButtons();
            }
        }
        public event Action<bool>? SpeedBrakeVisibleChanged;
        RectangleF? _sbBox;
        /// <summary>Rectangle del mòdul SPEED BRAKE (coordenades del panell principal; null = per defecte).</summary>
        public RectangleF? SpeedBrakeModuleBox
        {
            get => _sbBox;
            set
            {
                _sbBox = value;
                if (_sbMod == null) return;
                var old = _sbMod.DirtyBounds;
                _sbMod.Box = value ?? _sbDefault;
                if (_sbMod.Shown) { Redraw(old); Redraw(_sbMod.DirtyBounds); }
            }
        }
        public event Action<RectangleF>? SpeedBrakeModuleMoved;

        // ── mòdul ENG MASTER del panell principal (botó ENG MASTER), igual que el SPEED BRAKE ──
        OhEngModule? _engMod;
        RectangleF _engDefault;
        bool _engShown;
        /// <summary>Si es mostra el mòdul ENG MASTER al panell principal (opció de l'usuari).</summary>
        public bool EngVisible
        {
            get => _engShown;
            set
            {
                if (_engShown == value) return;
                _engShown = value;
                if (_engMod != null) { _engMod.Shown = value; Redraw(_engMod.DirtyBounds); }
                if (!_isOverlay) HolesChanged?.Invoke();   // (tapa el forat de la pantalla que té a sota)
                InvalidateButtons();
            }
        }
        public event Action<bool>? EngVisibleChanged;
        RectangleF? _engBox;
        /// <summary>Rectangle del mòdul ENG MASTER (coordenades del panell principal; null = per defecte).</summary>
        public RectangleF? EngModuleBox
        {
            get => _engBox;
            set
            {
                _engBox = value;
                if (_engMod == null) return;
                var old = _engMod.DirtyBounds;
                _engMod.Box = value ?? _engDefault;
                if (_engMod.Shown) { Redraw(old); Redraw(_engMod.DirtyBounds); }
            }
        }
        public event Action<RectangleF>? EngModuleMoved;

        /// <summary>(Pere 2026-12-02) els mòduls del panell principal, per sobre de tot (dibuix i tocs): si en tapen un altre
        /// element (p.ex. les tecles del DCDU), aquest no es veu ni es pot tocar.</summary>
        const int ModZ = 100;

        // ── mòdul ECAM CP del panell principal (botó ECAM CP): les tecles de l'ECAM, igual que l'ENG MASTER ──
        OhEcpModule? _ecpMod;
        RectangleF _ecpDefault;
        bool _ecpShown;
        /// <summary>Si es mostra el mòdul ECAM CP al panell principal (opció de l'usuari).</summary>
        public bool EcpVisible
        {
            get => _ecpShown;
            set
            {
                if (_ecpShown == value) return;
                _ecpShown = value;
                if (_ecpMod != null) { _ecpMod.Shown = value; Redraw(_ecpMod.DirtyBounds); }
                if (!_isOverlay) HolesChanged?.Invoke();
                InvalidateButtons();
            }
        }
        public event Action<bool>? EcpVisibleChanged;
        RectangleF? _ecpBox;
        /// <summary>Rectangle del mòdul ECAM CP (coordenades del panell principal; null = per defecte).</summary>
        public RectangleF? EcpModuleBox
        {
            get => _ecpBox;
            set
            {
                _ecpBox = value;
                if (_ecpMod == null) return;
                var old = _ecpMod.DirtyBounds;
                _ecpMod.Box = value ?? _ecpDefault;
                if (_ecpMod.Shown) { Redraw(old); Redraw(_ecpMod.DirtyBounds); }
            }
        }
        public event Action<RectangleF>? EcpModuleMoved;

        // ── mòduls PARK BRK, COM1 i COM2 del panell principal (Pere 2026-12-04): trossos del pedestal (OhPedClipModule) ──
        OhPedClipModule? _pbMod, _rmp1Mod, _rmp2Mod;
        RectangleF _pbDefault, _rmp1Default, _rmp2Default;
        bool _pbShown, _rmp1Shown, _rmp2Shown;
        RectangleF? _pbBox, _rmp1Box, _rmp2Box;
        /// <summary>Pedestal de mostra d'on surten les peces d'aquests mòduls (no es mostra mai).</summary>
        A320OverheadControl? _modDonor;
        void ClipShown(OhPedClipModule? m, ref bool field, bool value)
        {
            if (field == value) return;
            field = value;
            if (m != null) { m.Shown = value; Redraw(m.DirtyBounds); }
            if (!_isOverlay) HolesChanged?.Invoke();   // (tapa el forat de la pantalla que té a sota)
            InvalidateButtons();
        }
        void ClipBox(OhPedClipModule? m, ref RectangleF? field, RectangleF? value, RectangleF def)
        {
            field = value;
            if (m == null) return;
            var old = m.DirtyBounds;
            m.Box = value ?? def;
            if (m.Shown) { Redraw(old); Redraw(m.DirtyBounds); }
        }
        /// <summary>Si es mostra el mòdul PARK BRK al panell principal (opció de l'usuari).</summary>
        public bool ParkBrakeVisible { get => _pbShown; set => ClipShown(_pbMod, ref _pbShown, value); }
        public event Action<bool>? ParkBrakeVisibleChanged;
        /// <summary>Rectangle del mòdul PARK BRK (coordenades del panell principal; null = per defecte).</summary>
        public RectangleF? ParkBrakeModuleBox { get => _pbBox; set => ClipBox(_pbMod, ref _pbBox, value, _pbDefault); }
        public event Action<RectangleF>? ParkBrakeModuleMoved;
        /// <summary>Si es mostra el mòdul COM1 (RMP 1) al panell principal (opció de l'usuari).</summary>
        public bool Rmp1Visible { get => _rmp1Shown; set => ClipShown(_rmp1Mod, ref _rmp1Shown, value); }
        public event Action<bool>? Rmp1VisibleChanged;
        public RectangleF? Rmp1ModuleBox { get => _rmp1Box; set => ClipBox(_rmp1Mod, ref _rmp1Box, value, _rmp1Default); }
        public event Action<RectangleF>? Rmp1ModuleMoved;
        /// <summary>Si es mostra el mòdul COM2 (RMP 2) al panell principal (opció de l'usuari).</summary>
        public bool Rmp2Visible { get => _rmp2Shown; set => ClipShown(_rmp2Mod, ref _rmp2Shown, value); }
        public event Action<bool>? Rmp2VisibleChanged;
        public RectangleF? Rmp2ModuleBox { get => _rmp2Box; set => ClipBox(_rmp2Mod, ref _rmp2Box, value, _rmp2Default); }
        public event Action<RectangleF>? Rmp2ModuleMoved;

        /// <summary>Creu de tancar d'un mòdul (OhModuleCloser): l'amaga com el seu botó, i es desa.</summary>
        void CloseModule(IOhModule m)
        {
            if (m == _throttle) { ThrottleVisible = false; ThrottleVisibleChanged?.Invoke(false); }
            else if (m == _flapMod) { FlapsVisible = false; FlapsVisibleChanged?.Invoke(false); }
            else if (m == _sbMod) { SpeedBrakeVisible = false; SpeedBrakeVisibleChanged?.Invoke(false); }
            else if (m == _engMod) { EngVisible = false; EngVisibleChanged?.Invoke(false); }
            else if (m == _ecpMod) { EcpVisible = false; EcpVisibleChanged?.Invoke(false); }
            else if (m == _pbMod) { ParkBrakeVisible = false; ParkBrakeVisibleChanged?.Invoke(false); }
            else if (m == _rmp1Mod) { Rmp1Visible = false; Rmp1VisibleChanged?.Invoke(false); }
            else if (m == _rmp2Mod) { Rmp2Visible = false; Rmp2VisibleChanged?.Invoke(false); }
        }

        int _modDrag;   // 0 res, 1 moure, 2 canviar la mida (amb F12)
        IOhModule? _modEl;
        PointF _modStart; RectangleF _modBox0;
        IEnumerable<IOhModule> Modules { get { if (_pbMod != null) yield return _pbMod; if (_rmp1Mod != null) yield return _rmp1Mod; if (_rmp2Mod != null) yield return _rmp2Mod; if (_ecpMod != null) yield return _ecpMod; if (_engMod != null) yield return _engMod; if (_sbMod != null) yield return _sbMod; if (_flapMod != null) yield return _flapMod; if (_throttle != null) yield return _throttle; } }
        RectangleF? _thBox;
        /// <summary>Rectangle del TH al panell principal (null = per defecte); es mou i es redimensiona amb F12.</summary>
        public RectangleF? ThModuleBox
        {
            get => _thBox;
            set
            {
                _thBox = value;
                if (_throttle is not { Compact: true } t || value is not RectangleF v) return;
                var old = t.DirtyBounds; t.Box = v;
                if (t.Shown) { Redraw(old); Redraw(t.DirtyBounds); }
            }
        }
        public event Action<RectangleF>? ThModuleMoved;
        /// <summary>Mòdul visible (FLAP, SPEED BRAKE) sota el punt, en mode F12.</summary>
        IOhModule? ModuleAt(Point pt)
        {
            if (!CalibrationMode || _isOverlay) return null;
            var lp = ToPanel(pt);
            foreach (var m in Modules) if (m.IsShown && RectangleF.Inflate(m.Box, 4, 4).Contains(lp)) return m;
            return null;
        }
        /// <summary>(F12) Comença a moure o redimensionar un mòdul si el punt hi és a sobre.</summary>
        bool TryStartModuleDrag(Point pt)
        {
            if (ModuleAt(pt) is not IOhModule m) return false;
            var lp = ToPanel(pt); var bx = m.Box;
            float hs = Math.Max(bx.Width, bx.Height) * 0.12f;   // cantonada de baix a la dreta: canviar la mida
            _modDrag = lp.X > bx.Right - hs && lp.Y > bx.Bottom - hs ? 2 : 1;
            _modEl = m; _modStart = lp; _modBox0 = bx;
            return true;
        }
        void ModuleDragTo(Point pt)
        {
            if (_modEl is not IOhModule m) return;
            var lp = ToPanel(pt); float dx = lp.X - _modStart.X, dy = lp.Y - _modStart.Y;
            var old = m.Elem.DirtyBounds;
            if (_modDrag == 1) m.Box = new RectangleF(_modBox0.X + dx, _modBox0.Y + dy, 0, _modBox0.Height);
            else
            {
                // la proporció no canvia mai: l'alçada nova surt de la mitjana dels dos desplaçaments
                float h = Math.Max(60f, _modBox0.Height + (dx / m.Aspect + dy) / 2f);
                m.Box = new RectangleF(_modBox0.X, _modBox0.Y, 0, h);
            }
            Redraw(RectangleF.Union(old, m.Elem.DirtyBounds));
        }
        void EndModuleDrag()
        {
            _modDrag = 0;
            if (_modEl == _flapMod && _flapMod != null) { _flapBox = _flapMod.Box; FlapModuleMoved?.Invoke(_flapMod.Box); }
            else if (_modEl == _sbMod && _sbMod != null) { _sbBox = _sbMod.Box; SpeedBrakeModuleMoved?.Invoke(_sbMod.Box); }
            else if (_modEl == _engMod && _engMod != null) { _engBox = _engMod.Box; EngModuleMoved?.Invoke(_engMod.Box); }
            else if (_modEl == _ecpMod && _ecpMod != null) { _ecpBox = _ecpMod.Box; EcpModuleMoved?.Invoke(_ecpMod.Box); }
            else if (_modEl == _pbMod && _pbMod != null) { _pbBox = _pbMod.Box; ParkBrakeModuleMoved?.Invoke(_pbMod.Box); }
            else if (_modEl == _rmp1Mod && _rmp1Mod != null) { _rmp1Box = _rmp1Mod.Box; Rmp1ModuleMoved?.Invoke(_rmp1Mod.Box); }
            else if (_modEl == _rmp2Mod && _rmp2Mod != null) { _rmp2Box = _rmp2Mod.Box; Rmp2ModuleMoved?.Invoke(_rmp2Mod.Box); }
            else if (_modEl == _throttle && _throttle != null) { _thBox = _throttle.Box; ThModuleMoved?.Invoke(_throttle.Box); }
            if (!_isOverlay) HolesChanged?.Invoke();   // (el mòdul tapa un altre tros de pantalla)
            _modEl = null;
        }

        /// <summary>Posició de les palanques de gas llegida del simulador (-1 REV FULL … 0 ralentí … 1 TO GA).</summary>
        public void SetThrottle(float left, float right)
        {
            if (!_isOverlay) _pedThr = (left, right);
            _ped?.SetThrottle(left, right);   // el quadrant del pedestal és el mateix element (MIP_THROTTLE)
            if (_throttle == null) return;
            // el simulador pot enviar posicions desenes de cops per segon: es guarda només l'última i es dibuixa
            // com a molt cada 30 ms, i només la franja de cada palanca que es mou (no tot el quadrant)
            _thrSim = (left, right); _thrPending = true;
            if (_thrTimer == null)
            {
                _thrTimer = new System.Windows.Forms.Timer { Interval = 30 };
                _thrTimer.Tick += (s, e) => ApplyThrottle();
            }
            if (!_thrTimer.Enabled) { ApplyThrottle(); _thrTimer.Start(); }
        }
        (float l, float r) _thrSim;
        bool _thrPending;
        System.Windows.Forms.Timer? _thrTimer;

        void ApplyThrottle()
        {
            if (_throttle == null || !_thrPending) { _thrTimer?.Stop(); return; }
            var t = _throttle;
            // la palanca que s'arrossega (o s'acaba de deixar) no fa cas del simulador; la lectura es guarda i
            // s'aplica quan s'acaba l'espera (el temporitzador continua fins aleshores)
            double now = OhThrottle.Now;
            bool hL = t.HeldL(now), hR = t.HeldR(now);
            if (!hL && !hR) _thrPending = false;
            MoveThrottle(hL ? t.PosL : _thrSim.l, hR ? t.PosR : _thrSim.r);
        }

        /// <summary>Mou les palanques dibuixades (redibuixant només la franja de cada palanca que canvia).</summary>
        internal void MoveThrottle(float left, float right)
        {
            if (_throttle == null) return;
            var t = _throttle;
            bool chL = Math.Abs(t.PosL - left) >= 0.002f, chR = Math.Abs(t.PosR - right) >= 0.002f;
            if (!chL && !chR) return;
            bool high = t.KnobHigh(Math.Max(t.PosL, t.PosR)) || t.KnobHigh(Math.Max(left, right));
            var dirty = new List<RectangleF>();
            if (chL) { dirty.Add(t.LeverRect(t.PosL, -1)); t.PosL = left; dirty.Add(t.LeverRect(left, -1)); }
            if (chR) { dirty.Add(t.LeverRect(t.PosR, 1)); t.PosR = right; dirty.Add(t.LeverRect(right, 1)); }
            if (!t.Shown) return;
            // la posició vella i la nova sovint s'encavalquen: es redibuixa la unió de cada palanca d'un sol cop
            for (int i = 0; i + 1 < dirty.Count; i += 2) Redraw(RectangleF.Union(dirty[i], dirty[i + 1]));
            if (high && t.IsShown && !_isOverlay) HolesChanged?.Invoke();   // (FLX / TO GA: el pom pot tapar la pantalla de sobre)
        }

        internal void ThrottleLinkChanged(OhThrottle t) { if (t.Shown) Redraw(t.LockRect); }

        /// <summary>L'usuari ha premut TH (per desar l'opció).</summary>
        public event Action<bool>? ThrottleVisibleChanged;
        Rectangle PlusRect => new(DefaultPlusPos, new Size(ZoomBtnSize, ZoomBtnSize));
        Rectangle MinusRect => new(DefaultMinusPos, new Size(ZoomBtnSize, ZoomBtnSize));
        Point DefaultPagePos => BtnPos(3740, 1790);
        Rectangle PageRect => new(DefaultPagePos, new Size(ZoomBtnSize, ZoomBtnSize));
        // botó taronja "mostrar àrees clicables" (com el de la banda G1000): cantonada de dalt a l'esquerra
        Point DefaultAreasPos => BtnPos(24, 48);
        Rectangle AreasRect => new(AreasLocation ?? DefaultAreasPos, new Size(ZoomBtnSize, ZoomBtnSize));
        /// <summary>Posició del botó "mostrar àrees clicables" (null = cantonada de dalt a l'esquerra).</summary>
        public Point? AreasLocation { get; set; }
        /// <summary>Rectangle del botó "mostrar àrees" (coordenades del control), per posar-hi el ⚙ de l'app a sota.</summary>
        public Rectangle AreasButtonBounds => AreasRect;
        /// <summary>Botó ⚙ de la pantalla AUX (mode A320): igual que el del dit (mida i aspecte) i 10 px per sota d'ell.</summary>
        Rectangle AuxRect => new(AreasRect.X, AreasRect.Bottom + 10, AreasRect.Width, AreasRect.Height);
        /// <summary>S'ha premut el ⚙ (obrir / tancar la pantalla AUX).</summary>
        public event Action? AuxButtonClicked;
        bool _auxOpen;
        /// <summary>La pantalla AUX és oberta: el ⚙ mostra la creu de tancar.</summary>
        public bool AuxOpen { get => _auxOpen; set { if (_auxOpen == value) return; _auxOpen = value; var ar = Rectangle.Inflate(AuxRect, 6, 6); Invalidate(ar); _ov?.Invalidate(ar); _ped?.Invalidate(ar); } }
        /// <summary>Si es ressalten les zones clicables (compartit pel panell principal i l'overhead).</summary>
        static bool s_showAreas;
        /// <summary>Color del botó "mostrar àrees": taronja, dibuixat molt subtil (poca opacitat) (a joc amb el panell A320).</summary>
        static readonly Color AreasColor = Color.White;
        Rectangle BtnRect(int b) => b == 13 ? PbRect : b == 14 ? Com1Rect : b == 15 ? Com2Rect : b == 12 ? EcpRect : b == 11 ? EngRect : b == 1 ? PlusRect : b == 2 ? MinusRect : b == 4 ? AreasRect : b == 5 ? ThRect : b == 6 ? PedRect : b == 7 ? McduRect : b == 8 ? AuxRect : b == 9 ? FlapRect : b == 10 ? SbRect : PageRect;
        Rectangle AllBtnsRect => Rectangle.Union(ModulesGroupRect, LayersGroupRect);
        /// <summary>Els dos grups de botons per separat (ara són a les dues cantonades de baix: no se n'ha de fer la unió).</summary>
        IEnumerable<Rectangle> BtnGroups { get { yield return ModulesGroupRect; yield return LayersGroupRect; } }

        /// <summary>Posició dels botons de zoom (null = posició per defecte a baix a la dreta).</summary>
        public Point? PlusLocation { get; set; }
        public Point? MinusLocation { get; set; }
        /// <summary>Posició del botó de canvi de pàgina overhead / panell principal (a sobre del +).</summary>
        public Point? PageLocation { get; set; }
        /// <summary>true si es mostra el panell principal; false si es mostra l'overhead.</summary>
        public bool ShowingMain => _page == 1;

        /// <summary>
        /// Canvia entre l'overhead i el panell principal. La pàgina que es deixa conserva el seu bitmap i la
        /// seva posició de desplaçament, de manera que tornar-hi és instantani (si el zoom no ha canviat).
        /// </summary>
        public void TogglePage()
        {
            CancelBackgroundRender();
            foreach (var el in _animating.ToArray()) { for (int i = 0; i < 200 && el.Animating; i++) el.Tick(0.05f); }
            _animating.Clear();
            _flingV = 0; _hasPendingScroll = false; _down = false; _dragging = false;

            var cur = _pages[_page];
            cur.ScrollY = _scrollY;
            cur.Bmp = _bmp; cur.HDib = _hDib; cur.MemDC = _memDC; cur.OldObj = _oldObj;
            cur.ContentH = _contentH; cur.S = _s; cur.Zoom = EffZoom;
            _bmp = null; _hDib = _memDC = _oldObj = IntPtr.Zero;

            _page = 1 - _page;
            var nxt = _pages[_page];
            if (nxt.Bmp != null && nxt.Zoom == EffZoom && nxt.Bmp.Width == ContentWidth)
            {
                _bmp = nxt.Bmp; _hDib = nxt.HDib; _memDC = nxt.MemDC; _oldObj = nxt.OldObj;
                _contentH = nxt.ContentH; _s = nxt.S;
                _offX = (Width - _bmp.Width) / 2;
                _offY = _isOverlay ? 0 : Math.Max(0, Height - _contentH);
            }
            else FreeSurface(nxt.Bmp, nxt.MemDC, nxt.OldObj, nxt.HDib);
            nxt.Bmp = null; nxt.HDib = nxt.MemDC = nxt.OldObj = IntPtr.Zero;

            // primera visita: overhead per baix, panell principal per dalt (es veu el glareshield sencer)
            _scrollY = nxt.Visited ? nxt.ScrollY : (_page == 0 ? int.MaxValue : 0);
            nxt.Visited = true;
            if (_bmp != null) ClampScroll(); else _openAtBottom = _scrollY == int.MaxValue;
            Invalidate();
        }
        /// <summary>Mode calibració (F12): els botons + / − es poden arrossegar.</summary>
        public bool CalibrationMode
        {
            get => _calib;
            set
            {
                if (_calib == value) return; _calib = value;
                // mòdul FLAP: amb F12 es mostra el marc per moure'l i la cantonada per canviar-ne la mida
                if (_flapMod != null) { _flapMod.Calib = value; if (_flapMod.Shown) Redraw(_flapMod.DirtyBounds); }
                if (_sbMod != null) { _sbMod.Calib = value; if (_sbMod.Shown) Redraw(_sbMod.DirtyBounds); }
                if (_engMod != null) { _engMod.Calib = value; if (_engMod.Shown) Redraw(_engMod.DirtyBounds); }
                if (_ecpMod != null) { _ecpMod.Calib = value; if (_ecpMod.Shown) Redraw(_ecpMod.DirtyBounds); }
                foreach (var cm in new[] { _pbMod, _rmp1Mod, _rmp2Mod }) if (cm != null) { cm.Calib = value; if (cm.Shown) Redraw(cm.DirtyBounds); }
                if (_throttle is { Compact: true } tc) { tc.Calib = value; if (tc.Shown) Redraw(tc.DirtyBounds); }
            }
        }
        bool _calib;
        /// <summary>Es dispara en deixar anar un botó de zoom arrossegat en calibració (per desar-ne la posició).</summary>
        public event Action? ZoomButtonsMoved;

        public int ZoomPercent => _zoom;

        public const int MinZoom = 50, MaxZoom = 100;

        /// <summary>
        /// Mida del panell en % de l'original (50..100, passos de 10). Resposta immediata: es mostra al moment
        /// la imatge actual escalada a la nova mida, i en segon pla es redibuixa des de zero en vectorial a la
        /// mida exacta (sempre sobre l'original); en acabar substitueix la vista prèvia.
        /// </summary>
        public void SetZoom(int percent)
        {
            percent = Math.Clamp(percent, MinZoom, MaxZoom);
            if (percent == _zoom) return;
            if (_page == 1) return;   // el panell principal no té zoom
            float frac = MaxScroll > 0 ? (float)_scrollY / MaxScroll : 1f; // es manté el punt relatiu
            _zoom = percent;
            if (_bmp == null) { Invalidate(); return; }   // no visible: es construirà en mostrar-se
            CancelBackgroundRender();

            int cw = ContentWidth, ch = (int)Math.Ceiling(CurLH * (cw / LW * CurA));
            // 1) vista prèvia instantània: la imatge actual escalada (GDI, uns pocs mil·lisegons)
            if (!CreateSurface(cw, ch, out var pH, out var pB, out var pDC, out var pOld))
            {
                ReleaseCache();
                if (EnsureBitmap()) _scrollY = (int)Math.Round(frac * MaxScroll);
                Invalidate();
                return;
            }
            // escalat ràpid (només es veu un instant, fins que arriba la versió nítida)
            SetStretchBltMode(pDC, COLORONCOLOR);
            StretchBlt(pDC, 0, 0, cw, ch, _memDC, 0, 0, _bmp.Width, _contentH, SRCCOPY);
            FreeSurface(_bmp, _memDC, _oldObj, _hDib);
            _bmp = pB; _hDib = pH; _memDC = pDC; _oldObj = pOld;
            _s = cw / LW * CurA;
            _contentH = ch;
            _offX = (Width - cw) / 2;
            _offY = _isOverlay ? 0 : Math.Max(0, Height - _contentH);
            _scrollY = (int)Math.Round(frac * MaxScroll);
            ClampScroll();
            Invalidate();
            if (_isOverlay) UpdateOverlayRegion();

            // 2) render exacte en segon pla, a una superfície a part
            if (!CreateSurface(cw, ch, out var rH, out var rB, out var rDC, out var rOld)) return;
            _bgRendering = true;
            _bgDirty.Clear();
            var cts = new CancellationTokenSource();
            _bgCts = cts;
            int gen = ++_bgGen;
            float s = _s;
            var target = rB!;
            _bgTask = Task.Run(() =>
            {
                try { DrawContent(target, s, new Rectangle(0, 0, cw, ch), cts.Token); return !cts.IsCancellationRequested; }
                catch { return false; }
            });
            _bgTask.ContinueWith(t =>
            {
                bool ok = t.Status == TaskStatus.RanToCompletion && t.Result;
                if (IsDisposed || gen != _bgGen || !ok || _bmp == null || _bmp.Width != cw || _contentH != ch)
                {
                    FreeSurface(rB, rDC, rOld, rH);
                    return;
                }
                FreeSurface(_bmp, _memDC, _oldObj, _hDib);
                _bmp = rB; _hDib = rH; _memDC = rDC; _oldObj = rOld;
                _bgRendering = false;
                _bgTask = null; _bgCts = null;
                // el que hagi canviat mentre es calculava (tocs, animacions) es repinta ara
                var dirty = _bgDirty.ToArray();
                _bgDirty.Clear();
                foreach (var d in dirty) Redraw(d, invalidate: false);
                Invalidate();
            }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Homogeneïtat de la textura (0 = granelluda, 1 = molt fina). Redibuixa els dos panells (provisional).</summary>
        public void SetTexture(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            if (Math.Abs(Oh.Texture - t) < 0.001f) return;
            int keepScroll = _scrollY;
            ReleaseCache();              // primer s'atura qualsevol render en segon pla que faci servir el gra
            Oh.Texture = t;
            Oh.RebuildGrain();
            if (EnsureBitmap()) { _scrollY = keepScroll; ClampScroll(); }
            Invalidate();
        }

        /// <summary>La propera vegada que es mostri, el panell apareix amb la vora de baix a baix de la pantalla.</summary>
        public void OpenAtBottom()
        {
            // panell principal: en entrar al mode A320 es comença només amb el main (overhead tancat)
            if (!_isOverlay && _page == 1)
            {
                if (_ov != null && _ov.Visible) { _ov._closing = false; _ov.Visible = false; }
                if (_ped != null && _ped.Visible) { _ped._closing = false; _ped.Visible = false; }
                if (_mcduMod != null) { _mcduMod.Visible = false; _mcduZoom = false; }   // el mòdul MCDU comença sempre tancat
                InvalidateButtons();
                return;
            }
            _openAtBottom = true;
            if (_bmp != null) { _scrollY = MaxScroll; _openAtBottom = false; Invalidate(); }
        }

void DrawZoomButtons(Graphics g, Rectangle clip)
        {
            if (_isOverlay) return;
            if (!BtnGroups.Any(gr => Rectangle.Inflate(gr, 16, 16).IntersectsWith(clip))) return;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            bool open = AnyOverlayOpen;
            int z = ZoomTarget?._zoom ?? 100;
            float bs = ZoomBtnSize;
            Color edge = CalibrationMode ? Color.FromArgb(220, 255, 140, 0) : Color.FromArgb(150, 255, 255, 255);

            // ── grup de mòduls (TH, MCDU): marc continu, botons arrodonits; actiu = fons blau-gris clar ──
            // (Pere 2026-12-07) amb l'overhead a la vista no es mostren (ni es poden tocar)
            if (!ModulesHidden)
            {
            var mg = ModulesGroupRect;
            using (var gp = Oh.RoundRect(mg, bs * 0.30f))
            {
                using (var gb = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillPath(gb, gp);
                using var pe = new Pen(Color.FromArgb(120, 255, 255, 255), Math.Max(1.5f, bs / 40f));
                g.DrawPath(pe, gp);
            }
            void Module(Rectangle r, string text, bool active, bool pressed, float textK)
            {
                using (var path = Oh.RoundRect(r, r.Width * 0.38f))
                {
                    // (Pere) no seleccionat: negre (opac, abans era translúcid i es veia gris-blau pel panell); seleccionat: gris-blau
                    var fill = active ? Color.FromArgb(pressed ? 235 : 215, 95, 108, 122) : Color.FromArgb(pressed ? 245 : 230, 10, 12, 14);
                    using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                    using var p = new Pen(edge, Math.Max(2f, r.Width / 30f));
                    g.DrawPath(p, path);
                }
                using var f = new Font("Segoe UI", Math.Max(9f, r.Width * textK), FontStyle.Bold, GraphicsUnit.Pixel);
                using var tb = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
                g.DrawString(text, f, tb, r.X + r.Width / 2f, r.Y + r.Height / 2f, Oh.Center);
            }
            Module(McduRect, "MCDU", McduModOpen, _btnPressed == 7, 0.22f);
            if (Licence.UseA320)   // (llicència A320: Licence.cs)
            {
            Module(ThRect, "TH", _throttleShown, _btnPressed == 5, 0.30f);
            Module(FlapRect, "FLAP", _flapShown, _btnPressed == 9, 0.24f);
            Module(SbRect, "SPD\nBRK", _sbShown, _btnPressed == 10, 0.24f);   // (dues línies, lletra com la de FLAP)
            Module(EngRect, "ENG\nMSTR", _engShown, _btnPressed == 11, 0.24f);   // (lletra com la de SPD BRK)
            Module(EcpRect, "ECAM\nCP", _ecpShown, _btnPressed == 12, 0.24f);   // (ECAM Control Panel, el nom de l'Airbus)
            Module(PbRect, "PARK\nBRK", _pbShown, _btnPressed == 13, 0.24f);
            Module(Com1Rect, "COM1", _rmp1Shown, _btnPressed == 14, 0.22f);   // (lletra com la de MCDU)
            Module(Com2Rect, "COM2", _rmp2Shown, _btnPressed == 15, 0.22f);
            }
            }

            // ── grup de capes (OVHD, PED) amb el seu zoom − / +: marc discontinu, botons quadrats ──
            // (Pere: el grup de capes, a la dreta, ja no porta marc discontinu ni fons fosc)
            void Layer(Rectangle r, string text, bool active, bool pressed, float textK)
            {
                using (var path = Oh.RoundRect(r, r.Width * 0.12f))
                {
                    var fill = active ? Color.FromArgb(pressed ? 200 : 160, 95, 108, 122) : Color.FromArgb(pressed ? 170 : 110, 0, 0, 0);
                    using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                    using var p = new Pen(edge, Math.Max(2f, r.Width / 30f));
                    g.DrawPath(p, path);
                }
                using var f = new Font("Segoe UI", Math.Max(9f, r.Width * textK), FontStyle.Bold, GraphicsUnit.Pixel);
                using var tb = new SolidBrush(Color.FromArgb(230, 255, 255, 255));
                g.DrawString(text, f, tb, r.X + r.Width / 2f, r.Y + r.Height / 2f, Oh.Center);
            }
            Layer(PageRect, "OVHD", OverlayOpen, _btnPressed == 3, 0.24f);
            Layer(PedRect, "PED", PedOpen, _btnPressed == 6, 0.27f);
            // zoom de la capa oberta (sense cap capa oberta, apagats)
            foreach (var (r, plus) in new[] { (PlusRect, true), (MinusRect, false) })
            {
                bool pressed = _btnPressed == (plus ? 1 : 2);
                bool enabled = open && (plus ? z < MaxZoom : z > MinZoom);
                using (var path = Oh.RoundRect(r, r.Width * 0.12f))
                {
                    using (var b = new SolidBrush(Color.FromArgb(pressed ? 170 : 110, 0, 0, 0))) g.FillPath(b, path);
                    using var p = new Pen(open ? edge : Color.FromArgb(70, 255, 255, 255), Math.Max(2f, r.Width / 30f));
                    g.DrawPath(p, path);
                }
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, arm = r.Width * 0.26f;
                using var sp = new Pen(Color.FromArgb(enabled ? 230 : 70, 255, 255, 255), Math.Max(3f, r.Width / 11f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(sp, cx - arm, cy, cx + arm, cy);
                if (plus) g.DrawLine(sp, cx, cy - arm, cx, cy + arm);
            }
            g.TextRenderingHint = oldHint;
            g.SmoothingMode = oldMode;
        }

        /// <summary>Zona del botó del dit: el botó i tot el que té a l'esquerra i a sobre, fins a la cantonada de la pantalla.</summary>
        Rectangle AreasHit => Rectangle.FromLTRB(0, 0, AreasRect.Right + 8, AreasRect.Bottom + 4);
        int ZoomButtonAt(Point p) => _isOverlay ? 0 : AreasHit.Contains(p) ? 4 : AuxRect.Contains(p) ? 8 : PageRect.Contains(p) ? 3
            : ModulesHidden && ModulesGroupRect.Contains(p) ? 0   // (Pere 2026-12-07: amb l'overhead més enllà del primer tram, els botons de mòduls no hi són)
            : !Licence.UseA320 && !McduRect.Contains(p) && Rectangle.Union(PbRect, EcpRect).Contains(p) ? 0   // (sense la llicència A320 no hi ha mòduls)
            : ThRect.Contains(p) ? 5 : FlapRect.Contains(p) ? 9 : SbRect.Contains(p) ? 10 : EngRect.Contains(p) ? 11 : EcpRect.Contains(p) ? 12 : PbRect.Contains(p) ? 13 : Com1Rect.Contains(p) ? 14 : Com2Rect.Contains(p) ? 15 : PedHit.Contains(p) ? 6 : McduRect.Contains(p) ? 7 : !AnyOverlayOpen ? 0 : PlusRect.Contains(p) ? 1 : MinusRect.Contains(p) ? 2 : 0;

        void ToggleShowAreas()
        {
            s_showAreas = !s_showAreas;
            Invalidate();
            _ov?.Invalidate();
            _ped?.Invalidate();       // (també el pedestal i el mòdul MCDU)
            _mcduMod?.Invalidate();
        }

        /// <summary>Ressalta en taronja les zones clicables dels elements (si el botó "mostrar àrees" està actiu).</summary>
        // Mentre la capa es desplaça amb les àrees a la vista, no es dibuixen (repintar-les a cada pas fa tremolar tot):
        // tornen a sortir 1 s després de l'últim moviment.
        bool _areasHeld;
        double _areasHoldUntil;
        void HoldAreasWhileMoving()
        {
            if (!s_showAreas) return;
            _areasHoldUntil = _clock.Elapsed.TotalSeconds + 1.0;
            if (!_areasHeld) { _areasHeld = true; Invalidate(); }
            StartAnim();
        }

        void DrawHitAreas(Graphics g, Rectangle clip)
        {
            if (!s_showAreas || _areasHeld) return;
            // mateix estil que les zones dels rotatius en tocar-los (perímetre blanc arrodonit, farciment blanc suau, + / −)
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var el in _els)
            {
                if (!IsTappable(el)) continue;
                int zi = -1;
                var cst = ClipUnderModules(g, el);
                foreach (var r in el.HitAreas)
                {
                    zi++;
                    // només el que respon de veritat a un toc (fora ombres, indicadors, etc.)
                    if (!el.HitTest(new PointF(r.X + r.Width / 2, r.Y + r.Height / 2))) continue;
                    DrawZone(g, clip, ZoneToScreen(r), el.ZoneSign(zi));
                }
                g.Restore(cst);
            }
            g.SmoothingMode = oldMode;
        }

        static readonly Dictionary<Type, bool> s_tappable = new();
        /// <summary>true si el tipus d'element redefineix Tap (és a dir, fa alguna cosa en tocar-lo).</summary>
        static bool IsTappable(OhElement el)
        {
            var t = el.GetType();
            if (!s_tappable.TryGetValue(t, out bool ok))
                s_tappable[t] = ok = new Action<PointF>(el.Tap).Method.DeclaringType != typeof(OhElement);   // sense buscar pel nom: el zip té els noms canviats
            return ok;
        }

        void DrawAreasButton(Graphics g)
        {
            var r = AreasRect;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool on = s_showAreas, pressed = _btnPressed == 4;
            using (var path = Oh.RoundRect(r, r.Width * 0.18f))
            {
                // (transparent: sense farciment; només un vel blanc molt suau quan està actiu o premut)
                if (on || pressed) using (var b = new SolidBrush(Color.FromArgb(pressed ? 70 : 40, AreasColor))) g.FillPath(b, path);
                using var p = new Pen(CalibrationMode ? Color.FromArgb(220, 255, 140, 0) : Color.FromArgb(on ? 150 : 80, AreasColor), Math.Max(1.5f, r.Width / 40f));
                g.DrawPath(p, path);
            }
            using var f = new Font("Segoe UI Emoji", Math.Max(12f, r.Width * 0.5f), FontStyle.Bold, GraphicsUnit.Pixel);
            using var tb = new SolidBrush(on ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(95, AreasColor));
            var oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.DrawString("👆", f, tb, r.X + r.Width / 2f, r.Y + r.Height / 2f, Oh.Center);
            g.TextRenderingHint = oldHint;
            g.SmoothingMode = oldMode;
        }

        /// <summary>⚙ de la pantalla AUX: mateix aspecte que el botó del dit; amb la pantalla AUX oberta, una creu blanca.</summary>
        void DrawAuxButton(Graphics g)
        {
            var r = AuxRect;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool on = _auxOpen, pressed = _btnPressed == 8;
            using (var path = Oh.RoundRect(r, r.Width * 0.18f))
            {
                // (transparent: sense farciment; només un vel blanc molt suau quan està actiu o premut)
                if (on || pressed) using (var b = new SolidBrush(Color.FromArgb(pressed ? 70 : 40, AreasColor))) g.FillPath(b, path);
                using var p = new Pen(Color.FromArgb(on ? 150 : 80, AreasColor), Math.Max(1.5f, r.Width / 40f));
                g.DrawPath(p, path);
            }
            if (on)
            {
                using var xp = new Pen(Color.FromArgb(235, 255, 255, 255), Math.Max(3f, r.Width / 22f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                float m = r.Width * 0.3f;
                g.DrawLine(xp, r.X + m, r.Y + m, r.Right - m, r.Bottom - m);
                g.DrawLine(xp, r.Right - m, r.Y + m, r.X + m, r.Bottom - m);
            }
            else
            {
                using var f = new Font("Segoe UI Emoji", Math.Max(12f, r.Width * 0.5f), FontStyle.Bold, GraphicsUnit.Pixel);
                using var tb = new SolidBrush(Color.FromArgb(95, AreasColor));
                var oldHint = g.TextRenderingHint;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.DrawString("⚙", f, tb, r.X + r.Width / 2f, r.Y + r.Height / 2f, Oh.Center);
                g.TextRenderingHint = oldHint;
            }
            g.SmoothingMode = oldMode;
        }

        Rectangle ScrollBarRect()
        {
            int bw = Math.Max(6, Width / 320);
            int h = Math.Max(bw * 4, (int)((long)Height * Height / Math.Max(1, _contentH)));
            int maxScroll = Math.Max(1, _contentH - Height);
            int y = (int)((long)_scrollY * (Height - h) / maxScroll);
            return new Rectangle(Width - bw - 3, y, bw, h);
        }

        // ──────────────────────────── Animació / scroll ────────────────────────────

        void StartAnim()
        {
            if (_anim.Enabled) return;
            _lastTick = _clock.Elapsed.TotalSeconds;
            _anim.Start();
        }

        void AnimTick()
        {
            double now = _clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.05, now - _lastTick);
            _lastTick = now;

            // Desplaçament amb el dit: com a màxim un cop per fotograma, amb l'última posició rebuda
            if (_hasPendingScroll) { _hasPendingScroll = false; ScrollTo(_pendingScroll); }

            // (capa overhead) obertura: baixa des de dalt fins que la línia de tall arriba a la vora superior
            // (capa pedestal) obertura: puja des de baix fins que la vora de dalt arriba a dalt de la pantalla
            if (_opening && _isPed)
            {
                int step = Math.Max(4, (int)(dt * Math.Max(Height * 1.0f, -_scrollY / 0.30f)));
                int ny = Math.Min(0, _scrollY + step);
                ScrollTo(ny);
                if (ny >= 0) { _opening = false; ClampScroll(); }
            }
            // (capa pedestal) tancament: baixa accelerant fins que surt per baix i s'amaga
            if (_closing && _isPed)
            {
                int step = Math.Max(4, (int)(dt * Math.Max(Height * 1.0f, (Height + _scrollY) / 0.35f)));
                ScrollTo(_scrollY - step);
                if (_scrollY <= -Height) FinishClose();
            }

            if (_opening && !_isPed)
            {
                int target = MaxScroll;
                int step = Math.Max(4, (int)(dt * Math.Max(Height * 1.0f, (_scrollY - target) / 0.30f)));
                int ny = Math.Max(target, _scrollY - step);
                ScrollTo(ny);
                if (ny <= target) { _opening = false; ClampScroll(); }
            }

            // (capa overhead) tancament: puja accelerant fins que surt per dalt i s'amaga
            if (_closing && !_isPed)
            {
                // velocitat: des del topall surt en ~0,3 s; si estava desplegat, una mica més
                int step = Math.Max(4, (int)(dt * Math.Max(Height * 1.0f, OverlayBottom / 0.35f)));
                ScrollTo(_scrollY + step);
                if (OverlayBottom <= 0) FinishClose();
            }

            foreach (var el in _animating.ToArray())
            {
                el.Tick(dt);
                if (el is OhGearLever && el.Animating) RedrawFast(el);
                else { if (el == _fastEl) DropFast(); Redraw(TopDirty(el)); }
                if (!el.Animating) _animating.Remove(el);
            }
            // repintat en bloc que esperava que acabés una palanca
            if (_deferDirty.Count > 0 && (now >= _deferUntil || !_animating.Any(a => a is OhToggle && a.Animating)))
            {
                var rs = new List<RectangleF>(_deferDirty); _deferDirty.Clear();
                FlushDirty(rs);
            }

            if (_tests.Count > 0)
            {
                var t = DateTime.UtcNow;
                for (int i = _tests.Count - 1; i >= 0; i--)
                    if (t >= _tests[i].until)
                    {
                        _tests[i].el.Test = false;
                        Redraw(TopDirty(_tests[i].owner));
                        _tests.RemoveAt(i);
                    }
            }

            if (_flingV != 0)
            {
                int before = _scrollY;
                ScrollTo(_scrollY - (int)Math.Round(_flingV * dt));
                _flingV *= (float)Math.Exp(-dt * 4.0);
                if (Math.Abs(_flingV) < 40 || before == _scrollY) _flingV = 0;
            }

            bool zonesActive = TickKnobZones();
            if (_areasHeld && _clock.Elapsed.TotalSeconds >= _areasHoldUntil) { _areasHeld = false; Invalidate(); }
            bool barPending = _barHideAt != DateTime.MinValue;
            if (barPending && DateTime.UtcNow >= _barHideAt)
            {
                _barHideAt = DateTime.MinValue;
                barPending = false;
                Invalidate(new Rectangle(Width - Math.Max(6, Width / 320) - 6, 0, Math.Max(6, Width / 320) + 6, Height));
            }

            if (_animating.Count == 0 && _deferDirty.Count == 0 && _tests.Count == 0 && _flingV == 0 && !barPending && !zonesActive && !_areasHeld && !_hasPendingScroll && !_down && !_closing && !_opening)
                _anim.Stop();
        }

        void ClampScroll() { if (!_closing && !_opening && !_pulling) _scrollY = Math.Clamp(_scrollY, 0, MaxScroll); }
        bool _pulling;   // (pedestal) s'està estirant avall des de dalt de tot (segueix el dit, encara no es tanca)

        void ScrollTo(int y)
        {
            int old = _scrollY;
            _scrollY = y;
            ClampScroll();
            int d = old - _scrollY;
            if (d == 0) return;
            HoldAreasWhileMoving();
            _barHideAt = DateTime.UtcNow.AddSeconds(1.0);
            StartAnim();
            if (IsHandleCreated && Math.Abs(d) < Height)
            {
                // Primer es buida qualsevol repintat pendent (perquè no quedi desplaçat a mitges), després
                // Windows mou els píxels que ja són a pantalla i només cal pintar la franja nova.
                Update();
                // (capes: la columna del botó del dit i del ⚙ no es desplaça mai: es repinta sencera i composta, de manera
                //  que els botons no tremolen; la resta, a l'esquerra i a la dreta, la mou Windows)
                if (_isOverlay && !_isMcduMod && Parent is A320OverheadControl cm0)
                {
                    var c0 = Rectangle.Union(cm0.AreasRect, cm0.AuxRect);
                    int sl = Math.Max(0, c0.X - 8), sr = Math.Min(Width, c0.Right + 8);
                    foreach (var part in new[] { new WRECT { L = 0, T = 0, R = sl, B = Height }, new WRECT { L = sr, T = 0, R = Width, B = Height } })
                    {
                        if (part.R <= part.L) continue;
                        var p1 = part; var p2 = part;
                        ScrollWindowEx(Handle, 0, d, ref p1, ref p2, IntPtr.Zero, IntPtr.Zero, SW_INVALIDATE);
                    }
                    Invalidate(Rectangle.FromLTRB(sl, 0, sr, Height));
                }
                else
                    ScrollWindowEx(Handle, 0, d, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, SW_INVALIDATE);
                int bw = Math.Max(6, Width / 320) + 6;
                Invalidate(new Rectangle(Width - bw, 0, bw, Height)); // la barreta de posició es redibuixa sencera
                // Els botons no es desplacen amb el panell: es repinten al seu lloc i també on Windows n'ha
                // deixat la còpia desplaçada (si no, queden rastres repetits en arrossegar).
                // Es repinta tota la franja vertical de cada botó (de dalt a baix): qualsevol còpia
                // desplaçada, d'aquest pas o d'un d'anterior, queda esborrada.
                if (!_isOverlay)
                    foreach (var zr in BtnGroups)
                        Invalidate(new Rectangle(zr.X - 3, 0, zr.Width + 6, Height));
            }
            else Invalidate();
            if (_isOverlay) UpdateOverlayRegion();
            Update();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Desactiva els gestos/efectes tàctils propis de Windows (mantenir premut, flicks, cercles de
            // feedback...) sobre aquest control: el desplaçament amb el dit el gestionem nosaltres.
            try
            {
                const int flags = 0x00000001 | 0x00000008 | 0x00000010 | 0x00010000 | 0x00080000 | 0x00100000;
                SetProp(Handle, "MicrosoftTabletPenServiceProperty", (IntPtr)flags);
                int off = 0;
                foreach (int fb in new[] { 1, 7, 8, 9, 10, 11 })
                    SetWindowFeedbackSetting(Handle, fb, 0, sizeof(int), ref off);
            }
            catch { }
        }

        /// <summary>(overhead / pedestal) Botó del dit (4) o ⚙ (8) del panell principal sota el punt (els dibuixa la capa).</summary>
        int CornerBtnAt(Point p) => _isOverlay && !_isMcduMod && Parent is A320OverheadControl m
            ? (m.AreasHit.Contains(p) ? 4 : m.AuxRect.Contains(p) ? 8 : 0) : 0;
        int _cornerBtn;
        /// <summary>Toc al botó del dit o al ⚙ (des del panell principal o des d'una capa).</summary>
        void CornerClick(int b) { if (b == 4) ToggleShowAreas(); else if (b == 8) AuxButtonClicked?.Invoke(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CornerBtnAt(e.Location) is int cb && cb != 0) { _cornerBtn = cb; return; }
            if (TryStartModuleDrag(e.Location)) return;   // (F12) moure o redimensionar el mòdul FLAP
            int zb = ZoomButtonAt(e.Location);
            if (zb != 0)
            {
                if (CalibrationMode && zb == 4)
                {
                    _btnDrag = zb;
                    var r = BtnRect(zb);
                    _btnDragOff = new Point(e.X - r.X, e.Y - r.Y);
                }
                else { _btnPressed = zb; Invalidate(Rectangle.Inflate(BtnRect(zb), 6, 6)); }
                return;
            }
            if (_closing || _opening) return;
            // (panell principal) gest des de la vora de dalt amb l'overhead tancat: obrirà l'overhead
            _edgeStart = !_isOverlay && !AnyOverlayOpen && e.Y <= EdgePx;
            // (panell principal) gest des de la vora de baix: obrirà el pedestal
            _edgeStartBottom = !_isOverlay && !AnyOverlayOpen && e.Y >= Height - EdgePx;
            _down = true; _dragging = false; _flingV = 0; _velY = 0;
            _downPt = e.Location; _downScroll = _scrollY;
            _downNoScroll = _isPed && !_noScroll.IsEmpty && _noScroll.Contains(ToPanel(e.Location));
            // (capa) si el gest comença amb l'overhead al topall, arrossegar amunt el tanca;
            // amb el pedestal a dalt de tot, arrossegar avall el tanca
            _startAtCut = _isOverlay && !_isMcduMod && (_isPed ? _scrollY <= 1 : _scrollY >= MaxScroll - 1);
            _lastMoveY = e.Y; _lastMoveT = _clock.Elapsed.TotalSeconds;
            // acció mantinguda (p.ex. gir continu del rotatiu PULL STD); amb el dit ja s'ha començat a WM_POINTERDOWN
            if (!_touchPress && !_edgeStart && !_edgeStartBottom) BeginPress(e.Location);
        }

        void BeginPress(Point pt)
        {
            // (F12) el mòdul FLAP es mou o es redimensiona: la palanca no es toca
            if (ModuleAt(pt) != null) return;
            if (_bmp == null || ElementAt(pt, out var pp) is not OhElement pe) return;
            _pressEl = pe;
            TouchKnobZones(pe);
            ElementPressed?.Invoke(pe.Id);
            pe.PressStart(pp);
            if (pe.Animating) { _animating.Add(pe); StartAnim(); }
        }

        // Amb el dit, Windows no envia el WM_LBUTTONDOWN fins que el dit s'aixeca o es mou: per a les accions
        // mantingudes es fa servir directament el WM_POINTERDOWN / WM_POINTERUP tàctil (la resta, igual que abans).
        const int WM_POINTERDOWN = 0x0246, WM_POINTERUP = 0x0247, WM_POINTERUPDATE = 0x0245;
        [DllImport("user32.dll")] static extern bool GetPointerType(uint pointerId, out int pointerType);
        bool _touchPress;   // el toc actual l'ha començat un WM_POINTERDOWN tàctil (fins al OnMouseUp següent)
        bool _edgeStartBottom;   // (panell principal) el gest ha començat a la vora de baix

        protected override void WndProc(ref Message m)
        {
            // palanques de gas: segueixen el dit des del primer moviment (sense esperar el WM_MOUSEMOVE)
            if (m.Msg == WM_POINTERUPDATE && _pressEl is IOhDraggable th && th.Grabbing)
            {
                long lp = (long)m.LParam;
                th.DragTo(ToPanel(PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)))));
            }
            if (m.Msg == WM_POINTERDOWN || m.Msg == WM_POINTERUP)
            {
                uint id = (uint)((long)m.WParam & 0xFFFF);
                if (GetPointerType(id, out int type) && type == 2 /* PT_TOUCH */)
                {
                    long lp = (long)m.LParam;
                    var pt = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                    if (m.Msg == WM_POINTERDOWN)
                    {
                        EndPress();
                        _touchPress = true;
                        if (ZoomButtonAt(pt) == 0 && CornerBtnAt(pt) == 0 && !_closing && !_opening && !(!_isOverlay && !AnyOverlayOpen && (pt.Y <= EdgePx || pt.Y >= Height - EdgePx)))
                            BeginPress(pt);
                    }
                    else EndPress();
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_btnDrag != 0)
            {
                var old = BtnRect(_btnDrag);
                var np = new Point(Math.Clamp(e.X - _btnDragOff.X, 0, Width - old.Width), Math.Clamp(e.Y - _btnDragOff.Y, 0, Height - old.Height));
                if (_btnDrag == 1) PlusLocation = np; else if (_btnDrag == 2) MinusLocation = np; else if (_btnDrag == 4) AreasLocation = np; else if (_btnDrag == 5) ThLocation = np; else if (_btnDrag == 6) PedLocation = np; else PageLocation = np;
                Invalidate(Rectangle.Inflate(old, 6, 6)); Invalidate(Rectangle.Inflate(BtnRect(_btnDrag), 6, 6));
                if (_ov != null && _ov.Visible) _ov.UpdateOverlayRegion();
                if (_ped != null && _ped.Visible) _ped.UpdateOverlayRegion();
                return;
            }
            if (_modDrag != 0) { ModuleDragTo(e.Location); return; }   // (F12) mòdul FLAP
            // arrossegant una palanca de gas: no es desplaça el panell
            // (amb el dit, el WM_MOUSEMOVE que Windows fabrica arriba endarrerit els primers instants i faria tremolar
            // l'arrossegament endavant i enrere: amb el dit només compta el WM_POINTERUPDATE)
            if (_pressEl is IOhDraggable th && th.Grabbing) { if (!_touchPress) th.DragTo(ToPanel(e.Location)); return; }
            if (!_down || _downNoScroll) return;   // (pedestal) dins del quadrant de gas i el trim, el dit no desplaça mai el pedestal
            int dy = e.Y - _downPt.Y;
            // (Pere 2026-12-03) cal arrossegar més per desplaçar el panell (abans 19 px a 4K, ara 48), i encara més si el dit ha
            // començat sobre un rotatiu (picant-lo, el dit llisca una mica)
            int thr = Math.Max(24, Width / 80);
            if (_pressEl != null && IsRotary(_pressEl.Host ?? _pressEl)) thr = thr * 8 / 5;
            if (_pressEl is OhEcpModule or OhEngModule) thr = thr * 8 / 5;
            if (!_dragging && Math.Abs(dy) > thr) { _dragging = true; EndPress(); }
            if (!_dragging) return;
            double t = _clock.Elapsed.TotalSeconds;
            double ddt = t - _lastMoveT;
            if (ddt > 0.001)
            {
                float v = (float)((e.Y - _lastMoveY) / ddt);
                _velY = _velY * 0.6f + v * 0.4f;
                _lastMoveT = t; _lastMoveY = e.Y;
            }
            // (pedestal) amb el pedestal a dalt de tot, arrossegar avall el fa baixar seguint el dit; en deixar-lo anar,
            // només s'amaga si hi ha intenció clara (veure OnMouseUp); si no, torna a pujar
            if (_isPed && _startAtCut && (dy > 0 || _pulling))
            {
                if (dy > 0) { _pulling = true; ScrollTo(-dy); return; }
                _pulling = false;   // ha tornat per sobre del punt de partida: desplaçament normal
            }
            else if (_isOverlay && !_isPed && _startAtCut && dy < 0) { BeginClose(); return; }
            if (_edgeStart && dy > 0) { _edgeStart = false; _down = false; _dragging = false; OpenOverlayAnimated(); return; }
            if (_edgeStartBottom && dy < 0) { _edgeStartBottom = false; _down = false; _dragging = false; OpenPedAnimated(); return; }
            _pendingScroll = _downScroll - dy;
            _hasPendingScroll = true;
            StartAnim();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_btnDrag != 0) { _btnDrag = 0; ZoomButtonsMoved?.Invoke(); return; }
            if (_modDrag != 0) { EndModuleDrag(); return; }
            if (_cornerBtn != 0)
            {
                int cb = _cornerBtn; _cornerBtn = 0;
                if (CornerBtnAt(e.Location) == cb && Parent is A320OverheadControl cm) cm.CornerClick(cb);
                return;
            }
            if (_btnPressed != 0)
            {
                int b = _btnPressed;
                _btnPressed = 0;
                foreach (var gr in BtnGroups) Invalidate(Rectangle.Inflate(gr, 16, 16)); Invalidate(Rectangle.Inflate(AreasRect, 6, 6)); Invalidate(Rectangle.Inflate(AuxRect, 6, 6));
                if (ZoomButtonAt(e.Location) == b)
                {
                    if (b == 4) CornerClick(4);
                    else if (b == 5) { ThrottleVisible = !ThrottleVisible; ThrottleVisibleChanged?.Invoke(ThrottleVisible); }
                    else if (b == 9) { FlapsVisible = !FlapsVisible; FlapsVisibleChanged?.Invoke(FlapsVisible); }
                    else if (b == 10) { SpeedBrakeVisible = !SpeedBrakeVisible; SpeedBrakeVisibleChanged?.Invoke(SpeedBrakeVisible); }
                    else if (b == 11) { EngVisible = !EngVisible; EngVisibleChanged?.Invoke(EngVisible); }
                    else if (b == 12) { EcpVisible = !EcpVisible; EcpVisibleChanged?.Invoke(EcpVisible); }
                    else if (b == 13) { ParkBrakeVisible = !ParkBrakeVisible; ParkBrakeVisibleChanged?.Invoke(ParkBrakeVisible); }
                    else if (b == 14) { Rmp1Visible = !Rmp1Visible; Rmp1VisibleChanged?.Invoke(Rmp1Visible); }
                    else if (b == 15) { Rmp2Visible = !Rmp2Visible; Rmp2VisibleChanged?.Invoke(Rmp2Visible); }
                    else if (b == 3) ToggleOverlay();
                    else if (b == 6) TogglePed();
                    else if (b == 7) ToggleMcduMod();
                    else if (b == 8) CornerClick(8);
                    else if (ZoomTarget is A320OverheadControl zt) { zt.SetZoom(zt._zoom + (b == 1 ? 10 : -10)); InvalidateButtons(); }
                }
                return;
            }
            if (!_down) return;
            _down = false;
            EndPress();
            _touchPress = false;
            if (_dragging && _pulling)
            {
                // (pedestal estirat avall) s'amaga si s'ha baixat més d'un 30% de l'alçada, o amb una estirada ràpida
                // avall d'almenys un 8%; si no, torna a pujar al seu lloc
                _pulling = false; _dragging = false;
                bool recentP = _clock.Elapsed.TotalSeconds - _lastMoveT < 0.08;
                int pulled = -_scrollY;
                if (pulled > Height * 0.30f || (recentP && _velY > Height * 1.5f && pulled > Height * 0.08f)) BeginClose();
                else { _opening = true; _flingV = 0; StartAnim(); }
                return;
            }
            if (_dragging)
            {
                bool recent = _clock.Elapsed.TotalSeconds - _lastMoveT < 0.08;
                if (recent && Math.Abs(_velY) > 300) { _flingV = _velY; StartAnim(); }
                return;
            }
            TapAt(e.Location);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ScrollTo(_scrollY - e.Delta * Math.Max(1, Height / 12) / 120);
        }

        PointF ToPanel(Point pt) => new((pt.X - _offX) / _s + CurShiftX, (pt.Y - _offY + _scrollY) / _s + CurShift);

        OhElement? ElementAt(Point pt, out PointF p)
        {
            p = ToPanel(pt);
            for (int i = _els.Count - 1; i >= 0; i--)
            {
                if (_els[i].HitTest(p)) return _els[i];
                // (Pere 2026-12-14) la planxa d'un mòdul atura el toc: el que hi ha a sota (p.ex. les tecles del DCDU sota
                // l'ECAM CP) no es veu i no s'ha de poder tocar
                if (_els[i] is IOhModule { IsShown: true } m && m.Solid.Contains(p)) return null;
            }
            return null;
        }

        /// <summary>Treu del dibuix de les àrees de <paramref name="el"/> el que tapen els mòduls de sobre. Cal g.Restore(retorn).</summary>
        GraphicsState ClipUnderModules(Graphics g, OhElement el)
        {
            var st = g.Save();
            for (int i = _els.Count - 1; i >= 0 && !ReferenceEquals(_els[i], el); i--)
                if (_els[i] is IOhModule { IsShown: true } m) g.ExcludeClip(Rectangle.Round(ZoneToScreen(m.Solid)));
            return st;
        }

        void TapAt(Point pt)
        {
            if (!EnsureBitmap()) return;
            if (ElementAt(pt, out var p) is OhElement te) { te.Tap(p); TouchKnobZones(te); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // (2026-12-24) arribat enmig d'un dibuix (vegeu _liveDraw): es fa quan s'acaba
            if (_liveDraw > 0)
            {
                if (!_resizeLater && IsHandleCreated)
                {
                    _resizeLater = true;
                    BeginInvoke(new Action(() => { _resizeLater = false; if (!IsDisposed) OnResize(EventArgs.Empty); }));
                }
                return;
            }
            if (_ov != null) _ov.Bounds = ClientRectangle;
            if (_ped != null) _ped.Bounds = ClientRectangle;
            if (_bmp != null && _bmp.Width != ContentWidth) ReleaseCache();
            _offY = _isOverlay ? 0 : Math.Max(0, Height - _contentH);
            ClampScroll();
            Invalidate();
            if (_isMcduMod && Visible && EnsureBitmap()) UpdateOverlayRegion();
            if (!_isOverlay) LayoutMcduMod();
            if (!_isOverlay) HolesChanged?.Invoke();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // la capa overhead conserva el dibuix en amagar-se (tornar-la a obrir és immediat); el panell principal,
            // en sortir del mode A320, allibera el seu i el de la capa
            if (!Visible && !_isOverlay) { ReleaseCache(); _ov?.ReleaseCache(); _ped?.ReleaseCache(); }
            if (_isOverlay && Visible) UpdateOverlayRegion();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { ReleaseCache(); _anim.Dispose(); FreeShadowSurface(); }
            base.Dispose(disposing);
        }

        // ═════════════════════════════════════ MAQUETACIÓ ═════════════════════════════════════

        static readonly Color G = Oh.SilkGreen;
        static readonly float[] TempAngles = { -120, -90, -60, -30, 0, 30, 60, 90, 120 };
        static readonly float[] TempAnglesWide = Enumerable.Range(0, 9).Select(k => -135f + 33.75f * k).ToArray();

        T Add<T>(T el) where T : OhElement
        {
            Register(el);
            _els.Add(el);
            return el;
        }

        void Register(OhElement el)
        {
            el.Owner = this;
            _byId[el.Id] = el;
            if (el is OhGuard g) Register(g.Inner);
        }

        // overhead: visos DZUS un 50% més grans i cantonades de radi 2,5 (la meitat)
        void Panel(float x, float y, float w, float h) => _silk.Add(new OhPanel(new RectangleF(x, y, w, h), true, 70f, 1.5f, 2.5f));
        // Escala de serigrafia i interruptors. EXT LT i AIR COND ja tenen les mides finals (escala 1);
        // la resta de l'overhead s'iguala proporcionalment amb TextScale.
        const float TextScale = 1.22f;
        // Mida patró dels interruptors (la d'EXT LT): la resta de l'overhead la segueix
        const float ExtToggleSize = 14.5f;
        float _ls = TextScale;
        void L(string t, float x, float y, float size = 6.5f, bool bold = true) => _silk.Add(new OhLabel(t, x, y, size * _ls, Oh.Silk, bold));
        void VT(string t, float x, float y, float size = 10f) => _silk.Add(new OhVText(t, x, y, size * _ls));
        void Box(string t, float x, float y, float size = 6.5f) => _silk.Add(new OhBoxLabel(t, x, y, size * _ls, Oh.Silk) { Fill = !FenixOvhd });
        void Title(string t, float cx, float y, float x0, float x1, float size = 9.5f) => _silk.Add(new OhTitle(t, cx, y, x0, x1, size * _ls));
        void Arrow(float x, float y, float dir) => _silk.Add(new OhArrow(x, y, dir, 4.2f, G));
        void Groove(float x0, float y0, float x1, float y1) => _silk.Add(new OhGroove(x0, y0, x1, y1));
        /// <summary>Etiqueta blanca dins un "⊓" verd (línia a dalt i laterals avall), com GND HP / APU BLEED.</summary>
        void GreenBracket(string t, float cx, float top, float halfW)
        {
            Ln(cx - halfW, top + 11, cx - halfW, top, cx + halfW, top, cx + halfW, top + 11);
            L(t, cx, top + 6.5f, 6.5f);
        }

        void Ln(params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            _silk.Add(new OhLine(G, 2.6f, pts));
        }
        /// <summary>Línia verda de gruix triat (Fenix AIR COND: gruixudes 2,9 i primes 1,4, mesurades de la captura).</summary>
        void LnW(float w, params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            _silk.Add(new OhLine(G, w, pts));
        }
        void WLn(params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            _silk.Add(new OhLine(Oh.Silk, 1.1f, pts));
        }

        OhPushButton MakePB(string id, float cx, float top, string upper, string lower, float w = 44, float h = 40, bool momentary = false) =>
            new(id, new RectangleF(cx - w / 2, top, w, h), upper, lower, momentary);

        OhPushButton PB(string id, float cx, float top, string upper, string lower, float w = 44, float h = 40, bool momentary = false) =>
            Add(MakePB(id, cx, top, upper, lower, w, h, momentary));

        OhGuard Guarded(OhElement inner, Color col, int centerAlpha) => Add(new OhGuard(inner, col, centerAlpha));
        OhGuard RedGuard(string id, float cx, float top, string up, string lo, float w = 44, float h = 44, bool mom = false) =>
            Guarded(MakePB(id, cx, top, up, lo, w, h, mom), Oh.GuardRed, 235);
        /// <summary>
        /// (Pere 2026-12-07, ToLiss com el Fenix) tapa vermella amb polsador rodó dins un allotjament negre rectangular,
        /// en lloc de polsador quadrat
        /// </summary>
        OhGuard RedRoundGuard(string id, float cx, float top, float w, float h)
        {
            var box = new RectangleF(cx - w / 2f, top, w, h);
            var gd = Guarded(new OhRoundButton(id, cx, top + h / 2f, Math.Min(13f, w / 2f - 5f)) { DarkKey = true, Ring = true, Housing = box }, Oh.GuardRed, 235);
            gd.Cover = box;
            return gd;
        }
        /// <summary>Tapa grisa. Fenix (Pere 2026-12-05): totes les transparents porten creu (reixa); solid = opaca, sense creu
        /// (EMER GEN TEST).</summary>
        OhGuard GrayGuard(string id, float cx, float top, string up, string lo, float w = 44, float h = 44, bool mom = false, bool solid = false)
        {
            bool grid = FenixOvhd && !solid;
            var gd = Guarded(MakePB(id, cx, top, up, lo, w, h, mom), FenixOvhd ? FenixGuard : Oh.GuardGray, grid ? 40 : 225);
            gd.Grid = grid;
            return gd;
        }

        /// <summary>
        /// (PROPOSTA, Pere 2026-12-04) Overhead del Fenix (A320 ceo): de moment només el fa servir l'eina de renderitzar per a
        /// la pàgina de comparació; l'app no l'activa. Canvis de la part de baix respecte del de l'app: HIGH ALT LANDING, CALLS
        /// ALL, CTR TK PUMP 1/2, COMMERCIAL + GALY &amp; CAB, NO SMOKING, CARGO HEAT, FLT CTL 2 sota el buit i tapes fosques.
        /// </summary>
        internal static bool FenixOvhd;
        /// <summary>
        /// (PROPOSTA, Pere 2026-12-05) Variant de la proposta per simulador, només amb FenixOvhd: 0 = Fenix, 1 = FBW (A32NX,
        /// neo: PA + COCKPIT DOOR VIDEO junts, sense CKPT DOOR ni RMP, CARGO VENT, DISCH amb tapa, N1 MODE), 2 = ToLiss
        /// (ADIRS amb pantalla i teclat, RMP, CARGO HEAT FWD + AFT, DISCH amb tapa, N1 MODE). Un canvi d'un no toca els altres.
        /// </summary>
        internal static int OvhdSim;
        /// <summary>(Fenix, Pere 2026-12-06) polsadors que a l'avió no queden enclavats: amb simulador tornen de seguida (ho omple el Form1).</summary>
        internal static readonly HashSet<string> FenixShortPress = new();
        /// <summary>(FBW, Pere 2026-12-06) el mateix per al FBW, i tapes que el FBW confirma (amb variable coneguda; ho omple el Form1).</summary>
        internal static readonly HashSet<string> FbwShortPress = new(), FbwSimGuards = new();
        /// <summary>(ToLiss, 2026-12-06) el mateix per al ToLiss, tapes que el ToLiss confirma, botons rodons mantinguts i polsadors només llum (ho omple XPlaneLink).</summary>
        internal static readonly HashSet<string> TolShortPress = new(), TolSimGuards = new(), TolHold = new(), TolLightOnly = new();
        /// <summary>(FlightFactor A320, 2026-12-07) el mateix per al FF (ho omple XPlaneLink.Ff.cs).</summary>
        internal static readonly HashSet<string> FfShortPress = new(), FfSimGuards = new(), FfHold = new(), FfLightOnly = new();
        /// <summary>(A320neo v2 de l'MSFS, 2026-12-08) el mateix per al v2: polsadors que tornen de seguida i només llum (ho omple Form1.A320Ini.cs).</summary>
        internal static readonly HashSet<string> IniShortPress = new(), IniLightOnly = new(), IniSimGuards = new();
        internal bool ShortPress(string id) => (OvhdSim == 0 && FenixShortPress.Contains(id)) || (OvhdSim == 1 && FbwShortPress.Contains(id)) || (OvhdSim == 2 && TolShortPress.Contains(id))
                                               || (OvhdSim == 3 && FfShortPress.Contains(id)) || (OvhdSim == 4 && IniShortPress.Contains(id));
        /// <summary>Overhead del FBW (1) i de l'A320neo v2 de l'MSFS (4: el del FBW amb CALLS sense ALL, NO SMOKING i sense CARGO VENT).</summary>
        static bool FbwOv => FenixOvhd && OvhdSim is 1 or 4;
        static bool IniOv => FenixOvhd && OvhdSim == 4;
        /// <summary>Overhead del ToLiss (2) i del FlightFactor (3, el mateix que el del ToLiss sense FWD ISOL VALVE, pom FWD ni DUAL COOLING).</summary>
        static bool TolOv => FenixOvhd && (OvhdSim == 2 || OvhdSim == 3);
        static bool FfOv => FenixOvhd && OvhdSim == 3;
        static bool FenixOnly => FenixOvhd && OvhdSim == 0;
        /// <summary>(Proposta Fenix) motor IAE: el mòdul ENG porta també N1 MODE 1 i 2 (captura del Pere, 2026-12-05).</summary>
        internal static bool OvhdIae;
        /// <summary>(Proposta ToLiss) motor Pratt & Whitney (lliurea PWG): el mòdul ENG porta també DUAL COOLING (captura del Pere, 2026-12-05).</summary>
        internal static bool OvhdPwg;
        static readonly Color FenixGuard = Color.FromArgb(58, 62, 68);
        OhGuard FrameGuard(string id, float cx, float top, string up, string lo, float w = 40, float h = 44)
        {
            var gd = Guarded(MakePB(id, cx, top, up, lo, w, h), Oh.GuardRed, 40);
            gd.Grid = FenixOvhd;   // (Fenix: tapa de reixa, amb creu)
            return gd;
        }
        /// <summary>(Fenix) tapa fosca de reixa: RAM AIR i DITCHING.</summary>
        OhGuard FenixGridGuard(string id, float cx, float top, string up, string lo, float w, float h)
        {
            var gd = Guarded(MakePB(id, cx, top, up, lo, w, h), FenixGuard, 40);
            gd.Grid = true;
            return gd;
        }
        /// <summary>(Fenix) "⊓" verd prim per sobre de l'etiqueta (ENG 1 BLEED, GND HP, GEN1...).</summary>
        void FenixBracket(string t, float cx, float top, float halfW, float labelDy = 7f, float size = 6.5f, float leg = 3.5f)
        {
            _silk.Add(new OhLine(G, 1.5f, new[] { new PointF(cx - halfW, top + leg), new PointF(cx - halfW, top), new PointF(cx + halfW, top), new PointF(cx + halfW, top + leg) }));
            L(t, cx, top + labelDy, size);
        }
        void FenixScrew(float x, float y) => _silk.Add(new OhScrewSilk(x, y, 3.8f));
        /// <summary>(Fenix) títol gran sense ratlles a banda i banda.</summary>
        void FenixTitle(string t, float x, float y) => _silk.Add(new OhLabel(t, x, y, TolOv ? 10f : 13.4f, Oh.Silk, true));   // (ToLiss: títols més petits, com a la captura)
        static readonly Color FenixSegCol = Color.FromArgb(214, 220, 226);

        OhKnob Knob(string id, float cx, float cy, float r, int index, float[] angles, KnobStyle style = KnobStyle.Pointer) =>
            Add(new OhKnob(id, cx, cy, r, index, angles, style));
        OhKnob TempKnob(string id, float cx, float cy, float r = 22)
        {
            _silk.Add(new OhDial(cx, cy, r + 2.5f, TempAngles, null, 5f));
            return Knob(id, cx, cy, r, 4, TempAngles);
        }
        OhToggle Tog(string id, float cx, float cy, int n, int index, bool paddle = false, float size = 10f, bool spring = false) =>
            // Tots els interruptors de palanca/pala de l'overhead tenen la mida d'EXT LT (patró)
            Add(new OhToggle(id, cx, cy, n, index, paddle ? ToggleStyle.Paddle : ToggleStyle.Bat, ExtToggleSize) { SpringToCenter = spring });
        OhToggle TogS(string id, float cx, float cy, int n, int index, ToggleStyle style, float size) =>
            Add(new OhToggle(id, cx, cy, n, index, style, size));
        OhRoundButton Round(string id, float cx, float cy, float r) => Add(new OhRoundButton(id, cx, cy, r));
        /// <summary>Polsador rodó de l'overhead de baix (Fenix: tecla rodona fosca dins el forat, com les del pedestal).</summary>
        OhRoundButton RoundF(string id, float cx, float cy, float r) => Add(new OhRoundButton(id, cx, cy, r) { DarkKey = FenixOvhd, Ring = FenixOvhd });
        OhSeg7 Seg(string id, float x, float y, float w, float h, string text, int cells, string suffix = "") =>
            Add(new OhSeg7(id, new RectangleF(x, y, w, h), text, cells, suffix));
        OhKey Key(string id, float x, float y, float w, float h, string label) => Add(new OhKey(id, new RectangleF(x, y, w, h), label));
        OhVolKnob Vol(string id, float cx, float cy, float r) => Add(new OhVolKnob(id, cx, cy, r));

        void Build()
        {
            // (Pere 2026-12-05) l'overhead nou (FenixOvhd) només canvia la pàgina 0: el pedestal, la MCDU i el panell principal
            // es fan sempre com fins ara (les peces comunes, p.ex. GrayGuard o Box, miren FenixOvhd)
            bool newOv = FenixOvhd;
            try { FenixOvhd = false; BuildPages(newOv); }
            finally { FenixOvhd = newOv; }
        }

        /// <summary>
        /// (Pere 2026-12-05) Tria l'overhead nou segons l'avió carregat: sim 0 = Fenix, 1 = FBW, 2 = ToLiss; iae = Fenix amb motor
        /// IAE (ENG amb N1 MODE); pwg = ToLiss amb motor Pratt &amp; Whitney (ENG amb DUAL COOLING). true si ha canviat (cal
        /// RebuildOverlay).
        /// </summary>
        public static bool SetOvhdVariant(int sim, bool iae, bool pwg)
        {
            sim = Math.Clamp(sim, 0, 4);
            if (FenixOvhd && OvhdSim == sim && OvhdIae == iae && OvhdPwg == pwg) return false;
            FenixOvhd = true; OvhdSim = sim; OvhdIae = iae; OvhdPwg = pwg;
            return true;
        }

        /// <summary>(panell principal) Torna a fer la capa overhead amb la variant actual (SetOvhdVariant), amb el mateix zoom.</summary>
        public void RebuildOverlay()
        {
            if (_isOverlay || _ov == null) return;
            var old = _ov;
            bool open = OverlayOpen, sd = old.SimDriven;
            int zoom = old._zoom;
            _ov = null;
            Controls.Remove(old);
            old.Dispose();
            CreateOverlay();
            if (_ov != null)
            {
                _ov._zoom = zoom;
                _ov.SimDriven = sd;
                if (open) _ov.OpenAtCut();
            }
            InvalidateButtons();
            HolesChanged?.Invoke();
        }

        void BuildPages(bool newOv)
        {
            // mòdul MCDU del panell principal: només la pàgina 3 (la MCDU esquerra del pedestal, sencera)
            if (_isMcduMod)
            {
                _page = 3;
                _pages[3].Shift = 30f * PedK;
                _pages[3].LH = McduUnitLH;
                _pages[3].Frame = McduModFrame;
                _ls = 1f;
                BuildPedestal(mcduOnly: true);
                // (Pere 2026-12-04) creu de tancar a la cantonada de dalt a la dreta, com els mòduls del pedestal, i de la
                // mateixa mida a la pantalla que les del panell principal
                var mcduBox = new[] { new OhFixedModule(RectangleF.FromLTRB(McduModFrame.Min(p => p.X), McduModFrame.Min(p => p.Y),
                                                                            McduModFrame.Max(p => p.X), McduModFrame.Max(p => p.Y))) };
                Add(new OhModuleCloser("MCDU_MOD_CLOSE", () => mcduBox,
                    _ => BeginInvoke(new Action(() => { if (Parent is A320OverheadControl pm && pm.McduModOpen) pm.ToggleMcduMod(); })),
                    () => Parent is A320OverheadControl pm && pm._s > 0 && Width > 0 ? pm._s / (Width / McduUnitLW) : 1f) { Z = 1000 });
                _els = _els.OrderBy(e => e.Z).ToList(); AutoZones();
                _pages[3].Visited = true;
                return;
            }
            // capa pedestal: només la pàgina 2
            if (_isPed)
            {
                _page = 2;
                _pages[2].LH = PedLH;
                _pages[2].Frame = PedFramePoly;
                // el marc del pedestal (27,6..1217,4) es mostra amb la mateixa amplada que el de l'overhead (12..1238):
                // tot el pedestal un 3% més gran (sense deformar) i desplaçat
                _pages[2].A = PedA;
                _pages[2].ShiftX = PedShiftX;
                _ls = 1f;
                BuildPedestal();
                _els = _els.OrderBy(e => e.Z).ToList(); AutoZones();
                _pages[2].Visited = true;
                return;
            }
            // pàgina 0: overhead
            _page = 0;
            _pages[0].LH = LH;
            _pages[0].Frame = FramePoly;
            _ls = TextScale;
            FenixOvhd = newOv;
            BuildLeft();
            BuildCenter();
            BuildRight();
            // (Fenix) tapes i polsadors de FIRE: amb simulador, es mouen quan l'avió ho confirma (regla d'or)
            if (newOv)
                foreach (var e in _els)
                {
                    // polsadors i palanques de l'overhead nou (els tres avions): estil propi (Pere 2026-12-05)
                    if (e is OhPushButton opb) opb.OvNew = true;
                    else if (e is OhGuard { Inner: OhPushButton gpb }) gpb.OvNew = true;
                    else if (e is OhRoundButton orb) orb.OvNew = true;
                    else if (e is OhGuard { Inner: OhRoundButton grb }) grb.OvNew = true;
                    if (e is OhToggle otg && otg.Style != ToggleStyle.LeverLock) otg.Angled = true;
                    if (e is OhGuard og) og.OpenDeg = 85f;   // (Pere 2026-12-06: oberta 85°; abans 110°, 70° i 100°)
                    if (OvhdSim == 4)
                    {
                        // (A320neo v2, 2026-12-08) polsadors rodons mantinguts (INI_Push_Held): DOWN / UP; tapes només a l'app
                        // (el v2 no les publica); polsadors només llum: mai enfonsats i tocar-los no fa res
                        if (e is OhRoundButton { Id: "ENG1_FIRE_TEST" or "ENG2_FIRE_TEST" or "APU_FIRE_TEST" or "CARGO_SMOKE_TEST" or "RCDR_CVR_TEST"
                                or "RCDR_CVR_ERASE" or "CALLS_MECH" or "CALLS_FWD" or "CALLS_AFT" or "EVAC_HORN_SHUTOFF" } ib) ib.Hold = true;
                        if (e is OhToggle { Id: "PRESS_MAN_VS_CTL" } ivs) ivs.SpringHold = true;
                        // (Pere 2026-12-08) tapes que el v2 publica (L:__x_State): es mouen quan el v2 ho confirma (regla d'or)
                        if (e is OhGuard ig && IniSimGuards.Contains(ig.Inner.Id)) { ig.SimConfirmed = true; if (ig.Inner is OhFireButton igf) igf.SimConfirmed = true; }
                        if (e is OhPushButton isg && (IniLightOnly.Contains(isg.Id)
                                || isg.Id is "SIGNS_EMER_EXIT_LT_PB" or "EMER_RAT_EMER_GEN" or "OXY_PASSENGER" or "CARGO_SMOKE_FWD" or "CARGO_SMOKE_AFT"))
                        { isg.MakeMomentary(); isg.NoTap = true; }
                        if (e is OhPushButton { Id: "ELEC_EXT_PWR" } iep) iep.MakeMomentary();   // (Pere 2026-12-09: momentani al VC del v2)
                        if ((e as OhPushButton ?? (e as OhGuard)?.Inner as OhPushButton) is OhPushButton ipb) IniPbLook(ipb);
                        if (e is OhAcpKey { Id: "ACP_PA" } ipa) ipa.NoBars = true;
                        if (e is OhLitText { Id: "ADIRS_ON_BAT" } iob) iob.Col = Oh.Red;
                        if (e is OhSeg7 { Id: "ELEC_BAT1_V" or "ELEC_BAT2_V" } ibv) ibv.Col = Color.FromArgb(255, 190, 50);
                        continue;
                    }
                    if (OvhdSim == 1)
                    {
                        // (FBW, Pere 2026-12-06) polsadors rodons que el FBW vol mantinguts (FBW_Push_Held): DOWN / UP; tapes i FIRE
                        // amb variable coneguda: es mouen quan el FBW ho confirma (regla d'or)
                        if (e is OhRoundButton { Id: "ENG1_FIRE_TEST" or "ENG2_FIRE_TEST" or "APU_FIRE_TEST" or "CARGO_SMOKE_TEST" or "RCDR_CVR_TEST"
                                or "CALLS_MECH" or "CALLS_ALL" or "CALLS_FWD" or "CALLS_AFT" or "RAIN_RPLNT_1" or "RAIN_RPLNT_2" } hb) hb.Hold = true;
                        if (e is OhGuard fg && FbwSimGuards.Contains(fg.Inner.Id)) { fg.SimConfirmed = true; if (fg.Inner is OhFireButton ff) ff.SimConfirmed = true; }
                        if (e is OhToggle { Id: "PRESS_MAN_VS_CTL" } mvs) mvs.SpringHold = true;   // (es manté amb el dit)
                        // (només llum al FBW: mai enfonsats i tocar-los no fa res)
                        if (e is OhPushButton { Id: "SIGNS_EMER_EXIT_LT_PB" or "EMER_RAT_EMER_GEN" or "OXY_PASSENGER" or "CARGO_SMOKE_FWD" or "CARGO_SMOKE_AFT" } sgn)
                        { sgn.MakeMomentary(); sgn.NoTap = true; }
                        if (e is OhSeg7 { Id: "ELEC_BAT1_V" or "ELEC_BAT2_V" } fbv) fbv.Col = null;   // (taronja, com a la cabina del FBW)
                        if (e is OhPushButton { Id: "PA_SYS" or "CARGO_AFT_ISOL_VALVE_2" } fdm) { fdm.MakeMomentary(); fdm.NoTap = true; }   // (DUMMY_BUTTON al FBW)
                        if ((e as OhPushButton ?? (e as OhGuard)?.Inner as OhPushButton) is OhPushButton fwb) FbwPbLook(fwb);
                        continue;
                    }
                    if (OvhdSim is 2 or 3)
                    {
                        // (ToLiss, 2026-12-06) el mateix que el FBW amb les llistes del ToLiss (XPlaneLink.TolissOvhd.cs); FF (3) amb les seves
                        var hold = OvhdSim == 3 ? FfHold : TolHold; var sgd = OvhdSim == 3 ? FfSimGuards : TolSimGuards; var lo = OvhdSim == 3 ? FfLightOnly : TolLightOnly;
                        if (e is OhRoundButton trb && hold.Contains(trb.Id)) trb.Hold = true;
                        if (e is OhGuard { Inner: OhRoundButton tgr } && hold.Contains(tgr.Id)) tgr.Hold = true;   // (també els de dins d'una tapa)
                        if (e is OhGuard tg && sgd.Contains(tg.Inner.Id)) { tg.SimConfirmed = true; if (tg.Inner is OhFireButton tf) tf.SimConfirmed = true; }
                        if (e is OhPushButton tpb && lo.Contains(tpb.Id)) { tpb.MakeMomentary(); tpb.NoTap = true; }
                        if (e is OhToggle { Id: "PRESS_MAN_VS_CTL" } tvs) tvs.SpringHold = true;   // (HOLD:n / RELEASE: CabVSUp / CabVSDown mantinguts)
                        if (e is OhGuard tcg) tcg.TallClose = true;   // (Pere 2026-12-07: zona per tancar la tapa 3 vegades més alta, només cap amunt)
                        continue;
                    }
                    if (OvhdSim != 0) continue;
                    if (e is OhToggle { Id: "PRESS_MAN_VS_CTL" } fvs) fvs.SpringHold = true;   // (Pere 2026-12-13: es manté amb el dit, com als altres)
                    // (Fenix, Pere 2026-12-06) BUS TIE i Y ELEC PUMP momentanis; ON blancs; TEST dels FIRE es mantenen premuts
                    if ((e as OhPushButton ?? (e as OhGuard)?.Inner as OhPushButton) is OhPushButton fpb)
                    {
                        if (fpb.Id is "ELEC_BUS_TIE" or "HYD_YELLOW_ELEC_PUMP") fpb.MakeMomentary();
                        if (fpb.Id is "AIRCOND_RAM_AIR" or "GPWS_LDG_FLAP3" or "FUEL_XFEED" or "HYD_YELLOW_ELEC_PUMP") fpb.LowerColor = Oh.White;
                    }
                    if (e is OhRoundButton { Id: "ENG1_FIRE_TEST" or "ENG2_FIRE_TEST" or "APU_FIRE_TEST" } ftb) ftb.Hold = true;
                    if (e is OhGuard g) { g.SimConfirmed = true; if (g.Inner is OhFireButton gf) gf.SimConfirmed = true; }
                    else if (e is OhFireButton fb) fb.SimConfirmed = true;
                    else if (e is OhToggle { SideGuard: not null } sg) sg.GuardSimConfirmed = true;
                }
            FenixOvhd = false;
            _els = _els.OrderBy(e => e.Z).ToList(); AutoZones();
            // pàgina 1: panell principal
            _page = 1;
            _pages[1].LH = MainLH;
            _pages[1].Shift = MainTopCut;
            _pages[1].Frame = MainFramePoly;
            _ls = 1f;
            BuildMain();
            _els = _els.OrderBy(e => e.Z).ToList(); AutoZones();
            _page = 0;
            _pages[0].Visited = true;
        }

        /// <summary>
        /// (A320neo v2, 2026-12-14) Polsadors de l'overhead com la cabina, mirats un per un a l'MSFS 2024 (prement-los i amb la prova de
        /// llums): els que al v2 no queden enfonsats (al codi de l'avió no tenen DOWN_STATE_CODE) i els textos i colors de les llegendes.
        /// </summary>
        static void IniPbLook(OhPushButton b)
        {
            if (b.Id is "ADIRS_IR1" or "ADIRS_IR2" or "ADIRS_IR3" or "ADIRS_ADR1" or "ADIRS_ADR2" or "ADIRS_ADR3" or "OXY_CREW_SUPPLY" or "FUEL_XFEED"
                or "ANTI_ICE_WING" or "ANTI_ICE_ENG1" or "ANTI_ICE_ENG2" or "PROBE_WINDOW_HEAT" or "PRESS_MODE_SEL" or "ENG_MAN_START1" or "ENG_MAN_START2"
                or "AIRCOND_RAM_AIR" or "PRESS_DITCHING" or "EVAC_COMMAND" or "RCDR_GND_CTL") b.MakeMomentary();
            switch (b.Id)
            {
                case "HYD_YELLOW_ELEC_PUMP": case "FUEL_XFEED": case "GPWS_LDG_FLAP3": case "EVAC_COMMAND": case "AIRCOND_RAM_AIR": case "PRESS_DITCHING":
                    b.LowerColor = Oh.White; break;
                case "CALLS_EMER": b.UpperColor = Oh.Red; b.LowerColor = Oh.White; break;
                case "EMER_GEN1_LINE": b.UpperColor = Oh.Red; break;
                case "ELEC_COMMERCIAL": b.Upper = "••"; b.UpperColor = Oh.White; break;
                case "SIGNS_EMER_EXIT_LT_PB": b.Upper = ""; b.LowerColor = Oh.Red; b.LowerBoxed = false; break;
                case "PA_SYS": b.Upper = "IN USE"; b.UpperColor = Oh.Blue; break;
                case "CARGO_SMOKE_FWD": case "CARGO_SMOKE_AFT": b.UpperColor = Oh.Red; b.Lower = "SQUIB"; b.LowerColor = Oh.White; break;
                case "ENG1_AGENT1": case "ENG1_AGENT2": case "ENG2_AGENT1": case "ENG2_AGENT2": case "APU_AGENT": b.LowerBoxed = true; break;
            }
        }

        /// <summary>(FBW, 2026-12-14) Textos i colors de les llegendes com la cabina 3D, mirats un per un amb la prova de llums a l'MSFS 2024.</summary>
        static void FbwPbLook(OhPushButton b)
        {
            switch (b.Id)
            {
                case "HYD_YELLOW_ELEC_PUMP": case "FUEL_XFEED": case "GPWS_LDG_FLAP3": case "EVAC_COMMAND": case "AIRCOND_RAM_AIR":
                case "PRESS_DITCHING": case "CALLS_EMER": b.LowerColor = Oh.White; break;
                case "EMER_RAT_EMER_GEN": case "CARGO_SMOKE_FWD": case "CARGO_SMOKE_AFT": b.UpperColor = Oh.Red; break;
                case "ELEC_COMMERCIAL": b.Upper = "••"; b.UpperColor = Oh.White; break;
                case "SIGNS_EMER_EXIT_LT_PB": b.LowerColor = Oh.Amber; b.LowerBoxed = false; break;
                case "ENG1_AGENT1": case "ENG1_AGENT2": case "ENG2_AGENT1": case "ENG2_AGENT2": case "APU_AGENT": b.LowerBoxed = true; break;
            }
        }

        // ───────────────────────────── Columna esquerra ─────────────────────────────
        void BuildLeft()
        {
            if (TolOv)
            {
                // (ToLiss, captures HD del Pere 2026-12-05: panell de dalt sense PA, només un forat fosc on hi hauria el
                //  COCKPIT DOOR VIDEO; l'ADIRS just a sota, els ADR en un panell a part, i el panell buit abans del FLT CTL)
                Panel(26, 14, 282, 94);
                if (FfOv)
                {
                    // (FF, Pere 2026-12-10) PA i COCKPIT DOOR VIDEO amb un separador, com la VC; al FF no funcionen: polsadors
                    // negres sense llegenda que no fan res
                    L("PA", 140, 32, 11f);
                    PB("PA_SYS", 140, 50, "", "");
                    WLn(223, 24, 223, 98);
                    L("COCKPIT", 253, 30, 7f); L("DOOR VIDEO", 253, 39, 7f);
                    PB("COCKPIT_DOOR_VIDEO", 253, 50, "", "");
                }
                else _silk.Add(new OhDarkWindow(new RectangleF(233, 60, 40, 41)));
                FenixScrew(51, 91); FenixScrew(282, 44);
                Panel(26, 114, 282, 194); Panel(26, 314, 282, 72); Panel(26, 392, 282, 70);
                FenixScrew(270, 415);
                BuildTolissAdirs();
                goto FltCtl1;
            }
            if (FenixOnly)
            {
                // (Pere 2026-12-05, captura del Fenix) el COCKPIT DOOR VIDEO és al panell just a sobre de l'ADIRS; a dalt, un panell buit
                Panel(26, 14, 282, 88);
                Panel(26, 108, 282, 86);
                BuildFenixDoorVideo(26 - 946, 108 - 357);
                goto Adirs;
            }
            Panel(26, 14, 282, 112);
            if (FbwOv)
            {
                // (FBW: el PA i el COCKPIT DOOR VIDEO al mateix panell, amb un separador)
                L("PA", 140, 32, 11f);
                PB("PA_SYS", 140, 50, "SYS ON", "••").UpperColor = Oh.Green;
                WLn(223, 24, 223, 116);
                L("COCKPIT", 253, 30, 7f); L("DOOR VIDEO", 253, 39, 7f);
                PB("COCKPIT_DOOR_VIDEO", 253, 50, "••", "OFF");
            }
            else
            {
            L("PA", 167, 32, 11f);
            PB("PA_SYS", 167, 50, "SYS ON", "••").UpperColor = Oh.Green;
            }

            Panel(26, 132, 282, 62);

            // ADIRS
            Adirs:
            Panel(26, 200, 282, 262);
            if (FenixOvhd) BuildFenixAdirs(); else {
            L("ADIRS", 167, 214, 11f);
            _silk.Add(new OhDarkWindow(new RectangleF(144, 224, 46, 15)));
            float[] irx = { 82, 166, 250 };
            string[] ir = { "IR1", "IR3", "IR2" }, adr = { "ADR1", "ADR3", "ADR2" };
            float[] modeAng = { -60, 0, 60 };
            for (int i = 0; i < 3; i++)
            {
                float x = irx[i];
                L(ir[i], x, 255, 7f);
                PB("ADIRS_" + ir[i], x, 263, "FAULT", "ALIGN");
                L("OFF", x - 30, 326, 6f); L("NAV", x, 318, 6f); L("ATT", x + 30, 326, 6f);
                _silk.Add(new OhDial(x, 352, 25, modeAng, null, 5f));
                Knob("ADIRS_" + ir[i] + "_MODE", x, 352, 22, 0, modeAng);
                L(adr[i], x, 386, 6.5f);
                PB("ADIRS_" + adr[i], x, 395, "FAULT", "OFF");
            }
            }

            // FLT CTL 1
            FltCtl1:
            Panel(26, 468, 282, 88);
            L("FLT CTL", 196, 479, 10f);
            L("ELAC 1", 140, 491); L("SEC 1", 196, 491); L("FAC 1", 252, 491);
            PB("FLTCTL_ELAC1", 140, 500, "FAULT", "OFF");
            PB("FLTCTL_SEC1", 196, 500, "FAULT", "OFF");
            PB("FLTCTL_FAC1", 252, 500, "FAULT", "OFF");

            // Panell inferior esquerre (EVAC, EMER ELEC, GPWS, RCDR, OXYGEN, CALLS, WIPER)
            _silk.Add(new OhPanel(new PointF[] { new(26, 562), new(308, 562), new(308, 1248), new(26, 1098) },
                                  new PointF[] { new(32.9f, 582), new(301.1f, 582), new(32.9f, 1078), new(301.1f, 1228) }, true, 1.5f, 2.5f));
            L("COMMAND", 131, 573, 6f); L("EVAC", 195, 573, 9f); L("HORN SHUT OFF", 195, 586, 5.5f); L("CAPT & PURS", 262, 581, 6f);
            GrayGuard("EVAC_COMMAND", 131, 586, "EVAC", "ON", 44, 42);
            RoundF("EVAC_HORN_SHUTOFF", 195, 612, FenixOvhd ? 18.5f : 13);
            // (Fenix: palanca de les que s'estiren per moure-les, com EMER EXIT LT i CKPT DOOR; Pere 2026-12-05)
            if (FenixOvhd) TogS("EVAC_CAPT_PURS", 262, 606, 2, 0, ToggleStyle.LeverLock, 15f).PullOut = true;
            else Tog("EVAC_CAPT_PURS", 262, 609, 2, 0, false, 10);
            if (!TolOv) L("CAPT", 262, FenixOvhd ? 638.5f : 638, 6f);   // (Fenix: la palanca a baix no el tapa)   // (ToLiss: sense)

            // (Fenix, Pere 2026-12-05: la ratlla blanca va per sobre del títol i travessa tot el panell, com a la columna dreta)
            void LeftTitle(string t, float cx, float y, float x0, float lineY)
            {
                if (FenixOvhd) { WLn(36, lineY, 300, lineY); FenixTitle(t, cx, lineY + 9); }
                else Title(t, cx, y, x0, 298);
            }
            LeftTitle("EMER ELEC PWR", 167, 650, 44, 643);
            if (FenixOvhd && !TolOv) WLn(107, 658, 107, 731);   // (Fenix i FBW: ratlla entre EMER GEN TEST i GEN 1 LINE; el ToLiss no la té)
            L("EMER GEN TEST", 76, 664, 5.5f);
            if (FenixOnly)
            {
                // (Pere 2026-12-05) dins la tapa hi ha un polsador rodó com els de CALLS (MECH), no un de quadrat
                var egt = Guarded(new OhRoundButton("EMER_GEN_TEST", 76, 696, 13f) { DarkKey = true, Ring = true, Housing = new RectangleF(76 - 21, 674, 42, 44) }, FenixGuard, 225);
                egt.Cover = new RectangleF(76 - 21, 674, 42, 44);
            }
            else if (TolOv)
            {
                // (Pere 2026-12-07) ToLiss com el Fenix: tapa fosca amb polsador rodó a dins
                var tegt = Guarded(new OhRoundButton("EMER_GEN_TEST", 76, 696, 13f) { DarkKey = true, Ring = true, Housing = new RectangleF(76 - 21, 674, 42, 44) }, FenixGuard, 225);
                tegt.Cover = new RectangleF(76 - 21, 674, 42, 44);
            }
            else GrayGuard("EMER_GEN_TEST", 76, 674, "••", "••", 42, 44, true, solid: true);
            L("GEN 1 LINE", 135, 677, 5.5f);
            PB("EMER_GEN1_LINE", 135, 686, "SMOKE", "OFF", 42);
            L("RAT &", 192, 664, 5.5f); L("EMER GEN", 192, 673, 5.5f);
            PB("EMER_RAT_EMER_GEN", 192, 686, "FAULT", "••", 42);
            L("MAN ON", 248, 665, 6f);
            if (FenixOnly)
            {
                // (Pere 2026-12-05) dins la tapa vermella hi ha un polsador rodó com el d'EMER GEN TEST
                var mo = Guarded(new OhRoundButton("EMER_MAN_ON", 248, 699, 13f) { DarkKey = true, Ring = true, Housing = new RectangleF(248 - 21, 676, 42, 46) }, Oh.GuardRed, 235);
                mo.Cover = new RectangleF(248 - 21, 676, 42, 46);
            }
            else if (TolOv) RedRoundGuard("EMER_MAN_ON", 248, 676, 42, 46);
            else RedGuard("EMER_MAN_ON", 248, 676, "••", "••", 42, 46, true);
            VT("AUTO", 285, 702, 5.5f);

            LeftTitle("GPWS", FenixOvhd ? 167 : 178, 748, 44, 738);
            if (FenixOvhd && !TolOv) WLn(90, 756, 90, 826);     // (Fenix i FBW: ratlla entre TERR i SYS)
            L("TERR", 60, 768); L("SYS", 120, 768);
            L("G/S", 172, 762); L("MODE", 172, 771); L("FLAP", 222, 762); L("MODE", 222, 771);
            L("LDG", 274, 762); L("FLAP 3", 274, 771);
            PB("GPWS_TERR", 60, 780, "FAULT", "OFF", 42);
            PB("GPWS_SYS", 120, 780, "FAULT", "OFF", 42);
            PB("GPWS_GS_MODE", 172, 780, "••", "OFF", 42);
            PB("GPWS_FLAP_MODE", 222, 780, "••", "OFF", 42);
            PB("GPWS_LDG_FLAP3", 274, 780, "••", "ON", 42);

            LeftTitle("RCDR", 196, 836, 96, 828);
            float rcl = FenixOvhd ? 849.5f : 848;
            L("GND CTL", 133, rcl); L("CVR ERASE", 196, rcl); L("CVR TEST", 260, rcl);
            PB("RCDR_GND_CTL", 133, 857, "••", "ON").SimMomentary = FenixOnly;
            VT("AUTO", 166, 877, 5.5f);
            RoundF("RCDR_CVR_ERASE", 196, 878, FenixOvhd ? 18.5f : 13);
            RoundF("RCDR_CVR_TEST", 260, 878, FenixOvhd ? 18.5f : 13);

            LeftTitle("OXYGEN", 196, 910, 96, 903);
            if (FenixOvhd) WLn(231, 918, 231, 990);   // (Fenix: ratlla entre PASSENGER i CREW SUPPLY)
            if (FenixOnly)   // (FBW i ToLiss: sense HIGH ALT LANDING)
            {
                // (Fenix) HIGH ALT LANDING a l'esquerra (tapa de marc vermell, com IDG) i MASK MAN ON una mica més cap a l'esquerra
                L("HIGH ALT", 62, 922, 5.5f); L("LANDING", 62, 931, 5.5f);
                FrameGuard("OXY_HIGH_ALT_LANDING", 62, 940, "••", "ON", 40, 42);
                L("MASK MAN ON", 125, 922, 5.5f);
                // (Pere 2026-12-06) dins la tapa vermella, polsador rodó amb allotjament, com el MAN ON d'EMER ELEC PWR
                var mm = Guarded(new OhRoundButton("OXY_MASK_MAN_ON", 125, 954, 13f) { DarkKey = true, Ring = true, Housing = new RectangleF(125 - 21, 931, 42, 46) }, Oh.GuardRed, 235);
                mm.Cover = new RectangleF(125 - 21, 931, 42, 46);
                VT("AUTO", 159, 956, 5.5f);
            }
            else
            {
                L("MASK MAN ON", 133, 922, 5.5f);
                if (TolOv) RedRoundGuard("OXY_MASK_MAN_ON", 133, 931, 42, 46);
                else RedGuard("OXY_MASK_MAN_ON", 133, 931, "••", "••", 42, 46, true);
                VT("AUTO", 167, 956, 5.5f);
            }
            L("PASSENGER", 199, 926, 6f);
            PB("OXY_PASSENGER", 199, 938, "SYS ON", TolOv ? "" : "••", 42);   // (ToLiss: sense els punts de baix, Pere 2026-12-07)
            L("CREW", 262, 926, 6f); L("SUPPLY", 262, 935, 6f);
            PB("OXY_CREW_SUPPLY", 262, 946, "••", "OFF", 42);

            LeftTitle("CALLS", 167, 1004, 44, 996);
            // (Fenix, Pere 2026-12-05: polsadors més grans, amb anell blanc; posicions mesurades de la captura)
            float cr = FenixOvhd ? 19 : 15;
            bool fxc = FenixOvhd && !TolOv;   // (ToLiss: sense ALL, com l'app)
            float xm = fxc ? 78 : 70, xa = 125, xf = fxc ? 172.5f : 165, xt = fxc ? 219.5f : 214;
            L("MECH", xm, 1020); L("FWD", xf, 1020); L("AFT", xt, 1020); L("EMER", 266, 1011);
            RoundF("CALLS_MECH", xm, 1047, cr);
            if (fxc && !IniOv) { L("ALL", xa, 1020); RoundF("CALLS_ALL", xa, 1047, cr); }   // (Fenix: MECH, ALL, FWD, AFT, EMER; v2: el forat buit)
            RoundF("CALLS_FWD", xf, 1047, cr);
            RoundF("CALLS_AFT", xt, 1047, cr);
            var ce = GrayGuard("CALLS_EMER", 266, 1022, "CALL", "ON", 42, 42);
            if (FenixOnly) ((OhPushButton)ce.Inner).LowerColor = Oh.Amber;   // (Pere 2026-12-06: al Fenix l'ON és ambre)

            if (FenixOvhd) WLn(52, 1069, 298, 1069);   // (Fenix: ratlla blanca damunt de RAIN RPLNT i WIPER)
            float rx = FenixOvhd ? 142 : 130;
            L("RAIN RPLNT", rx, 1084);
            RoundF("RAIN_RPLNT_1", rx, 1111, FenixOvhd ? 18 : 13);
            L("WIPER", 232, 1082, 7f); L("OFF", 232, 1093, 6f);
            // (Fenix: OFF a les 12, SLOW i FAST més avall, amb arc i fletxes de OFF a SLOW i de SLOW a FAST)
            float[] wip = FenixOvhd ? new float[] { 0, 62, 120 } : new float[] { -15, 45, 105 };
            _silk.Add(new OhDial(232, 1134, 24.5f, wip, null, 5f));
            if (FenixOvhd) { _silk.Add(new OhArrowArc(232, 1134, 26.5f, 4, 58) { Thick = 0.7f }); _silk.Add(new OhArrowArc(232, 1134, 26.5f, 66, 116) { Thick = 0.7f }); }
            Knob("WIPER_1", 232, 1134, 22, 0, wip);
            L("SLOW", 274, 1113, 6f); L("FAST", 272, 1163, 6f);
        }

        // ───────────────────────────── Columna central ─────────────────────────────
        void BuildCenter()
        {
            Panel(314, 14, 626, 130);
            if (FenixOnly) BuildFenixCkptDoor();   // (FBW / ToLiss: panell buit)

            // ENG / APU FIRE
            Panel(314, 150, 626, 134);
            if (FenixOvhd) { BuildFenixFire(); goto HydFuel; }
            VT("FIRE", 328, 217); VT("FIRE", 926, 217);
            FirePanel("ENG1", 447, "ENG 1", 360, 532, 404, 362);
            FirePanel("ENG2", 811, "ENG 2", 720, 893, 764, 897);
            L("APU", 630, 159, 8f);
            var apuFire = new OhFireButton("APU_FIRE", new RectangleF(585, 168, 90, 54));
            Guarded(apuFire, Oh.GuardRed, 60);
            var apuAg = PB("APU_AGENT", 594, 238, "SQUIB", "DISCH", 42, 36, true);
            L("AGENT", 641, 278, 6f);
            L("TEST", 676, 238, 6f);
            Round("APU_FIRE_TEST", 676, 258, 10).OnChange = _ => FlashTest(2.5f, "APU_FIRE", "APU_AGENT");
            apuFire.OnChange = _ => { SetLegend("APU_AGENT", apuFire.In ? 1f : 0f, null); };
            apuAg.OnChange = _ => { if (apuAg.UpperLevel > 0.5f) SetLegend("APU_AGENT", null, 1f); };

            // HYD / FUEL
            HydFuel:
            Panel(314, 290, 626, 266);
            if (FenixOvhd) { BuildFenixHydFuel(); goto Elec; }
            VT("HYD", 328, 380); VT("HYD", 926, 380);
            VT("FUEL", 328, 485); VT("FUEL", 926, 485);
            L("40 VU", 916, 300, 5.5f, false);
            Box("GREEN", 440, 304); Box("BLUE", 627, 304); Box("YELLOW", 810, 304);
            Ln(440, 311, 440, 354);
            Ln(440, 326, 698, 326);
            Ln(739, 326, 810, 326);
            Ln(627, 311, 627, 345);
            Ln(810, 311, 810, 354);
            Ln(810, 336, 877, 336, 877, 344);
            Arrow(680, 326, 0); Arrow(758, 326, 180);
            Box("PTU", 718, 326, 6f);
            L("ENG 1 PUMP", 440, 362);
            PB("HYD_ENG1_PUMP", 440, 370, "FAULT", "OFF");
            L("RAT MAN ON", 535, 341);
            RedGuard("HYD_RAT_MAN_ON", 535, 352, "••", "••", 38, 44, true);
            L("ELEC PUMP", 627, 352);
            PB("HYD_BLUE_ELEC_PUMP", 627, 360, "FAULT", "ON");
            VT("AUTO", 659, 380, 5.5f);
            PB("HYD_PTU", 718, 340, "FAULT", "OFF");
            VT("AUTO", 749, 360, 5.5f);
            L("ENG 2 PUMP", 810, 362);
            PB("HYD_ENG2_PUMP", 810, 370, "FAULT", "OFF");
            L("ELEC PUMP", 877, 352);
            PB("HYD_YELLOW_ELEC_PUMP", 877, 360, "FAULT", "ON");

            Box("ENG 1", 440, 437); Box("APU", 564, 437); Box("ENG 2", 810, 437);
            L("X FEED", 627, 424);
            Ln(455, 437, 551, 437); Ln(577, 437, 604, 437); Ln(650, 437, 795, 437);
            Ln(440, 444, 440, 484); Ln(810, 444, 810, 484);
            Ln(388, 484, 866, 484);
            Arrow(440, 458, 270); Arrow(810, 458, 270);
            Arrow(520, 484, 180); Arrow(735, 484, 0);
            PB("FUEL_XFEED", 627, 432, "OPEN", "ON");
            L("1", 395, 494); L("L TK PUMPS", 440, 494); L("2", 486, 494);
            L("CTR TK", 570, 476); L(FenixOvhd ? "PUMP 1" : "L XFR", 570, 494);
            L("MODE SEL", 626, 494);
            L("CTR TK", 686, 476); L(FenixOvhd ? "PUMP 2" : "R XFR", 686, 494);
            L("1", 765, 494); L("R TK PUMPS", 812, 494); L("2", 858, 494);
            PB("FUEL_L_TK_PUMP1", 414, 502, "FAULT", "OFF");
            PB("FUEL_L_TK_PUMP2", 466, 502, "FAULT", "OFF");
            PB("FUEL_CTR_TK_L_XFR", 570, 502, "FAULT", "OFF");
            PB("FUEL_MODE_SEL", 626, 502, "FAULT", "MAN");
            VT("AUTO", 657, 522, 5.5f);
            PB("FUEL_CTR_TK_R_XFR", 686, 502, "FAULT", "OFF");
            PB("FUEL_R_TK_PUMP1", 786, 502, "FAULT", "OFF");
            PB("FUEL_R_TK_PUMP2", 838, 502, "FAULT", "OFF");

            // ELEC
            Elec:
            Panel(314, 562, 626, 196);
            VT("ELEC", 328, 662); VT("ELEC", 926, 662);
            if (FenixOvhd) BuildFenixElec();
            else
            {
            L("BAT 1", 518, 573);
            Seg("ELEC_BAT1_V", 486, 581, 66, 34, "28.8", 3, "V");
            L("1", 571, 573); L("BAT", 606, 573); L("2", 641, 573);
            PB("ELEC_BAT1", 583, 583, "FAULT", "OFF", 40);
            PB("ELEC_BAT2", 629, 583, "FAULT", "OFF", 40);
            L("BAT 2", 690, 573);
            Seg("ELEC_BAT2_V", 657, 581, 66, 34, "28.9", 3, "V");
            Box("DC BUS 1", 441, 578); Box("DC BUS 2", 810, 578);
            Ln(441, 585, 441, 630); Ln(810, 585, 810, 630);
            Arrow(441, 600, 270); Arrow(810, 600, 270);
            L("AC ESS FEED", 756, 598, 5.5f);
            PB("ELEC_AC_ESS_FEED", 756, 606, "FAULT", "ALTN");
            Box("AC BUS 1", 441, 637); Box("AC ESS BUS", 627, 637); Box("AC BUS 2", 810, 637);
            Ln(467, 637, 597, 637); Ln(657, 637, 785, 637);
            L("GALLEY", 378, 612);
            PB("ELEC_GALLEY", 378, 620, "FAULT", "OFF");
            VT("AUTO", 409, 640, 5.5f);
            L("BUS TIE", 627, 656);
            PB("ELEC_BUS_TIE", 627, 664, "••", "OFF");
            VT("AUTO", 658, 684, 5.5f);
            Ln(441, 644, 441, 678, 605, 678);
            Ln(649, 678, 810, 678, 810, 644);
            L("IDG 1", 378, 686);
            FrameGuard("ELEC_IDG1", 378, 695, "FAULT", "••");
            L("GEN 1", 437, 690);
            PB("ELEC_GEN1", 437, 698, "FAULT", "OFF");
            L("APU GEN", 550, 690);
            PB("ELEC_APU_GEN", 550, 698, "FAULT", "OFF");
            L("EXT PWR", 705, 690);
            PB("ELEC_EXT_PWR", 705, 698, "AVAIL", "ON");
            L("GEN 2", 810, 690);
            PB("ELEC_GEN2", 810, 698, "FAULT", "OFF");
            L("IDG 2", 876, 686);
            FrameGuard("ELEC_IDG2", 876, 695, "FAULT", "••");
            }

            // AIR COND — segons la fotografia de referència (mides ja definitives: escala 1)
            _ls = 1f;
            Panel(314, 764, 626, 228);
            WLn(328, 800, 328, 956); VT("AIR", 340, 834, 10.5f); VT("COND", 340, 916, 10.5f);
            WLn(926, 800, 926, 956); VT("AIR", 914, 834, 10.5f); VT("COND", 914, 916, 10.5f);
            WLn(352, 982, 902, 982);

            L("PACK FLOW", 388, 771, 7.5f); L("NORM", 388, 780, 6.5f); L("LO", 359, 801, 6.5f); L("HI", 418, 801, 6.5f);
            float[] pf = { -55, 0, 55 };
            // (Fenix: escales només de marques, sense arc; fletxa verda cap amunt sota el rètol de zona; visos dins el panell)
            if (FenixOvhd) _silk.Add(new OhDial(388, 822, 25, pf, null, 5f) { Arc = true, ArcFrom = -55, ArcTo = 55 });
            else _silk.Add(new OhArcDial(388, 822, 25, -55, 55, pf, false));
            Knob("AIRCOND_PACK_FLOW", 388, 822, FenixOvhd ? 22 : 19, 1, pf);
            if (FenixOvhd) { FenixScrew(370.5f, 781.5f); FenixScrew(888.5f, 781.5f); FenixScrew(615, 876); FenixScrew(370.5f, 961); FenixScrew(888.5f, 961); }

            float[] tk = { 534, 628, 722 };
            string[] tl = { "COCKPIT", "FWD CABIN", "AFT CABIN" };
            string[] tid = { "AIRCOND_CKPT_TEMP", "AIRCOND_FWD_CABIN_TEMP", "AIRCOND_AFT_CABIN_TEMP" };
            for (int i = 0; i < 3; i++)
            {
                Box(tl[i], tk[i], 775, 7f);
                if (FenixOvhd) { _silk.Add(new OhDial(tk[i], 822, 26, new float[] { -135, -90, -45, 45, 90, 135 }, null, 5f) { Arc = true, ArcFrom = -135, ArcTo = 135 }); Arrow(tk[i], 786, 270); }
                else _silk.Add(new OhArcDial(tk[i], 822, 26, -125, 125, new float[] { -125, -75, -25, 25, 75, 125 }, true));
                // (Pere 2026-12-10) Fenix / FF: als extrems, el rotatiu arriba a les marques de ±135° de la serigrafia
                Knob(tid[i], tk[i], 822, FenixOvhd ? 23 : 20, 4, FenixOvhd ? TempAnglesWide : TempAngles);
                L("COLD", tk[i] - 27, 851, 6.5f); L("HOT", tk[i] + 25, 851, 6.5f);
                if (FenixOvhd) LnW(2.9f, tk[i], 849, tk[i], 860); else Ln(tk[i], 849, tk[i], 860);
            }

            L("HOT AIR", 859, 790, 7f);
            PB("AIRCOND_HOT_AIR", 859, 798, "FAULT", "OFF");
            L("PACK 1", 374, 860, 7f);
            PB("AIRCOND_PACK1", 374, 868, "FAULT", "OFF");
            L("PACK 2", 880, 860, 7f);
            PB("AIRCOND_PACK2", 880, 868, "FAULT", "OFF");

            // sinòptic: línia superior (alimenta les 3 zones), PACK 1/2, línia inferior de purga
            var arc = new List<float>();
            for (int k = 0; k <= 8; k++) { double a = Math.PI + k * Math.PI / 8; arc.Add(545 + 6.5f * (float)Math.Cos(a)); arc.Add(888 + 6.5f * (float)Math.Sin(a)); }
            if (FenixOvhd)
            {
                // (Fenix, Pere 2026-12-05) gruixudes: la línia de dalt i les verticals dels PACK fins als rètols de purga; primes:
                // la línia de purga (que salta per sobre de RAM AIR), RAM AIR, i els "⊓"
                const float tw = 2.9f, nw = 1.4f;
                LnW(tw, 450, 868, 450, 860, 809, 860, 809, 868);
                Box("PACK 1", 450, 874, 7f); Box("PACK 2", 809, 874, 7f);
                LnW(tw, 450, 881, 450, 888); LnW(tw, 809, 881, 809, 888);
                LnW(nw, 450, 888, 538.5f, 888); LnW(nw, arc.ToArray()); LnW(nw, 551.5f, 888, 712, 888);
                LnW(nw, 728, 888, 809, 888);
                _silk.Add(new OhValve(720, 888, 7.5f));
                L("X BLEED", 720, 875, 7f);
                LnW(nw, 545, 863, 545, 901); Arrow(545, 867, 270);
                FenixBracket("RAM AIR", 545, 901, 20.5f, 6.5f, 7f);
            }
            else
            {
            Ln(450, 868, 450, 860, 809, 860, 809, 868);
            Box("PACK 1", 450, 874, 7f); Box("PACK 2", 809, 874, 7f);
            Ln(450, 881, 450, 888, 712, 888);
            Ln(728, 888, 809, 888, 809, 881);
            _silk.Add(new OhValve(720, 888, 7.5f));
            L("X BLEED", 720, 875, 7f);
            // RAM AIR: vàlvula antiretorn (semicercle) i fletxa cap a la línia superior
            Ln(arc.ToArray());
            Ln(545, 881, 545, 863); Arrow(545, 867, 270);
            }
            Arrow(497, 894, 90); L("START", 497, 903, 6.5f);
            Arrow(768, 894, 90); L("START", 768, 903, 6.5f);
            float[] xb = { -60, 0, 60 };
            if (FenixOvhd)
            {
                // (Fenix) "⊓" prims per sobre dels rètols, fletxes de purga cap amunt, RAM AIR sense requadre i tapa de reixa,
                // X BLEED més amunt i APU BLEED / GND HP una mica a l'esquerra
                LnW(1.4f, 585, 888, 585, 906.5f); Arrow(585, 897, 270); FenixBracket("GND HP", 585, 906.5f, 16.3f);
                LnW(1.4f, 629.5f, 888, 629.5f, 906.5f); Arrow(629.5f, 897, 270); FenixBracket("APU BLEED", 629.5f, 906.5f, 26.3f);
                LnW(2.9f, 450, 888, 450, 906.5f); Arrow(450, 898, 270); FenixBracket("ENG 1 BLEED", 450, 906.5f, 28.6f);
                LnW(2.9f, 809, 888, 809, 906.5f); Arrow(809, 898, 270); FenixBracket("ENG 2 BLEED", 809, 906.5f, 28.6f);
                PB("AIRCOND_ENG1_BLEED", 450, 922, "FAULT", "OFF");
                FenixGridGuard("AIRCOND_RAM_AIR", 545, 917, "••", "ON", 44, 44);
                PB("AIRCOND_APU_BLEED", 629.5f, 922, "FAULT", "ON");
                L("SHUT", 681, 928, 6.5f); L("AUTO", 722, 907, 6.5f); L("OPEN", 763, 928, 6.5f);
                _silk.Add(new OhDial(722, 944, 25, xb, null, 5f) { Arc = true, ArcFrom = -60, ArcTo = 60 });
                Knob("AIRCOND_X_BLEED", 722, 944, 22, 1, xb);
            }
            else
            {
            Arrow(589, 893, 270); GreenBracket("GND HP", 589, 898, 18);
            Arrow(633, 893, 270); GreenBracket("APU BLEED", 633, 898, 22);
            Ln(450, 888, 450, 905); GreenBracket("ENG 1 BLEED", 450, 905, 26);
            Ln(809, 888, 809, 905); GreenBracket("ENG 2 BLEED", 809, 905, 26);

            PB("AIRCOND_ENG1_BLEED", 450, 922, "FAULT", "OFF");
            Box("RAM AIR", 545, 903, 7f);
            Guarded(MakePB("AIRCOND_RAM_AIR", 545, 914, "••", "ON", 44, 44), Color.FromArgb(30, 32, 36), 175);
            PB("AIRCOND_APU_BLEED", 633, 922, "FAULT", "ON");
            L("SHUT", 690, 932, 6.5f); L("AUTO", 722, 921, 6.5f); L("OPEN", 755, 932, 6.5f);
            _silk.Add(new OhArcDial(722, 950, 24, -60, 60, xb, false));
            Knob("AIRCOND_X_BLEED", 722, 950, 19, 1, xb);
            }
            PB("AIRCOND_ENG2_BLEED", 809, 922, "FAULT", "OFF");

            // Panell inferior central
            _ls = TextScale;
            Panel(314, 998, 626, 256);
            if (FenixOvhd) { BuildFenixBottom(); return; }
            Groove(584, 1004, 584, 1248); Groove(670, 1004, 670, 1248);
            Groove(320, 1079, 934, 1079);
            Groove(674, 1156, 934, 1156);

            Title("ANTI ICE", 455, 1008, 322, 578);
            L("WING", 360, 1021); L("ENG 1", 487, 1021); L("ENG 2", 547, 1021);
            PB("ANTI_ICE_WING", 360, 1030, "FAULT", "ON");
            PB("ANTI_ICE_ENG1", 487, 1030, "FAULT", "ON");
            PB("ANTI_ICE_ENG2", 547, 1030, "FAULT", "ON");
            Groove(404, 1016, 404, 1074);

            L("PROBE/WINDOW", 627, 1008, 7f); L("HEAT", 627, 1018, 7f);
            PB("PROBE_WINDOW_HEAT", 627, 1030, "••", "ON", 42);
            VT("AUTO", 658, 1050, 5.5f);

            L("CABIN PRESS", 770, 1006, 8.5f);
            L("MAN V/S CTL", 700, 1021, 5.5f); L("UP", 725, 1031, 5.5f); L("DN", 725, 1069, 5.5f);
            Tog("PRESS_MAN_VS_CTL", 700, 1050, 3, 1, false, 10, spring: true);
            L("MODE SEL", 760, 1021, 5.5f);
            PB("PRESS_MODE_SEL", 760, 1030, "FAULT", "MAN", 40, 38);
            VT("AUTO", 788, 1049, 5f);
            L("LDG ELEV", 838, 1013, 5.5f);
            float[] le = { -150, -110, -80, -50, -20, 10, 40, 70, 100, 130 };
            // amb lletra mínima de 25 px no hi caben els 10 números: marques a totes les posicions, xifres alternes
            _silk.Add(new OhDial(838, 1050, 16f, le, new[] { "AUTO", "", "0", "", "4", "", "8", "", "12", "" }, 4f));
            Knob("PRESS_LDG_ELEV", 838, 1050, 14, 0, le);
            L("DITCHING", 900, 1021, 5.5f);
            GrayGuard("PRESS_DITCHING", 900, 1030, "••", "ON", 38, 40);

            Title("EXT LT", 455, 1086, 322, 578);
            // EXT LT — estil fidel a la referència: sòcols foscos, pales/palanques/càpsules LAND (escala 1)
            _ls = 1f;
            // EXT LT — proporcions de la referència: sòcols grans i etiquetes enganxades a l'interruptor
            const float es = ExtToggleSize;   // mida dels interruptors (patró de tot l'overhead)
            const float fn = 8f;      // nom de l'interruptor
            const float fp = 7.5f;    // posicions (ON/OFF...)
            L("STROBE", 352, 1095, fn); L("ON", 352, 1104, fp); VT("AUTO", 378, 1128, 6f); L("OFF", 352, 1153, fp);
            TogS("EXT_LT_STROBE", 352, 1128, 3, 2, ToggleStyle.Paddle, es);
            L("BEACON", 415, 1095, fn); L("ON", 415, 1104, fp); L("OFF", 415, 1153, fp);
            TogS("EXT_LT_BEACON", 415, 1128, 2, 1, ToggleStyle.Paddle, es);
            L("WING", 484, 1095, fn); L("ON", 484, 1104, fp); L("OFF", 484, 1153, fp);
            TogS("EXT_LT_WING", 484, 1128, 2, 1, ToggleStyle.Bat, es);
            L("NAV & LOGO", 541, 1095, fn); L("2", 541, 1104, fp); L("1", 565, 1128, fp); L("OFF", 541, 1153, fp);
            TogS("EXT_LT_NAV_LOGO", 541, 1128, 3, 2, ToggleStyle.Paddle, es);
            L("RWY TURN OFF", 357, 1164, fn); L("ON", 357, 1173, fp); L("OFF", 357, 1223, fp);
            TogS("EXT_LT_RWY_TURN_OFF", 357, 1197, 2, 1, ToggleStyle.Bat, es);
            // claudàtor de LAND que agrupa L i R
            WLn(398, 1172, 398, 1164, 434, 1164); WLn(470, 1164, 506, 1164, 506, 1172);
            L("LAND", 452, 1164, fn); L("L", 420, 1173, fn); L("R", 484, 1173, fn);
            L("ON", 452, 1185, fp); L("OFF", 452, 1197, fp); L("RETRACT", 452, 1222, 7f);
            TogS("EXT_LT_LAND_L", 420, 1197, 3, 2, ToggleStyle.Land, es);
            TogS("EXT_LT_LAND_R", 484, 1197, 3, 2, ToggleStyle.Land, es);
            L("NOSE", 541, 1164, fn); L("T.O", 568, 1185, fp); L("TAXI", 570, 1197, fp); L("OFF", 568, 1209, fp);
            TogS("EXT_LT_NOSE", 541, 1197, 3, 2, ToggleStyle.Bat, es);

            _ls = TextScale;
            Title("APU", 627, 1090, 590, 664, 8.5f);
            L("MASTER SW", 627, 1104, 6f);
            PB("APU_MASTER_SW", 627, 1112, "FAULT", "ON");
            L("START", 627, 1170, 6f);
            PB("APU_START", 627, 1178, "AVAIL", "ON");

            Title("INT LT", 845, 1090, 796, 930, 8.5f);
            L("OVHD INTEG LT", 704, 1097, 5f);
            float[] integ = { -140, -105, -70, -35, 0, 35, 70, 105, 140 };   // (Pere 2026-12-03: com a mínim 8 trams)
            _silk.Add(new OhArrowArc(704, 1128, 16 * 1.32f, -140, 140));
            Knob("INT_LT_OVHD_INTEG", 704, 1128, 16, 4, integ, KnobStyle.Fluted);
            L("OFF", 683, 1150, 5f); L("BRT", 725, 1150, 5f);
            L("ICE IND &", 763, 1095, 5f); L("STBY COMPASS", 763, 1103, 5f);
            Tog("INT_LT_ICE_IND_STBY_COMPASS", 763, 1130, 2, 1, false, 9);
            L("DOME", 815, 1100, 5.5f); L("BRT", 840, 1116, 5f); L("DIM", 840, 1130, 5f); L("OFF", 840, 1144, 5f);
            Tog("INT_LT_DOME", 815, 1130, 3, 2, false, 9);
            L("ANN LT", 877, 1100, 5.5f); L("TEST", 905, 1116, 5f); L("BRT", 905, 1130, 5f); L("DIM", 905, 1144, 5f);
            var ann = Tog("INT_LT_ANN_LT", 877, 1130, 3, 1, false, 9);
            ann.OnChange = t => { _annMode = ((OhToggle)t).Index; Redraw(new RectangleF(0, 0, LW, CurLH)); };

            Title("SIGNS", 840, 1165, 795, 930, 8.5f);
            L("SEAT BELTS", 695, 1176, 5.5f); L("ON", 695, 1186, 5f); L("OFF", 695, 1240, 5f);
            Tog("SIGNS_SEAT_BELTS", 695, 1212, 2, 1, false, 10);
            if (FenixOvhd) L("NO SMOKING", 757, 1176, 5.5f);   // (Fenix: NO SMOKING en lloc de NO PORTABLE ELEC DEVICE)
            else { L("NO PORTABLE", 757, 1168, 5f); L("ELEC DEVICE", 757, 1177, 5f); }
            L("ON", 757, 1186, 4.8f); L("AUTO", 784, 1212, 4.8f); L("OFF", 757, 1240, 5f);
            Tog("SIGNS_NO_PED", 757, 1212, 3, 1, false, 10);
            L("EMER EXIT LT", 852, 1176, 5.5f);
            PB("SIGNS_EMER_EXIT_LT_PB", 812, 1190, "••", "OFF", 38, 36);
            L("ON", 893, 1196, 5f); L("ARM", 895, 1212, 5f); L("OFF", 893, 1228, 5f);
            Tog("SIGNS_EMER_EXIT_LT", 868, 1212, 3, 1, false, 10);
        }

        /// <summary>
        /// (PROPOSTA Fenix, Pere 2026-12-04) ELEC amb les posicions de la captura de cara del Fenix: BAT en marcs grisos i
        /// dígits blancs, fletxes cap a AC ESS BUS, barra i fletxa sota DC BUS, "⊓" de GEN1/GEN2 i les línies IDG-GEN,
        /// APU GEN-BUS TIE i BUS TIE-EXT PWR. Mateixos id que l'app.
        /// </summary>
        void BuildFenixElec()
        {
            FenixScrew(470, 597); FenixScrew(787.5f, 595); FenixScrew(333, 705); FenixScrew(514, 711.5f); FenixScrew(920, 704);

            L("COMMERCIAL", 378, 569, 5.5f);
            PB("ELEC_COMMERCIAL", 377, 576, "FAULT", "OFF", 42, 38);
            L(TolOv ? "GALLEY" : "GALY & CAB", 377, 620, 5.5f);   // (ToLiss: GALLEY)
            PB("ELEC_GALLEY", 377, 627, "FAULT", "OFF", 42, 38);
            VT("AUTO", 404, 646, 5.5f);

            if (!TolOv) L("BAT 1", 521, 568);   // (ToLiss: els voltímetres sense rètol)
            _silk.Add(new OhFenixBezel(new RectangleF(488, 575, 67.5f, 40)));
            Seg("ELEC_BAT1_V", 492.5f, 580.5f, 58.5f, 29, "28.8", 3, "V").Col = FenixSegCol;
            L("1", 581, 568); L("BAT", 605, 568); L("2", 628.5f, 568);
            _silk.Add(new OhFenixBezel(new RectangleF(565, 575, 80.5f, 40)));
            PB("ELEC_BAT1", 586, 577, "FAULT", "OFF", 37, 36);
            PB("ELEC_BAT2", 624.5f, 577, "FAULT", "OFF", 37, 36);
            if (!TolOv) L("BAT 2", 688.5f, 568);
            _silk.Add(new OhFenixBezel(new RectangleF(655, 575, 67.5f, 40)));
            Seg("ELEC_BAT2_V", 659.5f, 580.5f, 58.5f, 29, "28.9", 3, "V").Col = FenixSegCol;

            // (Pere 2026-12-05: ratlles gruixudes i primes mesurades de les captures; gruixudes ≈ 3, primes ≈ 1,2–1,4.
            //  Fenix i ToLiss: AC ESS FEED → AC ESS BUS i FEED → AC BUS 2 primes, la línia del BUS TIE comença després
            //  d'AUTO. FBW: AC ESS FEED → AC ESS BUS gruixuda i sense tram cap a AC BUS 2, línia del BUS TIE més amunt i
            //  AUTO a sota, claudàtors de GEN més amples i les connexions de sota separades dels polsadors.)
            const float TK = 2.9f, TN = 1.4f;
            bool fb = FbwOv;
            Box("DC BUS 1", 441, 575); Box("DC BUS 2", 810, 574);
            LnW(TK, 441, 582, 441, 621); LnW(TK, 810, 581, 810, 620);
            Ln(437, 594, 445, 594); Arrow(441, 602, 270);
            Ln(806, 593, 814, 593); Arrow(810, 601, 270);
            L("AC ESS FEED", 751.5f, 586.5f, 5.5f);
            PB("ELEC_AC_ESS_FEED", 752, 595, "FAULT", "ALTN");
            Box("AC BUS 1", 441, 628); Box(IniOv ? "AC BUS ESS" : "AC ESS BUS", 627, 628); Box("AC BUS 2", 810, 628);
            LnW(TK, 467, 628, 597, 628); Arrow(593, 628, 0);
            if (fb) LnW(TK, 661, 628, 730, 628);
            else LnW(TN, 661, 628, 785, 628);
            Arrow(661, 628, 180);

            float bt = fb ? 670f : 677.5f;   // (y de la línia del BUS TIE)
            L("BUS TIE", 627, 659);
            PB("ELEC_BUS_TIE", 627, 665.5f, "••", "OFF");
            VT("AUTO", 655, fb ? 692f : 684f, 5.5f);
            LnW(TK, 441, 635, 441, 686.5f); LnW(TK, 810, 635, 810, 686.5f);   // (AC BUS fins al claudàtor del GEN)
            LnW(TN, 441, bt, 605, bt);
            LnW(TN, fb ? 654.5f : 659f, bt, 810, bt);

            float bw = fb ? 34f : 29f, bl = fb ? 5.5f : 3.5f;
            L("IDG 1", 375, 684);
            FrameGuard("ELEC_IDG1", 375, 693, "FAULT", "••");
            FenixBracket("GEN1", 440.5f, 686.5f, bw, 5.5f, 6.5f, bl);
            PB("ELEC_GEN1", 440.5f, 698, "FAULT", "OFF");
            L("APU GEN", 548, 691.5f);
            PB("ELEC_APU_GEN", 548, 698, "FAULT", "OFF");
            L("EXT PWR", 705.5f, 691.5f);
            PB("ELEC_EXT_PWR", 705.5f, 698, "AVAIL", "ON");
            FenixBracket("GEN2", 812.5f, 686.5f, bw, 5.5f, 6.5f, bl);
            PB("ELEC_GEN2", 812.5f, 698, "FAULT", "OFF");
            L("IDG 2", 878.5f, 684);
            FrameGuard("ELEC_IDG2", 878.5f, 693, "FAULT", "••");
            // connexions de sota: IDG–GEN (gruixudes), APU GEN → BUS TIE i BUS TIE → EXT PWR (primes)
            if (fb)
            {
                LnW(TK, 401.5f, 722, 414, 722);
                LnW(TN, 582, 726, 616, 726, 616, 714);
                LnW(TN, 641, 714, 641, 726, 675.5f, 726);
                LnW(TK, 839.5f, 722, 853.5f, 722);
            }
            else
            {
                LnW(TK, 398.5f, 718, 418.5f, 718);
                LnW(TN, 570, 717.5f, 615, 717.5f, 615, 705.5f);
                LnW(TN, 639, 705.5f, 639, 717.5f, 683.5f, 717.5f);
                LnW(TK, 834.5f, 718, 855, 718);
            }
        }

        /// <summary>
        /// (PROPOSTA Fenix, Pere 2026-12-04) Panell de sota (ANTI ICE ... SIGNS) amb les posicions de la captura de cara del
        /// Fenix: títols grans sense ratlles, separadors on els té, LDG ELEV amb AUTO, −2 ... 14 i tapes de reixa. Tots els
        /// interruptors rectes (Pere: res girat, com les LAND de la captura). Mateixos id que l'app.
        /// </summary>
        void BuildFenixBottom()
        {
            _ls = TextScale;
            // (Fenix: separadors de serigrafia blanca, no solcs)
            WLn(575, 1004, 575, 1089); WLn(671, 1004, 671, 1089);
            WLn(320, 1089, 934, 1089);
            WLn(591, 1089, 591, 1248); WLn(663, 1089, 663, 1248);
            WLn(390, 1018, 390, 1083); WLn(454, 1018, 454, 1083);
            WLn(667, 1169, 934, 1169);
            WLn(786, 1185, 786, 1248);
            FenixScrew(424, 1005); FenixScrew(860.5f, 1008.5f); FenixScrew(600.5f, 1102); FenixScrew(914, 1198.5f);

            // ANTI ICE
            FenixTitle("ANTI ICE", 463, 1006);
            L("WING", 360, 1025.5f); L("ENG 1", 487.5f, 1025.5f); L("ENG 2", 547, 1025.5f);
            PB("ANTI_ICE_WING", 360, 1034, "FAULT", "ON");
            PB("ANTI_ICE_ENG1", 487.5f, 1034, "FAULT", "ON");
            PB("ANTI_ICE_ENG2", 547, 1034, "FAULT", "ON");

            // PROBE/WINDOW HEAT
            L("PROBE/WINDOW", 623, 1007, 9.5f); L("HEAT", 623, 1020.5f, 9.5f);
            PB("PROBE_WINDOW_HEAT", 627, 1035, "••", "ON", 42);
            VT("AUTO", 658, 1055, 5.5f);

            // CABIN PRESS
            FenixTitle("CABIN PRESS", 755, 1007.5f);
            L("LDG ELEV", 829.5f, 1009.5f, 5.5f);
            L("MAN V/S CTL", 698.5f, 1026.5f, 5.5f); L("UP", 728.5f, 1038, 5.5f); L("DN", 728.5f, 1071, 5.5f);
            Tog("PRESS_MAN_VS_CTL", 704.5f, 1053, 3, 1, false, 10, spring: true);
            L("MODE SEL", 760.5f, 1026.5f, 5.5f);
            PB("PRESS_MODE_SEL", 760, 1035, "FAULT", "MAN", 40, 38);
            VT("AUTO", 786, 1055, 5f);
            // LDG ELEV com al Fenix (i l'avió): AUTO a dalt i −2 ... 14 en sentit horari, totes les xifres
            float[] le = { 0, 22, 52, 88, 122, 158, 192, 228, 262, 294 };   // (Pere 2026-12-05: AUTO a les 12 en punt)
            L("AUTO", 829.5f, 1019.5f, 5f);
            _silk.Add(new OhDial(829.5f, 1053, 20f, le, new[] { "", "-2", "0", "2", "4", "6", "8", "10", "12", "14" }, 4f));
            Knob("PRESS_LDG_ELEV", 829.5f, 1053, 17, 0, le);
            L("DITCHING", 896, 1022, 5.5f);
            FenixGridGuard("PRESS_DITCHING", 896, 1031, "••", "ON", 38, 42);

            // EXT LT (escala 1, mides de l'app)
            FenixTitle("EXT LT", 447, 1098.5f);
            _ls = 1f;
            const float es = ExtToggleSize, fn = 8f, fp = 7.5f;
            L("STROBE", 357, 1107.5f, fn); L("ON", 357, 1116, fp); VT("AUTO", 385, 1142, 6f); L("OFF", 357, 1169, fp);
            TogS("EXT_LT_STROBE", 357, 1142, 3, 2, ToggleStyle.Paddle, es);
            L("BEACON", 414, 1107.5f, fn); L("ON", 414, 1116, fp); L("OFF", 414, 1169, fp);
            TogS("EXT_LT_BEACON", 414, 1142, 2, 1, ToggleStyle.Paddle, es);
            L("WING", 482, 1107.5f, fn); L("ON", 482, 1116, fp); L("OFF", 482, 1169, fp);
            TogS("EXT_LT_WING", 482, 1142, 2, 1, ToggleStyle.Bat, es);
            L("NAV & LOGO", 550.5f, 1107.5f, fn); L("2", 550.5f, 1116, fp); L("1", 577, 1143, fp); L("OFF", 550.5f, 1169, fp);
            TogS("EXT_LT_NAV_LOGO", 550.5f, 1142, 3, 2, ToggleStyle.Paddle, es);
            L("RWY TURN OFF", 362.5f, 1179, fn); L("ON", 362.5f, 1187.5f, fp); L("OFF", 362.5f, 1244.5f, fp);
            TogS("EXT_LT_RWY_TURN_OFF", 362.5f, 1216, 2, 1, ToggleStyle.Bat, es);
            WLn(409, 1183, 409, 1179, 436, 1179); WLn(470, 1179, 497, 1179, 497, 1183);
            L("LAND", 453, 1178.5f, fn); L("L", 420.5f, 1189.5f, fn); L("R", 489.5f, 1189.5f, fn);
            L("ON", 455, 1199, fp); L("OFF", 455, 1217, fp); L("RETRACT", 455, 1240, 7f);
            TogS("EXT_LT_LAND_L", 420.5f, 1216, 3, 2, ToggleStyle.Land, es);
            TogS("EXT_LT_LAND_R", 489.5f, 1216, 3, 2, ToggleStyle.Land, es);
            L("NOSE", 549.5f, 1191, fn); L("TO", 577, 1197.5f, fp); L("TAXI", 580, 1215.5f, fp); L("OFF", 579, 1234.5f, fp);
            TogS("EXT_LT_NOSE", 549.5f, 1216, 3, 2, ToggleStyle.Bat, es);

            // APU
            _ls = TextScale;
            FenixTitle("APU", 629, 1099.5f);
            L("MASTER SW", 628.5f, 1127, 6f);
            PB("APU_MASTER_SW", 628.5f, 1135, "FAULT", "ON");
            L("START", 628.5f, 1190, 6f);
            PB("APU_START", 628.5f, 1196.5f, "AVAIL", "ON");

            // INT LT
            FenixTitle("INT LT", 824, 1098.5f);
            L("OVHD INTEG LT", 699, 1099.5f, 5f);
            float[] integ = { -140, -105, -70, -35, 0, 35, 70, 105, 140 };
            _silk.Add(new OhArrowArc(699, 1137, 16 * 1.32f, -140, 140));
            Knob("INT_LT_OVHD_INTEG", 699, 1137, 16, 4, integ, KnobStyle.Fluted);
            L("OFF", 675, 1158, 5f); L("BRT", 722, 1158, 5f);
            if (TolOv) L("STBY COMPASS", 762.5f, 1104, 5f);   // (ToLiss: només STBY COMPASS)
            else { L("ICE IND &", 762.5f, 1099.5f, 5f); L("STBY COMPASS", 762.5f, 1108.5f, 5f); }
            Tog("INT_LT_ICE_IND_STBY_COMPASS", 762.5f, 1134, 2, 1, false, 9);
            L("OFF", 762.5f, 1163.5f, 5f);
            L("DOME", 816.5f, 1110, 5.5f); L("BRT", 848, 1119, 5f); L("DIM", 848, 1137, 5f); L("OFF", 848, 1154, 5f);
            Tog("INT_LT_DOME", 816.5f, 1137, 3, 2, true, 9);   // (Fenix: pala plana)
            L("ANN LT", 884, 1110, 5.5f); L("TEST", 914, 1119, 5f); L("BRT", 914, 1137, 5f); L("DIM", 914, 1154, 5f);
            var ann = Tog("INT_LT_ANN_LT", 884, 1137, 3, 1, false, 9);
            ann.OnChange = t => { _annMode = ((OhToggle)t).Index; Redraw(new RectangleF(0, 0, LW, CurLH)); };

            // SIGNS
            FenixTitle("SIGNS", 812.5f, 1178.5f);
            L("SEAT BELTS", 693, 1182.5f, 5.5f); L("ON", 693, 1190.5f, 5f); L("OFF", 693, 1244.5f, 5f);
            // (A320neo v2: ON / AUTO / OFF, com el NO SMOKING; captura del VC del Pere)
            Tog("SIGNS_SEAT_BELTS", 694, 1216, IniOv ? 3 : 2, 1, false, 10);
            if (IniOv) VT("AUTO", 721, 1218.5f, 4.8f);
            if (FbwOv && !IniOv) { L("NO PORTABLE", 750, 1174.5f, 5f); L("ELEC DEVICE", 750, 1182.5f, 5f); }   // (FBW, captura del Pere; el v2 diu NO SMOKING)
            else L("NO SMOKING", 750, 1182.5f, 5.5f);
            L("ON", 750, 1190.5f, 5f); L("OFF", 750, 1244.5f, 5f);
            VT("AUTO", 777, 1218.5f, 4.8f);
            Tog("SIGNS_NO_PED", 750, 1216, 3, 1, false, 10);
            L("EMER EXIT LT", 843, 1190, 5.5f);
            PB("SIGNS_EMER_EXIT_LT_PB", 816, 1198, "••", "OFF", 38, 38);
            L("ON", 897, 1203.5f, 5f); L("ARM", 900, 1220, 5f); L("OFF", 899.5f, 1236.5f, 5f);
            // (Fenix: més gran que els altres, i de les que s'estiren per moure-les)
            var eex = TogS("SIGNS_EMER_EXIT_LT", 868f, 1218.5f, 3, 1, ToggleStyle.LeverLock, 16.5f);
            eex.PullOut = true; eex.RestDeg = 10f;   // (Pere 2026-12-09: en repòs, 10° avall com les altres)
        }

        // ═══════════════════════════════ PANELL PRINCIPAL (pàgina 1) ═══════════════════════════════
        // Coordenades preses de la imatge de referència (2000 px d'ample) i convertides a unitats del panell
        // (×0.625). Totes les pantalles i finestres de dígits queden en negre.
        void BuildMain()
        {
            const float k = 0.625f;
            // vora de dalt de la franja fosca de la zona dels genolls (on s'acaba la tauleta): 800 + 64 × 844/1068
            const float KneeTop = 800f + 64f * (868f - 24f) / 1068f;
            RectangleF R(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * k, y0 * k, x1 * k, y1 * k);
            PointF Pt(float x, float y) => new(x * k, y * k);
            void Lb(string t, float x, float y, float size = 8.15f) => L(t, x * k, y * k, size);
            OhPushButton Pb(string id, float cx, float cy, float w, float h, string up, string lo, bool mom = false) =>
                PB(id, cx * k, cy * k - h * k / 2, up, lo, w * k, h * k, mom);
            OhKey KeyL(string id, float cx, float cy, float w, float h, string label, bool led = true, bool wide = true)
            {
                var kk = Key(id, (cx - w / 2) * k, (cy - h / 2) * k, w * k, h * k, label);
                kk.Led = led; kk.LedWide = wide;
                return kk;
            }

            // ── Glareshield ──
            // vora superior fosca inclinada
            // visera de pell negra: 70% del gruix d'abans (28 → 19,6), mantenint la vora de baix al mateix lloc
            // colze arrodonit (radi 500 de la maqueta)
            _silk.Add(new OhVisor(Oh.RoundAt(new[] { Pt(12, 190 + 8.4f), Pt(1090, 14 + 8.4f), Pt(1985, 14 + 8.4f) }, 1, 500 * k), 19.6f * k));
            // planxa esquerra (inclinada a dalt)
            // vora de dalt: la mateixa línia que l'EFIS (vora de baix de la visera + 10)
            {
                const float slope = 176f / 1078f;
                float yA = 218f - (15f - 12f) * slope + 10f, yB = 218f - (882f - 12f) * slope + 10f;
                _silk.Add(new OhPanel(new[] { Pt(15, yA), Pt(882, yB), Pt(882, 288), Pt(15, 288) },
                                      new[] { Pt(29, 228f - 17f * slope + 12), Pt(868, 228f - 856f * slope + 12), Pt(30, 276), Pt(868, 276) }));
            }
            Pb("MIP_AUTO_LAND", 175, 237, 44, 44, "AUTO", "LAND", true).UpperColor = Oh.White;
            ((OhPushButton)_byId["MIP_AUTO_LAND"]).LowerColor = Oh.White;
            var mw = Pb("MIP_MASTER_WARN", 580, 160, 44, 44, "MASTER", "WARN", true); mw.UpperColor = Oh.Red; mw.LowerColor = Oh.Red;
            var mc = Pb("MIP_MASTER_CAUT", 580, 240, 44, 44, "MASTER", "CAUT", true); mc.UpperColor = Oh.Amber; mc.LowerColor = Oh.Amber;
            Lb("CHRONO", 812, 122);
            Round("MIP_CHRONO", 815 * k, 160 * k, 12f);
            Lb("SIDE STICK PRIORITY", 812, 200);
            var ssp = Pb("MIP_SIDESTICK_PRIORITY", 813, 238, 36, 36, "→", "CAPT"); ssp.LowerColor = Oh.Green; ssp.UpperColor = Oh.Red;

            // panell EFIS: la vora de dalt segueix la rampa de la visera fins al seu punt d'inflexió (x=1090) i
            // després és horitzontal (mateixa separació de 10 que al tram pla)
            {
                const float slope = 176f / 1078f;                    // pendent de la vora de baix de la visera
                float yL = 218f - (890f - 12f) * slope + 10f;          // alçada de la vora a x = 890
                _silk.Add(new OhPanel(Oh.RoundAt(new[] { Pt(890, yL), Pt(1090, 52), Pt(1296, 52), Pt(1296, 288), Pt(890, 288) }, 1, 500 * k),
                                      new[] { Pt(904, 228f - 892f * slope + 12), Pt(1282, 64), Pt(904, 276), Pt(1282, 276) }));
            }
            // finestra del QNH (el rètol QNH/QFE va a dins, en taronja, i el valor el dona el simulador)
            Add(new OhBaroWindow("MIP_BARO_WIN", R(921, 104, 994, 150)));
            // QNH: rotatiu doble (base negra in Hg / hPa + pom blanc PULL STD) amb arc indicador a sobre
            Lb("in Hg", 910, 166, 8.15f); Lb("hPa", 1006, 166, 8.15f);
            _silk.Add(new OhArcDial(958 * k, 202 * k, 24.5f, -38, 38, new float[] { -38, 38 }, false));
            Add(new OhBaroKnob("MIP_BARO", 958 * k, 202 * k, 20.8f));   // 30% més gran
            // ratlla vertical que separa la zona QNH de la zona EFIS (ND)
            // (comença a l'alçada del centre del rotatiu de mode, com a la referència)
            _silk.Add(new OhLine(Oh.Silk, 1.1f, new[] { Pt(1019, 174), Pt(1019, 284) }));
            var fd = KeyL("MIP_EFIS_FD", 937, 262, 42, 28, "FD"); fd.On = true;
            KeyL("MIP_EFIS_LS", 987, 262, 42, 28, "LS");
            string[] ndKeys = { "CSTR", "WPT", "VOR.D", "NDB", "ARPT" };
            // 5 tecles repartides com si n'hi hagués 6 (ARPT al seu lloc, CSTR més a l'esquerra)
            float[] ndX = { 1031, 1087.25f, 1143.5f, 1199.75f, 1256 };
            for (int i = 0; i < 5; i++) KeyL("MIP_EFIS_" + ndKeys[i].Replace(".", ""), ndX[i], 95, 42, 30, ndKeys[i]);
            // selector de mode del ND
            // LS a 270º, NAV a 360º (dalt), PLAN a 90º; posicions repartides cada 45º
            float[] modeAng = { -90, -45, 0, 45, 90 };
            _silk.Add(new OhArcDial(1095 * k, 178 * k, 21f, -90, 90, modeAng, false));   // arc ajustat al rotatiu
            // quart de cercle ROSE: de LS a NAV per fora de l'escala, interromput per la paraula ROSE
            _silk.Add(new OhArcDial(1095 * k, 178 * k, 64f * k, -86, -74, Array.Empty<float>(), false));   // tram LS → ROSE
            _silk.Add(new OhArcDial(1095 * k, 178 * k, 64f * k, -56, -16, Array.Empty<float>(), false));   // tram ROSE → NAV
            var ndMode = Knob("MIP_ND_MODE", 1095 * k, 178 * k, 17.1f, 2, modeAng);   // 10% més petit
            ndMode.ZoneHalfWidth = 2f; ndMode.ZoneUp = 2f; ndMode.ZoneDown = 1.5f;     // zones grans: esquerra −, dreta +
            // etiquetes acostades a l'arc (menys del que s'ha reduït l'arc, perquè quedin més espaiades)
            Lb("ROSE", 1037, 151); Lb("LS", 1045, 178); Lb("VOR", 1062.9f, 139.7f); Lb("NAV", 1095, 129); Lb("ARC", 1127.1f, 139.7f); Lb("PLAN", 1155, 178);
            // selector d'abast del ND
            // 10 a 270º, 40 a 360º, 160 a 90º; posicions repartides cada 45º
            float[] rngAng = { -90, -45, 0, 45, 90, 135 };
            _silk.Add(new OhArcDial(1236 * k, 178 * k, 21f, -90, 135, rngAng, false));   // arc ajustat al rotatiu
            var ndRange = Knob("MIP_ND_RANGE", 1236 * k, 178 * k, 17.1f, 2, rngAng);   // 10% més petit
            ndRange.ZoneHalfWidth = 2f; ndRange.ZoneUp = 2f; ndRange.ZoneDown = 1.5f;
            Lb("10", 1184, 178); Lb("20", 1202.8f, 144.8f); Lb("40", 1236, 129); Lb("80", 1269.2f, 144.8f); Lb("160", 1286, 178); Lb("320", 1270.6f, 212.6f);
            // ADF / OFF / VOR: palanques metàl·liques horitzontals (OFF al centre)
            // zones de toc: mateixa amplada que les del QNH (4 x 20,8) i un 25% més altes que la de la palanca
            var adf1 = TogS("MIP_EFIS_ADFVOR1", 1096 * k, 250 * k, 3, 1, ToggleStyle.Metal, 9.5f).MakeHorizontal();
            adf1.ZoneWidth = 4f * 20.8f; adf1.ZoneHeight = (adf1.Bounds.Height + 6f) * 1.25f;
            Lb("1", 1097, 222); Lb("ADF", 1055, 252); Lb("VOR", 1137, 252); Lb("OFF", 1097, 280);
            var adf2 = TogS("MIP_EFIS_ADFVOR2", 1236 * k, 250 * k, 3, 1, ToggleStyle.Metal, 9.5f).MakeHorizontal();
            adf2.ZoneWidth = 4f * 20.8f; adf2.ZoneHeight = (adf2.Bounds.Height + 6f) * 1.25f;
            Lb("2", 1237, 222); Lb("ADF", 1195, 252); Lb("VOR", 1277, 252); Lb("OFF", 1237, 280);

            // FCU
            // cargols a les cantonades, mateix patró que el de baix a la dreta del mòdul de WARN/CAUT (14 del costat, 12 de dalt/baix)
            _silk.Add(new OhPanel(new[] { Pt(1302, 50), Pt(1980, 50), Pt(1980, 288), Pt(1302, 288) },
                                  new[] { Pt(1316, 62), Pt(1966, 62), Pt(1316, 276), Pt(1966, 276) }));
            Add(new OhFcuDisplay("MIP_FCU_DISP", R(1345, 60, 1950, 115)));   // pantalla del FCU (dades del simulador)
            // SPD / HDG: rotatius simples (sense anell de selecció), 4 zones de toc: PUSH, PULL, gir esquerra / dreta.
            // Les zones dels dos rotatius gairebé es toquen (mig ample 1,8r); SPD/MACH queda just a l'esquerra de les del SPD.
            const float fcuZw = 1.8f;
            const float spdMachX = (1388f * 0.625f - fcuZw * 20f - 8f) / 0.625f;
            Lb("SPD", spdMachX, 125); Lb("MACH", spdMachX, 170);
            Round("MIP_FCU_SPD_MACH", spdMachX * k, 146 * k, 8f).HitPad = 0f;
            Add(new OhBaroKnob("MIP_FCU_SPD", 1388 * k, 176 * k, 20f, zoneHalfWidth: fcuZw, face: KnobFace.Spd));
            Add(new OhBaroKnob("MIP_FCU_HDG", 1505 * k, 176 * k, 20f, zoneHalfWidth: fcuZw, face: KnobFace.Hdg) { SingleZone = true });
            KeyL("MIP_FCU_LOC", 1505, 258, 46, 30, "LOC");
            WLn(1558 * k, 128 * k, 1558 * k, 272 * k);
            Lb("HDG", 1586, 133); Lb("TRK", 1586, 147); Lb("V/S", 1668, 133); Lb("FPA", 1668, 147);
            Round("MIP_FCU_HDGTRK_VSFPA", 1628 * k, 146 * k, 8f);
            KeyL("MIP_FCU_AP1", 1597, 192, 44, 44, "AP1");
            KeyL("MIP_FCU_AP2", 1657, 192, 44, 44, "AP2");
            KeyL("MIP_FCU_ATHR", 1628, 250, 44, 44, "A/THR");
            WLn(1700 * k, 128 * k, 1700 * k, 272 * k);
            // ALT: rotatiu doble com el del QNH (anell negre 100 / 1000 + pom estriat de 8 ones, PUSH / PULL),
            // amb un anell circular al voltant i les marques de 100 i 1000
            _silk.Add(new OhArcDial(1750 * k, 176 * k, 24.5f, -180, 180, new float[] { -38, 38 }, false));
            Lb("100", 1716, 131); Lb("1000", 1785, 131);
            Add(new OhBaroKnob("MIP_FCU_ALT", 1750 * k, 176 * k, 20.8f, alt: true));   // mateixes zones de toc que el QNH
            // METRIC ALT entre l'ALT i el V/S (fora de les zones de toc de l'ALT)
            // zona de toc just el voltant negre, tocant la zona de la dreta de l'ALT (cx + 2r)
            const float metricX = (1750f * 0.625f + 2f * 20.8f + 8f) / 0.625f;
            Lb("METRIC", metricX, 168); Lb("ALT", metricX, 182);
            Round("MIP_FCU_METRIC_ALT", metricX * k, 145 * k, 8f).HitPad = 0f;
            KeyL("MIP_FCU_EXPED", 1755, 255, 48, 30, "EXPED");
            // V/S: idèntic al SPD, amb dues fletxes en semicercle a l'esquerra (UP amunt, DN avall)
            _silk.Add(new OhArrowArc(1900 * k, 172 * k, 19f * 1.4f, -95, -30));
            _silk.Add(new OhArrowArc(1900 * k, 172 * k, 19f * 1.4f, -85, -150));
            Lb("UP", 1893, 128); Lb("DN", 1893, 216);   // just a continuació de la punta de cada fletxa
            Add(new OhBaroKnob("MIP_FCU_VS", 1900 * k, 172 * k, 19f, zoneHalfWidth: fcuZw, face: KnobFace.Spd));
            Lb("PUSH", 1958, 150); Lb("TO", 1958, 164); Lb("LEVEL", 1958, 178); Lb("OFF", 1958, 192);
            KeyL("MIP_FCU_APPR", 1908, 255, 48, 30, "APPR");

            // ombra de la visera sobre el mòdul esquerre, l'EFIS i el FCU (per sobre dels botons)
            Add(new OhVisorShadow(Oh.RoundAt(new[] { Pt(7, 218.8f), Pt(12, 218), Pt(1090, 42), Pt(1990, 42) }, 2, 500 * k), k, "MIP_VISOR_SHADOW", 0.75f));

            // llavi inferior del glareshield amb les sortides d'aire
            _silk.Add(new OhPoly(new[] { Pt(12, 294), Pt(1985, 294), Pt(1985, 332), Pt(12, 332) },
                                 Color.FromArgb(38, 44, 51), Color.FromArgb(12, 14, 17), true));   // franja fosca entre glareshield i panell
            // ombra de la franja sobre el PFD, ND, ECAM i LDG GEAR (mateixos paràmetres que la visera)
            Add(new OhVisorShadow(new[] { Pt(7, 332), Pt(1990, 332) }, k, "MIP_LIP_SHADOW"));
            // cantell de la carcassa dels mòduls: menja la part de dalt de la franja fosca (1/4 de la seva alçada)
            _silk.Add(new OhCasingEdge(R(12, 288, 1985, 294 + (332 - 294) * 0.25f)));
            // tres poms cònics que pengen de la part plana de sota del glareshield (franja fosca de 294 a 332):
            // surten a un 65% de la franja i fan un 75% de la seva alçada (com a la captura del Fenix)
            {
                float f0 = 294 * k, fh = (332 - 294) * k;
                int ki = 0;
                foreach (float vx in new float[] { 842, 1408, 1876 })
                    Add(new OhLipKnob("MIP_LIP_KNOB_" + ++ki, vx * k, f0 + 0.65f * fh, 0.75f * fh));
            }

            // ── Panell principal ──
            // planxa de l'esquerra (PFD/ND i zona dels genolls)
            // (s'acaba on s'acaba la tauleta dels genolls: per sota només hi ha la franja fosca, sense cargols)
            _silk.Add(new OhPanel(new[] { Pt(15, 338), Pt(872, 338), Pt(872, KneeTop), Pt(15, KneeTop) },
                                  new[] { Pt(28, 352), Pt(858, 352) }));
            // planxa central i dreta
            // (sense el cargol de dalt a la dreta: quedaria al graó del panell LDG GEAR i semblaria un quart cargol seu)
            _silk.Add(new OhPanel(new[] { Pt(880, 338), Pt(1982, 338), Pt(1982, 1178), Pt(880, 1178) },
                                  new[] { Pt(894, 352), Pt(894, 1164), Pt(1968, 1164) }));

            // pantalles (en negre)
            // pantalles: el vidre de cadascuna és un forat a la finestra de l'app (s'hi veuen les pantalles d'X-Plane de sota)
            // vidres (forats) de 725 x 705 px a 4K (1 unitat de referència = 1,92 px), centrats on eren
            RectangleF Glass(float cx, float cy) => R(cx - 725f / 1.92f / 2f, cy - 705f / 1.92f / 2f, cx + 725f / 1.92f / 2f, cy + 705f / 1.92f / 2f);
            var gPfd = Glass(226, 572); var gNd = Glass(661, 572); var gEwd = Glass(1470, 545); var gSd = Glass(1471, 943);
            _silk.Add(new OhBezel(R(24, 372, 428, 772), gPfd));      // PFD
            _silk.Add(new OhBezel(R(454, 372, 868, 772), gNd));      // ND
            _screenGlass.AddRange(new[] { gPfd, gNd, gEwd, gSd });
            _silk.Add(new OhBezel(R(1254, 344, 1686, 736), gEwd));  // ECAM superior
            _silk.Add(new OhBezel(R(1254, 744, 1686, 1136), gSd));   // ECAM inferior

            // zona dels genolls: taula plegable, recolzapeus i caixa central, centrats sota el PFD + ND (maqueta aprovada)
            // franja fosca: de la vora esquerra a la dreta de la planxa i fins a baix de tot de la pàgina
            // (la pàgina comença a MainTopCut: la vora de baix de tot és MainTopCut + MainLH; a l'esquerra, des de la vora
            //  del marc del panell, perquè no hi quedi cap tira d'un altre color)
            var knee = new OhKneeConsole(24 * k, 800 * k, (868 - 24) * k, 7f, 872 * k, MainTopCut + MainLH + 1);
            _silk.Add(knee);
            _kneeRect = knee.Band;
            // quadrant de gas (mòdul opcional, botó TH): a sota del rectangle que hi ha sota l'ND, centrat amb ell
            // (més gran: la carcassa comença just sota la llengüeta i tapa el cargol; l'espai de dalt de l'element
            //  només el fa servir el pom quan la palanca és a TO GA)
            _throttle = Add(new OhThrottle("MIP_THROTTLE", R(556, 742, 776, 1146)) { Shown = _throttleShown, FenixStyle = true, Compact = true, Calib = _calib, Z = ModZ });
            if (_thBox is RectangleF thb) _throttle.Box = thb;   // (moure'l i redimensionar-lo amb F12)
            // mòdul FLAP (botó FLAP): per defecte a l'esquerra del TH, de la mateixa alçada; amb F12 es mou i es redimensiona
            {
                var th = R(556, 742, 776, 1146);
                _flapMod = Add(new OhFlapsModule("MIP_FLAPS_MOD", "PED_FLAPS") { Shown = _flapShown, Calib = _calib, Z = ModZ });
                _flapDefault = new RectangleF(th.X - th.Width * 0.05f - th.Height * OhFlapsModule.Ratio, th.Y, 0, th.Height);
                _flapMod.Box = FlapModuleBox ?? _flapDefault;
                _flapMod.Lever.Owner = this;
                _byId[_flapMod.Lever.Id] = _flapMod.Lever;   // SetFlaps i les ordres van a la palanca
                // mòdul SPEED BRAKE (botó SPD BRK): per defecte a l'esquerra del FLAP, de la mateixa alçada
                _sbMod = Add(new OhSpeedBrakeModule("MIP_SPEEDBRAKE_MOD", "PED_SPEEDBRAKE") { Shown = _sbShown, Calib = _calib, Z = ModZ });
                _sbDefault = new RectangleF(_flapDefault.X - th.Width * 0.05f - th.Height * OhSpeedBrakeModule.Ratio, th.Y, 0, th.Height);
                _sbMod.Box = SpeedBrakeModuleBox ?? _sbDefault;
                _sbMod.Lever.Owner = this;
                _byId[_sbMod.Lever.Id] = _sbMod.Lever;
                // mòdul ENG MASTER (botó ENG MASTER): per defecte just a sobre del SPEED BRAKE i el FLAP, 0,6 de l'alçada del TH (es mou amb F12)
                _engMod = Add(new OhEngModule("MIP_ENG_MOD") { Shown = _engShown, Calib = _calib, Z = ModZ });
                float eh = th.Height * 0.6f;
                _engDefault = new RectangleF(_sbDefault.X, th.Y - th.Width * 0.05f - eh, 0, eh);
                _engMod.Box = EngModuleBox ?? _engDefault;
                foreach (var ep in _engMod.Parts) { ep.Owner = this; _byId[ep.Id] = ep; }   // posicions, llums i ordres
                // mòdul ECAM CP (botó ECAM CP): per defecte a la dreta de l'ENG MASTER, de la mateixa alçada (es mou amb F12)
                _ecpMod = Add(new OhEcpModule("MIP_ECP_MOD") { Shown = _ecpShown, Calib = _calib, Z = ModZ });
                _ecpDefault = new RectangleF(_engDefault.X + eh * OhEngModule.Ratio + th.Width * 0.05f, _engDefault.Y, 0, eh);
                _ecpMod.Box = EcpModuleBox ?? _ecpDefault;
                foreach (var kp in _ecpMod.Parts) { kp.Owner = this; _byId[kp.Id] = kp; }   // llums i ordres

                // (Pere 2026-12-04) mòduls PARK BRK, COM1 (RMP 1) i COM2 (RMP 2): trossos del pedestal tal qual
                // (A320PedClipModule.cs), per defecte en una fila a sobre de l'ENG MASTER, de la mateixa alçada (es mouen amb F12)
                if (!_isOverlay)
                {
                    _modDonor = new A320OverheadControl(true, true);   // pedestal de mostra (no es mostra mai)
                    var dEls = _modDonor._pages[2].Els; var dSilk = _modDonor._pages[2].Silk;
                    const float pk = PedK;
                    RectangleF Pr(float x0, float y0, float x1, float y1) => RectangleF.FromLTRB(x0 * pk, y0 * pk, x1 * pk, y1 * pk);
                    OhPedClipModule Clip(string id, RectangleF src, OhSilk? plate, IEnumerable<OhSilk> silk, bool shown)
                    {
                        var m = Add(new OhPedClipModule(id, src, plate, silk, OhPedClipModule.TakeParts(dEls, src)) { Shown = shown, Calib = _calib, Z = ModZ });
                        foreach (var p in m.Parts) Register(p);   // posicions, llums, pantalles i ordres
                        return m;
                    }
                    // PARKING BRK sense el RUD TRIM: de la ratlla que els separa (2525) cap avall; la planxa comença una mica
                    // més amunt perquè hi càpiga el rètol, i sense la ratlla
                    var pbSrc = Pr(810, 2505, 1145, 2750);
                    var pbPlate = new OhPanel(pbSrc, new[] { 2715 * pk }, new[] { 2715 * pk }, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>());
                    _pbMod = Clip("MIP_PARKBRK_MOD", pbSrc, pbPlate, OhPedClipModule.TakeSilk(dSilk, pbSrc).Where(s => s is not OhLine), _pbShown);
                    // RMP 1 i 2 sense la fila de baix (Pere 2026-12-04: de NAV amb la tapa fins a l'interruptor ON / OFF, i el
                    // rètol STBY NAV): la planxa s'acaba sota la fila HF1 / HF2 / AM, amb els DZUS de baix sota d'aquesta fila,
                    // i la roda doble una mica més amunt (només al mòdul: el pedestal no canvia)
                    const float RmpCut = 1114, RmpKnobUp = 10;
                    OhPedClipModule Rmp(string id, float x0, float x1, string p, bool shown)
                    {
                        var full = Pr(x0, 866, x1, 1182); var src = Pr(x0, 866, x1, RmpCut);
                        var plate = new OhPanel(src, new[] { 915 * pk, 1092 * pk }, new[] { 915 * pk, 1092 * pk }, 1.5f, 2.5f, Array.Empty<float>(), Array.Empty<float>());
                        var silk = OhPedClipModule.TakeSilk(dSilk, full).Where(s => s is not OhPanel && s.Bounds.Bottom <= 1095 * pk);
                        var m = Clip(id, src, plate, silk, shown);
                        foreach (var e in m.Parts) if (e.Id == p + "_TUNING_KNOB") m.Shift[e] = new PointF(0, -RmpKnobUp * pk);
                        return m;
                    }
                    _rmp1Mod = Rmp("MIP_RMP1_MOD", SideL0, SideL1, "PED_RMP1", _rmp1Shown);
                    _rmp2Mod = Rmp("MIP_RMP2_MOD", SideR0, SideR1, "PED_RMP2", _rmp2Shown);
                    // (Pere 2026-12-30) per defecte, una fila JUST A SOTA del PFD + ND (abans queien a sobre del PFD):
                    // la vora de baix del PFD/ND és 772; els posem a sota, alineats a l'esquerra amb el PFD, de la mida que
                    // en Pere havia calibrat (≈ 0,36 de l'alçada del TH) perquè la fila acabi sota la vora dreta de l'ND.
                    // Es mouen i es redimensionen amb F12; aquests valors només valen quan encara no hi ha cap Box desat.
                    float gap = th.Width * 0.05f, ry = 792f * k, rh = Math.Max(40f, th.Height * 0.36f), rx = 30f * k;
                    _pbDefault = new RectangleF(rx, ry, 0, rh);
                    _rmp1Default = new RectangleF(_pbDefault.X + rh * _pbMod.Aspect + gap, ry, 0, rh);
                    _rmp2Default = new RectangleF(_rmp1Default.X + rh * _rmp1Mod.Aspect + gap, ry, 0, rh);
                    _pbMod.Box = _pbBox ?? _pbDefault;
                    _rmp1Mod.Box = _rmp1Box ?? _rmp1Default;
                    _rmp2Mod.Box = _rmp2Box ?? _rmp2Default;
                    // creu blanca de tancar de cada mòdul (per sobre de tots)
                    Add(new OhModuleCloser("MIP_MOD_CLOSE", () => Modules, CloseModule) { Z = ModZ + 1 });
                }
            }

            // TERR ON ND (capità)
            // DCDU, tapa cega, TERR ON ND i ISIS pujats en bloc: la vora de baix del DCDU alineada amb la de l'ECAM inferior
            const float Up = 40f;
            // Columna entre l'ND i l'ECAM, copiada de la captura del Fenix: matrícula, placa LIMIT SPD, ISIS empotrat amb
            // el forat de la pantalla (pop-out), TERR ON ND i el forat enfonsat; a sota, el DCDU
            void Lp(string t, float x, float y, float size, Color? c = null) =>
                _silk.Add(new OhLabel(t, x * k, y * k, size, c ?? Oh.Silk, false, allowBelowMin: true));   // lletra petita de placa

            // placa de la matrícula (el text s'hi posarà més endavant)
            // (ISIS un 10% més alt cap amunt: la placa LIMIT SPD puja 18; la matrícula puja una mica i és una mica més baixa)
            _silk.Add(new OhRegPlate(R(932, 348, 1192, 393), 8 * k));

            // placa LIMIT SPD (línia fina, text petit com al real)
            const float Lu = 18;
            _silk.Add(new OhRoundOutline(R(1085, 418 - Lu, 1189, 532 - Lu), 4 * k, (474 - Lu) * k));
            const float ps = 5.3f;
            Lp("LIMIT", 1102, 427 - Lu, ps); Lp("SPD(IAS)", 1159, 427 - Lu, ps);
            Lp("VLE", 1100, 442 - Lu, ps); Lp("280KT/M67", 1160, 442 - Lu, ps);
            Lp("VLO", 1100, 454 - Lu, ps); Lp("EXT 250KT", 1160, 454 - Lu, ps);
            Lp("RET 220KT", 1167, 467 - Lu, ps);
            Lp("VFE", 1100, 488 - Lu, ps);
            Lp("1", 1132, 481 - Lu, ps); Lp("230KT", 1171, 481 - Lu, ps);
            Lp("1+F", 1132, 492 - Lu, ps); Lp("215KT", 1171, 492 - Lu, ps);
            Lp("2", 1132, 501 - Lu, ps); Lp("200KT", 1171, 501 - Lu, ps);
            Lp("3", 1132, 511 - Lu, ps); Lp("185KT", 1171, 511 - Lu, ps);
            Lp("FULL", 1124, 522 - Lu, ps); Lp("177KT", 1171, 522 - Lu, ps);

            // ISIS: cos empotrat amb les cantonades aixamfranades (un 10% més alt, cap amunt); al mig, el forat per al
            // seu pop-out
            {
                const float l = 1040, r = 1233, t = 526, b = 722, c = 14;
                var pts = new[] { Pt(l + c, t), Pt(r - c, t), Pt(r, t + c), Pt(r, b - c), Pt(r - c, b), Pt(l + c, b), Pt(l, b - c), Pt(l, t + c) };
                // (del mateix color que la planxa: empotrat, no negre)
                _silk.Add(new OhInsetPanel(pts, new float[pts.Length].Select(_ => 2f * k).ToArray(), Array.Empty<PointF>()));
            }
            // forat: el mateix marge (5) entre BUGS/LS i el forat que entre el forat i ATT/RST
            _silk.Add(new OhDarkWindow(R(1066, 548, 1214, 701)));
            _silk.Add(new OhDarkWindow(R(1223, 569, 1229, 577)));   // sensor de llum
            var gIsis = R(1068, 550, 1212, 699);
            _screenGlass.Add(gIsis);   // forat (vidre 4): s'hi encaixa la finestra pop-out de l'ISIS
            _isisV2 = Add(new OhIsis("MIP_ISIS_SCREEN", gIsis));   // (v2: l'ISIS la pinta l'app; sense dades no es pinta)
            AddPopHints();
            Key("MIP_ISIS_BUGS", 1088 * k, 533 * k, 38 * k, 12 * k, "BUGS").BigText = true;
            Key("MIP_ISIS_LS", 1154 * k, 533 * k, 38 * k, 12 * k, "LS").BigText = true;
            Key("MIP_ISIS_PLUS", 1047 * k, 570 * k, 13 * k, 33 * k, "+").BigText = true;
            Key("MIP_ISIS_MINUS", 1047 * k, 634 * k, 13 * k, 33 * k, "-").BigText = true;
            Key("MIP_ISIS_RST", 1088 * k, 704 * k, 35 * k, 12 * k, "RST").BigText = true;
            Lp("ATT", 1072, 710, 6f);
            Lp("BARO", 1168, 716, 5.5f);   // a l'esquerra del pom, que no el tapi
            {
                // pom el doble de gran, sencer per sota del forat (sobresurt del cos de l'ISIS i tapa una mica la part de
                // dalt del forat enfonsat); tres àrees clicables tan amples com el diàmetre del pom: −, PUSH i +
                var baro = Knob("MIP_ISIS_BARO", 1210 * k, 723 * k, 13f, 0, Enumerable.Range(0, 12).Select(i => i * 30f).ToArray(), KnobStyle.Round);
                baro.Wrap = true;
                baro.ZoneHalfWidth = 3f; baro.ZoneUp = 1.1f; baro.ZoneDown = 1.1f;
                baro.PushZone = true;
                baro.SendSteps = true;   // gir: INC / DEC
            }

            // TERR ON ND (capità): panell empotrat amb 2 cargols en diagonal; les cantonades de dalt a la dreta i de baix a
            // l'esquerra fan el graó del panell dels frens (dos girs de 90° amb radi petit)
            {
                var pts = new[]
                {
                    Pt(912, 677), Pt(1010, 677), Pt(1010, 697), Pt(1024, 697),   // graó de dalt a la dreta
                    Pt(1024, 816), Pt(926, 816), Pt(926, 796), Pt(912, 796)      // graó de baix a l'esquerra
                };
                var radii = new[] { 6f, 5f, 3.5f, 3.5f, 6f, 5f, 3.5f, 3.5f }.Select(x => x * k).ToArray();
                _silk.Add(new OhInsetPanel(pts, radii, new[] { Pt(927, 706), Pt(1009, 800) }));
            }
            Lb("TERR ON ND", 958, 688, 7.2f);
            Lp("403VU", 1004, 706, 4.5f, Color.FromArgb(70, 130, 215));
            Pb("MIP_TERR_ON_ND_1", 962, 724, 36, 36, "••", "ON");

            // forat enfonsat sota l'ISIS, amb les cantonades aixamfranades; s'allarga per baix fins a prop del DCDU (sense tocar-lo)
            {
                const float l = 1038, r = 1226, t = 729, b = 944, c = 22;
                _silk.Add(new OhRecess(new[] { Pt(l + c, t), Pt(r - c, t), Pt(r, t + c), Pt(r, b - c), Pt(r - c, b), Pt(l + c, b), Pt(l, b - c), Pt(l, t + c) }, 2.2f * k));
            }
            // (Pere 2026-12-11) DDRMI del FF dins el forat (només amb el FF i l'opció activada; vegeu A320Ddrmi.cs)
            _ddrmi = Add(new OhDdrmi("MIP_DDRMI", R(1050, 738, 1214, 936)) { Shown = _ddrmiShown });

            // DCDU (pantalla negra amb tecles laterals)
            // (21 unitats més a la dreta: centrat entre la vora de la planxa i el marc de l'ECAM; text de les tecles més gran)
            const float Dx = 21;
            _silk.Add(new OhScreen(R(880 + Dx, 996 - Up, 1206 + Dx, 1176 - Up), R(930 + Dx, 1016 - Up, 1156 + Dx, 1152 - Up), 6f, true));
            string[] dl = { "BRT", "DIM", "MSG-", "MSG+", "", "" };
            string[] dr = { "PRINT", "PGE-", "PGE+", "", "" };
            for (int i = 0; i < dl.Length; i++) { var dk = Key("MIP_DCDU_L" + i, (890 + Dx) * k, (1016 - Up + i * 22) * k, 28 * k, 15 * k, dl[i]); dk.Momentary = true; dk.BigText = true; }
            for (int i = 0; i < dr.Length; i++) { var dk = Key("MIP_DCDU_R" + i, (1166 + Dx) * k, (1032 - Up + i * 22) * k, 30 * k, 15 * k, dr[i]); dk.Momentary = true; dk.BigText = true; }

            // LDG GEAR / BRK FAN / AUTO BRK / A-SKID / TERR ON ND: un sol panell empotrat (maqueta "Panells LDG GEAR i
            // rellotge"), amb 3 cargols; quatre cantonades amb graó (dos girs de 90° amb radi petit), una de 90° amb radi
            // (baix a l'esquerra de la columna del TERR) i el racó de dins arrodonit
            {
                const float oL = 1714, iL = 1734, oR = 1978, iR = 1962, top = 340, cut = 1905, midB = 522, bot = 646, iRb = 1956;
                const float st = 3.5f, cr = 5f;
                var pts = new[]
                {
                    Pt(iL, top), Pt(iR, top), Pt(iR, 369), Pt(oR, 369), Pt(oR, 621), Pt(iRb, 621), Pt(iRb, bot),
                    Pt(cut, bot), Pt(cut, midB), Pt(iL, midB), Pt(iL, 505), Pt(oL, 505), Pt(oL, 369), Pt(iL, 369)
                };
                var radii = new[] { cr, cr, st, st, st, st, cr, 7f, 12f, cr, st, st, st, st }.Select(r => r * k).ToArray();
                _silk.Add(new OhInsetPanel(pts, radii, new[] { Pt(1726, 392), Pt(1968, 420), Pt(1916, 632) }));
            }
            Lb("LDG GEAR", 1806, 352);
            for (int i = 0; i < 3; i++)
            {
                var gi = Add(new OhGearInd("MIP_GEAR_IND_" + i, R(1740 + i * 45, 362, 1780 + i * 45, 402)));
                gi.Down = 1f;   // tren baixat i blocat: triangle verd encès
            }
            WLn(1896 * k, 346 * k, 1896 * k, 414 * k);
            Lb("BRK FAN", 1930, 352);
            var bf = Pb("MIP_BRK_FAN", 1930, 383, 40, 40, "HOT", "ON"); bf.UpperColor = Oh.Amber;
            WLn(1742 * k, 416 * k, 1954 * k, 416 * k);
            Lb("AUTO/BRK", 1806, 428);
            Lb("LO", 1756, 443); Lb("MED", 1801, 443); Lb("MAX", 1858, 443);
            foreach (var (id, x) in new[] { ("LO", 1756f), ("MED", 1801f), ("MAX", 1858f) })
            {
                var ab = Pb("MIP_AUTOBRK_" + id, x, 474, 40, 40, "DECEL", "ON"); ab.UpperColor = Oh.Green;
            }
            WLn(1896 * k, 422 * k, 1896 * k, 502 * k);   // separació entre AUTO BRK i A/SKID
            Lb("A/SKID &", 1932, 426); Lb("N/W STRG", 1932, 440);
            TogS("MIP_ASKID_NWSTRG", 1922 * k, 476 * k, 2, 0, ToggleStyle.Bat, 10f);
            Lb("ON", 1958, 458); Lb("OFF", 1958, 494);
            WLn(1742 * k, 508 * k, 1954 * k, 508 * k);

            // TERR ON ND (primer oficial): columna de baix a la dreta del mateix panell, 20 unitats més estreta per l'esquerra
            Lb("TERR ON ND", 1941, 536);
            Pb("MIP_TERR_ON_ND_2", 1941, 572, 40, 40, "••", "ON");

            // rellotge (pantalles en negre): panell empotrat amb les cantonades aixamfranades i sense cargols,
            // 16 unitats més a la dreta perquè no toqui el marc de l'ECAM superior
            {
                const float l = 1702, r = 1892, t = 530, b = 716, c = 20;
                var pts = new[] { Pt(l + c, t), Pt(r - c, t), Pt(r, t + c), Pt(r, b - c), Pt(r - c, b), Pt(l + c, b), Pt(l, b - c), Pt(l, t + c) };
                _silk.Add(new OhInsetPanel(pts, new float[pts.Length], Array.Empty<PointF>()));
            }
            const float cdx = 16;
            // dial: cara gris fosc amb tres subpantalles negres (CHR, UTC, ET) i la seva serigrafia blanca i blava
            {
                const float l = 1732 + cdx, r = 1830 + cdx, cx = (l + r) / 2;
                _silk.Add(new OhBlock(R(l, 552, r, 694), Color.FromArgb(44, 48, 53), Color.FromArgb(27, 29, 33), 4f));
                var blue = Color.FromArgb(70, 130, 215);
                // blanc: un 15% més petit que la serigrafia normal; blau: diminut com al real (82% de la mida mínima de
                // l'app; si no, HR/MO, MIN/DY i SEC/Y no hi caben en una fila)
                // (CHR, UTC i ET: un 10% més petites encara, també per sota de la mida mínima, com al real)
                const float wSz = 6.93f * 0.9f, bSz = Oh.MinSilk * 0.82f;
                void Lw(string t, float x, float y) => _silk.Add(new OhLabel(t, x * k, y * k, wSz * _ls, Oh.Silk, true, allowBelowMin: true));
                void Lbl(string t, float x, float y) => _silk.Add(new OhLabel(t, x * k, y * k, bSz, blue, false, allowBelowMin: true));   // fina, com al real
                // HR / ET / MIN baixen fins a tocar la vora del dial (+7) i aquesta alçada es reparteix entre les
                // tres subpantalles (+7/3 cadascuna)
                const float dh = 7f / 3f;
                Lw("CHR", cx, 559);
                _silk.Add(new OhDarkWindow(R(l + 8, 565, r - 8, 589 + dh)));
                // pantalles amb els dígits (les omple el simulador amb SetClock)
                Add(new OhClockDisplay("MIP_CLK_CHR_DISP", R(l + 8, 565, r - 8, 589 + dh)));
                Add(new OhClockDisplay("MIP_CLK_UTC_DISP", R(l + 5, 611 + dh, r - 5, 635 + 2 * dh), smallTail: 2));
                Add(new OhClockDisplay("MIP_CLK_ET_DISP", R(l + 8, 649 + 2 * dh, r - 8, 673 + 3 * dh)));
                Lbl("MIN", cx - 26, 595 + dh); Lbl("SEC", cx + 26, 595 + dh);
                Lw("UTC", cx, 605 + dh);
                _silk.Add(new OhDarkWindow(R(l + 5, 611 + dh, r - 5, 635 + 2 * dh)));
                Lbl("HR/MO", cx - 33, 641 + 2 * dh); Lbl("MIN/DY", cx, 641 + 2 * dh); Lbl("SEC/Y", cx + 33, 641 + 2 * dh);
                _silk.Add(new OhDarkWindow(R(l + 8, 649 + 2 * dh, r - 8, 673 + 3 * dh)));
                Lbl("HR", cx - 26, 688); Lw("ET", cx, 688); Lbl("MIN", cx + 26, 688);
            }
            // rètol temporal just a sobre del panell del rellotge (sense tapar-lo): p.ex. "Compta l'app" del v2
            Add(new OhNote("MIP_CLK_NOTE", R(1684, 458, 1910, 527)));   // (alçada: lletra entre mig de les dues provades)
            Lb("RST", 1714 + cdx, 546); Lb("CHR", 1846 + cdx, 546);
            Round("MIP_CLK_RST", (1714 + cdx) * k, 580 * k, 6f);
            Round("MIP_CLK_CHR", (1846 + cdx) * k, 580 * k, 6f);
            Lb("DATE", 1712 + cdx, 636);
            // polsador (com al real): la data es veu a la pantalla UTC només mentre es manté premut
            Round("MIP_CLK_DATE", (1712 + cdx) * k, 614 * k, 6.5f).Hold = true;
            // selectors de 3 posicions amb pom de fletxa (com a la captura): GPS / INT / SET i RUN / STP / RST,
            // amb la primera posició a dalt a l'esquerra del pom i les altres dues a la dreta
            // fletxes sense base, a tocar de la finestra; les etiquetes (mida mínima) dins del panell del rellotge
            // GPS / RUN a la dreta (no toquen la pantalla); INT, SET, STP, RST un 15% més petites i una mica més avall.
            // Dues zones de toc per selector: la meitat esquerra gira en sentit antihorari, la dreta en sentit horari.
            const float kx = 1857, tx = 1881, small = 6.93f;
            Lb("GPS", kx + 5, 603); Lb("INT", tx, 616, small); Lb("SET", tx, 636, small);
            // cada clic gira 7,5° més que al principi (passos de 67,5° i 62,5°), amb la posició de partida a -25°
            var gps = Knob("MIP_CLK_GPS", kx * k, 624 * k, 5.3f, 0, new float[] { -25, 42.5f, 105 }, KnobStyle.Arrow);
            Lb("RUN", kx + 5, 657); Lb("STP", tx, 670, small); Lb("RST", tx, 690, small);
            var run = Knob("MIP_CLK_RUN", kx * k, 678 * k, 5.3f, 0, new float[] { -25, 42.5f, 105 }, KnobStyle.Arrow);
            run.MomentaryIndex = 2; run.MomentaryReturn = 1;   // RST té molla: torna sol a STP
            // zones de toc grans: el doble d'altes i el triple d'amples que la primera versió (1,3 x 1,5 radis)
            foreach (var kn in new[] { gps, run }) { kn.ZoneHalfWidth = 3.9f; kn.ZoneUp = 3f; kn.ZoneDown = 3f; }

            // palanca del tren (com a la captura del Fenix): panell empotrat amb la cantonada de dalt a l'esquerra molt
            // arrodonida, dues cantonades aixamfranades amb un cargol cadascuna (dalt a la dreta i baix a l'esquerra);
            // ranura ampla a l'esquerra, fletxes buides i UP / DOWN a la dreta
            {
                const float l = 1720, r = 1836, t = 740, b = 958, c = 12;
                var pts = new[] { Pt(l, t), Pt(r - c, t), Pt(r, t + c), Pt(r, b), Pt(l + c, b), Pt(l, b - c) };
                var radii = new[] { 16f, 0f, 0f, 6f, 0f, 0f }.Select(x => x * k).ToArray();
                // cargols una mica cap endins, sense tocar el xamfrà de la cantonada
                _silk.Add(new OhInsetPanel(pts, radii, new[] { Pt(1818, 759), Pt(1738, 943) }));
            }
            Lb("UP", 1800, 768); Lb("DOWN", 1802, 940);
            _silk.Add(new OhHollowArrow(1802 * k, 777 * k, 816 * k, 6.5f * k, 2.4f * k, 15 * k, true, false));
            _silk.Add(new OhHollowArrow(1802 * k, 918 * k, 838 * k, 6.5f * k, 2.4f * k, 15 * k, false, true));
            Add(new OhRedArrow("MIP_GEAR_ARROW", 1802 * k, 918 * k, 838 * k, 6.5f * k, 2.4f * k, 15 * k));
            // ranura més curta (retallada per baix): avall, el pom (54 d'alt) queda a sota, fora de la ranura
            Add(new OhGearLever("MIP_GEAR_LEVER", 1756 * k, 791 * k, 879 * k, 12f * k, 54f * k));

            // indicador de pressió de frens (ACCU PRESS / BRAKES): panell empotrat aixamfranat, sense cargols
            {
                const float l = 1856, r = 1984, t = 812, b = 944, c = 16;
                var pts = new[] { Pt(l + c, t), Pt(r - c, t), Pt(r, t + c), Pt(r, b - c), Pt(r - c, b), Pt(l + c, b), Pt(l, b - c), Pt(l, t + c) };
                _silk.Add(new OhInsetPanel(pts, new float[pts.Length].Select(_ => 2f * k).ToArray(), Array.Empty<PointF>()));
            }
            Add(new OhBrakeGauge("MIP_BRAKE_GAUGE", 1920 * k, 878 * k, 37f));

            // tots els botons i tecles del panell principal amb l'estil validat (marc fosc, cara enfonsada)
            foreach (var el in _els)
            {
                if (el is OhPushButton pbm) pbm.Mip = true;
                else if (el is OhKey km) km.Mip = true;
            }
        }

        /// <summary>Cargols grans de la planxa principal (cap de tornavís, com els Dzus però més grossos).</summary>
        void Oh_BigScrews(PointF[] pts)
        {
            foreach (var p in pts) _silk.Add(new OhScrewSilk(p.X, p.Y, 7.5f));
        }

        void FirePanel(string p, float titleX, string title, float ag1X, float ag2X, float fireX, float testX)
        {
            L(title, titleX, 176, 20f, false);
            L("AGENT 1", ag1X, 175, 6f); L("AGENT 2", ag2X, 175, 6f);
            var ag1 = PB(p + "_AGENT1", ag1X, 185, "SQUIB", "DISCH", 42, 36, true);
            var ag2 = PB(p + "_AGENT2", ag2X, 185, "SQUIB", "DISCH", 42, 36, true);
            var fire = new OhFireButton(p + "_FIRE", new RectangleF(fireX, 203, 86, 54));
            Guarded(fire, Oh.GuardRed, 60);
            L("TEST", testX, 238, 6f);
            Round(p + "_FIRE_TEST", testX, 258, 10).OnChange = _ => FlashTest(2.5f, p + "_FIRE", p + "_AGENT1", p + "_AGENT2");
            // FIRE premut → s'encenen els SQUIB; disparar un agent amb SQUIB encès → DISCH
            fire.OnChange = _ =>
            {
                SetLegend(p + "_AGENT1", fire.In ? 1f : 0f, null);
                SetLegend(p + "_AGENT2", fire.In ? 1f : 0f, null);
            };
            ag1.OnChange = _ => { if (ag1.UpperLevel > 0.5f) SetLegend(ag1.Id, null, 1f); };
            ag2.OnChange = _ => { if (ag2.UpperLevel > 0.5f) SetLegend(ag2.Id, null, 1f); };
        }

        // ───────────────────────────── Columna dreta ─────────────────────────────
        void BuildRight()
        {
            // ACP
            Panel(946, 14, 280, 160);
            if (FenixOvhd) { BuildFenixAcp(); if (FbwOv) Panel(946, 180, 280, 170); else BuildFenixRmp(); goto FltCtl2; }   // (FBW: sense RMP, panell buit)
            float[] xs = { 980, 1014, 1048, 1083, 1118, 1153, 1188 };
            string[] tx = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
            for (int i = 0; i < 7; i++)
            {
                if (i < 5) { var k = Key("ACP_CALL_" + tx[i], xs[i] - 14, 22, 28, 13, "CALL"); k.LitText = true; }
                else if (i == 5) { var k = Key("ACP_CALL_MECH", xs[i] - 14, 22, 28, 13, "MECH"); k.LitText = true; }
                else L("ATT", xs[i], 28, 6f);
                L(tx[i], xs[i], 44, 5.5f);
                Vol("ACP_VOL_" + tx[i], xs[i], 66, 12);
            }
            VT("VOICE", 957, 104, 5f);
            L("INT", 980, 86, 5f); L("RAD", 980, 121, 5f);
            // l'ACP no té espai per a la mida d'EXT LT: és l'únic interruptor més petit
            TogS("ACP_INT_RAD", 980, 104, 3, 1, ToggleStyle.Bat, 11f);
            VT("LS", 1012, 104, 5f);
            Vol("ACP_VOL_LS", 1033, 104, 12);
            VT("MKR", 1088, 104, 5f);
            Vol("ACP_VOL_MKR", 1068, 104, 12);
            Key("ACP_CALL_X1", 1102, 97, 28, 13, "CALL").LitText = true;
            Key("ACP_CALL_X2", 1136, 97, 28, 13, "CALL").LitText = true;
            Key("ACP_RESET", 1172, 97, 26, 13, "").Momentary = true;
            VT("RESET", 1214, 104, 5f);
            L("1 - VOR - 2", 997, 133, 5.5f); L("1 - ADF - 2", 1065, 133, 5.5f); L("1 - SAT - 2", 1135, 133, 5.5f); L("PA", 1188, 133, 5.5f);
            string[] nav = { "VOR1", "VOR2", "ADF1", "ADF2", "SAT1", "SAT2", "PA" };
            for (int i = 0; i < 7; i++) Vol("ACP_VOL_" + nav[i], xs[i], 154, 11);

            // RMP
            Panel(946, 180, 280, 170);
            L("ACTIVE", 1015, 192, 8f); L("STBY/CRS", 1152, 192, 8f);
            Seg("RMP_ACTIVE", 972, 201, 88, 30, "123.750", 6);
            var xfer = Key("RMP_XFER", 1066, 205, 38, 22, "");
            xfer.Arrows = true; xfer.Momentary = true;
            Seg("RMP_STBY", 1110, 201, 88, 30, "132.500", 6);
            xfer.OnChange = _ =>
            {
                var a = (OhSeg7)_byId["RMP_ACTIVE"]; var s = (OhSeg7)_byId["RMP_STBY"];
                string t = a.Text; SetDisplay("RMP_ACTIVE", s.Text); SetDisplay("RMP_STBY", t);
            };
            void RKey(string id, float x, float y, string label, string? group, bool on = false, float w = 30)
            {
                var k = Key(id, x, y, w, 17, label); k.Led = true; k.Group = group; k.On = on;
            }
            RKey("RMP_VHF1", 954, 240, "VHF1", "COM", true);
            RKey("RMP_VHF2", 990, 240, "VHF2", "COM");
            RKey("RMP_VHF3", 1026, 240, "VHF3", "COM");
            RKey("RMP_HF1", 966, 266, "HF1", "COM");
            Round("RMP_SEL", 1012, 278, 7);
            L("SEL", 1012, 265.5f, 5f);
            RKey("RMP_HF2", 1030, 266, "HF2", "COM");
            RKey("RMP_AM", 1066, 266, "AM", null);
            float[] dk = new float[12];
            for (int i = 0; i < 12; i++) dk[i] = i * 30f;
            var big = Knob("RMP_TUNING_KNOB", 1150, 264, 22, 0, dk, KnobStyle.Round);
            big.Wrap = true;
            Title("STBY NAV", 1048, 296, 952, 1150, 6.5f);
            RKey("RMP_NAV", 964, 308, "NAV", null);
            RKey("RMP_VOR", 999, 308, "VOR", "NAV");
            RKey("RMP_ILS", 1034, 308, "ILS", "NAV");
            RKey("RMP_MLS", 1069, 308, "MLS", "NAV");
            RKey("RMP_ADF", 1104, 308, "ADF", "NAV");
            RKey("RMP_BFO", 1139, 308, "BFO", null);
            L("ON", 1194, 292, 5.5f); L("OFF", 1194, 344, 5.5f);
            Tog("RMP_ON_OFF", 1194, 319, 2, 0, false, 8);

            // FLT CTL 2 (Fenix: el panell buit a dalt i el FLT CTL a sota, a la mateixa alçada que el FLT CTL 1)
            FltCtl2:
            if (TolOv) { BuildTolissRightLower(); return; }   // (ToLiss: FLT CTL 2 al costat de l'ELEC i la resta més avall)
            float fy = FenixOvhd ? 450 - 357 : 0;
            Panel(946, 357 + fy, 280, FenixOvhd ? 94 : 86);
            L("FLT CTL", 1086, 367 + fy, 10f);
            L("ELAC 2", 1000, 380 + fy); L("SEC 2", 1057, 380 + fy); L("SEC 3", 1113, 380 + fy); L("FAC 2", 1169, 380 + fy);
            PB("FLTCTL_ELAC2", 1000, 389 + fy, "FAULT", "OFF");
            PB("FLTCTL_SEC2", 1057, 389 + fy, "FAULT", "OFF");
            PB("FLTCTL_SEC3", 1113, 389 + fy, "FAULT", "OFF");
            PB("FLTCTL_FAC2", 1169, 389 + fy, "FAULT", "OFF");

            if (FenixOvhd) Panel(946, 357, 280, 86); else Panel(946, 450, 280, 94);   // (FBW / ToLiss: buit)

            // Panell inferior dret
            _silk.Add(new OhPanel(new PointF[] { new(946, 550), new(1226, 550), new(1226, 1098), new(946, 1248) },
                                  new PointF[] { new(952.9f, 570), new(1219.1f, 570), new(1219.1f, 1078), new(952.9f, 1228) }, true, 1.5f, 2.5f));
            // (Fenix: CARGO HEAT, només la meitat dreta: HOT AIR, AFT ISOL VALVE i el pom AFT)
            // (FBW: CARGO VENT, només AFT ISOL VALVE a la dreta; ToLiss: CARGO HEAT sencer, FWD a l'esquerra i AFT a la dreta)
            if (IniOv) { BuildFenixRightLower(); return; }   // (A320neo v2: sense CARGO VENT / HEAT, panell buit fins a CARGO SMOKE)
            L(FenixOvhd && !FbwOv ? "CARGO HEAT" : "CARGO VENT", FbwOv ? 1072 : 1086, 566, 10f);
            if (FbwOv) WLn(1081, 578, 1081, 730);
            else if (FenixOvhd) WLn(1086, 578, 1086, 730); else WLn(1066, 578, 1066, 724);   // (Fenix: separador al mig, fins a la ratlla de CARGO SMOKE)
            if (!FenixOvhd || TolOv)
            {
                bool tl = TolOv;
                L(tl ? "FWD ISOL VALVE" : "AFT ISOL VALVE", 1008, 581, 5f);
                PB(tl ? "CARGO_FWD_ISOL_VALVE" : "CARGO_AFT_ISOL_VALVE_1", 1008, 589, "FAULT", "OFF");
                Box(tl ? "FWD" : "AFT", 1022, 650, 6f);
                TempKnob("CARGO_TEMP_1", 1022, 690);
                L("COLD", 994, 719, 5.5f); L("HOT", 1052, 719, 5.5f);
            }
            if (FbwOv)
            {
                L("AFT ISOL VALVE", 1178, 581, 5f);
                PB("CARGO_AFT_ISOL_VALVE_2", 1178, 590, "FAULT", "OFF");
                BuildFenixRightLower(); return;
            }
            L("HOT AIR", 1112, 581, 5.5f);
            PB("CARGO_HOT_AIR", 1112, 590, "FAULT", "OFF");
            L("AFT ISOL VALVE", 1180, 581, 5f);
            PB("CARGO_AFT_ISOL_VALVE_2", 1180, 590, "FAULT", "OFF");
            Box("AFT", 1148, 650, 6f);
            TempKnob("CARGO_TEMP_2", 1148, 690);
            L("COLD", 1120, 719, 5.5f); L("HOT", 1178, 719, 5.5f);

            if (FenixOvhd) { BuildFenixRightLower(); return; }
            Title("CARGO SMOKE", 1086, 738, 952, 1220);
            L("FWD", 990, 749); L("AFT", 1180, 749); L("TEST", 1086, 756, 5f);
            PB("CARGO_SMOKE_FWD", 990, 757, "SMOKE", "••");
            PB("CARGO_SMOKE_AFT", 1180, 757, "SMOKE", "••");
            RoundF("CARGO_SMOKE_TEST", 1086, 774, 11).OnChange = _ => FlashTest(2.5f, "CARGO_SMOKE_FWD", "CARGO_SMOKE_AFT", "CARGO_DISCH_1", "CARGO_DISCH_2");
            PB("CARGO_DISCH_1", 1086, 800, "DISCH", "AGENT2");
            PB("CARGO_DISCH_2", 1086, 852, "DISCH", "DISCH2");
            L("AGENT 1", 1040, 862, 5.5f); L("AGENT 2", 1040, 884, 5.5f);
            L("AGENT 1", 1132, 862, 5.5f); L("AGENT 2", 1132, 884, 5.5f);
            RedGuard("CARGO_AGENT_FWD", 992, 856, "••", "••", 36, 38, true);
            RedGuard("CARGO_AGENT_AFT", 1180, 856, "••", "••", 36, 38, true);

            Title("VENTILATION", 1088, 916, 952, 1220);
            L("BLOWER", 990, 928); L("EXTRACT", 1052, 928); L("CAB FANS", 1176, 928);
            PB("VENT_BLOWER", 990, 937, "FAULT", "OVRD");
            VT("AUTO", 1020, 957, 5f);
            PB("VENT_EXTRACT", 1052, 937, "FAULT", "OVRD");
            VT("AUTO", 1082, 957, 5f);
            PB("VENT_CAB_FANS", 1176, 937, "••", "OFF");
            if (FenixOvhd) { WLn(1140, 926, 1140, 982); WLn(1096, 1000, 1096, 1072); }   // (Fenix: separadors de CAB FANS i de MAN START)

            Title("ENG", 1086, 992, 952, 1220);
            L("MAN START", 1019, 1004, 6f);
            WLn(972, 1004, 990, 1004); WLn(1048, 1004, 1066, 1004);
            L("1", 990, 1013, 6f); L("2", 1048, 1013, 6f);
            GrayGuard("ENG_MAN_START1", 990, 1021, "••", "ON", 42, 40);
            GrayGuard("ENG_MAN_START2", 1048, 1021, "••", "ON", 42, 40);

            if (FenixOvhd) WLn(960, 1070, 1192, 1070);   // (Fenix: ratlla blanca damunt de WIPER i RAIN RPLNT)
            L("WIPER", 1028, 1082, 7f); L("OFF", 1028, 1093, 6f);
            // (Fenix: OFF a les 12, SLOW i FAST més avall, amb arc i fletxes de OFF a SLOW i de SLOW a FAST)
            float[] wip = FenixOvhd ? new float[] { 0, 62, 120 } : new float[] { -15, 45, 105 };
            _silk.Add(new OhDial(1028, 1134, 24.5f, wip, null, 5f));
            if (FenixOvhd) { _silk.Add(new OhArrowArc(1028, 1134, 26.5f, 4, 58) { Thick = 0.7f }); _silk.Add(new OhArrowArc(1028, 1134, 26.5f, 66, 116) { Thick = 0.7f }); }
            Knob("WIPER_2", 1028, 1134, 22, 0, wip);
            L("SLOW", 1070, 1113, 6f); L("FAST", 1068, 1163, 6f);
            L("RAIN RPLNT", 1124, 1084);
            RoundF("RAIN_RPLNT_2", 1124, 1111, 13);
        }

        // ───────────────────── (Proposta Fenix) part de dalt de l'overhead, captures de Pere 2026-12-05 ─────────────────────

        /// <summary>Línia verda prima del Fenix (HYD / FUEL).</summary>
        void GLn(params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            _silk.Add(new OhLine(G, 1.6f, pts));
        }
        /// <summary>Claudàtor verd prim "⊓" per sobre d'un rètol (ENG 1 PUMP, ELEC PUMP, L TK PUMPS…).</summary>
        void GBr(float x0, float x1, float y, float down = 2.8f) => GLn(x0, y + down, x0, y, x1, y, x1, y + down);
        /// <summary>Rètol de mida fixa (sense l'escala de text de l'overhead): per a les peces copiades del pedestal.</summary>
        void LF(string t, float x, float y, float size, bool bold = true) => _silk.Add(new OhLabel(t, x, y, size, Oh.Silk, bold));

        /// <summary>ADIRS: ON BAT amb marc, IR amb FAULT / OFF, rotatius més grans amb arc i els cargols de dins.</summary>
        void BuildFenixAdirs()
        {
            L("ADIRS", 167, 214, 11f);
            if (!FbwOv) _silk.Add(new OhFenixBezel(new RectangleF(141, 223.5f, 52, 25)));   // (FBW: la finestra ON BAT sense marc)
            _silk.Add(new OhDarkWindow(new RectangleF(146, 228, 42, 16)));
            Add(new OhLitText("ADIRS_ON_BAT", new RectangleF(146, 228, 42, 16), "ON BAT", Oh.Amber));
            float[] irx = { 82, 166, 250 };
            string[] ir = { "IR1", "IR3", "IR2" }, adr = { "ADR1", "ADR3", "ADR2" };
            float[] modeAng = { -55, 0, 55 };
            for (int i = 0; i < 3; i++)
            {
                float x = irx[i];
                L(ir[i], x, 265, 7f);
                PB("ADIRS_" + ir[i], x, 272, "FAULT", "OFF", momentary: FenixOnly);   // (Fenix: momentani, torna sol; Pere 2026-12-05)
                L("OFF", x - 37, 347, 6f); L("NAV", x, 324, 6.5f); L("ATT", x + 30, 345, 6f);
                _silk.Add(new OhDial(x, 362, 29, modeAng, null, 5f) { Arc = true, ArcFrom = -55, ArcTo = 55 });
                Knob("ADIRS_" + ir[i] + "_MODE", x, 362, 24, 0, modeAng);
                L(adr[i], x, 402, 7f);
                PB("ADIRS_" + adr[i], x, 408, "FAULT", "OFF", momentary: FenixOnly);
            }
            FenixScrew(126, 215); FenixScrew(211, 267); FenixScrew(47, 322); FenixScrew(279, 329);
        }

        /// <summary>
        /// (Proposta ToLiss, captures HD del Pere 2026-12-05) ADIRS nou, com el del Fenix: ADIRS, finestra ON BAT, IR1 / IR3 / IR2
        /// amb FAULT / OFF, rotatius OFF / NAV / ATT, i els ADR al panell de sota. Posicions mesurades de la captura.
        /// </summary>
        void BuildTolissAdirs()
        {
            L("ADIRS", 167, 128.5f, 11f);
            _silk.Add(new OhDarkWindow(new RectangleF(141, 143, 52, 25)));
            Add(new OhLitText("ADIRS_ON_BAT", new RectangleF(146, 148, 42, 16), "ON BAT", Oh.Amber));   // (Pere 2026-12-07: el ToLiss l'encén, ATA34 [12])
            float[] irx = { 82, 166, 250 };
            string[] ir = { "IR1", "IR3", "IR2" }, adr = { "ADR1", "ADR3", "ADR2" };
            float[] modeAng = { -55, 0, 55 };
            for (int i = 0; i < 3; i++)
            {
                float x = irx[i];
                L(ir[i], x, 185.5f, 7f);
                PB("ADIRS_" + ir[i], x, 190, "FAULT", "OFF");
                L("OFF", x - 35, 266, 6f); L("NAV", x, 246, 6.5f); L("ATT", x + 31, 258, 6f);
                _silk.Add(new OhDial(x, 279.5f, 27, modeAng, null, 5f) { Arc = true, ArcFrom = -55, ArcTo = 55 });
                Knob("ADIRS_" + ir[i] + "_MODE", x, 279.5f, 22, 0, modeAng);
                L(adr[i], x, 320, 7f);
                PB("ADIRS_" + adr[i], x, 327, "FAULT", "OFF");
            }
            FenixScrew(211, 183); FenixScrew(46, 237); FenixScrew(211, 370);
        }

        /// <summary>CKPT DOOR BK UP: palanca de bloqueig com la d'EMER EXIT LT (NORM / BK UP / OFF) amb tapa fosca de costat, i CTL.</summary>
        void BuildFenixCkptDoor()
        {
            L("CKPT  DOOR  BK  UP", 414, 38, 7f);
            L("NORM", 344, 73, 6.5f); L("BK UP", 344.5f, 88, 6.5f); L("OFF", 340, 103, 6.5f);
            var t = TogS("CKPT_DOOR_BKUP", 378, 88, 3, 0, ToggleStyle.LeverLock, 16.5f);
            t.PullOut = true;
            t.Deco = new OhAgentGuard(378, 88, 1)
            {
                Agent = false, OutW = 38f, InW = 9f, HalfH = 21.5f, NotchR = 14f,
                Col0 = Color.FromArgb(78, 80, 74), Col1 = Color.FromArgb(40, 42, 40), EdgeCol = Color.FromArgb(200, 14, 15, 16), HiCol = Color.FromArgb(70, 255, 255, 255)
            };
            L("CTL", 467, 59, 6.5f);
            // (Pere 2026-12-06) encara que no sigui operatiu, té OPEN / FAULT (s'encenen amb el TEST)
            var dc = PB("CKPT_DOOR_CTL", 468, 67, "OPEN", "FAULT"); dc.UpperColor = Oh.Amber; dc.LowerColor = Oh.Amber;
            FenixScrew(345, 27); FenixScrew(534, 27); FenixScrew(907, 24);
            FenixScrew(345, 125); FenixScrew(723, 126); FenixScrew(909, 126);
        }

        /// <summary>ENG / APU FIRE: tapes de marc vermell amb finestra, TEST de punt blanc, separadors i cargols com al Fenix.</summary>
        void BuildFenixFire()
        {
            VT("FIRE", 328, 217); VT("FIRE", 926, 217);
            WLn(321, 190, 321, 243); WLn(933, 190, 933, 243);
            WLn(559, 157, 559, 275); WLn(698, 157, 698, 275);
            void Side(string p, float titleX, string title, float ag1X, float ag2X, float fireCx, float testX)
            {
                L(title, titleX, 169, 20f, false);
                L("AGENT 1", ag1X, 172.5f, 6.5f); L("AGENT 2", ag2X, 172.5f, 6.5f);
                var ag1 = PB(p + "_AGENT1", ag1X, 179, "SQUIB", "DISCH", 38, 37, true);
                var ag2 = PB(p + "_AGENT2", ag2X, 179, "SQUIB", "DISCH", 38, 37, true);
                var fire = new OhFireButton(p + "_FIRE", new RectangleF(fireCx - 52, 206, 104, 48)) { Fenix = true };
                var gd = Guarded(fire, Oh.GuardRed, 0);
                gd.FireFrame = true;
                gd.Cover = RectangleF.FromLTRB(fireCx - 58.25f + 3.5f, 191 + 3.5f, fireCx + 58.25f - 3.5f, 260 - 3.5f);
                L("TEST", testX, 229, 6.5f);
                var tb = Round(p + "_FIRE_TEST", testX, 243, 10);
                tb.DotKey = true;
                tb.OnChange = _ => FlashTest(2.5f, p + "_FIRE", p + "_AGENT1", p + "_AGENT2");
                // (sense simulador) SQUIB en estirar, DISCH en disparar; amb simulador, SQUIB / DISCH són els de l'avió (regla d'or, Pere 2026-12-07)
                fire.OnChange = _ =>
                {
                    if (SimDriven) return;
                    SetLegend(p + "_AGENT1", fire.In ? 1f : 0f, null);
                    SetLegend(p + "_AGENT2", fire.In ? 1f : 0f, null);
                };
                ag1.OnChange = _ => { if (!SimDriven && ag1.UpperLevel > 0.5f) SetLegend(ag1.Id, null, 1f); };
                ag2.OnChange = _ => { if (!SimDriven && ag2.UpperLevel > 0.5f) SetLegend(ag2.Id, null, 1f); };
            }
            Side("ENG1", 449.5f, "ENG 1", 363, 534.5f, 447.5f, 361);
            Side("ENG2", 808, "ENG 2", 723.5f, 894.5f, 810, 897);
            L("APU", 629, 159.5f, 16f, false);
            var apuFire = new OhFireButton("APU_FIRE", RectangleF.FromLTRB(580, 184.5f, 678, 232)) { Fenix = true };
            var ag = Guarded(apuFire, Oh.GuardRed, 0);
            ag.FireFrame = true;
            ag.Cover = RectangleF.FromLTRB(571.5f + 3.5f, 170 + 3.5f, 686.5f - 3.5f, 239 - 3.5f);
            var apuAg = PB("APU_AGENT", 582.5f, 246.5f, "SQUIB", "DISCH", 38, 37, true);
            L("AGENT", 621, 271.5f, 6.5f);
            L("TEST", 674, 247.5f, 6.5f);
            var at = Round("APU_FIRE_TEST", 675.5f, 263, 10);
            at.DotKey = true;
            at.OnChange = _ => FlashTest(2.5f, "APU_FIRE", "APU_AGENT");
            apuFire.OnChange = _ => { if (!SimDriven) SetLegend("APU_AGENT", apuFire.In ? 1f : 0f, null); };
            apuAg.OnChange = _ => { if (!SimDriven && apuAg.UpperLevel > 0.5f) SetLegend("APU_AGENT", null, 1f); };
            foreach (float x in new[] { 364.5f, 535.5f, 715, 894.5f }) FenixScrew(x, 160.5f);
            foreach (float x in new[] { 360.5f, 534, 723.5f, 897.5f }) FenixScrew(x, 274);
            WLn(334.5f, 281, 352, 281); WLn(367.5f, 281, 526, 281); WLn(541.5f, 281, 558, 281);
            WLn(603, 281, 716.5f, 281); WLn(733, 281, 923.5f, 281);
        }

        /// <summary>HYD / FUEL: línies verdes primes com al Fenix (amb el pont a BLUE), PTU entre claudàtors, separador blanc.</summary>
        void BuildFenixHydFuel()
        {
            VT("HYD", 329, 373); VT("HYD", 924, 373);
            WLn(322, 338, 322, 408.5f); WLn(931, 338, 931, 408.5f);
            VT("FUEL", 329, 467); VT("FUEL", 924, 467);
            WLn(322, 431, 322, 502.5f); WLn(931, 431, 931, 502.5f);
            if (!TolOv && !FbwOv) L("40 VU", 916, 300, 5.5f, false);   // (ToLiss i FBW: sense)
            Box("GREEN", 449.5f, 299); Box("BLUE", 629, 299); Box("YELLOW", 812.5f, 299);
            // fletxes cap amunt sota de cada caixa
            Arrow(449.5f, 310.5f, 270); Arrow(629, 310.5f, 270); Arrow(812.5f, 310.5f, 270);
            // GREEN ← … ← PTU → YELLOW, amb un pont sobre la línia de BLUE
            LnW(2.8f, 449.5f, 306, 449.5f, 363);   // (Fenix: verticals de les bombes gruixudes, la resta primes; Pere 2026-12-05)
            var bridge = new List<float> { 449.5f, 318.7f, 620.3f, 318.7f };
            for (int i = 0; i <= 12; i++) { double a = Math.PI * i / 12; bridge.Add(629 - 8.7f * (float)Math.Cos(a)); bridge.Add(318.7f + 8.7f * (float)Math.Sin(a)); }
            bridge.AddRange(new[] { 711f, 318.7f });
            GLn(bridge.ToArray());
            GLn(736, 318.7f, 812.5f, 318.7f);
            Arrow(490, 318.7f, 180); Arrow(672.5f, 318.7f, 180); Arrow(776, 318.7f, 0);
            GLn(714, 312, 711, 312, 711, 325.4f, 714, 325.4f); GLn(733, 312, 736, 312, 736, 325.4f, 733, 325.4f);
            L("PTU", 723.5f, 318.7f, 6.5f);
            // BLUE: ELEC PUMP, i RAT MAN ON → BLUE
            LnW(2.8f, 629, 306, 629, 354);
            GLn(568.5f, 335, 629, 335); Arrow(598, 335, 0);
            GLn(565.5f, 329.3f, 568.5f, 329.3f, 568.5f, 342.5f, 565.5f, 342.5f);
            L("RAT MAN ON", 539, 335);
            // YELLOW: ENG 2 PUMP, i ramal cap a l'ELEC PUMP groga
            LnW(2.8f, 812.5f, 306, 812.5f, 363);
            GLn(812.5f, 327, 876, 327, 876, 347.3f); Arrow(847, 327, 180);
            GBr(420.5f, 475, 363); L("ENG 1 PUMP", 447.5f, 368.7f);
            PB("HYD_ENG1_PUMP", 447.5f, 376, "FAULT", "OFF");
            if (FenixOnly)
            {
                // (Pere 2026-12-06) tapa vermella igual que la de MAN ON d'EMER ELEC PWR, amb polsador rodó (fix al Fenix) a dins
                var rat = Guarded(new OhRoundButton("HYD_RAT_MAN_ON", 537, 373.5f, 13f) { DarkKey = true, Ring = true, Latched = true, Housing = new RectangleF(537 - 21, 350.5f, 42, 46) }, Oh.GuardRed, 235);
                rat.Cover = new RectangleF(537 - 21, 350.5f, 42, 46);
            }
            else if (TolOv || IniOv) RedRoundGuard("HYD_RAT_MAN_ON", 537, 350.5f, 38, 60);   // (v2: Pere 2026-12-09, rodó com al VC)
            else RedGuard("HYD_RAT_MAN_ON", 537, 350.5f, "••", "••", 38, 60, true);
            GBr(601.5f, 656.5f, 354); L("ELEC PUMP", 629, 358.5f);
            GrayGuard("HYD_BLUE_ELEC_PUMP", 629, 368, "FAULT", "OFF", 42, 46);
            VT("AUTO", 659, 399.5f, 5.5f);
            PB("HYD_PTU", 721.5f, 331.5f, "FAULT", "OFF");
            VT("AUTO", 749.5f, 361, 5.5f);
            GBr(787, 841.5f, 363); L("ENG 2 PUMP", 814, 368.7f);
            PB("HYD_ENG2_PUMP", 811.5f, 376, "FAULT", "OFF");
            GBr(849.5f, 904, 347.3f); L("ELEC PUMP", 876.5f, 353);
            PB("HYD_YELLOW_ELEC_PUMP", 874, 362.5f, "FAULT", "ON");
            FenixScrew(361.5f, 325.5f); FenixScrew(898.5f, 327); FenixScrew(702.5f, 396);
            WLn(327.5f, 421.2f, 920, 421.2f);

            // FUEL
            Box("ENG 1", 445, 439); Box("APU", 568.5f, 439); Box("ENG 2", 812, 439);
            L("X FEED", 627.5f, 428);
            PB("FUEL_XFEED", 629, 436.5f, "OPEN", "ON");
            Arrow(445, 450.7f, 270); Arrow(568.5f, 450.7f, 270); Arrow(812, 450.7f, 270);
            LnW(2.8f, 445, 446, 445, 476.8f); GLn(568.5f, 446, 568.5f, 462); LnW(2.8f, 812, 446, 812, 476.8f);
            GLn(445, 462, 609.7f, 462); GLn(648.3f, 462, 812, 462);
            if (TolOv || FbwOv)
            {
                // (ToLiss i FBW, captures del Pere: el CTR TK no puja a la línia de dalt; transvasament cap als dipòsits L i R amb fletxa,
                //  i els dos CTR TK units per sota del X FEED; L XFR / R XFR en lloc de PUMP 1 / 2)
                GLn(388, 483, 388, 477.8f, 497, 477.8f, 497, 489.5f, 553.5f, 489.5f, 553.5f, 484, 577, 484);
                Arrow(512.6f, 489.5f, 180);
                GLn(617.7f, 484, 650.8f, 484);
                GLn(680, 484, 707.2f, 484, 707.2f, 489.5f, 759.8f, 489.5f, 759.8f, 477.8f, 861, 477.8f, 861, 483);
                Arrow(748, 489.5f, 0);
                L("CTR TK", 590.4f, 484); L("CTR TK", 664.4f, 484);
                L("L TK PUMPS", 443, 483); L("1", 419, 491.5f); L("2", 470, 491.5f);
                L("L XFR", 575, 492); L("MODE SEL", 629, 492); L("R XFR", 682, 492);
            }
            else
            {
            GLn(573.7f, 462, 573.7f, 483.8f); GLn(681.6f, 462, 681.6f, 483.8f);
            GLn(550.5f, 486.6f, 550.5f, 483.8f, 577.7f, 483.8f); GLn(675, 483.8f, 704.8f, 483.8f, 704.8f, 486.6f);
            L("CTR TK", 592.5f, 483); L("CTR TK", 663.5f, 483);
            GBr(399, 490, 476.8f, 3.4f); GBr(767, 859, 476.8f, 3.4f);
            L("L TK PUMPS", 448.5f, 483); L("1", 419, 491.5f); L("2", 470, 491.5f);
            L("PUMP 1", 571, 491.5f); L("MODE SEL", 627.5f, 491.5f); L("PUMP 2", 681, 491.5f);
            }
            L("R TK PUMPS", 813, 483); L("1", 787, 491.5f); L("2", 838, 491.5f);
            PB("FUEL_L_TK_PUMP1", 418, 498, "FAULT", "OFF");
            PB("FUEL_L_TK_PUMP2", 470.5f, 498, "FAULT", "OFF");
            PB("FUEL_CTR_TK_L_XFR", 575, 498, "FAULT", "OFF");
            PB("FUEL_MODE_SEL", 628.5f, 498, "FAULT", "MAN");
            PB("FUEL_CTR_TK_R_XFR", 681.5f, 498, "FAULT", "OFF");
            PB("FUEL_R_TK_PUMP1", 786.5f, 498, "FAULT", "OFF");
            PB("FUEL_R_TK_PUMP2", 839.5f, 498, "FAULT", "OFF");
            FenixScrew(355.5f, 518); FenixScrew(902.5f, 518);
            WLn(323.5f, 548.4f, 924, 548.4f);
        }

        /// <summary>ACP: el mateix ACP del pedestal (aprovat), més petit perquè hi càpiga.</summary>
        void BuildFenixAcp()
        {
            const float kq = 0.525f, S = kq / 0.625f, ox = 946 - 62 * kq, oy = 14 - 1190 * kq;
            PointF Pt(float x, float y) => new(x * kq + ox, y * kq + oy);
            RectangleF RA(float cx, float cy, float w, float h) => new((cx - w / 2) * kq + ox, (cy - h / 2) * kq + oy, w * kq, h * kq);
            float[] keyX = { 141.5f, 202, 262, 323, 384, 444, 503.6f };
            float[] knX = { 135, 198, 259.5f, 321.5f, 382, 443.5f, 505.5f };
            string[] tx = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
            string[] top = { "VHF 1", "VHF 2", "VHF 3", "HF 1", "HF 2", "INT", "CAB" };
            string[] bot = { "VOR1", "VOR2", "MKR", FbwOv ? "LS" : "ILS", "", "ADF1", "ADF2" };   // (FBW, captura del Pere: LS i el cinquè sense rètol)
            string[] botId = { "VOR1", "VOR2", "MKR", "ILS", "X5", "ADF1", "ADF2" };
            for (int i = 0; i < 7; i++)
            {
                Add(new OhAcpKey("ACP_CALL_" + tx[i], RA(keyX[i], 1230, 50, 35), i < 5 ? "CALL" : i == 5 ? "MECH" : "ATT"));
                var tp = Pt(knX[i], 1272); LF(top[i], tp.X, tp.Y, 9f * S);
                Add(new OhAcpVol("ACP_VOL_" + tx[i], Pt(knX[i], 1302), S));
                var bp = Pt(knX[i], 1421.5f); if (bot[i].Length > 0) LF(bot[i], bp.X, bp.Y, 9f * S);
                Add(new OhAcpVol("ACP_VOL_" + botId[i], Pt(knX[i], 1449), S));
            }
            var ip = Pt(169, 1350); LF("INT", ip.X, ip.Y, 9f * S);
            var rp = Pt(169, 1408); LF("RAD", rp.X, rp.Y, 9f * S);
            var intRad = Add(new OhAcpIntRad("ACP_INT_RAD", Pt(169, 1379), S));
            if (FbwOv || TolOv) intRad.Snap(2);   // (FBW i ToLiss: sense posició al mig; a la captura del FBW, a RAD)
            Add(new OhAcpKey("ACP_VOICE", RA(266.5f, 1375, 54, 37), "VOICE", true, "ON") { Toggle = true });
            Add(new OhAcpKey("ACP_RESET", RA(327.4f, 1375, 54, 37), "RESET", true));
            Add(new OhAcpVol("ACP_VOL_PA", Pt(415.3f, 1372.5f), S));
            _silk.Add(new OhAcpPaSilk(ox, oy, kq));
            Add(new OhAcpKey("ACP_PA", RA(506, 1371, 52, 37), ""));
        }

        /// <summary>RMP: el mateix RMP nou del pedestal (aprovat), més petit perquè hi càpiga.</summary>
        void BuildFenixRmp()
        {
            Panel(946, 180, 280, 170);
            const float kq = 280f / 533f, S = kq / 0.625f, ox = 946 - 62 * kq, oy = 182 - 866 * kq;
            float X(float x) => x * kq + ox;
            float Yq(float y) => y * kq + oy;
            LF("ACTIVE", X(190), Yq(884), 11f * S); LF("STBY/CRS", X(452), Yq(884), 11f * S);
            Seg("RMP_ACTIVE", X(118), Yq(896), 152 * kq, 48 * kq, "123.750", 6);
            var xf = Key("RMP_XFER", X(304.5f), Yq(902), 44 * kq, 36 * kq, "");
            xf.ArrowDouble = true; xf.Arrows = true; xf.Momentary = true;
            Seg("RMP_STBY", X(383), Yq(896), 152 * kq, 48 * kq, "132.500", 6);
            xf.OnChange = _ =>
            {
                if (SimDriven) return;
                var a = (OhSeg7)_byId["RMP_ACTIVE"]; var s = (OhSeg7)_byId["RMP_STBY"];
                string t = a.Text; SetDisplay("RMP_ACTIVE", s.Text); SetDisplay("RMP_STBY", t);
            };
            OhKey RKey(string id, float cx, float cy, string label, string? group, bool on = false)
            {
                const float up = 7f, hh = 32 * 1.1f, w = 58;
                float ccy = cy + 16 - hh / 2 - up;
                var kk = Key(id, X(cx - w / 2), Yq(ccy - hh / 2), w * kq, hh * kq, label);
                kk.MaxText = 12f * S; kk.Momentary = false;
                kk.CornerR = 1.25f * S; kk.LedTri = true; kk.Group = group; kk.On = on;
                return kk;
            }
            RKey("RMP_VHF1", 117, 1004, "VHF1", "COM", true);
            RKey("RMP_VHF2", 186, 1004, "VHF2", "COM");
            RKey("RMP_VHF3", 259, 1004, "VHF3", "COM");
            RKey("RMP_HF1", 117, 1064, "HF1", "COM");
            Add(new OhSelInd("RMP_SEL", X(186), Yq(1051), 9.5f * S));
            RKey("RMP_HF2", 259, 1064, "HF2", "COM");
            RKey("RMP_AM", 328, 1064, "AM", null);
            float[] dk = new float[12];
            for (int i = 0; i < 12; i++) dk[i] = i * 30f;
            var tk = Knob("RMP_TUNING_KNOB", X(428 + 0.4f * 34f / 0.625f), Yq(1036), 34f * S, 0, dk, KnobStyle.Dual);
            tk.Wrap = true; tk.DualZones = true;
            tk.OnStep = (dir, fine) =>
            {
                if (SimDriven || _byId.GetValueOrDefault("RMP_STBY") is not OhSeg7 sd) return;
                if (!double.TryParse(sd.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double fq)) return;
                int mhz = (int)Math.Floor(fq), khz = (int)Math.Round((fq - mhz) * 1000);
                if (fine) khz = ((khz + dir * 25) % 1000 + 1000) % 1000;
                else mhz = 118 + ((mhz - 118 + dir) % 19 + 19) % 19;
                SetDisplay("RMP_STBY", $"{mhz}.{khz:000}");
            };
            _silk.Add(new OhTitle("STBY NAV", X(316), Yq(1112), X(110), X(500), 9f * S));
            var nav = RKey("RMP_NAV", 137, 1160, "NAV", null);
            RKey("RMP_VOR", 205, 1160, "VOR", "NAV");
            RKey("RMP_ILS", 270, 1160, TolOv ? "ILS" : "LS", "NAV");   // (ToLiss: ILS i MLS)
            RKey("RMP_MLS", 337, 1160, TolOv ? "MLS" : "GLS", "NAV");
            RKey("RMP_ADF", 402, 1160, "ADF", "NAV");
            RKey("RMP_BFO", 468, 1160, "BFO", null);
            var ng = Guarded(nav, Color.FromArgb(150, 158, 166), 40);
            ng.Cover = RectangleF.FromLTRB(nav.Bounds.X, nav.Bounds.Y - 11 * S, nav.Bounds.Right, nav.Bounds.Bottom);
            ng.OpenDeg = 115f;
            LF("ON", X(532), Yq(1108), 9f * S); LF("OFF", X(532), Yq(1170), 9f * S);
            TogS("RMP_ON_OFF", X(532), Yq(1140), 2, 0, ToggleStyle.Bat, 10f * S);
        }

        /// <summary>COCKPIT DOOR VIDEO (27VU): separador i polsador OFF a la dreta; la resta del panell, buida.</summary>
        /// <param name="dx">desplaçament respecte del panell de la columna dreta on es va dibuixar primer (946, 357)</param>
        void BuildFenixDoorVideo(float dx, float dy)
        {
            WLn(1145 + dx, 366 + dy, 1145 + dx, 431 + dy);
            L("COCKPIT", 1171 + dx, 371 + dy, 6.5f); L("DOOR VIDEO", 1171 + dx, 380.5f + dy, 6.5f);
            PB("COCKPIT_DOOR_VIDEO", 1171 + dx, 388 + dy, "••", "OFF");
            FenixScrew(1198.5f + dx, 372 + dy); FenixScrew(976 + dx, 426 + dy);
        }

        /// <summary>
        /// (Proposta Fenix, captura de Pere 2026-12-05) Columna dreta de CARGO SMOKE fins a baix: ratlla sencera per sobre de
        /// cada títol (títol gran sense ratlles), TEST d'èmbol, interruptors AGENT amb tapa vermella de costat, sense AUTO a
        /// VENTILATION, ENG centrat sobre el separador, MAN START amb claudàtors, i WIPER / RAIN RPLNT amb rètols grans.
        /// </summary>
        void BuildFenixRightLower()
        {
            if (!FenixOnly) { BuildSimSmokeVentEng(); goto Wiper; }
            WLn(953, 730, 1220, 730);
            FenixTitle("CARGO SMOKE", 1086, 740);
            L("FWD", 1006, 753, 7.5f); L("TEST", 1086, 753, 7.5f); L("AFT", 1166, 753, 7.5f);
            // (Pere 2026-12-06, captures del Fenix amb alarma) SMOKE vermell, sense punts a baix
            PB("CARGO_SMOKE_FWD", 1006, 760, "SMOKE", "").UpperColor = Oh.Red;
            PB("CARGO_SMOKE_AFT", 1166, 760, "SMOKE", "").UpperColor = Oh.Red;
            // TEST: es manté premut (DOWN en posar el dit, UP en treure'l); amb simulador, els llums són els de l'avió
            Add(new OhRoundButton("CARGO_SMOKE_TEST", 1086, 779, 17) { Plunger = true, Hold = true })
                .OnChange = _ => { if (!SimDriven) FlashTest(2.5f, "CARGO_SMOKE_FWD", "CARGO_SMOKE_AFT", "CARGO_DISCH_1", "CARGO_DISCH_2"); };
            PB("CARGO_DISCH_1", 1086, 808.5f, "DISCH", "");
            var cd2 = PB("CARGO_DISCH_2", 1086, 863, "DISCH 1", "DISCH 2");   // (captura del Fenix encesa: tots dos ambre)
            cd2.UpperColor = Oh.Amber; cd2.LowerColor = Oh.Amber;
            L("AGENT1", 1043, 872, 7f); L("AGENT2", 1043, 895, 7f);
            L("AGENT1", 1129, 872, 7f); L("AGENT2", 1129, 895, 7f);
            // (les tapes vermelles les dibuixa la mateixa palanca: es poden obrir i tancar tocant-les)
            TogS("CARGO_AGENT_FWD", 1004, 882, 3, 1, ToggleStyle.Metal, 10f).SideGuard = new OhAgentGuard(1004, 882, -1);
            TogS("CARGO_AGENT_AFT", 1168, 882, 3, 1, ToggleStyle.Metal, 10f).SideGuard = new OhAgentGuard(1168, 882, 1);

            WLn(953, 907, 1220, 907);
            FenixTitle("VENTILATION", 1086, 917);
            FenixScrew(1019, 921);
            L("BLOWER", 991, 926, 7f); L("EXTRACT", 1048, 926, 7f); L("CAB FANS", 1175, 926, 7f);
            PB("VENT_BLOWER", 991, 934, "FAULT", "OVRD");
            PB("VENT_EXTRACT", 1048, 934, "FAULT", "OVRD");
            PB("VENT_CAB_FANS", 1175, 934, "••", "OFF");
            WLn(1150, 919, 1150, 978);

            WLn(953, 984, 1220, 984);
            FenixTitle("ENG", 1086, 993);
            L("MAN START", 1016, 1002, 6.5f);
            WLn(969, 1006, 969, 1002, 990, 1002); WLn(1042, 1002, 1063, 1002, 1063, 1006);
            L("1", 990, 1010, 6.5f); L("2", 1047, 1010, 6.5f);
            GrayGuard("ENG_MAN_START1", 990, 1018, "••", "ON", 42, 44);
            GrayGuard("ENG_MAN_START2", 1047, 1018, "••", "ON", 42, 44);
            WLn(1086, 1000, 1086, 1070);
            if (OvhdIae)
            {
                // (IAE: N1 MODE a la dreta, la mateixa forma que MAN START)
                L("N1 MODE", 1140, 1002, 6.5f);
                WLn(1093, 1006, 1093, 1002, 1114, 1002); WLn(1166, 1002, 1187, 1002, 1187, 1006);
                L("1", 1114, 1010, 6.5f); L("2", 1171, 1010, 6.5f);
                GrayGuard("ENG_N1_MODE1", 1114, 1018, "••", "ON", 42, 44);
                GrayGuard("ENG_N1_MODE2", 1171, 1018, "••", "ON", 42, 44);
            }

            Wiper:
            BuildRightWiper();
        }

        /// <summary>
        /// (Proposta FBW / ToLiss, Pere 2026-12-05) CARGO SMOKE amb els DISCH de tapa vermella a les vores (sense AGENT 1 / 2),
        /// VENTILATION amb AUTO, i ENG MAN START + ENG N1 MODE (neo). El FBW posa FWD als dos polsadors de SMOKE.
        /// </summary>
        void BuildSimSmokeVentEng()
        {
            WLn(953, 730, 1220, 730);
            FenixTitle("CARGO SMOKE", 1086, 740);
            L("DISCH", 992, 756, 7f); L("DISCH", 1180, 756, 7f);
            if (IniOv) { RedRoundGuard("CARGO_AGENT_FWD", 992, 764, 36, 52); RedRoundGuard("CARGO_AGENT_AFT", 1180, 764, 36, 52); }   // (Pere 2026-12-09: v2 amb polsador rodó)
            else
            {
                RedGuard("CARGO_AGENT_FWD", 992, 764, "••", "••", 36, 52, true);
                RedGuard("CARGO_AGENT_AFT", 1180, 764, "••", "••", 36, 52, true);
            }
            L("FWD", 1036, 772, 7f); L(FbwOv && !IniOv ? "FWD" : "AFT", 1136, 772, 7f);
            PB("CARGO_SMOKE_FWD", 1036, 780, "SMOKE", "DISCH", 36, 36);
            PB("CARGO_SMOKE_AFT", 1136, 780, "SMOKE", "DISCH", 36, 36);
            L("TEST", 1086, 766, 7f);
            RoundF("CARGO_SMOKE_TEST", 1086, 797, 16).OnChange = _ => FlashTest(2.5f, "CARGO_SMOKE_FWD", "CARGO_SMOKE_AFT");

            WLn(953, 832, 1220, 832);
            FenixTitle("VENTILATION", 1086, 842);
            L("BLOWER", 991, 856, 7f); L("EXTRACT", 1050, 856, 7f); L("CAB FANS", 1175, 856, 7f);
            PB("VENT_BLOWER", 991, 864, "FAULT", "OVRD"); VT("AUTO", 1020, 884, 5.5f);
            PB("VENT_EXTRACT", 1050, 864, "FAULT", "OVRD"); VT("AUTO", 1079, 884, 5.5f);
            PB("VENT_CAB_FANS", 1175, 864, "••", "OFF");
            WLn(1146, 850, 1146, 908);

            WLn(953, 918, 1220, 918);
            L("ENG", 1022, 929, 7.5f); L("MAN START", 1022, 938, 7f);
            L("1", 993, 949, 6.5f); L("2", 1051, 949, 6.5f);
            GrayGuard("ENG_MAN_START1", 993, 957, "••", "ON", 40, 44);
            GrayGuard("ENG_MAN_START2", 1051, 957, "••", "ON", 40, 44);
            if (FbwOv) { WLn(1080, 926, 1080, 1004); return; }   // (FBW, captura del Pere: només MAN START)
            L("ENG", 1149, 929, 7.5f); L("N1 MODE", 1149, 938, 7f);
            L("1", 1120, 949, 6.5f); L("2", 1178, 949, 6.5f);
            GrayGuard("ENG_N1_MODE1", 1120, 957, "••", "ON", 40, 44);
            GrayGuard("ENG_N1_MODE2", 1178, 957, "••", "ON", 40, 44);
            WLn(1086, 928, 1086, 1004);
        }
        /// <summary>WIPER i RAIN RPLNT de la columna dreta (Fenix, FBW i ToLiss).</summary>
        void BuildRightWiper()
        {
            WLn(960, 1070, 1192, 1070);
            L("WIPER", 1020, 1081, 9.5f); L("OFF", 1020, 1093, 6.5f);
            float[] wip = { 0, 62, 120 };
            _silk.Add(new OhDial(1020, 1130, 25.5f, wip, null, 5f));
            _silk.Add(new OhArrowArc(1020, 1130, 27.6f, 4, 58) { Thick = 0.7f });
            _silk.Add(new OhArrowArc(1020, 1130, 27.6f, 66, 116) { Thick = 0.7f });
            Knob("WIPER_2", 1020, 1130, 23, 0, wip);
            L("SLOW", 1062, 1112, 6.5f); L("FAST", 1062, 1149, 6.5f);
            L("RAIN RPLNT", 1112, 1083, 9.5f);
            RoundF("RAIN_RPLNT_2", 1112, 1117, 18);
        }

        /// <summary>
        /// (Proposta ToLiss, captures HD del Pere 2026-12-05) Columna dreta de sota: els dos panells de sota l'RMP buits, el FLT CTL 2
        /// al costat de la part de dalt de l'ELEC, CARGO sense títol (FWD ISOL VALVE + pom FWD a l'esquerra; HOT AIR, AFT ISOL VALVE
        /// i pom AFT a la dreta; FWD i AFT sense caixa), CARGO SMOKE, VENTILATION i ENG MAN START com al Fenix (sense N1 MODE amb el
        /// motor CFM LEAP de la lliurea per defecte). WIPER i RAIN RPLNT a la mateixa alçada que als altres.
        /// </summary>
        void BuildTolissRightLower()
        {
            Panel(946, 357, 280, 86); Panel(946, 450, 280, 94);
            // FLT CTL 2
            Panel(946, 550, 280, 94);
            L("FLT CTL", 1086, 560, 10f);
            L("ELAC 2", 1000, 573); L("SEC 2", 1057, 573); L("SEC 3", 1113, 573); L("FAC 2", 1169, 573);
            PB("FLTCTL_ELAC2", 1000, 582, "FAULT", "OFF");
            PB("FLTCTL_SEC2", 1057, 582, "FAULT", "OFF");
            PB("FLTCTL_SEC3", 1113, 582, "FAULT", "OFF");
            PB("FLTCTL_FAC2", 1169, 582, "FAULT", "OFF");
            // panell de sota
            _silk.Add(new OhPanel(new PointF[] { new(946, 650), new(1226, 650), new(1226, 1098), new(946, 1248) },
                                  new PointF[] { new(952.9f, 656), new(1219.1f, 656), new(1219.1f, 1078), new(952.9f, 1228) }, true, 1.5f, 2.5f));
            // CARGO (sense títol)
            WLn(1075, 676, 1075, 826);
            if (!FfOv)   // (Pere 2026-12-07: el FF no té FWD ISOL VALVE ni el pom FWD)
            {
                L("FWD ISOL VALVE", 1005, 680, 5.5f);
                PB("CARGO_FWD_ISOL_VALVE", 1005, 687, "FAULT", "OFF");
                L("FWD", 1005, 748, 6.5f);
                TempKnob("CARGO_TEMP_1", 1005, 781);
                L("COLD", 977, 811, 5.5f); L("HOT", 1035, 811, 5.5f);
            }
            L("HOT AIR", 1112, 680, 5.5f);
            PB("CARGO_HOT_AIR", 1112, 687, "FAULT", "OFF");
            L("AFT ISOL VALVE", 1180, 680, 5f);
            PB("CARGO_AFT_ISOL_VALVE_2", 1180, 687, "FAULT", "OFF");
            L("AFT", 1140, 748, 6.5f);
            TempKnob("CARGO_TEMP_2", 1140, 781);
            L("COLD", 1112, 811, 5.5f); L("HOT", 1170, 811, 5.5f);
            FenixScrew(964, 742); FenixScrew(1206, 738);
            // CARGO SMOKE
            WLn(953, 826, 1220, 826);
            FenixTitle("CARGO SMOKE", 1086, 836);
            L("DISCH", 992, 841, 6.5f); L("DISCH", 1180, 841, 6.5f);
            RedRoundGuard("CARGO_AGENT_FWD", 992, 852, 36, 50); RedRoundGuard("CARGO_AGENT_AFT", 1180, 852, 36, 50);   // (Pere 2026-12-07)
            L("FWD", 1036, 858, 6.5f); L("AFT", 1136, 858, 6.5f);
            PB("CARGO_SMOKE_FWD", 1036, 865, "SMOKE", "DISCH", 36, 36);
            PB("CARGO_SMOKE_AFT", 1136, 865, "SMOKE", "DISCH", 36, 36);
            L("TEST", 1086, 856, 6.5f);
            RoundF("CARGO_SMOKE_TEST", 1086, 882, 15).OnChange = _ => FlashTest(2.5f, "CARGO_SMOKE_FWD", "CARGO_SMOKE_AFT");
            // VENTILATION
            WLn(953, 908, 1220, 908);
            FenixTitle("VENTILATION", 1086, 918);
            L("BLOWER", 991, 928, 6.5f); L("EXTRACT", 1050, 928, 6.5f); L("CAB FANS", 1175, 928, 6.5f);
            PB("VENT_BLOWER", 991, 935, "FAULT", "OVRD"); VT("AUTO", 1020, 955, 5.5f);
            PB("VENT_EXTRACT", 1050, 935, "FAULT", "OVRD"); VT("AUTO", 1079, 955, 5.5f);
            PB("VENT_CAB_FANS", 1175, 935, "••", "OFF");
            WLn(1146, 922, 1146, 980);
            // ENG MAN START (com al Fenix)
            WLn(953, 984, 1220, 984);
            FenixTitle("ENG", 1016, 993);
            L("MAN START", 1016, 1003, 6.5f);
            WLn(969, 1010, 969, 1003, 990, 1003); WLn(1042, 1003, 1063, 1003, 1063, 1010);
            L("1", 984, 1009, 6f); L("2", 1049, 1009, 6f);
            GrayGuard("ENG_MAN_START1", 990, 1018, "••", "ON", 42, 44);
            GrayGuard("ENG_MAN_START2", 1047, 1018, "••", "ON", 42, 44);
            WLn(1072, 1000, 1072, 1068);
            if (OvhdPwg)
            {
                // (Pratt & Whitney: DUAL COOLING a la dreta)
                L("DUAL  COOLING", 1166, 1013, 6.5f);
                PB("ENG_DUAL_COOLING", 1166, 1022, "••", "ON", 42, 40);
            }
            BuildRightWiper();
        }
    }
}
