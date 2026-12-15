// Llicències de panelAIR (Pere, 2026-12-15): quatre, un sol punt de control.
//   GA-1000: G1000 + TBM 930 (un pack). Sense ella els modes G1000 i TBM queden tapats amb l'avís de la llicència.
//   MAIN-32: panell principal de l'A320. Sense ella el mode A320 queda tapat amb l'avís de la llicència.
//   PED-32:  pedestal de l'A320 (botó PED) i el menú de mòduls del panell principal (TH, FLAP, SPD BRK, MCDU, ENG MSTR,
//            ECAM CP, PARK BRK, COM1, COM2). Sense PED-32 el botó PED no fa res i el menú no surt.
//   OVH-32:  overhead de l'A320 (botó OVHD). Sense OVH-32 el botó no fa res.
// GA-1000 i MAIN-32 són independents entre elles; PED-32 i OVH-32 són ampliacions de MAIN-32: sense MAIN-32 no compten.
// Sense GA-1000 ni MAIN-32 l'app no s'obre (fora del mode DEMO).
// Més endavant: activació amb el correu i el codi de cada llicència (veure la memòria del pla de llicències).
// Mentre es desenvolupa, tot està activat.
namespace panelAIR1000;

internal static class Licence
{
    /// <summary>true mentre es desenvolupa: totes les llicències actives (quan hi hagi l'activació, posar-ho a false).</summary>
    const bool DevAllEnabled = true;

    public const string ShopUrl = "https://simflightservices.com/shop/air-panels/";

    static bool _ga, _main, _ovh, _ped;
    /// <summary>GA-1000: G1000 + TBM 930.</summary>
    public static bool Ga => DevAllEnabled || _ga;
    /// <summary>MAIN-32: panell principal de l'A320.</summary>
    public static bool Main => DevAllEnabled || _main;
    /// <summary>OVH-32: overhead de l'A320 (botó OVHD).</summary>
    public static bool Ovh => Main && (DevAllEnabled || _ovh);
    /// <summary>PED-32: pedestal de l'A320 (botó PED) i menú de mòduls del panell principal.</summary>
    public static bool Ped => Main && (DevAllEnabled || _ped);
    /// <summary>Alguna llicència que obre un mode (GA-1000 o MAIN-32): sense cap, l'app no s'obre.</summary>
    public static bool Any => Ga || Main;

    /// <summary>Llicències llegides del compte del client (les cridarà l'activació).</summary>
    public static void Set(bool ga, bool main, bool ovh, bool ped) { _ga = ga; _main = main; _ovh = ovh; _ped = ped; }
}
