using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-15) Llicències per mode: G1000 i TBM 930 necessiten GA-1000; l'A320 necessita MAIN-32 (Licence.cs).
    /// Si el mode que toca (el de l'avió carregat o el triat a l'AUX) no té llicència, una capa fosca tapa tot el panell i
    /// diu quina llicència falta, amb l'enllaç a la botiga. Els forats de les pantalles es tanquen i no es col·loca cap
    /// pop-out. El ⚙ queda a sobre, per poder canviar de mode des de l'AUX. En DEMO no es bloqueja res.
    /// </summary>
    public partial class frmMain
    {
        private Panel? _licLock;
        private Label? _licLockText;
        private Button? _licBtn;

        /// <summary>(Pere 2026-12-17) Botó LICENCE de l'AUX, just a sota de SETUP WIZARD: obre la finestra de llicències.
        /// També escolta els canvis de llicència (activació, comprovació de cada 6 hores) per tapar o destapar el panell.</summary>
        private void AddLicenceButton()
        {
            _licBtn = new Button
            {
                Text = "🔑  LICENCE",
                Location = new Point(_configBtn!.Left, _configBtn.Bottom + 10),
                Size = _configBtn.Size,
                BackColor = Color.FromArgb(40, 40, 40),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Emoji", 26f, FontStyle.Bold, GraphicsUnit.Pixel),
                Cursor = Cursors.Hand
            };
            _licBtn.FlatAppearance.BorderSize = 2;
            _licBtn.FlatAppearance.BorderColor = Color.White;
            _licBtn.Click += (s, e) => { if (!calibrationMode) OpenLicenceForm(); };
            _overlayPanel!.Controls.Add(_licBtn);
            // (sempre just a sota de SETUP WIZARD, també quan el calibratge el mou)
            _configBtn.LocationChanged += (s, e) => _licBtn.Location = new Point(_configBtn.Left, _configBtn.Bottom + 10);
            panelAIR1000.Licence.Changed += () =>
            {
                if (!IsHandleCreated || IsDisposed) return;
                try { BeginInvoke(new Action(() => { UpdateLicenceLock(); pbMain?.Invalidate(); })); } catch { }
            };
        }

        private void OpenLicenceForm()
        {
            using var f = new LicenceForm();
            f.ShowDialog(this);
            // (Pere 2026-12-23) en DEMO per falta de llicència: si se n'ha activat una, l'app es torna a obrir en mode complet
            if (IsDemoMode && DemoNoLicence && panelAIR1000.Licence.Any && !_leavingDemo)
            {
                _leavingDemo = true;
                try
                {
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false });
                    BeginInvoke(new Action(() => { try { Application.Exit(); } catch { Environment.Exit(0); } }));
                    return;
                }
                catch { _leavingDemo = false; }
            }
            UpdateLicenceLock();
        }

        // ── (Pere 2026-12-23) ⚙ i pantalla AUX dins la finestra DEMO, a la seva escala ──
        private Rectangle? _demoGearVirtual;
        private Size _demoAuxVirtualSize;
        private System.Collections.Generic.List<(Control c, Rectangle b, Font f)>? _demoAuxOrig;
        private float _demoAuxK = -1;

        /// <summary>DEMO: el ⚙ i la pantalla AUX (fets per a la pantalla 4K) es posen i s'escalen com el panell dins la finestra.</summary>
        private void DemoPlaceAux()
        {
            if (!IsDemoMode || _gearBtn == null || _overlayPanel == null || pbMain == null) return;
            var (k, ox, oy) = GetDemoTransform();
            if (k <= 0) return;
            Point real(float vx, float vy) => new((int)Math.Round(ox + vx * k), (int)Math.Round(oy + vy * k));
            Font scaled(Font f) => new(f.FontFamily, Math.Max(1f, f.Size * k), f.Style, f.Unit);

            // primer cop: mides i lletres originals (les de la pantalla 4K)
            _demoGearVirtual ??= new Rectangle(_gearBtn.Location, _gearBtn.Size);
            if (_demoAuxOrig == null)
            {
                _demoAuxOrig = new();
                _demoAuxVirtualSize = _overlayPanel.Size;
                void rec(Control parent) { foreach (Control c in parent.Controls) { _demoAuxOrig.Add((c, c.Bounds, c.Font)); rec(c); } }
                rec(_overlayPanel);
                _demoGearFont = _gearBtn.Font;
            }

            var g = _demoGearVirtual.Value;
            var gp = pbMain.PointToScreen(real(g.X, g.Y));
            _gearBtn.Bounds = new Rectangle(PointToClient(gp), new Size(Math.Max(20, (int)Math.Round(g.Width * k)), Math.Max(20, (int)Math.Round(g.Height * k))));
            _gearBtn.Visible = true;
            _gearBtn.BringToFront();

            if (Math.Abs(k - _demoAuxK) > 0.0005f)
            {
                _demoAuxK = k;
                _gearBtn.Font = scaled(_demoGearFont!);
                _gearBtn.Padding = new Padding((int)Math.Round(6 * k), (int)Math.Round(2 * k), 0, 0);
                _overlayPanel.SuspendLayout();
                _overlayPanel.Size = new Size((int)Math.Round(_demoAuxVirtualSize.Width * k), (int)Math.Round(_demoAuxVirtualSize.Height * k));
                foreach (var (c, b, f) in _demoAuxOrig)   // (de pare a fill: els fills es posen després que el pare canviï de mida)
                {
                    c.Bounds = new Rectangle((int)Math.Round(b.X * k), (int)Math.Round(b.Y * k), Math.Max(1, (int)Math.Round(b.Width * k)), Math.Max(1, (int)Math.Round(b.Height * k)));
                    c.Font = scaled(f);
                }
                _overlayPanel.ResumeLayout();
            }
            // la pantalla AUX, al mateix lloc del panell que a la 4K (200, 1160)
            _overlayPanel.Location = pbMain.PointToScreen(real(200, 1160));
        }
        private Font? _demoGearFont;

        /// <summary>El mode actual no té llicència (fora del mode DEMO).</summary>
        private bool LicLocked => !IsDemoMode && !calibrationMode
                                  && (_a320Active ? !panelAIR1000.Licence.Main : !panelAIR1000.Licence.Ga);

        /// <summary>Mostra o amaga la capa de llicència segons el mode actual (es crida a cada canvi de mode).</summary>
        private void UpdateLicenceLock()
        {
            if (_gearBtn == null || pbMain == null) return;   // (encara es construeix el Form)
            bool locked = LicLocked;
            if (!locked)
            {
                if (_licLock == null || !_licLock.Visible) return;
                _licLock.Visible = false;
                if (_a320Active) PlaceGearForA320(); else _gearBtn.Visible = true;   // (Pere 2026-12-23: també en DEMO)
                ApplyCurrentRegion();
                return;
            }

            if (_licLock == null)
            {
                _licLock = new Panel { BackColor = Color.FromArgb(18, 20, 24) };
                _licLockText = new Label
                {
                    AutoSize = false,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 64f, FontStyle.Bold, GraphicsUnit.Pixel),
                };
                var link = new LinkLabel
                {
                    Text = panelAIR1000.Licence.ShopUrl,
                    AutoSize = false,
                    TextAlign = ContentAlignment.TopCenter,
                    Font = new Font("Segoe UI", 48f, FontStyle.Regular, GraphicsUnit.Pixel),
                    LinkColor = Color.FromArgb(235, 91, 37),
                    ActiveLinkColor = Color.FromArgb(255, 140, 90),
                    Cursor = Cursors.Hand,
                };
                link.LinkClicked += (s, e) =>
                {
                    try { Process.Start(new ProcessStartInfo { FileName = panelAIR1000.Licence.ShopUrl, UseShellExecute = true }); } catch { }
                };
                var act = new Button
                {
                    Text = "ACTIVATE A LICENCE",
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(235, 91, 37),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 48f, FontStyle.Bold, GraphicsUnit.Pixel),
                    Cursor = Cursors.Hand,
                };
                act.FlatAppearance.BorderSize = 0;
                act.Click += (s, e) => OpenLicenceForm();
                // tot a la part de dalt (per sobre de la barra de l'AUX, que surt a mitja pantalla)
                _licLock.Resize += (s, e) =>
                {
                    int w = _licLock.Width;
                    _licLockText.Bounds = new Rectangle(0, 150, w, 560);
                    act.Bounds = new Rectangle(w / 2 - 450, 760, 900, 120);
                    link.Bounds = new Rectangle(0, 920, w, 80);
                };
                _licLock.Controls.Add(_licLockText);
                _licLock.Controls.Add(act);
                _licLock.Controls.Add(link);
                this.Controls.Add(_licLock);
            }

            _licLockText!.Text = _a320Active
                ? "A320\n\nThis cockpit needs the MAIN-32 licence."
                : (_g3000Active ? "TBM 930" : "G1000") + "\n\nThis cockpit needs the GA-1000 licence.";
            _licLock.Dock = pbMain.Dock;
            if (pbMain.Dock == DockStyle.None) _licLock.Bounds = pbMain.Bounds;
            _licLock.Visible = true;
            _licLock.BringToFront();
            // el ⚙ (obre l'AUX, on es canvia de mode) queda a sobre de la capa
            _gearBtn.Visible = true;
            _gearBtn.BringToFront();
            ApplyCurrentRegion();
        }
    }
}
