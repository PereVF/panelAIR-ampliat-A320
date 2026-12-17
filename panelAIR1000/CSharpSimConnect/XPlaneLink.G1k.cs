using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-17) G1000 d'X-Plane 12: el Cessna 172 SP G1000 de Laminar. Només transport: nom de l'avió (FS CONNECTION),
    /// ordres, escriptura de datarefs i lectura (subscripció) dels datarefs que demana l'app. Què vol dir cada cosa és a
    /// Form1.XpC172.cs (codi propi, separat del de l'MSFS).
    /// </summary>
    internal sealed partial class XPlaneLink
    {
        /// <summary>Nom de l'avió carregat a X-Plane (sim/aircraft/view/acf_ui_name), "" si no se sap.</summary>
        public string AcfName { get; private set; } = "";
        /// <summary>Canvi del nom de l'avió (al fil de la interfície).</summary>
        public event Action<string>? AcfNameChanged;
        /// <summary>true = hi ha el C172 G1000 carregat i l'enllaç connectat.</summary>
        public bool G1kLoaded { get; private set; }
        /// <summary>C172 G1000 carregat / no carregat (al fil de la interfície).</summary>
        public event Action<bool>? G1kChanged;
        /// <summary>Valor nou d'un dataref de G1kReads (nom, valors; un sol valor si no és una llista) (al fil de la interfície).</summary>
        public event Action<string, double[]>? G1kValue;
        /// <summary>Datarefs que l'app vol llegir amb el C172 (els posa Form1.XpC172.cs abans de Start).</summary>
        public static string[] G1kReads = Array.Empty<string>();

        readonly Dictionary<string, double[]> _g1kLast = new();

        void SetAcfName(string n)
        {
            if (AcfName == n) return;
            AcfName = n;
            Post(() => AcfNameChanged?.Invoke(n));
        }

        void SetG1kLoaded(bool on)
        {
            if (G1kLoaded == on) return;
            G1kLoaded = on;
            Post(() => G1kChanged?.Invoke(on));
        }

        /// <summary>Text d'un dataref de bytes (base64, acabat en zeros); "" si no es pot llegir.</summary>
        async Task<string> ReadStringDrAsync(string name, CancellationToken ct)
        {
            if (await LookupId("datarefs", name, ct) is not long id) return "";
            using var resp = await _http.GetAsync($"{RestBase}datarefs/{id}/value", ct);
            if (!resp.IsSuccessStatusCode) return "";
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
            if (!doc.RootElement.TryGetProperty("data", out var d) || d.ValueKind != JsonValueKind.String) return "";
            try { return Encoding.Latin1.GetString(Convert.FromBase64String(d.GetString() ?? "")).Split('\0')[0].Trim(); }
            catch { return ""; }
        }

        /// <summary>Nom de l'avió i si és el C172 G1000 (ICAO C172 i G1000 al nom o al fitxer .acf).</summary>
        async Task<(string name, bool c172g1k)> ReadAcfAsync(CancellationToken ct)
        {
            string name = await ReadStringDrAsync("sim/aircraft/view/acf_ui_name", ct);
            string icao = await ReadStringDrAsync("sim/aircraft/view/acf_ICAO", ct);
            string path = await ReadStringDrAsync("sim/aircraft/view/acf_relative_path", ct);
            // (Pere 2026-12-17) C172 i Baron 58 (BE58) amb el G1000 de Laminar (g1000n1 / g1000n3)
            bool g1k = (icao.StartsWith("C172", StringComparison.OrdinalIgnoreCase) || icao.StartsWith("BE58", StringComparison.OrdinalIgnoreCase))
                && (name.Contains("G1000", StringComparison.OrdinalIgnoreCase) || path.Contains("G1000", StringComparison.OrdinalIgnoreCase));
            return (name, g1k);
        }

        /// <summary>Tots els noms → id d'un tipus (datarefs o commands), d'una sola petició.</summary>
        async Task<Dictionary<string, long>> AllIdsAsync(string kind, CancellationToken ct)
        {
            var map = new Dictionary<string, long>();
            using var resp = await _http.GetAsync($"{RestBase}{kind}?fields=id,name", ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
            foreach (var e in doc.RootElement.GetProperty("data").EnumerateArray())
                if (e.TryGetProperty("name", out var n) && n.GetString() is string s && e.TryGetProperty("id", out var i) && i.TryGetInt64(out long id))
                    map[s] = id;
            return map;
        }

        /// <summary>Sessió amb el C172 G1000: resol noms, se subscriu i escolta fins que canvia l'avió.</summary>
        async Task G1kSessionAsync(string acfName, CancellationToken ct)
        {
            _cmdIds.Clear(); _drIds.Clear(); _drNames.Clear(); _g1kLast.Clear();
            foreach (var kv in await AllIdsAsync("commands", ct)) _cmdIds[kv.Key] = kv.Value;
            foreach (var kv in await AllIdsAsync("datarefs", ct)) _drIds[kv.Key] = kv.Value;
            foreach (var n in G1kReads) if (_drIds.TryGetValue(n, out var id)) _drNames[id] = n;

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri(WsUrl), ct);
            _ws = ws;
            try
            {
                await SubscribeValidAsync(ws, ct);
                SetG1kLoaded(true);
                // (els primers valors poden arribar barrejats amb la resposta de la subscripció: es llegeixen un cop a part)
                foreach (var (id, n) in _drNames.ToList())
                {
                    try
                    {
                        using var resp = await _http.GetAsync($"{RestBase}datarefs/{id}/value", ct);
                        if (!resp.IsSuccessStatusCode) continue;
                        using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct));
                        if (doc.RootElement.TryGetProperty("data", out var v)) G1kSetValue(n, v);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { }
                }
                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var watch = WatchAcfAsync(acfName, sessionCts.Token);
                var buf = new byte[64 * 1024];
                var msg = new System.IO.MemoryStream();
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested && !watch.IsCompleted)
                {
                    var recv = ws.ReceiveAsync(new ArraySegment<byte>(buf), sessionCts.Token);
                    if (await Task.WhenAny(recv, watch) == watch) break;   // l'avió ha canviat
                    var r = await recv;
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    msg.Write(buf, 0, r.Count);
                    if (!r.EndOfMessage) continue;
                    try { HandleG1kMessage(msg.ToArray()); } catch { }
                    msg.SetLength(0);
                }
                sessionCts.Cancel();
            }
            finally
            {
                _ws = null;
                SetG1kLoaded(false);
                try { if (ws.State == WebSocketState.Open) await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch { }
            }
        }

        /// <summary>Acaba quan l'avió carregat ja no és el mateix (comprovació cada 5 s).</summary>
        async Task WatchAcfAsync(string acfName, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(5000, ct); } catch { return; }
                try { var (n, g) = await ReadAcfAsync(ct); if (!g || n != acfName) return; }
                catch (OperationCanceledException) { return; }
                catch { return; }
            }
        }

        void HandleG1kMessage(byte[] data)
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var t) || t.GetString() != "dataref_update_values") return;
            if (!root.TryGetProperty("data", out var d) || d.ValueKind != JsonValueKind.Object) return;
            foreach (var p in d.EnumerateObject())
                if (long.TryParse(p.Name.Trim(), out var id) && _drNames.TryGetValue(id, out var name)) G1kSetValue(name, p.Value);
        }

        /// <summary>Valor d'un dataref (número o llista): si ha canviat, l'envia a l'app.</summary>
        void G1kSetValue(string name, JsonElement v)
        {
            double[] vals;
            if (v.ValueKind == JsonValueKind.Number) vals = new[] { v.GetDouble() };
            else if (v.ValueKind == JsonValueKind.Array) vals = v.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number ? e.GetDouble() : 0).ToArray();
            else return;
            lock (_g1kLast)
            {
                if (_g1kLast.TryGetValue(name, out var old) && old.SequenceEqual(vals)) return;
                _g1kLast[name] = vals;
            }
            Post(() => G1kValue?.Invoke(name, vals));
        }

        /// <summary>Una ordre (un toc; amb <paramref name="seconds"/> &gt; 0, mantinguda aquest temps). Des del fil de la interfície.</summary>
        public void G1kCommand(string cmd, double seconds = 0)
        {
            if (!G1kLoaded || _ws == null || !_cmdIds.TryGetValue(cmd, out var cid)) return;
            _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = true, duration = seconds } } } });
        }

        /// <summary>Com G1kCommand, però espera (fins a <paramref name="ms"/>) que l'ordre hagi sortit (en tancar l'app).</summary>
        public void G1kCommandAndWait(string cmd, int ms = 1000)
        {
            if (!G1kLoaded || _ws == null || !_cmdIds.TryGetValue(cmd, out var cid)) return;
            try { SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = true, duration = 0.0 } } } }).Wait(ms); }
            catch { }
        }

        /// <summary>Escriu un dataref (amb <paramref name="index"/>, un element d'una llista).</summary>
        public void G1kSetDataref(string name, double value, int? index = null)
        {
            if (!G1kLoaded || _ws == null || !_drIds.TryGetValue(name, out var did)) return;
            object dr = index is int i ? new { id = did, value, index = i } : new { id = did, value };
            _ = SendAsync(new { req_id = NextReq(), type = "dataref_set_values", @params = new { datarefs = new[] { dr } } });
        }

        /// <summary>Ordre mantinguda (true: comença; false: es deixa anar), com una tecla premuda.</summary>
        public void G1kHold(string cmd, bool active)
        {
            if (_ws == null || !_cmdIds.TryGetValue(cmd, out var cid)) return;
            _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = active } } } });
        }

        /// <summary>Torna a enviar a l'app l'últim valor de tots els datarefs (l'app torna al C172 després de l'MSFS).</summary>
        public void G1kRepost()
        {
            List<KeyValuePair<string, double[]>> all;
            lock (_g1kLast) all = _g1kLast.ToList();
            foreach (var kv in all) Post(() => G1kValue?.Invoke(kv.Key, kv.Value));
        }

        /// <summary>Hi ha aquesta ordre a l'avió carregat?</summary>
        public bool G1kHasCommand(string cmd) => _cmdIds.ContainsKey(cmd);
    }
}
