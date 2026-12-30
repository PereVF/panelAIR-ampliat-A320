namespace SimConnect3
{
    /// <summary>
    /// (Pere 2026-12-30, abans de distribuir) Diagnosi: fotos de l'estat (*_state.txt), registres d'ordres (*_cmd_log.txt),
    /// noms (ini_names_*.txt), ordres i dibuixos per fitxer (*_cmd.flag, *_render.flag) i els canvis de valors al
    /// panelAIR_App_crash.txt. Al client no li surt mai cap d'aquests fitxers: només funcionen si al costat de l'exe hi
    /// ha el fitxer panelAIR_diag.flag (per a les proves). Els errors de debò (excepcions) es continuen apuntant.
    /// </summary>
    internal static class Diag
    {
        internal static readonly bool On = System.IO.File.Exists(System.IO.Path.Combine(System.AppContext.BaseDirectory, "panelAIR_diag.flag"));
    }
}
