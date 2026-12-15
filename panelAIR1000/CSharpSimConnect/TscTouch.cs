using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-15) G3000 de l'MSFS: les TSC flotants funcionen amb el ratolí però no amb el dit (l'MSFS no accepta el tacte
    /// a les finestres pop-out). Com fa MSFS Pop Out Panel Manager: un ganxo global del ratolí veu els clics que Windows fa a partir
    /// d'un toc (porten la marca de tacte); si el toc és dins d'una TSC, l'aturem i el tornem a enviar com a clic de ratolí.
    /// Fora de les TSC, i amb el ratolí, no es toca res.
    /// </summary>
    internal static class TscTouch
    {
        /// <summary>Finestres TSC col·locades (0 = cap). Les posa Form1.GaPopouts.cs cada segon.</summary>
        public static volatile IntPtr[] Targets = Array.Empty<IntPtr>();

        private const uint TOUCH_SIGNATURE = 0xFF515700;   // MI_WP_SIGNATURE: clic de ratolí fet per Windows a partir d'un toc
        private const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_RBUTTONDOWN = 0x0204, WM_RBUTTONUP = 0x0205;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004;
        private const int ClickDelay = 15;

        private delegate IntPtr LowLevelProc(int code, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] private struct MSG { public IntPtr h; public uint msg; public IntPtr w, l; public uint time; public POINT pt; }

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, LowLevelProc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
        [DllImport("kernel32.dll")] private static extern IntPtr GetModuleHandle(string? name);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern void mouse_event(uint f, int x, int y, uint d, IntPtr extra);

        private static readonly LowLevelProc s_proc = Hook;   // (referència viva: Windows la crida)
        private static IntPtr s_hook;
        private static bool s_started;
        private static readonly object s_lock = new();

        /// <summary>Posa el ganxo (un sol cop, en un fil propi perquè la finestra de l'app ocupada no el faci anar lent).</summary>
        public static void EnsureInstalled()
        {
            if (s_started) return;
            s_started = true;
            var t = new Thread(() =>
            {
                s_hook = SetWindowsHookEx(14 /* WH_MOUSE_LL */, s_proc, GetModuleHandle(null), 0);
                while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
            }) { IsBackground = true, Name = "TscTouch" };
            t.Start();
        }

        private static bool InTsc(POINT p)
        {
            foreach (var h in Targets)
                if (h != IntPtr.Zero && IsWindowVisible(h) && GetWindowRect(h, out var r)
                    && p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B) return true;
            return false;
        }

        private static IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code != 0) return CallNextHookEx(s_hook, code, wParam, lParam);
            var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            bool touch = ((uint)info.dwExtraInfo.ToInt64() & 0xFFFFFF00) == TOUCH_SIGNATURE;
            int msg = wParam.ToInt32();
            if (!touch || msg == WM_MOUSEMOVE || !InTsc(info.pt)) return CallNextHookEx(s_hook, code, wParam, lParam);

            switch (msg)
            {
                case WM_RBUTTONDOWN:
                case WM_RBUTTONUP:
                    return (IntPtr)1;   // (dit quiet: Windows en faria un clic dret)
                case WM_LBUTTONDOWN:
                    Task.Run(() =>
                    {
                        lock (s_lock)
                        {
                            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);   // (la finestra pren el focus)
                            Thread.Sleep(ClickDelay);
                            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, IntPtr.Zero);
                            Thread.Sleep(ClickDelay);
                        }
                    });
                    return (IntPtr)1;
                case WM_LBUTTONUP:
                    Task.Run(() =>
                    {
                        Thread.Sleep(ClickDelay * 2);   // (després del LEFTDOWN de dalt)
                        lock (s_lock)
                        {
                            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);
                            Thread.Sleep(ClickDelay);
                            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);
                        }
                    });
                    return (IntPtr)1;
            }
            return CallNextHookEx(s_hook, code, wParam, lParam);
        }
    }
}
