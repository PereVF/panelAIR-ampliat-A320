using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using panelAIR1000;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-17) Finestra de llicències: les llicències (des del 2026-12-24 només dues, G1000 i A320) amb el seu estat en aquest PC. S'obre amb ⚙ › LICENCE
    /// i amb el botó ACTIVATE de la capa de llicència que falta. Mateix estil que la benvinguda (WelcomeForm).
    /// (Pere 2026-12-23) Cada llicència té el seu botó "Enter code", que obre a sota els seus camps (correu de la comanda +
    /// codi). El correu que s'ha escrit en una surt ja posat a l'altra (es pot canviar).
    /// Tots els controls es fan una sola vegada (al principi): després només se'ls canvia el text, el color i si es veuen,
    /// perquè Windows els escali bé a qualsevol DPI (els afegits després no s'escalaven).
    /// </summary>
    public class LicenceForm : Form
    {
        static readonly Color Orange = Color.FromArgb(235, 91, 37), Ink = Color.FromArgb(22, 32, 42), Grey = Color.FromArgb(102, 114, 127),
                              Faded = Color.FromArgb(196, 202, 208), Green = Color.FromArgb(30, 140, 60), Red = Color.FromArgb(190, 40, 40);

        sealed class Row
        {
            public string Name = "";
            public Label Title = null!, What = null!, State = null!;
            public Button Enter = null!;
            public Button? Remove;
            public Panel Editor = null!;
            public TextBox Mail = null!, Code = null!;
            public Button Activate = null!;
            public Label Msg = null!;
        }
        readonly List<Row> _rows = new();
        /// <summary>L'últim correu escrit (o el de les llicències ja activades): surt ja posat en obrir els camps d'una altra.</summary>
        string _lastMail = Licence.Email;
        readonly Label _note;

        public LicenceForm(bool startup = false)
        {
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "panelAIR licences";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.White;
            CenterOn4K(this);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(36, 28, 36, 28);
            TopMost = true;

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            flow.Controls.Add(new Label { Text = "LICENCES", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Orange, AutoSize = true, Margin = new Padding(0, 0, 0, 6) });
            flow.Controls.Add(new Label { Text = "panelAIR licences", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
            flow.Controls.Add(Body("Each licence has its own code, sent to the e-mail address of your order. Press Enter code next to the licence."));
            if (Licence.TestBuild)
                flow.Controls.Add(new Label { Text = "TEST BUILD (only for Pere): codes 123 G1000 · 124 A320", Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Red, AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(0, 0, 0, 10) });
            if (Licence.DevMode)
                flow.Controls.Add(new Label { Text = "(development build: all enabled)", Font = new Font("Segoe UI", 9f, FontStyle.Italic), ForeColor = Grey, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });

            foreach (var n in Licence.Names) flow.Controls.Add(BuildRow(n));
            flow.Controls.Add(BuildLifeRow());
            // avís de l'última activació (es crea visible i s'amaga a Load, perquè Windows l'escali bé)
            _note = new Label { Text = " ", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Green, AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(0, 10, 0, 0) };
            flow.Controls.Add(_note);

            flow.Controls.Add(Body("Each code works on one PC at a time. Activating it on another PC moves it there (the other PC stops using it). "
                                 + $"Without internet the app keeps working for {Licence.OfflineDays} days (it warns you after {Licence.WarnDays}).", top: 14));
            var shop = new LinkLabel { Text = "Buy licences: " + Licence.ShopUrl, AutoSize = true, Font = new Font("Segoe UI", 11f), LinkColor = Orange, Margin = new Padding(0, 0, 0, 16) };
            shop.LinkClicked += (s, e) => { try { Process.Start(new ProcessStartInfo { FileName = Licence.ShopUrl, UseShellExecute = true }); } catch { } };
            flow.Controls.Add(shop);

            var close = new Button { Text = "Close", Size = new Size(140, 40), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 11f) };
            close.Click += (s, e) => { DialogResult = Licence.Any ? DialogResult.OK : DialogResult.Cancel; Close(); };
            flow.Controls.Add(close);

            Controls.Add(flow);
            CancelButton = close;
            // Els camps i els botons que comencen amagats es fan visibles i s'amaguen quan la finestra ja existeix: Windows
            // només escala bé (DPI) la lletra dels controls que es veuen en aquell moment (els amagats sortien a la meitat).
            Load += (s, e) => { foreach (var r in _rows) r.Editor.Visible = false; _lifeEd.Visible = false; _note.Visible = false; Fill(); };
            Licence.Changed += OnChanged;
            FormClosed += (s, e) => Licence.Changed -= OnChanged;
        }

        static string What(string n) => n switch
        {
            "G1000" => "G1000 + TBM 930",
            _ => "Main panel, overhead and pedestal",
        };

        /// <summary>Una llicència: nom, què és, estat, botó "Enter code" (i, a la versió de proves, "Remove"); a sota, els seus camps.</summary>
        Control BuildRow(string n)
        {
            var r = new Row { Name = n };
            var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 2) };
            var line = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            // (columnes alineades: amplada mínima a cada text)
            r.Title = new Label { Text = n, Font = new Font("Segoe UI", 12f, FontStyle.Bold), AutoSize = true, MinimumSize = new Size(112, 0), Margin = new Padding(0, 9, 8, 0) };
            r.What = new Label { Text = What(n), Font = new Font("Segoe UI", 11f), AutoSize = true, MinimumSize = new Size(330, 0), Margin = new Padding(0, 10, 8, 0) };
            r.State = new Label { Font = new Font("Segoe UI", 11f), AutoSize = true, MinimumSize = new Size(190, 0), MaximumSize = new Size(190, 0), Margin = new Padding(0, 10, 8, 0) };
            r.Enter = new Button { Text = "Enter code", Size = new Size(124, 36), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Margin = new Padding(0, 4, 0, 4) };
            r.Enter.FlatAppearance.BorderSize = 0;
            r.Enter.Click += (s, e) => ToggleEditor(r);
            line.Controls.AddRange(new Control[] { r.Title, r.What, r.State, r.Enter });
            if (Licence.TestBuild)
            {
                // (versió de proves) treure la llicència d'aquest PC, per provar amb 0, 1 o 2
                r.Remove = new Button { Text = "Remove", Size = new Size(90, 36), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 9f), Margin = new Padding(8, 4, 0, 4) };
                r.Remove.Click += (s, e) =>
                {
                    var mine = Licence.Codes.FirstOrDefault(x => x.Licence == n);
                    if (mine != null) Licence.Forget(mine.Code);
                    Fill();
                    _note.ForeColor = Grey; _note.Text = n + " removed from this PC (test build)."; _note.Visible = true;
                };
                line.Controls.Add(r.Remove);
            }
            box.Controls.Add(line);

            // camps de la llicència (amagats fins que es prem "Enter code")
            var ed = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                                           BackColor = Color.FromArgb(246, 247, 249), Padding = new Padding(18, 12, 18, 12), Margin = new Padding(0, 2, 0, 10) };
            ed.Controls.Add(Caption("E-mail address of the order"));
            r.Mail = Box();
            r.Mail.TextChanged += (s, e) => { if (r.Mail.Focused) _lastMail = r.Mail.Text; };
            ed.Controls.Add(r.Mail);
            ed.Controls.Add(Caption(n + " code"));
            r.Code = Box();
            r.Code.CharacterCasing = CharacterCasing.Upper;
            ed.Controls.Add(r.Code);
            var btns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 6, 0, 0) };
            r.Activate = new Button { Text = "Activate on this PC", Size = new Size(220, 44), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Margin = new Padding(0, 0, 10, 0) };
            r.Activate.FlatAppearance.BorderSize = 0;
            r.Activate.Click += async (s, e) => await ActivateAsync(r);
            var cancel = new Button { Text = "Cancel", Size = new Size(110, 44), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 11f), Margin = Padding.Empty };
            cancel.Click += (s, e) => ToggleEditor(r);
            btns.Controls.Add(r.Activate);
            btns.Controls.Add(cancel);
            ed.Controls.Add(btns);
            r.Msg = new Label { Text = "", Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(0, 8, 0, 0) };
            ed.Controls.Add(r.Msg);
            r.Editor = ed;
            box.Controls.Add(ed);
            _rows.Add(r);
            return box;
        }

        /// <summary>Obre (o tanca) els camps d'una llicència; només n'hi ha uns d'oberts alhora. El correu surt ja posat.</summary>
        void ToggleEditor(Row r)
        {
            bool open = !r.Editor.Visible;
            SuspendLayout();
            foreach (var o in _rows) if (o != r) o.Editor.Visible = false;
            _lifeEd.Visible = false;
            if (open)
            {
                if (string.IsNullOrWhiteSpace(r.Mail.Text)) r.Mail.Text = _lastMail;
                r.Code.Text = "";
                r.Msg.Text = "";
                _note.Visible = false;
            }
            r.Editor.Visible = open;
            ResumeLayout(true);
            if (open)
            {
                AcceptButton = r.Activate;
                (string.IsNullOrWhiteSpace(r.Mail.Text) ? r.Mail : r.Code).Focus();
            }
            else AcceptButton = null;
        }

        async System.Threading.Tasks.Task ActivateAsync(Row r)
        {
            string mail = r.Mail.Text.Trim(), code = r.Code.Text.Trim();
            if (mail == "" || code == "") { Say(r, "Enter the e-mail address of the order and the code.", Red); return; }
            _lastMail = mail;
            // (2026-12-28) un codi de per vida enganxat aquí també val
            if (Licence.LooksLikeLifeCode(code))
            {
                string? le = Licence.ActivateLife(code);
                if (le != null) { Say(r, le, Red); return; }
                r.Code.Text = ""; r.Msg.Text = "";
                SuspendLayout(); r.Editor.Visible = false; AcceptButton = null; Fill(); LifeDone(); ResumeLayout(true);
                return;
            }
            r.Activate.Enabled = false;
            Say(r, "Checking…", Grey);
            string? err = await Licence.RefreshAsync(code, mail);
            if (IsDisposed) return;
            r.Activate.Enabled = true;
            if (err != null) { Say(r, err, Red); return; }
            // fet: es tanquen els camps i l'avís verd surt a sota de la llista (un codi d'una altra llicència també s'activa: es diu quina)
            var got = Licence.Codes.FirstOrDefault(c => string.Equals(c.Code, code.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
            r.Code.Text = "";
            r.Msg.Text = "";
            SuspendLayout();
            r.Editor.Visible = false;
            AcceptButton = null;
            Fill();
            _note.ForeColor = Green;
            _note.Text = (got != null && got.Licence != r.Name
                ? $"✔ That was a {got.Licence} code: {got.Licence} ({What(got.Licence)}) is now active on this PC."
                : $"✔ {r.Name} ({What(r.Name)}) is now active on this PC.")
                + " If it was active on another PC, it stops working there.";
            _note.Visible = true;
            ResumeLayout(true);
        }

        static void Say(Row r, string text, Color c) { r.Msg.ForeColor = c; r.Msg.Text = text; }

        // ── (Pere 2026-12-28) Codi de per vida ───────────────────────────────────────────────────────────────────────
        Panel _lifeEd = null!;
        TextBox _lifeText = null!;
        Label _lifeState = null!, _lifeMsg = null!;
        LinkLabel _lifeLink = null!;
        Button _lifeCopy = null!;

        /// <summary>A sota de les llicències: "I have a lifetime code" (obre un camp gran on enganxar-lo) o, si ja n'hi ha un,
        /// "✔ Lifetime licence" i el botó per copiar-lo (per guardar-lo).</summary>
        Control BuildLifeRow()
        {
            var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 6, 0, 2) };
            var line = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            _lifeState = new Label { Text = " ", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Green, AutoSize = true, MaximumSize = new Size(500, 0), Margin = new Padding(0, 9, 10, 0) };
            _lifeCopy = new Button { Text = "Copy code", Size = new Size(124, 36), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 10f), Margin = new Padding(0, 4, 0, 4) };
            _lifeCopy.Click += (s, e) =>
            {
                try { Clipboard.SetText(Licence.LifeCode); _note.ForeColor = Green; _note.Text = "✔ Lifetime code copied. Keep it somewhere safe (it works on any PC)."; _note.Visible = true; }
                catch { }
            };
            _lifeLink = new LinkLabel { Text = "I have a lifetime code", AutoSize = true, Font = new Font("Segoe UI", 10.5f), LinkColor = Grey, ActiveLinkColor = Orange, Margin = new Padding(0, 10, 0, 0) };
            _lifeLink.LinkClicked += (s, e) => ToggleLife();
            line.Controls.AddRange(new Control[] { _lifeState, _lifeCopy, _lifeLink });
            box.Controls.Add(line);

            var ed = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                                           BackColor = Color.FromArgb(246, 247, 249), Padding = new Padding(18, 12, 18, 12), Margin = new Padding(0, 4, 0, 10) };
            ed.Controls.Add(Caption("Lifetime code: paste the whole code from the e-mail"));
            _lifeText = new TextBox { Font = new Font("Consolas", 10f), Width = 560, Height = 120, Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Margin = new Padding(0, 0, 0, 6) };
            ed.Controls.Add(_lifeText);
            var btns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 6, 0, 0) };
            var act = new Button { Text = "Activate on this PC", Size = new Size(220, 44), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Margin = new Padding(0, 0, 10, 0) };
            act.FlatAppearance.BorderSize = 0;
            act.Click += (s, e) =>
            {
                string? err = Licence.ActivateLife(_lifeText.Text);
                if (err != null) { _lifeMsg.ForeColor = Red; _lifeMsg.Text = err; return; }
                SuspendLayout(); _lifeText.Text = ""; _lifeMsg.Text = ""; _lifeEd.Visible = false; Fill(); LifeDone(); ResumeLayout(true);
            };
            var cancel = new Button { Text = "Cancel", Size = new Size(110, 44), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 11f), Margin = Padding.Empty };
            cancel.Click += (s, e) => ToggleLife();
            btns.Controls.Add(act);
            btns.Controls.Add(cancel);
            ed.Controls.Add(btns);
            _lifeMsg = new Label { Text = "", Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 8, 0, 0) };
            ed.Controls.Add(_lifeMsg);
            _lifeEd = ed;
            box.Controls.Add(ed);
            return box;
        }

        void ToggleLife()
        {
            bool open = !_lifeEd.Visible;
            SuspendLayout();
            foreach (var o in _rows) o.Editor.Visible = false;
            if (open) { _lifeText.Text = ""; _lifeMsg.Text = ""; _note.Visible = false; }
            _lifeEd.Visible = open;
            AcceptButton = null;   // (Enter fa salt de línia dins el camp)
            ResumeLayout(true);
            if (open) _lifeText.Focus();
        }

        void LifeDone()
        {
            _note.ForeColor = Green;
            _note.Text = "✔ Lifetime licence active on this PC (" + string.Join(", ", Licence.LifeLicences) + "): it works without internet, forever.";
            _note.Visible = true;
        }

        static Form? _renew;
        /// <summary>(Pere 2026-12-28) Avís: fa 10 dies que l'app no pot parlar amb la web. No bloqueja l'app (es pot continuar
        /// volant); surt a la pantalla de la finestra que l'obre.</summary>
        internal static void ShowRenewNotice(Form owner, DateTime by)
        {
            if (_renew != null && !_renew.IsDisposed) return;
            var f = new Form
            {
                AutoScaleDimensions = new SizeF(96f, 96f), AutoScaleMode = AutoScaleMode.Dpi, Text = "panelAIR licence",
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                BackColor = Color.White, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(36, 28, 36, 28), TopMost = true, Owner = owner,
            };
            CenterOn4K(f);
            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            flow.Controls.Add(new Label { Text = "LICENCE", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Orange, AutoSize = true, Margin = new Padding(0, 0, 0, 6) });
            flow.Controls.Add(new Label { Text = "Connect this PC to the internet", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 10) });
            string when = by.ToString("d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            flow.Controls.Add(Body($"Your panelAIR licence has not been renewed online for more than {Licence.WarnDays} days. Connect this PC to the internet before {when}: it renews by itself."));
            flow.Controls.Add(Body("If not, the licence stops working on that day. It works again as soon as the PC connects."));
            var ok = new Button { Text = "OK", Size = new Size(140, 40), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            ok.FlatAppearance.BorderSize = 0;
            ok.Click += (s, e) => f.Close();
            flow.Controls.Add(ok);
            f.Controls.Add(flow);
            f.AcceptButton = ok;
            f.FormClosed += (s, e) => { _renew = null; f.Dispose(); };
            _renew = f;
            f.Show(owner);
        }

        /// <summary>Al mig de la pantalla de la finestra que l'obre (la 4K del panelAIR; en DEMO, la de la finestra DEMO). Primer s'hi
        /// posa i després se centra: en entrar-hi, Windows la fa créixer (escala del 200 %), i centrar-la amb la mida d'abans la
        /// deixava desplaçada. Si creix (s'obren els camps d'una llicència), es torna a centrar perquè no surti de la pantalla.</summary>
        internal static void CenterOn4K(Form f)
        {
            f.StartPosition = FormStartPosition.Manual;
            void center()
            {
                var sc = f.Owner != null ? Screen.FromControl(f.Owner)
                       : Screen.AllScreens.FirstOrDefault(x => x.Bounds.Width == 3840 && x.Bounds.Height == 2160) ?? Screen.PrimaryScreen;
                var wa = sc.WorkingArea;
                if (!wa.Contains(f.Location)) f.Location = wa.Location;
                f.Location = new Point(wa.Left + Math.Max(0, (wa.Width - f.Width) / 2), wa.Top + Math.Max(0, (wa.Height - f.Height) / 2));
            }
            f.Load += (s, e) => center();
            f.Shown += (s, e) => center();
            // (si creix, es manté dins la pantalla on és ara: també si l'usuari l'ha portat a una altra)
            f.SizeChanged += (s, e) =>
            {
                if (!f.Visible) return;
                var wa = Screen.FromControl(f).WorkingArea;
                int x = Math.Min(Math.Max(f.Left, wa.Left), Math.Max(wa.Left, wa.Right - f.Width));
                int y = Math.Min(Math.Max(f.Top, wa.Top), Math.Max(wa.Top, wa.Bottom - f.Height));
                if (x != f.Left || y != f.Top) f.Location = new Point(x, y);
            };
        }

        void OnChanged() { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(Fill)); }

        static Label Body(string t, int top = 0) => new Label { Text = t, Font = new Font("Segoe UI", 11f), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(0, top, 0, 14) };
        static Label Caption(string t) => new Label { Text = t, Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 4, 0, 2) };
        static TextBox Box() => new TextBox { Font = new Font("Segoe UI", 12f), Width = 440, Margin = new Padding(0, 0, 0, 6) };

        /// <summary>Estat de cada llicència (només text, colors i botons: cap control nou).</summary>
        void Fill()
        {
            SuspendLayout();
            foreach (var r in _rows)
            {
                string n = r.Name;
                var c = Licence.Codes.FirstOrDefault(x => x.Licence == n && x.State == "ok")
                     ?? Licence.Codes.FirstOrDefault(x => x.Licence == n);
                bool on = n == "G1000" ? Licence.Ga : Licence.A320;
                r.State.Text = Licence.LifeLicences.Contains(n) && !Licence.DevMode ? "✔ Lifetime"
                             : on ? "✔ Active" + (c != null ? "  ·  " + c.Code : "")
                             : c?.State == "other_pc" ? "Active on another PC"
                             : c?.State == "revoked" ? "Disabled"
                             : c?.State == "ok" ? $"Not confirmed for {Licence.OfflineDays} days: connect to the internet"
                             : "Not activated";
                r.Title.ForeColor = on ? Ink : Grey;
                r.What.ForeColor = Grey;
                r.State.ForeColor = on ? Green : Grey;
                // botó: si ja és activa no cal (en un altre PC sí: tornar-la a activar aquí la mou)
                r.Enter.Visible = !on && !Licence.DevMode;
                if (r.Remove != null) r.Remove.Visible = Licence.Codes.Any(x => x.Licence == n);
            }
            // codi de per vida
            bool life = Licence.Lifetime;
            _lifeState.Text = life ? "✔ Lifetime licence on this PC: " + string.Join(", ", Licence.LifeLicences) : " ";
            _lifeState.Visible = life;
            _lifeCopy.Visible = life;
            _lifeLink.Visible = !Licence.DevMode && !(Licence.LifeLicences.Contains("G1000") && Licence.LifeLicences.Contains("A320"));
            ResumeLayout(true);
        }
    }
}
