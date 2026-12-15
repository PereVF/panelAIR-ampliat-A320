// Llicències de panelAIR (Pere, 2026-12-15): tres paquets, un sol punt de control.
//   MAIN: panell principal de l'A320 + G1000 + TBM 930. Sempre cal (també quan es regala en promocions: llavors
//         el codi és gratuït, però cal igualment). Sense MAIN l'app no s'obre.
//   PED:  pedestal de l'A320 (botó PED) i el menú de mòduls del panell principal (TH, FLAP, SPD BRK, MCDU, ENG MSTR,
//         ECAM CP, PARK BRK, COM1, COM2). Sense PED el botó PED no fa res i el menú no surt.
//   OVHD: overhead de l'A320 (botó OVHD). Sense OVHD el botó no fa res.
// PED i OVHD són ampliacions de MAIN: sense MAIN no compten.
// Més endavant: activació amb el correu i el codi de cada llicència (veure la memòria del pla de llicències).
// Mentre es desenvolupa, tot està activat.
namespace panelAIR1000;

internal static class Licence
{
    /// <summary>true mentre es desenvolupa: tots els paquets actius (quan hi hagi l'activació, posar-ho a false).</summary>
    const bool DevAllEnabled = true;

    static bool _main, _ovh, _ped;
    /// <summary>Panell principal de l'A320 + G1000 + TBM 930 (sense això l'app no s'obre).</summary>
    public static bool Main => DevAllEnabled || _main;
    /// <summary>Overhead de l'A320 (botó OVHD).</summary>
    public static bool Ovh => Main && (DevAllEnabled || _ovh);
    /// <summary>Pedestal de l'A320 (botó PED) i menú de mòduls del panell principal.</summary>
    public static bool Ped => Main && (DevAllEnabled || _ped);

    /// <summary>Paquets llegits de la llicència del client (els cridarà l'activació).</summary>
    public static void Set(bool main, bool ovh, bool ped) { _main = main; _ovh = ovh; _ped = ped; }
}
