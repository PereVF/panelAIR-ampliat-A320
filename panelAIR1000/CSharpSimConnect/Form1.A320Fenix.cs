using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.FlightSimulator.SimConnect;

namespace SimConnect3
{
    /// <summary>
    /// A320 del Fenix a l'MSFS: glareshield (FCU, EFIS del capità, QNH, MASTER WARN/CAUT, CHRONO, TERR ON ND), en els
    /// dos sentits. Codis presos dels presets de HubHop (MobiFlight) del Fenix A320.
    ///  - Ordres: codi RPN sobre les L-vars del Fenix, enviat pel canal genèric de l'app (SendGenericRpn).
    ///    Els botons es premen i es deixen anar (dos codis separats uns 150 ms), com fa el Fenix.
    ///  - Estat: una sola lectura de L-vars que només arriba quan canvia.
    /// Les pantalles pop-out del Fenix es diuen totes "WASMINSTRUMENT": s'identifiquen per l'ordre en què es treuen.
    /// </summary>
    public partial class frmMain
    {
        // Fenix A320 (títol de l'avió amb "Fenix" o "FNX")
        bool IsA320Fenix() =>
            _currentAircraftTitle.IndexOf("Fenix", StringComparison.OrdinalIgnoreCase) >= 0 ||
            _currentAircraftTitle.IndexOf("FNX", StringComparison.OrdinalIgnoreCase) >= 0;
        /// <summary>Qualsevol A320 de l'MSFS que l'app sap fer anar (FlyByWire o Fenix).</summary>
        bool IsA320Msfs() => IsA320FBW() || IsA320Fenix() || IsA320Ini();

        bool _msfsConnected; string _msfsStatus = "";
        /// <summary>L'MSFS s'ha desconnectat o encara no hi és (FS CONNECTION).</summary>
        void SetFsWaiting() { _msfsConnected = false; RefreshFsConn(); if (_xp != null && _xp.G1kLoaded) XpG1kChanged(true); }   // (X-Plane amb el C172 G1000: torna el seu cockpit)
        /// <summary>L'MSFS s'ha connectat (FS CONNECTION: "MSFS 2020" / "MSFS 2024").</summary>
        void SetFsMsfs(string text) { _msfsConnected = true; _msfsStatus = text; RefreshFsConn(); }

        /// <summary>
        /// (Pere 2026-12-05) Quadre FS CONNECTION: simulador connectat (amb un ToLiss carregat, X-Plane passa davant de l'MSFS),
        /// i avió: amb un A320, el tipus i el motor que ha detectat l'app (el que tria l'overhead); amb un altre avió, el títol.
        /// </summary>
        void RefreshFsConn()
        {
            if (textBox21 == null) return;
            bool tl = _xp != null && _xp.A320Loaded, xp = _xp != null && _xp.XpRunning;
            string st; Color col; string ac;
            if (tl) { st = "X-Plane 12"; col = Color.DodgerBlue; ac = _xp!.IsFf ? "FlightFactor A320" : "ToLiss A320neo"; }
            else if (_msfsConnected) { st = _msfsStatus; col = Color.DodgerBlue; ac = _currentAircraftTitle.Length > 0 ? _currentAircraftTitle : "—"; }
            else if (xp) { st = "X-Plane 12"; col = Color.DodgerBlue; ac = _xp!.AcfName.Length > 0 ? _xp.AcfName : "—"; }
            else { st = "waiting"; col = Color.Orange; ac = "—"; }
            if (textBox21.Text != st) textBox21.Text = st;
            if (textBox21.ForeColor != col) textBox21.ForeColor = col;
            string v = tl && _xp!.IsFf ? "FlightFactor A320 · CFM"
                     : tl ? "ToLiss A320neo · " + (_xpPwg ? "P&W" : "CFM LEAP")
                     : _msfsConnected && IsA320Fenix() ? "Fenix A320 · " + (_currentAircraftTitle.IndexOf("IAE", StringComparison.OrdinalIgnoreCase) >= 0 ? "IAE" : "CFM")
                     : _msfsConnected && IsA320FBW() ? "FBW A32NX · CFM LEAP"
                     : _msfsConnected && IsA320Ini() ? "A320neo v2 · CFM LEAP" : "—";
            if (v != "—") ac = v;   // (amb un A320, el tipus i el motor en lloc del títol)
            if (_aircraftTitleLbl != null && _aircraftTitleLbl.Text != ac) _aircraftTitleLbl.Text = ac;
        }

        /// <summary>(X-Plane 12) hi ha el C172 G1000 carregat i l'MSFS no està connectat: les ordres del G1000 van a X-Plane.</summary>
        bool XpG1k() => _xp != null && _xp.G1kLoaded && !_msfsConnected;

        /// <summary>
        /// (Pere 2026-12-17) C172 G1000 d'X-Plane carregat / tret: sense l'MSFS connectat, el títol de l'avió passa a ser el nom
        /// d'X-Plane ("Cessna Skyhawk (G1000)"), i així l'app mostra el cockpit del C172 (el mateix que amb l'MSFS).
        /// </summary>
        void XpG1kChanged(bool on)
        {
            if (_msfsConnected || _xp == null) return;
            _currentAircraftTitle = on ? _xp.AcfName : "";
            if (on && !calibrationMode)
            {
                if (_a320Active) SetA320Active(false);
                if (_g3000Active) SetG3000Active(false);
            }
            UpdateOvhdVariant();
            pbMain.Invalidate();
        }

        /// <summary>ToLiss amb motor Pratt &amp; Whitney (lliurea PWG), llegit d'X-Plane.</summary>
        bool _xpPwg;

        /// <summary>
        /// (Pere 2026-12-05) Overhead nou: cada avió té el seu (Fenix, FBW, ToLiss) i, dins de cada un, el mòdul ENG depèn del
        /// motor (Fenix IAE: N1 MODE; ToLiss P&amp;W: DUAL COOLING). Es tria segons l'avió carregat; sense cap A320 conegut es
        /// queda el que hi havia (al principi, el del Fenix). El motor del Fenix es treu del títol ("IAE" o no).
        /// </summary>
        void UpdateOvhdVariant()
        {
            RefreshFsConn();
            int sim; bool iae = false, pwg = false;
            if (_xp != null && _xp.A320Loaded && _xp.IsFf) sim = 3;   // (FlightFactor: com el ToLiss, sense DUAL COOLING ni FWD ISOL VALVE)
            else if (_xp != null && _xp.A320Loaded) { sim = 2; pwg = _xpPwg; }
            else if (IsA320Fenix()) { sim = 0; iae = _currentAircraftTitle.IndexOf("IAE", StringComparison.OrdinalIgnoreCase) >= 0; }
            else if (IsA320Ini()) sim = 4;   // (A320neo v2 de l'MSFS: el del FBW amb els retocs del v2)
            else if (IsA320FBW()) sim = 1;
            else if (panelAIR1000.A320OverheadControl.FenixOvhd) return;
            else sim = 0;
            if (panelAIR1000.A320OverheadControl.SetOvhdVariant(sim, iae, pwg)) { _fbLockSeen.Clear(); _a320Overhead?.RebuildOverlay(); }
        }

        const uint FenixReadDef = 7300, FenixReadReq = 7300;

        // ── Ordres: element + acció → codi en prémer (i en deixar anar, si cal) ──
        static string Inc(string lv) => $"(L:{lv}) ++ (>L:{lv})";
        static string Dec(string lv) => $"(L:{lv}) -- (>L:{lv})";
        static string Set(string lv, int v) => $"{v} (>L:{lv})";
        static string Even(string lv) => $"(L:{lv}) s0 2 % 0 != if{{ l0 ++ (>L:{lv}) }}";   // deixar anar: comptador parell

        static readonly (string id, string cmd, string press, string? release)[] FenixCmds =
        {
            // rotatius del FCU: girar (E_), prémer (S_ --) i estirar (S_ ++)
            ("MIP_FCU_SPD", "INC", Inc("E_FCU_SPEED"), null), ("MIP_FCU_SPD", "DEC", Dec("E_FCU_SPEED"), null),
            ("MIP_FCU_SPD", "PUSH", Dec("S_FCU_SPEED"), null), ("MIP_FCU_SPD", "PULL", Inc("S_FCU_SPEED"), null),
            ("MIP_FCU_HDG", "INC", Inc("E_FCU_HEADING"), null), ("MIP_FCU_HDG", "DEC", Dec("E_FCU_HEADING"), null),
            ("MIP_FCU_HDG", "PUSH", Dec("S_FCU_HEADING"), null), ("MIP_FCU_HDG", "PULL", Inc("S_FCU_HEADING"), null),
            ("MIP_FCU_ALT", "INC", Inc("E_FCU_ALTITUDE"), null), ("MIP_FCU_ALT", "DEC", Dec("E_FCU_ALTITUDE"), null),
            ("MIP_FCU_ALT", "PUSH", Dec("S_FCU_ALTITUDE"), null), ("MIP_FCU_ALT", "PULL", Inc("S_FCU_ALTITUDE"), null),
            ("MIP_FCU_ALT", "STEP100", Set("S_FCU_ALTITUDE_SCALE", 0), null), ("MIP_FCU_ALT", "STEP1000", Set("S_FCU_ALTITUDE_SCALE", 1), null),
            ("MIP_FCU_VS", "INC", Inc("E_FCU_VS"), null), ("MIP_FCU_VS", "DEC", Dec("E_FCU_VS"), null),
            ("MIP_FCU_VS", "PUSH", Dec("S_FCU_VERTICAL_SPEED"), null), ("MIP_FCU_VS", "PULL", Inc("S_FCU_VERTICAL_SPEED"), null),
            // botons del FCU
            ("MIP_FCU_SPD_MACH", "PUSH", Inc("S_FCU_SPD_MACH"), Inc("S_FCU_SPD_MACH")),
            ("MIP_FCU_HDGTRK_VSFPA", "PUSH", Inc("S_FCU_HDGVS_TRKFPA"), Inc("S_FCU_HDGVS_TRKFPA")),
            ("MIP_FCU_METRIC_ALT", "PUSH", Inc("S_FCU_METRIC_ALT"), Even("S_FCU_METRIC_ALT")),
            ("MIP_FCU_AP1", "PUSH", Inc("S_FCU_AP1"), Inc("S_FCU_AP1")),
            ("MIP_FCU_AP2", "PUSH", Inc("S_FCU_AP2"), Inc("S_FCU_AP2")),
            ("MIP_FCU_EXPED", "PUSH", Inc("S_FCU_EXPED"), Inc("S_FCU_EXPED")),
            ("MIP_FCU_ATHR", "PUSH", Inc("S_FCU_ATHR"), Even("S_FCU_ATHR")),
            ("MIP_FCU_LOC", "PUSH", Inc("S_FCU_LOC"), Even("S_FCU_LOC")),
            ("MIP_FCU_APPR", "PUSH", Inc("S_FCU_APPR"), Even("S_FCU_APPR")),
            // EFIS del capità
            ("MIP_EFIS_FD", "PUSH", Set("S_FCU_EFIS1_FD", 1), Set("S_FCU_EFIS1_FD", 0)),
            ("MIP_EFIS_LS", "PUSH", Set("S_FCU_EFIS1_LS", 1), Set("S_FCU_EFIS1_LS", 0)),
            ("MIP_EFIS_CSTR", "PUSH", Set("S_FCU_EFIS1_CSTR", 1), Set("S_FCU_EFIS1_CSTR", 0)),
            ("MIP_EFIS_WPT", "PUSH", Set("S_FCU_EFIS1_WPT", 1), Set("S_FCU_EFIS1_WPT", 0)),
            ("MIP_EFIS_VORD", "PUSH", Set("S_FCU_EFIS1_VORD", 1), Set("S_FCU_EFIS1_VORD", 0)),
            ("MIP_EFIS_NDB", "PUSH", Set("S_FCU_EFIS1_NDB", 1), Set("S_FCU_EFIS1_NDB", 0)),
            ("MIP_EFIS_ARPT", "PUSH", Set("S_FCU_EFIS1_ARPT", 1), Set("S_FCU_EFIS1_ARPT", 0)),
            // QNH del capità
            ("MIP_BARO", "INC", Inc("E_FCU_EFIS1_BARO"), null), ("MIP_BARO", "DEC", Dec("E_FCU_EFIS1_BARO"), null),
            ("MIP_BARO", "PUSH", Dec("S_FCU_EFIS1_BARO_STD"), null), ("MIP_BARO", "PULL", Inc("S_FCU_EFIS1_BARO_STD"), null),
            ("MIP_BARO", "INHG", Set("S_FCU_EFIS1_BARO_MODE", 0), null), ("MIP_BARO", "HPA", Set("S_FCU_EFIS1_BARO_MODE", 1), null),
            // glareshield i panell principal
            ("MIP_MASTER_WARN", "PUSH", Set("S_MIP_MASTER_WARNING_CAPT", 1), Set("S_MIP_MASTER_WARNING_CAPT", 0)),
            ("MIP_MASTER_CAUT", "PUSH", Set("S_MIP_MASTER_CAUTION_CAPT", 1), Set("S_MIP_MASTER_CAUTION_CAPT", 0)),
            ("MIP_CHRONO", "PUSH", Set("S_MIP_CHRONO_CAPT", 1), Set("S_MIP_CHRONO_CAPT", 0)),
            ("MIP_AUTO_LAND", "PUSH", Set("S_MIP_AUTOLAND_CAPT", 1), Set("S_MIP_AUTOLAND_CAPT", 0)),
            // TERR ON ND: comptador (comprovat al Fenix; amb 1/0 no feia res)
            ("MIP_TERR_ON_ND_1", "PUSH", Inc("S_MIP_GPWS_TERRAIN_ON_ND_CAPT"), Even("S_MIP_GPWS_TERRAIN_ON_ND_CAPT")),
            ("MIP_TERR_ON_ND_2", "PUSH", Inc("S_MIP_GPWS_TERRAIN_ON_ND_FO"), Even("S_MIP_GPWS_TERRAIN_ON_ND_FO")),
            // rellotge, autofre i BRK FAN (comprovat al Fenix: CHR, RST, DATE i autofre són comptadors, senar = premut;
            // BRK FAN és un interruptor que es canvia)
            ("MIP_CLK_CHR", "PUSH", Inc("S_MIP_CLOCK_CHR"), Even("S_MIP_CLOCK_CHR")),
            ("MIP_CLK_RST", "PUSH", Inc("S_MIP_CLOCK_RST"), Even("S_MIP_CLOCK_RST")),
            ("MIP_CLK_DATE", "DOWN", Inc("S_MIP_CLOCK_SET"), null),     // la data es veu mentre es manté premut
            ("MIP_CLK_DATE", "UP", Even("S_MIP_CLOCK_SET"), null),
            ("MIP_AUTOBRK_LO", "PUSH", Inc("S_MIP_AUTOBRAKE_LO"), Even("S_MIP_AUTOBRAKE_LO")),
            ("MIP_AUTOBRK_MED", "PUSH", Inc("S_MIP_AUTOBRAKE_MED"), Even("S_MIP_AUTOBRAKE_MED")),
            ("MIP_AUTOBRK_MAX", "PUSH", Inc("S_MIP_AUTOBRAKE_MAX"), Even("S_MIP_AUTOBRAKE_MAX")),
            ("MIP_BRK_FAN", "PUSH", "(L:S_MIP_BRAKE_FAN) ! (>L:S_MIP_BRAKE_FAN)", null),
            // ISIS (al Fenix, "ISFD"): botons comptadors (llegit: parells = deixats anar); pom: girar (E_) i prémer (comptador)
            ("MIP_ISIS_BUGS", "PUSH", Inc("S_MIP_ISFD_BUGS"), Even("S_MIP_ISFD_BUGS")),
            ("MIP_ISIS_LS", "PUSH", Inc("S_MIP_ISFD_LS"), Even("S_MIP_ISFD_LS")),
            ("MIP_ISIS_PLUS", "PUSH", Inc("S_MIP_ISFD_PLUS"), Even("S_MIP_ISFD_PLUS")),
            ("MIP_ISIS_MINUS", "PUSH", Inc("S_MIP_ISFD_MINUS"), Even("S_MIP_ISFD_MINUS")),
            ("MIP_ISIS_RST", "PUSH", Inc("S_MIP_ISFD_RST"), Even("S_MIP_ISFD_RST")),
            ("MIP_ISIS_BARO", "INC", Inc("E_MIP_ISFD_BARO"), null),
            ("MIP_ISIS_BARO", "DEC", Dec("E_MIP_ISFD_BARO"), null),
            ("MIP_ISIS_BARO", "PUSH", Inc("S_MIP_ISFD_BARO_BUTTON"), Even("S_MIP_ISFD_BARO_BUTTON")),
            // palanca del tren (HubHop: 1 = avall, 0 = amunt; llegit al Fenix: 1 amb el tren baixat)
            ("MIP_GEAR_LEVER", "DOWN", Set("S_MIP_GEAR", 1), null),
            ("MIP_GEAR_LEVER", "UP", Set("S_MIP_GEAR", 0), null),
        };

        /// <summary>
        /// Selectors: element → L-var. toSim: valor de la L-var per a cada posició de l'app (null = mateixa numeració).
        /// </summary>
        static readonly (string id, string lvar, int[]? toSim)[] FenixPos =
        {
            ("MIP_ND_MODE", "S_FCU_EFIS1_ND_MODE", null),        // 0 LS, 1 VOR, 2 NAV, 3 ARC, 4 PLAN
            ("MIP_ND_RANGE", "S_FCU_EFIS1_ND_ZOOM", null),       // 0 = 10 … 5 = 320 NM
            ("MIP_EFIS_ADFVOR1", "S_FCU_EFIS1_NAV1", null),      // 0 ADF, 1 OFF, 2 VOR
            ("MIP_EFIS_ADFVOR2", "S_FCU_EFIS1_NAV2", null),
            ("MIP_CLK_GPS", "S_MIP_CLOCK_UTC", null),            // 0 GPS, 1 INT, 2 SET
            ("MIP_CLK_RUN", "S_MIP_CLOCK_ET", null),             // 0 RUN, 1 STP, 2 RST (molla, torna a STP)
            ("MIP_ASKID_NWSTRG", "S_FC_MIP_ANTI_SKID", new[] { 1, 0 }),   // app 0 = ON (amunt); Fenix 1 = ON
            ("PED_PARK_BRK", "S_MIP_PARKING_BRAKE", null),       // 0 OFF, 1 ON (la cabina 3D l'escriu directament)
            // panell ENG (noms dels fitxers del Fenix): ENG MASTER 0 OFF, 1 ON; MODE 0 CRANK, 1 NORM, 2 IGN START
            ("PED_ENG_MASTER_1", "S_ENG_MASTER_1", null),
            ("PED_ENG_MASTER_2", "S_ENG_MASTER_2", null),
            ("PED_ENG_MODE", "S_ENG_MODE", null),
            // SWITCHING (FNX32X_Interior.xml, 3Position: 0 CAPT, 1 NORMAL, 2 FO, com l'app)
            ("PED_SW_ATT_HDG", "S_DISPLAY_ATT_HDG", null),
            ("PED_SW_AIR_DATA", "S_DISPLAY_AIR_DATA", null),
            ("PED_SW_EIS_DMC", "S_DISPLAY_EIS_DMC", null),
            ("PED_SW_ECAM_ND_XFR", "S_DISPLAY_ECAM_ND_XFR", null),
            // RADAR: GAIN −5 … 4 (MIN … CAL 0 … MAX), TILT −15 … 15, MODE 0 … 3, SYS 0 = 1 / 1 OFF / 2 = 2,
            // MULTISCAN i PWS (0 MAN / OFF, 1 AUTO; per comprovar). GCS és un polsador momentani (a TrySendFenix).
            ("PED_WX_GAIN", "A_WR_GAIN", Enumerable.Range(-5, 10).ToArray()),
            ("PED_WX_TILT", "A_WR_TILT", Enumerable.Range(-15, 31).ToArray()),
            ("PED_WX_MODE", "S_WR_MODE", null),
            ("PED_WX_SYS", "S_WR_SYS", null),
            ("PED_WX_MULTISCAN", "S_WR_MULTISCAN", null),
            ("PED_WX_PWS", "S_WR_PRED_WS", null),
            // ATC / TCAS (FNX32X_Interior.xml, component Transponder): MODE 0 STBY, 1 AUTO, 2 ON; SYS i ALT RPTG (interruptors: valor 0 = SYS 1 / OFF, com l'app; l'ANIMTIP del Fenix és on va en clicar, Pere 2026-12-03:
            // tips: 0 = "2" / "ON" vol dir que en clicar va a 2 / ON; ALT RPTG confirmat al revés amb {1,0}); TCAS trànsit 0 THRT … 3 BLW; TCAS mode 0 STBY, 1 TA, 2 TA/RA
            ("PED_ATC_MODE", "S_XPDR_OPERATION", null),
            ("PED_ATC_SYS", "S_XPDR_ATC", null),
            ("PED_ATC_ALT_RPTG", "S_XPDR_ALTREPORTING", null),
            ("PED_TCAS_TRAFFIC", "S_TCAS_RANGE", null),
            ("PED_TCAS_MODE", "S_XPDR_MODE", null),
            // part estreta del pedestal: porta de la cabina (3Position_Hold: 0 UNLOCK, 1 NORM, 2 LOCK, torna sola a 1), RUD TRIM
            // (0 L, 1 al mig, 2 R) i GRAVITY GEAR (1 = estesa)
            ("PED_COCKPIT_DOOR_SW", "S_PED_COCKPIT_DOOR", new[] { 2, 1, 0 }),   // (al Fenix 0 = LOCK i 2 = UNLOCK: al revés que l'app)
            ("PED_RUD_TRIM", "S_FC_RUDDER_TRIM", null),
            ("PED_GRAVITY_GEAR", "S_HYD_GRAVITY_GEAR_EXTEND", null),
            // (Pere 2026-12-13) tapa de l'EMER CANC: 1 = oberta (Interactions.xml, FNX32X_Interact_Switch_Cover_Template)
            ("PED_ECP_EMERCANC_GUARD", "S_ECAM_EMER_CANCEL_Cover", null),
        };

        /// <summary>Tecles de l'ECAM (app → nom del Fenix: S_ECAM_x és l'ordre, I_ECAM_x el llum quan n'hi ha).</summary>
        static readonly (string id, string fx, bool light)[] FenixEcp =
        {
            ("PED_ECP_TOCONFIG", "TO", false), ("PED_ECP_EMERCANC", "EMER_CANCEL", true),
            ("PED_ECP_ENG", "ENGINE", true), ("PED_ECP_BLEED", "BLEED", true), ("PED_ECP_PRESS", "CAB_PRESS", true),
            ("PED_ECP_ELEC", "ELEC", true), ("PED_ECP_HYD", "HYD", true), ("PED_ECP_FUEL", "FUEL", true),
            ("PED_ECP_APU", "APU", true), ("PED_ECP_COND", "COND", true), ("PED_ECP_DOOR", "DOOR", true),
            ("PED_ECP_WHEEL", "WHEEL", true), ("PED_ECP_FCTL", "FCTL", true), ("PED_ECP_ALL", "ALL", false),
            ("PED_ECP_CLR_L", "CLR_LEFT", true), ("PED_ECP_STS", "STATUS", true), ("PED_ECP_RCL", "RCL", false),
            ("PED_ECP_CLR_R", "CLR_RIGHT", true),
        };
        /// <summary>Lluminositat de les pantalles de l'ECAM (0 … 1, en passos de 0,05): rotatius de 5 posicions de l'app.</summary>
        static readonly (string id, string lvar)[] FenixBrt =
        {
            ("PED_ECAM_UPPER_BRT", "A_DISPLAY_BRIGHTNESS_ECAM_U"), ("PED_ECAM_LOWER_BRT", "A_DISPLAY_BRIGHTNESS_ECAM_L"),
            // FLOOD LT MAIN PNL, INTEG LT MAIN PNL & PED i FLOOD LT PED (FNX32X_Interact_Knob_Increment_Template, 0 … 1)
            ("PED_FLOOD_LT_MAIN", "A_MIP_LIGHTING_FLOOD_MAIN"), ("PED_INTEG_LT_MAIN", "A_PED_LIGHTING_PEDESTAL"), ("PED_FLOOD_LT_PED", "A_MIP_LIGHTING_FLOOD_PEDESTAL"),
        };

        /// <summary>Llegendes de dalt / de baix: indicadors del tren (UNLK / triangle), autofre (DECEL / ON), BRK FAN (HOT / ON).</summary>
        static readonly (string id, string lvar, bool upper)[] FenixLegends =
        {
            ("MIP_GEAR_IND_0", "I_MIP_GEAR_1_U", true), ("MIP_GEAR_IND_0", "I_MIP_GEAR_1_L", false),
            ("MIP_GEAR_IND_1", "I_MIP_GEAR_2_U", true), ("MIP_GEAR_IND_1", "I_MIP_GEAR_2_L", false),
            ("MIP_GEAR_IND_2", "I_MIP_GEAR_3_U", true), ("MIP_GEAR_IND_2", "I_MIP_GEAR_3_L", false),
            ("MIP_AUTOBRK_LO", "I_MIP_AUTOBRAKE_LO_U", true), ("MIP_AUTOBRK_LO", "I_MIP_AUTOBRAKE_LO_L", false),
            ("MIP_AUTOBRK_MED", "I_MIP_AUTOBRAKE_MED_U", true), ("MIP_AUTOBRK_MED", "I_MIP_AUTOBRAKE_MED_L", false),
            ("MIP_AUTOBRK_MAX", "I_MIP_AUTOBRAKE_MAX_U", true), ("MIP_AUTOBRK_MAX", "I_MIP_AUTOBRAKE_MAX_L", false),
            ("MIP_BRK_FAN", "I_MIP_BRAKE_FAN_U", true), ("MIP_BRK_FAN", "I_MIP_BRAKE_FAN_L", false),
            ("PED_ENG_FIRE_1", "I_ENG_FIRE_1", true), ("PED_ENG_FIRE_1", "I_ENG_FAULT_1", false),
            ("PED_ENG_FIRE_2", "I_ENG_FIRE_2", true), ("PED_ENG_FIRE_2", "I_ENG_FAULT_2", false),
            ("PED_COCKPIT_DOOR", "I_PED_COCKPIT_DOOR_U", true), ("PED_COCKPIT_DOOR", "I_PED_COCKPIT_DOOR_L", false),
            // (2026-12-14) SIDE STICK PRIORITY: fletxa vermella a dalt i CAPT verd a baix (Cockpit_Behavior.xml)
            ("MIP_SIDESTICK_PRIORITY", "I_FC_SIDESTICK_PRIORITY_CAPT_ARROW", true), ("MIP_SIDESTICK_PRIORITY", "I_FC_SIDESTICK_PRIORITY_CAPT", false),
        };

        /// <summary>Rellotge: les tres pantalles (en el format de la pantalla) i el mode de la UTC.</summary>
        static readonly string[] FenixClock = { "N_MIP_CLOCK_CHRONO", "N_MIP_CLOCK_ELAPSED", "N_MIP_CLOCK_UTC", "N_MIP_CLOCK_MODE" };
        /// <summary>Indicador triple (agulles, ja en milers de PSI: acumulador, fre esquerre, fre dret) i palanca del tren (1 = avall).</summary>
        static readonly string[] FenixGear = { "N_HYD_PRESSURE_BRAKE_ACCU", "N_HYD_PRESSURE_BRAKE_LEFT", "N_HYD_PRESSURE_BRAKE_RIGHT", "S_MIP_GEAR" };

        /// <summary>Llums: element → L-var.</summary>
        static readonly (string id, string lvar)[] FenixLights =
        {
            ("MIP_FCU_AP1", "I_FCU_AP1"), ("MIP_FCU_AP2", "I_FCU_AP2"), ("MIP_FCU_ATHR", "I_FCU_ATHR"),
            ("MIP_FCU_LOC", "I_FCU_LOC"), ("MIP_FCU_APPR", "I_FCU_APPR"), ("MIP_FCU_EXPED", "I_FCU_EXPED"),
            ("MIP_EFIS_FD", "I_FCU_EFIS1_FD"), ("MIP_EFIS_LS", "I_FCU_EFIS1_LS"), ("MIP_EFIS_CSTR", "I_FCU_EFIS1_CSTR"),
            ("MIP_EFIS_WPT", "I_FCU_EFIS1_WPT"), ("MIP_EFIS_VORD", "I_FCU_EFIS1_VORD"), ("MIP_EFIS_NDB", "I_FCU_EFIS1_NDB"),
            ("MIP_EFIS_ARPT", "I_FCU_EFIS1_ARPT"),
            ("MIP_MASTER_WARN", "I_MIP_MASTER_WARNING_CAPT"), ("MIP_MASTER_CAUT", "I_MIP_MASTER_CAUTION_CAPT"),
            ("MIP_TERR_ON_ND_1", "I_MIP_GPWS_TERRAIN_ON_ND_CAPT_L"), ("MIP_TERR_ON_ND_2", "I_MIP_GPWS_TERRAIN_ON_ND_FO_L"),
            ("MIP_AUTO_LAND", "I_MIP_AUTOLAND_CAPT"),
            // tecles de l'ECAM amb llum (EMER CANC no en té: al FBW, que simula l'ECP, no té llum ni amb el test; I_ECAM_EMER_CANCEL del Fenix és la il·luminació del pedestal)
            ("PED_ECP_ENG", "I_ECAM_ENGINE"), ("PED_ECP_BLEED", "I_ECAM_BLEED"),
            ("PED_ECP_PRESS", "I_ECAM_CAB_PRESS"), ("PED_ECP_ELEC", "I_ECAM_ELEC"), ("PED_ECP_HYD", "I_ECAM_HYD"),
            ("PED_ECP_FUEL", "I_ECAM_FUEL"), ("PED_ECP_APU", "I_ECAM_APU"), ("PED_ECP_COND", "I_ECAM_COND"),
            ("PED_ECP_DOOR", "I_ECAM_DOOR"), ("PED_ECP_WHEEL", "I_ECAM_WHEEL"), ("PED_ECP_FCTL", "I_ECAM_FCTL"),
            ("PED_ECP_CLR_L", "I_ECAM_CLR_LEFT"), ("PED_ECP_STS", "I_ECAM_STATUS"), ("PED_ECP_CLR_R", "I_ECAM_CLR_RIGHT"),
            ("PED_ATC_FAIL", "I_XPDR_FAIL"),
        };

        /// <summary>Pantalla del FCU i QNH (en aquest ordre a la lectura).</summary>
        static readonly string[] FenixDisplay =
        {
            "N_FCU_SPEED", "B_FCU_SPEED_MACH", "B_FCU_SPEED_DASHED", "I_FCU_SPEED_MANAGED",          // 0-3
            "N_FCU_HEADING", "B_FCU_HEADING_DASHED", "I_FCU_HEADING_MANAGED", "B_FCU_TRACK_FPA_MODE", // 4-7
            "N_FCU_ALTITUDE", "I_FCU_ALTITUDE_MANAGED", "N_FCU_VS", "B_FCU_VERTICALSPEED_DASHED",     // 8-11
            "B_FCU_POWER", "S_FCU_ALTITUDE_SCALE",                                                    // 12-13
            "N_FCU_EFIS1_BARO_HPA", "N_FCU_EFIS1_BARO_INCH", "S_FCU_EFIS1_BARO_MODE", "I_FCU_EFIS1_QNH", // 14-17
            "A_FC_THROTTLE_LEFT_INPUT", "A_FC_THROTTLE_RIGHT_INPUT",                                    // 18-19 palanques de gas
        };

        // pantalla+QNH+palanques, llums, selectors, llegendes, rellotge i data
        const int FenixReadCount = 20 + 33 + 30 + 22 + 4 + 4 + 1 + 2 + 5 + 1 + 1 + 4 + 2 + 4;   // (+ 4: pantalla de l'XPDR)   // (+ RUD TRIM: 4 L-vars del Fenix) (+ GRAVITY GEAR: maneta i voltes)   // (lluminositats: ECAM i FLOOD / INTEG LT)   // (+ codi del transponedor)   // … + flaps + lluminositat de l'ECAM + GCS
        /// <summary>
        /// FLAPS del Fenix (PROVISIONAL, per confirmar amb Pere): es llegeixen dues L-vars candidates i cada canvi
        /// s'apunta al registre (finestra de lectura en directe); la que es mogui és la bona. S'aplica S_FC_FLAPS (0 … 4).
        /// </summary>
        static readonly string[] FenixFlapsCand = { "S_FC_FLAPS", "A_FC_FLAPS" };
        private readonly double?[] _fxFlapsRaw = new double?[2];
        private int? _fxFlaps;
        /// <summary>
        /// SPEED BRAKE del Fenix (A_FC_SPEEDBRAKE, mesurat per Pere al simulador): 0 = armat (GND SPLRS), 1 = RET,
        /// 2 = 1/2, 3 = FULL, continu entre RET i FULL. App: posició 0 (RET) … 1 (FULL) → Fenix 1 + 2·posició.
        /// </summary>
        const string FenixSpeedBrake = "A_FC_SPEEDBRAKE";
        private double? _fxSpdBrkRaw;
        private (float pos, bool armed)? _fxSpdBrk;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct FenixGlareStruct
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = FenixReadCount)]
            public double[] v;
        }

        // últim estat llegit del Fenix
        private panelAIR1000.FcuState? _fxFcu;
        private bool? _fxAltStep;
        private (bool p, int m, double v, bool hg)? _fxBaro;
        private readonly Dictionary<string, bool> _fxLights = new();
        private readonly Dictionary<string, int> _fxPos = new();
        private bool _fxData;
        private (float l, float r)? _fxThr;
        private readonly Dictionary<(string id, bool upper), bool> _fxLegends = new();
        private (string chr, string utc, string et)? _fxClock;
        private int _fxUtcBlink = -1;
        private (float accu, float left, float right)? _fxBrakes;   // indicador triple (milers de PSI)
        private bool? _fxGearDown;                                  // palanca del tren

        /// <summary>
        /// Palanca del Fenix (A_FC_THROTTLE_*_INPUT, mesurat al simulador: 1 REV FULL, 2 ralentí, 3 CL, 4 FLX MCT, 5 TO GA)
        /// → posició del quadrant de l'app (-1 REV FULL, 0 ralentí, 0,58 CL, 0,8 FLX MCT, 1 TO GA), lineal entre detents.
        /// </summary>
        private static float FenixLeverPos(double v)
        {
            double[] sim = { 1, 2, 3, 4, 5 };
            double[] app = { -1, 0, 0.58, 0.8, 1 };
            if (v <= sim[0]) return -1f;
            for (int i = 0; i < sim.Length - 1; i++)
                if (v <= sim[i + 1]) return (float)(app[i] + (v - sim[i]) / (sim[i + 1] - sim[i]) * (app[i + 1] - app[i]));
            return 1f;
        }

        /// <summary>Inversa de FenixLeverPos: posició de l'app (-1 … 1) → valor de la palanca del Fenix (1 … 5).</summary>
        private static double FenixLeverSim(float p)
        {
            double[] sim = { 1, 2, 3, 4, 5 };
            double[] app = { -1, 0, 0.58, 0.8, 1 };
            if (p <= app[0]) return 1;
            for (int i = 0; i < app.Length - 1; i++)
                if (p <= app[i + 1]) return sim[i] + (p - app[i]) / (app[i + 1] - app[i]) * (sim[i + 1] - sim[i]);
            return 5;
        }

        private void RegisterFenixGlareshield()
        {
            if (simconnect == null) return;
            var def = (DEFINITIONS)FenixReadDef;
            int n = 0;
            foreach (var name in FenixDisplay) { simconnect.AddToDataDefinition(def, "L:" + name, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var l in FenixLights) { simconnect.AddToDataDefinition(def, "L:" + l.lvar, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var p in FenixPos) { simconnect.AddToDataDefinition(def, "L:" + p.lvar, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var l in FenixLegends) { simconnect.AddToDataDefinition(def, "L:" + l.lvar, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var c in FenixClock) { simconnect.AddToDataDefinition(def, "L:" + c, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            // (agulles: només quan canvien 0,02 o més, és a dir, 20 PSI)
            foreach (var c in FenixGear) { simconnect.AddToDataDefinition(def, "L:" + c, "Number", SIMCONNECT_DATATYPE.FLOAT64, c.StartsWith("N_") ? 0.02f : 0f, SimConnect.SIMCONNECT_UNUSED); n++; }
            simconnect.AddToDataDefinition(def, "L:" + FenixSpeedBrake, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0.01f, SimConnect.SIMCONNECT_UNUSED); n++;
            foreach (var fc in FenixFlapsCand) { simconnect.AddToDataDefinition(def, "L:" + fc, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0.01f, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var b in FenixBrt) { simconnect.AddToDataDefinition(def, "L:" + b.lvar, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0.01f, SimConnect.SIMCONNECT_UNUSED); n++; }
            simconnect.AddToDataDefinition(def, "L:S_WR_GCS", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++;   // GCS (comptador: senar = premut)
            simconnect.AddToDataDefinition(def, "TRANSPONDER CODE:1", "Bco16", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++;   // codi ATC
            // pantalla del RUD TRIM: el Fenix no fa servir el RUDDER TRIM de l'MSFS; els valors són els del seu sistema (FenixSystem.exe)
            foreach (var r in FenixRud) { simconnect.AddToDataDefinition(def, "L:" + r, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            // GRAVITY GEAR: maneta fora (0/1) i voltes (0 … 3)
            simconnect.AddToDataDefinition(def, "L:S_HYD_GRAVITY_GEAR_HANDLE", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++;
            simconnect.AddToDataDefinition(def, "L:S_HYD_GRAVITY_GEAR_EXTEND_ROTATION", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0.01f, SimConnect.SIMCONNECT_UNUSED); n++;
            foreach (var x in FenixXpdr) { simconnect.AddToDataDefinition(def, "L:" + x, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            if (n != FenixReadCount) throw new InvalidOperationException("Fenix: el nombre de L-vars llegides no quadra amb FenixReadCount");
            simconnect.RegisterDataDefineStruct<FenixGlareStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)FenixReadReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);

            RegisterFenixRmp();
            RegisterFenixAcp();
            RegisterFenixOvhd();   // overhead nou (Form1.A320FenixOvhd.cs)
            // trim de profunditat (a part: canvia a cada fotograma mentre es mou i no ha de fer repassar tota la resta)
            var tdef = (DEFINITIONS)FenixTrimDef;
            simconnect.AddToDataDefinition(tdef, "L:" + FenixTrimLvar, "Number", SIMCONNECT_DATATYPE.FLOAT64, 1f, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<FenixTrimStruct>(tdef);
            simconnect.RequestDataOnSimObject((REQUESTS)FenixTrimReq, tdef, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        /// <summary>
        /// TRIM de profunditat del Fenix: L:A_FC_ELEVATOR_TRIM, posició absoluta en mil·lèsimes de grau (−4000 = 4 DN …
        /// 13500 = 13,5 UP). És la que escriu la roda de la cabina 3D (Interactions.xml, FNX32X_Interact_Wheel_ElevatorTrim).
        /// </summary>
        const string FenixTrimLvar = "A_FC_ELEVATOR_TRIM";
        const uint FenixTrimDef = 7301, FenixTrimReq = 7301;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct FenixTrimStruct { public double v; }
        private double _fxTrimNow = double.NaN, _fxTrimBase;
        private float? _fxTrimTarget;
        private DateTime _fxTrimLastSend;
        private System.Windows.Forms.Timer? _fxTrimTimer;

        // ── RMP (mesurat al Fenix, 2026-12-01): N_PED_RMPn_ACTIVE / _STDBY en kHz (121500 = 121.500); tecles momentànies
        //    S_PED_RMPn_<tecla> (comptador: +1 en prémer i +1 en deixar anar), llums I_PED_RMPn_<tecla> i I_PED_RMPn_SEL,
        //    S_PED_RMPn_POWER (1 = ON), tapa de NAV S_PED_RMPn_NAV_Cover (1 = oberta), rotatiu E_PED_RMPn_OUTER (enters) i
        //    E_PED_RMPn_INNER (decimals), ++ / --. (Tecles de l'app ILS / MLS = LS / GLS.)
        static readonly string[] FenixRmpKeys = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "AM", "NAV", "VOR", "ILS", "MLS", "ADF", "BFO", "XFER" };
        static readonly string[] FenixRmpLights = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "AM", "NAV", "VOR", "ILS", "MLS", "ADF", "BFO", "SEL" };
        const int FenixRmpPer = 4 + 13 + 1;   // ACTIVE, STDBY, POWER, NAV_Cover + llums + comptador del SWAP (XFER)
        const int FenixRmpXfer = 4 + 13;
        /// <summary>
        /// (Pere 2026-12-06) VHF3 en DATA: el Fenix guarda 118000 tant per a DATA com per a 118.000, i amb totes dues pantalles
        /// a 118000 no es pot saber pel valor on és el DATA. Es compten els SWAP llegits del simulador (S_PED_RMPn_XFER).
        /// </summary>
        private readonly long[] _fxRmpXferN = { -1, -1, -1 };
        private readonly bool[] _fxRmpDataStby = new bool[3];
        const uint FenixRmpDef = 7302, FenixRmpReq = 7302;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct FenixRmpStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = FenixRmpPer * 3)] public double[] v; }   // (RMP 1, 2 i el de l'overhead, 3)
        private double[]? _fxRmp;

        private void RegisterFenixRmp()
        {
            if (simconnect == null) return;
            var def = (DEFINITIONS)FenixRmpDef;
            for (int u = 1; u <= 3; u++)
            {
                string p = "PED_RMP" + u + "_";
                foreach (var n in new[] { "N_" + p + "ACTIVE", "N_" + p + "STDBY", "S_" + p + "POWER", "S_" + p + "NAV_Cover" })
                    simconnect.AddToDataDefinition(def, "L:" + n, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                foreach (var l in FenixRmpLights)
                    simconnect.AddToDataDefinition(def, "L:I_" + p + l, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                simconnect.AddToDataDefinition(def, "L:S_" + p + "XFER", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            }
            simconnect.RegisterDataDefineStruct<FenixRmpStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)FenixRmpReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        // ── ACP (FNX32X_Interior.xml, FNX32X_Interact_Knob_PushButton_ACP_Template): ACP1 = "ASP", ACP2 = "ASP2". Cada rotatiu:
        //    volum L:A_<acp>_<nom>_VOLUME (0 … 1, passos de 0,05) i estirat L:S_<acp>_<nom>_REC_LATCH (1 = estirat, escolta). ──
        static readonly (string app, string fx)[] FenixAcpKnobs =
        {
            ("VHF1", "VHF_1"), ("VHF2", "VHF_2"), ("VHF3", "VHF_3"), ("HF1", "HF_1"), ("HF2", "HF_2"), ("INT", "INT"), ("CAB", "CAB"),
            ("VOR1", "VOR_1"), ("VOR2", "VOR_2"), ("MKR", "MARKER"), ("ILS", "ILS"), ("X5", "MLS"), ("ADF1", "ADF_1"), ("ADF2", "ADF_2"),
            ("PA", "PA"),
        };
        static string FenixAcp(int u) => u == 0 ? "ASP" : u == 1 ? "ASP2" : "ASP3";   // (ASP3: l'ACP de l'overhead)
        /// <summary>Nom de la llum d'un rotatiu de l'ACP al Fenix (VOR 1 / 2 = NAV_1 / NAV_2, MLS = MLS_1).</summary>
        static string AcpRecLight(string fx) => fx switch { "VOR_1" => "NAV_1", "VOR_2" => "NAV_2", "MLS" => "MLS_1", _ => fx };
        static string AcpPrefix(int u) => u == 2 ? "ACP" : $"PED_ACP{u + 1}";
        const uint FenixAcpDef = 7303, FenixAcpReq = 7303;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct FenixAcpStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3 * (15 * 2 + FenixAcpKeyReads) + 15)] public double[] v; }   // (+15: llums dels rotatius de l'ACP3)
        // tecles: transmissió (S_<acp>_<nom>_SEND, momentànies; llum verd I_<acp>_<nom>_SEND i rètol CALL I_<acp>_<nom>_CALL),
        // VOICE i RESET (momentànies, llum I_<acp>_VOICE / _RESET) i INT / RAD (S_<acp>_INTRAD: 0 INT, 1 al mig, 2 RAD)
        static readonly (string app, string fx, bool call)[] FenixAcpTx =
        {
            ("VHF1", "VHF_1", true), ("VHF2", "VHF_2", true), ("VHF3", "VHF_3", true), ("HF1", "HF_1", true), ("HF2", "HF_2", true),
            ("INT", "INT", true), ("CAB", "CAB", true),
        };
        const int FenixAcpKeyReads = 7 * 2 + 1 + 2 + 1;   // SEND + CALL de les 7, PA SEND, VOICE, RESET, INTRAD
        private double[]? _fxAcp;

        private void RegisterFenixAcp()
        {
            if (simconnect == null) return;
            var def = (DEFINITIONS)FenixAcpDef;
            for (int u = 0; u < 3; u++)
                foreach (var (_, fx) in FenixAcpKnobs)
                {
                    simconnect.AddToDataDefinition(def, $"L:A_{FenixAcp(u)}_{fx}_VOLUME", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0.01f, SimConnect.SIMCONNECT_UNUSED);
                    simconnect.AddToDataDefinition(def, $"L:S_{FenixAcp(u)}_{fx}_REC_LATCH", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                }
            for (int u = 0; u < 3; u++)
            {
                string p = FenixAcp(u);
                foreach (var (_, fx, _) in FenixAcpTx)
                {
                    simconnect.AddToDataDefinition(def, $"L:I_{p}_{fx}_SEND", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                    simconnect.AddToDataDefinition(def, $"L:I_{p}_{fx}_CALL", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                }
                foreach (var n in new[] { $"I_{p}_PA_SEND", $"I_{p}_VOICE", $"I_{p}_RESET", $"S_{p}_INTRAD" })
                    simconnect.AddToDataDefinition(def, "L:" + n, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            }
            // (Pere 2026-12-05) llum de cada rotatiu de l'ACP3: I_ASP3_<nom>_REC (apagada si l'ACP3 no està en servei, p.ex. AUDIO
            // SWITCHING a NORM); al pedestal no es toca (s'encén amb l'estirat)
            foreach (var (_, fx) in FenixAcpKnobs)
                simconnect.AddToDataDefinition(def, $"L:I_ASP3_{AcpRecLight(fx)}_REC", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<FenixAcpStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)FenixAcpReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        private void OnFenixAcp(double[] v)
        {
            if (_xp != null && _xp.A320Loaded) return;
            _fxAcp = v;
            ApplyFenixAcp();
        }

        private void ApplyFenixAcp()
        {
            var ov = _a320Overhead;
            if (ov == null || _fxAcp is not double[] v || !IsA320Fenix() || (_xp != null && _xp.A320Loaded)) return;
            int k = 0;
            for (int u = 0; u < 3; u++)
                foreach (var (app, _) in FenixAcpKnobs)
                {
                    string id = $"{AcpPrefix(u)}_VOL_{app}";
                    ov.SetPosition(id + "#VOL", (int)Math.Round(Math.Clamp(v[k++], 0, 1) * panelAIR1000.OhAcpVol.Steps));
                    ov.SetPosition(id, v[k++] > 0.5 ? 1 : 0);
                }
            for (int u = 0; u < 3; u++)
            {
                string p = AcpPrefix(u);
                foreach (var (app, _, _) in FenixAcpTx)
                {
                    ov.SetLight($"{p}_CALL_{app}", v[k++] > 0.5);
                    ov.SetLight($"{p}_CALL_{app}#CALL", v[k++] > 0.5);
                }
                ov.SetLight(p + "_PA", v[k++] > 0.5);
                ov.SetLight(p + "_VOICE", v[k++] > 0.5);
                ov.SetLight(p + "_RESET", v[k++] > 0.5);
                ov.SetPosition(p + "_INT_RAD", (int)Math.Round(Math.Clamp(v[k++], 0, 2)));
            }
            foreach (var (app, _) in FenixAcpKnobs) ov.SetLight($"ACP_VOL_{app}", v[k++] > 0.5);
        }

        /// <summary>Ordre d'un rotatiu de l'ACP cap al Fenix ("ON" / "OFF" estirar / empènyer, "VOL:n" volum). true si l'ha gestionada.</summary>
        private bool TrySendFenixAcp(string id, string cmd)
        {
            if (id.StartsWith("PED_ACP") && id.Length > 9)
            {
                string p = FenixAcp(Math.Clamp(id[7] - '1', 0, 2)), key = id[9..];
                if (key == "INT_RAD")
                {
                    if (!cmd.StartsWith("POS:") || !int.TryParse(cmd.AsSpan(4), out int ir)) return true;
                    string irv = $"S_{p}_INTRAD";
                    SendGenericRpn(Set(irv, Math.Clamp(ir, 0, 2)));
                    // (Pere 2026-12-13) RAD és momentani, com a la cabina (…3Position_SingleHold_Template, TEMP_STATE 2): torna al mig
                    // (només la cabina el torna sola, i si s'hi ha tocat amb el ratolí: escrit des de l'app es quedava encallat)
                    if (ir >= 2) Task.Delay(350).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn($"(L:{irv}) 2 == if{{ 1 (>L:{irv}) }}"))); } catch { } });
                    return true;
                }
                if (cmd == "PUSH")
                {
                    if (key == "VOICE" || key == "RESET") { FenixMomentary($"S_{p}_{key}"); return true; }
                    if (key == "PA") { FenixMomentary($"S_{p}_PA_SEND"); return true; }
                    foreach (var (tapp, fx, _) in FenixAcpTx)
                        if (key == "CALL_" + tapp) { FenixMomentary($"S_{p}_{fx}_SEND"); return true; }
                }
            }
            if (!id.StartsWith("PED_ACP") || id.Length < 13 || !id[8..].StartsWith("_VOL_")) return false;
            int u = Math.Clamp(id[7] - '1', 0, 2);
            string app = id[13..];
            foreach (var (a, fx) in FenixAcpKnobs)
                if (a == app)
                {
                    string p = FenixAcp(u);
                    if (cmd == "ON" || cmd == "OFF") SendGenericRpn(Set($"S_{p}_{fx}_REC_LATCH", cmd == "ON" ? 1 : 0));
                    else if (cmd.StartsWith("VOL:") && int.TryParse(cmd.AsSpan(4), out int n))
                        SendGenericRpn($"{(Math.Clamp(n, 0, panelAIR1000.OhAcpVol.Steps) / (double)panelAIR1000.OhAcpVol.Steps).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} (>L:A_{p}_{fx}_VOLUME)");
                    return true;
                }
            return false;
        }

        private void OnFenixRmp(double[] v)
        {
            if (_xp != null && _xp.A320Loaded) return;
            _fxRmp = v;
            ApplyFenixRmp();
        }

        private void ApplyFenixRmp()
        {
            var ov = _a320Overhead;
            if (ov == null || _fxRmp is not double[] v || !IsA320Fenix() || (_xp != null && _xp.A320Loaded)) return;
            static string Freq(double khz) { long k = (long)Math.Round(khz); return k <= 0 ? "" : $"{k / 1000}.{k % 1000:000}"; }
            for (int u = 0; u < 3; u++)
            {
                int o = u * FenixRmpPer; string p = u == 2 ? "RMP" : "PED_RMP" + (u + 1);   // (el tercer és el de l'overhead)
                // (mesurat al Fenix) amb NAV: ADF en desenes d'Hz (35000 = 350.0); VOR / ILS amb la pantalla STBY en mode rumb
                // (valor de 0 a 359) es mostra "C-xxx"
                bool lit(int i) => v[o + 4 + i] > 0.5;   // ordre de FenixRmpLights: 6 NAV, 7 VOR, 8 ILS, 10 ADF
                bool navOn = lit(6), adf = navOn && lit(10), vorIls = navOn && (lit(7) || lit(8));
                static string Adf(double x) => x <= 0 ? "" : (x / 100.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                string act = adf ? Adf(v[o]) : Freq(v[o]);
                double sbv = v[o + 1];
                string sby = adf ? Adf(sbv) : vorIls && sbv >= 0 && sbv < 1000 ? $"C-{(int)Math.Round(sbv):000}" : Freq(sbv);
                // (Pere 2026-12-06, mesurat al Fenix) VHF3 en mode DATA: el Fenix hi guarda 118000 i la pantalla diu "dAtA"
                // (també a STBY després d'un SWAP). Als tres RMP (Pere 2026-12-06: també als del pedestal).
                // (Pere 2026-12-06, captura: ACTIVE dAtA i STBY 118.000) si totes dues valen 118000, només l'ACTIVE és dAtA
                // SWAP: comptador +1 en prémer i +1 en deixar anar → premudes = (n + 1) / 2
                long xn = ((long)Math.Round(v[o + FenixRmpXfer]) + 1) / 2;
                if (lit(2) && _fxRmpXferN[u] >= 0 && xn != _fxRmpXferN[u] && ((xn - _fxRmpXferN[u]) & 1) == 1) _fxRmpDataStby[u] = !_fxRmpDataStby[u];
                _fxRmpXferN[u] = xn;
                bool aD = Math.Abs(v[o] - 118000) < 0.5, sD = Math.Abs(sbv - 118000) < 0.5;
                if (aD != sD) _fxRmpDataStby[u] = sD;      // (només una a 118000: aquella és la del DATA)
                else if (!aD) _fxRmpDataStby[u] = false;
                if (lit(2) && (aD || sD))
                {
                    if (_fxRmpDataStby[u]) sby = "dAtA"; else act = "dAtA";
                }
                // (Pere 2026-12-05) RMP3 de l'overhead apagat (S_PED_RMP3_POWER = 0): pantalles fosques, com al Fenix
                if (u == 2 && v[o + 2] <= 0.5) { act = ""; sby = ""; }
                // (Pere 2026-12-06) prova de llums (ANN LT a TEST): tots els segments i punts, si l'RMP està encès
                if (_fxAnnTest && v[o + 2] > 0.5) { act = "8.8.8.8.8.8."; sby = "8.8.8.8.8.8."; }
                ov.SetDisplay(p + "_ACTIVE", act);
                ov.SetDisplay(p + "_STBY", sby);
                ov.SetPosition(p + "_ON_OFF", v[o + 2] > 0.5 ? 0 : 1);          // app 0 = ON (amunt)
                ov.SetPosition(p + "_NAV_GUARD", v[o + 3] > 0.5 ? 1 : 0);       // 1 = tapa oberta
                ov.SetKeyHidden(p + "_LOAD", true);                             // (LOAD només el té el FBW)
                ov.SetKeyHidden("PED_ECP_EMERCANC_GUARD", false);               // (tapa de l'EMER CANC: el Fenix en té)
                ov.SetWxV2(false);                                               // (WXR de l'app: el del v2 només amb el v2)
                ov.SetIsisV2(null);                                              // (ISIS pintada per l'app: només amb el v2)
                ov.ClearAcpLitSim();                                            // (LED dels rotatius de l'ACP: els del v2 no es queden)
                ov.SetKeyLabel(p + "_ADF", "ADF"); ov.SetKeyLabel(p + "_BFO", "BFO");   // rètols del Fenix
                ov.SetKeyLabel(p + "_ILS", "LS"); ov.SetKeyLabel(p + "_MLS", "GLS");    // (el ToLiss hi posa ILS / MLS)
                for (int i = 0; i < FenixRmpLights.Length; i++) ov.SetLight(p + "_" + FenixRmpLights[i], v[o + 4 + i] > 0.5);
            }
        }

        /// <summary>Ordre de l'RMP cap al Fenix. Retorna true si l'ha gestionada.</summary>
        private bool TrySendFenixRmp(string id, string cmd)
        {
            if (!id.StartsWith("PED_RMP")) return false;
            string p = id.Length > 8 ? id[..8] : id;   // "PED_RMP1"
            string key = id.Length > 9 ? id[9..] : "";
            if (key == "TUNING_KNOB")
            {
                string lv = "E_" + p + (cmd.EndsWith("_FINE") ? "_INNER" : "_OUTER");
                SendGenericRpn(cmd.StartsWith("INC") ? Inc(lv) : Dec(lv));
                return true;
            }
            if (key == "NAV_GUARD") { SendGenericRpn(Set("S_" + p + "_NAV_Cover", cmd == "OPEN" ? 1 : 0)); return true; }
            if (key == "ON_OFF" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int pp)) { SendGenericRpn(Set("S_" + p + "_POWER", pp == 0 ? 1 : 0)); return true; }
            if (cmd == "PUSH" && Array.IndexOf(FenixRmpKeys, key) >= 0)
            {
                string lv = "S_" + p + "_" + key;
                SendGenericRpn(Inc(lv));
                Task.Delay(150).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(Even(lv)))); } catch { } });
                return true;
            }
            return false;
        }

        private void OnFenixTrim(double v)
        {
            if (_xp != null && _xp.A320Loaded) return;
            _fxTrimNow = v / 1000.0;
            if (IsA320Fenix()) _a320Overhead?.SetTrim((float)_fxTrimNow);
        }

        /// <summary>Roda de l'app → Fenix: BEGIN (punt de partida) i DELTA:x (graus girats des de BEGIN, 1 volta = 2°).</summary>
        private void FenixTrimCmd(string cmd)
        {
            if (cmd == "BEGIN") { _fxTrimBase = _fxTrimTarget ?? (double.IsNaN(_fxTrimNow) ? 0 : _fxTrimNow); return; }
            if (!cmd.StartsWith("DELTA:") || !float.TryParse(cmd.AsSpan(6), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float d)) return;
            _fxTrimTarget = (float)Math.Clamp(_fxTrimBase + d, -4.0, 13.5);
            FenixTrimSend();
        }

        private void FenixTrimSend()
        {
            if (_fxTrimTarget is not float tg) return;
            // l'RPN genèric és una sola «bústia» que el simulador llegeix un cop per fotograma: com a molt un cada 35 ms
            // (el que quedi pendent, l'envia el temporitzador)
            if ((DateTime.UtcNow - _fxTrimLastSend).TotalMilliseconds < 35)
            {
                if (_fxTrimTimer == null)
                {
                    _fxTrimTimer = new System.Windows.Forms.Timer { Interval = 40 };
                    _fxTrimTimer.Tick += (s, a) => { _fxTrimTimer!.Stop(); FenixTrimSend(); };
                }
                if (!_fxTrimTimer.Enabled) _fxTrimTimer.Start();
                return;
            }
            _fxTrimLastSend = DateTime.UtcNow;
            _fxTrimTarget = null;
            int raw = (int)Math.Round(tg * 1000.0);
            SendGenericRpn($"{raw} (>L:{FenixTrimLvar})");
        }

        /// <summary>Polsador momentani del Fenix: +1 en prémer i, 150 ms després, el comptador fins a parell (deixar anar).</summary>
        private string? _fxXpdr;   // codi ATC llegit (4 xifres)
        private string? _fxRud;    // pantalla del RUD TRIM
        static readonly string[] FenixRud = { "N_FC_RUDDER_TRIM", "N_FC_RUDDER_TRIM_DECIMAL", "B_FC_RUDDER_TRIM", "B_FC_RUDDER_TRIM_DASHED" };
        private string? _fxRudRaw;   // (PROVISIONAL: valors crus, al registre quan canvien)
        private (bool handle, float turns)? _fxGrav;
        /// <summary>Pantalla del RUD TRIM del Fenix: valor (amb o sense decimals) + xifra decimal a part, alimentació i guions.</summary>
        internal static string FenixRudText(double val, double dec, bool power, bool dashed)
        {
            if (!power) return "";
            if (dashed) return " ---";
            // (registre 2026-12-03, trim cap a la dreta: N_FC_RUDDER_TRIM es queda a 0 i …_DECIMAL porta tot el valor en
            //  dècimes, 13 = R 1.3. Cap a l'esquerra encara no comprovat: si arriba negatiu o amb N_FC_RUDDER_TRIM < 0, és L)
            double deg = Math.Abs(dec) / 10.0;
            if (dec < 0 || val < 0) deg = -deg;
            return RudText(deg);
        }
        /// <summary>Trim del timó (graus, + cap a la dreta) → text de la pantalla del RUD TRIM: "L 0.7", "R 1.2", "  0.0".</summary>
        internal static string RudText(double deg)
        {
            double a = Math.Round(Math.Abs(deg), 1);
            string s = a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return (a < 0.05 ? " " : deg < 0 ? "L" : "R") + (a >= 10 ? "" : " ") + s;
        }
        /// <summary>Codi del transponedor (BCO16: cada xifra octal en un nibble) → text de 4 xifres.</summary>
        /// <summary>(Pere 2026-12-13) pantalla de l'XPDR tal com la publica el Fenix (mesurat en viu, 3.0): codi en ús, codi que
        /// s'escriu (-1 = cap), xifres que es veuen (0 … 4) i alimentació de la pantalla.</summary>
        static readonly string[] FenixXpdr = { "N_FREQ_XPDR_SELECTED", "N_FREQ_STANDBY_XPDR_SELECTED", "N_PED_XPDR_CHAR_DISPLAYED", "B_PED_XPDR" };
        private string? _fxXpdrRaw;
        /// <summary>Text de la pantalla de l'XPDR del Fenix: apagada sense corrent; mentre s'escriu o s'esborra (CLR lent: una
        /// xifra, començant per la dreta; CLR ràpid: totes), les mateixes xifres que a la cabina.</summary>
        internal static string FenixXpdrText(double sel, double stby, double chars, double power, string simCode)
        {
            if (power < 0.5) return "";
            int n = (int)Math.Round(Math.Clamp(chars, 0, 4));
            if (n == 0 && sel == 0 && stby == 0) return simCode;   // (el Fenix encara no les ha publicat)
            if (n == 0) return "";
            // (Pere 2026-12-13) amb 4 xifres, el codi en ús: en començar un vol el que s'escriu val 0 i l'app ensenyava 0000 (al VC, 2000)
            string s = ((int)Math.Round(Math.Max(0, n == 4 ? sel : stby))).ToString(new string('0', n));
            return (s.Length > 4 ? s[^4..] : s).PadRight(4);
        }
        internal static string XpdrText(double bco) => ((int)Math.Round(bco) & 0xFFFF).ToString("X4");

        private void FenixMomentary(string lv, int ms = 150)
        {
            SendGenericRpn(Inc(lv));
            Task.Delay(ms).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(Even(lv)))); } catch { } });
        }

        /// <summary>(Pere 2026-12-13) voltes de la manovella del GRAVITY GEAR (0 … 3). MSFS 2020: voltes a …_EXTEND_ROTATION i
        /// …_EXTEND = 1 a les 3; MSFS 2024: les voltes són …_EXTEND mateixa (Interactions.xml de cada paquet).</summary>
        private string FenixGravTurns(double turns)
        {
            string t = turns.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            return _isMsfs2024 ? $"{t} (>L:S_HYD_GRAVITY_GEAR_EXTEND)"
                : $"{t} (>L:S_HYD_GRAVITY_GEAR_EXTEND_ROTATION) {(turns >= 2.999 ? 1 : 0)} (>L:S_HYD_GRAVITY_GEAR_EXTEND)";
        }

        /// <summary>Ordre del panell cap al Fenix. Retorna true si l'ha gestionada.</summary>
        private bool TrySendFenix(string id, string cmd)
        {
            if (simconnect == null || !IsA320Fenix()) return false;
            foreach (var c in FenixCmds)
                if (c.id == id && c.cmd == cmd)
                {
                    SendGenericRpn(c.press);
                    if (c.release != null)
                    {
                        string rel = c.release;
                        Task.Delay(150).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(rel))); } catch { } });
                    }
                    return true;
                }
            if (TrySendFenixOvhd(id, cmd)) return true;   // overhead nou (Form1.A320FenixOvhd.cs)
            if (id == "MIP_THROTTLE")
            {
                // palanques arrossegades a l'app: "BOTH:v", "LEFT:v" o "RIGHT:v" (v = posició de l'app, -1 … 1)
                int c = cmd.IndexOf(':');
                if (c < 0 || !float.TryParse(cmd.AsSpan(c + 1), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float v)) return true;
                string sim = FenixLeverSim(v).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
                string which = cmd[..c];
                var rpn = new System.Text.StringBuilder();
                if (which != "RIGHT") rpn.Append($"{sim} (>L:A_FC_THROTTLE_LEFT_INPUT) ");
                if (which != "LEFT") rpn.Append($"{sim} (>L:A_FC_THROTTLE_RIGHT_INPUT)");
                SendGenericRpn(rpn.ToString().Trim());
                return true;
            }
            if (id == "PED_TRIM") { FenixTrimCmd(cmd); return true; }
            if (id == "PED_ECP_EMERCANC_GUARD") { if (cmd is "OPEN" or "CLOSE") SendGenericRpn(Set("S_ECAM_EMER_CANCEL_Cover", cmd == "OPEN" ? 1 : 0)); return true; }
            if (TrySendFenixRmp(id, cmd)) return true;
            if (TrySendFenixAcp(id, cmd)) return true;
            // ATC: tecles del codi i IDENT (polsadors momentanis del Fenix)
            if (cmd == "PUSH" && id.StartsWith("PED_ATC_KEY_")) { FenixMomentary("S_PED_ATC_" + id[12..], 70); return true; }   // (toc curt: dos CLR seguits no es trepitgen)
            if (cmd == "PUSH" && id == "PED_ATC_IDENT") { FenixMomentary("S_XPDR_IDENT"); return true; }
            if (cmd == "PUSH" && id == "PED_AIDS_PRINT") { FenixMomentary("S_PED_AIDS_PRINT"); return true; }
            if (cmd == "PUSH" && id == "PED_DFDR_EVENT") { FenixMomentary("S_PED_DFDR_EVENT"); return true; }
            if (cmd == "PUSH" && id == "PED_COCKPIT_DOOR_VIDEO") { FenixMomentary("S_PED_COCKPIT_DOOR_VIDEO"); return true; }
            if (cmd == "PUSH" && id == "PED_RUD_TRIM_RESET") { FenixMomentary("S_FC_RUDDER_TRIM_RESET"); return true; }
            // GRAVITY GEAR: com la cabina 3D (FNX32X_Interact_Emergency_Gear_Lever_Template): maneta fora i 3 voltes = estesa
            if (id == "PED_GRAVITY_GEAR" && (cmd == "DOWN" || cmd == "UP"))
            {
                SendGenericRpn(cmd == "DOWN"
                    ? "1 (>L:S_HYD_GRAVITY_GEAR_HANDLE) " + FenixGravTurns(3)
                    : "0 (>L:S_HYD_GRAVITY_GEAR_EXTEND) 0 (>L:S_HYD_GRAVITY_GEAR_EXTEND_ROTATION) 0 (>L:S_HYD_GRAVITY_GEAR_HANDLE)");
                return true;
            }
            // manovella (captura 215): maneta fora / guardada i voltes (0 … 3; a 3 voltes, estesa)
            if (id == "PED_GRAVITY_GEAR" && cmd.StartsWith("HANDLE:"))
            {
                bool outH = cmd == "HANDLE:1";
                // (com a la cabina 3D: amb el tren estès per gravetat, el Fenix no deixa guardar la manovella; l'app hi torna)
                if (!outH && _fxGrav is var (_, ft) && ft > 2.99f)
                {
                    int back = 1000 + (int)Math.Round(ft * 100);   // (passat el marge en què l'app no accepta lectures després d'un toc)
                    Task.Delay(900).ContinueWith(_ => { try { BeginInvoke(new Action(() => _a320Overhead?.SetPosition("PED_GRAVITY_CRANK", back))); } catch { } });
                    return true;
                }
                SendGenericRpn($"{(outH ? 1 : 0)} (>L:S_HYD_GRAVITY_GEAR_HANDLE)");
                return true;
            }
            if (id == "PED_GRAVITY_GEAR" && cmd.StartsWith("TURNS:")
                && double.TryParse(cmd.AsSpan(6), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double turns))
            {
                turns = Math.Clamp(turns, 0, 3);
                SendGenericRpn(FenixGravTurns(turns));
                return true;
            }
            // tecles de l'ECAM (polsadors momentanis del Fenix: comptador, +1 en prémer i en deixar anar) i GCS del radar
            if (cmd == "PUSH")
                foreach (var e in FenixEcp)
                    if (e.id == id) { FenixMomentary("S_ECAM_" + e.fx); return true; }
            if (id == "PED_WX_GCS") { if (cmd == "POS:0") FenixMomentary("S_WR_GCS"); return true; }   // (palanca amb molla: només el toc cap a OFF)
            // lluminositat de l'ECAM: posició 0 … 4 → 0 … 1
            if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int bp))
                foreach (var (bid, blv) in FenixBrt)
                    if (bid == id)
                    {
                        _fxPos[id] = bp;
                        SendGenericRpn($"{(Math.Clamp(bp, 0, 8) / 8.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} (>L:{blv})");
                        return true;
                    }
            // FLAPS: posició 0 … 4 (provisional: S_FC_FLAPS)
            if (id == "PED_FLAPS")
            {
                if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int fp))
                    SendGenericRpn($"{Math.Clamp(fp, 0, 4)} (>L:{FenixFlapsCand[0]})");
                return true;
            }
            // SPEED BRAKE: posició contínua (RET 1 … FULL 3), armar (0) i desarmar (1, RET)
            if (id == "PED_SPEEDBRAKE")
            {
                var ic = System.Globalization.CultureInfo.InvariantCulture;
                if (cmd.StartsWith("POS:") && float.TryParse(cmd.AsSpan(4), System.Globalization.NumberStyles.Float, ic, out float sp))
                    SendGenericRpn($"{(1 + 2 * Math.Clamp(sp, 0f, 1f)).ToString("0.###", ic)} (>L:{FenixSpeedBrake})");
                else if (cmd == "ARM") SendGenericRpn($"0 (>L:{FenixSpeedBrake})");
                else if (cmd == "DISARM") SendGenericRpn($"1 (>L:{FenixSpeedBrake})");
                return true;
            }
            if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int pos))
                foreach (var p in FenixPos)
                    if (p.id == id)
                    {
                        if (p.toSim != null && (pos < 0 || pos >= p.toSim.Length)) return true;
                        _fxPos[id] = pos;
                        SendGenericRpn(Set(p.lvar, p.toSim == null ? pos : p.toSim[pos]));
                        return true;
                    }
            return false;
        }

        /// <summary>Lectura del Fenix (només arriba quan canvia algun valor).</summary>
        private void OnFenixData(double[] v)
        {
            // (es guarda sempre: la primera lectura pot arribar abans que l'app sàpiga que l'avió és el Fenix, i
            //  després només arriben canvis; ApplyFenixState ja comprova que sigui el Fenix abans d'aplicar res)
            if (_xp != null && _xp.A320Loaded) return;
            _fxData = true;
            bool powered = v[12] > 0.5, mach = v[1] > 0.5, trk = v[7] > 0.5;
            double spd = mach && v[0] > 2 ? v[0] / 100.0 : v[0];      // (per si el Mach arriba com a 78 en lloc de 0.78)
            double vs = v[10];
            // (Pere 2026-12-13, Fenix 3.0) en TRK-FPA, N_FCU_VS ve en mil·lèsimes de grau: 900 = +0.9
            double fpa = Math.Abs(vs) >= 100 ? vs / 1000.0 : Math.Abs(vs) >= 10 ? vs / 10.0 : vs;
            _fxFcu = new panelAIR1000.FcuState(powered,
                spd, mach, v[2] > 0.5, v[3] > 0.5,
                v[4], v[5] > 0.5, v[6] > 0.5, trk,
                v[8], v[9] > 0.5,
                vs, fpa, v[11] > 0.5,
                FbwStyle: true);
            _fxAltStep = v[13] > 0.5;
            bool hpa = v[16] > 0.5;
            double inch = v[15] > 100 ? v[15] / 100.0 : v[15];       // (per si arriba com a 2992)
            _fxBaro = (powered, v[17] > 0.5 ? 1 : 0, hpa ? v[14] : inch, !hpa);
            _fxThr = (FenixLeverPos(v[18]), FenixLeverPos(v[19]));
            int k = FenixDisplay.Length;
            double xpFail = 0;
            foreach (var (id, _) in FenixLights)
            {
                double lv = v[k++];
                // (el llum FAIL de la cabina s'encén amb qualsevol valor diferent de 0)
                if (id == "PED_ATC_FAIL") { xpFail = lv; _fxLights[id] = lv != 0; }
                else _fxLights[id] = lv > 0.5;
            }
            double gravExt = 0;
            foreach (var (id, _, toSim) in FenixPos)
            {
                if (id == "PED_GRAVITY_GEAR") { gravExt = v[k++]; _fxPos[id] = gravExt >= (_isMsfs2024 ? 2.99 : 0.5) ? 1 : 0; continue; }
                int raw = (int)Math.Round(v[k++]);
                int idx = toSim == null ? raw : Array.IndexOf(toSim, raw);
                if (idx >= 0) _fxPos[id] = idx;
            }
            foreach (var (id, _, upper) in FenixLegends) _fxLegends[(id, upper)] = v[k++] > 0.5;
            // rellotge (mesurat al Fenix): els valors són el que surt a la pantalla, en decimal: cronòmetre MMSS, ET HHMM,
            // UTC HHMMSS (o la data MMDDAA); -1 = pantalla apagada
            double chr = v[k++], et = v[k++], utc = v[k++];
            int mode = (int)Math.Round(v[k++]);
            static string Pairs(double val, int n) { var s = ((long)Math.Round(Math.Max(0, val))).ToString(new string('0', n * 2)); s = s[^(n * 2)..]; return n == 2 ? $"{s[..2]}:{s[2..]}" : $"{s[..2]}:{s[2..4]}:{s[4..]}"; }
            string chrTxt = chr < 0 ? "" : Pairs(chr, 2);
            string etTxt = et < 0 ? "" : Pairs(et, 2);
            string utcTxt = utc < 0 ? "" : Pairs(utc, 3);
            // mode: -1 hora, -2 data (DATE premut), 0..4 posada en hora (SET), cada DATE passa al següent i fa pampallugues:
            // 0 minuts, 1 hores (HH:MM, sense segons), 2 any, 3 mes, 4 dia (data MM:DD:AA); després torna a 0
            int blink = mode switch { 0 => 1, 1 => 0, 2 => 2, 3 => 0, 4 => 1, _ => -1 };
            if ((mode == 0 || mode == 1) && utcTxt.Length == 8) utcTxt = utcTxt[..6] + "  ";
            _fxClock = (chrTxt, utcTxt, etTxt);
            _fxUtcBlink = blink;
            _fxBrakes = ((float)v[k++], (float)v[k++], (float)v[k++]);
            _fxGearDown = v[k++] > 0.5;
            // SPEED BRAKE: 0 armat, 1 RET … 3 FULL (s'apunta també al registre, per a la finestra de lectura en directe)
            double sbr = v[k++];
            _fxSpdBrk = sbr < 0.5 ? (0f, true) : ((float)Math.Clamp((sbr - 1) / 2, 0, 1), false);
            if (_fxSpdBrkRaw is not double old || Math.Abs(old - sbr) > 0.001)
            {
                _fxSpdBrkRaw = sbr;
                try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FENIX SPEEDBRAKE {DateTime.Now:HH:mm:ss}] {FenixSpeedBrake} = {sbr.ToString(System.Globalization.CultureInfo.InvariantCulture)}"); } catch { }
            }
            // FLAPS (provisional): les dues candidates s'apunten al registre quan canvien
            for (int fi = 0; fi < FenixFlapsCand.Length; fi++)
            {
                double fv = v[k++];
                if (_fxFlapsRaw[fi] is not double fo || Math.Abs(fo - fv) > 0.001)
                {
                    _fxFlapsRaw[fi] = fv;
                    try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FENIX FLAPS {DateTime.Now:HH:mm:ss}] {FenixFlapsCand[fi]} = {fv.ToString(System.Globalization.CultureInfo.InvariantCulture)}"); } catch { }
                }
                if (fi == 0) _fxFlaps = (int)Math.Round(Math.Clamp(fv, 0, 4));
            }
            // lluminositat de l'ECAM (0 … 1) → posició del rotatiu de l'app (0 … 8)
            foreach (var (bid, _) in FenixBrt) _fxPos[bid] = (int)Math.Round(Math.Clamp(v[k++], 0, 1) * 8);
            // GCS del radar (polsador momentani del Fenix, comptador): mentre és senar (premut a la VC), la palanca de l'app a OFF
            _fxPos["PED_WX_GCS"] = ((long)Math.Round(v[k++]) & 1) == 1 ? 0 : 1;
            string xpSim = XpdrText(v[k++]);
            double rv = v[k++], rd = v[k++], rp = v[k++], rdash = v[k++];
            _fxRud = FenixRudText(rv, rd, rp > 0.5, rdash > 0.5);
            var ic0 = System.Globalization.CultureInfo.InvariantCulture;
            string rraw = $"{rv.ToString(ic0)} {rd.ToString(ic0)} {rp.ToString(ic0)} {rdash.ToString(ic0)}";
            if (rraw != _fxRudRaw)
            {
                _fxRudRaw = rraw;
                try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FENIX RUDTRIM {DateTime.Now:HH:mm:ss}] val dec pwr dashed = {rraw} -> \"{_fxRud}\""); } catch { }
            }
            // GRAVITY GEAR: al 2020 les voltes són a S_HYD_GRAVITY_GEAR_EXTEND_ROTATION; al 2024, a S_HYD_GRAVITY_GEAR_EXTEND mateixa
            bool gravOut = v[k++] > 0.5; double gravRot = v[k++];
            _fxGrav = (gravOut, (float)(_isMsfs2024 ? gravExt : gravRot));
            double xSel = v[k++], xStby = v[k++], xChars = v[k++], xPow = v[k++];
            _fxXpdr = FenixXpdrText(xSel, xStby, xChars, xPow, xpSim);
            string xraw = $"{xpFail.ToString(ic0)} {xPow.ToString(ic0)}";
            if (xraw != _fxXpdrRaw)
            {
                _fxXpdrRaw = xraw;
                try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FENIX XPDR {DateTime.Now:HH:mm:ss}] fail power = {xraw}"); } catch { }
            }
            ApplyFenixState();
        }

        private void ApplyFenixState()
        {
            var ov = _a320Overhead;
            if (ov == null || !_fxData || !IsA320Fenix() || (_xp != null && _xp.A320Loaded)) return;
            ov.SimDriven = true;
            if (_msReg != null) ov.SetRegistration(_msReg);   // matrícula (ATC ID de l'MSFS, igual que al FlyByWire)
            if (_fxFcu != null) ov.SetFcu(FxTestFcu(_fxFcu));
            if (_fxAltStep is bool st) ov.SetKnobRing("MIP_FCU_ALT", st);
            if (_fxBaro is var (bp, bm, bv, bh)) ov.SetBaro(bp, _fxAnnTest && bp ? 3 : bm, bv, bh);   // (3: prova de llums)
            if (_fxThr is var (tl, tr)) ov.SetThrottle(tl, tr);
            foreach (var kv in _fxLights) ov.SetLight(kv.Key, kv.Value);
            foreach (var kv in _fxPos) ov.SetPosition(kv.Key, kv.Value);
            foreach (var kv in _fxLegends)
                ov.SetLegend(kv.Key.id, kv.Key.upper ? (kv.Value ? 1f : 0f) : null, kv.Key.upper ? null : (kv.Value ? 1f : 0f));
            FxSetClock(ov);
            if (_fxBrakes is var (ba, bl, br)) ov.SetBrakeGauge(ba, bl, br);
            if (_fxGearDown is bool gd) ov.SetGearLever(gd);
            if (_fxSpdBrk is var (sbp, sba)) ov.SetSpeedBrake(sbp, sba);
            if (_fxFlaps is int fxf) ov.SetFlaps(fxf);
            ApplyFenixRmp();
            ApplyFenixAcp();
            ApplyFenixOvhd();
            if (_fxXpdr != null) ov.SetDisplay("PED_ATC_CODE", FxTest(_fxXpdr, "8888")!);
            if (_fxRud != null) ov.SetDisplay("PED_RUD_TRIM_DISP", FxTest(_fxRud, "888.8")!);
            if (_fxGrav is var (gh, gt)) ov.SetPosition("PED_GRAVITY_CRANK", (gh ? 1000 : 0) + (int)Math.Round(Math.Clamp(gt, 0, 3) * 100));
        }

        // ── Pantalles pop-out del Fenix: totes es diuen "WASMINSTRUMENT" → s'assignen per ordre de sortida ──
        private readonly Dictionary<IntPtr, int> _fxSlots = new();   // finestra → vidre (0 PFD, 1 ND, 2 ECAM sup., 3 ECAM inf.)

        /// <summary>
        /// Les 4 finestres del Fenix es diuen igual ("WASMINSTRUMENT"): l'app mira el contingut de cadascuna i reconeix
        /// quina pantalla és (veure ClassifyFenix), de manera que l'usuari les pot treure en qualsevol ordre.
        /// Una finestra encara negra o dubtosa es torna a mirar cada 2 s.
        /// </summary>
        /// <summary>
        /// Finestres pop-out del Fenix: "WASMINSTRUMENT" i, a l'MSFS 2024, també "FENIXWASMINSTRUMENT" (comprovat: el ND
        /// hi va sortir amb aquest títol i les altres tres amb el primer).
        /// </summary>
        private static List<IntPtr> FenixWindows()
        {
            var list = XPlaneWindows.FindAll("WASMINSTRUMENT", MsfsProcesses);
            foreach (var h in XPlaneWindows.FindAll("FENIXWASMINSTRUMENT", MsfsProcesses)) if (!list.Contains(h)) list.Add(h);
            return list;
        }

        private void PlaceFenixScreens()
        {
            var wins = FenixWindows();
            // Pantalles ja assentades (1 minut ben col·locades): no es fa res més que mirar si la llista de finestres
            // canvia (un pop-out nou o una finestra tancada); si canvia, es torna a activar tot.
            if (_fxSettled && _fxSettledTitle == _currentAircraftTitle)
            {
                if (wins.Count == _fxSlots.Count && wins.TrueForAll(_fxSlots.ContainsKey)) return;
                _fxSettled = false; _fxStableSince = DateTime.UtcNow;
            }
            foreach (var h in new List<IntPtr>(_fxSlots.Keys)) if (!wins.Contains(h)) _fxSlots.Remove(h);
            foreach (var h in new List<IntPtr>(_fxSeen.Keys)) if (!wins.Contains(h)) _fxSeen.Remove(h);
            _fxTentative.RemoveWhere(h => !wins.Contains(h));
            _fxDark.RemoveWhere(h => !wins.Contains(h));
            foreach (var h in new List<IntPtr>(_fxRegrown.Keys)) if (!wins.Contains(h)) _fxRegrown.Remove(h);
            foreach (var h in new List<IntPtr>(_fxBlack.Keys)) if (!wins.Contains(h)) _fxBlack.Remove(h);
            foreach (var h in new List<IntPtr>(_fxUnsure.Keys)) if (!wins.Contains(h)) _fxUnsure.Remove(h);
            var now = DateTime.UtcNow;
            // ordre d'aparició: les noves de la de sota a la de dalt de l'ordre de Windows (la més antiga, primer)
            for (int i = wins.Count - 1; i >= 0; i--) if (!_fxSeen.ContainsKey(wins[i])) _fxSeen[wins[i]] = (now, _fxSeq++);
            _fxLastKind.Keys.Where(h => !wins.Contains(h)).ToList().ForEach(h => { _fxLastKind.Remove(h); _fxMismatch.Remove(h); });
            bool pending = wins.Exists(h => !_fxSlots.ContainsKey(h) || _fxTentative.Contains(h));
            // un cop les 4 pantalles fan 1 minut seguit ben col·locades, ja no es revisen (es torna a fer amb un altre avió)
            if (_fxSettledTitle != _currentAircraftTitle) { _fxSettled = false; _fxStableSince = now; _fxSettledTitle = _currentAircraftTitle; }
            bool stable = !pending && _fxSlots.Values.Count(s => s < 4) == 4 && _fxMismatch.Count == 0;
            if (!stable) _fxStableSince = now;
            else if ((now - _fxStableSince).TotalSeconds >= 60) _fxSettled = true;
            bool paused = now < _fxPauseUntil;   // s'està prement / animant la palanca del tren
            bool verify = !_fxSettled && !paused && (now - _fxLastVerify).TotalSeconds >= 6;   // revisió de les ja confirmades (cada 6 s)
            if ((pending && !paused && (now - _fxLastClassify).TotalSeconds >= 2) || verify)
            {
                _fxLastClassify = now;
                if (verify) _fxLastVerify = now;
                // 1) reconeixement per la imatge. "ND" és el cas per defecte (pantalla amb contingut sense res reconegut):
                //    p.ex. un ECAM inferior encara carregant-se. Per això una finestra classificada com a ND queda
                //    provisional, i les confirmades es tornen a revisar: si deixen de semblar el seu forat 2 vegades seguides
                //    (3 si el que semblen ara és un ND), surten del forat i es tornen a col·locar.
                foreach (var h in wins)
                {
                    bool tentative = _fxTentative.Contains(h);
                    bool placed = _fxSlots.TryGetValue(h, out int cur);
                    if (placed && !tentative && !verify) continue;
                    // (A320neo v2) una MCDU reconeguda va encaixada a la MCDU del pedestal (IniPlaceMcdus): petita, ja no es
                    // pot tornar a reconèixer, i no s'ha de fer gran
                    // (les que hi són per ordre, sense reconèixer, sí que es miren)
                    bool inMcdu = placed && (cur == FxMcduSlot || cur == FxMcdu2Slot);
                    if (inMcdu && IsA320Ini() && !tentative) continue;
                    // finestra acabada de treure: les primeres captures encara poden ser la cabina o el cel de darrere (amb
                    // "cel" i "terra" semblaria l'ISIS i aniria a parar al forat de l'STBY): s'espera 2 s abans de mirar-la
                    if (!placed && _fxSeen.TryGetValue(h, out var seen) && (now - seen.t).TotalSeconds < 2) continue;
                    // finestra massa petita per reconèixer-la (p.ex. MSFS la torna a obrir on era l'últim cop, al forat de l'STBY):
                    // es fa gran i es mira al cap de 2 s. També les preses per MCDU (no es col·loquen mai i quedarien encallades)
                    // (conserva el seu ordre d'aparició: si és negra, és l'única manera de saber quina és)
                    if ((!placed || (inMcdu && !IsA320Ini())) && FxTooSmall(h))
                    {
                        FxGrow(h);
                        if (placed) _fxSlots.Remove(h);
                        _fxSeen[h] = (now, _fxSeen[h].seq);
                        continue;
                    }
                    int kind;
                    using (var bmp = XPlaneWindows.Capture(h))
                    {
                        if (bmp == null) continue;
                        kind = ClassifyFenix(bmp);
                    }
                    if (kind < 0)
                    {
                        // negra (avió sense corrent, o acabada d'obrir)
                        if (placed) { _fxDark.Add(h); _fxUnsure.Remove(h); } else _fxBlack[h] = _fxBlack.GetValueOrDefault(h) + 1;
                        continue;
                    }
                    _fxBlack.Remove(h);
                    if (placed && _fxDark.Contains(h) && !FxDarkReady(h, cur, kind, now)) continue;
                    // ND segur (GS / TAS a dalt a l'esquerra): és el ND sense cap dubte, encara que abans s'hagués pres per MCDU
                    bool ndSure = kind == FxNdSure;
                    if (ndSure) kind = 1;
                    // una MCDU ja reconeguda no surt mai cap al forat del ND: "ND" només és el cas per defecte (p.ex. una
                    // pàgina plena de text on les files queden enganxades) i una MCDU no s'ha de veure mai al MFD. Només en
                    // surt si ara té una signatura clara d'una altra pantalla (PFD, ISIS, ECAM o el GS / TAS del ND).
                    if (!ndSure && kind == 1 && inMcdu && !tentative) kind = cur;
                    int prevKind = _fxLastKind.GetValueOrDefault(h, -99);
                    _fxLastKind[h] = kind;
                    // ISIS: el seu forat és petit i, un cop encongida, una finestra ja no es pot reconèixer bé (p.ex. l'ECAM
                    // superior s'hi quedava): només hi va si ho ha semblat dues revisions seguides
                    if (kind == 4 && !(placed && cur == 4) && prevKind != 4) continue;
                    // MCDU: dos forats (esquerra / dreta). Si ja és en un dels dos, hi continua; si no, va al primer lliure
                    if (kind == FxMcduSlot)
                    {
                        if (placed && (cur == FxMcduSlot || cur == FxMcdu2Slot)) kind = cur;
                        else if (_fxRegrown.TryGetValue(h, out int was) && was >= FxMcduSlot && !_fxSlots.ContainsValue(was)) kind = was;   // (torna al seu costat)
                        else
                        {
                            bool leftTaken = false;
                            foreach (var kv in _fxSlots) if (kv.Value == FxMcduSlot && kv.Key != h) leftTaken = true;
                            if (leftTaken) kind = FxMcdu2Slot;
                        }
                    }
                    if (placed && cur == kind)
                    {
                        if (kind != 1 || ndSure) { _fxTentative.Remove(h); _fxDark.Remove(h); _fxUnsure.Remove(h); }
                        _fxMismatch.Remove(h); continue;
                    }
                    if (placed && !tentative)
                    {
                        int n = _fxMismatch.GetValueOrDefault(h) + 1;
                        _fxMismatch[h] = n;
                        if (!ndSure && n < (kind == 1 ? 3 : 2)) continue;
                        _fxSlots.Remove(h); _fxMismatch.Remove(h);   // ja no sembla el seu forat: es torna a col·locar
                    }
                    IntPtr holder = IntPtr.Zero;
                    foreach (var kv in _fxSlots) if (kv.Value == kind && kv.Key != h) holder = kv.Key;
                    if (holder != IntPtr.Zero)
                    {
                        if (!_fxTentative.Contains(holder)) continue;                                   // ja hi ha una pantalla reconeguda
                        if (kind == 1 && _fxLastKind.GetValueOrDefault(holder, -1) == 1) continue;      // dos "ND": no es prenen el lloc
                        // la provisional cedeix el forat; si encara és negra i la que hi entra en deixa un, se l'intercanvien
                        if (placed && tentative && _fxDark.Contains(holder)) _fxSlots[holder] = cur;
                        else { _fxSlots.Remove(holder); _fxTentative.Remove(holder); _fxDark.Remove(holder); _fxUnsure.Remove(holder); }
                    }
                    _fxSlots[h] = kind;
                    _fxDark.Remove(h); _fxUnsure.Remove(h);
                    if (kind == 1 && !ndSure) _fxTentative.Add(h); else _fxTentative.Remove(h);
                }
                // 2) si al cap de 6 s alguna no s'ha pogut reconèixer, o si és negra (avió sense corrent: 2 captures negres,
                //    uns 4 s), es col·loca per ordre d'aparició al primer forat lliure, seguint l'ordre dels números dels forats
                //    (PFD, MFD, ECAM sup., ECAM inf.; i només les negres: STBY al Fenix, MCDU esquerra i dreta al v2)
                bool Black(IntPtr h) => _fxBlack.GetValueOrDefault(h) >= 2;
                var late = new List<IntPtr>();
                foreach (var h in wins) if (!_fxSlots.ContainsKey(h) && ((now - _fxSeen[h].t).TotalSeconds >= 6 || Black(h))) late.Add(h);
                late.Sort((a, b) => _fxSeen[a].seq.CompareTo(_fxSeen[b].seq));
                foreach (var h in late)
                {
                    int slot = 0;
                    while (slot < 4 && _fxSlots.ContainsValue(slot)) slot++;
                    if (slot >= 4)
                    {
                        if (!Black(h)) continue;
                        slot = !IsA320Ini() ? 4 : _fxSlots.ContainsValue(FxMcduSlot) ? FxMcdu2Slot : FxMcduSlot;
                        if (_fxSlots.ContainsValue(slot)) continue;
                    }
                    _fxSlots[h] = slot; _fxTentative.Add(h);
                    if (Black(h)) _fxDark.Add(h);
                    _fxBlack.Remove(h);
                }
            }
            foreach (var kv in _fxSlots)
                try
                {
                    if (kv.Value == FxMcduSlot || kv.Value == FxMcdu2Slot) continue;   // les MCDU van al pedestal (PlaceFenixMcdu)
                    if (SimWindowRect(kv.Value, MsfsExtraHeight) is not System.Drawing.Rectangle wr) continue;
                    // ISIS: la finestra un 12,9% més gran que el forat, centrada (el seu marc negre queda amagat darrere l'app)
                    if (kv.Value == 4) wr.Inflate((int)Math.Round(wr.Width * 0.0645), (int)Math.Round(wr.Height * 0.0645));
                    // (A320neo v2) ja col·locada: l'ordre amb les MCDU el porta IniPlaceMcdus (Place la posaria sempre just
                    // darrere de l'app i es barallaria amb la MCDU: pampallugues)
                    if (IsA320Ini() && XPlaneWindows.IsAt(kv.Key, wr)) continue;
                    XPlaneWindows.Place(kv.Key, wr, this.Handle);
                }
                catch { }
            _fxWaiting = wins.Exists(h => !_fxSlots.ContainsKey(h) && (now - _fxSeen[h].t).TotalSeconds < 12);
        }

        /// <summary>
        /// (Pere 2026-12-13, cold & dark) Finestra que era negra i ara té imatge: es pot decidir ja si és al seu forat? Mentre
        /// les pantalles fan la prova pròpia (només text, fins a 40 s; l'STBY s'alinea més estona) la imatge no diu quina és:
        /// no es mou res fins que la imatge dubtosa dura massa. Si era en un forat petit (STBY, MCDU) i no sembla la seva, es fa
        /// gran un sol cop per mirar-la bé.
        /// </summary>
        private bool FxDarkReady(IntPtr h, int cur, int kind, DateTime now)
        {
            bool mcduSlot = cur == FxMcduSlot || cur == FxMcdu2Slot;
            if ((kind == cur && !mcduSlot) || (kind == FxNdSure && cur == 1)) { _fxUnsure.Remove(h); return true; }
            if (kind == 1 || kind == FxMcduSlot)
            {
                if (!_fxUnsure.TryGetValue(h, out var since))
                {
                    // (acabada d'obrir amb l'avió encès, amb alguna altra pantalla ja reconeguda: només era negra perquè encara carregava)
                    bool lit = (now - _fxSeen[h].t).TotalSeconds <= 15;
                    if (lit) { lit = false; foreach (var o in _fxSlots.Keys) if (o != h && !_fxTentative.Contains(o) && !_fxDark.Contains(o)) lit = true; }
                    if (!lit) { _fxUnsure[h] = now; return false; }
                }
                else if ((now - since).TotalSeconds < (cur == 4 ? 120 : 45)) return false;
            }
            if (kind == FxMcduSlot && mcduSlot) return true;   // (el text ja dura més que la prova pròpia: és una MCDU)
            if (cur >= 4 && FxTooSmall(h) && _fxRegrown.TryAdd(h, cur))
            {
                _fxSlots.Remove(h); _fxTentative.Remove(h); _fxDark.Remove(h); _fxUnsure.Remove(h); _fxMismatch.Remove(h); _fxLastKind.Remove(h);
                FxGrow(h);
                _fxSeen[h] = (now, _fxSeen[h].seq);   // es torna a mirar al cap de 2 s
                return false;
            }
            return true;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out FxRect r);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [StructLayout(LayoutKind.Sequential)] struct FxRect { public int Left, Top, Right, Bottom; }
        /// <summary>Finestra massa petita per reconèixer la pantalla (menys de 450 px físics d'amplada o d'alçada).</summary>
        static bool FxTooSmall(IntPtr h) => GetClientRect(h, out var r) && (r.Right - r.Left < 450 || r.Bottom - r.Top < 450);
        /// <summary>Fa la finestra gran (760 × 760) sense moure-la, perquè es pugui reconèixer.</summary>
        static void FxGrow(IntPtr h) { try { SetWindowPos(h, IntPtr.Zero, 0, 0, 760, 760, 0x0002 | 0x0004 | 0x0010); } catch { } }   // NOMOVE | NOZORDER | NOACTIVATE

        /// <summary>"Forats" de les MCDU del pedestal (5 esquerra, 6 dreta): fora dels 5 vidres del panell principal.</summary>
        private const int FxMcduSlot = 5, FxMcdu2Slot = 6;

        // (les pop-out de les MCDU no es col·loquen mai: la pantalla de les MCDU la dibuixa l'app amb el servidor GraphQL del Fenix;
        //  si l'usuari en fa una, es reconeix com a MCDU només perquè no vagi a parar al forat d'una altra pantalla)

        private DateTime _fxLastClassify = DateTime.MinValue, _fxLastVerify = DateTime.MinValue;
        private DateTime _fxPauseUntil = DateTime.MinValue, _fxStableSince = DateTime.MinValue;
        private bool _fxSettled;               // pantalles ben col·locades 1 minut seguit: ja no es revisen
        private string? _fxSettledTitle;       // avió amb què s'ha fet (un altre avió torna a activar la revisió)
        private readonly Dictionary<IntPtr, int> _fxLastKind = new();    // última classificació de cada finestra
        private readonly Dictionary<IntPtr, int> _fxMismatch = new();    // revisions seguides en què no sembla el seu forat
        // (Pere 2026-12-13, cold & dark) finestres negres: es col·loquen per ordre d'aparició i es corregeixen quan s'encenen
        private readonly Dictionary<IntPtr, int> _fxBlack = new();           // captures negres seguides, encara sense forat
        private readonly HashSet<IntPtr> _fxDark = new();                    // amb forat i vista negra: encara s'ha d'encendre
        private readonly Dictionary<IntPtr, DateTime> _fxUnsure = new();     // encesa, però d'imatge dubtosa, des de quan
        private readonly Dictionary<IntPtr, int> _fxRegrown = new();         // ja feta gran un cop per reconèixer-la, i el forat on era
        private bool _fxWaiting;                                             // finestra nova que encara es reconeix / col·loca
        private readonly Dictionary<IntPtr, (DateTime t, long seq)> _fxSeen = new();
        /// <summary>Finestres col·locades per ordre (sense reconèixer): es continuen mirant i poden cedir el forat.</summary>
        private readonly HashSet<IntPtr> _fxTentative = new();
        private long _fxSeq;

        /// <summary>
        /// Quina pantalla del Fenix és (0 PFD, 1 ND, 2 ECAM superior, 3 ECAM inferior, 4 ISIS, 5 MCDU; -1 si no se sap, p.ex. negra):
        ///  - PFD: hi ha prou cel blau i terra marró (l'horitzó artificial);
        ///  - ECAM inferior (SD): línia horitzontal clara de gairebé tota l'amplada al 78-95% de l'alçada (franja TAT/SAT/GW);
        ///  - ECAM superior (EWD): línia horitzontal clara llarga al 55-78% (separació entre motors i missatges);
        ///  - ND: la resta (pantalla amb contingut però sense cap d'aquestes línies llargues).
        /// </summary>
        /// <summary>Resultat de ClassifyFenix: el ND segur (porta el GS / TAS a dalt a l'esquerra). Es col·loca com el ND (1).</summary>
        private const int FxNdSure = 9;

        /// <summary>
        /// El ND és l'única pantalla amb "GS 0 TAS ---" a dalt a l'esquerra (Pere): text blanc (GS), valor verd, text blanc
        /// (TAS), valor verd. Es busca una fila del racó de dalt a l'esquerra que, d'esquerra a dreta, passi per blanc → verd
        /// → blanc → verd. (Les files de la barra de títol de Windows, clares, no hi compten.)
        /// </summary>
        private static bool HasNdGsTas(byte[] px, int stride, int w, int h)
        {
            int xe = (int)(w * 0.45), ye = (int)(h * 0.22);
            int rows = 0;
            for (int y = 0; y < ye; y++)
            {
                int light = 0;
                for (int x = 0; x < xe; x++)
                {
                    int i = y * stride + x * 4;
                    if (Math.Min(px[i], Math.Min(px[i + 1], px[i + 2])) > 140) light++;
                }
                if (light > xe * 0.35) continue;   // barra de títol (fons clar)
                int stage = 0;                      // 0 → busca blanc, 1 → verd, 2 → blanc, 3 → verd, 4 = trobat
                for (int x = 0; x < xe && stage < 4; x++)
                {
                    int i = y * stride + x * 4;
                    int bl = px[i], gr = px[i + 1], rd = px[i + 2];
                    // (la lletra és fina i petita: a la captura el "blanc" surt gris, mesurat ~70-130 per canal)
                    bool white = Math.Min(rd, Math.Min(gr, bl)) > 55 && Math.Max(rd, Math.Max(gr, bl)) - Math.Min(rd, Math.Min(gr, bl)) < 45;
                    bool green = gr > 90 && gr > rd * 1.3f && gr > bl * 1.1f;
                    if ((stage % 2 == 0 && white) || (stage % 2 == 1 && green)) stage++;
                }
                if (stage >= 4 && ++rows >= 1) return true;
            }
            return false;
        }

        private static int ClassifyFenix(System.Drawing.Bitmap b)
        {
            int w = b.Width, h = b.Height;
            var data = b.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var px = new byte[data.Stride * h];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            int stride = data.Stride;
            b.UnlockBits(data);
            int x0 = (int)(w * 0.06), x1 = (int)(w * 0.94), y0 = (int)(h * 0.04), y1 = (int)(h * 0.96);
            long sky = 0, ground = 0, tot = 0, lit = 0, totB = 0, litB = 0;
            int yB = (int)(h * 0.12);   // per sota de la barra de títol de Windows (clara)
            double ewd = 0, sd = 0;
            // files de text (MCDU): files de la imatge amb algun píxel encès (qualsevol color) i franges fosques entre elles
            var rowLit = new bool[y1 - y0];
            for (int y = y0; y < y1; y++)
            {
                int run = 0, maxRun = 0, litPx = 0;
                for (int x = x0; x < x1; x++)
                {
                    int i = y * stride + x * 4;
                    int bl = px[i], gr = px[i + 1], rd = px[i + 2];
                    if (Math.Max(rd, Math.Max(gr, bl)) > 150) litPx++;
                    if ((y & 1) == 0 && (x & 1) == 0)
                    {
                        tot++;
                        // cel: blau amb poc verd (el cian dels símbols del ND no hi compta);
                        // terra: marró fosc (l'ambre dels textos no hi compta)
                        // (per proporcions, no per intensitat: amb la pantalla poc brillant (p.ex. l'ISIS enfosquit: cel
                        //  20,52,76 i terra 35,24,11, mesurat) els colors són molt foscos però mantenen el to)
                        if (bl >= 40 && bl > rd * 2 && bl > gr * 1.2f) sky++;
                        else if (rd >= 25 && rd < 190 && rd > bl * 2 && gr > bl && gr < rd * 0.85f) ground++;
                        bool on = rd + gr + bl > 150 || (rd + gr + bl > 40 && (bl > rd * 2 || rd > bl * 2));   // (també el cel / terra foscos)
                        if (on) lit++;
                        if (y >= yB) { totB++; if (on) litB++; }
                    }
                    if ((rd + gr + bl) / 3 > 110) { if (++run > maxRun) maxRun = run; } else run = 0;
                }
                rowLit[y - y0] = litPx >= 2;
                double f = (double)y / h, frac = (double)maxRun / (x1 - x0);
                if (f > 0.55 && f < 0.78 && frac > ewd) ewd = frac;
                if (f >= 0.78 && f < 0.95 && frac > sd) sd = frac;
            }
            // encara negra (sense corrent o carregant); la barra de títol de Windows, clara, no la fa encesa
            if (tot == 0 || (double)lit / tot < 0.005 || (totB > 0 && (double)litB / totB < 0.002)) return -1;
            // ISIS (pantalla d'emergència): també té cel i terra, però ocupen molt més que al PFD (el PFD, menys del 18%;
            // l'ISIS, ~30% amb el marc i la barra de títol de la finestra, més sense): no s'ha de confondre amb el PFD;
            // va al seu forat (4)
            if ((double)(sky + ground) / tot > 0.25 && (double)sky / tot > 0.04 && (double)ground / tot > 0.04) return 4;
            // PFD: l'horitzó artificial té cel i terra alhora (mesurat: uns 8,8% de cada; el ND, 0%)
            if ((double)(sky + ground) / tot > 0.03 && (double)sky / tot > 0.005 && (double)ground / tot > 0.005) return 0;
            if (sd >= 0.85) return 3;
            if (ewd >= 0.5) return 2;
            // ND segur: GS / TAS a dalt a l'esquerra (un cop descartats PFD, ISIS i ECAM, que també poden tenir blanc i verd)
            if (HasNdGsTas(px, stride, w, h)) return FxNdSure;
            // MCDU: només text, en files separades per franges fosques; cada bloc de files enceses fa com a molt l'alçada
            // d'una línia de text (mesurat a la pàgina MCDU MENU: 3 blocs, el més alt el 8,7% de l'alçada). El ND té arcs
            // que travessen moltes files seguides (blocs molt alts). Franja fosca: almenys l'1% de l'alçada.
            int gap = Math.Max(2, h / 100), dark = 0, blocks = 0, cur = 0, maxBlock = 0;
            bool inBlock = false;
            foreach (bool rl in rowLit)
            {
                if (rl)
                {
                    if (!inBlock) { blocks++; inBlock = true; cur = 0; }
                    cur += dark + 1; dark = 0;
                    if (cur > maxBlock) maxBlock = cur;
                }
                else if (inBlock && ++dark >= gap) { inBlock = false; dark = 0; }
            }
            // (fins al 20%: en pàgines plenes, una etiqueta petita i la seva línia de dades poden quedar enganxades en un
            //  sol bloc de ~2 files; els arcs del ND en fan molts més)
            if (blocks >= 2 && maxBlock <= h * 0.20) return FxMcduSlot;
            return 1;
        }

        private void CloseFenixScreens()
        {
            // les pop-out de les MCDU no són de l'app: es deixen obertes (i també les que encara no s'han reconegut, que
            // poden ser MCDU). Al A320neo v2 sí que són de l'app (encaixades a la MCDU): es tanquen com les altres
            bool ini = IsA320Ini();
            foreach (var h in FenixWindows())
            {
                if (!_fxSlots.TryGetValue(h, out int slot) || (!ini && (slot == FxMcduSlot || slot == FxMcdu2Slot))) continue;
                XPlaneWindows.Close(h);
            }
        }
    }
}
