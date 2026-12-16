using System;
using System.Drawing;
using System.Drawing.Imaging;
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
        private static class TbmKnobArt
        {
            const int SS = 3;
            const float Paint = 58.5f, Floor = -9f;
            // HDG del G1000 (Form1.G1kEncoder.cs): radi 54,5, 22 d'alt, vora de 5, osques de radi 26 a 64,5 del centre
            const float OR = 54.5f, SgH = 22f, SgRR = 5f, SgNR = 26f, SgND = 64.5f;
            // pom comú: tapa de radi 49, 22 d'alt, vora de 3; corona de 24 dents (de 51,5 a 57), 11 d'alt
            const float CapR = 49f, CapH = 22f, CapRR = 3f, GrRoot = 51.5f, GrTip = 57f, GrH = 11f; const int GrN = 24;
            const float Alb = 32f, Spk = 20f, ImpK = 3.5f;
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
            static float Hdg(float x, float y, float z)
            {
                float d = MathF.Sqrt(x * x + y * y) - OR;
                for (int i = 0; i < 3; i++) { float ex = x - SnX[i], ey = y - SnY[i]; d = MathF.Max(d, SgNR - MathF.Sqrt(ex * ex + ey * ey)); }
                return MathF.Max(Rnd(d, z, SgH, SgRR), Floor - z);
            }
            static float Gear(float x, float y, float z)
            {
                float r = MathF.Sqrt(x * x + y * y);
                float cap = Rnd(r - CapR, z, CapH, CapRR);
                float f = MathF.Atan2(y, x) / (2 * MathF.PI) * GrN; f -= MathF.Floor(f);
                float tri = 1 - MathF.Abs(2 * f - 1), gr = GrRoot + (GrTip - GrRoot) * MathF.Min(1, tri * 1.25f);
                float sk = MathF.Max((r - gr) * 0.6f, z - GrH);
                return MathF.Max(MathF.Min(cap, sk), Floor - z);
            }
            static float Scene(bool hdg, float x, float y, float z) => MathF.Min(hdg ? Hdg(x, y, z) : Gear(x, y, z), z - Floor);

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
            static float Imp(float x, float y)
            {
                float m = 1 + ImpK * (0.07f * (Vn(x / 9, y / 9, 3) - 0.5f) + 0.05f * (Vn(x / 2.2f, y / 2.2f, 4) - 0.5f));
                return m + (Hsh((int)MathF.Floor(x / 1.6f), (int)MathF.Floor(y / 1.6f), 5) > 0.985f ? 0.10f * ImpK * 1.2f : 0f);
            }

            /// <summary>Pinta un pom centrat a (cx, cy) de la imatge (24 bpp, B G R).</summary>
            static void Knob(byte[] px, int stride, bool hdg, int cx, int cy)
            {
                int R = (int)MathF.Ceiling(Paint) + 1;
                for (int j = -R; j <= R; j++)
                    for (int i = -R; i <= R; i++)
                    {
                        float acc = 0; int cov = 0;
                        for (int sy = 0; sy < SS; sy++)
                            for (int sx = 0; sx < SS; sx++)
                            {
                                float X = i + (sx + 0.5f) / SS - 0.5f, Y = j + (sy + 0.5f) / SS - 0.5f;
                                if (MathF.Sqrt(X * X + Y * Y) > Paint) continue;
                                cov++;
                                float z = CapH + 1;
                                for (int it = 0; it < 120; it++) { float f = Scene(hdg, X, Y, z); if (f < 0.003f) break; z -= MathF.Max(f * 0.85f, 0.01f); if (z <= Floor) { z = Floor; break; } }
                                const float e = 0.04f;
                                float nx = Scene(hdg, X + e, Y, z) - Scene(hdg, X - e, Y, z), ny = Scene(hdg, X, Y + e, z) - Scene(hdg, X, Y - e, z), nz = Scene(hdg, X, Y, z + e) - Scene(hdg, X, Y, z - e);
                                float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); if (nn == 0) nn = 1; nx /= nn; ny /= nn; nz /= nn;
                                float res = 1, t = 0.12f, qx0 = X + nx * 0.05f, qy0 = Y + ny * 0.05f, qz0 = z + nz * 0.05f;
                                for (int q = 0; q < 60; q++)
                                {
                                    float qx = qx0 + L[0] * t, qy = qy0 + L[1] * t, qz = qz0 + L[2] * t;
                                    if (qz > CapH + 1) break;
                                    float h = Scene(hdg, qx, qy, qz); res = MathF.Min(res, 5 * h / t);
                                    if (res < 0.002f) break;
                                    t += MathF.Min(MathF.Max(h, 0.06f), 2f);
                                }
                                float sh = Math.Clamp(res, 0, 1), ao = 1;
                                for (int q = 1; q <= 3; q++) { float dd = q * 1.1f; ao -= MathF.Max(0, dd - Scene(hdg, X + nx * dd, Y + ny * dd, z + nz * dd)) / dd * (0.5f / q); }
                                float v;
                                if (z <= Floor + 0.05f) v = 4 * (0.5f + 0.5f * sh) * ao;   // fons del forat: negre, com el del TBM
                                else
                                {
                                    float dif = MathF.Max(0, nx * L[0] + ny * L[1] + nz * L[2]) * sh;
                                    float sp = MathF.Pow(MathF.Max(0, nx * H[0] + ny * H[1] + nz * H[2]), 28) * Spk * sh, fil = MathF.Max(0, nz);
                                    bool teeth = !hdg && z < GrH + 0.3f;   // (corona dentada: més fosca)
                                    float alb = Alb * (0.85f + 0.012f * z) * Imp(X, Y) * (teeth ? 0.7f : 1f) * (hdg ? 1.12f : 1f);   // (HDG: gris setinat una mica més clar)
                                    v = alb * (0.20f * ao + 0.85f * dif + 0.25f * fil * ao) + sp;
                                }
                                acc += v;
                            }
                        if (cov == 0) continue;
                        float a = cov / (float)(SS * SS), val = acc / cov;
                        int o = (cy + j) * stride + (cx + i) * 3;
                        px[o] = (byte)Math.Clamp(MathF.Round(px[o] * (1 - a) + val * 0.99f * a), 0, 255);
                        px[o + 1] = (byte)Math.Clamp(MathF.Round(px[o + 1] * (1 - a) + val * a), 0, 255);
                        px[o + 2] = (byte)Math.Clamp(MathF.Round(px[o + 2] * (1 - a) + val * a), 0, 255);
                    }
            }

            /// <summary>El fons del G3000 amb els 4 poms pintats (null si no s'ha pogut).</summary>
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
                    Knob(px, stride, true, 2384, 231);
                    Knob(px, stride, false, 2641, 231);
                    Knob(px, stride, false, 3211, 231);
                    Knob(px, stride, false, 3707, 231);
                    System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length);
                }
                finally { bmp.UnlockBits(bd); }
                return bmp;
            }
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
