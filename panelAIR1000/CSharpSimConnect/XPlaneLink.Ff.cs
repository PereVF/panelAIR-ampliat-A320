using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (2026-12-07) FlightFactor A320 Ultimate (X-Plane 12): overhead, panell principal i pedestal, en els dos sentits.
    /// Tot comprovat amb el FF en marxa (API web): es premia cada polsador amb el seu command i es mirava quin llum canviava.
    ///  - Interruptors: a320/{Overhead,Panel,Pedestal,RMPn,ACPn}/Nom (float, es poden escriure, amb uns 1–2 s de retard).
    ///    La majoria, 1 = enfonsat (ON); GPWS (TERR, SYS, G/S, FLAP MODE), 1 = OFF (fora). Tapes: …_Prot (1 = oberta).
    ///  - Commands: a320/Àrea/Nom_button (toc; cal una durada > 0: amb 0 les tecles de la MCDU no responen), _switch+ / _switch-.
    ///    Alguns polsadors no tenen estat al seu valor (ADR, Y ELEC PUMP, EXT PWR, APU START...): l'estat surt del llum i es
    ///    premen mantenint el command (com un dit).
    ///  - Llums: a320/Aircraft/Cockpit/Àrea/Llum/Intensity (0 … 1, ja amb el corrent i l'ANN LT TEST).
    ///  - Pantalles i FCU: datarefs que el FF publica si són a publish.txt (a la carpeta de l'avió): dígits …/State (0 buit,
    ///    1 … 10 = 0 … 9, la resta símbols de cada pantalla), a320/Aircraft/FMGS/FCU1/* i les 14 files de la MCDU.
    /// Res d'això toca el ToLiss: només es fa servir quan l'avió carregat és el FF (IsFf).
    /// </summary>
    internal sealed partial class XPlaneLink
    {
        /// <summary>Si existeix, hi ha un FF A320 carregat (interruptor BAT 1 de l'overhead).</summary>
        const string FfProbe = "a320/Overhead/ElecBat1";
        /// <summary>true = l'avió carregat és el FlightFactor A320 (si A320Loaded).</summary>
        public bool IsFf { get; private set; }
        /// <summary>Durada d'un toc d'un command del FF (s).</summary>
        const double FfTapS = 0.2;
        /// <summary>(Pere 2026-12-11) Toc d'un rotatiu del FF (_switch+ / _switch-): mantenint el dit l'app n'envia 10 per segon i,
        /// amb 0,2 s, es trepitjaven (el FCU saltava de 10 a 270 en 2 s).</summary>
        /// (Pere 2026-12-26, mesurat a l'SFSmonitor amb el FF: amb 0,05 s, 6 tocs cada 30 ms = 1 sol pas, perquè les ordres actives
        /// es trepitgen; amb 0, els 6 passos i a l'instant.) Els botons continuen amb FfTapS.
        const double FfKnobTapS = 0;

        const string FO = "a320/Overhead/", FPn = "a320/Panel/", FPd = "a320/Pedestal/", FCK = "a320/Aircraft/Cockpit/";
        /// <summary>Llum del FF encès (expressió de TlEval).</summary>
        static string FLt(string area, string n) => $"{FCK}{area}/{n}/Intensity>0.05";
        static string? Fo(string? n) => n == null ? null : string.Join("|", n.Split(',').Select(x => FLt("Overhead", x.Trim())));
        /// <summary>Polsador enclavat: estat = interruptor (inv: 1 = fora), es prem amb el seu command.</summary>
        static TlOv FPb(string id, string ctl, string? u, string? l, string? cover = null, bool inv = false) =>
            new(id, TlK.Lat, (inv ? "!" : "") + FO + ctl, Fo(u), Fo(l), cover == null ? null : FO + cover, "c:" + FO + ctl + "_button", null);
        /// <summary>Polsador sense estat al seu valor: l'estat el dona un llum (inExpr) i es prem mantenint el command.</summary>
        static TlOv FPbHeld(string id, string ctl, string inExpr, string? u, string? l, int holdMs = 1000) =>
            new(id, TlK.Lat, inExpr, Fo(u), Fo(l), null, "c+:" + FO + ctl + "_button", "c-:" + FO + ctl + "_button", HoldMs: holdMs);
        /// <summary>Botó momentani: command mantingut mentre el dit hi és.</summary>
        static TlOv FHeld(string id, string ctl, string? u = null, string? l = null, string? cover = null, int holdMs = 400) =>
            TlMom(id, "c+:" + FO + ctl + "_button", "c-:" + FO + ctl + "_button", Fo(u), Fo(l), cover == null ? null : FO + cover, holdMs);
        static TlOv FPos(string id, string ctl, double[] map) => TlPos(id, FO + ctl, map);
        /// <summary>Destí (Target) d'un objecte de la VC del FF: només existeix si és a publish.txt (EVAC, RCDR).</summary>
        static string FfTgt(string obj) => $"{FCK}Overhead/{obj}/Target";
        /// <summary>Polsador que el FF no simula (només a la VC): sempre enfonsat, no fa res; només els seus llums.</summary>
        static TlOv FFixed(string id, string? u, string? l, string? cover = null) =>
            new(id, TlK.Lat, FO + "ElecBat1>-1", Fo(u), Fo(l), cover, null, null);

        static readonly TlOv[] FfOvhd =
        {
            // ── ELEC ──
            FPb("ELEC_BAT1", "ElecBat1", "ElecBat1_Fault", "ElecBat1_Off"), FPb("ELEC_BAT2", "ElecBat2", "ElecBat2_Fault", "ElecBat2_Off"),
            TlLight("ELEC_COMMERCIAL", null),   // (el FF no té COMMERCIAL)
            TlLight("PA_SYS", null), TlLight("COCKPIT_DOOR_VIDEO", null),   // (al FF no funcionen: només la imatge)
            FPb("ELEC_GALLEY", "ElecGalley", "ElecGalleyFault", "ElecGalleyOff"),
            FPb("ELEC_GEN1", "ElecGen1", "ElecGen1_Fault", "ElecGen1_Off"), FPb("ELEC_GEN2", "ElecGen2", "ElecGen2_Fault", "ElecGen2_Off"),
            FPb("ELEC_APU_GEN", "ElecAPU", "ElecAPU_Fault", "ElecAPU_Off"),
            FPb("ELEC_AC_ESS_FEED", "ElecESS", "ElecESS_Fault", "ElecESS_Altn"),   // (1 = NORM)
            FPb("ELEC_BUS_TIE", "ElecTIE", null, "ElecTIE_Off"),
            FPbHeld("ELEC_EXT_PWR", "ElecExt", Fo("ElecAPU_ExtOn")!, "ElecAPU_ExtAvail", "ElecAPU_ExtOn"),
            FHeld("ELEC_IDG1", "ElecIDG1", "ElecIDG1_Fault", null, "ElecIDG1_Prot", 1000),
            FHeld("ELEC_IDG2", "ElecIDG2", "ElecIDG2_Fault", null, "ElecIDG2_Prot", 1000),
            // ── EMER ELEC PWR ──
            FPb("EMER_GEN1_LINE", "EmerLine", "EmerLineSmoke", "EmerLineOff"),
            TlLight("EMER_RAT_EMER_GEN", Fo("EmerPowerFault")),
            FHeld("EMER_GEN_TEST", "EmerTest", cover: "EmerTestProt"),
            FHeld("EMER_MAN_ON", "EmerOvrd", cover: "EmerOvrdProt"),
            // ── ADIRS (IR: el FF no té el polsador, només els llums; ADR: l'estat el dona el llum OFF) ──
            FFixed("ADIRS_IR1", "CDU_IR1_Fault", "CDU_IR1_Align"), FFixed("ADIRS_IR2", "CDU_IR2_Fault", "CDU_IR2_Align"),
            FFixed("ADIRS_IR3", "CDU_IR3_Fault", "CDU_IR3_Align"),
            TlLight("ADIRS_ON_BAT", Fo("CDU_OnBatLight")),
            FPbHeld("ADIRS_ADR1", "CDU_ADR1", "!" + Fo("CDU_ADR1_Off"), "CDU_ADR1_Fault", "CDU_ADR1_Off"),
            FPbHeld("ADIRS_ADR2", "CDU_ADR2", "!" + Fo("CDU_ADR2_Off"), "CDU_ADR2_Fault", "CDU_ADR2_Off"),
            FPbHeld("ADIRS_ADR3", "CDU_ADR3", "!" + Fo("CDU_ADR3_Off"), "CDU_ADR3_Fault", "CDU_ADR3_Off"),
            FPos("ADIRS_IR1_MODE", "CDU_Mode1", TlS3), FPos("ADIRS_IR2_MODE", "CDU_Mode2", TlS3), FPos("ADIRS_IR3_MODE", "CDU_Mode3", TlS3),
            // ── FLT CTL ──
            FPb("FLTCTL_ELAC1", "EFCS_ELAC1", "EFCS_ELAC1_Fault", "EFCS_ELAC1_Off"), FPb("FLTCTL_ELAC2", "EFCS_ELAC2", "EFCS_ELAC2_Fault", "EFCS_ELAC2_Off"),
            FPb("FLTCTL_SEC1", "EFCS_SEC1", "EFCS_SEC1_Fault", "EFCS_SEC1_Off"), FPb("FLTCTL_SEC2", "EFCS_SEC2", "EFCS_SEC2_Fault", "EFCS_SEC2_Off"),
            FPb("FLTCTL_SEC3", "EFCS_SEC3", "EFCS_SEC3_Fault", "EFCS_SEC3_Off"),
            FPb("FLTCTL_FAC1", "EFCS_FAC1", "EFCS_FAC1_Fault", "EFCS_FAC1_Off"), FPb("FLTCTL_FAC2", "EFCS_FAC2", "EFCS_FAC2_Fault", "EFCS_FAC2_Off"),
            // ── EVAC, RCDR (Pere 2026-12-10) el FF no els simula, però el seu objecte de la VC té Target (on va: 0 / 1), que
            //    es pot escriure si és a publish.txt (FfTgt). Sense aquestes línies a publish.txt, només els llums. ──
            new("EVAC_COMMAND", TlK.Lat, FfTgt("EvacCommand") + ">0.5", Fo("EvacCommandEvac"), Fo("EvacCommandOn"), FfTgt("EvacCmdEvacProt"), FfTgt("EvacCommand") + "=!", null),
            TlMom("EVAC_HORN_SHUTOFF", FfTgt("EvacHornShutoff") + "=1", FfTgt("EvacHornShutoff") + "=0", holdMs: 400) with { In = FfTgt("EvacHornShutoff") + ">0.5" },
            TlPos("EVAC_CAPT_PURS", FfTgt("EvacCaptPurs"), TlU1),
            new("RCDR_GND_CTL", TlK.Lat, FfTgt("RecorderGndCtl") + ">0.5", null, Fo("RecorderGndCtlOn"), null, FfTgt("RecorderGndCtl") + "=!", null),
            TlMom("RCDR_CVR_ERASE", FfTgt("RecorderErase") + "=1", FfTgt("RecorderErase") + "=0", holdMs: 400) with { In = FfTgt("RecorderErase") + ">0.5" },
            TlMom("RCDR_CVR_TEST", FfTgt("RecorderTest") + "=1", FfTgt("RecorderTest") + "=0", holdMs: 400) with { In = FfTgt("RecorderTest") + ">0.5" },
            // ── GPWS (1 = OFF, polsador fora; LDG FLAP 3: 1 = ON) ──
            FPb("GPWS_TERR", "GPWS_Terr", "GPWS_TerrFault", "GPWS_TerrOff", inv: true),
            FPb("GPWS_SYS", "GPWS_System", "GPWS_SystemFault", "GPWS_SystemOff", inv: true),
            FPb("GPWS_GS_MODE", "GPWS_Glide", null, "GPWS_GlideOff", inv: true),
            FPb("GPWS_FLAP_MODE", "GPWS_Flaps", null, "GPWS_FlapsOff", inv: true),
            FPb("GPWS_LDG_FLAP3", "GPWS_Flaps3", null, "GPWS_Flaps3On"),
            // ── OXYGEN ──
            TlLight("OXY_PASSENGER", Fo("OxygenSysOn")),
            FPb("OXY_CREW_SUPPLY", "OxygenCrewSupply", null, "OxygenCrewOff"),
            FHeld("OXY_MASK_MAN_ON", "OxyMaskMan", cover: "OxyMaskManProt"),
            // ── CALLS ──
            FHeld("CALLS_MECH", "CallsMech"), FHeld("CALLS_FWD", "CallsFwd"), FHeld("CALLS_AFT", "CallsAft"),
            FHeld("CALLS_EMER", "CallsEmer", "CallsEmerCall", "CallsEmerOn", "CallsEmerProt"),
            // ── FIRE (polsador estirat: valor 0; llums FIRE A / B; agents SQUIB / DISCH) ──
            FHeld("ENG1_FIRE_TEST", "FireEngine1_Test"), FHeld("ENG2_FIRE_TEST", "FireEngine2_Test"), FHeld("APU_FIRE_TEST", "FireAPU_Test"),
            new("ENG1_FIRE", TlK.Lat, "!" + FO + "FireEngine1", Fo("FireEngine1_LightA,FireEngine1_LightB"), null, FO + "FireEngine1_Prot", "c:" + FO + "FireEngine1_button", null),
            new("ENG2_FIRE", TlK.Lat, "!" + FO + "FireEngine2", Fo("FireEngine2_LightA,FireEngine2_LightB"), null, FO + "FireEngine2_Prot", "c:" + FO + "FireEngine2_button", null),
            new("APU_FIRE", TlK.Lat, "!" + FO + "FireAPU", Fo("FireAPU_LightA,FireAPU_LightB"), null, FO + "FireAPU_Prot", "c:" + FO + "FireAPU_button", null),
            FHeld("ENG1_AGENT1", "FireEngine1_Agent1", "FireEngine1_AgentSquib1", "FireEngine1_AgentDisch1"),
            FHeld("ENG1_AGENT2", "FireEngine1_Agent2", "FireEngine1_AgentSquib2", "FireEngine1_AgentDisch2"),
            FHeld("ENG2_AGENT1", "FireEngine2_Agent1", "FireEngine2_AgentSquib1", "FireEngine2_AgentDisch1"),
            FHeld("ENG2_AGENT2", "FireEngine2_Agent2", "FireEngine2_AgentSquib2", "FireEngine2_AgentDisch2"),
            FHeld("APU_AGENT", "FireAPU_Agent", "FireAPU_AgentSquib", "FireAPU_AgentDisch"),
            // ── HYD ──
            FPb("HYD_ENG1_PUMP", "HydMainPumpG", "HydMainPumpG_Fault", "HydMainPumpG_Off"), FPb("HYD_ENG2_PUMP", "HydMainPumpY", "HydMainPumpY_Fault", "HydMainPumpY_Off"),
            FPb("HYD_BLUE_ELEC_PUMP", "HydElecPumpB", "HydElecPumpB_Fault", "HydElecPumpB_Off", "HydElecPumpB_Prot"),
            FPbHeld("HYD_YELLOW_ELEC_PUMP", "HydElecPumpY", Fo("HydElecPumpY_On")!, "HydElecPumpY_Fault", "HydElecPumpY_On"),
            FPb("HYD_PTU", "HydPTU", "HydPTU_Fault", "HydPTU_Off"),
            FHeld("HYD_RAT_MAN_ON", "HydRAT", cover: "HydRAT_Prot", holdMs: 1000),
            // ── FUEL (bombes 1 … 6: L1, L2, CTR L, CTR R, R1, R2) ──
            FPb("FUEL_L_TK_PUMP1", "FuelPump1", "FuelPump1_Fault", "FuelPump1_Off"), FPb("FUEL_L_TK_PUMP2", "FuelPump2", "FuelPump2_Fault", "FuelPump2_Off"),
            // (Pere 2026-12-10) al FF, FuelPump3 / 4 = R TK 1 / 2 i FuelPump5 / 6 = CTR TK (L / R XFR): estaven canviats
            FPb("FUEL_CTR_TK_L_XFR", "FuelPump5", "FuelPump5_Fault", "FuelPump5_Off"), FPb("FUEL_CTR_TK_R_XFR", "FuelPump6", "FuelPump6_Fault", "FuelPump6_Off"),
            FPb("FUEL_R_TK_PUMP1", "FuelPump3", "FuelPump3_Fault", "FuelPump3_Off"), FPb("FUEL_R_TK_PUMP2", "FuelPump4", "FuelPump4_Fault", "FuelPump4_Off"),
            FPb("FUEL_MODE_SEL", "FuelMode", "FuelModeFault", "FuelModeMan"),
            FPb("FUEL_XFEED", "FuelXFeed", "FuelXFeedOpen", "FuelXFeedOn"),
            // ── AIR COND (PACK FLOW 0 LO … 2 HI, X BLEED 0 SHUT … 2 OPEN; temperatures 0 … 32) ──
            FPos("AIRCOND_PACK_FLOW", "CondFlow", TlS3),
            FPos("AIRCOND_CKPT_TEMP", "CondZone1", Lin(9, 0, 32)),
            FPos("AIRCOND_FWD_CABIN_TEMP", "CondZone2", Lin(9, 0, 32)),
            FPos("AIRCOND_AFT_CABIN_TEMP", "CondZone3", Lin(9, 0, 32)),
            FPb("AIRCOND_HOT_AIR", "CondHotAir", "CondHotAirFault", "CondHotAirOff"),
            FPb("AIRCOND_PACK1", "AirPack1", "AirPack1_Fault", "AirPack1_Off"), FPb("AIRCOND_PACK2", "AirPack2", "AirPack2_Fault", "AirPack2_Off"),
            FPb("AIRCOND_ENG1_BLEED", "AirBleedEngine1", "AirBleedEngine1_Fault", "AirBleedEngine1_Off"),
            FPb("AIRCOND_ENG2_BLEED", "AirBleedEngine2", "AirBleedEngine2_Fault", "AirBleedEngine2_Off"),
            FPb("AIRCOND_APU_BLEED", "AirBleedAux", "AirBleedAuxFault", "AirBleedAuxOn"),
            FPb("AIRCOND_RAM_AIR", "CondRamAir", null, "CondRamAirOn", "CondRamAirProt"),
            FPos("AIRCOND_X_BLEED", "AirXBleed", TlS3),
            // ── ANTI ICE, PROBE / WINDOW HEAT ──
            FPb("ANTI_ICE_WING", "HeatWing", "HeatWingFault", "HeatWingOn"),
            FPb("ANTI_ICE_ENG1", "HeatEngine1", "HeatEngine1_Fault", "HeatEngine1_On"), FPb("ANTI_ICE_ENG2", "HeatEngine2", "HeatEngine2_Fault", "HeatEngine2_On"),
            FPb("PROBE_WINDOW_HEAT", "HeatOvrd", null, "HeatOvrdOn"),
            // ── CABIN PRESS (MAN V/S: PressControl 1 UP, 0, −1 DN, amb molla; LDG ELEV 0 AUTO, 1 = −2000 … 33 = 14000 ft) ──
            FPos("PRESS_MAN_VS_CTL", "PressControl", new double[] { 1, 0, -1 }),
            FPb("PRESS_MODE_SEL", "PressMode", "PressModeFault", "PressModeMan"),
            FPos("PRESS_LDG_ELEV", "PressElevation", new double[] { 0, 1, 5, 9, 13, 17, 21, 25, 29, 33 }),
            FPb("PRESS_DITCHING", "VentDitching", null, "VentDitchingOn", "VentDitchingProt"),
            // ── EXT LT (com el ToLiss: 0 OFF / baix … 2 dalt) ──
            FPos("EXT_LT_STROBE", "LightStrobe", TlU2), FPos("EXT_LT_BEACON", "LightBeacon", TlU1), FPos("EXT_LT_WING", "LightWing", TlU1),
            FPos("EXT_LT_NAV_LOGO", "LightLogo", TlU2), FPos("EXT_LT_RWY_TURN_OFF", "LightTurn", TlU1),
            FPos("EXT_LT_LAND_L", "LightLandL", TlU2), FPos("EXT_LT_LAND_R", "LightLandR", TlU2), FPos("EXT_LT_NOSE", "LightNose", TlU2),
            // ── APU ──
            FPb("APU_MASTER_SW", "APU_Master", "APU_MasterFault", "APU_MasterOn"),
            FPbHeld("APU_START", "APU_Start", Fo("APU_StartOn")!, "APU_StartAvail", "APU_StartOn"),
            // ── INT LT i SIGNS (rotatius de lluminositat 0 … 27; SEAT BELTS del FF de 3 posicions: 2 ON, 0 OFF) ──
            FPos("INT_LT_OVHD_INTEG", "LightOverhead", Lin(9, 0, 27)),
            FPos("INT_LT_ICE_IND_STBY_COMPASS", "LightCompass", TlU1),
            FPos("INT_LT_DOME", "LightDome", TlU2),
            FPos("INT_LT_ANN_LT", "LightAnnun", TlU2),   // (2 TEST, 1 BRT, 0 DIM)
            FPos("SIGNS_SEAT_BELTS", "LightBelts", new double[] { 2, 0 }),
            FPos("SIGNS_NO_PED", "LightSmoke", TlU2),
            FPos("SIGNS_EMER_EXIT_LT", "LightEmerMode", TlU2),
            TlLight("SIGNS_EMER_EXIT_LT_PB", null, Fo("LightEmerOff")),
            // ── CARGO HEAT (només AFT: el FF no té FWD ISOL VALVE ni el pom FWD), CARGO SMOKE, VENT ──
            FPb("CARGO_AFT_ISOL_VALVE_2", "CargoAftIsolValve", "CargoAftIsolValveFault", "CargoAftIsolValveOff"),
            FPb("CARGO_HOT_AIR", "CargoHotAir", "CargoHotAirFault", "CargoHotAirOff"),
            FPos("CARGO_TEMP_2", "CargoHeatAft", Lin(9, 0, 42)),
            FHeld("CARGO_SMOKE_TEST", "CargoSmokeTest"),
            TlLight("CARGO_SMOKE_FWD", Fo("CargoFwdSmoke"), Fo("CargoFwdDisch")), TlLight("CARGO_SMOKE_AFT", Fo("CargoAftSmoke"), Fo("CargoAftDisch")),
            FHeld("CARGO_AGENT_FWD", "CargoDischargeFwd", cover: "CargoDischargeFwdProt"),
            FHeld("CARGO_AGENT_AFT", "CargoDischargeAft", cover: "CargoDischargeAftProt"),
            FPb("VENT_BLOWER", "VentBlower", "VentBlowerFault", "VentBlowerOvrd"),   // (1 = AUTO, enfonsat)
            FPb("VENT_EXTRACT", "VentExtract", "VentExtractFault", "VentExtractOvrd"),
            FPb("VENT_CAB_FANS", "VentFans", null, "VentFansOff"),
            // ── ENG MAN START ──
            FPb("ENG_MAN_START1", "EngineStart1", null, "EngineStart1_On", "EngineStart1_Prot"),
            FPb("ENG_MAN_START2", "EngineStart2", null, "EngineStart2_On", "EngineStart2_Prot"),
            // ── WIPER ──
            FPos("WIPER_1", "Wiper1Mode", TlS3), FPos("WIPER_2", "Wiper2Mode", TlS3),
        };
        static readonly Dictionary<string, TlOv> FfById = FfOvhd.ToDictionary(e => e.Id);

        /// <summary>Llistes de l'overhead del FF per a l'app (com InitTolissOvhd); es crida un cop, abans de fer l'overhead.</summary>
        internal static void InitFfOvhd()
        {
            foreach (var e in FfOvhd)
            {
                if (e.K is TlK.Mom or TlK.Light) panelAIR1000.A320OverheadControl.FfShortPress.Add(e.Id);
                if (e.Cover != null) panelAIR1000.A320OverheadControl.FfSimGuards.Add(e.Id);
                if (e.K == TlK.Mom && e.Up != null) panelAIR1000.A320OverheadControl.FfHold.Add(e.Id);
                if (e.K == TlK.Light) panelAIR1000.A320OverheadControl.FfLightOnly.Add(e.Id);
            }
        }

        // ───────────────────────── panell principal i pedestal ─────────────────────────
        static string FPl(string n) => FLt("Panel", n);
        static string FPe(string n) => FLt("Pedestal", n);

        /// <summary>Ordres de l'app → accions (vegeu TlRun): commands del FF i escriptures.</summary>
        static readonly Dictionary<(string id, string cmd), string> FfActs = BuildFfActs();
        static Dictionary<(string, string), string> BuildFfActs()
        {
            var m = new Dictionary<(string, string), string>
            {
                [("MIP_BARO", "INC")] = "c:" + FPn + "EFIS_BaroL_switch+", [("MIP_BARO", "DEC")] = "c:" + FPn + "EFIS_BaroL_switch-",
                [("MIP_BARO", "PUSH")] = "c:" + FPn + "EFIS_BaroModeL_switch_push", [("MIP_BARO", "PULL")] = "c:" + FPn + "EFIS_BaroModeL_switch_pull",
                // (Pere 2026-12-11) escriure a320/Pedestal/ParkBrake o el Target del control no fa res (el FF el torna enrere):
                // el FF té ordres pròpies (comprovat: mouen la maneta i el fre). La posició es llegeix de ParkBrake.
                [("PED_PARK_BRK", "POS:0")] = "c:1-sim/comm/parkbrakeUnset", [("PED_PARK_BRK", "POS:1")] = "c:1-sim/comm/parkbrakeSet",
                [("MIP_BARO", "INHG")] = FPn + "EFIS_BaroTypeL=0", [("MIP_BARO", "HPA")] = FPn + "EFIS_BaroTypeL=1",
                [("MIP_FCU_ALT", "STEP100")] = FPn + "FCU_AltitudeStep=0", [("MIP_FCU_ALT", "STEP1000")] = FPn + "FCU_AltitudeStep=1",
                [("MIP_FCU_SPD_MACH", "PUSH")] = "c:" + FPn + "FCU_Mach_button",
                [("MIP_FCU_HDGTRK_VSFPA", "PUSH")] = "c:" + FPn + "FCU_Mode_button",
                [("MIP_FCU_METRIC_ALT", "PUSH")] = "c:" + FPn + "FCU_Metric_button",
                [("MIP_FCU_AP1", "PUSH")] = "c:" + FPn + "FCU_AutoPilot1_button", [("MIP_FCU_AP2", "PUSH")] = "c:" + FPn + "FCU_AutoPilot2_button",
                [("MIP_FCU_ATHR", "PUSH")] = "c:" + FPn + "FCU_AutoThrust_button", [("MIP_FCU_LOC", "PUSH")] = "c:" + FPn + "FCU_Localizer_button",
                [("MIP_FCU_APPR", "PUSH")] = "c:" + FPn + "FCU_Approach_button", [("MIP_FCU_EXPED", "PUSH")] = "c:" + FPn + "FCU_Expedite_button",
                [("MIP_EFIS_FD", "PUSH")] = "c:" + FPn + "EFIS_FlightDirL_button", [("MIP_EFIS_LS", "PUSH")] = "c:" + FPn + "EFIS_LandSysL_button",
                [("MIP_EFIS_CSTR", "PUSH")] = "c:" + FPn + "EFIS_NavType1L_button", [("MIP_EFIS_WPT", "PUSH")] = "c:" + FPn + "EFIS_NavType2L_button",
                [("MIP_EFIS_VORD", "PUSH")] = "c:" + FPn + "EFIS_NavType3L_button", [("MIP_EFIS_NDB", "PUSH")] = "c:" + FPn + "EFIS_NavType4L_button",
                [("MIP_EFIS_ARPT", "PUSH")] = "c:" + FPn + "EFIS_NavType5L_button",
                [("MIP_MASTER_WARN", "PUSH")] = "c:" + FPn + "ShieldMastWarnL_button", [("MIP_MASTER_CAUT", "PUSH")] = "c:" + FPn + "ShieldMastCautL_button",
                [("MIP_CHRONO", "PUSH")] = "c:" + FPn + "ShieldChronoL_button",
                [("MIP_TERR_ON_ND_1", "PUSH")] = "c:" + FPn + "EFIS_TerrMapL_button", [("MIP_TERR_ON_ND_2", "PUSH")] = "c:" + FPn + "EFIS_TerrMapR_button",
                [("MIP_AUTOBRK_LO", "PUSH")] = "c:" + FPn + "BrakeAuto1_button", [("MIP_AUTOBRK_MED", "PUSH")] = "c:" + FPn + "BrakeAuto2_button",
                [("MIP_AUTOBRK_MAX", "PUSH")] = "c:" + FPn + "BrakeAuto3_button", [("MIP_BRK_FAN", "PUSH")] = "c:" + FPn + "BreakFan_button",
                [("MIP_GEAR_LEVER", "UP")] = "c:sim/flight_controls/landing_gear_up", [("MIP_GEAR_LEVER", "DOWN")] = "c:sim/flight_controls/landing_gear_down",
                [("MIP_ISIS_BUGS", "PUSH")] = "c:" + FPn + "InstBugs_button", [("MIP_ISIS_LS", "PUSH")] = "c:" + FPn + "InstLS_button",
                [("MIP_ISIS_PLUS", "PUSH")] = "c:" + FPn + "InstInc_button", [("MIP_ISIS_MINUS", "PUSH")] = "c:" + FPn + "InstDec_button",
                [("MIP_ISIS_RST", "PUSH")] = "c:" + FPn + "InstReset_button",
                [("MIP_ISIS_BARO", "INC")] = "c:" + FPn + "InstBaro_switch+", [("MIP_ISIS_BARO", "DEC")] = "c:" + FPn + "InstBaro_switch-",
                // (Pere 2026-12-12, provat) prémer el pom de l'ISIS: STD / QNH (SET / SELECT a BUGS, sense confirmar). El FF no en té cap ordre:
                // InstBaroMode = 1 i, en deixar-lo anar, 0 (SendFf); commuta a cada premuda
                [("MIP_ISIS_BARO", "PUSH")] = FPn + "InstBaroMode=1",
                [("MIP_CLK_CHR", "PUSH")] = "c:" + FPn + "ClockChrono_button", [("MIP_CLK_RST", "PUSH")] = "c:" + FPn + "ClockReset_button",
                [("MIP_CLK_DATE", "PUSH")] = "c:" + FPn + "ClockSet_button",
                [("MIP_CLK_DATE", "DOWN")] = "c+:" + FPn + "ClockSet_button", [("MIP_CLK_DATE", "UP")] = "c-:" + FPn + "ClockSet_button",
                [("PED_ATC_IDENT", "PUSH")] = "c:" + FPd + "ATC_Ident_button",
                [("PED_ATC_KEY_0", "PUSH")] = "c:" + FPd + "ATC_Num8_button", [("PED_ATC_KEY_CLR", "PUSH")] = "c:" + FPd + "ATC_Num9_button",
                [("PED_RUD_TRIM_RESET", "PUSH")] = "c:" + FPd + "RudderTrimmReset_button",
                // (Pere 2026-12-12, provat) escriure a320/Pedestal/RudderTrimm no fa res (torna a 0): el pom es fa amb les ordres
                // genèriques d'X-Plane mantingudes (com el ToLiss, SendRudTrimHold), ~1°/s; aquí només perquè se'n busquin els ids
                [("PED_RUD_TRIM", "#L")] = "c:sim/flight_controls/rudder_trim_left", [("PED_RUD_TRIM", "#R")] = "c:sim/flight_controls/rudder_trim_right",
                [("PED_ECP_EMERCANC_GUARD", "OPEN")] = FPd + "ECAM_CancProt=1", [("PED_ECP_EMERCANC_GUARD", "CLOSE")] = FPd + "ECAM_CancProt=0",
                // (2026-12-12) VIDEO de la porta: polsador del FF
                [("PED_COCKPIT_DOOR_VIDEO", "PUSH")] = "c:" + FPd + "ECAMCameraSelect_button",
            };
            // rotatius del FCU: girar (switch+ / −), prémer / estirar (…Mode_switch_push / pull)
            foreach (var (app, ff) in new[] { ("SPD", "Speed"), ("HDG", "Lateral"), ("ALT", "Altitude"), ("VS", "Vertical") })
            {
                m[("MIP_FCU_" + app, "INC")] = $"c:{FPn}FCU_{ff}_switch+"; m[("MIP_FCU_" + app, "DEC")] = $"c:{FPn}FCU_{ff}_switch-";
                m[("MIP_FCU_" + app, "PUSH")] = $"c:{FPn}FCU_{ff}Mode_switch_push"; m[("MIP_FCU_" + app, "PULL")] = $"c:{FPn}FCU_{ff}Mode_switch_pull";
            }
            for (int k = 1; k <= 7; k++) m[($"PED_ATC_KEY_{k}", "PUSH")] = $"c:{FPd}ATC_Num{k}_button";
            // tecles de l'ECAM (ECAM_Button1 … 18, comprovades amb els llums)
            string[] ecp = { "TOCONFIG", "EMERCANC", "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL", "APU", "COND", "DOOR", "WHEEL", "FCTL", "ALL", "CLR_L", "STS", "RCL", "CLR_R" };
            for (int i = 0; i < ecp.Length; i++)
            {
                m[("PED_ECP_" + ecp[i], "PUSH")] = $"c:{FPd}ECAM_Button{i + 1}_button";
                m[("PED_ECP_" + ecp[i], "DOWN")] = $"c+:{FPd}ECAM_Button{i + 1}_button"; m[("PED_ECP_" + ecp[i], "UP")] = $"c-:{FPd}ECAM_Button{i + 1}_button";
            }
            // MCDU: Line1 … 12 = LSK intercalades (1L, 1R, 2L, 2R …); Page1 … 16; Num1 … 9, 10 ".", 11 "0", 12 "+/−"; Key1 … 26 = A … Z,
            // 27 "/", 28 SP, 29 OVFY, 30 CLR (comprovat amb el scratchpad)
            for (int u = 1; u <= 2; u++)
            {
                string a = "PED_MCDU" + u + "_", x = $"c:a320/MCDU{u}/";
                // (Pere 2026-12-10) intercalades: Line1 = 1L, Line2 = 1R, Line3 = 2L … Line12 = 6R
                for (int i = 1; i <= 6; i++) { m[(a + "LSK" + i + "L", "PUSH")] = x + $"Line{2 * i - 1}_button"; m[(a + "LSK" + i + "R", "PUSH")] = x + $"Line{2 * i}_button"; }
                string[] pg = { "DIR", "PROG", "PERF", "INIT", "DATA", "FPLN", "RADNAV", "FUELPRED", "SECFPLN", "ATCCOMM", "MCDUMENU", "AIRPORT", "PREV", "UP", "NEXT", "DOWN" };
                for (int i = 0; i < pg.Length; i++) m[(a + pg[i], "PUSH")] = x + $"Page{i + 1}_button";
                m[(a + "BRT", "PUSH")] = x + "Brt_button"; m[(a + "DIM", "PUSH")] = x + "Dim_button";
                for (int i = 1; i <= 9; i++) m[(a + "KEY_" + i, "PUSH")] = x + $"Num{i}_button";
                m[(a + "KEY_DOT", "PUSH")] = x + "Num10_button"; m[(a + "KEY_0", "PUSH")] = x + "Num11_button"; m[(a + "KEY_PLUSMINUS", "PUSH")] = x + "Num12_button";
                for (int i = 0; i < 26; i++) m[(a + "KEY_" + (char)('A' + i), "PUSH")] = x + $"Key{i + 1}_button";
                m[(a + "KEY_DIV", "PUSH")] = x + "Key27_button"; m[(a + "KEY_SP", "PUSH")] = x + "Key28_button";
                m[(a + "KEY_OVFY", "PUSH")] = x + "Key29_button"; m[(a + "KEY_CLR", "PUSH")] = x + "Key30_button";
                m[(a + "KEY_CLR", "DOWN")] = "c+:" + x[2..] + "Key30_button"; m[(a + "KEY_CLR", "UP")] = "c-:" + x[2..] + "Key30_button";
            }
            // RMP (COM1 … 6 = VHF1, VHF2, VHF3, HF1, HF2, AM; NAV1 … 6 = NAV, VOR, ILS, MLS, ADF, BFO)
            for (int u = 1; u <= 3; u++)
            {
                string p = RmpP(u), x = $"c:a320/RMP{u}/";
                string[] com = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "AM" }, nav = { "NAV", "VOR", "ILS", "MLS", "ADF", "BFO" };
                for (int i = 0; i < 6; i++) { m[(p + com[i], "PUSH")] = x + $"COM{i + 1}_button"; m[(p + nav[i], "PUSH")] = x + $"NAV{i + 1}_button"; }
                m[(p + "XFER", "PUSH")] = x + "Exchange_button";
                m[(p + "TUNING_KNOB", "INC")] = x + "FreqOuter_switch+"; m[(p + "TUNING_KNOB", "DEC")] = x + "FreqOuter_switch-";
                m[(p + "TUNING_KNOB", "INC_FINE")] = x + "FreqInner_switch+"; m[(p + "TUNING_KNOB", "DEC_FINE")] = x + "FreqInner_switch-";
                m[(p + "ON_OFF", "POS:0")] = $"a320/RMP{u}/Power=1"; m[(p + "ON_OFF", "POS:1")] = $"a320/RMP{u}/Power=0";
                m[(p + "NAV_GUARD", "OPEN")] = $"a320/RMP{u}/NavProt=1"; m[(p + "NAV_GUARD", "CLOSE")] = $"a320/RMP{u}/NavProt=0";
            }
            // ACP: tecles de transmissió (Tran1 … 7 = VHF1, VHF2, VHF3, HF1, HF2, INT, CAB; StatePA = PA), VOICE, RESET
            for (int u = 1; u <= 3; u++)
            {
                string p = AcpP(u), x = $"c:a320/ACP{u}/";
                string[] tr = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
                for (int i = 0; i < tr.Length; i++) m[(p + "CALL_" + tr[i], "PUSH")] = x + $"Tran{i + 1}_button";
                m[(p + "PA", "PUSH")] = x + "StatePA_button"; m[(p + "VOICE", "PUSH")] = $"a320/ACP{u}/OnVoice=!"; m[(p + "RESET", "PUSH")] = x + "Reset_button";
                // (VOICE enclavada: s'escriu OnVoice; l'ordre OnVoice_button només és un toc momentani)
            }
            return m;
        }

        /// <summary>Llums de tecles (LightChanged): element → expressió.</summary>
        static readonly (string id, string expr)[] FfLights = BuildFfLights();
        static (string, string)[] BuildFfLights()
        {
            var l = new List<(string, string)>
            {
                ("MIP_FCU_AP1", FPl("FCU_AutoPilotLight1")), ("MIP_FCU_AP2", FPl("FCU_AutoPilotLight2")), ("MIP_FCU_ATHR", FPl("FCU_AutoThrustLight")),
                ("MIP_FCU_LOC", FPl("FCU_LocalizerLight")), ("MIP_FCU_APPR", FPl("FCU_ApproachLight")), ("MIP_FCU_EXPED", FPl("FCU_ExpediteLight")),
                ("MIP_EFIS_FD", FPl("EFIS_FlightDirLightL")), ("MIP_EFIS_LS", FPl("EFIS_LandSysLightL")),
                ("MIP_EFIS_CSTR", FPl("EFIS_NavTypeLight1L")), ("MIP_EFIS_WPT", FPl("EFIS_NavTypeLight2L")), ("MIP_EFIS_VORD", FPl("EFIS_NavTypeLight3L")),
                ("MIP_EFIS_NDB", FPl("EFIS_NavTypeLight4L")), ("MIP_EFIS_ARPT", FPl("EFIS_NavTypeLight5L")),
                ("MIP_MASTER_WARN", FPl("ShieldMastWarnLightLA") + "|" + FPl("ShieldMastWarnLightLB")),
                ("MIP_MASTER_CAUT", FPl("ShieldMastCautLightLA") + "|" + FPl("ShieldMastCautLightLB")),
                ("MIP_TERR_ON_ND_1", FPl("EFIS_TerrMapOnL")), ("MIP_TERR_ON_ND_2", FPl("EFIS_TerrMapOnR")),
            };
            // ECAM: llums 1 … 11 = pàgines ENG … F/CTL, 12 CLR esquerre, 13 STS, 14 CLR dret
            string[] pages = { "ENG", "BLEED", "PRESS", "ELEC", "HYD", "FUEL", "APU", "COND", "DOOR", "WHEEL", "FCTL", "CLR_L", "STS", "CLR_R" };
            for (int i = 0; i < pages.Length; i++) l.Add(("PED_ECP_" + pages[i], FPe($"ECAM_ButtonLight{i + 1}")));
            for (int u = 1; u <= 3; u++)
            {
                string p = RmpP(u), r = $"RMP{u}";
                string[] com = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "AM" }, nav = { "NAV", "VOR", "ILS", "MLS", "ADF", "BFO" };
                for (int i = 0; i < 6; i++) { l.Add((p + com[i], FLt(r, $"COM_Light{i}"))); l.Add((p + nav[i], FLt(r, $"NAV_Light{i}"))); }
                l.Add((p + "SEL", FLt(r, "SelectLight")));
                string a = AcpP(u), c = $"ACP{u}";
                string[] tr = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB" };
                for (int i = 0; i < tr.Length; i++) l.Add((a + "CALL_" + tr[i], FLt(c, $"TranLight{i + 1}")));
                l.Add((a + "PA", FLt(c, "TranLight8")));
                l.Add((a + "VOICE", FLt(c, "OnVoiceLight")));
            }
            return l.ToArray();
        }

        /// <summary>Llegendes (de dalt / de baix) d'indicadors i polsadors: tren, autofre, BRK FAN, ENG FIRE / FAULT, porta.</summary>
        static readonly (string id, bool upper, string expr)[] FfLegends =
        {
            ("MIP_GEAR_IND_0", true, FPl("GearsUnLock1")), ("MIP_GEAR_IND_0", false, FPl("GearsDnLock1")),
            ("MIP_GEAR_IND_1", true, FPl("GearsUnLock2")), ("MIP_GEAR_IND_1", false, FPl("GearsDnLock2")),
            ("MIP_GEAR_IND_2", true, FPl("GearsUnLock3")), ("MIP_GEAR_IND_2", false, FPl("GearsDnLock3")),
            ("MIP_AUTOBRK_LO", true, FPl("BrakeAuto1_Decel")), ("MIP_AUTOBRK_LO", false, FPl("BrakeAuto1_On")),
            ("MIP_AUTOBRK_MED", true, FPl("BrakeAuto2_Decel")), ("MIP_AUTOBRK_MED", false, FPl("BrakeAuto2_On")),
            ("MIP_AUTOBRK_MAX", true, FPl("BrakeAuto3_Decel")), ("MIP_AUTOBRK_MAX", false, FPl("BrakeAuto3_On")),
            ("MIP_BRK_FAN", true, FPl("BrakeFanHot")), ("MIP_BRK_FAN", false, FPl("BrakeFanOn")),
            ("MIP_AUTO_LAND", true, FPl("ShieldAutoLandLightLA") + "|" + FPl("ShieldAutoLandLightLB")),
            ("MIP_AUTO_LAND", false, FPl("ShieldAutoLandLightLA") + "|" + FPl("ShieldAutoLandLightLB")),
            ("MIP_SIDESTICK_PRIORITY", true, FPl("ShieldSidestickL_Side")), ("MIP_SIDESTICK_PRIORITY", false, FPl("ShieldSidestickL_Mode")),
            ("PED_ENG_FIRE_1", true, FPe("Engine1_Fire")), ("PED_ENG_FIRE_1", false, FPe("Engine1_Fault")),
            ("PED_ENG_FIRE_2", true, FPe("Engine2_Fire")), ("PED_ENG_FIRE_2", false, FPe("Engine2_Fault")),
            ("PED_COCKPIT_DOOR", true, FPe("CockpitDoorOpen")), ("PED_COCKPIT_DOOR", false, FPe("CockpitDoorFault")),
        };

        /// <summary>Selectors: element → interruptor del FF i valor per a cada posició de l'app.</summary>
        static readonly (string id, string dr, double[] map)[] FfPos =
        {
            // (Pere 2026-12-10) INT / RAD de l'ACP: a320/ACPn/Mode, 1 INT, 0 al mig, −1 RAD (comprovat amb l'animació de la VC;
            // RAD momentani: SendFf el torna al mig)
            ("ACP_INT_RAD", "a320/ACP3/Mode", new double[] { 1, 0, -1 }),
            ("PED_ACP1_INT_RAD", "a320/ACP1/Mode", new double[] { 1, 0, -1 }), ("PED_ACP2_INT_RAD", "a320/ACP2/Mode", new double[] { 1, 0, -1 }),
            ("MIP_ND_MODE", FPn + "EFIS_NavModeL", new double[] { 0, 1, 2, 3, 4 }),     // LS, VOR, NAV, ARC, PLAN
            ("MIP_ND_RANGE", FPn + "EFIS_NavRangeL", new double[] { 0, 1, 2, 3, 4, 5 }),
            ("MIP_EFIS_ADFVOR1", FPn + "EFIS_NavReciver1L", new double[] { 0, 1, 2 }),  // ADF, OFF, VOR
            ("MIP_EFIS_ADFVOR2", FPn + "EFIS_NavReciver2L", new double[] { 0, 1, 2 }),
            ("MIP_CLK_GPS", FPn + "ClockMode", new double[] { 0, 1, 2 }),               // GPS, INT, SET
            ("MIP_CLK_RUN", FPn + "ClockElapsed", new double[] { 0, 1, 2 }),            // RUN, STP, RST
            ("MIP_ASKID_NWSTRG", FPn + "BreakASkid", new double[] { 1, 0 }),           // (app 0 = ON)
            ("PED_PARK_BRK", FPd + "ParkBrake", new double[] { 0, 1 }),
            ("PED_ENG_MASTER_1", FPd + "EngineMaster1", new double[] { 0, 1 }), ("PED_ENG_MASTER_2", FPd + "EngineMaster2", new double[] { 0, 1 }),
            ("PED_ENG_MODE", FPd + "EngineMode", new double[] { 0, 1, 2 }),             // CRANK, NORM, IGN START
            ("PED_SW_ATT_HDG", FPd + "SelectIR", new double[] { 0, 1, 2 }), ("PED_SW_AIR_DATA", FPd + "SelectADR", new double[] { 0, 1, 2 }),
            ("PED_SW_EIS_DMC", FPd + "SelectDMC", new double[] { 0, 1, 2 }), ("PED_SW_ECAM_ND_XFR", FPd + "SelectXFR", new double[] { 0, 1, 2 }),
            // XPDR / TCAS del FF (el panell d'abans, no el del ToLiss): STBY / AUTO / ON, SYS 1 / 2, ALT RPTG OFF / ON,
            // THRT / ALL / ABV / BLW, STBY / TA / TA-RA
            ("PED_ATC_MODE", FPd + "ATC_Mode", new double[] { 0, 1, 2 }), ("PED_ATC_SYS", FPd + "ATC_System", new double[] { 0, 1 }),
            ("PED_ATC_ALT_RPTG", FPd + "ATC_Alt", new double[] { 0, 1 }),
            ("PED_TCAS_TRAFFIC", FPd + "TCAS_Show", new double[] { 0, 1, 2, 3 }), ("PED_TCAS_MODE", FPd + "TCAS_Traffic", new double[] { 0, 1, 2 }),
            ("PED_ECP_EMERCANC_GUARD", FPd + "ECAM_CancProt", new double[] { 0, 1 }),
            // (2026-12-12, comprovat a la VC) porta: −1 UNLOCK, 0 NORM, 1 LOCK (l'app: 0 UNLOCK, 1 NORM, 2 LOCK)
            ("PED_COCKPIT_DOOR_SW", FPd + "CockpitDoorSwitch", new double[] { -1, 0, 1 }),
            // (2026-12-12, comprovat a la VC) radar: MODE 0 WX … 3 MAP; SYS 0 = 1, 1 OFF, 2 = 2; GAIN 0 MIN … 5 CAL … 9 MAX
            // (les mateixes posicions que l'app). TILT va a part (FfTilt). MULTISCAN, GCS i PWS no fan res al FF.
            ("PED_WX_MODE", FPd + "WR_WX", new double[] { 0, 1, 2, 3 }), ("PED_WX_SYS", FPd + "WR_POWER", new double[] { 0, 1, 2 }),
            ("PED_WX_GAIN", FPd + "WR_GAIN", new double[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }),
            // rotatius de lluminositat (0 … 27), posicions de l'app 0 … 8
            ("PED_FLOOD_LT_MAIN", FPd + "LightFlood1", Lin(9, 0, 27)), ("PED_INTEG_LT_MAIN", FPd + "LightInteg", Lin(9, 0, 27)),
            ("PED_FLOOD_LT_PED", FPd + "LightFlood2", Lin(9, 0, 27)),
            ("PED_ECAM_UPPER_BRT", FPd + "LightEWD", Lin(9, 0, 27)), ("PED_ECAM_LOWER_BRT", FPd + "LightSD", Lin(9, 0, 27)),
        };

        // pantalles i lectures
        const string FcuP = "a320/Aircraft/FMGS/FCU1/";
        static string FSt(string area, string n) => $"{FCK}{area}/{n}/State";
        /// <summary>(Pere 2026-12-11) Gasos del FF: TLA de l'A320 (REV FULL -20°, ralentí 0°, CL 25°, FLX MCT 35°, TO GA 45°) ↔ app
        /// (-1, 0, 0,58, 0,8, 1). Els topalls encara s'han de comprovar amb la VC. FfThrSim: throttle_ratio (si no hi ha EngineLever).</summary>
        static readonly double[] FfTla = { -20, 0, 25, 35, 45 }, FfThrApp = { -1, 0, 0.58, 0.8, 1 };
        static readonly double[] FfThrSim = { -1, 0, 0.58, 0.8, 1 };
        // (2026-12-11, mesurat) les palanques de la VC del FF es mouen amb model/virtual_input_throttle[0/1] (l'eix que arrossega el
        // ratolí). El FF només hi reacciona quan el valor canvia. Endavant: EngineLever = 20 + 45·v (v 0 … 1 = ralentí … TO GA);
        // enrere: EngineLever = 14 + 14·v (v -1 … 0 = REV FULL … REV IDLE). Zona morta |v| < 0,05 = ralentí.
        const string FfVirtThr = "model/virtual_input_throttle";
        const double FfRevIdleEl = 14, FfVirtDead = 0.06;
        readonly bool[] _ffThrJig = new bool[2];
        /// <summary>EngineLever del FF → posició de l'app (-1 … 1).</summary>
        static double FfElToApp(double el) =>
            el >= 20 ? MapLin(el - 20, FfTla, FfThrApp) : el >= FfRevIdleEl ? 0 : Math.Max(-1, (el - FfRevIdleEl) / FfRevIdleEl);
        /// <summary>Posició de l'app (-1 … 1) → model/virtual_input_throttle del FF (invers de FfElToApp).</summary>
        static double FfAppToVirt(double p)
        {
            if (p > 0.004) return Math.Max(FfVirtDead, MapLin(Math.Min(p, 1), FfThrApp, FfTla) / 45.0);
            if (p < -0.004) return Math.Min(-FfVirtDead, Math.Max(p, -1));
            return 0;
        }
        // (2026-12-12, mesurat amb el FF a terra) TRIM DE PROFUNDITAT
        // · Indicador de la VC: model/controls/pitch_scale (0 … 1, l'escala que gira: 13,5 UP a 0, 4 DN a 35/36) →
        //   graus = 13,5 − 18 · pitch_scale (+ UP). Comprovat amb la VC (0 i ~1,7 UP). Els TrimmDigit1…5 NO són el trim de
        //   profunditat: són la pantalla del RUD TRIM.
        // · Roda de la VC: el ratolí escriu a320/trimComm (manipulador drag_axis). El FF fa un pas cada cop que el valor canvia,
        //   cap amunt = DN, sigui quina sigui la mida del canvi; el pas creix si els canvis arriben seguits (acceleració):
        //   un canvi aïllat = 0,0068°, un per fotograma (~25 ms) ≈ 0,042° (1,7°/s, el mateix sostre que pitch_trim_up/down).
        //   Escriure elevator_trim no fa res. Si l'app es penja no queda res "premut" (a diferència d'una ordre mantinguda).
        const string FfPitchScale = "model/controls/pitch_scale", FfTrimComm = "a320/trimComm";
        static double FfThs(double ps) => 13.5 - 18.0 * ps;
        /// <summary>(2026-12-12, comprovat a la VC) TILT del radar del FF: a320/Pedestal/WR_TILT 0 … 20, 10 = 0°, 20 = 15 UP
        /// (passos d'1,5°); l'app en té 31 d'1° (0 = 15 DN, 15 = 0, 30 = 15 UP).</summary>
        const string FfTilt = FPd + "WR_TILT";
        static int FfTiltIx(double v) => Math.Clamp((int)Math.Round((v - 10) * 1.5, MidpointRounding.AwayFromZero) + 15, 0, 30);
        double? _ffTrimTarget; long _ffTrimTicks; double _ffTrimBase = double.NaN; int _ffTrimRun;
        /// <summary>
        /// (2026-12-12, provat a terra) GRAVITY GEAR del FF: a320/Pedestal/GearsGravity només val 0 o 1 (1 = estès); el FF fa sol
        /// l'animació (maneta fora i 3 voltes en ~5 s, model/controls/gears_gravity 0 … 1; la maneta es tomba entre 0 i 0,0168).
        /// Un clic a la VC ho fa tot: l'app també (treure la manovella o girar-la endavant = 1; guardar-la o girar enrere = 0) i
        /// la manovella de l'app segueix la del FF.
        /// </summary>
        const string FfGrav = FPd + "GearsGravity", FfGravAnim = "model/controls/gears_gravity";
        static readonly double[] FfGravK = { 0, 0.016841145, 0.036868453, 0.063723251, 0.096722789, 0.13518432, 0.1784251, 0.2257624, 0.27651346,
            0.32999551, 0.38552582, 0.44242164, 0.50000018, 0.55757874, 0.61447453, 0.67000479, 0.72348678, 0.77423781, 0.82157505, 0.86481577,
            0.90327728, 0.93627679, 0.96313155, 0.98315883, 0.99567592, 1 };
        static readonly double[] FfGravDeg = { 0, 0, 45, 90, 135, 180, 225, 270, 315, 360, 405, 450, 495, 540, 585, 630, 675, 720, 765, 810, 855, 900,
            945, 990, 1035, 1080 };

        static readonly string[] FfReadsExtra =
        {
            FcuP + "Speed", FcuP + "SpeedIsMach", FcuP + "Lateral", FcuP + "Mode", FcuP + "Altitude", FcuP + "BaroL", FcuP + "BaroTypeL", FcuP + "BaroModeL",
            FPn + "FCU_AltitudeStep", FPn + "EFIS_BaroTypeL",
            "sim/cockpit2/controls/gear_handle_down", "sim/cockpit2/controls/flap_handle_request_ratio", "sim/cockpit2/controls/speedbrake_ratio",
            "sim/cockpit2/controls/rudder_trim", "sim/cockpit2/engine/actuators/throttle_ratio", FfVirtThr,
            "model/controls/brake_accum", "model/controls/brake_apply1", "model/controls/brake_apply2",
            // trim de profunditat (indicador i roda de la VC) i TILT del radar (vegeu FfTiltIx)
            FfPitchScale, FfTrimComm, FfTilt, FfGrav, FfGravAnim,
            // DDRMI (vegeu PublishFfMisc)
            "model/controls/nav_heading", "model/controls/nav_course1", "model/controls/nav_course2",
            "model/controls/nav_fault1", "model/controls/nav_fault2", "model/controls/nav_fault_heading",
            TailDr,
            // (Pere 2026-12-11) palanques pròpies del FF (publish.txt): per calibrar-les i deixar les genèriques d'X-Plane
            FCK + "Pedestal/EngineLever1", FCK + "Pedestal/EngineLever2", FCK + "Pedestal/FlapsLever", FCK + "Pedestal/SpoilersLever",
            FCK + "Panel/GearsLever/Position", FCK + "Pedestal/RudderTrimm/Position",
        };
        static IEnumerable<string> FfDigitReads()
        {
            for (int i = 1; i <= 5; i++) yield return FSt("Panel", $"FCU_SpeedDigit{i}");
            for (int i = 1; i <= 4; i++) yield return FSt("Panel", $"FCU_LateralDigit{i}");
            for (int i = 1; i <= 6; i++) { yield return FSt("Panel", $"FCU_AltitudeDigit{i}"); yield return FSt("Panel", $"FCU_VerticalDigit{i}"); }
            for (int i = 1; i <= 5; i++) { yield return FSt("Panel", $"EFIS_BaroDigit{i}L"); yield return FSt("Panel", $"ClockChrono_Digit{i}"); yield return FSt("Panel", $"ClockElapsed_Digit{i}"); }
            for (int i = 1; i <= 7; i++) yield return FSt("Panel", $"ClockDateTime_Digit{i}");
            for (int i = 1; i <= 4; i++) yield return FSt("Pedestal", $"ATC_CodeDigit{i}");
            for (int i = 1; i <= 5; i++) { yield return FSt("Pedestal", $"TrimmDigit{i}"); yield return FSt("Overhead", $"ElecBat1_Digit{i}"); yield return FSt("Overhead", $"ElecBat2_Digit{i}"); }
            for (int u = 1; u <= 3; u++) for (int i = 1; i <= 11; i++) { yield return FSt($"RMP{u}", $"DigitC{i}"); yield return FSt($"RMP{u}", $"DigitS{i}"); }
            for (int u = 1; u <= 2; u++) for (int i = 1; i <= 5; i++) yield return FSt("Panel", $"NavDist{u}_Digit{i}");   // DME del DDRMI
            for (int u = 1; u <= 3; u++)
                for (int i = 1; i <= 15; i++) { yield return $"a320/ACP{u}/Recv{i}"; yield return $"a320/ACP{u}/RecvVolume{i}"; }
            for (int u = 1; u <= 3; u++) yield return $"a320/RMP{u}/Power";
            for (int u = 1; u <= 3; u++) yield return $"a320/ACP{u}/OnVoice";
            for (int u = 1; u <= 3; u++) yield return $"a320/RMP{u}/NavProt";
        }
        const string FfMcduP = "a320/Aircraft/FMGS/MCDU";
        static IEnumerable<string> FfMcduReads()
        {
            for (int u = 1; u <= 2; u++) for (int r = 1; r <= 14; r++) { yield return $"{FfMcduP}{u}/DisplayLines{r}"; yield return $"{FfMcduP}{u}/DisplayAttrs{r}"; }
        }

        static IEnumerable<string> FfSpecs()
        {
            foreach (var e in FfOvhd)
            {
                foreach (var s in TlSpecs(e.In)) yield return s;
                foreach (var s in TlSpecs(e.U)) yield return s;
                foreach (var s in TlSpecs(e.L)) yield return s;
                if (e.Cover != null) yield return e.Cover;
                if (e.Dr != null) yield return e.Dr;
            }
            foreach (var (_, ex) in FfLights) foreach (var s in TlSpecs(ex)) yield return s;
            foreach (var (_, _, ex) in FfLegends) foreach (var s in TlSpecs(ex)) yield return s;
            foreach (var (_, dr, _) in FfPos) yield return dr;
            foreach (var n in FfReadsExtra) yield return n;
            foreach (var n in FfDigitReads()) yield return n;
            yield return FO + "LightAnnun";
        }
        static IEnumerable<string> FfAllActions() =>
            FfOvhd.SelectMany(TlAllActions).Concat(FfActs.Values.SelectMany(TlActions));
        static IEnumerable<string> FfWrites() =>
            FfAllActions().Where(a => !TlIsCmd(a)).Select(a => TlBase(a[..a.IndexOf('=')]))
                .Concat(FfPos.Select(p => p.dr)).Concat(new[] { "sim/cockpit2/controls/flap_handle_request_ratio", "sim/cockpit2/controls/speedbrake_ratio", "sim/cockpit2/engine/actuators/throttle_ratio", FfTrimComm, FfTilt })
                .Concat(Enumerable.Range(1, 3).SelectMany(u => Enumerable.Range(1, 15).Select(i => $"a320/ACP{u}/RecvVolume{i}"))).Distinct();
        static IEnumerable<string> FfCommands() =>
            FfAllActions().Where(TlIsCmd).Select(a => a[(a.IndexOf(':') + 1)..])
                .Concat(Enumerable.Range(1, 3).SelectMany(u => Enumerable.Range(1, 15).Select(i => $"a320/ACP{u}/Recv{i}_switch_click"))).Distinct();

        /// <summary>Una sessió amb el FF carregat (com SessionAsync): resol IDs d'una sola petició, se subscriu i escolta.</summary>
        async Task FfSessionAsync(CancellationToken ct)
        {
            _cmdIds.Clear(); _drIds.Clear(); _drNames.Clear(); _values.Clear(); _lastBaro = null; _lastFcu = null; _lastAltStep = null; _lastLights.Clear(); _lastPos.Clear(); _lastThr = null; _lastLegends.Clear(); _lastClock = null; _lastGear = null; _lastBrakes = null; _lastTail = null; _lastTrim = null; _lastFlaps = null; _lastDisp.Clear(); _lastSpdBrk = null;
            _ffText.Clear(); _lastMcdu[0] = _lastMcdu[1] = null;
            var reads = new HashSet<string>(FfSpecs().Select(TlBase).Concat(FfMcduReads()));
            var writes = new HashSet<string>(FfWrites());
            var cmds = new HashSet<string>(FfCommands());
            // publish.txt del FF: hi afegeix les variables de l'avió que l'app necessita (només les veu després de reiniciar X-Plane)
            var need = reads.Concat(writes).Where(n => n.StartsWith("a320/Aircraft/") && !n.EndsWith("/Intensity")).ToList();
            _ = Task.Run(() =>
            {
                var denied = new List<(string file, string content)>();
                int added = FfEnsurePublish(need, denied);
                if (added > 0 || denied.Count > 0) _ffLateShown = true;   // (ja surt l'avís del publish.txt: no cal el de FfWatchLateAsync)
                if (denied.Count > 0) Post(() => FfPublishNeedsAdmin?.Invoke(denied));
                else if (added > 0) Post(() => FfPublishAdded?.Invoke());
            });
            // (el FF té milers de datarefs: una sola petició per a tots, i una altra per als commands)
            _ffScalar.Clear();
            using (var resp = await _http.GetAsync(RestBase + "datarefs?fields=id,name,value_type", ct))
            {
                resp.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
                foreach (var e in doc.RootElement.GetProperty("data").EnumerateArray())
                {
                    string? name = e.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (name == null || !e.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out long id)) continue;
                    // (d'un sol número: es pot llegir per RREF, XPlaneLink.Rref.cs)
                    if (reads.Contains(name) && e.TryGetProperty("value_type", out var vt) && vt.GetString() is "float" or "int" or "double") _ffScalar.Add(name);
                    if (reads.Contains(name)) { _drIds[name] = id; _drNames[id] = name; }
                    else if (writes.Contains(name)) _drIds[name] = id;
                }
            }
            using (var cr = await _http.GetAsync(RestBase + "commands?fields=id,name", ct))
            {
                cr.EnsureSuccessStatusCode();
                using var cdoc = JsonDocument.Parse(await cr.Content.ReadAsByteArrayAsync(ct));
                foreach (var e in cdoc.RootElement.GetProperty("data").EnumerateArray())
                {
                    string? name = e.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (name != null && cmds.Contains(name) && e.TryGetProperty("id", out var idEl) && idEl.TryGetInt64(out long cid)) _cmdIds[name] = cid;
                }
            }
            FfLogMissing(reads, cmds);

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri(WsUrl), ct);
            _ws = ws;
            try
            {
                var gone = await SubscribeValidAsync(ws, ct);
                if (gone.Count > 0 && Diag.On)
                    try { System.IO.File.AppendAllText("ff_missing.txt", $"\r\n{DateTime.Now:HH:mm:ss}  {gone.Count} a la llista de l'API però ja no existeixen (no subscrits)\r\n" + string.Join("\r\n", gone)); } catch { }
                // (Pere 2026-12-26) FCU, EFIS, RMP i ATC per UDP (RREF, ~41 ms) en lloc del WebSocket (~175 ms): un cop comprovat
                // que existeixen (la subscripció de dalt treu els que no), es deixen de rebre pel WebSocket. Si X-Plane no respon
                // per UDP, tot continua pel WebSocket (XPlaneLink.Rref.cs).
                var fast = await StartRrefAsync(FfRrefCandidates().Where(_ffScalar.Contains), HandleFf, ct);
                if (fast.Count > 0)
                    await SendAsync(new { req_id = NextReq(), type = "dataref_unsubscribe_values", @params = new { datarefs = fast.Select(n => (object)new { id = _drIds[n] }).ToList() } });
                SetLoaded(true);
                RrefFeedOn();
                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                // (moltes: el FF ha perdut el que publica; cal reiniciar X-Plane: avís)
                if (gone.Count >= 20) Post(() => FfDataLost?.Invoke());
                Task watch = WatchAircraftAsync(sessionCts.Token, FfProbe);
                // (si n'hi ha que el FF ha deixat de publicar, quan tornin es torna a començar la sessió per subscriure-les)
                if (gone.Count > 0) watch = Task.WhenAny(watch, FfWatchBackAsync(gone.Contains(FcuP + "Speed") ? FcuP + "Speed" : gone[0], sessionCts.Token));
                // (Pere 2026-12-26, vist a l'SFSmonitor) canviant d'avió amb l'app oberta, les variables del FF (a320/Aircraft/…)
                // poden arribar uns segons tard: si encara no hi són, es mira cada 2 s i, quan hi són, la sessió es refà per agafar-les.
                // Si al cap de 20 s encara no hi són, l'avís de reiniciar X-Plane.
                string? late = new[] { FcuP + "Speed", FSt("Panel", "FCU_AltitudeDigit1") }.FirstOrDefault(n => !_drIds.ContainsKey(n));
                if (late != null) watch = Task.WhenAny(watch, FfWatchLateAsync(late, sessionCts.Token));
                var buf = new byte[256 * 1024];
                var msg = new System.IO.MemoryStream();
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested && !watch.IsCompleted)
                {
                    var recv = ws.ReceiveAsync(new ArraySegment<byte>(buf), sessionCts.Token);
                    if (await Task.WhenAny(recv, watch) == watch) break;
                    var r = await recv;
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    msg.Write(buf, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    try { lock (_msgLock) HandleFf(msg.ToArray()); } catch (Exception ex) { TolErr("FF_MSG", ex); }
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

        /// <summary>
        /// L'app ha afegit línies al publish.txt del FF: cal reiniciar X-Plane perquè el FF les publiqui.
        /// </summary>
        public event Action? FfPublishAdded;
        /// <summary>El FF ha deixat de publicar molts dels seus datarefs (vol nou sense reiniciar X-Plane).</summary>
        public event Action? FfDataLost;
        /// <summary>
        /// No s'ha pogut escriure el publish.txt (carpeta protegida, p.ex. Program Files): fitxers i contingut complet que
        /// hi hauria d'anar (l'app els pot copiar amb permís d'administrador).
        /// </summary>
        public event Action<List<(string file, string content)>>? FfPublishNeedsAdmin;

        /// <summary>
        /// (Pere 2026-12-10) Afegeix al publish.txt del FF (a l'arrel de l'avió i a data/) les variables que hi falten.
        /// La carpeta d'X-Plane surt del programa en marxa o de %LOCALAPPDATA%\x-plane_install_12.txt; el FF és la carpeta
        /// d'Aircraft (fins a 3 nivells) amb A320.acf i data/a320cockpit.ini. Retorna quantes línies ha afegit en total.
        /// </summary>
        static int FfEnsurePublish(IList<string> need, List<(string file, string content)> denied)
        {
            int added = 0;
            try
            {
                foreach (var dir in FfAircraftDirs())
                {
                    var files = new[] { System.IO.Path.Combine(dir, "publish.txt"), System.IO.Path.Combine(dir, "data", "publish.txt") };
                    foreach (var file in files)
                    {
                        try
                        {
                            var have = System.IO.File.Exists(file) ? System.IO.File.ReadAllLines(file) : Array.Empty<string>();
                            var set = new HashSet<string>(have.Select(l => l.Trim()), StringComparer.Ordinal);
                            var add = need.Where(n => !set.Contains(n)).Distinct().ToList();
                            if (add.Count == 0) continue;
                            string txt = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : "";
                            var sb = new StringBuilder(txt);
                            if (sb.Length > 0 && txt[^1] != '\n') sb.Append("\r\n");
                            foreach (var n in add) sb.Append(n).Append("\r\n");
                            try { System.IO.File.WriteAllText(file, sb.ToString()); added += add.Count; }
                            catch (UnauthorizedAccessException) { denied.Add((file, sb.ToString())); }
                        }
                        catch (Exception ex) { TolErr("FF publish.txt " + file, ex); }
                    }
                }
            }
            catch (Exception ex) { TolErr("FF publish.txt", ex); }
            return added;
        }

        /// <summary>Carpetes del FF A320 dins d'Aircraft (vegeu FfEnsurePublish).</summary>
        static IEnumerable<string> FfAircraftDirs()
        {
            var roots = new List<string>();
            try
            {
                foreach (var p in System.Diagnostics.Process.GetProcessesByName("X-Plane"))
                    try { if (p.MainModule?.FileName is string exe) roots.Add(System.IO.Path.GetDirectoryName(exe)!); } catch { }
            }
            catch { }
            try
            {
                string cfg = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "x-plane_install_12.txt");
                if (System.IO.File.Exists(cfg))
                    foreach (var l in System.IO.File.ReadAllLines(cfg)) if (l.Trim().Length > 0) roots.Add(l.Trim());
            }
            catch { }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in roots)
            {
                string ac = System.IO.Path.Combine(r, "Aircraft");
                if (!System.IO.Directory.Exists(ac)) continue;
                var level = new List<string> { ac };
                for (int depth = 0; depth < 3 && level.Count > 0; depth++)
                {
                    var next = new List<string>();
                    foreach (var d in level)
                    {
                        string[] subs;
                        try { subs = System.IO.Directory.GetDirectories(d); } catch { continue; }
                        foreach (var sd in subs)
                        {
                            if (System.IO.File.Exists(System.IO.Path.Combine(sd, "A320.acf")) && System.IO.File.Exists(System.IO.Path.Combine(sd, "data", "a320cockpit.ini")))
                            { if (seen.Add(System.IO.Path.GetFullPath(sd))) yield return sd; }
                            else next.Add(sd);
                        }
                    }
                    level = next;
                }
            }
        }

        /// <summary>
        /// (Pere 2026-12-11) Després de crear un vol nou sense reiniciar X-Plane, el FF deixa de publicar els seus datarefs
        /// (a320/Aircraft/…: llums, FCU, MCDU). Cada 10 s es mira si n'ha tornat un; si és així, acaba (la sessió es refà).
        /// </summary>
        async Task FfWatchBackAsync(string name, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(10000, ct); } catch { return; }
                try
                {
                    if (await LookupId("datarefs", name, ct) is long id)
                        using (var r = await _http.GetAsync(RestBase + $"datarefs/{id}/value", ct))
                            if (r.IsSuccessStatusCode) return;
                }
                catch (OperationCanceledException) { return; }
                catch { }
            }
        }

        /// <summary>
        /// (Pere 2026-12-26) Una variable del FF que encara no existia en començar la sessió: cada 2 s es mira si ja hi és i,
        /// si és així, acaba (la sessió es refà). Si al cap de 20 s no hi és, l'avís de reiniciar X-Plane (FfDataLost, un cop).
        /// </summary>
        async Task FfWatchLateAsync(string name, CancellationToken ct)
        {
            long t0 = Environment.TickCount64;
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(2000, ct); } catch { return; }
                try { if (await LookupId("datarefs", name, ct) is long) return; }
                catch (OperationCanceledException) { return; }
                catch { }
                if (!_ffLateShown && Environment.TickCount64 - t0 > 20000) { _ffLateShown = true; Post(() => FfDataLost?.Invoke()); }
            }
        }
        bool _ffLateShown;

        /// <summary>(diagnosi) datarefs i commands del FF que no s'han trobat (p.ex. publish.txt sense carregar).</summary>
        void FfLogMissing(HashSet<string> reads, HashSet<string> cmds)
        {
            if (!Diag.On) return;
            try
            {
                var miss = reads.Where(n => !_drIds.ContainsKey(n)).Concat(cmds.Where(c => !_cmdIds.ContainsKey(c)).Select(c => "cmd " + c)).ToList();
                System.IO.File.WriteAllText("ff_missing.txt", $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {miss.Count} no trobats\r\n" + string.Join("\r\n", miss));
            }
            catch { }
        }

        readonly Dictionary<string, string> _ffText = new();

        void HandleFf(byte[] data)
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var t) || t.GetString() != "dataref_update_values") return;
            if (!root.TryGetProperty("data", out var d) || d.ValueKind != JsonValueKind.Object) return;
            var mcduDirty = new bool[2];
            lock (_values)
            {
                foreach (var p in d.EnumerateObject())
                {
                    if (!long.TryParse(p.Name.Trim(), out var id) || !_drNames.TryGetValue(id, out var name)) continue;
                    var v = p.Value;
                    if (v.ValueKind == JsonValueKind.String)
                    {
                        string txt;
                        try { txt = Encoding.Latin1.GetString(Convert.FromBase64String(v.GetString() ?? "")).Split('\0')[0]; }
                        catch { continue; }
                        if (name.StartsWith(FfMcduP)) mcduDirty[name[FfMcduP.Length] == '2' ? 1 : 0] = true;
                        if (name == TailDr)
                        {
                            string tail = txt.Trim();
                            if (_lastTail != tail) { _lastTail = tail; Post(() => RegistrationChanged?.Invoke(tail)); }
                            continue;
                        }
                        _ffText[name] = txt;
                        continue;
                    }
                    if (v.ValueKind == JsonValueKind.Array)
                    {
                        int n = v.GetArrayLength();
                        for (int i = 0; i < n; i++) if (v[i].ValueKind == JsonValueKind.Number) _values[$"{name}[{i}]"] = v[i].GetDouble();
                        if (n > 0 && v[0].ValueKind == JsonValueKind.Number) _values[name] = v[0].GetDouble();
                        continue;
                    }
                    if (v.ValueKind == JsonValueKind.Number) _values[name] = v.GetDouble();
                }
                PublishFf();
            }
            if (mcduDirty[0] || mcduDirty[1]) PublishFfMcdu(mcduDirty);
        }

        // ── publicació ──
        double FV(string n) => _values.TryGetValue(n, out var v) ? v : 0;
        int FDig(string n) => (int)Math.Round(FV(n));
        /// <summary>Xifra d'una cel·la (codi 1 … 10 = 0 … 9), o −1.</summary>
        int FNum(string n) { int c = FDig(n); return c is >= 1 and <= 10 ? c - 1 : -1; }

        void PublishFf()
        {
            bool annTest = FV(FO + "LightAnnun") > 1.5;
            PublishTl(FfOvhd, annTest);
            foreach (var (id, ex) in FfLights)
            {
                if (!TlSpecs(ex).All(_values.ContainsKey)) continue;
                bool on = TlEval(ex);
                if (_lastLights.TryGetValue(id, out var was) && was == on) continue;
                _lastLights[id] = on;
                Post(() => LightChanged?.Invoke(id, on));
            }
            foreach (var (id, up, ex) in FfLegends)
                if (TlSpecs(ex).All(_values.ContainsKey)) PubLegend(id, up, TlEval(ex));
            foreach (var (id, dr, map) in FfPos)
                if (_values.TryGetValue(dr, out var pv)) PubPos(id, NearestIx(map, pv));
            try { PublishFfFcu(); } catch (Exception ex) { TolErr("FF_FCU", ex); }
            try { PublishFfMisc(); } catch (Exception ex) { TolErr("FF_MISC", ex); }
        }
        static int NearestIx(double[] map, double x)
        {
            int best = 0;
            for (int i = 1; i < map.Length; i++) if (Math.Abs(map[i] - x) < Math.Abs(map[best] - x)) best = i;
            return best;
        }

        void PublishFfFcu()
        {
            string P(string n) => FSt("Panel", n);
            if (!_values.ContainsKey(P("FCU_AltitudeDigit1"))) return;
            // amb corrent, alguna cel·la de la pantalla té alguna cosa
            bool power = Enumerable.Range(1, 6).Any(i => FDig(P($"FCU_AltitudeDigit{i}")) != 0) || Enumerable.Range(1, 5).Any(i => FDig(P($"FCU_SpeedDigit{i}")) != 0);
            // SPD: valor del FCU1 (també Mach); guionets si la primera xifra és "-" (13); punt de gestionat a la 5a cel·la
            bool mach = FV(FcuP + "SpeedIsMach") > 0.5;
            double spd = FV(FcuP + "Speed"); if (mach && spd > 5) spd /= 100.0;
            bool spdDash = FDig(P("FCU_SpeedDigit1")) == 13 || FDig(P("FCU_SpeedDigit3")) == 13, spdDot = FDig(P("FCU_SpeedDigit5")) != 0;
            // HDG / TRK: xifres 1 … 3, guionets (13), punt (4a cel·la)
            int h1 = FNum(P("FCU_LateralDigit1")), h2 = FNum(P("FCU_LateralDigit2")), h3 = FNum(P("FCU_LateralDigit3"));
            bool hdgDash = FDig(P("FCU_LateralDigit1")) == 13, hdgDot = FDig(P("FCU_LateralDigit4")) != 0;
            double hdg = h1 >= 0 && h2 >= 0 && h3 >= 0 ? h1 * 100 + h2 * 10 + h3 : FV(FcuP + "Lateral");
            bool trk = FV(FcuP + "Mode") > 0.5;
            // ALT: 5 xifres; punt a la 6a cel·la
            double alt = 0;
            for (int i = 1; i <= 5; i++) { int dd = FNum(P($"FCU_AltitudeDigit{i}")); alt = alt * 10 + Math.Max(0, dd); }
            if (alt == 0 && FDig(P("FCU_AltitudeDigit1")) == 0) alt = FV(FcuP + "Altitude") * 100;
            bool altDot = FDig(P("FCU_AltitudeDigit6")) != 0;
            // V/S / FPA: signe (11 +, 12 −), xifres a les cel·les 2 i 4 (V/S: milers i centenars, "oo" a 5 i 6; FPA: x.x amb el punt a la 3)
            int s1 = FDig(P("FCU_VerticalDigit1"));
            bool vsDash = FDig(P("FCU_VerticalDigit2")) == 13;
            int v2 = Math.Max(0, FNum(P("FCU_VerticalDigit2"))), v4 = Math.Max(0, FNum(P("FCU_VerticalDigit4")));
            double sign = s1 == 12 ? -1 : 1;
            double vs = sign * (v2 * 1000 + v4 * 100), fpa = sign * (v2 + v4 / 10.0);
            var s = new panelAIR1000.FcuState(power, spd, mach, spdDash, spdDot, hdg, hdgDash, hdgDot, trk, alt, altDot, vs, fpa, vsDash);
            if (s != _lastFcu) { _lastFcu = s; Post(() => FcuChanged?.Invoke(s)); }
            if (_values.TryGetValue(FPn + "FCU_AltitudeStep", out var stp))
            {
                bool k = stp > 0.5;
                if (k != _lastAltStep) { _lastAltStep = k; Post(() => AltStepChanged?.Invoke(k)); }
            }
            // QNH del capità (FCU1: BaroL en centèsimes d'inHg o en hPa, BaroTypeL 0 inHg / 1 hPa, BaroModeL 0 STD)
            if (_values.ContainsKey(FcuP + "BaroL"))
            {
                bool bpow = Enumerable.Range(1, 5).Any(i => FDig(P($"EFIS_BaroDigit{i}L")) != 0);
                bool hg = FV(FPn + "EFIS_BaroTypeL") < 0.5;
                double raw = FV(FcuP + "BaroL"), val = hg ? raw / 100.0 : raw;
                // (Pere 2026-12-10) BaroModeL: 0 STD, 1 QFE, 2 QNH (segons Pere, la VC ho mostra així; l'app: 1 QNH, 2 QFE)
                int bm = (int)Math.Clamp(Math.Round(FV(FcuP + "BaroModeL")), 0, 2);
                var baro = (bpow, bm == 0 ? 0 : 3 - bm, val, hg);
                if (_lastBaro != baro) { _lastBaro = baro; Post(() => BaroChanged?.Invoke(baro.Item1, baro.Item2, baro.Item3, baro.Item4)); }
            }
        }

        void PublishFfMisc()
        {
            string Cell(string n) { int c = FDig(n); return c is >= 1 and <= 10 ? ((char)('0' + c - 1)).ToString() : c == 20 ? ":" : " "; }
            // rellotge: CHR "MM:SS" (cel·les 1, 2, 4, 5), UTC (1, 2 : 4, 5 : 6, 7), ET "HH:MM"; tot buit = apagada
            string Pn(string n) => FSt("Panel", n);
            if (_values.ContainsKey(Pn("ClockDateTime_Digit1")))
            {
                string Two(string a, string b) => Cell(a) + Cell(b);
                bool Any(string pre, int n) => Enumerable.Range(1, n).Any(i => FDig(Pn($"{pre}{i}")) != 0);
                string chr = Any("ClockChrono_Digit", 5) ? Two(Pn("ClockChrono_Digit1"), Pn("ClockChrono_Digit2")) + ":" + Two(Pn("ClockChrono_Digit4"), Pn("ClockChrono_Digit5")) : "";
                string utc = Any("ClockDateTime_Digit", 7) ? Two(Pn("ClockDateTime_Digit1"), Pn("ClockDateTime_Digit2")) + ":" + Two(Pn("ClockDateTime_Digit4"), Pn("ClockDateTime_Digit5")) + ":" + Two(Pn("ClockDateTime_Digit6"), Pn("ClockDateTime_Digit7")) : "";
                string et = Any("ClockElapsed_Digit", 5) ? Two(Pn("ClockElapsed_Digit1"), Pn("ClockElapsed_Digit2")) + ":" + Two(Pn("ClockElapsed_Digit4"), Pn("ClockElapsed_Digit5")) : "";
                var c = (chr, utc, et);
                if (_lastClock != c) { _lastClock = c; Post(() => ClockChanged?.Invoke(c.chr, c.utc, c.et)); }
            }
            void Disp(string id, string txt)
            {
                if (_lastDisp.TryGetValue(id, out var old) && old == txt) return;
                _lastDisp[id] = txt;
                Post(() => DisplayChanged?.Invoke(id, txt));
            }
            // (Pere 2026-12-11) DDRMI: rosa = nav_heading·360 (el rumb que queda a dalt); agulles: angle a la pantalla (horari des de
            // dalt) = −nav_course·360 (comprovat amb la captura de la VC: rumb 243,6, agulla 1 a 228°); DME: NavDist{1,2}_Digit1…5
            // (1 … 10 = 0 … 9, 15 = punt). Un sol text cap a l'element MIP_DDRMI: "rumb;agulla1;agulla2;banderes;dme1;dme2".
            if (_values.TryGetValue("model/controls/nav_heading", out var nh))
            {
                string Dme(int u)
                {
                    var sb = new StringBuilder();
                    for (int i = 1; i <= 5; i++)
                    {
                        int c = FDig(FSt("Panel", $"NavDist{u}_Digit{i}"));
                        sb.Append(c is >= 1 and <= 10 ? (char)('0' + c - 1) : c == 15 ? '.' : c == 11 ? '-' : ' ');
                    }
                    return sb.ToString();
                }
                int fl = (FV("model/controls/nav_fault1") > 0.5 ? 1 : 0) | (FV("model/controls/nav_fault2") > 0.5 ? 2 : 0) | (FV("model/controls/nav_fault_heading") > 0.5 ? 4 : 0);
                var ci = CultureInfo.InvariantCulture;
                Disp("MIP_DDRMI", string.Join(";", (nh * 360).ToString("0.0", ci), (FV("model/controls/nav_course1") * 360).ToString("0.0", ci),
                    (FV("model/controls/nav_course2") * 360).ToString("0.0", ci), fl.ToString(ci), Dme(1), Dme(2)));
            }
            // codi ATC
            if (_values.ContainsKey(FSt("Pedestal", "ATC_CodeDigit1")))
                Disp("PED_ATC_CODE", string.Concat(Enumerable.Range(1, 4).Select(i => Cell(FSt("Pedestal", $"ATC_CodeDigit{i}")))).TrimEnd());
            // pantalles de les RMP: 11 cel·les, xifres a les senars i punt decimal a les parells
            for (int u = 1; u <= 3; u++)
                foreach (var (k, id) in new[] { ("C", RmpP(u) + "ACTIVE"), ("S", RmpP(u) + "STBY") })
                {
                    if (!_values.ContainsKey(FSt($"RMP{u}", $"Digit{k}1"))) continue;
                    var sb = new StringBuilder();
                    for (int i = 1; i <= 11; i++)
                    {
                        string n = FSt($"RMP{u}", $"Digit{k}{i}");
                        // (Pere 2026-12-12) rumb del VOR / ILS a la STBY/CRS: "C-245" = 11 "C", 12 "-"
                        if (i % 2 == 1) sb.Append(FDig(n) switch { 11 => "C", 12 => "-", _ => Cell(n) }); else if (FDig(n) != 0) sb.Append('.');
                    }
                    Disp(id, sb.ToString().Trim());
                }
            // RMP: ON / OFF (app 0 = ON) i tapa del NAV
            for (int u = 1; u <= 3; u++)
            {
                if (_values.TryGetValue($"a320/RMP{u}/Power", out var pw)) PubPos(RmpP(u) + "ON_OFF", pw > 0.5 ? 0 : 1);
                if (_values.TryGetValue($"a320/RMP{u}/NavProt", out var np)) PubPos(RmpP(u) + "NAV_GUARD", np > 0.5 ? 1 : 0);
            }
            // voltatge de les bateries ("28.7": xifres i el punt, 11)
            for (int b = 1; b <= 2; b++)
            {
                if (!_values.ContainsKey(FSt("Overhead", $"ElecBat{b}_Digit1"))) continue;
                var sb = new StringBuilder();
                for (int i = 1; i <= 5; i++) { string n = FSt("Overhead", $"ElecBat{b}_Digit{i}"); int c = FDig(n); if (c is >= 1 and <= 10) sb.Append((char)('0' + c - 1)); else if (c == 11) sb.Append('.'); }
                Disp(b == 1 ? "ELEC_BAT1_V" : "ELEC_BAT2_V", sb.ToString());
            }
            // trim de profunditat: l'indicador de la VC (vegeu FfPitchScale)
            if (_values.TryGetValue(FfPitchScale, out var pscale))
            {
                float tr = (float)Math.Round(FfThs(pscale), 3);
                if (_lastTrim != tr) { _lastTrim = tr; Post(() => TrimChanged?.Invoke(tr)); }
            }
            // (2026-12-12, comprovat a la VC: "L 1.1" = 11 0 2 13 2) pantalla del RUD TRIM: TrimmDigit1 = 11 L / 12 R, 2 desenes,
            // 3 unitats, 4 punt, 5 dècimes (1 … 10 = 0 … 9, 0 = buida)
            if (_values.ContainsKey(FSt("Pedestal", "TrimmDigit1")))
            {
                string Tn(int i) => FSt("Pedestal", $"TrimmDigit{i}");
                bool any = Enumerable.Range(1, 5).Any(i => FDig(Tn(i)) != 0);
                int side = FDig(Tn(1)), tens = FNum(Tn(2)), units = FNum(Tn(3)), tenths = FNum(Tn(5));
                string rt = !any ? "" : (side == 11 ? "L" : side == 12 ? "R" : " ") + (tens > 0 ? (char)('0' + tens) : ' ')
                    + (units >= 0 ? (char)('0' + units) : ' ') + (FDig(Tn(4)) != 0 ? "." : "") + (tenths >= 0 ? (char)('0' + tenths) : ' ');
                Disp("PED_RUD_TRIM_DISP", rt);
            }
            if (_values.TryGetValue(FfTilt, out var tiltv)) PubPos("PED_WX_TILT", FfTiltIx(tiltv));
            // GRAVITY GEAR: manovella (fora / guardada i voltes) de l'animació del FF
            if (_values.TryGetValue(FfGravAnim, out var ga))
            {
                ga = Math.Clamp(ga, 0, 1);
                bool dep = ga >= FfGravK[1] * 0.5;
                double turns = MapLin(ga, FfGravK, FfGravDeg) / 360.0;
                PubPos("PED_GRAVITY_CRANK", (dep ? 1000 : 0) + (int)Math.Round(turns * 100));
                PubPos("PED_GRAVITY_GEAR", ga >= 0.999 ? 1 : 0);
            }
            // ACP: rotatius (Recv 0 = estirat, s'escolta), volum 0 … 27; ordre Recv1 … 15: VHF1, VHF2, VHF3, HF1, HF2, INT, CAB,
            // PA, VOR1, VOR2, MKR, ILS, MLS, ADF1, ADF2
            // VOICE de l'ACP: al FF queda enfonsada (OnVoice = 1) fins que es torna a prémer
            for (int u = 1; u <= 3; u++)
                if (_values.TryGetValue($"a320/ACP{u}/OnVoice", out var ov)) PubPos(AcpP(u) + "VOICE", ov > 0.5 ? 1 : 0);
            for (int u = 1; u <= 3; u++)
                for (int i = 0; i < FfAcpKnobs.Length; i++)
                {
                    string app = FfAcpKnobs[i], id = $"{AcpP(u)}VOL_{app}";
                    if (_values.TryGetValue($"a320/ACP{u}/Recv{i + 1}", out var rv)) PubPos(id, rv < 0.5 ? 1 : 0);
                    if (_values.TryGetValue($"a320/ACP{u}/RecvVolume{i + 1}", out var vv))
                        PubPos(id + "#VOL", (int)Math.Round(Math.Clamp(vv / 27.0, 0, 1) * panelAIR1000.OhAcpVol.Steps));
                }
            // tren, frens, flaps, speed brake, gas, RUD TRIM
            if (_values.TryGetValue("sim/cockpit2/controls/gear_handle_down", out var gd))
            {
                bool down = gd > 0.5;
                if (_lastGear != down) { _lastGear = down; Post(() => GearChanged?.Invoke(down)); }
            }
            if (_values.TryGetValue("model/controls/brake_accum", out var ba) && _values.TryGetValue("model/controls/brake_apply1", out var bl) && _values.TryGetValue("model/controls/brake_apply2", out var br))
            {
                // (Pere 2026-12-11) ACCU: brake_accum 0 … 1 = escala sencera 0 … 4 (0,75 = 3000 PSI, com la VC); BRAKES 0 … 1 = 0 … 3
                var b = ((float)Math.Round(ba * 4, 2),(float)Math.Round(bl * 3, 2), (float)Math.Round(br * 3, 2));
                if (_lastBrakes != b) { _lastBrakes = b; Post(() => BrakesChanged?.Invoke(b.Item1, b.Item2, b.Item3)); }
            }
            // (Pere 2026-12-11) primer la palanca del FF (FlapsLever 0 … 4, comprovat: 1 amb l'animació a 0,25); si no hi és, la d'X-Plane
            bool ffFl = _values.TryGetValue(FCK + "Pedestal/FlapsLever", out var ffl);
            if (ffFl || _values.TryGetValue("sim/cockpit2/controls/flap_handle_request_ratio", out ffl))
            {
                int fi = ffFl ? (int)Math.Round(Math.Clamp(ffl, 0, 4)) : (int)Math.Round(Math.Clamp(ffl, 0, 1) * 4);
                if (_lastFlaps != fi) { _lastFlaps = fi; Post(() => PositionChanged?.Invoke("PED_FLAPS", fi)); }
            }
            // (Pere 2026-12-11) primer la palanca del FF (SpoilersLever: -1 armat, comprovat amb speedbrake_ratio -0,5; 0 recollit)
            bool ffSb = _values.TryGetValue(FCK + "Pedestal/SpoilersLever", out var sbv);
            if (ffSb || _values.TryGetValue("sim/cockpit2/controls/speedbrake_ratio", out sbv))
            {
                bool armed = ffSb ? sbv < -0.5 : sbv < -0.25;
                var sb2 = (armed ? 0f : (float)Math.Round(Math.Clamp(sbv, 0, 1), 3), armed);
                if (_lastSpdBrk != sb2) { _lastSpdBrk = sb2; Post(() => SpeedBrakeChanged?.Invoke(sb2.Item1, sb2.Item2)); }
            }
            const string Thr = "sim/cockpit2/engine/actuators/throttle_ratio";
            // (Pere 2026-12-11) palanques del FF: EngineLever 0 … 65 = TLA + 20 (20 ralentí; l'animació de la VC és EngineLever / 65).
            // throttle_ratio d'X-Plane no val per al FF (0,58 amb les palanques a ralentí).
            if (_values.TryGetValue(FCK + "Pedestal/EngineLever1", out var el1) && _values.TryGetValue(FCK + "Pedestal/EngineLever2", out var el2))
            {
                var thr = ((float)Math.Round(FfElToApp(el1), 3), (float)Math.Round(FfElToApp(el2), 3));
                if (_lastThr != thr) { _lastThr = thr; Post(() => ThrottleChanged?.Invoke(thr.Item1, thr.Item2)); }
            }
            else if (_values.TryGetValue(Thr + "[0]", out var t0) && _values.TryGetValue(Thr + "[1]", out var t1))
            {
                var thr = ((float)Math.Round(MapLin(Math.Clamp(t0, 0, 1), FfThrSim, FfThrApp), 3), (float)Math.Round(MapLin(Math.Clamp(t1, 0, 1), FfThrSim, FfThrApp), 3));
                if (_lastThr != thr) { _lastThr = thr; Post(() => ThrottleChanged?.Invoke(thr.Item1, thr.Item2)); }
            }
            // (la pantalla del RUD TRIM surt dels TrimmDigit: el rudder_trim d'X-Plane es queda a 0 amb el FF)
        }
        static readonly string[] FfAcpKnobs = { "VHF1", "VHF2", "VHF3", "HF1", "HF2", "INT", "CAB", "PA", "VOR1", "VOR2", "MKR", "ILS", "X5", "ADF1", "ADF2" };

        /// <summary>Pantalla de la MCDU del FF: 14 files de 24 caràcters i els atributs (lletra = color; majúscula gran, minúscula petita).</summary>
        void PublishFfMcdu(bool[] dirty)
        {
            for (int u = 0; u < 2; u++)
            {
                if (!dirty[u]) continue;
                var s = new panelAIR1000.McduScreen();
                lock (_values)
                {
                    for (int r = 0; r < panelAIR1000.McduScreen.Rows; r++)
                    {
                        _ffText.TryGetValue($"{FfMcduP}{u + 1}/DisplayLines{r + 1}", out var line);
                        _ffText.TryGetValue($"{FfMcduP}{u + 1}/DisplayAttrs{r + 1}", out var attr);
                        if (line == null) continue;
                        for (int c = 0; c < panelAIR1000.McduScreen.Cols && c < line.Length; c++)
                        {
                            char ch = line[c];
                            if (ch == ' ') continue;
                            char at = attr != null && c < attr.Length ? attr[c] : 'W';
                            // símbols del FF (lletres minúscules al text): a Δ (OVFY), b ←, c →, f ↑, g ↓
                            // (Pere 2026-12-10) d casella per omplir, e °
                            ch = ch switch { 'a' => 'Δ', 'b' => '←', 'c' => '→', 'd' => '#', 'e' => '°', 'f' => '↑', 'g' => '↓', _ => ch };
                            s.Ch[r, c] = ch;
                            s.Small[r, c] = char.IsLower(at);
                            s.Col[r, c] = char.ToUpperInvariant(at) switch { 'G' => 'g', 'B' => 'b', 'C' => 'b', 'A' => 'a', 'Y' => 'y', 'M' => 'm', 'R' => 'a', _ => 'w' };
                        }
                    }
                }
                if (s.Equals(_lastMcdu[u])) continue;
                _lastMcdu[u] = s;
                int unit = u + 1;
                Post(() => McduChanged?.Invoke(unit, s));
            }
        }

        // ── ordres ──
        /// <summary>Ordre de l'app cap al FF (des de SendCommand).</summary>
        void SendFf(string id, string cmd)
        {
            try
            {
                if (TrySendTl(FfById, id, cmd, false)) return;
                if (SendRudTrimHold(id, cmd)) return;
                if (FfActs.TryGetValue((id, cmd), out var act))
                {
                    TlRun(act);
                    if (id == "MIP_ISIS_BARO" && cmd == "PUSH") _ = Task.Delay(200).ContinueWith(_ => TlRun(FPn + "InstBaroMode=0"));   // (es deixa anar)
                    return;
                }
                if (id == "PED_TRIM") { FfTrimCmd(cmd); return; }
                // GRAVITY GEAR (vegeu FfGrav): estendre o tornar, i el FF fa les voltes
                if (id == "PED_GRAVITY_GEAR")
                {
                    double ga; lock (_values) ga = _values.TryGetValue(FfGravAnim, out var g0) ? g0 : 0;
                    double now = MapLin(Math.Clamp(ga, 0, 1), FfGravK, FfGravDeg) / 360.0;
                    int? v = cmd switch
                    {
                        "DOWN" or "HANDLE:1" => 1,
                        "UP" or "HANDLE:0" => 0,
                        _ when cmd.StartsWith("TURNS:") && double.TryParse(cmd.AsSpan(6), NumberStyles.Float, CultureInfo.InvariantCulture, out var tn)
                            => tn >= 2.999 || tn > now + 0.01 ? 1 : 0,
                        _ => null,
                    };
                    if (v is int gv) TlRun($"{FfGrav}={gv}");
                    return;
                }
                // TILT: la posició de l'FF més propera; si és la que ja hi ha però l'app s'ha mogut, un pas d'1,5° cap allà
                if (id == "PED_WX_TILT" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int tp))
                {
                    tp = Math.Clamp(tp, 0, 30);
                    double cur; lock (_values) cur = _values.TryGetValue(FfTilt, out var cv) ? Math.Round(cv) : 10;
                    double v = Math.Clamp(Math.Round((tp - 15) / 1.5, MidpointRounding.AwayFromZero) + 10, 0, 20);
                    int ci = FfTiltIx(cur);
                    if (v == cur && tp != ci) v = Math.Clamp(cur + Math.Sign(tp - ci), 0, 20);
                    TlRun($"{FfTilt}={v.ToString(CultureInfo.InvariantCulture)}");
                    return;
                }
                // selectors
                if ((cmd.StartsWith("POS:") || cmd.StartsWith("HOLD:")) && int.TryParse(cmd.AsSpan(cmd.IndexOf(':') + 1), out int pos))
                {
                    // INT / RAD: RAD és momentani (torna al mig als 350 ms)
                    if (id.EndsWith("INT_RAD") && pos == 2)
                    {
                        string mdr = FfPos.First(p => p.id == id).dr;
                        TlRun(mdr + "=-1");
                        _ = Task.Delay(350).ContinueWith(_ => TlRun(mdr + "=0"));
                        return;
                    }
                    foreach (var (pid, dr, map) in FfPos)
                        if (pid == id && pos >= 0 && pos < map.Length) { TlRun($"{dr}={map[pos].ToString("0.####", CultureInfo.InvariantCulture)}"); return; }
                }
                // MCDU: botons que es mantenen (DOWN / UP) sense acció pròpia → un toc en prémer
                if (cmd == "DOWN" && FfActs.TryGetValue((id, "PUSH"), out var pa)) { TlRun(pa); return; }
                // rotatius de l'ACP: ON / OFF (clic si cal) i VOL:n
                if (SendFfAcp(id, cmd)) return;
                if (id == "PED_FLAPS" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out var fp))
                {
                    fp = Math.Clamp(fp, 0, 4);
                    TlRun($"sim/cockpit2/controls/flap_handle_request_ratio={(fp / 4.0).ToString("0.###", CultureInfo.InvariantCulture)}");
                    return;
                }
                if (id == "PED_SPEEDBRAKE")
                {
                    double val = cmd == "ARM" ? -0.5 : cmd == "DISARM" ? 0 : cmd.StartsWith("POS:") && double.TryParse(cmd.AsSpan(4), NumberStyles.Float, CultureInfo.InvariantCulture, out var sp) ? Math.Clamp(sp, 0, 1) : double.NaN;
                    if (!double.IsNaN(val)) TlRun($"sim/cockpit2/controls/speedbrake_ratio={val.ToString("0.###", CultureInfo.InvariantCulture)}");
                    return;
                }
                if (id == "MIP_THROTTLE")
                {
                    int colon = cmd.IndexOf(':');
                    if (colon < 0 || !double.TryParse(cmd.AsSpan(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double p)) return;
                    string which = cmd[..colon];
                    double vt = FfAppToVirt(Math.Clamp(p, -1, 1));
                    for (int e = 0; e < 2; e++)
                    {
                        if ((e == 0 && which == "RIGHT") || (e == 1 && which == "LEFT")) continue;
                        // el FF només reacciona si el valor canvia: si ja hi és (p. ex. la palanca s'ha mogut per una altra via),
                        // s'hi suma una engruna alternada (1e-4 = 0,005° de palanca) perquè hi torni
                        double cur; lock (_values) cur = _values.TryGetValue($"{FfVirtThr}[{e}]", out var cv) ? cv : double.NaN;
                        double x = vt;
                        if (!double.IsNaN(cur) && Math.Abs(cur - x) < 5e-5) { _ffThrJig[e] = !_ffThrJig[e]; x += _ffThrJig[e] ? 1e-4 : -1e-4; }
                        TlRun($"{FfVirtThr}[{e}]={x.ToString("0.#####", CultureInfo.InvariantCulture)}");
                    }
                    return;
                }
            }
            catch (Exception ex) { TolErr("FF " + id, ex); }
        }

        /// <summary>
        /// Rodes del trim de l'app (BEGIN, DELTA:x = graus girats des de BEGIN, 1 volta = 2°) → objectiu del trim del FF, que
        /// FfTrimLoopAsync hi porta movent la roda de la VC (a320/trimComm). El FF va com a molt a ~1,7°/s: si el dit va més de
        /// pressa, el FF arriba més tard, però s'atura a l'objectiu (no s'hi passa).
        /// </summary>
        void FfTrimCmd(string cmd)
        {
            long now = Environment.TickCount64;
            double cur; lock (_values) cur = _values.TryGetValue(FfPitchScale, out var ps) ? FfThs(ps) : double.NaN;
            lock (_ffTrimLock)
            {
                if (cmd == "BEGIN")
                {
                    // (si el FF encara va cap a l'objectiu d'abans, es continua des d'aquest i no des d'on és ara)
                    _ffTrimBase = _ffTrimTarget is double tt && (_ffTrimRun != 0 || now - _ffTrimTicks < 1000) ? tt : cur;
                    return;
                }
                if (!cmd.StartsWith("DELTA:") || !double.TryParse(cmd.AsSpan(6), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return;
                if (double.IsNaN(_ffTrimBase)) _ffTrimBase = cur;
                if (double.IsNaN(_ffTrimBase)) return;
                _ffTrimTarget = Math.Clamp(_ffTrimBase + d, -4.0, 13.5);
                _ffTrimTicks = now;
            }
            if (Interlocked.Exchange(ref _ffTrimRun, 1) == 0) _ = Task.Run(FfTrimLoopAsync);
        }
        readonly object _ffTrimLock = new();

        async Task FfTrimLoopAsync()
        {
            try
            {
                double comm; lock (_values) comm = _values.TryGetValue(FfTrimComm, out var c0) ? Math.Round(c0) : 0;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                long last = -1000; int lastDir = 0; double lastTg = double.NaN, stallV = double.NaN; long stallT = 0;
                while (_ws != null && IsFf)
                {
                    await Task.Delay(4);
                    double tg; long ticks;
                    lock (_ffTrimLock) { if (_ffTrimTarget is not double t) break; tg = t; ticks = _ffTrimTicks; }
                    double cur; lock (_values) { if (!_values.TryGetValue(FfPitchScale, out var ps)) break; cur = FfThs(ps); }
                    long now = Environment.TickCount64;
                    // (sense pressió hidràulica o al topall el FF no s'hi mou: si fa 2 s que no es mou, es deixa córrer)
                    if (Math.Abs(cur - stallV) > 0.002 || lastDir == 0) { stallV = cur; stallT = now; }
                    else if (now - stallT > 2000 && now - ticks > 2000) break;
                    if (now - ticks > 30000) break;
                    double err = tg - cur, ae = Math.Abs(err);
                    int dir = err > 0 ? 1 : -1;   // 1 = UP
                    // La lectura del FF arriba cada ~140 ms i amb ~60 ms de retard: el que es llegeix és d'uns 0,2 s enrere.
                    // Arribat; i si s'ha passat (per aquest retard) no es torna enrere, tret que el dit hagi girat cap allà
                    // (objectiu mogut en aquest sentit des de l'últim pas) o que s'hagi passat molt (que no vagi endavant i enrere).
                    bool back = lastDir != 0 && dir != lastDir && !((tg - lastTg) * dir > 0.005) && ae < 0.15;
                    if (ae < 0.015 || back)
                    {
                        if (now - ticks > 1500) break;   // (el dit ja no envia res)
                        continue;
                    }
                    // Lluny: un canvi per toc (~1,7°/s); a prop, més espaiats (passos més petits i més lents): amb el retard
                    // de la lectura, el que es recorre de més és ~0,3° a tota marxa, ~0,1° a 0,55°/s i ~0,02° al final.
                    // (Task.Delay va a tocs de ~15,6 ms: 10 → cada toc, 28 → cada 2 ~0,55°/s, 44 → cada 3 ~0,18°/s, 60 → cada 4 ~0,11°/s)
                    int gap = ae > 0.45 ? 10 : ae > 0.15 ? 28 : ae > 0.05 ? 44 : 60;
                    if (sw.ElapsedMilliseconds - last < gap) continue;
                    last = sw.ElapsedMilliseconds; lastDir = dir; lastTg = tg;
                    comm -= dir;   // (trimComm cap amunt = DN)
                    if (!_drIds.TryGetValue(FfTrimComm, out var tid)) break;
                    await SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = tid, value = comm } } } });
                }
            }
            catch (Exception ex) { TolErr("FF_TRIM", ex); }
            finally
            {
                _ffTrimRun = 0;
                // (un DELTA arribat just mentre s'acabava)
                long tk; lock (_ffTrimLock) tk = _ffTrimTicks;
                if (Environment.TickCount64 - tk < 300 && Interlocked.Exchange(ref _ffTrimRun, 1) == 0) _ = Task.Run(FfTrimLoopAsync);
            }
        }

        bool SendFfAcp(string id, string cmd)
        {
            int u; string app;
            if (id.StartsWith("ACP_VOL_")) { u = 3; app = id[8..]; }
            else if (id.StartsWith("PED_ACP") && id.Length >= 13 && id[8..].StartsWith("_VOL_")) { u = id[7] - '0'; app = id[13..]; }
            else return false;
            int i = Array.IndexOf(FfAcpKnobs, app);
            if (i < 0) return true;
            if (cmd == "ON" || cmd == "OFF")
            {
                bool pulled; lock (_values) pulled = _values.TryGetValue($"a320/ACP{u}/Recv{i + 1}", out var rv) && rv < 0.5;
                if (pulled != (cmd == "ON")) TlRun($"c:a320/ACP{u}/Recv{i + 1}_switch_click");
            }
            else if (cmd.StartsWith("VOL:") && int.TryParse(cmd.AsSpan(4), out int n))
            {
                n = Math.Clamp(n, 0, panelAIR1000.OhAcpVol.Steps);
                TlRun($"a320/ACP{u}/RecvVolume{i + 1}={Math.Round(n * 27.0 / panelAIR1000.OhAcpVol.Steps)}");
            }
            return true;
        }
    }
}
