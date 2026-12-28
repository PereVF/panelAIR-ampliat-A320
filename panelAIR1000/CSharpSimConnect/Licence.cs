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
//
// (Pere 2026-12-29) Un sol codi, sempre el mateix. Perquè cap client perdi mai la llicència si a SFS li passa alguna cosa:
//  · La web respon "14 dies" o "per vida". Diu "per vida" si en 28 dies ningú no ha premut "I'm here" al WordPress; quan
//    algú el torna a prémer, torna a dir "14 dies" (i cada app hi torna el pròxim cop que es connecta).
//  · Si la web ja no existeix: cada dia la web deixa a GitHub una nota signada "estic viva" amb la data. Si l'app no pot
//    parlar amb la web però sí amb GitHub i la nota té DeadDays dies o més (o ja no hi és), la web és morta: per vida.
//    (Bloquejar només la web de SFS no serveix: la nota de GitHub és nova i l'app continua amb els 14 dies.)
//    La data de comparació és la que dona GitHub (capçalera Date), no el rellotge del PC.
//  · El codi porta una comprovació (els 4 últims caràcters, lligats al correu): sense la web, l'app sap si és de veritat.
//  · Rellotge del PC tirat enrere: l'app recorda la data més alta que ha vist; si el rellotge torna enrere, sense la web
//    deixa de comptar (torna a anar en parlar amb la web).
//  · licence.json porta un segell lligat a aquest PC: si algú el toca o el copia a un altre PC, només se'n queden el correu
//    i els codis (i cal tornar a parlar amb la web).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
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
    public const string PrivacyUrl = "https://simflightservices.com/privacy-policy/";
    /// <summary>(Pere 2026-12-29) Repositori públic de GitHub on la web deixa cada dia la nota "estic viva".</summary>
    public const string NoteRepo = "PereVF/panelair-status";
#if PANELAIR_LIC
    // (només a la compilació de prova: PANELAIR_LIC_API i PANELAIR_LIC_NOTE apunten a servidors de proves locals)
    static readonly string ApiUrl = Environment.GetEnvironmentVariable("PANELAIR_LIC_API") ?? "https://simflightservices.com/wp-json/panelair/v1/status";
    static readonly string NoteUrl = Environment.GetEnvironmentVariable("PANELAIR_LIC_NOTE") ?? "https://raw.githubusercontent.com/" + NoteRepo + "/main/panelair-alive.json";
#else
    const string ApiUrl = "https://simflightservices.com/wp-json/panelair/v1/status";
    const string NoteUrl = "https://raw.githubusercontent.com/" + NoteRepo + "/main/panelair-alive.json";
#endif
    /// <summary>Dies que l'app funciona sense poder parlar amb la web (amb l'última resposta bona).</summary>
    public const int OfflineDays = 14;
    /// <summary>(Pere 2026-12-28) Dies sense parlar amb la web a partir dels quals l'app avisa que cal connectar-se.</summary>
    public const int WarnDays = 10;
    /// <summary>(Pere 2026-12-29) Dies que ha de tenir la nota de GitHub perquè l'app doni la web per morta (menys que
    /// OfflineDays: així l'app no s'atura mai abans).</summary>
    public const int DeadDays = 7;
    public static readonly string[] Names = { "G1000", "A320" };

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
    /// <summary>La clau pública sense capçaleres ni espais (igual que la calcula el complement).</summary>
    static readonly string KeyB64 = string.Concat(PublicKeyPem.Replace("-----BEGIN PUBLIC KEY-----", "").Replace("-----END PUBLIC KEY-----", "").Where(c => !char.IsWhiteSpace(c)));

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
        public string NoteP { get; set; } = "";     // última nota de GitHub llegida (base64) i la seva signatura
        public string NoteS { get; set; } = "";
        public long NoteDate { get; set; }           // hora de GitHub (capçalera Date) en llegir-la, segons Unix
        public bool NoteGone { get; set; }           // GitHub va respondre que la nota ja no hi és (404)
        public long Seen { get; set; }               // data més alta vista (segons Unix): rellotge tirat enrere
        public string Mac { get; set; } = "";       // segell del fitxer, lligat a aquest PC
    }
    static Store _store = new();
    static readonly object _lock = new();
    /// <summary>Estat de cada codi segons l'última resposta bona (ok / other_pc / revoked / unknown).</summary>
    public static IReadOnlyList<CodeState> Codes { get; private set; } = Array.Empty<CodeState>();
    public static string Email => _store.Email;
    /// <summary>Hora (UTC) de l'última resposta bona de la web; null si no n'hi ha cap.</summary>
    public static DateTime? LastCheck { get; private set; }

    /// <summary>(Pere 2026-12-29) Ara mateix les llicències d'aquest PC funcionen per vida: la web ho ha dit (ningú no
    /// atén SFS) o la web ja no existeix (nota de GitHub vella). No cal internet.</summary>
    public static bool Lifetime { get; private set; }
    /// <summary>Llicències que aquest PC té (codi "ok") però que fa més d'OfflineDays dies que la web no confirma: tornen a
    /// funcionar en connectar-se a internet.</summary>
    public static IReadOnlyList<string> NeedsInternet { get; private set; } = Array.Empty<string>();
    /// <summary>(Pere 2026-12-28) Avís: fa WarnDays dies que no es pot parlar amb la web. Porta el dia (hora local) en què la
    /// llicència deixarà de funcionar si no es connecta. Surt com a molt un cop cada 20 hores (des d'un fil qualsevol).</summary>
    public static event Action<DateTime>? RenewSoon;

#if PANELAIR_LICTEST
    // ── Versió de proves de Pere (2026-12-23), només per a ell: sense web, un codi per llicència.
    //    No es distribueix mai (compilació amb -p:DefineConstants=PANELAIR_LICTEST). Desa a licence-test.json.
    public const bool TestBuild = true;
    // (2026-12-29) amb qualsevol correu (abans, només el de Pere: ja no és al codi)
    static readonly Dictionary<string, string> TestCodes = new() { ["123"] = "G1000", ["124"] = "A320" };
    static List<CodeState>? TestList() =>
        _store.Email.Trim() == "" ? null
        : _store.Codes.Where(TestCodes.ContainsKey).Select(c => new CodeState { Code = c, Licence = TestCodes[c], State = "ok" }).ToList();
    static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "licence-test.json");
#else
    public const bool TestBuild = false;
    static string StorePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "licence.json");
#endif

    // ── Identificador d'aquest PC ─────────────────────────────────────────────────────────────────────────────────
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetVolumeInformationW(string root, StringBuilder? name, int nameLen, out uint serial, out uint maxLen, out uint flags, StringBuilder? fs, int fsLen);

    /// <summary>Identificador d'aquest PC (no canvia en reinstal·lar l'app; sí en reinstal·lar Windows o canviar la placa).
    /// (Pere 2026-12-29) Fet amb diverses peces (número de Windows, disc de Windows, processador i placa), perquè copiar el
    /// número de Windows a un altre PC no n'hi hagi prou.</summary>
    public static string MachineId { get; } = BuildMachineId();
    static string BuildMachineId()
    {
        static string Reg(string path, string name)
        {
            try
            {
                using var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(path);
                return (k?.GetValue(name) as string ?? "").Trim();
            }
            catch { return ""; }
        }
        string g = Reg(@"SOFTWARE\Microsoft\Cryptography", "MachineGuid");
        if (g == "") g = Environment.MachineName;
        string vol = "";
        try
        {
            string root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? @"C:\";
            if (GetVolumeInformationW(root, null, 0, out uint serial, out _, out _, null, 0)) vol = serial.ToString("X8");
        }
        catch { }
        const string bios = @"HARDWARE\DESCRIPTION\System\BIOS";
        string cpu = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
        string board = Reg(bios, "BaseBoardManufacturer") + "/" + Reg(bios, "BaseBoardProduct") + "/" + Reg(bios, "SystemProductName");
        var h = SHA256.HashData(Encoding.UTF8.GetBytes("panelAIR|" + g + "|" + vol + "|" + cpu + "|" + board));
        return Convert.ToHexString(h, 0, 16);   // 32 caràcters
    }

    // ── Codis ─────────────────────────────────────────────────────────────────────────────────────────────────────
    // (Pere 2026-12-29) Codi: PREFIX-XXXX-XXXX-XXXX-CCCC. PREFIX diu la llicència (G100 = G1000, A320 = A320); CCCC és la
    // comprovació: HMAC-SHA256 de correu (en minúscules) + "|" + "PREFIX-XXXX-XXXX-XXXX", amb clau = SHA-256 de
    // "panelAIR-code|" + la clau pública (KeyB64). El complement fa el mateix (code_check).
    const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // sense 0/O, 1/I
    static readonly Dictionary<string, string> PrefixLicence = new() { ["G100"] = "G1000", ["A320"] = "A320" };

    /// <summary>El codi escrit com cal (majúscules, guions al seu lloc), o tal com ve si no té la llargada d'un codi.</summary>
    public static string NormCode(string code)
    {
        string s = string.Concat(code.ToUpperInvariant().Where(char.IsLetterOrDigit));
        return s.Length == 20 ? $"{s[..4]}-{s[4..8]}-{s[8..12]}-{s[12..16]}-{s[16..]}" : code.Trim().ToUpperInvariant().Replace(" ", "");
    }

    /// <summary>La llicència d'aquest codi si és de veritat per a aquest correu (sense internet); si no, null.</summary>
    static string? CodeLicence(string email, string code)
    {
        string c = NormCode(code);
        if (c.Length != 24 || !PrefixLicence.TryGetValue(c[..4], out var lic)) return null;
        using var hm = new HMACSHA256(SHA256.HashData(Encoding.UTF8.GetBytes("panelAIR-code|" + KeyB64)));
        var h = hm.ComputeHash(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant() + "|" + c[..19]));
        int v = (h[0] << 16) | (h[1] << 8) | h[2];
        string chk = new string(new[] { 19, 14, 9, 4 }.Select(sh => CodeAlphabet[(v >> sh) & 31]).ToArray());
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(chk), Encoding.ASCII.GetBytes(c[20..])) ? lic : null;
    }

    // ── Fitxer ────────────────────────────────────────────────────────────────────────────────────────────────────
    static string MacOf(Store s)
    {
        string m = s.Mac;
        s.Mac = "";
        string j = JsonSerializer.Serialize(s);
        s.Mac = m;
        using var hm = new HMACSHA256(SHA256.HashData(Encoding.UTF8.GetBytes("panelAIR-store|" + MachineId + "|" + KeyB64)));
        return Convert.ToHexString(hm.ComputeHash(Encoding.UTF8.GetBytes(j)));
    }

    /// <summary>En obrir l'app: llegeix l'última resposta bona guardada (sense internet).</summary>
    public static void Init()
    {
        try
        {
            _store = File.Exists(StorePath) ? JsonSerializer.Deserialize<Store>(File.ReadAllText(StorePath)) ?? new Store() : new Store();
            // segell dolent (fitxer tocat, d'un altre PC o d'una versió d'abans): només el correu i els codis
            if (_store.Mac != MacOf(_store)) _store = new Store { Email = _store.Email ?? "", Codes = _store.Codes ?? new() };
        }
        catch { _store = new Store(); }
        Touch();
        Apply(Current(), fromCache: true);
    }

    /// <summary>Estat dels codis guardats (a la versió de proves, sense signatura).</summary>
    static List<CodeState>? Current() =>
#if PANELAIR_LICTEST
        TestList();
#else
        Verify(_store.Payload, _store.Sig, null, out _, out _);
#endif

    static void Save()
    {
        try
        {
            _store.Mac = MacOf(_store);
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
            File.WriteAllText(StorePath, JsonSerializer.Serialize(_store, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    /// <summary>Apunta l'hora d'ara si és la més alta vista (es desa com a molt cada hora, i només si ja hi ha codis).</summary>
    static void Touch()
    {
        if (_store.Codes.Count > 0 && Now > _store.Seen + 3600) { _store.Seen = Now; Save(); }
    }
    /// <summary>El rellotge del PC és més d'un dia enrere de la data més alta vista.</summary>
    static bool ClockBack => _store.Seen > 0 && Now < _store.Seen - 86400;

    /// <summary>Comprova la resposta: signatura de la web, aquest PC, el correu, el número de la consulta i l'hora.
    /// life: la web diu que les llicències són per vida.</summary>
    static List<CodeState>? Verify(string payloadB64, string sigB64, string? nonce, out DateTime when, out bool life)
    {
        when = default;
        life = false;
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
            life = r.TryGetProperty("life", out var lf) && lf.ValueKind == JsonValueKind.Number && lf.GetInt32() == 1;
            return list;
        }
        catch { return null; }
    }

    /// <summary>Una nota de GitHub: si és bona (signada per la web), la seva hora (Unix) i si hi diu "per vida".</summary>
    static bool VerifyNote(string payloadB64, string sigB64, out long time, out bool life)
    {
        time = 0; life = false;
        if (string.IsNullOrEmpty(payloadB64) || string.IsNullOrEmpty(sigB64)) return false;
        try
        {
            byte[] payload = Convert.FromBase64String(payloadB64), sig = Convert.FromBase64String(sigB64);
            using var rsa = RSA.Create();
            rsa.ImportFromPem(PublicKeyPem);
            if (!rsa.VerifyData(payload, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return false;
            using var doc = JsonDocument.Parse(payload);
            var r = doc.RootElement;
            if (r.GetProperty("t").GetString() != "alive" || r.GetProperty("v").GetInt32() != 1) return false;
            time = r.GetProperty("time").GetInt64();
            life = r.TryGetProperty("life", out var lf) && lf.ValueKind == JsonValueKind.Number && lf.GetInt32() == 1;
            return true;
        }
        catch { return false; }
    }

    /// <summary>Segons la nota de GitHub guardada (només si s'ha llegit després de l'última resposta de la web): la web és
    /// morta o diu "per vida". noteNormal: la nota diu "14 dies" i és més nova que la resposta de la web.</summary>
    static bool NoteSaysLife(long webTime, out bool noteNormal)
    {
        noteNormal = false;
        if (_store.NoteDate <= webTime) return false;   // (després de llegir la nota, la web ha tornat a respondre: val la web)
        if (_store.NoteGone) return true;
        if (!VerifyNote(_store.NoteP, _store.NoteS, out long t, out bool life)) return false;
        if (life || _store.NoteDate - t >= DeadDays * 86400L) return true;
        noteNormal = t > webTime;
        return false;
    }

    static void Apply(List<CodeState>? list, bool fromCache)
    {
        bool ga = false, a320 = false, lifetime = false;
        DateTime? when = null;
        var stale = new List<string>();
        void On(string n) { if (n == "G1000") ga = true; else if (n == "A320") a320 = true; }
#if PANELAIR_LICTEST
        if (list != null) { when = DateTime.UtcNow; foreach (var c in list.Where(c => c.State == "ok")) On(c.Licence); }
#else
        Verify(_store.Payload, _store.Sig, null, out var w, out bool webLife);
        long webTime = list != null ? new DateTimeOffset(w, TimeSpan.Zero).ToUnixTimeSeconds() : 0;
        // web morta (o la nota de GitHub diu "per vida"): tots els codis bons d'aquest correu, sense mirar res més
        if (NoteSaysLife(webTime, out bool noteNormal))
        {
            foreach (var c in _store.Codes) { var n = CodeLicence(_store.Email, c); if (n != null) { On(n); lifetime = true; } }
        }
        if (list != null)
        {
            when = w;
            // la web ha dit "per vida" (si després la nota de GitHub diu "14 dies", val la nota)
            bool life = webLife && !noteNormal;
            // sense internet: l'última resposta bona val OfflineDays dies (no pot ser del futur, i el rellotge no pot
            // haver anat enrere)
            bool fresh = !ClockBack && w > DateTime.UtcNow.AddDays(-OfflineDays) && w < DateTime.UtcNow.AddDays(1);
            foreach (var c in list.Where(c => c.State == "ok" && _store.Codes.Contains(c.Code)))
            {
                string n = c.Licence is "GA-1000" ? "G1000" : c.Licence is "MAIN-32" ? "A320" : c.Licence;   // (noms d'abans del 2026-12-24)
                if (life) { On(n); lifetime = true; continue; }
                if (!fresh) { if (!stale.Contains(n)) stale.Add(n); continue; }
                On(n);
            }
        }
        stale.RemoveAll(n => n == "G1000" ? ga : n == "A320" && a320);
#endif
        bool changed = ga != _ga || a320 != _a320;
        lock (_lock)
        {
            _ga = ga; _a320 = a320; Codes = list ?? new List<CodeState>(); LastCheck = when;
            Lifetime = lifetime; NeedsInternet = stale;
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
#if PANELAIR_LICTEST
                activateCode = activateCode.Trim().ToUpperInvariant().Replace(" ", "");
#else
                activateCode = NormCode(activateCode);
                // (sense preguntar a ningú) el codi ha de ser de veritat i d'aquest correu
                if (mail != "" && CodeLicence(mail, activateCode) == null)
                    return "This code is not valid for this e-mail address. Copy both from the e-mail of your order (use the e-mail address of the order).";
#endif
                if (!codes.Contains(activateCode)) codes.Add(activateCode);
            }
            if (mail == "" || codes.Count == 0) return "Enter the e-mail address and the code.";

#if PANELAIR_LICTEST
            if (activateCode != null)
            {
                if (!TestCodes.ContainsKey(activateCode))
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
            string? fail = null;
            string p = "", s = "";
            try
            {
                using var resp = await _http.PostAsync(ApiUrl, new StringContent(body, Encoding.UTF8, "application/json")).ConfigureAwait(false);
                string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if ((int)resp.StatusCode == 429) return "Too many attempts. Wait 10 minutes and try again.";   // (la web hi és)
                if (!resp.IsSuccessStatusCode) fail = $"The licence server answered {(int)resp.StatusCode}. Try again later.";
                else
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(text);
                        p = doc.RootElement.GetProperty("payload").GetString() ?? "";
                        s = doc.RootElement.GetProperty("sig").GetString() ?? "";
                    }
                    catch { fail = "The licence server gave an unexpected answer. Try again later."; }
                }
            }
            catch { fail = "No connection with simflightservices.com. Check the internet connection (and that the firewall or antivirus lets panelAIR connect) and try again."; }

            List<CodeState>? list = null;
            string oldMail = _store.Email;
            if (fail == null)
            {
                _store.Email = mail;   // (Verify compara amb el correu de la consulta)
                list = Verify(p, s, nonce, out var w, out _);
                if (list == null) { _store.Email = oldMail; fail = "The licence server answer could not be verified."; }
                else _store.Seen = new DateTimeOffset(w, TimeSpan.Zero).ToUnixTimeSeconds();   // (hora de la web: d'aquí es torna a comptar el rellotge)
            }
            if (fail != null)
            {
                // la web no respon: potser ja no existeix (nota de GitHub)
                bool dead = await CheckNoteAsync().ConfigureAwait(false);
                if (dead)
                {
                    _lastOk = DateTime.UtcNow;   // (web morta: no cal tornar a provar cada 5 minuts)
                    if (activateCode != null)
                    {
                        // (amb un altre correu, només es queden els codis d'aquest correu)
                        if (!string.Equals(oldMail.Trim(), mail, StringComparison.OrdinalIgnoreCase)) codes = codes.Where(c => CodeLicence(mail, c) != null).ToList();
                        _store.Email = mail;
                        _store.Codes = codes;
                    }
                }
                if (_store.Codes.Count > 0) Save();
                Apply(Current(), fromCache: false);
                return dead ? null : fail;
            }
            _lastOk = DateTime.UtcNow;

            // es guarden els codis que existeixen per a aquest correu (un codi equivocat no es queda a la llista)
            _store.Codes = list!.Where(c => c.State != "unknown").Select(c => c.Code).ToList();
            _store.Payload = p; _store.Sig = s;
            // (la web ha respost: el que digués la nota de GitHub ja no compta)
            _store.NoteP = _store.NoteS = ""; _store.NoteGone = false; _store.NoteDate = 0;
            Save();
            Apply(list, fromCache: false);

            if (activateCode != null)
            {
                var me = list!.FirstOrDefault(c => c.Code == activateCode);
                if (me == null || me.State == "unknown") return "This code does not exist for this e-mail address. Use the e-mail address of the order.";
                if (me.State == "revoked") return "This code has been disabled (refunded or cancelled order).";
                if (me.State != "ok") return "The code could not be activated on this PC.";
            }
            return null;
#endif
        }
        finally { _busy.Release(); }
    }

    /// <summary>(Pere 2026-12-29) Llegeix la nota "estic viva" de GitHub i la guarda (a _store; qui crida desa). true si diu
    /// que la web és morta (té DeadDays dies o més, o ja no hi és) o que les llicències són per vida. Si no es pot llegir
    /// (sense internet, GitHub bloquejat, resposta estranya o sense signar), false i no es toca res.</summary>
    static async Task<bool> CheckNoteAsync()
    {
        try
        {
            using var resp = await _http.GetAsync(NoteUrl).ConfigureAwait(false);
            if (resp.Headers.Date is not DateTimeOffset date) return false;
            long d = date.ToUnixTimeSeconds();
            if ((int)resp.StatusCode == 404)
            {
                _store.NoteP = _store.NoteS = ""; _store.NoteGone = true; _store.NoteDate = d;
                return true;
            }
            if (!resp.IsSuccessStatusCode) return false;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
            string p = doc.RootElement.GetProperty("payload").GetString() ?? "", s = doc.RootElement.GetProperty("sig").GetString() ?? "";
            if (!VerifyNote(p, s, out long t, out bool life)) return false;
            _store.NoteP = p; _store.NoteS = s; _store.NoteGone = false; _store.NoteDate = d;
            if (d > _store.Seen) _store.Seen = d;
            return life || d - t >= DeadDays * 86400L;
        }
        catch { return false; }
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
                Touch();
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
