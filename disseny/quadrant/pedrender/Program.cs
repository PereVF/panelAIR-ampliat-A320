using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

// (com l'app: conscient dels DPI, perquï¿½ les captures de finestres siguin a mida real)
if (args.Length > 2 && args[2] == "fxcls") Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
var t = typeof(panelAIR1000.A320OverheadControl);
var ctor = t.GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(bool), typeof(bool), typeof(bool) }, null)!;
// (prova) args[2] = "main": panell principal amb el TH visible, en lloc del pedestal
bool mainPanel = args.Length > 2 && args[2] == "main";
if (Environment.GetEnvironmentVariable("PEDR_RMPV2") == "1") t.GetField("RmpV2", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, true);
var c = (Control)ctor.Invoke(new object[] { !mainPanel, !mainPanel, false });
if (mainPanel) t.GetProperty("ThrottleVisible")!.SetValue(c, true);
if (mainPanel) t.GetProperty("FlapsVisible")?.SetValue(c, true);
if (mainPanel) t.GetProperty("SpeedBrakeVisible")?.SetValue(c, true);
// (prova) temps de dibuix del trim: args[2] = "trimtime"
if (args.Length > 2 && args[2] == "trimtime")
{
    var ta = t.Assembly.GetType("panelAIR1000.TrimArt")!;
    var dm = ta.GetMethod("DrawMarks", BindingFlags.NonPublic | BindingFlags.Static)!; var dcone = ta.GetMethod("DrawCone", BindingFlags.NonPublic | BindingFlags.Static)!;
    using var tbm = new Bitmap(1700, 1800, PixelFormat.Format32bppPArgb);
    using var tg2 = Graphics.FromImage(tbm); tg2.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; tg2.ScaleTransform(3.072f, 3.072f); tg2.TranslateTransform(-370, -490);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    dm.Invoke(null, new object[] { tg2, 0f }); dcone.Invoke(null, new object[] { tg2, 0f });
    Console.WriteLine($"primer: {sw.ElapsedMilliseconds} ms"); sw.Restart();
    for (int i = 1; i <= 10; i++) { tg2.Clear(Color.Transparent); dm.Invoke(null, new object[] { tg2, i * 30f }); dcone.Invoke(null, new object[] { tg2, i * 0.3f }); }
    Console.WriteLine($"mitjana: {sw.ElapsedMilliseconds / 10.0} ms per redibuix");
    return;
}
// (prova) PED_TRIM=valor: trim llegit «del simulador»
{ var tv = Environment.GetEnvironmentVariable("PED_TRIM"); if (!string.IsNullOrEmpty(tv)) t.GetMethod("SetTrim")!.Invoke(c, new object[] { float.Parse(tv, System.Globalization.CultureInfo.InvariantCulture) }); }
// (prova a la URL, sense tocar l'app) PEDR_NOSCREWS=1: treu els 2 cargols "+" de sobre i sota del rï¿½tol SPEED BRAKE
if (Environment.GetEnvironmentVariable("PEDR_NOSCREWS") == "1")
{
    var silk = (System.Collections.IList)t.GetProperty("_silk", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(c)!;
    const float pk = 0.625f;
    var targets = new[] { new PointF(522 * pk, 2070 * pk), new PointF(522 * pk, 2235 * pk) };
    for (int i = silk.Count - 1; i >= 0; i--)
    {
        var el = silk[i]!;
        if (el.GetType().Name != "OhScrew") continue;
        var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var bnd = (RectangleF)(el.GetType().GetProperty("Bounds", bf)?.GetValue(el) ?? el.GetType().GetField("Bounds", bf)!.GetValue(el)!);
        if (targets.Any(q => bnd.Contains(q))) { silk.RemoveAt(i); Console.WriteLine("cargol tret: " + bnd); }
    }
}
// (prova a la URL) palanca del TH de l'app (OhThrottle.Lever) sola, fons transparent: args[2]="lever", 3 = sortida, 4 = costat (-1/1), 5 = escala (px per unitat interna)
if (args.Length > 5 && args[2] == "lever")
{
    int side = int.Parse(args[4]); float lsc = float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture);
    float x0 = side < 0 ? 28 : 217, x1 = side < 0 ? 234 : 426, y0 = 240, y1 = 512;
    using var lbmp = new Bitmap((int)Math.Ceiling((x1 - x0) * lsc), (int)Math.Ceiling((y1 - y0) * lsc), PixelFormat.Format32bppPArgb);
    using (var lg = Graphics.FromImage(lbmp))
    {
        lg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        lg.ScaleTransform(lsc, lsc); lg.TranslateTransform(-x0, -y0);
        string part = args.Length > 6 ? args[6] : "all";
        if (part == "all")
        {
            var lm = t.Assembly.GetType("panelAIR1000.OhThrottle")!.GetMethod("Lever", BindingFlags.NonPublic | BindingFlags.Static)!;
            lm.Invoke(null, new object[] { lg, side < 0 ? 140f : 308f, 0f, side });
        }
        else LeverParts.Draw(lg, side < 0 ? 140f : 308f, 433f, side, part == "plate", part == "knob");   // (y de p = 0: 433)
    }
    lbmp.Save(args[3], ImageFormat.Png);
    Console.WriteLine($"lever ok {x0} {y0} {lbmp.Width}x{lbmp.Height}");
    return;
}
// (prova a la URL) PEDR_HIDE_PB=1: treu el pom del PARKING BRK i el seu arc (fons per dibuixar-hi propostes)
if (Environment.GetEnvironmentVariable("PEDR_HIDE_PB") == "1")
{
    var bfh = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    var els = (System.Collections.IList)t.GetProperty("_els", bfh)!.GetValue(c)!;
    for (int i = els.Count - 1; i >= 0; i--) if (els[i]!.GetType().Name == "OhParkBrake") { els.RemoveAt(i); Console.WriteLine("pom tret"); }
    var silkh = (System.Collections.IList)t.GetProperty("_silk", bfh)!.GetValue(c)!;
    for (int i = silkh.Count - 1; i >= 0; i--)
    {
        var el = silkh[i]!; if (el.GetType().Name != "OhArcDial") continue;
        var bnd = (RectangleF)(el.GetType().GetProperty("Bounds", bfh)?.GetValue(el) ?? el.GetType().GetField("Bounds", bfh)!.GetValue(el)!);
        if (bnd.Contains(new PointF(1033 * 0.625f, 2668 * 0.625f))) { silkh.RemoveAt(i); Console.WriteLine("arc tret " + bnd); }
    }
}
int W = args.Length > 0 ? int.Parse(args[0]) : 1920;
float s = W / 1250f;
// (prova a la URL) FLAPS nou: args[2] = "flapsnew", args[3] = carpeta de sortida ? fl0..fl4.png (una per posiciï¿½)
// (eina) vores d'una imatge (Sobel) per mesurar-hi lÃ­nies: args[2] = "edges", args[3] = entrada, args[4] = sortida
if (args.Length > 4 && args[2] == "edges")
{
    using var src = new Bitmap(args[3]);
    int w = src.Width, h = src.Height; var L = new float[w, h];
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var q = src.GetPixel(x, y); L[x, y] = 0.3f * q.R + 0.59f * q.G + 0.11f * q.B; }
    using var dst = new Bitmap(w, h);
    for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++)
        {
            float gx = L[x + 1, y - 1] + 2 * L[x + 1, y] + L[x + 1, y + 1] - L[x - 1, y - 1] - 2 * L[x - 1, y] - L[x - 1, y + 1];
            float gy = L[x - 1, y + 1] + 2 * L[x, y + 1] + L[x + 1, y + 1] - L[x - 1, y - 1] - 2 * L[x, y - 1] - L[x + 1, y - 1];
            int m = Math.Clamp((int)(MathF.Sqrt(gx * gx + gy * gy) * 1.2f), 0, 255);
            dst.SetPixel(x, y, Color.FromArgb(255 - m, 255 - m, 255 - m));
        }
    // quadrÃ­cula cada 50 px per mesurar
    using (var gg = Graphics.FromImage(dst))
    using (var gp = new Pen(Color.FromArgb(90, 255, 0, 0), 1))
    using (var f = new Font("Arial", 9))
    {
        for (int x = 0; x < w; x += 50) { gg.DrawLine(gp, x, 0, x, h); gg.DrawString(x.ToString(), f, Brushes.Red, x + 1, 1); }
        for (int y = 0; y < h; y += 50) { gg.DrawLine(gp, 0, y, w, y); gg.DrawString(y.ToString(), f, Brushes.Red, 1, y + 1); }
    }
    dst.Save(args[4], ImageFormat.Png);
    Console.WriteLine("edges ok");
    return;
}
// (eina) calc de lÃ­nies (lines.json) sobre una imatge, retallat i ampliat: args[2]="overlay", 3=imatge, 4=lines.json, 5=sortida, 6..9 = x y w h, 10 = zoom
if (args.Length > 10 && args[2] == "overlay")
{
    using var bg = new Bitmap(args[3]);
    // accepta lines.json ({mirrorX, layers}) o el document de la base de dades ({json: "[capesâ€¦]"})
    var txt = File.ReadAllText(args[4]);
    using (var d0 = JsonDocument.Parse(txt))
        if (d0.RootElement.TryGetProperty("json", out var jj))
            txt = "{\"mirrorX\":466,\"layers\":" + jj.GetString() + "}";
    using var doc = JsonDocument.Parse(txt);
    float mx = doc.RootElement.GetProperty("mirrorX").GetSingle();
    int ox = int.Parse(args[6]), oy = int.Parse(args[7]), ow = int.Parse(args[8]), oh = int.Parse(args[9]); float z = float.Parse(args[10], System.Globalization.CultureInfo.InvariantCulture);
    using var outb = new Bitmap((int)(ow * z), (int)(oh * z));
    using (var og = Graphics.FromImage(outb))
    {
        og.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        og.DrawImage(bg, new Rectangle(0, 0, outb.Width, outb.Height), new Rectangle(ox, oy, ow, oh), GraphicsUnit.Pixel);
        og.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        og.ScaleTransform(z, z); og.TranslateTransform(-ox, -oy);
        foreach (var ly in doc.RootElement.GetProperty("layers").EnumerateArray())
        {
            var col = ColorTranslator.FromHtml(ly.GetProperty("col").GetString()!);
            bool mir = ly.TryGetProperty("mirror", out var mm) && mm.GetBoolean();
            using var pen = new Pen(Color.FromArgb(200, col), 1.2f / z * 1.5f);
            foreach (var pl in ly.GetProperty("lines").EnumerateArray())
            {
                var pts = pl.EnumerateArray().Select(p => new PointF(p[0].GetSingle(), p[1].GetSingle())).ToArray();
                if (pts.Length > 1) og.DrawLines(pen, pts);
                if (mir && pts.Length > 1) og.DrawLines(pen, pts.Select(p => new PointF(2 * mx - p.X, p.Y)).ToArray());
            }
        }
        using var gp = new Pen(Color.FromArgb(70, 255, 0, 0), 1f / z);
        using var f = new Font("Arial", 9f / z);
        for (int x = (ox / 25) * 25; x < ox + ow; x += 25) { og.DrawLine(gp, x, oy, x, oy + oh); if (x % 50 == 0) og.DrawString(x.ToString(), f, Brushes.Red, x + 1 / z, oy); }
        for (int y = (oy / 25) * 25; y < oy + oh; y += 25) { og.DrawLine(gp, ox, y, ox + ow, y); if (y % 50 == 0) og.DrawString(y.ToString(), f, Brushes.Red, ox, y + 1 / z); }
    }
    outb.Save(args[5], ImageFormat.Png);
    Console.WriteLine("overlay ok");
    return;
}
// (prova a la URL) quadrant de gasos, peÃ§a 1 (cos) amb el calc de Pere: args[2]="thr3", 3 = sortida, 4 = document calc (json amb camp "json")
if (args.Length > 4 && args[2] == "thr3")
{
    var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    string calc;
    using (var cd = JsonDocument.Parse(File.ReadAllText(args[4])))
        calc = cd.RootElement.TryGetProperty("json", out var jj) ? jj.GetString()! : cd.RootElement.GetProperty("data").GetProperty("json").GetString()!;
    var silk = (System.Collections.IList)t.GetProperty("_silk", bf)!.GetValue(c)!;
    bool wheels = Environment.GetEnvironmentVariable("THR_WHEELS") == "1";
    for (int i = silk.Count - 1; i >= 0; i--) { var tn = silk[i]!.GetType().Name; if (tn == "OhThsScale" || (wheels && tn == "OhTrimWheel")) silk.RemoveAt(i); }
    var els = (System.Collections.IList)t.GetProperty("_els", bf)!.GetValue(c)!;
    for (int i = els.Count - 1; i >= 0; i--) if (els[i]!.GetType().Name == "OhThrottle") els.RemoveAt(i);
    float tshx = (float)t.GetProperty("CurShiftX", bf)!.GetValue(c)!, tshy = (float)t.GetProperty("CurShift", bf)!.GetValue(c)!; Console.WriteLine($"SHIFT {tshx} {tshy}");
    int Ht = (int)Math.Ceiling(3216f * 0.625f * s);
    using var tb = new Bitmap(W, Ht, PixelFormat.Format32bppPArgb);
    var tcrop = new Rectangle(960, 1240, 1880, 2120);
    t.GetMethod("DrawContent", bf)!.Invoke(c, new object[] { tb, s, tcrop, CancellationToken.None, null, true });
    using (var tg = Graphics.FromImage(tb))
    {
        tg.SetClip(tcrop);
        tg.ScaleTransform(s, s); tg.TranslateTransform(-tshx, -tshy);
        if (wheels) ThrBody.DrawWheels(tg, calc);
        ThrBody.Draw(tg, calc);
        { var sf = Environment.GetEnvironmentVariable("THR_SILK"); if (!string.IsNullOrEmpty(sf) && File.Exists(sf)) ThrBody.DrawSilk(tg, File.ReadAllText(sf)); }
    }
    using (var o = tb.Clone(tcrop, PixelFormat.Format24bppRgb)) o.Save(args[3], ImageFormat.Png);
    Console.WriteLine("thr3 ok");
    return;
}
// (prova a la URL) quadrant de gasos, 2a prova peÃ§a a peÃ§a: args[2] = "thr2", args[3] = sortida; THR2="1,2" passos actius
if (args.Length > 3 && args[2] == "thr2")
{
    var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    ThrV2.Init(t.Assembly);
    foreach (var sOn in (Environment.GetEnvironmentVariable("THR2") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) ThrV2.Steps.Add(int.Parse(sOn.Trim()));
    var els = (System.Collections.IList)t.GetProperty("_els", bf)!.GetValue(c)!;
    object? thr = null;
    foreach (var el in els) if (el!.GetType().Name == "OhThrottle") thr = el;
    els.Remove(thr!);
    float tshx = (float)t.GetProperty("CurShiftX", bf)!.GetValue(c)!, tshy = (float)t.GetProperty("CurShift", bf)!.GetValue(c)!;
    int Ht = (int)Math.Ceiling(3216f * 0.625f * s);
    using var tb = new Bitmap(W, Ht, PixelFormat.Format32bppPArgb);
    var tcrop = new Rectangle(960, 1240, 1880, 2120);
    t.GetMethod("DrawContent", bf)!.Invoke(c, new object[] { tb, s, tcrop, CancellationToken.None, null, true });
    using (var tg = Graphics.FromImage(tb))
    {
        tg.SetClip(tcrop);
        tg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        tg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        tg.ScaleTransform(s, s); tg.TranslateTransform(-tshx, -tshy);
        ThrV2.Quadrant(tg, thr!);
    }
    using (var o = tb.Clone(tcrop, PixelFormat.Format24bppRgb)) o.Save(args[3], ImageFormat.Png);
    Console.WriteLine("thr2 ok");
    return;
}
// (prova a la URL) quadrant de gasos nou: args[2] = "thrnew", args[3] = fitxer de sortida (retall). THR_OFF="1,6" revertir punts
if (args.Length > 3 && args[2] == "thrnew")
{
    var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    ThrNew.Init(t.Assembly);
    foreach (var sOff in (Environment.GetEnvironmentVariable("THR_OFF") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) ThrNew.Off.Add(int.Parse(sOff.Trim()));
    const float pk = 0.625f;
    var silk = (System.Collections.IList)t.GetProperty("_silk", bf)!.GetValue(c)!;
    RectangleF Bnd(object o) => (RectangleF)(o.GetType().GetProperty("Bounds", bf)?.GetValue(o) ?? o.GetType().GetField("Bounds", bf)!.GetValue(o)!);
    var wheels = new List<RectangleF>(); var scales = new List<(RectangleF, bool)>();
    for (int i = silk.Count - 1; i >= 0; i--)
    {
        var el = silk[i]!; var tn = el.GetType().Name; var bb = Bnd(el);
        if (tn == "OhTrimWheel" && ThrNew.On(1)) { wheels.Add((RectangleF)el.GetType().GetField("_r", bf)!.GetValue(el)!); silk.RemoveAt(i); }
        else if (tn == "OhThsScale" && ThrNew.On(2)) { scales.Add(((RectangleF)el.GetType().GetField("_r", bf)!.GetValue(el)!, (bool)el.GetType().GetField("_left", bf)!.GetValue(el)!)); silk.RemoveAt(i); }
        else if (ThrNew.On(10) && tn == "OhPanel" && bb.Contains(992 * pk, 1642 * pk) && bb.Height < 80 * pk) silk.RemoveAt(i);
        else if (ThrNew.On(10) && tn == "OhLabel" && bb.Contains(909 * pk, 1644 * pk)) silk.RemoveAt(i);
        else if (ThrNew.On(10) && tn == "OhLabel" && bb.Contains(1086 * pk, 1644 * pk)) silk.RemoveAt(i);
    }
    var els = (System.Collections.IList)t.GetProperty("_els", bf)!.GetValue(c)!;
    object? thr = null;
    foreach (var el in els) if (el!.GetType().Name == "OhThrottle") thr = el;
    els.Remove(thr!);
    float tshx = (float)t.GetProperty("CurShiftX", bf)!.GetValue(c)!, tshy = (float)t.GetProperty("CurShift", bf)!.GetValue(c)!;
    int Ht = (int)Math.Ceiling(3216f * 0.625f * s);
    using var tb = new Bitmap(W, Ht, PixelFormat.Format32bppPArgb);
    var tdc = t.GetMethod("DrawContent", bf)!;
    var tcrop = new Rectangle(960, 1240, 1880, 2120);
    tdc.Invoke(c, new object[] { tb, s, tcrop, CancellationToken.None, null, true });
    using (var tg = Graphics.FromImage(tb))
    {
        tg.SetClip(tcrop);
        tg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        tg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        tg.ScaleTransform(s, s); tg.TranslateTransform(-tshx, -tshy);
        foreach (var (r, left) in scales) ThrNew.ThsDrum(tg, r, left, pk);
        foreach (var r in wheels) ThrNew.TrimWheel(tg, r, r.X < 640 * pk);
        ThrNew.Quadrant(tg, thr!);
    }
    using (var o = tb.Clone(tcrop, PixelFormat.Format24bppRgb)) o.Save(args[3], ImageFormat.Png);
    Console.WriteLine("thr ok");
    return;
}
if (args.Length > 3 && args[2] == "flapsnew")
{
    var bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    var byId = (System.Collections.IDictionary)t.GetField("_byId", bf)!.GetValue(c)!;
    var fl = byId["PED_FLAPS"]!; var ft = fl.GetType();
    var gate = (RectangleF)ft.GetField("_gate", bf)!.GetValue(fl)!;
    var det = (float[])ft.GetField("_det", bf)!.GetValue(fl)!;
    var lab = (string[])ft.GetField("_lab", bf)!.GetValue(fl)!;
    float fgw = (float)ft.GetField("_gw", bf)!.GetValue(fl)!, fgh = (float)ft.GetField("_gh", bf)!.GetValue(fl)!;
    // l'element antic fora (es dibuixa el nou a sobre del fons)
    var els = (System.Collections.IList)t.GetProperty("_els", bf)!.GetValue(c)!;
    els.Remove(fl);
    // rÃ¨tol FLAPS: 137 px (4K) a l'esquerra â†’ la F a 20 px del voltant de la hucha
    foreach (var si in (System.Collections.IList)t.GetProperty("_silk", bf)!.GetValue(c)!)
    {
        var st = si.GetType();
        if (st.Name != "OhLabel" || (string)st.GetField("_t", bf)!.GetValue(si)! != "FLAPS") continue;
        float ddx = -137f / 3.072f;
        st.GetField("_x", bf)!.SetValue(si, (float)st.GetField("_x", bf)!.GetValue(si)! + ddx);
        for (var bt = st; bt != null; bt = bt.BaseType)
        {
            var bpp = bt.GetProperty("Bounds", bf | BindingFlags.DeclaredOnly);
            if (bpp != null && bpp.CanWrite) { var bb = (RectangleF)bpp.GetValue(si)!; bb.Offset(ddx, 0); bpp.SetValue(si, bb); break; }
            var bff = bt.GetField("Bounds", bf | BindingFlags.DeclaredOnly) ?? bt.GetField("<Bounds>k__BackingField", bf | BindingFlags.DeclaredOnly);
            if (bff != null) { var bb = (RectangleF)bff.GetValue(si)!; bb.Offset(ddx, 0); bff.SetValue(si, bb); break; }
        }
    }
    float fshx = (float)t.GetProperty("CurShiftX", bf)!.GetValue(c)!, fshy = (float)t.GetProperty("CurShift", bf)!.GetValue(c)!;
    int Hh = (int)Math.Ceiling(3216f * 0.625f * s);
    using var fbmp = new Bitmap(W, Hh, PixelFormat.Format32bppPArgb);
    var fdc = t.GetMethod("DrawContent", bf)!;
    var crop = Rectangle.FromLTRB((int)((gate.X - fshx) * s) - 260, (int)((gate.Y - fshy) * s) - 520, (int)((gate.Right - fshx) * s) + 520, (int)((gate.Bottom - fshy) * s) + 90);
    var meta = new List<string>();
    for (int i = 0; i < det.Length; i++)
    {
        // capes: 1 = nomÃ©s el panell (sense res del FLAPS); 4 = voltant + hucha + coll + llengÃ¼etes (transparent)
        // (la pÃ gina hi pinta entremig l'ombra del voltant, i a sobre el subpom i el pom)
        foreach (int L in new[] { 1, 4 })
        {
            if (L == 1) fdc.Invoke(c, new object[] { fbmp, s, crop, CancellationToken.None, null, true });
            else
            {
                using (var cg = Graphics.FromImage(fbmp)) cg.Clear(Color.Transparent);
                FlapsNew.Layer = 1;
                using var fg = Graphics.FromImage(fbmp);
                fg.SetClip(crop);
                fg.ScaleTransform(s, s); fg.TranslateTransform(-fshx, -fshy);
                FlapsNew.Draw(fg, gate, det, lab, fgw, fgh, det[i]);
            }
            using var o = fbmp.Clone(crop, L == 1 ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb);
            o.Save(Path.Combine(args[3], $"fl{i}_{L}.png"), ImageFormat.Png);
        }
        if (i == 0)
        {
            var sr = FlapsNew.LastSurround;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            File.WriteAllText(Path.Combine(args[3], "surround.json"), string.Format(inv, "[{0},{1},{2},{3}]",
                (sr.X - fshx) * s - crop.X, (sr.Y - fshy) * s - crop.Y, sr.Width * s, sr.Height * s));
        }
        float ecx = (gate.X + gate.Width / 2 - fshx) * s - crop.X, ecy = (FlapsNew.LastGripCy - fshy) * s - crop.Y;   // centre del pom (px)
        meta.Add($"[{ecx.ToString(System.Globalization.CultureInfo.InvariantCulture)},{ecy.ToString(System.Globalization.CultureInfo.InvariantCulture)}]");
    }
    FlapsNew.Layer = 0;
    File.WriteAllText(Path.Combine(args[3], "meta.json"), "[" + string.Join(",", meta) + "]");
    Console.WriteLine("flaps ok " + crop);
    return;
}
int H = (int)Math.Ceiling(3216f * 0.625f * s);

// opcional: text real de la MCDU 1 llegit d'X-Plane (REST)
if (args.Length > 2 && args[2] == "xp")
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    const string B = "http://localhost:8086/api/v3/";
    using var doc = JsonDocument.Parse(await http.GetStringAsync(B + "datarefs?fields=id,name,value_type"));
    var text = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
    var jobs = new List<Task>();
    foreach (var e in doc.RootElement.GetProperty("data").EnumerateArray())
    {
        var name = e.GetProperty("name").GetString()!;
        if (!name.StartsWith("AirbusFBW/MCDU1") || e.GetProperty("value_type").GetString() != "data") continue;
        long id = e.GetProperty("id").GetInt64();
        jobs.Add(Task.Run(async () =>
        {
            using var v = JsonDocument.Parse(await http.GetStringAsync(B + "datarefs/" + id + "/value"));
            var b64 = v.RootElement.GetProperty("data").GetString() ?? "";
            text[name] = Encoding.Latin1.GetString(Convert.FromBase64String(b64)).Split('\0')[0];
        }));
    }
    await Task.WhenAll(jobs);
    var scr = panelAIR1000.McduScreen.Build(1, n => text.TryGetValue(n, out var x) ? x : null);
    t.GetMethod("SetMcdu")!.Invoke(c, new object[] { 1, scr });
    Console.WriteLine("MCDU1: " + text.Count + " datarefs");
}

if (args.Length > 2 && args[2] == "fenix")
{
    // enllaÃ§ real amb el Fenix (WebSocket GraphQL): s'espera la primera pantalla de cada MCDU
    // (el control de Windows Forms instalÂ·la un context que, sense bucle de missatges, bloqueja els await)
    SynchronizationContext.SetSynchronizationContext(null);
    var lt = typeof(panelAIR1000.A320OverheadControl).Assembly.GetType("panelAIR1000.FenixMcduLink")!;
    var link = Activator.CreateInstance(lt, true)!;
    var got = new System.Collections.Concurrent.ConcurrentDictionary<int, panelAIR1000.McduScreen>();
    var ev = lt.GetEvent("McduChanged")!;
    ev.AddEventHandler(link, new Action<int, panelAIR1000.McduScreen>((u, sc) => got[u] = sc));
    lt.GetMethod("Start")!.Invoke(link, null);
    for (int i = 0; i < 100 && got.Count < 2; i++) await Task.Delay(100);
    Console.WriteLine("connectat=" + lt.GetProperty("Connected")!.GetValue(link) + " pantalles=" + got.Count);
    foreach (var kv in got)
    {
        Console.WriteLine("MCDU" + kv.Key + ":");
        for (int r = 0; r < panelAIR1000.McduScreen.Rows; r++) Console.WriteLine("  |" + kv.Value.RowText(r) + "|");
        t.GetMethod("SetMcdu")!.Invoke(c, new object[] { kv.Key, kv.Value });
    }
    lt.GetMethod("Stop")!.Invoke(link, null);
}

if (args.Length > 2 && args[2] == "demo")
{
    // pÃ gina TAKE OFF de la captura del ToLiss (per comparar la disposiciÃ³)
    var d = new Dictionary<string, string>
    {
        ["AirbusFBW/MCDU1titlew"] = "      ATC VERT REQ   QO",
        ["AirbusFBW/MCDU1stitlew"] = "Q O",
        ["AirbusFBW/MCDU1label1w"] = " V1  FLP RETR      RWY",
        ["AirbusFBW/MCDU1cont1s"] = "EEE",
        ["AirbusFBW/MCDU1cont1w"] = "       F=          ---",
        ["AirbusFBW/MCDU1cont1g"] = "          149",
        ["AirbusFBW/MCDU1label2w"] = " VR  SLT RETR  TO SHIFT",
        ["AirbusFBW/MCDU1cont2s"] = "EEE                 A B",
        ["AirbusFBW/MCDU1cont2b"] = "                     M",
        ["AirbusFBW/MCDU1cont2w"] = "       S=",
        ["AirbusFBW/MCDU1cont2g"] = "          195",
        ["AirbusFBW/MCDU1label3w"] = " V2     CLEAN  FLAPS/THS",
        ["AirbusFBW/MCDU1cont3s"] = "EEE            A B A B",
        ["AirbusFBW/MCDU1cont3b"] = "                   /",
        ["AirbusFBW/MCDU1cont3w"] = "       O=",
        ["AirbusFBW/MCDU1cont3g"] = "          213",
        ["AirbusFBW/MCDU1label4w"] = "TRANS ALT  FLEX TO TEMP",
        ["AirbusFBW/MCDU1cont4b"] = " 5000",
        ["AirbusFBW/MCDU1cont4s"] = "                     A B",
        ["AirbusFBW/MCDU1label5w"] = "THR RED/ACC  ENG OUT ACC",
        ["AirbusFBW/MCDU1scont5g"] = " 1650/1650         1150",
        ["AirbusFBW/MCDU1label6w"] = " UPLINK            NEXT",
        ["AirbusFBW/MCDU1cont6w"] = "<TO DATA         PHASE>",
        ["AirbusFBW/MCDU1spw"] = "PG084| A|A",
    };
    var scr = panelAIR1000.McduScreen.Build(1, n => d.TryGetValue(n, out var x) ? x : null);
    t.GetMethod("SetMcdu")!.Invoke(c, new object[] { 1, scr });
}

if (args.Length > 2 && args[2] == "fbw")
{
    var json = File.ReadAllText(args[3]);
    var lt = typeof(panelAIR1000.A320OverheadControl).Assembly.GetType("panelAIR1000.FbwMcduLink")!;
    using var jd = JsonDocument.Parse(json);
    var scr = (panelAIR1000.McduScreen)lt.GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { jd.RootElement.GetProperty("left") })!;
    for (int r = 0; r < panelAIR1000.McduScreen.Rows; r++) Console.WriteLine("  |" + scr.RowText(r) + "|");
    t.GetMethod("SetMcdu")!.Invoke(c, new object[] { 1, scr });
}

if (args.Length > 2 && args[2] == "fbwlive")
{
    SynchronizationContext.SetSynchronizationContext(null);
    var lt = typeof(panelAIR1000.A320OverheadControl).Assembly.GetType("panelAIR1000.FbwMcduLink")!;
    var link = Activator.CreateInstance(lt, true)!;
    var got = new System.Collections.Concurrent.ConcurrentDictionary<int, panelAIR1000.McduScreen>();
    lt.GetEvent("McduChanged")!.AddEventHandler(link, new Action<int, panelAIR1000.McduScreen>((u, sc) => got[u] = sc));
    lt.GetMethod("Start")!.Invoke(link, null);
    await Task.Delay(8000);
    Console.WriteLine("connectat=" + lt.GetProperty("Connected")!.GetValue(link) + " pantalles=" + got.Count);
    foreach (var kv in got) { Console.WriteLine("MCDU" + kv.Key); for (int r = 0; r < 14; r++) Console.WriteLine("  |" + kv.Value.RowText(r) + "|"); }
    lt.GetMethod("Stop")!.Invoke(link, null);
}

if (args.Length > 2 && args[2] == "mod")
{
    var m = (Control)ctor.Invoke(new object[] { true, false, true });
    m.Bounds = new Rectangle(0, 0, int.Parse(args[3]), 2000);
    var eb = t.GetMethod("EnsureBitmap", BindingFlags.NonPublic | BindingFlags.Instance)!;
    eb.Invoke(m, null);
    var mb = (Bitmap)t.GetField("_bmp", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(m)!;
    int offX = (int)t.GetField("_offX", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(m)!;
    using var crop = mb.Clone(new Rectangle(-offX, 0, m.Width, mb.Height), PixelFormat.Format32bppArgb);
    crop.Save(args[1]); Console.WriteLine($"mod {m.Width}x{mb.Height}"); return;
}

if (args.Length > 2 && args[2] == "fxcls")
{
    var asm = typeof(panelAIR1000.A320OverheadControl).Assembly;
    var xw = asm.GetType("SimConnect3.XPlaneWindows")!;
    var fm = asm.GetTypes().First(tt => tt.Name == "frmMain");
    var findAll = xw.GetMethod("FindAll")!;
    var cap = xw.GetMethod("Capture")!;
    var cls = fm.GetMethod("ClassifyFenix", BindingFlags.NonPublic | BindingFlags.Static)!;
    foreach (var title in new[] { "WASMINSTRUMENT", "FENIXWASMINSTRUMENT" })
    {
        var list = (List<IntPtr>)findAll.Invoke(null, new object[] { title, new[] { "FlightSimulator", "FlightSimulator2024" } })!;
        foreach (var h in list)
        {
            using var b = (Bitmap?)cap.Invoke(null, new object[] { h });
            int k = b == null ? -99 : (int)cls.Invoke(null, new object[] { b })!;
            Console.WriteLine($"{title} {h} {(b == null ? "no capture" : b.Width + "x" + b.Height)} kind={k}");
            b?.Save(Path.Combine(Path.GetDirectoryName(args[1])!, $"fx_{h}.png"));
        }
    }
    return;
}

if (args.Length > 2 && args[2] == "sbarm")
{
    var byId = (System.Collections.IDictionary)t.GetField("_byId", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(c)!;
    var sb = byId["PED_SPEEDBRAKE"]!;
    sb.GetType().GetField("Armed")!.SetValue(sb, true);
    sb.GetType().GetField("_arm", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(sb, 1f);
}

using var bmp = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
var dc = t.GetMethod("DrawContent", BindingFlags.NonPublic | BindingFlags.Instance)!;

// seqï¿½ï¿½ncia del SPEED BRAKE (per a la pï¿½gina amb lliscador): args[3] = carpeta, args[4..7] = retall x y w h
if (args.Length > 7 && args[2] == "sbseq")
{
    var byId = (System.Collections.IDictionary)t.GetField("_byId", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(c)!;
    var sb = byId["PED_SPEEDBRAKE"]!;
    var posF = sb.GetType().GetField("Pos")!;
    var crop = new Rectangle(int.Parse(args[4]), int.Parse(args[5]), int.Parse(args[6]), int.Parse(args[7]));
    var jpg = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
    var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
    const int N = 40;
    var sbT = sb.GetType();
    if (args.Length > 8 && args[8] == "noring") sbT.GetField("HideRing", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, true);
    float Fv(string n) => (float)sbT.GetField(n, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(sb)!;
    float shx = (float)t.GetProperty("CurShiftX", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public)!.GetValue(c)!;
    float shy = (float)t.GetProperty("CurShift", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public)!.GetValue(c)!;
    float scx = Fv("_cx"), gw = Fv("_gw"), gh = Fv("_gh"), y0 = Fv("_y0"), y1 = Fv("_y1");
    float shw = gw * 0.16f;
    float PX(float x) => (x - shx) * s - crop.X; float PY(float y) => (y - shy) * s - crop.Y;
    // a p = 0: base del pom, entrada del coll (centre del forat); dy = desplaï¿½ament per p = 1
    var meta = new
    {
        cx = PX(scx), shw = shw * s, gripBottom = PY(y0 + gh / 2), entry = PY(y0 - gh / 2 + gh * 0.6f + gh * 0.84f - shw * 0.7f),
        dy = (y1 - y0) * s, sry = shw * 1.5f / 1.3f * s, unit = s, lift = gh * 0.1f * s
    };
    bool armed = args.Length > 9 && args[9] == "armed";
    if (armed)
    {
        sbT.GetField("Armed")!.SetValue(sb, true);
        sbT.GetField("_arm", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(sb, 1f);
    }
    string pre = armed ? "a" : "f";
    File.WriteAllText(Path.Combine(args[3], "meta.json"), JsonSerializer.Serialize(meta));
    for (int i = 0; i <= N; i++)
    {
        posF.SetValue(sb, i / (float)N);
        dc.Invoke(c, new object[] { bmp, s, crop, CancellationToken.None, null, true });
        using var o = bmp.Clone(crop, PixelFormat.Format24bppRgb);
        o.Save(Path.Combine(args[3], $"{pre}{i:00}.jpg"), jpg, ep);
    }
    Console.WriteLine("seq ok");
    return;
}
dc.Invoke(c, new object[] { bmp, s, new Rectangle(0, 0, W, H), CancellationToken.None, null, true });
// (prova a la URL, sense tocar l'app) racons nomï¿½s foscos: es tapa el relleu amb el fosc
if (args.Length > 2 && args[2] == "welldark")
{
    var wells = (RectangleF[])t.GetField("PedWells", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
    float wshx = (float)t.GetProperty("CurShiftX", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(c)!;
    float wshy = (float)t.GetProperty("CurShift", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(c)!;
    float wr = args.Length > 3 ? float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 12f;   // radi (unitats)
    var frame = ((PointF[])t.GetField("PedFramePoly", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!)
        .Select(q => new PointF((q.X - wshx) * s, (q.Y - wshy) * s)).ToArray();
    for (int wi = 0; wi < wells.Length; wi++)
    {
        var w = wells[wi]; bool left = wi == 0;
        var r = RectangleF.FromLTRB((w.Left - wshx) * s, (w.Top - wshy) * s, (w.Right - wshx) * s, (w.Bottom - wshy) * s);
        float R = wr * s, r2 = 2.5f * s;   // radi de la cantonada oberta (nou) i de la tancada (l'original del marc)
        int m = 4;                          // marge (px) que es repinta dins el marc, per netejar les vores
        // 1) es torna a pintar net: el marc (per columnes, el to de sobre; al costat de la columna estreta, el del costat)
        int xa = Math.Max(0, (int)Math.Floor(Math.Min(r.Left, r.Right) - m)), xb = Math.Min(bmp.Width, (int)Math.Ceiling(Math.Max(r.Left, r.Right) + m));
        // (per dalt, nomï¿½s dins la franja del marc: no es toca el panell de sobre ni la seva ombra; es copia la fila de
        //  just a sobre de la zona repintada, que ï¿½s marc)
        int ya = (int)Math.Floor(r.Top - 10), yb = Math.Min(bmp.Height, (int)Math.Ceiling(r.Bottom));
        var rowAbove = new Color[bmp.Width];
        for (int x = 0; x < bmp.Width; x++) rowAbove[x] = bmp.GetPixel(x, ya - 2);
        float colX = left ? r.Right : r.Left;   // vora de la columna estreta
        for (int y = ya; y < yb; y++)
            for (int x = xa; x < xb; x++)
            {
                bool beside = left ? x >= colX - 1 : x <= colX + 1;
                var src = beside && y >= r.Top ? bmp.GetPixel(Math.Clamp((int)(left ? colX + m + 3 : colX - m - 3), 0, bmp.Width - 1), y)
                                               : rowAbove[Math.Clamp(x, 3, bmp.Width - 4)];
                bmp.SetPixel(x, y, src);
            }
        using var wg = Graphics.FromImage(bmp);
        wg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var db = new SolidBrush(Color.FromArgb(0x16, 0x1a, 0x1f));
        // 2) el fosc, en una sola forma: cantonada oberta amb radi gran (la vora de fora del marc gira cap a l'horitzontal),
        //    vora de dalt, cantonada tancada amb el radi original, i avall
        float ox = left ? r.Left : r.Right, ix = left ? r.Right : r.Left, sg = left ? 1 : -1, T = r.Top, B = r.Bottom + 2;
        using var gp = new System.Drawing.Drawing2D.GraphicsPath();
        if (left)
        {
            gp.AddArc(ox, T - 2 * R, 2 * R, 2 * R, 180, -90);                  // (ox, T-R) ? (ox+R, T)
            gp.AddLine(ox + R, T, ix - r2, T);
            gp.AddArc(ix - 2 * r2, T, 2 * r2, 2 * r2, 270, 90);                 // ? (ix, T+r2)
            gp.AddLine(ix, T + r2, ix, B);
            gp.AddLine(ix, B, ox - 2, B);
            gp.AddLine(ox - 2, B, ox - 2, T - R);
        }
        else
        {
            gp.AddArc(ox - 2 * R, T - 2 * R, 2 * R, 2 * R, 0, 90);              // (ox, T-R) ? (ox-R, T)
            gp.AddLine(ox - R, T, ix + r2, T);
            gp.AddArc(ix, T, 2 * r2, 2 * r2, 270, -90);                         // ? (ix, T+r2)
            gp.AddLine(ix, T + r2, ix, B);
            gp.AddLine(ix, B, ox + 2, B);
            gp.AddLine(ox + 2, B, ox + 2, T - R);
        }
        gp.CloseFigure();
        wg.FillPath(db, gp);

        // 3) paret: cara de sota del tram on la part ampla passa a l'estreta (vista des de la cua). Entre la vora de dalt
        //    del perï¿½metre, una ratlla inclinada (busca a les 23 minuts: 138ï¿½) de 25 px d'alï¿½ada i una horitzontal fins a la
        //    columna estreta
        float wallH = 25f, ang = 138f * MathF.PI / 180f;
        float dxW = wallH * MathF.Sin(ang) / -MathF.Cos(ang);
        float X(float d) => ox + sg * d;                     // d = distï¿½ncia des de la vora de fora
        // inici de la ratlla: "arc" (variant nova) = al punt de l'arc de la cantonada oberta on la seva direcciï¿½ ï¿½s la de
        // la ratlla (hi surt tangent); "vora" (variant d'abans, per poder tornar-hi) = a la vora horitzontal, 4 px desprï¿½s
        bool fromArc = !(args.Length > 4 && args[4] == "vora");
        float pin = Math.Abs(ix - ox);
        float q0x, q0y;                                        // punt d'inici (d = distï¿½ncia des de la vora de fora)
        if (fromArc) { q0x = R - R * MathF.Cos(42f * MathF.PI / 180f); q0y = T - R + R * MathF.Sin(138f * MathF.PI / 180f); }
        else { q0x = R + 4; q0y = T; }
        float offPx = args.Length > 5 ? float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture) : 0f;   // desplaï¿½ament de prova (px)
        float p0 = q0x + offPx, p1 = q0x + offPx + (T + wallH - q0y) * MathF.Sin(ang) / -MathF.Cos(ang);
        using var wp = new System.Drawing.Drawing2D.GraphicsPath();
        wp.AddLine(X(p0), q0y, X(p1), T + wallH);
        wp.AddLine(X(p1), T + wallH, X(pin), T + wallH);
        wp.AddLine(X(pin), T + wallH, X(pin), T + r2);
        if (left) wp.AddArc(ix - 2 * r2, T, 2 * r2, 2 * r2, 0, -90); else wp.AddArc(ix, T, 2 * r2, 2 * r2, 180, 90);
        if (fromArc)
        {
            // vora de dalt: horitzontal fins on acaba l'arc i desprï¿½s l'arc mateix fins al punt d'inici
            wp.AddLine(X(pin - r2), T, X(R), T);
            if (left) wp.AddArc(ox, T - 2 * R, 2 * R, 2 * R, 90, 48); else wp.AddArc(ox - 2 * R, T - 2 * R, 2 * R, 2 * R, 90, -48);
        }
        wp.CloseFigure();
        // ombra curta de la paret cap al fosc (sota la ratlla horitzontal)
        using (var shb = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(0, T + wallH - 0.5f, 10, 13), Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
            wg.FillRectangle(shb, RectangleF.FromLTRB(Math.Min(X(p1), X(pin)), T + wallH, Math.Max(X(p1), X(pin)), T + wallH + 12));
        // cara: to del marc a l'ombra, mï¿½s clar a dalt (on toca el marc) i mï¿½s fosc a baix
        using (var fb = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(0, q0y - 0.5f, 10, T + wallH - q0y + 1), Color.FromArgb(52, 63, 75), Color.FromArgb(30, 37, 45), 90f))
            wg.FillPath(fb, wp);
        // llum suau cap a l'esquerra (prop de l'aresta inclinada, on gira el volum)
        var lrect = new RectangleF(Math.Min(X(p0), X(p1 + 40)) - 0.5f, T - 1, Math.Abs(X(p1 + 40) - X(p0)) + 1, wallH + 2);
        using (var lb = new System.Drawing.Drawing2D.LinearGradientBrush(lrect,
                   Color.FromArgb(left ? 34 : 0, 170, 185, 200), Color.FromArgb(left ? 0 : 34, 170, 185, 200), 0f))
        {
            var stl = wg.Save(); wg.SetClip(lrect);   // (sense repetir el degradat fora del seu tram)
            wg.FillPath(lb, wp);
            wg.Restore(stl);
        }
        // textura: gra fi (com el marc), molt suau
        var rnd = new Random(1234 + wi);
        var wb = wp.GetBounds();
        using (var tg = new Region(wp))
            for (int y = (int)wb.Top; y <= (int)wb.Bottom; y++)
                for (int x = (int)wb.Left; x <= (int)wb.Right; x++)
                    if (tg.IsVisible(x + 0.5f, y + 0.5f))
                    {
                        var c0 = bmp.GetPixel(x, y); int n = rnd.Next(-5, 6);
                        bmp.SetPixel(x, y, Color.FromArgb(Math.Clamp(c0.R + n, 0, 255), Math.Clamp(c0.G + n, 0, 255), Math.Clamp(c0.B + n, 0, 255)));
                    }
        // lluentors: aresta fina a la ratlla inclinada i, mï¿½s suau, a la de baix
        using (var e1 = new Pen(Color.FromArgb(150, 125, 140, 156), 1.3f)) wg.DrawLine(e1, X(p0), q0y + 0.5f, X(p1), T + wallH);
        using (var e2 = new Pen(Color.FromArgb(90, 110, 124, 140), 1f)) wg.DrawLine(e2, X(p1), T + wallH - 0.5f, X(pin) - sg * 1, T + wallH - 0.5f);
    }
}
string outp = args.Length > 1 ? args[1] : "ped.png";
bmp.Save(outp, ImageFormat.Png);
Console.WriteLine($"{W}x{H} -> {outp}");








