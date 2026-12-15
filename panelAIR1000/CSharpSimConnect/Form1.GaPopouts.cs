using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-15) G1000 i G3000 de l'MSFS: el mateix sistema de pop-out que l'A320. L'app troba les finestres pop-out de
    /// les pantalles del simulador pel títol, les posa sense marc al seu forat i darrere de l'app; mentre en falta alguna, tapa
    /// el seu forat i hi escriu quina pantalla cal treure i com (dibuix: A320PopHints.cs). Números fixos: G1000 1 PFD, 2 MFD;
    /// G3000 1 PFD, 2 MFD, 3 TSC 1 (esquerra), 4 TSC 2 (dreta). La primera que falta, en verd; les altres, en gris.
    /// Només en mode complet (pantalla panelAIR), no en DEMO.
    /// </summary>
    public partial class frmMain
    {
        // forats (coordenades de l'app, les mateixes que ApplyPfdRegion / ApplyG3000Region)
        private static readonly Rectangle[] G1kHoles = { new(238, 47, 1323, 992), new(2278, 47, 1323, 992) };
        private static readonly Rectangle[] G3kHoles =
            { new(200, 458, 1595, 995), new(2040, 459, 1594, 993), new(1867, 1654, 721, 439), new(2821, 1653, 724, 442) };
        private static readonly string[] GaNames = { "PFD", "MFD", "TSC 1", "TSC 2" };

        private readonly panelAIR1000.PopHint?[] _gaHints = new panelAIR1000.PopHint?[4];
        private readonly IntPtr[] _gaWin = new IntPtr[4];   // finestra de cada forat (0 PFD, 1 MFD, 2 TSC 1, 3 TSC 2)
        private readonly ScreenSettle _gaSettle = new();
        private string? _gaKey;                             // avió i mode de les instruccions (null: no n'hi ha)
        private DateTime _gaSince = DateTime.MinValue;

        private Rectangle[] GaHoles => _g3000Active ? G3kHoles : G1kHoles;

        /// <summary>G1000 / G3000 de l'MSFS a la pantalla panelAIR (no A320, no DEMO, no calibratge).</summary>
        private bool GaPopActive => !IsDemoMode && !_a320Active && !calibrationMode && simconnect != null
                                    && (_xp == null || !_xp.A320Loaded);

        // títols de les finestres pop-out: AS1000_PFD / AS1000_MFD (C172 G1000, comprovat); variants amb _1 i prefixos d'altres avions
        private static readonly Regex s_gaPfd = new(@"(^|_)PFD(_1)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex s_gaMfd = new(@"(^|_)MFD(_1)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex s_gaTsc = new(@"(TSC|GTC)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Cada segon (_xpPfdTimer): troba les finestres, les col·loca i posa les instruccions als forats buits.</summary>
        private void PlaceGaScreens()
        {
            bool active = GaPopActive;
            // instruccions només amb el vol carregat i l'usuari dins de l'avió (CAMERA STATE 2 cabina … 10 dron); 3 s de marge
            bool inFlight = active && _cameraState >= 2 && _cameraState <= 10;
            string? key = inFlight ? (_g3000Active ? "G3000|" : "G1000|") + _currentAircraftTitle : null;
            if (key != _gaKey) { _gaKey = key; _gaSince = DateTime.UtcNow; }
            if (!active) { Array.Clear(_gaWin); _gaSettle.Title = null; SetGaHints(null); return; }

            var found = new IntPtr[4];
            var tscs = new List<(IntPtr h, string t)>();
            foreach (var (h, t) in XPlaneWindows.ListAll(MsfsProcesses))
            {
                if (t.Length == 0 || t.StartsWith("Microsoft Flight Simulator", StringComparison.OrdinalIgnoreCase)) continue;
                if (found[0] == IntPtr.Zero && s_gaPfd.IsMatch(t)) found[0] = h;
                else if (found[1] == IntPtr.Zero && s_gaMfd.IsMatch(t)) found[1] = h;
                else if (_g3000Active && s_gaTsc.IsMatch(t)) tscs.Add((h, t));
            }
            // TSC: pel número o el costat del títol; si no en porta, es manté on era i les noves omplen el primer forat lliure
            var loose = new List<IntPtr>();
            foreach (var (h, t) in tscs)
            {
                var m = Regex.Match(t, @"(\d)\s*$");
                int slot = m.Success ? (m.Groups[1].Value == "2" ? 3 : 2)
                         : t.Contains("RIGHT", StringComparison.OrdinalIgnoreCase) ? 3
                         : t.Contains("LEFT", StringComparison.OrdinalIgnoreCase) ? 2
                         : _gaWin[2] == h ? 2 : _gaWin[3] == h ? 3 : -1;
                if (slot >= 0 && found[slot] == IntPtr.Zero) found[slot] = h; else loose.Add(h);
            }
            foreach (var h in loose)
                if (found[2] == IntPtr.Zero) found[2] = h; else if (found[3] == IntPtr.Zero) found[3] = h;
            Array.Copy(found, _gaWin, 4);

            var holes = GaHoles;
            var wins = found.Take(holes.Length).Where(h => h != IntPtr.Zero).ToList();
            if (!SettleSkip(_gaSettle, wins, (_g3000Active ? "G3000|" : "G1000|") + _currentAircraftTitle))
            {
                int missing = 0;
                for (int i = 0; i < holes.Length; i++)
                {
                    if (found[i] == IntPtr.Zero) { missing++; continue; }
                    // TSC (2, 3): pantalles tàctils, poden agafar el focus en tocar-les (com sense l'app)
                    try { XPlaneWindows.Place(found[i], pbMain.RectangleToScreen(holes[i]), this.Handle, touch: i >= 2); } catch { }
                }
                SettleUpdate(_gaSettle, wins, missing == 0);
            }

            var hints = new panelAIR1000.PopHint?[4];
            if (key != null && (DateTime.UtcNow - _gaSince).TotalSeconds >= 3)
            {
                bool next = true;
                for (int i = 0; i < holes.Length; i++)
                {
                    if (found[i] != IntPtr.Zero) continue;
                    hints[i] = new panelAIR1000.PopHint(i + 1, GaNames[i], "POP-OUT REQUIRED", "RIGHT ALT + CLICK " + GaNames[i], next);
                    next = false;
                }
            }
            SetGaHints(hints);
        }

        /// <summary>Canvia les instruccions dels forats: repinta el que canvia i, si un forat s'obre o es tapa, refà la Region.</summary>
        private void SetGaHints(panelAIR1000.PopHint?[]? hints)
        {
            bool region = false;
            var holes = GaHoles;
            for (int i = 0; i < _gaHints.Length; i++)
            {
                var h = hints?[i];
                if (Equals(_gaHints[i], h)) continue;
                if ((_gaHints[i] == null) != (h == null)) region = true;
                _gaHints[i] = h;
                if (i < holes.Length) pbMain.Invalidate(holes[i]);
            }
            if (region && !_a320Active) ApplyCurrentRegion();
        }

        /// <summary>El forat i té la instrucció de pop-out (no s'ha d'obrir a la Region).</summary>
        private bool GaHinted(int i) => _gaHints[i] != null;

        /// <summary>Al final del repintat de l'app (fora de la DEMO): les instruccions dels forats buits.</summary>
        private void DrawGaPopHints(Graphics g)
        {
            if (IsDemoMode || _a320Active) return;
            var holes = GaHoles;
            for (int i = 0; i < holes.Length; i++)
                _gaHints[i]?.Draw(g, holes[i]);
        }

        /// <summary>En tancar l'app: tanca les pop-out del G1000 / G3000 que l'app tenia encaixades (tornen al cockpit virtual).</summary>
        private void CloseGaScreens()
        {
            if (!GaPopActive) return;
            foreach (var h in _gaWin)
                if (h != IntPtr.Zero) try { XPlaneWindows.Close(h); } catch { }
        }
    }
}
