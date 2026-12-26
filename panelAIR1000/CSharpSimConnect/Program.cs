namespace SimConnect3
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // (Pere 2026-12-24) mateix format de números i de text a tots els ordinadors del món, sigui quina sigui la
            // configuració regional de Windows: punt decimal (29.92, no 29,92) i majúscules / minúscules sense regles
            // d'idioma (en turc "FENIX".ToLower() no dona "fenix"). L'idioma dels diàlegs de Windows no canvia.
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = ic;
            System.Globalization.CultureInfo.CurrentCulture = ic;

            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
#if PANELAIR_LICTEST
            // (versió de proves) dibuixa la finestra del plug & fly en una imatge, sense mostrar-la, i surt
            var rr = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--render-ready="));
            if (rr != null)
            {
                using var f = new ReadyToFlyForm(null) { ShowInTaskbar = false };
                _ = f.Handle;
                var ch = typeof(Control).GetMethod("CreateHandle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                void mk(Control c) { foreach (Control k in c.Controls) { if (!k.IsHandleCreated) ch.Invoke(k, null); mk(k); } }
                mk(f); f.PerformLayout();
                using var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
                bmp.Save(rr.Substring("--render-ready=".Length));
                return;
            }
            // (versió de proves) dibuixa el rètol d'un forat buit, normal i "window detected", en una imatge
            var rp = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--render-pophint="));
            if (rp != null)
            {
                using var bmp = new Bitmap(860, 340);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    g.Clear(Color.DimGray);
                    new panelAIR1000.PopHint(1, "PFD", "POP-OUT REQUIRED", "RIGHT ALT + CLICK PFD", true).Draw(g, new RectangleF(10, 10, 410, 320));
                    new panelAIR1000.PopHint(1, "PFD", "WINDOW DETECTED", "PLEASE WAIT...", true, Detected: true).Draw(g, new RectangleF(440, 10, 410, 320));
                }
                bmp.Save(rp.Substring("--render-pophint=".Length));
                return;
            }
            // (versió de proves) instal·la l'SFSmonitor com ho fa el plug & fly, sense finestres, i escriu el resultat
            var ts = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--test-sfsmonitor="));
            if (ts != null)
            {
                string res;
                try { res = "OK " + (SfsMonitorInstaller.InstallAsync().GetAwaiter().GetResult() ?? "(no exe)"); }
                catch (Exception ex) { res = "ERROR " + ex; }
                File.WriteAllText(ts.Substring("--test-sfsmonitor=".Length), res);
                return;
            }
#endif
            TouchDetector.Install();

            bool has4K = Screen.AllScreens.Any(s => s.Bounds.Width == 3840 && s.Bounds.Height == 2160);

            bool hasMonitor = false;
            // La pantalla panelAIR real reporta com a RTK2775 (confirmat 2026-10-18 amb WMI al
            // mateix hardware físic en 3 PC's diferents). XMI3446 ("Mi Monitor") NO és el panell
            // panelAIR — és un monitor normal que Pere té al seu escriptori, no relacionat.
            // 2026-11-27 (Pere): també RTK1B1A ("RTK UHD HDR"), un altre model de pantalla del panell panelAIR
            using (var searcher = new System.Management.ManagementObjectSearcher(
                @"SELECT * FROM Win32_PnPEntity WHERE (DeviceID LIKE '%RTK2775%' OR DeviceID LIKE '%RTK1B1A%') AND ConfigManagerErrorCode = 0"))
            {
                hasMonitor = searcher.Get().Count > 0;
            }

            // Si la pantalla 4K connectada no és la nostra (Xiaomi), ja sabem del cert que no té
            // panelAIR — mode demo directe (finestra a escala), encara que per casualitat es detecti
            // un xip tàctil (VID_0457/PID_0819, no exclusiu nostre). També mode demo si, per qualsevol
            // motiu, no hi ha cap pantalla 4K real (evita petar el codi que dona per fet que n'hi ha una).
            // (Pere 2026-12-25) No hi ha cap altra comprovació: ni el tàctil ni el rotAIR decideixen el mode.
            frmMain.IsDemoMode = !hasMonitor || !has4K;
            // PROVISIONAL (2026-11-27, Pere): l'app s'ha tornat a obrir sola perquè en mode DEMO ha detectat un A320
            // (FlyByWire, Fenix o ToLiss): mode complet, sense benvinguda (veure frmMain.MaybeLeaveDemoForA320)
            bool a320Full = Environment.GetCommandLineArgs().Contains(frmMain.A320FullArg) && has4K;
            if (a320Full) { frmMain.IsDemoMode = false; frmMain.A320ForcedFull = true; }
            try
            {
                System.IO.File.AppendAllText("panelAIR_App_crash.txt",
                    $"\r\n[STARTUP {DateTime.Now:HH:mm:ss}] has4K={has4K} hasMonitor={hasMonitor} a320Full={a320Full} demo={frmMain.IsDemoMode} screens="
                    + string.Join(";", Screen.AllScreens.Select(sc => $"{sc.DeviceName} {sc.Bounds.Width}x{sc.Bounds.Height}")));
            }
            catch { }

            // Llicències G1000 (G1000 + TBM 930) i A320 (des del 2026-12-24; abans GA-1000 i MAIN-32). Primer l'última resposta guardada; si no n'obre cap, es
            // pregunta a la web (pot ser que la guardada sigui massa vella). (Pere 2026-12-23) Sense cap de les dues, encara
            // que hi hagi la pantalla 4K de SFS, l'app entra en mode DEMO (finestra, 10 minuts); la finestra de llicències
            // només s'obre amb ⚙ › LICENCE i, en activar-ne una, l'app es torna a obrir en mode complet.
            panelAIR1000.Licence.Init();
            if (!frmMain.IsDemoMode && !panelAIR1000.Licence.Any)
            {
                try { panelAIR1000.Licence.RefreshAsync().Wait(TimeSpan.FromSeconds(20)); } catch { }
                if (!panelAIR1000.Licence.Any)
                {
                    frmMain.IsDemoMode = true;
                    frmMain.DemoNoLicence = true;
                    frmMain.A320ForcedFull = false;
                    a320Full = false;
                }
            }
            panelAIR1000.Licence.StartBackgroundChecks();
            panelAIR1000.Licence.Demo = frmMain.IsDemoMode;   // (Pere 2026-12-24: en DEMO s'hi pot provar tot l'A320)

            // En mode DEMO no hem detectat cap panell real: no té sentit donar la benvinguda com si
            // n'hi hagués un. No marquem WelcomeCompleted tampoc, perquè el dia que hi hagi panell
            // real detectat en aquest mateix PC, la benvinguda de debò encara s'ha de poder mostrar.
            if (!frmMain.IsDemoMode && !a320Full && !AppSettings.Instance.WelcomeCompleted)
            {
                using var welcome = new WelcomeForm();
                if (welcome.ShowDialog() != DialogResult.OK)
                    return;

                AppSettings.Instance.WelcomeCompleted = true;
                AppSettings.Instance.Save();
            }

            Application.Run(new frmMain());
        }
    }
}