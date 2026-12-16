using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-16) Joystick RANGE / PUSH PAN del PFD del G1000: el pom del fons (tal qual) es mostra premut (5 % més petit
    /// i negre al voltant) o tombat 10° cap a la zona premuda (proposta aprovada a la URL). Les imatges es fan un sol cop a partir
    /// del fons del G1000; el repòs és el fons mateix.
    /// </summary>
    public partial class frmMain
    {
        private sealed class G1kJoyArt
        {
            // centre del pom a la 4K (PFD 1675, 670.5; MFD 3728, 670.5) i mides mesurades del fons
            readonly float CX, CY;
            readonly int X0, Y0;
            const float RC = 27.6f;
            const int N = 100, SS = 3;
            public G1kJoyArt(float cx, float cy) { CX = cx; CY = cy; X0 = (int)MathF.Round(cx) - 50; Y0 = (int)MathF.Round(cy - 0.5f) - 50; }
            const float Shift = 7.5f, Wall = 5f, Hole = 7f;
            static readonly float CA = MathF.Cos(10 * MathF.PI / 180), SA = MathF.Sin(10 * MathF.PI / 180);
            static readonly float[] Ln = Norm(-0.30f, -0.50f, 1f);
            static float[] Norm(float x, float y, float z) { float n = MathF.Sqrt(x * x + y * y + z * z); return new[] { x / n, y / n, z / n }; }

            Bitmap?[]? s_img;   // 0 amunt, 1 avall, 2 esquerra, 3 dreta, 4 premut

            public void Draw(Graphics g, Bitmap? bg, int zone)
            {
                if (bg == null || zone < 0 || zone > 4) return;
                s_img ??= Build(bg);
                var b = s_img[zone];
                if (b != null) g.DrawImageUnscaled(b, X0, Y0);
            }

            Bitmap?[] Build(Bitmap bg)
            {
                // tros del fons (amb marge per a la interpolació)
                const int M = 4, W = N + 2 * M;
                var src = new float[W * W * 3];
                var crop = bg.Clone(new Rectangle(X0 - M, Y0 - M, W, W), PixelFormat.Format32bppArgb);
                var cd = crop.LockBits(new Rectangle(0, 0, W, W), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var raw = new int[W * W];
                System.Runtime.InteropServices.Marshal.Copy(cd.Scan0, raw, 0, W * W);
                crop.UnlockBits(cd); crop.Dispose();
                for (int i = 0; i < W * W; i++) { int c = raw[i]; src[i * 3] = (c >> 16) & 255; src[i * 3 + 1] = (c >> 8) & 255; src[i * 3 + 2] = c & 255; }

                void Smp(float x, float y, float f, ref float r, ref float gg, ref float b)
                {
                    float px = Math.Clamp(x - X0 + M, 0, W - 1.001f), py = Math.Clamp(y - Y0 + M, 0, W - 1.001f);
                    int x0 = (int)px, y0 = (int)py; float fx = px - x0, fy = py - y0;
                    int i = (y0 * W + x0) * 3, j = i + W * 3;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        float v = (src[i + ch] * (1 - fx) + src[i + 3 + ch] * fx) * (1 - fy) + (src[j + ch] * (1 - fx) + src[j + 3 + ch] * fx) * fy;
                        if (ch == 0) r += v * f; else if (ch == 1) gg += v * f; else b += v * f;
                    }
                }

                var res = new Bitmap?[5];
                for (int zone = 0; zone < 5; zone++)
                {
                    var px = new int[N * N];
                    float ux = 0, uy = 0;
                    if (zone < 4) { var d = G1kDualKnob.JoyDir(zone); ux = d.X; uy = d.Y; }
                    float vx = -uy, vy = ux, tx = CX + Shift * ux, ty = CY + Shift * uy;
                    float lit = (SA * ux * Ln[0] + SA * uy * Ln[1] + CA * Ln[2]) / Ln[2];
                    for (int j = 0; j < N; j++)
                        for (int i = 0; i < N; i++)
                        {
                            float R = 0, G = 0, B = 0;
                            for (int sy = 0; sy < SS; sy++)
                                for (int sx = 0; sx < SS; sx++)
                                {
                                    float x = X0 + i + (sx + 0.5f) / SS - 0.5f, y = Y0 + j + (sy + 0.5f) / SS - 0.5f;
                                    float dx = x - CX, dy = y - CY, r = MathF.Sqrt(dx * dx + dy * dy);
                                    if (zone == 4)
                                    {
                                        const float sc = 0.95f;
                                        if (r <= RC * sc) Smp(CX + dx / sc, CY + dy / sc, 1, ref R, ref G, ref B);
                                        else if (r <= RC + 0.3f) { R += 3; G += 3; B += 3; }
                                        else Smp(x, y, 1, ref R, ref G, ref B);
                                        continue;
                                    }
                                    // cap de dalt: desplaçat cap a on es tomba i escurçat (cos 10°) en aquella direcció
                                    float qx = x - tx, qy = y - ty, a = (qx * ux + qy * uy) / CA, bb = qx * vx + qy * vy;
                                    if (a * a + bb * bb <= RC * RC) { Smp(CX + a * ux + bb * vx, CY + a * uy + bb * vy, lit, ref R, ref G, ref B); continue; }
                                    // paret del pom que es veu pel costat contrari
                                    float t = Math.Clamp(-(qx * ux + qy * uy), 0, Wall);
                                    float wx = x - (tx - t * ux), wy = y - (ty - t * uy), wd = MathF.Sqrt(wx * wx + wy * wy);
                                    if (wd <= RC)
                                    {
                                        float nx = wx / MathF.Max(wd, 1e-3f), ny = wy / MathF.Max(wd, 1e-3f);
                                        float v = 16 + 24 * MathF.Max(0, -(nx * 0.30f + ny * 0.50f) / 0.583f);
                                        R += v; G += v; B += v + 1; continue;
                                    }
                                    if (r <= RC + 0.8f) { R += Hole; G += Hole; B += Hole; continue; }
                                    Smp(x, y, 1, ref R, ref G, ref B);
                                }
                            const int k = SS * SS;
                            int ri = Math.Clamp((int)MathF.Round(R / k), 0, 255), gi = Math.Clamp((int)MathF.Round(G / k), 0, 255), bi = Math.Clamp((int)MathF.Round(B / k), 0, 255);
                            px[j * N + i] = unchecked((int)0xFF000000) | (ri << 16) | (gi << 8) | bi;
                        }
                    var bmp = new Bitmap(N, N, PixelFormat.Format32bppArgb);
                    var bd = bmp.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    System.Runtime.InteropServices.Marshal.Copy(px, 0, bd.Scan0, N * N);
                    bmp.UnlockBits(bd);
                    res[zone] = bmp;
                }
                return res;
            }
        }

        // zona del joystick que es mostra (k.JoyZone, −1 repòs); com a mínim 150 ms, perquè un toc curt també es vegi
        private System.Windows.Forms.Timer? _g1kJoyTimer;

        private void G1kJoyShow(G1kDualKnob k, int zone)
        {
            k.JoyZone = zone; k.JoyUntil = Environment.TickCount64 + 150; k.JoyReleased = false;
            pbMain.Invalidate(ToRealInvalidateRect(k.Bounds));
        }

        private void G1kJoyRelease(G1kDualKnob k)
        {
            k.JoyReleased = true;
            if (Environment.TickCount64 >= k.JoyUntil) { k.JoyZone = -1; pbMain.Invalidate(ToRealInvalidateRect(k.Bounds)); return; }
            if (_g1kJoyTimer == null)
            {
                _g1kJoyTimer = new System.Windows.Forms.Timer { Interval = 20 };
                _g1kJoyTimer.Tick += (s, e) =>
                {
                    bool any = false; long now = Environment.TickCount64;
                    foreach (var o in _g1kKnobs)
                    {
                        if (!o.Joystick || o.JoyZone < 0 || !o.JoyReleased) continue;
                        if (now >= o.JoyUntil) { o.JoyZone = -1; pbMain.Invalidate(ToRealInvalidateRect(o.Bounds)); }
                        else any = true;
                    }
                    if (!any) _g1kJoyTimer!.Stop();
                };
            }
            _g1kJoyTimer.Start();
        }
    }
}
