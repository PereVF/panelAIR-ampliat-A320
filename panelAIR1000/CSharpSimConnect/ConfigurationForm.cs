using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SimConnect3
{
    /// <summary>
    /// Pantalla de Configuration de panelAIR: Screen Position, Touch Screen, SFSmonitor, SFS Link,
    /// Touch Gestures, TBM 930. Les 6 targetes es mostren sempre en fila, d'esquerra a dreta. Cada una
    /// diu si cal (Required / Recommended / Only if...) i té el mateix indicador Done / Not done
    /// (Pere 2026-12-22: el pas Pop-Out ja no hi és).
    /// </summary>
    public class ConfigurationForm : Form
    {
        private Label _touchStatusLbl = null!;
        private Button _touchButton = null!;
        private TextBox _sfsPathBox = null!;
        private Label _sfsHelpLbl = null!;
        private ToggleSwitch _sfsAutoLaunchToggle = null!;
        private Label _sfsToggleStateLbl = null!;
        private readonly List<Control> _sfsQuestionControls = new();
        private readonly List<Control> _sfsMainControls = new();
        private Button _sfsInstallButton = null!;
        private Label _sfsInstallStatusLbl = null!;
        private ToggleSwitch _edgeSwipeToggle = null!;
        private Label _edgeSwipeStatusLbl = null!;
        private bool _edgeSwipeUpdating = false;
        private Panel _resetOverlayBackdrop = null!;
        private Panel _resetOverlayCard = null!;
        private Label _resetOverlayMsgLbl = null!;
        private Button _resetOverlayPrimaryBtn = null!;
        private Button _resetOverlaySecondaryBtn = null!;
        private bool _resetAwaitingConfirm = false;

        // Overlay genèric reutilitzable per a qualsevol confirmació/avís que abans feia servir
        // MessageBox.Show (Touch Screen, SFS Link...): un MessageBox pot quedar amagat darrere
        // de MSFS en Full Screen i penjar l'app en aparença; aquest overlay viu dins la mateixa
        // finestra, igual que el de Reset, i sempre a la part de dalt perquè mai coincideixi amb
        // l'AUX en coordenades de pantalla.
        private Panel _dialogOverlayBackdrop = null!;
        private Panel _dialogOverlayCard = null!;
        private Label _dialogOverlayMsgLbl = null!;
        private Button _dialogOverlayPrimaryBtn = null!;
        private Button _dialogOverlaySecondaryBtn = null!;
        private TaskCompletionSource<bool>? _dialogTcs;

        public ConfigurationForm()
        {
            // None + lletres en GraphicsUnit.Pixel (veure totes les Font d'aquest fitxer): ignorem
            // del tot el DPI de Windows, la wizard es renderitza sempre a mida fixa en píxels, com
            // si el DPI fos sempre el 100% — decisió explícita de Pere en comptes d'intentar seguir
            // el DPI real (que ja ha fallat dues vegades amb aquest formulari).
            AutoScaleMode = AutoScaleMode.None;
            Text = "panelAIR App Setup Wizard";
            Size = new Size(3840, 1375);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            BackColor = Color.FromArgb(242, 244, 246);

            var header = new Label
            {
                Text = "Setup Wizard",
                Font = new Font("Segoe UI", 51f, FontStyle.Bold, GraphicsUnit.Pixel),
                ForeColor = Color.FromArgb(22, 32, 42),
                AutoSize = true,
                Location = new Point(32, 24)
            };
            Controls.Add(header);

            var cardsRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Location = new Point(32, 120),
                Size = new Size(ClientSize.Width - 64, ClientSize.Height - 220),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };
            Controls.Add(cardsRow);
            _cardsRow = cardsRow;

            cardsRow.Controls.Add(BuildScreenPositionCard());
            cardsRow.Controls.Add(BuildTouchCard());
            cardsRow.Controls.Add(BuildSfsMonitorCard());
            cardsRow.Controls.Add(BuildSfsLinkCard());
            cardsRow.Controls.Add(BuildEdgeSwipeCard());
            cardsRow.Controls.Add(BuildTbm930Card());

            var resetButton = new Button
            {
                Text = "Reset Setup From Scratch",
                Size = new Size(420, 64),
                Location = new Point(32, ClientSize.Height - 90),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(90, 90, 90),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            resetButton.FlatAppearance.BorderSize = 0;
            resetButton.Click += (s, e) =>
            {
                _resetAwaitingConfirm = true;
                _resetOverlayMsgLbl.Text = "This will erase all setup preferences and show the Welcome screen again on next start. Continue?";
                _resetOverlaySecondaryBtn.Visible = true;
                _resetOverlayPrimaryBtn.Text = "Yes, Reset";
                _resetOverlayBackdrop.Visible = true;
                _resetOverlayBackdrop.BringToFront();
            };
            Controls.Add(resetButton);

            // --- Overlay de confirmació del Reset, dins la mateixa finestra (mai un MessageBox/finestra
            // nova: MSFS en mode Full Screen pot amagar diàlegs nous, però aquesta finestra ja se sap
            // que es veu bé amb MSFS obert, així que hi integrem la confirmació directament). ---
            _resetOverlayBackdrop = new Panel
            {
                BackColor = Color.FromArgb(242, 244, 246),
                Dock = DockStyle.Fill,
                Visible = false
            };
            Controls.Add(_resetOverlayBackdrop);

            _resetOverlayCard = new Panel
            {
                BackColor = Color.White,
                Size = new Size(760, 320)
            };
            _resetOverlayCard.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(217, 223, 229), 1);
                e.Graphics.DrawRectangle(pen, 0, 0, _resetOverlayCard.Width - 1, _resetOverlayCard.Height - 1);
            };
            _resetOverlayBackdrop.Controls.Add(_resetOverlayCard);
            // Situada a la part de dalt (no centrada verticalment) perquè mai coincideixi, en
            // coordenades de pantalla, amb els botons de la pantalla AUX (que viu més avall).
            void CenterResetCard()
            {
                _resetOverlayCard.Location = new Point(
                    (_resetOverlayBackdrop.Width - _resetOverlayCard.Width) / 2,
                    S(80));
            }
            CenterResetCard();
            _resetOverlayBackdrop.Resize += (s, e) => CenterResetCard();

            _resetOverlayMsgLbl = new Label
            {
                Font = new Font("Segoe UI", 25f, GraphicsUnit.Pixel),
                ForeColor = Color.FromArgb(22, 32, 42),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(40, 40),
                Size = new Size(_resetOverlayCard.Width - 80, 160)
            };
            _resetOverlayCard.Controls.Add(_resetOverlayMsgLbl);

            _resetOverlaySecondaryBtn = new Button
            {
                Text = "No",
                Size = new Size(200, 64),
                Location = new Point(120, 220),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(230, 230, 230),
                ForeColor = Color.FromArgb(22, 32, 42),
                Font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            _resetOverlaySecondaryBtn.FlatAppearance.BorderSize = 2;
            _resetOverlaySecondaryBtn.FlatAppearance.BorderColor = Color.FromArgb(180, 186, 194);
            _resetOverlaySecondaryBtn.Click += (s, e) => _resetOverlayBackdrop.Visible = false;
            _resetOverlayCard.Controls.Add(_resetOverlaySecondaryBtn);

            _resetOverlayPrimaryBtn = new Button
            {
                Text = "Yes, Reset",
                Size = new Size(200, 64),
                Location = new Point(440, 220),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            _resetOverlayPrimaryBtn.FlatAppearance.BorderSize = 0;
            _resetOverlayPrimaryBtn.Click += (s, e) =>
            {
                if (_resetAwaitingConfirm)
                {
                    _resetAwaitingConfirm = false;
                    AppSettings.Instance.ResetToDefaults();
                    RefreshFromSettings();
                    _resetOverlayMsgLbl.Text = "Setup reset. Restart panelAIR App to see the first-run experience again.";
                    _resetOverlaySecondaryBtn.Visible = false;
                    _resetOverlayPrimaryBtn.Text = "OK";
                    _resetOverlayPrimaryBtn.Location = new Point((_resetOverlayCard.Width - _resetOverlayPrimaryBtn.Width) / 2, S(220));
                }
                else
                {
                    _resetOverlayBackdrop.Visible = false;
                    _resetOverlayPrimaryBtn.Location = new Point(S(440), S(220));
                }
            };
            _resetOverlayCard.Controls.Add(_resetOverlayPrimaryBtn);

            // --- Overlay genèric (Touch Screen, SFS Link...) — mateix disseny que el de Reset. ---
            _dialogOverlayBackdrop = new Panel
            {
                BackColor = Color.FromArgb(242, 244, 246),
                Dock = DockStyle.Fill,
                Visible = false
            };
            Controls.Add(_dialogOverlayBackdrop);

            _dialogOverlayCard = new Panel
            {
                BackColor = Color.White,
                Size = new Size(1000, 420)
            };
            _dialogOverlayCard.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(217, 223, 229), 1);
                e.Graphics.DrawRectangle(pen, 0, 0, _dialogOverlayCard.Width - 1, _dialogOverlayCard.Height - 1);
            };
            _dialogOverlayBackdrop.Controls.Add(_dialogOverlayCard);
            void CenterDialogCard()
            {
                _dialogOverlayCard.Location = new Point(
                    (_dialogOverlayBackdrop.Width - _dialogOverlayCard.Width) / 2,
                    S(80));
            }
            CenterDialogCard();
            _dialogOverlayBackdrop.Resize += (s, e) => CenterDialogCard();

            _dialogOverlayMsgLbl = new Label
            {
                Font = new Font("Segoe UI", 20f, GraphicsUnit.Pixel),
                ForeColor = Color.FromArgb(22, 32, 42),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(40, 30),
                Size = new Size(_dialogOverlayCard.Width - 80, 300)
            };
            _dialogOverlayCard.Controls.Add(_dialogOverlayMsgLbl);

            _dialogOverlaySecondaryBtn = new Button
            {
                Size = new Size(220, 64),
                Location = new Point(280, 340),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(230, 230, 230),
                ForeColor = Color.FromArgb(22, 32, 42),
                Font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            _dialogOverlaySecondaryBtn.FlatAppearance.BorderSize = 2;
            _dialogOverlaySecondaryBtn.FlatAppearance.BorderColor = Color.FromArgb(180, 186, 194);
            _dialogOverlaySecondaryBtn.Click += (s, e) =>
            {
                _dialogOverlayBackdrop.Visible = false;
                _dialogTcs?.TrySetResult(false);
            };
            _dialogOverlayCard.Controls.Add(_dialogOverlaySecondaryBtn);

            _dialogOverlayPrimaryBtn = new Button
            {
                Size = new Size(220, 64),
                Location = new Point(520, 340),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            _dialogOverlayPrimaryBtn.FlatAppearance.BorderSize = 0;
            _dialogOverlayPrimaryBtn.Click += (s, e) =>
            {
                _dialogOverlayBackdrop.Visible = false;
                _dialogTcs?.TrySetResult(true);
            };
            _dialogOverlayCard.Controls.Add(_dialogOverlayPrimaryBtn);

            TouchDetector.TouchDetected += OnTouchDetected;
            FormClosed += (s, e) => TouchDetector.TouchDetected -= OnTouchDetected;

            // l'indicador Done / Not done es torna a mirar en obrir-la i cada cop que s'hi torna (p. ex. des de la
            // configuració de pantalla de Windows)
            RefreshDone();
            Activated += (s, e) => RefreshDone();
        }

        // (Pere 2026-12-24) la finestra es fa a la mida de la pantalla 4K (3840 d'ample, píxels fixos). En una pantalla més
        // petita (p. ex. Full HD al 150 %) se'n veia la meitat i els avisos sortien tallats: ara tot s'encongeix en la
        // mateixa proporció fins que hi cap (a la 4K, k = 1 i no canvia res). Les posicions que es calculen més tard
        // (avisos, botons de les confirmacions) passen per S().
        private float _k = 1f;
        private int S(int v) => (int)Math.Round(v * _k);
        private FlowLayoutPanel _cardsRow = null!;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var scr = Owner != null ? Screen.FromControl(Owner) : Screen.FromPoint(Cursor.Position);
            var wa = scr.WorkingArea;
            // (Pere 2026-12-24) ample just de les 6 targetes en fila i els marges: les 3840 de la 4K deixaven buit a la dreta
            // el lloc de la targeta 7, que ja no hi és
            int cards = 0;
            foreach (Control c in _cardsRow.Controls) cards += c.Width + c.Margin.Horizontal;
            int frame = Width - ClientSize.Width;
            int frameH = Height - ClientSize.Height;
            // (Pere 2026-12-30) mida de disseny del contingut (a la 4K, k = 1): les 6 targetes en fila i l'alçada d'ara
            _designClient = new Size(32 + cards + 32, ClientSize.Height);
            int needW = frame + _designClient.Width;
            float k = Math.Min(1f, Math.Min(wa.Width / (float)needW, wa.Height / (float)Height));
            // (Pere 2026-12-30) fora de la pantalla 4K de panelAIR (p. ex. en DEMO al monitor de sempre) no s'obre a tota
            // l'amplada: com una foto reduïda, a uns 3/4 de la pantalla. Després es pot fer més gran o més petita i tot s'hi adapta.
            bool on4K = scr.Bounds.Width == 3840 && scr.Bounds.Height == 2160;
            if (!on4K) k = Math.Min(k, Math.Min(wa.Width * 0.75f / needW, (wa.Height * 0.85f - frameH) / _designClient.Height));
            if (k < 1f) k *= 0.99f;   // (marge per als arrodoniments de cada targeta)
            if (k < 0.999f) FitScale(k);
            // (amb les mides ja escalades: els arrodoniments de cada targeta feien sortir una barra de desplaçament)
            cards = 0;
            foreach (Control c in _cardsRow.Controls) cards += c.Width + c.Margin.Horizontal;
            Width = Math.Min(wa.Width, frame + _cardsRow.Left + cards + _cardsRow.Left);
            // al mig de la pantalla on és l'app (com feia CenterScreen a la 4K)
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + Math.Max(0, (wa.Height - Height) / 2));
            _loaded = true;
        }

        private Size _designClient;
        private bool _loaded, _rescaling;
        private FormWindowState _lastState = FormWindowState.Normal;

        /// <summary>(Pere 2026-12-30) Quan es canvia la mida de la finestra (vores, maximitzar, restaurar), tot s'hi torna a
        /// escalar en la mateixa proporció, en lloc de retallar el text de les targetes.</summary>
        private void RescaleToWindow()
        {
            if (!_loaded || _rescaling || WindowState == FormWindowState.Minimized || _designClient.Width <= 0) return;
            _rescaling = true;
            try
            {
                var cs = ClientSize;
                float k = Math.Min(cs.Width / (float)_designClient.Width, cs.Height / (float)_designClient.Height) * 0.99f;
                k = Math.Max(0.2f, Math.Min(1f, k));
                if (Math.Abs(k - _k) < 0.005f) return;
                FitScale(k);
                // finestra normal: s'ajusta a la proporció del contingut (com una foto); maximitzada, es queda com està
                if (WindowState == FormWindowState.Normal)
                {
                    int cards = 0;
                    foreach (Control c in _cardsRow.Controls) cards += c.Width + c.Margin.Horizontal;
                    ClientSize = new Size(_cardsRow.Left + cards + _cardsRow.Left + 6, (int)Math.Round(_designClient.Height * _k));   // (+6: arrodoniments, si no surt una barra de desplaçament)
                }
            }
            finally { _rescaling = false; }
        }

        protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); RescaleToWindow(); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // (maximitzar i restaurar no passen per OnResizeEnd)
            if (WindowState != _lastState) { _lastState = WindowState; RescaleToWindow(); }
        }

        private List<(Control c, Rectangle b, Font f, Size max, Size min, Padding m, Padding p)>? _orig;
        private Size _origClient;
        private Font? _origFont;

        /// <summary>Encongeix tota la finestra (mides, posicions, marges i lletres) en la proporció k.</summary>
        private void FitScale(float k)
        {
            _k = k;
            int Sc(int v) => v == 0 ? 0 : Math.Max(1, (int)Math.Round(v * k));
            Size Sz(Size s) => new(Sc(s.Width), Sc(s.Height));
            Padding Pd(Padding p) => new(Sc(p.Left), Sc(p.Top), Sc(p.Right), Sc(p.Bottom));
            Font Fn(Font f) => new(f.FontFamily, Math.Max(6f, f.Size * k), f.Style, f.Unit);

            // primer s'apunta tot tal com és (de pare a fill), després es canvia la finestra i s'hi torna a posar tot a escala:
            // així els controls ancorats no es mouen pel seu compte. (2026-12-30) Només el primer cop, a mida de la 4K: cada
            // escala nova (en canviar la mida de la finestra) parteix d'aquí, no de l'anterior.
            if (_orig == null)
            {
                _orig = new List<(Control c, Rectangle b, Font f, Size max, Size min, Padding m, Padding p)>();
                void rec(Control parent) { foreach (Control c in parent.Controls) { _orig.Add((c, c.Bounds, c.Font, c.MaximumSize, c.MinimumSize, c.Margin, c.Padding)); rec(c); } }
                rec(this);
                _origClient = ClientSize;
                _origFont = Font;
            }
            var orig = _orig;
            var client = _origClient;
            var formFont = _origFont!;

            SuspendLayout();
            Font = Fn(formFont);
            ClientSize = Sz(client);
            foreach (var (c, b, f, max, min, m, p) in orig)
            {
                c.SuspendLayout();
                c.Font = Fn(f);
                c.MaximumSize = Sz(max);
                c.MinimumSize = Sz(min);
                c.Margin = Pd(m);
                c.Padding = Pd(p);
                if (c.Dock == DockStyle.None)
                {
                    var loc = new Point((int)Math.Round(b.X * k), (int)Math.Round(b.Y * k));
                    if (c.AutoSize && c is Label) c.Location = loc;   // (la mida la fa el text; un TextBox, en canvi, sí que s'ha d'estrènyer)
                    else c.Bounds = new Rectangle(loc, Sz(b.Size));
                }
            }
            foreach (var (c, _, _, _, _, _, _) in orig) c.ResumeLayout();
            ResumeLayout(true);
        }

        private void OnTouchDetected()
        {
            if (_touchStatusLbl == null || _touchButton == null) return;
            _touchStatusLbl.Text = "This monitor is configured as the touch screen.";
            _touchButton.Text = "Touch Screen Configured";
            RefreshDone();
        }

        /// <summary>Torna a pintar tots els controls de la pantalla amb l'estat actual de AppSettings.</summary>
        private void RefreshFromSettings()
        {
            _touchStatusLbl.Text = AppSettings.Instance.TouchScreenConfigured
                ? "This monitor is configured as the touch screen." : "";
            _touchButton.Text = AppSettings.Instance.TouchScreenConfigured
                ? "Touch Screen Configured" : "🖐  Make This Screen Touch";

            _sfsPathBox.Text = AppSettings.Instance.SfsMonitorPath;
            _sfsAutoLaunchToggle.Checked = AppSettings.Instance.SfsMonitorAutoLaunch;
            _sfsToggleStateLbl.Text = _sfsAutoLaunchToggle.Checked ? "On" : "Off";
            UpdateSfsMonitorCardState();

            RefreshEdgeSwipeState();
            RefreshDone();
        }

        /// <summary>Mostra l'overlay genèric amb dos botons i espera que l'usuari en premi un.</summary>
        internal Task<bool> ShowConfirmDialogAsync(string message, string yesText = "Yes", string noText = "No")
        {
            _dialogTcs = new TaskCompletionSource<bool>();
            _dialogOverlayMsgLbl.Text = message;
            _dialogOverlaySecondaryBtn.Text = noText;
            _dialogOverlaySecondaryBtn.Visible = true;
            _dialogOverlayPrimaryBtn.Text = yesText;
            _dialogOverlayBackdrop.Visible = true;
            _dialogOverlayBackdrop.BringToFront();
            return _dialogTcs.Task;
        }

        /// <summary>Mostra l'overlay genèric amb un únic botó (equivalent a un MessageBox informatiu).</summary>
        internal Task ShowInfoDialogAsync(string message, string okText = "OK")
        {
            _dialogTcs = new TaskCompletionSource<bool>();
            _dialogOverlayMsgLbl.Text = message;
            _dialogOverlaySecondaryBtn.Visible = false;
            _dialogOverlayPrimaryBtn.Text = okText;
            _dialogOverlayBackdrop.Visible = true;
            _dialogOverlayBackdrop.BringToFront();
            return _dialogTcs.Task;
        }

        // ─── Si cal cada pas, i l'indicador Done / Not done (el mateix a totes les targetes) ───
        private enum Need { Required, RequiredMsfs, Recommended, OnlyIfRotair, OnlyIfTbm }
        private readonly Dictionary<int, Label> _doneLbls = new();
        private static readonly Color DoneColor = Color.FromArgb(21, 115, 71);
        private static readonly Color NotDoneColor = Color.FromArgb(150, 158, 167);

        private Panel MakeCard(int number, Need need, string title, string description, out Panel content)
        {
            var card = MakeCardShell(number, title, description, out content);

            (string text, Color color) = need switch
            {
                // (Pere 2026-12-30) totes del mateix color (parlen de la importància): vermell fort si cal, el mateix més suau si no
                Need.Required => ("Required", Color.FromArgb(153, 27, 27)),
                Need.RequiredMsfs => ("Required for MSFS", Color.FromArgb(153, 27, 27)),
                Need.Recommended => ("Optional · Recommended", Color.FromArgb(196, 110, 110)),
                Need.OnlyIfRotair => ("Only if you use rotAIR or pulsAIR", Color.FromArgb(196, 110, 110)),
                _ => ("Only if you fly the TBM 930 in MSFS 2020", Color.FromArgb(196, 110, 110)),
            };
            card.Controls.Add(new Label
            {
                Text = text,
                ForeColor = color,
                Font = new Font("Segoe UI", 21f, FontStyle.Bold, GraphicsUnit.Pixel),
                AutoSize = true,
                Location = new Point(32, 162)
            });

            // a dalt a la dreta, a l'altura del número
            var done = new Label
            {
                Size = new Size(170, 46),
                Location = new Point(card.Width - 32 - 170, 39),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            card.Controls.Add(done);
            _doneLbls[number] = done;
            return card;
        }

        private void SetDone(int number, bool done)
        {
            if (!_doneLbls.TryGetValue(number, out var l)) return;
            l.Text = done ? "✓  Done" : "Not done";
            l.BackColor = done ? DoneColor : Color.White;
            l.ForeColor = done ? Color.White : NotDoneColor;
            l.BorderStyle = done ? BorderStyle.None : BorderStyle.FixedSingle;
        }

        /// <summary>Torna a mirar l'estat real de cada pas (en obrir la finestra, en tornar-hi i després de cada acció).</summary>
        private void RefreshDone()
        {
            SetDone(1, ScreenPositionDone());
            SetDone(2, AppSettings.Instance.TouchScreenConfigured);
            SetDone(3, !string.IsNullOrWhiteSpace(AppSettings.Instance.SfsMonitorPath) && File.Exists(AppSettings.Instance.SfsMonitorPath));
            SetDone(4, SfsLinkUpdate.AllInstalled());
            SetDone(5, EdgeSwipeConfig.IsDisabled() == true);
            SetDone(6, Tbm930LvarsInstalled());
        }

        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point pt, uint flags);

        /// <summary>Pas 1 fet: la pantalla 4K de panelAIR és una pantalla estesa (no la principal) i té el text al 200%.</summary>
        private static bool ScreenPositionDone()
        {
            try
            {
                var s = Screen.AllScreens.FirstOrDefault(x => x.Bounds.Width == 3840 && x.Bounds.Height == 2160);
                if (s == null || s.Primary) return false;
                var c = new Point(s.Bounds.Left + s.Bounds.Width / 2, s.Bounds.Top + s.Bounds.Height / 2);
                return GetDpiForMonitor(MonitorFromPoint(c, 2), 0, out uint dx, out _) == 0 && dx >= 192;
            }
            catch { return false; }
        }

        /// <summary>Pas 6 fet: a la carpeta Community d'algun MSFS 2020 hi ha el mod del TBM 930 (carpeta amb "tbm930" al nom).</summary>
        internal static bool Tbm930LvarsInstalled()
        {
            try
            {
                foreach (var i in MsfsInstallDetector.DetectAll())
                {
                    if (!i.Label.StartsWith("MSFS 2020") || !Directory.Exists(i.CommunityPath)) continue;
                    foreach (var d in Directory.GetDirectories(i.CommunityPath))
                    {
                        string n = Path.GetFileName(d).Replace("-", "").Replace("_", "").Replace(" ", "");
                        if (n.Contains("tbm930", StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static Panel MakeCardShell(int number, string title, string description, out Panel content)
        {
            var card = new Panel
            {
                Size = new Size(520, 960),
                Margin = new Padding(0, 0, 22, 0),
                BackColor = Color.White,
                Padding = new Padding(32)
            };
            card.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(217, 223, 229), 1);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };

            var numberBadge = new Label
            {
                Text = number.ToString(),
                Size = new Size(60, 60),
                Location = new Point(32, 32),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 28f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            card.Controls.Add(numberBadge);

            var titleLbl = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 33f, FontStyle.Bold, GraphicsUnit.Pixel),
                ForeColor = Color.FromArgb(22, 32, 42),
                AutoSize = true,
                Location = new Point(32, 112)
            };
            card.Controls.Add(titleLbl);
            // La targeta té una mida fixa en píxels (520 d'ample): a DPI alt el títol (AutoSize)
            // pot créixer més ràpid que la targeta que l'envolta, i una Panel retalla qualsevol
            // fill que sobresurti. Assegurem que la targeta mai sigui més estreta del que el seu
            // propi títol necessita, sigui quin sigui el DPI.
            if (card.Width < titleLbl.Right + 32)
                card.Width = titleLbl.Right + 32;

            // Si la descripció és buida, no es crea cap etiqueta — encara que no tingui text,
            // una etiqueta buida igualment pinta el seu propi fons i, per l'ordre de z-order de
            // WinForms (el primer control afegit queda AL DAVANT, no al darrere), taparia la part
            // de dalt de qualsevol cosa que hi hagi després dins "content" al mateix tros de pantalla.
            if (!string.IsNullOrEmpty(description))
            {
                var descLbl = new Label
                {
                    Text = description,
                    Font = new Font("Segoe UI", 24f, GraphicsUnit.Pixel),
                    ForeColor = Color.FromArgb(102, 114, 127),
                    Location = new Point(32, 205),   // (a sota del "Required / Recommended..." de MakeCard)
                    Size = new Size(456, 140)
                };
                card.Controls.Add(descLbl);
            }

            content = new Panel
            {
                Location = new Point(32, 355),
                Size = new Size(456, 590)
            };
            card.Controls.Add(content);

            return card;
        }

        private Panel BuildScreenPositionCard()
        {
            var card = MakeCard(1, Need.Recommended, "Screen Position",
                "Tell Windows where this screen sits, so dragging G1000/G3000 pop-outs here feels natural.",
                out var content);

            var openButton = new Button
            {
                Text = "Open Display Settings",
                Size = new Size(456, 90),
                Location = new Point(0, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 25f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            openButton.FlatAppearance.BorderSize = 0;
            content.Controls.Add(openButton);

            // Buides fins que es prem el botó: abans no s'havia arribat encara a la finestra de
            // Display Settings, així que cap dels dos avisos pinta encara res (mateix patró que la
            // resta de targetes). L'ordre és Drag the box (verd) primer i Recommended (vermell)
            // després, per això dpiNoteLbl es posiciona relatiu a statusLbl.Bottom un cop hi ha text.
            var statusLbl = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(21, 115, 71),
                Font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 104),
                AutoSize = true,
                MaximumSize = new Size(456, 0)
            };
            content.Controls.Add(statusLbl);

            var dpiNoteLbl = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(153, 27, 27),
                Font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 104),
                AutoSize = true,
                MaximumSize = new Size(456, 0)
            };
            content.Controls.Add(dpiNoteLbl);

            openButton.Click += (s, e) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = "ms-settings:display", UseShellExecute = true });
                    statusLbl.ForeColor = Color.FromArgb(21, 115, 71);
                    statusLbl.Text = "Drag the box for your new panelAIR screen (3840×2160) to match where it physically sits next to your main screen. Click “Identify” if you're not sure which one it is.\n\nThen press Apply.";
                    dpiNoteLbl.Text = "Recommended: while positioning this screen, select it and scroll down to set Windows text size to 200% — pop-up windows and dialog titles follow this setting.";
                    dpiNoteLbl.Location = new Point(0, statusLbl.Bottom + S(16));
                }
                catch
                {
                    statusLbl.ForeColor = Color.FromArgb(153, 27, 27);
                    statusLbl.Text = "Could not open Display Settings.";
                }
            };

            return card;
        }

        private Panel BuildTouchCard()
        {
            var card = MakeCard(2, Need.Required, "Touch Screen Setup",
                "Set this monitor as the touch screen used by panelAIR App.", out var content);

            _touchButton = new Button
            {
                Text = AppSettings.Instance.TouchScreenConfigured ? "Touch Screen Configured" : "🖐  Make This Screen Touch",
                Size = new Size(456, 90),
                Location = new Point(0, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 25f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            _touchButton.FlatAppearance.BorderSize = 0;
            content.Controls.Add(_touchButton);

            var noteLbl = new Label
            {
                Text = "This will close panelAIR App so you can configure the touch screen in Windows. Start panelAIR App again afterward.",
                ForeColor = Color.FromArgb(102, 114, 127),
                Font = new Font("Segoe UI", 19f, GraphicsUnit.Pixel),
                Location = new Point(0, 104),
                Size = new Size(456, 80)
            };
            content.Controls.Add(noteLbl);

            _touchStatusLbl = new Label
            {
                Text = AppSettings.Instance.TouchScreenConfigured ? "This monitor is configured as the touch screen." : "",
                ForeColor = Color.FromArgb(21, 115, 71),
                Font = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 196),
                Size = new Size(456, 80)
            };
            content.Controls.Add(_touchStatusLbl);

            _touchButton.Click += async (s, e) =>
            {
                bool ok = await ShowConfirmDialogAsync(
                    "panelAIR App will now close. You'll see a Windows configuration menu on the main Windows screen. Configure your touch screen, then start panelAIR App again.",
                    "Continue", "Cancel");
                if (!ok) return;

                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "shell:::{80F3F1D5-FECA-45F3-BC32-752C152E456E}",
                    UseShellExecute = true
                });
                Application.Exit();
            };

            return card;
        }

        private Panel BuildSfsMonitorCard()
        {
            var card = MakeCard(3, Need.OnlyIfRotair, "SFSmonitor",
                "panelAIR App can automatically launch SFSmonitor, which talks to your rotAIR hardware.",
                out var content);

            // --- Pregunta inicial: només es mostra si encara no hi ha una ruta vàlida coneguda ---
            var questionLbl = new Label
            {
                Text = "Is SFSmonitor already installed on this computer?",
                Font = new Font("Segoe UI", 24f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 0),
                Size = new Size(456, 90)
            };
            content.Controls.Add(questionLbl);
            _sfsQuestionControls.Add(questionLbl);

            var yesBtn = new Button
            {
                Text = "Yes, it's already installed",
                Size = new Size(456, 64),
                Location = new Point(0, 100),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(230, 230, 230),
                ForeColor = Color.FromArgb(22, 32, 42),
                Font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            yesBtn.FlatAppearance.BorderSize = 2;
            yesBtn.FlatAppearance.BorderColor = Color.FromArgb(180, 186, 194);
            yesBtn.Click += (s, e) => ShowSfsMainPanel();
            content.Controls.Add(yesBtn);
            _sfsQuestionControls.Add(yesBtn);

            _sfsInstallButton = new Button
            {
                Text = "No, install it for me",
                Size = new Size(456, 64),
                Location = new Point(0, 176),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            _sfsInstallButton.FlatAppearance.BorderSize = 0;
            _sfsInstallButton.Click += SfsInstallButton_Click;
            content.Controls.Add(_sfsInstallButton);
            _sfsQuestionControls.Add(_sfsInstallButton);

            _sfsInstallStatusLbl = new Label
            {
                ForeColor = Color.FromArgb(102, 114, 127),
                Font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 254),
                Size = new Size(456, 80)
            };
            content.Controls.Add(_sfsInstallStatusLbl);
            _sfsQuestionControls.Add(_sfsInstallStatusLbl);

            // --- UI normal: ruta ja coneguda (trobada per navegació o acabada d'instal·lar) ---
            var pathLbl = new Label
            {
                Text = "SFSmonitor location",
                AutoSize = true,
                Font = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 0)
            };
            content.Controls.Add(pathLbl);
            _sfsMainControls.Add(pathLbl);

            _sfsPathBox = new TextBox
            {
                Text = AppSettings.Instance.SfsMonitorPath,
                Font = new Font("Segoe UI", 20f, GraphicsUnit.Pixel),
                Location = new Point(0, 42),
                Size = new Size(310, 40)
            };
            var pathBox = _sfsPathBox;
            content.Controls.Add(pathBox);
            _sfsMainControls.Add(pathBox);

            var browseButton = new Button
            {
                Text = "Browse…",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(322, 40),
                Size = new Size(134, 44),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(22, 32, 42)
            };
            content.Controls.Add(browseButton);
            _sfsMainControls.Add(browseButton);

            pathBox.TextChanged += (s, e) =>
            {
                AppSettings.Instance.SfsMonitorPath = pathBox.Text;
                AppSettings.Instance.Save();
                _sfsHelpLbl.Visible = string.IsNullOrWhiteSpace(pathBox.Text);
                RefreshDone();
            };

            browseButton.Click += (s, e) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Filter = "SFSmonitor executable (*.exe)|*.exe",
                    Title = "Select SFSmonitor.exe"
                };
                string dir = Path.GetDirectoryName(pathBox.Text) ?? "";
                if (Directory.Exists(dir)) dlg.InitialDirectory = dir;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    pathBox.Text = dlg.FileName;
            };

            _sfsHelpLbl = new Label
            {
                Text = "Select the SFSmonitor.exe file.",
                ForeColor = Color.FromArgb(102, 114, 127),
                Font = new Font("Segoe UI", 20f, GraphicsUnit.Pixel),
                Location = new Point(0, 100),
                AutoSize = true
            };
            content.Controls.Add(_sfsHelpLbl);
            _sfsMainControls.Add(_sfsHelpLbl);

            var switchTitle = new Label
            {
                Text = "Open SFSmonitor automatically",
                Font = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 200),
                Size = new Size(300, 60)
            };
            content.Controls.Add(switchTitle);
            _sfsMainControls.Add(switchTitle);

            var switchSub = new Label
            {
                Text = "Turn this on only if you want panelAIR App to launch SFSmonitor.",
                ForeColor = Color.FromArgb(102, 114, 127),
                Font = new Font("Segoe UI", 19f, GraphicsUnit.Pixel),
                Location = new Point(0, 262),
                Size = new Size(300, 90)
            };
            content.Controls.Add(switchSub);
            _sfsMainControls.Add(switchSub);

            _sfsAutoLaunchToggle = new ToggleSwitch
            {
                Checked = AppSettings.Instance.SfsMonitorAutoLaunch,
                Size = new Size(108, 58),
                Location = new Point(330, 200)
            };
            var toggle = _sfsAutoLaunchToggle;
            content.Controls.Add(toggle);
            _sfsMainControls.Add(toggle);

            _sfsToggleStateLbl = new Label
            {
                Text = toggle.Checked ? "On" : "Off",
                Location = new Point(330, 264),
                AutoSize = true,
                Font = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            var toggleStateLbl = _sfsToggleStateLbl;
            content.Controls.Add(toggleStateLbl);
            _sfsMainControls.Add(toggleStateLbl);

            toggle.CheckedChanged += (s, e) =>
            {
                AppSettings.Instance.SfsMonitorAutoLaunch = toggle.Checked;
                AppSettings.Instance.Save();
                toggleStateLbl.Text = toggle.Checked ? "On" : "Off";
            };

            UpdateSfsMonitorCardState();

            return card;
        }

        private void ShowSfsMainPanel()
        {
            foreach (var c in _sfsQuestionControls) c.Visible = false;
            foreach (var c in _sfsMainControls) c.Visible = true;
            _sfsHelpLbl.Visible = string.IsNullOrWhiteSpace(_sfsPathBox.Text);
        }

        /// <summary>Mostra la pregunta inicial si encara no hi ha cap ruta vàlida coneguda de SFSmonitor.exe.</summary>
        private void UpdateSfsMonitorCardState()
        {
            bool hasValidPath = !string.IsNullOrWhiteSpace(AppSettings.Instance.SfsMonitorPath)
                && File.Exists(AppSettings.Instance.SfsMonitorPath);

            if (hasValidPath)
            {
                ShowSfsMainPanel();
            }
            else
            {
                foreach (var c in _sfsMainControls) c.Visible = false;
                foreach (var c in _sfsQuestionControls) c.Visible = true;
                _sfsInstallStatusLbl.Text = "";
            }
        }

        private async void SfsInstallButton_Click(object? sender, EventArgs e)
        {
            _sfsInstallButton.Enabled = false;
            _sfsInstallStatusLbl.ForeColor = Color.FromArgb(102, 114, 127);
            _sfsInstallStatusLbl.Text = "Downloading and installing SFSmonitor...";

            string? installedExePath;
            try
            {
                installedExePath = await SfsMonitorInstaller.InstallAsync();
            }
            catch (Exception ex)
            {
                _sfsInstallStatusLbl.ForeColor = Color.FromArgb(153, 27, 27);
                _sfsInstallStatusLbl.Text = "Could not install SFSmonitor: " + ex.Message;
                _sfsInstallButton.Enabled = true;
                return;
            }

            if (installedExePath == null)
            {
                _sfsInstallStatusLbl.ForeColor = Color.FromArgb(153, 27, 27);
                _sfsInstallStatusLbl.Text = "Could not find SFSmonitor.exe inside the downloaded package.";
                _sfsInstallButton.Enabled = true;
                return;
            }

            AppSettings.Instance.SfsMonitorPath = installedExePath;
            AppSettings.Instance.Save();
            _sfsPathBox.Text = installedExePath;

            _sfsInstallButton.Enabled = true;
            ShowSfsMainPanel();
        }

        private Panel BuildSfsLinkCard()
        {
            // Descripció buida a propòsit (igual que la targeta Pop-Out): el text s'ha allargat per
            // avisar del cas "ja tinc un SFS Link instal·lat pel meu compte" i ja no cap a la caixa
            // fixa de MakeCardShell — tot viu en un sol bloc AutoSize dins "content".
            var card = MakeCard(4, Need.RequiredMsfs, "SFS Link", "", out var content);
            content.Location = new Point(content.Location.X, 205);

            var introLbl = new Label
            {
                Text = "panelAIR App will install the latest version of SFS Link into your Microsoft Flight Simulator Community folders. You will be asked to confirm before each folder is modified. If you already have SFS Link installed on your own and want to run this installation, please remove it manually first.",
                Font = new Font("Segoe UI", 24f, GraphicsUnit.Pixel),
                ForeColor = Color.FromArgb(102, 114, 127),
                Location = new Point(0, 0),
                AutoSize = true,
                MaximumSize = new Size(456, 0)
            };
            content.Controls.Add(introLbl);

            int btnY = introLbl.Bottom + 24;

            var installButton = new Button
            {
                Text = "Install SFS Link",
                Size = new Size(456, 90),
                Location = new Point(0, btnY),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(235, 91, 37),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 25f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            installButton.FlatAppearance.BorderSize = 0;
            content.Controls.Add(installButton);

            var statusLbl = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(21, 115, 71),
                Font = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, btnY + 104),
                Size = new Size(456, 80)
            };
            content.Controls.Add(statusLbl);

            installButton.Click += async (s, e) =>
            {
                installButton.Enabled = false;
                statusLbl.Text = "Installing…";
                try
                {
                    await SfsLinkInstaller.InstallAsync(this);
                    statusLbl.Text = "Done.";
                }
                finally
                {
                    installButton.Enabled = true;
                    RefreshDone();
                }
            };

            return card;
        }

        private Panel BuildTbm930Card()
        {
            var card = MakeCard(6, Need.OnlyIfTbm, "TBM 930 Setup",
                "Install this add-on. Not needed for MSFS 2024.", out var content);

            AddTbm930Item(content, y: 0,
                title: "TBM 930 LVARs",
                desc: "Adds the required variables for aircraft systems.",
                linkText: "Open download page",
                url: "https://flightsim.to/addon/57918/tbm930-lvars-for-bleed-inert-and-cabin-lights");

            return card;
        }

        private static void AddTbm930Item(Panel content, int y, string title, string desc, string linkText, string url)
        {
            var itemTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 25f, FontStyle.Bold, GraphicsUnit.Pixel),
                AutoSize = true,
                Location = new Point(0, y)
            };
            content.Controls.Add(itemTitle);

            var itemDesc = new Label
            {
                Text = desc,
                ForeColor = Color.FromArgb(102, 114, 127),
                Font = new Font("Segoe UI", 20f, GraphicsUnit.Pixel),
                Location = new Point(0, y + 44),
                Size = new Size(456, 70)
            };
            content.Controls.Add(itemDesc);

            var link = new LinkLabel
            {
                Text = linkText,
                LinkColor = Color.FromArgb(235, 91, 37),
                Font = new Font("Segoe UI", 22f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, y + 120),
                AutoSize = true
            };
            link.LinkClicked += (s, e) =>
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            content.Controls.Add(link);
        }

        private Panel BuildEdgeSwipeCard()
        {
            var card = MakeCard(5, Need.Recommended, "Disable Windows Gestures",
                "This monitor can accidentally open Windows menus when swiping from the edge of the screen (e.g. using the rudder trim wheel).",
                out var content);

            var switchTitle = new Label
            {
                Text = "Disable Windows edge-swipe gesture",
                Font = new Font("Segoe UI", 23f, FontStyle.Bold, GraphicsUnit.Pixel),
                Location = new Point(0, 0),
                Size = new Size(456, 60)
            };
            content.Controls.Add(switchTitle);

            var switchSub = new Label
            {
                Text = "Requires administrator confirmation the first time. Can be reverted here at any time.",
                ForeColor = Color.FromArgb(102, 114, 127),
                Font = new Font("Segoe UI", 19f, GraphicsUnit.Pixel),
                Location = new Point(0, 62),
                Size = new Size(456, 90)
            };
            content.Controls.Add(switchSub);

            _edgeSwipeToggle = new ToggleSwitch
            {
                Size = new Size(108, 58),
                Location = new Point(0, 160)
            };
            content.Controls.Add(_edgeSwipeToggle);

            _edgeSwipeStatusLbl = new Label
            {
                Location = new Point(0, 226),
                Size = new Size(456, 60),
                Font = new Font("Segoe UI", 19f, FontStyle.Bold, GraphicsUnit.Pixel)
            };
            content.Controls.Add(_edgeSwipeStatusLbl);

            _edgeSwipeToggle.CheckedChanged += async (s, e) =>
            {
                if (_edgeSwipeUpdating) return;
                bool wantDisabled = _edgeSwipeToggle.Checked;
                _edgeSwipeToggle.Enabled = false;
                _edgeSwipeStatusLbl.ForeColor = Color.FromArgb(102, 114, 127);
                _edgeSwipeStatusLbl.Text = "Applying... Windows may ask for administrator confirmation.";

                bool ok = await Task.Run(() => wantDisabled ? EdgeSwipeConfig.Disable() : EdgeSwipeConfig.Enable());
                if (ok) EdgeSwipeConfig.ApplyImmediately();

                RefreshEdgeSwipeState();
                RefreshDone();
                _edgeSwipeToggle.Enabled = true;
                if (!ok)
                {
                    _edgeSwipeStatusLbl.ForeColor = Color.FromArgb(153, 27, 27);
                    _edgeSwipeStatusLbl.Text = "Could not apply the change.";
                }
            };

            RefreshEdgeSwipeState();

            return card;
        }

        /// <summary>Torna a llegir l'estat real del registre (font de veritat) i actualitza el toggle sense disparar CheckedChanged.</summary>
        private void RefreshEdgeSwipeState()
        {
            if (_edgeSwipeToggle == null || _edgeSwipeStatusLbl == null) return;

            bool? state = EdgeSwipeConfig.IsDisabled();

            _edgeSwipeUpdating = true;
            _edgeSwipeToggle.Checked = state == true;
            _edgeSwipeUpdating = false;

            if (state == true)
            {
                _edgeSwipeStatusLbl.ForeColor = Color.FromArgb(21, 115, 71);
                _edgeSwipeStatusLbl.Text = "Disabled — already applied.";
            }
            else if (state == false)
            {
                _edgeSwipeStatusLbl.ForeColor = Color.FromArgb(102, 114, 127);
                _edgeSwipeStatusLbl.Text = "Enabled (default Windows behavior).";
            }
            else
            {
                _edgeSwipeStatusLbl.ForeColor = Color.FromArgb(102, 114, 127);
                _edgeSwipeStatusLbl.Text = "Not configured yet.";
            }
        }
    }
}
