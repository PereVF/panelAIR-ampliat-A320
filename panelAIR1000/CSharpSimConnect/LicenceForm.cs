using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using panelAIR1000;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-17) Finestra de llicències: les quatre llicències amb el seu estat en aquest PC, i activar-ne una amb
    /// el correu de la comanda i el codi que ha rebut. S'obre des del ⚙ (botó LICENCE) i en obrir l'app si no n'hi ha cap
    /// que obri un mode. Mateix estil que la benvinguda (WelcomeForm).
    /// </summary>
    public class LicenceForm : Form
    {
        static readonly Color Orange = Color.FromArgb(235, 91, 37), Ink = Color.FromArgb(22, 32, 42), Grey = Color.FromArgb(102, 114, 127);
        readonly TableLayoutPanel _list;
        readonly TextBox _mail, _code;
        readonly Button _activate;
        readonly Label _msg;

        public LicenceForm(bool startup = false)
        {
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "panelAIR licences";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.White;
            // (a la pantalla 4K del panelAIR, no a la del simulador)
            LicenceForm.CenterOn4K(this);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(40);
            TopMost = true;

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            flow.Controls.Add(new Label { Text = "LICENCES", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Orange, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
            flow.Controls.Add(new Label { Text = startup ? "Activate panelAIR" : "panelAIR licences", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 16) });
            if (startup)
                flow.Controls.Add(Body("panelAIR needs a GA-1000 or MAIN-32 licence. Enter the e-mail address of your order and the code you received by e-mail."));

            if (Licence.TestBuild)
                flow.Controls.Add(new Label { Text = "TEST BUILD (only for Pere): codes 123 GA-1000 · 124 MAIN-32 · 125 OVH-32 · 126 PED-32", Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Color.FromArgb(190, 40, 40), AutoSize = true, Margin = new Padding(0, 0, 0, 12) });
            _list = new TableLayoutPanel { ColumnCount = Licence.TestBuild ? 4 : 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 20) };
            flow.Controls.Add(_list);

            flow.Controls.Add(Caption("E-mail address of the order"));
            _mail = Box(Licence.Email);
            flow.Controls.Add(_mail);
            flow.Controls.Add(Caption("Licence code"));
            _code = Box("");
            _code.CharacterCasing = CharacterCasing.Upper;
            flow.Controls.Add(_code);

            _activate = new Button { Text = "Activate on this PC", Size = new Size(240, 48), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 12f, FontStyle.Bold), Margin = new Padding(0, 8, 0, 8) };
            _activate.FlatAppearance.BorderSize = 0;
            _activate.Click += async (s, e) =>
            {
                _activate.Enabled = false; _msg!.ForeColor = Grey; _msg.Text = "Checking…";
                // (sense codi: només torna a comprovar els que ja té)
                string? code = string.IsNullOrWhiteSpace(_code.Text) ? null : _code.Text;
                string? err = await Licence.RefreshAsync(code, _mail.Text);
                if (IsDisposed) return;
                _activate.Enabled = true;
                _msg.ForeColor = err == null ? Color.FromArgb(30, 140, 60) : Color.FromArgb(190, 40, 40);
                _msg.Text = err ?? (code != null ? "Activated on this PC." : "Licences checked.");
                if (err == null) _code.Text = "";
                Fill();
                if (startup && err == null && Licence.Any) { DialogResult = DialogResult.OK; Close(); }
            };
            flow.Controls.Add(_activate);

            _msg = new Label { Text = "", Font = new Font("Segoe UI", 11f, FontStyle.Bold), AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 12) };
            flow.Controls.Add(_msg);

            flow.Controls.Add(Body("Each code works on one PC at a time. Activating it on another PC moves it there (this PC stops using it). "
                                 + $"Without internet the app keeps working for {Licence.OfflineDays} days."));
            var shop = new LinkLabel { Text = "Buy licences: " + Licence.ShopUrl, AutoSize = true, Font = new Font("Segoe UI", 11f), LinkColor = Orange, Margin = new Padding(0, 4, 0, 16) };
            shop.LinkClicked += (s, e) => { try { Process.Start(new ProcessStartInfo { FileName = Licence.ShopUrl, UseShellExecute = true }); } catch { } };
            flow.Controls.Add(shop);

            var close = new Button { Text = startup ? "Quit" : "Close", Size = new Size(140, 40), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 11f) };
            close.Click += (s, e) => { DialogResult = Licence.Any ? DialogResult.OK : DialogResult.Cancel; Close(); };
            flow.Controls.Add(close);

            Controls.Add(flow);
            AcceptButton = _activate;
            CancelButton = close;
            Fill();
            Licence.Changed += OnChanged;
            FormClosed += (s, e) => Licence.Changed -= OnChanged;
        }

        /// <summary>Al mig de la pantalla 4K. Primer s'hi posa i després se centra: en entrar-hi, Windows la fa créixer (escala
        /// del 200 %), i centrar-la amb la mida d'abans la deixava desplaçada a baix a la dreta.</summary>
        internal static void CenterOn4K(Form f)
        {
            f.StartPosition = FormStartPosition.Manual;
            void center()
            {
                var sc = Screen.AllScreens.FirstOrDefault(x => x.Bounds.Width == 3840 && x.Bounds.Height == 2160) ?? Screen.PrimaryScreen;
                var wa = sc.WorkingArea;
                if (!wa.Contains(f.Location)) f.Location = wa.Location;
                f.Location = new Point(wa.Left + (wa.Width - f.Width) / 2, wa.Top + (wa.Height - f.Height) / 2);
            }
            f.Load += (s, e) => center();
            f.Shown += (s, e) => center();
        }

        void OnChanged() { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(Fill)); }

        static Label Body(string t) => new Label { Text = t, Font = new Font("Segoe UI", 11f), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 16) };
        static Label Caption(string t) => new Label { Text = t, Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 4, 0, 2) };
        static TextBox Box(string t) => new TextBox { Text = t, Font = new Font("Segoe UI", 13f), Width = 420, Margin = new Padding(0, 0, 0, 8) };

        /// <summary>Les quatre llicències: activa en aquest PC (amb el codi), en un altre PC, desactivada o sense.</summary>
        void Fill()
        {
            _list.SuspendLayout();
            _list.Controls.Clear();
            var bold = new Font("Segoe UI", 12f, FontStyle.Bold);
            var mono = new Font("Consolas", 11f);
            string what(string n) => n switch
            {
                "GA-1000" => "G1000 + TBM 930",
                "MAIN-32" => "A320 main panel",
                "OVH-32" => "A320 overhead",
                _ => "A320 pedestal",
            };
            foreach (var n in Licence.Names)
            {
                var c = Licence.Codes.FirstOrDefault(x => x.Licence == n && x.State == "ok")
                     ?? Licence.Codes.FirstOrDefault(x => x.Licence == n);
                bool on = n switch { "GA-1000" => Licence.Ga, "MAIN-32" => Licence.Main, "OVH-32" => Licence.Ovh, _ => Licence.Ped };
                // (Pere 2026-12-23) sense MAIN-32, OVH-32 i PED-32 surten apagats i ho diuen abans de posar cap codi
                bool needsMain = (n == "OVH-32" || n == "PED-32") && !Licence.Main;
                string state = on ? "✔ active" + (c != null ? "   " + c.Code : "")
                             : needsMain ? "Needs MAIN-32 first"
                             : c?.State == "other_pc" ? "active on another PC: activate it again to move it here"
                             : c?.State == "revoked" ? "disabled"
                             : c?.State == "ok" ? $"not confirmed for {Licence.OfflineDays} days: connect to the internet"
                             : "—";
                var faded = Color.FromArgb(200, 205, 210);
                _list.Controls.Add(new Label { Text = n, Font = bold, ForeColor = on ? Ink : needsMain ? faded : Grey, AutoSize = true, Margin = new Padding(0, 4, 24, 4) });
                _list.Controls.Add(new Label { Text = what(n), Font = new Font("Segoe UI", 11f), ForeColor = needsMain ? faded : Grey, AutoSize = true, Margin = new Padding(0, 5, 24, 4) });
                _list.Controls.Add(new Label { Text = state, Font = on ? mono : new Font("Segoe UI", 11f, needsMain ? FontStyle.Italic : FontStyle.Regular), ForeColor = on ? Color.FromArgb(30, 140, 60) : needsMain ? Color.FromArgb(170, 176, 182) : Grey, AutoSize = true, Margin = new Padding(0, 5, 0, 4) });
                if (Licence.TestBuild)
                {
                    // (versió de proves) treure la llicència d'aquest PC, per provar amb 0, 1, 2 o 3
                    var mine = Licence.Codes.FirstOrDefault(x => x.Licence == n);
                    if (mine == null) _list.Controls.Add(new Label { Text = "", AutoSize = true });
                    else
                    {
                        var rm = new Button { Text = "Remove", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 0, 6, 0), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 9f), Margin = new Padding(24, 2, 0, 2) };
                        string code = mine.Code;
                        rm.Click += (s, e) => { Licence.Forget(code); _msg.ForeColor = Grey; _msg.Text = n + " removed from this PC."; Fill(); };
                        _list.Controls.Add(rm);
                    }
                }
            }
            if (Licence.DevMode)
            {
                _list.Controls.Add(new Label { Text = "", AutoSize = true });
                _list.Controls.Add(new Label { Text = "(development build: all enabled)", Font = new Font("Segoe UI", 9f, FontStyle.Italic), ForeColor = Grey, AutoSize = true });
                _list.Controls.Add(new Label { Text = "", AutoSize = true });
            }
            // (Pere 2026-12-23) les files noves (després d'activar o de treure'n una) no les escala Windows com les del
            // principi: a la pantalla 4K al 200 % sortien amb la lletra a la meitat. S'escalen aquí amb els ppp de la finestra.
            if (IsHandleCreated && DeviceDpi != 96)
            {
                float k = DeviceDpi / 96f;
                foreach (Control ctl in _list.Controls)
                {
                    ctl.Font = new Font(ctl.Font.FontFamily, ctl.Font.Size * k, ctl.Font.Style);
                    var m = ctl.Margin;
                    ctl.Margin = new Padding((int)(m.Left * k), (int)(m.Top * k), (int)(m.Right * k), (int)(m.Bottom * k));
                }
            }
            _list.ResumeLayout();
        }
    }
}
