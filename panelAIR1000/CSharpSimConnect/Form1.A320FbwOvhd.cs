using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.FlightSimulator.SimConnect;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-06) Overhead nou del FlyByWire A32NX, en els dos sentits. Noms presos dels fitxers del FBW
    /// (A320_NEO_INTERIOR.xml i ModelBehaviorDefs/A32NX/generated/*.xml):
    ///  - FBW_Push_Toggle: polsador enfonsat = DOWN_CODE, si no TOGGLE_SIMVAR; els MOMENTARY no queden enfonsats.
    ///  - Llegenda encesa = (condició || (ANN LT a TEST && DC 2 amb corrent)) && SEQ_POWERED.
    ///  - Tapes: TOGGLE_SIMVAR + "_LOCK" (FBW_Covered_Push_Toggle), FIRE: L:A32NX_FIRE_GUARD_x.
    /// Expressions de les llegendes / estat: "a|b" (o) de "c&amp;d" (i) de "[!]VAR[&lt;|&gt;|=n]";
    /// VAR = "L:NOM" o "A:NOM[:índex][,unitat]".
    /// </summary>
    public partial class frmMain
    {
        enum FbK { Lat, Mom, Fire, Pos, Light }

        /// <summary>
        /// Un element: Id de l'app, tipus, estat (Lat / Fire: expressió de polsador enfonsat; Pos: variable), llegendes
        /// de dalt / de baix, corrent de les llegendes, tapa, ordres (Lat: PUSH; Mom: en prémer / en deixar anar),
        /// valors per posició (Pos), ordre per posició (Pos) i palanca amb molla (Hold).
        /// </summary>
        sealed record FbOv(string Id, FbK K, string? In, string? U, string? L, string? Pwr, string? Cover,
                           string? Down, string? Up, double[]? Map, Func<int, double, string>? SetPos, bool Hold,
                           Func<Func<string, double>, int>? Calc = null, string[]? Extra = null);

        // corrent de les llegendes (SEQ_POWERED del FBW)
        const string PwEss = "L:A32NX_ELEC_AC_ESS_SHED_BUS_IS_POWERED|L:A32NX_ELEC_AC_STAT_INV_BUS_IS_POWERED";
        const string PwShed = "L:A32NX_ELEC_AC_ESS_SHED_BUS_IS_POWERED", PwAc1 = "L:A32NX_ELEC_AC_1_BUS_IS_POWERED",
                     PwAc2 = "L:A32NX_ELEC_AC_2_BUS_IS_POWERED", PwDcEss = "L:A32NX_ELEC_DC_ESS_BUS_IS_POWERED";

        // ── llums del panell principal i del pedestal ──
        /// <summary>
        /// (2026-12-14) Com la cabina 3D (A320_NEO_INTERIOR.xml): cada llum amb el corrent del seu bus i amb la prova de llums
        /// (ANN LT a TEST). U / L = llegenda de dalt / de baix; Key = tecla amb un sol llum (SetLight); In = polsador enfonsat.
        /// </summary>
        sealed record FbMn(string Id, string? U, string? PwU, string? L = null, string? PwL = null, string? Key = null, string? In = null);
        static FbMn FbAutoBrk(string id, int n) =>
            new(id, $"L:A32NX_AUTOBRAKES_DECEL_LIGHT&L:A32NX_AUTOBRAKES_ARMED_MODE={n}", PwAc1, $"L:A32NX_AUTOBRAKES_ARMED_MODE={n}", PwAc1);
        static FbMn FbGearLt(int i, string g) =>
            new($"MIP_GEAR_IND_{i}", $"L:A32NX_LGCIU_1_{g}_GEAR_UNLOCKED", PwEss, $"L:A32NX_LGCIU_1_{g}_GEAR_DOWNLOCKED", PwEss);
        static FbMn FbKey(string id, string lv, string pw) => new(id, null, pw, null, null, "L:A32NX_" + lv);
        const string FbAutoland = "L:A32NX_AUTOPILOT_AUTOLAND_WARNING&@BLINK", PwAland = PwShed + "|" + PwAc2;
        static FbMn[] FbwMain => _fbwMain ??= new FbMn[]
        {
            new("MIP_MASTER_WARN", "L:A32NX_MASTER_WARNING", PwShed, "L:A32NX_MASTER_WARNING", PwAc2),
            new("MIP_MASTER_CAUT", "L:A32NX_MASTER_CAUTION", PwShed, "L:A32NX_MASTER_CAUTION", PwAc2),
            new("MIP_AUTO_LAND", FbAutoland, PwAland, FbAutoland, PwAland),
            // prioritat del sidestick: fletxa vermella (dalt) i CAPT verd (baix)
            new("MIP_SIDESTICK_PRIORITY", "L:A32NX_FCDC_1_PRIORITY_LIGHT_CAPT_RED_ON|L:A32NX_FCDC_2_PRIORITY_LIGHT_CAPT_RED_ON", PwAc1,
                "L:A32NX_FCDC_1_PRIORITY_LIGHT_CAPT_GREEN_ON|L:A32NX_FCDC_2_PRIORITY_LIGHT_CAPT_GREEN_ON", PwAc1),
            new("MIP_TERR_ON_ND_1", "@0", PwAc1, "L:A32NX_EFIS_TERR_L_ACTIVE", PwAc1),
            new("MIP_TERR_ON_ND_2", "@0", PwAc1, "L:A32NX_EFIS_TERR_R_ACTIVE", PwAc1),
            FbGearLt(0, "LEFT"), FbGearLt(1, "NOSE"), FbGearLt(2, "RIGHT"),
            FbAutoBrk("MIP_AUTOBRK_LO", 1), FbAutoBrk("MIP_AUTOBRK_MED", 2), FbAutoBrk("MIP_AUTOBRK_MAX", 3),
            new("MIP_BRK_FAN", "L:A32NX_BRAKES_HOT", PwAc2, "L:A32NX_BRAKE_FAN_BTN_PRESSED", PwAc2, In: "L:A32NX_BRAKE_FAN_BTN_PRESSED"),
            new("PED_COCKPIT_DOOR", "!L:A32NX_COCKPIT_DOOR_LOCKED", PwAc2, "@0", PwAc2),
            new("PED_ENG_FIRE_1", "L:A32NX_FIRE_TEST_ENG1", PwShed, "A:ENG FAILED:1,Bool", PwEss),
            new("PED_ENG_FIRE_2", "L:A32NX_FIRE_TEST_ENG2", PwAc2, "A:ENG FAILED:2,Bool", PwEss),
            new("MIP_GEAR_ARROW", "L:A32NX_FWC_1_LG_RED_ARROW|L:A32NX_FWC_2_LG_RED_ARROW", PwEss),
            new("PED_ATC_FAIL", null, PwShed, null, null, "@0"),   // (al FBW només s'encén amb la prova de llums)
            // FCU i EFIS (bus AC ESS SHED) i ECAM (DC ESS)
            FbKey("MIP_FCU_AP1", "FCU_AP_1_LIGHT_ON", PwShed), FbKey("MIP_FCU_AP2", "FCU_AP_2_LIGHT_ON", PwShed),
            FbKey("MIP_FCU_ATHR", "FCU_ATHR_LIGHT_ON", PwShed), FbKey("MIP_FCU_LOC", "FCU_LOC_LIGHT_ON", PwShed),
            FbKey("MIP_FCU_APPR", "FCU_APPR_LIGHT_ON", PwShed), FbKey("MIP_FCU_EXPED", "FCU_EXPED_LIGHT_ON", PwShed),
            FbKey("MIP_EFIS_FD", "FCU_EFIS_L_FD_LIGHT_ON", PwShed), FbKey("MIP_EFIS_LS", "FCU_EFIS_L_LS_LIGHT_ON", PwShed),
            FbKey("MIP_EFIS_CSTR", "FCU_EFIS_L_CSTR_LIGHT_ON", PwShed), FbKey("MIP_EFIS_WPT", "FCU_EFIS_L_WPT_LIGHT_ON", PwShed),
            FbKey("MIP_EFIS_VORD", "FCU_EFIS_L_VORD_LIGHT_ON", PwShed), FbKey("MIP_EFIS_NDB", "FCU_EFIS_L_NDB_LIGHT_ON", PwShed),
            FbKey("MIP_EFIS_ARPT", "FCU_EFIS_L_ARPT_LIGHT_ON", PwShed),
            // tecles CALL de l'ACP: amb el corrent del bus de cada VHF i l'RMP del seu costat encès
            FbCall(1, 0), FbCall(1, 1), FbCall(1, 2), FbCall(2, 0), FbCall(2, 1), FbCall(2, 2),
        };
        static FbMn[]? _fbwMain;
        /// <summary>Bus de cada VHF (0 = VHF1 … 2 = VHF3), com la cabina 3D.</summary>
        static string FbVhfBus(int t) => t switch { 0 => PwDcEss, 1 => "L:A32NX_ELEC_DC_2_BUS_IS_POWERED", _ => "L:A32NX_ELEC_DC_1_BUS_IS_POWERED" };
        static string FbRmpOn(int acp) => acp == 1 ? "L:A32NX_RMP_L_TOGGLE_SWITCH" : "L:A32NX_RMP_R_TOGGLE_SWITCH";
        static FbMn FbCall(int acp, int t) =>
            new($"PED_ACP{acp}_CALL_VHF{t + 1}", null, FbVhfBus(t) + "&" + FbRmpOn(acp), null, null, $"L:XMLVAR_COM_PANEL{acp}_Transmit_Channel={t}");
        /// <summary>Llums que ja porta la taula FbwMain (el bloc del FCU de Form1.A320Msfs.cs no els ha de tocar).</summary>
        static bool FbwMainHas(string id) => (_fbwMainIds ??= FbwMain.Select(m => m.Id).ToHashSet()).Contains(id);
        static HashSet<string>? _fbwMainIds;

        static string Tog(string lv) => $"(L:{lv}) ! (>L:{lv})";
        /// <summary>Polsador que queda enfonsat. Sense ordre: commuta la L-var de l'estat.</summary>
        static FbOv FbPb(string id, string inE, string? u, string? l, string? pwr, string? push = null, string? cover = null) =>
            new(id, FbK.Lat, inE, u, l, pwr, cover, push ?? Tog(inE.TrimStart('!')[2..]), null, null, null, false);
        /// <summary>Polsador del patró IS_AUTO / IS_ON del FBW: enfonsat = var; FAULT = var amb _HAS_FAULT; OFF = !var.</summary>
        static FbOv FbAuto(string id, string lv, string? pwr, bool fault = true, string? cover = null) =>
            FbPb(id, "L:" + lv, fault ? "L:" + FaultOf(lv) : null, "!L:" + lv, pwr, null, cover);
        /// <summary>
        /// (Pere 2026-12-14) Polsadors del FBW sense DOWN_CODE: la posició del polsador del VC és una L-var a part, que l'avió només
        /// commuta amb el clic del VC. L'app la deixa igual que l'estat nou; si no, la funció canviava però el polsador del VC no s'enfonsava.
        /// </summary>
        static string VcIn(string node, string state) => $" {state} (>L:XMLVAR_Momentary_PUSH_OVHD_{node}_Pressed)";
        static string TogVc(string lv, string node) => Tog(lv) + VcIn(node, $"(L:{lv})");
        static FbOv FbBat(string id, int n)
        {
            string lv = $"L:A32NX_OVHD_ELEC_BAT_{n}_PB_IS_AUTO", f = $"L:A32NX_OVHD_ELEC_BAT_{n}_PB_HAS_FAULT";
            return FbPb(id, lv, string.Join("|", PwEss.Split('|').Select(p => f + "&" + p)), $"!{lv}&L:A32NX_ELEC_DC_BAT_BUS_IS_POWERED", null);
        }
        static string FaultOf(string lv) => lv[..lv.LastIndexOf("_IS_")] + "_HAS_FAULT";
        /// <summary>Momentani: ordre en prémer i (si n'hi ha) en deixar anar.</summary>
        static FbOv FbMom(string id, string? down, string? up = null, string? u = null, string? l = null, string? pwr = null, string? cover = null) =>
            new(id, FbK.Mom, null, u, l, pwr, cover, down, up, null, null, false);
        /// <summary>Momentani que es manté (FBW_Push_Held): 1 mentre és premut.</summary>
        static FbOv FbHeld(string id, params string[] lv) =>
            FbMom(id, string.Join(" ", lv.Select(v => $"1 (>L:{v})")), string.Join(" ", lv.Select(v => $"0 (>L:{v})")));
        static FbOv FbPos(string id, string v, double[] map, Func<int, double, string>? set = null, bool hold = false) =>
            new(id, FbK.Pos, v, null, null, null, null, null, null, map, set, hold);
        static FbOv FbLight(string id, string? u, string? l = null, string? pwr = null) =>
            new(id, FbK.Light, null, u, l, pwr, null, null, null, null, null, false);
        static FbOv FbFire(string id, string x, string fire, string? pwr) =>
            new(id, FbK.Fire, $"L:A32NX_FIRE_BUTTON_{x}", $"L:A32NX_FIRE_TEST_{x}|{fire}", null, pwr, $"L:A32NX_FIRE_GUARD_{x}",
                Tog($"A32NX_FIRE_BUTTON_{x}"), null, null, null, false);
        static FbOv FbAgent(string id, string x, int n, string? pwr) =>
            FbMom(id, $"(L:A32NX_FIRE_BUTTON_{x}, Bool) if{{ 1 (>L:A32NX_FIRE_{x}_AGENT{n}_Discharge) }}", null,
                  $"L:A32NX_FIRE_TEST_{x}|L:A32NX_FIRE_BUTTON_{x}", $"L:A32NX_FIRE_TEST_{x}|L:A32NX_FIRE_{x}_AGENT{n}_Discharge", pwr);
        /// <summary>Bomba de combustible de les ales (FBW_Airbus_Fuel_Pump).</summary>
        static FbOv FbFuelPump(string id, int pump, int line, string pwr) =>
            FbPb(id, $"A:FUELSYSTEM PUMP SWITCH:{pump}=1", $"A:FUELSYSTEM PUMP SWITCH:{pump}=1&A:FUELSYSTEM LINE FUEL PRESSURE:{line},psi<6",
                 $"A:FUELSYSTEM PUMP SWITCH:{pump}=0", pwr, $"{pump} (>K:FUELSYSTEM_PUMP_TOGGLE)");
        /// <summary>Llums de l'MSFS amb plantilla d'Asobo (L:LIGHTING_x és la posició): s'escriu la L-var i l'input event.</summary>
        static string AsoboLt(string lv, double v) => $"{v:0} (>L:{lv}) {v:0} (>B:{lv}_Set)";
        /// <summary>
        /// NAV &amp; LOGO (FBW_A32NX_NAV_LOGO_LT_SW_Template): l'input event B: no s'executa des de fora, així que es fa el que fa
        /// el FBW: L:A32NX_LIGHTS_NAV_LOGO (0 OFF, 1 SYS 1, 2 SYS 2) i els llums NAV 1-3 / 4-6 i LOGO amb K:2 (índex, valor).
        /// </summary>
        static string NavLogo(int _, double v)
        {
            int s = (int)Math.Round(v);
            string a = s == 1 ? "1" : "0", b = s == 2 ? "1" : "0";
            string lights = s == 0
                ? "0 0 (>K:2:NAV_LIGHTS_SET) 0 0 (>K:2:LOGO_LIGHTS_SET) "
                : "0 1 (>K:2:LOGO_LIGHTS_SET) ";
            return $"{s} (>L:A32NX_LIGHTS_NAV_LOGO) {s} (>B:A32NX_OVH_LIGHTS_NAV_LOGO_SW_Set) " + lights +
                   $"1 {a} (>K:2:NAV_LIGHTS_SET) 2 {a} (>K:2:NAV_LIGHTS_SET) 3 {a} (>K:2:NAV_LIGHTS_SET) " +
                   $"4 {b} (>K:2:NAV_LIGHTS_SET) 5 {b} (>K:2:NAV_LIGHTS_SET) 6 {b} (>K:2:NAV_LIGHTS_SET)";
        }
        /// <summary>Eixugaparabrises (FBW_Airbus_Wiper_Knob): 0 OFF, 1 SLOW (75 %), 2 FAST (100 %).</summary>
        static string Wiper(int c, int pos) => pos == 0
            ? $"(A:CIRCUIT SWITCH ON:{c}, Bool) if{{ {c} (>K:ELECTRICAL_CIRCUIT_TOGGLE) }}"
            : $"(A:CIRCUIT SWITCH ON:{c}, Bool) ! if{{ {c} (>K:ELECTRICAL_CIRCUIT_TOGGLE) }} {(pos == 1 ? 75 : 100)} {c} (>K:2:ELECTRICAL_CIRCUIT_POWER_SETTING_SET)";
        static FbOv FbWiper(string id, int c) =>
            new(id, FbK.Pos, null, null, null, null, null, null, null, FbS3, (p, _) => Wiper(c, p), false,
                g => g($"A:CIRCUIT SWITCH ON:{c},Bool") < 0.5 ? 0 : g($"A:CIRCUIT POWER SETTING:{c},percent") > 87 ? 2 : 1,
                new[] { $"A:CIRCUIT SWITCH ON:{c},Bool", $"A:CIRCUIT POWER SETTING:{c},percent" });

        // (propietats, no camps: la taula es construeix abans que els camps de Form1.A320FenixOvhd.cs)
        static double[] FbS2 => new double[] { 0, 1 };
        static double[] FbS3 => new double[] { 0, 1, 2 };
        static double[] FbU1 => new double[] { 1, 0 };
        static double[] FbU2 => new double[] { 2, 1, 0 };

        static readonly FbOv[] FbwOvhd =
        {
            // ── ELEC ──
            // BAT: OFF amb corrent al bus DC BAT (amb les dues a OFF i sense generadors no n'hi ha: els dos OFF apagats), FAULT amb AC ESS SHED o STAT INV
            FbBat("ELEC_BAT1", 1), FbBat("ELEC_BAT2", 2),
            FbAuto("ELEC_COMMERCIAL", "A32NX_OVHD_ELEC_COMMERCIAL_PB_IS_ON", PwAc2, fault: false),
            FbAuto("ELEC_GALLEY", "A32NX_OVHD_ELEC_GALY_AND_CAB_PB_IS_AUTO", PwShed),
            FbPb("ELEC_GEN1", "A:GENERAL ENG MASTER ALTERNATOR:1", "L:A32NX_OVHD_ELEC_ENG_GEN_1_PB_HAS_FAULT", "!A:GENERAL ENG MASTER ALTERNATOR:1", PwEss, "(>K:TOGGLE_ALTERNATOR1)"),
            FbPb("ELEC_GEN2", "A:GENERAL ENG MASTER ALTERNATOR:2", "L:A32NX_OVHD_ELEC_ENG_GEN_2_PB_HAS_FAULT", "!A:GENERAL ENG MASTER ALTERNATOR:2", PwEss, "(>K:TOGGLE_ALTERNATOR2)"),
            FbPb("ELEC_APU_GEN", "A:APU GENERATOR SWITCH:1", "L:A32NX_OVHD_ELEC_APU_GEN_PB_HAS_FAULT", "!A:APU GENERATOR SWITCH:1", PwEss, "1 (>K:APU_GENERATOR_SWITCH_TOGGLE)"),
            FbAuto("ELEC_AC_ESS_FEED", "A32NX_OVHD_ELEC_AC_ESS_FEED_PB_IS_NORMAL", PwAc2),
            FbAuto("ELEC_BUS_TIE", "A32NX_OVHD_ELEC_BUS_TIE_PB_IS_AUTO", PwEss, fault: false),
            // EXT PWR: momentani al FBW; a l'app, enfonsat mentre diu ON (com el Fenix)
            FbPb("ELEC_EXT_PWR", "L:A32NX_EXT_PWR_AVAIL:1&L:A32NX_OVHD_ELEC_EXT_PWR_PB_IS_ON",
                 "L:A32NX_EXT_PWR_AVAIL:1&!L:A32NX_OVHD_ELEC_EXT_PWR_PB_IS_ON", "L:A32NX_EXT_PWR_AVAIL:1&L:A32NX_OVHD_ELEC_EXT_PWR_PB_IS_ON&" + PwAc1,
                 null, Tog("A32NX_OVHD_ELEC_EXT_PWR_PB_IS_ON")),
            FbMom("ELEC_IDG1", "1 (>L:A32NX_OVHD_ELEC_IDG_1_PB_IS_RELEASED)", null, "L:A32NX_OVHD_ELEC_IDG_1_PB_HAS_FAULT", null, PwEss),
            FbMom("ELEC_IDG2", "1 (>L:A32NX_OVHD_ELEC_IDG_2_PB_IS_RELEASED)", null, "L:A32NX_OVHD_ELEC_IDG_2_PB_HAS_FAULT", null, PwEss),
            // ── EMER ELEC PWR ──
            FbAuto("EMER_GEN1_LINE", "A32NX_OVHD_EMER_ELEC_GEN_1_LINE_PB_IS_ON", PwShed),
            FbLight("EMER_RAT_EMER_GEN", "L:A32NX_OVHD_EMER_ELEC_RAT_AND_EMER_GEN_HAS_FAULT", null, PwDcEss),
            FbHeld("EMER_GEN_TEST", "A32NX_EMERELECPWR_GEN_TEST"),
            FbHeld("EMER_MAN_ON", "A32NX_OVHD_EMER_ELEC_RAT_AND_EMER_GEN_IS_PRESSED"),
            // ── ADIRS (mode 0 OFF, 1 NAV, 2 ATT) ──
            FbAuto("ADIRS_IR1", "A32NX_OVHD_ADIRS_IR_1_PB_IS_ON", PwAc1), FbAuto("ADIRS_IR2", "A32NX_OVHD_ADIRS_IR_2_PB_IS_ON", PwAc2),
            FbAuto("ADIRS_IR3", "A32NX_OVHD_ADIRS_IR_3_PB_IS_ON", PwAc1),
            FbAuto("ADIRS_ADR1", "A32NX_OVHD_ADIRS_ADR_1_PB_IS_ON", PwAc1), FbAuto("ADIRS_ADR2", "A32NX_OVHD_ADIRS_ADR_2_PB_IS_ON", PwAc2),
            FbAuto("ADIRS_ADR3", "A32NX_OVHD_ADIRS_ADR_3_PB_IS_ON", PwAc1),
            FbPos("ADIRS_IR1_MODE", "L:A32NX_OVHD_ADIRS_IR_1_MODE_SELECTOR_KNOB", FbS3),
            FbPos("ADIRS_IR2_MODE", "L:A32NX_OVHD_ADIRS_IR_2_MODE_SELECTOR_KNOB", FbS3),
            FbPos("ADIRS_IR3_MODE", "L:A32NX_OVHD_ADIRS_IR_3_MODE_SELECTOR_KNOB", FbS3),
            FbLight("ADIRS_ON_BAT", "L:A32NX_OVHD_ADIRS_ON_BAT_IS_ILLUMINATED"),
            // ── FLT CTL (FAULT només amb el polsador enfonsat) ──
            FbPb("FLTCTL_ELAC1", "L:A32NX_ELAC_1_PUSHBUTTON_PRESSED", "!L:A32NX_ELAC_1_DIGITAL_OP_VALIDATED&L:A32NX_ELAC_1_PUSHBUTTON_PRESSED", "!L:A32NX_ELAC_1_PUSHBUTTON_PRESSED", PwEss),
            FbPb("FLTCTL_ELAC2", "L:A32NX_ELAC_2_PUSHBUTTON_PRESSED", "!L:A32NX_ELAC_2_DIGITAL_OP_VALIDATED&L:A32NX_ELAC_2_PUSHBUTTON_PRESSED", "!L:A32NX_ELAC_2_PUSHBUTTON_PRESSED", PwAc2),
            FbPb("FLTCTL_SEC1", "L:A32NX_SEC_1_PUSHBUTTON_PRESSED", "L:A32NX_SEC_1_FAULT_LIGHT_ON&L:A32NX_SEC_1_PUSHBUTTON_PRESSED", "!L:A32NX_SEC_1_PUSHBUTTON_PRESSED", PwEss),
            FbPb("FLTCTL_SEC2", "L:A32NX_SEC_2_PUSHBUTTON_PRESSED", "L:A32NX_SEC_2_FAULT_LIGHT_ON&L:A32NX_SEC_2_PUSHBUTTON_PRESSED", "!L:A32NX_SEC_2_PUSHBUTTON_PRESSED", PwAc2),
            FbPb("FLTCTL_SEC3", "L:A32NX_SEC_3_PUSHBUTTON_PRESSED", "L:A32NX_SEC_3_FAULT_LIGHT_ON&L:A32NX_SEC_3_PUSHBUTTON_PRESSED", "!L:A32NX_SEC_3_PUSHBUTTON_PRESSED", PwAc2),
            FbPb("FLTCTL_FAC1", "L:A32NX_FAC_1_PUSHBUTTON_PRESSED", "!L:A32NX_FAC_1_HEALTHY&L:A32NX_FAC_1_PUSHBUTTON_PRESSED", "!L:A32NX_FAC_1_PUSHBUTTON_PRESSED", PwEss),
            FbPb("FLTCTL_FAC2", "L:A32NX_FAC_2_PUSHBUTTON_PRESSED", "!L:A32NX_FAC_2_HEALTHY&L:A32NX_FAC_2_PUSHBUTTON_PRESSED", "!L:A32NX_FAC_2_PUSHBUTTON_PRESSED", PwAc2),
            // ── EVAC (COMMAND actiu = TOGGLE a 0, animació invertida al FBW) ──
            FbPb("EVAC_COMMAND", "!L:A32NX_EVAC_COMMAND_TOGGLE", "!L:A32NX_EVAC_COMMAND_TOGGLE&@BLINK", "!L:A32NX_EVAC_COMMAND_TOGGLE", PwEss,
                 "0 (>L:PUSH_OVHD_EVAC_HORN) " + Tog("A32NX_EVAC_COMMAND_TOGGLE") + VcIn("EVAC_COMMAND", "(L:A32NX_EVAC_COMMAND_TOGGLE) !")),
            FbMom("EVAC_HORN_SHUTOFF", "1 (>L:PUSH_OVHD_EVAC_HORN)"),
            FbPos("EVAC_CAPT_PURS", "L:A32NX_EVAC_CAPT_TOGGLE", FbU1),   // (Pere 2026-12-06: anava al revés)
            // ── GPWS ──
            FbPb("GPWS_TERR", "!L:A32NX_GPWS_TERR_OFF", "L:A32NX_GPWS_TERR_FAULT&!L:A32NX_GPWS_TERR_OFF", "L:A32NX_GPWS_TERR_OFF", PwAc1),
            FbPb("GPWS_SYS", "!L:A32NX_GPWS_SYS_OFF", "L:A32NX_GPWS_SYS_FAULT&!L:A32NX_GPWS_SYS_OFF", "L:A32NX_GPWS_SYS_OFF", PwAc1),
            FbPb("GPWS_GS_MODE", "!L:A32NX_GPWS_GS_OFF", null, "L:A32NX_GPWS_GS_OFF", PwAc1),
            FbPb("GPWS_FLAP_MODE", "!L:A32NX_GPWS_FLAP_OFF", null, "L:A32NX_GPWS_FLAP_OFF", PwAc1),
            FbPb("GPWS_LDG_FLAP3", "L:A32NX_GPWS_FLAPS3", null, "L:A32NX_GPWS_FLAPS3", PwAc1),
            // ── RCDR (GND CTL momentani al FBW; CVR ERASE no fa res al FBW) ──
            // (com la cabina: només s'encén amb els motors parats i corrent al DC ESS SHED; apagar-lo, sempre)
            FbMom("RCDR_GND_CTL", "(L:A32NX_RCDR_GROUND_CONTROL_ON, bool) if{ 0 (>L:A32NX_RCDR_GROUND_CONTROL_ON) } els{ (A:GENERAL ENG OIL PRESSURE:1, psi) 18 < " +
                                  "(A:GENERAL ENG OIL PRESSURE:2, psi) 18 < and (L:A32NX_ELEC_DC_ESS_SHED_BUS_IS_POWERED, bool) and if{ 1 (>L:A32NX_RCDR_GROUND_CONTROL_ON) } }", null, null, "L:A32NX_RCDR_GROUND_CONTROL_ON", PwAc1),
            FbMom("RCDR_CVR_ERASE", null),
            FbHeld("RCDR_CVR_TEST", "A32NX_RCDR_TEST"),
            // ── OXYGEN ──
            FbLight("OXY_PASSENGER", "L:A32NX_OXYGEN_PASSENGER_LIGHT_ON", null, PwShed),
            FbPb("OXY_CREW_SUPPLY", "!L:PUSH_OVHD_OXYGEN_CREW", null, "L:PUSH_OVHD_OXYGEN_CREW", PwShed),
            FbMom("OXY_MASK_MAN_ON", "1 (>L:A32NX_OXYGEN_MASKS_DEPLOYED) 1 (>L:A32NX_OXYGEN_PASSENGER_LIGHT_ON)"),
            // ── CALLS ──
            FbHeld("CALLS_MECH", "PUSH_OVHD_CALLS_MECH"), FbHeld("CALLS_ALL", "PUSH_OVHD_CALLS_ALL"),
            FbHeld("CALLS_FWD", "PUSH_OVHD_CALLS_FWD"), FbHeld("CALLS_AFT", "PUSH_OVHD_CALLS_AFT"),
            FbPb("CALLS_EMER", "L:A32NX_CALLS_EMER_ON", "L:A32NX_CALLS_EMER_ON&@BLINK", "L:A32NX_CALLS_EMER_ON&@BLINK", PwEss, null, "L:A32NX_CALLS_EMER_ON_LOCK"),
            // ── FIRE ──
            FbHeld("ENG1_FIRE_TEST", "A32NX_FIRE_TEST_ENG1"), FbHeld("ENG2_FIRE_TEST", "A32NX_FIRE_TEST_ENG2"),
            FbHeld("APU_FIRE_TEST", "A32NX_FIRE_TEST_APU", "FIRE_TEST_APU"),
            FbFire("ENG1_FIRE", "ENG1", "A:ENG ON FIRE:1", PwEss + "|" + PwAc2), FbFire("ENG2_FIRE", "ENG2", "A:ENG ON FIRE:2", PwEss + "|" + PwAc2),
            FbFire("APU_FIRE", "APU", "A:APU ON FIRE DETECTED", PwEss),
            FbAgent("ENG1_AGENT1", "ENG1", 1, PwEss), FbAgent("ENG1_AGENT2", "ENG1", 2, PwAc2),
            FbAgent("ENG2_AGENT1", "ENG2", 1, PwAc2), FbAgent("ENG2_AGENT2", "ENG2", 2, PwEss),
            FbAgent("APU_AGENT", "APU", 1, PwEss),
            // ── HYD (Y ELEC PUMP: momentani al FBW, commuta IS_AUTO; ON = !IS_AUTO) ──
            FbAuto("HYD_ENG1_PUMP", "A32NX_OVHD_HYD_ENG_1_PUMP_PB_IS_AUTO", PwAc1), FbAuto("HYD_ENG2_PUMP", "A32NX_OVHD_HYD_ENG_2_PUMP_PB_IS_AUTO", PwAc2),
            FbAuto("HYD_PTU", "A32NX_OVHD_HYD_PTU_PB_IS_AUTO", PwAc2),
            FbAuto("HYD_BLUE_ELEC_PUMP", "A32NX_OVHD_HYD_EPUMPB_PB_IS_AUTO", PwShed, cover: "L:A32NX_OVHD_HYD_EPUMPB_PB_IS_AUTO_LOCK"),
            FbMom("HYD_YELLOW_ELEC_PUMP", Tog("A32NX_OVHD_HYD_EPUMPY_PB_IS_AUTO"), null, "L:A32NX_OVHD_HYD_EPUMPY_PB_HAS_FAULT", "!L:A32NX_OVHD_HYD_EPUMPY_PB_IS_AUTO", PwAc2),
            FbHeld("HYD_RAT_MAN_ON", "A32NX_OVHD_HYD_RAT_MAN_ON_IS_PRESSED"),
            // ── FUEL (bombes 2/5 esquerra, 3/6 dreta; vàlvules 9/10 transferència del central, 3 X FEED) ──
            FbFuelPump("FUEL_L_TK_PUMP1", 2, 7, PwShed), FbFuelPump("FUEL_L_TK_PUMP2", 5, 9, PwAc2),
            FbFuelPump("FUEL_R_TK_PUMP1", 3, 8, PwShed), FbFuelPump("FUEL_R_TK_PUMP2", 6, 10, PwAc2),
            FbPb("FUEL_CTR_TK_L_XFR", "A:FUELSYSTEM VALVE SWITCH:9=1", "@0", "A:FUELSYSTEM VALVE SWITCH:9=0", PwAc2, "9 (>K:FUELSYSTEM_VALVE_TOGGLE)"),
            FbPb("FUEL_CTR_TK_R_XFR", "A:FUELSYSTEM VALVE SWITCH:10=1", "@0", "A:FUELSYSTEM VALVE SWITCH:10=0", PwAc1, "10 (>K:FUELSYSTEM_VALVE_TOGGLE)"),
            FbPb("FUEL_XFEED", "A:FUELSYSTEM VALVE SWITCH:3,Bool", "A:FUELSYSTEM VALVE OPEN:3,Bool", "A:FUELSYSTEM VALVE SWITCH:3,Bool", PwShed,
                 VcIn("FUEL_XFEED", "(A:FUELSYSTEM VALVE SWITCH:3, Bool) !") + " 3 (>K:FUELSYSTEM_VALVE_TOGGLE)"),
            // MODE SEL: com el FBW, també les juncions 4 i 5 (1 AUTO, 2 MAN); FAULT amb més de 550 lb al central i una ala per sota d'11000 lb
            FbPb("FUEL_MODE_SEL", "L:A32NX_OVHD_FUEL_MODESEL_MANUAL",
                 "A:FUELSYSTEM TANK WEIGHT:1,pound>550&A:FUELSYSTEM TANK WEIGHT:2,pound<11000|A:FUELSYSTEM TANK WEIGHT:1,pound>550&A:FUELSYSTEM TANK WEIGHT:3,pound<11000",
                 "L:A32NX_OVHD_FUEL_MODESEL_MANUAL", PwAc1,
                 TogVc("A32NX_OVHD_FUEL_MODESEL_MANUAL", "FUEL_MODESEL") +
                 " (L:A32NX_OVHD_FUEL_MODESEL_MANUAL) 1 + 4 (>K:2:FUELSYSTEM_JUNCTION_SET) (L:A32NX_OVHD_FUEL_MODESEL_MANUAL) 1 + 5 (>K:2:FUELSYSTEM_JUNCTION_SET)"),
            // ── AIR COND (PACK FLOW 0 LO, 1 NORM, 2 HI; temperatures 0 … 300; X BLEED 0 SHUT, 1 AUTO, 2 OPEN) ──
            FbPos("AIRCOND_PACK_FLOW", "L:A32NX_KNOB_OVHD_AIRCOND_PACKFLOW_Position", FbS3),
            FbPos("AIRCOND_CKPT_TEMP", "L:A32NX_OVHD_COND_CKPT_SELECTOR_KNOB", Lin(9, 0, 300)),
            FbPos("AIRCOND_FWD_CABIN_TEMP", "L:A32NX_OVHD_COND_FWD_SELECTOR_KNOB", Lin(9, 0, 300)),
            FbPos("AIRCOND_AFT_CABIN_TEMP", "L:A32NX_OVHD_COND_AFT_SELECTOR_KNOB", Lin(9, 0, 300)),
            FbAuto("AIRCOND_HOT_AIR", "A32NX_OVHD_COND_HOT_AIR_PB_IS_ON", PwEss),
            FbAuto("AIRCOND_PACK1", "A32NX_OVHD_COND_PACK_1_PB_IS_ON", PwShed), FbAuto("AIRCOND_PACK2", "A32NX_OVHD_COND_PACK_2_PB_IS_ON", PwEss),
            FbAuto("AIRCOND_ENG1_BLEED", "A32NX_OVHD_PNEU_ENG_1_BLEED_PB_IS_AUTO", PwAc1), FbAuto("AIRCOND_ENG2_BLEED", "A32NX_OVHD_PNEU_ENG_2_BLEED_PB_IS_AUTO", PwAc2),
            FbPb("AIRCOND_APU_BLEED", "L:A32NX_OVHD_PNEU_APU_BLEED_PB_IS_ON", "L:A32NX_OVHD_PNEU_APU_BLEED_PB_HAS_FAULT", "L:A32NX_OVHD_PNEU_APU_BLEED_PB_IS_ON", PwShed),
            FbPb("AIRCOND_RAM_AIR", "L:A32NX_AIRCOND_RAMAIR_TOGGLE", "L:A32NX_AIRCOND_RAMAIR_FAULT", "L:A32NX_AIRCOND_RAMAIR_TOGGLE", PwShed, null, "L:A32NX_AIRCOND_RAMAIR_TOGGLE_LOCK"),
            FbPos("AIRCOND_X_BLEED", "L:A32NX_KNOB_OVHD_AIRCOND_XBLEED_Position", FbS3),
            // ── ANTI ICE, PROBE / WINDOW HEAT ──
            FbPb("ANTI_ICE_WING", "L:A32NX_BUTTON_OVHD_ANTI_ICE_WING_POSITION", "L:A32NX_PNEU_WING_ANTI_ICE_HAS_FAULT", "L:A32NX_PNEU_WING_ANTI_ICE_SYSTEM_SELECTED", PwShed, TogVc("A32NX_BUTTON_OVHD_ANTI_ICE_WING_POSITION", "ANTIICE_WING")),
            FbPb("ANTI_ICE_ENG1", "L:A32NX_BUTTON_OVHD_ANTI_ICE_ENG_1_POSITION", "@0", "L:A32NX_BUTTON_OVHD_ANTI_ICE_ENG_1_POSITION", PwAc1, TogVc("A32NX_BUTTON_OVHD_ANTI_ICE_ENG_1_POSITION", "ANTIICE_ENG1")),
            FbPb("ANTI_ICE_ENG2", "L:A32NX_BUTTON_OVHD_ANTI_ICE_ENG_2_POSITION", "@0", "L:A32NX_BUTTON_OVHD_ANTI_ICE_ENG_2_POSITION", PwAc2, TogVc("A32NX_BUTTON_OVHD_ANTI_ICE_ENG_2_POSITION", "ANTIICE_ENG2")),
            FbPb("PROBE_WINDOW_HEAT", "L:A32NX_MAN_PITOT_HEAT", null, "L:A32NX_MAN_PITOT_HEAT", PwAc2, TogVc("A32NX_MAN_PITOT_HEAT", "PROBESWINDOW")),
            // ── CABIN PRESS (MAN V/S 0 UP, 1, 2 DN, amb molla; LDG ELEV 0 … 18: elevació = (valor − 4) × 1000, AUTO a baix) ──
            FbPos("PRESS_MAN_VS_CTL", "L:A32NX_OVHD_PRESS_MAN_VS_CTL_SWITCH", FbS3, hold: true),
            FbPb("PRESS_MODE_SEL", "!L:A32NX_OVHD_PRESS_MODE_SEL_PB_IS_AUTO", "L:A32NX_OVHD_PRESS_MODE_SEL_PB_HAS_FAULT", "!L:A32NX_OVHD_PRESS_MODE_SEL_PB_IS_AUTO", PwEss),
            FbPos("PRESS_LDG_ELEV", "L:XMLVAR_KNOB_OVHD_CABINPRESS_LDGELEV", new double[] { 0, 2, 4, 6, 8, 10, 12, 14, 16, 18 },
                  (_, v) => $"{v:0} (>L:XMLVAR_KNOB_OVHD_CABINPRESS_LDGELEV) {(v - 4) * 1000:0} (>L:A32NX_OVHD_PRESS_LDG_ELEV_KNOB)"),
            FbPb("PRESS_DITCHING", "L:A32NX_OVHD_PRESS_DITCHING_PB_IS_ON", null, "L:A32NX_OVHD_PRESS_DITCHING_PB_IS_ON", PwEss, null, "L:A32NX_OVHD_PRESS_DITCHING_PB_IS_ON_LOCK"),
            // ── EXT LT (posició 0 = la de dalt) ──
            FbPos("EXT_LT_STROBE", "L:LIGHTING_STROBE_0", FbS3, (_, v) => AsoboLt("LIGHTING_STROBE_0", v)),   // 0 ON, 1 AUTO, 2 OFF
            FbPos("EXT_LT_BEACON", "A:LIGHT BEACON,Bool", FbU1, (_, v) => $"{v:0} (>K:BEACON_LIGHTS_SET)"),
            FbPos("EXT_LT_WING", "A:LIGHT WING,Bool", FbU1, (_, v) => $"0 {v:0} (>K:2:WING_LIGHTS_SET) 1 {v:0} (>K:2:WING_LIGHTS_SET)"),
            FbPos("EXT_LT_NAV_LOGO", "L:A32NX_LIGHTS_NAV_LOGO", FbU2, NavLogo),   // 2, 1, OFF
            FbPos("EXT_LT_RWY_TURN_OFF", "A:LIGHT TAXI:2,Bool", FbU1, (_, v) => $"2 {v:0} (>K:2:TAXI_LIGHTS_SET) 3 {v:0} (>K:2:TAXI_LIGHTS_SET)"),
            FbPos("EXT_LT_LAND_L", "L:LIGHTING_LANDING_2", FbS3, (_, v) => AsoboLt("LIGHTING_LANDING_2", v)),   // 0 ON, 1 OFF, 2 RETRACT
            FbPos("EXT_LT_LAND_R", "L:LIGHTING_LANDING_3", FbS3, (_, v) => AsoboLt("LIGHTING_LANDING_3", v)),
            FbPos("EXT_LT_NOSE", "L:LIGHTING_LANDING_1", FbS3, (_, v) => AsoboLt("LIGHTING_LANDING_1", v)),     // 0 T.O., 1 TAXI, 2 OFF
            // ── APU (START: momentani al FBW; a l'app, enfonsat mentre diu ON, com el Fenix) ──
            FbPb("APU_MASTER_SW", "L:A32NX_OVHD_APU_MASTER_SW_PB_IS_ON", "L:A32NX_OVHD_APU_MASTER_SW_PB_HAS_FAULT", "L:A32NX_OVHD_APU_MASTER_SW_PB_IS_ON", PwEss),
            FbPb("APU_START", "L:A32NX_OVHD_APU_START_PB_IS_ON", "L:A32NX_OVHD_APU_START_PB_IS_AVAILABLE", "L:A32NX_OVHD_APU_START_PB_IS_ON", PwEss,
                 "(L:A32NX_OVHD_APU_MASTER_SW_PB_IS_ON) if{ 1 (>L:A32NX_OVHD_APU_START_PB_IS_ON) }"),
            // ── INT LT (ANN LT 0 TEST, 1 BRT, 2 DIM; DOME BRT / DIM / OFF) i SIGNS (0 ON, 1 AUTO, 2 OFF) ──
            FbPos("INT_LT_OVHD_INTEG", "A:LIGHT POTENTIOMETER:86,percent", Lin(9, 0, 100), (_, v) => $"{v:0} 86 (>K:2:LIGHT_POTENTIOMETER_SET)"),   // (com FBW_Stepless_Potentiometer: no hi ha LIGHT_POTENTIOMETER_86_SET)
            FbPos("INT_LT_ICE_IND_STBY_COMPASS", "L:A32NX_STBY_COMPASS_LIGHT_TOGGLE", FbU1),
            FbPos("INT_LT_DOME", "A:LIGHT POTENTIOMETER:7,percent", new double[] { 100, 20, 0 },
                  (p, v) => $"{(p == 2 ? 0 : 1)} (>K:2:CABIN_LIGHTS_SET) {v:0} (>K:LIGHT_POTENTIOMETER_7_SET)"),
            FbPos("INT_LT_ANN_LT", "L:A32NX_OVHD_INTLT_ANN", FbS3),
            FbPos("SIGNS_SEAT_BELTS", "A:CABIN SEATBELTS ALERT SWITCH,Bool", FbU1,
                  (_, v) => $"(A:CABIN SEATBELTS ALERT SWITCH, Bool) {v:0} != if{{ (>K:CABIN_SEATBELTS_ALERT_SWITCH_TOGGLE) }} {v:0} (>L:XMLVAR_SWITCH_OVHD_INTLT_SEATBELT_Position)"),
            FbPos("SIGNS_NO_PED", "L:XMLVAR_SWITCH_OVHD_INTLT_NOSMOKING_Position", FbS3),
            FbPos("SIGNS_EMER_EXIT_LT", "L:XMLVAR_SWITCH_OVHD_INTLT_EMEREXIT_Position", FbS3),
            FbLight("SIGNS_EMER_EXIT_LT_PB", null, "L:XMLVAR_SWITCH_OVHD_INTLT_EMEREXIT_Position>1.5", PwEss),
            // ── columna dreta: COCKPIT DOOR, CARGO, VENT, ENG, WIPER ──
            FbPb("COCKPIT_DOOR_VIDEO", "L:A32NX_OVHD_COCKPITDOORVIDEO_TOGGLE", null, "!L:A32NX_OVHD_COCKPITDOORVIDEO_TOGGLE", PwAc1),
            FbLight("CARGO_SMOKE_FWD", "L:A32NX_FIRE_TEST_CARGO", "L:A32NX_FIRE_TEST_CARGO", PwShed),   // (SMOKE i DISCH amb el TEST; DISCH no queda encès després de descarregar: al FBW no fa res)
            FbLight("CARGO_SMOKE_AFT", "L:A32NX_FIRE_TEST_CARGO", "L:A32NX_FIRE_TEST_CARGO", PwShed),
            FbHeld("CARGO_SMOKE_TEST", "A32NX_FIRE_TEST_CARGO"),
            FbMom("CARGO_AGENT_FWD", "1 (>L:A32NX_CARGOSMOKE_FWD_DISCHARGED)", cover: "L:A32NX_CARGOSMOKE_DISCH1LOCK_TOGGLE"),
            FbMom("CARGO_AGENT_AFT", "1 (>L:A32NX_CARGOSMOKE_AFT_DISCHARGED)", cover: "L:A32NX_CARGOSMOKE_DISCH2LOCK_TOGGLE"),
            FbPb("VENT_BLOWER", "L:A32NX_VENTILATION_BLOWER_TOGGLE", "L:A32NX_VENTILATION_BLOWER_FAULT", "!L:A32NX_VENTILATION_BLOWER_TOGGLE", PwEss),
            FbPb("VENT_EXTRACT", "L:A32NX_VENTILATION_EXTRACT_TOGGLE", "L:A32NX_VENTILATION_EXTRACT_FAULT", "!L:A32NX_VENTILATION_EXTRACT_TOGGLE", PwEss),
            FbAuto("VENT_CAB_FANS", "A32NX_OVHD_VENT_CAB_FANS_PB_IS_ON", PwAc1, fault: false),
            FbPb("ENG_MAN_START1", "L:A32NX_ENGMANSTART1_TOGGLE", null, "L:A32NX_ENGMANSTART1_TOGGLE", PwEss, null, "L:A32NX_ENGMANSTART1_TOGGLE_LOCK"),
            FbPb("ENG_MAN_START2", "L:A32NX_ENGMANSTART2_TOGGLE", null, "L:A32NX_ENGMANSTART2_TOGGLE", PwEss, null, "L:A32NX_ENGMANSTART2_TOGGLE_LOCK"),
            FbWiper("WIPER_1", 77), FbWiper("WIPER_2", 80),
            FbHeld("RAIN_RPLNT_1", "A32NX_RAIN_REPELLENT_LEFT_ON"), FbHeld("RAIN_RPLNT_2", "A32NX_RAIN_REPELLENT_RIGHT_ON"),
            // PA (FBW_Airbus_PA_Button): no es prem; el llum de dalt s'encén 5 s quan la cabina queda a punt (CABIN READY)
            FbLight("PA_SYS", "L:A32NX_CABIN_READY&@CABIN", null, PwAc1),
            // (al FBW no fa res: CARGO AFT ISOL VALVE)
            FbLight("CARGO_AFT_ISOL_VALVE_2", "@0", "@0", PwShed),
        };

        static readonly Dictionary<string, FbOv> FbwOvhdById = FbwOvhd.ToDictionary(e => e.Id);

        // ── expressions ──
        /// <summary>Un terme: variable (índex a la lectura), negat, comparació (&lt; &gt; =) i valor.</summary>
        sealed record FbAtom(string Spec, bool Not, char Op, double Val);
        static readonly Dictionary<string, FbAtom[][]> _fbExpr = new();
        static FbAtom[][] FbParse(string e)
        {
            if (_fbExpr.TryGetValue(e, out var p)) return p;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            p = e.Split('|').Select(or => or.Split('&').Select(t =>
            {
                bool not = t.StartsWith('!'); if (not) t = t[1..];
                int k = t.IndexOfAny(new[] { '<', '>', '=' });
                return k < 0 ? new FbAtom(t, not, ' ', 0) : new FbAtom(t[..k], not, t[k], double.Parse(t[(k + 1)..], ic));
            }).ToArray()).ToArray();
            return _fbExpr[e] = p;
        }
        static IEnumerable<string> FbSpecs(string? e) => e == null ? Enumerable.Empty<string>() : FbParse(e).SelectMany(a => a).Select(a => a.Spec).Where(s => s[0] != '@');
        /// <summary>
        /// Pampallugues com el FBW: "@BLINK" (posat l'últim d'un "&amp;") és cert quan (E:ABSOLUTE TIME) 1 % &gt; 0.4.
        /// Si s'hi arriba (la resta del "&amp;" és certa), cal repintar sovint (_fbBlinkSeen).
        /// </summary>
        bool _fbBlinkSeen;
        bool _fbCabWas; DateTime _fbCabT;   // "@CABIN": cert els 5 s després que CABIN_READY i TO_CONFIG_NORMAL passin a ser certs
        const string FbCab = "L:A32NX_CABIN_READY", FbToCfg = "L:A32NX_TO_CONFIG_NORMAL";
        bool FbEval(string e, double[] v)
        {
            foreach (var and in FbParse(e))
            {
                bool all = true;
                foreach (var a in and)
                {
                    if (a.Spec == "@BLINK")
                    {
                        _fbBlinkSeen = true;
                        if ((DateTime.Now.TimeOfDay.TotalSeconds % 1.0 > 0.4) == a.Not) { all = false; break; }
                        continue;
                    }
                    if (a.Spec == "@0") { if (!a.Not) { all = false; break; } continue; }   // mai (només amb la prova de llums)
                    if (a.Spec == "@CABIN")
                    {
                        bool c5 = (DateTime.Now - _fbCabT).TotalSeconds < 5;
                        if (c5) _fbBlinkSeen = true;   // (repinta fins que passin els 5 s)
                        if (c5 == a.Not) { all = false; break; }
                        continue;
                    }
                    double x = v[_fbIdx[a.Spec]];
                    bool b = a.Op switch { '<' => x < a.Val, '>' => x > a.Val, '=' => Math.Abs(x - a.Val) < 0.01, _ => x > 0.5 };
                    if (b == a.Not) { all = false; break; }
                }
                if (all) return true;
            }
            return false;
        }

        // ── lectura ──
        const int FbwOvhdReads = 400;
        const uint FbwOvhdDef = 7305, FbwOvhdReq = 7305;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct FbwOvhdStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = FbwOvhdReads)] public double[] v; }
        private double[]? _fbOvhd;
        private readonly Dictionary<string, int> _fbIdx = new();
        const string FbAnn = "L:A32NX_OVHD_INTLT_ANN", FbDc2 = "L:A32NX_ELEC_DC_2_BUS_IS_POWERED";
        const string FbBat1 = "L:A32NX_ELEC_BAT_1_POTENTIAL", FbBat2 = "L:A32NX_ELEC_BAT_2_POTENTIAL";

        private void RegisterFbwOvhd()
        {
            if (simconnect == null) return;
            // polsadors que al FBW no queden enfonsats (momentanis i només llum): a l'app tornen de seguida
            foreach (var e in FbwOvhd)
                if (e.K is FbK.Mom or FbK.Light) panelAIR1000.A320OverheadControl.FbwShortPress.Add(e.Id);
            // tapes que l'app mou només quan el FBW ho confirma (les que tenen variable coneguda)
            foreach (var e in FbwOvhd) if (e.Cover != null && !FbLockCover(e)) panelAIR1000.A320OverheadControl.FbwSimGuards.Add(e.Id);
            var specs = new List<string> { FbAnn, FbDc2, FbBat1, FbBat2, FbCab, FbToCfg, FbHot1 };
            foreach (var m in FbwMain)
                foreach (var x in new[] { m.U, m.L, m.PwU, m.PwL, m.Key, m.In }) specs.AddRange(FbSpecs(x));
            foreach (var e in FbwOvhd)
            {
                if (e.K == FbK.Pos) { if (e.In != null) specs.Add(e.In); }
                else specs.AddRange(FbSpecs(e.In));
                specs.AddRange(FbSpecs(e.U)); specs.AddRange(FbSpecs(e.L)); specs.AddRange(FbSpecs(e.Pwr));
                if (e.Cover != null) specs.Add(e.Cover);
                if (e.Extra != null) specs.AddRange(e.Extra);
                // (diagnosi) també les L-var que escriuen les ordres: al registre d'ordres es veu si han canviat
                foreach (var o in new[] { e.Down, e.Up })
                    if (o != null)
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(o, @"\(>L:([A-Za-z0-9_]+)"))
                            specs.Add("L:" + m.Groups[1].Value);
            }
            specs.Add("L:A32NX_OVHD_APU_START_PB_IS_ON");
            // (diagnosi) IDG connectat (sistemes del FBW): al registre d'ordres es veu si el polsador IDG l'ha desconnectat
            specs.Add("L:A32NX_ELEC_ENG_GEN_1_IDG_IS_CONNECTED"); specs.Add("L:A32NX_ELEC_ENG_GEN_2_IDG_IS_CONNECTED");
            _fbIdx.Clear();
            var names = new List<string>();
            foreach (var s in specs) if (!_fbIdx.ContainsKey(s)) { _fbIdx[s] = names.Count; names.Add(s); }
            _fbNames = names.ToArray();
            StartFbwTick();
            if (names.Count > FbwOvhdReads)
            {
                try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FBW OVHD] massa variables ({names.Count} > {FbwOvhdReads}): overhead sense lectura"); } catch { }
                _fbIdx.Clear();
                return;
            }
            var def = (DEFINITIONS)FbwOvhdDef;
            for (int i = 0; i < FbwOvhdReads; i++)
            {
                string s = names[Math.Min(i, names.Count - 1)];   // (farciment: la mateixa mida que l'estructura)
                float eps = s.Contains("POTENTIAL") ? 0.05f : s.Contains("percent") || s.Contains("psi") ? 0.5f : s.Contains("pound") ? 5f : 0f;
                if (s.StartsWith("L:")) simconnect.AddToDataDefinition(def, s, "Number", SIMCONNECT_DATATYPE.FLOAT64, eps, SimConnect.SIMCONNECT_UNUSED);
                else
                {
                    string n = s[2..], unit = "Number";
                    int c = n.IndexOf(','); if (c >= 0) { unit = n[(c + 1)..]; n = n[..c]; }
                    simconnect.AddToDataDefinition(def, n, unit, SIMCONNECT_DATATYPE.FLOAT64, eps, SimConnect.SIMCONNECT_UNUSED);
                }
            }
            simconnect.RegisterDataDefineStruct<FbwOvhdStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)FbwOvhdReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        private void OnFbwOvhd(double[] v)
        {
            if (_xp != null && _xp.A320Loaded) return;
            _fbOvhd = v;
            try { FbLogTrack(v); } catch { }
            ApplyFbwOvhd();
        }

        /// <summary>
        /// (Pere 2026-12-14) Tapes amb _LOCK: la posició de la tapa del VC és una variable interna de la peça (O:SwitchState), que
        /// des de fora no es pot ni llegir ni escriure; el FBW només commuta _LOCK a cada clic del VC. Si l'app l'escrivia, la tapa
        /// del VC no es movia i _LOCK quedava del revés (l'app mostrava oberta la que al VC era tancada). Per això l'app no
        /// l'escriu mai: un clic al VC mou la tapa de l'app, i la tapa tocada a l'app només s'obre a l'app.
        /// </summary>
        static bool FbLockCover(FbOv e) => e.Cover != null && e.Cover.EndsWith("_LOCK");
        private panelAIR1000.A320OverheadControl? _fbLockOv;
        private readonly Dictionary<string, double> _fbLockSeen = new();   // última lectura: només un canvi (clic al VC) mou la tapa

        private void ApplyFbwOvhd()
        {
            var ov = _a320Overhead;
            if (!IsA320FBW() || _fbLockOv != ov) { _fbLockSeen.Clear(); _fbLockOv = ov; }
            if (ov == null || _fbOvhd is not double[] v || _fbIdx.Count == 0 || !IsA320FBW() || (_xp != null && _xp.A320Loaded)) return;
            try { WriteFbwOvhdState(v); } catch { }   // (diagnosi: com a molt un cop per segon)
            _fbBlinkSeen = false;
            ov.BeginBatch();
            try { ApplyFbwOvhdCore(ov, v); } finally { ov.EndBatch(); }
        }

        // rellotge de 100 ms: repinta les llegendes que fan pampallugues i tanca les entrades del registre d'ordres
        private System.Windows.Forms.Timer? _fbTick;
        private void StartFbwTick()
        {
            if (_fbTick != null) return;
            _fbTick = new System.Windows.Forms.Timer { Interval = 100 };
            _fbTick.Tick += (_, _) =>
            {
                try
                {
                    if (_fbBlinkSeen) ApplyFbwOvhd();
                    FbLogFlush();
                }
                catch { }
            };
            _fbTick.Start();
        }

        // ── registre d'ordres (diagnosi, fbw_cmd_log.txt): què canvia al FBW en els 2 s després de cada ordre de l'app ──
        sealed class FbLogEntry { public DateTime T; public string Id = "", Cmd = ""; public double[] Snap = Array.Empty<double>(); public readonly Dictionary<int, double> Ch = new(); }
        private readonly List<FbLogEntry> _fbLog = new();
        private string[] _fbNames = Array.Empty<string>();

        private void FbLogStart(string id, string cmd)
        {
            if (!Diag.On || _fbOvhd is not double[] v) return;
            _fbLog.Add(new FbLogEntry { T = DateTime.Now, Id = id, Cmd = cmd, Snap = (double[])v.Clone() });
        }
        private void FbLogTrack(double[] v)
        {
            foreach (var en in _fbLog)
                for (int i = 0; i < _fbNames.Length && i < v.Length; i++)
                    if (!en.Ch.ContainsKey(i) && Math.Abs(v[i] - en.Snap[i]) > 1e-6 && !FbLogNoise(_fbNames[i])) en.Ch[i] = v[i];
        }
        static bool FbLogNoise(string n) => n.Contains("POTENTIAL") || n.Contains("PRESSURE") || n.Contains("TANK WEIGHT") || n.Contains("VALVE OPEN");
        private void FbLogFlush()
        {
            if (_fbLog.Count == 0) return;
            var now = DateTime.Now;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            for (int k = _fbLog.Count - 1; k >= 0; k--)
            {
                var en = _fbLog[k];
                if ((now - en.T).TotalSeconds < 2) continue;
                _fbLog.RemoveAt(k);
                double[] cur = _fbOvhd ?? en.Snap;
                string ch = en.Ch.Count == 0 ? "   (cap canvi al FBW)"
                    : string.Concat(en.Ch.OrderBy(c => c.Key).Select(c =>
                        $"\r\n      {_fbNames[c.Key]}: {en.Snap[c.Key].ToString("0.###", ic)} -> {c.Value.ToString("0.###", ic)}" +
                        (Math.Abs(cur[c.Key] - c.Value) > 1e-6 ? $" (ara {cur[c.Key].ToString("0.###", ic)})" : "")));
                sb.Insert(0, $"{en.T:HH:mm:ss.f}  {en.Id} {en.Cmd}{ch}\r\n");
            }
            if (sb.Length > 0) try { System.IO.File.AppendAllText("fbw_cmd_log.txt", sb.ToString()); } catch { }
        }

        private void ApplyFbwOvhdCore(panelAIR1000.A320OverheadControl ov, double[] v)
        {
            double G(string s) => v[_fbIdx[s]];
            // prova de llums (ANN LT a TEST amb DC 2): totes les llegendes que el FBW té
            bool test = Math.Abs(G(FbAnn)) < 0.5 && G(FbDc2) > 0.5;
            bool hot = G(FbHot1) > 0.5, shed = G(PwShed) > 0.5;
            if (!shed) _fbAtc = null;
            if (test != _fbTest || hot != _fbHot1 || shed != _fbShed) { _fbTest = test; _fbHot1 = hot; _fbShed = shed; ApplyFbwTestDisplays(); }
            float on = Math.Abs(G(FbAnn) - 2) < 0.5 ? 0.55f : 1f;   // ANN LT a DIM: les llegendes baixen de to
            bool cab = G(FbCab) > 0.5 && G(FbToCfg) > 0.5;
            if (cab && !_fbCabWas) _fbCabT = DateTime.Now;
            _fbCabWas = cab;
            foreach (var m in FbwMain)
                try
                {
                    bool Pw(string? p) => p == null || FbEval(p, v);
                    float? Mn(string? x, string? p) => x == null ? null : (FbEval(x, v) || test) && Pw(p) ? on : 0f;
                    if (m.Key != null) ov.SetLight(m.Id, (FbEval(m.Key, v) || test) && Pw(m.PwU));
                    else ov.SetLegend(m.Id, Mn(m.U, m.PwU), Mn(m.L, m.PwL));
                    if (m.In != null) ov.SetPosition(m.Id, FbEval(m.In, v) ? 1 : 0);
                }
                catch (Exception ex)
                {
                    if (_fbErr.Add(m.Id))
                        try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FBW OVHD] {m.Id}: {ex.GetType().Name} {ex.Message}"); } catch { }
                }
            foreach (var e in FbwOvhd)
            try
            {
                bool pw = e.Pwr == null || FbEval(e.Pwr, v);
                float? Lit(string? x) => x == null ? null : ((FbEval(x, v) || test) && pw ? on : 0f);
                float? u = Lit(e.U), l = Lit(e.L);
                if (u != null || l != null) ov.SetLegend(e.Id, u, l);
                switch (e.K)
                {
                    case FbK.Lat:
                    case FbK.Fire:
                        ov.SetPosition(e.Id, FbEval(e.In!, v) ? 1 : 0);
                        break;
                    case FbK.Pos:
                        ov.SetPosition(e.Id, e.Calc != null ? e.Calc(G) : Nearest(e.Map!, G(e.In!)));
                        break;
                }
                if (e.Cover != null)
                {
                    double cv = G(e.Cover);
                    bool same = FbLockCover(e) && _fbLockSeen.TryGetValue(e.Id, out double was) && Math.Abs(was - cv) < 0.5;
                    if (!same) ov.SetPosition(e.Id + "_GUARD", cv > 0.5 ? 1 : 0);
                    if (FbLockCover(e)) _fbLockSeen[e.Id] = cv;
                }
            }
            catch (Exception ex)
            {
                // un element trencat no ha d'aturar la resta de l'overhead (es registra un cop per element)
                if (_fbErr.Add(e.Id))
                    try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FBW OVHD] {e.Id}: {ex.GetType().Name} {ex.Message}"); } catch { }
            }
            // pantalles BAT 1 / BAT 2 (com el FBW: amb la prova de llums, 88.8)
            static string Volt(double x) => x < 0.5 ? "" : x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            ov.SetDisplay("ELEC_BAT1_V", test ? "88.8" : Volt(G(FbBat1)));
            ov.SetDisplay("ELEC_BAT2_V", test ? "88.8" : Volt(G(FbBat2)));
            static int Nearest(double[] map, double x)
            {
                int best = 0;
                for (int i = 1; i < map.Length; i++) if (Math.Abs(map[i] - x) < Math.Abs(map[best] - x)) best = i;
                return best;
            }
        }

        // ── pantalles amb la prova de llums (ANN LT a TEST i corrent al DC 2), com el FBW ──
        private bool _fbTest, _fbHot1 = true, _fbShed = true;
        const string FbHot1 = "L:A32NX_ELEC_DC_HOT_1_BUS_IS_POWERED";
        private void ApplyFbwTestDisplays()
        {
            var ov = _a320Overhead; if (ov == null || !IsA320FBW()) return;
            ApplyMsfsRmp(); ApplyMsfsAcp();
            if (_msXpdr != null) ov.SetDisplay("PED_ATC_CODE", FbwXpdrText());
            if (_msFcu != null) ov.SetFcu(FbwTestFcu(_msFcu));
            if (_a320Baro is A320BaroStruct b) ov.SetBaro(b.powered > 0.5, FbwBaroMode(b), b.value, b.isInhg > 0.5);
            FbwSetClock(ov);
        }
        private string FbwXpdrText() => string.IsNullOrEmpty(_msXpdr) || !_fbShed ? "" : _fbTest ? "8888" : _fbAtc ?? _msXpdr;
        // codi ATC a mig teclejar: el FBW no el publica (atc.js); aquí se segueix el mateix procediment amb les tecles premudes a
        // l'app. CLR treu una xifra i, premut un altre cop, totes; amb 4 xifres s'envia; al cap de 7 s sense tocar res, el codi actual.
        private string? _fbAtc; private bool _fbAtcClr;
        private System.Windows.Forms.Timer? _fbAtcTimer;
        private void FbwAtcKey(string k)
        {
            if (string.IsNullOrEmpty(_msXpdr) || !_fbShed) { _fbAtc = null; return; }
            if (_fbAtc is { Length: >= 4 }) _fbAtc = null;
            if (k == "CLR")
            {
                if (_fbAtc is not { Length: 0 })
                {
                    _fbAtc = _fbAtcClr ? "" : (_fbAtc ?? _msXpdr)[..^1];
                    _fbAtcClr = !_fbAtcClr;
                }
            }
            else if (_fbAtc != null) { _fbAtcClr = false; _fbAtc += k; }
            else return;
            if (_fbAtcTimer == null)
            {
                _fbAtcTimer = new System.Windows.Forms.Timer();
                _fbAtcTimer.Tick += (_, _) => { _fbAtcTimer.Stop(); _fbAtc = null; FbwShowXpdr(); };
            }
            _fbAtcTimer.Stop(); _fbAtcTimer.Interval = _fbAtc.Length >= 4 ? 1500 : 7000; _fbAtcTimer.Start();
            FbwShowXpdr();
        }
        private void FbwShowXpdr() { if (_msXpdr != null && IsA320FBW()) _a320Overhead?.SetDisplay("PED_ATC_CODE", FbwXpdrText()); }
        private panelAIR1000.FcuState FbwTestFcu(panelAIR1000.FcuState s) => _fbTest && IsA320FBW() && s.On ? s with { Test = true } : s;
        private int FbwBaroMode(A320BaroStruct b) => _fbTest && IsA320FBW() && b.powered > 0.5 ? 3 : (int)Math.Round(b.mode);
        /// <summary>Rellotge (clock.js del FBW): apagat sense DC ESS; text en blanc sense DC HOT 1; amb la prova de llums, tot 8.</summary>
        private void FbwSetClock(panelAIR1000.A320OverheadControl ov)
        {
            if (_msClock is not var (c, u, e)) return;
            if (_msFcu is { On: false }) ov.SetClock("", "", "");   // (el FCU i el rellotge, tots dos al DC ESS)
            else if (_fbTest) ov.SetClock("88:88", "88:88:88", "88:88");
            else ov.SetClock(_fbHot1 ? c : "", _fbHot1 ? u : "", _fbHot1 ? e : "");
        }

        private readonly HashSet<string> _fbErr = new();
        private System.Windows.Forms.Timer? _fbHoldTimer;
        private DateTime _fbOvhdStateT;
        /// <summary>Foto de l'estat (fbw_ovhd_state.txt, com a molt un cop per segon): cada variable llegida i l'estat de l'app.</summary>
        private void WriteFbwOvhdState(double[] v)
        {
            if (!Diag.On || (DateTime.Now - _fbOvhdStateT).TotalSeconds < 1) return;
            _fbOvhdStateT = DateTime.Now;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder($"{DateTime.Now:HH:mm:ss}" + Environment.NewLine);
            foreach (var kv in _fbIdx) sb.Append($"{kv.Key} = {v[kv.Value].ToString("0.###", ic)}" + Environment.NewLine);
            sb.Append(Environment.NewLine);
            foreach (var e in FbwOvhd) sb.Append($"{e.Id,-28} {e.K,-5} APP {_a320Overhead?.DbgState(e.Id)}" + Environment.NewLine);
            try { System.IO.File.WriteAllText("fbw_ovhd_state.txt", sb.ToString()); } catch { }
            try { if (System.IO.File.Exists("ovhd_render.flag")) { System.IO.File.Delete("ovhd_render.flag"); _a320Overhead?.DbgRender("fbw_ovhd.png"); } } catch { }
        }

        /// <summary>Ordre de l'overhead nou cap al FBW. Retorna true si l'ha gestionada.</summary>
        private bool TrySendFbwOvhd(string id, string cmd)
        {
            if (id.StartsWith("ACP_")) return true;   // (l'ACP de l'overhead no fa res al FBW)
            if (id.EndsWith("_GUARD") && (cmd == "OPEN" || cmd == "CLOSE"))
            {
                if (!FbwOvhdById.TryGetValue(id[..^6], out var g)) return false;
                FbLogStart(id, cmd);
                if (g.Cover != null && !FbLockCover(g)) SendGenericRpn($"{(cmd == "OPEN" ? 1 : 0)} (>{g.Cover})");
                return true;
            }
            if (!FbwOvhdById.TryGetValue(id, out var e)) return false;
            FbLogStart(id, cmd);
            switch (e.K)
            {
                case FbK.Lat:
                case FbK.Fire:
                    if (cmd != "PUSH") break;
                    // APU START: el FBW només l'accepta amb el MASTER SW a ON (es mira amb la lectura i s'envia sense condició)
                    if (e.Id == "APU_START")
                    {
                        if (_fbOvhd is double[] fv && _fbIdx.TryGetValue("L:A32NX_OVHD_APU_MASTER_SW_PB_IS_ON", out int mi) && fv[mi] > 0.5)
                            SendGenericRpn("1 (>L:A32NX_OVHD_APU_START_PB_IS_ON)");
                        break;
                    }
                    SendGenericRpn(e.Down!);
                    break;
                case FbK.Mom:
                    if (cmd == "PUSH")
                    {
                        if (e.Down != null) SendGenericRpn(e.Down);
                        if (e.Up is string up) Task.Delay(150).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(up))); } catch { } });
                    }
                    else if (cmd == "DOWN") { if (e.Down != null) SendGenericRpn(e.Down); }
                    else if (cmd == "UP") { if (e.Up != null) SendGenericRpn(e.Up); }
                    break;
                case FbK.Pos:
                    // palanca amb molla mantinguda (MAN V/S): mentre el dit hi és es reescriu cada 45 ms (el FBW la torna
                    // sola al mig); en aixecar el dit, al mig
                    if (e.Hold && cmd.StartsWith("HOLD:") && int.TryParse(cmd.AsSpan(5), out int hp) && hp >= 0 && hp < e.Map!.Length)
                    {
                        string hold = e.SetPos != null ? e.SetPos(hp, e.Map[hp]) : $"{e.Map[hp].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)} (>{e.In})";
                        _fbHoldTimer?.Stop();
                        _fbHoldTimer = new System.Windows.Forms.Timer { Interval = 45 };
                        _fbHoldTimer.Tick += (_, _) => SendGenericRpn(hold);
                        SendGenericRpn(hold);
                        _fbHoldTimer.Start();
                        break;
                    }
                    if (e.Hold && cmd == "RELEASE")
                    {
                        _fbHoldTimer?.Stop(); _fbHoldTimer?.Dispose(); _fbHoldTimer = null;
                        SendGenericRpn(e.SetPos != null ? e.SetPos(1, e.Map![1]) : $"{e.Map![1].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)} (>{e.In})");
                        break;
                    }
                    if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int p) && p >= 0 && p < e.Map!.Length)
                    {
                        string Rpn(int i) => e.SetPos != null ? e.SetPos(i, e.Map[i]) : $"{e.Map[i].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)} (>{e.In})";
                        SendGenericRpn(Rpn(p));
                        // palanca amb molla (Hold): el FBW (ASOBO_GT_Switch_3States momentani) es torna a posar sol al mig,
                        // així que mentre l'app la té amunt / avall es reescriu cada 45 ms; als 225 ms torna a la del mig
                        if (e.Hold && p != 1)
                        {
                            string hold = Rpn(p), back = Rpn(1);
                            for (int t = 45; t < 225; t += 45)
                                Task.Delay(t).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(hold))); } catch { } });
                            Task.Delay(225).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(back))); } catch { } });
                        }
                    }
                    break;
            }
            return true;
        }
    }
}
