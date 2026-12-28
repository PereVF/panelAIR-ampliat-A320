// Llicències de panelAIR. (Pere 2026-12-24) Dues, independents entre elles:
//   G1000: modes G1000 i TBM 930.
//   A320:  l'A320 sencer (panell principal, overhead, pedestal i mòduls).
// (Abans, del 2026-12-15 al 2026-12-24, n'eren quatre: GA-1000, MAIN-32, OVH-32 i PED-32. Una resposta de la web amb els
//  noms vells encara es llegeix: GA-1000 = G1000; MAIN-32 = A320.)
// Sense cap de les dues l'app entra en mode DEMO (finestra, 10 minuts). Amb només una, el mode de l'altra es pot provar
// 10 minuts cada cop que s'obre l'app (Form1.Licence.cs) i després queda tapat amb l'avís de la llicència.
//
// Activació (Pere, 2026-12-17): la botiga (WordPress + WooCommerce) té el complement "panelAIR Licences"
// (licencies/panelair-licences a l'arrel del repositori). En pagar, el client rep un codi per llicència al correu de la
// comanda. A l'app posa aquest correu i el codi; la web el lliga a aquest PC (activar-lo en un altre PC el treu d'aquest).
// La resposta de la web va signada (RSA-SHA256) i es guarda a %APPDATA%\panelAIR\licence.json: sense internet l'app
// funciona amb l'última resposta bona fins a OfflineDays dies. Es torna a comprovar en obrir l'app i cada 6 hores (si falla,
// cada 5 minuts, perquè torni a funcionar tan bon punt hi ha internet). (Pere 2026-12-28) A partir de WarnDays dies sense
// poder parlar amb la web, l'app avisa: "connecta aquest PC a internet abans del dia tal".
// (Pere 2026-12-28) Codi de per vida: si a SFS li passa alguna cosa, l'interruptor de seguretat del complement converteix
// totes les llicències en llicències de per vida. Cada client rep per correu un codi PANELAIR-LIFE-... (i l'app el recull
// sola en la resposta de la web). Aquest codi va signat amb la mateixa clau, no porta cap PC ni cap data: l'app el comprova
// sola, sense internet, en qualsevol PC i per sempre. Un cop guardat, la web ja no fa cap falta.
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
    /// <summary>(Pere 2026-12-28) Dies sense parlar amb la web a partir dels quals l'app avisa que cal connectar-se.</summary>
    public const int WarnDays = 10;
    public static readonly string[] Names = { "G1000", "A320" };
    const string LifePrefix = "PANELAIR-LIFE-";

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

    static bool _ga, _a320;
    /// <summary>Llicència G1000: modes G1000 i TBM 930.</summary>
    public static bool Ga => DevAllEnabled || _ga;
    /// <summary>Llicència A320: l'A320 sencer (panell principal, overhead, pedestal i mòduls).</summary>
    public static bool A320 => DevAllEnabled || _a320;
    /// <summary>Alguna de les dues: sense cap, l'app entra en mode DEMO.</summary>
    public static bool Any => Ga || A320;
    public static bool DevMode => DevAllEnabled;
    /// <summary>(Pere 2026-12-24) L'app és en mode DEMO (la posa frmMain): s'hi pot provar tot l'A320.</summary>
    public static bool Demo { get; set; }
    /// <summary>(Pere 2026-12-24) Prova de 10 minuts de l'A320 sense la seva llicència (la posa frmMain).</summary>
    public static bool A320Trial { get; set; }
    /// <summary>L'A320 es pot fer servir sencer: amb la llicència, en DEMO o durant la prova (la finestra de llicències
    /// continua mirant A320, la llicència activada de veritat).</summary>
    public static bool UseA320 => Demo || A320Trial || A320;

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
        public string Life { get; set; } = "";      // codi de per vida (PANELAIR-LIFE-...), si n'hi ha
    }
    static Store _store = new();
    static readonly object _lock = new();
    /// <summary>Estat de cada codi segons l'última resposta bona (ok / other_pc / revoked / unknown).</summary>
    public static IReadOnlyList<CodeState> Codes { get; private set; } = Array.Empty<CodeState>();
    public static string Email => _store.Email;
    /// <summary>Hora (UTC) de l'última resposta bona de la web; null si no n'hi ha cap.</summary>
    public static DateTime? LastCheck { get; private set; }

    /// <summary>Hi ha un codi de per vida bo en aquest PC (amb alguna llicència).</summary>
    public static bool Lifetime { get; private set; }
    /// <summary>Llicències del codi de per vida (buida si no n'hi ha).</summary>
    public static IReadOnlyList<string> LifeLicences { get; private set; } = Array.Empty<string>();
    /// <summary>El codi de per vida guardat (per copiar-lo i guardar-lo), o "".</summary>
    public static string LifeCode => Lifetime ? _store.Life : "";
    /// <summary>Llicències que aquest PC té (codi "ok") però que fa més d'OfflineDays dies que la web no confirma: tornen a
    /// funcionar en connectar-se a internet.</summary>
    public static IReadOnlyList<string> NeedsInternet { get; private set; } = Array.Empty<string>();
    /// <summary>(Pere 2026-12-28) Avís: fa WarnDays dies que no es pot parlar amb la web. Porta el dia (hora local) en què la
    /// llicència deixarà de funcionar si no es connecta. Surt com a molt un cop cada 20 hores (des d'un fil qualsevol).</summary>
    public static event Action<DateTime>? RenewSoon;

#if PANELAIR_LICTEST
    // ── Versió de proves de Pere (2026-12-23), només per a ell: sense web, aquest correu i un codi per llicència.
    //    No es distribueix mai (compilació amb -p:DefineConstants=PANELAIR_LICTEST). Desa a licence-test.json.
    public const bool TestBuild = true;
    const string TestEmail = "pcasellasb@gmail.com";
    static readonly Dictionary<string, string> TestCodes = new() { ["123"] = "G1000", ["124"] = "A320" };
    static List<CodeState>? TestList() =>
        !string.Equals(_store.Email.Trim(), TestEmail, StringComparison.OrdinalIgnoreCase) ? null
        : _store.Codes.Where(TestCodes.ContainsKey).Select(c => new CodeState { Code = c, Licence = TestCodes[c], State = "ok" }).ToList();
    static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "licence-test.json");
#else
    public const bool TestBuild = false;
    static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "licence.json");
#endif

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
    static List<CodeState>? Verify(string payloadB64, string sigB64, string? nonce, out DateTime when) => Verify(payloadB64, sigB64, nonce, out when, out _);
    static List<CodeState>? Verify(string payloadB64, string sigB64, string? nonce, out DateTime when, out string? life)
    {
        when = default;
        life = null;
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
            // (mode per vida de la web) el codi de per vida d'aquest correu
            if (r.TryGetProperty("life", out var lf) && lf.ValueKind == JsonValueKind.String) life = lf.GetString();
            return list;
        }
        catch { return null; }
    }

    // ── Codi de per vida ─────────────────────────────────────────────────────────────────────────────────────────
    sealed record LifeInfo(string Email, string[] Licences);

    /// <summary>Comprova un codi de per vida (sense internet): PANELAIR-LIFE- + base32(JSON + signatura RSA-SHA256 de la web).
    /// Tolera majúscules/minúscules, espais, salts de línia, guions i el prefix escrit o no. null si no és bo.</summary>
    static LifeInfo? VerifyLife(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            string s = text.ToUpperInvariant();
            s = string.Concat(s.Where(ch => !char.IsWhiteSpace(ch)));
            int i = s.LastIndexOf(LifePrefix, StringComparison.Ordinal);
            if (i >= 0) s = s[(i + LifePrefix.Length)..];
            const string A = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
            s = string.Concat(s.Where(ch => A.IndexOf(ch) >= 0));
            using var rsa = RSA.Create();
            rsa.ImportFromPem(PublicKeyPem);
            int sigLen = rsa.KeySize / 8;
            // (si s'ha copiat amb alguna paraula enganxada al final, p. ex. la signatura del correu: es prova traient
            //  lletres del final; la signatura només quadra amb el codi exacte)
            byte[]? payload = null;
            for (int cut = 0; cut <= Math.Min(400, s.Length); cut++)
            {
                byte[] all = FromBase32(s[..^cut]);
                if (all.Length <= sigLen + 10) break;
                if (rsa.VerifyData(all[..^sigLen], all[^sigLen..], HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) { payload = all[..^sigLen]; break; }
            }
            if (payload == null) return null;
            using var doc = JsonDocument.Parse(payload);
            var r = doc.RootElement;
            if (r.GetProperty("t").GetString() != "life" || r.GetProperty("v").GetInt32() != 1) return null;
            string mail = r.GetProperty("email").GetString() ?? "";
            var lic = r.GetProperty("lic").EnumerateArray().Select(x => x.GetString() ?? "").Where(Names.Contains).Distinct().ToArray();
            return mail == "" ? null : new LifeInfo(mail, lic);
        }
        catch { return null; }
    }

    /// <summary>Base32 (RFC 4648, A-Z i 2-7, sense '='): qualsevol altre caràcter es salta.</summary>
    static byte[] FromBase32(string s)
    {
        const string A = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var o = new List<byte>(s.Length * 5 / 8 + 1);
        int buf = 0, bits = 0;
        foreach (char ch in s)
        {
            int v = A.IndexOf(ch);
            if (v < 0) continue;
            buf = (buf << 5) | v;
            bits += 5;
            if (bits >= 8) { bits -= 8; o.Add((byte)((buf >> bits) & 0xFF)); buf &= (1 << bits) - 1; }
        }
        return o.ToArray();
    }

    /// <summary>Sembla un codi de per vida (i no un codi normal, que són curts).</summary>
    public static bool LooksLikeLifeCode(string? text) =>
        text != null && (text.Contains(LifePrefix, StringComparison.OrdinalIgnoreCase) || text.Count(char.IsLetterOrDigit) > 60);

    /// <summary>Activa un codi de per vida en aquest PC (sense internet). null si ha anat bé; si no, el motiu.</summary>
    public static string? ActivateLife(string text)
    {
        var info = VerifyLife(text);
        if (info == null) return "This lifetime code is not valid. Copy the whole code from the e-mail (from PANELAIR-LIFE- to the end) and paste it again.";
        if (info.Licences.Length == 0) return "This lifetime code has no licence in it.";
        lock (_lock)
        {
            _store.Life = string.Concat(text.Where(ch => !char.IsWhiteSpace(ch)));
            if (_store.Email.Trim() == "") _store.Email = info.Email;
        }
        Save();
        Apply(Current(), fromCache: false);
        return null;
    }

    /// <summary>Guarda el codi de per vida que porta la resposta de la web, si és bo, és d'aquest correu i no en té menys
    /// llicències que el que ja hi ha.</summary>
    static void TakeLife(string? life, string mail)
    {
        var info = VerifyLife(life);
        if (info == null || info.Licences.Length == 0 || !string.Equals(info.Email, mail.Trim(), StringComparison.OrdinalIgnoreCase)) return;
        var cur = VerifyLife(_store.Life);
        if (cur != null && !cur.Licences.All(info.Licences.Contains)) return;
        _store.Life = life!.Trim();
    }

    static void Apply(List<CodeState>? list, bool fromCache)
    {
        bool ga = false, a320 = false;
        DateTime? when = null;
        var stale = new List<string>();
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
            foreach (var c in list.Where(c => c.State == "ok" && _store.Codes.Contains(c.Code)))
            {
                string n = c.Licence is "GA-1000" ? "G1000" : c.Licence is "MAIN-32" ? "A320" : c.Licence;   // (noms d'abans del 2026-12-24)
                if (!fresh) { if (!stale.Contains(n)) stale.Add(n); continue; }
                if (n == "G1000") ga = true;
                else if (n == "A320") a320 = true;
            }
        }
        // codi de per vida: val sempre, sense internet i sense mirar el PC ni el rellotge
        var life = VerifyLife(_store.Life);
        var lifeLic = life?.Licences ?? Array.Empty<string>();
        if (lifeLic.Contains("G1000")) ga = true;
        if (lifeLic.Contains("A320")) a320 = true;
        stale.RemoveAll(lifeLic.Contains);
        bool changed = ga != _ga || a320 != _a320;
        lock (_lock)
        {
            _ga = ga; _a320 = a320; Codes = list ?? new List<CodeState>(); LastCheck = when;
            Lifetime = lifeLic.Length > 0; LifeLicences = lifeLic; NeedsInternet = stale;
        }
        if (changed || !fromCache) Changed?.Invoke();
    }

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
                if (!string.Equals(mail, TestEmail, StringComparison.OrdinalIgnoreCase) || !TestCodes.ContainsKey(activateCode))
                    return "This code does not exist for this e-mail address. Use the e-mail address of the order.";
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
            var list = Verify(p, s, nonce, out _, out var life);
            if (list == null) { _store.Email = oldMail; return "The licence server answer could not be verified."; }
            _lastOk = DateTime.UtcNow;

            // es guarden els codis que existeixen per a aquest correu (un codi equivocat no es queda a la llista)
            _store.Codes = list.Where(c => c.State != "unknown").Select(c => c.Code).ToList();
            _store.Payload = p; _store.Sig = s;
            TakeLife(life, mail);
            Save();
            Apply(list, fromCache: false);

            if (activateCode != null)
            {
                var me = list.FirstOrDefault(c => c.Code == activateCode);
                if (me == null || me.State == "unknown") return "This code does not exist for this e-mail address. Use the e-mail address of the order.";
                if (me.State == "revoked") return "This code has been disabled (refunded or cancelled order).";
                if (me.State != "ok") return "The code could not be activated on this PC.";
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
    static DateTime _lastOk = DateTime.MinValue, _lastWarn = DateTime.MinValue;
    static int _ticking;
    /// <summary>Comprovació en segon pla (si hi ha codis): ara, i cada 6 hores si l'última ha anat bé; si no (sense internet),
    /// cada 5 minuts, perquè la llicència torni a funcionar tan bon punt el PC es connecta. Si fa WarnDays dies que la web
    /// no respon, avisa (RenewSoon).</summary>
    public static void StartBackgroundChecks()
    {
        _timer ??= new System.Threading.Timer(async _ =>
        {
            if (Interlocked.Exchange(ref _ticking, 1) == 1) return;
            try
            {
                if (_store.Codes.Count == 0 || DateTime.UtcNow - _lastOk < TimeSpan.FromHours(6)) return;
                if (await RefreshAsync().ConfigureAwait(false) == null) return;
                MaybeWarn();
            }
            catch { }
            finally { Interlocked.Exchange(ref _ticking, 0); }
        }, null, TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(5));
    }

    /// <summary>Sense resposta de la web: si fa WarnDays dies (o més) de l'última bona i la llicència encara funciona, avisa.</summary>
    static void MaybeWarn()
    {
        if (DevAllEnabled || TestBuild || Lifetime || LastCheck is not DateTime last) return;
        if (!(_ga || _a320)) return;   // (si ja no funciona, ho diu la capa de llicència)
        if (DateTime.UtcNow - last < TimeSpan.FromDays(WarnDays) || DateTime.UtcNow - _lastWarn < TimeSpan.FromHours(20)) return;
        _lastWarn = DateTime.UtcNow;
        RenewSoon?.Invoke(last.AddDays(OfflineDays).ToLocalTime());
    }
}
