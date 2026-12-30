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

            // (Pere 2026-12-29) Primer la guia i després l'app. Hi ha la pantalla 4K però cap llicència (client nou): la tria
            // "Try DEMO (10 minutes)" / "Full version". Si hi posa un codi, l'app continua en mode complet aquí mateix.
            // (L'antiga benvinguda WelcomeForm ja no surt: parlava de la Configuració de 6 passos; ara ho fa la guia.)
            if (frmMain.IsDemoMode && frmMain.DemoNoLicence && panelAIR1000.Licence.NeedsInternet.Count == 0)
            {
                frmMain.DemoChoiceShown = true;
                using (var choice = new ReadyToFlyForm(null, demo: true)) choice.ShowDialog();
                if (panelAIR1000.Licence.Any)
                {
                    frmMain.IsDemoMode = false;
                    frmMain.DemoNoLicence = false;
                    frmMain.DemoChoiceShown = false;
                    panelAIR1000.Licence.Demo = false;
                }
                // (Pere 2026-12-29) ha triat la DEMO amb la pantalla 4K: també li cal el tàctil, la pantalla i els gestos.
                // La guia pas a pas surt el primer cop (no a cada DEMO); el dia que posi un codi, hi surt el que falti.
                else if (!AppSettings.Instance.DemoGuideShown || AppSettings.Instance.GuideResume)   // (GuideResume: torna del pas del tàctil)
                {
                    AppSettings.Instance.DemoGuideShown = true;
                    AppSettings.Instance.Save();
                    frmMain.GuideShown = true;
                    using var demoGuide = new ReadyToFlyForm(null);
                    demoGuide.ShowDialog();
                    if (demoGuide.Restarting) { if (demoGuide.LaunchTouchTool) ReadyToFlyForm.StartTouchTool(); return; }
                }
            }
            // el primer cop en mode complet: la guia pas a pas (només els passos que falten). En DEMO no es marca, perquè
            // surti el dia que hi hagi la pantalla i la llicència.
            if (!frmMain.IsDemoMode && !a320Full && (!AppSettings.Instance.FirstConfigShown || AppSettings.Instance.GuideResume))
            {
                AppSettings.Instance.FirstConfigShown = true;
                AppSettings.Instance.Save();
                frmMain.GuideShown = true;
                using var guide = new ReadyToFlyForm(null);
                guide.ShowDialog();
                // (l'escala de la pantalla ha canviat: ja s'ha obert l'app de nou; o el tàctil: l'eina de Windows s'obre ara, sense res de l'app)
                if (guide.Restarting) { if (guide.LaunchTouchTool) ReadyToFlyForm.StartTouchTool(); return; }
            }

            Application.Run(new frmMain());
        }
    }
}
