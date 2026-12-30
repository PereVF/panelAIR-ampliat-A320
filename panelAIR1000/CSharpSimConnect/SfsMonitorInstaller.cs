using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>Descarrega i instal·la SFSmonitor en una carpeta fixa local, sense necessitar cap altra acció de l'usuari.</summary>
    public static class SfsMonitorInstaller
    {
        // Adreça fixa (Pere 2026-12-28): cada versió nova es penja amb aquest mateix nom, i l'app no s'ha de tocar.
        // Mentre no hi sigui, es baixa la V7 beta.
        private const string DownloadUrl = "https://simflightservices.com/wp-content/uploads/sfs-downloads/SFSmonitor.zip";
        private const string FallbackUrl = "https://simflightservices.com/wp-content/uploads/2026/12/SFSmonitor_V7_0_beta.zip";
        private static readonly HttpClient _http = new HttpClient();

        private static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "panelAIR1000", "SFSmonitor");

        /// <summary>(Pere 2026-12-30) SFSmonitor que ja és en aquest PC: el que està obert (sigui on sigui) o el que l'app va
        /// instal·lar abans a la seva carpeta. Null si no n'hi ha cap.</summary>
        public static string? FindInstalled()
        {
            try
            {
                foreach (var p in System.Diagnostics.Process.GetProcesses())
                {
                    if (!p.ProcessName.StartsWith("SFSmonitor", StringComparison.OrdinalIgnoreCase)) continue;
                    try { var f = p.MainModule?.FileName; if (f != null && File.Exists(f)) return f; } catch { }
                }
            }
            catch { }
            try
            {
                if (Directory.Exists(InstallDir))
                {
                    var m = Directory.GetFiles(InstallDir, "SFSmonitor*.exe", SearchOption.AllDirectories);
                    if (m.Length > 0) return m[0];
                }
            }
            catch { }
            return null;
        }

        /// <summary>Descarrega, desempaqueta i retorna la ruta completa de SFSmonitor.exe, o null si no s'ha trobat dins el paquet.</summary>
        public static async Task<string?> InstallAsync()
        {
            string installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "panelAIR1000", "SFSmonitor");

            string tempZip = Path.Combine(Path.GetTempPath(), "panelAIR_SFSmonitor_" + Guid.NewGuid() + ".zip");

            var response = await _http.GetAsync(DownloadUrl);
            if (!response.IsSuccessStatusCode) { response.Dispose(); response = await _http.GetAsync(FallbackUrl); }
            using (response)
            {
                response.EnsureSuccessStatusCode();
                using var fs = File.Create(tempZip);
                await response.Content.CopyToAsync(fs);
            }

            try
            {
                if (Directory.Exists(installDir))
                    Directory.Delete(installDir, recursive: true);
                Directory.CreateDirectory(installDir);
                ZipFile.ExtractToDirectory(tempZip, installDir, overwriteFiles: true);
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }

            // El nom de l'executable dins el zip pot portar sufix de versió (p. ex. SFSmonitor_v04.exe),
            // per això es busca per patró en lloc del nom literal "SFSmonitor.exe".
            var matches = Directory.GetFiles(installDir, "SFSmonitor*.exe", SearchOption.AllDirectories);
            return matches.Length > 0 ? matches[0] : null;
        }
    }
}
