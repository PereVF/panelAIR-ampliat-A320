using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace SimConnect3
{
    public enum SfsLinkState { Missing, Outdated, Ok }

    /// <summary>Un MSFS del PC i com hi té l'SFS Link.</summary>
    public sealed class SfsLinkItem
    {
        public MsfsInstall Install = null!;
        public string Name = "";        // "MSFS 2020" (amb l'edició només si n'hi ha dues del mateix any)
        public string Folder = "";      // carpeta de l'SFS Link dins Community (la que ja hi ha, o la que es crearà)
        public SfsLinkState State;
        public bool SimRunning => Process.GetProcessesByName(Install.Label.StartsWith("MSFS 2024") ? "FlightSimulator2024" : "FlightSimulator").Length > 0;
    }

    /// <summary>
    /// (Pere 2026-12-21) Comprovació de l'SFS Link en arrencar: mira si cada MSFS del PC el té i si és igual que el de la web.
    /// No hi ha cap número de versió a mantenir: es compara el contingut del zip de la web, fitxer a fitxer, amb el que hi ha
    /// a Community (els fitxers de més, com desktop.ini, no compten). El zip es baixa com a màxim un cop al dia i es guarda a
    /// %APPDATA%\panelAIR; saber si l'SFS Link hi és o no es mira sempre, i no necessita internet.
    /// </summary>
    public static class SfsLinkUpdate
    {
        internal static string DownloadUrl = SfsLinkInstaller.DownloadUrl;
        internal static string CacheFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR", "SFS-Link.zip");
        internal static Func<List<MsfsInstall>> Detect = MsfsInstallDetector.DetectAll;
        static readonly TimeSpan CheckEvery = TimeSpan.FromHours(24);
        static readonly HttpClient _http = BuildHttp();
        static HttpClient BuildHttp()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("panelAIR/" + (typeof(SfsLinkUpdate).Assembly.GetName().Version?.ToString() ?? "1.0"));
            return h;
        }

        /// <summary>El contingut del zip: camí relatiu → bytes, i una empremta que canvia si canvia cap fitxer.</summary>
        public sealed class Package
        {
            public readonly Dictionary<string, byte[]> Files = new(StringComparer.OrdinalIgnoreCase);
            public string Hash = "";
            public bool Fresh;          // acabat de baixar de la web (no el guardat)
        }

        static Package Parse(byte[] zip)
        {
            using var za = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            static string norm(string n) => n.Replace('\\', '/');
            // el paquet ve "solt"; si un dia el zip porta una carpeta a dins, també val
            var man = za.Entries.Select(e => norm(e.FullName)).Where(n => Path.GetFileName(n).Equals("manifest.json", StringComparison.OrdinalIgnoreCase)).OrderBy(n => n.Length).FirstOrDefault()
                      ?? throw new InvalidDataException("manifest.json not found");
            string root = man.Substring(0, man.Length - "manifest.json".Length);
            var p = new Package();
            foreach (var e in za.Entries)
            {
                string n = norm(e.FullName);
                if (n.EndsWith("/") || !n.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                n = n.Substring(root.Length);
                if (n.Split('/').Contains("..") || Path.IsPathRooted(n) || n.Contains(':')) throw new InvalidDataException("bad path");
                using var s = e.Open(); using var ms = new MemoryStream(); s.CopyTo(ms);
                p.Files[n] = ms.ToArray();
            }
            if (!p.Files.Keys.Any(k => k.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("module not found");
            using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var kv in p.Files.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                h.AppendData(Encoding.UTF8.GetBytes(kv.Key.ToLowerInvariant() + "|" + kv.Value.Length + "|"));
                h.AppendData(kv.Value);
            }
            p.Hash = Convert.ToHexString(h.GetHashAndReset()).Substring(0, 16);
            return p;
        }

        static Package? LoadCache() { try { return File.Exists(CacheFile) ? Parse(File.ReadAllBytes(CacheFile)) : null; } catch { return null; } }

        /// <summary>El paquet de la web: el guardat si té menys d'un dia (i no es força); si no, es baixa. Sense internet, el
        /// guardat; si tampoc n'hi ha, null.</summary>
        public static async Task<Package?> GetPackageAsync(bool force)
        {
            if (!force)
                try
                {
                    var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(CacheFile);
                    if (age >= TimeSpan.Zero && age < CheckEvery && LoadCache() is Package c) return c;
                }
                catch { }
            try
            {
                var zip = await _http.GetByteArrayAsync(DownloadUrl).ConfigureAwait(false);
                var p = Parse(zip);     // (una pàgina d'error o un zip a mitges peta aquí i no es guarda)
                p.Fresh = true;
                try { Directory.CreateDirectory(Path.GetDirectoryName(CacheFile)!); File.WriteAllBytes(CacheFile, zip); } catch { }
                return p;
            }
            catch { return LoadCache(); }
        }

        /// <summary>L'estat de l'SFS Link a cada MSFS del PC.</summary>
        public static List<SfsLinkItem> Scan(Package p)
        {
            var installs = Detect();
            var res = new List<SfsLinkItem>();
            foreach (var i in installs)
            {
                string year = i.Label.Split(" (")[0];
                var it = new SfsLinkItem { Install = i, Name = installs.Count(x => x.Label.StartsWith(year)) > 1 ? i.Label : year };
                it.Folder = FindFolder(i.CommunityPath, p, out bool found);
                it.State = !found ? SfsLinkState.Missing : Same(it.Folder, p) ? SfsLinkState.Ok : SfsLinkState.Outdated;
                res.Add(it);
            }
            return res;
        }

        /// <summary>
        /// (Setup Wizard, indicador Done) Cada MSFS del PC té l'SFS Link; si hi ha el zip de la web guardat, a més, igual que
        /// aquest. Sense cap MSFS: false. No baixa res.
        /// </summary>
        public static bool AllInstalled()
        {
            try
            {
                var installs = Detect();
                if (installs.Count == 0) return false;
                if (LoadCache() is Package p) return Scan(p).All(i => i.State == SfsLinkState.Ok);
                var pk = new Package();
                pk.Files["modules/SFS_Link.wasm"] = Array.Empty<byte>();
                return installs.All(i => { FindFolder(i.CommunityPath, pk, out bool found); return found; });
            }
            catch { return false; }
        }

        // La carpeta de sempre (SFS-Link) o, si el client se'l va posar pel seu compte amb un altre nom, la que té el mòdul.
        static string FindFolder(string community, Package p, out bool found)
        {
            string def = Path.Combine(community, "SFS-Link");
            found = true;
            if (File.Exists(Path.Combine(def, "manifest.json"))) return def;
            try
            {
                var wasm = p.Files.Keys.First(k => k.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase));
                foreach (var d in Directory.GetDirectories(community))
                    if (File.Exists(Path.Combine(d, wasm)) && File.Exists(Path.Combine(d, "manifest.json"))) return d;
            }
            catch { }
            found = false;
            return def;
        }

        static bool Same(string folder, Package p)
        {
            foreach (var (name, data) in p.Files)
            {
                string f = Path.Combine(folder, name);
                if (!File.Exists(f)) return false;
                try
                {
                    using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (fs.Length != data.Length) return false;
                    using var ms = new MemoryStream(); fs.CopyTo(ms);
                    if (!ms.ToArray().AsSpan().SequenceEqual(data)) return false;
                }
                catch { }   // no es pot llegir ara: no es molesta el client per això
            }
            return true;
        }

        static string Key(SfsLinkItem i, Package p) => i.Install.CommunityPath.ToLowerInvariant() + "|" + p.Hash;

        /// <summary>Comprovació en arrencar. Null si no cal dir res: tot al dia, cap MSFS, sense internet, o "Don't show again".</summary>
        public static async Task<(Package Pkg, List<SfsLinkItem> Items)?> CheckAsync()
        {
            if (Detect().Count == 0) return null;
            var p = await GetPackageAsync(false).ConfigureAwait(false);
            if (p == null) return null;
            var items = Scan(p);
            bool pending() => items.Any(i => i.State != SfsLinkState.Ok && !AppSettings.Instance.SfsLinkDismissed.Contains(Key(i, p!)));
            if (!pending()) return null;
            if (!p.Fresh)
            {
                // abans de dir res es confirma amb la web: el zip guardat pot ser més vell que el que té el client
                p = await GetPackageAsync(true).ConfigureAwait(false) ?? p;
                items = Scan(p);
                if (!p.Fresh) foreach (var i in items) if (i.State == SfsLinkState.Outdated) i.State = SfsLinkState.Ok;
                if (!pending()) return null;
            }
            return (p, items);
        }

        /// <summary>"Don't show again": val per a aquests MSFS i aquesta versió. Amb una versió nova, o un MSFS nou, torna a avisar.</summary>
        public static void Dismiss(IEnumerable<SfsLinkItem> items, Package p)
        {
            var l = AppSettings.Instance.SfsLinkDismissed;
            foreach (var i in items.Where(x => x.State != SfsLinkState.Ok))
            {
                string path = i.Install.CommunityPath.ToLowerInvariant() + "|";
                l.RemoveAll(k => k.StartsWith(path));
                l.Add(Key(i, p));
            }
            AppSettings.Instance.Save();
        }

        /// <summary>Posa el paquet a la carpeta, sencer i net. Si res falla (MSFS obert, permisos, disc ple), deixa el que hi havia.</summary>
        public static void Install(string folder, Package p)
        {
            bool existed = Directory.Exists(folder);
            var old = existed ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : Array.Empty<string>();
            // si l'MSFS en té algun fitxer agafat, es veu aquí, abans de tocar res
            foreach (var f in old)
            {
                if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, File.GetAttributes(f) & ~FileAttributes.ReadOnly);
                using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            }
            var backup = old.ToDictionary(f => f, File.ReadAllBytes);
            var written = p.Files.Keys.OrderBy(k => k.Contains('/') ? 0 : 1).Select(k => (Path: Path.GetFullPath(Path.Combine(folder, k)), Data: p.Files[k])).ToList();
            try
            {
                foreach (var (path, data) in written)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllBytes(path, data);
                }
                foreach (var f in old)
                    if (!written.Any(w => w.Path.Equals(Path.GetFullPath(f), StringComparison.OrdinalIgnoreCase))
                        && !Path.GetFileName(f).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                        File.Delete(f);
            }
            catch
            {
                foreach (var (path, _) in written)
                    if (!backup.Keys.Any(b => Path.GetFullPath(b).Equals(path, StringComparison.OrdinalIgnoreCase))) try { File.Delete(path); } catch { }
                foreach (var (f, data) in backup) try { File.WriteAllBytes(f, data); } catch { }
                if (!existed) try { Directory.Delete(folder, true); } catch { }
                throw;
            }
        }
    }
}
