using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.FlightSimulator.SimConnect;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-16) Mòdul AP del TBM (G3000): els 4 rotatius pintats, vistos des de dalt (proposta aprovada a la URL).
    /// HDG = el del G1000 (un sol pom amb tres osques), una mica més clar i sense marca blanca; CRS1, ALT SEL i CRS2 = un
    /// pom comú (tapa llisa i, a sota, una corona de 24 dents). L'anell negre del bisell és el del fons. Es pinten un sol
    /// cop sobre una còpia del fons del G3000 (en segon pla, en arrencar).
    /// Centres: el bisell de cada pom comparat amb el de l'ALT SEL (HDG 2384,231; CRS1 2641,231; ALT 3211,231; CRS2 3707,231).
    /// </summary>
    public partial class frmMain
    {
        /// <summary>Tipus de pom pintat del TBM i com es pinta (mida, forat, to).</summary>
        private enum TbmKind { Hdg, Gear, Dual }
        private sealed class TbmStyle
        {
            public TbmKind Kind;
            /// <summary>px de la 4K per unitat del pom (1 al mòdul AP; als TSC, més petit).</summary>
            public float Scale = 1f;
            /// <summary>Radi (px) fins on es pinta: el forat negre del bisell del fons.</summary>
            public float Paint = 58.5f;
            public float Alb = 32f;
            public float[] Tint = { 1f, 1f, 0.99f };
            /// <summary>Com la proposta dels TSC: ombra suau, foscor mínima i ratlles fines (el doble sempre).</summary>
            public bool Soft;
            // mòdul AP: HDG (una mica més clar) i pom dentat
            public static readonly TbmStyle ApHdg = new() { Kind = TbmKind.Hdg, Alb = 32f * 1.12f };
            public static readonly TbmStyle ApGear = new() { Kind = TbmKind.Gear };
            // BARO (Pere 2026-12-17): el del CRS1, un 18 % més petit (cap a sota del MASTER CAUTION, a la franja de 129 px)
            public const float BaroK = 0.82f;
            public static readonly TbmStyle ApBaro = new() { Kind = TbmKind.Gear, Scale = BaroK, Paint = 58.5f * BaroK };
            // TSC: dins el forat del bisell (radi 37,5) i amb el gris blavós del pom original (34, 37, 45)
            public static readonly TbmStyle TscDual = new() { Kind = TbmKind.Dual, Soft = true, Scale = 35f / 54.5f, Paint = 37.5f, Alb = 24f, Tint = new[] { 0.90f, 0.98f, 1.19f } };
            public static readonly TbmStyle TscGear = new() { Kind = TbmKind.Gear, Soft = true, Scale = 35f / 57f, Paint = 37.5f, Alb = 29f, Tint = new[] { 0.90f, 0.98f, 1.19f } };
        }

        private static class TbmKnobArt
        {
            const int SS = 3;
            const float Floor = -9f;
            // HDG del G1000 (Form1.G1kEncoder.cs): radi 54,5, 22 d'alt, vora de 5, osques de radi 26 a 64,5 del centre
            const float OR = 54.5f, SgH = 22f, SgRR = 5f, SgNR = 26f, SgND = 64.5f;
            // pom comú: tapa de radi 49, 22 d'alt, vora de 3; corona de 24 dents (de 51,5 a 57), 11 d'alt
            const float CapR = 49f, CapH = 22f, CapRR = 3f, GrRoot = 51.5f, GrTip = 57f, GrH = 11f; const int GrN = 24;
            // doble del G1000 (Form1.G1kEncoder.cs)
            const float HO = 20f, IR = 36.2f, ITap = 0.276f, ZT = 40f, RR = 2.6f, Gap = 0.8f, Cone = 6f, KB = 3f, KD = 3.5f;
            const int NO = 72, NI = 46;
            const float DepO = 1.7f, DepI = 1.5f;
            public const float GR = IR + Gap;
            static readonly float KI = 1f / MathF.Sqrt(1 + ITap * ITap);
            static readonly float CS = Cone / (OR - KB - GR), CN = 1f / MathF.Sqrt(1 + CS * CS);
            static readonly float BS = KD / KB, BN = 1f / MathF.Sqrt(1 + BS * BS);
            const float Spk = 20f, ImpK = 3.5f;
            static readonly float[] L = Nrm(-0.30f, -0.50f, 1f), H = Nrm(L[0], L[1], L[2] + 1f);
            static readonly float[] SnX = new float[3], SnY = new float[3];
            static TbmKnobArt()
            {
                float[] a = { MathF.PI / 2, MathF.PI * 7 / 6, MathF.PI * 11 / 6 };
                for (int i = 0; i < 3; i++) { SnX[i] = MathF.Cos(a[i]) * SgND; SnY[i] = MathF.Sin(a[i]) * SgND; }
            }
            static float[] Nrm(float x, float y, float z) { float n = MathF.Sqrt(x * x + y * y + z * z); return new[] { x / n, y / n, z / n }; }

            static float Rnd(float d, float z, float h, float rr)
            {
                float dx = d + rr, dz = z - (h - rr);
                return MathF.Sqrt(MathF.Max(dx, 0) * MathF.Max(dx, 0) + MathF.Max(dz, 0) * MathF.Max(dz, 0)) + MathF.Min(MathF.Max(dx, dz), 0) - rr;
            }
            // (c, s) = cos i sin de l'angle del pom: les osques, les dents i les imperfeccions giren amb ell
            static float Hdg(float x, float y, float z, float c, float s)
            {
                float lx = x * c + y * s, ly = -x * s + y * c;
                float d = MathF.Sqrt(x * x + y * y) - OR;
                for (int i = 0; i < 3; i++) { float ex = lx - SnX[i], ey = ly - SnY[i]; d = MathF.Max(d, SgNR - MathF.Sqrt(ex * ex + ey * ey)); }
                return MathF.Max(Rnd(d, z, SgH, SgRR), Floor - z);
            }
            static float Gear(float x, float y, float z, float c, float s)
            {
                float r = MathF.Sqrt(x * x + y * y);
                float cap = Rnd(r - CapR, z, CapH, CapRR);
                float f = MathF.Atan2(-x * s + y * c, x * c + y * s) / (2 * MathF.PI) * GrN; f -= MathF.Floor(f);
                float tri = 1 - MathF.Abs(2 * f - 1), gr = GrRoot + (GrTip - GrRoot) * MathF.Min(1, tri * 1.25f);
                float sk = MathF.Max((r - gr) * 0.6f, z - GrH);
                return MathF.Max(MathF.Min(cap, sk), Floor - z);
            }
            /// <summary>Doble: anell de fora (cara de dalt cònica, corona estriada) i pom de dins; inner = el punt és del pom de dins.</summary>
            static float Dual(float x, float y, float z, out bool inner)
            {
                float r = MathF.Sqrt(x * x + y * y);
                float f1 = MathF.Max(r - OR, -z - 1);
                f1 = MathF.Max(f1, (z - HO + CS * (r - GR)) * CN);
                f1 = MathF.Max(f1, (z - (HO - Cone) + BS * (r - (OR - KB))) * BN);
                float g = MathF.Max(r - GR, HO - 4f - z); f1 = MathF.Max(f1, -g);
                float zz = z < HO ? HO : z, dIn = r - IR + ITap * (zz - HO);
                float dx = (dIn + RR) * KI, dz = z - (ZT - RR);
                float f2 = MathF.Sqrt(MathF.Max(dx, 0) * MathF.Max(dx, 0) + MathF.Max(dz, 0) * MathF.Max(dz, 0)) + MathF.Min(MathF.Max(dx, dz), 0) - RR;
                f2 = MathF.Max(f2, HO - 4.5f - z);
                inner = f2 < f1;
                return MathF.Min(f1, f2);
            }
            static float Knob(TbmKind k, float x, float y, float z, float c, float s)
                => k == TbmKind.Hdg ? Hdg(x, y, z, c, s) : k == TbmKind.Gear ? Gear(x, y, z, c, s) : Dual(x, y, z, out _);
            static float Scene(TbmKind k, float x, float y, float z, float c, float s) => MathF.Min(Knob(k, x, y, z, c, s), z - Floor);

            static float Hsh(int x, int y, int k)
            {
                int h = unchecked(x * 374761393 + y * 668265263 + k * 1274126177);
                h = unchecked((h ^ (int)((uint)h >> 13)) * 1274126177);
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967295f;
            }
            static float Vn(float x, float y, int k)
            {
                int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y); float fx = x - xi, fy = y - yi, u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
                float a = Hsh(xi, yi, k), b = Hsh(xi + 1, yi, k), c = Hsh(xi, yi + 1, k), d = Hsh(xi + 1, yi + 1, k);
                return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
            }
            static float Imp(float x, float y, int k = 3)
            {
                float m = 1 + ImpK * (0.07f * (Vn(x / 9, y / 9, k) - 0.5f) + 0.05f * (Vn(x / 2.2f, y / 2.2f, k + 1) - 0.5f));
                return m + (Hsh((int)MathF.Floor(x / 1.6f), (int)MathF.Floor(y / 1.6f), k + 2) > 0.985f ? 0.10f * ImpK * 1.2f : 0f);
            }
            /// <summary>Imp amb les ratlles fines (r, a: radi i angle en el pom).</summary>
            static float ImpS(float r, float a, int k)
            {
                float rm = r % 9f;
                return Imp(r * MathF.Cos(a), r * MathF.Sin(a), k) + (MathF.Abs(MathF.Sin(a * 3 + r * 0.21f + k)) < 0.012f && rm < 4 ? 0.06f * ImpK * 1.2f : 0f);
            }

            public const int R = 60;   // (meitat del costat de la imatge d'un pom)

            /// <summary>
            /// To (0-255) i cobertura (0-1) del píxel (i, j) del pom (des del centre), amb ss x ss mostres; el mateix només amb
            /// les mostres del pom de dins (doble), per fer-lo petit en prémer. aO / aI: angles del pom (de fora / de dins).
            /// </summary>
            public static void Pixel(TbmStyle st, int i, int j, int ss, float aO, float aI, out float val, out float a, out float valIn, out float aIn)
            {
                float acc = 0, accIn = 0; int cov = 0, covIn = 0;
                var k = st.Kind; float sc = st.Scale; bool soft = st.Soft || k == TbmKind.Dual;
                float c = MathF.Cos(aO), s = MathF.Sin(aO);
                float zTop = k == TbmKind.Dual ? ZT + 1 : CapH + 1;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                        float Xp = i + (sx + 0.5f) / ss - 0.5f, Yp = j + (sy + 0.5f) / ss - 0.5f;
                        if (MathF.Sqrt(Xp * Xp + Yp * Yp) > st.Paint) continue;
                        cov++;
                        float X = Xp / sc, Y = Yp / sc;
                        float z = zTop;
                        for (int it = 0; it < 140; it++) { float f = Scene(k, X, Y, z, c, s); if (f < 0.003f) break; z -= MathF.Max(f * 0.85f, 0.01f); if (z <= Floor) { z = Floor; break; } }
                        bool inner = false;
                        float fk = k == TbmKind.Dual ? Dual(X, Y, z, out inner) : Knob(k, X, Y, z, c, s);
                        const float e = 0.04f;
                        float nx = Scene(k, X + e, Y, z, c, s) - Scene(k, X - e, Y, z, c, s), ny = Scene(k, X, Y + e, z, c, s) - Scene(k, X, Y - e, z, c, s), nz = Scene(k, X, Y, z + e, c, s) - Scene(k, X, Y, z - e, c, s);
                        float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); if (nn == 0) nn = 1; nx /= nn; ny /= nn; nz /= nn;
                        float res = 1, t = 0.12f, qx0 = X + nx * 0.05f, qy0 = Y + ny * 0.05f, qz0 = z + nz * 0.05f;
                        for (int q = 0, qn = soft ? 70 : 60; q < qn; q++)
                        {
                            float qx = qx0 + L[0] * t, qy = qy0 + L[1] * t, qz = qz0 + L[2] * t;
                            if (qz > zTop) break;
                            float h = soft ? Knob(k, qx, qy, qz, c, s) : Scene(k, qx, qy, qz, c, s); res = MathF.Min(res, 5 * h / t);
                            if (res < 0.002f) break;
                            t += MathF.Min(MathF.Max(h, 0.06f), 2f);
                        }
                        res = Math.Clamp(res, 0, 1);
                        float sh = soft ? res * res * (3 - 2 * res) : res, ao = 1;
                        for (int q = 1; q <= 3; q++) { float dd = q * 1.1f; ao -= MathF.Max(0, dd - Scene(k, X + nx * dd, Y + ny * dd, z + nz * dd, c, s)) / dd * (0.5f / q); }
                        if (soft) ao = MathF.Max(0.25f, ao);
                        float r = MathF.Sqrt(X * X + Y * Y), th = MathF.Atan2(Y, X);
                        float v;
                        if (z <= Floor + 0.05f || fk > 0.05f) v = 4 * (0.5f + 0.5f * sh) * ao;   // fons del forat: negre, com el del fons
                        else if (k == TbmKind.Dual && !inner && r < GR - 0.05f && z < HO - 0.5f) v = 7 * (0.5f + 0.5f * sh);   // fons de l'escletxa
                        else if (k == TbmKind.Dual)
                        {
                            // estriat en diamant a les parets (com Form1.G1kEncoder.cs)
                            bool knurl = MathF.Abs(nz) < 0.7f && (inner ? z >= HO + 0.2f && z <= ZT - RR - 0.4f : r > GR + 0.5f && z >= 0.8f && z <= HO - 0.3f);
                            float ang = inner ? aI : aO, kao = 1;
                            if (knurl)
                            {
                                int N = inner ? NI : NO; float Rb = inner ? IR : OR, dep = inner ? DepI : DepO, th2 = th - ang;
                                float cc = N / (2 * Rb), a1 = N * 0.5f * th2 + cc * z, a2 = N * 0.5f * th2 - cc * z;
                                float f1 = a1 / MathF.PI - MathF.Floor(a1 / MathF.PI), f2 = a2 / MathF.PI - MathF.Floor(a2 / MathF.PI);
                                float w1 = 1 - MathF.Abs(2 * f1 - 1), w2 = 1 - MathF.Abs(2 * f2 - 1);
                                float ds, dz2, hh;
                                if (w1 < w2) { hh = w1; float gg = (f1 < 0.5f ? 2 : -2) / MathF.PI; ds = gg * cc; dz2 = gg * cc; }
                                else { hh = w2; float gg = (f2 < 0.5f ? 2 : -2) / MathF.PI; ds = gg * cc; dz2 = -gg * cc; }
                                float ux = -MathF.Sin(th), uy = MathF.Cos(th);
                                float vx = -nz * nx, vy = -nz * ny, vz = 1 - nz * nz, vnn = MathF.Sqrt(vx * vx + vy * vy + vz * vz);
                                if (vnn == 0) vnn = 1; vx /= vnn; vy /= vnn; vz /= vnn;
                                nx -= dep * (ds * ux + dz2 * vx); ny -= dep * (ds * uy + dz2 * vy); nz -= dep * (dz2 * vz);
                                float n2 = MathF.Sqrt(nx * nx + ny * ny + nz * nz); nx /= n2; ny /= n2; nz /= n2; kao = 0.6f + 0.4f * hh;
                            }
                            float dif = MathF.Max(0, nx * L[0] + ny * L[1] + nz * L[2]) * sh;
                            float sp = MathF.Pow(MathF.Max(0, nx * H[0] + ny * H[1] + nz * H[2]), 28) * Spk * sh, fil = MathF.Max(0, nz);
                            float alb = st.Alb * (0.85f + 0.012f * z) * ImpS(r, th - ang, inner ? 7 : 3);
                            v = alb * (0.20f * ao * kao + 0.85f * dif + (knurl ? 0.55f : 0.25f) * fil * ao * kao) + sp * kao;
                        }
                        else
                        {
                            float dif = MathF.Max(0, nx * L[0] + ny * L[1] + nz * L[2]) * sh;
                            float sp = MathF.Pow(MathF.Max(0, nx * H[0] + ny * H[1] + nz * H[2]), 28) * Spk * sh, fil = MathF.Max(0, nz);
                            bool teeth = k == TbmKind.Gear && z < GrH + 0.3f;   // (corona dentada: més fosca)
                            float alb = st.Alb * (0.85f + 0.012f * z) * (soft ? ImpS(r, th - aO, 3) : Imp(X * c + Y * s, -X * s + Y * c)) * (teeth ? 0.7f : 1f);
                            v = alb * (0.20f * ao + 0.85f * dif + 0.25f * fil * ao) + sp;
                        }
                        acc += v;
                        if (inner && z > Floor + 0.05f) { accIn += v; covIn++; }
                    }
                a = cov / (float)(ss * ss); val = cov == 0 ? 0 : acc / cov;
                aIn = covIn / (float)(ss * ss); valIn = covIn == 0 ? 0 : accIn / covIn;
            }

            /// <summary>Pinta un pom centrat a (cx, cy) de la imatge (24 bpp, B G R).</summary>
            static void Knob(byte[] px, int stride, TbmStyle st, int cx, int cy)
            {
                for (int j = -R; j <= R; j++)
                    for (int i = -R; i <= R; i++)
                    {
                        Pixel(st, i, j, SS, 0, 0, out float val, out float a, out _, out _);
                        if (a <= 0) continue;
                        int o = (cy + j) * stride + (cx + i) * 3;
                        for (int ch = 0; ch < 3; ch++)
                            px[o + ch] = (byte)Math.Clamp(MathF.Round(px[o + ch] * (1 - a) + MathF.Min(255, val * st.Tint[2 - ch]) * a), 0, 255);
                    }
            }

            public const int BaroX = 64, BaroY = 840;

            /// <summary>
            /// Escriu text (Arial Bold) centrat a (cx, cy), amb l'escala que fa que refText mesuri refW x refH px (el rètol del
            /// CRS1 al fons) i reduït com el pom del BARO.
            /// </summary>
            static void Label(Graphics g, Brush br, string text, string refText, float refW, float refH, float cx, float cy)
            {
                using var ff = new FontFamily("Arial");
                using var pr = new System.Drawing.Drawing2D.GraphicsPath();
                pr.AddString(refText, ff, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
                var rb = pr.GetBounds();
                float sx = refW * TbmStyle.BaroK / rb.Width, sy = refH * TbmStyle.BaroK / rb.Height;
                using var p = new System.Drawing.Drawing2D.GraphicsPath();
                p.AddString(text, ff, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
                var b = p.GetBounds();
                using var m = new System.Drawing.Drawing2D.Matrix();
                m.Translate(cx - b.Width * sx / 2, cy - b.Height * sy / 2);
                m.Scale(sx, sy);
                m.Translate(-b.X, -b.Y);
                p.Transform(m);
                g.FillPath(br, p);
            }

            /// <summary>El fons del G3000 amb els poms pintats (null si no s'ha pogut).</summary>
            public static Bitmap? Build(Image bg)
            {
                var bmp = new Bitmap(bg.Width, bg.Height, PixelFormat.Format24bppRgb);
                using (var g = Graphics.FromImage(bmp)) g.DrawImage(bg, new Rectangle(0, 0, bg.Width, bg.Height));
                var bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
                try
                {
                    int stride = bd.Stride; var px = new byte[stride * bmp.Height];
                    System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, px, 0, px.Length);
                    // la marca blanca del HDG del fons que sobresurt per sobre del forat: el bisell del CRS1 al mateix lloc
                    for (int j = -72; j <= 72; j++)
                        for (int i = -72; i <= 72; i++)
                        {
                            float r = MathF.Sqrt(i * i + j * j);
                            if (r < 56 || r > 72) continue;
                            bool white = false;
                            for (int dj = -1; dj <= 1 && !white; dj++)
                                for (int di = -1; di <= 1; di++) if (px[(231 + j + dj) * stride + (2384 + i + di) * 3 + 1] > 75) { white = true; break; }
                            if (!white) continue;
                            int o = (231 + j) * stride + (2384 + i) * 3, s = (231 + j) * stride + (2641 + i) * 3;
                            px[o] = px[s]; px[o + 1] = px[s + 1]; px[o + 2] = px[s + 2];
                        }
                    // BARO: el bisell del CRS1 (fins a r 76, amb la vora fosa de 72 a 76), més petit, a sota del MASTER CAUTION
                    {
                        const float k = TbmStyle.BaroK; int bx = BaroX, by = BaroY, rr = (int)MathF.Ceiling(76 * k) + 1;
                        var src = (byte[])px.Clone();
                        for (int j = -rr; j <= rr; j++)
                            for (int i = -rr; i <= rr; i++)
                            {
                                if (bx + i < 0) continue;
                                float rs = MathF.Sqrt(i * i + j * j) / k, a = Math.Clamp((76 - rs) / 4, 0, 1);
                                if (a <= 0) continue;
                                float sx = 2641 + i / k, sy = 231 + j / k;
                                int x0 = (int)MathF.Floor(sx), y0 = (int)MathF.Floor(sy); float fx = sx - x0, fy = sy - y0;
                                int o = (by + j) * stride + (bx + i) * 3;
                                for (int ch = 0; ch < 3; ch++)
                                {
                                    float v00 = src[y0 * stride + x0 * 3 + ch], v10 = src[y0 * stride + (x0 + 1) * 3 + ch];
                                    float v01 = src[(y0 + 1) * stride + x0 * 3 + ch], v11 = src[(y0 + 1) * stride + (x0 + 1) * 3 + ch];
                                    float v = (v00 * (1 - fx) + v10 * fx) * (1 - fy) + (v01 * (1 - fx) + v11 * fx) * fy;
                                    px[o + ch] = (byte)Math.Clamp(MathF.Round(px[o + ch] * (1 - a) + v * a), 0, 255);
                                }
                            }
                    }
                    Knob(px, stride, TbmStyle.ApBaro, BaroX, BaroY);
                    Knob(px, stride, TbmStyle.ApHdg, 2384, 231);
                    Knob(px, stride, TbmStyle.ApGear, 2641, 231);
                    Knob(px, stride, TbmStyle.ApGear, 3211, 231);
                    Knob(px, stride, TbmStyle.ApGear, 3707, 231);
                    // TSC1 i TSC2: a dalt el doble, a baix el pom dentat
                    Knob(px, stride, TbmStyle.TscDual, 2676, 1728);
                    Knob(px, stride, TbmStyle.TscGear, 2676, 2043);
                    Knob(px, stride, TbmStyle.TscDual, 3632, 1729);
                    Knob(px, stride, TbmStyle.TscGear, 3632, 2044);
                    System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length);
                }
                finally { bmp.UnlockBits(bd); }
                // rètols del BARO, amb la lletra i la mida del CRS1 / PUSH DIR (més petits com el pom): "BARO" a dalt, "PUSH STD" a baix
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using var br = new SolidBrush(Color.FromArgb(249, 249, 249));
                    Label(g, br, "BARO", "CRS1", 76, 27, BaroX, BaroY - 102 * TbmStyle.BaroK);
                    Label(g, br, "PUSH STD", "PUSH DIR", 80, 15, BaroX, BaroY + 96 * TbmStyle.BaroK);
                }
                return bmp;
            }
        }

        /// <summary>
        /// (Pere 2026-12-16) Pom del TBM que gira (11,25° per pas, animat) i, en prémer-lo, es fa un 5 % més petit amb negre al
        /// voltant (el doble dels TSC: només el pom de dins, com al G1000). A l'angle 0 i sense prémer no pinta res (ja és al
        /// fons). Mentre gira, una mostra per píxel; quan s'atura, la imatge bona (3 x 3) es fa en segon pla.
        /// </summary>
        private sealed class TbmEncoder
        {
            public readonly Point Center;
            readonly TbmStyle _st;
            const int R = TbmKnobArt.R, Side = 2 * R + 1;
            public float TargetO, ShownO, TargetI, ShownI;
            public float PressT;
            bool _held; long _minUntil;
            float PressTarget => _held || Environment.TickCount64 < _minUntil ? 1f : 0f;
            public bool Animating => MathF.Abs(TargetO - ShownO) > 0.003f || MathF.Abs(TargetI - ShownI) > 0.003f || PressT != PressTarget || (PressT > 0 && !_held);
            public bool IsDual => _st.Kind == TbmKind.Dual;
            public TbmEncoder(Point center, TbmStyle style) { Center = center; _st = style; }
            public void Press() { _held = true; _minUntil = Environment.TickCount64 + 150; }
            public void Release() { _held = false; }
            public void Advance()
            {
                ShownO = MathF.Abs(TargetO - ShownO) > 0.003f ? ShownO + (TargetO - ShownO) * 0.45f : TargetO;
                ShownI = MathF.Abs(TargetI - ShownI) > 0.003f ? ShownI + (TargetI - ShownI) * 0.45f : TargetI;
                float pt = PressTarget;
                PressT = pt > PressT ? MathF.Min(pt, PressT + 0.34f) : MathF.Max(pt, PressT - 0.34f);
            }

            Bitmap? _bmp, _bmpIn; float _bmpO = float.NaN, _bmpI = float.NaN; bool _bmpGood;
            readonly object _lk = new();
            float _hqO = float.NaN, _hqI = float.NaN;
            Action? _repaint;

            public void EnsureBuilt(Action repaint) { _repaint = repaint; StartGood(0, 0); }

            (Bitmap, Bitmap) Render(float aO, float aI, int ss)
            {
                var px = new int[Side * Side]; var pi = new int[Side * Side];
                var t = _st.Tint;
                static int Pm(float v, float a, float[] t)
                {
                    int a8 = (int)MathF.Round(a * 255);
                    int r8 = (int)Math.Clamp(MathF.Round(MathF.Min(255, v * t[0]) * a), 0, 255), g8 = (int)Math.Clamp(MathF.Round(MathF.Min(255, v * t[1]) * a), 0, 255), b8 = (int)Math.Clamp(MathF.Round(MathF.Min(255, v * t[2]) * a), 0, 255);
                    return (a8 << 24) | (r8 << 16) | (g8 << 8) | b8;
                }
                for (int j = -R; j <= R; j++)
                    for (int i = -R; i <= R; i++)
                    {
                        TbmKnobArt.Pixel(_st, i, j, ss, aO, aI, out float v, out float a, out float vi, out float ai);
                        if (a > 0) px[(j + R) * Side + i + R] = Pm(v, a, t);
                        if (ai > 0) pi[(j + R) * Side + i + R] = Pm(vi, ai, t);
                    }
                static Bitmap Mk(int[] d)
                {
                    var b = new Bitmap(Side, Side, PixelFormat.Format32bppPArgb);
                    var bd = b.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                    System.Runtime.InteropServices.Marshal.Copy(d, 0, bd.Scan0, d.Length);
                    b.UnlockBits(bd);
                    return b;
                }
                return (Mk(px), Mk(pi));
            }

            void StartGood(float aO, float aI)
            {
                if (_hqO == aO && _hqI == aI) return;
                _hqO = aO; _hqI = aI;
                Task.Run(() =>
                {
                    var (b, bi) = Render(aO, aI, 3);
                    lock (_lk)
                    {
                        if (ShownO != aO || ShownI != aI || _hqO != aO || _hqI != aI) { b.Dispose(); bi.Dispose(); return; }
                        _bmp?.Dispose(); _bmpIn?.Dispose(); _bmp = b; _bmpIn = bi; _bmpO = aO; _bmpI = aI; _bmpGood = true;
                    }
                    _repaint?.Invoke();
                });
            }

            public void Draw(Graphics g)
            {
                bool anim = Animating;
                Bitmap? bmp, bmpIn;
                lock (_lk)
                {
                    bool same = _bmpO == ShownO && _bmpI == ShownI;
                    if (!same || _bmp == null)
                    {
                        var (b, bi) = Render(ShownO, ShownI, 1);   // (mentre gira: ràpid)
                        _bmp?.Dispose(); _bmpIn?.Dispose(); _bmp = b; _bmpIn = bi; _bmpO = ShownO; _bmpI = ShownI; _bmpGood = false;
                    }
                    bmp = _bmp; bmpIn = _bmpIn;
                }
                if (!anim && !_bmpGood) StartGood(ShownO, ShownI);
                if (bmp == null) return;
                if (ShownO == 0 && ShownI == 0 && PressT <= 0 && _bmpGood) return;   // (el fons ja el té tal qual)
                int x0 = Center.X - R, y0 = Center.Y - R;
                var oldI = g.InterpolationMode; var oldP = g.PixelOffsetMode; var oldS = g.SmoothingMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                float pc = Center.X + 0.5f, pr = Center.Y + 0.5f, sc = 1 - 0.05f * PressT;
                if (PressT <= 0) g.DrawImage(bmp, new Rectangle(x0, y0, Side, Side));
                else if (IsDual && bmpIn != null)
                {
                    // premut (doble): el forat del pom de dins en negre i, a sobre, el pom de dins un 5 % més petit
                    g.DrawImage(bmp, new Rectangle(x0, y0, Side, Side));
                    float rh = TbmKnobArt.GR * _st.Scale + 0.3f;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var bk = new SolidBrush(Color.FromArgb(255, 3, 3, 3))) g.FillEllipse(bk, pc - rh, pr - rh, 2 * rh, 2 * rh);
                    g.DrawImage(bmpIn, new RectangleF(pc + (x0 - pc) * sc, pr + (y0 - pr) * sc, Side * sc, Side * sc));
                }
                else
                {
                    // premut (un sol pom): el forat en negre i, a sobre, tot el pom un 5 % més petit
                    float rh = _st.Paint;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var bk = new SolidBrush(Color.FromArgb(255, 3, 3, 3))) g.FillEllipse(bk, pc - rh, pr - rh, 2 * rh, 2 * rh);
                    g.DrawImage(bmp, new RectangleF(pc + (x0 - pc) * sc, pr + (y0 - pr) * sc, Side * sc, Side * sc));
                }
                g.InterpolationMode = oldI; g.PixelOffsetMode = oldP; g.SmoothingMode = oldS;
            }
        }

        // ── (Pere 2026-12-16) els CRS del TBM van al curs del NAV actiu (amb el LOC2 seleccionat, el VOR1_OBI no fa res) ──
        const uint TbmNavDef = 7530, TbmNavReq = 7530;
        [StructLayout(LayoutKind.Sequential)] struct TbmNavStruct { public double sel; }
        /// <summary>AUTOPILOT NAV SELECTED: 1 o 2 (el NAV que segueix el CDI / l'AP).</summary>
        private int _tbmNavSel = 1;

        private void RegisterTbmNav()
        {
            if (simconnect == null) return;
            var def = (DEFINITIONS)TbmNavDef;
            simconnect.AddToDataDefinition(def, "AUTOPILOT NAV SELECTED", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<TbmNavStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)TbmNavReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        /// <summary>Pinta els poms del TBM sobre el fons del G3000 (en segon pla) i el canvia quan és a punt.</summary>
        private void StartTbmKnobs()
        {
            var src = _bgG3000Image;
            if (src == null) return;
            Image copy;
            lock (src) copy = new Bitmap(src);
            Task.Run(() =>
            {
                Bitmap? res = null;
                try { res = TbmKnobArt.Build(copy); } catch { }
                finally { copy.Dispose(); }
                if (res == null) return;
                // (es crida des del constructor: s'espera que la finestra existeixi)
                for (int i = 0; i < 300 && !IsHandleCreated && !IsDisposed; i++) System.Threading.Thread.Sleep(100);
                try
                {
                    if (IsDisposed || !IsHandleCreated) { res.Dispose(); return; }
                    BeginInvoke(new Action(() =>
                    {
                        _bgG3000Image = res;   // (l'antic no es tanca: el pot estar fent servir el mode demo)
                        if (_g3000Active) pbMain.Invalidate();
                    }));
                }
                catch { }
            });
        }
    }
}
