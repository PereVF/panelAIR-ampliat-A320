using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HidSharp;

namespace SimConnect3
{
    /// <summary>Mòduls rotAIR / pulsAIR connectats (VID 0x16D0): el nom del primer que es troba, o null.</summary>
    internal static class RotairHw
    {
        static readonly (int pid, string name)[] Models =
        {
            (0x128F, "rotAIR Type-1 GC"), (0x1290, "rotAIR Type-1 ANA"),
            (0x13E3, "rotAIR Type-2 GC"), (0x13E4, "rotAIR Type-2 ANA"), (0x13E5, "rotAIR Type-2 GC AM"),
            // pulsAIR: mateixos PID que l'SFSmonitor (DeviceCommands.cs)
            (0x14CA, "pulsAIR Type-1"), (0x14CB, "pulsAIR Type-2"),
        };
        public static string? Connected()
        {
            try
            {
                foreach (var (pid, name) in Models)
                    if (DeviceList.Local.GetHidDevices(0x16D0, pid).Any()) return name;
            }
            catch { }
            return null;
        }
    }

    /// <summary>
    /// (Pere 2026-12-25, plug &amp; fly) El primer cop que s'obre l'app en mode complet: una sola finestra que ho deixa tot a
    /// punt, com un mòbil nou, amb un sol botó. Fa sol el que es pot fer sol (gestos de Windows, SFS Link, SFSmonitor si
    /// hi ha un rotAIR o pulsAIR, la pantalla al seu lloc i al 200 %) i guia el que necessita el dit (el tàctil). El Setup Wizard es
    /// queda a l'AUX per refer qualsevol pas. Mateix estil que la finestra de l'SFS Link i la de llicències.
    /// Ordre: primer el que no tanca res (gestos, SFS Link, SFSmonitor), després el tàctil (cal tocar la pantalla) i al
    /// final la pantalla (canviar l'escala obliga a tornar a obrir l'app).
    /// </summary>
    public class ReadyToFlyForm : Form
    {
        static readonly Color Orange = Color.FromArgb(235, 91, 37), Ink = Color.FromArgb(22, 32, 42), Grey = Color.FromArgb(102, 114, 127),
                              Green = Color.FromArgb(30, 140, 60), Red = Color.FromArgb(190, 40, 40), RowBg = Color.FromArgb(245, 247, 249);
        const int RowW = 640;

        sealed class Step
        {
            public string Name = "", Need = "";
            public Func<bool> IsDone = () => false;
            public Func<Task<string?>> Run = () => Task.FromResult<string?>(null);   // (null = bé; si no, el text de l'error)
            public Label State = null!;
            public string? Error;
            public Control Row = null!;
            /// <summary>(2026-12-28) Pas que fa el client (no el "Set up everything"): text de l'estat quan està fet.</summary>
            public bool Manual;
            public Func<string>? DoneText;
        }

        readonly List<Step> _steps = new();
        readonly Label _title, _body;
        readonly Button _go, _later;
        readonly Form? _app;
        readonly bool _demo;   // (Pere 2026-12-29) en DEMO perquè falta la llicència: primer pas, el codi
        DisplaySetup.Side? _side;
        bool _busy;

        public ReadyToFlyForm(Form? app, bool demo = false)
        {
            _app = app;
            _demo = demo;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "panelAIR";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.White;
            LicenceForm.CenterOn4K(this);
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(40);
            TopMost = true;

            var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill };
            flow.Controls.Add(new Label { Text = "PANELAIR SETUP", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Orange, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
            _title = new Label { Text = "Let's get you ready to fly", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
            flow.Controls.Add(_title);
            _body = new Label
            {
                Text = "Press the button and panelAIR will set everything up for you. You'll only need to touch the panelAIR screen once.",
                Font = new Font("Segoe UI", 11f), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 0, 0, 20)
            };
            flow.Controls.Add(_body);

            BuildSteps();
            foreach (var s in _steps) flow.Controls.Add(s.Row);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Margin = new Padding(0, 22, 0, 0) };
            _go = new Button { Text = "Set up everything", Size = new Size(260, 52), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 13f, FontStyle.Bold), Margin = new Padding(0, 0, 14, 0) };
            _go.FlatAppearance.BorderSize = 0;
            _go.Click += async (s, e) => await RunAll();
            _later = new Button { Text = "Later", Size = new Size(140, 52), FlatStyle = FlatStyle.Flat, ForeColor = Ink, Font = new Font("Segoe UI", 11f), Margin = new Padding(0) };
            _later.Click += (s, e) => Close();
            if (_demo)
            {
                // (Pere 2026-12-29) client nou amb la pantalla però sense llicència: primer el codi; si no en té, DEMO
                _title.Text = "Welcome to panelAIR";
                _body.Text = "Start with your licence code: it's in the e-mail of your order. Press Enter a code below.\n"
                           + "No licence yet? Try panelAIR in DEMO mode for 10 minutes.";
                _later.Text = "Try DEMO (10 minutes)";
                _later.Size = new Size(250, 52);
            }
            buttons.Controls.Add(_go); buttons.Controls.Add(_later);
            flow.Controls.Add(buttons);
            flow.Controls.Add(new Label
            {
                Text = "You can redo any step later from the Setup Wizard (AUX screen).",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Italic), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 14, 0, 0)
            });
            Controls.Add(flow);
            CancelButton = _later;
            FormClosing += (s, e) => { if (_busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
            // (el tàctil queda fet amb el primer toc de veritat al panell)
            Action onTouch = () => { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(Refresh2)); };
            TouchDetector.TouchDetected += onTouch;
            FormClosed += (s, e) => TouchDetector.TouchDetected -= onTouch;
            Refresh2();
        }

        void BuildSteps()
        {
            // 0. (Pere 2026-12-28) Llicències: el client hi posa els codis del correu de la comanda (finestra de llicències).
            //    En mode complet ja n'hi ha alguna (sense cap, l'app és en DEMO); aquí pot activar l'altra.
            AddStep(new Step
            {
                Name = "Licences", Need = "Required",
                Manual = true,
                IsDone = () => panelAIR1000.Licence.Any,
                DoneText = () => "✔ " + string.Join(", ", panelAIR1000.Licence.Names.Where(n => n == "G1000" ? panelAIR1000.Licence.Ga : panelAIR1000.Licence.A320)),
            }, "Your licence codes are in the e-mail of your order (G1000, A320).", button: ("Enter a code", () =>
            {
                // (en DEMO, per la finestra de l'app: en activar-ne una, l'app es torna a obrir en mode complet en tancar-la)
                if (_demo && _app is frmMain m) { m.OpenLicenceForm(this); if (!IsDisposed) Refresh2(); return; }
                using var f = new LicenceForm();
                f.ShowDialog(this);
                Refresh2();
            }));

            // 1. Gestos de Windows (lliscar des de la vora obre menús de Windows: la roda del trim és a la vora)
            AddStep(new Step
            {
                Name = "Windows edge gestures", Need = "Recommended",
                IsDone = () => EdgeSwipeConfig.IsDisabled() == true,
                Run = async () =>
                {
                    bool ok = await Task.Run(EdgeSwipeConfig.Disable);
                    if (!ok) return "Windows didn't allow the change.";
                    EdgeSwipeConfig.ApplyImmediately();
                    return null;
                }
            }, "Swiping from the screen edge won't open Windows menus.");

            // 2. SFS Link (només si hi ha algun MSFS al PC)
            if (MsfsInstallDetector.DetectAll().Count > 0)
                AddStep(new Step
                {
                    Name = "SFS Link", Need = "Required for MSFS",
                    IsDone = SfsLinkUpdate.AllInstalled,
                    Run = async () =>
                    {
                        var p = await SfsLinkUpdate.GetPackageAsync(true);
                        if (p == null) return "No internet connection. Try again later.";
                        foreach (var it in SfsLinkUpdate.Scan(p).Where(i => i.State != SfsLinkState.Ok))
                        {
                            try { await Task.Run(() => SfsLinkUpdate.Install(it.Folder, p)); }
                            catch (Exception ex)
                            {
                                return it.SimRunning ? $"Please close {it.Name} and press the button again."
                                    : ex is UnauthorizedAccessException ? "Windows didn't allow writing to the Community folder."
                                    : "It could not be installed. Please try again.";
                            }
                        }
                        return null;
                    }
                }, "panelAIR App needs SFS Link to work with Microsoft Flight Simulator.");

            // 3. SFSmonitor (només si hi ha un rotAIR o pulsAIR connectat)
            if (RotairHw.Connected() is string hw)
                AddStep(new Step
                {
                    Name = "SFSmonitor", Need = hw + " detected",
                    IsDone = () => !string.IsNullOrWhiteSpace(AppSettings.Instance.SfsMonitorPath) && File.Exists(AppSettings.Instance.SfsMonitorPath),
                    Run = async () =>
                    {
                        string? exe;
                        try { exe = await SfsMonitorInstaller.InstallAsync(); }
                        catch { return "No internet connection. Try again later."; }
                        if (exe == null) return "It could not be installed. Please try again.";
                        AppSettings.Instance.SfsMonitorPath = exe;
                        AppSettings.Instance.SfsMonitorAutoLaunch = true;
                        AppSettings.Instance.Save();
                        try
                        {
                            if (!Process.GetProcesses().Any(x => x.ProcessName.StartsWith("SFSmonitor")))
                            {
                                var pr = Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true });
                                if (pr != null) ProcessWindowMover.MoveToPrimaryScreenWhenReady(pr);
                            }
                        }
                        catch { }
                        return null;
                    }
                }, "SFSmonitor is a small plugin that connects rotAIR / pulsAIR to MSFS.", italic: true);

            // 4. Tàctil: l'eina de Windows "toca aquesta pantalla" (MultiDigiMon -touch). L'app s'amaga mentre dura, perquè
            //    no tapi l'avís de Windows a la pantalla del panelAIR
            AddStep(new Step
            {
                Name = "Touch screen", Need = "Required",
                IsDone = () => AppSettings.Instance.TouchScreenConfigured,
                Run = RunTouch
            }, "When the screen turns white, touch the panelAIR screen. On other screens press Enter.");

            // 5. Pantalla: al seu lloc i al 200 %. Cal saber on és: el client ho tria aquí
            AddStep(new Step
            {
                Name = "Screen position and size", Need = "Recommended",
                IsDone = ScreenDone,
                Run = async () =>
                {
                    if (_side is DisplaySetup.Side side && !await Task.Run(() => DisplaySetup.Place(side)))
                        return OpenDisplaySettings("Windows didn't accept the change.");
                    if (!await Task.Run(DisplaySetup.SetScale200)) return OpenDisplaySettings("Windows didn't accept the change.");
                    return null;
                }
            }, "Where is the panelAIR screen, next to your main screen?", sidePicker: true);
        }

        static bool ScreenDone()
        {
            var sc = DisplaySetup.Panel4K();
            return sc != null && DisplaySetup.CurrentScale(sc) >= 200;
        }

        string OpenDisplaySettings(string why)
        {
            try { Process.Start(new ProcessStartInfo { FileName = "ms-settings:display", UseShellExecute = true }); } catch { }
            return why + " Windows Display Settings is open: set it there.";
        }

        async Task<string?> RunTouch()
        {
            bool appVisible = _app != null && _app.Visible;
            try
            {
                Hide();
                if (appVisible) _app!.Hide();
                var p = Process.Start(new ProcessStartInfo { FileName = Path.Combine(Environment.SystemDirectory, "MultiDigiMon.exe"), Arguments = "-touch", UseShellExecute = true });
                if (p == null) return "Windows' touch setup could not be opened.";
                await Task.Run(() => p.WaitForExit());
            }
            catch { return "Windows' touch setup could not be opened."; }
            finally
            {
                if (appVisible) _app!.Show();
                Show(); Activate();
            }
            // (es dona per fet quan arriba el primer toc de veritat al panell: TouchDetector)
            return AppSettings.Instance.TouchScreenConfigured ? null : "Touch the panelAIR screen to finish.";
        }

        void AddStep(Step s, string note, bool italic = false, bool sidePicker = false, (string text, Action click)? button = null)
        {
            var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(RowW, 0), MaximumSize = new Size(RowW, 0), BackColor = RowBg, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 0, 0, 6) };
            var top = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, MinimumSize = new Size(RowW - 32, 0), MaximumSize = new Size(RowW - 32, 0), Margin = new Padding(0) };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var name = new Label { Text = s.Name, Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, Margin = new Padding(0) };
            var need = new Label { Text = "  " + s.Need, Font = new Font("Segoe UI", 9.5f), ForeColor = Grey, AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
            var left = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Margin = new Padding(0) };
            left.Controls.Add(name); left.Controls.Add(need);
            s.State = new Label { Font = new Font("Segoe UI", 11f, FontStyle.Bold), AutoSize = true, MaximumSize = new Size(300, 0), TextAlign = ContentAlignment.TopRight, Anchor = AnchorStyles.Right, Margin = new Padding(0, 2, 0, 0) };
            top.Controls.Add(left, 0, 0); top.Controls.Add(s.State, 1, 0);
            box.Controls.Add(top);
            box.Controls.Add(new Label { Text = note, Font = new Font("Segoe UI", 10f, italic ? FontStyle.Italic : FontStyle.Regular), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(RowW - 32, 0), Margin = new Padding(0, 6, 0, 0) });
            if (button is (string bt, Action click))
            {
                var b = new Button { Text = bt, Size = new Size(160, 40), FlatStyle = FlatStyle.Flat, BackColor = Orange, ForeColor = Color.White, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 10, 0, 0) };
                b.FlatAppearance.BorderSize = 0;
                b.Click += (o, e) => { if (!_busy) click(); };
                box.Controls.Add(b);
            }
            if (sidePicker && !s.IsDone())
            {
                var picks = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
                var all = new List<Button>();
                foreach (var (side, label) in new[] { (DisplaySetup.Side.Left, "◀  Left"), (DisplaySetup.Side.Below, "▼  Below"), (DisplaySetup.Side.Right, "Right  ▶"), (DisplaySetup.Side.Above, "▲  Above") })
                {
                    var b = new Button { Text = label, Size = new Size(110, 40), FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Ink, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 0, 8, 0), Tag = side };
                    b.FlatAppearance.BorderColor = Color.FromArgb(200, 205, 212);
                    b.Click += (o, e) =>
                    {
                        _side = (DisplaySetup.Side)((Button)o!).Tag!;
                        foreach (var x in all) { bool on = x == o; x.BackColor = on ? Orange : Color.White; x.ForeColor = on ? Color.White : Ink; x.FlatAppearance.BorderColor = on ? Orange : Color.FromArgb(200, 205, 212); }
                    };
                    all.Add(b); picks.Controls.Add(b);
                }
                box.Controls.Add(picks);
            }
            s.Row = box;
            _steps.Add(s);
        }

        void SetState(Step s, string text, Color c) { s.State.Text = text; s.State.ForeColor = c; }

        void Refresh2()
        {
            foreach (var s in _steps)
            {
                if (_busy) break;
                if (s.IsDone()) { s.Error = null; SetState(s, s.DoneText?.Invoke() ?? "✔ Done", Green); }
                else if (s.Error != null) SetState(s, s.Error, Red);
                else SetState(s, "Not done", Grey);
            }
            if (_steps.All(s => s.IsDone()))
            {
                _title.Text = "You're ready to fly";
                _body.Text = "Everything is set up. Enjoy your flight!";
                _go.Visible = false;
                _later.Text = "Close";
            }
        }

        async Task RunAll()
        {
            if (_busy) return;
            _busy = true; _go.Enabled = false; _later.Enabled = false;
            bool restart = false;
            try
            {
                foreach (var s in _steps)
                {
                    if (s.IsDone()) { SetState(s, s.DoneText?.Invoke() ?? "✔ Done", Green); continue; }
                    if (s.Manual) continue;   // (el fa el client: botó de la seva fila)
                    bool screen = s.Name.StartsWith("Screen");
                    SetState(s, "Working…", Orange);
                    string? err;
                    try { err = await s.Run(); } catch { err = "Something went wrong. Please try again."; }
                    s.Error = err;
                    if (err == null) { SetState(s, "✔ Done", Green); if (screen) restart = true; }
                    else SetState(s, err, Red);
                }
            }
            finally { _busy = false; _go.Enabled = true; _later.Enabled = true; }
            Refresh2();
            if (restart)
            {
                // (l'escala nova de la pantalla 4K: l'app es torna a obrir per dibuixar-se bé)
                _body.Text = "The panelAIR screen has changed. panelAIR will restart now.";
                await Task.Delay(2500);
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false }); } catch { }
                Application.Exit();
            }
        }
    }
}
