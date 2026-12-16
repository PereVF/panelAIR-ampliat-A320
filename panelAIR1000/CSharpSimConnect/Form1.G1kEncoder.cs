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
            sealed class Geo
            {
                public byte[] Typ; public float[] Nx, Ny, Nz, Sh, Ao, Th, Zz, Rr;
                public Geo(int n) { Typ = new byte[n]; Nx = new float[n]; Ny = new float[n]; Nz = new float[n]; Sh = new float[n]; Ao = new float[n]; Th = new float[n]; Zz = new float[n]; Rr = new float[n]; }
                public Geo Clone()
                {
                    var g = new Geo(0)
                    {
                        Typ = (byte[])Typ.Clone(), Nx = (float[])Nx.Clone(), Ny = (float[])Ny.Clone(), Nz = (float[])Nz.Clone(), Sh = (float[])Sh.Clone(),
                        Ao = (float[])Ao.Clone(), Th = (float[])Th.Clone(), Zz = (float[])Zz.Clone(), Rr = (float[])Rr.Clone()
                    };
                    return g;
                }
            }
            static Geo? s_geo;
            static volatile bool _ready;
            static Task? _build;
            static readonly object s_buildLock = new();
            Bitmap? _bmp, _bmpIn;   // (tot / només el pom petit, per fer-lo petit en prémer)
            float _bmpO = float.NaN, _bmpI = float.NaN;

            /// <summary>Angles (radiants): objectiu (pas fet) i el que es veu (animat cap a l'objectiu).</summary>
            public float TargetO, TargetI, ShownO, ShownI;
            public bool Animating => MathF.Abs(TargetO - ShownO) > 0.003f || MathF.Abs(TargetI - ShownI) > 0.003f
                                     || PressT != PressTarget || (PressT > 0 && !_pressHeld);
            public bool Ready => _ready;

            // ── (Pere 2026-12-16) polsador: en prémer, el pom petit es fa un 5 % més petit des del seu centre i el cercle
            // que queda lliure al voltant es veu negre; en deixar-lo, torna. Transició curta (~50 ms) i, si el toc és molt
            // curt, es queda premut un mínim de 150 ms perquè es vegi.
            public float PressT;            // 0 normal, 1 premut del tot
            bool _pressHeld;
            long _pressMinUntil;
            const float PressShrink = 0.05f;
            float PressTarget => _pressHeld || Environment.TickCount64 < _pressMinUntil ? 1f : 0f;
            public void Press() { _pressHeld = true; _pressMinUntil = Environment.TickCount64 + 150; }   // (HDG: tot el pom)
            public void Release() { _pressHeld = false; }
            /// <summary>Centre del pom al fons del G1000 (no es mou amb les zones de F12: és part del panell).</summary>
            public readonly Point Center;
            public G1kEncoder3D(Point center, bool triangle = false, bool single = false) { Center = center; _tri = triangle; _single = single; }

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
                float pt = PressTarget;
                PressT = pt > PressT ? MathF.Min(pt, PressT + 0.34f) : MathF.Max(pt, PressT - 0.34f);
            }

            [ThreadStatic] static int s_last;
            /// <summary>(Pere 2026-12-16) pom petit en triangle arrodonit (CRS): angle del pom (cos, sin), per fil.</summary>
            [ThreadStatic] static bool s_tri;
            /// <summary>(Pere 2026-12-16) rotatiu d'un sol pom (HDG), per fil.</summary>
            [ThreadStatic] static bool s_single;
            // HDG: un sol pom del diàmetre de l'anell gran del dual, cara de dalt plana amb la vora arrodonida i tres osques
            // (com al fons de l'app: a baix, a dalt a l'esquerra i a dalt a la dreta), que giren amb el pom
            const float SgH = 22f, SgRR = 5f, SgNotchR = 26f, SgNotchD = 64.5f;   // (osques amples i poc fondes: 43 px d'ample, 16 de fons)
            static readonly float[] SgNx = { 0f, MathF.Cos(MathF.PI * 7 / 6) * SgNotchD, MathF.Cos(MathF.PI * 11 / 6) * SgNotchD };
            static readonly float[] SgNy = { SgNotchD, MathF.Sin(MathF.PI * 7 / 6) * SgNotchD, MathF.Sin(MathF.PI * 11 / 6) * SgNotchD };
            /// <summary>(HDG) distància (2D) al contorn del pom, osques incloses (negativa a dins).</summary>
            static float SingleD2(float x, float y)
            {
                float r = MathF.Sqrt(x * x + y * y);
                float lx = x * s_tc + y * s_ts, ly = -x * s_ts + y * s_tc;     // (al marc del pom)
                float d = r - OR;
                for (int i = 0; i < 3; i++) { float ex = lx - SgNx[i], ey = ly - SgNy[i]; d = MathF.Max(d, SgNotchR - MathF.Sqrt(ex * ex + ey * ey)); }
                return d;
            }
            static float SingleSdf(float x, float y, float z)
            {
                float d = SingleD2(x, y);
                float dx = d + SgRR, dz = z - (SgH - SgRR);
                float f = MathF.Sqrt(MathF.Max(dx, 0) * MathF.Max(dx, 0) + MathF.Max(dz, 0) * MathF.Max(dz, 0)) + MathF.Min(MathF.Max(dx, dz), 0) - SgRR;
                return MathF.Max(f, -z - 1);
            }
            [ThreadStatic] static float s_tc, s_ts;
            // (Pere 2026-12-16) pom petit del CRS: el pom petit del NAV tal qual (mateix cilindre amb la paret en con, estriat i
            // vora de dalt; la cara plana de dalt fa el mateix diàmetre), retallat amb tres llimades verticals. A la cara de
            // dalt, les tres puntes que queden del cilindre fan 36° (com en un rellotge, de les 11:57 a les 12:03); les
            // llimades són una mica corbades (arcs de radi 150, a 24,2 px del centre). El forat del voltant és fondo.
            const float TriArc = 150f, TriIn = 24.21f, TriAlb = 1f, TriHoleDepth = 14f;
            static readonly float[] TriCx = new float[3], TriCy = new float[3];
            static G1kEncoder3D()
            {
                float D = TriArc - TriIn;
                for (int i = 0; i < 3; i++)
                {
                    float a = MathF.PI / 3 + i * 2 * MathF.PI / 3;   // (normal de cada llimada; les puntes a 0°, 120° i 240°)
                    TriCx[i] = -MathF.Cos(a) * D; TriCy[i] = -MathF.Sin(a) * D;
                }
            }
            /// <summary>Distància (2D) a les tres llimades (negativa a dins), al marc del pom.</summary>
            static float TriSides(float x, float y)
            {
                float lx = x * s_tc + y * s_ts, ly = -x * s_ts + y * s_tc;     // (al marc del pom)
                float m = -1e9f;
                for (int i = 0; i < 3; i++)
                {
                    float ex = lx - TriCx[i], ey = ly - TriCy[i];
                    m = MathF.Max(m, MathF.Sqrt(ex * ex + ey * ey) - TriArc);
                }
                return m;
            }
            /// <summary>(CRS) el punt és a una llimada (no a la part que queda del cilindre).</summary>
            static bool OnTriFlat(float x, float y, float z)
            {
                float r = MathF.Sqrt(x * x + y * y), zz = z < HO ? HO : z;
                return TriSides(x, y) >= r - IR + ITap * (zz - HO) - 0.15f;
            }
            static float SdfK(float x, float y, float z)
            {
                if (s_single) { s_last = 3; return SingleSdf(x, y, z); }
                float r = MathF.Sqrt(x * x + y * y);
                float f1 = MathF.Max(r - OR, -z - 1);
                f1 = MathF.Max(f1, (z - HO + CS * (r - GR)) * CN);                 // cara de dalt cònica
                f1 = MathF.Max(f1, (z - (HO - Cone) + BS * (r - (OR - KB))) * BN);  // corona del perímetre
                float hd = s_tri ? TriHoleDepth : 4f;
                float g = MathF.Max(r - GR, HO - hd - z); f1 = MathF.Max(f1, -g);    // tall recte per dins (escletxa)
                float zz = z < HO ? HO : z;
                float dIn = r - IR + ITap * (zz - HO);                              // pom petit (cilindre en con)
                if (s_tri) dIn = MathF.Max(dIn, TriSides(x, y));                    // (CRS) amb les tres llimades
                float dx = (dIn + RR) * KI, dz = z - (ZT - RR);
                float f2 = MathF.Sqrt(MathF.Max(dx, 0) * MathF.Max(dx, 0) + MathF.Max(dz, 0) * MathF.Max(dz, 0)) + MathF.Min(MathF.Max(dx, dz), 0) - RR;
                f2 = MathF.Max(f2, HO - hd - 0.5f - z);
                s_last = f2 < f1 ? 4 : 3;
                return f2 < f1 ? f2 : f1;
            }
            static float Sdf(float x, float y, float z) => MathF.Min(SdfK(x, y, z), (z - Collar(MathF.Sqrt(x * x + y * y))) * 0.94f);

            /// <summary>Coordenades de la 4K (respecte del centre) de la mostra s.</summary>
            static void SampleXY(int s, out float X, out float Y)
            {
                const int k = SS * SS;
                int p = s / k, q = s % k, i = p % Side, j = p / Side, sx = q % SS, sy = q / SS;
                X = i - Bound + (sx + 0.5f) / SS - 0.5f; Y = j - Bound + (sy + 0.5f) / SS - 0.5f;
            }

            static void Build()
            {
                int n = Side * Side * SS * SS;
                var geo = new Geo(n);
                s_tri = false;
                for (int s = 0; s < n; s++) Trace(geo, s);
                s_geo = geo;
                _ready = true;
            }

            /// <summary>Raig de la mostra s: on toca, normal, ombra i oclusió (amb la forma del pom petit d'aquest fil).</summary>
            static void Trace(Geo geo, int s)
            {
                var typ = geo.Typ; var nxA = geo.Nx; var nyA = geo.Ny; var nzA = geo.Nz; var shA = geo.Sh; var aoA = geo.Ao; var thA = geo.Th; var zzA = geo.Zz; var rrA = geo.Rr;
                SampleXY(s, out float X, out float Y);
                typ[s] = 0;
                if (MathF.Sqrt(X * X + Y * Y) > Bound) return;
                {
                            {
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
                                if (!s_single && t == 3 && MathF.Abs(nz) < 0.7f && r > GR + 0.5f && pz >= 0.8f && pz <= HO - 0.3f) t = 13;
                                if (t == 4 && MathF.Abs(nz) < 0.7f && pz >= HO + 0.2f && pz <= ZT - RR - 0.4f) t = 14;
                                if (!s_single && t == 3 && r < GR - 0.05f && pz < HO - 0.5f) t = 5;   // (fons del forat del pom petit: negre)
                                if (s_tri && t == 14 && OnTriFlat(px, py, pz)) t = 4;      // (CRS: les llimades no són estriades)
                                // (HDG) el cercle fosc on acaba el pom i comença el collet del bisell, com als duals
                                if (s_single && t == 1 && r < OR + 1.4f) t = 6;   // (cercle sencer + forat del bisell dins les osques)
                                typ[s] = (byte)t; nxA[s] = nx; nyA[s] = ny; nzA[s] = nz; shA[s] = res * res * (3 - 2 * res);
                                aoA[s] = MathF.Max(0.25f, ao); thA[s] = MathF.Atan2(py, px); zzA[s] = pz; rrA[s] = r;
                            }
                }
            }

            // ── (CRS) el pom petit és un triangle: la seva part es torna a calcular quan gira ──
            /// <summary>Radi (de la 4K, des del centre del pom) fins on arriba el triangle i la seva ombra.</summary>
            const float DynR = 50f;
            static int[]? s_dynIdx;
            readonly bool _tri, _single;
            Geo? _own;
            float _geoAng = float.NaN; bool _geoFast;
            Geo G => _own ?? s_geo!;

            void UpdateTriangle(bool fast)
            {
                if (!_tri && !_single) return;
                if (s_dynIdx == null)
                {
                    var l = new System.Collections.Generic.List<int>();
                    for (int s = 0; s < Side * Side * SS * SS; s++)
                    {
                        SampleXY(s, out float X, out float Y);
                        float lx = X / KS, ly = (Y - KDY) / KS;
                        if (lx * lx + ly * ly < DynR * DynR) l.Add(s);
                    }
                    s_dynIdx = l.ToArray();
                }
                float ang = _single ? ShownO : ShownI;   // (HDG: el pom gira amb els passos de fora)
                if (_geoAng == ang && (_geoFast == false || fast)) return;
                _own ??= s_geo!.Clone();
                s_tri = _tri; s_single = _single; s_tc = MathF.Cos(ang); s_ts = MathF.Sin(ang);
                const int mid = SS * SS / 2, n = Side * Side * SS * SS;
                if (_single)
                {
                    for (int s = 0; s < n; s++)   // (HDG: tot el pom i la seva ombra)
                    {
                        if (fast && s % (SS * SS) != mid) { _own.Typ[s] = 255; continue; }
                        Trace(_own, s);
                    }
                }
                else
                    foreach (int s in s_dynIdx)
                    {
                        if (fast && s % (SS * SS) != mid) { _own.Typ[s] = 255; continue; }   // (mentre gira: una mostra per píxel)
                        Trace(_own, s);
                    }
                s_tri = false; s_single = false;
                _geoAng = ang; _geoFast = fast;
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
                bool fast = Animating;
                if (_bmp != null && _bmpO == ShownO && _bmpI == ShownI && !((_tri || _single) && _geoFast && !fast)) return _bmp;
                UpdateTriangle(fast);
                var gg = G;
                var _typ = gg.Typ; var _nx = gg.Nx; var _ny = gg.Ny; var _nz = gg.Nz; var _sh = gg.Sh; var _ao = gg.Ao; var _th = gg.Th; var _zz = gg.Zz; var _rr = gg.Rr;
                _bmp ??= new Bitmap(Side, Side, PixelFormat.Format32bppPArgb);
                _bmpIn ??= new Bitmap(Side, Side, PixelFormat.Format32bppPArgb);
                var px = new int[Side * Side];
                var pxIn = new int[Side * Side];
                const int k = SS * SS;
                for (int p = 0, s = 0; p < Side * Side; p++, s += k)
                {
                    float R = 0, A = 0, RIn = 0, AIn = 0; int cnt = 0;
                    for (int q = 0; q < k; q++)
                    {
                        int i = s + q, t = _typ[i];
                        if (t == 255) continue;   // (mostra no calculada mentre gira el triangle)
                        cnt++;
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
                        if (t == 6) { R += 7 * (0.6f + 0.4f * sh); A += 1; continue; }   // (HDG) vora fosca del pom
                        if (t == 5)   // fons del forat del pom petit (Pere 2026-12-16: al voltant del triangle, no tan fosc)
                        { float hv = _tri ? 26f * (0.45f + 0.55f * sh) * (0.6f + 0.4f * _ao[i]) : 7 * (0.5f + 0.5f * sh); R += hv; A += 1; continue; }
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
                        float alb = Alb * (0.85f + 0.012f * _zz[i]) * Imp(inner, _rr[i], _th[i] - ang) * (_tri && inner ? TriAlb : 1f);
                        float cv2 = alb * (0.20f * _ao[i] * kao + 0.85f * dif + (t > 10 ? 0.55f : 0.25f) * fil * _ao[i] * kao) + sp * kao;
                        R += cv2; A += 1;
                        if (inner || _single) { RIn += cv2; AIn += 1; }   // (HDG: la capa que s'encongeix és tot el pom)
                    }
                    if (cnt == 0) cnt = 1;
                    pxIn[p] = Pm(RIn, AIn, cnt);
                    px[p] = Pm(R, A, cnt);
                }
                var bd = _bmp.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try { System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, px.Length); }
                finally { _bmp.UnlockBits(bd); }
                var bi = _bmpIn.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try { System.Runtime.InteropServices.Marshal.Copy(pxIn, 0, bi.Scan0, pxIn.Length); }
                finally { _bmpIn.UnlockBits(bi); }
                _bmpO = ShownO; _bmpI = ShownI;
                return _bmp;
            }

            /// <summary>Píxel premultiplicat (color * alfa) a partir de la suma de color R i de cobertura A de k mostres.</summary>
            static int Pm(float R, float A, int k)
            {
                if (A <= 0) return 0;
                float v = R / A, al = A / k;
                int a8 = (int)MathF.Round(Math.Clamp(al, 0, 1) * 255);
                int c8 = (int)MathF.Round(Math.Clamp(v * al, 0, 255));
                int b8 = (int)MathF.Round(Math.Clamp(v * 0.99f * al, 0, 255));
                return (a8 << 24) | (c8 << 16) | (c8 << 8) | b8;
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
                    int x0 = (int)MathF.Round(cx) - Bound, y0 = (int)MathF.Round(cy) - Bound;
                    g.DrawImage(bmp, new Rectangle(x0, y0, Side, Side), 0, 0, Side, Side, GraphicsUnit.Pixel, ia);
                    if (PressT > 0 && _bmpIn != null)
                    {
                        // premut: el forat del pom petit en negre i, a sobre, el pom petit reduït des del seu centre
                        float pxc = x0 + Bound + 0.5f, pyc = y0 + Bound + 0.5f + KDY, rh = (_single ? OR : GR) * KS + 0.3f;
                        var oldS = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var bk = new SolidBrush(Color.FromArgb(255, 3, 3, 3))) g.FillEllipse(bk, pxc - rh, pyc - rh, 2 * rh, 2 * rh);
                        g.SmoothingMode = oldS;
                        float sc = 1 - PressShrink * PressT;
                        var dst = new RectangleF(pxc + (x0 - pxc) * sc, pyc + (y0 - pyc) * sc, Side * sc, Side * sc);
                        g.DrawImage(_bmpIn, new[] { dst.Location, new PointF(dst.Right, dst.Top), new PointF(dst.Left, dst.Bottom) }, new RectangleF(0, 0, Side, Side), GraphicsUnit.Pixel, ia);
                    }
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
                if (k.TbmEnc is TbmEncoder te)
                {
                    te.EnsureBuilt(() =>
                    {
                        try { if (!IsDisposed && pbMain.IsHandleCreated) pbMain.BeginInvoke(new Action(() => pbMain.Invalidate(ToRealInvalidateRect(new Rectangle(te.Center.X - 62, te.Center.Y - 62, 124, 124))))); }
                        catch { }
                    });
                }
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
            if ((k.Encoder == null && k.TbmEnc == null) || zone > 3) return;
            const float step = MathF.PI * 2 / 32;
            float dir = zone % 2 == 0 ? -1 : 1;
            if (k.TbmEnc != null) { if (zone < 2) k.TbmEnc.TargetO += dir * step; else k.TbmEnc.TargetI += dir * step; StartG1kEncTimer(); return; }
            if (zone < 2) k.Encoder.TargetO += dir * step; else k.Encoder.TargetI += dir * step;
            StartG1kEncTimer();
        }

        /// <summary>Polsador (zona 4) premut o deixat: el pom petit s'enfonsa (Form1.G1kEncoder.cs).</summary>
        private void G1kEncoderPush(G1kDualKnob k, bool down)
        {
            if (k.TbmEnc != null) { if (down) k.TbmEnc.Press(); else k.TbmEnc.Release(); StartG1kEncTimer(); return; }
            if (k.Encoder == null) return;
            if (down) k.Encoder.Press(); else k.Encoder.Release();
            StartG1kEncTimer();
        }

        private void StartG1kEncTimer()
        {
            if (_g1kEncTimer == null)
            {
                _g1kEncTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _g1kEncTimer.Tick += (s, e) =>
                {
                    bool any = false;
                    foreach (var o in _g1kKnobs)
                    {
                        if (o.TbmEnc is TbmEncoder te && te.Animating)
                        {
                            te.Advance(); any = true;
                            pbMain.Invalidate(ToRealInvalidateRect(new Rectangle(te.Center.X - 62, te.Center.Y - 62, 124, 124)));
                            continue;
                        }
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
