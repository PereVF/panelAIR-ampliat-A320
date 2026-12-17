using System;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-17) Beechcraft Baron 58 G1000 d'X-Plane 12 ("Baron B58 G1000", el G1000 de Laminar), amb el mateix
    /// cockpit de l'app que el Baron de l'MSFS 2020. Codi separat del de l'MSFS, com el C172 (Form1.XpC172.cs): el G1000,
    /// l'àudio, les pantalles i el que és igual (llums, fre, flaps, trim de profunditat) ja hi són; aquí, el panell de baix
    /// del bimotor (dos alternadors, dues claus, dos selectors de combustible, dues bombes, tren, cowl flaps, trim de
    /// direcció…). L'estat que dibuixa l'app el diu sempre X-Plane.
    /// </summary>
    public partial class frmMain
    {
        /// <summary>Hi ha el Baron 58 G1000 d'X-Plane (i no l'MSFS).</summary>
        bool XpG58() => XpG1k() && IsBaronG58();

        const string DrPitotR = "sim/cockpit2/ice/ice_pitot_heat_on_copilot", DrSurfHeat = "sim/cockpit2/ice/ice_surfce_heat_on",
            DrTankL = "sim/cockpit2/fuel/fuel_tank_selector_left", DrTankR = "sim/cockpit2/fuel/fuel_tank_selector_right",
            DrCowl = "sim/cockpit2/engine/actuators/cowl_flap_ratio", DrGearHandle = "sim/cockpit2/controls/gear_handle_down",
            DrB58Panel = "laminar/b58/panel_light_toggle/switch_pos";

        /// <summary>Datarefs que només fa servir el Baron (la resta, els del C172).</summary>
        static readonly string[] XpG58Reads = { DrPitotR, DrSurfHeat, DrTankL, DrTankR, DrCowl, DrGearHandle, DrB58Panel };

        /// <summary>Valor nou d'X-Plane amb el Baron. true si és un dels que el Baron llegeix a la seva manera.</summary>
        bool XpG58Value(string dr, double[] v)
        {
            double x = v.Length > 0 ? v[0] : 0, x1 = v.Length > 1 ? v[1] : 0;
            switch (dr)
            {
                case DrGen: altGen1Off = x < 0.5; altGen2Off = x1 < 0.5; return true;
                case DrPump: fuelpump1Active = x > 0.5; fuelpump2Active = x1 > 0.5; return true;
                case DrIgn:
                    // (cada motor: 0 OFF, 1 R, 2 L, 3 BOTH, 4 START, com l'app)
                    int k1 = Math.Clamp((int)Math.Round(x), 0, 4), k2 = Math.Clamp((int)Math.Round(x1), 0, 4);
                    starter1Active = k1 == 4; starter2Active = k2 == 4;
                    if (ign1Pos != k1) { ign1Pos = k1; InvalidateRotarySwitch("SW_IGNITION", ref _lastIgn1Invalidate); }
                    if (ign2Pos != k2) { ign2Pos = k2; InvalidateRotarySwitch("SW_IGNITION2", ref _lastIgn2Invalidate); }
                    return true;
                case DrPitot: case DrPitotR:
                    // (un sol interruptor a l'app per als dos tubs de pitot d'X-Plane)
                    pitotheatActive = XpV(DrPitot) > 0.5 || XpV(DrPitotR) > 0.5; return true;
                case DrSurfHeat: deiceActive = x > 0.5; return true;
                case DrTankL:
                    // X-Plane: 0 cap, 1 dipòsit esquerre, 3 dret, 4 tots → app (esquerre): 0 OFF, 1 ON, 2 CROSSFEED
                    int l = (int)Math.Round(x) switch { 0 => 0, 3 => 2, _ => 1 };
                    if (fuel1Pos != l) { fuel1Pos = l; InvalidateRotarySwitch("SW_FUEL1", ref _lastFuel1Invalidate); }
                    return true;
                case DrTankR:
                    // → app (dret): 0 CROSSFEED (del dipòsit esquerre), 1 ON, 2 OFF
                    int r = (int)Math.Round(x) switch { 0 => 2, 1 => 0, _ => 1 };
                    if (fuel2Pos != r) { fuel2Pos = r; InvalidateRotarySwitch("SW_FUEL2", ref _lastFuel2Invalidate); }
                    return true;
                case DrCowl:
                    static int Cowl(double ratio) => ratio < 0.10 ? 0 : ratio < 0.70 ? 1 : 2;   // (com l'MSFS: tancat, mig, obert)
                    cowlFlapL = Cowl(x); cowlFlapR = Cowl(x1); return true;
                case DrGearHandle: lgearHandleUp = x < 0.5; return true;
                case DrB58Panel: panelLightActive = x > 0.5; return true;
                case DrPanelLt: case DrTank: return true;   // (els del C172: el Baron no els fa servir)
            }
            return false;
        }

        /// <summary>Element del panell de baix amb el Baron. true si és seu (enviat a X-Plane o sense equivalent).</summary>
        bool XpG58Click(string name)
        {
            switch (name)
            {
                case "BATTERY-TOGGLE": Cmd("sim/electrical/batteries_toggle"); break;
                case "ALTGEN1-TOGGLE": Cmd("sim/electrical/generator_1_toggle"); break;
                case "ALTGEN2-TOGGLE": Cmd("sim/electrical/generator_2_toggle"); break;
                case "AVIONICS1-TOGGLE": case "AVIONICS2-TOGGLE": Cmd("sim/systems/avionics_toggle"); break;   // (X-Plane: un sol interruptor)
                case "SW_DN_FUELPUMP1": Cmd("sim/fuel/fuel_pump_1_tog"); break;
                case "SW_DN_FUELPUMP2": Cmd("sim/fuel/fuel_pump_2_tog"); break;
                case "BTN_DEICE": Cmd("sim/ice/wing_heat_tog"); break;
                case "BTN_PANELLIGHT": Cmd("laminar/b58/lighting/panel_light_switch"); break;
                case "SW_DN_LAND": Cmd(landActive ? "sim/lights/landing_lights_off" : "sim/lights/landing_lights_on"); break;   // (els dos llums)
                case "SW_DN_PITOTHEAT":
                    {
                        // els dos pitots a la vegada, cap al contrari del que mostra l'app
                        bool want = !pitotheatActive;
                        if ((XpV(DrPitot) > 0.5) != want) Cmd("sim/ice/pitot_heat0_tog");
                        if ((XpV(DrPitotR) > 0.5) != want) Cmd("sim/ice/pitot_heat1_tog");
                        break;
                    }
                case "LGEAR-UP": Cmd("sim/flight_controls/landing_gear_up"); break;
                case "LGEAR-DN": Cmd("sim/flight_controls/landing_gear_down"); break;
                case "IGN1-RIGHT": if (ign1Pos < 4) XpG58Ignition(1, ign1Pos + 1); break;
                case "IGN1-LEFT": if (ign1Pos > 0) XpG58Ignition(1, ign1Pos - 1); break;
                case "IGN2-RIGHT": if (ign2Pos < 4) XpG58Ignition(2, ign2Pos + 1); break;
                case "IGN2-LEFT": if (ign2Pos > 0) XpG58Ignition(2, ign2Pos - 1); break;
                // selectors de combustible: l'esquerre 0 OFF, 1 ON, 2 CROSSFEED; el dret 0 CROSSFEED, 1 ON, 2 OFF
                case "FUEL1-LEFT": if (fuel1Pos > 0) XpG58Tank(true, fuel1Pos - 1); break;
                case "FUEL1-RIGHT": if (fuel1Pos < 2) XpG58Tank(true, fuel1Pos + 1); break;
                case "FUEL2-LEFT": if (fuel2Pos > 0) XpG58Tank(false, fuel2Pos - 1); break;
                case "FUEL2-RIGHT": if (fuel2Pos < 2) XpG58Tank(false, fuel2Pos + 1); break;
                // cowl flaps: tancat → mig → obert (INC) i al revés (DEC), com amb l'MSFS
                case "BTN_COWLFLAP_L_INC": _xp!.G1kSetDataref(DrCowl, cowlFlapL == 0 ? 0.5 : 1.0, 0); break;
                case "BTN_COWLFLAP_L_DEC": _xp!.G1kSetDataref(DrCowl, cowlFlapL == 2 ? 0.5 : 0.0, 0); break;
                case "BTN_COWLFLAP_R_INC": _xp!.G1kSetDataref(DrCowl, cowlFlapR == 0 ? 0.5 : 1.0, 1); break;
                case "BTN_COWLFLAP_R_DEC": _xp!.G1kSetDataref(DrCowl, cowlFlapR == 2 ? 0.5 : 0.0, 1); break;
                // sense equivalent al Baron d'X-Plane (A320_no_resolt.md): no fan res, i no van a l'MSFS
                case "SW_DN_RECOGN": case "SPKR": return true;
                default: return false;
            }
            MarkCommandSent();
            return true;

            void Cmd(string c) => _xp!.G1kCommand(c);
        }

        /// <summary>Clau d'un motor (1 o 2): OFF / R / L / BOTH amb els magnetos; START, la clau mantinguda 3 s (torna sola a BOTH).</summary>
        void XpG58Ignition(int eng, int pos)
        {
            string[] mags = { "magnetos_off_", "magnetos_right_", "magnetos_left_", "magnetos_both_" };
            if (pos < 4) { _xp!.G1kCommand("sim/magnetos/" + mags[pos] + eng); return; }
            _xp!.G1kCommand("sim/ignition/ignition_up_" + eng, 3.0);
        }

        /// <summary>Selector de combustible d'un motor a la posició de l'app.</summary>
        void XpG58Tank(bool left, int pos)
        {
            string side = left ? "sim/fuel/left_fuel_selector_" : "sim/fuel/right_fuel_selector_";
            string tank = left ? pos switch { 0 => "none", 2 => "rgt", _ => "lft" }    // (CROSSFEED: del dipòsit de l'altre costat)
                               : pos switch { 2 => "none", 0 => "lft", _ => "rgt" };
            _xp!.G1kCommand(side + tank);
        }
    }
}
