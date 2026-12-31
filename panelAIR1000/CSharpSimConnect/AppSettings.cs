using System;
using System.IO;
using System.Text.Json;

namespace SimConnect3
{
    /// <summary>
    /// Preferències persistents de panelAIR, separades de la interfície gràfica.
    /// Es guarden a %APPDATA%\panelAIR\settings.json.
    /// </summary>
    public class AppSettings
    {
        public bool WelcomeCompleted { get; set; } = false;
        public bool FirstConfigShown { get; set; } = false;
        /// <summary>(Pere 2026-12-29) La guia pas a pas ja ha sortit un cop en DEMO (amb la pantalla 4K i sense llicència).</summary>
        public bool DemoGuideShown { get; set; } = false;
        /// <summary>(Pere 2026-12-30) El pas del tàctil ha tancat l'app per obrir l'eina de Windows: en tornar-la a obrir, la guia hi continua.</summary>
        public bool GuideResume { get; set; } = false;
        public bool TouchScreenConfigured { get; set; } = false;
        public string SfsMonitorPath { get; set; } = @"C:\Program Files\SFSmonitor\SFSmonitor.exe";
        public bool SfsMonitorAutoLaunch { get; set; } = true;
        /// <summary>A320: es mostra el quadrant de gas (botó TH) al panell principal. Per defecte no.</summary>
        public bool A320ThrottleVisible { get; set; } = false;
        /// <summary>A320: es mostra el mòdul FLAP (botó FLAP) al panell principal. Per defecte no.</summary>
        public bool A320FlapsVisible { get; set; } = false;
        /// <summary>A320: rectangle del mòdul FLAP al panell principal [x, y, w, h] (moure'l i redimensionar-lo amb F12); null = per defecte.</summary>
        public float[]? A320FlapsBox { get; set; }
        /// <summary>(X-Plane C172) on tenia el client les pop-out del PFD i del MFD abans que l'app les agafés [x, y, w, h] × 2, en píxels de pantalla; null = no se sap.</summary>
        public int[]? XpC172Popouts { get; set; }
        /// <summary>(FlightFactor A320) on tenia el client les pop-out de les 4 pantalles + l'ISIS abans que l'app les agafés [x, y, w, h] × 5, en píxels de pantalla; null = no se sap.</summary>
        public int[]? FfPopouts { get; set; }
        /// <summary>A320: es mostra el mòdul SPEED BRAKE (botó SPD BRK) al panell principal. Per defecte no.</summary>
        public bool A320SpeedBrakeVisible { get; set; } = false;
        /// <summary>A320: rectangle del mòdul SPEED BRAKE al panell principal [x, y, w, h]; null = per defecte.</summary>
        public float[]? A320SpeedBrakeBox { get; set; }
        /// <summary>A320: es mostra el mòdul ENG MASTER (botó ENG MASTER) al panell principal. Per defecte no.</summary>
        public bool A320EngVisible { get; set; } = false;
        /// <summary>A320: rectangle del mòdul ENG MASTER al panell principal [x, y, w, h]; null = per defecte.</summary>
        public float[]? A320EngBox { get; set; }
        /// <summary>A320: es mostra el mòdul ECAM CP (tecles de l'ECAM) al panell principal. Per defecte no.</summary>
        public bool A320EcpVisible { get; set; } = false;
        /// <summary>A320: rectangle del mòdul ECAM CP al panell principal [x, y, w, h]; null = per defecte.</summary>
        public float[]? A320EcpBox { get; set; }
        /// <summary>A320: mòduls PARK BRK, COM1 (RMP 1) i COM2 (RMP 2) al panell principal (per defecte no) i el seu rectangle [x, y, w, h] (F12); null = per defecte.</summary>
        public bool A320ParkBrakeVisible { get; set; } = false;
        public float[]? A320ParkBrakeBox { get; set; }
        public bool A320Rmp1Visible { get; set; } = false;
        public float[]? A320Rmp1Box { get; set; }
        public bool A320Rmp2Visible { get; set; } = false;
        public float[]? A320Rmp2Box { get; set; }
        /// <summary>A320: rectangle del TH al panell principal [x, y, w, h] (F12); null = per defecte.</summary>
        public float[]? A320ThBox { get; set; }
        /// <summary>A320: en tocar un rotatiu se'n mostren les zones de toc (menú AUX, OPTIONS). Per defecte sí.</summary>
        public bool A320KnobZones { get; set; } = true;
        /// <summary>(FlightFactor A320) es pinta el DDRMI al panell principal (menú AUX, OPTIONS).</summary>
        public bool A320FfDdrmi { get; set; } = true;
        /// <summary>SFS Link: avisos amagats amb "Don't show this message again" (carpeta Community | versió del paquet, SfsLinkUpdate.cs).</summary>
        public System.Collections.Generic.List<string> SfsLinkDismissed { get; set; } = new();
        /// <summary>(Pere 2026-12-30) Passos de la guia amb "Don't show this step again" marcat en fer Skip: ja no hi surten.</summary>
        public System.Collections.Generic.List<string> GuideDismissed { get; set; } = new();

        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "panelAIR");
        private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

        private static AppSettings? _instance;
        public static AppSettings Instance => _instance ??= Load();

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                        return loaded;
                }
            }
            catch
            {
                // JSON buit, mal format o il·legible: es cau als valors predeterminats sense bloquejar l'app.
            }

            var defaults = new AppSettings();
            try { defaults.Save(); } catch { }
            return defaults;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDir);
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // No bloquejar l'app si el disc no és escrivible.
            }
        }

        public void ResetToDefaults()
        {
            WelcomeCompleted = false;
            FirstConfigShown = false;
            DemoGuideShown = false;
            GuideResume = false;
            GuideDismissed = new();
            TouchScreenConfigured = false;
            SfsMonitorPath = @"C:\Program Files\SFSmonitor\SFSmonitor.exe";
            SfsMonitorAutoLaunch = true;
            Save();
        }
    }
}
