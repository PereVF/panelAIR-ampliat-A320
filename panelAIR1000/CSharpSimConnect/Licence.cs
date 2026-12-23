// Llicències de panelAIR (Pere, 2026-12-15): quatre, un sol punt de control.
//   GA-1000: G1000 + TBM 930 (un pack). Sense ella els modes G1000 i TBM queden tapats amb l'avís de la llicència.
//   MAIN-32: panell principal de l'A320. Sense ella el mode A320 queda tapat amb l'avís de la llicència.
//   PED-32:  pedestal de l'A320 (botó PED) i el menú de mòduls del panell principal (TH, FLAP, SPD BRK, MCDU, ENG MSTR,
//            ECAM CP, PARK BRK, COM1, COM2). Sense PED-32 el botó PED no fa res i el menú no surt.
//   OVH-32:  overhead de l'A320 (botó OVHD). Sense OVH-32 el botó no fa res.
// GA-1000 i MAIN-32 són independents entre elles; PED-32 i OVH-32 són ampliacions de MAIN-32: sense MAIN-32 no compten.
// Sense GA-1000 ni MAIN-32 l'app no s'obre (fora del mode DEMO): surt la finestra d'activació (LicenceForm).
//
// Activació (Pere, 2026-12-17): la botiga (WordPress + WooCommerce) té el complement "panelAIR Licences"
// (licencies/panelair-licences a l'arrel del repositori). En pagar, el client rep un codi per llicència al correu de la
// comanda. A l'app posa aquest correu i el codi; la web el lliga a aquest PC (activar-lo en un altre PC el treu d'aquest).
// La resposta de la web va signada (RSA-SHA256) i es guarda a %APPDATA%\panelAIR\licence.json: sense internet l'app
// funciona amb l'última resposta bona fins a OfflineDays dies. Es torna a comprovar en obrir l'app i cada 6 hores.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace panelAIR1000;

internal static class Licence
{
    /// <summary>true mentre es desenvolupa: totes les llicències actives. Abans de vendre, false.
    /// (Una compilació amb -p:DefineConstants=PANELAIR_LIC fa servir les llicències de debò, per provar-les.)</summary>
#if PANELAIR_LIC || PANELAIR_LICTEST
    const bool DevAllEnabled = false;
#else
    const bool DevAllEnabled = true;
#endif

    public const string ShopUrl = "https://simflightservices.com/shop/air-panels/";
#if PANELAIR_LIC
    // (només a la compilació de prova: PANELAIR_LIC_API apunta a un servidor de proves local)
    static readonly string ApiUrl = Environment.GetEnvironmentVariable("PANELAIR_LIC_API") ?? "https://simflightservices.com/wp-json/panelair/v1/status";
#else
    const string ApiUrl = "https://simflightservices.com/wp-json/panelair/v1/status";
#endif
    /// <summary>Dies que l'app funciona sense poder parlar amb la web (amb l'última resposta bona).</summary>
    public const int OfflineDays = 14;
    public static readonly string[] Names = { "GA-1000", "MAIN-32", "OVH-32", "PED-32" };

    // clau pública de la web (la privada només és al complement de WordPress: licencies/panelair-licences/panelair-key.php)
    const string PublicKeyPem = @"-----BEGIN PUBLIC KEY-----
MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA9RBN+iCmjCPWa3tGFpiR
kZZc3oRvcFDwzZ/JxCbz2CRlfJjnhlbNEQOCzYfeXXbZ0m5dsbjlhmdMbeIyfSBU
lzRN8wuW80HYgcbD8jmlY8V6MSM+3AlHAaIwGBZPJucHeq0HUSRgblKpAk8WQK0R
0HoZX8gHX1HV5H3QuQFc66pkSV8GoYhnfaktL2xGeXo9jkievfZsPeqYVzexsSGV
/7awe+AQVnB7yg3qiwOr5m6D3djpv4+nBPXKt6c7v0i6ntiWH5Wt3a+WvQj8uK0h
Xsj+lCpipGuBCjxVpntsM1BnaWDuK6r+cxcZwm+JVYoSv4SCbxb9kYDtEd7iOLx+
BQIDAQAB
-----END PUBLIC KEY-----";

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
    public static bool DevMode => DevAllEnabled;

    /// <summary>Han canviat les llicències (des d'un fil qualsevol: qui escolti ha de passar al fil de la interfície).</summary>
    public static event Action? Changed;

    // ── Estat guardat ─────────────────────────────────────────────────────────────────────────────────────────────
    public sealed class CodeState { public string Code { get; set; } = ""; public string Licence { get; set; } = ""; public string State { get; set; } = ""; }
    sealed class Store
    {
        public string Email { get; set; } = "";
        public List<string> Codes { get; set; } = new();
        public string Payload { get; set; } = "";   // última resposta bona de la web (base64) i la seva signatura
        public string Sig { get; set; } = "";
    }
    static Store _store = new();
    static readonly object _lock = new();
    /// <summary>Estat de cada codi segons l'última resposta bona (ok / other_pc / revoked / unknown).</summary>
    public static IReadOnlyList<CodeState> Codes { get; private set; } = Array.Empty<CodeState>();
    public static string Email => _store.Email;
    /// <summary>Hora (UTC) de l'última resposta bona de la web; null si no n'hi ha cap.</summary>
    public static DateTime? LastCheck { get; private set; }

#if PANELAIR_LICTEST
    // ── Versió de proves de Pere (2026-12-23), només per a ell: sense web, aquest correu i un codi per llicència.
    //    No es distribueix mai (compilació amb -p:DefineConstants=PANELAIR_LICTEST). Desa a licence-test.json.
    public const bool TestBuild = true;
    const string TestEmail = "pcasellasb@gmail.com";
    static readonly Dictionary<string, string> TestCodes = new() { ["123"] = "GA-1000", ["124"] = "MAIN-32", ["125"] = "OVH-32", ["126"] = "PED-32" };
    static List<CodeState>? TestList() =>
        !string.Equals(_store.Email.Trim(), TestEmail, StringComparison.OrdinalIgnoreCase) ? null
        : _store.Codes.Where(TestCodes.ContainsKey).Select(c => new CodeState { Code = c, Licence = TestCodes[c], State = "ok" }).ToList();
    static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "licence-test.json");
#else
    public const bool TestBuild = false;
    static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "licence.json");
#endif
    /// <summary>OVH-32 i PED-32 són ampliacions de MAIN-32: sense MAIN-32 activa no s'accepten (Pere 2026-12-23).</summary>
    public const string NeedsMainMsg = "Activate MAIN-32 first: OVH-32 and PED-32 only work together with MAIN-32.";

    /// <summary>Identificador d'aquest PC (no canvia en reinstal·lar l'app; sí en reinstal·lar Windows).</summary>
    public static string MachineId { get; } = BuildMachineId();
    static string BuildMachineId()
    {
        string g = "";
        try
        {
            using var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)
                                                     .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            g = k?.GetValue("MachineGuid") as string ?? "";
        }
        catch { }
        if (g == "") g = Environment.MachineName;
        var h = SHA256.HashData(Encoding.UTF8.GetBytes("panelAIR|" + g));
        return Convert.ToHexString(h, 0, 16);   // 32 caràcters
    }

    /// <summary>En obrir l'app: llegeix l'última resposta bona guardada (sense internet).</summary>
    public static void Init()
    {
        try
        {
            if (File.Exists(StorePath)) _store = JsonSerializer.Deserialize<Store>(File.ReadAllText(StorePath)) ?? new Store();
        }
        catch { _store = new Store(); }
        Apply(Current(), fromCache: true);
    }

    /// <summary>Estat dels codis guardats (a la versió de proves, sense signatura).</summary>
    static List<CodeState>? Current() =>
#if PANELAIR_LICTEST
        TestList();
#else
        Verify(_store.Payload, _store.Sig, null, out _);
#endif

    static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
            File.WriteAllText(StorePath, JsonSerializer.Serialize(_store, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    /// <summary>Comprova la resposta: signatura de la web, aquest PC, el correu, el número de la consulta i l'hora.</summary>
    static List<CodeState>? Verify(string payloadB64, string sigB64, string? nonce, out DateTime when)
    {
        when = default;
        if (string.IsNullOrEmpty(payloadB64) || string.IsNullOrEmpty(sigB64)) return null;
        try
        {
            byte[] payload = Convert.FromBase64String(payloadB64), sig = Convert.FromBase64String(sigB64);
            using var rsa = RSA.Create();
            rsa.ImportFromPem(PublicKeyPem);
            if (!rsa.VerifyData(payload, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return null;
            using var doc = JsonDocument.Parse(payload);
            var r = doc.RootElement;
            if (r.GetProperty("machine").GetString() != MachineId) return null;
            if (!string.Equals(r.GetProperty("email").GetString(), _store.Email.Trim().ToLowerInvariant(), StringComparison.Ordinal)) return null;
            if (nonce != null && r.GetProperty("nonce").GetString() != nonce) return null;
            when = DateTimeOffset.FromUnixTimeSeconds(r.GetProperty("time").GetInt64()).UtcDateTime;
            var list = new List<CodeState>();
            foreach (var c in r.GetProperty("codes").EnumerateArray())
                list.Add(new CodeState { Code = c.GetProperty("code").GetString() ?? "", Licence = c.GetProperty("licence").GetString() ?? "", State = c.GetProperty("state").GetString() ?? "" });
            return list;
        }
        catch { return null; }
    }

    static void Apply(List<CodeState>? list, bool fromCache)
    {
        bool ga = false, main = false, ovh = false, ped = false;
        DateTime? when = null;
        if (list != null)
        {
#if PANELAIR_LICTEST
            var w = DateTime.UtcNow;
            bool fresh = true;
#else
            Verify(_store.Payload, _store.Sig, null, out var w);
            // sense internet: l'última resposta bona val OfflineDays dies (i no pot ser del futur: rellotge tocat)
            bool fresh = w > DateTime.UtcNow.AddDays(-OfflineDays) && w < DateTime.UtcNow.AddDays(1);
#endif
            when = w;
            if (fresh)
                foreach (var c in list.Where(c => c.State == "ok" && _store.Codes.Contains(c.Code)))
                {
                    if (c.Licence == "GA-1000") ga = true;
                    else if (c.Licence == "MAIN-32") main = true;
                    else if (c.Licence == "OVH-32") ovh = true;
                    else if (c.Licence == "PED-32") ped = true;
                }
        }
        bool changed = ga != _ga || main != _main || ovh != _ovh || ped != _ped;
        lock (_lock) { _ga = ga; _main = main; _ovh = ovh; _ped = ped; Codes = list ?? new List<CodeState>(); LastCheck = when; }
        if (changed || !fromCache) Changed?.Invoke();
    }

    /// <summary>Llicències llegides d'una altra manera (no es fa servir; queda per compatibilitat).</summary>
    public static void Set(bool ga, bool main, bool ovh, bool ped) { _ga = ga; _main = main; _ovh = ovh; _ped = ped; Changed?.Invoke(); }

    // ── Consulta a la web ─────────────────────────────────────────────────────────────────────────────────────────
    static readonly HttpClient _http = BuildHttp();
    static HttpClient BuildHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        // (el tallafoc de la web rebutja els noms de navegador incomplets: un nom honest passa)
        h.DefaultRequestHeaders.UserAgent.ParseAdd("panelAIR/" + (typeof(Licence).Assembly.GetName().Version?.ToString() ?? "1.0"));
        return h;
    }
    static readonly SemaphoreSlim _busy = new(1, 1);

    /// <summary>Resultat d'una consulta: null si ha anat bé; si no, el motiu (per ensenyar-lo al client).</summary>
    public static async Task<string?> RefreshAsync(string? activateCode = null, string? email = null)
    {
        await _busy.WaitAsync().ConfigureAwait(false);
        try
        {
            var codes = new List<string>(_store.Codes);
            string mail = (email ?? _store.Email).Trim();
            if (activateCode != null)
            {
                activateCode = activateCode.Trim().ToUpperInvariant().Replace(" ", "");
                if (!codes.Contains(activateCode)) codes.Add(activateCode);
            }
            if (mail == "" || codes.Count == 0) return "Enter the e-mail address and the code.";

#if PANELAIR_LICTEST
            if (activateCode != null)
            {
                if (!string.Equals(mail, TestEmail, StringComparison.OrdinalIgnoreCase) || !TestCodes.TryGetValue(activateCode, out var lic))
                    return "This code does not exist for this e-mail address. Use the e-mail address of the order.";
                if ((lic == "OVH-32" || lic == "PED-32") && !_main) return NeedsMainMsg;
            }
            _store.Email = mail;
            _store.Codes = codes.Where(TestCodes.ContainsKey).ToList();
            Save();
            Apply(TestList(), fromCache: false);
            return null;
#else
            string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var body = JsonSerializer.Serialize(new
            {
                email = mail, machine = MachineId, nonce, codes,
                activate = activateCode != null ? new[] { activateCode } : Array.Empty<string>(),
            });
            HttpResponseMessage resp;
            try { resp = await _http.PostAsync(ApiUrl, new StringContent(body, Encoding.UTF8, "application/json")).ConfigureAwait(false); }
            catch { return "No connection with simflightservices.com. Check the internet connection and try again."; }
            string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            if ((int)resp.StatusCode == 429) return "Too many attempts. Wait 10 minutes and try again.";
            if (!resp.IsSuccessStatusCode) return $"The licence server answered {(int)resp.StatusCode}. Try again later.";

            string p, s;
            try
            {
                using var doc = JsonDocument.Parse(text);
                p = doc.RootElement.GetProperty("payload").GetString() ?? "";
                s = doc.RootElement.GetProperty("sig").GetString() ?? "";
            }
            catch { return "The licence server gave an unexpected answer. Try again later."; }

            var oldMail = _store.Email;
            _store.Email = mail;   // (Verify compara amb el correu de la consulta)
            var list = Verify(p, s, nonce, out _);
            if (list == null) { _store.Email = oldMail; return "The licence server answer could not be verified."; }

            // es guarden els codis que existeixen per a aquest correu (un codi equivocat no es queda a la llista)
            _store.Codes = list.Where(c => c.State != "unknown").Select(c => c.Code).ToList();
            _store.Payload = p; _store.Sig = s;
            Save();
            Apply(list, fromCache: false);

            if (activateCode != null)
            {
                var me = list.FirstOrDefault(c => c.Code == activateCode);
                if (me == null || me.State == "unknown") return "This code does not exist for this e-mail address. Use the e-mail address of the order.";
                if (me.State == "revoked") return "This code has been disabled (refunded or cancelled order).";
                if (me.State != "ok") return "The code could not be activated on this PC.";
                // (Pere 2026-12-23) OVH-32 / PED-32 sense MAIN-32: no es queda
                if ((me.Licence == "OVH-32" || me.Licence == "PED-32") && !_main)
                {
                    _store.Codes.Remove(activateCode);
                    Save();
                    Apply(list, fromCache: false);
                    return NeedsMainMsg;
                }
            }
            return null;
#endif
        }
        finally { _busy.Release(); }
    }

    /// <summary>Treu un codi d'aquest PC (només de l'app; a la web queda lligat fins que s'activi en un altre PC).</summary>
    public static void Forget(string code)
    {
        _store.Codes.Remove(code);
        Save();
        Apply(Current(), fromCache: false);
    }

    static System.Threading.Timer? _timer;
    /// <summary>Comprovació en segon pla ara i cada 6 hores (si hi ha codis).</summary>
    public static void StartBackgroundChecks()
    {
        _timer ??= new System.Threading.Timer(_ => { if (_store.Codes.Count > 0) _ = RefreshAsync(); }, null, TimeSpan.FromSeconds(5), TimeSpan.FromHours(6));
    }
}
