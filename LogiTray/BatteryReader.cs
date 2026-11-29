using HidSharp;
using System.Text;
using System.Text.Json;
namespace LogiTray;
internal record BatteryDevice(string Id, string Name, int Percent, string Status, DateTime Updated);
internal sealed class ScanMetrics { public int Requests; public long SentBytes; public long ReceivedBytes; }
internal static class BatteryReader
{
    public static List<BatteryDevice> Scan(Action<string>? log = null, ScanMetrics? metrics = null)
    {
        var result = new List<BatteryDevice>();
        foreach (var device in DeviceList.Local.GetHidDevices(0x046d))
        {
            try
            {
                log?.Invoke($"HID {device.DevicePath} in={device.GetMaxInputReportLength()} out={device.GetMaxOutputReportLength()}");
                if (device.GetMaxOutputReportLength() < 20 || device.GetMaxInputReportLength() < 20) continue;
                using var stream = device.Open();
                var shortDevice = DeviceList.Local.GetHidDevices(0x046d).FirstOrDefault(d => d.DevicePath.Split("&col")[0] == device.DevicePath.Split("&col")[0] && d.GetMaxInputReportLength() == 7);
                using var shortStream = shortDevice?.Open();
                if(shortStream != null) shortStream.ReadTimeout = 150;
                stream.ReadTimeout = 150; stream.WriteTimeout = 350;
                foreach (byte slot in new byte[] { 1, 2, 3, 4, 5, 6, 255 })
                {
                    try
                    {
                        byte[]? Request(byte feature, byte function, params byte[] args)
                        {
                            var packet = new byte[device.GetMaxOutputReportLength()];
                            packet[0] = 0x11; packet[1] = slot; packet[2] = feature; packet[3] = (byte)(function | 0x0B);
                            Array.Copy(args, 0, packet, 4, Math.Min(args.Length, 16));
                            stream.Write(packet);
                            if(metrics != null) { metrics.Requests++; metrics.SentBytes += packet.Length; }
                            var until = Environment.TickCount64 + 1800;
                            var response = new byte[device.GetMaxInputReportLength()];
                            while (Environment.TickCount64 < until)
                            {
                                int n;
                                try { n = stream.Read(response); } catch (TimeoutException) {
                                    if(shortStream == null) continue;
                                    try { n = shortStream.Read(response); } catch(TimeoutException) { continue; }
                                }
                                if(metrics != null) metrics.ReceivedBytes += n;
                                log?.Invoke($"RX slot={slot} {Convert.ToHexString(response.AsSpan(0,n))}");
                                if(n < 7 || response[1] != slot) continue;
                                if ((response[2] == 0xFF || response[2] == 0x8F) && response[3] == feature && response[4] == packet[3]) return null;
                                if(response[2] == feature && response[3] == packet[3]) return response[4..n];
                            }
                            return null;
                        }
                        byte Feature(ushort id) => Request(0, 0, (byte)(id >> 8), (byte)id)?.FirstOrDefault() ?? 0;
                        byte unified = Feature(0x1004);
                        byte legacy = unified == 0 ? Feature(0x1000) : (byte)0;
                        if (unified == 0 && legacy == 0) continue;
                        var battery = Request(unified != 0 ? unified : legacy, unified != 0 ? (byte)0x10 : (byte)0);
                        if (battery == null || battery.Length < 3 || battery[0] > 100) continue;
                        string name = "Logitech";
                        byte nameFeature = Feature(5);
                        if(nameFeature != 0)
                        {
                            var length = Request(nameFeature, 0)?.FirstOrDefault() ?? 0;
                            var bytes = new List<byte>();
                            while(bytes.Count < length && length <= 100)
                            {
                                var part = Request(nameFeature, 0x10, (byte)bytes.Count);
                                if(part == null || part.Length == 0) break;
                                bytes.AddRange(part.Take(length - bytes.Count));
                            }
                            if(bytes.Count > 0) name = Encoding.UTF8.GetString(bytes.ToArray());
                        }
                        string status = battery[2] switch { 0 => "От батареи", 1 or 2 => "Заряжается", 3 => "Заряжено", _ => "Ошибка зарядки" };
                        result.Add(new(device.DevicePath + ":" + slot, name, battery[0], status, DateTime.Now));
                        log?.Invoke($"FOUND {name}: {battery[0]}% status={battery[2]}");
                    }
                    catch(Exception ex) { log?.Invoke(ex.Message); }
                }
            }
            catch(Exception ex) { log?.Invoke(ex.Message); }
        }
        return result;
    }
}



