using System.Diagnostics;
using System.Text.Json;
namespace LogiTray;
internal static class PollBenchmark
{
    public static void Run()
    {
        using var process = Process.GetCurrentProcess();
        var startCpu = process.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        var samples = new List<object>();
        for (int i = 0; i < 6; i++)
        {
            var wait = i * 10000L - clock.ElapsedMilliseconds;
            if(wait > 0) Thread.Sleep((int)wait);
            var metrics = new ScanMetrics();
            var scan = Stopwatch.StartNew();
            var devices = BatteryReader.Scan(metrics: metrics);
            // Include the same icon drawing work as the running tray app.
            var lowest = devices.OrderBy(d => d.Percent).FirstOrDefault();
            using var bitmap = TrayArtwork.Number(lowest?.Percent.ToString() ?? "–", lowest?.Status == "Заряжается");
            using var icon = TrayArtwork.ToIcon(bitmap);
            samples.Add(new { index = i + 1, milliseconds = scan.Elapsed.TotalMilliseconds,
                requests = metrics.Requests, sentBytes = metrics.SentBytes, receivedBytes = metrics.ReceivedBytes,
                devices = devices.Select(d => new { d.Name, d.Percent, d.Status }).ToArray() });
        }
        var remaining = 60000L - clock.ElapsedMilliseconds;
        if(remaining > 0) Thread.Sleep((int)remaining);
        process.Refresh();
        double cpuMs = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
        var output = new { seconds = clock.Elapsed.TotalSeconds, cpuMilliseconds = cpuMs,
            oneCorePercent = cpuMs / clock.Elapsed.TotalMilliseconds * 100,
            totalCpuPercent = cpuMs / clock.Elapsed.TotalMilliseconds * 100 / Environment.ProcessorCount,
            logicalProcessors = Environment.ProcessorCount, workingSetMiB = process.WorkingSet64 / 1048576.0, samples };
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "poll-benchmark.json"),
            JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
    }
}
