using System;
using System.Threading.Tasks;

namespace SimConnect3
{
    /// <summary>(Pere 2026-12-21) En arrencar es mira, en segon pla, si l'SFS Link hi és i és l'últim a cada MSFS del PC
    /// (SfsLinkUpdate.cs). Si cal, surt la finestra (SfsLinkForm.cs); si no, no es nota res. No es fa el primer cop que
    /// s'obre l'app en mode complet: aquell dia ja surt el Setup Wizard, que té la seva targeta de l'SFS Link. En DEMO
    /// sí (Pere 2026-12-25), centrada sobre la finestra de l'app.</summary>
    public partial class frmMain
    {
        private async void StartSfsLinkCheck()
        {
            try
            {
                await Task.Delay(4000);     // primer que l'app acabi de sortir
                var r = await Task.Run(SfsLinkUpdate.CheckAsync);
                if (r == null || IsDisposed || !IsHandleCreated || (_configForm != null && !_configForm.IsDisposed)) return;
                new SfsLinkForm(r.Value.Pkg, r.Value.Items).Show(this);
            }
            catch { }
        }
    }
}
