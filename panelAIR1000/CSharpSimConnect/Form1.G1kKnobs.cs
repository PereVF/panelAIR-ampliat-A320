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
    /// En prémer, es veuen les 5 zones del rotatiu (perímetre groc com el del botó del dit, cantonades una mica arrodonides,
    /// sense farciment, i − / +) fins a 2 s després de l'últim toc. Sense cap altre impuls de color en prémer.
    /// Mantenint el dit a + o − més de 0,6 s, els números corren (NAV 5 passos per segon, HDG 15). Les zones només es veuen amb l'opció "Show knob zones while turning" de l'AUX, com a l'A320. Amb F12 el conjunt es mou (arrossegant-lo) i es fa més gran
    /// o més petit des del centre (el quadradet taronja de baix a l'esquerra); es guarda al fitxer de calibratge (línia KNOB).
    /// De moment, al PFD: NAV, COM, CRS/BARO, FMS i ALT (dobles), el HDG (un sol pom) i el joystick RANGE / PUSH PAN (4 cons).
    /// </summary>
    public partial class frmMain
    {
        private sealed class G1kDualKnob
        {
            public string Name = "";
            public Point Center;            // centre del cercle (coordenades de l'app, 3840x2160)
            public int Size;                // costat del quadrat gran (amplada de la fila de dalt)
            public SIMCONNECT_EVENTS OuterDec, OuterInc, InnerDec, InnerInc, Push;
            /// <summary>
            /// (Pere 2026-12-16) Rotatiu d'un sol pom (p.ex. HDG): només un − i un + a cada costat del cercle, a l'alçada del
            /// centre, de la mida dels rectangles de dalt del doble i amb la forma del cercle. Fa servir OuterDec / OuterInc.
            /// </summary>
            public bool Single;
            /// <summary>
            /// (Pere 2026-12-16) TBM: el rotatiu és al mòdul AP del G3000 (només es veu i funciona amb el TBM). Com que hi ha
            /// botons als costats, el + va a dalt i el − a baix (Vertical); el pom pintat que gira és TbmEnc (Form1.TbmKnobs.cs).
            /// </summary>
            public bool Tbm, Vertical;
            public TbmEncoder? TbmEnc;
            /// <summary>(TBM CRS1 / CRS2) el pas va al curs del NAV actiu: VOR1_OBI o, amb el NAV2 seleccionat, VOR2_OBI.</summary>
            public bool CrsFollowsNav;
            /// <summary>(Pere 2026-12-16) false: rotatiu doble sense polsador; el cercle del mig no fa res.</summary>
            public bool HasPush = true;
            /// <summary>(Pere 2026-12-16) el polsador només fa l'animació (ALT: el G1000 no hi té cap ordre).</summary>
            public bool PushVisualOnly;
            /// <summary>Valor que acompanya cada pas (NAV: 1, com el RotAIR; HDG: 0).</summary>
            public uint StepParam = 1;
            /// <summary>Passos per segon mantenint el dit (NAV: 5; HDG: 15, Pere 2026-12-16: 3 vegades més ràpid).</summary>
            public double RepeatRate = 5;
            /// <summary>Valor del polsador (null: 1). HDG SYNC: el rumb actual.</summary>
            public Func<uint>? PushParam;
            public DateTime ZonesUntil = DateTime.MinValue;
            /// <summary>(Pere 2026-12-16) pom pintat que gira amb cada pas (de moment, només el NAV del PFD; Form1.G1kEncoder.cs).</summary>
            public G1kEncoder3D? Encoder;

            /// <summary>
            /// (Pere 2026-12-16) Joystick (RANGE / PUSH PAN): 4 cons amb el vèrtex al centre del cercle i la base al perímetre de
            /// fora del conjunt (un quadrat), tallats pel cercle del mig (polsador). Zones 0 amunt, 1 avall, 2 esquerra, 3 dreta.
            /// </summary>
            public bool Joystick;
            /// <summary>(joystick) ordres de les zones 0 amunt, 1 avall, 2 esquerra, 3 dreta.</summary>
            public SIMCONNECT_EVENTS[] JoyEvents = Array.Empty<SIMCONNECT_EVENTS>();
            /// <summary>(joystick) el pom premut o tombat (Form1.G1kJoystick.cs) i la zona que mostra (−1 repòs).</summary>
            public G1kJoyArt? JoyArt;
            public int JoyZone = -1;
            public long JoyUntil;
            public bool JoyReleased = true;
            /// <summary>(Pere 2026-12-16) sense cap ordre al simulador (PILOT / PASS de l'àudio: MSFS no en té): només gira i s'enfonsa.</summary>
            public bool NoSim;
            /// <summary>
            /// (Pere 2026-12-17) ordres H: per zona (0 −, 1 +, 2 −, 3 +, 4 polsador) en lloc de les SIMCONNECT_EVENTS: el SFS no té
            /// les rodes del TSC2, i el TBM fa servir AS3000_TSC_Horizontal_2_… (el TSC1 és AS3000_TSC_Horizontal_1_…).
            /// </summary>
            public string?[]? HEvents;
            /// <summary>(joystick) mig costat del quadrat del conjunt, de la mida aproximada del conjunt del doble.</summary>
            public float JoyHalf => Size * 0.55f;
            public static PointF JoyDir(int zone) => zone switch { 0 => new(0, -1), 1 => new(0, 1), 2 => new(-1, 0), _ => new(1, 0) };
            /// <summary>
            /// (Pere 2026-12-17) joystick: del centre a la vora de dalt i a les dels costats (proporcions de Size; per defecte, el
            /// quadrat d'abans). La de baix continua a JoyHalf (DIRECT i MENU). Amb RANGE: zones 5 (−, cantonada de dalt esquerra)
            /// i 6 (+, cantonada de dalt dreta).
            /// </summary>
            public float JoyUpK = 0.55f, JoySideK = 0.55f;
            public bool HasRange;
            public SIMCONNECT_EVENTS RangeDec, RangeInc;
            public RectangleF JoyRect => new RectangleF(Center.X - Size * JoySideK, Center.Y - Size * JoyUpK, 2 * Size * JoySideK, Size * JoyUpK + JoyHalf);

            /// <summary>Zones del rotatiu: 0 −, 1 + (de dalt al doble), 2 − i 3 + (de baix, només al doble), 4 polsador (joystick: 5 i 6, RANGE − i +).</summary>
            public int[] Zones => Joystick && HasRange ? new[] { 0, 1, 2, 3, 5, 6, 4 } : Single ? new[] { 0, 1, 4 } : HasPush ? new[] { 0, 1, 2, 3, 4 } : new[] { 0, 1, 2, 3 };

            float HalfGap => Math.Max(2f, Size * 0.02f);
            float Top => Size / 2f - HalfGap;          // costat dels quadrats de dalt
            float Bottom => Top * 0.95f;               // costat dels de baix (5 % més petits)
            public float Radius => Size * 0.28f;       // cercle del polsador

            /// <summary>(Pere 2026-12-16) els rectangles, un 20 % més amples que alts (l'alçada no canvia).</summary>
            const float WidthFactor = 1.2f;

            /// <summary>Rectangle de la zona i (0 dalt esquerra, 1 dalt dreta, 2 baix esquerra, 3 baix dreta).</summary>
            public RectangleF Square(int i)
            {
                if (Single && Vertical)
                {
                    // (+ a dalt, − a baix, de l'amplada del pom; l'alçada, la del rectangle del simple)
                    float gv = HalfGap, av = Size * 0.75f, hv = Top * WidthFactor * 1.25f;   // (Pere 2026-12-16: un 25 % més alts)
                    return new RectangleF(Center.X - av / 2, i == 1 ? Center.Y - gv - hv : Center.Y + gv, av, hv);
                }
                float g = HalfGap, a = i < 2 ? Top : Bottom, w = a * WidthFactor;
                float x = i % 2 == 0 ? Center.X - g - w : Center.X + g;   // (s'eixamplen cap a fora: la vora de dins no es mou)
                float y = Single ? Center.Y - a / 2 : i < 2 ? Center.Y - g - a : Center.Y + g;   // (simple: a l'alçada del centre)
                return new RectangleF(x, y, w, a);
            }

            public Rectangle Bounds
            {
                get
                {
                    if (Joystick) return Rectangle.Ceiling(JoyRect);
                    var u = new RectangleF(Center.X - Radius, Center.Y - Radius, 2 * Radius, 2 * Radius);
                    foreach (int z in Zones) if (z < 4) u = RectangleF.Union(u, Square(z));
                    return Rectangle.Ceiling(u);
                }
            }

            // (a baix a l'esquerra: a la dreta queda la pantalla del PFD, i en fer-lo gran el quadradet hi queia dins)
            public Rectangle ResizeHandle => new Rectangle(Bounds.Left - 4, Bounds.Bottom - 12, 16, 16);

            /// <summary>Zona sota el punt (−1 cap).</summary>
            public int HitZone(Point p)
            {
                float dx = p.X - Center.X, dy = p.Y - Center.Y;
                if (dx * dx + dy * dy <= Radius * Radius) return HasPush ? 4 : -1;
                if (Joystick)
                {
                    var r = JoyRect;
                    if (p.X < r.Left || p.X > r.Right || p.Y < r.Top || p.Y > r.Bottom) return -1;
                    if (HasRange) foreach (int z in new[] { 5, 6 }) if (InTriangle(p, JoyCorner(z))) return z;
                    // (el con on cau, sense espais morts: les diagonals van del centre a les cantonades)
                    double a = Ang(p), aUL = Ang(new PointF(r.Left, r.Top)), aUR = Ang(new PointF(r.Right, r.Top)),
                           aDR = Ang(new PointF(r.Right, r.Bottom)), aDL = Ang(new PointF(r.Left, r.Bottom));
                    return a >= aUL && a < aUR ? 0 : a >= aDR && a < aDL ? 1 : a >= aDL && a < aUL ? 2 : 3;
                }
                foreach (int z in Zones) if (z < 4 && Square(z).Contains(p)) return z;
                return -1;
            }

            public SIMCONNECT_EVENTS EventOf(int zone) => Joystick && zone < 4 ? JoyEvents[zone] : zone switch
            {
                0 => OuterDec, 1 => OuterInc, 2 => InnerDec, 3 => InnerInc, 5 => RangeDec, 6 => RangeInc, _ => Push
            };

            /// <summary>Angle (graus, 0..360, y avall) del punt vist des del centre.</summary>
            double Ang(PointF p) { double a = Math.Atan2(p.Y - Center.Y, p.X - Center.X) * 180 / Math.PI; return a < 0 ? a + 360 : a; }
            static float Cross(PointF o, PointF a, PointF b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            static bool InTriangle(PointF p, PointF[] t) => Cross(t[0], t[1], p) >= 0 && Cross(t[1], t[2], p) >= 0 && Cross(t[2], t[0], p) >= 0;

            /// <summary>(joystick) cantonada del RANGE (5 dalt esquerra, 6 dalt dreta), vèrtexs en sentit horari.</summary>
            public PointF[] JoyCorner(int zone)
            {
                var r = JoyRect; float lv = Size * 0.625f, ax = Size * 0.05f;
                return zone == 5 ? new[] { new PointF(r.Left, r.Top), new PointF(Center.X - ax, r.Top), new PointF(r.Left, r.Top + lv) }
                                 : new[] { new PointF(Center.X + ax, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Top + lv) };
            }

            /// <summary>On la diagonal del centre a la cantonada c talla el tall de la cantonada del RANGE (a–b).</summary>
            PointF DiagCut(PointF c, PointF a, PointF b)
            {
                var C = new PointF(Center.X, Center.Y);
                return LineX(C, new PointF(c.X - C.X, c.Y - C.Y), a, new PointF(b.X - a.X, b.Y - a.Y)) ?? c;
            }

            /// <summary>(joystick) vèrtexs de fora del con, en sentit horari, entre les dues diagonals.</summary>
            PointF[] JoyCone(int zone)
            {
                var r = JoyRect;
                PointF ul = new(r.Left, r.Top), ur = new(r.Right, r.Top), dr = new(r.Right, r.Bottom), dl = new(r.Left, r.Bottom);
                if (!HasRange) return zone switch { 0 => new[] { ul, ur }, 3 => new[] { ur, dr }, 1 => new[] { dr, dl }, _ => new[] { dl, ul } };
                var L = JoyCorner(5); var R = JoyCorner(6);
                PointF iL = DiagCut(ul, L[1], L[2]), iR = DiagCut(ur, R[0], R[2]);
                return zone switch
                {
                    0 => new[] { iL, L[1], R[0], iR },
                    3 => new[] { iR, R[2], dr },
                    1 => new[] { dr, dl },
                    _ => new[] { dl, L[2], iL },
                };
            }

            /// <summary>Intersecció de les rectes p + t·d i q + s·e (null si són paral·leles).</summary>
            static PointF? LineX(PointF p, PointF d, PointF q, PointF e)
            {
                float den = d.X * e.Y - d.Y * e.X;
                if (Math.Abs(den) < 1e-6f) return null;
                float t = ((q.X - p.X) * e.Y - (q.Y - p.Y) * e.X) / den;
                return new PointF(p.X + t * d.X, p.Y + t * d.Y);
            }
            /// <summary>Recta a–b desplaçada dist px cap a dins (polígon en sentit horari, y avall: la dreta del recorregut).</summary>
            static (PointF p, PointF d) Shift(PointF a, PointF b, float dist)
            {
                var d = new PointF(b.X - a.X, b.Y - a.Y); float l = Math.Max(1e-6f, (float)Math.Sqrt(d.X * d.X + d.Y * d.Y));
                return (new PointF(a.X - d.Y / l * dist, a.Y + d.X / l * dist), d);
            }
            /// <summary>El tram a–b és una vora de fora del joystick (no toca cap altra zona).</summary>
            bool JoyOuter(PointF a, PointF b)
            {
                var r = JoyRect; const float e = 0.01f;
                return (Math.Abs(a.X - b.X) < e && (Math.Abs(a.X - r.Left) < e || Math.Abs(a.X - r.Right) < e))
                    || (Math.Abs(a.Y - b.Y) < e && (Math.Abs(a.Y - r.Top) < e || Math.Abs(a.Y - r.Bottom) < e));
            }

            /// <summary>
            /// (joystick) Con: dels dos costats (diagonals) a les vores de fora, separat dels veïns per l'espai entre zones i
            /// amb la punta tallada per l'arc del cercle; cantonades una mica arrodonides.
            /// </summary>
            void JoyConePath(GraphicsPath path, int zone, float inset)
            {
                var C = new PointF(Center.X, Center.Y);
                var pts = JoyCone(zone);
                float rr = Radius + inset, gap = HalfGap + inset;
                // rectes: diagonal d'entrada (del centre cap a fora), trams de fora i diagonal de sortida (cap al centre)
                var lines = new List<(PointF p, PointF d)> { Shift(C, pts[0], gap) };
                for (int i = 0; i + 1 < pts.Length; i++) lines.Add(Shift(pts[i], pts[i + 1], JoyOuter(pts[i], pts[i + 1]) ? inset : gap));
                lines.Add(Shift(pts[^1], C, gap));
                var v = new List<PointF>();
                for (int i = 0; i + 1 < lines.Count; i++)
                {
                    if (LineX(lines[i].p, lines[i].d, lines[i + 1].p, lines[i + 1].d) is not PointF x) return;
                    v.Add(x);
                }
                if (CircleX(lines[0], rr, true) is not PointF S || CircleX(lines[^1], rr, false) is not PointF E) return;
                if (Dist(S, C) >= Dist(v[0], C) || Dist(E, C) >= Dist(v[^1], C)) return;   // (massa petit per dibuixar-lo)
                var all = new List<PointF> { S }; all.AddRange(v); all.Add(E);
                path.AddLine(S, S);
                for (int i = 1; i + 1 < all.Count; i++)
                {
                    float rc = Math.Min(4f, Math.Min(Dist(all[i - 1], all[i]), Dist(all[i], all[i + 1])) / 2.5f);
                    var p = Toward(all[i], all[i - 1], rc); var q = Toward(all[i], all[i + 1], rc);
                    path.AddLine(path.GetLastPoint(), p);
                    Corner(path, p, all[i], q);
                }
                path.AddLine(path.GetLastPoint(), E);
                double aE = Math.Atan2(E.Y - C.Y, E.X - C.X) * 180 / Math.PI, aS = Math.Atan2(S.Y - C.Y, S.X - C.X) * 180 / Math.PI;
                double sweep = aS - aE;
                while (sweep > 0) sweep -= 360;
                while (sweep <= -360) sweep += 360;
                path.AddArc(C.X - rr, C.Y - rr, 2 * rr, 2 * rr, (float)aE, (float)sweep);
                path.CloseFigure();
            }

            /// <summary>On la recta talla el cercle del polsador (first: el tall de més enllà en el sentit de la recta; si no, el primer).</summary>
            PointF? CircleX((PointF p, PointF d) l, float rr, bool far)
            {
                float fx = l.p.X - Center.X, fy = l.p.Y - Center.Y;
                float a = l.d.X * l.d.X + l.d.Y * l.d.Y, b = 2 * (fx * l.d.X + fy * l.d.Y), c = fx * fx + fy * fy - rr * rr;
                float disc = b * b - 4 * a * c;
                if (a < 1e-6f || disc < 0) return null;
                float sq = (float)Math.Sqrt(disc), t = far ? (-b + sq) / (2 * a) : (-b - sq) / (2 * a);
                return new PointF(l.p.X + t * l.d.X, l.p.Y + t * l.d.Y);
            }

            /// <summary>(joystick) cantonada del RANGE: triangle separat del con veí i una mica arrodonit.</summary>
            void JoyCornerPath(GraphicsPath path, int zone, float inset)
            {
                var t = JoyCorner(zone); float gap = HalfGap + inset;
                var l = new (PointF p, PointF d)[3];
                for (int i = 0; i < 3; i++) l[i] = Shift(t[i], t[(i + 1) % 3], JoyOuter(t[i], t[(i + 1) % 3]) ? inset : gap);
                var v = new PointF[3];
                for (int i = 0; i < 3; i++)
                {
                    if (LineX(l[(i + 2) % 3].p, l[(i + 2) % 3].d, l[i].p, l[i].d) is not PointF x) return;
                    v[i] = x;
                }
                RoundedPolygon(path, v, Math.Min(4f, Math.Min(Dist(v[0], v[1]), Dist(v[1], v[2])) / 4f));
            }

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
                if (Joystick) { if (zone >= 5) JoyCornerPath(path, zone, inset); else JoyConePath(path, zone, inset); return path; }
                var q = RectangleF.Inflate(Square(zone), -inset, -inset);
                float rr = Radius + inset;
                if (Single && Vertical) { VerticalPath(path, q, zone == 1, rr); return path; }
                if (Single) { SinglePath(path, q, zone % 2 == 0, rr, Center.X, Center.Y); return path; }
                bool left = zone % 2 == 0, top = zone < 2;
                float ix = left ? q.Right : q.Left, iy = top ? q.Bottom : q.Top;    // vores de dins
                float ox = left ? q.Left : q.Right, oy = top ? q.Top : q.Bottom;    // vores de fora
                float dx = ix - cx, dy = iy - cy;
                float rc = Math.Min(5f, Math.Min(q.Width, q.Height) / 16f);   // cantonades una mica arrodonides (Pere: la meitat del primer radi)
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

            /// <summary>
            /// (simple) Rectangle a l'alçada del centre: el costat de dins és l'arc del cercle, que talla les vores de dalt i de
            /// baix; les dues cantonades de fora, una mica arrodonides.
            /// </summary>
            void SinglePath(GraphicsPath path, RectangleF q, bool left, float rr, float cx, float cy)
            {
                float sx = left ? -1 : 1;
                float ox = left ? q.Left : q.Right;
                float rc = Math.Min(5f, Math.Min(q.Width, q.Height) / 16f);
                float ht = q.Top - cy, hb = q.Bottom - cy;
                if (rr <= Math.Max(Math.Abs(ht), Math.Abs(hb)))   // el cercle no arriba a les vores de dalt i de baix
                {
                    var r0 = new PointF(q.Left, q.Top); var r1 = new PointF(q.Right, q.Top); var r2 = new PointF(q.Right, q.Bottom); var r3 = new PointF(q.Left, q.Bottom);
                    RoundedPolygon(path, new[] { r0, r1, r2, r3 }, rc);
                    return;
                }
                var OT = new PointF(ox, q.Top); var OB = new PointF(ox, q.Bottom);
                var PT = new PointF(cx + sx * (float)Math.Sqrt(rr * rr - ht * ht), q.Top);      // tall a la vora de dalt
                var PB = new PointF(cx + sx * (float)Math.Sqrt(rr * rr - hb * hb), q.Bottom);   // tall a la vora de baix
                double a1 = Math.Atan2(PT.Y - cy, PT.X - cx) * 180 / Math.PI;
                double a2 = Math.Atan2(PB.Y - cy, PB.X - cx) * 180 / Math.PI;
                double sweep = a2 - a1;
                while (sweep > 180) sweep -= 360;
                while (sweep < -180) sweep += 360;
                rc = Math.Min(rc, Math.Min(Dist(OT, PT), Dist(OT, OB)) / 2f);
                var s = Toward(OT, PT, rc);
                path.AddLine(s, PT);
                path.AddArc(cx - rr, cy - rr, 2 * rr, 2 * rr, (float)a1, (float)sweep);
                path.AddLine(PB, Toward(OB, PB, rc));
                Corner(path, Toward(OB, PB, rc), OB, Toward(OB, OT, rc));
                path.AddLine(Toward(OB, OT, rc), Toward(OT, OB, rc));
                Corner(path, Toward(OT, OB, rc), OT, s);
                path.CloseFigure();
            }

            /// <summary>
            /// (TBM, + a dalt i − a baix) El cercle mana: la vora de dins del rectangle es talla amb l'arc del cercle (el
            /// rectangle no hi entra); les quatre cantonades, una mica arrodonides.
            /// </summary>
            void VerticalPath(GraphicsPath path, RectangleF q, bool top, float rr)
            {
                float cx = Center.X, cy = Center.Y, iy = top ? q.Bottom : q.Top, oy = top ? q.Top : q.Bottom;
                float rc = Math.Min(5f, Math.Min(q.Width, q.Height) / 16f);
                var OL = new PointF(q.Left, oy); var OR = new PointF(q.Right, oy); var IR = new PointF(q.Right, iy); var IL = new PointF(q.Left, iy);
                float by = iy - cy;
                if (Math.Abs(by) >= rr) { RoundedPolygon(path, new[] { OL, OR, IR, IL }, rc); return; }
                float dx = Math.Min((float)Math.Sqrt(rr * rr - by * by), q.Width / 2f - 2 * rc - 1);
                var PR = new PointF(cx + dx, iy); var PL = new PointF(cx - dx, iy);
                double a1 = Math.Atan2(by, dx) * 180 / Math.PI, a2 = Math.Atan2(by, -dx) * 180 / Math.PI, sweep = a2 - a1;
                while (sweep > 180) sweep -= 360;
                while (sweep < -180) sweep += 360;
                var s = Toward(OL, OR, rc);
                path.AddLine(s, Toward(OR, OL, rc));
                Corner(path, Toward(OR, OL, rc), OR, Toward(OR, IR, rc));
                path.AddLine(Toward(OR, IR, rc), Toward(IR, OR, rc));
                Corner(path, Toward(IR, OR, rc), IR, Toward(IR, PR, rc));
                path.AddLine(Toward(IR, PR, rc), PR);
                path.AddArc(cx - rr, cy - rr, 2 * rr, 2 * rr, (float)a1, (float)sweep);
                path.AddLine(PL, Toward(IL, PL, rc));
                Corner(path, Toward(IL, PL, rc), IL, Toward(IL, OL, rc));
                path.AddLine(Toward(IL, OL, rc), Toward(OL, IL, rc));
                Corner(path, Toward(OL, IL, rc), OL, s);
                path.CloseFigure();
            }

            /// <summary>(joystick) punt de coordenades del con (u: del centre cap a fora; v: de través) a la pantalla.</summary>
            public PointF ConePoint(int zone, float u, float v)
            {
                var d = JoyDir(zone);
                return new PointF(Center.X + u * d.X - v * d.Y, Center.Y + u * d.Y + v * d.X);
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
                Encoder = new G1kEncoder3D(new Point(111, 261)),
            },
            // HDG del PFD, un sol pom (centre mesurat a la pantalla 4K: 111, 470). Les mateixes ordres que el RotAIR:
            // HEADING_BUG_INC / DEC i, prement-lo, HDG SYNC (HEADING_BUG_SET amb el rumb actual; s'hi posa a EnsureG1kTouchFilter)
            new G1kDualKnob
            {
                Name = "PFD_HDG", Center = new Point(111, 470), Size = 160, Single = true, StepParam = 0, RepeatRate = 15,
                OuterDec = SIMCONNECT_EVENTS.HDG_BUG_DEC, OuterInc = SIMCONNECT_EVENTS.HDG_BUG_INC,
                Push = SIMCONNECT_EVENTS.HDG_SYNC,
                Encoder = new G1kEncoder3D(new Point(111, 470), single: true),   // (pom pintat d'un sol pom, amb tres osques)
            },
            // Joystick (RANGE / PUSH PAN) del PFD (centre mesurat a la pantalla 4K: 1675, 670): 4 cons per moure el mapa i,
            // prement-lo, PUSH PAN. Les ordres SFS del SFSmonitor (SFS.G1000_PFD_PAN_*), amb valor 0 com les del MFD.
            new G1kDualKnob
            {
                Name = "PFD_JOY", Center = new Point(1675, 670), Size = 160, Joystick = true, StepParam = 0,
                JoyEvents = new[] { SIMCONNECT_EVENTS.PFD_PAN_UP, SIMCONNECT_EVENTS.PFD_PAN_DOWN, SIMCONNECT_EVENTS.PFD_PAN_LEFT, SIMCONNECT_EVENTS.PFD_PAN_RIGHT },
                Push = SIMCONNECT_EVENTS.PFD_PAN_PUSH, PushParam = () => 0,
                JoyArt = new G1kJoyArt(1675f, 670.5f),
                // (Pere 2026-12-17) a dalt fins a 4 px de les zones del CRS / BARO (554), a la dreta fins a la vora del bisell (1783),
                // a l'esquerra simètric; RANGE a les cantonades de dalt
                JoyUpK = 115.84f / 160f, JoySideK = 108f / 160f,
                HasRange = true, RangeDec = SIMCONNECT_EVENTS.PFD_RANGE_DEC, RangeInc = SIMCONNECT_EVENTS.PFD_RANGE_INC,
            },
            // (Pere 2026-12-16) Els altres rotatius dobles del PFD, amb el pom pintat que gira (centres trobats comparant el
            // dibuix del NAV amb el fons 4K). Les zones, 6 px més avall que el centre del pom, com Pere va centrar el NAV
            // amb F12 (pom a 261, zones a 267). Les mateixes ordres que el RotAIR (pas 1, polsador 0).
            new G1kDualKnob
            {
                Name = "PFD_COM", Center = new Point(1674, 266), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.COM_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.COM_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.COM_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.COM_INNER_INC,
                Push = SIMCONNECT_EVENTS.COM_PUSH, PushParam = () => 0,
                Encoder = new G1kEncoder3D(new Point(1674, 260)),
            },
            // CRS / BARO: l'anell de fora és el BARO i el pom de dins el CRS; prement-lo, CRS CTR
            new G1kDualKnob
            {
                Name = "PFD_CRS", Center = new Point(1675, 474), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.BARO_DEC, OuterInc = SIMCONNECT_EVENTS.BARO_INC,
                InnerDec = SIMCONNECT_EVENTS.CRS_DEC, InnerInc = SIMCONNECT_EVENTS.CRS_INC,
                Push = SIMCONNECT_EVENTS.CRS_PUSH, PushParam = () => 0,
                Encoder = new G1kEncoder3D(new Point(1675, 468), triangle: true),   // (pom petit en triangle arrodonit)
            },
            new G1kDualKnob
            {
                Name = "PFD_FMS", Center = new Point(1674, 1073), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.FMS_PFD_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.FMS_PFD_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.FMS_PFD_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.FMS_PFD_INNER_INC,
                Push = SIMCONNECT_EVENTS.CRSR_PFD_PUSH, PushParam = () => 0,
                Encoder = new G1kEncoder3D(new Point(1674, 1067)),
            },
            // ALT: el G1000 no hi té cap ordre de polsador; el cercle del mig només fa l'animació d'enfonsar-se
            new G1kDualKnob
            {
                Name = "PFD_ALT", Center = new Point(108, 1073), Size = 160, PushVisualOnly = true,
                OuterDec = SIMCONNECT_EVENTS.ALT_G1000_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.ALT_G1000_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.ALT_G1000_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.ALT_G1000_INNER_INC,
                Encoder = new G1kEncoder3D(new Point(108, 1067)),
            },
            // (Pere 2026-12-16) El MFD, igual que el PFD (centres trobats comparant cada pom del PFD amb el fons 4K; zones dels
            // dobles 6 px més avall). NAV, HDG, ALT, COM i CRS / BARO fan el mateix que al PFD (el SFS no té ordres pròpies del
            // MFD per a aquests; al G1000 són els mateixos); el FMS i el joystick, les ordres SFS del MFD.
            new G1kDualKnob
            {
                Name = "MFD_NAV", Center = new Point(2163, 266), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.NAV_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.NAV_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.NAV_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.NAV_INNER_INC,
                Push = SIMCONNECT_EVENTS.NAV_PUSH,
                Encoder = new G1kEncoder3D(new Point(2163, 260)),
            },
            new G1kDualKnob
            {
                Name = "MFD_HDG", Center = new Point(2164, 470), Size = 160, Single = true, StepParam = 0, RepeatRate = 15,
                OuterDec = SIMCONNECT_EVENTS.HDG_BUG_DEC, OuterInc = SIMCONNECT_EVENTS.HDG_BUG_INC,
                Push = SIMCONNECT_EVENTS.HDG_SYNC,
                Encoder = new G1kEncoder3D(new Point(2164, 470), single: true),
            },
            new G1kDualKnob
            {
                Name = "MFD_ALT", Center = new Point(2163, 1074), Size = 160, PushVisualOnly = true,
                OuterDec = SIMCONNECT_EVENTS.ALT_G1000_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.ALT_G1000_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.ALT_G1000_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.ALT_G1000_INNER_INC,
                Encoder = new G1kEncoder3D(new Point(2163, 1068)),
            },
            new G1kDualKnob
            {
                Name = "MFD_COM", Center = new Point(3727, 267), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.COM_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.COM_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.COM_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.COM_INNER_INC,
                Push = SIMCONNECT_EVENTS.COM_PUSH, PushParam = () => 0,
                Encoder = new G1kEncoder3D(new Point(3727, 261)),
            },
            new G1kDualKnob
            {
                Name = "MFD_CRS", Center = new Point(3729, 474), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.BARO_DEC, OuterInc = SIMCONNECT_EVENTS.BARO_INC,
                InnerDec = SIMCONNECT_EVENTS.CRS_DEC, InnerInc = SIMCONNECT_EVENTS.CRS_INC,
                Push = SIMCONNECT_EVENTS.CRS_PUSH, PushParam = () => 0,
                Encoder = new G1kEncoder3D(new Point(3729, 468), triangle: true),
            },
            new G1kDualKnob
            {
                Name = "MFD_JOY", Center = new Point(3728, 670), Size = 160, Joystick = true, StepParam = 0,
                JoyEvents = new[] { SIMCONNECT_EVENTS.MFD_PAN_UP, SIMCONNECT_EVENTS.MFD_PAN_DOWN, SIMCONNECT_EVENTS.MFD_PAN_LEFT, SIMCONNECT_EVENTS.MFD_PAN_RIGHT },
                Push = SIMCONNECT_EVENTS.PAN_PUSH, PushParam = () => 0,
                JoyArt = new G1kJoyArt(3728f, 670.5f),
                // (Pere 2026-12-17) com el del PFD; a la dreta fins a la vora de la pantalla 4K (3839)
                JoyUpK = 115.84f / 160f, JoySideK = 111f / 160f,
                HasRange = true, RangeDec = SIMCONNECT_EVENTS.MFD_RANGE_DEC, RangeInc = SIMCONNECT_EVENTS.MFD_RANGE_INC,
            },
            new G1kDualKnob
            {
                Name = "MFD_FMS", Center = new Point(3728, 1073), Size = 160,
                OuterDec = SIMCONNECT_EVENTS.FMS_MFD_OUTER_DEC, OuterInc = SIMCONNECT_EVENTS.FMS_MFD_OUTER_INC,
                InnerDec = SIMCONNECT_EVENTS.FMS_MFD_INNER_DEC, InnerInc = SIMCONNECT_EVENTS.FMS_MFD_INNER_INC,
                Push = SIMCONNECT_EVENTS.CRSR_MDF_PUSH, PushParam = () => 0,
                Encoder = new G1kEncoder3D(new Point(3728, 1067)),
            },
            // (Pere 2026-12-16) TBM, mòdul AP del G3000: CRS1 (centre del bisell 2641, 231). + a dalt, − a baix, polsador al mig
            // (CRS1 DIR, com el botó que hi havia). Pas: VOR1_OBI_INC / DEC (el curs del NAV1).
            new G1kDualKnob
            {
                Name = "TBM_CRS1", Center = new Point(2641, 231), Size = 160, Single = true, Vertical = true, Tbm = true,
                StepParam = 0, RepeatRate = 15,
                OuterDec = SIMCONNECT_EVENTS.G3K_CRS1_DEC, OuterInc = SIMCONNECT_EVENTS.G3K_CRS1_INC, CrsFollowsNav = true,
                Push = SIMCONNECT_EVENTS.G3K_CRS1_DIR, PushParam = () => 0,
                TbmEnc = new TbmEncoder(new Point(2641, 231), TbmStyle.ApGear),
            },
            // HDG (bisell 2384, 231): HEADING_BUG_INC / DEC; prement-lo, HDG SYNC (el rumb actual; s'hi posa a EnsureG1kTouchFilter)
            new G1kDualKnob
            {
                Name = "TBM_HDG", Center = new Point(2384, 231), Size = 160, Single = true, Vertical = true, Tbm = true,
                StepParam = 0, RepeatRate = 15,
                OuterDec = SIMCONNECT_EVENTS.HDG_BUG_DEC, OuterInc = SIMCONNECT_EVENTS.HDG_BUG_INC,
                Push = SIMCONNECT_EVENTS.G3K_HDG_SYNC,
                TbmEnc = new TbmEncoder(new Point(2384, 231), TbmStyle.ApHdg),
            },
            // ALT SEL (bisell 3211, 231): AP_ALT_VAR_INC / DEC; no té polsador al TBM: el cercle només fa l'animació
            new G1kDualKnob
            {
                Name = "TBM_ALT", Center = new Point(3211, 231), Size = 160, Single = true, Vertical = true, Tbm = true,
                StepParam = 0, RepeatRate = 15, PushVisualOnly = true,
                OuterDec = SIMCONNECT_EVENTS.G3K_ALT_DEC, OuterInc = SIMCONNECT_EVENTS.G3K_ALT_INC,
                TbmEnc = new TbmEncoder(new Point(3211, 231), TbmStyle.ApGear),
            },
            // CRS2 (bisell 3707, 231): al TBM fa el mateix que el CRS1 (Pere 2026-12-16: un és del pilot i l'altre del copilot)
            new G1kDualKnob
            {
                Name = "TBM_CRS2", Center = new Point(3707, 231), Size = 160, Single = true, Vertical = true, Tbm = true,
                StepParam = 0, RepeatRate = 15,
                OuterDec = SIMCONNECT_EVENTS.G3K_CRS1_DEC, OuterInc = SIMCONNECT_EVENTS.G3K_CRS1_INC, CrsFollowsNav = true,
                Push = SIMCONNECT_EVENTS.G3K_CRS2_DIR, PushParam = () => 0,
                TbmEnc = new TbmEncoder(new Point(3707, 231), TbmStyle.ApGear),
            },
            // (Pere 2026-12-17) TBM BARO: el del CRS1 (més petit), a sota del MASTER CAUTION. + a dalt, − a baix, polsador = STD.
            // Ordres H: del G3000 de WT (les del model del TBM): AS3000_PFD_1_BARO_INC / DEC / PUSH.
            new G1kDualKnob
            {
                Name = "TBM_BARO", Center = new Point(TbmKnobArt.BaroX, TbmKnobArt.BaroY), Size = 131, Single = true, Vertical = true, Tbm = true,
                StepParam = 0, RepeatRate = 15,
                HEvents = new[] { "AS3000_PFD_1_BARO_DEC", "AS3000_PFD_1_BARO_INC", null, null, "AS3000_PFD_1_BARO_PUSH" },
                TbmEnc = new TbmEncoder(new Point(TbmKnobArt.BaroX, TbmKnobArt.BaroY), TbmStyle.ApBaro),
            },
            // (Pere 2026-12-16) TBM, TSC1 i TSC2: a dalt el doble del G1000, a baix el pom dentat de l'AP (més petits i blavosos).
            // Zones als costats, com el NAV i el HDG del G1000. TSC1: ordres SFS amb valor 0; TSC2: ordres H: (el SFS no les té).
            new G1kDualKnob
            {
                Name = "TSC1_TOP", Center = new Point(2676, 1728), Size = 120, Tbm = true, StepParam = 0,
                OuterDec = SIMCONNECT_EVENTS.G3K_TSC1_TOP_LG_DEC, OuterInc = SIMCONNECT_EVENTS.G3K_TSC1_TOP_LG_INC,
                InnerDec = SIMCONNECT_EVENTS.G3K_TSC1_TOP_SM_DEC, InnerInc = SIMCONNECT_EVENTS.G3K_TSC1_TOP_SM_INC,
                Push = SIMCONNECT_EVENTS.G3K_TSC1_TKP, PushParam = () => 0,
                TbmEnc = new TbmEncoder(new Point(2676, 1728), TbmStyle.TscDual),
            },
            new G1kDualKnob
            {
                Name = "TSC1_BOT", Center = new Point(2676, 2043), Size = 120, Single = true, Tbm = true, StepParam = 0,
                OuterDec = SIMCONNECT_EVENTS.G3K_TSC1_BOT_SM_DEC, OuterInc = SIMCONNECT_EVENTS.G3K_TSC1_BOT_SM_INC,
                Push = SIMCONNECT_EVENTS.G3K_TSC1_BKP, PushParam = () => 0,
                TbmEnc = new TbmEncoder(new Point(2676, 2043), TbmStyle.TscGear),
            },
            new G1kDualKnob
            {
                Name = "TSC2_TOP", Center = new Point(3632, 1729), Size = 120, Tbm = true, StepParam = 0,
                HEvents = new[] { "AS3000_TSC_Horizontal_2_TopKnob_Large_DEC", "AS3000_TSC_Horizontal_2_TopKnob_Large_INC",
                    "AS3000_TSC_Horizontal_2_TopKnob_Small_DEC", "AS3000_TSC_Horizontal_2_TopKnob_Small_INC", "AS3000_TSC_Horizontal_2_TopKnob_Push" },
                TbmEnc = new TbmEncoder(new Point(3632, 1729), TbmStyle.TscDual),
            },
            new G1kDualKnob
            {
                Name = "TSC2_BOT", Center = new Point(3632, 2044), Size = 120, Single = true, Tbm = true, StepParam = 0,
                HEvents = new[] { "AS3000_TSC_Horizontal_2_BottomKnob_Small_DEC", "AS3000_TSC_Horizontal_2_BottomKnob_Small_INC", null, null, "AS3000_TSC_Horizontal_2_BottomKnob_Push" },
                TbmEnc = new TbmEncoder(new Point(3632, 2044), TbmStyle.TscGear),
            },
            // Panell d'àudio: PILOT / PASS (VOL / SQ), de la mateixa mida que els dobles del PFD. MSFS no té cap ordre per a
            // aquest pom: gira i s'enfonsa, però no envia res.
            new G1kDualKnob
            {
                Name = "AUD_VOL", Center = new Point(1919, 986), Size = 160, NoSim = true,
                Encoder = new G1kEncoder3D(new Point(1919, 980)),
            },
        };

        private System.Windows.Forms.Timer? _g1kKnobTimer;
        private G1kDualKnob? _g1kKnobDrag, _g1kKnobResize;
        private Point _g1kKnobDragOffset, _g1kKnobResizeStartMouse, _g1kKnobResizeStartCenter;
        private int _g1kKnobResizeStartSize;

        /// <summary>Els rotatius es veuen i funcionen: mode G1000 (no TBM, no A320) amb llicència.</summary>
        private bool G1kKnobsActive => !_a320Active && !_g3000Active && pbMain.Visible && !LicLocked;
        /// <summary>(TBM) els rotatius del mòdul AP del G3000.</summary>
        private bool TbmKnobsActive => !_a320Active && _g3000Active && pbMain.Visible && !LicLocked;
        private bool KnobOn(G1kDualKnob k) => k.Tbm ? TbmKnobsActive : G1kKnobsActive;

        private void InvalidateG1kKnob(G1kDualKnob k) => pbMain.Invalidate(ToRealInvalidateRect(Rectangle.Inflate(k.Bounds, 8, 8)));

        private void StartG1kKnobTimer()
        {
            if (_g1kKnobTimer == null)
            {
                _g1kKnobTimer = new System.Windows.Forms.Timer { Interval = 40 };
                _g1kKnobTimer.Tick += (s, e) =>
                {
                    var now = DateTime.UtcNow;
                    G1kKnobRepeatTick();
                    bool any = _g1kPress != null;
                    foreach (var k in _g1kKnobs)
                    {
                        if (k == _g1kPress) k.ZonesUntil = now.AddSeconds(2);   // mentre es manté el dit, queden a la vista
                        if (k.ZonesUntil != DateTime.MinValue && now >= k.ZonesUntil) { k.ZonesUntil = DateTime.MinValue; InvalidateG1kKnob(k); }
                        any |= k.ZonesUntil != DateTime.MinValue;
                    }
                    if (!any) _g1kKnobTimer!.Stop();
                };
            }
            _g1kKnobTimer.Start();
        }

        // ── Com el rotatiu doble de l'A320 (OhKnob DualZones): un toc fa un pas en aixecar el dit; mantenint el dit a + o −
        // més de 0,6 s, passos seguits (RepeatRate per segon), fins que s'aixeca (llavors ja no fa el pas del toc). Amb el dit, Windows
        // no envia el clic fins que el dit s'aixeca: el toc es pren directament del WM_POINTERDOWN / WM_POINTERUP tàctil
        // (G1kTouchFilter) i el clic que Windows fabrica després s'ignora.
        private const double G1kRpDelay = 0.6;   // (la velocitat, a cada rotatiu: RepeatRate)
        private static readonly System.Diagnostics.Stopwatch s_g1kClock = System.Diagnostics.Stopwatch.StartNew();
        private G1kDualKnob? _g1kPress;
        private int _g1kPressZone, _g1kRpDone;
        private double _g1kPressStart;
        private bool _g1kTouchFilterOn;

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetMessageExtraInfo();
        /// <summary>El missatge de ratolí actual l'ha fabricat Windows a partir d'un toc.</summary>
        private static bool IsTouchPromotedMouse() => ((long)GetMessageExtraInfo() & 0xFFFFFF00) == 0xFF515700;

        private void G1kStep(G1kDualKnob k, int zone)
        {
            if (k.NoSim) { G1kEncoderStep(k, zone); return; }   // (només l'animació)
            if (zone == 4 && k.PushVisualOnly) return;   // (només l'animació)
            if (XpC172Knob(k, zone)) return;   // (X-Plane 12, C172 G1000: Form1.XpC172.cs)
            if (k.HEvents != null)
            {
                if (zone < k.HEvents.Length && k.HEvents[zone] is string h) { SendGenericRpn($"(>H:{h})"); MarkCommandSent(); }
                if (zone < 4) G1kEncoderStep(k, zone);
                return;
            }
            var ev = k.EventOf(zone);
            if (k.CrsFollowsNav && zone < 2 && _tbmNavSel == 2) ev = zone == 0 ? SIMCONNECT_EVENTS.G3K_CRS2_DEC : SIMCONNECT_EVENTS.G3K_CRS2_INC;
            simconnect?.TransmitClientEvent(0, ev, zone == 4 ? (k.PushParam?.Invoke() ?? 1u) : k.StepParam, SIMCONNECT_GROUPS.GROUP0, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
            MarkCommandSent();
            G1kEncoderStep(k, zone);   // el pom pintat gira 11,25°
        }

        /// <summary>Comença a prémer (ratolí avall o dit avall). true si és una zona d'un rotatiu.</summary>
        private bool G1kKnobPressStart(Point p)
        {
            if (calibrationMode) return false;
            foreach (var k in _g1kKnobs)
            {
                if (!KnobOn(k)) continue;
                int zone = k.HitZone(p);
                if (zone < 0 || IsHiddenByActiveCover(k.Bounds)) continue;
                _g1kPress = k; _g1kPressZone = zone; _g1kPressStart = s_g1kClock.Elapsed.TotalSeconds; _g1kRpDone = 0;
                if (zone == 4) G1kEncoderPush(k, true);   // el pom petit s'enfonsa mentre es prem
                if (k.Joystick && zone <= 4) G1kJoyShow(k, zone);   // (joystick: premut o tombat cap a la zona; el RANGE no el tomba)
                k.ZonesUntil = DateTime.UtcNow.AddSeconds(2);   // (Pere 2026-12-15) les 5 zones, fins a 2 s després de l'últim toc
                InvalidateG1kKnob(k);
                pbMain.Update();
                StartG1kKnobTimer();
                return true;
            }
            return false;
        }

        /// <summary>Deixa de prémer: si no ha anat repetint, el pas del toc (o el polsador).</summary>
        private void G1kKnobPressEnd()
        {
            if (_g1kPress is not G1kDualKnob k) return;
            if (_g1kRpDone == 0) G1kStep(k, _g1kPressZone);
            if (_g1kPressZone == 4) G1kEncoderPush(k, false);
            _g1kPress = null;
            if (k.Joystick) G1kJoyRelease(k);
            k.ZonesUntil = DateTime.UtcNow.AddSeconds(2);
            StartG1kKnobTimer();
        }

        private void G1kKnobRepeatTick()
        {
            if (_g1kPress is not G1kDualKnob k || _g1kPressZone == 4) return;   // (el polsador no es repeteix)
            double t = s_g1kClock.Elapsed.TotalSeconds - _g1kPressStart - G1kRpDelay;
            if (t < 0) return;
            int due = 1 + (int)Math.Floor(t * k.RepeatRate);
            while (_g1kRpDone < due) { _g1kRpDone++; G1kStep(k, _g1kPressZone); }
        }

        /// <summary>Dit a pbMain: WM_POINTERDOWN / WM_POINTERUP tàctils (veure TouchDetector).</summary>
        private sealed class G1kTouchFilter : System.Windows.Forms.IMessageFilter
        {
            private readonly frmMain _f;
            public G1kTouchFilter(frmMain f) { _f = f; }
            [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetPointerType(uint pointerId, out int pointerType);
            public bool PreFilterMessage(ref System.Windows.Forms.Message m)
            {
                const int WM_POINTERDOWN = 0x0246, WM_POINTERUP = 0x0247;
                if (m.Msg != WM_POINTERDOWN && m.Msg != WM_POINTERUP) return false;
                if (_f.IsDisposed || !_f.pbMain.IsHandleCreated || m.HWnd != _f.pbMain.Handle) return false;
                uint id = (uint)((long)m.WParam & 0xFFFF);
                if (!GetPointerType(id, out int type) || type != 2 /* PT_TOUCH */) return false;
                if (m.Msg == WM_POINTERUP) { _f.G1kKnobPressEnd(); _f.XpC172Pointer(null); return false; }   // (X-Plane: Form1.XpC172.cs)
                long lp = (long)m.LParam;
                var pt = _f.pbMain.PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                _f.XpC172Pointer(_f.ToVirtualCoords(pt));   // (X-Plane: tecla del G1000 mantinguda amb el dit, Form1.XpC172.cs)
                _f.G1kKnobPressEnd();
                _f.G1kKnobPressStart(_f.ToVirtualCoords(pt));
                return false;   // no es consumeix: la resta de l'app continua igual
            }
        }

        private void EnsureG1kTouchFilter()
        {
            if (_g1kTouchFilterOn) return;
            _g1kTouchFilterOn = true;
            // HDG SYNC: el bug al rumb actual (com el RotAIR)
            foreach (var k in _g1kKnobs.Where(o => o.Push == SIMCONNECT_EVENTS.HDG_SYNC || o.Push == SIMCONNECT_EVENTS.G3K_HDG_SYNC))
                k.PushParam = () => (uint)((((int)Math.Round(_headingIndicator)) % 360 + 360) % 360);
            System.Windows.Forms.Application.AddMessageFilter(new G1kTouchFilter(this));
            StartG1kEncoders();
        }

        /// <summary>Clic / dit al panell (coordenades de l'app). true si l'ha agafat un rotatiu.</summary>
        private bool G1kKnobMouseDown(Point p)
        {
            if (!G1kKnobsActive && !TbmKnobsActive) return false;
            if (calibrationMode)
            {
                foreach (var k in _g1kKnobs)
                {
                    if (!KnobOn(k)) continue;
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
                }
                return false;
            }
            bool onKnob = _g1kKnobs.Any(k => KnobOn(k) && k.HitZone(p) >= 0 && !IsHiddenByActiveCover(k.Bounds));
            if (!onKnob) return false;
            if (IsTouchPromotedMouse()) return true;   // (dit: ja s'ha fet amb el WM_POINTER*)
            return G1kKnobPressStart(p);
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
            if (_g1kPress != null && !IsTouchPromotedMouse()) { G1kKnobPressEnd(); return true; }   // (ratolí; el dit acaba al WM_POINTERUP)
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
            if (!G1kKnobsActive && !TbmKnobsActive) return;
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var now = DateTime.UtcNow;
            foreach (var k in _g1kKnobs)
            {
                if (!KnobOn(k)) continue;
                // el pom pintat, a sota de les zones
                k.TbmEnc?.Draw(g);
                if (k.Encoder != null && !IsHiddenByActiveCover(k.Bounds)) k.Encoder.Draw(g, k.Encoder.Center.X, k.Encoder.Center.Y);
                if (k.JoyArt != null && k.JoyZone >= 0 && !IsHiddenByActiveCover(k.Bounds)) k.JoyArt.Draw(g, _bgImage as Bitmap, k.JoyZone);
                if (calibrationMode)
                {
                    using var fill = new SolidBrush(Color.FromArgb(120, 0, 120, 255));
                    using var pen = new Pen(_g1kKnobDrag == k || _g1kKnobResize == k ? Color.Yellow : Color.White, 2);
                    foreach (int z in k.Zones)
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
                    using var brR = new SolidBrush(Color.FromArgb(60, G1kRangeBlue));   // (RANGE del joystick, en blau)
                    using var penR = new Pen(G1kRangeBlue, 2);
                    foreach (int z in k.Zones) { using var path = k.ZonePath(z, 1); g.FillPath(z >= 5 ? brR : br, path); g.DrawPath(z >= 5 ? penR : pen, path); }
                }
                else if (panelAIR1000.A320OverheadControl.ShowKnobZones && now < k.ZonesUntil)   // (opció de l'AUX, com a l'A320)
                {
                    // les 5 zones del rotatiu mentre s'hi treballa: el mateix perímetre groc que el botó del dit
                    // (Color.Orange, 2 px), sense farciment, i − / +
                    const float Stroke = 2f, Inset = 3f;
                    using var pe = new Pen(Color.Orange, Stroke) { LineJoin = LineJoin.Round };
                    using var peR = new Pen(G1kRangeBlue, Stroke) { LineJoin = LineJoin.Round };   // (RANGE del joystick, en blau)
                    foreach (int z in k.Zones)
                    {
                        using var path = k.ZonePath(z, Inset);
                        g.DrawPath(z >= 5 ? peR : pe, path);
                        if (z < 4 || z >= 5) DrawG1kKnobSign(g, k, z, Stroke);
                    }
                }
            }
            g.SmoothingMode = oldMode;
        }

        /// <summary>(Pere 2026-12-17) blau de les zones del RANGE del joystick (com a la proposta de la URL).</summary>
        private static readonly Color G1kRangeBlue = Color.FromArgb(56, 184, 236);

        /// <summary>− o + petit a la cantonada de fora del quadrat (dalt: a dalt; baix: a baix).</summary>
        private static void DrawG1kKnobSign(Graphics g, G1kDualKnob k, int zone, float stroke)
        {
            if (k.Joystick && zone >= 5)
            {
                // (RANGE) − o + blau dins la cantonada, a un terç dels catets
                var t = k.JoyCorner(zone);
                var o = zone == 5 ? t[0] : t[1];
                float rx = o.X + ((zone == 5 ? t[1].X : t[0].X) - o.X) / 3f, ry = o.Y + (t[2].Y - o.Y) / 3f, rs = 12f;
                using var rp = new Pen(G1kRangeBlue, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(rp, rx - rs / 2, ry, rx + rs / 2, ry);
                if (zone == 6) g.DrawLine(rp, rx, ry - rs / 2, rx, ry + rs / 2);
                return;
            }
            if (k.Joystick)
            {
                // (joystick) fletxeta cap a fora, a prop de la base del con
                float a = 7f, tip = k.JoyHalf - 3f - stroke - 6f, back = tip - a * 1.4f;
                using var jp = new Pen(Color.Orange, 2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLines(jp, new[] { k.ConePoint(zone, back, -a), k.ConePoint(zone, tip, 0), k.ConePoint(zone, back, a) });
                return;
            }
            var q = k.Square(zone);
            float sz = Math.Max(8f, Math.Min(16f, q.Height * 0.22f));
            float m = 2f + stroke + 4f + sz / 2f;
            float cx = zone % 2 == 0 ? q.Left + m : q.Right - m;
            float cy = k.Single ? q.Top + q.Height / 2f : zone < 2 ? q.Top + m : q.Bottom - m;   // (simple: a mitja alçada)
            if (k.Single && k.Vertical) { cx = q.Left + q.Width / 2f; cy = zone == 1 ? q.Top + m : q.Bottom - m; }   // (TBM: a dalt / a baix)
            using var sp = new Pen(Color.Orange, Math.Max(2f, sz / 6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(sp, cx - sz / 2, cy, cx + sz / 2, cy);
            if (zone % 2 == 1) g.DrawLine(sp, cx, cy - sz / 2, cx, cy + sz / 2);
        }
    }
}
