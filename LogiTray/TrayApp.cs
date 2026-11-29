namespace LogiTray;
internal sealed class TrayApp : ApplicationContext
{
    private readonly NotifyIcon tray = new() { Visible = true, Text = "LogiTray — поиск устройств", Icon = SystemIcons.Information };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 10000 };
    private readonly Control dispatcher = new();
    private List<BatteryDevice> devices = new();
    private bool busy;
    private readonly Form menuOwner = new()
    {
        ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None,
        StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000),
        Size = new Size(1, 1), Opacity = 0, Text = "LogiTray menu owner"
    };
    private readonly ContextMenuStrip menu = new() { AutoClose = true, Font = new Font("Segoe UI", 9) };
    private long lastMenuClosed;
    public TrayApp(bool previewMenu = false)
    {
        dispatcher.CreateControl();
        menu.Closed += (_, _) => { lastMenuClosed = Environment.TickCount64; menuOwner.Hide(); };
        tray.MouseUp += (_, e) =>
        {
            if (e.Button is MouseButtons.Left or MouseButtons.Right) ShowMenu();
        };
        timer.Tick += async (_, _) => await Refresh();
        BuildMenu(); timer.Start();
        _ = Refresh();
        if (previewMenu) dispatcher.BeginInvoke((Action)ShowMenu);
    }
    private void ShowMenu()
    {
        if (menu.Visible) { menu.Close(); return; }
        // The click that dismisses an open menu must not immediately reopen it.
        if (Environment.TickCount64 - lastMenuClosed < 250) return;
        BuildMenu();
        var position = Cursor.Position;
        menuOwner.Show();
        menuOwner.Activate();
        SetForegroundWindow(menuOwner.Handle);
        menu.Show(menuOwner, menuOwner.PointToClient(position));
        PostMessage(menuOwner.Handle, 0, IntPtr.Zero, IntPtr.Zero);
    }
    private void BuildMenu()
    {
        if (menu.Visible) return;
        while (menu.Items.Count > 0)
        {
            var item = menu.Items[0];
            menu.Items.RemoveAt(0);
            item.Dispose();
        }
        menu.Items.Add("LOGITRAY  ·  Заряд устройств").Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        if(devices.Count == 0) menu.Items.Add("Устройства не отвечают — нажмите клавишу").Enabled = false;
        foreach(var d in devices)
        {
            bool stale = DateTime.Now - d.Updated > TimeSpan.FromMinutes(2);
            menu.Items.Add($"{d.Name}   {d.Percent}%   ·   {(stale ? "нет связи, последнее значение" : d.Status)}").Enabled = false;
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitThread());
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    private async Task Refresh()
    {
        if(busy) return;
        busy = true; BuildMenu();
        try
        {
            var fresh = await Task.Run(() => BatteryReader.Scan());
            if(dispatcher.IsDisposed) return;
            foreach(var d in fresh) { devices.RemoveAll(x => x.Id == d.Id); devices.Add(d); }
            var active = devices.Where(d => DateTime.Now - d.Updated < TimeSpan.FromMinutes(2)).ToList();
            var lowest = active.OrderBy(d => d.Percent).FirstOrDefault();
            string text = lowest?.Percent.ToString() ?? "–";
            using var bitmap = TrayArtwork.Number(text, lowest?.Status == "Заряжается");
            var next = TrayArtwork.ToIcon(bitmap);
            var old = tray.Icon; tray.Icon = next;
            if(old != SystemIcons.Information) old?.Dispose();
            string tip = active.Count == 0 ? "LogiTray — нет связи с устройствами" : string.Join("\n", active.Select(d => $"{d.Name}: {d.Percent}% · {d.Status}"));
            tray.Text = tip.Length > 127 ? tip[..127] : tip;
        }
        catch { tray.Text = "LogiTray — ошибка чтения, повтор через 10 секунд"; }
        finally { busy = false; if(!dispatcher.IsDisposed) BuildMenu(); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    protected override void ExitThreadCore()
    {
        menu.Close(); menu.Dispose(); menuOwner.Dispose(); timer.Stop(); timer.Dispose(); tray.Visible = false; tray.Icon?.Dispose(); tray.Dispose(); dispatcher.Dispose(); base.ExitThreadCore();
    }
}






