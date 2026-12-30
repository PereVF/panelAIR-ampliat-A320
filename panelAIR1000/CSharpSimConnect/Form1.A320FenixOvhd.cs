using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.FlightSimulator.SimConnect;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-05) Overhead nou del Fenix A320 a l'MSFS, en els dos sentits. Noms i tipus presos dels fitxers del Fenix
    /// (FNX32X_Interior.xml, FNX320_Interior_IAE.xml / _CFM.xml i Templates/Interactions.xml):
    ///  - Button_Latched: (L:x) ! (>L:x); 1 = polsador enfonsat. Llegendes I_..._U (de dalt) i I_..._L (de baix).
    ///  - Button_Momentary: comptador, ++ en prémer i ++ en deixar anar (aquí, Inc i Even 150 ms després).
    ///  - Tapes: L:&lt;var&gt;_Cover (1 = oberta).
    ///  - Switch_3Position / Knob_3Position: 0 … 2 en l'ordre dels ANIMTIP (0 = la de baix a les palanques).
    ///  - Knob_Increment: 0 … 1 (LDG ELEV −3 … 14).
    /// L'ACP i l'RMP de l'overhead són el tercer ACP / RMP del Fenix (ASP3, PED_RMP3): es fan amb el codi dels del pedestal.
    /// </summary>
    public partial class frmMain
    {
        enum FxK { Lat, Mom, MomIn, MomOut, Fire, Pos, Ana, Light }

        /// <summary>
        /// Un element de l'overhead: Id de l'app, L-var del Fenix, tipus, llegendes (I-vars de dalt / de baix), tapa,
        /// valors del Fenix per a cada posició de l'app (Pos / Ana) i palanca amb molla (Hold: torna sola a la del mig).
        /// MomIn / MomOut: momentani al Fenix però polsador fix a l'app: enfonsat segons la llegenda de baix (ON / OFF).
        /// </summary>
        sealed record FxOv(string Id, string? Var, FxK K, string? U, string? L, bool Cover, double[]? Map, bool Hold);

        static string Iv(string v, string sfx) => "I" + v[1..] + sfx;
        static FxOv OvLat(string id, string v, string lt = "UL", bool cover = false) =>
            new(id, v, FxK.Lat, lt.Contains('U') ? Iv(v, "_U") : null, lt.Contains('L') ? Iv(v, "_L") : null, cover, null, false);
        static FxOv OvMom(string id, string v, string lt = "", bool cover = false, FxK k = FxK.Mom) =>
            new(id, v, k, lt.Contains('U') ? Iv(v, "_U") : null, lt.Contains('L') ? Iv(v, "_L") : null, cover, null, false);
        static FxOv OvPos(string id, string v, double[] map, bool hold = false) => new(id, v, FxK.Pos, null, null, false, map, hold);
        static FxOv OvAna(string id, string v, double[] map) => new(id, v, FxK.Ana, null, null, false, map, false);
        static FxOv OvLight(string id, string? u, string? l = null) => new(id, null, FxK.Light, u, l, false, null, false);
        static double[] Lin(int n, double a, double b) => Enumerable.Range(0, n).Select(i => a + (b - a) * i / (n - 1)).ToArray();
        // palanques de l'app: posició 0 = la de dalt
        static readonly double[] Up1 = { 1, 0 }, Up2 = { 2, 1, 0 }, Same2 = { 0, 1 }, Same3 = { 0, 1, 2 };

        static readonly FxOv[] FenixOvhd =
        {
            // ── ELEC ──
            OvLat("ELEC_BAT1", "S_OH_ELEC_BAT1"), OvLat("ELEC_BAT2", "S_OH_ELEC_BAT2"),
            OvLat("ELEC_COMMERCIAL", "S_OH_ELEC_COMMERCIAL"), OvLat("ELEC_GALLEY", "S_OH_ELEC_GALY"),
            OvLat("ELEC_GEN1", "S_OH_ELEC_GEN1"), OvLat("ELEC_GEN2", "S_OH_ELEC_GEN2"),
            OvLat("ELEC_APU_GEN", "S_OH_ELEC_APU_GENERATOR"), OvLat("ELEC_AC_ESS_FEED", "S_OH_ELEC_AC_ESS_FEED"),
            OvMom("ELEC_BUS_TIE", "S_OH_ELEC_BUSTIE", "L"),   // (Pere 2026-12-06: momentani també a l'app)
            OvMom("ELEC_EXT_PWR", "S_OH_ELEC_EXT_PWR", "UL", k: FxK.MomIn),
            OvMom("ELEC_IDG1", "S_OH_ELEC_IDG1", "U", cover: true), OvMom("ELEC_IDG2", "S_OH_ELEC_IDG2", "U", cover: true),
            OvLat("EMER_GEN1_LINE", "S_OH_ELEC_GEN1_LINE"),
            OvMom("EMER_GEN_TEST", "S_OH_ELEC_EMER_GEN_TEST", cover: true),
            OvMom("EMER_MAN_ON", "S_OH_ELEC_EMER_GEN_MAN_ON", cover: true),
            OvLight("EMER_RAT_EMER_GEN", "I_OH_ELEC_EMERG_GEN_FAULT"),
            // ── ADIRS (IR / ADR: momentanis al Fenix i a l'app, tornen enrere, Pere 2026-12-05; mode 0 OFF, 1 NAV, 2 ATT) ──
            OvMom("ADIRS_IR1", "S_OH_NAV_IR1_SWITCH", "UL"), OvMom("ADIRS_IR2", "S_OH_NAV_IR2_SWITCH", "UL"),
            OvMom("ADIRS_IR3", "S_OH_NAV_IR3_SWITCH", "UL"),
            OvMom("ADIRS_ADR1", "S_OH_NAV_ADR1", "UL"), OvMom("ADIRS_ADR2", "S_OH_NAV_ADR2", "UL"),
            OvMom("ADIRS_ADR3", "S_OH_NAV_ADR3", "UL"),
            OvPos("ADIRS_IR1_MODE", "S_OH_NAV_IR1_MODE", Same3), OvPos("ADIRS_IR2_MODE", "S_OH_NAV_IR2_MODE", Same3),
            OvPos("ADIRS_IR3_MODE", "S_OH_NAV_IR3_MODE", Same3),
            OvLight("ADIRS_ON_BAT", "I_OH_NAV_ADIRS_ON_BAT"),
            // ── FLT CTL ──
            OvLat("FLTCTL_ELAC1", "S_OH_FLT_CTL_ELAC_1"), OvLat("FLTCTL_ELAC2", "S_OH_FLT_CTL_ELAC_2"),
            OvLat("FLTCTL_SEC1", "S_OH_FLT_CTL_SEC_1"), OvLat("FLTCTL_SEC2", "S_OH_FLT_CTL_SEC_2"), OvLat("FLTCTL_SEC3", "S_OH_FLT_CTL_SEC_3"),
            OvLat("FLTCTL_FAC1", "S_OH_FLT_CTL_FAC_1"), OvLat("FLTCTL_FAC2", "S_OH_FLT_CTL_FAC_2"),
            // ── columna esquerra: EVAC, GPWS, RCDR, OXYGEN, CALLS ──
            OvLat("EVAC_COMMAND", "S_OH_EVAC_COMMAND", cover: true),
            OvMom("EVAC_HORN_SHUTOFF", "S_OH_EVAC_HORN_SHUTOFF"),
            OvPos("EVAC_CAPT_PURS", "S_OH_EVAC_CAPT_PURSER", Same2),   // (Pere 2026-12-05: 1 = CAPT, a baix)
            OvLat("GPWS_TERR", "S_OH_GPWS_TERR"), OvLat("GPWS_SYS", "S_OH_GPWS_SYS"),
            OvLat("GPWS_GS_MODE", "S_OH_GPWS_GS_MODE", "L"), OvLat("GPWS_FLAP_MODE", "S_OH_GPWS_FLAP_MODE", "L"),
            OvLat("GPWS_LDG_FLAP3", "S_OH_GPWS_LDG_FLAP3", "L"),
            OvMom("RCDR_GND_CTL", "S_OH_RCRD_GND_CTL", "L", k: FxK.MomIn),
            OvMom("RCDR_CVR_ERASE", "S_OH_RCRD_ERASE"), OvMom("RCDR_CVR_TEST", "S_OH_RCRD_TEST"),
            OvLat("OXY_CREW_SUPPLY", "S_OH_OXYGEN_CREW_OXYGEN", "L"),
            OvLat("OXY_HIGH_ALT_LANDING", "S_OH_OXYGEN_HIGH_ALT", "L", cover: true),
            OvMom("OXY_MASK_MAN_ON", "S_OH_OXYGEN_MASK_MAN_ON", cover: true),
            OvLight("OXY_PASSENGER", "I_OH_OXYGEN_PASSENGER_U"),
            OvMom("CALLS_MECH", "S_OH_CALLS_MECH"), OvMom("CALLS_ALL", "S_OH_CALLS_ALL"),
            OvMom("CALLS_FWD", "S_OH_CALLS_FWD"), OvMom("CALLS_AFT", "S_OH_CALLS_AFT"),
            OvLat("CALLS_EMER", "S_OH_CALLS_EMER", cover: true),
            // ── FIRE (polsador gran: Button_Fire = Latched amb tapa, 1 = estirat; llum I_OH_FIRE_x_BUTTON) ──
            OvMom("ENG1_AGENT1", "S_OH_FIRE_ENG1_AGENT1", "UL"), OvMom("ENG1_AGENT2", "S_OH_FIRE_ENG1_AGENT2", "UL"),
            OvMom("ENG2_AGENT1", "S_OH_FIRE_ENG2_AGENT1", "UL"), OvMom("ENG2_AGENT2", "S_OH_FIRE_ENG2_AGENT2", "UL"),
            OvMom("APU_AGENT", "S_OH_FIRE_APU_AGENT", "UL"),
            OvMom("ENG1_FIRE_TEST", "S_OH_FIRE_ENG1_TEST"), OvMom("ENG2_FIRE_TEST", "S_OH_FIRE_ENG2_TEST"),
            OvMom("APU_FIRE_TEST", "S_OH_FIRE_APU_TEST"),
            new("ENG1_FIRE", "S_OH_FIRE_ENG1_BUTTON", FxK.Fire, "I_OH_FIRE_ENG1_BUTTON", null, true, null, false),
            new("ENG2_FIRE", "S_OH_FIRE_ENG2_BUTTON", FxK.Fire, "I_OH_FIRE_ENG2_BUTTON", null, true, null, false),
            // (Pere 2026-12-06) l'APU té un segon llum, el de quan va amb bateries (VAR_NAME_LIT_BATTERY): s'encén si n'hi ha un dels dos
            new("APU_FIRE", "S_OH_FIRE_APU_BUTTON", FxK.Fire, "I_OH_FIRE_APU_BUTTON", "I_OH_FIRE_APU_BUTTON_ON_BATT", true, null, false),
            // ── HYD (Y ELEC PUMP: momentani al Fenix) ──
            OvLat("HYD_ENG1_PUMP", "S_OH_HYD_ENG_1_PUMP"), OvLat("HYD_ENG2_PUMP", "S_OH_HYD_ENG_2_PUMP"),
            OvLat("HYD_PTU", "S_OH_HYD_PTU"),
            OvLat("HYD_BLUE_ELEC_PUMP", "S_OH_HYD_BLUE_ELEC_PUMP", cover: true),
            OvMom("HYD_YELLOW_ELEC_PUMP", "S_OH_HYD_YELLOW_ELEC_PUMP", "UL"),   // (Pere 2026-12-06: momentani també a l'app)
            OvLat("HYD_RAT_MAN_ON", "S_OH_HYD_RAT_MAN_ON", "", cover: true),
            // ── FUEL (llums de les bombes de les ales: FNX320_Interior_IAE.xml / _CFM.xml) ──
            OvLat("FUEL_L_TK_PUMP1", "S_OH_FUEL_LEFT_1"), OvLat("FUEL_L_TK_PUMP2", "S_OH_FUEL_LEFT_2"),
            OvLat("FUEL_R_TK_PUMP1", "S_OH_FUEL_RIGHT_1"), OvLat("FUEL_R_TK_PUMP2", "S_OH_FUEL_RIGHT_2"),
            OvLat("FUEL_CTR_TK_L_XFR", "S_OH_FUEL_CENTER_1"), OvLat("FUEL_CTR_TK_R_XFR", "S_OH_FUEL_CENTER_2"),
            OvLat("FUEL_XFEED", "S_OH_FUEL_XFEED"), OvLat("FUEL_MODE_SEL", "S_OH_FUEL_MODE_SEL"),
            // ── AIR COND (PACK FLOW 0 LO, 1 NORM, 2 HI; temperatures 0 … 1; X BLEED 0 SHUT, 1 AUTO, 2 OPEN) ──
            OvPos("AIRCOND_PACK_FLOW", "S_OH_PNEUMATIC_PACK_FLOW", Same3),
            OvAna("AIRCOND_CKPT_TEMP", "A_OH_PNEUMATIC_COCKPIT_TEMP", Lin(9, 0, 1)),
            OvAna("AIRCOND_FWD_CABIN_TEMP", "A_OH_PNEUMATIC_FWD_TEMP", Lin(9, 0, 1)),
            OvAna("AIRCOND_AFT_CABIN_TEMP", "A_OH_PNEUMATIC_AFT_TEMP", Lin(9, 0, 1)),
            OvLat("AIRCOND_HOT_AIR", "S_OH_PNEUMATIC_HOT_AIR"),
            OvLat("AIRCOND_PACK1", "S_OH_PNEUMATIC_PACK_1"), OvLat("AIRCOND_PACK2", "S_OH_PNEUMATIC_PACK_2"),
            OvLat("AIRCOND_ENG1_BLEED", "S_OH_PNEUMATIC_ENG1_BLEED"), OvLat("AIRCOND_ENG2_BLEED", "S_OH_PNEUMATIC_ENG2_BLEED"),
            OvLat("AIRCOND_APU_BLEED", "S_OH_PNEUMATIC_APU_BLEED"),
            OvLat("AIRCOND_RAM_AIR", "S_OH_PNEUMATIC_RAM_AIR", "L", cover: true),
            OvPos("AIRCOND_X_BLEED", "S_OH_PNEUMATIC_XBLEED_SELECTOR", Same3),
            // ── ANTI ICE, PROBE / WINDOW HEAT ──
            OvLat("ANTI_ICE_WING", "S_OH_PNEUMATIC_WING_ANTI_ICE"),
            OvLat("ANTI_ICE_ENG1", "S_OH_PNEUMATIC_ENG1_ANTI_ICE"), OvLat("ANTI_ICE_ENG2", "S_OH_PNEUMATIC_ENG2_ANTI_ICE"),
            OvLat("PROBE_WINDOW_HEAT", "S_OH_PROBE_HEAT"),
            // ── CABIN PRESS (MAN V/S: 0 DN, 2 UP, torna sola al mig; LDG ELEV: AUTO i −2 … 14) ──
            OvPos("PRESS_MAN_VS_CTL", "S_OH_PNEUMATIC_PRESS_MAN", Up2, hold: true),
            OvLat("PRESS_MODE_SEL", "S_OH_PNEUMATIC_PRESS_MODE"),
            OvAna("PRESS_LDG_ELEV", "A_OH_PNEUMATIC_LDG_ELEV", new double[] { -3, -2, 0, 2, 4, 6, 8, 10, 12, 14 }),
            OvLat("PRESS_DITCHING", "S_OH_PNEUMATIC_DITCHING", "L", cover: true),
            // ── EXT LT (Switch_3Position: 0 = la de baix) ──
            OvPos("EXT_LT_STROBE", "S_OH_EXT_LT_STROBE", Up2), OvPos("EXT_LT_BEACON", "S_OH_EXT_LT_BEACON", Up1),
            OvPos("EXT_LT_WING", "S_OH_EXT_LT_WING", Up1), OvPos("EXT_LT_NAV_LOGO", "S_OH_EXT_LT_NAV_LOGO", Up2),
            OvPos("EXT_LT_RWY_TURN_OFF", "S_OH_EXT_LT_RWY_TURNOFF", Up1),
            OvPos("EXT_LT_LAND_L", "S_OH_EXT_LT_LANDING_L", Up2), OvPos("EXT_LT_LAND_R", "S_OH_EXT_LT_LANDING_R", Up2),
            OvPos("EXT_LT_NOSE", "S_OH_EXT_LT_NOSE", Up2),
            // ── APU ──
            OvLat("APU_MASTER_SW", "S_OH_ELEC_APU_MASTER"),
            OvMom("APU_START", "S_OH_ELEC_APU_START", "UL", k: FxK.MomIn),
            // ── INT LT (ANN LT, comprovat per Pere 2026-12-05: 0 DIM, 1 BRT, 2 TEST, com les altres) i SIGNS ──
            OvAna("INT_LT_OVHD_INTEG", "A_OH_LIGHTING_OVD", Lin(9, 0, 1)),
            OvPos("INT_LT_ICE_IND_STBY_COMPASS", "S_OH_IN_LT_ICE", Up1),
            OvPos("INT_LT_DOME", "S_OH_INT_LT_DOME", Up2),
            OvPos("INT_LT_ANN_LT", "S_OH_IN_LT_ANN_LT", Up2),
            OvPos("SIGNS_SEAT_BELTS", "S_OH_SIGNS", Up1),
            OvPos("SIGNS_NO_PED", "S_OH_SIGNS_SMOKING", Up2),
            OvPos("SIGNS_EMER_EXIT_LT", "S_OH_INT_LT_EMER", Up2),
            OvLight("SIGNS_EMER_EXIT_LT_PB", null, "I_OH_INT_LT_EMER_OFF"),
            // ── columna dreta: COCKPIT DOOR, CARGO, VENT, ENG, WIPER ──
            new("COCKPIT_DOOR_VIDEO", "S_OH_COCKPIT_DOOR_VIDEO", FxK.Lat, null, "I_OH_DOOR_VIDEO", false, null, false),
            OvLight("CKPT_DOOR_CTL", "I_OH_DOOR_CTL_U", "I_OH_DOOR_CTL_L"),
            OvLat("CARGO_HOT_AIR", "S_OH_PNEUMATIC_HOT_AIR_AFT_CARGO"),
            OvLat("CARGO_AFT_ISOL_VALVE_2", "S_OH_PNEUMATIC_CARGO_AFT_ISOL_VALVE"),
            OvAna("CARGO_TEMP_2", "A_OH_PNEUMATIC_CARGO_AFT_TEMP", Lin(9, 0, 1)),
            OvLat("CARGO_SMOKE_FWD", "S_OH_CARGO_SMOKE_FWD", "U"), OvLat("CARGO_SMOKE_AFT", "S_OH_CARGO_SMOKE_AFT", "U"),
            OvMom("CARGO_SMOKE_TEST", "S_OH_CARGO_SMOKE_TEST"),
            // (Pere 2026-12-06, FNX32X_Interior.xml: Discharge_Annunciator_Upper / _Lower = DISCH 1 / DISCH 2 del polsador de
            // baix; Discharge_Agent_Annunciator = el de dalt)
            OvLight("CARGO_DISCH_1", "I_OH_CARGO_SMOKE_DISCHARGE_AGENT_2"),
            OvLight("CARGO_DISCH_2", "I_OH_CARGO_SMOKE_DISCHARGE_1", "I_OH_CARGO_SMOKE_DISCHARGE_2"),
            // (amb tapa vermella de costat: L:<var>_Cover)
            new("CARGO_AGENT_FWD", "S_OH_CARGO_DISC_1_OLD_LAYOUT", FxK.Pos, null, null, true, Up2, true),
            new("CARGO_AGENT_AFT", "S_OH_CARGO_DISC_2_OLD_LAYOUT", FxK.Pos, null, null, true, Up2, true),
            OvLat("VENT_BLOWER", "S_OH_PNEUMATIC_BLOWER"), OvLat("VENT_EXTRACT", "S_OH_PNEUMATIC_EXTRACT"),
            OvLat("VENT_CAB_FANS", "S_OH_PNEUMATIC_CAB_FANS"),
            OvLat("ENG_MAN_START1", "S_OH_ENG_MANSTART_1", "L", cover: true), OvLat("ENG_MAN_START2", "S_OH_ENG_MANSTART_2", "L", cover: true),
            OvLat("ENG_N1_MODE1", "S_OH_ENG_N1_MODE_1", "L", cover: true), OvLat("ENG_N1_MODE2", "S_OH_ENG_N1_MODE_2", "L", cover: true),
            OvPos("WIPER_1", "S_MISC_WIPER_CAPT", Same3), OvPos("WIPER_2", "S_MISC_WIPER_FO", Same3),
            OvMom("RAIN_RPLNT_1", "S_MISC_WIPER_REPELLENT_CAPT"), OvMom("RAIN_RPLNT_2", "S_MISC_WIPER_REPELLENT_FO"),
        };

        static readonly Dictionary<string, FxOv> FenixOvhdById = FenixOvhd.ToDictionary(e => e.Id);

        /// <summary>Es llegeix l'estat de l'element (posició; als momentanis, el comptador: senar = premut) i no només els llums.</summary>
        static bool OvReadsVar(FxOv e) => e.Var != null && e.K != FxK.Light;
        static bool OvIsMom(FxOv e) => e.K is FxK.Mom or FxK.MomIn or FxK.MomOut;

        // lectura: per a cada element, [estat] [llegenda de dalt] [llegenda de baix] [tapa]; la resta, farciment (sempre
        // la mateixa mida que l'estructura)
        const int FenixOvhdReads = 360;
        const uint FenixOvhdDef = 7304, FenixOvhdReq = 7304;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct FenixOvhdStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = FenixOvhdReads)] public double[] v; }
        private double[]? _fxOvhd;
        private int _fxDoorVideo24Ix = -1;
        private readonly Dictionary<string, double> _fxOvhdLog = new();

        private void RegisterFenixOvhd()
        {
            if (simconnect == null) return;
            // (Pere 2026-12-06) polsadors que al Fenix no queden enclavats (momentanis i només llum): a l'app tornen de seguida
            foreach (var e in FenixOvhd)
                if (e.K is not (FxK.Lat or FxK.Fire or FxK.Pos or FxK.Ana)) panelAIR1000.A320OverheadControl.FenixShortPress.Add(e.Id);
            var def = (DEFINITIONS)FenixOvhdDef;
            var names = new List<(string lv, float eps)>();
            foreach (var e in FenixOvhd)
            {
                if (OvReadsVar(e)) names.Add((e.Var!, e.K == FxK.Ana ? 0.01f : 0f));
                if (e.U != null) names.Add((e.U, 0.05f));
                if (e.L != null) names.Add((e.L, 0.05f));
                if (e.Cover) names.Add((e.Var + "_Cover", 0f));
            }
            // voltatge de les bateries (volts; trobat provant noms al Fenix, 2026-12-05)
            names.Add(("N_ELEC_VOLT_BAT_1", 0.05f)); names.Add(("N_ELEC_VOLT_BAT_2", 0.05f));
            // (Pere 2026-12-13) l'OFF del COCKPIT DOOR VIDEO té un altre nom al Fenix de MSFS 2024: es llegeixen tots dos
            _fxDoorVideo24Ix = names.Count; names.Add(("I_OH_COCKPIT_DOOR_VIDEO", 0.05f));
            if (names.Count > FenixOvhdReads)
            {
                try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FENIX OVHD] massa L-vars ({names.Count} > {FenixOvhdReads}): overhead sense lectura"); } catch { }
                return;
            }
            while (names.Count < FenixOvhdReads) names.Add((FenixOvhd[0].Var!, 0f));   // (farciment)
            foreach (var (lv, eps) in names)
                simconnect.AddToDataDefinition(def, "L:" + lv, "Number", SIMCONNECT_DATATYPE.FLOAT64, eps, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<FenixOvhdStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)FenixOvhdReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        private void OnFenixOvhd(double[] v)
        {
            if (_xp != null && _xp.A320Loaded) return;
            _fxOvhd = v;
            // (diagnosi, només amb Diag.On) cada canvi d'estat d'un interruptor o rotatiu s'apunta al registre,
            // per confirmar el sentit dels valors (palanques, polsadors enfonsats, tapes) movent-los a la cabina 3D
            int k = 0;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var e in FenixOvhd)
            {
                if (OvReadsVar(e)) { if (OvIsMom(e)) k++; else LogOv(e.Var!, v[k++]); }
                if (e.U != null) k++;
                if (e.L != null) k++;
                if (e.Cover) LogOv(e.Var + "_Cover", v[k++]);
            }
            void LogOv(string name, double x)
            {
                if (_fxOvhdLog.TryGetValue(name, out double o) && Math.Abs(o - x) < 0.001) return;
                bool first = !_fxOvhdLog.ContainsKey(name);
                _fxOvhdLog[name] = x;
                if (!first && Diag.On) try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[FENIX OVHD {DateTime.Now:HH:mm:ss}] {name} = {x.ToString(ic)}"); } catch { }
            }
            ApplyFenixOvhd();
        }

        /// <summary>ANN LT a TEST al Fenix (llegit del simulador).</summary>
        private bool _fxAnnTest;
        /// <summary>Text d'una pantalla amb la prova de llums: si està encesa i ANN LT és a TEST, tot 8.</summary>
        private string? FxTest(string? s, string test) => _fxAnnTest && !string.IsNullOrEmpty(s) ? test : s;
        /// <summary>FCU amb la prova de llums (si està encès).</summary>
        private panelAIR1000.FcuState FxTestFcu(panelAIR1000.FcuState s) => _fxAnnTest && s.On ? s with { Test = true } : s;
        /// <summary>RMP, XPDR, RUD TRIM, QNH, FCU i rellotge (amb ANN LT a TEST tot 8; la MCDU no).</summary>
        private void ApplyFenixTestDisplays()
        {
            var ov = _a320Overhead; if (ov == null) return;
            ApplyFenixRmp();
            if (_fxXpdr != null) ov.SetDisplay("PED_ATC_CODE", FxTest(_fxXpdr, "8888")!);
            if (_fxRud != null) ov.SetDisplay("PED_RUD_TRIM_DISP", FxTest(_fxRud, "888.8")!);
            if (_fxBaro is var (bp, bm, bv, bh)) ov.SetBaro(bp, _fxAnnTest && bp ? 3 : bm, bv, bh);
            if (_fxFcu != null) ov.SetFcu(FxTestFcu(_fxFcu));
            FxSetClock(ov);
        }
        /// <summary>Rellotge; amb la prova de llums (si té corrent: l'UTC encès) les tres pantalles a 8, també CHR i ET apagats.</summary>
        private void FxSetClock(panelAIR1000.A320OverheadControl ov)
        {
            if (_fxClock is not var (fc, fu, fe)) return;
            bool t = _fxAnnTest && !string.IsNullOrEmpty(fu?.Trim());
            ov.SetClock(t ? "88:88" : fc, t ? "88:88:88" : fu ?? "", t ? "88:88" : fe, t ? -1 : _fxUtcBlink);
        }

        private DateTime _fxOvhdStateT;
        /// <summary>
        /// Foto de l'estat de l'overhead del Fenix (fenix_ovhd_state.txt, com a molt un cop per segon): valor de cada
        /// interruptor, llegendes i tapa. Serveix per comprovar el sentit dels valors sense haver de demanar-ho al Pere.
        /// </summary>
        private void WriteFenixOvhdState(double[] v)
        {
            if (!Diag.On || (DateTime.Now - _fxOvhdStateT).TotalSeconds < 1) return;
            _fxOvhdStateT = DateTime.Now;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder($"{DateTime.Now:HH:mm:ss}  id  kind  var=S  U  L  cover" + Environment.NewLine);
            int k = 0;
            foreach (var e in FenixOvhd)
            {
                string s = OvReadsVar(e) ? v[k++].ToString("0.###", ic) : "-";
                string u = e.U != null ? v[k++].ToString("0.##", ic) : "-";
                string l = e.L != null ? v[k++].ToString("0.##", ic) : "-";
                string c = e.Cover ? v[k++].ToString("0", ic) : "-";
                sb.Append($"{e.Id,-28} {e.K,-6} {e.Var}={s}  U={u}  L={l}  cov={c}   APP {_a320Overhead?.DbgState(e.Id)}" + Environment.NewLine);
            }
            // (diagnosi) RMP 1, 2 i 3: ACTIVE, STDBY, POWER, NAV_Cover i llums
            if (_fxRmp is double[] rv)
                for (int u = 0; u < 3; u++)
                    sb.Append($"RMP{u + 1} " + string.Join(" ", Enumerable.Range(0, FenixRmpPer).Select(i => rv[u * FenixRmpPer + i].ToString("0.###", ic))) + Environment.NewLine);
            try { System.IO.File.WriteAllText("fenix_ovhd_state.txt", sb.ToString()); } catch { }
            // (diagnosi) si existeix ovhd_render.flag: dibuix de la capa overhead amb aquest estat
            try { if (System.IO.File.Exists("ovhd_render.flag")) { System.IO.File.Delete("ovhd_render.flag"); _a320Overhead?.DbgRender("fenix_ovhd.png"); _a320Overhead?.DbgRender("fenix_ovhd_test.png", 2f, true); _a320Overhead?.DbgRender("fenix_main.png", 1f, false, true); } } catch { }
        }

        private void ApplyFenixOvhd()
        {
            var ov = _a320Overhead;
            if (ov == null || _fxOvhd is not double[] v || !IsA320Fenix() || (_xp != null && _xp.A320Loaded)) return;
            try { WriteFenixOvhdState(v); } catch { }   // (diagnosi: com a molt un cop per segon; mai ha de trencar res)
            // tots els canvis d'una lectura es repinten junts (amb ANN LT a TEST s'encenien d'un en un i trigava segons)
            ov.BeginBatch();
            try { ApplyFenixOvhdCore(ov, v); } finally { ov.EndBatch(); }
        }

        private void ApplyFenixOvhdCore(panelAIR1000.A320OverheadControl ov, double[] v)
        {
            bool annTest = false;
            int k = 0;
            foreach (var e in FenixOvhd)
            {
                double s = OvReadsVar(e) ? v[k++] : 0;
                float? u = e.U != null ? (float)Math.Clamp(v[k++], 0, 1) : null;
                float? l = e.L != null ? (float)Math.Clamp(v[k++], 0, 1) : null;
                double cov = e.Cover ? v[k++] : 0;
                if (e.Id == "COCKPIT_DOOR_VIDEO" && _fxDoorVideo24Ix >= 0) l = Math.Max(l ?? 0f, (float)Math.Clamp(v[_fxDoorVideo24Ix], 0, 1));
                if (e.Id == "INT_LT_ANN_LT") annTest = s > 1.5;   // (2 = TEST)
                if (e.K == FxK.Fire && l is float lb) { u = Math.Max(u ?? 0f, lb); l = null; }   // (FIRE de l'APU: llum normal o de bateries)
                if (u != null || l != null) ov.SetLegend(e.Id, u, l);
                switch (e.K)
                {
                    case FxK.Lat:
                    case FxK.Fire:
                        ov.SetPosition(e.Id, s > 0.5 ? 1 : 0);
                        break;
                    case FxK.MomIn:
                        if (l is float li) ov.SetPosition(e.Id, li > 0.5f ? 1 : 0);
                        break;
                    case FxK.MomOut:
                        if (l is float lo) ov.SetPosition(e.Id, lo > 0.5f ? 0 : 1);
                        break;
                    case FxK.Pos:
                    case FxK.Ana:
                        ov.SetPosition(e.Id, Nearest(e.Map!, s));
                        break;
                }
                // momentani: premut ara mateix a la cabina 3D (comptador senar) → el polsador de l'app s'enfonsa
                if (OvIsMom(e)) ov.SetPosition(e.Id + "#HELD", ((long)Math.Round(s) & 1) == 1 ? 1 : 0);
                if (e.Cover) ov.SetPosition(e.Id + "_GUARD", cov > 0.5 ? 1 : 0);
            }
            // (Pere 2026-12-06) prova de llums: les pantalles de l'avió (menys la MCDU) mostren 8; en canviar, es repinten totes
            if (annTest != _fxAnnTest) { _fxAnnTest = annTest; ApplyFenixTestDisplays(); }
            // pantalles BAT 1 / BAT 2 (0: apagada)
            static string Volt(double x) => x < 0.5 ? "" : x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            // (Pere 2026-12-06) amb ANN LT a TEST, 88.8
            string b1 = Volt(v[k++]), b2 = Volt(v[k++]);
            ov.SetDisplay("ELEC_BAT1_V", annTest ? "88.8" : b1); ov.SetDisplay("ELEC_BAT2_V", annTest ? "88.8" : b2);
            static int Nearest(double[] map, double x)
            {
                int best = 0;
                for (int i = 1; i < map.Length; i++) if (Math.Abs(map[i] - x) < Math.Abs(map[best] - x)) best = i;
                return best;
            }
        }

        /// <summary>Ordre de l'overhead nou cap al Fenix. Retorna true si l'ha gestionada.</summary>
        private bool TrySendFenixOvhd(string id, string cmd)
        {
            // RMP i ACP de l'overhead = tercer RMP / ACP del Fenix
            if (id.StartsWith("RMP_")) return TrySendFenixRmp("PED_RMP3_" + id[4..], cmd);
            if (id.StartsWith("ACP_")) return TrySendFenixAcp("PED_ACP3_" + id[4..], cmd);
            if (id.EndsWith("_GUARD") && (cmd == "OPEN" || cmd == "CLOSE"))
            {
                if (!FenixOvhdById.TryGetValue(id[..^6], out var g) || !g.Cover) return false;
                SendGenericRpn(Set(g.Var + "_Cover", cmd == "OPEN" ? 1 : 0));
                return true;
            }
            if (!FenixOvhdById.TryGetValue(id, out var e)) return false;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            switch (e.K)
            {
                case FxK.Lat:
                case FxK.Fire:
                    if (cmd == "PUSH") SendGenericRpn($"(L:{e.Var}) ! (>L:{e.Var})");
                    break;
                case FxK.Mom:
                case FxK.MomIn:
                case FxK.MomOut:
                    if (cmd == "PUSH") FenixMomentary(e.Var!);
                    else if (cmd == "DOWN") SendGenericRpn(Inc(e.Var!));
                    else if (cmd == "UP") SendGenericRpn(Even(e.Var!));
                    break;
                case FxK.Pos:
                case FxK.Ana:
                    // (Pere 2026-12-13) MAN V/S: com l'avió de veritat i la cabina del Fenix, es manté mentre el dit hi és
                    if (e.Hold && cmd.StartsWith("HOLD:") && int.TryParse(cmd.AsSpan(5), out int hp) && hp >= 0 && hp < e.Map!.Length)
                    { SendGenericRpn($"{e.Map[hp].ToString("0.####", ic)} (>L:{e.Var})"); break; }
                    if (e.Hold && cmd == "RELEASE") { SendGenericRpn($"{e.Map![1].ToString("0.####", ic)} (>L:{e.Var})"); break; }
                    if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int p) && p >= 0 && p < e.Map!.Length)
                    {
                        SendGenericRpn($"{e.Map[p].ToString("0.####", ic)} (>L:{e.Var})");
                        // palanca amb molla (Hold): torna sola a la del mig
                        if (e.Hold && p != 1)
                        {
                            string back = $"{e.Map[1].ToString("0.####", ic)} (>L:{e.Var})";
                            Task.Delay(450).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn(back))); } catch { } });
                        }
                    }
                    break;
            }
            return true;
        }
    }
}
