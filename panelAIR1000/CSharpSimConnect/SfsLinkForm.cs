using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-21) Surt en arrencar si a algun MSFS del PC li falta l'SFS Link o el té antic (SfsLinkUpdate.cs): tots els
    /// MSFS amb el seu estat i un botó per instal·lar-lo o actualitzar-lo. Mateix estil que la finestra de llicències.
    /// </summary>
    public class SfsLinkForm : Form
    {
        static readonly Color Orange = Color.FromArgb(235, 91, 37), Ink = Color.FromArgb(22, 32, 42), Grey = Color.FromArgb(102, 114, 127),
                              Green = Color.FromArgb(30, 140, 60), Red = Color.FromArgb(190, 40, 40);
        readonly Label _title, _body;
        readonly CheckBox _dont;
        readonly Button _close;
        readonly List<SfsLinkItem> _items;
        SfsLinkUpdate.Package _pkg;
        int _busy;

        public SfsLinkForm(SfsLinkUpdate.Package pkg, List<SfsLinkItem> items)
        {
            _pkg = pkg; _items = items;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "panelAIR App";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.White;
            // (a la pantalla 4K del panelAIR, no a la del simulador)
            LicenceForm.CenterOn4K(this);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(40);
            TopMost = true;

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            flow.Controls.Add(new Label { Text = "SFS LINK", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Orange, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
            _title = new Label { Text = "One click and you're ready to fly", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 16) };
            flow.Controls.Add(_title);
            _body = new Label
            {
                Text = items.Any(i => i.State == SfsLinkState.Missing)
                    ? "panelAIR App needs SFS Link to work with MSFS. Press the button and panelAIR will install it in your MSFS for you automatically."
                    : "panelAIR App needs SFS Link to work with MSFS, and a new version is available. Press the button and panelAIR will update it for you automatically.",
                Font = new Font("Segoe UI", 11f), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 20)
            };
            flow.Controls.Add(_body);

            foreach (var it in items) flow.Controls.Add(Row(it));

            _dont = new CheckBox { Text = "Don't show this message again", Font = new Font("Segoe UI", 11f), ForeColor = Grey, AutoSize = true, Margin = new Padding(2, 20, 0, 16) };
            flow.Controls.Add(_dont);
            _close = new Button { Text = "Not now", Size = new Size(140, 44), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 11f), Margin = new Padding(0) };
            _close.Click += (s, e) => Close();
            flow.Controls.Add(_close);
            Controls.Add(flow);
            CancelButton = _close;

            FormClosing += (s, e) => { if (_busy > 0 && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };   // (dura un segon: no es deixa a mitges)
            FormClosed += (s, e) => { if (_dont.Checked) SfsLinkUpdate.Dismiss(_items, _pkg); };
        }

        /// <summary>Un MSFS: el nom, l'estat i, si cal, el botó.</summary>
        Control Row(SfsLinkItem it)
        {
            var row = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, AutoSize = false, Size = new Size(560, 60), Margin = new Padding(0, 0, 0, 6), BackColor = Color.FromArgb(245, 247, 249), Padding = new Padding(14, 0, 6, 0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var name = new Label { Text = it.Name, Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 18, 0) };
            var state = new Label { Font = new Font("Segoe UI", 11f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0) };
            var btn = new Button { Size = new Size(130, 48), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 12f, FontStyle.Bold), Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            btn.FlatAppearance.BorderSize = 0;
            void set(string t, Color c) { state.Text = t; state.ForeColor = c; }
            switch (it.State)
            {
                case SfsLinkState.Ok: set("✔ Installed and up to date", Green); btn.Visible = false; break;
                case SfsLinkState.Outdated: set("New version available", Grey); btn.Text = "Update"; break;
                default: set("Not installed yet", Grey); btn.Text = "Install"; break;
            }
            btn.Click += async (s, e) =>
            {
                bool update = it.State == SfsLinkState.Outdated;
                btn.Enabled = false; _busy++;
                set(update ? "Updating…" : "Installing…", Grey);
                string? err = null;
                try
                {
                    await Task.Run(() => SfsLinkUpdate.Install(it.Folder, _pkg));
                    it.State = SfsLinkState.Ok;
                }
                catch (Exception ex)
                {
                    err = it.SimRunning ? $"Please close {it.Name} and press the button again."
                        : ex is UnauthorizedAccessException ? "Windows didn't allow writing to the Community folder."
                        : ex is IOException ? "The files are in use. Close MSFS and try again."
                        : "It could not be installed. Please try again.";
                }
                _busy--;
                if (IsDisposed) return;
                btn.Enabled = true;
                if (err != null) { set(err, Red); return; }
                btn.Visible = false;
                set(it.SimRunning ? $"✔ Ready. Restart {it.Name} to use it" : update ? "✔ Updated and ready" : "✔ Installed and ready", Green);
                if (_items.All(x => x.State == SfsLinkState.Ok))
                {
                    _title.Text = "You're ready to fly";
                    _body.Text = "SFS Link is installed and up to date. Enjoy your flight!";
                    _dont.Checked = false; _dont.Visible = false; _close.Margin = new Padding(0, _dont.Margin.Top, 0, 0);
                    _close.Text = "Close";
                }
            };
            row.Controls.Add(name, 0, 0); row.Controls.Add(state, 1, 0); row.Controls.Add(btn, 2, 0);
            return row;
        }
    }
}
