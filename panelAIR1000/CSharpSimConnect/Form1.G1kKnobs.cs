using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using Microsoft.FlightSimulator.SimConnect;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-15) Rotatius dobles del G1000 amb el dit. Cada rotatiu és un quadrat gran fet de quatre quadrats:
    /// a dalt el rotatiu de fora (enters: − a l'esquerra, + a la dreta) i a baix el de dins (decimals: − i +), un 5 % més
    /// petits. Un cercle al mig, que talla les quatre cantonades de dins dels quadrats, és el polsador del rotatiu.
    /// En prémer, s'ombregen les 5 zones del rotatiu (perímetre blanc amb cantonades una mica arrodonides, farciment taronja
    /// translúcid i − / +, com a l'A320) fins a 2 s després de l'últim toc; la zona tocada, un instant més taronja. Amb F12 el conjunt es mou (arrossegant-lo) i es fa més gran
    /// o més petit des del centre (el quadradet taronja de baix a l'esquerra); es guarda al fitxer de calibratge (línia KNOB).
    /// De moment només el NAV del PFD.
    /// </summary>
    public partial class frmMain
    {
        private sealed class G1kDualKnob
        {
            public string Name = "";
            public Point Center;            // centre del cercle (coordenades de l'app, 3840x2160)
            public int Size;                // costat del quadrat gran (amplada de la fila de dalt)
            public SIMCONNECT_EVENTS OuterDec, OuterInc, InnerDec, InnerInc, Push;
            public int PressedZone = -1;    // 0 fora −, 1 fora +, 2 dins −, 3 dins +, 4 polsador
            public DateTime PressedUntil = DateTime.MinValue;
            public DateTime ZonesUntil = DateTime.MinValue;

            float HalfGap => Math.Max(2f, Size * 0.02f);
            float Top => Size / 2f - HalfGap;          // costat dels quadrats de dalt
            float Bottom => Top * 0.95f;               // costat dels de baix (5 % més petits)
            public float Radius => Size * 0.28f;       // cercle del polsador

            /// <summary>Quadrat de la zona i (0 dalt esquerra, 1 dalt dreta, 2 baix esquerra, 3 baix dreta).</summary>
            public RectangleF Square(int i)
            {
                float g = HalfGap, a = i < 2 ? Top : Bottom;
                float x = i % 2 == 0 ? Center.X - g - a : Center.X + g;
                float y = i < 2 ? Center.Y - g - a : Center.Y + g;
                return new RectangleF(x, y, a, a);
            }

            public Rectangle Bounds
            {
                get
                {
                    var u = RectangleF.Union(Square(0), Square(1));
                    u = RectangleF.Union(u, Square(2)); u = RectangleF.Union(u, Square(3));
                    return Rectangle.Ceiling(u);
                }
            }

            // (a baix a l'esquerra: a la dreta queda la pantalla del PFD, i en fer-lo gran el quadradet hi queia dins)
            public Rectangle ResizeHandle => new Rectangle(Bounds.Left - 4, Bounds.Bottom - 12, 16, 16);

            /// <summary>Zona sota el punt (−1 cap).</summary>
            public int HitZone(Point p)
            {
                float dx = p.X - Center.X, dy = p.Y - Center.Y;
                if (dx * dx + dy * dy <= Radius * Radius) return 4;
                for (int i = 0; i < 4; i++) if (Square(i).Contains(p)) return i;
                return -1;
            }

            public SIMCONNECT_EVENTS EventOf(int zone) => zone switch
            {
                0 => OuterDec, 1 => OuterInc, 2 => InnerDec, 3 => InnerInc, _ => Push
            };

            /// <summary>
            /// Contorn de la zona (inset px cap a dins): el polsador és un cercle; cada quadrat perd la cantonada de dins,
            /// tallada per l'arc del cercle.
            /// </summary>
            public GraphicsPath ZonePath(int zone, float inset)
            {
                var path = new GraphicsPath();
                float cx = Center.X, cy = Center.Y;
                if (zone == 4)
                {
                    float r = Math.Max(1f, Radius - inset);
                    path.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
                    return path;
                }
                var q = RectangleF.Inflate(Square(zone), -inset, -inset);
                float rr = Radius + inset;
                bool left = zone % 2 == 0, top = zone < 2;
                float ix = left ? q.Right : q.Left, iy = top ? q.Bottom : q.Top;    // vores de dins
                float ox = left ? q.Left : q.Right, oy = top ? q.Top : q.Bottom;    // vores de fora
                float dx = ix - cx, dy = iy - cy;
                float rc = Math.Min(10f, q.Width / 8f);   // cantonades una mica arrodonides
                if (dx * dx + dy * dy >= rr * rr)          // el cercle no hi arriba
                {
                    var o = new PointF(ox, oy); var a = new PointF(ix, oy); var c = new PointF(ix, iy); var b = new PointF(ox, iy);
                    RoundedPolygon(path, new[] { o, a, c, b }, rc);
                    return path;
                }
                float sx = left ? -1 : 1, sy = top ? -1 : 1;
                var p1 = new PointF(ix, cy + sy * (float)Math.Sqrt(rr * rr - dx * dx));   // tall a la vora vertical de dins
                var p2 = new PointF(cx + sx * (float)Math.Sqrt(rr * rr - dy * dy), iy);   // tall a la vora horitzontal de dins
                double a1 = Math.Atan2(p1.Y - cy, p1.X - cx) * 180 / Math.PI;
                double a2 = Math.Atan2(p2.Y - cy, p2.X - cx) * 180 / Math.PI;
                double sweep = a2 - a1;
                while (sweep > 180) sweep -= 360;
                while (sweep < -180) sweep += 360;
                var O = new PointF(ox, oy); var A = new PointF(ix, oy); var B = new PointF(ox, iy);
                rc = Math.Min(rc, Math.Min(Dist(A, p1), Dist(p2, B)) / 2f);
                // fora (O) → cantonada A → tall P1 → arc del cercle → tall P2 → cantonada B → O (les 3 cantonades rectes, arrodonides)
                var s = Toward(O, A, rc);
                path.AddLine(s, Toward(A, O, rc));
                Corner(path, Toward(A, O, rc), A, Toward(A, p1, rc));
                path.AddLine(Toward(A, p1, rc), p1);
                path.AddArc(cx - rr, cy - rr, 2 * rr, 2 * rr, (float)a1, (float)sweep);
                path.AddLine(p2, Toward(B, p2, rc));
                Corner(path, Toward(B, p2, rc), B, Toward(B, O, rc));
                path.AddLine(Toward(B, O, rc), Toward(O, B, rc));
                Corner(path, Toward(O, B, rc), O, s);
                path.CloseFigure();
                return path;
            }

            static float Dist(PointF a, PointF b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            /// <summary>Punt a d px de "from" en direcció a "to".</summary>
            static PointF Toward(PointF from, PointF to, float d)
            {
                float l = Dist(from, to);
                return l < 0.001f ? from : new PointF(from.X + (to.X - from.X) * d / l, from.Y + (to.Y - from.Y) * d / l);
            }
            /// <summary>Cantonada arrodonida de p a q passant per la cantonada c.</summary>
            static void Corner(GraphicsPath path, PointF p, PointF c, PointF q)
            {
                const float k = 0.55f;
                path.AddBezier(p, new PointF(p.X + (c.X - p.X) * k, p.Y + (c.Y - p.Y) * k),
                                  new PointF(q.X + (c.X - q.X) * k, q.Y + (c.Y - q.Y) * k), q);
            }
            static void RoundedPolygon(GraphicsPath path, PointF[] pts, float rc)
            {
                for (int i = 0; i < pts.Length; i++)
                {
                    var prev = pts[(i + pts.Length - 1) % pts.Length]; var c = pts[i]; var next = pts[(i + 1) % pts.Length];
                    var p = Toward(c, prev, rc); var q = Toward(c, next, rc);
                    if (i > 0) path.AddLine(path.GetLastPoint(), p);
                    Corner(path, p, c, q);
                }
                path.CloseFigure();
            }
        }

        private readonly List<G1kDualKnob> _g1kKnobs = new()
        {
            // NAV del PFD (centre del rotatiu mesurat a la pantalla 4K: 111, 261)
            new G1kDualKnob
            {
                Name = "PFD_NAV", Center = new Point(111, 261), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.NAV_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.NAV_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.NAV_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.NAV_INNER_INC,
                Push = SIMCONNECT_EVENTS.NAV_PUSH,
            },
        };

        private System.Windows.Forms.Timer? _g1kKnobTimer;
        private G1kDualKnob? _g1kKnobDrag, _g1kKnobResize;
        private Point _g1kKnobDragOffset, _g1kKnobResizeStartMouse, _g1kKnobResizeStartCenter;
        private int _g1kKnobResizeStartSize;

        /// <summary>Els rotatius es veuen i funcionen: mode G1000 (no TBM, no A320) amb llicència.</summary>
        private bool G1kKnobsActive => !_a320Active && !_g3000Active && pbMain.Visible && !LicLocked;

        private void InvalidateG1kKnob(G1kDualKnob k) => pbMain.Invalidate(ToRealInvalidateRect(Rectangle.Inflate(k.Bounds, 8, 8)));

        private void StartG1kKnobTimer()
        {
            if (_g1kKnobTimer == null)
            {
                _g1kKnobTimer = new System.Windows.Forms.Timer { Interval = 40 };
                _g1kKnobTimer.Tick += (s, e) =>
                {
                    var now = DateTime.UtcNow;
                    bool any = false;
                    foreach (var k in _g1kKnobs)
                    {
                        if (k.PressedZone >= 0 && now >= k.PressedUntil) { k.PressedZone = -1; InvalidateG1kKnob(k); }
                        if (k.ZonesUntil != DateTime.MinValue && now >= k.ZonesUntil) { k.ZonesUntil = DateTime.MinValue; InvalidateG1kKnob(k); }
                        any |= k.PressedZone >= 0 || k.ZonesUntil != DateTime.MinValue;
                    }
                    if (!any) _g1kKnobTimer!.Stop();
                };
            }
            _g1kKnobTimer.Start();
        }

        /// <summary>Clic / dit al panell (coordenades de l'app). true si l'ha agafat un rotatiu.</summary>
        private bool G1kKnobMouseDown(Point p)
        {
            if (!G1kKnobsActive) return false;
            foreach (var k in _g1kKnobs)
            {
                if (calibrationMode)
                {
                    if (k.ResizeHandle.Contains(p))
                    {
                        _g1kKnobResize = k; _g1kKnobResizeStartMouse = p; _g1kKnobResizeStartSize = k.Size; _g1kKnobResizeStartCenter = k.Center;
                        return true;
                    }
                    if (k.HitZone(p) >= 0)
                    {
                        _g1kKnobDrag = k; _g1kKnobDragOffset = new Point(p.X - k.Center.X, p.Y - k.Center.Y);
                        return true;
                    }
                    continue;
                }
                int zone = k.HitZone(p);
                if (zone < 0 || IsHiddenByActiveCover(k.Bounds)) continue;
                simconnect?.TransmitClientEvent(0, k.EventOf(zone), 1, SIMCONNECT_GROUPS.GROUP0, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
                MarkCommandSent();
                var now = DateTime.UtcNow;
                k.PressedZone = zone;
                k.PressedUntil = now.AddMilliseconds(120);
                k.ZonesUntil = now.AddSeconds(2);   // (Pere 2026-12-15) les 5 zones del rotatiu, fins a 2 s després de l'últim toc
                InvalidateG1kKnob(k);
                pbMain.Update();
                StartG1kKnobTimer();
                return true;
            }
            return false;
        }

        private bool G1kKnobMouseMove(Point p)
        {
            if (_g1kKnobDrag is G1kDualKnob d)
            {
                d.Center = new Point(p.X - _g1kKnobDragOffset.X, p.Y - _g1kKnobDragOffset.Y);
                pbMain.Invalidate();
                return true;
            }
            if (_g1kKnobResize is G1kDualKnob r)
            {
                // el centre no es mou (queda sobre el rotatiu): cap a fora i avall, més gran
                int delta = (_g1kKnobResizeStartMouse.X - p.X) + (p.Y - _g1kKnobResizeStartMouse.Y);
                r.Size = Math.Max(60, Math.Min(600, _g1kKnobResizeStartSize + delta));
                r.Center = _g1kKnobResizeStartCenter;
                pbMain.Invalidate();
                return true;
            }
            return false;
        }

        private bool G1kKnobMouseUp()
        {
            if (_g1kKnobDrag == null && _g1kKnobResize == null) return false;
            _g1kKnobDrag = null; _g1kKnobResize = null;
            try { ExportCalibrationPositions(silent: true); } catch { }
            return true;
        }

        private void ExportG1kKnobs(System.Text.StringBuilder sb)
        {
            foreach (var k in _g1kKnobs) sb.AppendLine($"KNOB:{k.Name}:{k.Center.X}:{k.Center.Y}:{k.Size}");
        }

        private void LoadG1kKnob(string name, int x, int y, string[] parts)
        {
            var k = _g1kKnobs.FirstOrDefault(o => o.Name == name);
            if (k == null) return;
            k.Center = new Point(x, y);
            if (parts.Length >= 5 && int.TryParse(parts[4], out int s) && s >= 60) k.Size = s;
        }

        private void DrawG1kKnobs(Graphics g)
        {
            if (!G1kKnobsActive) return;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var now = DateTime.UtcNow;
            foreach (var k in _g1kKnobs)
            {
                if (calibrationMode)
                {
                    using var fill = new SolidBrush(Color.FromArgb(120, 0, 120, 255));
                    using var pen = new Pen(_g1kKnobDrag == k || _g1kKnobResize == k ? Color.Yellow : Color.White, 2);
                    for (int z = 0; z < 5; z++)
                    {
                        using var path = k.ZonePath(z, 0);
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }
                    using (var handle = new SolidBrush(Color.FromArgb(200, 255, 165, 0))) g.FillRectangle(handle, k.ResizeHandle);
                    using (var font = new Font("Arial", 9, FontStyle.Bold))
                        g.DrawString($"{k.Name} {k.Size}", font, Brushes.White, k.Bounds.X, k.Bounds.Y - 16);
                    continue;
                }
                if (IsHiddenByActiveCover(k.Bounds)) continue;

                if (mainSurface.ShowAllAreas)
                {
                    // (botó del dit: totes les zones a la vista, com els altres botons)
                    using var br = new SolidBrush(Color.FromArgb(60, Color.Orange));
                    using var pen = new Pen(Color.Orange, 2);
                    for (int z = 0; z < 5; z++) { using var path = k.ZonePath(z, 1); g.FillPath(br, path); g.DrawPath(pen, path); }
                }
                else if (now < k.ZonesUntil)
                {
                    // les 5 zones del rotatiu mentre s'hi treballa (com a l'A320): perímetre blanc, farciment taronja
                    // translúcid (el mateix que el botó del dit), − / +
                    const float Stroke = 4f, Inset = 2f + Stroke / 2f;
                    using var fb = new SolidBrush(Color.FromArgb(60, Color.Orange));
                    using var pe = new Pen(Color.FromArgb(240, 255, 255, 255), Stroke) { LineJoin = LineJoin.Round };
                    for (int z = 0; z < 5; z++)
                    {
                        using var path = k.ZonePath(z, Inset);
                        g.FillPath(fb, path);
                        g.DrawPath(pe, path);
                        if (z < 4) DrawG1kKnobSign(g, k, z, Stroke);
                    }
                }

                if (k.PressedZone >= 0 && now < k.PressedUntil)
                {
                    // (la zona tocada, un instant una mica més taronja)
                    using var shadow = new SolidBrush(Color.FromArgb(90, 255, 140, 0));
                    using var path = k.ZonePath(k.PressedZone, 4);
                    g.FillPath(shadow, path);
                }
            }
            g.SmoothingMode = oldMode;
        }

        /// <summary>− o + petit a la cantonada de fora del quadrat (dalt: a dalt; baix: a baix).</summary>
        private static void DrawG1kKnobSign(Graphics g, G1kDualKnob k, int zone, float stroke)
        {
            var q = k.Square(zone);
            float sz = Math.Max(8f, Math.Min(16f, q.Width * 0.22f));
            float m = 2f + stroke + 4f + sz / 2f;
            float cx = zone % 2 == 0 ? q.Left + m : q.Right - m;
            float cy = zone < 2 ? q.Top + m : q.Bottom - m;
            using var sp = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(2f, sz / 6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(sp, cx - sz / 2, cy, cx + sz / 2, cy);
            if (zone % 2 == 1) g.DrawLine(sp, cx, cy - sz / 2, cx, cy + sz / 2);
        }
    }
}
