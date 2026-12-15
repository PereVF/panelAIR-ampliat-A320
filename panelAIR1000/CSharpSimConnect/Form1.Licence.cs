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
                if (_a320Active) PlaceGearForA320(); else _gearBtn.Visible = !IsDemoMode;
                ApplyCurrentRegion();
                return;
            }

            if (_licLock == null)
            {
                _licLock = new Panel { BackColor = Color.FromArgb(18, 20, 24) };
                _licLockText = new Label
                {
                    AutoSize = false,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 64f, FontStyle.Bold, GraphicsUnit.Pixel),
                };
                var link = new LinkLabel
                {
                    Text = panelAIR1000.Licence.ShopUrl,
                    AutoSize = false,
                    Dock = DockStyle.Bottom,
                    Height = 700,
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
                _licLock.Controls.Add(_licLockText);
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
