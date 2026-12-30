using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-06) Overhead nou del ToLiss A320 (X-Plane 12), en els dos sentits.
    /// Noms i índexs comprovats amb el ToLiss en marxa (API web, 2026-12-06): es canviava cada interruptor i es mirava quin
    /// llum canviava. Els llums del ToLiss (AirbusFBW/OHPLightsATAxx[i]) ja inclouen el corrent i la prova de llums (ANN LT
    /// TEST): l'app només els copia (regla d'or). Els interruptors són datarefs que es poden escriure (…OHPArray[i], Pack1Switch…)
    /// i les tapes, ckpt/…/cover (0 tancada, 1 oberta).
    /// Expressions: "a|b" (o) de "c&amp;d" (i) de "[!]DATAREF[[i]][&lt;|&gt;|=n]"; sense comparació, encès si &gt; 0,5.
    /// Accions (Down / Up), separades per ";": "DR[i]=v" (escriu), "DR[i]=!" (commuta segons la lectura), "c:CMD" (un toc),
    /// "c+:CMD" (es manté) i "c-:CMD" (es deixa anar).
    /// </summary>
    internal sealed partial class XPlaneLink
    {
        enum TlK { Lat, Mom, Pos, Light }

        /// <summary>
        /// Un element: Id de l'app, tipus, estat (Lat: polsador enfonsat), llegendes de dalt / de baix, tapa (dataref), accions en
        /// prémer / en deixar anar (Mom; Lat: només Down), selector (dataref i valor per a cada posició de l'app).
        /// </summary>
        sealed record TlOv(string Id, TlK K, string? In, string? U, string? L, string? Cover, string? Down, string? Up,
                           string? Dr = null, double[]? Map = null, int HoldMs = 0, string?[]? Acts = null);

        const string LtE = "AirbusFBW/OHPLightsATA";
        static string Lt(int ata, int i) => $"{LtE}{ata}_Raw[{i}]";
        /// <summary>Polsador que queda enfonsat: estat = dataref, s'hi escriu el contrari.</summary>
        static TlOv TlPb(string id, string dr, string? u, string? l, string? cover = null, bool invert = false) =>
            new(id, TlK.Lat, (invert ? "!" : "") + dr, u, l, cover, dr + "=!", null);
        /// <summary>Momentani: accions en prémer / deixar anar (un toc de l'app = prémer, HoldMs, deixar anar).</summary>
        static TlOv TlMom(string id, string? down, string? up = null, string? u = null, string? l = null, string? cover = null, int holdMs = 150) =>
            new(id, TlK.Mom, null, u, l, cover, down, up, HoldMs: holdMs);
        /// <summary>Command que es manté mentre el dit hi és.</summary>
        static TlOv TlHeld(string id, string cmd, string? u = null, string? l = null, string? cover = null, int holdMs = 400) =>
            TlMom(id, "c+:" + cmd, "c-:" + cmd, u, l, cover, holdMs);
        static TlOv TlPos(string id, string dr, double[] map) => new(id, TlK.Pos, null, null, null, null, null, null, dr, map);
        /// <summary>Selector de només lectura: una acció per a cada posició (Acts) i una en deixar-lo anar (Up, amb molla).</summary>
        static TlOv TlPosAct(string id, string dr, double[] map, string?[] acts, string? release = null) =>
            new(id, TlK.Pos, null, null, null, null, null, release, dr, map, Acts: acts);
        /// <summary>Polsador de FIRE (estirat = 1) amb tapa; llum FIRE de la llista ATA26.</summary>
        static TlOv TlFire(string id, string dr, int lt, string cover) => new(id, TlK.Lat, dr, Lt(26, lt), null, cover, dr + "=!", null);
        static TlOv TlLight(string id, string? u, string? l = null) => new(id, TlK.Light, null, u, l, null, null, null);
        static double[] Lin(int n, double a, double b) => Enumerable.Range(0, n).Select(i => a + (b - a) * i / (n - 1)).ToArray();
        static double[] TlS3 => new double[] { 0, 1, 2 };
        /// <summary>Temperatures de cabina 16 … 28 en 9 posicions; el ToLiss només accepta enters (CockpitTemp… són int).</summary>
        static double[] TlTemp => new double[] { 16, 18, 19, 21, 22, 24, 25, 27, 28 };
        static double[] TlU1 => new double[] { 1, 0 };
        static double[] TlU2 => new double[] { 2, 1, 0 };
        const string Elec = "AirbusFBW/ElecOHPArray", Hyd = "AirbusFBW/HydOHPArray", Fuel = "AirbusFBW/FuelOHPArray", LtSw = "AirbusFBW/OHPLightSwitches";

        static readonly TlOv[] TolOvhd =
        {
            // ── ELEC (ElecOHPArray: 0 GEN 1, 1 GEN 2, 2 APU GEN, 3 EXT PWR, 4 BUS TIE, 5 BAT 1, 6 BAT 2, 7 AC ESS FEED ALTN,
            //    8 COMMERCIAL, 9 GALLEY, 10 / 11 IDG 1 / 2, 13 GEN 1 LINE; llums ATA24) ──
            TlPb("ELEC_BAT1", Elec + "[5]", Lt(24, 10), Lt(24, 9)), TlPb("ELEC_BAT2", Elec + "[6]", Lt(24, 12), Lt(24, 11)),
            TlPb("ELEC_COMMERCIAL", Elec + "[8]", null, Lt(24, 15)),
            TlPb("ELEC_GALLEY", Elec + "[9]", Lt(24, 17), Lt(24, 16)),
            TlPb("ELEC_GEN1", Elec + "[0]", Lt(24, 1), Lt(24, 0)), TlPb("ELEC_GEN2", Elec + "[1]", Lt(24, 3), Lt(24, 2)),
            TlPb("ELEC_APU_GEN", Elec + "[2]", Lt(24, 5), Lt(24, 4)),
            TlPb("ELEC_AC_ESS_FEED", Elec + "[7]", Lt(24, 14), Lt(24, 13), invert: true),   // (enfonsat = NORM; ALTN = 1)
            TlPb("ELEC_BUS_TIE", Elec + "[4]", null, Lt(24, 8)),
            new("ELEC_EXT_PWR", TlK.Lat, Elec + "[3]", Lt(24, 7), Lt(24, 6), null, "c:toliss_airbus/eleccommands/ExtPowToggle", null),
            TlHeld("ELEC_IDG1", "toliss_airbus/eleccommands/IDG1PressAndHold", Lt(24, 18), null, "ckpt/idg1/cover", 1000),
            TlHeld("ELEC_IDG2", "toliss_airbus/eleccommands/IDG2PressAndHold", Lt(24, 19), null, "ckpt/idg2/cover", 1000),
            // ── EMER ELEC PWR ──
            TlPb("EMER_GEN1_LINE", Elec + "[13]", Lt(24, 20), Lt(24, 21)),
            TlLight("EMER_RAT_EMER_GEN", Lt(24, 22)),
            TlHeld("EMER_GEN_TEST", "toliss_airbus/eleccommands/PressEmerGenTestButton", cover: "ckpt/emerGenTest/cover"),
            TlHeld("EMER_MAN_ON", "toliss_airbus/eleccommands/PressEmerGenButton", cover: "ckpt/emerElecMan/cover"),
            // ── ADIRS (IR 0 … 2, ADR 0 … 2; mode 0 OFF, 1 NAV, 2 ATT; llums ATA34) ──
            TlPb("ADIRS_IR1", "AirbusFBW/IRSwitchArray[0]", Lt(34, 7), Lt(34, 6)), TlPb("ADIRS_IR2", "AirbusFBW/IRSwitchArray[1]", Lt(34, 9), Lt(34, 8)),
            TlPb("ADIRS_IR3", "AirbusFBW/IRSwitchArray[2]", Lt(34, 11), Lt(34, 10)),
            TlLight("ADIRS_ON_BAT", Lt(34, 12)),
            TlPb("ADIRS_ADR1", "AirbusFBW/ADRSwitchArray[0]", Lt(34, 1), Lt(34, 0)), TlPb("ADIRS_ADR2", "AirbusFBW/ADRSwitchArray[1]", Lt(34, 3), Lt(34, 2)),
            TlPb("ADIRS_ADR3", "AirbusFBW/ADRSwitchArray[2]", Lt(34, 5), Lt(34, 4)),
            TlPos("ADIRS_IR1_MODE", "AirbusFBW/ADIRUSwitchArray[0]", TlS3), TlPos("ADIRS_IR2_MODE", "AirbusFBW/ADIRUSwitchArray[1]", TlS3),
            TlPos("ADIRS_IR3_MODE", "AirbusFBW/ADIRUSwitchArray[2]", TlS3),
            // ── FLT CTL (FCCSwitchArray; llums ATA27) ──
            TlPb("FLTCTL_ELAC1", "AirbusFBW/FCCSwitchArray[0]", Lt(27, 1), Lt(27, 0)), TlPb("FLTCTL_ELAC2", "AirbusFBW/FCCSwitchArray[1]", Lt(27, 3), Lt(27, 2)),
            TlPb("FLTCTL_SEC1", "AirbusFBW/FCCSwitchArray[2]", Lt(27, 5), Lt(27, 4)), TlPb("FLTCTL_SEC2", "AirbusFBW/FCCSwitchArray[3]", Lt(27, 7), Lt(27, 6)),
            TlPb("FLTCTL_SEC3", "AirbusFBW/FCCSwitchArray[4]", Lt(27, 9), Lt(27, 8)),
            TlPb("FLTCTL_FAC1", "AirbusFBW/FCCSwitchArray[5]", Lt(27, 11), Lt(27, 10)), TlPb("FLTCTL_FAC2", "AirbusFBW/FCCSwitchArray[6]", Lt(27, 13), Lt(27, 12)),
            // ── EVAC ──
            TlPb("EVAC_COMMAND", "AirbusFBW/EmerEvacButton", Lt(31, 11), Lt(31, 10), "ckpt/evacCommand/cover"),
            TlMom("EVAC_HORN_SHUTOFF", "c:AirbusFBW/EvacHornShutoff"),
            TlPos("EVAC_CAPT_PURS", "ckpt/oh/capt/anim", TlU1),   // (la maneta del ToLiss; EmerEvacCaptPursSelSwitch no hi està lligat)
            // ── GPWS (GPWSSwitchArray: 0 SYS, 1 G/S, 2 FLAP MODE, 3 LDG FLAP 3, 4 TERR) ──
            TlPb("GPWS_TERR", "AirbusFBW/GPWSSwitchArray[4]", Lt(34, 27), Lt(34, 26)),
            TlPb("GPWS_SYS", "AirbusFBW/GPWSSwitchArray[0]", Lt(34, 14), Lt(34, 13)),
            TlPb("GPWS_GS_MODE", "AirbusFBW/GPWSSwitchArray[1]", null, Lt(34, 15)),
            TlPb("GPWS_FLAP_MODE", "AirbusFBW/GPWSSwitchArray[2]", null, Lt(34, 16)),
            TlPb("GPWS_LDG_FLAP3", "AirbusFBW/GPWSSwitchArray[3]", null, Lt(34, 17)),
            // ── RCDR ──
            TlPb("RCDR_GND_CTL", "AirbusFBW/CvrGndCtrl", null, null),   // (el ToLiss no accepta l'escriptura i no té ordre; llum desconegut)
            TlHeld("RCDR_CVR_ERASE", "AirbusFBW/CVRErase", holdMs: 2500),
            TlHeld("RCDR_CVR_TEST", "AirbusFBW/CVRTest", holdMs: 1000),
            // ── OXYGEN ──
            TlLight("OXY_PASSENGER", Lt(35, 0)),   // (SYS ON; el ToLiss no té els punts de baix)
            TlPb("OXY_CREW_SUPPLY", "AirbusFBW/CrewOxySwitch", null, Lt(35, 1)),
            TlHeld("OXY_MASK_MAN_ON", "AirbusFBW/PaxOxyReleaseButtonPress", cover: "ckpt/maskMan/cover"),
            // ── CALLS ──
            TlHeld("CALLS_MECH", "AirbusFBW/purser/mech"), TlHeld("CALLS_FWD", "AirbusFBW/purser/fwd"), TlHeld("CALLS_AFT", "AirbusFBW/purser/aft"),
            TlPb("CALLS_EMER", "AirbusFBW/EmerCallOHPButton", null, Lt(31, 13)),
            // ── FIRE (FireTest… es mantenen; tapes ckpt/fireLeft|Center|Right/cover; polsador estirat: ENGFireSwitchArray / FireExOHPArray) ──
            //    llums ATA26: FIRE 0 / 5 / 20; agents ENG1 / ENG2 / APU: SQUIB 2, 4 / 7, 9 / 22, DISCH 1, 3 / 6, 8 / 21
            TlHeld("ENG1_FIRE_TEST", "AirbusFBW/FireTestENG1"), TlHeld("ENG2_FIRE_TEST", "AirbusFBW/FireTestENG2"), TlHeld("APU_FIRE_TEST", "AirbusFBW/FireTestAPU"),
            TlFire("ENG1_FIRE", "AirbusFBW/ENGFireSwitchArray[0]", 0, "ckpt/fireLeft/cover"),
            TlFire("ENG2_FIRE", "AirbusFBW/ENGFireSwitchArray[1]", 5, "ckpt/fireRight/cover"),
            TlFire("APU_FIRE", "AirbusFBW/FireExOHPArray[0]", 20, "ckpt/fireCenter/cover"),
            TlHeld("ENG1_AGENT1", "AirbusFBW/EngFireProt/Eng1Agent1Push", Lt(26, 2), Lt(26, 1)),
            TlHeld("ENG1_AGENT2", "AirbusFBW/EngFireProt/Eng1Agent2Push", Lt(26, 4), Lt(26, 3)),
            TlHeld("ENG2_AGENT1", "AirbusFBW/EngFireProt/Eng2Agent1Push", Lt(26, 7), Lt(26, 6)),
            TlHeld("ENG2_AGENT2", "AirbusFBW/EngFireProt/Eng2Agent2Push", Lt(26, 9), Lt(26, 8)),
            TlHeld("APU_AGENT", "AirbusFBW/EngFireProt/APUAgentPush", Lt(26, 22), Lt(26, 21)),
            // ── HYD (HydOHPArray: 0 ENG 1, 1 ENG 2, 2 BLUE ELEC, 3 Y ELEC (1 = ON), 4 PTU; llums ATA29) ──
            TlPb("HYD_ENG1_PUMP", Hyd + "[0]", Lt(29, 1), Lt(29, 0)), TlPb("HYD_ENG2_PUMP", Hyd + "[1]", Lt(29, 3), Lt(29, 2)),
            TlPb("HYD_BLUE_ELEC_PUMP", Hyd + "[2]", Lt(29, 5), Lt(29, 4), "ckpt/elecPump/cover"),
            TlPb("HYD_YELLOW_ELEC_PUMP", Hyd + "[3]", Lt(29, 7), Lt(29, 6)),
            TlPb("HYD_PTU", Hyd + "[4]", Lt(29, 9), Lt(29, 8)),
            TlHeld("HYD_RAT_MAN_ON", "toliss_airbus/hydcommands/PressRATReleaseButton", cover: "ckpt/ratMan/cover", holdMs: 1000),   // (el ToLiss el vol mantingut; un toc no fa res)
            // ── FUEL (FuelOHPArray: 0 L1, 1 L2, 2 CTR L, 3 CTR R, 4 R1, 5 R2, 6 MODE SEL (1 AUTO), 7 X FEED; llums ATA28) ──
            TlPb("FUEL_L_TK_PUMP1", Fuel + "[0]", Lt(28, 1), Lt(28, 0)), TlPb("FUEL_L_TK_PUMP2", Fuel + "[1]", Lt(28, 3), Lt(28, 2)),
            TlPb("FUEL_CTR_TK_L_XFR", Fuel + "[2]", Lt(28, 5), Lt(28, 4)), TlPb("FUEL_CTR_TK_R_XFR", Fuel + "[3]", Lt(28, 7), Lt(28, 6)),
            TlPb("FUEL_R_TK_PUMP1", Fuel + "[4]", Lt(28, 9), Lt(28, 8)), TlPb("FUEL_R_TK_PUMP2", Fuel + "[5]", Lt(28, 11), Lt(28, 10)),
            TlPb("FUEL_MODE_SEL", Fuel + "[6]", Lt(28, 13), Lt(28, 12)),
            TlPb("FUEL_XFEED", Fuel + "[7]", Lt(28, 15), Lt(28, 14)),
            // ── AIR COND (PACK FLOW 0 LO, 1 NORM, 2 HI; X BLEED 0 SHUT, 1 AUTO, 2 OPEN; temperatures 16 … 28; llums ATA21) ──
            TlPos("AIRCOND_PACK_FLOW", "AirbusFBW/PackFlowSel", TlS3),
            TlPos("AIRCOND_CKPT_TEMP", "AirbusFBW/CockpitTemp", TlTemp),
            TlPos("AIRCOND_FWD_CABIN_TEMP", "AirbusFBW/FwdCabinTemp", TlTemp),
            TlPos("AIRCOND_AFT_CABIN_TEMP", "AirbusFBW/AftCabinTemp", TlTemp),
            TlPb("AIRCOND_HOT_AIR", "AirbusFBW/HotAirSwitch", Lt(21, 11), Lt(21, 10)),
            TlPb("AIRCOND_PACK1", "AirbusFBW/Pack1Switch", Lt(21, 7), Lt(21, 6)), TlPb("AIRCOND_PACK2", "AirbusFBW/Pack2Switch", Lt(21, 9), Lt(21, 8)),
            TlPb("AIRCOND_ENG1_BLEED", "AirbusFBW/ENG1BleedSwitch", Lt(21, 1), Lt(21, 0)), TlPb("AIRCOND_ENG2_BLEED", "AirbusFBW/ENG2BleedSwitch", Lt(21, 3), Lt(21, 2)),
            TlPb("AIRCOND_APU_BLEED", "AirbusFBW/APUBleedSwitch", Lt(21, 5), Lt(21, 4)),
            TlPb("AIRCOND_RAM_AIR", "AirbusFBW/RamAirSwitch", null, Lt(21, 12), "ckpt/ramair/cover"),
            TlPos("AIRCOND_X_BLEED", "AirbusFBW/XBleedSwitch", TlS3),
            // ── ANTI ICE, PROBE / WINDOW HEAT (llums ATA30) ──
            TlPb("ANTI_ICE_WING", "AirbusFBW/WAISwitch", Lt(30, 1), Lt(30, 0)),
            TlPb("ANTI_ICE_ENG1", "AirbusFBW/ENG1AISwitch", Lt(30, 3), Lt(30, 2)), TlPb("ANTI_ICE_ENG2", "AirbusFBW/ENG2AISwitch", Lt(30, 5), Lt(30, 4)),
            TlPb("PROBE_WINDOW_HEAT", "AirbusFBW/ProbeHeatSwitch", null, Lt(30, 10)),
            // ── CABIN PRESS (MAN V/S 0 UP, 1, 2 DN, amb molla; LDG ELEV −3 AUTO … 14) ──
            // (ManVSSwitch és de només lectura: 1 UP, 0, −1 DN; es mou amb CabVSUp / CabVSDown mantinguts)
            TlPosAct("PRESS_MAN_VS_CTL", "AirbusFBW/ManVSSwitch", new double[] { 1, 0, -1 },
                // (la palanca del VC, ckpt/oh/manVsCtl/anim, no la mouen les ordres: s'hi escriu a part)
                new[] { "c+:AirbusFBW/CabVSUp;ckpt/oh/manVsCtl/anim=1", null, "c+:AirbusFBW/CabVSDown;ckpt/oh/manVsCtl/anim=-1" },
                "c-:AirbusFBW/CabVSUp;c-:AirbusFBW/CabVSDown;ckpt/oh/manVsCtl/anim=0"),
            TlPb("PRESS_MODE_SEL", "AirbusFBW/CabPressMode", Lt(21, 15), Lt(21, 14), invert: true),   // (1 = MAN: polsador fora)
            TlPos("PRESS_LDG_ELEV", "AirbusFBW/LandElev", new double[] { -3, -2, 0, 2, 4, 6, 8, 10, 12, 14 }),
            TlPb("PRESS_DITCHING", "AirbusFBW/DitchSwitch", null, Lt(21, 13), "ckpt/ditching/cover"),
            // ── EXT LT (OHPLightSwitches; posició 0 de l'app = la de dalt) ──
            TlPos("EXT_LT_STROBE", LtSw + "[7]", TlU2),          // 0 ON, 1 AUTO, 2 OFF  (ToLiss: 0 OFF, 1 AUTO, 2 ON)
            TlPos("EXT_LT_BEACON", LtSw + "[0]", TlU1),
            TlPos("EXT_LT_WING", LtSw + "[1]", TlU1),
            TlPos("EXT_LT_NAV_LOGO", LtSw + "[2]", TlU2),        // 2, 1, OFF
            TlPos("EXT_LT_RWY_TURN_OFF", LtSw + "[6]", TlU1),
            TlPos("EXT_LT_LAND_L", LtSw + "[4]", TlU2),          // ON, OFF, RETRACT  (ToLiss: 0 RETRACT, 1 OFF, 2 ON)
            TlPos("EXT_LT_LAND_R", LtSw + "[5]", TlU2),
            TlPos("EXT_LT_NOSE", LtSw + "[3]", TlU2),            // T.O., TAXI, OFF
            // ── APU (llums ATA49: 0 ON, 1 FAULT, 2 START ON, 3 AVAIL) ──
            new("APU_MASTER_SW", TlK.Lat, "AirbusFBW/APUMaster", Lt(49, 1), Lt(49, 0), null, "c:toliss_airbus/apucommands/MasterToggle", null),
            new("APU_START", TlK.Lat, "AirbusFBW/APUStarter", Lt(49, 3), Lt(49, 2), null, "c:toliss_airbus/apucommands/StarterOn", null),
            // ── INT LT i SIGNS ──
            TlPos("INT_LT_OVHD_INTEG", "AirbusFBW/OHPBrightnessLevel", Lin(9, 0, 1)),
            TlPos("INT_LT_ICE_IND_STBY_COMPASS", LtSw + "[9]", TlU1),
            TlPos("INT_LT_DOME", LtSw + "[8]", TlU2),             // BRT, DIM, OFF
            TlPos("INT_LT_ANN_LT", "AirbusFBW/AnnunMode", TlU2),  // TEST, BRT, DIM (ToLiss: 2 TEST, 1 BRT, 0 DIM)
            TlPos("SIGNS_SEAT_BELTS", LtSw + "[11]", TlU1),
            TlPos("SIGNS_NO_PED", LtSw + "[12]", TlU2),
            TlPos("SIGNS_EMER_EXIT_LT", LtSw + "[10]", TlU2),
            TlLight("SIGNS_EMER_EXIT_LT_PB", null, Lt(31, 12)),
            // ── CARGO (ToLiss: ISOL VALVE FWD / AFT, HOT AIR, temperatures 5 … 26), CARGO SMOKE, VENT ──
            TlPb("CARGO_FWD_ISOL_VALVE", "AirbusFBW/FwdIsolValve", Lt(21, 22), Lt(21, 21)),
            TlPb("CARGO_AFT_ISOL_VALVE_2", "AirbusFBW/AftIsolValve", Lt(21, 24), Lt(21, 23)),
            TlPb("CARGO_HOT_AIR", "AirbusFBW/CargoHotAir", Lt(21, 26), Lt(21, 25)),
            TlPos("CARGO_TEMP_1", "AirbusFBW/FwdCargoTemp", Lin(9, 5, 26)),
            TlPos("CARGO_TEMP_2", "AirbusFBW/AftCargoTemp", Lin(9, 5, 26)),
            TlHeld("CARGO_SMOKE_TEST", "AirbusFBW/FireTestCargo"),   // (el TEST del ToLiss triga uns 3 s a encendre SMOKE / DISCH)
            TlLight("CARGO_SMOKE_FWD", Lt(26, 24), Lt(26, 23)), TlLight("CARGO_SMOKE_AFT", Lt(26, 26), Lt(26, 25)),   // (SMOKE 24 / 26, DISCH 23 / 25: Pere 2026-12-07)
            TlHeld("CARGO_AGENT_FWD", "AirbusFBW/CargoFireProt/FwdAgentPush", cover: "ckpt/ditchFwd/cover"),
            TlHeld("CARGO_AGENT_AFT", "AirbusFBW/CargoFireProt/AftAgentPush", cover: "ckpt/ditchAft/cover"),
            TlPb("VENT_BLOWER", "AirbusFBW/BlowerSwitch", Lt(21, 20), Lt(21, 19), invert: true),     // (1 = OVRD)
            TlPb("VENT_EXTRACT", "AirbusFBW/ExtractSwitch", Lt(21, 18), Lt(21, 17), invert: true),
            TlPb("VENT_CAB_FANS", "AirbusFBW/CabinFanSwitch", null, Lt(21, 16)),
            // ── ENG (MAN START, DUAL COOLING; llums ATA70) ──
            TlPb("ENG_MAN_START1", "AirbusFBW/ManStartSwitchArray[0]", null, Lt(70, 0), "ckpt/engManStart1/cover"),
            TlPb("ENG_MAN_START2", "AirbusFBW/ManStartSwitchArray[1]", null, Lt(70, 1), "ckpt/engManStart2/cover"),
            // (Pere 2026-12-07) DualCoolingSwitch és de només lectura i no segueix el polsador; el de debò és DualCoolingSwitchPosition
            // (1 = ON, provat al ToLiss: 0 → ON apagat, 1 → ON encès; llum ATA70 [30])
            TlPb("ENG_DUAL_COOLING", "AirbusFBW/DualCoolingSwitchPosition", null, Lt(70, 30)),
            // ── WIPER ──
            TlPos("WIPER_1", "AirbusFBW/LeftWiperSwitch", TlS3), TlPos("WIPER_2", "AirbusFBW/RightWiperSwitch", TlS3),
        };

        static readonly Dictionary<string, TlOv> TolById = TolOvhd.ToDictionary(e => e.Id);

        // ── expressions ──
        sealed record TlAtom(string Dr, bool Not, char Op, double Val);
        static readonly Dictionary<string, TlAtom[][]> _tlExpr = new();
        static TlAtom[][] TlParse(string e)
        {
            lock (_tlExpr)
            {
                if (_tlExpr.TryGetValue(e, out var p)) return p;
                p = e.Split('|').Select(or => or.Split('&').Select(t =>
                {
                    bool not = t.StartsWith('!'); if (not) t = t[1..];
                    int k = t.IndexOfAny(new[] { '<', '>', '=' });
                    return k < 0 ? new TlAtom(t, not, ' ', 0) : new TlAtom(t[..k], not, t[k], double.Parse(t[(k + 1)..], CultureInfo.InvariantCulture));
                }).ToArray()).ToArray();
                return _tlExpr[e] = p;
            }
        }
        static IEnumerable<string> TlSpecs(string? e) => e == null ? Enumerable.Empty<string>() : TlParse(e).SelectMany(a => a).Select(a => a.Dr);
        /// <summary>Nom base d'un dataref ("A/B[3]" → "A/B").</summary>
        static string TlBase(string dr) { int k = dr.IndexOf('['); return k < 0 ? dr : dr[..k]; }
        static (string dr, int ix) TlSplit(string dr)
        {
            int k = dr.IndexOf('[');
            return k < 0 ? (dr, -1) : (dr[..k], int.Parse(dr[(k + 1)..dr.IndexOf(']')], CultureInfo.InvariantCulture));
        }

        bool TlEval(string e)
        {
            foreach (var and in TlParse(e))
            {
                bool all = true;
                foreach (var a in and)
                {
                    double x = _values.TryGetValue(a.Dr, out var xv) ? xv : 0;
                    bool b = a.Op switch { '<' => x < a.Val, '>' => x > a.Val, '=' => Math.Abs(x - a.Val) < 0.01, _ => x > 0.5 };
                    if (b == a.Not) { all = false; break; }
                }
                if (all) return true;
            }
            return false;
        }

        static IEnumerable<string> TlAllSpecs()
        {
            foreach (var e in TolOvhd)
            {
                foreach (var s in TlSpecs(e.In)) yield return s;
                foreach (var s in TlSpecs(e.U)) yield return s;
                foreach (var s in TlSpecs(e.L)) yield return s;
                if (e.Cover != null) yield return e.Cover;
                if (e.Dr != null) yield return e.Dr;
            }
        }
        static IEnumerable<string> TlActions(string? a) => a == null ? Enumerable.Empty<string>() : a.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim());
        /// <summary>Acció de command ("c:", "c+:", "c-:"); les altres escriuen un dataref (p. ex. "ckpt/…/cover=1").</summary>
        static bool TlIsCmd(string a) => a.StartsWith("c:") || a.StartsWith("c+:") || a.StartsWith("c-:");
        static IEnumerable<string> TlAllActions(TlOv e) =>
            TlActions(e.Down).Concat(TlActions(e.Up)).Concat((e.Acts ?? Array.Empty<string?>()).SelectMany(TlActions));
        /// <summary>Datarefs que es llegeixen (noms base, sense índex).</summary>
        static IEnumerable<string> TolReads() => TlAllSpecs().Select(TlBase).Append(TlBatVolts).Distinct();
        /// <summary>Voltatge de BAT 1 / BAT 2 (pantalles ELEC_BAT1_V / ELEC_BAT2_V; amb ANN LT TEST, 88.8).</summary>
        const string TlBatVolts = "AirbusFBW/BatVolts";
        /// <summary>Datarefs que només s'escriuen (els de les accions).</summary>
        static IEnumerable<string> TolWrites() =>
            TolOvhd.SelectMany(TlAllActions).Where(a => !TlIsCmd(a)).Select(a => TlBase(a[..a.IndexOf('=')])).Distinct();
        static IEnumerable<string> TolCommands() =>
            TolOvhd.SelectMany(TlAllActions).Where(TlIsCmd).Select(a => a[(a.IndexOf(':') + 1)..]).Distinct();
        static HashSet<string>? _tolReadSet;
        static HashSet<string> TolReadSet => _tolReadSet ??= new HashSet<string>(TolReads());

        /// <summary>
        /// Polsadors que el ToLiss no deixa enfonsats (momentanis i només llum): a l'app tornen de seguida; tapes que el ToLiss
        /// confirma; botons rodons que es mantenen amb el dit. Es crida un cop, abans de fer l'overhead.
        /// </summary>
        internal static void InitTolissOvhd()
        {
            foreach (var e in TolOvhd)
            {
                if (e.K is TlK.Mom or TlK.Light) panelAIR1000.A320OverheadControl.TolShortPress.Add(e.Id);
                if (e.Cover != null) panelAIR1000.A320OverheadControl.TolSimGuards.Add(e.Id);
                if (e.K == TlK.Mom && e.Up != null) panelAIR1000.A320OverheadControl.TolHold.Add(e.Id);
                if (e.K == TlK.Light) panelAIR1000.A320OverheadControl.TolLightOnly.Add(e.Id);
            }
        }

        /// <summary>Guarda cada element d'una llista del ToLiss com a "nom[i]". true si era de l'overhead.</summary>
        bool StoreTol(string name, JsonElement v)
        {
            if (!TolReadSet.Contains(name)) return false;
            lock (_values)
            {
                if (v.ValueKind == JsonValueKind.Array)
                {
                    int n = v.GetArrayLength();
                    for (int i = 0; i < n; i++)
                        if (v[i].ValueKind == JsonValueKind.Number) TlStore($"{name}[{i}]", v[i].GetDouble());
                    if (n > 0 && v[0].ValueKind == JsonValueKind.Number) _values[name] = v[0].GetDouble();
                }
                else if (v.ValueKind == JsonValueKind.Number) TlStore(name, v.GetDouble());
            }
            return true;
        }
        void TlStore(string key, double x)
        {
            if (_tolLog.Count > 0 && (!_values.TryGetValue(key, out var old) || Math.Abs(old - x) > 1e-6))
                foreach (var en in _tolLog) if (!en.Ch.ContainsKey(key)) en.Ch[key] = (_values.TryGetValue(key, out var o) ? o : double.NaN, x);
            _values[key] = x;
        }

        /// <summary>Llegendes, polsadors, selectors i tapes (dins el lock de _values).</summary>
        void PublishTol()
        {
            PublishTl(TolOvhd, false);
            // pantalles de voltatge de les bateries (com el FBW i el Fenix: buides sense corrent, 88.8 amb la prova de llums)
            try
            {
                bool annTest = _values.TryGetValue("AirbusFBW/AnnunMode", out var am) && am > 1.5;
                for (int b = 0; b < 2; b++)
                {
                    if (!_values.TryGetValue($"{TlBatVolts}[{b}]", out var bv)) continue;
                    string id = b == 0 ? "ELEC_BAT1_V" : "ELEC_BAT2_V";
                    string t = annTest ? "88.8" : bv < 0.5 ? "" : bv.ToString("0.0", CultureInfo.InvariantCulture);
                    if (_lastDisp.TryGetValue(id, out var old) && old == t) continue;
                    _lastDisp[id] = t;
                    Post(() => DisplayChanged?.Invoke(id, t));
                }
            }
            catch (Exception ex) { TolErr("ELEC_BAT_V", ex); }
            TolLogFlush();
        }

        /// <summary>
        /// Llegendes, polsadors, selectors i tapes d'una taula (ToLiss o FF). annTest: amb la prova de llums no es mouen els
        /// polsadors que treuen l'estat d'un llum (FF: ADR, Y ELEC PUMP...).
        /// </summary>
        void PublishTl(TlOv[] table, bool annTest)
        {
            foreach (var e in table)
            {
                try
                {
                    if (e.U != null) PubLegend(e.Id, true, TlEval(e.U));
                    if (e.L != null) PubLegend(e.Id, false, TlEval(e.L));
                    switch (e.K)
                    {
                        case TlK.Lat:
                            if (annTest && e.In!.Contains("/Intensity")) break;
                            if (TlSpecs(e.In).All(_values.ContainsKey)) PubPos(e.Id, TlEval(e.In!) ? 1 : 0);
                            break;
                        case TlK.Pos:
                            if (_values.TryGetValue(e.Dr!, out var pv)) PubPos(e.Id, Nearest(e.Map!, pv));
                            break;
                        case TlK.Mom when e.In != null:
                            // (FF) botó momentani que només es pot llegir: premut a la VC = premut a l'app
                            if (TlSpecs(e.In).All(_values.ContainsKey)) PubPos(e.Id + "#HELD", TlEval(e.In) ? 1 : 0);
                            break;
                    }
                    if (e.Cover != null && _values.TryGetValue(e.Cover, out var cv)) PubPos(e.Id + "_GUARD", cv > 0.5 ? 1 : 0);
                }
                catch (Exception ex) { TolErr(e.Id, ex); }
            }
            static int Nearest(double[] map, double x)
            {
                int best = 0;
                for (int i = 1; i < map.Length; i++) if (Math.Abs(map[i] - x) < Math.Abs(map[best] - x)) best = i;
                return best;
            }
        }
        void PubLegend(string id, bool upper, bool on)
        {
            if (_lastLegends.TryGetValue((id, upper), out var was) && was == on) return;
            _lastLegends[(id, upper)] = on;
            Post(() => LegendChanged?.Invoke(id, upper, on));
        }
        void PubPos(string id, int idx)
        {
            if (_lastPos.TryGetValue(id, out var was) && was == idx) return;
            _lastPos[id] = idx;
            Post(() => PositionChanged?.Invoke(id, idx));
        }
        static readonly HashSet<string> _tolErr = new();
        static void TolErr(string id, Exception ex)
        {
            lock (_tolErr) if (!_tolErr.Add(id)) return;
            try { System.IO.File.AppendAllText("panelAIR_App_crash.txt", $"\r\n[TOLISS OVHD] {id}: {ex.GetType().Name} {ex.Message}"); } catch { }
        }

        // ── ordres ──
        /// <summary>Ordre de l'overhead nou cap al ToLiss. true si l'element és de l'overhead del ToLiss.</summary>
        bool TrySendTol(string id, string cmd) => TrySendTl(TolById, id, cmd, true);

        /// <summary>Ordre cap a un element d'una taula (ToLiss o FF). true si l'element és de la taula.</summary>
        bool TrySendTl(Dictionary<string, TlOv> byId, string id, string cmd, bool log)
        {
            try
            {
                if (id.EndsWith("_GUARD") && (cmd == "OPEN" || cmd == "CLOSE"))
                {
                    if (!byId.TryGetValue(id[..^6], out var g)) return false;
                    if (log) TolLogStart(id, cmd);
                    if (g.Cover != null) TlRun($"{g.Cover}={(cmd == "OPEN" ? 1 : 0)}");
                    return true;
                }
                if (!byId.TryGetValue(id, out var e)) return false;
                if (log) TolLogStart(id, cmd);
                switch (e.K)
                {
                    case TlK.Lat:
                        if (cmd == "PUSH")
                        {
                            TlRun(e.Down);
                            // (FF: polsadors que es premen mantenint el command; el ToLiss no en té cap amb Up)
                            if (e.Up is string lup) Task.Delay(e.HoldMs).ContinueWith(_ => Post(() => TlRun(lup)));
                        }
                        break;
                    case TlK.Mom:
                        if (cmd == "PUSH")
                        {
                            TlRun(e.Down);
                            if (e.Up is string up) Task.Delay(e.HoldMs).ContinueWith(_ => Post(() => TlRun(up)));
                        }
                        else if (cmd == "DOWN") TlRun(e.Down);
                        else if (cmd == "UP") TlRun(e.Up);
                        break;
                    case TlK.Pos when e.Acts != null:
                        if ((cmd.StartsWith("POS:") || cmd.StartsWith("HOLD:")) && int.TryParse(cmd.AsSpan(cmd.IndexOf(':') + 1), out int pa) && pa >= 0 && pa < e.Acts.Length)
                        {
                            TlRun(e.Up);   // (deixa anar l'anterior)
                            TlRun(e.Acts[pa]);
                        }
                        else if (cmd == "RELEASE") TlRun(e.Up);
                        break;
                    case TlK.Pos:
                        if ((cmd.StartsWith("POS:") || cmd.StartsWith("HOLD:")) && int.TryParse(cmd.AsSpan(cmd.IndexOf(':') + 1), out int p) && p >= 0 && p < e.Map!.Length)
                            TlRun($"{e.Dr}={e.Map[p].ToString("0.####", CultureInfo.InvariantCulture)}");
                        else if (cmd == "RELEASE" && e.Map!.Length == 3)
                            TlRun($"{e.Dr}={e.Map[1].ToString("0.####", CultureInfo.InvariantCulture)}");
                        break;
                }
            }
            catch (Exception ex) { TolErr(id, ex); }
            return true;
        }

        /// <summary>Executa una llista d'accions (vegeu el resum de la classe).</summary>
        void TlRun(string? actions)
        {
            foreach (var a in TlActions(actions))
            {
                if (TlIsCmd(a))
                {
                    int k = a.IndexOf(':');
                    string kind = a[..k], c = a[(k + 1)..];
                    if (!_cmdIds.TryGetValue(c, out var cid)) continue;
                    // c: un toc; c+: / c-: es manté activa fins que es deixa anar
                    // (FF: el toc ha de durar una mica, sinó alguns commands, p.ex. les tecles de la MCDU, no responen;
                    //  els rotatius (_switch±) amb un toc curt: si els tocs es trepitgen, el FF ho pren com a rotatiu mantingut i accelera)
                    object cmdObj = kind == "c" ? new { id = cid, is_active = true, duration = IsFf ? (c.EndsWith("_switch+") || c.EndsWith("_switch-") ? FfKnobTapS : FfTapS) : 0.0 } : new { id = cid, is_active = kind == "c+" };
                    _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { cmdObj } } });
                    continue;
                }
                int eq = a.IndexOf('=');
                if (eq < 0) continue;
                string full = a[..eq], val = a[(eq + 1)..];
                var (dr, ix) = TlSplit(full);
                if (!_drIds.TryGetValue(dr, out var did)) continue;
                double x;
                if (val == "!") { lock (_values) x = _values.TryGetValue(full, out var cur) && cur > 0.5 ? 0 : 1; }
                else if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                object item = ix >= 0 ? new { id = did, value = x, index = ix } : new { id = did, value = x };
                _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { item } } });
            }
        }

        // ── registre d'ordres (diagnosi, toliss_cmd_log.txt): què canvia al ToLiss en els 2 s després de cada ordre de l'app ──
        sealed class TlLogEntry { public DateTime T; public string Id = "", Cmd = ""; public readonly Dictionary<string, (double from, double to)> Ch = new(); }
        readonly List<TlLogEntry> _tolLog = new();
        void TolLogStart(string id, string cmd) { if (!Diag.On) return; lock (_values) _tolLog.Add(new TlLogEntry { T = DateTime.Now, Id = id, Cmd = cmd }); }
        void TolLogFlush()
        {
            if (_tolLog.Count == 0) return;
            var now = DateTime.Now;
            var sb = new System.Text.StringBuilder();
            for (int k = _tolLog.Count - 1; k >= 0; k--)
            {
                var en = _tolLog[k];
                if ((now - en.T).TotalSeconds < 2) continue;
                _tolLog.RemoveAt(k);
                string F(double d) => double.IsNaN(d) ? "?" : d.ToString("0.###", CultureInfo.InvariantCulture);
                string ch = en.Ch.Count == 0 ? "   (cap canvi al ToLiss)"
                    : string.Concat(en.Ch.OrderBy(c => c.Key).Select(c => $"\r\n      {c.Key}: {F(c.Value.from)} -> {F(c.Value.to)}" +
                        (_values.TryGetValue(c.Key, out var cur) && Math.Abs(cur - c.Value.to) > 1e-6 ? $" (ara {F(cur)})" : "")));
                sb.Insert(0, $"{en.T:HH:mm:ss.f}  {en.Id} {en.Cmd}{ch}\r\n");
            }
            if (sb.Length > 0) try { System.IO.File.AppendAllText("toliss_cmd_log.txt", sb.ToString()); } catch { }
        }
    }
}
