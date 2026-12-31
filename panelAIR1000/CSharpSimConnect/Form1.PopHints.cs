using System;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-13) Instruccions de pop-out dins dels forats buits dels 5 A320 (dibuix: A320PopHints.cs): quina finestra
    /// falta i com treure-la. Números fixos: 1 PFD, 2 ND, 3 UPPER ECAM, 4 LOWER ECAM, 5 STBY; a l'A320neo v2 (que no té
    /// pop-out de l'STBY) 5 i 6 són les MCDU, escrites dins de la seva pantalla: només es veuen quan la MCDU és a la vista.
    /// La primera que falta, en verd; les altres, en gris. Si un clic no ha fet cap finestra, la verda no avança.
    /// </summary>
    public partial class frmMain
    {
        /// <summary>Pop-out que ja hi són (0-4 els vidres del panell principal). ToLiss, FF i FBW: pel títol; Fenix i v2: _fxSlots.</summary>
        private readonly bool[] _popHas = new bool[5];
        private string? _popKey;                          // avió de les instruccions
        private DateTime _popSince = DateTime.MinValue;   // des de quan som en aquest avió

        private static readonly string[] PopNames = { "PFD", "ND", "UPPER ECAM", "LOWER ECAM", "STBY", "LEFT MCDU", "RIGHT MCDU" };   // (Pere 2026-12-31) 2 = ND (Navigation Display), no MFD: a l'A320 la pantalla és la ND
        private static readonly int[] PopOrder = { 0, 1, 2, 3, 4 }, PopOrderIni = { 0, 1, 2, 3, 5, 6 };

        // (Pere 2026-12-14) pop-out sempre darrere de l'app: cada segon i de seguida que una altra finestra agafa el focus
        private delegate void FgEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, FgEventProc proc, uint pid, uint tid, uint flags);
        private FgEventProc? _fgProc;   // (referència viva mentre dura l'app: Windows la crida)
        private void KeepPopoutsBehind()
        {
            if (!this.Visible || this.WindowState == System.Windows.Forms.FormWindowState.Minimized) return;
            // A320 amb el panell a la vista, o G1000 / G3000 de l'MSFS (Form1.GaPopouts.cs)
            if (_a320Active ? _a320Overhead == null || !_a320Overhead.Visible : !GaPopActive && !XpG1k()) return;   // (XpG1k: C172 d'X-Plane, Form1.XpC172.cs)
            try { XPlaneWindows.KeepPlacedBehind(this.Handle); } catch { }
        }
        private void StartPopoutOrderWatch()
        {
            if (_fgProc != null) return;
            _fgProc = (_, _, _, _, _, _, _) =>
            {
                KeepPopoutsBehind();
                // (el simulador pot pujar les finestres una mica després d'agafar el focus)
                foreach (int ms in new[] { 60, 250 })
                    System.Threading.Tasks.Task.Delay(ms).ContinueWith(_ => { try { BeginInvoke(new Action(KeepPopoutsBehind)); } catch { } });
            };
            SetWinEventHook(3, 3, IntPtr.Zero, _fgProc, 0, 0, 0);   // EVENT_SYSTEM_FOREGROUND, WINEVENT_OUTOFCONTEXT
        }

        /// <summary>Cada segon, després de col·locar les finestres (_xpPfdTimer).</summary>
        private void UpdatePopHints()
        {
            var ov = _a320Overhead;
            if (ov == null) return;
            bool xp = _xp != null && _xp.A320Loaded;
            bool byImage = !xp && (IsA320Fenix() || IsA320Ini()), ini = !xp && IsA320Ini();
            string? key = !_a320Active || !ov.Visible ? null
                : xp ? (_xp!.IsFf ? "FF" : "ToLiss")
                : simconnect != null && IsA320Msfs() && _msfsSince != DateTime.MinValue ? _currentAircraftTitle : null;
            if (key != _popKey) { _popKey = key; _popSince = DateTime.UtcNow; }
            // uns segons de marge: al MSFS, per trobar les finestres que ja hi eren; a X-Plane, el ToLiss obre les seves
            if (key == null || (DateTime.UtcNow - _popSince).TotalSeconds < (xp ? 5 : 3)) { ov.SetPopHints(null); return; }
            var hints = new panelAIR1000.PopHint?[7];
            bool next = true;
            int num = 0;
            foreach (int i in ini ? PopOrderIni : PopOrder)
            {
                num++;
                if (byImage ? _fxSlots.ContainsValue(i) : _popHas[i]) continue;
                string n = PopNames[i];
                hints[i] = next && byImage && _fxWaiting
                    ? new panelAIR1000.PopHint(num, n, "WINDOW DETECTED", "PLEASE WAIT...", true, Detected: true)
                    : new panelAIR1000.PopHint(num, n, i == 6 ? "OPTIONAL" : "POP-OUT REQUIRED",
                        xp ? $"CLICK {n}, THEN" : (i == 4 ? "R ALT" : "RIGHT ALT") + " + CLICK " + n, next, xp);
                next = false;
            }
            ov.SetPopHints(hints);
        }
    }
}
