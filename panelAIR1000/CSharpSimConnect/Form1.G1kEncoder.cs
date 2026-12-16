using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-16) Dual encoder del NAV del PFD del G1000, pintat píxel a píxel (proposta "Nova" aprovada a la URL):
    /// vist des de dalt, negre mat amb els tons del G1000 de l'app. Anell exterior de paret recta amb la cara de dalt cònica
    /// (més alta al costat del pom interior), tall recte per dins i una corona estriada en diamant de 3 px al perímetre;
    /// pom interior un 15 % més gran que la primera proposta, que sobresurt 20 px, amb la paret estriada en diamant oberta
    /// en anell i tapa llisa de vora arrodonida. Imperfeccions molt suaus enganxades a cada pom. 32 clics per volta:
    /// cada pas que l'app envia gira el pom 11,25° (animat), com el rotatiu doble de l'A320.
    /// La geometria (raig per píxel, normals, ombres) es calcula un sol cop; girar només torna a pintar l'estriat i la llum.
    /// </summary>
    public partial class frmMain
    {
        private sealed class G1kEncoder3D
        {
            // mides en píxels de la 4K (1:1 amb el fons del G1000)
            const int Bound = 72, Side = 2 * Bound + 1, SS = 3;
            const float OR = 54.5f, HO = 20f, IR = 36.2f, ITap = 0.276f, ZT = 40f, RR = 2.6f, Gap = 0.8f;
            const float Cone = 6f, KB = 3f, KD = 3.5f;
            const int NO = 72, NI = 46;
            const float DepO = 1.7f, DepI = 1.5f, Alb = 22.5f, Spk = 23f;   // (Pere 2026-12-16: una mica més clar que la proposta)
            /// <summary>(Pere 2026-12-16) un 5 % més petit; la vora de baix (les 6) no es mou, la de dalt (les 12) baixa.</summary>
            const float KS = 0.95f;
            static readonly float KDY = OR * (1 - KS);
            /// <summary>
            /// (Pere 2026-12-16) Collet del bisell: sense forat negre; el panell puja una mica en con fins a tocar l'anell
            /// (radi 62,5 px i 6 px d'alçada, mides de la 4K des del centre del pom). Tapa el cercle negre del fons i, als
            /// últims 2,3 px, s'esvaeix cap al panell. Del color del panell (40), amb llum i ombra.
            /// </summary>
            const float CollarRw = 62.5f, CollarHw = 6f, CollarFade = 2.3f, Panel = 40f;
            static readonly float CRl = CollarRw / KS, CHl = CollarHw / KS;
            static float Collar(float r) => r >= CRl ? 0 : r <= OR ? CHl : CHl * (CRl - r) / (CRl - OR);
            static readonly float GR = IR + Gap, KI = 1f / MathF.Sqrt(1 + ITap * ITap);
            static readonly float CS = Cone / (OR - KB - GR), CN = 1f / MathF.Sqrt(1 + CS * CS);
            static readonly float BS = KD / KB, BN = 1f / MathF.Sqrt(1 + BS * BS);
            static readonly float[] L = Nrm(-0.30f, -0.50f, 1.0f), H = Nrm(L[0], L[1], L[2] + 1f);

            static float[] Nrm(float x, float y, float z) { float n = MathF.Sqrt(x * x + y * y + z * z); return new[] { x / n, y / n, z / n }; }

            // per mostra: 0 res, 1 fons del forat, 2 panell (només ombra), 3 anell, 4 pom interior, 13 / 14 estriat
            // (la geometria és la mateixa per a tots els poms: es calcula un sol cop i es comparteix)
            static byte[] _typ = Array.Empty<byte>();
            static float[] _nx = Array.Empty<float>(), _ny = Array.Empty<float>(), _nz = Array.Empty<float>(),
                    _sh = Array.Empty<float>(), _ao = Array.Empty<float>(), _th = Array.Empty<float>(), _zz = Array.Empty<float>(), _rr = Array.Empty<float>();
            static volatile bool _ready;
            static Task? _build;
            static readonly object s_buildLock = new();
            Bitmap? _bmp;
            float _bmpO = float.NaN, _bmpI = float.NaN;

            /// <summary>Angles (radiants): objectiu (pas fet) i el que es veu (animat cap a l'objectiu).</summary>
            public float TargetO, TargetI, ShownO, ShownI;
            public bool Animating => MathF.Abs(TargetO - ShownO) > 0.003f || MathF.Abs(TargetI - ShownI) > 0.003f;
            public bool Ready => _ready;
            /// <summary>Centre del pom al fons del G1000 (no es mou amb les zones de F12: és part del panell).</summary>
            public readonly Point Center;
            public G1kEncoder3D(Point center) { Center = center; }

            public void EnsureBuilt(Action? done = null)
            {
                Task t;
                lock (s_buildLock) t = _build ??= Task.Run(Build);
                if (done != null) t.ContinueWith(_ => done());
            }

            /// <summary>Un pas de l'animació (cada ~16 ms): com la proposta, s'hi acosta un 45 % de la distància.</summary>
            public void Advance()
            {
                ShownO = MathF.Abs(TargetO - ShownO) > 0.003f ? ShownO + (TargetO - ShownO) * 0.45f : TargetO;
                ShownI = MathF.Abs(TargetI - ShownI) > 0.003f ? ShownI + (TargetI - ShownI) * 0.45f : TargetI;
            }

            static int s_last;
            static float SdfK(float x, float y, float z)
            {
                float r = MathF.Sqrt(x * x + y * y);
                float f1 = MathF.Max(r - OR, -z - 1);
                f1 = MathF.Max(f1, (z - HO + CS * (r - GR)) * CN);                 // cara de dalt cònica
                f1 = MathF.Max(f1, (z - (HO - Cone) + BS * (r - (OR - KB))) * BN);  // corona del perímetre
                float g = MathF.Max(r - GR, HO - 4 - z); f1 = MathF.Max(f1, -g);    // tall recte per dins (escletxa)
                float zz = z < HO ? HO : z, ri = IR - ITap * (zz - HO);
                float dx = (r - (ri - RR)) * KI, dz = z - (ZT - RR);
                float f2 = MathF.Sqrt(MathF.Max(dx, 0) * MathF.Max(dx, 0) + MathF.Max(dz, 0) * MathF.Max(dz, 0)) + MathF.Min(MathF.Max(dx, dz), 0) - RR;
                f2 = MathF.Max(f2, HO - 4.5f - z);
                s_last = f2 < f1 ? 4 : 3;
                return f2 < f1 ? f2 : f1;
            }
            static float Sdf(float x, float y, float z) => MathF.Min(SdfK(x, y, z), (z - Collar(MathF.Sqrt(x * x + y * y))) * 0.94f);

            static void Build()
            {
                int n = Side * Side * SS * SS;
                var typ = new byte[n]; var nxA = new float[n]; var nyA = new float[n]; var nzA = new float[n];
                var shA = new float[n]; var aoA = new float[n]; var thA = new float[n]; var zzA = new float[n]; var rrA = new float[n];
                int s = 0;
                for (int j = 0; j < Side; j++)
                    for (int i = 0; i < Side; i++)
                        for (int sy = 0; sy < SS; sy++)
                            for (int sx = 0; sx < SS; sx++, s++)
                            {
                                float X = i - Bound + (sx + 0.5f) / SS - 0.5f, Y = j - Bound + (sy + 0.5f) / SS - 0.5f;
                                if (MathF.Sqrt(X * X + Y * Y) > Bound) continue;
                                // (coordenades del pom: més petit i baixat, perquè la vora de baix quedi on era)
                                float px = X / KS, py = (Y - KDY) / KS, pz = ZT + 0.6f;
                                for (int it = 0; it < 140; it++)
                                {
                                    float f = Sdf(px, py, pz);
                                    if (f < 0.003f) break;
                                    pz -= MathF.Max(f * 0.85f, 0.01f);
                                    if (pz <= 0) { pz = 0; break; }
                                }
                                float nx = 0, ny = 0, nz = 1; int t;
                                float fk = SdfK(px, py, pz);
                                float rl0 = MathF.Sqrt(px * px + py * py);
                                if (fk > 0.004f && pz <= Collar(rl0) + 0.01f && rl0 >= CRl) t = 2;   // panell (només ombra)
                                else
                                {
                                    t = fk > 0.004f ? 1 : s_last; const float e = 0.04f;   // (1: collet del bisell)
                                    nx = Sdf(px + e, py, pz) - Sdf(px - e, py, pz); ny = Sdf(px, py + e, pz) - Sdf(px, py - e, pz); nz = Sdf(px, py, pz + e) - Sdf(px, py, pz - e);
                                    float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); if (nn == 0) nn = 1; nx /= nn; ny /= nn; nz /= nn;
                                }
                                // ombra suau cap a la llum
                                float res = 1, tt = 0.12f, qx0 = px + nx * 0.05f, qy0 = py + ny * 0.05f, qz0 = pz + nz * 0.05f;
                                for (int q = 0; q < 70; q++)
                                {
                                    float qx = qx0 + L[0] * tt, qy = qy0 + L[1] * tt, qz = qz0 + L[2] * tt;
                                    if (qz > ZT + 0.5f) break;
                                    float h = SdfK(qx, qy, qz); res = MathF.Min(res, 5 * h / tt);
                                    if (res < 0.002f) break;
                                    tt += MathF.Min(MathF.Max(h, 0.06f), 2f);
                                }
                                res = Math.Clamp(res, 0, 1);
                                float ao = 1;
                                for (int q = 1; q <= 3; q++) { float dd = q * 1.1f; ao -= MathF.Max(0, dd - Sdf(px + nx * dd, py + ny * dd, pz + nz * dd)) / dd * (0.5f / q); }
                                float r = MathF.Sqrt(px * px + py * py);
                                if (t == 3 && MathF.Abs(nz) < 0.7f && r > GR + 0.5f && pz >= 0.8f && pz <= HO - 0.3f) t = 13;
                                if (t == 4 && MathF.Abs(nz) < 0.7f && pz >= HO + 0.2f && pz <= ZT - RR - 0.4f) t = 14;
                                typ[s] = (byte)t; nxA[s] = nx; nyA[s] = ny; nzA[s] = nz; shA[s] = res * res * (3 - 2 * res);
                                aoA[s] = MathF.Max(0.25f, ao); thA[s] = MathF.Atan2(py, px); zzA[s] = pz; rrA[s] = r;
                            }
                _typ = typ; _nx = nxA; _ny = nyA; _nz = nzA; _sh = shA; _ao = aoA; _th = thA; _zz = zzA; _rr = rrA;
                _ready = true;
            }

            // ── imperfeccions (soroll de valor enganxat al pom) ──
            static float Hsh(int i, int j, int k)
            {
                unchecked
                {
                    int h = i * 374761393 + j * 668265263 + k * 2147483647;
                    h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                    return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296f;
                }
            }
            static float Vn(float x, float y, int k)
            {
                int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
                float fx = x - xi, fy = y - yi, u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
                float a = Hsh(xi, yi, k), b = Hsh(xi + 1, yi, k), c = Hsh(xi, yi + 1, k), d = Hsh(xi + 1, yi + 1, k);
                return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
            }
            /// <summary>(Pere 2026-12-16) imperfeccions exagerades per veure que gira (1 = les molt suaus de la proposta).</summary>
            const float ImpK = 3.5f;
            static float Imp(bool inner, float r, float a)
            {
                int k = inner ? 7 : 3;
                float x = r * MathF.Cos(a), y = r * MathF.Sin(a);
                float m = 1 + ImpK * (0.07f * (Vn(x / 9f, y / 9f, k) - 0.5f) + 0.05f * (Vn(x / 2.2f, y / 2.2f, k + 1) - 0.5f));
                float dust = Hsh((int)MathF.Floor(x / 1.6f), (int)MathF.Floor(y / 1.6f), k + 2) > 0.985f ? 0.10f * ImpK * 1.2f : 0f;
                float sc = MathF.Abs(MathF.Sin(a * 3 + r * 0.21f + k)) < 0.012f && r % 9 < 4 ? 0.06f * ImpK * 1.2f : 0f;
                return m + dust + sc;
            }

            /// <summary>Imatge del pom (Side x Side, centrada al centre del rotatiu) per als angles que es veuen.</summary>
            public Bitmap? Image()
            {
                if (!_ready) return null;
                if (_bmp != null && _bmpO == ShownO && _bmpI == ShownI) return _bmp;
                _bmp ??= new Bitmap(Side, Side, PixelFormat.Format32bppPArgb);
                var px = new int[Side * Side];
                const int k = SS * SS;
                for (int p = 0, s = 0; p < Side * Side; p++, s += k)
                {
                    float R = 0, A = 0;
                    for (int q = 0; q < k; q++)
                    {
                        int i = s + q, t = _typ[i];
                        if (t == 0) continue;
                        float sh = _sh[i];
                        if (t == 2) { A += 0.62f * (1 - sh); continue; }
                        if (t == 1)
                        {
                            // collet: color del panell, més clar cap a la llum i més fosc a l'ombra; s'esvaeix a la vora de fora
                            float lit = MathF.Max(0, _nx[i] * L[0] + _ny[i] * L[1] + _nz[i] * L[2]) * sh / L[2];
                            float cv = Panel * (0.15f + 0.85f * lit) * (0.55f + 0.45f * _ao[i]);
                            float fa = Math.Clamp((CollarRw - _rr[i] * KS) / CollarFade, 0, 1);
                            R += cv * fa; A += fa + (1 - fa) * 0.62f * (1 - sh);
                            continue;
                        }
                        float nx = _nx[i], ny = _ny[i], nz = _nz[i], kao = 1;
                        bool inner = t == 4 || t == 14;
                        float ang = inner ? ShownI : ShownO;
                        if (t > 10)
                        {
                            int N = inner ? NI : NO; float Rb = inner ? IR : OR, dep = inner ? DepI : DepO, th = _th[i] - ang, z = _zz[i];
                            float c = N / (2 * Rb), a1 = N * 0.5f * th + c * z, a2 = N * 0.5f * th - c * z;
                            float f1 = a1 / MathF.PI - MathF.Floor(a1 / MathF.PI), f2 = a2 / MathF.PI - MathF.Floor(a2 / MathF.PI);
                            float w1 = 1 - MathF.Abs(2 * f1 - 1), w2 = 1 - MathF.Abs(2 * f2 - 1);
                            float ds, dz, h;
                            if (w1 < w2) { h = w1; float g = (f1 < 0.5f ? 2 : -2) / MathF.PI; ds = g * c; dz = g * c; }
                            else { h = w2; float g = (f2 < 0.5f ? 2 : -2) / MathF.PI; ds = g * c; dz = -g * c; }
                            float ux = -MathF.Sin(_th[i]), uy = MathF.Cos(_th[i]);
                            float vx = -nz * nx, vy = -nz * ny, vz = 1 - nz * nz, vn = MathF.Sqrt(vx * vx + vy * vy + vz * vz);
                            if (vn == 0) vn = 1; vx /= vn; vy /= vn; vz /= vn;
                            nx -= dep * (ds * ux + dz * vx); ny -= dep * (ds * uy + dz * vy); nz -= dep * (dz * vz);
                            float nn = MathF.Sqrt(nx * nx + ny * ny + nz * nz); nx /= nn; ny /= nn; nz /= nn; kao = 0.6f + 0.4f * h;
                        }
                        float dif = MathF.Max(0, nx * L[0] + ny * L[1] + nz * L[2]) * sh;
                        float sp = MathF.Pow(MathF.Max(0, nx * H[0] + ny * H[1] + nz * H[2]), 28) * Spk * sh;
                        float fil = MathF.Max(0, nz);   // (llum de farciment des de davant)
                        float alb = Alb * (0.85f + 0.012f * _zz[i]) * Imp(inner, _rr[i], _th[i] - ang);
                        R += alb * (0.20f * _ao[i] * kao + 0.85f * dif + (t > 10 ? 0.55f : 0.25f) * fil * _ao[i] * kao) + sp * kao;
                        A += 1;
                    }
                    if (A <= 0) { px[p] = 0; continue; }
                    float v = R / A, al = A / k;                     // (premultiplicat: color * alfa)
                    int a8 = (int)MathF.Round(Math.Clamp(al, 0, 1) * 255);
                    int c8 = (int)MathF.Round(Math.Clamp(v * al, 0, 255));
                    int b8 = (int)MathF.Round(Math.Clamp(v * 0.99f * al, 0, 255));
                    px[p] = (a8 << 24) | (c8 << 16) | (c8 << 8) | b8;
                }
                var bd = _bmp.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try { System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length); }
                finally { _bmp.UnlockBits(bd); }
                _bmpO = ShownO; _bmpI = ShownI;
                return _bmp;
            }

            /// <summary>Dibuixa el pom centrat a (cx, cy) (coordenades de l'app).</summary>
            public void Draw(Graphics g, float cx, float cy)
            {
                var bmp = Image();
                if (bmp == null) return;
                var oldI = g.InterpolationMode; var oldP = g.PixelOffsetMode; var oldC = g.CompositingQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.CompositingQuality = CompositingQuality.HighQuality;
                using (var ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);   // (sense vora clara a l'escalar)
                    g.DrawImage(bmp, new Rectangle((int)MathF.Round(cx) - Bound, (int)MathF.Round(cy) - Bound, Side, Side), 0, 0, Side, Side, GraphicsUnit.Pixel, ia);
                }
                g.InterpolationMode = oldI; g.PixelOffsetMode = oldP; g.CompositingQuality = oldC;
            }
        }

        private System.Windows.Forms.Timer? _g1kEncTimer;

        /// <summary>Calcula el relleu dels poms pintats (un cop, en segon pla) i repinta quan és a punt.</summary>
        private void StartG1kEncoders()
        {
            foreach (var k in _g1kKnobs)
            {
                if (k.Encoder == null) continue;
                var enc = k.Encoder;
                enc.EnsureBuilt(() =>
                {
                    try { if (!IsDisposed && pbMain.IsHandleCreated) pbMain.BeginInvoke(new Action(() => pbMain.Invalidate(ToRealInvalidateRect(new Rectangle(enc.Center.X - 74, enc.Center.Y - 74, 148, 148))))); }
                    catch { }
                });
            }
        }

        /// <summary>Un pas del rotatiu (zona 0 / 1 exterior, 2 / 3 interior): el pom pintat gira 11,25° (32 clics per volta).</summary>
        private void G1kEncoderStep(G1kDualKnob k, int zone)
        {
            if (k.Encoder == null || zone > 3) return;
            const float step = MathF.PI * 2 / 32;
            float dir = zone % 2 == 0 ? -1 : 1;
            if (zone < 2) k.Encoder.TargetO += dir * step; else k.Encoder.TargetI += dir * step;
            if (_g1kEncTimer == null)
            {
                _g1kEncTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _g1kEncTimer.Tick += (s, e) =>
                {
                    bool any = false;
                    foreach (var o in _g1kKnobs)
                    {
                        if (o.Encoder == null || !o.Encoder.Animating) continue;
                        o.Encoder.Advance(); any = true;
                        var c = o.Encoder.Center;
                        pbMain.Invalidate(ToRealInvalidateRect(new Rectangle(c.X - 74, c.Y - 74, 148, 148)));
                    }
                    if (!any) _g1kEncTimer!.Stop();
                };
            }
            _g1kEncTimer.Start();
        }
    }
}
