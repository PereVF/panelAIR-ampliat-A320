using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.FlightSimulator.SimConnect;

namespace SimConnect3
{
    /// <summary>
    /// (2026-12-08) A320neo v2 de l'MSFS (iniBuilds; el mateix a l'MSFS 2024): overhead, panell principal i pedestal, en els
    /// dos sentits. Noms presos del model de l'avió (components de la cabina 3D: LEFT_SINGLE_CODE, SEQ1/SEQ2_EMISSIVE_CODE,
    /// DOWN_STATE_CODE, SWITCH_POSITION_VAR) i dels presets de HubHop del v2.
    ///  - Llegenda encesa = (condició || ANN LT a TEST) &amp;&amp; (L:INI_BATTERY_ON || L:INI_ELEC_AC_ESS_BUS_IS_POWERED), com la
    ///    plantilla INI_GT_Push_Button_Airliner del v2.
    ///  - Ordres: codi RPN pel canal genèric (una sola bústia per fotograma: cua d'un cada 35 ms).
    ///  - L'overhead és el del FBW (OvhdSim 4) amb els retocs del v2. El motor (taula FbOv i expressions) és el de
    ///    Form1.A320FbwOvhd.cs, amb lectures i índexs propis (no toca el FBW).
    /// </summary>
    public partial class frmMain
    {
        /// <summary>A320neo v2 per defecte de l'MSFS (títol "A320neo …"; el FBW porta "A320 Neo" / A32NX i el Fenix el seu nom).</summary>
        bool IsA320Ini() => !IsA320FBW() && !IsA320Fenix() &&
                            _currentAircraftTitle.IndexOf("A320neo", StringComparison.OrdinalIgnoreCase) >= 0;

        // ── taula: helpers ──
        const string IniPw = "L:INI_BATTERY_ON|L:INI_ELEC_AC_ESS_BUS_IS_POWERED";
        const string IniAnn = "L:INI_ANNLT_SWITCH";
        /// <summary>Corrent de cada llegenda, com la plantilla del v2: *_AC_NEW → AC ESS SHED; INI_ANN_LIGHT_AC → AC ESS;
        /// la resta (*_DC_NEW, tapes, Push_Held) → bateria o AC ESS.</summary>
        const string IniPwShed = "L:INI_ELEC_AC_ESS_SHED_BUS_IS_POWERED", IniPwEss = "L:INI_ELEC_AC_ESS_BUS_IS_POWERED";
        static class IniPwr
        {
            internal static readonly HashSet<string> Ess = new()
            {
                "A320_ENG1_FIRE_LIT", "A320_ENG2_FIRE_LIT", "INI_COCKPITDOOR", "INI_CPT_COM_SEL", "INI_CPT_PRIORITY_LOWER_LIGHT", "INI_CPT_PRIORITY_UPPER_LIGHT",
                "INI_EMER_EXIT_SWITCH", "INI_FO_COM_SEL", "INI_FO_PRIORITY_LOWER_LIGHT", "INI_FO_PRIORITY_UPPER_LIGHT",
                "INI_GEAR1_UNLK_LIGHT", "INI_GEAR2_UNLK_LIGHT", "INI_GEAR3_UNLK_LIGHT", "INI_IRS_ON_BATTERY", "INI_PA_CAPTAIN", "INI_PA_STBY",
            };
            internal static readonly HashSet<string> Shed = new()
            {
                "A320_AP1_LIT", "A320_AP2_LIT", "A320_ATHR_LIT", "A320_CABIN_EXTRACT_FAULT", "A320_ELAC2_FAILURE", "A320_ELAC2_STATUS", 
                "A320_EXPEDITE_LIGHT", "A320_FAC2_FAILURE", "A320_FAC2_STATUS", "A320_SEC2_FAILURE", "A320_SEC2_STATUS", "A320_SEC3_FAILURE", 
                "A320_SEC3_STATUS", "A320_WXR_SEL_HZD", "A320_WXR_SEL_TURB", "INI_ADR1_BUTTON", "INI_ADR1_FAULT", "INI_ADR2_BUTTON", 
                "INI_ADR2_FAULT", "INI_ADR3_BUTTON", "INI_ADR3_FAULT", "INI_APU_DISCH", "INI_APU_SQUIB", "INI_ATC_MSG", 
                "INI_ATHR_LIGHT", "INI_AUTOBRAKE_HI_DECEL", "INI_AUTOBRAKE_LEVEL", "INI_AUTOBRAKE_LOW_DECEL", "INI_AUTOBRAKE_MED_DECEL", "INI_AUTOLAND_LIGHT", 
                "INI_BRAKES_HOT", "INI_BRAKE_FAN_ON", "INI_BULK_HOT_AIR_FAULT", "INI_BULK_HOT_AIR_STATE", "INI_BULK_ISOL_VALVE", "INI_BULK_ISOL_VALVES_FAILURE", 
                "INI_CABIN_EXTRACT_VALVE_BUTTON", "INI_CABIN_FANS_BUTTON", "INI_CARGO_HEAT_AFT_ISOL", "INI_CARGO_HEAT_FWD_ISOL", "INI_CARGO_HEAT_HOT_AIR", "INI_CENTER_TANK_FUEL_XFR", 
                "INI_CENTER_TANK_LEFT", "INI_CENTER_TANK_LEFT_PUMP_ON", "INI_CENTER_TANK_RIGHT", "INI_CENTER_TANK_RIGHT_PUMP_ON", "INI_CKPT_DOOR_VIDEO", "INI_COMMERCIAL_FAULT", 
                "INI_COMMERCIAL_ON", "INI_COMM_ADF_CPT", "INI_COMM_AM_CPT", "INI_COMM_AM_FO", "INI_COMM_BFO_FO", "INI_COMM_HF1_CPT", 
                "INI_COMM_HF1_FO", "INI_COMM_HF2_CPT", "INI_COMM_HF2_FO", "INI_COMM_LS_CPT", "INI_COMM_LS_FO", "INI_COMM_VOR_CPT", 
                "INI_COMM_VOR_FO", "INI_CREW_SUPPLY", "INI_ECAM_CLR_LIGHT", "INI_EMERGENCY_GEN", "INI_ENG1_ANTI_ICE", "INI_ENG1_BLEED_FAULT", 
                "INI_ENG1_FIRE_TEST", "INI_ENG1_ICE_FAULT", "INI_ENG2_ANTI_ICE", "INI_ENG2_BLEED_FAULT", "INI_ENG2_FIRE_TEST", "INI_ENG2_ICE_FAULT", 
                "INI_ENGINE1_BLEED", "INI_ENGINE2_BLEED", "INI_FACTXFR_FWD", "INI_FACTXFR_SEL_BTN", "INI_FD1_ON", "INI_FD2_ON", 
                "INI_GALLEY_CAB", "INI_GALLEY_FAULT", "INI_GND_COOL_STATE", "INI_GND_CTL", "INI_GND_HF_DATA_LINK_STATE", "INI_GPWS_FLAP_MODE", 
                "INI_GPWS_FLAP_STATE", "INI_GPWS_GS_STATE", "INI_GPWS_SYS_FAULT", "INI_GPWS_SYS_STATE", "INI_GPWS_TERR_FAULT", "INI_GPWS_TERR_STATE", 
                "INI_HOT_AIR_FAULT", "INI_HOT_AIR_SUPPLY1_ON", "INI_HYD1_FAULT", "INI_HYD1_STATE", "INI_HYD2_FAULT", "INI_HYD2_STATE", 
                "INI_HYD_ELEC2_FAULT", "INI_HYD_ELEC2_STATE", "INI_HYD_PTU1_FAULT", "INI_HYD_PTU1_STATE", "INI_IFEC_STATE", "INI_INNER_TANK_LEFT", 
                "INI_INNER_TANK_LEFT_PUMP_ON", "INI_INNER_TANK_RIGHT", "INI_INNER_TANK_RIGHT_PUMP_ON", "INI_IR1_FAULT", "INI_IR1_STATE", "INI_IR2_FAULT", 
                "INI_IR2_STATE", "INI_IR3_FAULT", "INI_IR3_STATE", "INI_LAND_RECOVERY", "INI_LS_CAPTAIN", "INI_LS_FO", 
                "INI_MASTER_CAUTION_FO_BOTTOM", "INI_MASTER_CAUTION_FO_TOP", "INI_MASTER_WARNING_CAPT_BOTTOM", "INI_MASTER_WARNING_CAPT_TOP", "INI_MASTER_WARNING_FO_BOTTOM", "INI_MASTER_WARNING_FO_TOP", 
                "INI_MCU_LAND_LIGHT", "INI_MCU_LOC_LIGHT", "INI_OUTER_TANK_LEFT", "INI_OUTER_TANK_LEFT_PUMP_ON", "INI_OUTER_TANK_RIGHT", "INI_OUTER_TANK_RIGHT_PUMP_ON", 
                "INI_PAX_SYS_STATE", "INI_PROBE_HEAT", "INI_SELECTED_RADIO_CPT", "INI_SHOW_AIRPORTS", "INI_SHOW_AIRPORTS2", "INI_SHOW_CONSTRAINTS", 
                "INI_SHOW_CONSTRAINTS2", "INI_SHOW_FIXES", "INI_SHOW_FIXES2", "INI_SHOW_NDBS", "INI_SHOW_NDBS2", "INI_SHOW_VORS", 
                "INI_SHOW_VORS2", "INI_TERR_ON_CAPT", "INI_TERR_ON_FO", "INI_TURB_DAMPER_FAULT", "INI_TURB_DAMPER_STATE", "INI_WING_ANTI_ICE", 
                "INI_WING_ANTI_ICE_FAULT", "INI_WX_SYS_SWITCH", "INI_XFEED_TRANSFER_ON", "INI_XFEED_TRANSFER_OPEN", "INI_ap1_on", "INI_ap2_on", 

            };
        }
        static readonly Dictionary<string, string> _iniLightPw = new();
        static string IniLightPw(string id, string e) => _iniLightPw.TryGetValue(id, out var p) ? p : _iniLightPw[id] = id is "PED_ECP_STS" or "PED_ECP_CLR" ? IniPwShed : IniPwFor(e);
        static string IniPwFor(params string?[] es)
        {
            var vars = es.Where(e => e != null).SelectMany(e => System.Text.RegularExpressions.Regex.Matches(e!, @"L:([A-Za-z0-9_]+)").Select(m => m.Groups[1].Value)).ToList();
            return vars.Any(IniPwr.Ess.Contains) ? IniPwEss : vars.Any(IniPwr.Shed.Contains) ? IniPwShed : IniPw;
        }
        static string I1(string lv) => $"1 (>L:{lv})";
        /// <summary>Polsador que queda enfonsat mentre l'expressió és certa; sense ordre, commuta la L-var de l'estat.</summary>
        static FbOv IniPb(string id, string inE, string? u, string? l, string? push = null) =>
            new(id, FbK.Lat, inE, u, l, IniPwFor(u, l), null, push ?? Tog(inE.TrimStart('!')[2..]), null, null, null, false);
        /// <summary>FAULT a dalt; OFF a baix quan la variable és 0.</summary>
        static FbOv IniOff(string id, string lv, string? fault = null) => IniPb(id, "L:" + lv, fault == null ? null : "L:" + fault, "!L:" + lv);
        /// <summary>FAULT a dalt; ON / ALTN / OVRD / MAN… a baix quan la variable és 1.</summary>
        static FbOv IniOn(string id, string lv, string? fault = null) => IniPb(id, "L:" + lv, fault == null ? null : "L:" + fault, "L:" + lv);
        static FbOv IniMom(string id, string? down, string? u = null, string? l = null) =>
            new(id, FbK.Mom, null, u, l, IniPwFor(u, l), null, down, null, null, null, false);
        /// <summary>Momentani mantingut (INI_Push_Held): 1 mentre és premut.</summary>
        static FbOv IniHeld(string id, params string[] lv) =>
            new(id, FbK.Mom, null, null, null, null, null, string.Join(" ", lv.Select(v => $"1 (>L:{v})")), string.Join(" ", lv.Select(v => $"0 (>L:{v})")), null, null, false);
        static FbOv IniLight(string id, string? u, string? l = null) => new(id, FbK.Light, null, u, l, IniPwFor(u, l), null, null, null, null, null, false);
        static FbOv IniPos(string id, string lv, double[] map, Func<int, double, string>? set = null, bool hold = false) => FbPos(id, "L:" + lv, map, set, hold);
        static FbOv IniFire(string id, string lv, string lit) => new(id, FbK.Fire, "L:" + lv, lit, null, IniPwFor(lit), null, Tog(lv), null, null, null, false);
        /// <summary>Bomba de combustible (FUEL_ENGx / FUEL_CTR_x del v2): FAULT = commutada i sense pressió; OFF = !var.</summary>
        static FbOv IniFuel(string id, string lv) => IniPb(id, "L:" + lv, $"L:{lv}&!L:{lv}_PUMP_ON", "!L:" + lv);
        /// <summary>Temperatures (INI_AIRCOND_LVL_n, 7 posicions 0 … 6) → pom de 9 posicions de l'app.</summary>
        static double[] IniTemp => Enumerable.Range(0, 9).Select(i => i * 0.75).ToArray();
        // (Pere 2026-12-09: en sentit antihorari quedava encallat, p.ex. 4,5 arrodonia a 5 = el valor que ja tenia) el v2 va de 0 a 6
        // i l'app té 9 posicions: si el pas cau entre dos valors, cap avall quan el v2 és més amunt i cap amunt si no
        static Func<int, double, string> IniTempSet(string lv) => (p, _) =>
        {
            double t = p * 6 / 8.0; var ic = System.Globalization.CultureInfo.InvariantCulture;
            return $"(L:{lv}) {t.ToString("0.###", ic)} > if{{ {Math.Floor(t):0} (>L:{lv}) }} els{{ {Math.Ceiling(t):0} (>L:{lv}) }}";
        };

        static readonly FbOv[] IniOvhd =
        {
            // ── ELEC ──
            IniOff("ELEC_BAT1", "INI_OVHD_ELEC_BAT_1_PB_IS_AUTO_SWITCH", "INI_OVHD_ELEC_BAT_1_PB_HAS_FAULT"),
            IniOff("ELEC_BAT2", "INI_OVHD_ELEC_BAT_2_PB_IS_AUTO_SWITCH", "INI_OVHD_ELEC_BAT_2_PB_HAS_FAULT"),
            IniOff("ELEC_COMMERCIAL", "INI_COMMERCIAL_ON"),   // (2026-12-14: a la cabina, la meitat de dalt són dos punts que no s'encenen)
            IniOff("ELEC_GALLEY", "INI_GALLEY_CAB", "INI_GALLEY_FAULT"),
            IniOff("ELEC_GEN1", "INI_ENG1_GEN_ON", "INI_ENG1_GEN_FAULT"), IniOff("ELEC_GEN2", "INI_ENG2_GEN_ON", "INI_ENG2_GEN_FAULT"),
            IniOff("ELEC_APU_GEN", "INI_APU_GEN_ON", "INI_APU_GEN_FAULT"),
            IniOn("ELEC_AC_ESS_FEED", "INI_AC_ESS_FEED", "INI_AC_ESS_FEED_FAULT"),
            IniOff("ELEC_BUS_TIE", "INI_BUS_TIE"),
            IniMom("ELEC_EXT_PWR",   // (Pere 2026-12-09: al VC és momentani; abans amb enclavament)
                  "(L:INI_GPU_AVAIL, Bool) (A:EXTERNAL POWER ON:1, Bool) ! and if{ 1 (>K:TOGGLE_EXTERNAL_POWER) } els{ (A:EXTERNAL POWER ON:1, Bool) if{ 1 (>K:TOGGLE_EXTERNAL_POWER) } }",
                  "L:INI_GPU_AVAIL&!A:EXTERNAL POWER ON:1,Bool", "L:INI_GPU_AVAIL&A:EXTERNAL POWER ON:1,Bool"),
            IniMom("ELEC_IDG1", Tog("INI_IDG1"), "L:INI_IDG1_FAULT"), IniMom("ELEC_IDG2", Tog("INI_IDG2"), "L:INI_IDG2_FAULT"),
            // ── EMER ELEC PWR (GEN 1 LINE: al v2 només llums de prova) ──
            IniLight("EMER_GEN1_LINE", "@0", "@0"),
            IniLight("EMER_RAT_EMER_GEN", "L:INI_EMERGENCY_GEN"),
            IniHeld("EMER_GEN_TEST", "INI_EMER_GEN_TEST"),
            IniMom("EMER_MAN_ON", Tog("INI_EMER_ELEC_MAN_ON")),
            // ── ADIRS (mode 0 OFF, 1 NAV, 2 ATT) ──
            IniOff("ADIRS_IR1", "INI_IR1_STATE", "INI_IR1_FAULT"), IniOff("ADIRS_IR2", "INI_IR2_STATE", "INI_IR2_FAULT"), IniOff("ADIRS_IR3", "INI_IR3_STATE", "INI_IR3_FAULT"),
            IniOff("ADIRS_ADR1", "INI_ADR1_BUTTON", "INI_ADR1_FAULT"), IniOff("ADIRS_ADR2", "INI_ADR2_BUTTON", "INI_ADR2_FAULT"), IniOff("ADIRS_ADR3", "INI_ADR3_BUTTON", "INI_ADR3_FAULT"),
            IniPos("ADIRS_IR1_MODE", "INI_IRS1_STATE", FbS3), IniPos("ADIRS_IR2_MODE", "INI_IRS2_STATE", FbS3), IniPos("ADIRS_IR3_MODE", "INI_IRS3_STATE", FbS3),
            IniLight("ADIRS_ON_BAT", "L:INI_IRS_ON_BATTERY"),
            // ── FLT CTL ──
            IniOff("FLTCTL_ELAC1", "A320_ELAC1_STATUS", "A320_ELAC1_FAILURE"), IniOff("FLTCTL_ELAC2", "A320_ELAC2_STATUS", "A320_ELAC2_FAILURE"),
            IniOff("FLTCTL_SEC1", "A320_SEC1_STATUS", "A320_SEC1_FAILURE"), IniOff("FLTCTL_SEC2", "A320_SEC2_STATUS", "A320_SEC2_FAILURE"),
            IniOff("FLTCTL_SEC3", "A320_SEC3_STATUS", "A320_SEC3_FAILURE"),
            IniOff("FLTCTL_FAC1", "A320_FAC1_STATUS", "A320_FAC1_FAILURE"), IniOff("FLTCTL_FAC2", "A320_FAC2_STATUS", "A320_FAC2_FAILURE"),
            // ── EVAC ──
            IniPb("EVAC_COMMAND", "L:INI_EVAC_STATE", "L:INI_EVAC_LIGHT", "L:INI_EVAC_STATE", I1("INI_EVAC_COMMAND_BUTTON")),
            IniHeld("EVAC_HORN_SHUTOFF", "INI_EVAC_HORN_OFF_BUTTON"),
            IniPos("EVAC_CAPT_PURS", "INI_EVAC_SELECTOR_SWITCH", FbS2),   // 0 CAPT & PURS (a dalt), 1 CAPT (vist al simulador)
            // ── GPWS ──
            IniOff("GPWS_TERR", "INI_GPWS_TERR_STATE", "INI_GPWS_TERR_FAULT"), IniOff("GPWS_SYS", "INI_GPWS_SYS_STATE", "INI_GPWS_SYS_FAULT"),
            IniOff("GPWS_GS_MODE", "INI_GPWS_GS_STATE"), IniOff("GPWS_FLAP_MODE", "INI_GPWS_FLAP_MODE"),
            IniOn("GPWS_LDG_FLAP3", "INI_GPWS_FLAP_STATE"),
            // ── RCDR ──
            IniMom("RCDR_GND_CTL", Tog("INI_GND_CTL"), null, "L:INI_GND_CTL"),
            IniHeld("RCDR_CVR_ERASE", "RCDR_CVR_ERASE"), IniHeld("RCDR_CVR_TEST", "RCDR_CVR_TEST"),
            // ── OXYGEN ──
            IniLight("OXY_PASSENGER", "@0"),   // (2026-12-14: els punts de baix no s'encenen ni amb la prova de llums)
            IniOff("OXY_CREW_SUPPLY", "INI_CREW_SUPPLY"),
            IniMom("OXY_MASK_MAN_ON", Tog("INI_OXYGEN_MASK_MAN")),
            // ── CALLS (al v2: MECH, FWD, AFT i EMER sense ordre; sense ALL) ──
            IniHeld("CALLS_MECH", "INI_MECH_CALL_BUTTON"), IniHeld("CALLS_FWD", "INI_CALL_FWD_BUTTON"), IniHeld("CALLS_AFT", "INI_CALL_AFT_BUTTON"),
            IniMom("CALLS_ALL", null), IniMom("CALLS_EMER", null, "@0", "@0"),
            // ── FIRE (agents: com la cabina 3D, llegendes amb el TEST) ──
            IniHeld("ENG1_FIRE_TEST", "INI_ENG1_FIRE_TEST"), IniHeld("ENG2_FIRE_TEST", "INI_ENG2_FIRE_TEST"), IniHeld("APU_FIRE_TEST", "INI_APU_FIRE_TEST"),
            IniFire("ENG1_FIRE", "INI_FIRE_HANDLE_ENG1", "L:INI_ENG1_FIRE_TEST|L:A320_ENG1_FIRE_LIT"),
            IniFire("ENG2_FIRE", "INI_FIRE_HANDLE_ENG2", "L:INI_ENG2_FIRE_TEST|L:A320_ENG2_FIRE_LIT"),
            IniFire("APU_FIRE", "INI_FIRE_HANDLE_APU", "L:INI_APU_FIRE_TEST|A:APU ON FIRE DETECTED,Bool"),
            IniMom("ENG1_AGENT1", I1("INI_ENG1_AGENT1_DISCH"), "L:INI_ENG1_FIRE_TEST", "L:INI_ENG1_FIRE_TEST"),
            IniMom("ENG1_AGENT2", I1("INI_ENG1_AGENT2_DISCH"), "L:INI_ENG1_FIRE_TEST", "L:INI_ENG1_FIRE_TEST"),
            IniMom("ENG2_AGENT1", I1("INI_ENG2_AGENT2_DISCH"), "L:INI_ENG2_FIRE_TEST", "L:INI_ENG2_FIRE_TEST"),   // (la cabina 3D del v2 escriu AGENT2 també a l'1)
            IniMom("ENG2_AGENT2", I1("INI_ENG2_AGENT2_DISCH"), "L:INI_ENG2_FIRE_TEST", "L:INI_ENG2_FIRE_TEST"),
            IniMom("APU_AGENT", I1("INI_APU_DISCH"), "L:INI_APU_SQUIB", "L:INI_APU_DISCH"),
            // ── HYD ──
            IniOff("HYD_ENG1_PUMP", "INI_HYD1_STATE", "INI_HYD1_FAULT"), IniOff("HYD_ENG2_PUMP", "INI_HYD2_STATE", "INI_HYD2_FAULT"),
            IniOff("HYD_PTU", "INI_HYD_PTU1_STATE", "INI_HYD_PTU1_FAULT"),
            IniOff("HYD_BLUE_ELEC_PUMP", "INI_HYD_ELEC1_STATE", "INI_HYD_ELEC1_FAULT"),
            IniOn("HYD_YELLOW_ELEC_PUMP", "INI_HYD_ELEC2_STATE", "INI_HYD_ELEC2_FAULT"),
            IniMom("HYD_RAT_MAN_ON", I1("INI_HYD_RAT1_STATE")),
            // ── FUEL (com la cabina 3D: L1 = OUTER LEFT, L2 = INNER LEFT, R1 = INNER RIGHT, R2 = OUTER RIGHT) ──
            IniFuel("FUEL_L_TK_PUMP1", "INI_OUTER_TANK_LEFT"), IniFuel("FUEL_L_TK_PUMP2", "INI_INNER_TANK_LEFT"),
            IniFuel("FUEL_R_TK_PUMP1", "INI_INNER_TANK_RIGHT"), IniFuel("FUEL_R_TK_PUMP2", "INI_OUTER_TANK_RIGHT"),
            IniFuel("FUEL_CTR_TK_L_XFR", "INI_CENTER_TANK_LEFT"), IniFuel("FUEL_CTR_TK_R_XFR", "INI_CENTER_TANK_RIGHT"),
            IniPb("FUEL_XFEED", "L:INI_XFEED_TRANSFER_ON", "L:INI_XFEED_TRANSFER_OPEN", "L:INI_XFEED_TRANSFER_ON"),
            IniOn("FUEL_MODE_SEL", "INI_CENTER_TANK_FUEL_XFR"),
            // ── AIR COND (PACK FLOW 0 LO, 1 NORM, 2 HI; X BLEED 0 SHUT, 1 AUTO, 2 OPEN) ──
            IniPos("AIRCOND_PACK_FLOW", "INI_PACK_FLOW", FbS3),
            IniPos("AIRCOND_CKPT_TEMP", "INI_AIRCOND_LVL_1", IniTemp, IniTempSet("INI_AIRCOND_LVL_1")),
            IniPos("AIRCOND_FWD_CABIN_TEMP", "INI_AIRCOND_LVL_2", IniTemp, IniTempSet("INI_AIRCOND_LVL_2")),
            IniPos("AIRCOND_AFT_CABIN_TEMP", "INI_AIRCOND_LVL_3", IniTemp, IniTempSet("INI_AIRCOND_LVL_3")),
            IniOff("AIRCOND_HOT_AIR", "INI_HOT_AIR_SUPPLY1_ON", "INI_HOT_AIR_FAULT"),
            IniOff("AIRCOND_PACK1", "INI_PACK1_BUTTON", "INI_PACK1_FAULT"), IniOff("AIRCOND_PACK2", "INI_PACK2_BUTTON", "INI_PACK2_FAULT"),
            IniOff("AIRCOND_ENG1_BLEED", "INI_ENGINE1_BLEED", "INI_ENG1_BLEED_FAULT"), IniOff("AIRCOND_ENG2_BLEED", "INI_ENGINE2_BLEED", "INI_ENG2_BLEED_FAULT"),
            IniOn("AIRCOND_APU_BLEED", "INI_APU_BLEED_BUTTON", "INI_APU_FAULT"),
            IniOn("AIRCOND_RAM_AIR", "INI_RAM_AIR_ON"),   // (2026-12-14: els dos punts de dalt, tampoc)
            IniPos("AIRCOND_X_BLEED", "INI_XBLEED_MODE", FbS3),
            // ── ANTI ICE, PROBE / WINDOW HEAT ──
            IniOn("ANTI_ICE_WING", "INI_WING_ANTI_ICE", "INI_WING_ANTI_ICE_FAULT"),
            IniOn("ANTI_ICE_ENG1", "INI_ENG1_ANTI_ICE", "INI_ENG1_ICE_FAULT"), IniOn("ANTI_ICE_ENG2", "INI_ENG2_ANTI_ICE", "INI_ENG2_ICE_FAULT"),
            IniOn("PROBE_WINDOW_HEAT", "INI_PROBE_HEAT"),
            // ── CABIN PRESS (LDG ELEV: percentatge del pom, 0 = AUTO) ──
            IniPos("PRESS_MAN_VS_CTL", "INI_MAN_VS_CONTROL_SWITCH", FbS3, hold: true),
            IniPb("PRESS_MODE_SEL", "L:INI_CABIN_MAN_PRESS", "L:INI_CABIN_MAN_PRESS_FAULT", "L:INI_CABIN_MAN_PRESS", I1("INI_CABIN_MAN_PRESS_BUTTON")),
            IniPos("PRESS_LDG_ELEV", "INI_LDG_ELEV_KNOB", new double[] { 0, 5.88, 17.65, 29.41, 41.18, 52.94, 64.71, 76.47, 88.24, 100 }),
            IniOn("PRESS_DITCHING", "INI_DITCHING_STATE"),
            // ── EXT LT (posició 0 = la de dalt) ──
            IniPos("EXT_LT_STROBE", "INI_STROBE_LIGHT_SWITCH", FbS3),            // 0 ON, 1 AUTO, 2 OFF
            IniPos("EXT_LT_BEACON", "INI_BEACON_LIGHT_SWITCH", FbU1),            // 1 ON, 0 OFF
            IniPos("EXT_LT_WING", "INI_WING_LIGHT_SWITCH", FbU1),
            IniPos("EXT_LT_NAV_LOGO", "INI_LOGO_LIGHT_SWITCH", FbS3),            // 0 "2", 1 "1", 2 OFF
            IniPos("EXT_LT_RWY_TURN_OFF", "INI_TURNOFF_LIGHT_SWITCH", FbU1),
            IniPos("EXT_LT_LAND_L", "A320_LANDING_LIGHT_SWITCH_LEFT", FbS3),     // 0 ON, 1 OFF, 2 RETRACT
            IniPos("EXT_LT_LAND_R", "A320_LANDING_LIGHT_SWITCH_RIGHT", FbS3),
            IniPos("EXT_LT_NOSE", "INI_TAXI_LIGHT_SWITCH", FbS3),                // 0 T.O., 1 TAXI, 2 OFF
            // ── APU ──
            IniPb("APU_MASTER_SW", "L:INI_APU_MASTER_SWITCH", "L:INI_APU_MASTER_FAULT", "L:INI_APU_MASTER_SWITCH", Tog("INI_APU_MASTER_SWITCH_CMD")),
            IniMom("APU_START", I1("INI_APU_START_BUTTON_CMD"), "L:INI_APU_AVAILABLE", "L:INI_APU_START_BUTTON&L:INI_APU_N1<95"),   // (Pere 2026-12-09: ON com el VC, SEQ2 = START_BUTTON i N1 < 95; abans _CMD, que torna a 0 de seguida)
            // ── INT LT (ANN LT 0 TEST, 1 BRT, 2 DIM; DOME 0 BRT, 1 DIM, 2 OFF) i SIGNS (0 ON, 1 AUTO, 2 OFF) ──
            IniPos("INT_LT_ICE_IND_STBY_COMPASS", "INI_STANDBY_COMPASS_SWITCH", FbU1),
            IniPos("INT_LT_DOME", "INI_DOME_LIGHT_SWITCH", FbS3),
            IniPos("INT_LT_ANN_LT", "INI_ANNLT_SWITCH", FbS3),
            IniPos("INT_LT_OVHD_INTEG", "INI_POTENTIOMETER_14", IniBrtMap(), (_, x) => IniPotL(14, x)),   // (Pere 2026-12-09: abans sense lligar; v2 LT_INTEG = potenciòmetre 14)
            IniPos("SIGNS_SEAT_BELTS", "INI_SEATBELTS_SWITCH", FbS3),   // (el v2 té ON / AUTO / OFF, com a la captura del VC; abans {0, 2})
            IniPos("SIGNS_NO_PED", "INI_NO_SMOKING_SWITCH", FbS3),
            IniPos("SIGNS_EMER_EXIT_LT", "INI_EMER_EXIT_SWITCH", FbS3),
            IniLight("SIGNS_EMER_EXIT_LT_PB", null, "L:INI_EMER_EXIT_SWITCH>1.5"),
            // ── columna dreta: COCKPIT DOOR VIDEO, CARGO SMOKE, VENTILATION, ENG MAN START, WIPER ──
            IniOff("COCKPIT_DOOR_VIDEO", "INI_CKPT_DOOR_VIDEO"),
            IniLight("CARGO_SMOKE_FWD", "@0", "@0"),   // (a la cabina del v2 ni el TEST ni el SQUIB les encenen: només la prova de llums)
            IniLight("CARGO_SMOKE_AFT", "@0", "@0"),
            IniHeld("CARGO_SMOKE_TEST", "INI_SMOKE_TEST_BUTTON"),
            IniMom("CARGO_AGENT_FWD", I1("INI_CARGO_FWD_AGENT_DISCH")), IniMom("CARGO_AGENT_AFT", I1("INI_CARGO_AFT_AGENT_DISCH")),
            IniOn("VENT_BLOWER", "INI_VENT_BLOWER_STATE", "A320_VENT_BLOWER_FAULT"),
            IniOn("VENT_EXTRACT", "INI_CABIN_EXTRACT_VALVE_BUTTON", "A320_CABIN_EXTRACT_FAULT"),
            IniOff("VENT_CAB_FANS", "INI_CABIN_FANS_BUTTON"),
            IniOn("ENG_MAN_START1", "INI_ENG1_MANUAL_START"), IniOn("ENG_MAN_START2", "INI_ENG2_MANUAL_START"),
            IniPos("WIPER_1", "CPT_WIPER_SWITCH", FbS3), IniPos("WIPER_2", "FO_WIPER_SWITCH", FbS3),
            IniMom("RAIN_RPLNT_1", null), IniMom("RAIN_RPLNT_2", null),
            IniLight("PA_SYS", "@0"),
            // ── tapes (Pere 2026-12-08: abans només a l'app). Cada tapa del v2 (INI_Covered_Push_Toggle_New, LOCK_NODE_ID x)
            // guarda el seu estat a L:__x_State (1 oberta); el FIRE del v2 només s'estira amb la seva tapa oberta ──
            IniGuard("ELEC_IDG1", "ELEC_IDG1_GUARD"), IniGuard("ELEC_IDG2", "ELEC_IDG2_GUARD"),
            // (Pere 2026-12-08) EMER GEN TEST, MAN ON i MASK MAN ON (i CALLS EMER): al v2 les tapes no funcionen; a l'app tampoc es
            // mouen (IniSimGuards sense lectura: esperen una confirmació que no arriba). Abans: __EMER_GEN_TEST_GAURD_State, etc.
            IniGuard("ENG_MAN_START1", "ENG_MAN_1_GUARD"), IniGuard("ENG_MAN_START2", "ENG_MAN_2_GUARD"),
            IniGuard("AIRCOND_RAM_AIR", "AC_RAM_AIR_GUARD"), IniGuard("EVAC_COMMAND", "EVAC_CMD_GUARD"),
            IniGuard("APU_FIRE", "FIRE_APU_GUARD"), IniGuard("ENG1_FIRE", "FIRE_ENG1_GUARD"), IniGuard("ENG2_FIRE", "FIRE_ENG2_GUARD"),
            IniGuard("CARGO_AGENT_FWD", "CARGO_SMOKE_FWD_DISCH_GUARD"), IniGuard("CARGO_AGENT_AFT", "CARGO_SMOKE_AFT_DISCH_GUARD"),
            IniGuard("HYD_RAT_MAN_ON", "HYD_RAT_GUARD"), IniGuard("HYD_BLUE_ELEC_PUMP", "HYD_ELEC_PUMP_BLUE_GUARD"),
            IniGuard("PRESS_DITCHING", "PRESS_DITCHING_GUARD"),
        };
        /// <summary>Trim del timó del v2 (posició del timó, -1 … 1) com el mostra la cabina. (2026-12-14) Mesurat a l'MSFS 2024 amb 14
        /// punts de L 21.1 a R 22.4: 32,5 × posició − 0,1 (± 0,1; abans × 30, que es quedava curt: 20.8 en comptes de 22.4). A
        /// zero, la cabina hi deixa la lletra: "R 0.0".</summary>
        internal static string IniRudText(double pos)
        {
            string t = RudText(Math.Sign(pos) * Math.Max(0, Math.Abs(pos) * 32.5 - 0.1));
            return t[0] == ' ' ? (pos < -0.001 ? "L" : "R") + t[1..] : t;
        }
        /// <summary>Tapa del v2: id de l'app (polsador de sota + "_GUARD") ↔ L:__x_State (0 tancada, 1 oberta).</summary>
        static FbOv IniGuard(string inner, string v2) => IniPos(inner + "_GUARD", $"__{v2}_State", new double[] { 0, 1 });

        /// <summary>Panell principal i pedestal: llegendes (tren, autofre, BRK FAN, ENG FIRE) i selectors.</summary>
        static readonly FbOv[] IniMain =
        {
            // tren (dalt UNLK, baix triangle): 0 esquerre (GEAR2, POSITION:1), 1 morro (GEAR1, :0), 2 dret (GEAR3, :2)
            IniLight("MIP_GEAR_IND_0", "L:INI_GEAR2_UNLK_LIGHT", "A:GEAR POSITION:1,percent>99.5"),
            IniLight("MIP_GEAR_IND_1", "L:INI_GEAR1_UNLK_LIGHT", "A:GEAR POSITION:0,percent>99.5"),
            IniLight("MIP_GEAR_IND_2", "L:INI_GEAR3_UNLK_LIGHT", "A:GEAR POSITION:2,percent>99.5"),
            IniLight("MIP_AUTOBRK_LO", "L:INI_AUTOBRAKE_LOW_DECEL", "L:INI_AUTOBRAKE_LEVEL=1"),
            IniLight("MIP_AUTOBRK_MED", "L:INI_AUTOBRAKE_MED_DECEL", "L:INI_AUTOBRAKE_LEVEL=2"),
            IniLight("MIP_AUTOBRK_MAX", "L:INI_AUTOBRAKE_HI_DECEL", "L:INI_AUTOBRAKE_LEVEL=3"),
            IniLight("MIP_BRK_FAN", "L:INI_BRAKES_HOT", "L:INI_BRAKE_FAN_ON"),
            // (2026-12-14) SIDE STICK PRIORITY: les mateixes variables que encenen la llum de la cabina (fletxa a dalt, CAPT a baix)
            IniLight("MIP_SIDESTICK_PRIORITY", "L:INI_CPT_PRIORITY_UPPER_LIGHT", "L:INI_CPT_PRIORITY_LOWER_LIGHT"),
            IniLight("PED_ENG_FIRE_1", "L:INI_ENG1_FIRE_TEST|L:A320_ENG1_FIRE_LIT", "@0"),
            IniLight("PED_ENG_FIRE_2", "L:INI_ENG2_FIRE_TEST|L:A320_ENG2_FIRE_LIT", "@0"),
            IniLight("PED_COCKPIT_DOOR", "L:INI_COCKPITDOOR", "@0"),
            // EFIS (ND 0 LS … 4 PLAN; abast 0 = 10 … 5 = 320; ADF/VOR 0 ADF, 1 OFF, 2 VOR)
            IniPos("MIP_ND_MODE", "INI_MAP_MODE_CAPT_SWITCH", new double[] { 0, 1, 2, 3, 4 }),
            IniPos("MIP_ND_RANGE", "INI_MAP_RANGE_CAPT_SWITCH", new double[] { 0, 1, 2, 3, 4, 5 }),
            IniPos("MIP_EFIS_ADFVOR1", "INI_VOR_ADF1_CAPT_STATE", FbS3),
            IniPos("MIP_EFIS_ADFVOR2", "INI_VOR_ADF2_CAPT_STATE", FbS3),
            // rellotge (0 GPS / RUN …), A/SKID (app 0 = ON; v2 1 = ON)
            IniPos("MIP_CLK_GPS", "INI_CLOCK_GPS_STATE", FbS3),
            IniPos("MIP_CLK_RUN", "INI_CLOCK_RUN_STATE", FbS3),
            IniPos("MIP_ASKID_NWSTRG", "INI_ANTISKID_SWITCH", FbU1),
            // pedestal: fre d'estacionament, ENG MASTER (0 OFF, 1 ON), MODE (0 CRANK, 1 NORM, 2 IGN START), SWITCHING (0 CAPT, 1 NORM, 2 F/O)
            FbPos("PED_PARK_BRK", "A:BRAKE PARKING POSITION,Bool", FbS2, (p, _) => $"(A:BRAKE PARKING POSITION, Bool) {p} != if{{ (>K:PARKING_BRAKES) }}"),
            IniPos("PED_ENG_MASTER_1", "INI_MIXTURE_RATIO1_HANDLE", FbS2), IniPos("PED_ENG_MASTER_2", "INI_MIXTURE_RATIO2_HANDLE", FbS2),
            IniPos("PED_ENG_MODE", "INI_IGNITION_KNOB", FbS3),
            IniPos("PED_SW_ATT_HDG", "INI_ATT_HDG_STATE", FbS3), IniPos("PED_SW_AIR_DATA", "INI_AIR_DATA_STATE", FbS3),
            IniPos("PED_SW_EIS_DMC", "INI_SWP_EIS_DMC", FbS3), IniPos("PED_SW_ECAM_ND_XFR", "INI_SWP_ECAM_ND_XFR", FbS3),
            // (Pere 2026-12-08) tapa de l'EMER CANC: L:PUSH_ECAM_EMER_CANCEL_GUARD és el DOWN_STATE de la tapa del v2
            // (≠ 0 oberta, 0 tancada: Pere 2026-12-08, al revés del que semblava); app 0 = tancada, 1 = oberta
            IniPos("PED_ECP_EMERCANC_GUARD", "PUSH_ECAM_EMER_CANCEL_GUARD", new double[] { 0, 1 }),
            // lluminositat de l'ECAM: el rotatiu del v2 (AIRLINER_ECAM_BRT_x) escriu la seva posició 0 … 100 a
            // L:INI_POTENTIOMETER_5 (UPPER) / _6 (LOWER); app 0 … 8
            IniPos("PED_ECAM_UPPER_BRT", "INI_POTENTIOMETER_5", IniBrtMap(), (_, x) => IniBrtSet("UPPER", 5, x)),
            IniPos("PED_ECAM_LOWER_BRT", "INI_POTENTIOMETER_6", IniBrtMap(), (_, x) => IniBrtSet("LOWER", 6, x)),
            // (Pere 2026-12-08) llums del pedestal, com l'ECAM BRT (XML del v2, LIGHTING): FLOOD LT MAIN PNL & PED (costat
            // CPT) = LT_PED_FLOOD_CPT (pot. 25), INTEG LT MAIN PNL & PED = LT_PED_INTEG (15), FLOOD LT PED (F/O) = LT_PED_FLOOD_FO (22).
            // (Abans 10 i 14: són els del glareshield; el VC no es movia.)
            IniPos("PED_FLOOD_LT_MAIN", "INI_POTENTIOMETER_25", IniBrtMap(), (_, x) => IniPotL(25, x)),
            IniPos("PED_INTEG_LT_MAIN", "INI_POTENTIOMETER_15", IniBrtMap(), (_, x) => IniPotL(15, x)),
            IniPos("PED_FLOOD_LT_PED", "INI_POTENTIOMETER_22", IniBrtMap(), (_, x) => IniPotSet("AIRLINER_LT_PED_FLOOD_FO", 22, x)),
            // XPDR / TCAS (XML del v2; els esdeveniments B: des de l'app no fan res, només les L-var):
            // pom TCAS STBY / TA / TA-RA = L:INI_tcas_mode_pedestal (SET_STATE_n), THRT / ALL / ABV / BLW = L:INI_tcas_mode,
            // interruptor ATC STBY / AUTO / ON = L:INI_TCAS_STBY_STATE (SWITCH_POSITION_VAR), SYS 1-2 = L:INI_TCAS_ATC_STATE,
            // ALT RPTG = L:INI_TCAS_ALT_STATE amb INVERT_ANIM (v2 1 = OFF: Pere 2026-12-08, l'app el tenia al revés)
            IniPos("PED_TCAS_MODE", "INI_tcas_mode_pedestal", new double[] { 0, 1, 2 }),          // 0 STBY, 1 TA, 2 TA/RA
            IniSel("PED_TCAS_TRAFFIC", "INI_tcas_mode", "AIRLINER_TCAS_ABV", 4),              // 0 THRT, 1 ALL, 2 ABV, 3 BLW
            IniPos("PED_ATC_MODE", "INI_TCAS_STBY_STATE", new double[] { 0, 1, 2 }),             // 0 STBY, 1 AUTO, 2 ON
            IniPos("PED_ATC_ALT_RPTG", "INI_TCAS_ALT_STATE", new double[] { 1, 0 }),             // app 0 OFF, 1 ON
            IniSel("PED_ATC_SYS", "INI_TCAS_ATC_STATE", "INSTRUMENT_TCAS_ATC_SYS_IE_ID", 2),         // 0 SYS 1, 1 SYS 2
            // porta de la cabina (INI_3State_Springloaded_Switch_New, INVERT_ANIM): v2 0 / 1 NORM / 2; app 0 UNLOCK (amunt),
            // 1 NORM, 2 LOCK. Només la L-var (amb l'esdeveniment B: al davant, el v2 no feia res)
            IniPos("PED_COCKPIT_DOOR_SW", "INI_COCKPIT_DOOR_LOCK_SWITCH", new double[] { 0, 1, 2 }),   // (v2: 0 UNLOCK, 1 ARM, 2 LOCK, com l'app; abans al revés)
            // WXR del v2 (A320WxV2.cs, Pere 2026-12-08). Selectors: 0 OFF, 1 ALL WX, 2 PATH WX, 3 ELEVN, 4 MAP (la captura
            // del Pere: CPT = 1 a ALL WX, F/O = 2 a PATH WX). WXR/PWS: 0 = 1 (amunt), 1 = OFF, 2 = 2 (la cabina la mou
            // amb aquesta L-var: "(L:INI_WX_SYS_SWITCH) 100 * (>O:…_Animation_Target_Position)"). GAIN: 0 MIN … 5 AUTO … 10 MAX.
            IniSel("PED_WX2_CPT", "A320_WXR_MODE_CPT", "AIRLINER_WER_CPT_SWITCH", 5),
            IniSel("PED_WX2_FO", "A320_WXR_MODE_FO", "AIRLINER_WER_FO_SWITCH", 5),
            IniPos("PED_WX2_SYS", "INI_WX_SYS_SWITCH", new double[] { 0, 1, 2 }, (i, _) => $"{i} (>L:INI_WX_SYS_SWITCH)"),
            IniPos("PED_WX2_GAIN", "INI_WXR_GAIN", Enumerable.Range(0, 11).Select(i => (double)i).ToArray(), (i, _) => $"{i} (>L:INI_WXR_GAIN)"),
            // tapa de la tecla NAV de l'RMP 1 / 2 (LOCK_NODE_ID RADIO_x_SEL_STBY_NAV_GUARD)
            IniGuard("PED_RMP1_NAV", "RADIO_CPT_SEL_STBY_NAV_GUARD"), IniGuard("PED_RMP2_NAV", "RADIO_FO_SEL_STBY_NAV_GUARD"),
        };
        static double[] IniBrtMap() => new double[] { 0, 12.5, 25, 37.5, 50, 62.5, 75, 87.5, 100 };   // (funció: la taula IniMain es crea abans)
        static string IniBrtSet(string k, int pot, double x) => IniPotSet($"AIRLINER_ECAM_BRT_{k}", pot, x);
        /// <summary>Potenciòmetre del v2: esdeveniment d'entrada _Set (mou el rotatiu de la cabina) i la L-var que llegeix el v2.</summary>
        static string IniPotSet(string ev, int pot, double x)
        {
            string s = x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return $"{s} (>B:{ev}_Set) {s} (>L:INI_POTENTIOMETER_{pot})";
        }
        /// <summary>Potenciòmetre del v2 només amb la L-var (el rotatiu de la cabina la segueix: INI_Stepless_Potentiometer).</summary>
        static string IniPotL(int pot, double x) => $"{x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} (>L:INI_POTENTIOMETER_{pot})";
        /// <summary>Selector del v2 de n posicions 0 … n-1 (esdeveniment d'entrada _Set + L-var de l'estat).</summary>
        static FbOv IniSel(string id, string lv, string ev, int n) =>
            IniPos(id, lv, Enumerable.Range(0, n).Select(i => (double)i).ToArray(), (i, _) => $"{i} (>B:{ev}_Set) {i} (>L:{lv})");

        /// <summary>Llums dels botons del glareshield i de l'ECAM (SetLight).</summary>
        static readonly (string id, string e)[] IniLights =
        {
            ("MIP_FCU_AP1", "L:INI_ap1_on|L:A320_AP1_LIT"), ("MIP_FCU_AP2", "L:INI_ap2_on|L:A320_AP2_LIT"),
            ("MIP_FCU_ATHR", "L:INI_ATHR_LIGHT|L:A320_ATHR_LIT"), ("MIP_FCU_LOC", "L:INI_MCU_LOC_LIGHT"),
            ("MIP_FCU_APPR", "L:INI_MCU_LAND_LIGHT"), ("MIP_FCU_EXPED", "L:A320_EXPEDITE_LIGHT"),
            ("MIP_EFIS_FD", "L:INI_FD1_ON"), ("MIP_EFIS_LS", "L:INI_LS_CAPTAIN"),
            ("MIP_EFIS_CSTR", "L:INI_SHOW_CONSTRAINTS"), ("MIP_EFIS_WPT", "L:INI_SHOW_FIXES"), ("MIP_EFIS_VORD", "L:INI_SHOW_VORS"),
            ("MIP_EFIS_NDB", "L:INI_SHOW_NDBS"), ("MIP_EFIS_ARPT", "L:INI_SHOW_AIRPORTS"),
            ("MIP_MASTER_WARN", "L:INI_MASTER_WARNING_CAPT_TOP|L:INI_MASTER_WARNING_CAPT_BOTTOM"),
            ("MIP_MASTER_CAUT", "L:INI_MASTER_CAUTION_FO_TOP|L:INI_MASTER_CAUTION_FO_BOTTOM"),   // (la cabina 3D del v2 fa servir les del FO)
            ("MIP_TERR_ON_ND_1", "L:INI_TERR_ON_CAPT"), ("MIP_TERR_ON_ND_2", "L:INI_TERR_ON_FO"),
            ("MIP_AUTO_LAND", "L:INI_AUTOLAND_LIGHT"),
            ("PED_ECP_ENG", "L:INI_ECAM_ACTIVE_PAGE=1&!L:ECAM_CURRENT_STATUS=0"), ("PED_ECP_HYD", "L:INI_ECAM_ACTIVE_PAGE=2&!L:ECAM_CURRENT_STATUS=0"),
            ("PED_ECP_ELEC", "L:INI_ECAM_ACTIVE_PAGE=3&!L:ECAM_CURRENT_STATUS=0"), ("PED_ECP_BLEED", "L:INI_ECAM_ACTIVE_PAGE=4&!L:ECAM_CURRENT_STATUS=0"),
            ("PED_ECP_COND", "L:INI_ECAM_ACTIVE_PAGE=5&!L:ECAM_CURRENT_STATUS=0"), ("PED_ECP_PRESS", "L:INI_ECAM_ACTIVE_PAGE=6&!L:ECAM_CURRENT_STATUS=0"),
            ("PED_ECP_FUEL", "L:INI_ECAM_ACTIVE_PAGE=7&!L:ECAM_CURRENT_STATUS=0"), ("PED_ECP_APU", "L:INI_ECAM_ACTIVE_PAGE=8&!L:ECAM_CURRENT_STATUS=0"),
            ("PED_ECP_FCTL", "L:INI_ECAM_ACTIVE_PAGE=9&!L:ECAM_CURRENT_STATUS=0"), ("PED_ECP_DOOR", "L:INI_ECAM_ACTIVE_PAGE=10&!L:ECAM_CURRENT_STATUS=0"),
            ("PED_ECP_WHEEL", "L:INI_ECAM_ACTIVE_PAGE=11&!L:ECAM_CURRENT_STATUS=0"), ("PED_ECP_STS", "L:INI_ECAM_ACTIVE_PAGE=13"),
            ("PED_ECP_CLR_L", "L:INI_ECAM_CLR_LIGHT"), ("PED_ECP_CLR_R", "L:INI_ECAM_CLR_LIGHT"),
        };

        // ── ordres del panell principal i del pedestal: element + acció → codi en prémer (i en deixar anar) ──
        const string IniBaroInc = "(L:XMLVAR_Baro1_Mode) 2 != (L:XMLVAR_Baro1_Mode) 3 != and if{ (L:XMLVAR_Baro_Selector_HPA_1) if{ 1 (A:KOHLSMAN SETTING MB:1, mbars) ++ 16 * (>K:2:KOHLSMAN_SET) } els{ 1 (>K:KOHLSMAN_INC) } }";
        const string IniBaroDec = "(L:XMLVAR_Baro1_Mode) 2 != (L:XMLVAR_Baro1_Mode) 3 != and if{ (L:XMLVAR_Baro_Selector_HPA_1) if{ 1 (A:KOHLSMAN SETTING MB:1, mbars) -- 16 * (>K:2:KOHLSMAN_SET) } els{ 1 (>K:KOHLSMAN_DEC) } }";
        static string IniEcam(string k) => $"1 (>L:PUSH_ECAM_{k})";
        static readonly (string id, string cmd, string press, string? release)[] IniCmds =
        {
            // FCU: girar, prémer (gestionat) i estirar (seleccionat)
            ("MIP_FCU_SPD", "INC", I1("INI_AIRSPEED_DIAL_UP_COMMAND"), null), ("MIP_FCU_SPD", "DEC", I1("INI_AIRSPEED_DIAL_DN_COMMAND"), null),
            ("MIP_FCU_SPD", "PUSH", I1("INI_FCU_MANAGED_SPEED_BUTTON"), null), ("MIP_FCU_SPD", "PULL", I1("INI_FCU_SELECTED_SPEED_BUTTON"), null),
            ("MIP_FCU_HDG", "INC", I1("INI_HEADING_DIAL_UP_COMMAND"), null), ("MIP_FCU_HDG", "DEC", I1("INI_HEADING_DIAL_DN_COMMAND"), null),
            ("MIP_FCU_HDG", "PUSH", I1("INI_FCU_MANAGED_HEADING_BUTTON"), null), ("MIP_FCU_HDG", "PULL", I1("INI_FCU_SELECTED_HEADING_BUTTON"), null),
            ("MIP_FCU_ALT", "INC", I1("INI_ALTITUDE_DIAL_UP_COMMAND"), null), ("MIP_FCU_ALT", "DEC", I1("INI_ALTITUDE_DIAL_DN_COMMAND"), null),
            ("MIP_FCU_ALT", "PUSH", I1("INI_FCU_ALTITUDE_PUSH_COMMAND"), null), ("MIP_FCU_ALT", "PULL", I1("INI_FCU_ALTITUDE_PULL_COMMAND"), null),
            ("MIP_FCU_ALT", "STEP100", "(L:INI_ALTITUDE_STATE) if{ 1 (>L:INI_FCU_ALTITUDE_MODE_COMMAND) }", null),     // (INI_ALTITUDE_STATE 1 = 1000)
            ("MIP_FCU_ALT", "STEP1000", "(L:INI_ALTITUDE_STATE) ! if{ 1 (>L:INI_FCU_ALTITUDE_MODE_COMMAND) }", null),
            ("MIP_FCU_VS", "INC", I1("INI_VVI_DIAL_UP_COMMAND"), null), ("MIP_FCU_VS", "DEC", I1("INI_VVI_DIAL_DN_COMMAND"), null),
            ("MIP_FCU_VS", "PUSH", I1("INI_FCU_PUSH_COMMAND"), null), ("MIP_FCU_VS", "PULL", I1("AP9_BUTTON"), null),
            ("MIP_FCU_SPD_MACH", "PUSH", I1("INI_SPD_MACH_BUTTON"), null),
            ("MIP_FCU_HDGTRK_VSFPA", "PUSH", I1("INI_FCU_HDG_VS_COMMAND"), null),
            ("MIP_FCU_METRIC_ALT", "PUSH", Tog("INI_FCU_METRIC_STATE"), null),
            ("MIP_FCU_AP1", "PUSH", I1("INI_AP1_BUTTON"), null), ("MIP_FCU_AP2", "PUSH", I1("INI_AP2_BUTTON"), null),
            ("MIP_FCU_EXPED", "PUSH", I1("A320_FCU_EXPEDITE_COMMAND"), null), ("MIP_FCU_ATHR", "PUSH", I1("AP8_BUTTON"), null),
            ("MIP_FCU_LOC", "PUSH", I1("AP6_BUTTON"), null), ("MIP_FCU_APPR", "PUSH", I1("AP7_BUTTON"), null),
            // EFIS del capità i QNH
            ("MIP_EFIS_FD", "PUSH", Tog("INI_FD1_ON"), null), ("MIP_EFIS_LS", "PUSH", Tog("INI_LS_CAPTAIN"), null),
            ("MIP_EFIS_CSTR", "PUSH", I1("INI_EFIS_CPT_CSTR_BUTTON"), null), ("MIP_EFIS_WPT", "PUSH", I1("INI_EFIS_CPT_FIXES_BUTTON"), null),
            ("MIP_EFIS_VORD", "PUSH", I1("INI_EFIS_CPT_VOR_BUTTON"), null), ("MIP_EFIS_NDB", "PUSH", I1("INI_EFIS_CPT_NDB_BUTTON"), null),
            ("MIP_EFIS_ARPT", "PUSH", I1("INI_EFIS_CPT_ARPT_BUTTON"), null),
            ("MIP_BARO", "INC", IniBaroInc, null), ("MIP_BARO", "DEC", IniBaroDec, null),
            ("MIP_BARO", "PUSH", I1("INI_1_ALTIMETER_PUSH_COMMAND"), null), ("MIP_BARO", "PULL", I1("INI_1_ALTIMETER_PULL_COMMAND"), null),
            ("MIP_BARO", "INHG", "0 (>L:XMLVAR_Baro_Selector_HPA_1)", null), ("MIP_BARO", "HPA", "1 (>L:XMLVAR_Baro_Selector_HPA_1)", null),
            // glareshield i panell principal
            ("MIP_MASTER_WARN", "PUSH", I1("INI_MASTER_WARNING_COMMAND"), null), ("MIP_MASTER_CAUT", "PUSH", I1("INI_MASTER_CAUTION_COMMAND"), null),
            ("MIP_CHRONO", "PUSH", I1("INI_CPT_CHRONO_BUTTON"), null),
            ("MIP_AUTO_LAND", "PUSH", Tog("INI_AUTOLAND_LIGHT_TEST"), null),     // (com la cabina 3D del v2: el v2 fa pampallugues)
            ("MIP_TERR_ON_ND_1", "PUSH", Tog("INI_TERR_ON_CAPT"), null), ("MIP_TERR_ON_ND_2", "PUSH", Tog("INI_TERR_ON_FO"), null),
            ("MIP_CLK_CHR", "PUSH", I1("INI_CHR_START_COMMAND"), null), ("MIP_CLK_RST", "PUSH", I1("INI_CHR_RESET_COMMAND"), null),
            ("MIP_CLK_DATE", "DOWN", "1 (>L:INI_CLOCK_DATE_BUTTON)", null), ("MIP_CLK_DATE", "UP", "0 (>L:INI_CLOCK_DATE_BUTTON)", null),
            ("MIP_AUTOBRK_LO", "PUSH", "(L:INI_AUTOBRAKE_LEVEL, number) 1 == if{ 0 (>L:INI_AUTOBRAKE_LEVEL) } els{ 1 (>L:INI_AUTOBRAKE_LEVEL) }", null),
            ("MIP_AUTOBRK_MED", "PUSH", "(L:INI_AUTOBRAKE_LEVEL, number) 2 == if{ 0 (>L:INI_AUTOBRAKE_LEVEL) } els{ 2 (>L:INI_AUTOBRAKE_LEVEL) }", null),
            ("MIP_AUTOBRK_MAX", "PUSH", I1("A320_AUTOBRAKE_MAX_COMMAND"), null),
            ("MIP_BRK_FAN", "PUSH", Tog("INI_BRAKE_FAN_ON"), null),
            ("MIP_ISIS_BUGS", "PUSH", I1("INI_ISIS_BUGS_COMMAND"), null), ("MIP_ISIS_LS", "PUSH", Tog("INI_ISIS_LS_ACTIVE"), null),
            ("MIP_ISIS_RST", "PUSH", I1("INI_ISIS_RST_COMMAND"), null),
            ("MIP_ISIS_PLUS", "PUSH", I1("INI_ISIS_PLUS_COMMAND"), "0 (>L:INI_ISIS_PLUS_COMMAND)"),
            ("MIP_ISIS_MINUS", "PUSH", I1("INI_ISIS_MINUS_COMMAND"), "0 (>L:INI_ISIS_MINUS_COMMAND)"),
            ("MIP_ISIS_BARO", "PUSH", I1("INI_ISIS_BARO_PUSH_COMMAND"), null),
            ("MIP_ISIS_BARO", "INC", I1("INI_ISIS_BARO_PLUS_COMMAND"), null), ("MIP_ISIS_BARO", "DEC", I1("INI_ISIS_BARO_MINUS_COMMAND"), null),   // (comprovat: mou KOHLSMAN:3)
            ("MIP_GEAR_LEVER", "DOWN", "(>K:GEAR_DOWN)", null), ("MIP_GEAR_LEVER", "UP", "(A:SIM ON GROUND, bool) ! if{ (>K:GEAR_UP) }", null),   // (a terra no puja, com la cabina)
            // pedestal
            ("PED_RUD_TRIM_RESET", "PUSH", "(>K:RUDDER_TRIM_RESET)", null),   // (com la cabina del v2)
            ("PED_ATC_IDENT", "PUSH", "0 (>K:XPNDR_IDENT_ON)", null),
            ("PED_ECP_ENG", "PUSH", IniEcam("ENG"), "0 (>L:PUSH_ECAM_ENG)"), ("PED_ECP_HYD", "PUSH", IniEcam("HYD"), "0 (>L:PUSH_ECAM_HYD)"),
            ("PED_ECP_ELEC", "PUSH", IniEcam("ELEC_AC"), "0 (>L:PUSH_ECAM_ELEC_AC)"), ("PED_ECP_BLEED", "PUSH", IniEcam("BLEED"), "0 (>L:PUSH_ECAM_BLEED)"),
            ("PED_ECP_COND", "PUSH", IniEcam("COND"), "0 (>L:PUSH_ECAM_COND)"), ("PED_ECP_PRESS", "PUSH", IniEcam("PRESS"), "0 (>L:PUSH_ECAM_PRESS)"),
            ("PED_ECP_FUEL", "PUSH", IniEcam("FUEL"), "0 (>L:PUSH_ECAM_FUEL)"),
            ("PED_ECP_APU", "PUSH", IniEcam("APU"), "0 (>L:PUSH_ECAM_APU) 1 (>L:INI_PUSH_ECAM_APU_RELEASE)"),
            ("PED_ECP_FCTL", "PUSH", IniEcam("FCTL"), "0 (>L:PUSH_ECAM_FCTL)"), ("PED_ECP_DOOR", "PUSH", IniEcam("DOOR"), "0 (>L:PUSH_ECAM_DOOR)"),
            ("PED_ECP_WHEEL", "PUSH", IniEcam("WHEEL"), "0 (>L:PUSH_ECAM_WHEEL)"),
            ("PED_ECP_ALL", "PUSH", IniEcam("ALL"), "0 (>L:PUSH_ECAM_ALL)"), ("PED_ECP_RCL", "PUSH", IniEcam("RCL"), "0 (>L:PUSH_ECAM_RCL)"),
            ("PED_ECP_TOCONFIG", "PUSH", IniEcam("TOCONFIG"), "0 (>L:PUSH_ECAM_TOCONFIG)"),
            ("PED_ECP_EMERCANC", "PUSH", IniEcam("EMER_CANCEL"), "0 (>L:PUSH_ECAM_EMER_CANCEL)"),
            ("PED_ECP_CLR_L", "PUSH", IniEcam("CLR"), null), ("PED_ECP_CLR_R", "PUSH", IniEcam("CLR"), null),
            ("PED_ECP_STS", "PUSH", IniEcam("STS"), null),
        };

        /// <summary>Tecles de la MCDU de l'app → nom del v2 (L:INI_MCDUn_x).</summary>
        static readonly Dictionary<string, string> IniMcduKeys = BuildIniMcduKeys();
        static Dictionary<string, string> BuildIniMcduKeys()
        {
            var m = new Dictionary<string, string>
            {
                ["DIR"] = "DIR", ["PROG"] = "PROG", ["PERF"] = "PERF", ["INIT"] = "INIT", ["DATA"] = "DATA",
                ["FPLN"] = "FPLAN", ["RADNAV"] = "RADNAV", ["FUELPRED"] = "FUEL", ["SECFPLN"] = "SEC",
                ["ATCCOMM"] = "ATC", ["MCDUMENU"] = "MENU", ["AIRPORT"] = "AIRPORT",
                ["PREV"] = "PREV", ["NEXT"] = "NEXT", ["UP"] = "UARROW", ["DOWN"] = "DOWN",
                ["KEY_DOT"] = "DECIMAL", ["KEY_PLUSMINUS"] = "PLUS", ["KEY_DIV"] = "SLASH", ["KEY_SP"] = "SPACE",
                ["KEY_OVFY"] = "OVERFLY", ["KEY_CLR"] = "CLR",
            };
            for (int i = 1; i <= 6; i++) { m["LSK" + i + "L"] = "LSK" + i + "L"; m["LSK" + i + "R"] = "LSK" + i + "R"; }
            for (char c = 'A'; c <= 'Z'; c++) m["KEY_" + c] = c.ToString();
            for (char c = '0'; c <= '9'; c++) m["KEY_" + c] = c.ToString();
            return m;
        }

        static readonly Dictionary<string, FbOv> IniById = IniOvhd.Concat(IniMain).ToDictionary(e => e.Id);

        // ── lectures (tres: overhead, panell principal / pedestal, i les que canvien de pressa) ──
        sealed class IniRead { public readonly Dictionary<string, int> Idx = new(); public string[] Names = Array.Empty<string>(); public double[]? V; }
        private readonly IniRead _iniOv = new(), _iniMain = new(), _iniFast = new();
        const int IniOvReads = 240, IniMainReads = 280, IniFastReads = 40;   // (principal: 241 en ús; si se supera, no es llegeix res)
        const uint IniOvDef = 7410, IniOvReq = 7410, IniMainDef = 7411, IniMainReq = 7411, IniFastDef = 7412, IniFastReq = 7412;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct IniOvStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = IniOvReads)] public double[] v; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct IniMainStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = IniMainReads)] public double[] v; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct IniFastStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = IniFastReads)] public double[] v; }

        /// <summary>FCU, QNH, codi ATC, flaps, speed brake, tren, ràdios (en aquest ordre a la lectura del panell principal).</summary>
        static readonly string[] IniMainExtra =
        {
            "L:INI_managed_speed", "L:INI_Preset_Dial", "L:INI_Airspeed_Dial", "L:INI_Airspeed_is_mach", "L:INI_FCU_SPD_DASHED",
            "L:INI_HEADING_DIAL", "L:INI_TRK_DIAL", "L:INI_TRACK_FPA_STATE", "L:INI_FCU_HDG_DASHED", "L:INI_FCU_HDG_DOT",
            "L:INI_Altitude_Dial", "L:INI_FCU_ALT_DOT", "L:INI_vvi_dial", "L:INI_FPA_DIAL", "L:INI_FCU_VS_DASHED", "L:INI_ALTITUDE_STATE",
            "L:XMLVAR_Baro1_Mode", "A:KOHLSMAN SETTING MB:1,millibars", "A:KOHLSMAN SETTING HG:1,inHg", "L:XMLVAR_Baro_Selector_HPA_1",
            "A:TRANSPONDER CODE:1,Bco16", "A:FLAPS HANDLE INDEX,Number", "A:SPOILERS HANDLE POSITION,percent", "A:SPOILERS ARMED,Bool", "L:INI_SPOILERS_ARMED",
            "L:INI_GEAR_HANDLE_STATUS_ANIMATION",
            "A:COM ACTIVE FREQUENCY:1,MHz", "A:COM ACTIVE FREQUENCY:2,MHz", "L:INI_COM3_FREQUENCY", "L:INI_COM3_VHF_ACTIVE",
            // RMP del v2 (codi de les tecles de la cabina: "(L:INI_RMP1_STATE) 1 == if{ 2 (>L:INI_SELECTED_RADIO_CPT) }", etc.)
            // (Pere 2026-12-08) pantalles de l'RMP: el v2 guarda les seves reserves (kHz; VOR / LS en 10 kHz; 0 = "dAtA") i no les de l'MSFS;
            // en mode NAV, la pantalla és la de la ràdio triada (VOR = NAV 1 / 2, LS = NAV 3, ADF = ADF 1 / 2)
            "L:INI_COM1_STBY_FREQUENCY", "L:INI_COM2_STBY_FREQUENCY", "L:INI_COM3_STBY_FREQUENCY", "L:INI_VOR1_STBY_FREQUENCY", "L:INI_VOR2_STBY_FREQUENCY",
            "L:INI_ILS_STBY_FREQUENCY", "L:INI_ADF1_STBY_FREQUENCY", "L:INI_ADF2_STBY_FREQUENCY", "A:NAV ACTIVE FREQUENCY:1,MHz", "A:NAV ACTIVE FREQUENCY:2,MHz",
            "A:NAV ACTIVE FREQUENCY:3,MHz", "A:ADF ACTIVE FREQUENCY:1,KHz", "A:ADF ACTIVE FREQUENCY:2,KHz",
            "L:INI_RMP1_STATE", "L:INI_RMP2_STATE", "L:INI_SELECTED_RADIO_CPT", "L:INI_SELECTED_RADIO_FO",
            "L:INI_COMM_HF1_CPT", "L:INI_COMM_HF2_CPT", "L:INI_COMM_AM_CPT", "L:INI_COMM_HF1_FO", "L:INI_COMM_HF2_FO", "L:INI_COMM_AM_FO",
            // llums de les tecles (provat al v2, Pere 2026-12-08): NAV = INI_CPT_RADIO_MODE / INI_FO_RADIO_MODE (l'XML del v2 diu
            // INI_CAPT_RADIO_MODE, que no canvia mai), VOR / LS / ADF = INI_COMM_VOR|LS|ADF_x (l'XML del F/O diu BFO_FO, que tampoc), SEL = INI_x_COM_SEL
            "L:INI_CPT_RADIO_MODE", "L:INI_FO_RADIO_MODE", "L:INI_COMM_VOR_CPT", "L:INI_COMM_LS_CPT", "L:INI_COMM_ADF_CPT",
            "L:INI_COMM_VOR_FO", "L:INI_COMM_LS_FO", "L:INI_COMM_ADF_FO", "L:INI_CPT_COM_SEL", "L:INI_FO_COM_SEL",
            // tecla PA de les ACP (INI_Push_Held: 1 mentre es prem; LED = 1)
            "L:INI_PA_CAPTAIN", "L:INI_PA_FO", "L:INI_PA_STBY",
            // WXR del v2: TURB / HZD (1 = premut: LED apagat) i angle dels poms ELEVN (graus)
            "L:A320_WXR_SEL_TURB", "L:A320_WXR_SEL_HZD", "L:__KNOB_WER_CPT_ELEVN", "L:__KNOB_WER_FO_ELEVN",
            // (2026-12-14, MSFS 2024) finestra STBY / CRS de l'RMP en VOR / ILS: 0 = mode curs ("C-ddd"), 1 = freqüència
            "L:INI_RMP1_VOR_STATE", "L:INI_RMP2_VOR_STATE", "L:INI_RMP1_ILS_STATE", "L:INI_RMP2_ILS_STATE",
        };

        // ACP del v2 (Pere 2026-12-08): cada rotatiu té el volum L:INI_<nom>_VOLUME_<costat> (0 … 1) i l'estirat
        // L:XMLVAR_<nom>_<costat>_Switch_Down (1 = estirat, escolta); costat CPT (ACP1), FO (ACP2) i COM3 (ACP3 de l'overhead).
        // Transmissió: L:INI_<costat>_TRANSMIT_CHANNEL (1 … 7 = VHF1, VHF2, VHF3, HF1, HF2, INT, CAB; 0 = cap; la tecla
        // triada torna a 0, com el codi de la cabina). INT / RAD: L:INI_<costat>_INT_RAD_SWITCH (0 INT, 1 al mig, 2 RAD).
        static readonly (string app, string v2)[] IniAcpKnobs =
        {
            ("VHF1", "VHF_1"), ("VHF2", "VHF_2"), ("VHF3", "VHF_3"), ("HF1", "HF_1"), ("HF2", "HF_2"), ("INT", "INT_1"), ("CAB", "CAB_1"),
            ("VOR1", "VOR1_1"), ("VOR2", "VOR2_1"), ("MKR", "MKR_1"), ("ILS", "LS_1"), ("ADF1", "ADF1_1"), ("ADF2", "ADF2_1"), ("PA", "PA_1"),
        };
        static readonly string[] IniAcpTx = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
        static string IniAcpSide(int u) => u == 1 ? "CPT" : u == 2 ? "FO" : "COM3";
        static string IniAcpPrefix(int u) => u == 3 ? "ACP" : $"PED_ACP{u}";
        // (Pere 2026-12-09) l'ACP de l'overhead del v2 transmet amb L:INI_STBY_TRANSMIT_CHANNEL (TRANSMIT_VAR de "Radio_Overhead"),
        // no amb INI_COM3_TRANSMIT_CHANNEL: abans les tecles de l'app no feien res i els LED no seguien el VC
        static string IniTxVar(int u) => u == 3 ? "L:INI_STBY_TRANSMIT_CHANNEL" : $"L:INI_{IniAcpSide(u)}_TRANSMIT_CHANNEL";
        const string IniRmp3State = "L:INI_RMP3_STATE";
        // (Pere 2026-12-09) el rotatiu HF 2 de l'overhead del v2 és TYPE "HF2" (L:INI_HF2_2_VOLUME_COM3, XMLVAR_HF2_2_COM3_Switch_Down)
        static string IniAcpK(int u, string app, string k) => u == 3 && app == "HF2" ? "HF2_2" : k;
        // (Pere 2026-12-09) INT / RAD: l'interruptor de l'overhead del v2 escriu i llegeix L:INI_CPT_INT_RAD_SWITCH (el mateix que el
        // del capità); RAD (2) és momentani: torna al mig (1)
        static string IniIntRadVar(int u) => $"L:INI_{(u == 3 ? "CPT" : IniAcpSide(u))}_INT_RAD_SWITCH";   // (a la lectura de l'overhead: la principal és plena)
        static IEnumerable<string> IniAcpSpecs()
        {
            for (int u = 1; u <= 3; u++)
            {
                string s = IniAcpSide(u);
                foreach (var (a, k0) in IniAcpKnobs) { string k = IniAcpK(u, a, k0); yield return $"L:INI_{k}_VOLUME_{s}"; yield return $"L:XMLVAR_{k}_{s}_Switch_Down"; }
                yield return IniTxVar(u); yield return IniIntRadVar(u);
            }
        }

        private void IniAcp(string id, string cmd)
        {
            int u = id.StartsWith("ACP_") ? 3 : id.Length > 8 ? id[7] - '0' : 0;
            if (u < 1 || u > 3) return;
            string s = IniAcpSide(u), p = IniAcpPrefix(u);
            if (id.Length <= p.Length + 1) return;
            string key = id[(p.Length + 1)..];
            if (key.StartsWith("VOL_"))
            {
                foreach (var (a, k0) in IniAcpKnobs)
                    if (a == key[4..])
                    {
                        string k = IniAcpK(u, a, k0);
                        int steps = panelAIR1000.OhAcpVol.Steps;
                        // (Pere 2026-12-08) els rotatius de baix (VOR1 … ADF2, PA) del v2 són INI_AIRLINER_Radio_Volume_Knob_Template_NEW:
                        // el pom del VC només rellegeix el volum quan canvia L:__ACP_<costat>_<nom>_VOL_KNOB (el de dalt vigila el
                        // volum mateix). Després d'escriure, es toca aquesta variable perquè el VC el rellegeixi (també l'estirat: _SWITCH)
                        string node = $"__ACP_{(u == 3 ? "OVHD" : s)}_{(a == "ILS" ? "LS" : a)}_VOL";
                        string bump(string suf) => $" (L:{node}_{suf}) 1 + (>L:{node}_{suf})";
                        if (cmd is "ON" or "OFF") IniSend($"{(cmd == "ON" ? 1 : 0)} (>L:XMLVAR_{k}_{s}_Switch_Down)" + bump("SWITCH"));
                        else if (cmd.StartsWith("VOL:") && int.TryParse(cmd.AsSpan(4), out int n))
                            IniSend($"{(Math.Clamp(n, 0, steps) / (double)steps).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} (>L:INI_{k}_VOLUME_{s})" + bump("KNOB"));
                        return;
                    }
                return;
            }
            if (key.StartsWith("CALL_") && cmd == "PUSH")
            {
                int i = Array.IndexOf(IniAcpTx, key[5..]);
                if (i >= 0) { string v = IniTxVar(u); IniSend($"({v}) {i + 1} == if{{ 0 (>{v}) }} els{{ {i + 1} (>{v}) }}"); }
                return;
            }
            if (key == "INT_RAD" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int ir))
            {
                ir = Math.Clamp(ir, 0, 2);
                IniSend($"{ir} (>{IniIntRadVar(u)})");
                if (ir == 2) IniSendLater($"1 (>{IniIntRadVar(u)})", 350);   // (RAD momentani, com al VC)
                // (2026-12-14) després d'un RAD, el v2 torna a posar l'interruptor al mig la primera vegada que es vol INT: s'hi insisteix
                if (ir == 0) foreach (int ms in new[] { 400, 900 }) IniSendLater($"({IniIntRadVar(u)}) 1 == if{{ 0 (>{IniIntRadVar(u)}) }}", ms);
            }
            // (Pere 2026-12-08) tecla PA: al v2 és INI_Push_Held, momentània (L:INI_PA_CAPTAIN / _FO / _STBY a 1 mentre es
            // prem; el LED la segueix). L'app només envia PUSH: 1 i, 0,3 s després, 0 (abans es quedava premuda)
            if (key == "PA" && cmd == "PUSH") { string v = IniPaVar(u); IniSend($"1 (>{v})"); IniSendLater($"0 (>{v})", 300); }
        }
        static string IniPaVar(int u) => u == 1 ? "L:INI_PA_CAPTAIN" : u == 2 ? "L:INI_PA_FO" : "L:INI_PA_STBY";

        private void IniApplyAcp(panelAIR1000.A320OverheadControl ov, Func<string, double> G, bool pw, bool test)
        {
            bool acEss = G("L:INI_ELEC_AC_ESS_BUS_IS_POWERED") > 0.5;
            ov.AcpLitV2 = true;
            for (int u = 1; u <= 3; u++)
            {
                string s = IniAcpSide(u), p = IniAcpPrefix(u);
                // LED dels rotatius com el VC (Radio_Channel_Template): (estirat o ANN LT TEST) i AC ESS i L:INI_RMP<n>_STATE
                bool rmpOn = (u == 3 ? (_iniOv.V is double[] ovv ? IniG(_iniOv, ovv, IniRmp3State) : 0) : G($"L:INI_RMP{u}_STATE")) > 0.5;
                foreach (var (app, k0) in IniAcpKnobs)
                {
                    string id = $"{p}_VOL_{app}", k = IniAcpK(u, app, k0);
                    ov.SetPosition(id + "#VOL", (int)Math.Round(Math.Clamp(G($"L:INI_{k}_VOLUME_{s}"), 0, 1) * panelAIR1000.OhAcpVol.Steps));
                    bool pulled = G($"L:XMLVAR_{k}_{s}_Switch_Down") > 0.5;
                    ov.SetPosition(id, pulled ? 1 : 0);
                    ov.SetLight(id, (pulled || test) && acEss && rmpOn);
                }
                int ch = (int)Math.Round(G(IniTxVar(u)));
                for (int i = 0; i < IniAcpTx.Length; i++) ov.SetLight($"{p}_CALL_{IniAcpTx[i]}", pw && (ch == i + 1 || test));
                ov.SetPosition(p + "_INT_RAD", (int)Math.Clamp(Math.Round(G(IniIntRadVar(u))), 0, 2));
                // (2026-12-14) amb la prova de llums, a l'ACP de l'overhead la cabina encén VOICE ON i les ratlles de RESET, i la tecla PA no hi té cap llum (ni prement-la); el cinquè pom de baix té la ratlla avall a l'esquerra
                if (u == 3)
                {
                    ov.SetLight("ACP_VOICE", pw && test); ov.SetLight("ACP_RESET", pw && test);
                    ov.SetPosition("ACP_VOL_X5#VOL", 0);
                }
                ov.SetLight(p + "_PA", u != 3 && pw && (G(IniPaVar(u)) > 0.5 || test));
            }
        }

        /// <summary>Trim de profunditat (graus de l'indicador i %), trim del timó, pressions de fre (milers de PSI) i hora UTC.</summary>
        static readonly string[] IniFastSpecs =
        {
            "A:ELEVATOR TRIM POSITION,degrees", "A:ELEVATOR TRIM PCT,percent", "A:RUDDER DEFLECTION PCT,percent",   // (2: el v2 fa el trim del timó movent el timó: A:RUDDER TRIM queda a 0; Pere 2026-12-08: el VC mostra la posició × 30°, no la deflexió de 25°)
            "L:INI_BRAKE_PRESSURE_ACCU_PRESS", "L:INI_BRAKE_PRESSURE_LEFT", "L:INI_BRAKE_PRESSURE_RIGHT", "A:ZULU TIME,seconds", "L:INI_ANNLT_SWITCH",
            "A:ZULU MONTH OF YEAR,Number", "A:ZULU DAY OF MONTH,Number", "A:ZULU YEAR,Number", "L:INI_CLOCK_DATE_BUTTON",   // (8-11: DATE)
            "L:INI_CHR_START_COMMAND", "L:INI_CHR_RESET_COMMAND", "L:INI_ET_RUNNING", "L:INI_CLOCK_RUN_STATE", "A:ABSOLUTE TIME,seconds",   // (12-16: CHR i ET)
            "L:XMLVAR_Throttle1Position", "L:XMLVAR_Throttle2Position",   // (17-18: palanques de gas; 0 REV FULL, 1 ralentí, 2 CL, 3 FLX MCT, 4 TO GA)
            "L:INI_TRIM_WHEEL_INDICATOR",   // (19: indicador del trim de profunditat del v2, 0..100; 50 = 0°, 100 = 13,5° UP)
            // (20-33: ISIS pintada per l'app, A320IsisV2.cs; BARO = altímetre 3, comprovat amb el pom del v2)
            "A:PLANE PITCH DEGREES,degrees", "A:PLANE BANK DEGREES,degrees", "A:AIRSPEED INDICATED,knots", "A:INDICATED ALTITUDE:3,feet",
            "A:KOHLSMAN SETTING MB:3,millibars", "A:TURN COORDINATOR BALL,position", "A:AIRSPEED MACH,mach", "L:INI_ISIS_TIMER",
            "L:INI_ISIS_LS_ACTIVE", "L:INI_ISIS_FAILURE", "A:NAV HAS LOCALIZER:3,bool", "A:NAV CDI:3,number", "A:NAV HAS GLIDE SLOPE:3,bool", "A:NAV GSI:3,number",
        };

        static IEnumerable<string> IniSpecsOf(IEnumerable<FbOv> t)
        {
            foreach (var e in t)
            {
                if (e.K == FbK.Pos) { if (e.In != null) yield return e.In; }
                else foreach (var s in FbSpecs(e.In)) yield return s;
                foreach (var s in FbSpecs(e.U).Concat(FbSpecs(e.L)).Concat(FbSpecs(e.Pwr))) yield return s;
            }
        }

        private void RegisterIni()
        {
            if (simconnect == null) return;
            try { RegisterIniCore(); }
            catch (Exception ex) { try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[A320 v2] registre: {ex}"); } catch { } }
        }
        private void RegisterIniCore()
        {
            if (simconnect == null) return;
            StartIniDiag();   // (diagnosi)
            StartIniKick();
            foreach (var e in IniOvhd)
                if (e.K is FbK.Mom or FbK.Light) panelAIR1000.A320OverheadControl.IniShortPress.Add(e.Id);
            foreach (var id in new[] { "EMER_GEN1_LINE", "PA_SYS" }) panelAIR1000.A320OverheadControl.IniLightOnly.Add(id);
            foreach (var e in IniOvhd.Concat(IniMain))
                if (e.Id.EndsWith("_GUARD") && e.In is string gv && gv.StartsWith("L:__")) panelAIR1000.A320OverheadControl.IniSimGuards.Add(e.Id[..^6]);
            foreach (var id in new[] { "EMER_GEN_TEST", "EMER_MAN_ON", "OXY_MASK_MAN_ON", "CALLS_EMER" }) panelAIR1000.A320OverheadControl.IniSimGuards.Add(id);
            var common = new[] { IniAnn, "L:INI_BATTERY_ON", "L:INI_ELEC_AC_ESS_BUS_IS_POWERED", IniPwShed };
            IniRegister(_iniOv, common.Concat(IniSpecsOf(IniOvhd)).Concat(Ini24.Values).Append(IniBat1V).Append(IniBat2V).Append(IniRmp3State), IniOvDef, IniOvReads, d => simconnect.RegisterDataDefineStruct<IniOvStruct>(d));
            IniRegister(_iniMain, common.Concat(IniSpecsOf(IniMain)).Concat(IniLights.SelectMany(l => FbSpecs(l.e))).Concat(IniMainExtra).Concat(IniAcpSpecs()),
                        IniMainDef, IniMainReads, d => simconnect.RegisterDataDefineStruct<IniMainStruct>(d));
            IniRegister(_iniFast, IniFastSpecs, IniFastDef, IniFastReads, d => simconnect.RegisterDataDefineStruct<IniFastStruct>(d));
        }

        private void IniRegister(IniRead r, IEnumerable<string> specs, uint id, int size, Action<DEFINITIONS> registerStruct)
        {
            if (simconnect == null) return;
            r.Idx.Clear();
            var names = new List<string>();
            foreach (var s in specs) if (!r.Idx.ContainsKey(s)) { r.Idx[s] = names.Count; names.Add(s); }
            r.Names = names.ToArray();
            if (Diag.On) try { System.IO.File.WriteAllLines($"ini_names_{id}.txt", names); } catch { }   // (diagnosi)
            if (names.Count > size)
            {
                try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[A320 v2] massa variables ({names.Count} > {size}) a la lectura {id}"); } catch { }
                r.Idx.Clear();
                return;
            }
            var def = (DEFINITIONS)id;
            for (int i = 0; i < size; i++)
            {
                string s = names[Math.Min(i, names.Count - 1)];   // (farciment: la mateixa mida que l'estructura)
                float eps = s.Contains("TRIM") || s.Contains("DEFLECTION") ? 0.01f : s.Contains("BRAKE_PRESSURE") ? 0.02f : s.Contains("ZULU") ? 1f : s.Contains("ABSOLUTE") ? 0.5f
                          : s.Contains("percent") ? 0.5f : 0f;
                if (s.StartsWith("L:")) simconnect.AddToDataDefinition(def, s, "Number", SIMCONNECT_DATATYPE.FLOAT64, eps, SimConnect.SIMCONNECT_UNUSED);
                else
                {
                    string n = s[2..], unit = "Number";
                    int c = n.IndexOf(','); if (c >= 0) { unit = n[(c + 1)..]; n = n[..c]; }
                    simconnect.AddToDataDefinition(def, n, unit, SIMCONNECT_DATATYPE.FLOAT64, eps, SimConnect.SIMCONNECT_UNUSED);
                }
            }
            registerStruct(def);
            simconnect.RequestDataOnSimObject((REQUESTS)id, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        // Les lectures amb CHANGED de vegades no envien un canvi (la primera lectura, o un selector que va i torna, p.ex.
        // RUN / STP / RST del rellotge: la lectura es quedava a 2 amb el v2 a 1 i el rotatiu de l'app quedava encallat).
        // Per això, cada segon se'n demana una còpia sola (ONCE, petició +10) amb la mateixa definició, i també 0,3 s i
        // 1 s després de cada ordre (IniRefreshSoon).
        private System.Windows.Forms.Timer? _iniKickT;
        private void StartIniKick()
        {
            if (_iniKickT != null) return;
            _iniKickT = new System.Windows.Forms.Timer { Interval = 1000 };
            _iniKickT.Tick += (_, _) => IniRefresh();
            _iniKickT.Start();
            // en clicar el simulador (l'app perd el focus) aquest puja les seves pop-out: es tornen a posar darrere de l'app
            this.Deactivate += (_, _) =>
            {
                if (!IsA320Ini()) return;
                foreach (int ms in new[] { 150, 500, 1200 })
                    Task.Delay(ms).ContinueWith(_ => { try { BeginInvoke(new Action(() => { if (IsA320Ini() && _a320Active) IniPlaceMcdus(); })); } catch { } });
            };
        }
        private void IniRefresh()
        {
            if (simconnect == null || !IsA320Ini()) return;
            foreach (var (r, id) in new[] { (_iniOv, IniOvDef), (_iniMain, IniMainDef), (_iniFast, IniFastDef) })
                if (r.Names.Length > 0)
                    try { simconnect.RequestDataOnSimObject((REQUESTS)(id + 10), (DEFINITIONS)id, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.ONCE, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 0, 0); } catch { }
        }
        private DateTime _iniRefreshSoonAt;
        private void IniRefreshSoon()
        {
            // (com a molt un cop cada 250 ms: p.ex. la roda del trim envia moltes ordres seguides)
            if ((DateTime.UtcNow - _iniRefreshSoonAt).TotalMilliseconds < 250) return;
            _iniRefreshSoonAt = DateTime.UtcNow;
            foreach (int ms in new[] { 300, 1000 })
                Task.Delay(ms).ContinueWith(_ => { try { BeginInvoke(new Action(IniRefresh)); } catch { } });
        }

        /// <summary>Lectura del v2 (req 7410 / 7411 / 7412; +10 les còpies ONCE). Es guarda sempre; s'aplica només amb el v2 carregat.</summary>
        private bool OnIniRecv(SIMCONNECT_RECV_SIMOBJECT_DATA data)
        {
            uint rq = data.dwRequestID is >= IniOvReq + 10 and <= IniFastReq + 10 ? data.dwRequestID - 10 : data.dwRequestID;   // (+10: còpia ONCE)
            IniRead? r = rq == IniOvReq ? _iniOv : rq == IniMainReq ? _iniMain : rq == IniFastReq ? _iniFast : null;
            if (r == null) return false;
            if (_xp != null && _xp.A320Loaded) return true;
            try
            {
                if (r.V == null && Diag.On) System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[A320 v2 {DateTime.Now:HH:mm:ss}] primera lectura {data.dwRequestID} ({r.Names.Length} variables), v2 = {IsA320Ini()}, panell = {_a320Overhead != null}");
                r.V = r == _iniFast ? ((IniFastStruct)data.dwData[0]).v : r == _iniOv ? ((IniOvStruct)data.dwData[0]).v : ((IniMainStruct)data.dwData[0]).v;
                if (r == _iniFast) { if (IsA320Ini()) ApplyIniFast(); }
                else ApplyIniState();
            }
            catch (Exception ex)
            {
                if (_iniErr.Add("recv" + data.dwRequestID))
                    try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[A320 v2] lectura {data.dwRequestID}: {ex}"); } catch { }
            }
            return true;
        }

        /// <summary>
        /// (Pere 2026-12-14) Variables que el v2 té amb un altre nom a l'MSFS 2024. Es llegeixen totes dues (quan es fa el registre
        /// encara no se sap quin simulador és) i es fa servir la que toca. ENG MAN START: amb el nom del 2020, l'app encenia l'ON
        /// sense que la cabina l'encengués.
        /// </summary>
        static readonly Dictionary<string, string> Ini24 = new()
        {
            ["L:INI_ENG1_MANUAL_START"] = "L:INI_ENG1_MAN_START", ["L:INI_ENG2_MANUAL_START"] = "L:INI_ENG2_MAN_START",
        };
        string IniRpn24(string rpn)
        {
            if (_isMsfs2024) foreach (var kv in Ini24) rpn = rpn.Replace(kv.Key, kv.Value);
            return rpn;
        }
        double IniG(IniRead r, double[] v, string spec)
        {
            if (_isMsfs2024 && Ini24.TryGetValue(spec, out var s24)) spec = s24;
            return r.Idx.TryGetValue(spec, out int i) ? v[i] : 0;
        }
        bool IniEval(IniRead r, double[] v, string e)
        {
            foreach (var and in FbParse(e))
            {
                bool all = true;
                foreach (var a in and)
                {
                    bool b;
                    if (a.Spec[0] == '@') b = a.Spec == "@BLINK" && DateTime.Now.TimeOfDay.TotalSeconds % 1.0 > 0.4;   // ("@0": sempre fals)
                    else
                    {
                        double x = IniG(r, v, a.Spec);
                        b = a.Op switch { '<' => x < a.Val, '>' => x > a.Val, '=' => Math.Abs(x - a.Val) < 0.01, _ => x > 0.5 };
                    }
                    if (b == a.Not) { all = false; break; }
                }
                if (all) return true;
            }
            return false;
        }

        private readonly HashSet<string> _iniErr = new();
        private void ApplyIniState()
        {
            var ov = _a320Overhead;
            if (ov == null || !IsA320Ini() || (_xp != null && _xp.A320Loaded)) return;
            if (_iniOv.V == null && _iniMain.V == null) return;
            ov.SimDriven = true;
            ov.SetKeyHidden("PED_ECP_EMERCANC_GUARD", false);   // (tapa de l'EMER CANC: el v2 en té)
            ov.SetWxV2(true);                                     // (panell WXR del v2, A320WxV2.cs)
            // RMP del v2 (captura del Pere): NAV, VOR, ILS, dues cegues, ADF; sense LOAD
            foreach (var rp in new[] { "PED_RMP1", "PED_RMP2" })
            {
                ov.SetKeyHidden(rp + "_LOAD", true);
                ov.SetKeyLabel(rp + "_ILS", "ILS"); ov.SetKeyLabel(rp + "_MLS", ""); ov.SetKeyLabel(rp + "_ADF", ""); ov.SetKeyLabel(rp + "_BFO", "ADF");
            }
            if (_msReg != null) ov.SetRegistration(_msReg);
            ov.BeginBatch();
            try
            {
                if (_iniOv.V is double[] a) { IniApplyTable(ov, _iniOv, a, IniOvhd); IniBatDisplays(ov, a); }
                if (_iniMain.V is double[] b) { IniApplyTable(ov, _iniMain, b, IniMain); IniApplyMain(ov, b); }
            }
            finally { ov.EndBatch(); }
            ApplyIniFast();
            try { WriteIniState(); } catch { }   // (diagnosi: com a molt un cop per segon)
        }

        bool IniTest(IniRead r, double[] v) => Math.Abs(IniG(r, v, IniAnn)) < 0.5 && IniEval(r, v, IniPw);

        private void IniApplyTable(panelAIR1000.A320OverheadControl ov, IniRead r, double[] v, FbOv[] table)
        {
            if (r.Idx.Count == 0) return;
            bool test = IniTest(r, v);
            // (2026-12-14) ANN LT a DIM: les llegendes de l'overhead baixen de to, com a la cabina
            float on = r == _iniOv && Math.Abs(IniG(r, v, IniAnn) - 2) < 0.5 ? 0.55f : 1f;
            foreach (var e in table)
                try
                {
                    bool pw = e.Pwr == null || IniEval(r, v, e.Pwr);
                    float? Lit(string? x) => x == null ? null : ((IniEval(r, v, x) || test) && pw ? on : 0f);
                    float? u = Lit(e.U), l = Lit(e.L);
                    if (u != null || l != null) ov.SetLegend(e.Id, u, l);
                    switch (e.K)
                    {
                        case FbK.Lat:
                        case FbK.Fire:
                            ov.SetPosition(e.Id, IniEval(r, v, e.In!) ? 1 : 0);
                            break;
                        case FbK.Pos:
                            ov.SetPosition(e.Id, IniNearest(e.Map!, IniG(r, v, e.In!)));
                            if (IniFine.TryGetValue(e.Id, out var fa)) ov.SetPosition(e.Id + "#ANG", (int)Math.Round(IniLerp(e.Map!, fa, IniG(r, v, e.In!)) * 10));
                            break;
                    }
                }
                catch (Exception ex)
                {
                    if (_iniErr.Add(e.Id))
                        try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[A320 v2] {e.Id}: {ex.GetType().Name} {ex.Message}"); } catch { }
                }
        }

        /// <summary>
        /// (2026-12-14) Rotatius que a la cabina paren entre les marques: angle de cada valor del mapa (els mateixos de
        /// BuildFenixBottom). El pom de l'app es posa on toca entre dues marques i cada toc és un pas com el de la cabina (5 de 100).
        /// </summary>
        static readonly Dictionary<string, double[]> IniFine = new()
        {
            ["PRESS_LDG_ELEV"] = new double[] { 0, 22, 52, 88, 122, 158, 192, 228, 262, 294 },
            ["INT_LT_OVHD_INTEG"] = new double[] { -140, -105, -70, -35, 0, 35, 70, 105, 140 },
        };
        static double IniLerp(double[] xs, double[] ys, double x)
        {
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++) if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
            return ys[^1];
        }
        static int IniNearest(double[] map, double x)
        {
            int best = 0;
            for (int i = 1; i < map.Length; i++) if (Math.Abs(map[i] - x) < Math.Abs(map[best] - x)) best = i;
            return best;
        }

        /// <summary>Pantalles BAT 1 / BAT 2 amb L:INI_BATTERYn_CURR_VOLTAGE (88.8 amb la prova de llums).</summary>
        const string IniBat1V = "L:INI_BATTERY1_CURR_VOLTAGE", IniBat2V = "L:INI_BATTERY2_CURR_VOLTAGE";
        private void IniBatDisplays(panelAIR1000.A320OverheadControl ov, double[] v)
        {
            bool test = IniTest(_iniOv, v);
            // (Pere 2026-12-08) el v2 trunca a una decimal (28.39 → 28.3), no arrodoneix
            static string Volt(double x) => x < 0.5 ? "" : (Math.Floor(x * 10 + 1e-6) / 10).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            ov.SetDisplay("ELEC_BAT1_V", test ? "88.8" : Volt(IniG(_iniOv, v, IniBat1V)));
            // (2026-12-14) a l'MSFS 2024, la pantalla BAT 2 de la cabina mostra el valor de la bateria 1 (comprovat canviant cada variable)
            ov.SetDisplay("ELEC_BAT2_V", test ? "88.8" : Volt(IniG(_iniOv, v, _isMsfs2024 ? IniBat1V : IniBat2V)));
        }

        private void IniApplyMain(panelAIR1000.A320OverheadControl ov, double[] v)
        {
            var r = _iniMain;
            if (r.Idx.Count == 0) return;
            double G(string s) => IniG(r, v, s);
            bool test = IniTest(r, v), pw = IniEval(r, v, IniPw);
            foreach (var (id, e) in IniLights) ov.SetLight(id, (IniEval(r, v, e) || test) && IniEval(r, v, IniLightPw(id, e)));
            // FCU (velocitat: gestionada = la prefixada; Mach com a 0.78 o 78)
            bool managed = G("L:INI_managed_speed") > 0.5, mach = G("L:INI_Airspeed_is_mach") > 0.5, trk = G("L:INI_TRACK_FPA_STATE") > 0.5;
            double spd = managed ? G("L:INI_Preset_Dial") : G("L:INI_Airspeed_Dial");
            if (mach && spd > 2) spd /= 100.0;
            double vs = G("L:INI_vvi_dial"), fpa = G("L:INI_FPA_DIAL");
            ov.SetFcu(new panelAIR1000.FcuState(pw,
                spd, mach, G("L:INI_FCU_SPD_DASHED") > 0.5, managed,
                Math.Floor((trk ? G("L:INI_TRK_DIAL") : G("L:INI_HEADING_DIAL")) + 1e-6), G("L:INI_FCU_HDG_DASHED") > 0.5, G("L:INI_FCU_HDG_DOT") > 0.5, trk,
                G("L:INI_Altitude_Dial"), G("L:INI_FCU_ALT_DOT") > 0.5,
                vs, fpa, G("L:INI_FCU_VS_DASHED") > 0.5,
                Test: test));   // (el v2 mostra "-----" també en mode FPA)
            ov.SetKnobRing("MIP_FCU_ALT", G("L:INI_ALTITUDE_STATE") > 0.5);
            // QNH: XMLVAR_Baro1_Mode 0 QNH, 1 QFE, 2 / 3 STD → app 1 QNH, 2 QFE, 0 STD (3 = prova de llums)
            int bm = (int)Math.Round(G("L:XMLVAR_Baro1_Mode"));
            int am = bm == 0 ? 1 : bm == 1 ? 2 : 0;
            bool hpa = G("L:XMLVAR_Baro_Selector_HPA_1") > 0.5;
            ov.SetBaro(pw, test && pw ? 3 : am, hpa ? G("A:KOHLSMAN SETTING MB:1,millibars") : G("A:KOHLSMAN SETTING HG:1,inHg"), !hpa);
            _iniXpdrSim = XpdrText(G("A:TRANSPONDER CODE:1,Bco16")); _iniXpdrPw = pw && !test;
            ov.SetDisplay("PED_ATC_CODE", pw ? (test ? "8888" : IniXpdrShown()) : "");
            ov.SetFlaps((int)Math.Round(Math.Clamp(G("A:FLAPS HANDLE INDEX,Number"), 0, 4)));
            // (Pere 2026-12-08) ARM: només L:INI_SPOILERS_ARMED. A:SPOILERS ARMED es queda a 1 amb el v2 desarmat
            // (l'app mostrava sempre el coll blanc d'ARM)
            bool armed = G("L:INI_SPOILERS_ARMED") > 0.5;
            ov.SetSpeedBrake((float)Math.Clamp(G("A:SPOILERS HANDLE POSITION,percent") / 100.0, 0, 1), armed);
            // (2026-12-14) la palanca 3D del v2 va amb L:INI_GEAR_HANDLE_STATUS_ANIMATION (1 = avall), a l'instant; A:GEAR HANDLE POSITION
            // triga 5 s a canviar i, mentrestant, la palanca de l'app tornava enrere
            ov.SetGearLever(G("L:INI_GEAR_HANDLE_STATUS_ANIMATION") > 0.5);
            // (Pere 2026-12-08) RMP 1 / 2 del v2: ON / OFF (INI_RMPn_STATE), ràdio triada (INI_SELECTED_RADIO_x: 1 … 3 =
            // VHF1 … VHF3 → COM 1 … 3 de l'MSFS), HF1 / HF2 / AM (INI_COMM_x), VOR / ILS / ADF (INI_RMPn_x_STATE)
            static string F(double mhz) { long k = (long)Math.Round(mhz * 1000); return k <= 0 ? "" : $"{k / 1000}.{k % 1000:000}"; }
            for (int u = 1; u <= 2; u++)
            {
                string p = $"PED_RMP{u}", sd = u == 1 ? "CPT" : "FO";
                bool on = G($"L:INI_RMP{u}_STATE") > 0.5, lit = on && pw;
                int sel = IniRmpSel(u, G($"L:INI_SELECTED_RADIO_{sd}"));
                ov.SetPosition(p + "_ON_OFF", on ? 0 : 1);   // app 0 = ON (amunt)
                // (Pere 2026-12-08, captures del VC) pantalles:
                //  - VHF n: activa = A:COM ACTIVE FREQUENCY:n; reserva = L:INI_COMn_STBY_FREQUENCY (kHz) del v2 (la de l'MSFS no la
                //    fa servir). A la VHF3 la freqüència 0 és "dAtA", i el XFER la passa d'una pantalla a l'altra.
                //  - mode NAV amb VOR / LS / ADF: VOR = NAV 1 / 2 i L:INI_VORn_STBY_FREQUENCY (10 kHz), LS = NAV 3 i
                //    L:INI_ILS_STBY_FREQUENCY, ADF = ADF 1 / 2 i L:INI_ADFn_STBY_FREQUENCY (kHz, "420.0").
                static string Khz(double khz) => khz < 1 ? "dAtA" : F(khz / 1000.0);
                static string Nav(double mhz) => mhz < 1 ? "" : F(mhz);   // (VC: "117.050", 3 decimals)
                static string Adf(double khz) => khz < 1 ? "" : khz.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                string act, stby;
                bool navMode = G($"L:INI_{sd}_RADIO_MODE") > 0.5;
                if (navMode && G($"L:INI_COMM_ADF_{sd}") > 0.5) { act = Adf(G($"A:ADF ACTIVE FREQUENCY:{u},KHz")); stby = Adf(G($"L:INI_ADF{u}_STBY_FREQUENCY")); }
                else if (navMode && G($"L:INI_COMM_VOR_{sd}") > 0.5) { act = Nav(G($"A:NAV ACTIVE FREQUENCY:{u},MHz")); stby = Nav(G($"L:INI_VOR{u}_STBY_FREQUENCY") / 100.0); }
                else if (navMode && G($"L:INI_COMM_LS_{sd}") > 0.5) { act = Nav(G("A:NAV ACTIVE FREQUENCY:3,MHz")); stby = Nav(G("L:INI_ILS_STBY_FREQUENCY") / 100.0); }
                else
                {
                    if (sel == 3)
                    {
                        // (Pere 2026-12-09) a la VHF3 el swap del v2 no mou les freqüències: només canvia L:INI_COM3_VHF_ACTIVE.
                        // 1 = la freqüència (L:INI_COM3_STBY_FREQUENCY) a l'ACTIVE i "dAtA" (L:INI_COM3_FREQUENCY, 0) a la STBY;
                        // 0 = al revés (captures del VC: 130.830 / dAtA amb 1)
                        string fq = Khz(G("L:INI_COM3_STBY_FREQUENCY")), dt = Khz(G("L:INI_COM3_FREQUENCY"));
                        bool vAct = G("L:INI_COM3_VHF_ACTIVE") > 0.5;
                        act = vAct ? fq : dt; stby = vAct ? dt : fq;
                    }
                    else
                    {
                        act = F(G($"A:COM ACTIVE FREQUENCY:{sel},MHz"));
                        stby = Khz(G($"L:INI_COM{sel}_STBY_FREQUENCY"));
                        if (stby == "dAtA") stby = "";
                    }
                }
                // (2026-12-14, MSFS 2024, fotos del VC) amb VOR / ILS, cada ↔ passa la STBY a l'ACTIVE i commuta la finestra entre
                // freqüència i curs. El número del curs el v2 no el publica enlloc: guions (no s'inventa)
                if (_isMsfs2024 && navMode && G($"L:INI_COMM_ADF_{sd}") <= 0.5
                    && ((G($"L:INI_COMM_VOR_{sd}") > 0.5 && G($"L:INI_RMP{u}_VOR_STATE") < 0.5)
                     || (G($"L:INI_COMM_VOR_{sd}") <= 0.5 && G($"L:INI_COMM_LS_{sd}") > 0.5 && G($"L:INI_RMP{u}_ILS_STATE") < 0.5))) stby = "C----";
                _iniRmpNav[u - 1] = navMode;
                ov.SetDisplay(p + "_ACTIVE", lit ? (test ? "888.888" : act) : "");
                ov.SetDisplay(p + "_STBY", lit ? (test ? "888.888" : stby) : "");
                for (int n = 1; n <= 3; n++) ov.SetLight($"{p}_VHF{n}", lit && (sel == n || test));
                ov.SetLight(p + "_HF1", lit && (G($"L:INI_COMM_HF1_{sd}") > 0.5 || test));
                ov.SetLight(p + "_HF2", lit && (G($"L:INI_COMM_HF2_{sd}") > 0.5 || test));
                ov.SetLight(p + "_AM", lit && (G($"L:INI_COMM_AM_{sd}") > 0.5 || test));
                // SEL = INI_x_COM_SEL; NAV = INI_x_RADIO_MODE (mode NAV: només llavors VOR / LS / ADF fan res); VOR / LS / ADF = INI_COMM_x
                // Abans l'app llegia INI_RMPn_*_STATE, que el v2 no fa servir (regla d'or)
                // (Pere 2026-12-08) SEL com el VC: "(L:INI_x_COM_SEL, Bool) 1 ==" (només amb el valor 1; abans qualsevol valor > 0,5)
                ov.SetLight(p + "_SEL", lit && (Math.Round(G($"L:INI_{sd}_COM_SEL")) == 1 || test));
                ov.SetLight(p + "_NAV", lit && (G($"L:INI_{sd}_RADIO_MODE") > 0.5 || test));
                ov.SetLight(p + "_VOR", lit && (G($"L:INI_COMM_VOR_{sd}") > 0.5 || test));
                ov.SetLight(p + "_ILS", lit && (G($"L:INI_COMM_LS_{sd}") > 0.5 || test));
                ov.SetLight(p + "_BFO", lit && (G($"L:INI_COMM_ADF_{sd}") > 0.5 || test));   // (la tecla ADF del v2 és a la posició del BFO)
                _iniRmpSel[u - 1] = sel; _iniRmpOn[u - 1] = on;
            }
            // WXR del v2: LED verd de TURB / HZD (codi de la cabina: "(L:A320_WXR_SEL_HZD) ! (L:INI_WX_SYS_SWITCH) 1 != and
            // (L:INI_ANNLT_SWITCH) 0 == or": encès sense prémer i amb el WXR/PWS fora d'OFF, o amb la prova de llums) i ELEVN
            bool wxOn = Math.Round(G("L:INI_WX_SYS_SWITCH")) != 1;
            ov.SetLight("PED_WX2_TURB", pw && ((G("L:A320_WXR_SEL_TURB") < 0.5 && wxOn) || test));
            ov.SetLight("PED_WX2_HZD", pw && ((G("L:A320_WXR_SEL_HZD") < 0.5 && wxOn) || test));
            ov.SetPosition("PED_WX2_ELEVN_CPT", (int)Math.Round(G("L:__KNOB_WER_CPT_ELEVN") * 10) % 360);   // (1 per clic = 10° del VC)
            ov.SetPosition("PED_WX2_ELEVN_FO", (int)Math.Round(G("L:__KNOB_WER_FO_ELEVN") * 10) % 360);
            IniApplyAcp(ov, G, pw, test);
            // (Pere 2026-12-08) GRAVITY GEAR: al v2 no fa res, ni des del VC → a l'app sense funció (ni ordres ni lectures):
            // la maneta sempre guardada i quieta (OhGravityGear no respon al tacte amb OvhdSim 4)
            ov.SetPosition("PED_GRAVITY_CRANK", 0);
        }
        private readonly int[] _iniRmpSel = { 1, 2 };
        private readonly bool[] _iniRmpOn = { true, true };
        private readonly bool[] _iniRmpNav = { false, false };   // (mode NAV: el ↔ és de la ràdio de navegació, no de la VHF triada)
        /// <summary>Ràdio triada a l'RMP del v2 (1 … 3); si no n'hi ha cap de vàlida, la del seu costat.</summary>
        static int IniRmpSel(int u, double v) { int s = (int)Math.Round(v); return s is >= 1 and <= 3 ? s : u; }

        /// <summary>Trim de profunditat i del timó, indicador de frens i rellotge (lectura ràpida).</summary>
        private double _iniTrimNow = double.NaN;
        /// <summary>Graus del trim del v2 per grau del de l'MSFS (ELEVATOR TRIM POSITION).</summary>
        private const double IniTrimK = 2.5;
        private void ApplyIniFast()
        {
            var ov = _a320Overhead;
            if (ov == null || _iniFast.V is not double[] v || !IsA320Ini() || (_xp != null && _xp.A320Loaded)) return;
            // (Pere 2026-12-08) el trim que es veu al v2 és el del seu indicador (L:INI_TRIM_WHEEL_INDICATOR), que segueix
            // a la velocitat del motor de trim el de l'MSFS multiplicat per 2,5 (comprovat: MSFS 5,4° = 13,5° UP, MSFS -1,6°
            // = 4 DN). Escala de l'indicador (comprovada als 3 punts): 0 = 4 DN, 50 = 0°, 100 = 13,5° UP.
            double ind = v[19];
            double trim = double.IsNaN(ind) ? v[0] * IniTrimK : ind >= 50 ? (ind - 50) / 50 * 13.5 : (ind - 50) / 50 * 4.0;
            _iniTrimNow = v[0] * IniTrimK;   // (ordres: el valor ordenat, que l'MSFS posa a l'instant)
            ov.SetTrim((float)trim);
            bool pw = _iniMain.V is double[] mv && IniEval(_iniMain, mv, IniPw);
            bool test = pw && Math.Abs(v[7]) < 0.5;
            ov.SetDisplay("PED_RUD_TRIM_DISP", !pw ? "" : test ? "888.8" : IniRudText(v[2] / 100));
            ov.SetBrakeGauge((float)v[3], (float)v[4], (float)v[5]);
            int s = (int)Math.Floor(Math.Max(0, v[6])) % 86400;
            // la data es veu mentre DATE està premut
            string utc = v[11] > 0.5 ? $"{(int)v[8]:00}:{(int)v[9]:00}:{(int)v[10] % 100:00}" : $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
            var (chr, et) = IniClockCount(v[16], v[12] > 0.5, v[13] > 0.5, v[14] > 0.5, (int)Math.Round(v[15]));
            ov.SetClock(pw ? chr : "", pw ? utc : "", pw ? et : "");
            ov.SetThrottle(IniLeverPos(v[17]), IniLeverPos(v[18]));
            // ISIS (A320IsisV2.cs). PROVISIONAL, sense comprovar amb el VC: signes de cabrejada / inclinació de l'MSFS (positiu =
            // morro avall / ala esquerra avall), alineació = INI_ISIS_TIMER < 90 s, STD = 29,92 inHg exactes, LS amb el NAV 3.
            // (2026-12-14) A l'MSFS 2024 l'STD del v2 deixa 1013,25037 hPa; girant el pom s'hi passa per 1013,25000, que no és STD
            double tmr = v[27];
            ov.SetIsisV2(new panelAIR1000.IsisData(pw, -v[20], -v[21], v[22], v[23], v[24], Math.Abs(v[24] - 1013.2424) < 0.004 || Math.Abs(v[24] - 1013.2503662) < 0.0002, v[26], v[25],
                tmr >= 0 && tmr < 90 ? (int)Math.Ceiling(90 - tmr) : -1, v[28] > 0.5, v[30] > 0.5, v[31] / 127.0 * 2, v[32] > 0.5, v[33] / 119.0 * 2, v[29] > 0.5));
        }

        /// <summary>
        /// Posició de la palanca del v2 (XMLVAR_ThrottleNPosition: 0 REV FULL, 1 ralentí, 2 CL, 3 FLX MCT, 4 TO GA, contínua
        /// entre detents) a l'escala de l'app (-1 REV FULL, 0 ralentí, 0.58 CL, 0.8 FLX MCT, 1 TO GA).
        /// </summary>
        static float IniLeverPos(double p)
        {
            if (double.IsNaN(p)) return 0;
            p = Math.Clamp(p, 0, 4);
            double r = p <= 1 ? p - 1 : p <= 2 ? (p - 1) * 0.58 : p <= 3 ? 0.58 + (p - 2) * 0.22 : 0.8 + (p - 3) * 0.2;
            return (float)r;
        }

        /// <summary>
        /// (Pere 2026-12-08) CHR i ET: el v2 no publica els temps, així que els compta l'app amb el temps del simulador.
        /// CHR: cada prem de CHR engega / atura (també els de la cabina virtual: L:INI_CHR_START_COMMAND queda a 1 uns
        /// 200 ms), RST el posa en blanc. ET: corre mentre L:INI_ET_RUNNING del v2 és 1, RST (selector a 2) el posa en blanc.
        /// Cada cop que en comença a comptar un, rètol de 5 s a sobre del rellotge.
        /// </summary>
        private double _iniChrAcc, _iniChrFrom = double.NaN, _iniEtAcc, _iniEtFrom = double.NaN;
        private bool _iniChrShown, _iniEtShown, _iniChrBtn, _iniRstBtn;
        private (string chr, string et) IniClockCount(double t, bool chrBtn, bool rstBtn, bool etRun, int runState)
        {
            bool note = false;
            if (chrBtn && !_iniChrBtn)
            {
                if (!double.IsNaN(_iniChrFrom)) { _iniChrAcc += t - _iniChrFrom; _iniChrFrom = double.NaN; }
                else { _iniChrFrom = t; _iniChrShown = note = true; }
            }
            if (rstBtn && !_iniRstBtn) { _iniChrAcc = 0; _iniChrFrom = double.NaN; _iniChrShown = false; }
            _iniChrBtn = chrBtn; _iniRstBtn = rstBtn;
            if (runState == 2) { _iniEtAcc = 0; _iniEtFrom = double.NaN; _iniEtShown = false; }
            else if (etRun && double.IsNaN(_iniEtFrom)) { _iniEtFrom = t; _iniEtShown = note = true; }
            else if (!etRun && !double.IsNaN(_iniEtFrom)) { _iniEtAcc += t - _iniEtFrom; _iniEtFrom = double.NaN; }
            if (note) _a320Overhead?.ShowNote("MIP_CLK_NOTE", "Estimated timer\nmay differ from\naircraft clock");
            int cs = (int)Math.Max(0, _iniChrAcc + (double.IsNaN(_iniChrFrom) ? 0 : t - _iniChrFrom));
            int es = (int)Math.Max(0, _iniEtAcc + (double.IsNaN(_iniEtFrom) ? 0 : t - _iniEtFrom));
            return (_iniChrShown ? $"{Math.Min(99, cs / 60):00}:{cs % 60:00}" : "",
                    _iniEtShown ? $"{Math.Min(99, es / 3600):00}:{es / 60 % 60:00}" : "");
        }

        // ── ordres ──
        /// <summary>L'RPN genèric és una sola bústia que el simulador llegeix un cop per fotograma: cua, un cada 35 ms.</summary>
        private readonly Queue<string> _iniQ = new();
        private int _iniFlapTok;
        /// <summary>
        /// FLAPS del v2: posició a posició, com la palanca de la cabina. (2026-12-14, mesurat a l'MSFS 2024) si la palanca salta
        /// de 3 a 1 de cop, els flaps de l'avió es queden encallats a 20°; amb una parada curta a 2 baixen bé.
        /// </summary>
        private void IniFlapsTo(int target, int tok, int? from)
        {
            if (tok != _iniFlapTok || !IsA320Ini()) return;   // (hi ha una ordre més nova)
            int cur = from ?? (_iniMain.V is double[] v && _iniMain.Idx.TryGetValue("A:FLAPS HANDLE INDEX,Number", out int i) && i < v.Length
                ? (int)Math.Round(Math.Clamp(v[i], 0, 4)) : target);
            int next = cur + Math.Sign(target - cur);
            IniSend(next switch { 0 => "(>K:FLAPS_UP)", 1 => "(>K:FLAPS_1)", 2 => "(>K:FLAPS_2)", 3 => "(>K:FLAPS_3)", _ => "(>K:FLAPS_DOWN)" });
            if (next != target)
                Task.Delay(500).ContinueWith(_ => { try { BeginInvoke(new Action(() => IniFlapsTo(target, tok, next))); } catch { } });
        }

        private System.Windows.Forms.Timer? _iniQT;
        private DateTime _iniLast;
        private void IniSend(string rpn)
        {
            if (_iniQ.Count == 0 && (DateTime.UtcNow - _iniLast).TotalMilliseconds >= 35) { _iniLast = DateTime.UtcNow; SendGenericRpn(rpn); return; }
            _iniQ.Enqueue(rpn);
            if (_iniQT == null)
            {
                _iniQT = new System.Windows.Forms.Timer { Interval = 35 };
                _iniQT.Tick += (_, _) =>
                {
                    if (_iniQ.Count == 0) { _iniQT!.Stop(); return; }
                    _iniLast = DateTime.UtcNow;
                    SendGenericRpn(_iniQ.Dequeue());
                };
            }
            if (!_iniQT.Enabled) _iniQT.Start();
        }
        private void IniSendLater(string rpn, int ms) =>
            Task.Delay(ms).ContinueWith(_ => { try { BeginInvoke(new Action(() => IniSend(rpn))); } catch { } });

        /// <summary>Ordre del panell cap a l'A320neo v2 (sempre gestionada: les que no té no fan res).</summary>
        private void TrySendIni(string id, string cmd)
        {
            if (simconnect == null) return;
            IniRefreshSoon();
            if (Diag.On && !cmd.StartsWith("DELTA:")) try { System.IO.File.AppendAllText("ini_cmd_log.txt", $"{DateTime.Now:HH:mm:ss.f} {id} {cmd}\r\n"); } catch { }   // (diagnosi; sense la roda del trim)
            foreach (var c in IniCmds)
                if (c.id == id && c.cmd == cmd)
                {
                    IniSend(c.press);
                    if (c.release is string rel) IniSendLater(rel, 150);
                    return;
                }
            // MCDU
            if (id.StartsWith("PED_MCDU") && id.Length > 10 && id[9] == '_' && cmd == "PUSH")
            {
                if (IniMcduKeys.TryGetValue(id[10..], out var k))
                {
                    IniMcduProbe(id[8] - '0');   // (quina pop-out canvia: és la d'aquesta MCDU)
                    IniSend($"1 (>L:INI_MCDU{id[8]}_{k})");
                }
                return;
            }
            // ATC: tecles del codi i CLR
            if (id.StartsWith("PED_ATC_KEY_") && cmd == "PUSH")
            {
                string k = id[12..];
                if (k.Length == 1 && char.IsDigit(k[0])) IniSend(I1($"INI_TCAS_{k}_COMMAND"));
                else if (k == "CLR") IniSend(I1("INI_TCAS_CLR_COMMAND"));
                IniXpdrKey(k);
                return;
            }
            if (id.StartsWith("PED_RMP")) { IniRmp(id, cmd); return; }
            if (id.StartsWith("PED_ACP") || id.StartsWith("ACP_")) { IniAcp(id, cmd); return; }
            // (Pere 2026-12-08) VIDEO de la porta: com el VC (CKCPT_DOOR_VIDEO_PEDESTAL, sense llum)
            if (id == "PED_COCKPIT_DOOR_VIDEO" && cmd == "PUSH") { IniSend("(L:INI_ECAM_VIDEO_STATE) ! (>L:INI_ECAM_VIDEO_STATE)"); return; }
            if (id.StartsWith("PED_GRAVITY")) return;   // (Pere 2026-12-08: el GRAVITY GEAR del v2 no fa res, ni des del VC: sense funció)
            // WXR del v2: TURB / HZD (codi de la cabina: "(L:A320_WXR_SEL_HZD) ! (>L:A320_WXR_SEL_HZD)") i ELEVN (Inc / Dec)
            if (id is "PED_WX2_TURB" or "PED_WX2_HZD" && cmd == "PUSH") { string v = "A320_WXR_SEL_" + id[8..]; IniSend($"(L:{v}) ! (>L:{v})"); return; }
            if (id is "PED_WX2_ELEVN_CPT" or "PED_WX2_ELEVN_FO" && cmd is "INC" or "DEC")
            {
                // pom decoratiu: un clic = el mateix esdeveniment que la cabina (a l'MSFS 2024 s'executa des de l'app; al 2020 no feia
                // res). L'app gira quan el v2 compta el clic a L:__KNOB_WER_x_ELEVN (regla d'or)
                IniSend($"1 (>B:INSTRUMENT_WER_{(id.EndsWith("_FO") ? "FO" : "CPT")}_ELEVN_{(cmd == "INC" ? "Inc" : "Dec")})");
                return;
            }
            // (2026-12-14) porta, MSFS 2024: la palanca del VC només es mou amb l'esdeveniment B: i la molla la torna al cap de ~0,3 s:
            // mentre el dit l'aguanta es repeteix. Al 2020, només la L-var (taula)
            if (_isMsfs2024 && id == "PED_COCKPIT_DOOR_SW" && (cmd is "POS:0" or "POS:1" or "POS:2"))
            {
                string door = $"{cmd[4]} (>B:INSTRUMENT_CKCPT_DOOR_SWITCH_IE_ID_Set) {cmd[4]} (>L:INI_COCKPIT_DOOR_LOCK_SWITCH)";
                _iniHoldTimer?.Stop(); _iniHoldTimer?.Dispose(); _iniHoldTimer = null;
                IniSend(door);
                if (cmd != "POS:1")
                {
                    _iniHoldTimer = new System.Windows.Forms.Timer { Interval = 30 };
                    _iniHoldTimer.Tick += (_, _) => { if (_iniQ.Count == 0) IniSend(door); };   // (sense acumular ordres a la cua)
                    _iniHoldTimer.Start();
                }
                return;
            }
            // FLAPS: posició 0 … 4
            if (id == "PED_FLAPS")
            {
                if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int fp)) IniFlapsTo(Math.Clamp(fp, 0, 4), ++_iniFlapTok, null);
                return;
            }
            // SPEED BRAKE: posició (0 … 1) i armar / desarmar
            if (id == "PED_SPEEDBRAKE")
            {
                var ic = System.Globalization.CultureInfo.InvariantCulture;
                if (cmd.StartsWith("POS:") && float.TryParse(cmd.AsSpan(4), System.Globalization.NumberStyles.Float, ic, out float sp))
                    IniSend($"{(int)Math.Round(Math.Clamp(sp, 0f, 1f) * 16384)} (>K:SPOILERS_SET)");
                else if (cmd == "ARM") IniSend("1 (>K:SPOILERS_ARM_SET) 1 (>L:INI_SPOILERS_ARMED)");
                else if (cmd == "DISARM") IniSend("0 (>K:SPOILERS_ARM_SET) 0 (>L:INI_SPOILERS_ARMED)");
                return;
            }
            if (id == "PED_TRIM") { IniTrimCmd(cmd); return; }
            if (id == "MIP_THROTTLE") { IniThrottleCmd(cmd); return; }
            if (id == "PED_RUD_TRIM" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int rp)) { IniRudTrim(rp); return; }
            TrySendIniTable(id, cmd);
            // RUN del rellotge (ET): sovint el v2 torna el selector a STP tot sol el primer cop (també a la cabina virtual:
            // calia girar-lo dues vegades). Si al cap de 0,7 s no és a RUN, l'app ho torna a demanar una vegada.
            if (id == "MIP_CLK_RUN" && cmd == "POS:0")
                Task.Delay(700).ContinueWith(_ => { try { BeginInvoke(new Action(() =>
                {
                    if (IsA320Ini() && _iniFast.V is double[] fv && fv.Length > 15 && Math.Round(fv[15]) != 0) TrySendIniTable(id, cmd);
                })); } catch { } });
        }

        /// <summary>
        /// (Pere 2026-12-08) MCDU del v2: el v2 no publica el text de la MCDU. La pop-out de cada MCDU (la reconeix
        /// PlaceFenixScreens) queda amagada darrere de l'app, a dalt a l'esquerra (on no hi ha cap forat) i per sota de les
        /// altres pop-out; l'app en copia la imatge (StartIniMcduCapture) i la dibuixa a la seva pantalla de MCDU (pedestal i
        /// mòdul MCDU). Sense forats: res no es baralla amb les altres finestres. (Abans: forat a la MCDU, amb pampallugues.)
        /// </summary>
        private void IniPlaceMcdus()
        {
            var ov = _a320Overhead;
            if (ov == null) return;
            ov.PedMcduPopoutMask = 0;   // (cap forat de MCDU)
            if (!IsA320Ini()) { _iniMcduWin[0] = _iniMcduWin[1] = IntPtr.Zero; return; }
            var mcdus = new HashSet<IntPtr>();
            var win = new IntPtr[2];
            foreach (var kv in _fxSlots)
            {
                int side = kv.Value == FxMcduSlot ? 0 : kv.Value == FxMcdu2Slot ? 1 : -1;
                if (side < 0) continue;
                mcdus.Add(kv.Key);
                win[side] = kv.Key;
            }
            _iniMcduWin[0] = win[0]; _iniMcduWin[1] = win[1];
            // totes les pop-out del v2 sempre darrere de l'app (en clicar el simulador, aquest les puja per sobre) i les
            // altres per sobre de les MCDU (una MCDU no s'ha de veure mai pel forat d'una altra pantalla)
            foreach (var kv in _fxSlots)
                if (!mcdus.Contains(kv.Key)) try { XPlaneWindows.KeepBehind(kv.Key, this.Handle, mcdus); } catch { }
            // lloc amagat: a dalt a l'esquerra de l'app (franja fosca de sobre del glareshield), l'una al costat de l'altra;
            // alçada un 30% de la de l'app (a 4K, 600 px) perquè la imatge es llegeixi bé
            var o = this.PointToScreen(System.Drawing.Point.Empty);
            int h = Math.Max(200, Math.Min(600, (int)(this.ClientSize.Height * 0.30)));
            int w = (int)Math.Round(h * IniMcduAspect);
            for (int side = 0; side < 2; side++)
            {
                if (win[side] == IntPtr.Zero) continue;
                var r = new System.Drawing.Rectangle(o.X + side * (w + 10), o.Y, w, h);
                try
                {
                    if (!XPlaneWindows.IsAt(win[side], r)) XPlaneWindows.Place(win[side], r, this.Handle);
                    // (Place la posa just darrere de l'app: les altres hi tornen a passar per sobre a la volta següent)
                }
                catch { }
            }
            StartIniMcduCapture();
        }
        /// <summary>Proporció amplada / alçada del vidre de la MCDU (PedMcdu1Glass: 340 × 295).</summary>
        private const double IniMcduAspect = 340.0 / 295.0;
        /// <summary>Finestres pop-out de les MCDU del v2 (0 esquerra, 1 dreta); les llegeix el fil de còpia.</summary>
        private readonly IntPtr[] _iniMcduWin = new IntPtr[2];
        private bool _iniMcduCapRunning;

        /// <summary>
        /// Fil de còpia de les MCDU del v2: cada 120 ms, si alguna pantalla de MCDU de l'app és a la vista, copia la imatge
        /// de cada pop-out i, si ha canviat, la passa a l'app. Sense pop-out, la pantalla torna a quedar buida.
        /// </summary>
        private void StartIniMcduCapture()
        {
            if (_iniMcduCapRunning) return;
            _iniMcduCapRunning = true;
            var th = new System.Threading.Thread(() =>
            {
                var last = new ulong[2];
                var seen = new Dictionary<IntPtr, (byte[] px, ulong hash)>();   // darrera imatge diferent de cada pop-out
                while (!IsDisposed)
                {
                    try
                    {
                        bool onScreen = _a320Overhead?.McduOnScreen == true;
                        for (int side = 0; side < 2; side++)
                        {
                            IntPtr h = _iniMcduWin[side];
                            System.Drawing.Bitmap? bmp = null;
                            ulong hash = 0;
                            if (h != IntPtr.Zero && onScreen)
                            {
                                bmp = XPlaneWindows.Capture(h);
                                if (bmp == null) continue;   // (simulador ocupat: es torna a provar)
                                hash = StableHash(seen, h, bmp);
                                lock (_iniWinHash) _iniWinHash[h] = hash;
                            }
                            if (h != IntPtr.Zero && !onScreen) continue;   // (no es veu: es deixa la darrera imatge)
                            if (hash == last[side]) { bmp?.Dispose(); continue; }
                            last[side] = hash;
                            int unit = side + 1;
                            var b = bmp;
                            try { BeginInvoke(new Action(() => { if (_a320Overhead != null) _a320Overhead.SetMcduImage(unit, b); else b?.Dispose(); })); }
                            catch { b?.Dispose(); }
                        }
                        IniMcduProbeCheck();
                    }
                    catch { }
                    System.Threading.Thread.Sleep(120);
                }
            }) { IsBackground = true, Name = "IniMcduCapture", Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
        }

        // ── quina pop-out és de cada MCDU (Pere 2026-12-08: les MCDU sortien invertides) ──
        // Les dues pop-out es diuen igual ("WASMINSTRUMENT"): no se sap quina és la del capità. En prémer una tecla d'una MCDU
        // a l'app, la pop-out que canvia (i només ella) és la d'aquella MCDU; si estava assignada a l'altra, dues tecles
        // seguides que ho diuen (per no equivocar-se amb una pàgina que es refresca sola) intercanvien les dues.
        private readonly Dictionary<IntPtr, ulong> _iniWinHash = new();
        private volatile Tuple<int, DateTime, Dictionary<IntPtr, ulong>>? _iniProbe;
        private int _iniSwapVotes;
        private void IniMcduProbe(int unit)
        {
            if (unit is not (1 or 2)) return;
            Dictionary<IntPtr, ulong> snap;
            lock (_iniWinHash) snap = new Dictionary<IntPtr, ulong>(_iniWinHash);
            _iniProbe = Tuple.Create(unit, DateTime.UtcNow, snap);
        }
        /// <summary>(fil de còpia) Mira si, després d'una tecla, ha canviat una sola pop-out de MCDU.</summary>
        private void IniMcduProbeCheck()
        {
            var pr = _iniProbe;
            if (pr == null) return;
            double t = (DateTime.UtcNow - pr.Item2).TotalSeconds;
            if (t < 0.25) return;
            var changed = new List<IntPtr>();
            lock (_iniWinHash)
                foreach (var h in _iniMcduWin)
                    if (h != IntPtr.Zero && pr.Item3.TryGetValue(h, out var before) && _iniWinHash.TryGetValue(h, out var now) && now != before)
                        changed.Add(h);
            if (changed.Count == 1)
            {
                _iniProbe = null;
                var win = changed[0]; int unit = pr.Item1;
                try { BeginInvoke(new Action(() => IniAssignMcdu(win, unit))); } catch { }
            }
            else if (changed.Count > 1 || t > 1.5) _iniProbe = null;   // (totes dues o cap: no diu res)
        }
        /// <summary>La pop-out <paramref name="win"/> és la de la MCDU <paramref name="unit"/> (1 capità, 2 primer oficial).</summary>
        private void IniAssignMcdu(IntPtr win, int unit)
        {
            if (!IsA320Ini() || !_fxSlots.TryGetValue(win, out int cur)) return;
            int want = unit == 1 ? FxMcduSlot : FxMcdu2Slot;
            if (cur != FxMcduSlot && cur != FxMcdu2Slot) return;
            if (cur == want) { _iniSwapVotes = 0; return; }
            if (++_iniSwapVotes < 2) return;
            _iniSwapVotes = 0;
            IntPtr other = IntPtr.Zero;
            foreach (var kv in _fxSlots) if (kv.Value == want && kv.Key != win) other = kv.Key;
            if (other != IntPtr.Zero) _fxSlots[other] = cur;
            _fxSlots[win] = want;
            if (Diag.On) try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[A320 v2 {DateTime.Now:HH:mm:ss}] MCDU {unit}: pop-out canviada de costat"); } catch { }
            IniPlaceMcdus();
        }

        /// <summary>
        /// Empremta de la imatge d'una pop-out sense comptar el soroll. (2026-12-14) A l'MSFS 2024 alguns píxels ballen ±1 de
        /// color a cada fotograma: totes dues MCDU semblaven canviar sempre i no se sabia quina és de cada costat. Si cap color
        /// no es mou més de 12, la imatge és la mateixa d'abans.
        /// </summary>
        private static ulong StableHash(Dictionary<IntPtr, (byte[] px, ulong hash)> seen, IntPtr h, System.Drawing.Bitmap b)
        {
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var px = new byte[Math.Abs(d.Stride) * d.Height];
            try { Marshal.Copy(d.Scan0, px, 0, px.Length); } finally { b.UnlockBits(d); }
            if (seen.TryGetValue(h, out var old) && old.px.Length == px.Length)
            {
                bool same = true;
                for (int i = 0; i < px.Length; i++)
                    if (Math.Abs(px[i] - old.px[i]) > 12) { same = false; break; }
                if (same) return old.hash;
            }
            ulong hash = ImageHash(b);
            seen[h] = (px, hash);
            return hash;
        }

        /// <summary>Empremta del contingut d'una imatge (per no tornar a dibuixar la MCDU si no ha canviat).</summary>
        private static ulong ImageHash(System.Drawing.Bitmap b)
        {
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int n = Math.Abs(d.Stride) * d.Height / 8;
                var buf = new long[n];
                Marshal.Copy(d.Scan0, buf, 0, n);
                ulong hh = 1469598103934665603UL ^ (ulong)(b.Width * 31 + b.Height);
                foreach (long v in buf) hh = (hh ^ (ulong)v) * 1099511628211UL;
                return hh == 0 ? 1 : hh;
            }
            finally { b.UnlockBits(d); }
        }

        // ── XPDR (Pere 2026-12-08): el v2 només publica el codi (A:TRANSPONDER CODE) quan en té 4 xifres; mentre s'escriu, la
        // pantalla de l'app imita la del VC: cada CLR esborra una xifra començant per la dreta (dos CLR seguits: tot), les xifres
        // omplen els buits d'esquerra a dreta. Quan el v2 dona un codi nou, o 2 s després de completar-lo, o 6 s després de la
        // darrera tecla (el v2 completa el codi sol al cap de 4-5 s), torna a manar el v2.
        private string _iniXpdrSim = "", _iniXpdrBase = ""; private char[]? _iniXpdrBuf; private bool _iniXpdrPw;
        private readonly System.Diagnostics.Stopwatch _iniXpdrT = new();
        private void IniXpdrKey(string k)
        {
            bool quick = _iniXpdrT.IsRunning && _iniXpdrT.ElapsedMilliseconds < 600;
            if (_iniXpdrBuf == null) { _iniXpdrBase = _iniXpdrSim; _iniXpdrBuf = (_iniXpdrSim.Length == 4 ? _iniXpdrSim : "    ").ToCharArray(); quick = false; }
            var b = _iniXpdrBuf;
            if (k == "CLR")
            {
                if (quick) Array.Fill(b, ' ');
                else { int i = Array.FindLastIndex(b, ch => ch != ' '); if (i >= 0) b[i] = ' '; }
            }
            else if (k.Length == 1 && char.IsDigit(k[0]))
            {
                int i = Array.IndexOf(b, ' ');
                if (i < 0) { Array.Fill(b, ' '); i = 0; }   // (codi sencer: una xifra en comença un de nou)
                b[i] = k[0];
            }
            _iniXpdrT.Restart();
            if (_iniXpdrPw) _a320Overhead?.SetDisplay("PED_ATC_CODE", IniXpdrShown());
        }
        private string IniXpdrShown()
        {
            if (_iniXpdrBuf == null) return _iniXpdrSim;
            bool full = Array.IndexOf(_iniXpdrBuf, ' ') < 0;
            long ms = _iniXpdrT.ElapsedMilliseconds;
            if (_iniXpdrSim != _iniXpdrBase || ms > (full ? 2000 : 6000)) { _iniXpdrBuf = null; return _iniXpdrSim; }
            return new string(_iniXpdrBuf);
        }

        private void IniRmp(string id, string cmd)
        {
            int u = id.StartsWith("PED_RMP1") ? 1 : id.StartsWith("PED_RMP2") ? 2 : 0;
            if (u == 0) return;
            // (Pere 2026-12-08) com les tecles de la cabina del v2 (només amb l'RMP encès: "(L:INI_RMP1_STATE) 1 == if{ … }")
            string key = id.Length > 9 ? id[9..] : "", sd = u == 1 ? "CPT" : "FO";
            int sel = _iniRmpSel[u - 1];
            string c = sel == 1 ? "COM" : $"COM{sel}";   // (el rotatiu i el XFER van a la ràdio triada)
            string onIf(string body) => $"(L:INI_RMP{u}_STATE) 1 == if{{ {body} }}";
            switch (key)
            {
                case "TUNING_KNOB":
                {
                    // (Pere 2026-12-08) com el pom del VC (INI_RADIO_KNOB_OUTER / INNER_TEMPLATE): el v2 tria la ràdio i guarda la
                    // reserva ell mateix (L:INI_COMn_STBY_FREQUENCY); amb K:COMn_RADIO_* només canviava la de l'MSFS, que no mostra
                    string part = cmd.EndsWith("_FINE") ? "INNER" : "OUTER", dir = cmd.StartsWith("INC") ? "CLOCKWISE" : "ANTICLOCKWISE";
                    IniSend($"1 (>L:INI_RMP_COM{u}_STBY_{part}_KNOB_TURNED_{dir})");
                    break;
                }
                case "XFER" when cmd == "PUSH":
                    // la tecla del v2 (RADIO_x_SEL_TRANS) només escriu INI_x_VHF_TRANSFER_SWITCH_COMMAND (el v2 fa el canvi);
                    // abans l'app hi afegia el K:COMn_RADIO_SWAP de l'MSFS
                    // (Pere 2026-12-09) a la VHF3 el swap del v2 només canvia L:INI_COM3_VHF_ACTIVE (l'ordre de transferència no hi fa res)
                    // (2026-12-14) en mode NAV, sempre l'ordre de transferència: amb la VHF3 triada, el ↔ de l'app no feia res a l'ILS / VOR
                    if (sel == 3 && !_iniRmpNav[u - 1]) IniSend("(L:INI_COM3_VHF_ACTIVE) ! (>L:INI_COM3_VHF_ACTIVE)");
                    else IniSend($"1 (>L:INI_{sd}_VHF_TRANSFER_SWITCH_COMMAND)");
                    break;
                case "VHF1" or "VHF2" or "VHF3" when cmd == "PUSH":
                    IniSend(onIf($"{key[3]} (>L:INI_SELECTED_RADIO_{sd})"));
                    break;
                case "HF1" or "HF2" or "AM" when cmd == "PUSH":
                    IniSend(onIf($"(L:INI_COMM_{key}_{sd}) ! (>L:INI_COMM_{key}_{sd})"));
                    break;
                case "ON_OFF" when cmd.StartsWith("POS:"):
                    IniSend($"{(cmd == "POS:0" ? 1 : 0)} (>L:INI_RMP{u}_STATE)");   // (app 0 = ON)
                    break;
                // (XML del v2, Pere 2026-12-08) NAV / VOR / LS / ADF escriuen una ordre i el v2 encén la llum (INI_COMM_x_<costat>):
                // "1 (>L:INI_COMM_NAV_CPT_COMMAND)", "1 (>L:INI_COMM_VOR_CPT_COMMAND)", … (la tecla ADF del v2 és a la posició del BFO)
                case "NAV" or "VOR" or "ILS" or "BFO" when cmd == "PUSH":
                    IniSend($"1 (>L:INI_COMM_{key switch { "ILS" => "LS", "BFO" => "ADF", _ => key }}_{sd}_COMMAND)");
                    break;
                case "NAV_GUARD":
                    TrySendIniTable(id, cmd);   // (tapa: L:__RADIO_x_SEL_STBY_NAV_GUARD_State)
                    break;
            }
        }

        // ── palanques de gas des de l'app ("BOTH:v", "LEFT:v", "RIGHT:v"; v a l'escala de l'app: -1 REV FULL … 1 TO GA) ──
        // (Pere 2026-12-08, comprovat amb els motors parats) K:THROTTLEn_AXIS_SET_EX1 posa la palanca del v2 a l'instant:
        // -8192 ralentí (i tot el que hi ha per sota: l'eix no fa reversa), 0 CL, 8192 FLX MCT, 16384 TO GA, gairebé lineal
        // entremig. La reversa (posició 0..1 de XMLVAR_ThrottleNPosition) només amb K:THROTTLE(n)_DECR: 0,025 per pas,
        // comptats des del fons de la zona de ralentí (eix -16384; des de -8192 els 10 primers passos no fan res).
        // Cada ordre és absoluta (eix + passos des del ralentí), mai relativa: si el simulador en perd una, la següent ho
        // arregla (abans, amb passos relatius, la palanca es quedava curta: FULL ordenat i 0,25 al v2).
        // Amb un quadrant de gas físic connectat, el v2 torna la palanca a la del quadrant.
        private readonly double[] _iniThrSent = { double.NaN, double.NaN };   // darrera posició enviada (0..4)
        private void IniThrottleCmd(string cmd)
        {
            int c = cmd.IndexOf(':');
            if (c < 0 || !float.TryParse(cmd.AsSpan(c + 1), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float a)) return;
            string which = cmd[..c];
            a = Math.Clamp(a, -1f, 1f);
            // escala de l'app → posició del v2 (inversa d'IniLeverPos)
            double p = a < 0 ? 1 + a : a <= 0.58 ? 1 + a / 0.58 : a <= 0.8 ? 2 + (a - 0.58) / 0.22 : 3 + (a - 0.8) / 0.2;
            bool[] on = { which != "RIGHT", which != "LEFT" };
            if (!on[0] && !on[1]) return;
            var rpn = new System.Text.StringBuilder();
            if (p >= 1)
            {
                int axis = (int)Math.Round(Math.Clamp((p - 2) * 8192, -8192, 16384));
                for (int e = 0; e < 2; e++) if (on[e]) rpn.Append($"{axis} (>K:THROTTLE{e + 1}_AXIS_SET_EX1) ");
            }
            else
            {
                int steps = Math.Clamp((int)Math.Round((1 - p) / 0.025), 0, 40);
                for (int e = 0; e < 2; e++) if (on[e]) rpn.Append($"-16384 (>K:THROTTLE{e + 1}_AXIS_SET_EX1) ");
                // les dues: THROTTLE_DECR (tots els motors, més curt: cap a la bústia de 1023 caràcters)
                string k = on[0] && on[1] ? "(>K:THROTTLE_DECR) " : $"(>K:THROTTLE{(on[0] ? 1 : 2)}_DECR) ";
                for (int i = 0; i < steps; i++) rpn.Append(k);
            }
            SendGenericRpn(rpn.ToString().TrimEnd());
            for (int e = 0; e < 2; e++) if (on[e]) _iniThrSent[e] = p;
            _iniThrCmdAt = DateTime.UtcNow;
        }
        private DateTime _iniThrCmdAt;

        // trim de profunditat: com el FBW (BEGIN / DELTA), però amb ELEVATOR_TRIM_SET i els límits apresos de la lectura
        private float? _iniTrimTarget;
        private double _iniTrimBase, _iniTrimUp = 13.5, _iniTrimDn = 13.5;   // (K:ELEVATOR_TRIM_SET del v2: ±16383 = ±13,5°, amb el tope de -4° a baix)
        private DateTime _iniTrimLastDelta, _iniTrimLastSend;
        private int _iniTrimLastRaw = int.MinValue;
        private System.Windows.Forms.Timer? _iniTrimTimer;
        private void IniTrimCmd(string cmd)
        {
            if (cmd == "BEGIN") { _iniTrimBase = _iniTrimTarget ?? (double.IsNaN(_iniTrimNow) ? 0 : _iniTrimNow); return; }
            if (!cmd.StartsWith("DELTA:") || !float.TryParse(cmd.AsSpan(6), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float d)) return;
            _iniTrimTarget = (float)Math.Clamp(_iniTrimBase + d, -4.0, 13.5);
            _iniTrimLastDelta = DateTime.UtcNow;
            if (_iniTrimTimer == null)
            {
                _iniTrimTimer = new System.Windows.Forms.Timer { Interval = 40 };
                _iniTrimTimer.Tick += (_, _) => IniTrimStep();
            }
            IniTrimStep();
            if (!_iniTrimTimer.Enabled) _iniTrimTimer.Start();
        }
        private void IniTrimStep()
        {
            if (_iniTrimTarget is not float tg) { _iniTrimTimer?.Stop(); return; }
            double since = (DateTime.UtcNow - _iniTrimLastDelta).TotalSeconds;
            if ((since > 0.5 && !double.IsNaN(_iniTrimNow) && Math.Abs(_iniTrimNow - tg) < 0.01) || since > 6) { _iniTrimTarget = null; _iniTrimTimer?.Stop(); return; }
            // graus del v2 → graus de l'MSFS (÷ 2,5); K:ELEVATOR_TRIM_SET: ±16383 = ±13,5° de l'MSFS (l'MSFS el posa a
            // l'instant; l'indicador del v2 el segueix a la velocitat del motor de trim)
            double cmd = tg / IniTrimK;
            double frac = cmd >= 0 ? cmd / _iniTrimUp : cmd / _iniTrimDn;
            int raw = (int)Math.Round(Math.Clamp(frac, -1, 1) * 16383);
            if (raw == 0) raw = 1;   // (el v2 no fa cas d'un 0: 1 = 0,0008°)
            // (Pere 2026-12-08: la roda trigava 2-3 s) directe, sense la cua d'IniSend, i el mateix valor com a molt cada
            // 250 ms: abans cada pas de 40 ms entrava a la cua (35 ms, però el temporitzador de Windows en fa ~47) i s'hi
            // acumulaven segons d'ordres velles
            var now = DateTime.UtcNow;
            if (raw == _iniTrimLastRaw && (now - _iniTrimLastSend).TotalMilliseconds < 250) return;
            _iniTrimLastRaw = raw; _iniTrimLastSend = now;
            SendGenericRpn($"{raw} (>K:ELEVATOR_TRIM_SET)");
        }

        // trim del timó: palanca amb molla (0 L, 1 al mig, 2 R): un toc, i mantenint-la, un cada 100 ms passat mig segon
        private int _iniRudDir;
        private readonly System.Diagnostics.Stopwatch _iniRudClock = new();
        private System.Windows.Forms.Timer? _iniRudTimer;
        private void IniRudTrim(int pos)
        {
            _iniRudDir = pos == 0 ? -1 : pos == 2 ? 1 : 0;
            if (_iniRudTimer == null)
            {
                _iniRudTimer = new System.Windows.Forms.Timer { Interval = 100 };
                _iniRudTimer.Tick += (_, _) =>
                {
                    if (_iniRudDir == 0) { _iniRudTimer!.Stop(); return; }
                    if (_iniRudClock.ElapsedMilliseconds < 500) return;
                    IniSend(_iniRudDir < 0 ? "(>K:RUDDER_TRIM_LEFT)" : "(>K:RUDDER_TRIM_RIGHT)");
                };
            }
            if (_iniRudDir != 0) { _iniRudClock.Restart(); IniSend(_iniRudDir < 0 ? "(>K:RUDDER_TRIM_LEFT)" : "(>K:RUDDER_TRIM_RIGHT)"); _iniRudTimer.Start(); }
            else _iniRudTimer.Stop();
        }

        private System.Windows.Forms.Timer? _iniHoldTimer;
        /// <summary>Overhead i selectors de la taula (com TrySendFbwOvhd).</summary>
        private void TrySendIniTable(string id, string cmd)
        {
            if (id.StartsWith("ACP_") || id.StartsWith("PED_ACP")) return;   // (ACP: IniAcp, abans de la taula)
            if (id == "PED_ECP_EMERCANC_GUARD")                               // (tapa de l'EMER CANC: 1 oberta, 0 tancada)
            {
                if (cmd == "OPEN") IniSend("1 (>L:PUSH_ECAM_EMER_CANCEL_GUARD)");
                else if (cmd == "CLOSE") IniSend("0 (>L:PUSH_ECAM_EMER_CANCEL_GUARD)");
                return;
            }
            if (id.EndsWith("_GUARD"))                                        // (tapes del v2: L:__x_State; les altres, només a l'app)
            {
                if (cmd is "OPEN" or "CLOSE" && IniById.TryGetValue(id, out var ge) && ge.In is string gv && gv.StartsWith("L:__"))
                    {
                    string mv = $"{(cmd == "OPEN" ? 1 : 0)} (>{gv})";
                    // (2026-12-14) FIRE: amb el tirador fora, la tapa de la cabina no es mou
                    if (id.EndsWith("_FIRE_GUARD") && IniById.TryGetValue(id[..^6], out var fe)) mv = $"({fe.In}) 0 == if{{ {mv} }}";
                    IniSend(mv);
                }
                return;
            }
            if (!IniById.TryGetValue(id, out var e)) return;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            switch (e.K)
            {
                case FbK.Lat:
                case FbK.Fire:
                    if (cmd == "PUSH") IniSend(IniRpn24(e.Down!));
                    break;
                case FbK.Mom:
                    if (cmd == "PUSH")
                    {
                        if (e.Down != null) IniSend(e.Down);
                        if (e.Up is string up) IniSendLater(up, 150);
                    }
                    else if (cmd == "DOWN") { if (e.Down != null) IniSend(e.Down); }
                    else if (cmd == "UP") { if (e.Up != null) IniSend(e.Up); }
                    break;
                case FbK.Pos:
                {
                    string Rpn(int i) => e.SetPos != null ? e.SetPos(i, e.Map![i]) : $"{e.Map![i].ToString("0.####", ic)} (>{e.In})";
                    // palanca amb molla mantinguda (MAN V/S): mentre el dit hi és es reescriu; en aixecar-lo, al mig
                    if (e.Hold && cmd.StartsWith("HOLD:") && int.TryParse(cmd.AsSpan(5), out int hp) && hp >= 0 && hp < e.Map!.Length)
                    {
                        string hold = Rpn(hp);
                        _iniHoldTimer?.Stop();
                        _iniHoldTimer = new System.Windows.Forms.Timer { Interval = 90 };
                        _iniHoldTimer.Tick += (_, _) => IniSend(hold);
                        IniSend(hold);
                        _iniHoldTimer.Start();
                        break;
                    }
                    if (e.Hold && cmd == "RELEASE")
                    {
                        _iniHoldTimer?.Stop(); _iniHoldTimer?.Dispose(); _iniHoldTimer = null;
                        IniSend(Rpn(1));
                        break;
                    }
                    if (cmd is "INC" or "DEC" && IniFine.ContainsKey(id))   // (un pas com el de la roda a la cabina)
                    { IniSend($"({e.In}) 5 {(cmd == "INC" ? "+" : "-")} 0 max 100 min (>{e.In})"); break; }
                    if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int p) && p >= 0 && p < e.Map!.Length)
                    {
                        IniSend(Rpn(p));
                        if (e.Hold && p != 1) IniSendLater(Rpn(1), 225);   // (toc ràpid: torna al mig)
                    }
                    break;
                }
            }
        }

        // ── diagnosi (només amb Diag.On): ini_state.txt cada segon i ovhd_render.flag → ini_ovhd.png ──
        private DateTime _iniStateT;
        private System.Windows.Forms.Timer? _iniDiagT;
        /// <summary>(diagnosi) ini_cmd.flag: línies "ID ORDRE" que s'envien com si es toqués l'app.</summary>
        private void StartIniDiag()
        {
            if (!Diag.On || _iniDiagT != null) return;
            _iniDiagT = new System.Windows.Forms.Timer { Interval = 300 };
            _iniDiagT.Tick += (_, _) =>
            {
                try
                {
                    if (!IsA320Ini() || !System.IO.File.Exists("ini_cmd.flag")) return;
                    var lines = System.IO.File.ReadAllLines("ini_cmd.flag"); System.IO.File.Delete("ini_cmd.flag");
                    foreach (var ln in lines)
                    {
                        if (ln.StartsWith("RPN ")) { IniSend(ln[4..]); continue; }   // (diagnosi: codi cru pel mateix camí que l'app)
                        var p = ln.Trim().Split(' '); if (p.Length == 2) OnA320Command(p[0], p[1]);
                    }
                }
                catch { }
            };
            _iniDiagT.Start();
        }
        private void WriteIniState()
        {
            if (!Diag.On || (DateTime.Now - _iniStateT).TotalSeconds < 1) return;
            _iniStateT = DateTime.Now;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder($"{DateTime.Now:HH:mm:ss}" + Environment.NewLine);
            foreach (var r in new[] { _iniOv, _iniMain, _iniFast })
                if (r.V is double[] v)
                    foreach (var kv in r.Idx) sb.Append($"{kv.Key} = {v[kv.Value].ToString("0.###", ic)}" + Environment.NewLine);
            sb.Append(Environment.NewLine);
            foreach (var e in IniOvhd.Concat(IniMain)) sb.Append($"{e.Id,-28} {e.K,-5} APP {_a320Overhead?.DbgState(e.Id)}" + Environment.NewLine);
            try { System.IO.File.WriteAllText("ini_state.txt", sb.ToString()); } catch { }
            try { if (System.IO.File.Exists("ovhd_render.flag")) { System.IO.File.Delete("ovhd_render.flag"); _a320Overhead?.DbgRender("ini_ovhd.png"); } } catch { }
            try { if (System.IO.File.Exists("ped_render.flag")) { System.IO.File.Delete("ped_render.flag"); _a320Overhead?.DbgRender("ini_ped.png", 1f, ped: true); } } catch { }
            try { if (System.IO.File.Exists("main_render.flag")) { System.IO.File.Delete("main_render.flag"); _a320Overhead?.DbgRender("ini_main.png", 1f, main: true); } } catch { }
        }
    }
}
