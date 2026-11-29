using System.Text.Json;
namespace LogiTray;
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if(args.Contains("--benchmark")) { ApplicationConfiguration.Initialize(); PollBenchmark.Run(); return; }
        if(args.Contains("--preview"))
        {
            using var preview = new Bitmap(240, 64);
            using var g = Graphics.FromImage(preview); g.Clear(Color.FromArgb(32,32,32));
            using var number = TrayArtwork.Number("35", true); using var battery = TrayArtwork.Number("35", false);
            g.DrawImageUnscaled(number, 20, 16); g.DrawImageUnscaled(battery, 58, 16);
            using var full = TrayArtwork.Number("100", true); g.DrawImageUnscaled(full, 120, 16);
            preview.Save(Path.Combine(AppContext.BaseDirectory, "preview.png")); return;
        }
        if(args.Contains("--diagnose"))
        {
            var log = new List<string>();
            var devices = BatteryReader.Scan(log.Add);
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "diagnostics.json"), JsonSerializer.Serialize(new { devices, log }, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        using var mutex = new Mutex(true, "LogiTray.User." + Environment.UserName, out bool first);
        if(!first) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp(args.Contains("--menu-preview")));
    }
}




