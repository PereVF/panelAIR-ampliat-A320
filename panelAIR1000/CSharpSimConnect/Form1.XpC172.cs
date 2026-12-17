using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-17) Cessna 172 SP G1000 d'X-Plane 12, amb el mateix cockpit de l'app que el C172 de l'MSFS. Codi
    /// separat del de l'MSFS: aquí hi ha totes les ordres i lectures d'X-Plane. Al codi de l'MSFS només hi ha els punts
    /// d'entrada (un botó / interruptor: XpC172Click; un rotatiu: XpC172Knob; les rodes del trim: XpC172Trim; les pantalles:
    /// PlaceXpC172Screens); si no hi ha el C172 d'X-Plane, retornen false i tot va a l'MSFS com sempre.
    /// L'estat que dibuixa l'app (interruptors, clau, selector…) el diu sempre X-Plane (XPlaneLink.G1k.cs → XpC172Value).
    /// </summary>
    public partial class frmMain
    {
        /// <summary>Hi ha el C172 G1000 d'X-Plane i l'MSFS no està connectat: el panell treballa amb X-Plane.</summary>
        bool XpG1k() => _xp != null && _xp.G1kLoaded && !_msfsConnected;
        /// <summary>Avió d'X-Plane sense trim de direcció (el C172): la roda horitzontal no fa res.</summary>
        bool XpNoRudderTrim() => XpG1k() && !XpG58();

        const string N1 = "sim/GPS/g1000n1_", N3 = "sim/GPS/g1000n3_";

        /// <summary>Botons i interruptors que només fan una ordre d'X-Plane (nom de l'element de l'app → ordre).</summary>
        static readonly Dictionary<string, string> XpC172Cmds = BuildXpC172Cmds();
        static Dictionary<string, string> BuildXpC172Cmds()
        {
            var m = new Dictionary<string, string>
            {
                // PFD (n1) i MFD (n3): ↔ del NAV, piloto automàtic, COM ↔ i tecles de la dreta
                ["NAV_SWAP"] = N1 + "nav_ff", ["MFD_NAV_SWAP"] = N3 + "nav_ff",
                ["PFD_COM_swap"] = N1 + "com_ff", ["MFD_COM_swap"] = N3 + "com_ff",
                // panell d'àudio (GMA 1347)
                ["COM1_mic"] = "sim/audio_panel/transmit_audio_com1", ["COM1"] = "sim/audio_panel/monitor_audio_com1",
                ["COM2_mic"] = "sim/audio_panel/transmit_audio_com2", ["COM2"] = "sim/audio_panel/monitor_audio_com2",
                ["MKR_MUT"] = "sim/audio_panel/monitor_audio_mkr", ["DME"] = "sim/audio_panel/monitor_audio_dme",
                ["NAV1"] = "sim/audio_panel/monitor_audio_nav1", ["NAV2"] = "sim/audio_panel/monitor_audio_nav2",
                ["ADF"] = "sim/audio_panel/monitor_audio_adf1", ["DISPLAY_BKUP"] = "sim/GPS/G1000_display_reversion",
                // part de sota
                ["BATTERY-TOGGLE"] = "sim/electrical/battery_1_toggle", ["ALTGEN1-TOGGLE"] = "sim/electrical/generator_1_toggle",
                ["AVIONICS1-TOGGLE"] = "sim/systems/avionics_toggle", ["AVIONICS2-TOGGLE"] = "sim/systems/avionics_toggle",
                ["P-BRAKE"] = "sim/flight_controls/park_brake_toggle",
                ["SW_DN_BEACON"] = "sim/lights/beacon_lights_toggle", ["SW_DN_LAND"] = "sim/lights/landing_lights_toggle",
                ["SW_DN_TAXI"] = "sim/lights/taxi_lights_toggle", ["SW_DN_NAV"] = "sim/lights/nav_lights_toggle",
                ["SW_DN_STROBE"] = "sim/lights/strobe_lights_toggle", ["SW_DN_PITOTHEAT"] = "sim/ice/pitot_heat0_tog",
                ["SW_DN_FUELPUMP1"] = "sim/fuel/fuel_pump_1_tog",
            };
            foreach (var (app, xp) in new[] { ("AP", "ap"), ("HDG", "hdg"), ("NAV", "nav"), ("APR", "apr"), ("VS", "vs"), ("FLC", "flc"),
                                              ("FD", "fd"), ("ALT", "alt"), ("VNV", "vnv"), ("BC", "bc"), ("UP", "nose_up"), ("DN", "nose_down") })
            {
                m[app] = N1 + xp; m["MFD_" + app] = N3 + xp;
            }
            foreach (var (app, xp) in new[] { ("direct_to", "direct"), ("flp", "fpl"), ("clr", "clr"), ("menu", "menu"), ("prog", "proc"), ("ent", "ent") })
            {
                m["PFD_" + app] = N1 + xp; m["MFD_" + app] = N3 + xp;
            }
            for (int i = 1; i <= 12; i++) { m["PFD_softkey_" + i] = N1 + "softkey" + i; m["MFD_softkey_" + i] = N3 + "softkey" + i; }
            return m;
        }

        /// <summary>Rotatius del G1000: ordre per zona (0 −, 1 +, 2 − interior, 3 + interior, 4 polsador; joystick: 0 amunt, 1 avall, 2 esquerra, 3 dreta, 5 RANGE −, 6 RANGE +).</summary>
        static readonly Dictionary<string, string?[]> XpC172Knobs = BuildXpC172Knobs();
        static Dictionary<string, string?[]> BuildXpC172Knobs()
        {
            var m = new Dictionary<string, string?[]>();
            foreach (var (side, n) in new[] { ("PFD_", N1), ("MFD_", N3) })
            {
                m[side + "NAV"] = new[] { n + "nav_outer_down", n + "nav_outer_up", n + "nav_inner_down", n + "nav_inner_up", n + "nav12" };
                m[side + "HDG"] = new[] { n + "hdg_down", n + "hdg_up", null, null, n + "hdg_sync" };
                m[side + "COM"] = new[] { n + "com_outer_down", n + "com_outer_up", n + "com_inner_down", n + "com_inner_up", n + "com12" };
                m[side + "CRS"] = new[] { n + "baro_down", n + "baro_up", n + "crs_down", n + "crs_up", n + "crs_sync" };
                m[side + "FMS"] = new[] { n + "fms_outer_down", n + "fms_outer_up", n + "fms_inner_down", n + "fms_inner_up", n + "cursor" };
                m[side + "ALT"] = new[] { n + "alt_outer_down", n + "alt_outer_up", n + "alt_inner_down", n + "alt_inner_up", null };
                m[side + "JOY"] = new[] { n + "pan_up", n + "pan_down", n + "pan_left", n + "pan_right", n + "pan_push", n + "range_down", n + "range_up" };
            }
            return m;
        }

        // ── Datarefs que es llegeixen (estat que dibuixa l'app) ──
        const string DrBattery = "sim/cockpit2/electrical/battery_on", DrGen = "sim/cockpit2/electrical/generator_on",
            DrAvionics = "sim/cockpit2/switches/avionics_power_on", DrBusVolts = "sim/cockpit2/electrical/bus_volts",
            DrBeacon = "sim/cockpit2/switches/beacon_on", DrLand = "sim/cockpit2/switches/landing_lights_on",
            DrTaxi = "sim/cockpit2/switches/taxi_light_on", DrNavLt = "sim/cockpit2/switches/navigation_lights_on",
            DrStrobe = "sim/cockpit2/switches/strobe_lights_on", DrPitot = "sim/cockpit2/ice/ice_pitot_heat_on_pilot",
            DrPump = "sim/cockpit2/engine/actuators/fuel_pump_on", DrTank = "sim/cockpit2/fuel/fuel_tank_selector",
            DrIgn = "sim/cockpit2/engine/actuators/ignition_key", DrFlap = "sim/cockpit2/controls/flap_handle_request_ratio",
            DrFlapDetents = "sim/aircraft/controls/acf_flap_detents", DrPark = "sim/cockpit2/controls/parking_brake_ratio",
            DrElevTrim = "sim/cockpit2/controls/elevator_trim", DrRudTrim = "sim/cockpit2/controls/rudder_trim",
            DrPanelLt = "sim/cockpit2/switches/panel_brightness_ratio", DrGear = "sim/flightmodel2/gear/deploy_ratio",
            DrComSel = "sim/cockpit2/radios/actuators/audio_com_selection",
            DrAudCom1 = "sim/cockpit2/radios/actuators/audio_selection_com1", DrAudCom2 = "sim/cockpit2/radios/actuators/audio_selection_com2",
            DrAudNav1 = "sim/cockpit2/radios/actuators/audio_selection_nav1", DrAudNav2 = "sim/cockpit2/radios/actuators/audio_selection_nav2",
            DrAudAdf = "sim/cockpit2/radios/actuators/audio_selection_adf1", DrAudDme = "sim/cockpit2/radios/actuators/audio_dme_enabled",
            DrAudMkr = "sim/cockpit2/radios/actuators/audio_marker_enabled", DrRevers = "sim/cockpit2/EFIS/G1000_reversionary_mode";

        static readonly string[] XpC172Reads =
        {
            DrBattery, DrGen, DrAvionics, DrBusVolts, DrBeacon, DrLand, DrTaxi, DrNavLt, DrStrobe, DrPitot, DrPump, DrTank, DrIgn,
            DrFlap, DrFlapDetents, DrPark, DrElevTrim, DrRudTrim, DrPanelLt, DrGear, DrComSel, DrAudCom1, DrAudCom2, DrAudNav1,
            DrAudNav2, DrAudAdf, DrAudDme, DrAudMkr, DrRevers,
        };
        readonly Dictionary<string, double[]> _xpC172 = new();

        /// <summary>Una sola vegada, en crear l'enllaç d'X-Plane (abans de Start).</summary>
        private void InitXpC172()
        {
            if (_xp == null) return;
            XPlaneLink.G1kReads = XpC172Reads.Concat(XpG58Reads).ToArray();   // (C172 i Baron 58: Form1.XpG58.cs)
            _xp.AcfNameChanged += n => RefreshFsConn();
            _xp.G1kChanged += XpG1kChanged;
            _xp.G1kValue += XpC172Value;
            mainSurface.Intercept = XpC172Click;
            mainSurface.InterceptUp = XpC172Release;
        }

        /// <summary>
        /// C172 G1000 d'X-Plane carregat / tret: sense l'MSFS connectat, el títol de l'avió passa a ser el nom d'X-Plane
        /// ("Cessna Skyhawk (G1000)"), i així l'app mostra el cockpit del C172 (el mateix que amb l'MSFS 2020).
        /// </summary>
        void XpG1kChanged(bool on)
        {
            if (_msfsConnected || _xp == null) return;
            _currentAircraftTitle = on ? _xp.AcfName : "";
            _xpC172.Clear(); _xpC172Asked[0] = _xpC172Asked[1] = false; _xpC172Settle.Title = null; _xpC172Rgn[0] = _xpC172Rgn[1] = null;
            if (on) _xp.G1kRepost();   // (l'estat de l'app torna a ser el d'X-Plane)
            if (on)
            {
                _isMsfs2024 = false;   // (el cockpit del C172 de l'MSFS 2020: panell de llum, dos busos d'aviònica)
                if (!calibrationMode)
                {
                    if (_a320Active) SetA320Active(false);
                    if (_g3000Active) SetG3000Active(false);
                }
            }
            UpdateOvhdVariant();
            pbMain.Invalidate();
        }

        double XpV(string dr, int i = 0) => _xpC172.TryGetValue(dr, out var v) && i < v.Length ? v[i] : 0;

        /// <summary>Valor nou d'X-Plane → estat que dibuixa l'app.</summary>
        void XpC172Value(string dr, double[] v)
        {
            if (!XpG1k()) return;
            double old0 = XpV(dr);
            bool had = _xpC172.ContainsKey(dr);
            _xpC172[dr] = v;
            if (XpG58() && XpG58Value(dr, v)) { pbMain.Invalidate(); return; }   // (Baron 58: Form1.XpG58.cs)
            double x = v.Length > 0 ? v[0] : 0;
            bool on = x > 0.5;
            switch (dr)
            {
                case DrBattery: masterBatteryOff = !on; break;
                case DrGen: altGen1Off = !on; break;
                case DrAvionics: avionics1Off = avionics2Off = !on; break;
                case DrBusVolts: mainBusVolts = x; break;
                case DrBeacon: beaconActive = on; break;
                case DrLand: landActive = on; break;
                case DrTaxi: taxiActive = on; break;
                case DrNavLt: navActive = on; break;
                case DrStrobe: strobeActive = on; break;
                case DrPitot: pitotheatActive = on; break;
                case DrPump: fuelpump1Active = on; break;
                case DrPark: pbrakeActive = on; break;
                case DrPanelLt: panelLightActive = x > 0.05; break;
                case DrRevers: displayBackupActive_bool = on; break;
                case DrTank:
                    // X-Plane: 1 esquerre, 4 tots dos, 3 dret → app: 0 LEFT, 1 BOTH, 2 RIGHT
                    int se = (int)Math.Round(x) switch { 1 => 0, 3 => 2, _ => 1 };
                    if (seSelectorPos != se) { seSelectorPos = se; InvalidateRotarySwitch("SW_SE_SELECTOR", ref _lastSeSelectorInvalidate); }
                    break;
                case DrIgn:
                    int k = Math.Clamp((int)Math.Round(x), 0, 4);   // (mateix ordre que l'app: 0 OFF, 1 R, 2 L, 3 BOTH, 4 START)
                    starter1Active = k == 4;
                    if (ign1Pos != k) { ign1Pos = k; InvalidateRotarySwitch("SW_IGNITION", ref _lastIgn1Invalidate); }
                    break;
                case DrFlap:
                case DrFlapDetents:
                    int det = Math.Max(1, (int)Math.Round(XpV(DrFlapDetents)));
                    flapsNumPositions = det;
                    flapsPoscPalanca = Math.Clamp((int)Math.Round(XpV(DrFlap) * det), 0, det);
                    break;
                case DrElevTrim:
                    elevatorTrim = x;
                    if (had && !trimDragging)
                    {
                        trimFramePos -= (float)((x - old0) / 2.0) * TRIM_FRAME_COUNT * 35f;
                        trimFramePos = ((trimFramePos % TRIM_FRAME_COUNT) + TRIM_FRAME_COUNT) % TRIM_FRAME_COUNT;
                    }
                    break;
                case DrRudTrim:
                    rudderTrim = x;
                    if (had && !rudderTrimDragging)
                    {
                        rudderTrimFramePos -= (float)((x - old0) / 2.0) * RUDDER_TRIM_FRAME_COUNT * 35f;
                        rudderTrimFramePos = ((rudderTrimFramePos % RUDDER_TRIM_FRAME_COUNT) + RUDDER_TRIM_FRAME_COUNT) % RUDDER_TRIM_FRAME_COUNT;
                    }
                    break;
                case DrGear:
                    // (tren fix: X-Plane diu 1 a les tres potes) 0 morro, 1 esquerra, 2 dreta
                    gearNosePercent = (int)Math.Round(XpV(DrGear, 0) * 100);
                    gearLeftPercent = (int)Math.Round(XpV(DrGear, 1) * 100);
                    gearRightPercent = (int)Math.Round(XpV(DrGear, 2) * 100);
                    break;
                case DrComSel: case DrAudCom1: case DrAudCom2:
                    int sel = (int)Math.Round(XpV(DrComSel));   // 6 COM1, 7 COM2
                    com1Active = com1Tx = sel == 6;
                    com2Active = com2Tx = sel == 7;
                    comReceiveAll = XpV(DrAudCom1) > 0.5 && XpV(DrAudCom2) > 0.5;   // (el COM del micròfon i l'altre, tots dos escoltats)
                    break;
                case DrAudNav1: nav1Active = on; break;
                case DrAudNav2: nav2Active = on; break;
                case DrAudAdf: adfMute = on; break;
                case DrAudDme: dmeActive = on; break;
                case DrAudMkr: mkrMute = on; break;
            }
            pbMain.Invalidate();
        }

        /// <summary>Botó o interruptor de l'app (pel nom). true si ja s'ha enviat a X-Plane (no s'ha de cridar el de l'MSFS).</summary>
        private bool XpC172Click(string name)
        {
            if (!XpG1k()) return false;
            if (XpG58() && XpG58Click(name)) return true;   // (Baron 58, panell de baix: Form1.XpG58.cs)
            if (XpC172Cmds.TryGetValue(name, out var cmd))
            {
                // tecles del G1000 (PFD, MFD): premudes a X-Plane mentre es manté el dit (CLR mantingut: mapa per defecte;
                // COM ↔ mantingut: 121.5 d'emergència…); la resta (interruptors, àudio), un toc
                if (cmd.StartsWith("sim/GPS/g1000")) { if (!IsTouchPromotedMouse()) XpC172Press(cmd); }   // (amb el dit ja s'ha fet a XpC172Pointer)
                else _xp!.G1kCommand(cmd);
                MarkCommandSent();
                return true;
            }
            switch (name)
            {
                case "FLAPS-UP": _xp!.G1kCommand("sim/flight_controls/flaps_up"); FlapsPressAnim(name); break;
                case "FLAPS-DN": _xp!.G1kCommand("sim/flight_controls/flaps_down"); FlapsPressAnim(name); break;
                // clau: OFF / R / L / BOTH amb les ordres dels magnetos; START, la clau del C172 mantinguda 3 s (torna sola a BOTH)
                case "IGN1-RIGHT": if (ign1Pos < 4) XpC172Ignition(ign1Pos + 1); break;
                case "IGN1-LEFT": if (ign1Pos > 0) XpC172Ignition(ign1Pos - 1); break;
                // selector de combustible: LEFT / BOTH / RIGHT
                case "SE_SELECTOR-LEFT": if (seSelectorPos > 0) XpC172Tank(seSelectorPos - 1); break;
                case "SE_SELECTOR-RIGHT": if (seSelectorPos < 2) XpC172Tank(seSelectorPos + 1); break;
                // llum de panell: X-Plane no té interruptor; el regulador a 0 o a 0,75
                case "BTN_PANELLIGHT": _xp!.G1kSetDataref(DrPanelLt, panelLightActive ? 0.0 : 0.75, 0); break;
                // sense equivalent a l'X-Plane (A320_no_resolt.md): no fan res, i no van a l'MSFS
                case "SPKR": case "SW_DN_RECOGN": case "BTN_DEICE": case "ALTGEN2-TOGGLE": case "LGEAR-UP": case "LGEAR-DN":
                    return true;
                default: return false;
            }
            MarkCommandSent();
            return true;
        }

        string? _xpHeld;
        System.Windows.Forms.Timer? _xpHeldTimer;

        /// <summary>Tecla del G1000 premuda: l'ordre queda activa a X-Plane fins que s'aixeca el dit (com més 10 s, per si es perd).</summary>
        void XpC172Press(string cmd)
        {
            XpC172Release();
            _xpHeld = cmd;
            _xp!.G1kHold(cmd, true);
            if (_xpHeldTimer == null)
            {
                _xpHeldTimer = new System.Windows.Forms.Timer { Interval = 10000 };
                _xpHeldTimer.Tick += (s, e) => XpC172Release();
            }
            _xpHeldTimer.Stop(); _xpHeldTimer.Start();
        }

        /// <summary>
        /// Dit a la pantalla (WM_POINTERDOWN: punt de l'app; WM_POINTERUP: null). Amb el dit, Windows no envia el clic fins que
        /// s'aixeca (i si es manté, el converteix en clic dret): les tecles del G1000 es premen i es deixen anar aquí.
        /// </summary>
        internal void XpC172Pointer(Point? p)
        {
            if (p is not Point pt) { XpC172Release(); return; }
            if (!XpG1k() || calibrationMode) return;
            foreach (var b in mainSurface.Buttons)
                if (b.IsVisible() && b.ClickRect.Contains(pt) && XpC172Cmds.TryGetValue(b.Name, out var cmd) && cmd.StartsWith("sim/GPS/g1000"))
                {
                    b.PressedUntilUtc = DateTime.UtcNow.AddMilliseconds(b.PressVisualMs);
                    XpC172Press(cmd); MarkCommandSent(); pbMain.Invalidate();
                    return;
                }
        }

        /// <summary>El dit s'aixeca: es deixa anar la tecla del G1000 mantinguda.</summary>
        void XpC172Release()
        {
            _xpHeldTimer?.Stop();
            if (_xpHeld == null) return;
            _xp?.G1kHold(_xpHeld, false);
            _xpHeld = null;
        }

        /// <summary>(FLAPS UP / DN) la palanca de l'app es mou 150 ms, com amb l'MSFS.</summary>
        void FlapsPressAnim(string name)
        {
            if (name != "FLAPS-UP" && name != "FLAPS-DN") return;
            flapsAnimDir = name == "FLAPS-UP" ? -1 : 1;
            pbMain.Invalidate();
            Task.Delay(150).ContinueWith(_ => BeginInvoke(() => { flapsAnimDir = 0; pbMain.Invalidate(); }));
        }

        void XpC172Ignition(int pos)
        {
            string[] mags = { "sim/magnetos/magnetos_off_1", "sim/magnetos/magnetos_right_1", "sim/magnetos/magnetos_left_1", "sim/magnetos/magnetos_both_1" };
            if (pos < 4) { _xp!.G1kCommand(mags[pos]); return; }
            // (el motor d'arrencada sol no fa girar el motor d'aquest avió: cal la clau a START)
            if (_xp!.G1kHasCommand("laminar/c172/ignition_up")) _xp.G1kCommand("laminar/c172/ignition_up", 3.0);
            else _xp.G1kCommand("sim/starters/engage_starter_1", 3.0);
        }

        void XpC172Tank(int pos) =>
            _xp!.G1kCommand(pos switch { 0 => "sim/fuel/fuel_selector_lft", 2 => "sim/fuel/fuel_selector_rgt", _ => "sim/fuel/fuel_selector_all" });

        /// <summary>Un pas d'un rotatiu del G1000. true si s'ha enviat a X-Plane.</summary>
        private bool XpC172Knob(G1kDualKnob k, int zone)
        {
            if (!XpG1k() || !XpC172Knobs.TryGetValue(k.Name, out var cmds)) return false;
            if (zone < cmds.Length && cmds[zone] is string c) { _xp!.G1kCommand(c); MarkCommandSent(); }
            G1kEncoderStep(k, zone);   // (el pom pintat gira o s'enfonsa igual)
            return true;
        }

        /// <summary>Un tic de la roda del trim (profunditat: dir &gt; 0 morro avall; direcció: dir &gt; 0 dreta). true si s'ha enviat a X-Plane.</summary>
        const double XpRudStep = 0.01;   // pas del trim de direcció del Baron per cada pas de la roda (200 passos de punta a punta; Pere: 0,02 era massa)
        double _xpRudSent; long _xpRudSentAt;
        private bool XpC172Trim(int dir, bool rudder)
        {
            if (!XpG1k()) return false;
            if (rudder && !XpG58()) return true;   // (el C172 no té trim de direcció: la roda horitzontal no fa res; el Baron sí)
            if (rudder)
            {
                // (Pere 2026-12-17) l'ordre d'X-Plane mou el trim de direcció del Baron massa poc a cada pas de la roda:
                // s'escriu el valor (−1…1) amb un pas més gran. Mentre es gira de pressa es parteix de l'últim valor enviat,
                // perquè X-Plane encara no l'ha tornat.
                double from = Environment.TickCount64 - _xpRudSentAt < 400 ? _xpRudSent : XpV(DrRudTrim);
                _xpRudSent = Math.Clamp(from + (dir > 0 ? XpRudStep : -XpRudStep), -1.0, 1.0);
                _xpRudSentAt = Environment.TickCount64;
                _xp!.G1kSetDataref(DrRudTrim, _xpRudSent);
            }
            else _xp!.G1kCommand(dir > 0 ? "sim/flight_controls/pitch_trim_down" : "sim/flight_controls/pitch_trim_up");
            MarkCommandSent();
            return true;
        }

        // ── Pantalles: les finestres pop-out d'X-Plane del PFD ("pilot-1000") i del MFD ("center-1000"), als forats del G1000 ──
        static readonly string[] XpC172Titles = { "pilot-1000", "center-1000" };
        static readonly string[] XpC172PopCmds = { N1 + "popout", N3 + "popout" };
        // on és la pantalla dins la finestra (fracció de l'àrea client; la resta és el marc del G1000, que queda darrere de l'app)
        const double XpScrL = 0.1386, XpScrT = 0.0510, XpScrR = 0.8640, XpScrB = 0.8953;
        readonly bool[] _xpC172Asked = new bool[2];
        readonly IntPtr[] _xpC172Win = new IntPtr[2];
        readonly ScreenSettle _xpC172Settle = new();
        // (Pere 2026-12-17) la finestra porta el bisell del G1000 d'X-Plane: es retalla perquè només se'n vegi la pantalla
        // (si no, el tros de bisell que sobresurt del forat sortia al monitor de sobre de la 4K). Un sol cop per finestra
        // i posició: no canvia la mida de la finestra, X-Plane no ha de refer res.
        readonly string?[] _xpC172Rgn = new string?[2];
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct XpRect { public int L, T, R, B; }
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowRect")] static extern bool XpGetWindowRect(IntPtr h, out XpRect r);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct XpPt { public int X, Y; }
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetClientRect")] static extern bool XpGetClientRect(IntPtr h, out XpRect r);
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "ClientToScreen")] static extern bool XpClientToScreen(IntPtr h, ref XpPt p);
        /// <summary>Àrea interior (sense marc) de la finestra, a la pantalla. X-Plane recorda aquesta, no la de fora.</summary>
        static Rectangle? XpClientScreen(IntPtr h)
        {
            if (!XpGetClientRect(h, out var c)) return null;
            var o = new XpPt();
            if (!XpClientToScreen(h, ref o)) return null;
            return new Rectangle(o.X, o.Y, c.R - c.L, c.B - c.T);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowPos")] static extern bool XpSetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        // (Pere 2026-12-17) X-Plane recorda on era cada pop-out l'últim cop: si es tanquen des dels forats, el client les
        // retrobava mig amagades. Es guarda on les tenia el client abans que l'app les agafés i, en tancar l'app, s'hi tornen.
        readonly IntPtr[] _xpC172Seen = new IntPtr[2];

        /// <summary>Primer cop que es veu la finestra: si no és sobre l'app, aquesta és la posició del client.</summary>
        void XpC172Remember(int i, IntPtr h)
        {
            if (_xpC172Seen[i] == h) return;
            _xpC172Seen[i] = h;
            if (XpClientScreen(h) is not Rectangle rc) return;   // (l'interior: X-Plane hi posa el marc al voltant)
            if (rc.Width < 100 || rc.Height < 100 || rc.IntersectsWith(this.Bounds)) return;   // (ja era a l'app: és la nostra)
            var s = AppSettings.Instance;
            var a = s.XpC172Popouts is { Length: 8 } old ? (int[])old.Clone() : new int[8];
            a[i * 4] = rc.X; a[i * 4 + 1] = rc.Y; a[i * 4 + 2] = rc.Width; a[i * 4 + 3] = rc.Height;
            if (s.XpC172Popouts is { Length: 8 } cur && cur.SequenceEqual(a)) return;
            s.XpC172Popouts = a;
            try { s.Save(); } catch { }
        }

        /// <summary>On ha d'anar la pop-out en tancar l'app: la del client o, si no se sap, al mig d'un monitor que no sigui el de l'app.</summary>
        Rectangle XpC172Home(int i)
        {
            if (AppSettings.Instance.XpC172Popouts is { Length: 8 } a && a[i * 4 + 2] > 0 && a[i * 4 + 3] > 0)
            {
                var r = new Rectangle(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);
                if (System.Windows.Forms.Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(r))) return r;   // (el monitor encara hi és)
            }
            var app = System.Windows.Forms.Screen.FromControl(this);
            var mon = System.Windows.Forms.Screen.AllScreens.FirstOrDefault(sc => !sc.Equals(app)) ?? app;
            var wa = mon.WorkingArea;
            int w = Math.Min(1048, wa.Width / 2 - 30), h = Math.Min(680, wa.Height - 40);
            int x = i == 0 ? wa.X + wa.Width / 2 - 10 - w : wa.X + wa.Width / 2 + 10;
            return new Rectangle(x, wa.Y + (wa.Height - h) / 2, w, h);
        }

        /// <summary>Retalla la finestra <paramref name="win"/> al forat <paramref name="hole"/> (coordenades de pantalla).</summary>
        void XpC172Clip(int i, IntPtr h, Rectangle win, Rectangle hole)
        {
            int x = hole.X - win.X, y = hole.Y - win.Y;
            string key = $"{h}|{x},{y},{hole.Width},{hole.Height}";
            if (_xpC172Rgn[i] == key) return;
            var rgn = CreateRectRgn(x, y, x + hole.Width, y + hole.Height);
            if (SetWindowRgn(h, rgn, true) != 0) _xpC172Rgn[i] = key;   // (la regió passa a ser de Windows)
            else DeleteObject(rgn);
        }

        /// <summary>Cada segon: troba les dues finestres, les posa als forats (darrere de l'app) i, si en falta una, la demana un cop.</summary>
        private void PlaceXpC172Screens()
        {
            if (!XpG1k() || _a320Active || calibrationMode || !GaCanPlace) { _xpC172Settle.Title = null; return; }
            var wins = new List<IntPtr>();
            for (int i = 0; i < 2; i++)
            {
                _xpC172Win[i] = XPlaneWindows.Find(XpC172Titles[i]);
                if (_xpC172Win[i] != IntPtr.Zero) wins.Add(_xpC172Win[i]);
            }
            string key = "XPC172|" + (IsDemoMode ? pbMain.RectangleToScreen(pbMain.ClientRectangle).ToString() : "");
            if (SettleSkip(_xpC172Settle, wins, key)) return;
            int missing = 0;
            for (int i = 0; i < 2; i++)
            {
                var h = _xpC172Win[i];
                if (h == IntPtr.Zero)
                {
                    missing++;
                    if (!_xpC172Asked[i]) { _xpC172Asked[i] = true; _xp!.G1kCommand(XpC172PopCmds[i]); }   // (obre / tanca: un sol cop)
                    continue;
                }
                _xpC172Asked[i] = true;
                XpC172Remember(i, h);   // (abans de moure-la: on la tenia el client)
                var hole = GaHoleScreen(i);   // (els forats del G1000: G1kHoles)
                double w = hole.Width / (XpScrR - XpScrL), hgt = hole.Height / (XpScrB - XpScrT);
                // (X-Plane no s'adapta a l'escala de Windows: a 200 % arrodoneix la finestra a 2 px. Amb una mida que no hi
                //  encaixa, Place la tornava a redimensionar cada segon i X-Plane refeia els seus buffers: es penjava. Ara la
                //  posició i la mida van a múltiples de l'escala i la finestra queda quieta.)
                int sc = Math.Max(1, (int)Math.Round(this.DeviceDpi / 96.0));
                int Dn(double v) => (int)Math.Floor(v / sc) * sc;
                int Up(double v) => (int)Math.Ceiling(v / sc) * sc;
                int rx = Dn(hole.X - XpScrL * w), ry = Dn(hole.Y - XpScrT * hgt);
                var r = new Rectangle(rx, ry, Up(hole.X - XpScrL * w + w) - rx, Up(hole.Y - XpScrT * hgt + hgt) - ry);
                try { XPlaneWindows.Place(h, r, this.Handle); XpC172Clip(i, h, r, hole); } catch { }
            }
            SettleUpdate(_xpC172Settle, wins, missing == 0);
        }

        /// <summary>
        /// En tancar l'app: les dues pop-out tornen al cockpit d'X-Plane amb la mateixa ordre que les obre (com el ToLiss).
        /// Mai WM_CLOSE: X-Plane ho pren com tancar-se sencer (Pere 2026-12-17: es tancava amb l'app).
        /// </summary>
        private void CloseXpC172Screens()
        {
            XpC172Release();
            if (!XpG1k()) return;
            for (int i = 0; i < 2; i++)
            {
                var h = XPlaneWindows.Find(XpC172Titles[i]);
                if (h == IntPtr.Zero) continue;
                try { SetWindowRgn(h, IntPtr.Zero, false); } catch { }   // (sense retall: si el client la torna a obrir, sencera)
                // (abans de tancar-la, on la tenia el client: X-Plane la tornarà a obrir allà)
                try
                {
                    // (l'interior, a on el tenia el client; el marc que tingui ara la finestra, al voltant)
                    var r = XpC172Home(i);
                    if (XpGetWindowRect(h, out var w) && XpClientScreen(h) is Rectangle c)
                    {
                        int dl = c.X - w.L, dt = c.Y - w.T, dr = w.R - c.Right, db = w.B - c.Bottom;
                        XpSetWindowPos(h, IntPtr.Zero, r.X - dl, r.Y - dt, r.Width + dl + dr, r.Height + dt + db, 0x0004 | 0x0010);   // NOZORDER | NOACTIVATE
                    }
                }
                catch { }
            }
            System.Threading.Thread.Sleep(200);   // (que X-Plane se n'adoni abans de tancar-les)
            for (int i = 0; i < 2; i++)
            {
                if (XPlaneWindows.Find(XpC172Titles[i]) == IntPtr.Zero) continue;
                _xp!.G1kCommandAndWait(XpC172PopCmds[i]);
            }
        }
    }
}
