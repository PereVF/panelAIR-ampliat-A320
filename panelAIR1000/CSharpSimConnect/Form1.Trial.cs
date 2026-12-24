using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using panelAIR1000;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-24) Prova de 10 minuts del mode sense llicència. Amb una sola de les dues llicències (G1000 o A320), el
    /// mode de l'altra funciona sencer durant 10 minuts cada cop que s'obre l'app: marca d'aigua "DEMO" (cada cop més
    /// visible, com a la finestra DEMO) i el compte enrere al costat del ⚙. Quan s'acaba, el mode queda tapat amb l'avís de
    /// la llicència (Form1.Licence.cs). El mode amb llicència no té cap límit.
    /// La marca d'aigua i el compte enrere són finestres transparents per sobre del panell que deixen passar els tocs i els
    /// clics; la mateixa marca d'aigua surt sobre el panell A320 dins la finestra DEMO.
    /// </summary>
    public partial class frmMain
    {
#if PANELAIR_LICTEST
        // (versió de proves: PANELAIR_TRIAL_SECONDS escurça la prova, per veure com s'acaba sense esperar 10 minuts)
        private static readonly double TrialSeconds = double.TryParse(Environment.GetEnvironmentVariable("PANELAIR_TRIAL_SECONDS"), out var ts) && ts > 0 ? ts : 600;
#else
        private const double TrialSeconds = 600;
#endif
        private DateTime? _gaTrialStart, _a320TrialStart;
        private System.Windows.Forms.Timer? _trialTick;
        private LayeredOverlay? _trialMark, _trialClock;
        private int _trialMarkAlpha = -1;
        private Rectangle _trialMarkRect;
        private string _trialClockText = "";
        private Rectangle _trialClockRect;

        /// <summary>El mode actual té la seva llicència.</summary>
        private bool ModeLicensed => _a320Active ? Licence.A320 : Licence.Ga;
        /// <summary>El mode actual va amb la prova (app completa, sense la llicència d'aquest mode).</summary>
        private bool TrialApplies => !IsDemoMode && !calibrationMode && !ModeLicensed;
        private static double LeftOf(DateTime? start) => start is DateTime t ? TrialSeconds - (DateTime.Now - t).TotalSeconds : TrialSeconds;
        /// <summary>Segons que queden de la prova del mode actual (encara no començada: els 10 minuts sencers).</summary>
        private double TrialLeft => LeftOf(_a320Active ? _a320TrialStart : _gaTrialStart);
        private bool TrialRunning => TrialApplies && TrialLeft > 0;
        /// <summary>La prova del mode actual ja s'ha acabat (per al text de l'avís).</summary>
        private bool TrialEnded => TrialApplies && TrialLeft <= 0;

        /// <summary>Es crida a cada canvi de mode o de llicència (UpdateLicenceLock): comença la prova del mode si cal i
        /// posa o treu la marca d'aigua i el compte enrere.</summary>
        private void UpdateTrial()
        {
            if (TrialApplies)
            {
                if (_a320Active) _a320TrialStart ??= DateTime.Now; else _gaTrialStart ??= DateTime.Now;
            }
            // (els mòduls, l'overhead i el pedestal de l'A320 s'obren mentre li queda prova)
            Licence.A320Trial = !Licence.A320 && LeftOf(_a320TrialStart) > 0;
            bool tick = TrialRunning || IsDemoMode;
            if (tick)
            {
                if (_trialTick == null)
                {
                    _trialTick = new System.Windows.Forms.Timer { Interval = 1000 };
                    _trialTick.Tick += (s, e) => TrialTick();
                }
                _trialTick.Start();
            }
            else _trialTick?.Stop();
            UpdateTrialOverlays();
        }

        private void TrialTick()
        {
            if (TrialApplies && TrialLeft <= 0)
            {
                // s'ha acabat: el mode queda tapat amb l'avís de la llicència
                UpdateLicenceLock();
                return;
            }
            if (!TrialRunning && !IsDemoMode) { _trialTick?.Stop(); UpdateTrialOverlays(); return; }
            UpdateTrialOverlays();
        }

        /// <summary>Rectangle del panell a la pantalla (el que es veu ara: A320 o G1000 / TBM).</summary>
        private Rectangle? TrialPanelScreenRect()
        {
            if (_a320Active)
                return _a320Overhead != null && _a320Overhead.Visible && _a320Overhead.Width > 0
                    ? _a320Overhead.RectangleToScreen(_a320Overhead.ClientRectangle) : null;
            if (!pbMain.Visible || pbMain.Width <= 0) return null;
            if (!IsDemoMode) return pbMain.RectangleToScreen(pbMain.ClientRectangle);
            var (k, ox, oy) = GetDemoTransform();
            return pbMain.RectangleToScreen(new Rectangle((int)ox, (int)oy, (int)(3840 * k), (int)(2160 * k)));
        }

        /// <summary>Lloc del ⚙ a la pantalla (el de l'app al G1000 / TBM; el que dibuixa el panell a l'A320).</summary>
        private Rectangle? TrialGearScreenRect()
        {
            if (_a320Active)
            {
                if (_a320Overhead == null) return null;
                var a = _a320Overhead.AreasButtonBounds;   // (el ⚙ és 10 px per sota del botó del dit)
                return _a320Overhead.RectangleToScreen(new Rectangle(a.X, a.Bottom + 10, a.Width, a.Height));
            }
            return _gearBtn != null && _gearBtn.Visible ? _gearBtn.RectangleToScreen(_gearBtn.ClientRectangle) : null;
        }

        private void UpdateTrialOverlays()
        {
            bool hidden = this.WindowState == FormWindowState.Minimized || !this.Visible || (_licLock != null && _licLock.Visible);
            // marca d'aigua: prova en curs, o la finestra DEMO (A320 i, des del 2026-12-24, també G1000 / TBM: per sobre de
            // tot, també de les pantalles del simulador). Surt al minut 1 (WatermarkStart)
            int alpha = 0;
            if (!hidden && TrialRunning)
            {
                double s = TrialSeconds - TrialLeft, w0 = Math.Min(WatermarkStart, TrialSeconds / 2);
                double p = s < w0 ? 0.0 : Math.Clamp((s - w0) / (TrialSeconds - w0), 0.0, 1.0);
                alpha = (int)Math.Round(p * 16) * 255 / 16;
            }
            else if (!hidden && IsDemoMode) alpha = DemoWatermarkAlpha();
            var panel = TrialPanelScreenRect();
            if (alpha > 0 && panel is Rectangle pr && pr.Width > 0 && pr.Height > 0)
            {
                _trialMark ??= new LayeredOverlay();
                if (alpha != _trialMarkAlpha || pr.Size != _trialMarkRect.Size)
                {
                    using var bmp = DrawWatermark(pr.Size, alpha);
                    _trialMark.SetImage(bmp, pr.Location);
                }
                else if (pr.Location != _trialMarkRect.Location) _trialMark.MoveTo(pr.Location);
                _trialMarkAlpha = alpha; _trialMarkRect = pr;
                if (_trialMark.TopMost != this.TopMost) _trialMark.TopMost = this.TopMost;   // (a pantalla completa l'app és TopMost: si no, quedaria a sota)
                if (!_trialMark.Visible) _trialMark.Show(this);
            }
            else if (_trialMark != null && _trialMark.Visible) { _trialMark.Hide(); _trialMarkAlpha = -1; }

            // compte enrere, al costat del ⚙ (a la finestra DEMO ja surt a la capçalera)
            var gear = TrialGearScreenRect();
            if (!hidden && TrialRunning && gear is Rectangle gr && panel is Rectangle pr2)
            {
                int left = (int)Math.Ceiling(Math.Max(0, TrialLeft));
                string text = $"{(_a320Active ? "A320" : _g3000Active ? "TBM 930" : "G1000")} TRIAL  {left / 60}:{left % 60:D2}";
                float k = pr2.Width / 3840f;
                _trialClock ??= new LayeredOverlay();
                using var f = new Font("Segoe UI", Math.Max(9f, 34f * k), FontStyle.Bold, GraphicsUnit.Pixel);
                var sz = TextRenderer.MeasureText(text, f);
                int padX = Math.Max(6, (int)(22 * k)), h = gr.Height;
                var r = new Rectangle(gr.Right + Math.Max(4, (int)(14 * k)), gr.Top, sz.Width + padX * 2, h);
                if (text != _trialClockText || r != _trialClockRect)
                {
                    using var bmp = DrawClock(r.Size, text, f, padX);
                    _trialClock.SetImage(bmp, r.Location);
                    _trialClockText = text; _trialClockRect = r;
                }
                if (_trialClock.TopMost != this.TopMost) _trialClock.TopMost = this.TopMost;
                if (!_trialClock.Visible) _trialClock.Show(this);
            }
            else if (_trialClock != null && _trialClock.Visible) { _trialClock.Hide(); _trialClockText = ""; }
        }

        /// <summary>"DEMO" en diagonal per tot el panell, com al fons de la finestra DEMO (mateixa lletra i pas, a l'escala).</summary>
        private static Bitmap DrawWatermark(Size size, int alpha)
        {
            var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.Transparent);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            float k = size.Width / 3840f;
            g.ScaleTransform(k, k);
            g.RotateTransform(-30f);
            using var font = new Font("Segoe UI", 90f, FontStyle.Bold);
            using var brush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
            for (int y = -2000; y < 4500; y += 340)
                for (int x = -2500; x < 6500; x += 620)
                    g.DrawString("DEMO", font, brush, x, y);
            return bmp;
        }

        /// <summary>Compte enrere: text taronja sobre fons fosc arrodonit.</summary>
        private static Bitmap DrawClock(Size size, string text, Font f, int padX)
        {
            var bmp = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int rad = Math.Max(4, size.Height / 5);
            using (var path = new GraphicsPath())
            {
                var r = new Rectangle(0, 0, size.Width - 1, size.Height - 1);
                path.AddArc(r.Left, r.Top, rad * 2, rad * 2, 180, 90);
                path.AddArc(r.Right - rad * 2, r.Top, rad * 2, rad * 2, 270, 90);
                path.AddArc(r.Right - rad * 2, r.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
                path.AddArc(r.Left, r.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
                path.CloseFigure();
                using var bg = new SolidBrush(Color.FromArgb(220, 24, 26, 30));
                g.FillPath(bg, path);
            }
            using var brush = new SolidBrush(Color.FromArgb(255, 235, 91, 37));
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(text, f, brush, new RectangleF(0, 0, size.Width, size.Height), sf);
            return bmp;
        }
    }

    /// <summary>
    /// Finestra transparent per sobre de l'app (imatge amb transparència per píxel): no agafa mai el focus i deixa passar
    /// els clics i els tocs a la finestra de sota.
    /// </summary>
    internal sealed class LayeredOverlay : Form
    {
        public LayeredOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x00080000 /*LAYERED*/ | 0x00000020 /*TRANSPARENT*/ | 0x08000000 /*NOACTIVATE*/ | 0x00000080 /*TOOLWINDOW*/;
                return cp;
            }
        }
        protected override bool ShowWithoutActivation => true;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) { m.Result = (IntPtr)(-1); return; }   // WM_NCHITTEST: HTTRANSPARENT
            if (m.Msg == 0x02E0) { m.Result = IntPtr.Zero; return; }     // WM_DPICHANGED: la mida la posa SetImage
            base.WndProc(ref m);
        }

        private Point _pos;
        private Size _size;

        /// <summary>Posa la imatge (ARGB) a la pantalla, a pos (píxels físics).</summary>
        public void SetImage(Bitmap bmp, Point pos)
        {
            if (!IsHandleCreated) CreateHandle();
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hb = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(mem, hb);
                var size = new SIZE { cx = bmp.Width, cy = bmp.Height };
                var src = new POINT();
                var dst = new POINT { x = pos.X, y = pos.Y };
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
                _pos = pos; _size = bmp.Size;
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (hb != IntPtr.Zero) DeleteObject(hb);
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        /// <summary>Només la mou (la imatge no canvia).</summary>
        public void MoveTo(Point pos)
        {
            if (!IsHandleCreated || pos == _pos) return;
            SetWindowPos(Handle, IntPtr.Zero, pos.X, pos.Y, 0, 0, 0x0001 | 0x0004 | 0x0010);   // NOSIZE | NOZORDER | NOACTIVATE
            _pos = pos;
        }

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }
}
