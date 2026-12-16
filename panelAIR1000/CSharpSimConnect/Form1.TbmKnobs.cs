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
            static float Scene(bool hdg, float x, float y, float z, float c, float s) => MathF.Min(hdg ? Hdg(x, y, z, c, s) : Gear(x, y, z, c, s), z - Floor);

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

            public const int R = 60;   // (meitat del costat de la imatge d'un pom)
            public const float PaintR = Paint;

            /// <summary>To (0-255) i cobertura (0-1) del píxel (i, j) del pom (des del centre), amb ss x ss mostres.</summary>
            public static void Pixel(bool hdg, int i, int j, int ss, float c, float s, out float val, out float a)
            {
                float acc = 0; int cov = 0;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                                float X = i + (sx + 0.5f) / ss - 0.5f, Y = j + (sy + 0.5f) / ss - 0.5f;
                                if (MathF.Sqrt(X * X + Y * Y) > Paint) continue;
                                cov++;
                                float z = CapH + 1;
                                for (int it = 0; it < 120; it++) { float f = Scene(hdg, X, Y, z, c, s); if (f < 0.003f) break; z -= MathF.Max(f * 0.85f, 0.01f); if (z <= Floor) { z = Floor; break; } }
                                const float e = 0.04f;
                                float nx = Scene(hdg, X + e, Y, z, c, s) - Scene(hdg, X - e, Y, z, c, s), ny = Scene(hdg, X, Y + e, z, c, s) - Scene(hdg, X, Y - e, z, c, s), nz = Scene(hdg, X, Y, z + e, c, s) - Scene(hdg, X, Y, z - e, c, s);
                                float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); if (nn == 0) nn = 1; nx /= nn; ny /= nn; nz /= nn;
                                float res = 1, t = 0.12f, qx0 = X + nx * 0.05f, qy0 = Y + ny * 0.05f, qz0 = z + nz * 0.05f;
                                for (int q = 0; q < 60; q++)
                                {
                                    float qx = qx0 + L[0] * t, qy = qy0 + L[1] * t, qz = qz0 + L[2] * t;
                                    if (qz > CapH + 1) break;
                                    float h = Scene(hdg, qx, qy, qz, c, s); res = MathF.Min(res, 5 * h / t);
                                    if (res < 0.002f) break;
                                    t += MathF.Min(MathF.Max(h, 0.06f), 2f);
                                }
                                float sh = Math.Clamp(res, 0, 1), ao = 1;
                                for (int q = 1; q <= 3; q++) { float dd = q * 1.1f; ao -= MathF.Max(0, dd - Scene(hdg, X + nx * dd, Y + ny * dd, z + nz * dd, c, s)) / dd * (0.5f / q); }
                                float v;
                                if (z <= Floor + 0.05f) v = 4 * (0.5f + 0.5f * sh) * ao;   // fons del forat: negre, com el del TBM
                                else
                                {
                                    float dif = MathF.Max(0, nx * L[0] + ny * L[1] + nz * L[2]) * sh;
                                    float sp = MathF.Pow(MathF.Max(0, nx * H[0] + ny * H[1] + nz * H[2]), 28) * Spk * sh, fil = MathF.Max(0, nz);
                                    bool teeth = !hdg && z < GrH + 0.3f;   // (corona dentada: més fosca)
                                    float alb = Alb * (0.85f + 0.012f * z) * Imp(X * c + Y * s, -X * s + Y * c) * (teeth ? 0.7f : 1f) * (hdg ? 1.12f : 1f);   // (HDG: gris setinat una mica més clar)
                                    v = alb * (0.20f * ao + 0.85f * dif + 0.25f * fil * ao) + sp;
                                }
                                acc += v;
                    }
                a = cov / (float)(ss * ss); val = cov == 0 ? 0 : acc / cov;
            }

            /// <summary>Pinta un pom centrat a (cx, cy) de la imatge (24 bpp, B G R).</summary>
            static void Knob(byte[] px, int stride, bool hdg, int cx, int cy)
            {
                for (int j = -R; j <= R; j++)
                    for (int i = -R; i <= R; i++)
                    {
                        Pixel(hdg, i, j, SS, 1, 0, out float val, out float a);
                        if (a <= 0) continue;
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

        /// <summary>
        /// (Pere 2026-12-16) Pom del TBM que gira (11,25° per pas, animat) i, en prémer-lo, es fa un 5 % més petit amb negre al
        /// voltant. A l'angle 0 i sense prémer no pinta res (ja és al fons). Mentre gira, una mostra per píxel; quan s'atura,
        /// la imatge bona (3 x 3) es fa en segon pla.
        /// </summary>
        private sealed class TbmEncoder
        {
            public readonly Point Center;
            readonly bool _hdg;
            const int R = TbmKnobArt.R, Side = 2 * R + 1;
            public float TargetO, ShownO;
            public float PressT;
            bool _held; long _minUntil;
            float PressTarget => _held || Environment.TickCount64 < _minUntil ? 1f : 0f;
            public bool Animating => MathF.Abs(TargetO - ShownO) > 0.003f || PressT != PressTarget || (PressT > 0 && !_held);
            public TbmEncoder(Point center, bool hdg = false) { Center = center; _hdg = hdg; }
            public void Press() { _held = true; _minUntil = Environment.TickCount64 + 150; }
            public void Release() { _held = false; }
            public void Advance()
            {
                ShownO = MathF.Abs(TargetO - ShownO) > 0.003f ? ShownO + (TargetO - ShownO) * 0.45f : TargetO;
                float pt = PressTarget;
                PressT = pt > PressT ? MathF.Min(pt, PressT + 0.34f) : MathF.Max(pt, PressT - 0.34f);
            }

            Bitmap? _bmp; float _bmpAng = float.NaN; bool _bmpGood;
            readonly object _lk = new();
            float _hqAng = float.NaN;
            Action? _repaint;

            public void EnsureBuilt(Action repaint) { _repaint = repaint; StartGood(0); }

            Bitmap Render(float ang, int ss)
            {
                float c = MathF.Cos(ang), s = MathF.Sin(ang);
                var px = new int[Side * Side];
                for (int j = -R; j <= R; j++)
                    for (int i = -R; i <= R; i++)
                    {
                        TbmKnobArt.Pixel(_hdg, i, j, ss, c, s, out float v, out float a);
                        if (a <= 0) continue;
                        int a8 = (int)MathF.Round(a * 255), c8 = (int)Math.Clamp(MathF.Round(v * a), 0, 255), b8 = (int)Math.Clamp(MathF.Round(v * 0.99f * a), 0, 255);
                        px[(j + R) * Side + i + R] = (a8 << 24) | (c8 << 16) | (c8 << 8) | b8;
                    }
                var bmp = new Bitmap(Side, Side, PixelFormat.Format32bppPArgb);
                var bd = bmp.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length);
                bmp.UnlockBits(bd);
                return bmp;
            }

            void StartGood(float ang)
            {
                if (_hqAng == ang) return;
                _hqAng = ang;
                Task.Run(() =>
                {
                    var b = Render(ang, 3);
                    lock (_lk)
                    {
                        if (ShownO != ang || _hqAng != ang) { b.Dispose(); return; }
                        _bmp?.Dispose(); _bmp = b; _bmpAng = ang; _bmpGood = true;
                    }
                    _repaint?.Invoke();
                });
            }

            public void Draw(Graphics g)
            {
                bool anim = Animating;
                Bitmap? bmp;
                lock (_lk)
                {
                    if (_bmpAng != ShownO || (!_bmpGood && !anim))
                    {
                        if (anim || _bmp == null || _bmpAng != ShownO)
                        {
                            var b = Render(ShownO, 1);   // (mentre gira: ràpid)
                            _bmp?.Dispose(); _bmp = b; _bmpAng = ShownO; _bmpGood = false;
                        }
                    }
                    bmp = _bmp;
                }
                if (!anim && !_bmpGood) StartGood(ShownO);
                if (bmp == null) return;
                if (ShownO == 0 && PressT <= 0 && _bmpGood) return;   // (el fons ja el té tal qual)
                int x0 = Center.X - R, y0 = Center.Y - R;
                var oldI = g.InterpolationMode; var oldP = g.PixelOffsetMode; var oldS = g.SmoothingMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                if (PressT <= 0) g.DrawImage(bmp, new Rectangle(x0, y0, Side, Side));
                else
                {
                    // premut: el forat en negre i, a sobre, tot el pom un 5 % més petit des del seu centre
                    float pc = Center.X + 0.5f, pr = Center.Y + 0.5f, rh = TbmKnobArt.PaintR;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var bk = new SolidBrush(Color.FromArgb(255, 3, 3, 3))) g.FillEllipse(bk, pc - rh, pr - rh, 2 * rh, 2 * rh);
                    float sc = 1 - 0.05f * PressT;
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
