using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-26) ToLiss: lectura ràpida per UDP (RREF) i COM escrit directament. Idea i mesures de la sessió de
    /// l'SFSmonitor: l'API web només envia els canvis cada ~175 ms (no es pot canviar); per RREF X-Plane els envia cada
    /// ~43 ms (al ritme dels seus fotogrames). Només per a l'FCU, l'EFIS, el ND i les pantalles de l'RMP; la resta
    /// continua pel WebSocket. Si X-Plane no respon per UDP en 1,5 s, tot va pel WebSocket com abans.
    /// </summary>
    internal sealed partial class XPlaneLink
    {
        const int RrefHz = 30, RrefStrLen = 10;
        const string ComStbyDr = "sim/cockpit2/radios/actuators/com{0}_standby_frequency_hz_833";

        /// <summary>Datarefs del ToLiss que es llegeixen per RREF (els que existeixen; tots numèrics d'un sol valor, menys els textos de l'RMP).</summary>
        static IEnumerable<string> RrefCandidates()
        {
            foreach (var n in ReadDatarefs.Take(14)) yield return n;   // baròmetre i pantalla de l'FCU (fins a VSdashed)
            yield return "AirbusFBW/ALT100_1000";
            foreach (var l in LightMap) if (l.id.StartsWith("MIP_FCU_") || l.id.StartsWith("MIP_EFIS_")) yield return l.dataref;
            foreach (var p in PosMap) if (p.id.StartsWith("MIP_ND_") || p.id.StartsWith("MIP_EFIS_")) yield return p.dataref;
            foreach (var s in RrefStrings) yield return s;
            yield return string.Format(ComStbyDr, 1); yield return string.Format(ComStbyDr, 2);
        }
        static readonly HashSet<string> RrefStrings = new()
        {
            "AirbusFBW/RMP1/ActiveWindowString", "AirbusFBW/RMP1/StandbyWindowString",
            "AirbusFBW/RMP2/ActiveWindowString", "AirbusFBW/RMP2/StandbyWindowString",
            "AirbusFBW/RMP3/ActiveWindowString", "AirbusFBW/RMP3/StandbyWindowString",
        };

        readonly object _msgLock = new();
        UdpClient? _udp;
        List<(string name, int ch)> _rr = new();
        readonly Dictionary<string, char[]> _rrStr = new();
        readonly Dictionary<string, double> _rrLast = new();
        readonly Dictionary<string, string> _rrIds = new();   // (nom → id de l'API; còpia pròpia: _drIds es pot tocar des d'un altre fil)
        TaskCompletionSource<bool>? _rrefFirst;
        volatile bool _rrefFeed;   // (els valors es passen a l'app només un cop la sessió està carregada: RrefFeedOn)

        /// <summary>A partir d'ara els valors de l'RREF van a l'app (tots, com si haguessin canviat).</summary>
        void RrefFeedOn() => _rrefFeed = true;

        /// <summary>
        /// (Pere 2026-12-26) FlightFactor: les cel·les de l'FCU, l'EFIS (baròmetre, llums, ND), l'RMP i l'ATC, i els valors de
        /// l'FCU1. Només els d'un sol número (value_type float / int / double, a _ffScalar); les llistes i els textos, pel WebSocket.
        /// </summary>
        IEnumerable<string> FfRrefCandidates()
        {
            static bool Fast(string n) => n.Contains("/FCU_") || n.Contains("/EFIS_") || n.Contains("/RMP") || n.Contains("/ATC_Code") || n.StartsWith(FcuP);
            foreach (var n in FfDigitReads()) if (Fast(n)) yield return n;
            foreach (var n in FfReadsExtra) if (Fast(n)) yield return n;
            foreach (var (id, ex) in FfLights)
                if (id.StartsWith("MIP_FCU_") || id.StartsWith("MIP_EFIS_") || id.StartsWith("PED_RMP") || id.StartsWith("RMP_"))
                    foreach (var s in TlSpecs(ex)) yield return s;
            foreach (var (id, dr, _) in FfPos) if (id.StartsWith("MIP_ND_") || id.StartsWith("MIP_EFIS_")) yield return dr;
        }
        /// <summary>Datarefs del FF d'un sol número (value_type de l'API).</summary>
        readonly HashSet<string> _ffScalar = new();
        Action<byte[]> _rrHandle = _ => { };

        /// <summary>Comença la lectura per RREF dels datarefs de RrefCandidates que l'API ha trobat. Retorna els noms que llegeix (buit si X-Plane no respon).</summary>
        Task<HashSet<string>> StartRrefAsync(CancellationToken ct) => StartRrefAsync(RrefCandidates(), HandleMessage, ct);

        /// <summary>Comença la lectura per RREF dels candidats que l'API ha trobat; els valors van a handle (com un missatge del WebSocket).</summary>
        async Task<HashSet<string>> StartRrefAsync(IEnumerable<string> cands, Action<byte[]> handle, CancellationToken ct)
        {
            var names = new HashSet<string>(cands.Where(n => n.IndexOf('[') < 0 && _drIds.ContainsKey(n) && _drNames.ContainsValue(n)));
            _rrHandle = handle;
            if (names.Count == 0) return names;
            try
            {
                var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                var rr = new List<(string, int)>();
                _rrStr.Clear(); _rrLast.Clear(); _rrIds.Clear(); _rrefFeed = false;
                foreach (var n in names) _rrIds[n] = _drIds[n].ToString(CultureInfo.InvariantCulture);
                foreach (var n in names)
                    if (RrefStrings.Contains(n)) { _rrStr[n] = new char[RrefStrLen]; for (int i = 0; i < RrefStrLen; i++) rr.Add((n, i)); }
                    else rr.Add((n, -1));
                _rr = rr; _udp = udp;
                _rrefFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                RrefSend(udp, RrefHz);
                _ = Task.Run(() => RrefLoop(udp, rr, ct));
                if (await Task.WhenAny(_rrefFirst.Task, Task.Delay(1500, ct)) == _rrefFirst.Task) return names;
            }
            catch (OperationCanceledException) { StopRref(); throw; }
            catch { }
            StopRref();
            return new HashSet<string>();
        }

        void RrefSend(UdpClient udp, int hz)
        {
            var ep = new IPEndPoint(IPAddress.Loopback, 49000);
            var rr = _rr;
            for (int i = 0; i < rr.Count; i++)
            {
                var (name, ch) = rr[i];
                var b = new byte[413];   // "RREF\0" + freqüència (int) + índex (int) + nom (400)
                Encoding.ASCII.GetBytes("RREF").CopyTo(b, 0);
                BitConverter.GetBytes(hz).CopyTo(b, 5);
                BitConverter.GetBytes(i).CopyTo(b, 9);
                var nb = Encoding.ASCII.GetBytes(ch < 0 ? name : $"{name}[{ch}]");
                Array.Copy(nb, 0, b, 13, Math.Min(nb.Length, 399));
                try { udp.Send(b, b.Length, ep); } catch { }
            }
        }

        /// <summary>
        /// Rep els paquets ("RREF" + 1 byte, i parelles índex int / valor float) i els fa passar pel mateix camí que el
        /// WebSocket (HandleMessage), com si fos un missatge de l'API amb només els valors que han canviat.
        /// </summary>
        async Task RrefLoop(UdpClient udp, List<(string name, int ch)> rr, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _udp == udp)
            {
                byte[] d;
                try { d = (await udp.ReceiveAsync(ct)).Buffer; } catch { break; }
                if (d.Length < 13 || d[0] != 'R' || d[1] != 'R' || d[2] != 'E' || d[3] != 'F') continue;
                _rrefFirst?.TrySetResult(true);
                if (!_rrefFeed) continue;
                var changed = new Dictionary<string, object>();
                var strDirty = new HashSet<string>();
                for (int o = 5; o + 8 <= d.Length; o += 8)
                {
                    int ix = BitConverter.ToInt32(d, o);
                    if (ix < 0 || ix >= rr.Count) continue;
                    double v = BitConverter.ToSingle(d, o + 4);
                    var (name, ch) = rr[ix];
                    if (ch < 0)
                    {
                        if (_rrLast.TryGetValue(name, out var old) && old == v) continue;
                        _rrLast[name] = v;
                        if (_rrIds.TryGetValue(name, out var id)) changed[id] = v;
                    }
                    else if (_rrStr.TryGetValue(name, out var arr))
                    {
                        char c = (char)Math.Clamp((int)v, 0, 255);
                        if (arr[ch] != c || !_rrLast.ContainsKey(name)) { arr[ch] = c; strDirty.Add(name); }
                    }
                }
                foreach (var name in strDirty)
                {
                    _rrLast[name] = 0;
                    if (_rrIds.TryGetValue(name, out var id))
                        changed[id] = Convert.ToBase64String(Encoding.ASCII.GetBytes(new string(_rrStr[name]).Split('\0')[0]));
                }
                if (changed.Count == 0) continue;
                try
                {
                    var msg = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["type"] = "dataref_update_values", ["data"] = changed });
                    lock (_msgLock) _rrHandle(msg);
                }
                catch { }
            }
        }

        void StopRref()
        {
            var udp = _udp;
            _udp = null; _rrefFeed = false;
            if (udp == null) return;
            RrefSend(udp, 0);   // freqüència 0 = deixar d'enviar
            try { udp.Dispose(); } catch { }
        }

        // ── COM del ToLiss escrit directament ──
        // X-Plane accepta com a molt una ordre de l'RMP per fotograma (a l'SFSmonitor, 5 tocs cada 30 ms → 3 passos):
        // girant de pressa es perdien passos. S'escriu comN_standby_frequency_hz_833 i el ToLiss ho mostra a l'instant.
        // Només quan la finestra STBY de l'RMP mostra aquella COM (tecla VHF1 / VHF2 encesa); si no, les ordres de sempre.
        readonly object _tolComLock = new();
        readonly long[] _tolComLast = new long[4], _tolComAt = new long[4];

        bool TolComWrite(int u, string cmd)
        {
            bool inner = cmd is "INC_FINE" or "DEC_FINE";
            if (!inner && cmd is not ("INC" or "DEC")) return false;
            string p = RmpP(u);
            int com;
            lock (_values)
            {
                bool L(string k) => _lastLights.TryGetValue(p + k, out var on) && on;
                com = L("VHF1") ? 1 : L("VHF2") ? 2 : 0;
                if (com == 0) return false;
                string dr = string.Format(ComStbyDr, com);
                if (!_values.TryGetValue(dr, out var curD) || !_drIds.ContainsKey(dr)) return false;
                long cur = (long)Math.Round(curD);
                string win = _lastDisp.TryGetValue(p + "STBY", out var w) ? w.Trim() : "";
                if (cur < 118000 || win != (cur / 1000.0).ToString("000.000", CultureInfo.InvariantCulture)) return false;
                lock (_tolComLock)
                {
                    long now = Environment.TickCount64;
                    // girant seguit, es parteix de l'últim valor escrit (la lectura arriba una mica més tard)
                    long f = now - _tolComAt[com] < 600 && _tolComLast[com] > 0 ? _tolComLast[com] : cur;
                    int dir = cmd.StartsWith("INC") ? 1 : -1;
                    f = inner ? Next833(f, dir) : NextMhz(f, dir);
                    _tolComLast[com] = f; _tolComAt[com] = now;
                    _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { new { id = _drIds[dr], value = (double)f } } } });
                }
            }
            return true;
        }

        /// <summary>Canals de 8,33 kHz (noms en kHz): dins de cada 25 kHz, .x00 .x05 .x10 .x15 (com el ToLiss: 120.110 → 120.115).</summary>
        static readonly int[] Ch833 = BuildCh833();
        static int[] BuildCh833()
        {
            var l = new List<int>();
            for (int h = 0; h < 1000; h += 25) for (int k = 0; k <= 15; k += 5) l.Add(h + k);
            return l.ToArray();
        }
        static long Next833(long khz, int d)
        {
            long mhz = khz / 1000; int k = (int)(khz % 1000);
            int i = Array.BinarySearch(Ch833, k);
            if (i < 0) { i = ~i; if (d > 0) i--; }   // (entre canals: cap al següent en la direcció del gir)
            i = ((i + d) % Ch833.Length + Ch833.Length) % Ch833.Length;   // dona la volta dins del MHz
            return mhz * 1000 + Ch833[i];
        }
        static long NextMhz(long khz, int d)
        {
            long mhz = khz / 1000 + d;
            if (mhz > 136) mhz = 118; else if (mhz < 118) mhz = 136;
            return mhz * 1000 + khz % 1000;
        }
    }
}
