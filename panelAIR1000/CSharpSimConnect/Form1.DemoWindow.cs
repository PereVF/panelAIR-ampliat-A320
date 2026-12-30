using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-23) Finestra DEMO: capçalera pròpia (títol, minimitzar, maximitzar i tancar) a la mida que toca a
    /// qualsevol DPI, vores per canviar-ne la mida i el fons ja escalat a la mida de la finestra (perquè vagi fluida).
    /// Per què una capçalera pròpia: la finestra DEMO té forats (Region) per deixar veure les pantalles del simulador, i
    /// Windows, a les finestres amb forats, no hi posa la capçalera moderna sinó l'antiga, que a 200 % sortia minúscula i
    /// amb els botons il·legibles.
    /// </summary>
    public partial class frmMain
    {
        private DemoTitleBar? _demoBar;

        /// <summary>Gruix de la vora per canviar la mida (a 96 ppp; s'escala amb el DPI de la pantalla).</summary>
        private const int DemoGrip96 = 6;
        private int DemoDpi => IsHandleCreated ? DeviceDpi : 96;
        private int DemoPx(int px96) => (int)Math.Round(px96 * DemoDpi / 96.0);

        /// <summary>Es crida des del constructor en mode DEMO, quan pbMain ja ocupa tota la finestra.</summary>
        private void InitDemoChrome()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.BackColor = Color.FromArgb(32, 35, 40);   // (la vora per canviar la mida)
            _demoBar = new DemoTitleBar(this) { Dock = DockStyle.Top, Text = "panelAIR App — DEMO" };
            this.Controls.Add(_demoBar);
            _demoBar.SendToBack();   // (s'acomoda abans que pbMain, que omple la resta)
            ApplyDemoChromeMetrics();
            this.DpiChanged += (s, e) => BeginInvoke(new Action(ApplyDemoChromeMetrics));
            this.HandleCreated += (s, e) => ApplyDemoChromeMetrics();
            this.Resize += (s, e) => ApplyDemoChromeMetrics();
            // tot el panell es torna a pintar en canviar de mida (si no, Windows només en marca una franja)
            pbMain.SizeChanged += (s, e) => pbMain.Invalidate();
        }

        private FormWindowState _demoLastState = (FormWindowState)(-1);
        private int _demoLastDpi;
        private void ApplyDemoChromeMetrics()
        {
            if (_demoBar == null) return;
            if (_demoLastState == WindowState && _demoLastDpi == DemoDpi) return;
            _demoLastState = WindowState; _demoLastDpi = DemoDpi;
            SuspendLayout();
            _demoBar.Height = DemoPx(34);
            int grip = WindowState == FormWindowState.Maximized ? 0 : DemoPx(DemoGrip96);
            this.Padding = new Padding(grip);
            this.MinimumSize = new Size(DemoPx(640), DemoPx(400));
            ResumeLayout(true);
            _demoBar.Invalidate();
        }

        /// <summary>Maximitzar / restaurar (botó de la capçalera i doble clic).</summary>
        internal void DemoToggleMaximize()
            => WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;

        // (ReleaseCapture ja és a Form1.cs)
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] private static extern int DemoGetWindowLong(IntPtr h, int i);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags; }
        [StructLayout(LayoutKind.Sequential)] private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy, flags; }

        /// <summary>Arrossegar la finestra des de la capçalera (com la de Windows: s'enganxa als costats, es desmaximitza…).</summary>
        internal void DemoStartDrag()
        {
            ReleaseCapture();
            SendMessage(Handle, 0xA1 /*WM_NCLBUTTONDOWN*/, (IntPtr)2 /*HTCAPTION*/, IntPtr.Zero);
        }

        /// <summary>Missatges de la finestra DEMO: vores per canviar la mida i maximitzar sense tapar la barra de tasques.</summary>
        private bool DemoWndProc(ref Message m)
        {
            if (!IsDemoMode || _demoBar == null) return false;
            const int WM_NCHITTEST = 0x84, WM_WINDOWPOSCHANGING = 0x46;
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                // (les vores són la part de la finestra que pbMain no tapa: el Padding)
                long lp = m.LParam.ToInt64();
                var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int g = Math.Max(4, DemoPx(DemoGrip96 + 2));
                bool l = p.X < g, r = p.X >= ClientSize.Width - g, t = p.Y < g, b = p.Y >= ClientSize.Height - g;
                int hit = t && l ? 13 : t && r ? 14 : b && l ? 16 : b && r ? 17 : l ? 10 : r ? 11 : t ? 12 : b ? 15 : 0;
                if (hit != 0) { m.Result = (IntPtr)hit; return true; }
                return false;
            }
            if (m.Msg == 0x231 /*WM_ENTERSIZEMOVE*/) _demoSizing = true;
            if (m.Msg == 0x232 /*WM_EXITSIZEMOVE*/ && _demoSizing)
            {
                // en deixar anar: el fons es torna a fer amb la qualitat bona
                _demoSizing = false;
                if (_demoScaledBgFast) { _demoScaledBgSize = Size.Empty; pbMain.Invalidate(); }
            }
            if (m.Msg == WM_WINDOWPOSCHANGING)
            {
                // maximitzada = l'àrea de treball de la pantalla on és (sense tapar la barra de tasques). Es fa aquí i no
                // amb WM_GETMINMAXINFO perquè aquest, amb pantalles de mides diferents, compta des de la principal i la
                // finestra sortia més gran que la pantalla.
                if ((DemoGetWindowLong(Handle, -16) & 0x01000000 /*WS_MAXIMIZE*/) != 0)
                {
                    var wp = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
                    if ((wp.flags & 0x0001 /*SWP_NOSIZE*/) == 0)
                    {
                        var r = new RECT { Left = wp.x, Top = wp.y, Right = wp.x + wp.cx, Bottom = wp.y + wp.cy };
                        var mon = MonitorFromRect(ref r, 2 /*MONITOR_DEFAULTTONEAREST*/);
                        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                        if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi))
                        {
                            wp.x = mi.rcWork.Left; wp.y = mi.rcWork.Top;
                            wp.cx = mi.rcWork.Right - mi.rcWork.Left; wp.cy = mi.rcWork.Bottom - mi.rcWork.Top;
                            wp.flags &= ~0x0002;   // (SWP_NOMOVE fora: també cal moure-la)
                            Marshal.StructureToPtr(wp, m.LParam, false);
                        }
                    }
                }
                return false;   // (WinForms també l'ha de rebre)
            }
            return false;
        }

        // ── Fons del DEMO ja escalat a la mida de la finestra (amb la marca d'aigua): es fa només quan canvia la mida, el
        //    mode o l'esglaó de la marca d'aigua; cada repintat només en copia el tros que cal (abans s'escalava la imatge 4K
        //    sencera 20 cops per segon: un 70 % d'un nucli sense fer res) ──
        private Bitmap? _demoScaledBg;
        private Image? _demoScaledBgSource;
        private int _demoScaledBgAlpha = -1;
        private Size _demoScaledBgSize;
        private bool _demoSizing, _demoScaledBgFast;   // (mentre es canvia la mida: fons fet de pressa, sense suavitzar)

        /// <summary>Segon en què comença a sortir la marca d'aigua "DEMO" (Pere 2026-12-24: al minut 1; abans, als 30 s).</summary>
        internal const double WatermarkStart = 60.0;

        /// <summary>Opacitat de la marca d'aigua "DEMO": invisible el primer minut i opaca al minut 10. Els 10 minuts encara
        /// no han començat mentre surt l'avís d'entrada: res.</summary>
        private int DemoWatermarkAlpha()
        {
            if (_demoStartTime == default) return 0;
            return WatermarkAlpha((DateTime.Now - _demoStartTime).TotalSeconds, 600.0);
        }

        /// <summary>
        /// Opacitat (0 … 255) de la marca d'aigua als <paramref name="s"/> segons d'un total de <paramref name="total"/>: res
        /// fins a WatermarkStart i opaca al final. Puja suau (Pere 2026-12-24): corba quadràtica, molt fluixa al
        /// començament i igual d'intensa al final; 32 esglaons (cada esglaó redibuixa la capa).
        /// </summary>
        internal static int WatermarkAlpha(double s, double total)
        {
            double w0 = Math.Min(WatermarkStart, total / 2);
            double p = s < w0 ? 0.0 : Math.Clamp((s - w0) / (total - w0), 0.0, 1.0);
            return (int)Math.Round(p * p * 32) * 255 / 32;
        }

        private void DrawDemoBackground(Graphics g, Rectangle clip, Image bg)
        {
            var size = pbMain.ClientSize;
            if (size.Width <= 0 || size.Height <= 0) return;
            // (Pere 2026-12-24) la marca d'aigua ja no es pinta al fons: va a la capa transparent de sobre de tot, com a
            //  l'A320 (Form1.Trial.cs), perquè també tapi les pantalles del simulador, els interruptors i les rodes de trim
            const int alpha = 0;
            if (_demoScaledBg == null || _demoScaledBgSource != bg || _demoScaledBgAlpha != alpha || _demoScaledBgSize != size)
            {
                _demoScaledBg?.Dispose();
                var (k, ox, oy) = GetDemoTransform();
                var bmp = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var bg2 = Graphics.FromImage(bmp))
                {
                    bg2.Clear(Color.Black);
                    bg2.InterpolationMode = _demoSizing ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBilinear;
                    _demoScaledBgFast = _demoSizing;
                    bg2.PixelOffsetMode = PixelOffsetMode.Half;
                    bg2.DrawImage(bg, new RectangleF(ox, oy, 3840f * k, 2160f * k));
                    if (alpha > 0)
                    {
                        bg2.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                        bg2.SetClip(new RectangleF(ox, oy, 3840f * k, 2160f * k));
                        bg2.TranslateTransform(ox, oy);
                        bg2.ScaleTransform(k, k);
                        bg2.RotateTransform(-30f);
                        using var font = new Font("Segoe UI", 90f, FontStyle.Bold);
                        using var brush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
                        for (int y = -2000; y < 4500; y += 340)
                            for (int x = -2500; x < 6500; x += 620)
                                bg2.DrawString("DEMO", font, brush, x, y);
                    }
                }
                _demoScaledBg = bmp; _demoScaledBgSource = bg; _demoScaledBgAlpha = alpha; _demoScaledBgSize = size;
            }
            var r = Rectangle.Intersect(clip, new Rectangle(Point.Empty, size));
            if (r.Width > 0 && r.Height > 0)
            {
                var old = g.CompositingMode;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(_demoScaledBg, r, r, GraphicsUnit.Pixel);
                g.CompositingMode = old;
            }
        }
    }

    /// <summary>
    /// Paràgraf amb trossos en negreta / cursiva que fa salts de línia sol a l'amplada que té (els quadres de text del
    /// DEMO). Abans cada tros era una etiqueta a part en una fila sense salts: la línia llarga feia la finestra
    /// amplíssima i hi havia espais estranys al voltant de les negretes.
    /// </summary>
    internal sealed class DemoText : Control
    {
        private readonly (string text, FontStyle style)[] _segs;
        private const TextFormatFlags F = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        public DemoText(params (string text, FontStyle style)[] segs)
        {
            _segs = segs;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.Black;
            Font = new Font("Segoe UI", 11f);
        }

        private Font StyleFont(FontStyle s) => s == FontStyle.Regular ? Font : new Font(Font, s);

        /// <summary>Paraules col·locades (x, y, text, estil); retorna l'alçada total.</summary>
        private int Layout(int width, Action<int, int, string, FontStyle>? draw)
        {
            int lineH = TextRenderer.MeasureText("Ag", Font, Size.Empty, F).Height;
            int x = 0, y = 0;
            foreach (var (text, style) in _segs)
            {
                var f = StyleFont(style);
                int space = TextRenderer.MeasureText("a a", f, Size.Empty, F).Width - TextRenderer.MeasureText("aa", f, Size.Empty, F).Width;
                // paraules amb l'espai que les segueix (així "panelAIR" + "." no queden separats)
                var parts = System.Text.RegularExpressions.Regex.Matches(text, @"\S+|\s+");
                foreach (System.Text.RegularExpressions.Match m in parts)
                {
                    string w = m.Value;
                    if (string.IsNullOrWhiteSpace(w)) { if (x > 0) x += space * w.Length; continue; }
                    int ww = TextRenderer.MeasureText(w, f, Size.Empty, F).Width;
                    if (x > 0 && x + ww > width) { x = 0; y += lineH; }
                    draw?.Invoke(x, y, w, style);
                    x += ww;
                }
                if (!ReferenceEquals(f, Font)) f.Dispose();
            }
            return y + lineH;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            int h = Layout(Width, null);
            if (h != Height) Height = h;
        }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); OnSizeChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Layout(Width, (x, y, w, s) =>
            {
                using var f = new Font(Font, s);
                TextRenderer.DrawText(e.Graphics, w, f, new Point(x, y), ForeColor, F);
            });
        }
    }

    /// <summary>
    /// (Pere 2026-12-30) Dibuix de les connexions de la pantalla panelAIR (copiat del manual, sense la nota del DisplayPort):
    /// a l'esquerra el lateral de la pantalla amb els 3 connectors, a la dreta què va a cada lloc. Mida de disseny 600 × 250
    /// (a 96 ppp); es dibuixa a l'escala de la pantalla on és.
    /// </summary>
    internal sealed class ConnectionsDiagram : Control
    {
        public ConnectionsDiagram()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Size = new Size(600, 250);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            int S(float v) => (int)Math.Round(v * s);
            RectangleF R(float x, float y, float w, float h) => new RectangleF(x * s, y * s, w * s, h * s);
            var ink = Color.Black;
            using var pen = new Pen(ink, Math.Max(1f, 1.5f * s));
            using var thin = new Pen(ink, Math.Max(1f, 1f * s));
            using var title = new Font("Segoe UI", 10f, FontStyle.Bold);
            using var label = new Font("Segoe UI", 13f);
            using var head = new Font("Segoe UI", 11f, FontStyle.Bold);
            using var body = new Font("Segoe UI", 11f);
            const TextFormatFlags One = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            const TextFormatFlags Wrap = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;

            TextRenderer.DrawText(g, "DISPLAY CONNECTORS", title, new Point(0, 0), ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            // lateral de la pantalla i caixa dels connectors
            using (var side = new SolidBrush(Color.FromArgb(242, 244, 246))) g.FillRectangle(side, R(10, 30, 18, 220));
            g.DrawRectangle(pen, S(10), S(30), S(18), S(220));
            g.FillRectangle(Brushes.White, R(28, 60, 34, 180));
            g.DrawRectangle(pen, S(28), S(60), S(34), S(180));
            g.DrawEllipse(thin, R(40, 72, 9, 9));   // (cargol)

            // connectors, de dalt a baix: 3 vídeo, 2 tàctil, 1 alimentació
            var ports = new (float y, float h, string text)[] { (118, 32, "3. Mini-HDMI video"), (166, 26, "2. USB-C touch"), (210, 26, "1. USB-C power") };
            foreach (var (y, h, text) in ports)
            {
                var r = R(38, y - h / 2, 14, h);
                using (var path = new GraphicsPath())
                {
                    float rad = 6 * s;
                    path.AddArc(r.X, r.Y, rad, rad, 180, 90); path.AddArc(r.Right - rad, r.Y, rad, rad, 270, 90);
                    path.AddArc(r.Right - rad, r.Bottom - rad, rad, rad, 0, 90); path.AddArc(r.X, r.Bottom - rad, rad, rad, 90, 90);
                    path.CloseFigure();
                    g.DrawPath(pen, path);
                }
                g.DrawLine(thin, S(52), S(y), S(84), S(y));
                TextRenderer.DrawText(g, text, label, new Rectangle(S(90), S(y - 15), S(230), S(30)), ink, One);
            }

            // què va a cada lloc
            var items = new (string head, string text)[]
            {
                ("1. POWER", "Lower USB-C to power supply."),
                ("2. TOUCH", "Center USB-C to a USB port of your computer."),
                ("3. VIDEO", "Mini-HDMI to the video output of your computer."),
            };
            int x = S(340), w = Width - x, yy = S(28);
            foreach (var (h, t) in items)
            {
                TextRenderer.DrawText(g, h, head, new Point(x, yy), ink, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                yy += TextRenderer.MeasureText(g, h, head, Size.Empty, TextFormatFlags.NoPadding).Height;
                var sz = TextRenderer.MeasureText(g, t, body, new Size(w, 0), Wrap);
                TextRenderer.DrawText(g, t, body, new Rectangle(x, yy, w, sz.Height), ink, Wrap);
                yy += sz.Height + S(14);
            }
        }
    }

    /// <summary>
    /// (Pere 2026-12-24) L'A320 dins la finestra DEMO: el panell al mateix rectangle 16:9 que el del G1000 (centrat, a
    /// l'escala de la finestra) i les pantalles del simulador que segueixen la finestra (moure, canviar la mida, minimitzar).
    /// </summary>
    public partial class frmMain
    {
        /// <summary>DEMO minimitzada: les pantalles de l'A320 no es col·loquen (anirien a parar fora de la pantalla).</summary>
        private bool A320DemoHidden => IsDemoMode && WindowState == FormWindowState.Minimized;

        /// <summary>DEMO: lloc del panell a la pantalla, afegit a la clau de les pantalles assentades (si la finestra es
        /// mou o canvia de mida, es tornen a col·locar). Fora del DEMO, buit (res no canvia).</summary>
        private string A320DemoKey => IsDemoMode && _a320Overhead != null
            ? "|" + _a320Overhead.RectangleToScreen(_a320Overhead.ClientRectangle) : "";

        /// <summary>DEMO: el panell A320 al rectangle del panell dins la finestra (GetDemoTransform), com el fons del G1000.</summary>
        private void DemoPlaceA320()
        {
            if (!IsDemoMode || _a320Overhead == null || A320DemoHidden || pbMain.Width <= 0 || pbMain.Height <= 0) return;
            var (k, ox, oy) = GetDemoTransform();
            var r = new Rectangle(pbMain.Left + (int)Math.Round(ox), pbMain.Top + (int)Math.Round(oy),
                                  Math.Max(1, (int)Math.Round(3840 * k)), Math.Max(1, (int)Math.Round(2160 * k)));
            if (_a320Overhead.Bounds != r) _a320Overhead.Bounds = r;
        }

        private System.Windows.Forms.Timer? _a320FollowTimer;

        /// <summary>DEMO: la finestra s'ha mogut o ha canviat de mida; les pantalles de l'A320 la segueixen (com a molt 20
        /// cops per segon). Minimitzada: es treuen de la vista fins que torni.</summary>
        private void DemoFollowA320()
        {
            if (IsDemoMode && !_a320Active) { UpdateTrialOverlays(); return; }   // (G1000 / TBM: la marca d'aigua segueix la finestra)
            if (!IsDemoMode || !_a320Active || _a320Overhead == null) return;
            if (A320DemoHidden) { ParkA320Screens(); UpdateTrialOverlays(); return; }
            DemoPlaceA320();
            UpdateTrialOverlays();   // (la marca d'aigua "DEMO" sobre el panell A320, Form1.Trial.cs)
            if (_a320FollowTimer == null)
            {
                _a320FollowTimer = new System.Windows.Forms.Timer { Interval = 50 };
                _a320FollowTimer.Tick += (s, e) =>
                {
                    _a320FollowTimer!.Stop();
                    if (_a320Active && !A320DemoHidden) try { PlaceXPlanePfd(); } catch { }   // (també MSFS: FlyByWire, Fenix i v2)
                };
            }
            if (!_a320FollowTimer.Enabled) _a320FollowTimer.Start();
        }

        /// <summary>DEMO minimitzada: les pantalles de l'A320 col·locades no es queden soles a l'escriptori (mai es tanquen:
        /// a X-Plane, tancar-les el tancaria sencer); en restaurar es tornen a col·locar.</summary>
        private void ParkA320Screens()
        {
            void park(IntPtr h) { if (h != IntPtr.Zero) try { XPlaneWindows.Park(h); } catch { } }
            try
            {
                if (_xp != null && _xp.A320Loaded)
                {
                    foreach (var (_, t, _) in _xp.IsFf ? FfScreens : XpScreens) if (t != null) park(XPlaneWindows.Find(t));
                    park(XPlaneWindows.Find(_xp.IsFf ? FfIsisTitle : XpIsisTitle));
                }
                else if (simconnect != null)
                {
                    if (IsA320Fenix() || IsA320Ini()) { foreach (var h in _fxSlots.Keys) park(h); foreach (var h in _iniMcduWin) park(h); }
                    else foreach (var h in XPlaneWindows.FindEach(MsfsScreens.Select(s => s.title).Concat(FbwIsisTitles), MsfsProcesses).Values) park(h);
                }
            }
            catch { }
            _xpSettle.Title = null; _fbwSettle.Title = null; _fxSettled = false;
        }
    }

    public partial class frmMain
    {
        /// <summary>
        /// Quadre de text del DEMO (benvinguda, final): títol a la capçalera de Windows, paràgrafs que fan salts de línia
        /// a una amplada fixa i botó OK taronja. Tot fet abans de crear la finestra, perquè Windows ho escali tot igual
        /// a qualsevol DPI.
        /// </summary>
        internal static Form BuildDemoDialog(string caption, params (DemoText text, int gapAfter)[] paras)
        {
            var form = new Form
            {
                AutoScaleDimensions = new SizeF(96f, 96f),
                AutoScaleMode = AutoScaleMode.Dpi,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Text = caption,
                BackColor = Color.White,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(28, 24, 28, 24),
            };
            var flow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
            };
            foreach (var (t, gap) in paras)
            {
                t.Width = 600;
                t.Margin = new Padding(0, 0, 0, gap);
                flow.Controls.Add(t);
            }
            var ok = new Button
            {
                Text = "OK",
                Size = new Size(150, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Margin = new Padding(0, 0, 14, 0),
            };
            ok.FlatAppearance.BorderSize = 0;
            // (Pere 2026-12-29) fila de botons: qui crida pot afegir-n'hi un altre al costat de l'OK (nom "demoButtons")
            var buttons = new FlowLayoutPanel { Name = "demoButtons", FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 6, 0, 0) };
            buttons.Controls.Add(ok);
            flow.Controls.Add(buttons);
            form.Controls.Add(flow);
            form.AcceptButton = ok;
            return form;
        }

        /// <summary>
        /// DEMO: el mateix avís de tancar els pop-outs del G3000 en tornar a G1000 (amb el compte enrere de 10 s, que porta
        /// SetG3000Active), però a la mida que toca a qualsevol DPI i al mig de la finestra DEMO. L'original està fet per a la
        /// pantalla 4K (1440 px d'ample) i dins la finestra el botó Close quedava fora.
        /// </summary>
        private void ShowPopoutReminderDemo()
        {
            var form = new Form
            {
                AutoScaleDimensions = new SizeF(96f, 96f),
                AutoScaleMode = AutoScaleMode.Dpi,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Text = "panelAIR App",
                BackColor = Color.White,
                StartPosition = FormStartPosition.Manual,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(24, 20, 24, 20),
            };
            var flow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
            };
            var msgLbl = new Label
            {
                Text = "If you no longer need G3000 mode, close the MSFS G3000 pop-out windows to restore full G1000 panel functionality.  [10]",
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Font = new Font("Segoe UI", 11f),
                ForeColor = Color.FromArgb(22, 32, 42),
                Margin = new Padding(0, 0, 0, 16),
            };
            var closeButton = new Button
            {
                Text = "Close",
                Size = new Size(130, 40),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                Margin = Padding.Empty,
            };
            closeButton.FlatAppearance.BorderSize = 0;
            closeButton.Click += (s, e) => form.Close();
            flow.Controls.Add(msgLbl);
            flow.Controls.Add(closeButton);
            form.Controls.Add(flow);
            form.Shown += (s, e) => CenterOnWindow(form, RectangleToScreen(ClientRectangle));
            form.DpiChanged += (s, e) => form.BeginInvoke(new Action(() => CenterOnWindow(form, RectangleToScreen(ClientRectangle))));
            _popoutReminderMsgLbl = msgLbl;
            _popoutReminderForm = form;
            form.Show(this);
        }

        /// <summary>(Pere 2026-12-30) En obrir l'app: si hi ha la pantalla panelAIR (vídeo) però no el seu tàctil (cable USB), ho diu.
        /// Sense la pantalla (DEMO sense pantalla) no diu res.</summary>
        internal void WarnTouchUsbMissing()
        {
            bool screen = !IsDemoMode || DemoNoLicence;
            if (!screen || SimConnect3.TouchUsb.Connected()) return;
            const FontStyle R = FontStyle.Regular, B = FontStyle.Bold;
            using var f = BuildDemoDialog("panelAIR App",
                (new DemoText(("The touch part of your ", R), ("panelAIR screen", B), (" was not detected.", R)), 12),
                (new DemoText(("Check that the screen's USB cable is connected to this PC.", R)), 18));
            // (Pere 2026-12-30) el dibuix de les connexions, abans del botó OK
            if (f.Controls.Find("demoButtons", true).FirstOrDefault() is Control btns && btns.Parent is Control flow)
            {
                flow.Controls.Add(new ConnectionsDiagram { Margin = new Padding(0, 0, 0, 22) });
                flow.Controls.SetChildIndex(flow.Controls[flow.Controls.Count - 1], flow.Controls.GetChildIndex(btns));
            }
            f.StartPosition = FormStartPosition.Manual;
            f.TopMost = true;
            // (Pere 2026-12-30) a la pantalla panelAIR (la 4K), si hi és; si no, a la principal
            void center() => CenterOnWindow(f, (SimConnect3.DisplaySetup.Panel4K() ?? Screen.PrimaryScreen!).WorkingArea);
            f.Shown += (s, e) => center();
            f.DpiChanged += (s, e) => f.BeginInvoke(new Action(center));   // (en passar a la 4K canvia de mida)
            // (Pere 2026-12-30) l'SFSmonitor s'obre alhora i no l'ha de tapar mai, ni un moment: mentre l'avís és obert, es
            // torna a posar a sobre de tot cada 300 ms (sense prendre el focus)
            var keepTop = new System.Windows.Forms.Timer { Interval = 300 };
            keepTop.Tick += (s, e) => { if (f.IsHandleCreated && f.Visible) TopWin.Raise(f.Handle); };
            f.Shown += (s, e) => keepTop.Start();
            f.FormClosed += (s, e) => { keepTop.Stop(); keepTop.Dispose(); };
            f.ShowDialog(this);
        }

        static class TopWin
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
            // HWND_TOPMOST; SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
            internal static void Raise(IntPtr h) => SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        /// <summary>Posa una finestra al mig d'una altra (o de la pantalla on és), sense sortir de la pantalla.</summary>
        internal static void CenterOnWindow(Form f, Rectangle over)
        {
            var wa = Screen.FromRectangle(over).WorkingArea;
            int x = over.X + (over.Width - f.Width) / 2, y = over.Y + (over.Height - f.Height) / 2;
            f.Location = new Point(Math.Max(wa.X, Math.Min(x, wa.Right - f.Width)), Math.Max(wa.Y, Math.Min(y, wa.Bottom - f.Height)));
        }
    }

    /// <summary>Capçalera de la finestra DEMO: títol i botons minimitzar, maximitzar / restaurar i tancar (estil Windows 11).</summary>
    internal sealed class DemoTitleBar : Control
    {
        private readonly frmMain _form;
        private int _hover = -1, _down = -1;   // 0 minimitzar, 1 maximitzar, 2 tancar
        private string? _countdown;
        /// <summary>Temps que queda del DEMO ("Closing in 9:41"), a la dreta de la capçalera.</summary>
        public string? Countdown { get => _countdown; set { if (_countdown != value) { _countdown = value; Invalidate(); } } }
        public DemoTitleBar(frmMain form)
        {
            _form = form;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(32, 35, 40);
            ForeColor = Color.White;
        }

        private int Dpi => IsHandleCreated ? DeviceDpi : 96;
        private float K => Dpi / 96f;
        private int BtnW => (int)Math.Round(46 * K);
        private Rectangle Btn(int i) => new(Width - BtnW * (3 - i), 0, BtnW, Height);
        private int HitBtn(Point p) { for (int i = 0; i < 3; i++) if (Btn(i).Contains(p)) return i; return -1; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            float k = K;
            // títol
            using (var f = new Font("Segoe UI", 9.5f * k, FontStyle.Regular, GraphicsUnit.Point))
            {
                int right = Width - BtnW * 3 - (int)(14 * k);
                if (!string.IsNullOrEmpty(_countdown))
                {
                    // compte enrere del DEMO, a la dreta, abans dels botons
                    using var fb = new Font(f, FontStyle.Bold);
                    int cw = TextRenderer.MeasureText(_countdown, fb).Width;
                    TextRenderer.DrawText(g, _countdown, fb, new Rectangle(right - cw, 0, cw, Height), Color.FromArgb(245, 130, 80), TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
                    right -= cw + (int)(16 * k);
                }
                var tr = new Rectangle((int)(12 * k), 0, Math.Max(0, right - (int)(12 * k)), Height);
                TextRenderer.DrawText(g, Text, f, tr, Color.FromArgb(230, 232, 235), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < 3; i++)
            {
                var r = Btn(i);
                if (_hover == i || _down == i)
                {
                    var c = i == 2 ? (_down == i ? Color.FromArgb(148, 30, 22) : Color.FromArgb(196, 43, 28))
                                   : (_down == i ? Color.FromArgb(70, 75, 82) : Color.FromArgb(55, 60, 67));
                    using var b = new SolidBrush(c);
                    g.FillRectangle(b, r);
                }
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, s = 5f * k;
                using var pen = new Pen(Color.White, Math.Max(1f, 1f * k));
                if (i == 0) g.DrawLine(pen, cx - s, cy, cx + s, cy);
                else if (i == 1)
                {
                    if (_form.WindowState == FormWindowState.Maximized)
                    {
                        // restaurar: dos quadrats
                        g.DrawRectangle(pen, cx - s, cy - s + 2 * k, 2 * s - 2 * k, 2 * s - 2 * k);
                        g.DrawLines(pen, new[] { new PointF(cx - s + 2 * k, cy - s), new PointF(cx + s, cy - s), new PointF(cx + s, cy + s - 2 * k) });
                    }
                    else g.DrawRectangle(pen, cx - s, cy - s, 2 * s, 2 * s);
                }
                else { g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s); g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s); }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitBtn(e.Location);
            if (h != _hover) { _hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { if (_hover != -1 || _down != -1) { _hover = -1; _down = -1; Invalidate(); } base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int h = HitBtn(e.Location);
            if (h >= 0) { _down = h; Invalidate(); return; }
            if (e.Clicks >= 2) { _form.DemoToggleMaximize(); return; }
            _form.DemoStartDrag();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            int was = _down;
            _down = -1;
            Invalidate();
            if (e.Button != MouseButtons.Left || was < 0 || HitBtn(e.Location) != was) return;
            if (was == 0) _form.WindowState = FormWindowState.Minimized;
            else if (was == 1) _form.DemoToggleMaximize();
            else _form.Close();
        }
    }
}
