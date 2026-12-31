using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// Enllaç amb X-Plane 12 (ToLiss A320) a través de l'API web integrada d'X-Plane (v3, port 8086, sense plugins
    /// ni DLL externes: només HttpClient, ClientWebSocket i System.Text.Json del .NET).
    ///
    /// Funcionament:
    ///  - Cada 3 s mira si X-Plane respon i si hi ha un ToLiss carregat (existeix el dataref AirbusFBW/BaroStdCapt).
    ///  - Si hi és: resol els ID dels datarefs i commands per nom, obre el WebSocket i se subscriu als datarefs.
    ///    X-Plane envia els valors només quan canvien (uns 10 cops per segon com a màxim).
    ///  - Cada 5 s torna a comprovar que el ToLiss continua carregat; si no, tanca i torna a esperar.
    ///  - Les ordres del panell (MIP_BARO INC, PUSH...) es tradueixen a commands o escriptures de datarefs.
    /// Tots els avisos cap a l'app es fan al fil de la interfície (SynchronizationContext capturat a Start).
    ///
    /// Per ara només el QNH del capità; la resta de controls s'afegeixen omplint les taules de sota.
    /// </summary>
    internal sealed partial class XPlaneLink : IDisposable
    {
        const string RestBase = "http://localhost:8086/api/v3/";
        const string WsUrl = "ws://localhost:8086/api/v3";
        const string ToLissProbe = "AirbusFBW/BaroStdCapt";   // si existeix, hi ha un ToLiss carregat

        // ── Taules de correspondència (element del panell + acció → X-Plane) ──
        static readonly Dictionary<(string id, string cmd), string> CommandMap = new()
        {
            // panell ENG del pedestal (noms trets dels fitxers del ToLiss): ENG MASTER i MODE amb els seus commands
            [("PED_ENG_MASTER_1", "POS:1")] = "toliss_airbus/engcommands/Master1On",
            [("PED_ENG_MASTER_1", "POS:0")] = "toliss_airbus/engcommands/Master1Off",
            [("PED_ENG_MASTER_2", "POS:1")] = "toliss_airbus/engcommands/Master2On",
            [("PED_ENG_MASTER_2", "POS:0")] = "toliss_airbus/engcommands/Master2Off",
            [("PED_ENG_MODE", "POS:0")] = "toliss_airbus/engcommands/EngineModeSwitchToCrank",
            [("PED_ENG_MODE", "POS:1")] = "toliss_airbus/engcommands/EngineModeSwitchToNorm",
            [("PED_ENG_MODE", "POS:2")] = "toliss_airbus/engcommands/EngineModeSwitchToStart",
            [("MIP_BARO", "INC")] = "sim/instruments/barometer_up",
            [("MIP_BARO", "DEC")] = "sim/instruments/barometer_down",
            [("MIP_BARO", "PUSH")] = "toliss_airbus/capt_baro_push",
            [("MIP_BARO", "PULL")] = "toliss_airbus/capt_baro_pull",
            // rotatius del FCU: girar amb els commands estàndard, prémer / estirar amb els del ToLiss
            [("MIP_FCU_SPD", "INC")] = "sim/autopilot/airspeed_up",
            [("MIP_FCU_SPD", "DEC")] = "sim/autopilot/airspeed_down",
            [("MIP_FCU_SPD", "PUSH")] = "AirbusFBW/PushSPDSel",
            [("MIP_FCU_SPD", "PULL")] = "AirbusFBW/PullSPDSel",
            [("MIP_FCU_HDG", "INC")] = "sim/autopilot/heading_up",
            [("MIP_FCU_HDG", "DEC")] = "sim/autopilot/heading_down",
            [("MIP_FCU_HDG", "PUSH")] = "AirbusFBW/PushHDGSel",
            [("MIP_FCU_HDG", "PULL")] = "AirbusFBW/PullHDGSel",
            [("MIP_FCU_ALT", "INC")] = "sim/autopilot/altitude_up",
            [("MIP_FCU_ALT", "DEC")] = "sim/autopilot/altitude_down",
            [("MIP_FCU_ALT", "PUSH")] = "AirbusFBW/PushAltitude",
            [("MIP_FCU_ALT", "PULL")] = "AirbusFBW/PullAltitude",
            [("MIP_FCU_VS", "INC")] = "sim/autopilot/vertical_speed_up",
            [("MIP_FCU_VS", "DEC")] = "sim/autopilot/vertical_speed_down",
            [("MIP_FCU_VS", "PUSH")] = "AirbusFBW/PushVSSel",
            [("MIP_FCU_VS", "PULL")] = "AirbusFBW/PullVSSel",
            // botons rodons del FCU / glareshield
            [("MIP_FCU_SPD_MACH", "PUSH")] = "toliss_airbus/ias_mach_button_push",
            [("MIP_FCU_HDGTRK_VSFPA", "PUSH")] = "toliss_airbus/hdgtrk_button_push",
            [("MIP_FCU_METRIC_ALT", "PUSH")] = "toliss_airbus/metric_alt_button_push",
            [("MIP_CHRONO", "PUSH")] = "AirbusFBW/CaptChronoButton",
            // obrir / tancar la finestra del PFD del capità (si ja s'ha fet pop-out un cop en aquesta sessió, surt com a finestra de Windows)
            [("XP_POPUP_PFD1", "PUSH")] = "AirbusFBW/PopUpPFD1",
            [("XP_POPUP_ND1", "PUSH")] = "AirbusFBW/PopUpND1",
            [("XP_POPUP_EWD", "PUSH")] = "AirbusFBW/PopUpEWD",
            [("XP_POPUP_SD", "PUSH")] = "AirbusFBW/PopUpSD",
            // tecles del FCU
            [("MIP_FCU_AP1", "PUSH")] = "toliss_airbus/ap1_push",
            [("MIP_FCU_AP2", "PUSH")] = "toliss_airbus/ap2_push",
            [("MIP_FCU_ATHR", "PUSH")] = "AirbusFBW/ATHRbutton",
            [("MIP_FCU_LOC", "PUSH")] = "AirbusFBW/LOCbutton",
            [("MIP_FCU_APPR", "PUSH")] = "AirbusFBW/APPRbutton",
            [("MIP_FCU_EXPED", "PUSH")] = "AirbusFBW/EXPEDbutton",
            // tecles de l'EFIS del capità
            [("MIP_EFIS_FD", "PUSH")] = "toliss_airbus/fd1_push",
            [("MIP_EFIS_LS", "PUSH")] = "toliss_airbus/dispcommands/CaptLSButtonPush",
            [("MIP_EFIS_CSTR", "PUSH")] = "toliss_airbus/dispcommands/CaptCstrPushButton",
            [("MIP_EFIS_WPT", "PUSH")] = "toliss_airbus/dispcommands/CaptWptPushButton",
            [("MIP_EFIS_VORD", "PUSH")] = "toliss_airbus/dispcommands/CaptVorDPushButton",
            [("MIP_EFIS_NDB", "PUSH")] = "toliss_airbus/dispcommands/CaptNdbPushButton",
            [("MIP_EFIS_ARPT", "PUSH")] = "toliss_airbus/dispcommands/CaptArptPushButton",
            // glareshield, TERR ON ND, frens
            [("MIP_MASTER_WARN", "PUSH")] = "sim/annunciator/clear_master_warning",
            [("MIP_MASTER_CAUT", "PUSH")] = "sim/annunciator/clear_master_caution",
            [("MIP_TERR_ON_ND_1", "PUSH")] = "toliss_airbus/dispcommands/TerrOnND1Toggle",
            [("MIP_TERR_ON_ND_2", "PUSH")] = "toliss_airbus/dispcommands/TerrOnND2Toggle",
            [("MIP_AUTOBRK_LO", "PUSH")] = "AirbusFBW/AbrkLo",
            [("MIP_AUTOBRK_MED", "PUSH")] = "AirbusFBW/AbrkMed",
            [("MIP_AUTOBRK_MAX", "PUSH")] = "AirbusFBW/AbrkMax",
            [("MIP_BRK_FAN", "PUSH")] = "toliss_airbus/gear/brake_fan",
            // palanca del tren (ordres estàndard d'X-Plane)
            [("MIP_GEAR_LEVER", "UP")] = "sim/flight_controls/landing_gear_up",
            [("MIP_GEAR_LEVER", "DOWN")] = "sim/flight_controls/landing_gear_down",
            // ISIS (al ToLiss "ISI"): + i − són la brillantor; el pom del baròmetre (girar) va a part, amb ISISetSelRotation
            [("MIP_ISIS_BUGS", "PUSH")] = "AirbusFBW/ISIBugsPress",
            [("MIP_ISIS_LS", "PUSH")] = "AirbusFBW/ISILSDirToPress",
            [("MIP_ISIS_PLUS", "PUSH")] = "AirbusFBW/ISIBrightnessUp",
            [("MIP_ISIS_MINUS", "PUSH")] = "AirbusFBW/ISIBrightnessDown",
            [("MIP_ISIS_RST", "PUSH")] = "AirbusFBW/ISIResetPress",
            [("MIP_ISIS_BARO", "PUSH")] = "AirbusFBW/ISISetSelPress",
            [("XP_POPUP_ISI", "PUSH")] = "AirbusFBW/PopUpISI",
            // rellotge del panell principal
            [("MIP_CLK_CHR", "PUSH")] = "toliss_airbus/chrono/ChronoStartStopPush",
            [("MIP_CLK_RST", "PUSH")] = "toliss_airbus/chrono/ChronoResetPush",
            [("MIP_CLK_DATE", "PUSH")] = "toliss_airbus/chrono/datePush",
            // tecles de l'ECAM (noms trets del plugin del ToLiss)
            [("PED_ECP_ENG", "PUSH")] = "AirbusFBW/ECP/SelectEnginePage",
            [("PED_ECP_BLEED", "PUSH")] = "AirbusFBW/ECP/SelectBleedPage",
            [("PED_ECP_PRESS", "PUSH")] = "AirbusFBW/ECP/SelectPressPage",
            [("PED_ECP_ELEC", "PUSH")] = "AirbusFBW/ECP/SelectElecACPage",
            [("PED_ECP_HYD", "PUSH")] = "AirbusFBW/ECP/SelectHydraulicPage",
            [("PED_ECP_FUEL", "PUSH")] = "AirbusFBW/ECP/SelectFuelPage",
            [("PED_ECP_APU", "PUSH")] = "AirbusFBW/ECP/SelectAPUPage",
            [("PED_ECP_COND", "PUSH")] = "AirbusFBW/ECP/SelectConditioningPage",
            [("PED_ECP_DOOR", "PUSH")] = "AirbusFBW/ECP/SelectDoorOxyPage",
            [("PED_ECP_WHEEL", "PUSH")] = "AirbusFBW/ECP/SelectWheelPage",
            [("PED_ECP_FCTL", "PUSH")] = "AirbusFBW/ECP/SelectFlightControlPage",
            [("PED_ECP_STS", "PUSH")] = "AirbusFBW/ECP/SelectStatusPage",
            [("PED_ECP_CLR_L", "PUSH")] = "AirbusFBW/ECP/CaptainClear",
            [("PED_ECP_CLR_R", "PUSH")] = "AirbusFBW/ECP/CopilotClear",
            [("PED_ECP_ALL", "PUSH")] = "AirbusFBW/ECAMAll",
            [("PED_ECP_RCL", "PUSH")] = "AirbusFBW/ECAMRecall",
            [("PED_ECP_EMERCANC", "PUSH")] = "AirbusFBW/EmerCancel",
            [("PED_ECP_TOCONFIG", "PUSH")] = "AirbusFBW/TOConfigPress",
            // ATC: tecles del codi i IDENT
            [("PED_ATC_KEY_0", "PUSH")] = "AirbusFBW/ATCCodeKey0", [("PED_ATC_KEY_1", "PUSH")] = "AirbusFBW/ATCCodeKey1",
            [("PED_ATC_KEY_2", "PUSH")] = "AirbusFBW/ATCCodeKey2", [("PED_ATC_KEY_3", "PUSH")] = "AirbusFBW/ATCCodeKey3",
            [("PED_ATC_KEY_4", "PUSH")] = "AirbusFBW/ATCCodeKey4", [("PED_ATC_KEY_5", "PUSH")] = "AirbusFBW/ATCCodeKey5",
            [("PED_ATC_KEY_6", "PUSH")] = "AirbusFBW/ATCCodeKey6", [("PED_ATC_KEY_7", "PUSH")] = "AirbusFBW/ATCCodeKey7",
            [("PED_ATC_KEY_CLR", "PUSH")] = "AirbusFBW/ATCCodeKeyCLR",
            [("PED_ATC_IDENT", "PUSH")] = "sim/transponder/transponder_ident",
            // RUD TRIM: RESET (el gir L / R es manté premut, a SendCommand)
            [("PED_RUD_TRIM_RESET", "PUSH")] = "sim/flight_controls/rudder_trim_center",
            [("PED_RUD_TRIM", "#L")] = "sim/flight_controls/rudder_trim_left", [("PED_RUD_TRIM", "#R")] = "sim/flight_controls/rudder_trim_right",
            // ACP: tecles de transmissió CALL / MECH / ATT i PA (commands del plugin del ToLiss: AirbusFBW/ACP{n}/{tecla}Press)
            [("PED_WX_GCS", "#HOLD")] = GcsCmd,   // (mantinguda des de SendCommand; aquí perquè se'n busqui l'id)
            [("PED_ACP1_CALL_VHF1", "PUSH")] = "AirbusFBW/ACP1/VHF1Press", [("PED_ACP1_CALL_VHF2", "PUSH")] = "AirbusFBW/ACP1/VHF2Press",
            [("PED_ACP1_CALL_VHF3", "PUSH")] = "AirbusFBW/ACP1/VHF3Press", [("PED_ACP1_CALL_HF1", "PUSH")] = "AirbusFBW/ACP1/HF1Press",
            [("PED_ACP1_CALL_HF2", "PUSH")] = "AirbusFBW/ACP1/HF2Press", [("PED_ACP1_CALL_INT", "PUSH")] = "AirbusFBW/ACP1/INTPress",
            [("PED_ACP1_CALL_CAB", "PUSH")] = "AirbusFBW/ACP1/CABPress", [("PED_ACP1_PA", "PUSH")] = "AirbusFBW/ACP1/PAPress",
            [("PED_ACP2_CALL_VHF1", "PUSH")] = "AirbusFBW/ACP2/VHF1Press", [("PED_ACP2_CALL_VHF2", "PUSH")] = "AirbusFBW/ACP2/VHF2Press",
            [("PED_ACP2_CALL_VHF3", "PUSH")] = "AirbusFBW/ACP2/VHF3Press", [("PED_ACP2_CALL_HF1", "PUSH")] = "AirbusFBW/ACP2/HF1Press",
            [("PED_ACP2_CALL_HF2", "PUSH")] = "AirbusFBW/ACP2/HF2Press", [("PED_ACP2_CALL_INT", "PUSH")] = "AirbusFBW/ACP2/INTPress",
            [("PED_ACP2_CALL_CAB", "PUSH")] = "AirbusFBW/ACP2/CABPress", [("PED_ACP2_PA", "PUSH")] = "AirbusFBW/ACP2/PAPress",
            // ACP3 de l'overhead (ids ACP_*; Pere 2026-12-07)
            [("ACP_CALL_VHF1", "PUSH")] = "AirbusFBW/ACP3/VHF1Press", [("ACP_CALL_VHF2", "PUSH")] = "AirbusFBW/ACP3/VHF2Press",
            [("ACP_CALL_VHF3", "PUSH")] = "AirbusFBW/ACP3/VHF3Press", [("ACP_CALL_HF1", "PUSH")] = "AirbusFBW/ACP3/HF1Press",
            [("ACP_CALL_HF2", "PUSH")] = "AirbusFBW/ACP3/HF2Press", [("ACP_CALL_INT", "PUSH")] = "AirbusFBW/ACP3/INTPress",
            [("ACP_CALL_CAB", "PUSH")] = "AirbusFBW/ACP3/CABPress", [("ACP_PA", "PUSH")] = "AirbusFBW/ACP3/PAPress",
        };
        static readonly Dictionary<(string id, string cmd), (string dataref, double value)> WriteMap = new()
        {
            [("MIP_BARO", "INHG")] = ("AirbusFBW/BaroUnitCapt", 0),   // 0 = inHg
            [("MIP_BARO", "HPA")] = ("AirbusFBW/BaroUnitCapt", 1),    // 1 = hPa
            [("MIP_FCU_ALT", "STEP100")] = ("AirbusFBW/ALT100_1000", 0),    // 0 = 100 (comprovat al ToLiss)
            [("MIP_FCU_ALT", "STEP1000")] = ("AirbusFBW/ALT100_1000", 1),   // 1 = 1000
            [("PED_ECP_EMERCANC_GUARD", "OPEN")] = ("ckpt/emerCanc/cover", 1),
            [("PED_ECP_EMERCANC_GUARD", "CLOSE")] = ("ckpt/emerCanc/cover", 0),
        };
        // datarefs que es llegeixen (estat que es mostra al panell)
        static readonly string[] ReadDatarefs =
        {
            "AirbusFBW/BaroStdCapt",                                        // 1 = STD
            "AirbusFBW/BaroUnitCapt",                                       // 0 = inHg, 1 = hPa
            "sim/cockpit2/gauges/actuators/barometer_setting_in_hg_pilot",  // valor del QNH (inHg)
            // pantalla del FCU
            "sim/cockpit2/autopilot/airspeed_dial_kts_mach", "sim/cockpit/autopilot/airspeed_is_mach",
            "AirbusFBW/SPDdashed", "AirbusFBW/SPDmanaged",
            "sim/cockpit/autopilot/heading_mag", "AirbusFBW/HDGdashed", "AirbusFBW/HDGmanaged", "AirbusFBW/HDGTRKmode",
            "sim/cockpit/autopilot/altitude", "AirbusFBW/ALTmanaged",
            "sim/cockpit/autopilot/vertical_velocity", "sim/cockpit2/autopilot/fpa", "AirbusFBW/VSdashed",
            "AirbusFBW/ALT100_1000",                                        // selector ALT 100 (0) / 1000 (1)
            GearLeverAnimDr,                                                // palanca del tren 3D (0 amunt … 1 avall)
            IsiRotDr,                                                       // pom del baròmetre de l'ISIS (comptador)
            AccuNeedleDr, LeftBrakeNeedleDr, RightBrakeNeedleDr,            // indicador ACCU / BRAKES (0…1)
            TailDr,                                                         // matrícula
            TrimDr,                                                         // trim de profunditat (graus)
            FlapsDr,                                                        // palanca de flaps (0 … 1)
            SpdBrkDr,                                                       // speed brake (−0,5 armat, 0 RET … 1 FULL)
            DualCoolRemDr, EngIdxDr,                                        // motor (overhead: ENG amb DUAL COOLING o no)
        };
        /// <summary>
        /// Motor del ToLiss A320neo (la lliurea el tria: eng_type = PWG al livery.tlscfg). Els objectes de la VC amaguen el
        /// DUAL COOLING amb anim/dualcooling/rem = 1; si aquest no es pot llegir, AirbusFBW/EngineTypeIndex (el motor LEAP
        /// s'amaga amb 0 … 2, per tant LEAP ≥ 3). Comprovat amb el ToLiss del Pere (2026-12-05): [PWG] = 0 / 2, LEAP = 1 / 3.
        /// </summary>
        const string DualCoolRemDr = "anim/dualcooling/rem", EngIdxDr = "AirbusFBW/EngineTypeIndex";
        /// <summary>true = ToLiss amb motor Pratt &amp; Whitney (al fil de la interfície).</summary>
        public event Action<bool>? PwgChanged;
        bool? _lastPwg;
        /// <summary>
        /// Trim de profunditat del ToLiss: AirbusFBW/PitchTrimPosition, en graus de l'indicador (+ UP, − DN; comprovat
        /// 2026-11-30: escrivint-hi 2, X-Plane posa elevator_trim = 2/13,5 cap a UP). Es pot escriure i respon a l'instant.
        /// </summary>
        const string TrimDr = "AirbusFBW/PitchTrimPosition";
        /// <summary>Palanca de flaps (estàndard d'X-Plane): 0, 0,25, 0,5, 0,75, 1 = 0, 1, 2, 3, FULL (per comprovar amb el ToLiss).</summary>
        const string FlapsDr = "sim/cockpit2/controls/flap_ratio";
        /// <summary>Palanca de l'speed brake (estàndard d'X-Plane, provat al ToLiss): −0,5 = armat, 0 = RET … 1 = FULL.</summary>
        const string SpdBrkDr = "sim/cockpit2/controls/speedbrake_ratio";
        /// <summary>Speed brake: posició 0 (RET) … 1 (FULL) i armat (al fil de la interfície).</summary>
        public event Action<float, bool>? SpeedBrakeChanged;
        (float, bool)? _lastSpdBrk;
        int? _lastFlaps;
        /// <summary>Trim de profunditat (graus, + UP) (al fil de la interfície).</summary>
        public event Action<float>? TrimChanged;
        float? _lastTrim;
        double _trimBase; double? _trimTarget; long _trimTargetTicks;
        /// <summary>Matrícula de l'avió (dataref de tipus "data": l'API l'envia en base64).</summary>
        const string TailDr = "sim/aircraft/view/acf_tailnum";
        /// <summary>Matrícula de l'avió (al fil de la interfície).</summary>
        public event Action<string>? RegistrationChanged;
        string? _lastTail;
        /// <summary>Palanca del tren 3D del ToLiss: diu si la palanca de la VC s'ha mogut de debò (com al FBW).</summary>
        const string GearLeverAnimDr = "AirbusFBW/GearLeverAnim";
        const string IsiRotDr = "AirbusFBW/ISISetSelRotation";
        double? _pendingIsiRot; long _pendingIsiTicks;
        /// <summary>Agulles de l'indicador de frens (comprovat: 0…1; amb el fre d'aparcament, L/R 0,7 = 2100 PSI → ×3000).</summary>
        const string AccuNeedleDr = "AirbusFBW/AccuNeedle", LeftBrakeNeedleDr = "AirbusFBW/LeftBrakeNeedle", RightBrakeNeedleDr = "AirbusFBW/RightBrakeNeedle";
        /// <summary>Palanca del tren: true = avall (al fil de la interfície).</summary>
        public event Action<bool>? GearChanged;
        bool? _lastGear;
        /// <summary>Indicador de frens en milers de PSI: acumulador, esquerre, dret (al fil de la interfície).</summary>
        public event Action<float, float, float>? BrakesChanged;
        (float, float, float)? _lastBrakes;

        /// <summary>Llums de tecles i polsadors: element del panell → dataref (encès si el valor arriba al llindar).</summary>
        static readonly (string id, string dataref, double min)[] LightMap =
        {
            ("MIP_FCU_AP1", "AirbusFBW/AP1Engage", 0.5),
            ("MIP_FCU_AP2", "AirbusFBW/AP2Engage", 0.5),
            ("MIP_FCU_ATHR", "AirbusFBW/ATHRmode", 0.5),
            ("MIP_FCU_LOC", "AirbusFBW/LOCilluminated", 0.5),
            ("MIP_FCU_APPR", "AirbusFBW/APPRilluminated", 0.5),
            ("MIP_FCU_EXPED", "AirbusFBW/APVerticalMode", 112),   // EXPED encès quan el mode vertical és 112 o més
            ("MIP_EFIS_FD", "AirbusFBW/FD1Engage", 0.5),
            ("MIP_EFIS_LS", "AirbusFBW/ILSonCapt", 0.5),
            ("MIP_EFIS_CSTR", "AirbusFBW/NDShowCSTRCapt", 0.5),
            ("MIP_EFIS_WPT", "AirbusFBW/NDShowWPTCapt", 0.5),
            ("MIP_EFIS_VORD", "AirbusFBW/NDShowVORDCapt", 0.5),
            ("MIP_EFIS_NDB", "AirbusFBW/NDShowNDBCapt", 0.5),
            ("MIP_EFIS_ARPT", "AirbusFBW/NDShowARPTCapt", 0.5),
            ("MIP_MASTER_WARN", "AirbusFBW/MasterWarn", 0.5),
            ("MIP_MASTER_CAUT", "AirbusFBW/MasterCaut", 0.5),
            ("MIP_TERR_ON_ND_1", "AirbusFBW/TerrainSelectedND1", 0.5),
            ("MIP_TERR_ON_ND_2", "AirbusFBW/TerrainSelectedND2", 0.5),
            ("MIP_AUTO_LAND", "AirbusFBW/APWarning", 0.5),   // (llum AUTO LAND; el ToLiss no té ordre per prémer-lo)
            // tecles de l'ECAM: un dataref per pàgina (plugin del ToLiss) i CLRillum per a les dues CLR
            ("PED_ECP_ENG", "AirbusFBW/SDENG", 0.5), ("PED_ECP_BLEED", "AirbusFBW/SDBLEED", 0.5),
            ("PED_ECP_PRESS", "AirbusFBW/SDPRESS", 0.5), ("PED_ECP_ELEC", "AirbusFBW/SDELEC", 0.5),
            ("PED_ECP_HYD", "AirbusFBW/SDHYD", 0.5), ("PED_ECP_FUEL", "AirbusFBW/SDFUEL", 0.5),
            ("PED_ECP_APU", "AirbusFBW/SDAPU", 0.5), ("PED_ECP_COND", "AirbusFBW/SDCOND", 0.5),
            ("PED_ECP_DOOR", "AirbusFBW/SDDOOR", 0.5), ("PED_ECP_WHEEL", "AirbusFBW/SDWHEEL", 0.5),
            ("PED_ECP_FCTL", "AirbusFBW/SDFCTL", 0.5), ("PED_ECP_STS", "AirbusFBW/SDSTATUS", 0.5),
            ("PED_ECP_CLR_L", "AirbusFBW/CLRillum", 0.5), ("PED_ECP_CLR_R", "AirbusFBW/CLRillum", 0.5),
            // (autofre i BRK FAN: a LegendMap; els *ButtonAnim només es mouen mentre es prem el botó)
        };
        /// <summary>
        /// Selectors amb posicions numerades: element del panell → dataref. toSim: valor del dataref per a cada posició
        /// de l'app (null = mateixa numeració a tots dos costats); NoPos = l'avió no té aquesta posició (no s'envia).
        /// </summary>
        const int NoPos = int.MinValue;
        static readonly (string id, string dataref, int[]? toSim)[] PosMap =
        {
            ("MIP_ND_MODE", "AirbusFBW/NDmodeCapt", null),                         // 0 LS, 1 VOR, 2 NAV, 3 ARC, 4 PLAN
            ("MIP_ND_RANGE", "AirbusFBW/NDrangeCapt", null),                       // 0 = 10 NM … 5 = 320 NM
            ("MIP_EFIS_ADFVOR1", "sim/cockpit2/EFIS/EFIS_1_selection_pilot", null), // 0 ADF, 1 OFF, 2 VOR
            ("MIP_EFIS_ADFVOR2", "sim/cockpit2/EFIS/EFIS_2_selection_pilot", null),
            // rellotge (mesurat al ToLiss): GPS 0 GPS, 1 INT, 2 SET; RUN 0 RUN, 1 STP, 2 RST (molla, torna a STP)
            ("MIP_CLK_GPS", "ckpt/clock/gpsKnob/anim", null),
            ("MIP_CLK_RUN", "AirbusFBW/ClockETSwitch", null),
            // A/SKID & N/W STRG: a l'app 0 = ON (amunt), 1 = OFF; al ToLiss 1 = ON
            ("MIP_ASKID_NWSTRG", "AirbusFBW/NWSnAntiSkid", new[] { 1, 0 }),
            // PARKING BRK: 0 OFF, 1 ON (per comprovar amb el ToLiss)
            ("PED_PARK_BRK", "AirbusFBW/ParkBrake", null),
            // panell ENG: ENG MASTER 0 OFF, 1 ON; MODE 0 CRANK, 1 NORM, 2 IGN START (s'escriuen amb commands, a CommandMap)
            ("PED_ENG_MASTER_1", "AirbusFBW/ENG1MasterSwitch", null),
            ("PED_ENG_MASTER_2", "AirbusFBW/ENG2MasterSwitch", null),
            ("PED_ENG_MODE", "AirbusFBW/ENGModeSwitch", null),
            // SWITCHING (cockpit_INN.obj: rotatius de −1 a 1; −1 CAPT, 0 NORM, 1 F/O per comprovar)
            ("PED_SW_ATT_HDG", "AirbusFBW/AttitudeSwitching", new[] { -1, 0, 1 }),
            ("PED_SW_AIR_DATA", "AirbusFBW/AirDataSwitching", new[] { -1, 0, 1 }),
            ("PED_SW_EIS_DMC", "AirbusFBW/DMCSwitching", new[] { -1, 0, 1 }),
            ("PED_SW_ECAM_ND_XFR", "AirbusFBW/ECAMNDSwitching", new[] { -1, 0, 1 }),
            // RADAR (plugin del ToLiss; valors per comprovar): MODE 0 … 3, TILT en graus, MULTISCAN i PWS 1 = AUTO,
            // SYS 0 OFF / 1 SYS 1 / 2 SYS 2
            ("PED_WX_MODE", "AirbusFBW/WXSwitchMode", null),
            ("PED_WX_MULTISCAN", "AirbusFBW/WXSwitchMultiscan", null),
            ("PED_WX_PWS", "AirbusFBW/WXSwitchPWS", null),
            ("PED_WX_SYS", "AirbusFBW/WXPowerSwitch", null),   // (Pere: 0 = SYS 1, 1 = OFF, 2 = SYS 2, com l'app; abans 1 i OFF invertits)
            // ATC: SYS 1 / 2 (cockpit_INN.obj: XPDRSystem de 1 a 2)
            ("PED_ATC_SYS", "AirbusFBW/XPDRSystem", new[] { 1, 2 }),
            // XPDR / TCAS del ToLiss (cockpit_INN.obj: ckpt/transponder/*/anim, manipuladors sobre aquests datarefs; Pere 2026-12-04):
            // AUTO / ON (XPDRTCASMode 0 … 1), ABV / N / BLW (XPDRTCASAltSelect 0 … 2: 0 ABV, per comprovar) i el gran del TCAS
            // (XPDRPower 0 … 4: STBY, ALT RPTG OFF, XPNDR, TA ONLY, TA/RA, en sentit horari)
            ("PED_ATC_MODE", "AirbusFBW/XPDRTCASMode", null),
            ("PED_TCAS_TRAFFIC", "AirbusFBW/XPDRTCASAltSelect", null),
            ("PED_TCAS_MODE", "AirbusFBW/XPDRPower", null),
            // porta de la cabina (valors per comprovar: es registren a la diagnosi)
            ("PED_COCKPIT_DOOR_SW", "AirbusFBW/CockpitDoorSwitch", null),
            // tapa transparent de l'EMER CANC (només la té el ToLiss; knobs.obj: dataref enter, 0 tancada, 1 oberta 113°)
            ("PED_ECP_EMERCANC_GUARD", "ckpt/emerCanc/cover", null),
            // INT / RAD de l'ACP (knobs.obj: ckpt/oh/{n}/intrad/anim, enter): al ToLiss només té 2 posicions (Pere), 1 INT i
            // 0 RAD (l'app la dibuixa tombada avall). Posicions de l'app: 0 INT, 1 mig (no n'hi ha: no s'envia), 2 RAD
            ("PED_ACP1_INT_RAD", "ckpt/oh/1/intrad/anim", new[] { 1, NoPos, 0 }),
            ("PED_ACP2_INT_RAD", "ckpt/oh/2/intrad/anim", new[] { 1, NoPos, 0 }),
            ("ACP_INT_RAD", "ckpt/oh/3/intrad/anim", new[] { 1, NoPos, 0 }),   // (ACP3 de l'overhead)
            // GCS del radar (knobs.obj: 0 … 1 = 55°): 1 AUTO (repòs), 0 OFF
            ("PED_WX_GCS", "ckpt/ped/radar/gcs/anim", null),
        };
        /// <summary>
        /// Lluminositat de les pantalles: AirbusFBW/DUBrightness (0 … 1), un element per pantalla; 4 = ECAM de dalt,
        /// 5 = ECAM de baix (per comprovar). Rotatius de l'app de 9 posicions (0 … 8).
        /// </summary>
        /// <summary>Rotatius de lluminositat del ToLiss amb un dataref de 0 a 1 (cockpit_INN.obj): posició de l'app 0 … 8.</summary>
        static readonly (string id, string dataref)[] AnalogPos =
        {
            ("PED_FLOOD_LT_MAIN", "AirbusFBW/PanelFloodBrightnessLevel"), ("PED_INTEG_LT_MAIN", "AirbusFBW/PanelBrightnessLevel"),
            ("PED_FLOOD_LT_PED", "AirbusFBW/PedestalFloodBrightnessLevel"),
        };
        const string DuBrtDr = "AirbusFBW/DUBrightness";
        /// <summary>
        /// GAIN i TILT del radar del ToLiss (mesurat movent-los a la VC, 2026-12-04): el valor és el gir del pom en graus,
        /// el mateix que la seva animació. GAIN de −150 (MIN) a +150 (MAX); TILT de −120 a +120 amb 0 = TILT 0 (positiu =
        /// sentit horari = UP). L'app els passa als seus angles (WxGainA, WxTiltA) i tria la posició més propera.
        /// </summary>
        const string WxGainDr = "AirbusFBW/WXRadarGain", WxTiltDr = "AirbusFBW/WXRadarTilt";
        /// <summary>GCS a OFF mentre es manté (command del plugin del ToLiss).</summary>
        const string GcsCmd = "AirbusFBW/WX_GCS_HoldToOff";
        static double WxGainVal(int i)
        {
            // (calibrat pel Pere a la VC, 2026-12-04: MIN = −150, CAL = −10, MAX = +120) per trams, amb els angles de l'app
            var a = panelAIR1000.A320OverheadControl.WxGainA; i = Math.Clamp(i, 0, a.Length - 1);
            const int cal = 5;
            double v = i <= cal ? -150 + (a[i] - a[0]) / (a[cal] - a[0]) * 140 : -10 + (a[i] - a[cal]) / (a[^1] - a[cal]) * 130;
            return Math.Round(v);
        }
        static double WxTiltVal(int i)
        {
            var a = panelAIR1000.A320OverheadControl.WxTiltA; i = Math.Clamp(i, 0, a.Length - 1);
            // gir respecte de TILT 0 (a[15] = −90°): UP fins a +120,6°, DN fins a −120,6° (els angles DN de l'app van per sota de −180)
            return Math.Round(Math.Clamp(a[i] - a[15], -120, 120));
        }
        static int WxNearest(Func<int, double> f, int n, double v)
        {
            int best = 0; double bd = double.MaxValue;
            for (int i = 0; i < n; i++) { double dd = Math.Abs(f(i) - v); if (dd < bd) { bd = dd; best = i; } }
            return best;
        }
        /// <summary>
        /// Rotatius de l'ACP (cockpit_INN.obj del ToLiss): estirat = AirbusFBW/ACP{n}KnobPush[i] (1 = escolta, per comprovar),
        /// volum = ckpt/oh/{nom}/{n}/anim (0 … 270). (nom de l'app, nom del ToLiss, índex a KnobPush)
        /// </summary>
        static readonly (string app, string tl, int ix)[] AcpKnobs =
        {
            ("VHF1", "vhf1", 0), ("VHF2", "vhf2", 1), ("VHF3", "vhf3", 2), ("HF1", "hf1", 3), ("HF2", "hf2", 4), ("INT", "int", 5),
            ("CAB", "cab", 6), ("ILS", "ils", 7), ("MKR", "mkr", 8), ("VOR1", "vor1", 9), ("VOR2", "vor2", 10), ("ADF1", "adf1", 11),
            ("ADF2", "adf2", 12), ("X5", "mls", 13), ("PA", "pa", 15),
        };
        /// <summary>Codi ATC tal com surt a la pantalla del ToLiss (text, inclou les xifres a mig escriure).</summary>
        const string XpdrStrDr = "AirbusFBW/XPDRString";
        /// <summary>(PROVISIONAL, diagnosi) rotatius de l'ATC / TCAS del ToLiss: no se sap encara quin valor és cada posició.</summary>
        static readonly string[] XpdrDiag = { "AirbusFBW/XPDRPower", "AirbusFBW/XPDRTCASMode", "AirbusFBW/XPDRTCASAltSelect", "AirbusFBW/XPDRAltitude", "AirbusFBW/CockpitDoorSwitch", "AirbusFBW/CockpitDoorLockState", "AirbusFBW/CockpitDoorAngle", GravityDr, GravityOnDr, "ckpt/oh/1/intrad/anim" };
        /// <summary>Maneta del GRAVITY GEAR del ToLiss (cockpit_INN.obj: de 0 a 1060 graus, 3 voltes).</summary>
        const string GravityDr = "ckpt/gravityGear/anim";
        /// <summary>Manovella fora (cockpit_INN.obj: 0 guardada … 1 tombada 90°).</summary>
        const string GravityOnDr = "ckpt/gravityGearOn/anim";
        /// <summary>Trim del timó (X-Plane, de −1 a 1; ×20 = graus de l'A320, per comprovar).</summary>
        const string RudTrimDr = "sim/cockpit2/controls/rudder_trim";
        string? _rudHold, _rudPending; int _rudGen; readonly System.Diagnostics.Stopwatch _rudClock = new();
        /// <summary>Temps mínim d'ordre activa per un toc: el ToLiss trima a 1°/s (mesurat: 0,1 s → 0,09°, 0,15 s → 0,13°), així un toc ≈ 0,1° (Pere 2026-12-04).</summary>
        const int RudTapMs = 110;
        static string AcpPushDr(int u) => $"AirbusFBW/ACP{u + 1}KnobPush";
        static string AcpVolDr(string tl, int u) => $"ckpt/oh/{tl}/{u + 1}/anim";
        const double AcpVolMax = 270;
        static readonly (string id, int index)[] DuBrt = { ("PED_ECAM_UPPER_BRT", 4), ("PED_ECAM_LOWER_BRT", 5) };
        /// <summary>Datarefs que s'escriuen a més del del selector (l'animació del pom RUN no segueix l'interruptor).</summary>
        static readonly Dictionary<string, string> PosMirror = new() { ["MIP_CLK_RUN"] = "ckpt/clock/runKnob/anim" };

        /// <summary>
        /// Polsadors de dues llegendes i indicadors del tren: (element, dataref, llegenda de dalt?, quan s'encén).
        /// Comprovat al ToLiss: tren baixat i blocat = 2; AutoBrkLo/Med/Max = 1 en armar; BrakeFan = 1 encès.
        /// (No comprovat: UNLK = bit 1 del tren, DECEL = 2 a l'autofre.)
        /// </summary>
        static readonly (string id, string dataref, bool upper, Func<double, bool> on)[] LegendMap =
        {
            ("MIP_GEAR_IND_0", "AirbusFBW/LeftGearInd", true, v => ((int)Math.Round(v) & 1) != 0),
            ("MIP_GEAR_IND_0", "AirbusFBW/LeftGearInd", false, v => ((int)Math.Round(v) & 2) != 0),
            ("MIP_GEAR_IND_1", "AirbusFBW/NoseGearInd", true, v => ((int)Math.Round(v) & 1) != 0),
            ("MIP_GEAR_IND_1", "AirbusFBW/NoseGearInd", false, v => ((int)Math.Round(v) & 2) != 0),
            ("MIP_GEAR_IND_2", "AirbusFBW/RightGearInd", true, v => ((int)Math.Round(v) & 1) != 0),
            ("MIP_GEAR_IND_2", "AirbusFBW/RightGearInd", false, v => ((int)Math.Round(v) & 2) != 0),
            ("MIP_AUTOBRK_LO", "AirbusFBW/AutoBrkLo", false, v => v >= 0.5),
            ("MIP_AUTOBRK_LO", "AirbusFBW/AutoBrkLo", true, v => v >= 1.5),
            ("MIP_AUTOBRK_MED", "AirbusFBW/AutoBrkMed", false, v => v >= 0.5),
            ("MIP_AUTOBRK_MED", "AirbusFBW/AutoBrkMed", true, v => v >= 1.5),
            ("MIP_AUTOBRK_MAX", "AirbusFBW/AutoBrkMax", false, v => v >= 0.5),
            ("MIP_AUTOBRK_MAX", "AirbusFBW/AutoBrkMax", true, v => v >= 1.5),
            ("MIP_BRK_FAN", "AirbusFBW/BrakeFan", false, v => v >= 0.5),
            ("MIP_BRK_FAN", BrakeTempDr, true, v => v >= 300),     // HOT: algun fre per sobre de 300 °C
            // COCKPIT DOOR: OPEN quan la porta no és tancada (angle de la porta del ToLiss; FAULT no hi és al ToLiss)
            ("PED_COCKPIT_DOOR", "AirbusFBW/CockpitDoorAngle", true, v => Math.Abs(v) > 0.02),   // (OPEN: llegenda de dalt)
        };
        /// <summary>Temperatura dels frens (una per roda): es guarda la més alta.</summary>
        const string BrakeTempDr = "AirbusFBW/BrakeTemperatureArray";
        /// <summary>Llegenda d'un polsador o indicador: (element, llegenda de dalt?, encesa) (al fil de la interfície).</summary>
        public event Action<string, bool, bool>? LegendChanged;
        readonly Dictionary<(string, bool), bool> _lastLegends = new();

        /// <summary>Rellotge del panell principal: cronòmetre (s), ET, si es veu l'ET, i hora UTC.</summary>
        static readonly string[] ClockReads =
        {
            "AirbusFBW/ClockChronoValue", "AirbusFBW/ClockETHours", "AirbusFBW/ClockETMinutes", "AirbusFBW/ClockShowsET",
            "sim/cockpit2/clock_timer/zulu_time_hours", "sim/cockpit2/clock_timer/zulu_time_minutes", "sim/cockpit2/clock_timer/zulu_time_seconds",
            "sim/cockpit2/clock_timer/zulu_day", "sim/cockpit2/clock_timer/zulu_month",
            ChronoBtnDr,
        };
        /// <summary>Animació dels botons del rellotge [CHR, RST, DATE, …]: mentre DATE és premut, la pantalla UTC mostra la data.</summary>
        const string ChronoBtnDr = "AirbusFBW/ChronoButtonAnimations";
        /// <summary>Ordres que s'han de mantenir premudes un temps fix (s); la resta, un toc (0).</summary>
        static readonly Dictionary<string, double> CmdHold = new();
        const string DateHeldKey = "#DATE_HELD";
        /// <summary>Pantalles del rellotge (cronòmetre "MM:SS", UTC "HH:MM:SS", ET "HH:MM"; "" = apagada) (al fil de la interfície).</summary>
        public event Action<string, string, string>? ClockChanged;
        (string, string, string)? _lastClock;
        /// <summary>Palanques de gas del ToLiss, una per motor (mesurat: -1 REV FULL, 0 ralentí, 0,7 CL, ≈0,875 FLX MCT, 1 TO GA).</summary>
        const string ThrDr = "AirbusFBW/throttle_input";
        static readonly double[] ThrSim = { -1, 0, 0.7, 0.875, 1 };
        static readonly double[] ThrApp = { -1, 0, 0.58, 0.8, 1 };
        static double MapLin(double v, double[] from, double[] to)
        {
            if (v <= from[0]) return to[0];
            for (int i = 0; i < from.Length - 1; i++)
                if (v <= from[i + 1]) return to[i] + (v - from[i]) / (from[i + 1] - from[i]) * (to[i + 1] - to[i]);
            return to[^1];
        }
        /// <summary>Palanques de gas (posició de l'app: -1 REV FULL … 0 ralentí … 1 TO GA, esquerra i dreta) (al fil de la interfície).</summary>
        public event Action<float, float>? ThrottleChanged;
        (float, float)? _lastThr;

        static IEnumerable<string> AllReads()
        {
            yield return ThrDr;
            foreach (var n in ReadDatarefs) yield return n;
            foreach (var l in LightMap) yield return l.dataref;
            foreach (var p in PosMap) yield return p.dataref;
            foreach (var l in LegendMap) yield return l.dataref;
            foreach (var n in ClockReads) yield return n;
            foreach (var n in RmpReads) yield return n;
            yield return DuBrtDr;
            yield return WxGainDr; yield return WxTiltDr;
            foreach (var a in AnalogPos) yield return a.dataref;
            yield return XpdrStrDr;
            yield return string.Format(ComStbyDr, 1); yield return string.Format(ComStbyDr, 2);   // (COM escrit directament, XPlaneLink.Rref.cs)
            yield return RudTrimDr;
            foreach (var n in XpdrDiag) yield return n;
            for (int u = 0; u < 3; u++)   // (ACP3: overhead)
            {
                yield return AcpPushDr(u);
                yield return $"AirbusFBW/ACP{u + 1}Switch"; yield return $"AirbusFBW/ACP{u + 1}Lights";
                foreach (var a in AcpKnobs) yield return AcpVolDr(a.tl, u);
            }
        }

        /// <summary>true = hi ha un ToLiss carregat a X-Plane i l'enllaç està connectat.</summary>
        public bool A320Loaded { get; private set; }
        /// <summary>Canvi de ToLiss carregat / no carregat (al fil de la interfície).</summary>
        public event Action<bool>? A320Changed;
        /// <summary>QNH del capità: amb corrent, mode (0 STD, 1 QNH), valor (hPa o inHg), unitat inHg (al fil de la interfície).</summary>
        public event Action<bool, int, double, bool>? BaroChanged;
        /// <summary>Pantalla del FCU (al fil de la interfície).</summary>
        public event Action<panelAIR1000.FcuState>? FcuChanged;
        /// <summary>Selector 100 / 1000 de l'ALT: true = 1000 (al fil de la interfície).</summary>
        public event Action<bool>? AltStepChanged;
        /// <summary>Llum d'una tecla o polsador (id de l'element, encès) (al fil de la interfície).</summary>
        public event Action<string, bool>? LightChanged;
        /// <summary>Posició d'un selector (id de l'element, índex) (al fil de la interfície).</summary>
        public event Action<string, int>? PositionChanged;

        readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };   // X-Plane respon al ritme dels seus frames (pot trigar)
        readonly SemaphoreSlim _sendLock = new(1, 1);
        readonly Dictionary<string, long> _cmdIds = new();
        readonly Dictionary<string, long> _drIds = new();
        readonly Dictionary<long, string> _drNames = new();
        readonly Dictionary<string, double> _values = new();
        SynchronizationContext? _ui;
        CancellationTokenSource? _cts;
        ClientWebSocket? _ws;
        int _reqId;
        (bool, int, double, bool)? _lastBaro;
        panelAIR1000.FcuState? _lastFcu;
        bool? _lastAltStep;
        readonly Dictionary<string, bool> _lastLights = new();
        readonly Dictionary<string, int> _lastPos = new();

        public void Start()
        {
            if (_cts != null) return;
            InitTolissOvhd();   // (llistes de l'overhead nou del ToLiss, abans que es faci l'overhead)
            InitFfOvhd();       // (i les del FlightFactor)
            _ui = SynchronizationContext.Current;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            Task.Run(() => RunAsync(ct));
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch { }
            try { _ws?.Abort(); } catch { }
            try { StopRref(); } catch { }
            _http.Dispose();
        }

        void Post(Action a) { if (_ui != null) _ui.Post(_ => a(), null); else a(); }

        async Task RunAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var probe = await LookupId("datarefs", ToLissProbe, ct);
                    SetRunning(true);   // (X-Plane respon, hi hagi o no un ToLiss)
                    if (probe is long) { IsFf = false; await SessionAsync(ct); }
                    else if (await LookupId("datarefs", FfProbe, ct) is long && await AcfIsA32xAsync(ct)) { IsFf = true; await FfSessionAsync(ct); }   // (FlightFactor A320, XPlaneLink.Ff.cs)
                    else
                    {
                        // (Pere 2026-12-17) un altre avió: el nom per al FS CONNECTION i, si és el C172 G1000, la seva sessió (XPlaneLink.G1k.cs)
                        var (acf, g1k) = await ReadAcfAsync(ct);
                        SetAcfName(acf);
                        if (g1k) await G1kSessionAsync(acf, ct);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
                catch { SetRunning(false); SetAcfName(""); /* X-Plane no respon o s'ha tancat: es torna a provar */ }
                SetLoaded(false);
                try { await Task.Delay(3000, ct); } catch { }
            }
        }

        /// <summary>Una sessió amb el ToLiss carregat: resol IDs, se subscriu i escolta fins que es tanca o canvia l'avió.</summary>
        async Task SessionAsync(CancellationToken ct)
        {
            _cmdIds.Clear(); _drIds.Clear(); _drNames.Clear(); _values.Clear(); _lastBaro = null; _lastFcu = null; _lastAltStep = null; _lastLights.Clear(); _lastPos.Clear(); _lastThr = null; _lastLegends.Clear(); _lastClock = null; _lastGear = null; _lastBrakes = null; _pendingIsiRot = null; _lastTail = null; _lastTrim = null; _trimTarget = null; _lastFlaps = null; _lastDisp.Clear(); _lastSpdBrk = null; _lastPwg = null;
            foreach (var name in AllReads())
                if (!_drIds.ContainsKey(name) && await LookupId("datarefs", name, ct) is long id) { _drIds[name] = id; _drNames[id] = name; }
            foreach (var w in WriteMap.Values)
                if (!_drIds.ContainsKey(w.dataref) && await LookupId("datarefs", w.dataref, ct) is long id) _drIds[w.dataref] = id;
            foreach (var mdr in PosMirror.Values)
                if (!_drIds.ContainsKey(mdr) && await LookupId("datarefs", mdr, ct) is long id) _drIds[mdr] = id;
            foreach (var c in CommandMap.Values)
                if (!_cmdIds.ContainsKey(c) && await LookupId("commands", c, ct) is long id) _cmdIds[c] = id;
            // overhead nou del ToLiss (XPlaneLink.TolissOvhd.cs): datarefs que es llegeixen / s'escriuen i commands
            _tolLog.Clear();
            foreach (var n in TolReads())
                if (!_drIds.ContainsKey(n) && await LookupId("datarefs", n, ct) is long id) { _drIds[n] = id; _drNames[id] = n; }
            foreach (var n in TolWrites())
                if (!_drIds.ContainsKey(n) && await LookupId("datarefs", n, ct) is long id) _drIds[n] = id;
            foreach (var c in TolCommands())
                if (!_cmdIds.ContainsKey(c) && await LookupId("commands", c, ct) is long id) _cmdIds[c] = id;
            // text de les pantalles de les MCDU: ~150 datarefs per MCDU, es resolen tots d'una sola petició (0,4 s)
            _mcduText.Clear(); _lastMcdu[0] = _lastMcdu[1] = null;
            _mcduBootClr[0] = _mcduBootClr[1] = true; _mcduInit[0] = _mcduInit[1] = false;
            try { await LookupMcduAsync(ct); } catch (OperationCanceledException) { throw; } catch { }

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri(WsUrl), ct);
            _ws = ws;
            try
            {
                // (Pere 2026-12-26) FCU, EFIS, ND i RMP per UDP (RREF, ~43 ms); la resta pel WebSocket (~175 ms).
                // Si X-Plane no respon per UDP, tot pel WebSocket (XPlaneLink.Rref.cs).
                var fast = await StartRrefAsync(ct);
                await SubscribeValidAsync(ws, ct, fast);
                SetLoaded(true);
                RrefFeedOn();

                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var watch = WatchAircraftAsync(sessionCts.Token);
                var buf = new byte[64 * 1024];
                var msg = new System.IO.MemoryStream();
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested && !watch.IsCompleted)
                {
                    var recv = ws.ReceiveAsync(new ArraySegment<byte>(buf), sessionCts.Token);
                    if (await Task.WhenAny(recv, watch) == watch) break;   // el ToLiss ja no hi és
                    var r = await recv;
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    msg.Write(buf, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    lock (_msgLock) HandleMessage(msg.ToArray());
                    msg.SetLength(0);
                }
                sessionCts.Cancel();
            }
            finally
            {
                StopRref();
                _ws = null;
                try { if (ws.State == WebSocketState.Open) await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch { }
            }
        }

        /// <summary>Acaba quan el ToLiss deixa d'estar carregat (comprovació cada 5 s).</summary>
        async Task WatchAircraftAsync(CancellationToken ct, string probe = ToLissProbe)
        {
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(5000, ct); } catch { return; }
                try { if (await LookupId("datarefs", probe, ct) is not long) return; if (probe == FfProbe && !await AcfIsA32xAsync(ct)) return; }
                catch (OperationCanceledException) { return; }
                catch { return; }
            }
        }

        // ── Pantalles de les MCDU (text dels datarefs AirbusFBW/MCDU1… i MCDU2…) ──
        const string McduPrefix = "AirbusFBW/MCDU";
        readonly Dictionary<string, string> _mcduText = new();
        readonly panelAIR1000.McduScreen?[] _lastMcdu = new panelAIR1000.McduScreen?[2];
        /// <summary>Pantalla d'una MCDU (1 capità, 2 primer oficial) (al fil de la interfície).</summary>
        public event Action<int, panelAIR1000.McduScreen>? McduChanged;

        /// <summary>
        /// Tecles de les MCDU del pedestal → commands del ToLiss (comprovats a la llista de commands d'X-Plane; n'hi ha 72
        /// per MCDU). Totes les tecles de l'app envien "PUSH".
        /// </summary>
        static readonly Dictionary<string, string> McduCmdMap = BuildMcduCmdMap();
        static Dictionary<string, string> BuildMcduCmdMap()
        {
            var m = new Dictionary<string, string>();
            for (int u = 1; u <= 2; u++)
            {
                string a = "PED_MCDU" + u + "_", x = "AirbusFBW/MCDU" + u;
                for (int i = 1; i <= 6; i++) { m[a + "LSK" + i + "L"] = x + "LSK" + i + "L"; m[a + "LSK" + i + "R"] = x + "LSK" + i + "R"; }
                foreach (var (key, cmd) in new[]
                {
                    ("DIR", "DirTo"), ("PROG", "Prog"), ("PERF", "Perf"), ("INIT", "Init"), ("DATA", "Data"),
                    ("FPLN", "Fpln"), ("RADNAV", "RadNav"), ("FUELPRED", "FuelPred"), ("SECFPLN", "SecFpln"), ("ATCCOMM", "ATC"),
                    ("MCDUMENU", "Menu"), ("AIRPORT", "Airport"),
                    ("PREV", "SlewLeft"), ("NEXT", "SlewRight"), ("UP", "SlewUp"), ("DOWN", "SlewDown"),
                    ("BRT", "KeyBright"), ("DIM", "KeyDim"),
                    ("KEY_DIV", "KeySlash"), ("KEY_SP", "KeySpace"), ("KEY_OVFY", "KeyOverfly"), ("KEY_CLR", "KeyClear"),
                    ("KEY_DOT", "KeyDecimal"), ("KEY_PLUSMINUS", "KeyPM"),
                })
                    m[a + key] = x + cmd;
                for (char c = 'A'; c <= 'Z'; c++) m[a + "KEY_" + c] = x + "Key" + c;
                for (char c = '0'; c <= '9'; c++) m[a + "KEY_" + c] = x + "Key" + c;
            }
            return m;
        }

        /// <summary>Resol d'una sola petició els ID de tots els datarefs de text de les dues MCDU i els afegeix a les lectures.</summary>
        async Task LookupMcduAsync(CancellationToken ct)
        {
            // commands de les tecles (també d'una sola petició)
            using (var cr = await _http.GetAsync(RestBase + "commands?fields=id,name", ct))
                if (cr.IsSuccessStatusCode)
                {
                    using var cdoc = JsonDocument.Parse(await cr.Content.ReadAsByteArrayAsync(ct));
                    var want = new HashSet<string>(McduCmdMap.Values); want.UnionWith(RmpCmdMap.Values);
                    if (cdoc.RootElement.TryGetProperty("data", out var carr) && carr.ValueKind == JsonValueKind.Array)
                        foreach (var e in carr.EnumerateArray())
                        {
                            string? name = e.TryGetProperty("name", out var n) ? n.GetString() : null;
                            if (name != null && want.Contains(name) && e.TryGetProperty("id", out var idEl) && idEl.TryGetInt64(out long cid))
                                _cmdIds[name] = cid;
                        }
                }
            using var resp = await _http.GetAsync(RestBase + "datarefs?fields=id,name,value_type", ct);
            if (!resp.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
            if (!doc.RootElement.TryGetProperty("data", out var arr) || arr.ValueKind != JsonValueKind.Array) return;
            foreach (var e in arr.EnumerateArray())
            {
                string? name = e.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (name == null || !(name.StartsWith(McduPrefix + "1") || name.StartsWith(McduPrefix + "2"))) continue;
                // text ("data") i el número de les fletxes ↑↓ (VertSlewKeys)
                if (!e.TryGetProperty("value_type", out var vt) || (vt.GetString() != "data" && !name.EndsWith("VertSlewKeys"))) continue;
                if (!e.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out long id)) continue;
                _drIds[name] = id; _drNames[id] = name;
            }
        }

        /// <summary>
        /// En carregar un vol, el ToLiss mostra "CLR" al scratchpad de la pàgina d'identificació (A320-xxx) sense
        /// publicar-lo (comprovat: spw i spa a zero). L'app l'hi posa mentre el scratchpad i el títol no canviïn per
        /// primer cop després de connectar; a partir d'aquí tot surt dels datarefs (prémer CLR ja el publica a spw).
        /// </summary>
        readonly bool[] _mcduBootClr = new bool[2], _mcduInit = new bool[2];
        readonly int[] _mcduSlew = new int[2];

        void PublishMcdu(bool[] dirty)
        {
            for (int u = 0; u < 2; u++)
            {
                if (!dirty[u]) continue;
                _mcduInit[u] = true;
                panelAIR1000.McduScreen s;
                string P = McduPrefix + (u + 1);
                lock (_mcduText)
                {
                    string? Get(string n) => _mcduText.TryGetValue(n, out var t) ? t : null;
                    bool boot = _mcduBootClr[u] && string.IsNullOrWhiteSpace(Get(P + "spw")) && string.IsNullOrWhiteSpace(Get(P + "spa"))
                                && (Get(P + "titlew") ?? "").Contains("A320-");
                    s = panelAIR1000.McduScreen.Build(u + 1, n => boot && n == P + "spw" ? "CLR" : Get(n));
                    s.VertSlew = _mcduSlew[u];
                }
                if (s.Equals(_lastMcdu[u])) continue;
                _lastMcdu[u] = s;
                int unit = u + 1;
                Post(() => McduChanged?.Invoke(unit, s));
            }
        }

        void HandleMessage(byte[] data)
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var t) || t.GetString() != "dataref_update_values") return;
            if (!root.TryGetProperty("data", out var d) || d.ValueKind != JsonValueKind.Object) return;
            var mcduDirty = new bool[2];
            foreach (var p in d.EnumerateObject())
            {
                if (!long.TryParse(p.Name.Trim(), out var id) || !_drNames.TryGetValue(id, out var name)) continue;
                var v = p.Value;
                if (name.StartsWith(McduPrefix) && name.EndsWith("VertSlewKeys"))
                {
                    if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > 0) v = v[0];
                    if (v.ValueKind != JsonValueKind.Number) continue;
                    int mu2 = name[McduPrefix.Length] == '2' ? 1 : 0;
                    _mcduSlew[mu2] = (int)Math.Round(v.GetDouble());
                    mcduDirty[mu2] = true;
                    continue;
                }
                if (name.StartsWith(McduPrefix) && v.ValueKind == JsonValueKind.String)
                {
                    // text en base64 (Latin-1, acabat en zeros)
                    string txt;
                    try { txt = Encoding.Latin1.GetString(Convert.FromBase64String(v.GetString() ?? "")).Split('\0')[0]; }
                    catch { continue; }
                    int mu = name[McduPrefix.Length] == '2' ? 1 : 0;
                    lock (_mcduText)
                    {
                        // primer canvi del scratchpad o del títol després de connectar: ja no cal el "CLR" de l'arrencada
                        if (_mcduInit[mu] && (name.EndsWith("spw") || name.EndsWith("spa") || name.EndsWith("titlew"))
                            && (!_mcduText.TryGetValue(name, out var old) || old != txt))
                            _mcduBootClr[mu] = false;
                        _mcduText[name] = txt;
                    }
                    mcduDirty[mu] = true;
                    continue;
                }
                if (name == ThrDr)
                {
                    // un valor per motor: es publiquen els dos primers
                    if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() >= 2 && v[0].ValueKind == JsonValueKind.Number && v[1].ValueKind == JsonValueKind.Number)
                    {
                        var thr = ((float)MapLin(v[0].GetDouble(), ThrSim, ThrApp), (float)MapLin(v[1].GetDouble(), ThrSim, ThrApp));
                        if (_lastThr != thr) { _lastThr = thr; Post(() => ThrottleChanged?.Invoke(thr.Item1, thr.Item2)); }
                    }
                    continue;
                }
                if (name == ChronoBtnDr && v.ValueKind == JsonValueKind.Array)
                {
                    // tercer element: botó DATE (mesurat al ToLiss: 1 mentre es mostra la data)
                    if (v.GetArrayLength() > 2 && v[2].ValueKind == JsonValueKind.Number) lock (_values) _values[DateHeldKey] = v[2].GetDouble();
                    continue;
                }
                if (name == BrakeTempDr && v.ValueKind == JsonValueKind.Array)
                {
                    // temperatura dels frens: la més alta de totes les rodes
                    double max = double.MinValue;
                    foreach (var e in v.EnumerateArray()) if (e.ValueKind == JsonValueKind.Number) max = Math.Max(max, e.GetDouble());
                    if (max > double.MinValue) lock (_values) _values[name] = max;
                    continue;
                }
                if (name == DuBrtDr)
                {
                    // lluminositat de cada pantalla: els elements de l'ECAM, com a posicions dels rotatius (0 … 8)
                    if (v.ValueKind == JsonValueKind.Array)
                        foreach (var (bid, bix) in DuBrt)
                            if (v.GetArrayLength() > bix && v[bix].ValueKind == JsonValueKind.Number)
                            {
                                int bp = (int)Math.Round(Math.Clamp(v[bix].GetDouble(), 0, 1) * 8);
                                bool same;
                                lock (_values) { same = _lastPos.TryGetValue(bid, out var was) && was == bp; if (!same) _lastPos[bid] = bp; }
                                if (!same) Post(() => PositionChanged?.Invoke(bid, bp));
                            }
                    continue;
                }
                if (HandleAcp(name, v)) continue;
                if (HandleRmp(name, v)) continue;
                if (name == TailDr)
                {
                    // text en base64 (bytes acabats en zeros)
                    if (v.ValueKind != JsonValueKind.String) continue;
                    string tail;
                    try { tail = Encoding.ASCII.GetString(Convert.FromBase64String(v.GetString() ?? "")).Split('\0')[0].Trim(); }
                    catch { continue; }
                    if (_lastTail != tail) { _lastTail = tail; Post(() => RegistrationChanged?.Invoke(tail)); }
                    continue;
                }
                if (StoreTol(name, v)) continue;   // (overhead nou del ToLiss: cada element de la llista, "nom[i]")
                if (v.ValueKind == JsonValueKind.Array) { if (v.GetArrayLength() == 0) continue; v = v[0]; }
                if (v.ValueKind == JsonValueKind.Number) lock (_values) _values[name] = v.GetDouble();
            }
            lock (_values) { PublishBaro(); PublishFcu(); PublishLights(); PublishPositions(); PublishLegends(); PublishClock(); PublishGear(); PublishEngine(); PublishTrim(); PublishFlaps(); PublishRmp(); PublishSpdBrk(); PublishTol(); }
            if (mcduDirty[0] || mcduDirty[1]) PublishMcdu(mcduDirty);
        }

        // ── RMP del ToLiss (provat al ToLiss 2026-12-01) ──
        //  Pantalles: AirbusFBW/RMPn/ActiveWindowString i StandbyWindowString (text ja fet: "118.655", " dAtA ", " C/000", "  1050").
        //  Llums AirbusFBW/RMPnLights: [1] VHF1 [2] VHF2 [3] VHF3 [4] HF1 [5] HF2 [6] AM [7] VOR [8] ILS [9] MLS [10] ADF [11] BFO
        //  [12] SEL [13] NAV. Interruptor AirbusFBW/RMPnSwitch (1 = ON), tapa del NAV ckpt/radio/n/radioNavCover (1 = oberta).
        //  Ordres: VHF1Capt … AMCapt (RMP1) / …Co (RMP2), RMPn/BackupNav(VOR|ILS|ADF|BFO)Press, RMPSwapCapt / Co,
        //  RMPnFreqUp/Down Lrg / Sml.
        static readonly string[] RmpReads =
        {
            "AirbusFBW/RMP1Switch", "AirbusFBW/RMP2Switch", "ckpt/radio/1/radioNavCover", "ckpt/radio/2/radioNavCover",
            "AirbusFBW/RMP1Lights", "AirbusFBW/RMP2Lights",
            "AirbusFBW/RMP1/ActiveWindowString", "AirbusFBW/RMP1/StandbyWindowString",
            "AirbusFBW/RMP2/ActiveWindowString", "AirbusFBW/RMP2/StandbyWindowString",
            // RMP3 de l'overhead (ids RMP_*; Pere 2026-12-07)
            "AirbusFBW/RMP3Switch", "ckpt/radio/3/radioNavCover", "AirbusFBW/RMP3Lights",
            "AirbusFBW/RMP3/ActiveWindowString", "AirbusFBW/RMP3/StandbyWindowString",
        };
        /// <summary>Prefix dels ids de l'app per a cada RMP / ACP: 1 i 2 al pedestal, 3 a l'overhead (RMP_*, ACP_*).</summary>
        static string RmpP(int u) => u == 3 ? "RMP_" : $"PED_RMP{u}_";
        static string AcpP(int u) => u == 3 ? "ACP_" : $"PED_ACP{u}_";
        /// <summary>Llums en intensitat (RMP, ACP): per sobre d'això, encès (apagat = 0; encès, de 0,1 a 1 segons la brillantor).</summary>
        const double LitMin = 0.02;
        static readonly string[] RmpLightKeys = { "", "VHF1", "VHF2", "VHF3", "HF1", "HF2", "AM", "VOR", "ILS", "MLS", "ADF", "BFO", "SEL", "NAV" };
        static readonly Dictionary<string, string> RmpCmdMap = BuildRmpCmdMap();
        static Dictionary<string, string> BuildRmpCmdMap()
        {
            var m = new Dictionary<string, string>();
            for (int u = 1; u <= 3; u++)
            {
                // (RMP3: VHF1RMP3 … AMRMP3 i RMP3Swap, noms diferents dels de l'RMP1 / 2)
                string p = RmpP(u), s = u == 1 ? "Capt" : u == 2 ? "Co" : "RMP3";
                foreach (var k in new[] { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "AM" }) m[p + k + "|PUSH"] = $"AirbusFBW/{k}{s}";
                m[p + "NAV|PUSH"] = $"AirbusFBW/RMP{u}/BackupNavPress";
                foreach (var k in new[] { "VOR", "ILS", "ADF", "BFO" }) m[p + k + "|PUSH"] = $"AirbusFBW/RMP{u}/BackupNav{k}Press";
                m[p + "XFER|PUSH"] = u == 3 ? "AirbusFBW/RMP3Swap" : $"AirbusFBW/RMPSwap{s}";
                m[p + "TUNING_KNOB|INC"] = $"AirbusFBW/RMP{u}FreqUpLrg"; m[p + "TUNING_KNOB|DEC"] = $"AirbusFBW/RMP{u}FreqDownLrg";
                m[p + "TUNING_KNOB|INC_FINE"] = $"AirbusFBW/RMP{u}FreqUpSml"; m[p + "TUNING_KNOB|DEC_FINE"] = $"AirbusFBW/RMP{u}FreqDownSml";
            }
            return m;
        }
        /// <summary>Text d'una pantalla (p.ex. PED_RMP1_ACTIVE) (al fil de la interfície).</summary>
        public event Action<string, string>? DisplayChanged;
        readonly Dictionary<string, string> _lastDisp = new();

        /// <summary>Pantalles i llums de l'RMP (true si el dataref era de l'RMP).</summary>
        bool HandleRmp(string name, JsonElement v)
        {
            if (!name.StartsWith("AirbusFBW/RMP")) return false;
            int u = name.Length > 13 && name[13] is '1' or '2' or '3' ? name[13] - '0' : 0;
            if (u == 0) return false;
            string p = RmpP(u);
            if (name.EndsWith("WindowString"))
            {
                if (v.ValueKind != JsonValueKind.String) return true;
                string t;
                try { t = Encoding.ASCII.GetString(Convert.FromBase64String(v.GetString() ?? "")).Split('\0')[0].Trim().Replace('/', '-'); }
                catch { return true; }
                string id = p + (name.Contains("Active") ? "ACTIVE" : "STBY");
                lock (_values) { if (_lastDisp.TryGetValue(id, out var old) && old == t) return true; _lastDisp[id] = t; }
                Post(() => DisplayChanged?.Invoke(id, t));
                return true;
            }
            if (name.EndsWith("Lights"))
            {
                if (v.ValueKind != JsonValueKind.Array) return true;
                int n = Math.Min(v.GetArrayLength(), RmpLightKeys.Length);
                for (int i = 1; i < n; i++)
                {
                    if (v[i].ValueKind != JsonValueKind.Number) continue;
                    // (Pere 2026-12-04) el ToLiss dona la intensitat del llum, que baixa amb la brillantor de la cabina (encès
                    // a 0,25 amb la cabina fosca; apagat = 0 exacte): encès és qualsevol valor per sobre de 0
                    string id = p + RmpLightKeys[i]; bool on = v[i].GetDouble() > LitMin;
                    lock (_values) { if (_lastLights.TryGetValue(id, out var was) && was == on) continue; _lastLights[id] = on; }
                    Post(() => LightChanged?.Invoke(id, on));
                }
                return true;
            }
            return false;   // (RMPnSwitch: valor numèric normal)
        }

        void PublishRmp()
        {
            for (int u = 1; u <= 3; u++)
            {
                string p = RmpP(u);
                foreach (var (dr, id, val) in new[] { ($"AirbusFBW/RMP{u}Switch", p + "ON_OFF", 0), ($"ckpt/radio/{u}/radioNavCover", p + "NAV_GUARD", 1) })
                {
                    if (!_values.TryGetValue(dr, out var x)) continue;
                    int idx = id.EndsWith("ON_OFF") ? (x > 0.5 ? 0 : 1) : (x > 0.5 ? 1 : 0);   // app: ON_OFF 0 = ON; tapa 1 = oberta
                    if (_lastPos.TryGetValue(id, out var was) && was == idx) continue;
                    _lastPos[id] = idx;
                    Post(() => PositionChanged?.Invoke(id, idx));
                }
            }
        }

        /// <summary>Ordre de l'RMP cap al ToLiss. Retorna true si l'ha gestionada.</summary>
        bool SendRmp(string id, string cmd)
        {
            int u = id.StartsWith("RMP_") ? 3 : id.Length > 7 ? id[7] - '0' : 0;
            if (u is < 1 or > 3) return false;
            string p = RmpP(u);
            void SetDr(string dr, double val)
            {
                if (_drIds.TryGetValue(dr, out var did))
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = did, value = val } } } });
            }
            if (id == p + "ON_OFF" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var pp)) { SetDr($"AirbusFBW/RMP{u}Switch", pp == 0 ? 1 : 0); return true; }
            if (id == p + "NAV_GUARD") { int o = cmd == "OPEN" ? 1 : 0; SetDr($"ckpt/radio/{u}/radioNavCover", o); return true; }
            if (id == p + "TUNING_KNOB" && TolComWrite(u, cmd)) return true;   // (COM: s'escriu la freqüència, XPlaneLink.Rref.cs)
            if (RmpCmdMap.TryGetValue(id + "|" + cmd, out var c))
            {
                if (_cmdIds.TryGetValue(c, out var cid))
                    _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = true, duration = 0.1 } } } });
                return true;
            }
            return id.StartsWith(p);   // (p.ex. la tecla MLS / GLS: el ToLiss no en té ordre)
        }

        void PublishSpdBrk()
        {
            if (!_values.TryGetValue(SpdBrkDr, out var v)) return;
            bool armed = v < -0.25;
            var s = (armed ? 0f : (float)Math.Round(Math.Clamp(v, 0, 1), 3), armed);
            if (_lastSpdBrk == s) return;
            _lastSpdBrk = s;
            Post(() => SpeedBrakeChanged?.Invoke(s.Item1, s.Item2));
        }

        void PublishFlaps()
        {
            if (!_values.TryGetValue(FlapsDr, out var v)) return;
            int i = (int)Math.Round(Math.Clamp(v, 0, 1) * 4);
            if (_lastFlaps == i) return;
            _lastFlaps = i;
            Post(() => PositionChanged?.Invoke("PED_FLAPS", i));
        }

        void PublishTrim()
        {
            if (!_values.TryGetValue(TrimDr, out var v)) return;
            float t = (float)Math.Round(v, 3);
            if (_lastTrim == t) return;
            _lastTrim = t;
            Post(() => TrimChanged?.Invoke(t));
        }

        void PublishEngine()
        {
            bool hasDc = _values.TryGetValue(DualCoolRemDr, out var dc), hasIdx = _values.TryGetValue(EngIdxDr, out var ix);
            if (!hasDc && !hasIdx) return;
            bool pwg = hasDc ? dc < 0.5 : ix < 2.5;
            if (_lastPwg == pwg) return;
            _lastPwg = pwg;
            Post(() => PwgChanged?.Invoke(pwg));
        }

        void PublishGear()
        {
            if (_values.TryGetValue(GearLeverAnimDr, out var v))
            {
                // es dona per moguda quan surt un 5% de l'extrem on era
                bool down = _lastGear ?? v >= 0.5;
                if (down && v < 0.95) down = false; else if (!down && v > 0.05) down = true;
                if (_lastGear != down) { _lastGear = down; Post(() => GearChanged?.Invoke(down)); }
            }
            if (_values.TryGetValue(AccuNeedleDr, out var a) && _values.TryGetValue(LeftBrakeNeedleDr, out var l) && _values.TryGetValue(RightBrakeNeedleDr, out var r))
            {
                var b = ((float)Math.Round(a * 3, 2), (float)Math.Round(l * 3, 2), (float)Math.Round(r * 3, 2));
                if (_lastBrakes != b) { _lastBrakes = b; Post(() => BrakesChanged?.Invoke(b.Item1, b.Item2, b.Item3)); }
            }
        }

        void PublishLegends()
        {
            foreach (var (id, dr, upper, onFn) in LegendMap)
            {
                if (!_values.TryGetValue(dr, out var v)) continue;
                bool on = onFn(v);
                if (_lastLegends.TryGetValue((id, upper), out var was) && was == on) continue;
                _lastLegends[(id, upper)] = on;
                Post(() => LegendChanged?.Invoke(id, upper, on));
            }
        }

        void PublishClock()
        {
            if (!_values.ContainsKey("sim/cockpit2/clock_timer/zulu_time_hours")) return;
            int I(string n) => (int)Math.Round(V(n));
            double chr = V("AirbusFBW/ClockChronoValue");
            int cs = (int)Math.Floor(chr);
            // cronòmetre MM:SS (fins a 99:59). Com al ToLiss: parat + RST (valor exactament 0) → pantalla apagada fins
            // que es torna a prémer CHR; en marxa + RST torna a 0 però continua comptant, i es veu 00:00, 00:01…
            string chrTxt = chr > 0 ? $"{Math.Min(99, cs / 60):00}:{cs % 60:00}" : "";
            // UTC: l'hora; mentre DATE és premut, la data MM:DD:AA (X-Plane no té l'any: el del rellotge del PC)
            string utc = V(DateHeldKey) > 0.5
                ? $"{I("sim/cockpit2/clock_timer/zulu_month"):00}:{I("sim/cockpit2/clock_timer/zulu_day"):00}:{DateTime.UtcNow.Year % 100:00}"
                : $"{I("sim/cockpit2/clock_timer/zulu_time_hours"):00}:{I("sim/cockpit2/clock_timer/zulu_time_minutes"):00}:{I("sim/cockpit2/clock_timer/zulu_time_seconds"):00}";
            string et = B("AirbusFBW/ClockShowsET") ? $"{I("AirbusFBW/ClockETHours"):00}:{I("AirbusFBW/ClockETMinutes"):00}" : "";
            var c = (chrTxt, utc, et);
            if (_lastClock == c) return;
            _lastClock = c;
            Post(() => ClockChanged?.Invoke(c.chrTxt, c.utc, c.et));
        }

        void PublishBaro()
        {
            if (!_values.TryGetValue("sim/cockpit2/gauges/actuators/barometer_setting_in_hg_pilot", out var inHg)) return;
            bool std = _values.TryGetValue("AirbusFBW/BaroStdCapt", out var s) && s > 0.5;
            bool hpa = !_values.TryGetValue("AirbusFBW/BaroUnitCapt", out var u) || u > 0.5;
            double value = hpa ? inHg * 33.8639 : inHg;
            // (encara no tenim el dataref de corrent de l'FCU del ToLiss: es considera que en té mentre hi ha connexió)
            var baro = (true, std ? 0 : 1, value, !hpa);
            if (_lastBaro == baro) return;
            _lastBaro = baro;
            Post(() => BaroChanged?.Invoke(baro.Item1, baro.Item2, baro.Item3, baro.Item4));
        }

        double V(string name) => _values.TryGetValue(name, out var v) ? v : 0;
        bool B(string name) => V(name) > 0.5;

        void PublishFcu()
        {
            if (!_values.ContainsKey("sim/cockpit/autopilot/altitude")) return;
            // (sense dataref de corrent de l'FCU: encesa mentre hi ha connexió)
            var s = new panelAIR1000.FcuState(true,
                V("sim/cockpit2/autopilot/airspeed_dial_kts_mach"), B("sim/cockpit/autopilot/airspeed_is_mach"),
                B("AirbusFBW/SPDdashed"), B("AirbusFBW/SPDmanaged"),
                V("sim/cockpit/autopilot/heading_mag"), B("AirbusFBW/HDGdashed"), B("AirbusFBW/HDGmanaged"), B("AirbusFBW/HDGTRKmode"),
                V("sim/cockpit/autopilot/altitude"), B("AirbusFBW/ALTmanaged"),
                // en mode TRK-FPA el ToLiss guarda l'FPA a vertical_velocity multiplicat per 1000 (200 = 0.2°);
                // el dataref estàndard sim/cockpit2/autopilot/fpa queda sempre a 0
                V("sim/cockpit/autopilot/vertical_velocity"), V("sim/cockpit/autopilot/vertical_velocity") / 1000.0, B("AirbusFBW/VSdashed"));
            if (s != _lastFcu) { _lastFcu = s; Post(() => FcuChanged?.Invoke(s)); }
            if (_values.ContainsKey("AirbusFBW/ALT100_1000"))
            {
                bool k = B("AirbusFBW/ALT100_1000");
                if (k != _lastAltStep) { _lastAltStep = k; Post(() => AltStepChanged?.Invoke(k)); }
            }
        }

        void PublishLights()
        {
            foreach (var (id, dr, min) in LightMap)
            {
                if (!_values.TryGetValue(dr, out var v)) continue;
                bool on = v >= min;
                if (_lastLights.TryGetValue(id, out var was) && was == on) continue;
                _lastLights[id] = on;
                Post(() => LightChanged?.Invoke(id, on));
            }
        }

        void PublishPositions()
        {
            // GRAVITY GEAR (maneta: 3 voltes = estesa) i pantalla del RUD TRIM
            if (_values.TryGetValue(GravityDr, out var gv))
            {
                int gi = gv >= 1000 ? 1 : 0;
                if (!_lastPos.TryGetValue("PED_GRAVITY_GEAR", out var gw) || gw != gi) { _lastPos["PED_GRAVITY_GEAR"] = gi; Post(() => PositionChanged?.Invoke("PED_GRAVITY_GEAR", gi)); }
                // manovella: (fora ? 1000 : 0) + voltes × 100
                bool gon = _values.TryGetValue(GravityOnDr, out var gov) && gov > 0.5;
                int ge = (gon ? 1000 : 0) + (int)Math.Round(Math.Clamp(gv / 1060.0 * 3.0, 0, 3) * 100);
                if (!_lastPos.TryGetValue("PED_GRAVITY_CRANK", out var gcw) || gcw != ge) { _lastPos["PED_GRAVITY_CRANK"] = ge; Post(() => PositionChanged?.Invoke("PED_GRAVITY_CRANK", ge)); }
            }
            if (_values.TryGetValue(RudTrimDr, out var rv))
            {
                // (rudder_trim −1 … 1 → graus × 30: el ToLiss marca 25,0 on abans l'app en deia 16,7 amb × 20, Pere 2026-12-04)
                double deg = rv * 30, a = Math.Round(Math.Abs(deg), 1);
                string rt = (a < 0.05 ? " " : deg < 0 ? "L" : "R") + (a >= 10 ? "" : " ") + a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                if (!_lastDisp.TryGetValue("PED_RUD_TRIM_DISP", out var ro) || ro != rt) { _lastDisp["PED_RUD_TRIM_DISP"] = rt; Post(() => DisplayChanged?.Invoke("PED_RUD_TRIM_DISP", rt)); }
            }
            // GAIN i TILT del radar: gir del pom en graus → posició de l'app més propera
            foreach (var (wid, wdr, wf, wn) in new (string, string, Func<int, double>, int)[]
                     { ("PED_WX_GAIN", WxGainDr, WxGainVal, panelAIR1000.A320OverheadControl.WxGainA.Length),
                       ("PED_WX_TILT", WxTiltDr, WxTiltVal, panelAIR1000.A320OverheadControl.WxTiltA.Length) })
            {
                if (!_values.TryGetValue(wdr, out var wv)) continue;
                int wi = WxNearest(wf, wn, wv);
                if (_lastPos.TryGetValue(wid, out var ww) && ww == wi) continue;
                _lastPos[wid] = wi;
                Post(() => PositionChanged?.Invoke(wid, wi));
            }
            foreach (var (aid, adr) in AnalogPos)
            {
                if (!_values.TryGetValue(adr, out var av)) continue;
                int ai = (int)Math.Round(Math.Clamp(av, 0, 1) * 8);
                if (_lastPos.TryGetValue(aid, out var aw) && aw == ai) continue;
                _lastPos[aid] = ai;
                Post(() => PositionChanged?.Invoke(aid, ai));
            }
            foreach (var (id, dr, toSim) in PosMap)
            {
                if (!_values.TryGetValue(dr, out var v)) continue;
                // INT / RAD: l'animació (knobs.obj) va de 0 (RAD) a 1 (INT, 60°) i el ToLiss en carregar-se hi posa valors fora
                // de rang (150, −1) que la VC retalla: ≥ 0,5 és INT i la resta RAD (sinó l'app la deixava al mig)
                if (id.EndsWith("_INT_RAD")) v = v >= 0.5 ? 1 : 0;
                int idx = toSim == null ? (int)Math.Round(v) : Array.IndexOf(toSim, (int)Math.Round(v));
                if (idx < 0) continue;
                if (_lastPos.TryGetValue(id, out var was) && was == idx) continue;
                _lastPos[id] = idx;
                Post(() => PositionChanged?.Invoke(id, idx));
            }
        }

        /// <summary>true = X-Plane respon a l'API web (hi hagi o no un ToLiss carregat).</summary>
        public bool XpRunning { get; private set; }
        /// <summary>X-Plane ha començat o deixat de respondre (al fil de la interfície).</summary>
        public event Action<bool>? XpRunningChanged;
        void SetRunning(bool on)
        {
            if (XpRunning == on) return;
            XpRunning = on;
            Post(() => XpRunningChanged?.Invoke(on));
        }

        void SetLoaded(bool on)
        {
            if (A320Loaded == on) return;
            A320Loaded = on;
            Post(() => A320Changed?.Invoke(on));
        }

        /// <summary>Ordre del panell cap a X-Plane (es crida des del fil de la interfície; s'envia en segon pla).</summary>
        public void SendCommand(string id, string cmd)
        {
            if (!A320Loaded || _ws == null) return;
            if (IsFf) { SendFf(id, cmd); return; }   // FlightFactor A320 (XPlaneLink.Ff.cs)
            if (TrySendTol(id, cmd)) return;   // overhead nou (XPlaneLink.TolissOvhd.cs)
            // RMP abans que res (el bloc general de "POS:n" acaba sempre amb return i l'interruptor ON/OFF no hi arribava)
            if ((id.StartsWith("PED_RMP") || id.StartsWith("RMP_")) && SendRmp(id, cmd)) return;
            if (SendAcp(id, cmd)) return;
            if (SendRudTrimHold(id, cmd)) return;
            // GCS del radar (palanca amb molla): mentre l'app la té a OFF (POS:0) es manté AirbusFBW/WX_GCS_HoldToOff; en tornar a
            // AUTO (POS:1) es deixa anar
            if (id == "PED_WX_GCS" && cmd.StartsWith("POS:"))
            {
                if (_cmdIds.TryGetValue(GcsCmd, out var gcsid))
                    _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = gcsid, is_active = cmd == "POS:0" } } } });
                return;
            }
            SendCommandRest(id, cmd);
        }

        /// <summary>
        /// RUD TRIM (ToLiss i FF, ordres genèriques d'X-Plane): mentre el pom és a L / R es manté l'ordre activa (com el pom de la
        /// VC, que la segueix); al mig, es deixa anar, però com a mínim RudTapMs després de prémer (un toc = 0,1°).
        /// </summary>
        bool SendRudTrimHold(string id, string cmd)
        {
            if (id == "PED_RUD_TRIM" && cmd.StartsWith("POS:"))
            {
                string? want = cmd == "POS:0" ? CommandMap[(id, "#L")] : cmd == "POS:2" ? CommandMap[(id, "#R")] : null;
                var cmds = new List<object>();
                void Off(string c) { if (_cmdIds.TryGetValue(c, out var oid)) cmds.Add(new { id = oid, is_active = false }); }
                if (want != null)
                {
                    // (un toc d'abans encara actiu, esperant el temps mínim: si és el mateix sentit, s'hi continua)
                    string? still = _rudPending; _rudPending = null; _rudGen++;
                    if (_rudHold != null && _rudHold != want) Off(_rudHold);
                    if (still != null && still != want) Off(still);
                    if (want != _rudHold && want != still && _cmdIds.TryGetValue(want, out var nh)) cmds.Add(new { id = nh, is_active = true });
                    if (want != _rudHold) _rudClock.Restart();
                }
                else if (_rudHold != null)
                {
                    long rest = RudTapMs - _rudClock.ElapsedMilliseconds;
                    if (rest > 0)
                    {
                        int gen = ++_rudGen; string held = _rudHold; _rudPending = held; _rudHold = null;
                        _ = Task.Delay((int)rest).ContinueWith(_ => Post(() =>
                        {
                            if (gen != _rudGen || _rudPending != held) return;
                            _rudPending = null;
                            if (_cmdIds.TryGetValue(held, out var hid))
                                _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = hid, is_active = false } } } });
                        }));
                        return true;
                    }
                    Off(_rudHold);
                }
                _rudHold = want;
                if (cmds.Count > 0) _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = cmds } });
                return true;
            }
            return false;
        }

        /// <summary>Resta d'ordres del ToLiss (vegeu SendCommand).</summary>
        void SendCommandRest(string id, string cmd)
        {
            // GRAVITY GEAR: la maneta a 3 voltes (1060°) o a 0
            if (id == "PED_GRAVITY_GEAR" && (cmd == "DOWN" || cmd == "UP"))
            {
                if (_drIds.TryGetValue(GravityDr, out var gid))
                {
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = gid, value = cmd == "DOWN" ? 1060.0 : 0.0 } } } });
                }
                return;
            }
            // manovella (captura 215): fora / guardada (gravityGearOn 0 … 1) i voltes (gravityGear: 3 voltes = 1060°)
            if (id == "PED_GRAVITY_GEAR" && (cmd.StartsWith("HANDLE:") || cmd.StartsWith("TURNS:")))
            {
                bool hd = cmd.StartsWith("HANDLE:");
                double val;
                if (hd) val = cmd == "HANDLE:1" ? 1.0 : 0.0;
                else if (double.TryParse(cmd.AsSpan(6), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tn)) val = Math.Clamp(tn, 0, 3) / 3.0 * 1060.0;
                else return;
                if (_drIds.TryGetValue(hd ? GravityOnDr : GravityDr, out var gcid))
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = gcid, value = val } } } });
                return;
            }
            if (id == "MIP_BARO" && (cmd == "INC" || cmd == "DEC") && TryBaroHpaStep(cmd == "INC" ? 1 : -1)) return;
            // pom del baròmetre de l'ISIS: AirbusFBW/ISISetSelRotation és un comptador (cada pas, ±1; comprovat al ToLiss)
            if (id == "MIP_ISIS_BARO" && (cmd == "INC" || cmd == "DEC"))
            {
                if (!_drIds.TryGetValue(IsiRotDr, out var rid)) return;
                long now = Environment.TickCount64;
                double cur;
                lock (_values) cur = _pendingIsiRot.HasValue && now - _pendingIsiTicks < 1000 ? _pendingIsiRot.Value : _values.GetValueOrDefault(IsiRotDr);
                double next = cur + (cmd == "INC" ? 1 : -1);
                _pendingIsiRot = next; _pendingIsiTicks = now;
                _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = rid, value = next } } } });
                return;
            }
            if (id == "PED_SPEEDBRAKE")
            {
                // palanca de l'app: POS:x (0 RET … 1 FULL), ARM (−0,5) i DISARM (0, RET)
                if (!_drIds.TryGetValue(SpdBrkDr, out var sid)) return;
                double val = cmd == "ARM" ? -0.5 : cmd == "DISARM" ? 0 : cmd.StartsWith("POS:") && double.TryParse(cmd.AsSpan(4), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sp) ? Math.Clamp(sp, 0, 1) : double.NaN;
                if (!double.IsNaN(val)) _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = sid, value = val } } } });
                return;
            }
            if (id == "PED_FLAPS")
            {
                // palanca de flaps de l'app: "POS:n" (0 … 4) → flap_ratio = n / 4
                if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var fp) && _drIds.TryGetValue(FlapsDr, out var fid))
                {
                    fp = Math.Clamp(fp, 0, 4);
                    lock (_values) _lastFlaps = fp;
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = fid, value = fp / 4.0 } } } });
                }
                return;
            }
            if (id == "PED_TRIM")
            {
                // rodes de l'app: BEGIN (punt de partida: l'objectiu encara recent o la lectura) i DELTA:x (graus de trim
                // girats des de BEGIN, 1 volta = 2°) → s'escriu la posició a PitchTrimPosition
                long now = Environment.TickCount64;
                if (cmd == "BEGIN")
                {
                    lock (_values) _trimBase = _trimTarget is double tt && now - _trimTargetTicks < 1000 ? tt : _values.GetValueOrDefault(TrimDr);
                    return;
                }
                if (!cmd.StartsWith("DELTA:") || !_drIds.TryGetValue(TrimDr, out var trid) || !double.TryParse(cmd.AsSpan(6),
                        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d)) return;
                double target = Math.Round(Math.Clamp(_trimBase + d, -4.0, 13.5), 4);
                _trimTarget = target; _trimTargetTicks = now;
                _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = trid, value = target } } } });
                return;
            }
            if (id == "MIP_THROTTLE")
            {
                // palanques arrossegades a l'app ("BOTH:v", "LEFT:v", "RIGHT:v"): s'escriu throttle_input de cada motor
                // (el ToLiss només hi torna a posar la palanca física quan aquesta es mou)
                int colon = cmd.IndexOf(':');
                if (colon < 0 || !_drIds.TryGetValue(ThrDr, out var tid) || !double.TryParse(cmd.AsSpan(colon + 1),
                        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double p)) return;
                double sim = Math.Round(MapLin(p, ThrApp, ThrSim), 4);
                string which = cmd[..colon];
                var drs = new List<object>();
                if (which != "RIGHT") drs.Add(new { id = tid, value = sim, index = 0 });
                if (which != "LEFT") drs.Add(new { id = tid, value = sim, index = 1 });
                _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = drs } });
                return;
            }
            if ((id == "PED_WX_GAIN" || id == "PED_WX_TILT") && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var wpos))
            {
                bool gain = id == "PED_WX_GAIN";
                if (_drIds.TryGetValue(gain ? WxGainDr : WxTiltDr, out var wxid))
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = wxid, value = gain ? WxGainVal(wpos) : WxTiltVal(wpos) } } } });
                return;
            }
            foreach (var (aid, adr) in AnalogPos)
                if (aid == id && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var apos))
                {
                    if (!_drIds.TryGetValue(adr, out var adid)) return;
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = adid, value = Math.Clamp(apos, 0, 8) / 8.0 } } } });
                    return;
                }
            // lluminositat de l'ECAM: un element de DUBrightness (posició 0 … 4 → 0 … 1)
            foreach (var (bid, bix) in DuBrt)
                if (bid == id && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var bpos))
                {
                    if (!_drIds.TryGetValue(DuBrtDr, out var bdr)) return;
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = bdr, value = Math.Clamp(bpos, 0, 8) / 8.0, index = bix } } } });
                    return;
                }
            // selectors amb command propi per a cada posició (panell ENG)
            if (cmd.StartsWith("POS:") && CommandMap.TryGetValue((id, cmd), out var pc) && _cmdIds.TryGetValue(pc, out var pcid))
            {
                // (regla d'or: no es dona per feta la posició; la publica l'eco del ToLiss)
                _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = pcid, is_active = true, duration = 0.0 } } } });
                return;
            }
            // selectors: "POS:n" → escriure n al dataref del selector
            if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var pos))
            {
                foreach (var (pid, dr, toSim) in PosMap)
                    if (pid == id && _drIds.TryGetValue(dr, out var pdid))
                    {
                        if (toSim != null && (pos < 0 || pos >= toSim.Length || toSim[pos] == NoPos)) continue;
                        double val = toSim == null ? pos : toSim[pos];
                        var drs = new List<object> { new { id = pdid, value = val } };
                        // (p.ex. el pom RUN del rellotge: l'animació s'ha d'escriure a part)
                        if (PosMirror.TryGetValue(id, out var mdr) && _drIds.TryGetValue(mdr, out var mid)) drs.Add(new { id = mid, value = val });
                        _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = drs } });
                    }
                return;
            }
            // botons que es mantenen (DATE del rellotge): l'ordre queda activa mentre el dit és a sobre
            if ((cmd == "DOWN" || cmd == "UP") && CommandMap.TryGetValue((id, "PUSH"), out var hc) && _cmdIds.TryGetValue(hc, out var hid))
            {
                _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = hid, is_active = cmd == "DOWN" } } } });
                return;
            }
            // tecles de les MCDU del pedestal
            if (cmd == "PUSH" && McduCmdMap.TryGetValue(id, out var mc))
            {
                if (_cmdIds.TryGetValue(mc, out var mcid))
                    _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = mcid, is_active = true, duration = 0.0 } } } });
                return;
            }
            object? req = null;
            if (CommandMap.TryGetValue((id, cmd), out var c) && _cmdIds.TryGetValue(c, out var cid))
                req = new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = true, duration = CmdHold.GetValueOrDefault(c) } } } };
            else if (WriteMap.TryGetValue((id, cmd), out var w) && _drIds.TryGetValue(w.dataref, out var did))
                req = new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = did, value = w.value } } } };
            if (req != null) _ = SendAsync(req);
        }

        readonly Dictionary<string, string> _acpDiag = new();
        /// <summary>Lectura dels rotatius de l'ACP: posició (estirat) i volum, publicats com a posicions ("id" i "id#VOL").</summary>
        bool HandleAcp(string name, JsonElement v)
        {
            // (PROVISIONAL, diagnosi) tecles de l'ACP del ToLiss: no són als objectes 3D; s'apunta al registre què canvia
            // quan es premen a la VC (ACP{n}Switch i ACP{n}Lights) per saber-ne els valors
            if (name == XpdrStrDr)
            {
                if (v.ValueKind != JsonValueKind.String) return true;
                string t;
                try { t = Encoding.ASCII.GetString(Convert.FromBase64String(v.GetString() ?? "")).Split('\0')[0].Trim(); }
                catch { return true; }
                lock (_values) { if (_lastDisp.TryGetValue("PED_ATC_CODE", out var old) && old == t) return true; _lastDisp["PED_ATC_CODE"] = t; }
                Post(() => DisplayChanged?.Invoke("PED_ATC_CODE", t));
                return true;
            }
            if (Array.IndexOf(XpdrDiag, name) >= 0 || (name.StartsWith("AirbusFBW/ACP") && (name.EndsWith("Switch") || name.EndsWith("Lights")) && !name.Contains("Rotary")))
            {
                string raw = v.ValueKind == JsonValueKind.Array ? string.Join(",", v.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number ? e.GetDouble().ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "?")) : v.ToString();
                if (!_acpDiag.TryGetValue(name, out var old) || old != raw)
                {
                    _acpDiag[name] = raw;
                    if (Diag.On) try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[TOLISS ACP {DateTime.Now:HH:mm:ss}] {name} = {raw}"); } catch { }
                }
                // llum de les tecles de transmissió: ACP{n}Lights[i] = 1 a la tecla triada (vist al registre: 0 VHF1, 1 VHF2,
                // 2 VHF3, 3 HF1, 4 HF2, 5 INT, 6 CAB; la PA encara no se sap)
                for (int u = 0; u < 3; u++)
                    if (name == $"AirbusFBW/ACP{u + 1}Lights" && v.ValueKind == JsonValueKind.Array)
                    {
                        // (18: la PA, s'encén amb PAPress i el ToLiss la dibuixa damunt del RESET; VOICE, RESET i PA són inoperatives al ToLiss i a l'app no es mostren, Pere 2026-12-04)
                        (int ix, string key)[] keys = { (0, "CALL_VHF1"), (1, "CALL_VHF2"), (2, "CALL_VHF3"), (3, "CALL_HF1"), (4, "CALL_HF2"), (5, "CALL_INT"), (6, "CALL_CAB") };
                        foreach (var (i, key) in keys)
                        {
                            if (i >= v.GetArrayLength() || v[i].ValueKind != JsonValueKind.Number) continue;
                            string lid = AcpP(u + 1) + key; bool on = v[i].GetDouble() > LitMin;   // (intensitat: com a l'RMP)
                            bool same;
                            lock (_values) { same = _lastLights.TryGetValue(lid, out var was) && was == on; if (!same) _lastLights[lid] = on; }
                            if (!same) Post(() => LightChanged?.Invoke(lid, on));
                        }
                    }
                if (name.StartsWith("AirbusFBW/ACP")) return true;   // (la resta, a més, es guarda com sempre)
            }
            void Pub(string pid, int val)
            {
                bool same;
                lock (_values) { same = _lastPos.TryGetValue(pid, out var was) && was == val; if (!same) _lastPos[pid] = val; }
                if (!same) Post(() => PositionChanged?.Invoke(pid, val));
            }
            for (int u = 0; u < 3; u++)
            {
                if (name == AcpPushDr(u))
                {
                    if (v.ValueKind != JsonValueKind.Array) return true;
                    foreach (var (app, _, ix) in AcpKnobs)
                        if (v.GetArrayLength() > ix && v[ix].ValueKind == JsonValueKind.Number)
                            Pub($"{AcpP(u + 1)}VOL_{app}", v[ix].GetDouble() > 0.5 ? 1 : 0);
                    return true;
                }
                foreach (var (app, tl, _) in AcpKnobs)
                    if (name == AcpVolDr(tl, u))
                    {
                        if (v.ValueKind == JsonValueKind.Array) { if (v.GetArrayLength() == 0) return true; v = v[0]; }
                        if (v.ValueKind == JsonValueKind.Number)
                            Pub($"{AcpP(u + 1)}VOL_{app}#VOL", (int)Math.Round(Math.Clamp(v.GetDouble() / AcpVolMax, 0, 1) * panelAIR1000.OhAcpVol.Steps));
                        return true;
                    }
            }
            return false;
        }

        /// <summary>Ordre d'un rotatiu de l'ACP cap al ToLiss ("ON" / "OFF", "VOL:n"). true si l'ha gestionada.</summary>
        bool SendAcp(string id, string cmd)
        {
            int u; string app;
            if (id.StartsWith("ACP_VOL_")) { u = 2; app = id[8..]; }   // (ACP3 de l'overhead)
            else
            {
                if (!id.StartsWith("PED_ACP") || id.Length < 13 || !id[8..].StartsWith("_VOL_")) return false;
                u = id[7] == '1' ? 0 : 1;
                app = id[13..];
            }
            foreach (var (a, tl, ix) in AcpKnobs)
                if (a == app)
                {
                    if ((cmd == "ON" || cmd == "OFF") && _drIds.TryGetValue(AcpPushDr(u), out var pid))
                    {
                        _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = pid, value = cmd == "ON" ? 1.0 : 0.0, index = ix } } } });
                    }
                    else if (cmd.StartsWith("VOL:") && int.TryParse(cmd.AsSpan(4), out int n) && _drIds.TryGetValue(AcpVolDr(tl, u), out var vid))
                    {
                        n = Math.Clamp(n, 0, panelAIR1000.OhAcpVol.Steps);
                        _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = vid, value = Math.Round(n * AcpVolMax / panelAIR1000.OhAcpVol.Steps) } } } });   // (dataref enter: amb decimals el ToLiss el rebutja)
                    }
                    return true;
                }
            return true;
        }

        const string BaroDr = "sim/cockpit2/gauges/actuators/barometer_setting_in_hg_pilot";
        const double HpaPerInHg = 33.8639;
        double? _pendingHpa; long _pendingTicks;

        /// <summary>
        /// En hPa, el command estàndard d'X-Plane puja 0,01 inHg (0,34 hPa) per pas; el pom de l'A320 puja 1 hPa.
        /// Per això en hPa s'escriu directament el valor següent en hPa sencers. (En inHg es fa servir el command.)
        /// Si es gira de pressa, es parteix de l'últim valor enviat (X-Plane envia els canvis a uns 10 Hz).
        /// </summary>
        bool TryBaroHpaStep(int dir)
        {
            double inHg;
            lock (_values)
            {
                if (!_values.TryGetValue("AirbusFBW/BaroUnitCapt", out var u) || u < 0.5) return false;
                if (!_values.TryGetValue(BaroDr, out inHg)) return false;
            }
            if (!_drIds.TryGetValue(BaroDr, out var did)) return false;
            long now = Environment.TickCount64;
            double baseHpa = _pendingHpa.HasValue && now - _pendingTicks < 1000 ? _pendingHpa.Value : Math.Round(inHg * HpaPerInHg);
            double target = Math.Clamp(baseHpa + dir, 745, 1100);
            _pendingHpa = target; _pendingTicks = now;
            _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = did, value = target / HpaPerInHg } } } });
            return true;
        }

        /// <summary>Com SendCommand, però espera (fins a <paramref name="ms"/>) que l'ordre hagi sortit (p.ex. en tancar l'app).</summary>
        public void SendCommandAndWait(string id, string cmd, int ms = 1000)
        {
            if (!A320Loaded || _ws == null) return;
            if (IsFf) { SendFf(id, cmd); return; }
            if (!CommandMap.TryGetValue((id, cmd), out var c) || !_cmdIds.TryGetValue(c, out var cid)) return;
            try { SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = true, duration = 0.0 } } } }).Wait(ms); }
            catch { }
        }

        int NextReq() => Interlocked.Increment(ref _reqId) & 0x7FFFFFFF;

        /// <summary>
        /// (Pere 2026-12-11) Subscriu tots els datarefs de _drNames. Si un id ja no existeix (la llista de l'API pot tenir
        /// datarefs que l'avió ha deixat de publicar, p.ex. el FF després de crear un vol nou), X-Plane rebutja TOTA la
        /// subscripció i l'app no rep res: es treu l'id dolent i es torna a provar. Retorna els noms que s'han tret.
        /// S'ha de cridar abans del bucle de lectura (llegeix ell mateix les respostes).
        /// </summary>
        async Task<List<string>> SubscribeValidAsync(ClientWebSocket ws, CancellationToken ct, HashSet<string>? skip = null)
        {
            var dropped = new List<string>();
            var ids = _drNames.Where(kv => skip == null || !skip.Contains(kv.Value)).Select(kv => kv.Key).ToList();   // (skip: es llegeixen per RREF)
            var buf = new byte[64 * 1024];
            for (int round = 0; round < 3000 && ids.Count > 0; round++)
            {
                int rq = NextReq();
                await SendAsync(new { req_id = rq, type = "dataref_subscribe_values", @params = new { datarefs = ids.Select(id => (object)new { id }).ToList() } });
                long? bad = null; bool done = false;
                using var to = CancellationTokenSource.CreateLinkedTokenSource(ct);
                to.CancelAfter(5000);
                var msg = new System.IO.MemoryStream();
                try
                {
                    while (!done)
                    {
                        var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), to.Token);
                        if (r.MessageType == WebSocketMessageType.Close) return dropped;
                        msg.Write(buf, 0, r.Count);
                        if (!r.EndOfMessage) continue;
                        using (var doc = JsonDocument.Parse(msg.ToArray()))
                        {
                            var root = doc.RootElement;
                            if (root.TryGetProperty("type", out var t) && t.GetString() == "result" && root.TryGetProperty("req_id", out var q) && q.GetInt32() == rq)
                            {
                                done = true;
                                if (!(root.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True)
                                    && root.TryGetProperty("error_message", out var em))
                                {
                                    var m = System.Text.RegularExpressions.Regex.Match(em.GetString() ?? "", @"id (\d+)");
                                    if (m.Success && long.TryParse(m.Groups[1].Value, out var b)) bad = b;
                                }
                            }
                        }
                        msg.SetLength(0);
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return dropped; }   // (sense resposta: es deixa com està)
                if (bad is not long bid || !ids.Remove(bid)) return dropped;
                if (_drNames.Remove(bid, out var bn)) { _drIds.Remove(bn); dropped.Add(bn); }
            }
            return dropped;
        }

        async Task SendAsync(object payload)
        {
            var ws = _ws;
            if (ws == null || ws.State != WebSocketState.Open) return;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
            await _sendLock.WaitAsync();
            try { await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None); }
            catch { }
            finally { _sendLock.Release(); }
        }

        /// <summary>ID d'un dataref o command pel nom (REST); null si no existeix.</summary>
        /// <summary>
        /// (Pere 2026-12-11) L'avió carregat és un A319 / A320 / A321 (sim/aircraft/view/acf_ICAO). Amb un vol nou amb un altre
        /// avió (p.ex. l'A330 de Laminar), alguns datarefs del FF (a320/Overhead/…) continuen existint i l'app es pensava que
        /// hi havia el FF. Si no es pot llegir, true (no es bloqueja res).
        /// </summary>
        async Task<bool> AcfIsA32xAsync(CancellationToken ct)
        {
            try
            {
                if (await LookupId("datarefs", "sim/aircraft/view/acf_ICAO", ct) is not long id) return true;
                using var resp = await _http.GetAsync($"{RestBase}datarefs/{id}/value", ct);
                if (!resp.IsSuccessStatusCode) return true;
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
                if (!doc.RootElement.TryGetProperty("data", out var d) || d.ValueKind != JsonValueKind.String) return true;
                string icao = Encoding.ASCII.GetString(Convert.FromBase64String(d.GetString() ?? "")).Split(' ')[0].Trim().ToUpperInvariant();
                return icao.Length == 0 || icao.StartsWith("A31") || icao.StartsWith("A32");
            }
            catch (OperationCanceledException) { throw; }
            catch { return true; }
        }

        async Task<long?> LookupId(string kind, string name, CancellationToken ct)
        {
            using var resp = await _http.GetAsync($"{RestBase}{kind}?filter%5Bname%5D={Uri.EscapeDataString(name)}&fields=id,name", ct);
            if (!resp.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
            if (doc.RootElement.TryGetProperty("data", out var arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (var e in arr.EnumerateArray())
                    if (e.TryGetProperty("id", out var idEl) && idEl.TryGetInt64(out var id)) return id;
            return null;
        }
    }

    /// <summary>
    /// Finestres d'X-Plane (pop-out) a Windows: troba una finestra d'X-Plane pel títol i la col·loca sense marc
    /// exactament en un rectangle de pantalla, just darrere d'una altra finestra (la de l'app).
    /// </summary>
    internal static class XPlaneWindows
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        struct RECT { public int L, T, R, B; }
        struct POINT { public int X, Y; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        static readonly HashSet<IntPtr> s_stripped = new();
        static readonly Dictionary<IntPtr, int> s_reframed = new();
        const int GWL_STYLE = -16;
        const long WS_POPUP = 0x80000000L, WS_FRAME = 0x00CF0000L;   // WS_OVERLAPPEDWINDOW: títol, vores, botons
        const uint SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040;
        // (asíncron: l'app no s'espera que el simulador respongui; si el simulador està penjat, l'app no es penja amb ell)
        const uint SWP_ASYNCWINDOWPOS = 0x4000;
        const uint GW_HWNDPREV = 3;
        const int GWL_EXSTYLE = -20;
        const long WS_EX_NOACTIVATE = 0x08000000L;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static readonly Dictionary<IntPtr, long> s_noReplyUntil = new();
        static readonly HashSet<IntPtr> s_placed = new();

        /// <summary>
        /// La finestra (d'un altre procés) respon? Si el simulador té el fil de les finestres penjat, qualsevol crida que
        /// l'hagi d'esperar (canviar l'estil, capturar-la) penjaria també l'app. Es pregunta amb un missatge buit i un
        /// límit de 100 ms; si no respon, durant 2 s ni es torna a provar.
        /// </summary>
        static bool Responds(IntPtr h)
        {
            long now = Environment.TickCount64;
            if (s_noReplyUntil.TryGetValue(h, out long until) && now < until) return false;
            const uint SMTO_ABORTIFHUNG = 0x0002;
            bool ok = !IsHungAppWindow(h) && SendMessageTimeout(h, 0 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 100, out _) != IntPtr.Zero;
            if (ok) s_noReplyUntil.Remove(h); else s_noReplyUntil[h] = now + 2000;
            return ok;
        }

        /// <summary>true si la finestra que té el focus és una de les pop-out que l'app ha col·locat als forats.</summary>
        public static bool ForegroundIsPlaced() { var f = GetForegroundWindow(); return f != IntPtr.Zero && s_placed.Contains(f) && !s_touch.Contains(f); }
        /// <summary>(G3000) Pop-out tàctils (TSC): es poden activar en tocar-les i l'app no els pren el focus.</summary>
        static readonly HashSet<IntPtr> s_touch = new();

        // Llista de processos: buscar-la (GetProcessesByName) és lent (desenes de ms) i abans es feia per a cada títol
        // cada segon, cosa que aturava l'app uns 300 ms; ara es reaprofita durant 3 s.
        static readonly Dictionary<string, (HashSet<int> pids, long at)> s_pidCache = new();
        static HashSet<int> Pids(string[] processNames)
        {
            string key = string.Join("|", processNames);
            long now = Environment.TickCount64;
            if (s_pidCache.TryGetValue(key, out var c) && now - c.at < 3000) return c.pids;
            var pids = new HashSet<int>();
            foreach (var n in processNames)
                foreach (var p in System.Diagnostics.Process.GetProcessesByName(n)) { pids.Add(p.Id); p.Dispose(); }
            s_pidCache[key] = (pids, now);
            return pids;
        }

        /// <summary>Per a cada títol, la primera finestra visible d'aquests processos que el té (una sola passada).</summary>
        public static Dictionary<string, IntPtr> FindEach(IEnumerable<string> titles, params string[] processNames)
        {
            var res = new Dictionary<string, IntPtr>();
            foreach (var t in titles) res[t] = IntPtr.Zero;
            var pids = Pids(processNames);
            if (pids.Count == 0) return res;
            EnumWindows((h, l) =>
            {
                GetWindowThreadProcessId(h, out int pid);
                if (!pids.Contains(pid) || !IsWindowVisible(h)) return true;
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, 256);
                if (res.TryGetValue(sb.ToString(), out var cur) && cur == IntPtr.Zero) res[sb.ToString()] = h;
                return true;
            }, IntPtr.Zero);
            return res;
        }

        /// <summary>Totes les finestres visibles d'aquests processos amb el seu títol, de la de dalt a la de sota (una sola passada).</summary>
        public static List<(IntPtr h, string title)> ListAll(params string[] processNames)
        {
            var list = new List<(IntPtr, string)>();
            var pids = Pids(processNames);
            if (pids.Count == 0) return list;
            EnumWindows((h, l) =>
            {
                GetWindowThreadProcessId(h, out int pid);
                if (!pids.Contains(pid) || !IsWindowVisible(h)) return true;
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, 256);
                list.Add((h, sb.ToString()));
                return true;
            }, IntPtr.Zero);
            return list;
        }

        /// <summary>Finestra visible d'X-Plane amb aquest títol (o IntPtr.Zero).</summary>
        public static IntPtr Find(string title) => Find(title, "X-Plane");

        /// <summary>Finestra visible d'algun d'aquests processos (p.ex. "FlightSimulator") amb aquest títol (o IntPtr.Zero).</summary>
        public static IntPtr Find(string title, params string[] processNames)
        {
            var pids = Pids(processNames);
            if (pids.Count == 0) return IntPtr.Zero;
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                GetWindowThreadProcessId(h, out int pid);
                if (!pids.Contains(pid) || !IsWindowVisible(h)) return true;
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, 256);
                if (sb.ToString() == title) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>Totes les finestres visibles d'aquests processos amb aquest títol, de la de dalt a la de sota.</summary>
        public static List<IntPtr> FindAll(string title, params string[] processNames)
        {
            var pids = Pids(processNames);
            var list = new List<IntPtr>();
            if (pids.Count == 0) return list;
            EnumWindows((h, l) =>
            {
                GetWindowThreadProcessId(h, out int pid);
                if (!pids.Contains(pid) || !IsWindowVisible(h)) return true;
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, 256);
                if (sb.ToString() == title) list.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
        /// <summary>Imatge del contingut d'una finestra (també de les pop-out de l'MSFS); null si no es pot.</summary>
        public static System.Drawing.Bitmap? Capture(IntPtr h)
        {
            if (!GetWindowRect(h, out var r)) return null;
            if (!Responds(h)) return null;   // (PrintWindow s'esperaria fins que el simulador respongués)
            int w = r.R - r.L, hh = r.B - r.T;
            if (w < 50 || hh < 50) return null;
            var b = new System.Drawing.Bitmap(w, hh, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(b))
            {
                var dc = g.GetHdc();
                try { PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); }
            }
            return b;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        /// <summary>Demana a la finestra que es tanqui (WM_CLOSE), com si es premés la seva creu.</summary>
        public static void Close(IntPtr h) => PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero);

        /// <summary>(DEMO minimitzada) Aparta la finestra fora de la pantalla, sense canviar-ne la mida (Place la torna al seu lloc).</summary>
        public static void Park(IntPtr h)
        {
            if (!Responds(h)) return;
            SetWindowPos(h, IntPtr.Zero, -32000, -32000, 0, 0, 0x0001 | 0x0004 | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);   // NOSIZE | NOZORDER
        }

        /// <summary>
        /// (Pere 2026-12-31, FF) Allibera una pop-out col·locada: li torna el marc que l'app li havia tret per encaixar-la al
        /// forat i la porta a una posició visible (<paramref name="home"/>). Així el client la veu i X-Plane en recorda una
        /// posició bona (no la del forat, sobre la 4K darrere l'app, que la deixava amagada). No la tanca: el FF no té cap
        /// ordre per tornar-la a obrir.
        /// </summary>
        public static void Restore(IntPtr h, System.Drawing.Rectangle home)
        {
            if (h == IntPtr.Zero || !Responds(h)) return;
            long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64();
            if ((style & WS_FRAME) != WS_FRAME) SetWindowLongPtr(h, GWL_STYLE, new IntPtr(style | WS_FRAME));
            s_placed.Remove(h); s_stripped.Remove(h); s_reframed.Remove(h); s_touch.Remove(h);   // (ja no està col·locada)
            SetWindowPos(h, IntPtr.Zero, home.X, home.Y, home.Width, home.Height,
                         0x0004 | 0x0020 | SWP_NOACTIVATE);   // NOZORDER | FRAMECHANGED | NOACTIVATE
        }

        /// <summary>
        /// Treu el marc a la finestra i la posa exactament a <paramref name="screen"/>, just darrere de <paramref name="behind"/>.
        /// Només toca la finestra si no hi és ja (es pot cridar sovint).
        /// </summary>
        /// <summary>
        /// (A320neo v2) Si la finestra ha quedat per sobre de <paramref name="behind"/> (p.ex. l'usuari ha clicat el simulador i
        /// aquest ha pujat les seves pop-out), la torna a posar just darrere, sense moure-la ni canviar-ne la mida.
        /// </summary>
        /// <param name="under">finestres que han de quedar per sota d'aquesta (p.ex. les altres pop-out, sota la MCDU)</param>
        public static void KeepBehind(IntPtr h, IntPtr behind, ICollection<IntPtr>? under = null)
        {
            if (h == IntPtr.Zero || behind == IntPtr.Zero || !Responds(h)) return;
            // es puja per l'ordre de Windows des de la finestra: si es troba l'app (sense passar per cap de les que han de
            // quedar per sota), la finestra ja és on toca
            int n = 0;
            for (var w = GetWindow(h, GW_HWNDPREV); w != IntPtr.Zero && n < 4000; w = GetWindow(w, GW_HWNDPREV), n++)
            {
                if (w == behind) return;
                if (under != null && under.Contains(w)) break;
            }
            SetWindowPos(h, behind, 0, 0, 0, 0, 0x0001 | 0x0002 | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);   // NOSIZE | NOMOVE
        }

        /// <summary>
        /// (Pere 2026-12-14) Pop-out col·locades que han quedat per sobre de l'app (en donar el focus al simulador, aquest puja
        /// totes les seves finestres i tapaven l'overhead i el pedestal): tornen just darrere, en el mateix ordre i sense moure
        /// la finestra del simulador. Només mira l'ordre de les finestres: es pot cridar sovint.
        /// </summary>
        public static void KeepPlacedBehind(IntPtr app)
        {
            if (app == IntPtr.Zero || s_placed.Count == 0) return;
            List<IntPtr>? up = null;
            int n = 0;
            for (var w = GetWindow(app, GW_HWNDPREV); w != IntPtr.Zero && n < 4000; w = GetWindow(w, GW_HWNDPREV), n++)
                if (s_placed.Contains(w) && IsWindowVisible(w)) (up ??= new()).Add(w);   // de la més baixa a la més alta
            if (up == null || !Responds(up[0])) return;
            foreach (var h in up)
                SetWindowPos(h, app, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0200 | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);   // NOSIZE | NOMOVE | NOOWNERZORDER
        }

        /// <summary>La finestra ja és exactament a <paramref name="screen"/> (coordenades de pantalla).</summary>
        public static bool IsAt(IntPtr h, System.Drawing.Rectangle screen) =>
            (GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_FRAME) == 0 &&   // (amb marc no: Place l'ha de tornar a treure)
            GetWindowRect(h, out var r) && r.L == screen.Left && r.T == screen.Top && r.R == screen.Right && r.B == screen.Bottom;

        /// <param name="touch">(G3000) pantalla tàctil (TSC): es deixa que agafi el focus en tocar-la, com sense l'app</param>
        public static void Place(IntPtr h, System.Drawing.Rectangle screen, IntPtr behind, bool touch = false)
        {
            if (!Responds(h)) return;   // simulador penjat: no es toca (l'app no s'hi ha de quedar esperant)
            s_placed.Add(h);
            // la pop-out no ha d'agafar mai el focus (un toc a un forat de l'app cau a la finestra de sota); les tàctils, sí
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            if (touch)
            {
                s_touch.Add(h);
                if ((ex & WS_EX_NOACTIVATE) != 0) SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(ex & ~WS_EX_NOACTIVATE));
            }
            else if ((ex & WS_EX_NOACTIVATE) == 0) SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE));
            long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64();
            bool framed = (style & WS_FRAME) != 0;
            // Hi ha finestres a les quals algú (el simulador o una altra eina) torna a posar el marc just després de
            // treure-l'hi: treure'l cada segon fa pampallugues amb el títol. Si passa dues vegades, es deixa el marc
            // i es col·loca la finestra de manera que la seva zona interior quedi al forat (el marc queda amagat
            // darrere del panell de l'app).
            if (framed && s_stripped.Contains(h)) s_reframed[h] = s_reframed.GetValueOrDefault(h) + 1;
            if (framed && s_reframed.GetValueOrDefault(h) >= 2)
            {
                if (!GetWindowRect(h, out var wr) || !GetClientRect(h, out var cr)) return;
                var org = new POINT();
                ClientToScreen(h, ref org);
                int dl = org.X - wr.L, dt = org.Y - wr.T, dr = wr.R - (org.X + cr.R), db = wr.B - (org.Y + cr.B);
                var want = System.Drawing.Rectangle.FromLTRB(screen.Left - dl, screen.Top - dt, screen.Right + dr, screen.Bottom + db);
                bool ok = wr.L == want.Left && wr.T == want.Top && wr.R == want.Right && wr.B == want.Bottom;
                if (!ok || GetWindow(h, GW_HWNDPREV) != behind)
                    SetWindowPos(h, behind, want.X, want.Y, want.Width, want.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_ASYNCWINDOWPOS);
                return;
            }
            if (framed) { SetWindowLongPtr(h, GWL_STYLE, new IntPtr((style & ~WS_FRAME) | WS_POPUP)); s_stripped.Add(h); }
            GetWindowRect(h, out var r);
            bool placed = r.L == screen.Left && r.T == screen.Top && r.R == screen.Right && r.B == screen.Bottom;
            bool zOk = GetWindow(h, GW_HWNDPREV) == behind;   // la finestra de just a sobre és la de l'app
            if (framed || !placed || !zOk)
                SetWindowPos(h, behind, screen.X, screen.Y, screen.Width, screen.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_ASYNCWINDOWPOS | (framed ? SWP_FRAMECHANGED : 0));
        }
    }
}