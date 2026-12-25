using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-25, plug &amp; fly) Pantalla 4K del panelAIR sense passar per la Configuració de Windows: la posa al costat
    /// de la pantalla principal que diu el client (a l'esquerra, a sota, a la dreta o a sobre) i amb el text al 200 %.
    /// Fa servir l'API de configuració de pantalles de Windows (QueryDisplayConfig / SetDisplayConfig, la mateixa que fa
    /// servir la Configuració). L'escala no té funció pública: es fa amb DisplayConfigSetDeviceInfo i el tipus -4, el que fa
    /// servir la mateixa Configuració de Windows (Windows 10 1607 o més nou). Si alguna cosa falla, no es canvia res i es
    /// torna false (l'assistent obre llavors la Configuració de Windows).
    /// </summary>
    internal static class DisplaySetup
    {
        public enum Side { Left, Below, Right, Above }

        /// <summary>La pantalla 4K del panelAIR (no la principal), o null.</summary>
        public static Screen? Panel4K() =>
            Screen.AllScreens.FirstOrDefault(s => !s.Primary && s.Bounds.Width == 3840 && s.Bounds.Height == 2160);

        /// <summary>Posa la pantalla 4K al costat <paramref name="side"/> de la principal, centrada, i ho desa a Windows.</summary>
        public static bool Place(Side side)
        {
            try
            {
                var sc = Panel4K();
                if (sc == null || !Query(out var paths, out var modes)) return false;
                int pi = -1, pm = -1, km = -1;
                for (int i = 0; i < paths.Length; i++)
                {
                    int m = (int)paths[i].sourceModeInfoIdx;
                    if (m < 0 || m >= modes.Length || modes[m].infoType != 1 /*SOURCE*/) continue;
                    if (modes[m].posX == 0 && modes[m].posY == 0) pm = m;      // (la principal és sempre a 0,0)
                    if (SourceName(paths[i]).Equals(sc.DeviceName, StringComparison.OrdinalIgnoreCase)) { pi = i; km = m; }
                }
                if (pi < 0 || pm < 0 || km < 0 || pm == km) return false;
                int W = (int)modes[pm].width, H = (int)modes[pm].height, w = (int)modes[km].width, h = (int)modes[km].height;
                (int x, int y) = side switch
                {
                    Side.Left => (-w, (H - h) / 2),
                    Side.Right => (W, (H - h) / 2),
                    Side.Above => ((W - w) / 2, -h),
                    _ => ((W - w) / 2, H),
                };
                modes[km].posX = x; modes[km].posY = y;
                const uint SDC_APPLY = 0x80, SDC_USE_SUPPLIED = 0x20, SDC_SAVE = 0x200, SDC_ALLOW_CHANGES = 0x400;
                return SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, SDC_APPLY | SDC_USE_SUPPLIED | SDC_SAVE | SDC_ALLOW_CHANGES) == 0;
            }
            catch { return false; }
        }

        static readonly int[] DpiSteps = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

        /// <summary>Text de la pantalla 4K al 200 % (com a la Configuració de Windows: "Escala").</summary>
        public static bool SetScale200()
        {
            try
            {
                var sc = Panel4K();
                if (sc == null || !Query(out var paths, out _)) return false;
                var p = paths.FirstOrDefault(x => SourceName(x).Equals(sc.DeviceName, StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrEmpty(SourceName(p))) return false;
                var get = new DpiGet { header = MakeHeader(-3, Marshal.SizeOf<DpiGet>(), p) };
                if (DisplayConfigGetDeviceInfo(ref get) != 0) return false;
                // escala actual (en %) → posició a la llista; la recomanada és la posició actual menys "cur"
                int cur = CurrentScale(sc);
                int curIdx = Array.IndexOf(DpiSteps, cur);
                if (curIdx < 0) curIdx = Array.FindLastIndex(DpiSteps, v => v <= cur);
                if (curIdx < 0) return false;
                int recIdx = curIdx - get.cur;
                int rel = Math.Clamp(Array.IndexOf(DpiSteps, 200) - recIdx, get.min, get.max);
                if (rel == get.cur) return true;
                var set = new DpiSet { header = MakeHeader(-4, Marshal.SizeOf<DpiSet>(), p), scaleRel = rel };
                return DisplayConfigSetDeviceInfo(ref set) == 0;
            }
            catch { return false; }
        }

        /// <summary>Escala actual d'una pantalla, en % (96 dpi = 100 %).</summary>
        public static int CurrentScale(Screen sc)
        {
            var c = new POINT { x = sc.Bounds.Left + sc.Bounds.Width / 2, y = sc.Bounds.Top + sc.Bounds.Height / 2 };
            return GetDpiForMonitor(MonitorFromPoint(c, 2), 0, out uint dx, out _) == 0 ? (int)Math.Round(dx * 100 / 96.0) : 100;
        }

        // ── API de Windows ──
        static bool Query(out PathInfo[] paths, out ModeInfo[] modes)
        {
            paths = Array.Empty<PathInfo>(); modes = Array.Empty<ModeInfo>();
            const uint QDC_ONLY_ACTIVE_PATHS = 2;
            for (int tries = 0; tries < 3; tries++)
            {
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint np, out uint nm) != 0) return false;
                paths = new PathInfo[np]; modes = new ModeInfo[nm];
                int r = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
                if (r == 122 /*ERROR_INSUFFICIENT_BUFFER: ha canviat entremig*/) continue;
                if (r != 0) return false;
                Array.Resize(ref paths, (int)np); Array.Resize(ref modes, (int)nm);
                return true;
            }
            return false;
        }

        static string SourceName(PathInfo p)
        {
            if (p.sourceAdapterLow == 0 && p.sourceAdapterHigh == 0 && p.sourceId == 0 && p.targetId == 0) return "";
            var n = new SourceDeviceName { header = new Header { type = 1, size = (uint)Marshal.SizeOf<SourceDeviceName>(), adapterLow = p.sourceAdapterLow, adapterHigh = p.sourceAdapterHigh, id = p.sourceId } };
            return DisplayConfigGetDeviceInfo(ref n) == 0 ? n.viewGdiDeviceName : "";
        }

        static Header MakeHeader(int type, int size, PathInfo p) =>
            new Header { type = type, size = (uint)size, adapterLow = p.sourceAdapterLow, adapterHigh = p.sourceAdapterHigh, id = p.sourceId };

        [StructLayout(LayoutKind.Sequential)]
        struct PathInfo
        {
            public uint sourceAdapterLow; public int sourceAdapterHigh; public uint sourceId; public uint sourceModeInfoIdx; public uint sourceStatusFlags;
            public uint targetAdapterLow; public int targetAdapterHigh; public uint targetId; public uint targetModeInfoIdx;
            public uint outputTechnology, rotation, scaling, refreshNum, refreshDen, scanLineOrdering; public int targetAvailable; public uint targetStatusFlags;
            public uint flags;
        }

        [StructLayout(LayoutKind.Explicit, Size = 64)]
        struct ModeInfo
        {
            [FieldOffset(0)] public uint infoType;
            [FieldOffset(4)] public uint id;
            [FieldOffset(8)] public uint adapterLow;
            [FieldOffset(12)] public int adapterHigh;
            // (mode de la font: amplada, alçada, format i posició a l'escriptori)
            [FieldOffset(16)] public uint width;
            [FieldOffset(20)] public uint height;
            [FieldOffset(24)] public uint pixelFormat;
            [FieldOffset(28)] public int posX;
            [FieldOffset(32)] public int posY;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Header { public int type; public uint size; public uint adapterLow; public int adapterHigh; public uint id; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SourceDeviceName { public Header header; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName; }

        [StructLayout(LayoutKind.Sequential)]
        struct DpiGet { public Header header; public int min, cur, max; }

        [StructLayout(LayoutKind.Sequential)]
        struct DpiSet { public Header header; public int scaleRel; }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPaths, out uint numModes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPaths, [Out] PathInfo[] paths, ref uint numModes, [Out] ModeInfo[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int SetDisplayConfig(uint numPaths, [In] PathInfo[] paths, uint numModes, [In] ModeInfo[] modes, uint flags);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName info);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref DpiGet info);
        [DllImport("user32.dll")] static extern int DisplayConfigSetDeviceInfo(ref DpiSet info);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint dpiX, out uint dpiY);
    }
}
