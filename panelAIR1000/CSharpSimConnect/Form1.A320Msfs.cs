using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.FlightSimulator.SimConnect;

namespace SimConnect3
{
    /// <summary>
    /// A320 de FlyByWire a l'MSFS: glareshield (FCU, EFIS del capità i panell de warnings), en els dos sentits.
    /// Noms de l'API oficial del FlyByWire (docs.flybywiresim.com, A32NX flight deck API).
    ///  - Ordres: esdeveniments propis "A32NX.*" (via SimConnect), escriptura de LVARs i un H: event (CHRONO).
    ///  - Estat: una sola lectura de LVARs que només arriba quan canvia (pantalla del FCU, llums, selectors).
    /// El QNH del capità continua al seu codi propi (Form1.cs).
    /// </summary>
    public partial class frmMain
    {
        // identificadors propis (fora del rang dels enums de l'app): SimConnect accepta qualsevol valor d'enum
        enum A320MsfsEvent : uint { Base = 7000 }
        const A320MsfsEvent FbwThr1 = (A320MsfsEvent)7090, FbwThr2 = (A320MsfsEvent)7091;
        const uint MsfsA320ReadDef = 7100, MsfsA320ReadReq = 7100, MsfsA320WriteDefBase = 7200;

        /// <summary>Element del panell + acció → esdeveniment del FlyByWire.</summary>
        static readonly (string id, string cmd, string ev)[] MsfsA320Events =
        {
            ("MIP_FCU_SPD", "INC", "A32NX.FCU_SPD_INC"), ("MIP_FCU_SPD", "DEC", "A32NX.FCU_SPD_DEC"),
            ("MIP_FCU_SPD", "PUSH", "A32NX.FCU_SPD_PUSH"), ("MIP_FCU_SPD", "PULL", "A32NX.FCU_SPD_PULL"),
            ("MIP_FCU_HDG", "INC", "A32NX.FCU_HDG_INC"), ("MIP_FCU_HDG", "DEC", "A32NX.FCU_HDG_DEC"),
            ("MIP_FCU_HDG", "PUSH", "A32NX.FCU_HDG_PUSH"), ("MIP_FCU_HDG", "PULL", "A32NX.FCU_HDG_PULL"),
            ("MIP_FCU_ALT", "INC", "A32NX.FCU_ALT_INC"), ("MIP_FCU_ALT", "DEC", "A32NX.FCU_ALT_DEC"),
            ("MIP_FCU_ALT", "PUSH", "A32NX.FCU_ALT_PUSH"), ("MIP_FCU_ALT", "PULL", "A32NX.FCU_ALT_PULL"),
            ("MIP_FCU_VS", "INC", "A32NX.FCU_VS_INC"), ("MIP_FCU_VS", "DEC", "A32NX.FCU_VS_DEC"),
            ("MIP_FCU_VS", "PUSH", "A32NX.FCU_VS_PUSH"), ("MIP_FCU_VS", "PULL", "A32NX.FCU_VS_PULL"),
            ("MIP_FCU_SPD_MACH", "PUSH", "A32NX.FCU_SPD_MACH_TOGGLE_PUSH"),
            ("MIP_FCU_HDGTRK_VSFPA", "PUSH", "A32NX.FCU_TRK_FPA_TOGGLE_PUSH"),
            ("MIP_FCU_METRIC_ALT", "PUSH", "A32NX.FCU_METRIC_ALT_TOGGLE_PUSH"),
            ("MIP_FCU_AP1", "PUSH", "A32NX.FCU_AP_1_PUSH"), ("MIP_FCU_AP2", "PUSH", "A32NX.FCU_AP_2_PUSH"),
            ("MIP_FCU_ATHR", "PUSH", "A32NX.FCU_ATHR_PUSH"), ("MIP_FCU_LOC", "PUSH", "A32NX.FCU_LOC_PUSH"),
            ("MIP_FCU_APPR", "PUSH", "A32NX.FCU_APPR_PUSH"), ("MIP_FCU_EXPED", "PUSH", "A32NX.FCU_EXPED_PUSH"),
            ("MIP_EFIS_FD", "PUSH", "A32NX.FCU_EFIS_L_FD_PUSH"), ("MIP_EFIS_LS", "PUSH", "A32NX.FCU_EFIS_L_LS_PUSH"),
            ("MIP_EFIS_CSTR", "PUSH", "A32NX.FCU_EFIS_L_CSTR_PUSH"), ("MIP_EFIS_WPT", "PUSH", "A32NX.FCU_EFIS_L_WPT_PUSH"),
            ("MIP_EFIS_VORD", "PUSH", "A32NX.FCU_EFIS_L_VORD_PUSH"), ("MIP_EFIS_NDB", "PUSH", "A32NX.FCU_EFIS_L_NDB_PUSH"),
            ("MIP_EFIS_ARPT", "PUSH", "A32NX.FCU_EFIS_L_ARPT_PUSH"),
        };

        /// <summary>Element + acció → escriure un valor a una LVAR (botons sense esdeveniment propi).</summary>
        static readonly (string id, string cmd, string lvar, double value)[] MsfsA320Writes =
        {
            ("MIP_FCU_ALT", "STEP100", "A32NX_FCU_ALT_INCREMENT_1000", 0),
            ("MIP_FCU_ALT", "STEP1000", "A32NX_FCU_ALT_INCREMENT_1000", 1),
        };

        /// <summary>
        /// Selectors: element → LVAR, amb la conversió posició de l'app → valor del FlyByWire.
        /// Les palanques ADF/VOR de l'app van 0 ADF, 1 OFF, 2 VOR; el FlyByWire 0 OFF, 1 ADF, 2 VOR.
        /// </summary>
        static readonly (string id, string lvar, int[] toSim)[] MsfsA320Pos =
        {
            ("MIP_ND_MODE", "A32NX_FCU_EFIS_L_EFIS_MODE", new[] { 0, 1, 2, 3, 4 }),      // LS, VOR, NAV, ARC, PLAN
            ("MIP_ND_RANGE", "A32NX_FCU_EFIS_L_EFIS_RANGE", new[] { 0, 1, 2, 3, 4, 5 }), // 10 … 320 NM
            ("MIP_EFIS_ADFVOR1", "A32NX_FCU_EFIS_L_NAVAID_1_MODE", new[] { 1, 0, 2 }),
            ("MIP_EFIS_ADFVOR2", "A32NX_FCU_EFIS_L_NAVAID_2_MODE", new[] { 1, 0, 2 }),
            ("PED_PARK_BRK", "A32NX_PARK_BRAKE_LEVER_POS", new[] { 0, 1 }),               // 0 OFF, 1 ON (només lectura: s'escriu amb PARKING_BRAKES)
            ("PED_FLAPS", "A32NX_FLAPS_HANDLE_INDEX", new[] { 0, 1, 2, 3, 4 }),             // 0 … FULL (només lectura: s'escriu amb FLAPS_INCR / DECR)
            // panell ENG (noms dels fitxers del FBW): ENG MASTER = vàlvules de combustible 1 i 2 ("A:" = variable de l'avió,
            // només lectura: s'escriu amb FUELSYSTEM_VALVE_OPEN / CLOSE); MODE 0 CRANK, 1 NORM, 2 IGN START
            ("PED_ENG_MASTER_1", "A:FUELSYSTEM VALVE SWITCH:1", new[] { 0, 1 }),
            ("PED_ENG_MASTER_2", "A:FUELSYSTEM VALVE SWITCH:2", new[] { 0, 1 }),
            ("PED_ENG_MODE", "XMLVAR_ENG_MODE_SEL", new[] { 0, 1, 2 }),
            // SWITCHING (A32NX_AIRBUS_DATA_SWITCHING_TEMPLATE, 3 posicions; 0 CAPT, 1 NORM, 2 F/O per comprovar)
            ("PED_SW_ATT_HDG", "A32NX_ATT_HDG_SWITCHING_KNOB", new[] { 0, 1, 2 }),
            ("PED_SW_AIR_DATA", "A32NX_AIR_DATA_SWITCHING_KNOB", new[] { 0, 1, 2 }),
            ("PED_SW_EIS_DMC", "A32NX_EIS_DMC_SWITCHING_KNOB", new[] { 0, 1, 2 }),
            ("PED_SW_ECAM_ND_XFR", "A32NX_ECAM_ND_XFR_SWITCHING_KNOB", new[] { 0, 1, 2 }),
            // RADAR (al FBW GAIN i TILT no fan res): MODE 0 … 3, SYS (0 = 1, 1 OFF, 2 = 2), MULTISCAN / GCS / PWS (1 = AUTO)
            ("PED_WX_MODE", "XMLVAR_A320_WeatherRadar_Mode", new[] { 0, 1, 2, 3 }),
            ("PED_WX_SYS", "XMLVAR_A320_WeatherRadar_Sys", new[] { 0, 1, 2 }),
            ("PED_WX_MULTISCAN", "A32NX_RADAR_MULTISCAN_AUTO", new[] { 0, 1 }),
            ("PED_WX_GCS", "A32NX_RADAR_GCS_AUTO", new[] { 0, 1 }),
            ("PED_WX_PWS", "A32NX_SWITCH_RADAR_PWS_Position", new[] { 0, 1 }),
            // ATC / TCAS (A32NX_Interior_ATC.xml): MODE 0 STBY, 1 AUTO, 2 ON; SYS 0 = 1, 1 = 2; ALT RPTG 0 OFF, 1 ON;
            // TCAS trànsit 0 THRT … 3 BLW; TCAS mode 0 STBY, 1 TA, 2 TA/RA
            ("PED_ATC_MODE", "A32NX_TRANSPONDER_MODE", new[] { 0, 1, 2 }),
            ("PED_ATC_SYS", "A32NX_TRANSPONDER_SYSTEM", new[] { 0, 1 }),
            ("PED_ATC_ALT_RPTG", "A32NX_SWITCH_ATC_ALT", new[] { 0, 1 }),
            ("PED_TCAS_TRAFFIC", "A32NX_SWITCH_TCAS_Traffic_Position", new[] { 0, 1, 2, 3 }),
            ("PED_TCAS_MODE", "A32NX_SWITCH_TCAS_Position", new[] { 0, 1, 2 }),
        };

        /// <summary>Tecles de l'ECAM (A32NX_ECP.xml): app → nom del FBW (H:A32NX_ECP_x_PRESSED / _RELEASED, llum L:A32NX_ECP_LIGHT_x).</summary>
        static readonly (string id, string fbw)[] MsfsEcp =
        {
            ("PED_ECP_TOCONFIG", "TO_CONF_TEST"), ("PED_ECP_EMERCANC", "EMER_CANCEL"), ("PED_ECP_ENG", "ENG"),
            ("PED_ECP_BLEED", "BLEED"), ("PED_ECP_PRESS", "PRESS"), ("PED_ECP_ELEC", "ELEC"), ("PED_ECP_HYD", "HYD"),
            ("PED_ECP_FUEL", "FUEL"), ("PED_ECP_APU", "APU"), ("PED_ECP_COND", "COND"), ("PED_ECP_DOOR", "DOOR"),
            ("PED_ECP_WHEEL", "BRAKES"), ("PED_ECP_FCTL", "FLT_CTL"), ("PED_ECP_ALL", "ALL"), ("PED_ECP_CLR_L", "CLR_1"),
            ("PED_ECP_STS", "STS"), ("PED_ECP_RCL", "RCL"), ("PED_ECP_CLR_R", "CLR_2"),
        };

        /// <summary>Llums de tecles i polsadors: element → LVAR (0/1).</summary>
        static readonly (string id, string lvar)[] MsfsA320Lights =
        {
            ("MIP_FCU_AP1", "A32NX_FCU_AP_1_LIGHT_ON"), ("MIP_FCU_AP2", "A32NX_FCU_AP_2_LIGHT_ON"),
            ("MIP_FCU_ATHR", "A32NX_FCU_ATHR_LIGHT_ON"), ("MIP_FCU_LOC", "A32NX_FCU_LOC_LIGHT_ON"),
            ("MIP_FCU_APPR", "A32NX_FCU_APPR_LIGHT_ON"), ("MIP_FCU_EXPED", "A32NX_FCU_EXPED_LIGHT_ON"),
            ("MIP_EFIS_FD", "A32NX_FCU_EFIS_L_FD_LIGHT_ON"), ("MIP_EFIS_LS", "A32NX_FCU_EFIS_L_LS_LIGHT_ON"),
            ("MIP_EFIS_CSTR", "A32NX_FCU_EFIS_L_CSTR_LIGHT_ON"), ("MIP_EFIS_WPT", "A32NX_FCU_EFIS_L_WPT_LIGHT_ON"),
            ("MIP_EFIS_VORD", "A32NX_FCU_EFIS_L_VORD_LIGHT_ON"), ("MIP_EFIS_NDB", "A32NX_FCU_EFIS_L_NDB_LIGHT_ON"),
            ("MIP_EFIS_ARPT", "A32NX_FCU_EFIS_L_ARPT_LIGHT_ON"),
            ("MIP_MASTER_WARN", "A32NX_MASTER_WARNING"), ("MIP_MASTER_CAUT", "A32NX_MASTER_CAUTION"),
            // TERR ON ND (capità / primer oficial): la mateixa LVAR és el llum i l'ordre (es canvia)
            ("MIP_TERR_ON_ND_1", "A32NX_EFIS_TERR_L_ACTIVE"), ("MIP_TERR_ON_ND_2", "A32NX_EFIS_TERR_R_ACTIVE"),
            // AUTO LAND (A32NX_Interior_FCU.xml: el FBW la fa parpellejar ell mateix, 1 s, encesa de 0.4 a 1; prémer no fa res)
            ("MIP_AUTO_LAND", "A32NX_AUTOPILOT_AUTOLAND_WARNING"),
            // tecles de l'ECAM amb llum
            ("PED_ECP_ENG", "A32NX_ECP_LIGHT_ENG"),
            ("PED_ECP_BLEED", "A32NX_ECP_LIGHT_BLEED"), ("PED_ECP_PRESS", "A32NX_ECP_LIGHT_PRESS"),
            ("PED_ECP_ELEC", "A32NX_ECP_LIGHT_ELEC"), ("PED_ECP_HYD", "A32NX_ECP_LIGHT_HYD"),
            ("PED_ECP_FUEL", "A32NX_ECP_LIGHT_FUEL"), ("PED_ECP_APU", "A32NX_ECP_LIGHT_APU"),
            ("PED_ECP_COND", "A32NX_ECP_LIGHT_COND"), ("PED_ECP_DOOR", "A32NX_ECP_LIGHT_DOOR"),
            ("PED_ECP_WHEEL", "A32NX_ECP_LIGHT_BRAKES"), ("PED_ECP_FCTL", "A32NX_ECP_LIGHT_FLT_CTL"),
            ("PED_ECP_CLR_L", "A32NX_ECP_LIGHT_CLR_1"), ("PED_ECP_STS", "A32NX_ECP_LIGHT_STS"),
            ("PED_ECP_CLR_R", "A32NX_ECP_LIGHT_CLR_2"),
        };

        /// <summary>Pantalla del FCU (en aquest ordre a la lectura).</summary>
        static readonly string[] MsfsA320Display =
        {
            "A32NX_FCU_AFS_DISPLAY_SPD_MACH_VALUE", "A32NX_FCU_AFS_DISPLAY_MACH_MODE",
            "A32NX_FCU_AFS_DISPLAY_SPD_MACH_DASHES", "A32NX_FCU_AFS_DISPLAY_SPD_MACH_MANAGED",
            "A32NX_FCU_AFS_DISPLAY_HDG_TRK_VALUE", "A32NX_FCU_AFS_DISPLAY_HDG_TRK_DASHES",
            "A32NX_FCU_AFS_DISPLAY_HDG_TRK_MANAGED", "A32NX_FCU_AFS_DISPLAY_TRK_FPA_MODE",
            "A32NX_FCU_AFS_DISPLAY_ALT_VALUE", "A32NX_FCU_AFS_DISPLAY_LVL_CH_MANAGED",
            "A32NX_FCU_AFS_DISPLAY_VS_FPA_VALUE", "A32NX_FCU_AFS_DISPLAY_VS_FPA_DASHES",
            "A32NX_ELEC_AC_1_BUS_IS_POWERED",                                      // corrent: el FBW només pinta els dígits amb la llum de fons (AC BUS 1)
            "A32NX_FCU_ALT_INCREMENT_1000",                                        // selector ALT 100 (0) / 1000 (1)
            "A32NX_AUTOTHRUST_TLA:1", "A32NX_AUTOTHRUST_TLA:2",                    // angle de les palanques de gas (graus)
            // configuració de l'eix de gas a l'EFB (rangs de cada detent, -1 … 1) per poder enviar posicions
            "A32NX_THROTTLE_MAPPING_USE_REVERSE_ON_AXIS:1",
            "A32NX_THROTTLE_MAPPING_REVERSE_LOW:1", "A32NX_THROTTLE_MAPPING_REVERSE_HIGH:1",
            "A32NX_THROTTLE_MAPPING_REVERSE_IDLE_LOW:1", "A32NX_THROTTLE_MAPPING_REVERSE_IDLE_HIGH:1",
            "A32NX_THROTTLE_MAPPING_IDLE_LOW:1", "A32NX_THROTTLE_MAPPING_IDLE_HIGH:1",
            "A32NX_THROTTLE_MAPPING_CLIMB_LOW:1", "A32NX_THROTTLE_MAPPING_CLIMB_HIGH:1",
            "A32NX_THROTTLE_MAPPING_FLEXMCT_LOW:1", "A32NX_THROTTLE_MAPPING_FLEXMCT_HIGH:1",
            "A32NX_THROTTLE_MAPPING_TOGA_LOW:1", "A32NX_THROTTLE_MAPPING_TOGA_HIGH:1",
            // 29-34 indicadors del tren (LGCIU 1): blocat avall (triangle verd) / desblocat (UNLK)
            "A32NX_LGCIU_1_LEFT_GEAR_DOWNLOCKED", "A32NX_LGCIU_1_LEFT_GEAR_UNLOCKED",
            "A32NX_LGCIU_1_NOSE_GEAR_DOWNLOCKED", "A32NX_LGCIU_1_NOSE_GEAR_UNLOCKED",
            "A32NX_LGCIU_1_RIGHT_GEAR_DOWNLOCKED", "A32NX_LGCIU_1_RIGHT_GEAR_UNLOCKED",
            // 35-38 autofre (0 res, 1 LO, 2 MED, 3 MAX; DECEL), polsador del ventilador (llum ON: el ventilador en si
            // només gira amb corrent AC; comprovat) i frens calents
            "A32NX_AUTOBRAKES_ARMED_MODE", "A32NX_AUTOBRAKES_DECEL_LIGHT", "A32NX_BRAKE_FAN_BTN_PRESSED", "A32NX_BRAKES_HOT",
            // 39-41 rellotge (mesurat al FBW): cronòmetre i ET en segons (-1 = pantalla apagada), selector RUN/STP/RST
            "A32NX_CHRONO_ELAPSED_TIME", "A32NX_CHRONO_ET_ELAPSED_TIME", "A32NX_CHRONO_ET_SWITCH_POS",
            // 42-45 indicador triple (frens alternatius i acumulador, en PSI) i palanca del tren (1 = avall)
            "A32NX_HYD_BRAKE_ALTN_ACC_PRESS", "A32NX_HYD_BRAKE_ALTN_LEFT_PRESS", "A32NX_HYD_BRAKE_ALTN_RIGHT_PRESS",
            // 45 petició de la palanca del tren (el que es mou a la VC); si no existeix no canvia mai i mana GEAR HANDLE POSITION
            "A32NX_GEAR_LEVER_POSITION_REQUEST",
            // 46 posició animada de la palanca 3D (0 amunt … 1 avall): diu si la palanca de la VC s'ha mogut de debò
            "A32NX_GEAR_HANDLE_POSITION",
            // 47-48 SPEED BRAKE (API del FBW): posició de la palanca (0 RET … 1 FULL) i GND SPLRS armat (0/1)
            "A32NX_SPOILERS_HANDLE_POSITION", "A32NX_SPOILERS_ARMED",
        };
        /// <summary>Variables de simulació (amb unitat) que es llegeixen després dels selectors: A/SKID (1 = ON) i hora UTC (s).</summary>
        static readonly (string name, string unit)[] MsfsA320SimVars =
        {
            ("ANTISKID BRAKES ACTIVE", "Bool"), ("ZULU TIME", "Seconds"),   // (amb el prefix "E:" SimConnect torna 0)
            ("ZULU MONTH OF YEAR", "Number"), ("ZULU DAY OF MONTH", "Number"), ("ZULU YEAR", "Number"),   // data del DATE
            ("GEAR HANDLE POSITION", "Bool"),   // maneta del tren (canvia de cop; la LVAR del FBW és l'animació 3D)
            ("LIGHT POTENTIOMETER:92", "Percent"), ("LIGHT POTENTIOMETER:93", "Percent"),   // lluminositat ECAM de dalt / de baix
            ("LIGHT POTENTIOMETER:83", "Percent"), ("LIGHT POTENTIOMETER:85", "Percent"), ("LIGHT POTENTIOMETER:76", "Percent"),   // FLOOD LT MAIN, INTEG LT, FLOOD LT PED
            ("TRANSPONDER CODE:1", "Bco16"),   // codi ATC
            ("L:A32NX_COCKPIT_DOOR_LOCKED", "Number"),
            // RUD TRIM com la pantalla del FBW (RTPI/rtpi.js): paraula ARINC del FAC 2 si el bit 13 de la seva paraula discreta 2
            // ho diu, si no la del FAC 1; en blanc sense DC 2 o amb la paraula en FAILURE WARNING; "T 88.8" amb ANN LT TEST
            ("L:A32NX_FAC_1_RUDDER_TRIM_POS", "Number"), ("L:A32NX_FAC_2_RUDDER_TRIM_POS", "Number"), ("L:A32NX_FAC_2_DISCRETE_WORD_2", "Number"),
            ("L:A32NX_ELEC_DC_2_BUS_IS_POWERED", "Number"), ("L:A32NX_OVHD_INTLT_ANN", "Number"),
            ("L:A32NX_GRAVITYGEAR_ROTATIONS", "Number"), ("L:A32NX_GRAVITYGEAR_TURNED", "Number"),   // GRAVITY GEAR (voltes, manovella fora)
        };

        // lectura: pantalla + llums + selectors + variables de simulació, tot en un sol bloc de nombres
        const int MsfsA320ReadCount = 49 + 32 + 23 + 20;

        /// <summary>Paraula ARINC 429 del FBW (LVAR = SSM × 2^32 + bits del float32) → (SSM, valor).</summary>
        static (int ssm, float val) FbwArinc(double raw)
        {
            if (!(raw >= 0) || raw >= 17179869184.0) return (0, 0);
            long w = (long)raw;
            return ((int)((w >> 32) & 3), BitConverter.Int32BitsToSingle((int)(uint)(w & 0xFFFFFFFF)));
        }

        /// <summary>Text de la pantalla del RUD TRIM del FBW (rtpi.js): positiu = L.</summary>
        static string FbwRudText(double fac1, double fac2, double disc2, bool dc2, bool annTest)
        {
            if (!dc2) return "";
            var (ds, dv) = FbwArinc(disc2);
            bool useFac2 = ds == 3 && (((long)Math.Round(dv) >> 12) & 1) == 1;
            var (ssm, val) = FbwArinc(useFac2 ? fac2 : fac1);
            if (ssm == 0) return "";
            if (annTest) return "T88.8";
            return (val >= 0 ? "L" : "R") + Math.Abs(val).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).PadLeft(4);   // (el FBW posa L també a zero)
        }

        /// <summary>
        /// DATE del rellotge al FBW: el FBW canvia entre hora i data a cada ordre i no té cap LVAR que ho digui. L'app envia
        /// l'ordre en prémer i en deixar anar (la data només es veu mentre es manté premut) i mostra ella mateixa la data.
        /// </summary>
        private bool _msDateHeld;
        private (int secs, int month, int day, int year) _msZulu;
        private string MsUtcText() => _msDateHeld
            ? $"{_msZulu.month:00}:{_msZulu.day:00}:{_msZulu.year % 100:00}"
            : $"{_msZulu.secs / 3600:00}:{_msZulu.secs / 60 % 60:00}:{_msZulu.secs % 60:00}";

        /// <summary>Configuració de l'eix del FBW: reversa a l'eix i rang (baix, alt) de cada detent (REV, REV IDLE, IDLE, CL, FLX, TOGA).</summary>
        private bool _fbwRevOnAxis = true;
        private readonly (double lo, double hi)[] _fbwRange =
            { (-1, -0.95), (-0.85, -0.75), (-0.55, -0.45), (-0.05, 0.05), (0.45, 0.55), (0.95, 1) };
        /// <summary>TLA (graus) de cada detent del FBW, en el mateix ordre que _fbwRange.</summary>
        static readonly double[] FbwDetTla = { -20, -6, 0, 25, 35, 45 };

        /// <summary>
        /// Posició de l'app (-1 … 1) → valor de l'eix del FBW (-1 … 1) segons la configuració de l'EFB: a un detent,
        /// el centre del seu rang; entre dos detents, interpolat entre la vora alta d'un i la baixa del següent.
        /// </summary>
        private double FbwAxisFor(float appPos)
        {
            double tla = FbwAppToTla(appPos);
            int first = _fbwRevOnAxis ? 0 : 2;        // sense reversa a l'eix, l'eix comença al ralentí
            if (tla <= FbwDetTla[first]) return Mid(first);
            for (int i = first; i < FbwDetTla.Length - 1; i++)
            {
                if (Math.Abs(tla - FbwDetTla[i]) < 0.3) return Mid(i);
                if (Math.Abs(tla - FbwDetTla[i + 1]) < 0.3) return Mid(i + 1);
                if (tla < FbwDetTla[i + 1])
                {
                    double t = (tla - FbwDetTla[i]) / (FbwDetTla[i + 1] - FbwDetTla[i]);
                    return _fbwRange[i].hi + t * (_fbwRange[i + 1].lo - _fbwRange[i].hi);
                }
            }
            return Mid(FbwDetTla.Length - 1);
            double Mid(int i) => (_fbwRange[i].lo + _fbwRange[i].hi) / 2;
        }
        private static double FbwAppToTla(float p)
        {
            if (p <= FbwApp[0]) return FbwTla[0];
            for (int i = 0; i < FbwApp.Length - 1; i++)
                if (p <= FbwApp[i + 1]) return FbwTla[i] + (p - FbwApp[i]) / (FbwApp[i + 1] - FbwApp[i]) * (FbwTla[i + 1] - FbwTla[i]);
            return FbwTla[^1];
        }

        /// <summary>
        /// Angle de la palanca del FlyByWire (TLA, graus: -20 REV FULL, 0 ralentí, 25 CL, 35 FLX MCT, 45 TO GA)
        /// ↔ posició del quadrant de l'app (-1, 0, 0,58, 0,8, 1), lineal entre detents.
        /// </summary>
        static readonly double[] FbwTla = { -20, 0, 25, 35, 45 };
        static readonly double[] FbwApp = { -1, 0, 0.58, 0.8, 1 };
        private static float FbwLeverPos(double tla)
        {
            if (tla <= FbwTla[0]) return -1f;
            for (int i = 0; i < FbwTla.Length - 1; i++)
                if (tla <= FbwTla[i + 1]) return (float)(FbwApp[i] + (tla - FbwTla[i]) / (FbwTla[i + 1] - FbwTla[i]) * (FbwApp[i + 1] - FbwApp[i]));
            return 1f;
        }
        private (float l, float r)? _msThr;
        private readonly Dictionary<(string id, bool upper), bool> _msLegends = new();   // tren, autofre, BRK FAN
        private (string chr, string utc, string et)? _msClock;                           // pantalles del rellotge
        private (float accu, float left, float right)? _msBrakes;                        // indicador triple (milers de PSI)
        private bool? _msGearDown;                                                       // palanca del tren
        private bool? _msGearAnimDown;                                                   // palanca 3D (amb marge del 5%)
        private (float pos, bool armed)? _msSpdBrk;                                      // SPEED BRAKE
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct A320GlareStruct
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MsfsA320ReadCount)]
            public double[] v;
        }

        // últim estat llegit (per aplicar-lo si el panell es crea després)
        private panelAIR1000.FcuState? _msFcu;
        private bool? _msAltStep;
        private readonly Dictionary<string, bool> _msLights = new();
        private readonly Dictionary<string, int> _msPos = new();
        private bool _msA320Data;   // ha arribat alguna lectura del glareshield del FlyByWire

        /// <summary>Registra esdeveniments, escriptures i la lectura del glareshield (es crida en connectar amb l'MSFS).</summary>
        private void RegisterMsfsA320Glareshield()
        {
            if (simconnect == null) return;
            for (int i = 0; i < MsfsA320Events.Length; i++)
                simconnect.MapClientEventToSimEvent((A320MsfsEvent)(7000 + i), MsfsA320Events[i].ev);
            // eix de gas de cada motor (palanques arrossegades a l'app)
            simconnect.MapClientEventToSimEvent(FbwThr1, "THROTTLE1_AXIS_SET_EX1");
            simconnect.MapClientEventToSimEvent(FbwThr2, "THROTTLE2_AXIS_SET_EX1");

            // una definició d'escriptura per a cada LVAR que es pot escriure
            var writeLvars = new List<string>();
            foreach (var w in MsfsA320Writes) if (!writeLvars.Contains(w.lvar)) writeLvars.Add(w.lvar);
            foreach (var p in MsfsA320Pos) if (!p.lvar.StartsWith("A:") && !writeLvars.Contains(p.lvar)) writeLvars.Add(p.lvar);
            _msWriteDefs.Clear();
            for (int i = 0; i < writeLvars.Count; i++)
            {
                var def = (DEFINITIONS)(MsfsA320WriteDefBase + i);
                simconnect.AddToDataDefinition(def, "L:" + writeLvars[i], "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                simconnect.RegisterDataDefineStruct<A320BaroUnitStruct>(def);
                _msWriteDefs[writeLvars[i]] = def;
            }

            // lectura (només quan canvia)
            var readDef = (DEFINITIONS)MsfsA320ReadDef;
            int n = 0;
            // (els comptadors del rellotge avancen a cada fotograma: només es reenvien quan canvien mig segon o més)
            // (pressions: només quan canvien 20 PSI o més)
            foreach (var name in MsfsA320Display) { simconnect.AddToDataDefinition(readDef, "L:" + name, "Number", SIMCONNECT_DATATYPE.FLOAT64, name.Contains("ELAPSED_TIME") ? 0.5f : name.Contains("_PRESS") ? 20f : 0f, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var l in MsfsA320Lights) { simconnect.AddToDataDefinition(readDef, "L:" + l.lvar, "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var p in MsfsA320Pos) { bool av = p.lvar.StartsWith("A:"); simconnect.AddToDataDefinition(readDef, av ? p.lvar[2..] : "L:" + p.lvar, av ? "Bool" : "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED); n++; }
            foreach (var (name, unit) in MsfsA320SimVars) { simconnect.AddToDataDefinition(readDef, name, unit, SIMCONNECT_DATATYPE.FLOAT64, name.Contains("ZULU") ? 0.5f : 0f, SimConnect.SIMCONNECT_UNUSED); n++; }
            if (n != MsfsA320ReadCount) throw new InvalidOperationException("A320 MSFS: el nombre de LVARs llegides no quadra amb MsfsA320ReadCount");
            simconnect.RegisterDataDefineStruct<A320GlareStruct>(readDef);
            simconnect.RequestDataOnSimObject((REQUESTS)MsfsA320ReadReq, readDef, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);

            // matrícula de l'avió (A320 de l'MSFS): variable estàndard ATC ID, un cop per segon. (2026-12-14) sense CHANGED: un de
            // cada quatre inicis es perdia l'única lectura i la placa quedava en blanc tot el vol
            var regDef = (DEFINITIONS)MsfsRegDef;
            simconnect.AddToDataDefinition(regDef, "ATC ID", null, SIMCONNECT_DATATYPE.STRING64, 0, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<MsfsRegStruct>(regDef);
            simconnect.RequestDataOnSimObject((REQUESTS)MsfsRegReq, regDef, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.SECOND, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 0, 0);

            RegisterMsfsRmp();
            RegisterMsfsAcp();
            RegisterFbwOvhd();   // overhead nou (Form1.A320FbwOvhd.cs)
            // (calibratge del trim, PROVISIONAL) candidates de la posició del trim de profunditat; cada canvi va al registre
            var trimDef = (DEFINITIONS)MsfsTrimDef;
            foreach (var (name, unit) in MsfsTrimCand) simconnect.AddToDataDefinition(trimDef, name, unit, SIMCONNECT_DATATYPE.FLOAT64, 0.001f, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<MsfsTrimStruct>(trimDef);
            simconnect.RequestDataOnSimObject((REQUESTS)MsfsTrimReq, trimDef, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        const uint MsfsTrimDef = 7111, MsfsTrimReq = 7111;
        static readonly (string name, string unit)[] MsfsTrimCand =
        {
            ("ELEVATOR TRIM POSITION", "degrees"), ("ELEVATOR TRIM PCT", "percent"),
            ("ELEVATOR TRIM INDICATOR", "position"), ("L:A32NX_HYD_TRIM_WHEEL_PERCENT", "Number")
        };
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct MsfsTrimStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public double[] v; }
        private readonly double?[] _msTrimRaw = new double?[4];
        private double? _msTrimLogged;
        // Trim demanat per les rodes de l'app (graus de l'indicador). Com la roda de la cabina 3D del FBW
        // (A32NX_Interior_Handling.xml): AXIS_ELEV_TRIM_SET amb la posició absoluta, repetit mentre cal; el FBW hi va
        // movent el trim de forma contínua (fi, sense passos). Posició de la roda (%) = (graus + 4) / 17,5 · 100,
        // valor = % / 100 · 2 · 16383 − 16383 (provat 2026-11-29).
        private float? _msTrimTarget;
        private double _msTrimBase, _msTrimNow = double.NaN;
        private DateTime _msTrimLastDelta, _msTrimLastSend;
        private void MsfsTrimStep()
        {
            if (_msTrimTarget is not float tg) { _msTrimTimer?.Stop(); return; }
            // arribat (i fa estona que el dit no demana res), o massa temps sense arribar-hi: s'acaba
            double since = (DateTime.UtcNow - _msTrimLastDelta).TotalSeconds;
            if ((since > 0.5 && !double.IsNaN(_msTrimNow) && Math.Abs(_msTrimNow - tg) < 0.004) || since > 6)
            { _msTrimTarget = null; _msTrimTimer?.Stop(); return; }
            if (_msTrimTimer == null)
            {
                _msTrimTimer = new System.Windows.Forms.Timer { Interval = 40 };
                _msTrimTimer.Tick += (s, a) => MsfsTrimStep();
            }
            if (!_msTrimTimer.Enabled) _msTrimTimer.Start();
            // l'RPN genèric és una sola «bústia» que el simulador llegeix un cop per fotograma: com a molt un cada 35 ms
            if ((DateTime.UtcNow - _msTrimLastSend).TotalMilliseconds < 35) return;
            _msTrimLastSend = DateTime.UtcNow;
            // el FBW s'hi acosta lentament (~2 s per arribar-hi): se li demana una mica més enllà, en proporció al que encara
            // falta (×3), i hi arriba en ~0,2 s sense passar-se (provat 2026-11-29: sobrepassa 0,0003°)
            double cmd = double.IsNaN(_msTrimNow) ? tg : Math.Clamp(tg + 3.0 * (tg - _msTrimNow), tg - 0.5, tg + 0.5);
            double pct = (cmd + 4.0) / 17.5 * 100.0;
            int raw = (int)Math.Round(Math.Clamp(pct, 0, 100) / 100.0 * 16383 * 2 - 16383);
            SendGenericRpn($"{raw} (>K:AXIS_ELEV_TRIM_SET)");
        }
        private System.Windows.Forms.Timer? _msTrimTimer;
        private void OnMsfsTrim(double[] v)
        {
            // (només ELEVATOR TRIM POSITION, que és el valor de l'indicador al FBW; canvis de menys de 0,001° no compten:
            // l'AP mou el trim a passets de ~0,0001° per fotograma i la roda gira 180° per grau, amb 0,01° feia salts de 1,8°)
            if (v.Length == 0) return;
            _msTrimNow = v[0];
            if (_msTrimRaw[0] is double o && Math.Abs(o - v[0]) < 0.001) return;
            _msTrimRaw[0] = v[0];
            if (IsA320FBW()) _a320Overhead?.SetTrim((float)v[0]);
        }

        // ── RMP del FBW (rmp.js i A32NX_Interior_RMP.xml del FBW instal·lat, 2026-12-01) ──
        //  Mode triat L:A32NX_RMP_<L|R>_SELECTED_MODE: 1 VHF1, 2 VHF2, 3 VHF3, 4 HF1, 5 HF2, 11 AM, 6 VOR, 7 ILS, 8 GLS, 9 MLS,
        //  10 ADF; NAV: L:A32NX_RMP_<s>_NAV_BUTTON_SELECTED; interruptor L:A32NX_RMP_<s>_TOGGLE_SWITCH.
        //  Freqüències (Hz) en mode VHF n: activa = A:COM ACTIVE FREQUENCY:n; en espera = A:COM STANDBY FREQUENCY:n si és la
        //  ràdio pròpia del costat (L amb VHF1, R amb VHF2), si no L:A32NX_RMP_<s>_VHFn_STANDBY_FREQUENCY.
        //  Ordres: H:A32NX_RMP_<s>_<TECLA>_BUTTON_PRESSED, _TRANSFER_BUTTON_PRESSED, _OUTER/INNER_KNOB_TURNED_(ANTI)CLOCKWISE,
        //  _TOGGLE_SWITCH (commuta). (Tecles de l'app ILS / MLS = LS / GLS → ILS / GLS del FBW.)
        const uint MsfsRmpDef = 7112, MsfsRmpReq = 7112;
        static readonly (string name, string unit)[] MsfsRmpReads =
        {
            ("L:A32NX_RMP_L_SELECTED_MODE", "Number"), ("L:A32NX_RMP_L_NAV_BUTTON_SELECTED", "Number"), ("L:A32NX_RMP_L_TOGGLE_SWITCH", "Number"),
            ("L:A32NX_RMP_R_SELECTED_MODE", "Number"), ("L:A32NX_RMP_R_NAV_BUTTON_SELECTED", "Number"), ("L:A32NX_RMP_R_TOGGLE_SWITCH", "Number"),
            ("COM ACTIVE FREQUENCY:1", "Hz"), ("COM ACTIVE FREQUENCY:2", "Hz"), ("COM ACTIVE FREQUENCY:3", "Hz"),
            ("COM STANDBY FREQUENCY:1", "Hz"), ("COM STANDBY FREQUENCY:2", "Hz"),
            ("L:A32NX_RMP_L_VHF2_STANDBY_FREQUENCY", "Number"), ("L:A32NX_RMP_L_VHF3_STANDBY_FREQUENCY", "Number"),
            ("L:A32NX_RMP_R_VHF1_STANDBY_FREQUENCY", "Number"), ("L:A32NX_RMP_R_VHF3_STANDBY_FREQUENCY", "Number"),
            ("L:XMLVAR_RMP_L_NavLockOff", "Number"), ("L:XMLVAR_RMP_R_NavLockOff", "Number"),   // tapa del NAV (1 = oberta)
            // freqüències desades dels modes de navegació (actives i en espera de VOR, ILS i ADF), primer L i després R
            ("L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_VOR", "Number"), ("L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_ILS", "Number"), ("L:A32NX_RMP_L_SAVED_ACTIVE_FREQUENCY_ADF", "Number"),
            ("L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_VOR", "Number"), ("L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_ILS", "Number"), ("L:A32NX_RMP_L_SAVED_STANDBY_FREQUENCY_ADF", "Number"),
            ("L:A32NX_RMP_R_SAVED_ACTIVE_FREQUENCY_VOR", "Number"), ("L:A32NX_RMP_R_SAVED_ACTIVE_FREQUENCY_ILS", "Number"), ("L:A32NX_RMP_R_SAVED_ACTIVE_FREQUENCY_ADF", "Number"),
            ("L:A32NX_RMP_R_SAVED_STANDBY_FREQUENCY_VOR", "Number"), ("L:A32NX_RMP_R_SAVED_STANDBY_FREQUENCY_ILS", "Number"), ("L:A32NX_RMP_R_SAVED_STANDBY_FREQUENCY_ADF", "Number"),
            // 29-30 corrent de cada RMP (rmp.js: L = DC ESS, R = DC 2). Sense corrent la pantalla del FBW es desmunta i, en
            // tornar, surt a la vista VHF: l'app ho ha de seguir igual
            ("L:A32NX_ELEC_DC_ESS_BUS_IS_POWERED", "Number"), ("L:A32NX_ELEC_DC_2_BUS_IS_POWERED", "Number"),
            // 31 tapa de l'EMER CANC (1 = oberta): variable de l'app, hi copia l'estat FbwPollCover
            ("L:" + FbwCoverVar, "Number"),
            // 32-38 (Pere 2026-12-15) mode curs de l'RMP (rmp.js, NavRadioPanel): cursos desats VOR / ILS (L i després R) i on els
            // envia el segon ↔ (VOR: NAV OBS 1 / 2; ILS: L:A32NX_FM_LS_COURSE)
            ("L:A32NX_RMP_L_SAVED_COURSE_VOR", "Number"), ("L:A32NX_RMP_L_SAVED_COURSE_ILS", "Number"),
            ("L:A32NX_RMP_R_SAVED_COURSE_VOR", "Number"), ("L:A32NX_RMP_R_SAVED_COURSE_ILS", "Number"),
            ("NAV OBS:1", "Degrees"), ("NAV OBS:2", "Degrees"), ("L:A32NX_FM_LS_COURSE", "Number"),
        };
        // (Pere 2026-12-14) tapa de l'EMER CANC del FBW (A32NX_ECP.xml, igual a l'MSFS 2020 i al 2024): l'estat només és a
        // l'esdeveniment B:, que SimConnect no llegeix; l'app el fa copiar 4 cops per segon a una variable L: pròpia
        const string FbwCover = "B:A32NX_PED_ECP_EMER_CANCEL_COVER", FbwCoverVar = "PANELAIR_FBW_EMERCANC_COVER";
        private System.Windows.Forms.Timer? _fbCoverTimer;
        private void FbwPollCover()
        {
            if (simconnect != null && _a320Active && IsA320FBW() && (_xp == null || !_xp.A320Loaded))
                SendGenericRpn($"({FbwCover}, Bool) (>L:{FbwCoverVar})");
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct MsfsRmpStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 39)] public double[] v; }
        private double[]? _msRmp;
        // (com el FBW) la vista de navegació només s'activa quan es tria VOR / ILS / GLS / MLS / ADF amb l'RMP engegat; en
        // apagar-lo i tornar-lo a engegar torna a la vista VHF amb el mode de navegació desat, i mostra "dAtA" a les dues pantalles
        private readonly bool[] _msRmpNavView = new bool[2];
        private readonly int[] _msRmpPrevMode = { -1, -1 };
        private readonly bool[] _msRmpPrevOn = new bool[2];
        // (Pere 2026-12-15) mode curs de l'STBY (C-xxx), estat intern de rmp.js: l'app el segueix amb els seus ↔ i amb el que
        // canvien els ↔ de la cabina 3D (activa = espera, curs enviat, espera nova). Últims valors vistos per detectar-ho.
        private readonly bool[] _msRmpCourse = new bool[2];
        private readonly double[,] _msRmpLast = { { double.NaN, double.NaN, double.NaN, double.NaN }, { double.NaN, double.NaN, double.NaN, double.NaN } };
        /// <summary>Tecles de l'app → nom del FBW i mode (0 = sense llum de mode).</summary>
        static readonly (string key, string fbw, int mode)[] MsfsRmpKeys =
        {
            ("VHF1", "VHF1", 1), ("VHF2", "VHF2", 2), ("VHF3", "VHF3", 3), ("HF1", "HF1", 4), ("HF2", "HF2", 5), ("AM", "AM", 11),
            // (al FBW la fila és NAV VOR ILS GLS MLS ADF: les dues últimes tecles de l'app diuen MLS i ADF)
            ("VOR", "VOR", 6), ("ILS", "ILS", 7), ("MLS", "GLS", 8), ("ADF", "MLS", 9), ("NAV", "NAV", -1), ("BFO", "ADF", 10),
            ("LOAD", "LOAD", 32),
        };

        private void RegisterMsfsRmp()
        {
            if (simconnect == null) return;
            var def = (DEFINITIONS)MsfsRmpDef;
            foreach (var (name, unit) in MsfsRmpReads) simconnect.AddToDataDefinition(def, name, unit, SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            simconnect.RegisterDataDefineStruct<MsfsRmpStruct>(def);
            if (_fbCoverTimer == null)
            {
                _fbCoverTimer = new System.Windows.Forms.Timer { Interval = 250 };
                _fbCoverTimer.Tick += (s, e) => FbwPollCover();
                _fbCoverTimer.Start();
            }
            simconnect.RequestDataOnSimObject((REQUESTS)MsfsRmpReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        private void OnMsfsRmp(double[] v) { _msRmp = v; ApplyMsfsRmp(); }

        // ── ACP del FBW (AirlinerCommon.xml, FBW_AIRLINER_Audio_Panel_Template): ACP1 = ID 1 / costat L, ACP2 = ID 2 / R.
        //    VHF: L:XMLVAR_COM_<id>_Volume_VHF_<L|C|R> (0 … 1) i L:XMLVAR_COM_<id>_VHF_<L|C|R>_Switch_Down (1 = estirat);
        //    navegació: L:XMLVAR_NAV_<costat>_<VOR1|VOR2|MKR|ILS|MLS|ADF1|ADF2>_Volume i _Switch_Down. (HF, INT, CAB i PA:
        //    el FBW no en té.) ──
        static readonly (string app, string vol, string sw)[] MsfsAcpKnobs =
        {
            ("VHF1", "XMLVAR_COM_#_Volume_VHF_L", "XMLVAR_COM_#_VHF_L_Switch_Down"),
            ("VHF2", "XMLVAR_COM_#_Volume_VHF_C", "XMLVAR_COM_#_VHF_C_Switch_Down"),
            ("VHF3", "XMLVAR_COM_#_Volume_VHF_R", "XMLVAR_COM_#_VHF_R_Switch_Down"),
            ("VOR1", "XMLVAR_NAV_$_VOR1_Volume", "XMLVAR_NAV_$_VOR1_Switch_Down"),
            ("VOR2", "XMLVAR_NAV_$_VOR2_Volume", "XMLVAR_NAV_$_VOR2_Switch_Down"),
            ("MKR", "XMLVAR_NAV_$_MKR_Volume", "XMLVAR_NAV_$_MKR_Switch_Down"),
            ("ILS", "XMLVAR_NAV_$_ILS_Volume", "XMLVAR_NAV_$_ILS_Switch_Down"),
            ("X5", "XMLVAR_NAV_$_MLS_Volume", "XMLVAR_NAV_$_MLS_Switch_Down"),
            ("ADF1", "XMLVAR_NAV_$_ADF1_Volume", "XMLVAR_NAV_$_ADF1_Switch_Down"),
            ("ADF2", "XMLVAR_NAV_$_ADF2_Volume", "XMLVAR_NAV_$_ADF2_Switch_Down"),
        };
        static string MsfsAcpVar(string pat, int u) => pat.Replace("#", (u + 1).ToString()).Replace("$", u == 0 ? "L" : "R");
        const uint MsfsAcpDef = 7113, MsfsAcpReq = 7113;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct MsfsAcpStruct { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2 * 10 * 2 + 4)] public double[] v; }
        private double[]? _msAcp;

        private void RegisterMsfsAcp()
        {
            if (simconnect == null) return;
            var def = (DEFINITIONS)MsfsAcpDef;
            for (int u = 0; u < 2; u++)
                foreach (var (_, vol, sw) in MsfsAcpKnobs)
                {
                    simconnect.AddToDataDefinition(def, "L:" + MsfsAcpVar(vol, u), "Number", SIMCONNECT_DATATYPE.FLOAT64, 0.01f, SimConnect.SIMCONNECT_UNUSED);
                    simconnect.AddToDataDefinition(def, "L:" + MsfsAcpVar(sw, u), "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                }
            // tecla de transmissió triada (0 VHF1, 1 VHF2, 2 VHF3, 4 cap) i VOICE, de cada ACP
            for (int u = 0; u < 2; u++)
            {
                simconnect.AddToDataDefinition(def, $"L:XMLVAR_COM_PANEL{u + 1}_Transmit_Channel", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
                simconnect.AddToDataDefinition(def, $"L:XMLVAR_NAV_{(u == 0 ? "L" : "R")}_VOICE_Switch_Down", "Number", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            }
            simconnect.RegisterDataDefineStruct<MsfsAcpStruct>(def);
            simconnect.RequestDataOnSimObject((REQUESTS)MsfsAcpReq, def, SimConnect.SIMCONNECT_OBJECT_ID_USER,
                SIMCONNECT_PERIOD.VISUAL_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.CHANGED, 0, 0, 0);
        }

        private string? _msXpdr;   // codi ATC llegit del FBW
        private string? _msRud;    // pantalla del RUD TRIM
        private int? _msGrav;      // manovella del GRAVITY GEAR (fora ? 1000 : 0) + voltes × 100
        private float? _msGravSent; // (darreres voltes enviades des de l'app)
        private System.Windows.Forms.Timer? _msRudTimer; private int _msRudDir, _msRudSent;
        private readonly System.Diagnostics.Stopwatch _msRudClock = new();

        private void OnMsfsAcp(double[] v) { _msAcp = v; ApplyMsfsAcp(); }

        private void ApplyMsfsAcp()
        {
            var ov = _a320Overhead;
            if (ov == null || _msAcp is not double[] v || !IsA320FBW() || (_xp != null && _xp.A320Loaded)) return;
            int k = 0;
            for (int u = 0; u < 2; u++)
                foreach (var (app, _, _) in MsfsAcpKnobs)
                {
                    string id = $"PED_ACP{u + 1}_VOL_{app}";
                    ov.SetPosition(id + "#VOL", (int)Math.Round(Math.Clamp(v[k++], 0, 1) * panelAIR1000.OhAcpVol.Steps));
                    ov.SetPosition(id, v[k++] > 0.5 ? 1 : 0);
                }
            for (int u = 0; u < 2; u++)
            {
                string p = $"PED_ACP{u + 1}";
                k++;   // (tecla de transmissió: els llums CALL els porta FbwMain, amb el corrent de cada VHF)
                ov.SetLight(p + "_VOICE", v[k++] > 0.5);
                // (Pere 2026-12-15) INT / RAD: al FBW no fa res i la palanca del VC és sempre a RAD; l'app igual
                ov.SetPosition(p + "_INT_RAD", 2);
            }
        }

        /// <summary>Ordre d'un rotatiu de l'ACP cap al FBW. true si l'ha gestionada.</summary>
        private bool TrySendMsfsAcp(string id, string cmd)
        {
            // tecles de l'ACP (AirlinerCommon.xml del FBW): transmissió VHF1–3 i VOICE (la resta, el FBW no en té)
            if (id.StartsWith("PED_ACP") && id.Length > 9 && cmd == "PUSH")
            {
                int au = id[7] == '1' ? 0 : 1, aid = au + 1;
                string key = id[9..];
                int t = key switch { "CALL_VHF1" => 0, "CALL_VHF2" => 1, "CALL_VHF3" => 2, _ => -1 };
                if (t >= 0)
                {
                    // com la cabina 3D: tornar a prémer la tecla triada la deixa sense (4); i el transmissor del pilot / copilot
                    string ch = $"L:XMLVAR_COM_PANEL{aid}_Transmit_Channel";
                    string tx = aid == 1 ? "PILOT" : "COPILOT";
                    SendGenericRpn($"({FbVhfBus(t)}) ({FbRmpOn(aid)}) and if{{ {t} ({ch}) == if{{ 4 (>{ch}) }} els{{ {t} (>{ch}) }} " +
                                   $"(A:{tx} TRANSMITTER TYPE, Enum) {t} == if{{ 4 (>K:{tx}_TRANSMITTER_SET) }} els{{ {t} (>K:{tx}_TRANSMITTER_SET) }} }}");
                    return true;
                }
                if (key == "VOICE")
                {
                    string s = au == 0 ? "L" : "R";
                    SendGenericRpn($"(L:XMLVAR_NAV_{s}_VOICE_Switch_Down) ! (>L:XMLVAR_NAV_{s}_VOICE_Switch_Down) " +
                                   "(L:XMLVAR_NAV_L_VOICE_Switch_Down) (L:XMLVAR_NAV_R_VOICE_Switch_Down) or (>L:XMLVAR_NAV_VOICE_Switch_Down)");
                    return true;
                }
                if (!key.StartsWith("VOL_")) return true;   // (HF, INT, CAB, PA, RESET: el FBW no en té)
            }
            if (id.StartsWith("PED_ACP") && id.EndsWith("_INT_RAD")) return true;
            if (!id.StartsWith("PED_ACP") || id.Length < 13 || !id[8..].StartsWith("_VOL_")) return false;
            int u = id[7] == '1' ? 0 : 1;
            string app = id[13..];
            foreach (var (a, vol, sw) in MsfsAcpKnobs)
                if (a == app)
                {
                    int vhf = app switch { "VHF1" => 0, "VHF2" => 1, "VHF3" => 2, _ => -1 };
                    if ((cmd == "ON" || cmd == "OFF") && vhf >= 0)
                    {
                        // com la cabina 3D: només amb corrent, i posa la ràdio en recepció si algun dels dos ACP la té oberta
                        char c = "LCR"[vhf];
                        SendGenericRpn($"({FbVhfBus(vhf)}) ({FbRmpOn(u + 1)}) and if{{ {(cmd == "ON" ? 1 : 0)} (>L:{MsfsAcpVar(sw, u)}) " +
                                       $"(L:XMLVAR_COM_1_VHF_{c}_Switch_Down) (L:XMLVAR_COM_2_VHF_{c}_Switch_Down) or (>K:COM{vhf + 1}_RECEIVE_SELECT) }}");
                    }
                    else if (cmd == "ON" || cmd == "OFF") SendGenericRpn($"{(cmd == "ON" ? 1 : 0)} (>L:{MsfsAcpVar(sw, u)})");
                    else if (cmd.StartsWith("VOL:") && int.TryParse(cmd.AsSpan(4), out int n))
                        SendGenericRpn($"{(Math.Clamp(n, 0, panelAIR1000.OhAcpVol.Steps) / (double)panelAIR1000.OhAcpVol.Steps).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} (>L:{MsfsAcpVar(vol, u)})");
                    return true;
                }
            return true;   // (HF, INT, CAB, PA: el FBW no en té)
        }

        private void ApplyMsfsRmp()
        {
            var ov = _a320Overhead;
            if (ov == null || _msRmp is not double[] v || !IsA320FBW()) return;
            // (com el FBW: una freqüència VHF de 0 vol dir que la ràdio fa servir dades → "data")
            static string Freq(double hz) { long k = (long)Math.Round(hz / 1000.0); return k <= 0 ? "dAtA" : $"{k / 1000}.{k % 1000:000}"; }
            static string NavF(double hz, bool adf) { if (hz <= 0) return ""; if (adf) { double kh = hz / 1000.0; return kh.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); } long k = (long)Math.Round(hz / 1000.0); return $"{k / 1000}.{k % 1000:000}"; }
            int modeL = (int)Math.Round(v[0]), modeR = (int)Math.Round(v[3]);
            for (int u = 0; u < 2; u++)
            {
                string p = "PED_RMP" + (u + 1), s = u == 0 ? "L" : "R";
                int mode = u == 0 ? modeL : modeR; bool nav = v[u * 3 + 1] > 0.5, sw = v[u * 3 + 2] > 0.5;
                bool on = sw && v.Length > 30 && v[29 + u] > 0.5;   // pantalla i llums: interruptor ON i corrent (com el FBW)
                ov.SetPosition(p + "_ON_OFF", sw ? 0 : 1);   // app 0 = ON (amunt)
                ov.SetPosition(p + "_NAV_GUARD", v[15 + u] > 0.5 ? 1 : 0);   // tapa del NAV
                ov.SetKeyHidden(p + "_LOAD", false);                        // LOAD: només el FBW
                ov.SetKeyHidden("PED_ECP_EMERCANC_GUARD", false);           // (tapa de l'EMER CANC: el FBW en té)
                ov.SetPosition("PED_ECP_EMERCANC_GUARD", v.Length > 31 && v[31] > 0.5 ? 1 : 0);
                ov.SetWxV2(false);                                           // (WXR de l'app: el del v2 només amb el v2)
                ov.SetIsisV2(null);                                              // (ISIS pintada per l'app: només amb el v2)
                ov.ClearAcpLitSim();                                            // (LED dels rotatius de l'ACP: els del v2 no es queden)
                ov.SetKeyLabel(p + "_ADF", "MLS"); ov.SetKeyLabel(p + "_BFO", "ADF");   // rètols del FBW
                ov.SetKeyLabel(p + "_ILS", "LS"); ov.SetKeyLabel(p + "_MLS", "GLS");    // (el ToLiss hi posa ILS / MLS)
                string act = "", sby = "";
                if (on && mode >= 1 && mode <= 3)
                {
                    act = Freq(v[6 + mode - 1]);
                    bool own = (s == "L" && mode == 1) || (s == "R" && mode == 2);
                    double sb = own ? v[9 + mode - 1]
                        : s == "L" ? (mode == 2 ? v[11] : v[12])
                        : (mode == 1 ? v[13] : v[14]);
                    sby = Freq(sb);
                }
                // modes de navegació (amb NAV): VOR, ILS i ADF, les seves freqüències desades; GLS i MLS, "808.080" (com el FBW)
                if (!on || (mode >= 1 && mode <= 3)) { _msRmpNavView[u] = false; _msRmpCourse[u] = false; }
                else if (_msRmpPrevOn[u] && mode != _msRmpPrevMode[u] && mode >= 6 && mode <= 10) _msRmpNavView[u] = true;
                // (Pere 2026-12-15) primera lectura (app acabada d'obrir): la vista de navegació del FBW no és en cap variable; amb un
                // mode de navegació triat és el que gairebé sempre hi ha (la vista "dAtA" només surt en tornar a engegar l'RMP)
                else if (_msRmpPrevMode[u] < 0 && on && mode >= 6 && mode <= 10) _msRmpNavView[u] = true;
                _msRmpPrevMode[u] = mode; _msRmpPrevOn[u] = on;
                if (on && mode >= 6 && mode <= 10 && !_msRmpNavView[u]) act = sby = "dAtA";
                else if (on && mode >= 6 && mode <= 10)
                {
                    if (mode == 8 || mode == 9) act = sby = "808.080";
                    else
                    {
                        int ix = mode == 6 ? 0 : mode == 7 ? 1 : 2, b = 17 + u * 6; act = NavF(v[b + ix], mode == 10); sby = NavF(v[b + 3 + ix], mode == 10);
                        // mode curs (C-xxx a l'STBY; tampoc és en cap variable): el primer ↔ posa l'activa igual que la d'espera i
                        // passa a curs; el segon envia el curs (VOR: NAV OBS del costat, ILS: curs del LS) i torna a freqüència;
                        // canviar la freqüència d'espera també hi torna
                        if (mode != 10 && v.Length > 38)
                        {
                            double a = v[b + ix], st = v[b + 3 + ix], crs = v[32 + u * 2 + ix], sent = mode == 6 ? v[36 + u] : v[38];
                            bool same = a > 0 && Math.Abs(a - st) < 1, sentOk = Math.Abs(Math.Round(crs) - Math.Round(sent)) % 360 == 0;
                            double la = _msRmpLast[u, 0], ls = _msRmpLast[u, 1], lc = _msRmpLast[u, 2], lm = _msRmpLast[u, 3];
                            if (double.IsNaN(lm)) _msRmpCourse[u] = false;                                        // (app acabada d'obrir: com el FBW en muntar-se)
                            else if (lm != mode) _msRmpCourse[u] = false;                                        // VOR ↔ ILS: rmp.js torna a freqüència
                            else if (Math.Abs(st - ls) >= 1) _msRmpCourse[u] = false;                           // espera nova
                            else if (Math.Abs(a - la) >= 1 && same) _msRmpCourse[u] = true;                     // ↔ amb freqüències diferents
                            else if (Math.Abs(sent - lc) >= 0.5 && sentOk) _msRmpCourse[u] = false;             // ↔ que ha enviat el curs
                            _msRmpLast[u, 0] = a; _msRmpLast[u, 1] = st; _msRmpLast[u, 2] = sent; _msRmpLast[u, 3] = mode;
                            if (_msRmpCourse[u]) sby = $"C-{(int)Math.Round(Math.Abs(crs)) % 1000:000}";
                        }
                    }
                }
                bool t8 = on && _fbTest;   // prova de llums: pantalles a 8 i tots els llums
                if (t8) act = sby = "8.8.8.8.8.8.";
                ov.SetDisplay(p + "_ACTIVE", act);
                ov.SetDisplay(p + "_STBY", sby);
                foreach (var (key, _, m) in MsfsRmpKeys)
                    ov.SetLight(p + "_" + key, t8 || on && (m == -1 ? nav : m > 0 && mode == m));
                // SEL (com el FBW): la ràdio d'aquest RMP es fa servir des de l'altre, o aquest fa servir la de l'altre o la VHF3
                bool sel = u == 0 ? (modeL == 2 || modeL == 3 || modeR == 1) : (modeR == 1 || modeR == 3 || modeL == 2);
                ov.SetLight(p + "_SEL", t8 || on && sel);
            }
        }

        /// <summary>Ordre de l'RMP cap al FBW. Retorna true si l'ha gestionada.</summary>
        private bool TrySendMsfsRmp(string id, string cmd)
        {
            if (!id.StartsWith("PED_RMP")) return false;
            string side = id.StartsWith("PED_RMP1") ? "L" : "R", key = id.Length > 9 ? id[9..] : "", h = $"A32NX_RMP_{side}_";
            if (key == "TUNING_KNOB")
            {
                string part = cmd.EndsWith("_FINE") ? "INNER" : "OUTER", dir = cmd.StartsWith("INC") ? "CLOCKWISE" : "ANTICLOCKWISE";
                SendGenericRpn($"(>H:{h}{part}_KNOB_TURNED_{dir})");
                return true;
            }
            if (key == "XFER" && cmd == "PUSH")
            {
                SendGenericRpn($"(>H:{h}TRANSFER_BUTTON_PRESSED)");
                // (rmp.js) en vista VOR / ILS, el ↔ alterna freqüència ↔ curs; si no canvia cap variable (curs ja enviat, activa ja
                // igual que la d'espera) l'app només ho sap perquè l'ha premut ella
                int su = side == "L" ? 0 : 1;
                if (_msRmp is double[] rv && _msRmpNavView[su] && (int)Math.Round(rv[su * 3]) is 6 or 7) { _msRmpCourse[su] = !_msRmpCourse[su]; ApplyMsfsRmp(); }
                return true;
            }
            if (key == "ON_OFF" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int pp))
            {
                // app 0 = ON: l'interruptor del FBW commuta; només si no és ja on toca
                // (com la cabina 3D: es posa la variable i s'envia l'esdeveniment)
                int want = pp == 0 ? 1 : 0;
                SendGenericRpn($"(L:A32NX_RMP_{side}_TOGGLE_SWITCH, bool) {want} != if{{ {want} (>L:A32NX_RMP_{side}_TOGGLE_SWITCH) (>H:{h}TOGGLE_SWITCH) }}");
                return true;
            }
            if (cmd == "PUSH")
                foreach (var (k, fbw, _) in MsfsRmpKeys)
                    if (k == key)
                    {
                        SendGenericRpn($"(>H:{h}{fbw}_BUTTON_PRESSED)");
                        // tecla de navegació premuda a l'app amb NAV triat i l'RMP engegat: el FBW passa a la vista de navegació
                        // encara que el mode ja fos aquest (la cabina 3D no ho publica enlloc: ho sabem perquè l'ha premut l'app)
                        int su = side == "L" ? 0 : 1;
                        if (fbw is "VOR" or "ILS" or "GLS" or "MLS" or "ADF" && _msRmp is double[] rv && rv[su * 3 + 1] > 0.5 && rv[su * 3 + 2] > 0.5)
                        { _msRmpNavView[su] = true; ApplyMsfsRmp(); }
                        return true;
                    }
            if (key == "NAV_GUARD") { SendGenericRpn($"{(cmd == "OPEN" ? 1 : 0)} (>L:XMLVAR_RMP_{side}_NavLockOff)"); return true; }
            return false;
        }

        const uint MsfsRegDef = 7110, MsfsRegReq = 7110;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
        struct MsfsRegStruct { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string id; }
        private string? _msReg;   // matrícula llegida de l'MSFS

        /// <summary>Matrícula llegida de l'MSFS: es posa a la placa si l'A320 és de l'MSFS (no si hi ha el ToLiss).</summary>
        private void OnMsfsReg(string reg)
        {
            _msReg = reg.Trim();
            if (IsA320Msfs() && (_xp == null || !_xp.A320Loaded)) _a320Overhead?.SetRegistration(_msReg);
        }
        private readonly Dictionary<string, DEFINITIONS> _msWriteDefs = new();

        /// <summary>Ordre del panell cap al FlyByWire. Retorna true si l'ha gestionada.</summary>
        private bool TrySendMsfsA320(string id, string cmd)
        {
            if (simconnect == null || !IsA320FBW()) return false;
            if (TrySendMsfsRmp(id, cmd)) return true;
            if (TrySendMsfsAcp(id, cmd)) return true;
            if (TrySendFbwOvhd(id, cmd)) return true;   // overhead nou (Form1.A320FbwOvhd.cs)
            if (id == "PED_ECP_EMERCANC_GUARD")   // tapa de l'EMER CANC (i es torna a llegir de seguida)
            {
                if (cmd is "OPEN" or "CLOSE")
                {
                    SendGenericRpn($"{(cmd == "OPEN" ? 1 : 0)} (>{FbwCover}_Set)");
                    Task.Delay(80).ContinueWith(_ => { try { BeginInvoke(new Action(FbwPollCover)); } catch { } });
                }
                return true;
            }
            // ATC: tecles del codi (H:A320_Neo_ATC_BTN_x, com la cabina 3D) i IDENT
            if (cmd == "PUSH" && id.StartsWith("PED_ATC_KEY_")) { SendGenericRpn($"(>H:A320_Neo_ATC_BTN_{id[12..]})"); FbwAtcKey(id[12..]); return true; }
            if (cmd == "PUSH" && id == "PED_ATC_IDENT") { SendGenericRpn("0 (>K:XPNDR_IDENT_ON)"); return true; }
            // porta de la cabina (A32NX_SWITCH_DOORPANEL_LOCK): UNLOCK obre, LOCK tanca; VIDEO es canvia
            if (id == "PED_COCKPIT_DOOR_SW" && cmd.StartsWith("POS:")) { if (cmd == "POS:0") SendGenericRpn("0 (>L:A32NX_COCKPIT_DOOR_LOCKED)"); else if (cmd == "POS:2") SendGenericRpn("1 (>L:A32NX_COCKPIT_DOOR_LOCKED)"); return true; }
            if (id == "PED_COCKPIT_DOOR_VIDEO" && cmd == "PUSH") { SendGenericRpn("(L:PUSH_DOORPANEL_VIDEO) ! (>L:PUSH_DOORPANEL_VIDEO)"); return true; }
            // RUD TRIM (FBW_HANDLING_Knob_RudderTrim_Template): mentre és a L / R, RUDDER_TRIM_LEFT / RIGHT repetit; RESET
            if (id == "PED_RUD_TRIM" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int rp))
            {
                _msRudDir = rp == 0 ? -1 : rp == 2 ? 1 : 0;
                SendGenericRpn($"{Math.Clamp(rp, 0, 2)} (>L:XMLVAR_RudderTrim)");
                // un toc = 0,1° (Pere 2026-12-04: amb dos esdeveniments sortien 0,3–0,4°): un sol esdeveniment; mantenint-lo,
                // de 0,5 s a 2 s un cada 250 ms i després de pressa, un cada 60 ms
                if (_msRudTimer == null)
                {
                    _msRudTimer = new System.Windows.Forms.Timer { Interval = 60 };
                    _msRudTimer.Tick += (s, a) =>
                    {
                        if (_msRudDir == 0) { _msRudTimer!.Stop(); return; }
                        long ms = _msRudClock.ElapsedMilliseconds;
                        if (ms < 500) return;
                        if (ms < 2000) { if (ms < 500 + 250L * (_msRudSent - 1)) return; }
                        _msRudSent++;
                        SendGenericRpn(_msRudDir < 0 ? "(>K:RUDDER_TRIM_LEFT)" : "(>K:RUDDER_TRIM_RIGHT)");
                    };
                }
                if (_msRudDir != 0) { _msRudClock.Restart(); _msRudSent = 1; SendGenericRpn(_msRudDir < 0 ? "(>K:RUDDER_TRIM_LEFT)" : "(>K:RUDDER_TRIM_RIGHT)"); _msRudTimer.Start(); } else _msRudTimer.Stop();
                return true;
            }
            if (id == "PED_RUD_TRIM_RESET" && cmd == "PUSH") { SendGenericRpn("(>K:RUDDER_TRIM_RESET)"); return true; }
            // GRAVITY GEAR (FBW_HANDLING_GRAVITYGEAR_Template): maneta fora i 3 voltes
            if (id == "PED_GRAVITY_GEAR" && (cmd == "DOWN" || cmd == "UP"))
            {
                _msPos[id] = cmd == "DOWN" ? 1 : 0;
                SendGenericRpn(cmd == "DOWN" ? "1 (>L:A32NX_GRAVITYGEAR_TURNED) 3 (>L:A32NX_GRAVITYGEAR_ROTATIONS)" : "0 (>L:A32NX_GRAVITYGEAR_ROTATIONS) 0 (>L:A32NX_GRAVITYGEAR_TURNED)");
                return true;
            }
            // manovella (captura 215): fora / guardada i voltes (el FBW compta voltes senceres, 0 … 3)
            if (id == "PED_GRAVITY_GEAR" && cmd.StartsWith("HANDLE:"))
            {
                SendGenericRpn($"{(cmd == "HANDLE:1" ? 1 : 0)} (>L:A32NX_GRAVITYGEAR_TURNED)");
                return true;
            }
            if (id == "PED_GRAVITY_GEAR" && cmd.StartsWith("TURNS:")
                && float.TryParse(cmd.AsSpan(6), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float gtn))
            {
                gtn = Math.Clamp(gtn, 0, 3);
                _msGravSent = gtn;
                // (Pere 2026-12-15) amb decimals: la manovella del VC (ROTATE_PCT segueix ROTATIONS × 100) gira amb la de l'app; abans
                // només rebia voltes senceres i no es movia fins acabar la volta (i llavors la feia sola i quedava igual)
                SendGenericRpn($"{gtn.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} (>L:A32NX_GRAVITYGEAR_ROTATIONS)");
                return true;
            }
            try
            {
                for (int i = 0; i < MsfsA320Events.Length; i++)
                    if (MsfsA320Events[i].id == id && MsfsA320Events[i].cmd == cmd)
                    {
                        simconnect.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, (A320MsfsEvent)(7000 + i), 0,
                            SIMCONNECT_GROUPS.GROUP0, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
                        return true;
                    }
                // MASTER WARN / CAUT, AIDS PRINT i DFDR EVENT: com la cabina, la L-var val 1 mentre el polsador és premut
                string? heldLv = cmd != "PUSH" ? null : id switch
                {
                    "MIP_MASTER_WARN" => "PUSH_AUTOPILOT_MASTERAWARN_L", "MIP_MASTER_CAUT" => "PUSH_AUTOPILOT_MASTERCAUT_L",
                    "PED_AIDS_PRINT" => "A32NX_AIDS_PRINT_ON", "PED_DFDR_EVENT" => "A32NX_DFDR_EVENT_ON", _ => null
                };
                if (heldLv != null && IsA320FBW())
                {
                    SendGenericRpn($"1 (>L:{heldLv})");
                    Task.Delay(250).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn($"0 (>L:{heldLv})"))); } catch { } });
                    return true;
                }
                foreach (var w in MsfsA320Writes)
                    if (w.id == id && w.cmd == cmd) { WriteMsfsLvar(w.lvar, w.value); return true; }
                // FLAPS: com la cabina 3D del FBW, tants FLAPS_INCR / FLAPS_DECR com posicions de diferència
                if (id == "PED_FLAPS" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int fp))
                {
                    fp = Math.Clamp(fp, 0, 4);
                    int cur = _msPos.TryGetValue(id, out var fc) ? fc : 0;
                    _msPos[id] = fp;
                    if (fp != cur) SendGenericRpn(string.Concat(Enumerable.Repeat(fp > cur ? "(>K:FLAPS_INCR) " : "(>K:FLAPS_DECR) ", Math.Abs(fp - cur))).TrimEnd());
                    return true;
                }
                // PARKING BRK: com la cabina 3D del FBW, l'ordre PARKING_BRAKES (commuta) només si no és ja on toca
                if (id == "PED_PARK_BRK" && (cmd == "POS:1" || cmd == "POS:0"))
                {
                    _msPos[id] = cmd == "POS:1" ? 1 : 0;
                    SendGenericRpn(cmd == "POS:1" ? "(L:A32NX_PARK_BRAKE_LEVER_POS, bool) ! if{ (>K:PARKING_BRAKES) }" : "(L:A32NX_PARK_BRAKE_LEVER_POS, bool) if{ (>K:PARKING_BRAKES) }");
                    return true;
                }
                // ENG MASTER: com la cabina 3D del FBW, obrir / tancar la vàlvula de combustible del motor
                if ((id == "PED_ENG_MASTER_1" || id == "PED_ENG_MASTER_2") && (cmd == "POS:1" || cmd == "POS:0"))
                {
                    _msPos[id] = cmd == "POS:1" ? 1 : 0;
                    SendGenericRpn($"{id[^1]} (>K:FUELSYSTEM_VALVE_{(cmd == "POS:1" ? "OPEN" : "CLOSE")})");
                    return true;
                }
                // MODE: la LVAR del selector i, com la cabina 3D, la ignició dels dos motors (i la pàgina ENG de l'ECAM a IGN START)
                if (id == "PED_ENG_MODE" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int em) && em is >= 0 and <= 2)
                {
                    _msPos[id] = em;
                    SendGenericRpn($"{em} (>L:XMLVAR_ENG_MODE_SEL) {em} (>K:TURBINE_IGNITION_SWITCH_SET1) {em} (>K:TURBINE_IGNITION_SWITCH_SET2)" + (em == 2 ? " (>H:A320_Neo_EICAS_2_Ignition_Start)" : ""));
                    return true;
                }
                // tecles de l'ECAM: H event en prémer i en deixar anar (com la cabina 3D)
                if (cmd == "PUSH")
                    foreach (var (eid, fbw) in MsfsEcp)
                        if (eid == id)
                        {
                            SendGenericRpn($"(>H:A32NX_ECP_{fbw}_PRESSED)");
                            System.Threading.Tasks.Task.Delay(150).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn($"(>H:A32NX_ECP_{fbw}_RELEASED)"))); } catch { } });
                            return true;
                        }
                // lluminositat de l'ECAM: potenciòmetres 92 (dalt) i 93 (baix), posició 0 … 4 → 0 … 100 %
                int pot = id switch { "PED_ECAM_UPPER_BRT" => 92, "PED_ECAM_LOWER_BRT" => 93, "PED_FLOOD_LT_MAIN" => 83, "PED_INTEG_LT_MAIN" => 85, "PED_FLOOD_LT_PED" => 76, _ => 0 };
                if (pot > 0 && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int bp))
                {
                    _msPos[id] = bp;
                    SendGenericRpn($"{(Math.Clamp(bp, 0, 8) * 12.5).ToString(System.Globalization.CultureInfo.InvariantCulture)} {pot} (>K:2:LIGHT_POTENTIOMETER_SET)");
                    return true;
                }
                if (cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int pos))
                    foreach (var p in MsfsA320Pos)
                        if (p.id == id && pos >= 0 && pos < p.toSim.Length)
                        {
                            _msPos[id] = pos;
                            WriteMsfsLvar(p.lvar, p.toSim[pos]);
                            return true;
                        }
                if (id == "MIP_CHRONO" && cmd == "PUSH") { SendGenericRpn("(>H:A32NX_EFIS_L_CHRONO_PUSHED)"); return true; }
                // rellotge del panell principal (el selector GPS del FBW no fa res: no s'envia)
                if (id == "MIP_CLK_CHR" && cmd == "PUSH") { SendGenericRpn("(>H:A32NX_CHRONO_TOGGLE)"); return true; }
                if (id == "MIP_CLK_RST" && cmd == "PUSH") { SendGenericRpn("(>H:A32NX_CHRONO_RST)"); return true; }
                if (id == "MIP_CLK_DATE")
                {
                    // el FBW canvia hora ↔ data a cada ordre: una en prémer i una en deixar anar
                    bool down = cmd == "DOWN";
                    if ((down || cmd == "UP") && down != _msDateHeld)
                    {
                        _msDateHeld = down;
                        SendGenericRpn("(>H:A32NX_CHRONO_DATE)");
                        if (_msClock is var (dc, _, de)) { _msClock = (dc, MsUtcText(), de); if (_a320Overhead != null) FbwSetClock(_a320Overhead); }
                    }
                    return true;
                }
                // TERR ON ND: es canvia la LVAR (llum i estat alhora)
                if ((id == "MIP_TERR_ON_ND_1" || id == "MIP_TERR_ON_ND_2") && cmd == "PUSH")
                {
                    string tv = id.EndsWith("1") ? "A32NX_EFIS_TERR_L_ACTIVE" : "A32NX_EFIS_TERR_R_ACTIVE";
                    SendGenericRpn($"(L:{tv}, bool) ! (>L:{tv})");
                    return true;
                }
                if (id == "MIP_CLK_RUN" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int etp) && etp >= 0 && etp <= 2)
                {
                    _msPos[id] = etp;
                    SendGenericRpn($"{etp} (>L:A32NX_CHRONO_ET_SWITCH_POS) (>H:A32NX_CHRONO_ET_POS_CHANGED)");
                    return true;
                }
                // A/SKID & N/W STRG: app 0 = ON; el FBW fa servir la variable de simulació i només té l'ordre de canviar
                if (id == "MIP_ASKID_NWSTRG" && cmd.StartsWith("POS:") && int.TryParse(cmd.AsSpan(4), out int asp))
                {
                    _msPos[id] = asp;
                    SendGenericRpn($"(A:ANTISKID BRAKES ACTIVE, Bool) {(asp == 0 ? 1 : 0)} != if{{ 0 (>K:ANTISKID_BRAKES_TOGGLE) }}");
                    return true;
                }
                // autofre: prémer i deixar anar el botó (LVAR del FBW); BRK FAN: canvia l'estat del polsador
                string? abLvar = id switch
                {
                    "MIP_AUTOBRK_LO" => "A32NX_OVHD_AUTOBRK_LOW_ON_IS_PRESSED",
                    "MIP_AUTOBRK_MED" => "A32NX_OVHD_AUTOBRK_MED_ON_IS_PRESSED",
                    "MIP_AUTOBRK_MAX" => "A32NX_OVHD_AUTOBRK_MAX_ON_IS_PRESSED",
                    _ => null
                };
                if (abLvar != null && cmd == "PUSH")
                {
                    SendGenericRpn($"1 (>L:{abLvar})");
                    System.Threading.Tasks.Task.Delay(150).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn($"0 (>L:{abLvar})"))); } catch { } });
                    return true;
                }
                // ISIS (codis dels presets de HubHop del FBW): BUGS i LS canvien el seu estat; + i − es premen i es deixen
                // anar; el pom gira en sentit horari / antihorari o es prem (els codis decideixen si mou els bugs o el QNH)
                switch (id)
                {
                    case "MIP_ISIS_BUGS" when cmd == "PUSH":
                        SendGenericRpn("(>H:A32NX_ISIS_BUGS_PRESSED) (L:A32NX_ISIS_BUGS_ACTIVE) ! (>L:A32NX_ISIS_BUGS_ACTIVE)"); return true;
                    case "MIP_ISIS_LS" when cmd == "PUSH":
                        SendGenericRpn("(>H:A32NX_ISIS_LS_PRESSED) (L:A32NX_ISIS_LS_ACTIVE) ! (>L:A32NX_ISIS_LS_ACTIVE)"); return true;
                    case "MIP_ISIS_RST" when cmd == "PUSH":
                        SendGenericRpn("0 (>H:A32NX_ISIS_RST_PRESSED)"); return true;
                    case "MIP_ISIS_PLUS" or "MIP_ISIS_MINUS" when cmd == "PUSH":
                    {
                        string b = id == "MIP_ISIS_PLUS" ? "PLUS" : "MINUS";
                        SendGenericRpn($"(>H:A32NX_ISIS_{b}_PRESSED)");
                        System.Threading.Tasks.Task.Delay(150).ContinueWith(_ => { try { BeginInvoke(new Action(() => SendGenericRpn($"(>H:A32NX_ISIS_{b}_RELEASED)"))); } catch { } });
                        return true;
                    }
                    case "MIP_ISIS_BARO" when cmd == "INC" || cmd == "DEC":
                    {
                        string h = cmd == "INC" ? "A32NX_ISIS_KNOB_CLOCKWISE" : "A32NX_ISIS_KNOB_ANTI_CLOCKWISE";
                        string k = cmd == "INC" ? "KOHLSMAN_INC" : "KOHLSMAN_DEC";
                        string op = cmd == "INC" ? "++" : "--";
                        SendGenericRpn($"(L:A32NX_ISIS_BUGS_ACTIVE, enum) 1 == if{{ 0 (>H:{h}) }} els{{ (L:A32NX_ISIS_BARO_MODE, enum) 1 != if{{ " +
                                       $"(L:A32NX_ISIS_BARO_UNIT_INHG, enum) if{{ 3 (>K:{k}) }} els{{ 3 (A:KOHLSMAN SETTING MB:3, millibars) {op} 16 * (>K:2:KOHLSMAN_SET) }} }} }}");
                        return true;
                    }
                    case "MIP_ISIS_BARO" when cmd == "PUSH":
                        SendGenericRpn("(L:A32NX_ISIS_BUGS_ACTIVE, bool) if{ 0 (>H:A32NX_ISIS_KNOB_PRESSED, number) } els{ (L:A32NX_ISIS_BARO_MODE, enum) 0 == if{ " +
                                       "1 (>L:A32NX_ISIS_BARO_MODE, enum) (A:KOHLSMAN SETTING MB:2, bars) 16000 * (>O:A32NX_ISIS_BARO_SAVED, number) 2 16211 (>K:2:KOHLSMAN_SET) } " +
                                       "els{ 0 (>L:A32NX_ISIS_BARO_MODE, enum) 2 (O:A32NX_ISIS_BARO_SAVED, number) (>K:2:KOHLSMAN_SET) } }");
                        return true;
                }
                // palanca del tren: ordres estàndard que el FBW intercepta (a terra, el bloqueig de la palanca la frena)
                if (id == "MIP_GEAR_LEVER" && (cmd == "UP" || cmd == "DOWN")) { SendGenericRpn(cmd == "UP" ? "(>K:GEAR_UP)" : "(>K:GEAR_DOWN)"); return true; }
                // SPEED BRAKE (API del FBW): posició amb SPOILERS_SET (0 … 16384); armar / desarmar amb el toggle, només si cal
                if (id == "PED_SPEEDBRAKE")
                {
                    if (cmd.StartsWith("POS:") && float.TryParse(cmd.AsSpan(4), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out float sp))
                        SendGenericRpn($"{(int)Math.Round(Math.Clamp(sp, 0f, 1f) * 16384)} (>K:SPOILERS_SET)");
                    else if (cmd == "ARM") SendGenericRpn("(L:A32NX_SPOILERS_ARMED) ! if{ (>K:SPOILERS_ARM_TOGGLE) }");
                    else if (cmd == "DISARM") SendGenericRpn("(L:A32NX_SPOILERS_ARMED) if{ (>K:SPOILERS_ARM_TOGGLE) }");
                    return true;
                }
                // TRIM de profunditat (rodes de l'app): posició absoluta en graus de l'indicador → ELEVATOR_TRIM_SET
                // (-16383 … 16383 = ± 13,5°, com ELEVATOR TRIM PCT: a 4 DN el FBW dona −29,6 %)
                if (id == "PED_TRIM")
                {
                    // BEGIN: comença un arrossegament; el punt de partida és l'objectiu que encara s'està perseguint (si el
                    // trim encara es mou) o la lectura. DELTA:x = graus de trim girats des de BEGIN (1 volta = 2°)
                    if (cmd == "BEGIN")
                        _msTrimBase = _msTrimTarget ?? (double.IsNaN(_msTrimNow) ? 0 : _msTrimNow);
                    else if (cmd.StartsWith("DELTA:") && float.TryParse(cmd.AsSpan(6), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out float td))
                    {
                        _msTrimTarget = (float)Math.Clamp(_msTrimBase + td, -4.0, 13.5);
                        _msTrimLastDelta = DateTime.UtcNow;
                        MsfsTrimStep();
                    }
                    return true;
                }
                if (id == "MIP_BRK_FAN" && cmd == "PUSH") { SendGenericRpn("(L:A32NX_BRAKE_FAN_BTN_PRESSED) ! (>L:A32NX_BRAKE_FAN_BTN_PRESSED)"); return true; }
                if (id == "MIP_THROTTLE")
                {
                    // palanques arrossegades a l'app ("BOTH:v", "LEFT:v", "RIGHT:v"): com si es mogués l'eix de gas
                    int c = cmd.IndexOf(':');
                    if (c < 0 || !float.TryParse(cmd.AsSpan(c + 1), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out float p)) return true;
                    uint raw = unchecked((uint)(int)Math.Round(Math.Clamp(FbwAxisFor(p), -1, 1) * 16384));
                    string which = cmd[..c];
                    if (which != "RIGHT")
                        simconnect.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, FbwThr1, raw, SIMCONNECT_GROUPS.GROUP0, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
                    if (which != "LEFT")
                        simconnect.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, FbwThr2, raw, SIMCONNECT_GROUPS.GROUP0, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
                    return true;
                }
            }
            catch { }
            return false;
        }

        private void WriteMsfsLvar(string lvar, double value)
        {
            if (simconnect == null || !_msWriteDefs.TryGetValue(lvar, out var def)) return;
            simconnect.SetDataOnSimObject(def, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_DATA_SET_FLAG.DEFAULT,
                new A320BaroUnitStruct { isInhg = value });
        }

        /// <summary>Lectura del glareshield del FlyByWire (només arriba quan canvia algun valor).</summary>
        private void OnMsfsA320Data(double[] v)
        {
            if (_xp != null && _xp.A320Loaded) return;   // amb el ToLiss carregat mana X-Plane
            _msA320Data = true;
            bool trk = v[7] > 0.5;
            var s = new panelAIR1000.FcuState(v[12] > 0.5,
                v[0], v[1] > 0.5, v[2] > 0.5, v[3] > 0.5,
                v[4], v[5] > 0.5, v[6] > 0.5, trk,
                v[8], v[9] > 0.5,
                v[10], v[10], v[11] > 0.5,    // V/S i FPA comparteixen la LVAR (segons el mode)
                FbwStyle: true);
            _msFcu = s;
            _msAltStep = v[13] > 0.5;
            _msThr = (FbwLeverPos(v[14]), FbwLeverPos(v[15]));
            // configuració de l'eix (si l'avió encara no l'ha carregada, tot val 0: es manté la per defecte)
            if (v[28] > v[17])
            {
                _fbwRevOnAxis = v[16] > 0.5;
                for (int i = 0; i < _fbwRange.Length; i++) _fbwRange[i] = (v[17 + 2 * i], v[18 + 2 * i]);
            }
            // tren: triangle verd = blocat avall, UNLK = desblocat
            string[] gears = { "MIP_GEAR_IND_0", "MIP_GEAR_IND_1", "MIP_GEAR_IND_2" };   // esquerre, morro, dret
            for (int i = 0; i < 3; i++) { _msLegends[(gears[i], false)] = v[29 + i * 2] > 0.5; _msLegends[(gears[i], true)] = v[30 + i * 2] > 0.5; }
            // autofre: ON = armat en aquell mode; DECEL = llum de desacceleració amb aquell mode
            int abMode = (int)Math.Round(v[35]); bool decel = v[36] > 0.5;
            string[] abIds = { "MIP_AUTOBRK_LO", "MIP_AUTOBRK_MED", "MIP_AUTOBRK_MAX" };
            for (int i = 0; i < 3; i++) { _msLegends[(abIds[i], false)] = abMode == i + 1; _msLegends[(abIds[i], true)] = decel && abMode == i + 1; }
            _msLegends[("MIP_BRK_FAN", false)] = v[37] > 0.5;
            _msLegends[("MIP_BRK_FAN", true)] = v[38] > 0.5;
            // rellotge: cronòmetre i ET en segons (≤ 0 = pantalla apagada, com després de RST); selector RUN/STP/RST
            double chr = v[39], et = v[40];
            int cs = (int)Math.Floor(Math.Max(0, chr)), es = (int)Math.Floor(Math.Max(0, et));
            string chrTxt = chr > 0 ? $"{Math.Min(99, cs / 60):00}:{cs % 60:00}" : "";
            string etTxt = et > 0 || (et == 0 && v[41] < 0.5) ? $"{Math.Min(99, es / 3600):00}:{es / 60 % 60:00}" : "";
            _msBrakes = ((float)(v[42] / 1000.0), (float)(v[43] / 1000.0), (float)(v[44] / 1000.0));
            int etPos = (int)Math.Round(v[41]);
            if (etPos >= 0 && etPos <= 2) _msPos["MIP_CLK_RUN"] = etPos;
            int k = MsfsA320Display.Length;
            foreach (var (id, _) in MsfsA320Lights) _msLights[id] = v[k++] > 0.05;   // (amb ANN LT a DIM les de l'ECAM valen 0,1)
            foreach (var (id, _, toSim) in MsfsA320Pos)
            {
                int simVal = (int)Math.Round(v[k++]);
                int idx = Array.IndexOf(toSim, simVal);
                if (idx >= 0) _msPos[id] = idx;
            }
            // variables de simulació: A/SKID (app 0 = ON) i hora UTC
            _msPos["MIP_ASKID_NWSTRG"] = v[k++] > 0.5 ? 0 : 1;
            int us = (int)Math.Floor(Math.Max(0, v[k++])) % 86400;
            int zm = (int)Math.Round(v[k++]), zd = (int)Math.Round(v[k++]), zy = (int)Math.Round(v[k++]);
            _msZulu = (us, zm, zd, zy);
            // tren: la petició (moure la palanca a la VC) arriba de seguida i és la que fa començar l'animació de l'app;
            // passats 0,3 s mana la palanca 3D: si no ha sortit de l'extrem on era, la palanca no s'ha mogut (p.ex. bloquejada
            // a terra) i l'app torna enrere. (La palanca 3D es dona per moguda en quan surt un 5% del seu extrem.)
            // (mesurat en vol: la petició, v[45], salta 0/1 a cada lectura mentre el tren es mou; no es fa servir)
            double gAnim = v[46]; k++;   // (GEAR HANDLE POSITION: tarda uns 5 s, no es fa servir)
            // lluminositat de l'ECAM (0 … 100 %) → posició del rotatiu de l'app (0 … 8)
            _msPos["PED_ECAM_UPPER_BRT"] = (int)Math.Round(Math.Clamp(v[k++], 0, 100) / 12.5);
            _msPos["PED_ECAM_LOWER_BRT"] = (int)Math.Round(Math.Clamp(v[k++], 0, 100) / 12.5);
            _msPos["PED_FLOOD_LT_MAIN"] = (int)Math.Round(Math.Clamp(v[k++], 0, 100) / 12.5);
            _msPos["PED_INTEG_LT_MAIN"] = (int)Math.Round(Math.Clamp(v[k++], 0, 100) / 12.5);
            _msPos["PED_FLOOD_LT_PED"] = (int)Math.Round(Math.Clamp(v[k++], 0, 100) / 12.5);
            string xp = XpdrText(v[k++]);
            if (xp != _msXpdr) _fbAtc = null;   // (codi nou confirmat pel simulador)
            _msXpdr = xp;
            // porta de la cabina: OPEN (llegenda de baix) quan no és tancada amb clau; RUD TRIM; GRAVITY GEAR (3 voltes = estesa)
            _msLegends[("PED_COCKPIT_DOOR", true)] = v[k++] < 0.5;   // (OPEN: llegenda de dalt, ambre)
            { double f1 = v[k++], f2 = v[k++], d2 = v[k++]; bool dc = v[k++] > 0.5, ann = Math.Abs(v[k++]) < 0.5;
              _msRud = FbwRudText(f1, f2, d2, dc, ann); }
            { double grot = v[k++]; bool gturn = v[k++] > 0.5; _msPos["PED_GRAVITY_GEAR"] = grot >= 2.995 ? 1 : 0;
              // manovella (voltes amb decimals): just després d'enviar-ne, mana el valor de l'app
              float gt = _msGravSent is float gs && Math.Abs(gs - grot) < 0.02 ? gs : (float)grot;
              _msGrav = (gturn ? 1000 : 0) + (int)Math.Round(Math.Clamp(gt, 0, 3) * 100); }
            bool ad = _msGearAnimDown ?? gAnim > 0.5;
            if (ad && gAnim < 0.95) ad = false; else if (!ad && gAnim > 0.05) ad = true;
            _msGearAnimDown = ad;
            _msGearDown = ad;
            _msClock = (chrTxt, MsUtcText(), etTxt);
            _msSpdBrk = ((float)v[47], v[48] > 0.5);
            ApplyMsfsA320State();
        }

        /// <summary>Aplica al panell l'últim estat llegit del FlyByWire.</summary>
        private void ApplyMsfsA320State()
        {
            var ov = _a320Overhead;
            if (ov == null || !_msA320Data || (_xp != null && _xp.A320Loaded) || IsA320Ini()) return;
            ov.SimDriven = true;
            ApplyMsfsRmp();
            ApplyMsfsAcp();
            if (_msReg != null) ov.SetRegistration(_msReg);
            if (_msXpdr != null && IsA320FBW()) ov.SetDisplay("PED_ATC_CODE", FbwXpdrText());
            if (_msRud != null && IsA320FBW()) ov.SetDisplay("PED_RUD_TRIM_DISP", _msRud);
            if (_msGrav is int mg && IsA320FBW()) ov.SetPosition("PED_GRAVITY_CRANK", mg);
            if (_msFcu != null) ov.SetFcu(FbwTestFcu(_msFcu));
            if (_msAltStep is bool st) ov.SetKnobRing("MIP_FCU_ALT", st);
            foreach (var kv in _msLights) if (!IsA320FBW() || !FbwMainHas(kv.Key)) ov.SetLight(kv.Key, kv.Value);
            foreach (var kv in _msPos) ov.SetPosition(kv.Key, kv.Value);
            // palanques de gas: només amb el FlyByWire (amb el Fenix aquestes LVARs no existeixen i valdrien 0)
            if (_msThr is var (tl, tr) && IsA320FBW()) ov.SetThrottle(tl, tr);
            if (IsA320FBW())
            {
                foreach (var kv in _msLegends)
                    if (!FbwMainHas(kv.Key.id)) ov.SetLegend(kv.Key.id, kv.Key.upper ? (kv.Value ? 1f : 0f) : null, kv.Key.upper ? null : (kv.Value ? 1f : 0f));
                FbwSetClock(ov);
                if (_msBrakes is var (ba, bl, br)) ov.SetBrakeGauge(ba, bl, br);
                if (_msGearDown is bool gd) ov.SetGearLever(gd);
                if (_msSpdBrk is var (sbp, sba)) ov.SetSpeedBrake(sbp, sba);
                ApplyFbwOvhd();
            }
        }
    }
}
