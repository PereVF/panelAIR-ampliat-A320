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
    /// <summary>(Pere 2026-12-30) El cable USB del tàctil de la pantalla panelAIR (xip VID 0x0457 / PID 0x0819). No és un xip
    /// només nostre: serveix per avisar que el cable no hi és, no per saber si la pantalla és de panelAIR.</summary>
    internal static class TouchUsb
    {
        public const string NotConnected = "The panelAIR screen's USB cable is not connected. Connect it and press Start again.";
        public static bool Connected()
        {
            try { return DeviceList.Local.GetHidDevices(0x0457, 0x0819).Any(); }
            catch { return true; }   // (si no es pot mirar, no es molesta)
        }
    }

    internal static class RotairHw
    {
        static readonly (int pid, string name)[] Models =
        {
            (0x128F, "rotAIR Type-1 GC"), (0x1290, "rotAIR Type-1 ANA"),
            (0x13E3, "rotAIR Type-2 GC"), (0x13E4, "rotAIR Type-2 ANA"), (0x13E5, "rotAIR Type-2 GC AM"),
            // pulsAIR: mateixos PID que l'SFSmonitor (DeviceCommands.cs)
            (0x14CA, "pulsAIR Type-1"), (0x14CB, "pulsAIR Type-2"),
        };
        /// <summary>Tots els rotAIR / pulsAIR connectats ("rotAIR Type-1 GC, 2 × pulsAIR Type-2 and ..."), o null si no n'hi ha cap.
        /// (Pere 2026-12-30) abans només deia el primer que trobava.</summary>
        public static string? Connected()
        {
            var found = new List<string>();
            try
            {
                foreach (var (pid, name) in Models)
                {
                    int n = DeviceList.Local.GetHidDevices(0x16D0, pid).Count();   // (1 entrada per aparell, comprovat amb 4 connectats)
                    if (n > 0) found.Add(n > 1 ? $"{n} × {name}" : name);
                }
            }
            catch { }
            if (found.Count == 0) return null;
            return found.Count == 1 ? found[0] : string.Join(", ", found.Take(found.Count - 1)) + " and " + found[^1];
        }
    }

    /// <summary>
    /// (Pere 2026-12-25, plug &amp; fly; 2026-12-29 pas a pas) Guia del primer cop. Un pas cada vegada ("Step 2 of 5"), cadascun
    /// amb el seu botó i "Skip". Fa sol el que es pot fer sol (gestos de Windows, SFS Link, SFSmonitor si hi ha un rotAIR o
    /// pulsAIR, la pantalla al seu lloc i al 200 %) i guia el que necessita el dit (el tàctil). Només hi surten els passos que
    /// falten. El Setup Wizard es queda a l'AUX per refer qualsevol pas.
    /// En DEMO perquè falta la llicència (hi ha la pantalla 4K): primer la tria "Try DEMO (10 minutes)" / "Full version";
    /// en activar un codi l'app es torna a obrir en mode complet i la guia hi continua.
    /// Ordre: primer el que no tanca res (gestos, SFS Link, SFSmonitor), després el tàctil (cal tocar la pantalla) i al
    /// final la pantalla (canviar l'escala obliga a tornar a obrir l'app).
    /// </summary>
    public class ReadyToFlyForm : Form
    {
        static readonly Color Orange = Color.FromArgb(235, 91, 37), Ink = Color.FromArgb(22, 32, 42), Grey = Color.FromArgb(102, 114, 127),
                              Green = Color.FromArgb(30, 140, 60), Red = Color.FromArgb(190, 40, 40), Line = Color.FromArgb(200, 205, 212);
        const int RowW = 620;

        sealed class Step
        {
            public string Name = "", Need = "", Note = "", Action = "", Devices = "", Info = "";   // (Info: text en negre quan Run torna "")
            public string _unused = "";   // (Devices: "DETECTED DEVICES:" i la llista)
            public bool Italic, Notice;   // (Notice: només un avís amb OK, sense Skip ni casella)
            public string Result = "";    // (Pere 2026-12-30) què s'ha fet, en verd; després el client prem Next
            public bool Finished;
            public Func<bool> IsDone = () => false;
            public Func<Task<string?>> Run = () => Task.FromResult<string?>(null);   // (null = bé; si no, el text de l'error)
            public Control Page = null!;
            public Label Error = null!;
            public Button ActionBtn = null!, SkipBtn = null!;
            public CheckBox Dismiss = null!;   // "Don't show this step again" (només compta en fer Skip)
        }

        readonly List<Step> _steps = new();
        readonly List<Step> _skipped = new();
        readonly List<string> _restartSims = new();   // simuladors oberts mentre s'hi instal·lava l'SFS Link
        readonly FlowLayoutPanel _page;
        readonly Form? _app;
        readonly bool _demo;   // (Pere 2026-12-29) en DEMO perquè falta la llicència: primer, DEMO o versió completa
        List<Step> _todo = new();
        int _index = -1;       // (-1 = pàgina de la tria DEMO / versió completa)
        bool _busy;
        /// <summary>(Pere 2026-12-29) L'escala de la pantalla ha canviat: l'app ja s'ha tornat a obrir (Program.cs no l'obre).</summary>
        public bool Restarting { get; private set; }
        readonly bool _resumed;
        Control? _choicePage, _donePage;
        Label _doneTitle = null!, _doneBody = null!, _doneRestart = null!;
        Button _doneClose = null!;

        public ReadyToFlyForm(Form? app, bool demo = false)
        {
            _app = app;
            _demo = demo;
            // (Pere 2026-12-30) torna de l'eina de Windows del tàctil (l'app s'havia tancat): només falta tocar la pantalla
            if (!demo && AppSettings.Instance.GuideResume)
            {
                _resumed = true;
                AppSettings.Instance.GuideResume = false;
                AppSettings.Instance.Save();
            }
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "panelAIR App";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = app == null;   // (abans d'obrir l'app, Program.cs: a la barra de tasques)
            BackColor = Color.White;
            LicenceForm.CenterOn4K(this);
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(40);
            TopMost = true;

            _page = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, MinimumSize = new Size(RowW, 0) };
            Controls.Add(_page);
            BuildSteps();
            FormClosing += (s, e) => { if (_busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
            // (Pere 2026-12-30) abans, el primer toc del dit passava sol al pas següent i el clic del mateix toc queia sobre el
            // botó de la pàgina nova (p. ex. Apply de la pantalla). Ara el pas del tàctil s'acaba amb el seu botó (Run).

            // (Pere 2026-12-29) totes les pàgines es fan ara, visibles, i s'amaguen a Load: Windows només escala bé (DPI) la
            // lletra dels controls que es veuen quan es crea la finestra (les pàgines fetes després sortien més petites)
            SuspendLayout();
            if (_demo) BuildChoice();
            else
            {
                // (Pere 2026-12-30) els passos per fer, menys els marcats amb "Don't show this step again"
                var dismissed = AppSettings.Instance.GuideDismissed ?? new List<string>();
                _todo = _steps.Where(s => !s.IsDone() && !dismissed.Contains(s.Name)).ToList(); _index = 0;
                // (en tornar de l'eina del tàctil, els passos d'abans del tàctil ja s'han vist en aquesta tanda)
                if (_resumed && _steps.FirstOrDefault(x => x.Name == "Touch screen") is Step t)
                    _todo.RemoveAll(x => _steps.IndexOf(x) < _steps.IndexOf(t));
                foreach (var s in _todo) BuildStepPage(s);
            }
            BuildDone();
            ResumeLayout(true);
            Load += (s, e) => { if (_demo) Go(_choicePage!); else ShowPage(); };
        }

        Step? Current => _index >= 0 && _index < _todo.Count ? _todo[_index] : null;

        /// <summary>Hi ha algun pas per fer (si no, Program.cs no ensenya la guia).</summary>
        public bool HasSteps => _todo.Count > 0;

        void BuildSteps()
        {
            // (Pere 2026-12-30) Els 6 passos del Setup Wizard. Primer la pantalla (al 150 % la lletra és massa petita per
            // llegir-la bé), després el tàctil (a partir d'aquí ja es fa tot amb el dit). Els que no toquen no surten
            // (SFSmonitor sense rotAIR / pulsAIR, SFS Link sense MSFS, TBM 930 sense MSFS 2020).
            // Cada pas, en acabar bé, diu en verd què ha fet i el client prem Next.

            // 1. Tàctil: l'eina de Windows "toca aquesta pantalla" (MultiDigiMon -touch). L'app es tanca: res no ha de tapar
            //    els missatges de Windows. En tornar-la a obrir, la guia continua aquí: "Confirm" amb el dit a la pantalla.
            //    Si el dit ja funciona (es prem Start amb el dit), el pas queda fet sense tancar res.
            _steps.Add(new Step
            {
                Name = "Touch screen", Need = "Required", Action = _resumed ? "Confirm" : "Start",
                Note = _resumed ? "Press Confirm with your finger on the panelAIR screen."
                    : "panelAIR App will close and Windows' touch setup will open. Follow the Windows instructions: panelAIR App will open again by itself.",
                IsDone = () => AppSettings.Instance.TouchScreenConfigured,
                Result = "Touch screen configured: panelAIR App responds to your finger.",
                Run = async () =>
                {
                    // (el toc del dit arriba abans que el clic: TouchDetector ja l'ha marcat)
                    if (AppSettings.Instance.TouchScreenConfigured) return null;
                    if (_resumed) return "Press Confirm with your finger on the panelAIR screen. If the screen doesn't respond, close panelAIR App and open it again to repeat the touch setup.";
                    return await RunTouch();
                }
            });

            // 2. SFSmonitor (només si hi ha un rotAIR o pulsAIR connectat)
            // (Pere 2026-12-30) si ja és en aquest PC (obert, o instal·lat abans per l'app), es fa servir aquell i el pas ja
            // està fet. Abans es tornava a baixar; amb l'SFSmonitor obert no es podia sobreescriure i deia "No internet".
            if (RotairHw.Connected() is string hw)
            {
                Step mon = null!;
                mon = new Step
                {
                    Name = "SFSmonitor", Devices = hw, Action = "Install", Italic = true,
                    Note = "SFSmonitor is a small plugin that connects rotAIR / pulsAIR to MSFS.",
                    IsDone = SfsMonitorReady,
                    Result = "SFSmonitor installed and started. Its window is on your main screen.",
                    Run = async () =>
                    {
                        if (SfsMonitorReady()) { mon.Result = "SFSmonitor is already installed on this PC."; return null; }
                        string? exe;
                        try { exe = await SfsMonitorInstaller.InstallAsync(); }
                        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException || ex is TaskCanceledException) { return "No internet connection. Try again later."; }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return "SFSmonitor could not be installed: close SFSmonitor and press Install again."; }
                        catch { return "It could not be installed. Please try again."; }
                        if (exe == null) return "It could not be installed. Please try again.";
                        UseSfsMonitor(exe);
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
                };
                _steps.Add(mon);
            }

            // 3. SFS Link (només si hi ha algun MSFS al PC)
            var sims = MsfsInstallDetector.DetectAll();
            if (sims.Count > 0)
            {
                Step link = null!;
                link = new Step
                {
                    Name = "SFS Link", Need = "Required for MSFS", Action = "Install",
                    Note = "panelAIR App needs SFS Link to work with Microsoft Flight Simulator.",
                    IsDone = SfsLinkUpdate.AllInstalled,
                    Run = async () =>
                    {
                        var p = await SfsLinkUpdate.GetPackageAsync(true);
                        if (p == null) return "No internet connection. Try again later.";
                        var done = new List<string>();
                        var open = new List<string>();
                        foreach (var it in SfsLinkUpdate.Scan(p).Where(i => i.State != SfsLinkState.Ok))
                        {
                            try { await Task.Run(() => SfsLinkUpdate.Install(it.Folder, p)); }
                            catch (Exception ex)
                            {
                                return it.SimRunning ? $"Please close {it.Name} and press the button again."
                                    : ex is UnauthorizedAccessException ? "Windows didn't allow writing to the Community folder."
                                    : "It could not be installed. Please try again.";
                            }
                            done.Add(it.Name);
                            // (Pere 2026-12-30) el simulador obert no veu el link nou fins que es reinicia: es diu aquí mateix
                            // i també a la pàgina final
                            if (it.SimRunning) { open.Add(it.Name); if (!_restartSims.Contains(it.Name)) _restartSims.Add(it.Name); }
                        }
                        link.Result = done.Count == 0 ? "SFS Link is already installed."
                            : "SFS Link installed in " + string.Join(" and ", done) + "."
                              + (open.Count == 0 ? "" : "\n" + string.Join(" and ", open) + (open.Count == 1 ? " is" : " are") + " open: restart " + (open.Count == 1 ? "it" : "them") + " to use SFS Link.");
                        return null;
                    }
                };
                _steps.Add(link);
            }

            // 4. Gestos de Windows (lliscar des de la vora obre menús de Windows: la roda del trim és a la vora)
            _steps.Add(new Step
            {
                Name = "Windows edge gestures", Need = "Recommended", Action = "Turn them off",
                Note = "Swiping from the screen edge opens Windows menus. panelAIR App turns this off, so your fingers only move the panel.",
                IsDone = () => EdgeSwipeConfig.IsDisabled() == true,
                Result = "Windows edge gestures turned off.",
                Run = async () =>
                {
                    bool ok = await Task.Run(EdgeSwipeConfig.Disable);
                    if (!ok) return "Windows didn't allow the change.";
                    EdgeSwipeConfig.ApplyImmediately();
                    return null;
                }
            });

            // 5. TBM 930 (només si hi ha l'MSFS 2020): el mod de les LVARs, que es baixa de flightsim.to
            //    (Pere 2026-12-30) només un avís: la guia no l'instal·la. Els detalls són a la targeta del Setup Wizard.
            //    La majoria vola l'A320 i no li interessa: surt un cop i, amb OK, ja no surt més.
            if (sims.Any(i => i.Label.StartsWith("MSFS 2020")))
                _steps.Add(new Step
                {
                    Name = "TBM 930 LVARs", Need = "Only if you fly the TBM 930 in MSFS 2020", Action = "OK", Notice = true,
                    Note = "The TBM 930 in MSFS 2020 needs a free add-on. You'll find the details in ⚙ › SETUP WIZARD.",
                    IsDone = ConfigurationForm.Tbm930LvarsInstalled,
                    Run = () =>
                    {
                        if (!AppSettings.Instance.GuideDismissed.Contains("TBM 930 LVARs"))
                        {
                            AppSettings.Instance.GuideDismissed.Add("TBM 930 LVARs");
                            AppSettings.Instance.Save();
                        }
                        return Task.FromResult<string?>(null);
                    }
                });

            // 0. Pantalla (va la primera, Insert(0)): al seu lloc i al 200 %, a la configuració de pantalla de Windows (Pere
            //    2026-12-30: el menú de Windows, no uns botons propis). Primer "Open Display Settings"; després "Continue"
            //    (fet si la 4K és al 200 %).
            bool opened = false;
            Step screen = null!;
            screen = new Step
            {
                Name = "Screen position", Need = "Recommended", Action = "Open Display Settings",
                // (Pere 2026-12-30) text curt: només les dues coses a fer
                Note = "In Windows Display Settings:\n•  Drag the panelAIR screen to where it really is next to your main screen.\n•  Set its Scale to 200 %.",
                Info = "Windows Display Settings is open on your main screen. When you're done, press Continue.",
                IsDone = ScreenDone,
                Result = "The panelAIR screen is set to 200 %.",
                Run = () =>
                {
                    if (!opened)
                    {
                        try { Process.Start(new ProcessStartInfo { FileName = "ms-settings:display", UseShellExecute = true }); }
                        catch { return Task.FromResult<string?>("Windows Display Settings could not be opened."); }
                        opened = true;
                        screen.Action = "Continue";
                        return Task.FromResult<string?>("");   // ("": no és cap error, però el pas encara no s'acaba)
                    }
                    return Task.FromResult<string?>(ScreenDone() ? null : "Set the Scale of the panelAIR screen to 200 % in Windows Display Settings, then press Continue.");
                }
            };
            _steps.Insert(0, screen);
        }

        // ── Pàgines ──

        Label Small(string text, Color c, int bottom = 8) => new() { Text = text, Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = c, AutoSize = true, Margin = new Padding(0, 0, 0, bottom) };
        Label Title(string text) => new() { Text = text, Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = Ink, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 0, 0, 12) };
        Label Body(string text, bool italic = false, int bottom = 20) => new() { Text = text, Font = new Font("Segoe UI", 11.5f, italic ? FontStyle.Italic : FontStyle.Regular), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 0, 0, bottom) };

        Button Big(string text, bool primary, int w = 300)
        {
            var b = new Button { Text = text, Size = new Size(w, 52), FlatStyle = FlatStyle.Flat, BackColor = primary ? Orange : Color.White, ForeColor = primary ? Color.White : Ink, Font = new Font("Segoe UI", primary ? 13f : 11.5f, primary ? FontStyle.Bold : FontStyle.Regular), Margin = new Padding(0, 0, 14, 0) };
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Line;
            return b;
        }

        FlowLayoutPanel NewPage()
        {
            var pg = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, MinimumSize = new Size(RowW, 0) };
            _page.Controls.Add(pg);
            return pg;
        }

        /// <summary>Ensenya una pàgina (les altres s'amaguen) i en posa els botons d'Enter i Esc.</summary>
        void Go(Control page, IButtonControl? accept = null, IButtonControl? cancel = null)
        {
            SuspendLayout();
            foreach (Control c in _page.Controls) c.Visible = c == page;
            AcceptButton = accept; CancelButton = cancel;
            ResumeLayout(true);
        }

        /// <summary>DEMO sense llicència: a dalt, provar la DEMO; a sota, la versió completa (posar el codi).</summary>
        void BuildChoice()
        {
            var pg = NewPage();
            _choicePage = pg;
            pg.Controls.Add(Small("PANELAIR APP", Orange));
            pg.Controls.Add(Title("Welcome to panelAIR App"));
            pg.Controls.Add(Body("How do you want to start?", bottom: 24));

            var demo = Big("Try DEMO (10 minutes)", primary: false, w: RowW);
            demo.Margin = new Padding(0, 0, 0, 6);
            demo.Click += (s, e) => Close();
            pg.Controls.Add(demo);
            pg.Controls.Add(Body("Explore panelAIR App in a window, without a licence.", italic: true, bottom: 26));

            var full = Big("Full version: enter your licence code", primary: true, w: RowW);
            full.Margin = new Padding(0, 0, 0, 6);
            full.Click += (s, e) =>
            {
                // (per la finestra de l'app: en activar-ne una, l'app es torna a obrir en mode complet en tancar-la)
                if (_app is frmMain m) m.OpenLicenceForm(this);
                else { using var f = new LicenceForm(); f.ShowDialog(this); if (panelAIR1000.Licence.Any) Close(); }   // (Program.cs continua en mode complet)
            };
            pg.Controls.Add(full);
            pg.Controls.Add(Body("Your licence codes (G1000, A320) are in the e-mail of your order.", italic: true, bottom: 0));
        }

        void BuildStepPage(Step s)
        {
            var pg = NewPage();
            s.Page = pg;
            pg.Controls.Add(Small($"STEP {_todo.IndexOf(s) + 1} OF {_todo.Count}", Orange));
            pg.Controls.Add(Title(s.Name));
            if (s.Need != "") pg.Controls.Add(new Label { Text = s.Need, Font = new Font("Segoe UI", 10f), ForeColor = Grey, AutoSize = true, Margin = new Padding(0, 0, 0, 10) });
            if (s.Devices != "")   // (Pere 2026-12-30) un títol petit i, a sota, la llista
            {
                pg.Controls.Add(new Label { Text = "DETECTED DEVICES:", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Grey, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
                pg.Controls.Add(new Label { Text = s.Devices, Font = new Font("Segoe UI", 11f), ForeColor = Ink, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 0, 0, 12) });
            }
            pg.Controls.Add(Body(s.Note, s.Italic));
            // (l'error es crea amb un text, visible, perquè s'escali bé; es buida a Load)
            s.Error = new Label { Text = " ", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Red, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 0, 0, 14) };
            pg.Controls.Add(s.Error);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
            s.ActionBtn = Big(s.Action, primary: true, w: 240);
            s.ActionBtn.Click += async (o, e) => await RunCurrent();
            s.SkipBtn = Big("Skip", primary: false, w: 140);
            s.SkipBtn.Click += (o, e) =>
            {
                if (_busy) return;
                _skipped.Add(s);
                // (Pere 2026-12-30) "Don't show this step again": aquest pas ja no surt més a la guia (sí al Setup Wizard)
                if (s.Dismiss.Checked && !AppSettings.Instance.GuideDismissed.Contains(s.Name))
                {
                    AppSettings.Instance.GuideDismissed.Add(s.Name);
                    AppSettings.Instance.Save();
                }
                Next();
            };
            buttons.Controls.Add(s.ActionBtn);
            // (Pere 2026-12-30) Skip i la casella, un conjunt: la casella just a sota de Skip (només compta en fer Skip)
            s.Dismiss = new CheckBox { Text = "Don't show this step again", Font = new Font("Segoe UI", 9.5f), ForeColor = Ink, AutoSize = true, Margin = new Padding(2, 6, 0, 0) };
            if (s.Notice) { pg.Controls.Add(buttons); return; }
            var skipSet = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0) };
            s.SkipBtn.Margin = new Padding(0);
            skipSet.Controls.Add(s.SkipBtn);
            skipSet.Controls.Add(s.Dismiss);
            buttons.Controls.Add(skipSet);
            pg.Controls.Add(buttons);
            pg.Controls.Add(new Label { Text = "You can do any step later: ⚙ › SETUP WIZARD.", Font = new Font("Segoe UI", 9.5f, FontStyle.Italic), ForeColor = Grey, AutoSize = true, MaximumSize = new Size(RowW, 0), Margin = new Padding(0, 8, 0, 0) });
        }

        void BuildDone()
        {
            var pg = NewPage();
            _donePage = pg;
            pg.Controls.Add(Small("PANELAIR APP", Orange));
            _doneTitle = Title("You're ready to fly");
            pg.Controls.Add(_doneTitle);
            _doneBody = Body("Everything is set up. Enjoy your flight!");
            pg.Controls.Add(_doneBody);
            _doneRestart = Body("The panelAIR screen has changed. panelAIR App will restart now.", bottom: 0);
            pg.Controls.Add(_doneRestart);
            _doneClose = Big("Close", primary: true, w: 160);
            _doneClose.Click += (s, e) => Close();
            pg.Controls.Add(_doneClose);
        }

        void ShowPage()
        {
            if (Current is not Step s) { ShowDone(); return; }
            // (Pere 2026-12-30) al pas del tàctil, si el cable USB no hi és, ja es diu abans de prémer Start
            bool noUsb = s.Name == "Touch screen" && !TouchUsb.Connected();
            s.Error.ForeColor = Red; s.Error.Text = noUsb ? TouchUsb.NotConnected : ""; s.Error.Visible = noUsb;
            Go(s.Page, s.ActionBtn, null);
        }

        void ShowDone(bool restarting = false)
        {
            // (Pere 2026-12-30) "Everything is set up" només si de debò tot està fet: també compta el que no s'ha acabat
            var left = _todo.Where(x => !x.Notice && (_skipped.Contains(x) || !x.IsDone())).ToList();
            _doneTitle.Text = left.Count == 0 ? "You're ready to fly" : "Almost ready";
            _doneBody.Text = left.Count == 0 ? "Everything is set up. Enjoy your flight!"
                : "Not done yet: " + string.Join(", ", left.Select(x => x.Name)) + ". You can do them later: ⚙ › SETUP WIZARD.";
            if (_restartSims.Count > 0) _doneBody.Text += "\n\nRestart " + string.Join(" and ", _restartSims) + " to use SFS Link.";
            _doneRestart.Visible = restarting;
            _doneClose.Visible = !restarting;
            Go(_donePage!, restarting ? null : _doneClose, restarting ? null : _doneClose);
        }

        void Next() { _index++; ShowPage(); }

        async Task RunCurrent()
        {
            if (_busy || Current is not Step s) return;
            if (s.Finished) { Next(); return; }   // (ja ha dit en verd què ha fet: el botó és Next)
            _busy = true;
            s.ActionBtn.Enabled = s.SkipBtn.Enabled = false;
            s.ActionBtn.Text = "Working…";
            s.Error.Visible = false;
            string? err;
            try { err = await s.Run(); } catch { err = "Something went wrong. Please try again."; }
            _busy = false;
            if (IsDisposed || Restarting) return;
            s.ActionBtn.Text = s.Action; s.ActionBtn.Enabled = s.SkipBtn.Enabled = true;   // (Action pot canviar: "Continue")
            // ("": el pas continua obert, sense error; si té Info, es diu en negre)
            if (err == "") { s.Error.ForeColor = Ink; s.Error.Text = s.Info; s.Error.Visible = s.Info != ""; return; }
            s.Error.ForeColor = Red;
            if (err != null) { s.Error.Text = err; s.Error.Visible = true; return; }
            // (la pantalla ja no torna a obrir l'app: la guia surt abans d'obrir-la, i l'app s'obre ja amb l'escala nova)
            if (s.Notice) { Next(); return; }
            // (Pere 2026-12-30) sempre es diu què s'ha fet, i el client prem Next
            s.Finished = true;
            s.Error.ForeColor = Green;
            s.Error.Text = "✔ " + (s.Result != "" ? s.Result : "Done.");
            s.Error.Visible = true;
            s.ActionBtn.Text = "Next";
            s.SkipBtn.Visible = false;
            s.Dismiss.Visible = false;
            s.ActionBtn.Focus();
        }

        static bool ScreenDone()
        {
            var sc = DisplaySetup.Panel4K();
            return sc != null && DisplaySetup.CurrentScale(sc) >= 200;
        }

        /// <summary>SFSmonitor a punt: el de la configuració existeix, o n'hi ha un en aquest PC (Pere 2026-12-30), que es fa servir.</summary>
        static bool SfsMonitorReady()
        {
            var cur = AppSettings.Instance.SfsMonitorPath;
            if (!string.IsNullOrWhiteSpace(cur) && File.Exists(cur)) return true;
            if (SfsMonitorInstaller.FindInstalled() is not string exe) return false;
            UseSfsMonitor(exe);
            return true;
        }

        static void UseSfsMonitor(string exe)
        {
            AppSettings.Instance.SfsMonitorPath = exe;
            AppSettings.Instance.SfsMonitorAutoLaunch = true;
            AppSettings.Instance.Save();
        }

        async Task<string?> RunTouch()
        {
            if (!TouchUsb.Connected()) return TouchUsb.NotConnected;
            // (Pere 2026-12-30) com feia el Setup Wizard: l'app es tanca del tot perquè res no tapi els missatges de Windows a
            // les pantalles; en tornar-la a obrir, la guia continua (GuideResume) i el tàctil queda fet amb el primer toc.
            // Primer es tanca la guia i després (Program.cs, StartTouchTool) s'obre l'eina de Windows: si s'obria abans, la
            // guia es quedava a sobre ("Working…") tapant-la.
            AppSettings.Instance.GuideResume = true;
            AppSettings.Instance.Save();
            LaunchTouchTool = true;
            Restarting = true;   // (Program.cs no obre l'app)
            Hide();
            if (_app == null) Close(); else { StartTouchTool(); Application.Exit(); }
            await Task.CompletedTask;
            return null;
        }

        /// <summary>La guia s'ha tancat per obrir l'eina de Windows del tàctil (Program.cs la crida quan ja no es veu res de l'app).</summary>
        public bool LaunchTouchTool { get; private set; }

        /// <summary>Obre l'eina de Windows "toca aquesta pantalla" (MultiDigiMon -touch), sense esperar-la.</summary>
        public static void StartTouchTool()
        {
            // (Pere 2026-12-30, mirada de principiant) quan l'eina de Windows es tanca, l'app es torna a obrir sola: un client
            // nou no sabria que l'ha d'obrir ell. Mentrestant no es veu res de l'app (aquest procés només espera).
            try { Process.Start(new ProcessStartInfo { FileName = Path.Combine(Environment.SystemDirectory, "MultiDigiMon.exe"), Arguments = "-touch", UseShellExecute = true }); }
            catch { return; }
            var until = DateTime.UtcNow.AddMinutes(20);
            System.Threading.Thread.Sleep(2000);
            while (DateTime.UtcNow < until && Process.GetProcessesByName("MultiDigiMon").Length > 0) System.Threading.Thread.Sleep(500);
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory }); } catch { }
        }
    }
}
