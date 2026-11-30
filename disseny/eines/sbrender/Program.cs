using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
var BF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
var asm = typeof(panelAIR1000.A320OverheadControl).Assembly;
var mt = asm.GetType(args[0])!;
float S = float.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
if (args.Length > 3) mt.GetField("TextMode", BF)?.SetValue(null, int.Parse(args[3]));
var m = Activator.CreateInstance(mt, BF, null, new object[] { "MOD", "LEVER" }, null)!;
var src = (RectangleF)mt.GetField("Src", BF)!.GetValue(m)!;
mt.GetField("Shown", BF)!.SetValue(m, true);
mt.GetProperty("Box", BF)!.SetValue(m, new RectangleF(0, 0, src.Width * S, src.Height * S));
var oh = asm.GetType("panelAIR1000.Oh")!;
oh.GetProperty("PixelScale", BF)?.SetValue(null, 1f);
oh.GetField("PixelScale", BF)?.SetValue(null, 1f);
using var bmp = new Bitmap((int)Math.Ceiling(src.Width * S) + 2, (int)Math.Ceiling(src.Height * S) + 2, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
using (var g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; mt.GetMethod("Draw")!.Invoke(m, new object[] { g }); }
bmp.Save(args[1]); Console.WriteLine($"{bmp.Width}x{bmp.Height} ratio {src.Width / src.Height:0.000}");
