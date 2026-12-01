// Llicències de panelAIR (pla de Pere, 2026-11-30): un sol punt de control per als tres paquets.
//   ESSENTIAL: G1000 + TBM 930 + panell principal de l'A320 (gratuït amb la pantalla, però amb compte: així una altra
//              pantalla 4K amb el mateix xip RTK2775 no pot fer servir l'app).
//   OVH:       overhead de l'A320 (45 €).
//   PED:       pedestal de l'A320 (45 €).
// Més endavant: el client entrarà amb el seu correu (codi per correu) i l'app preguntarà a Supabase quins paquets té
// aquell correu; Pere hi afegeix els correus dels compradors. Mentre es desenvolupa, tot està activat.
namespace panelAIR1000;

internal static class Licence
{
    /// <summary>true mentre es desenvolupa: tots els paquets actius (quan hi hagi Supabase, posar-ho a false).</summary>
    const bool DevAllEnabled = true;

    static bool _essential, _ovh, _ped;
    /// <summary>G1000 + TBM 930 + panell principal de l'A320.</summary>
    public static bool Essential => DevAllEnabled || _essential;
    /// <summary>Overhead de l'A320 (botó OVHD).</summary>
    public static bool Ovh => DevAllEnabled || _ovh;
    /// <summary>Pedestal de l'A320 (botó PED).</summary>
    public static bool Ped => DevAllEnabled || _ped;

    /// <summary>Paquets llegits del compte del client (els cridarà la comprovació amb Supabase).</summary>
    public static void Set(bool essential, bool ovh, bool ped) { _essential = essential; _ovh = ovh; _ped = ped; }
}
