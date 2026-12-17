using System;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-17) G1000 d'X-Plane 12: de moment el Cessna 172 SP G1000 de Laminar. Nom de l'avió (FS CONNECTION),
    /// rotatiu NAV del PFD (exterior, interior, polsador i ↔) i la clau de contacte (OFF / R / L / BOTH / START), en els dos
    /// sentits: la posició de la clau la diu X-Plane (sim/cockpit2/engine/actuators/ignition_key, mateix ordre que l'app).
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
        /// <summary>Posició de la clau del motor 1: 0 OFF, 1 R, 2 L, 3 BOTH, 4 START (al fil de la interfície).</summary>
        public event Action<int>? IgnitionChanged;

        const string IgnKeyDr = "sim/cockpit2/engine/actuators/ignition_key";
        const string StarterCmd = "sim/starters/engage_starter_1";
        static readonly string[] IgnCmds = { "sim/magnetos/magnetos_off_1", "sim/magnetos/magnetos_right_1", "sim/magnetos/magnetos_left_1", "sim/magnetos/magnetos_both_1" };
        /// <summary>Ordres del G1000 que fa servir l'app (es resolen en començar la sessió).</summary>
        public static readonly string[] G1kCmdNames =
        {
            "sim/GPS/g1000n1_nav_outer_down", "sim/GPS/g1000n1_nav_outer_up", "sim/GPS/g1000n1_nav_inner_down", "sim/GPS/g1000n1_nav_inner_up",
            "sim/GPS/g1000n1_nav12", "sim/GPS/g1000n1_nav_ff",
        };
        int? _lastIgn;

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
            bool g1k = icao.StartsWith("C172", StringComparison.OrdinalIgnoreCase)
                && (name.Contains("G1000", StringComparison.OrdinalIgnoreCase) || path.Contains("G1000", StringComparison.OrdinalIgnoreCase));
            return (name, g1k);
        }

        /// <summary>Sessió amb el C172 G1000: resol ordres, se subscriu a la clau i escolta fins que canvia l'avió.</summary>
        async Task G1kSessionAsync(string acfName, CancellationToken ct)
        {
            _cmdIds.Clear(); _drIds.Clear(); _drNames.Clear(); _lastIgn = null;
            foreach (var c in G1kCmdNames.Concat(IgnCmds).Append(StarterCmd))
                if (await LookupId("commands", c, ct) is long cid) _cmdIds[c] = cid;
            long did = await LookupId("datarefs", IgnKeyDr, ct) ?? -1;
            if (did >= 0) { _drIds[IgnKeyDr] = did; _drNames[did] = IgnKeyDr; }

            using var ws = new ClientWebSocket();
            await ws.ConnectAsync(new Uri(WsUrl), ct);
            _ws = ws;
            try
            {
                await SubscribeValidAsync(ws, ct);
                SetG1kLoaded(true);
                // (el primer valor pot arribar barrejat amb la resposta de la subscripció: es llegeix un cop a part)
                try
                {
                    using var resp = await _http.GetAsync($"{RestBase}datarefs/{did}/value", ct);
                    if (resp.IsSuccessStatusCode) HandleG1kMessage(Encoding.UTF8.GetBytes("{\"type\":\"dataref_update_values\",\"data\":{\"" + did + "\":" + JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct)).RootElement.GetProperty("data").GetRawText() + "}}"));
                }
                catch (OperationCanceledException) { throw; }
                catch { }
                using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var watch = WatchAcfAsync(acfName, sessionCts.Token);
                var buf = new byte[16 * 1024];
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
            {
                if (!long.TryParse(p.Name.Trim(), out var id) || !_drNames.TryGetValue(id, out var name) || name != IgnKeyDr) continue;
                var v = p.Value;
                if (v.ValueKind == JsonValueKind.Array && v.GetArrayLength() > 0) v = v[0];
                if (v.ValueKind != JsonValueKind.Number) continue;
                int k = Math.Clamp((int)Math.Round(v.GetDouble()), 0, 4);
                if (_lastIgn == k) continue;
                _lastIgn = k;
                Post(() => IgnitionChanged?.Invoke(k));
            }
        }

        /// <summary>Una ordre del G1000 (un toc). Des del fil de la interfície.</summary>
        public void G1kCommand(string cmd, double seconds = 0)
        {
            if (!G1kLoaded || _ws == null || !_cmdIds.TryGetValue(cmd, out var cid)) return;
            _ = SendAsync(new { req_id = NextReq(), type = "command_set_is_active", @params = new { commands = new[] { new { id = cid, is_active = true, duration = seconds } } } });
        }

        /// <summary>
        /// Clau de contacte a una posició (0 OFF, 1 R, 2 L, 3 BOTH, 4 START). START: el motor d'arrencada 2 s, i X-Plane la
        /// torna sola a BOTH (com la clau de molla de l'avió).
        /// </summary>
        public void G1kIgnition(int pos)
        {
            if (pos >= 4) G1kCommand(StarterCmd, 2.0);
            else if (pos >= 0) G1kCommand(IgnCmds[pos]);
        }
    }
}
