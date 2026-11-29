using System.Runtime.InteropServices;
namespace LogiTray;
internal static class TrayArtwork
{
    public static Bitmap Number(string text, bool charging = false)
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        uint dpi = taskbar != IntPtr.Zero ? GetDpiForWindow(taskbar) : GetDpiForSystem();
        int size = Math.Max(16, GetSystemMetricsForDpi(49, dpi));
        int targetHeight = (int)Math.Round(size * 0.75);
        using var mask = new Bitmap(size * 4, size * 3);
        using (var g = Graphics.FromImage(mask))
        {
            g.Clear(Color.Black);
            using var font = new Font("Segoe UI", 16f * size / 16f, FontStyle.Bold, GraphicsUnit.Pixel);
            TextRenderer.DrawText(g, text, font, new Point(0, 0), Color.White, Color.Black,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
        int left = mask.Width, top = mask.Height, right = -1, bottom = -1;
        for (int y = 0; y < mask.Height; y++)
            for (int x = 0; x < mask.Width; x++)
                if (mask.GetPixel(x, y).GetBrightness() > 0.08f)
                { left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y); }
        var image = new Bitmap(size, size);
        if (right < left) return image;
        using var glyph = new Bitmap(right - left + 1, bottom - top + 1);
        for (int y = 0; y < glyph.Height; y++)
            for (int x = 0; x < glyph.Width; x++)
            {
                var c = mask.GetPixel(left + x, top + y);
                glyph.SetPixel(x, y, Color.FromArgb((c.R + c.G + c.B) / 3, 255, 255, 255));
            }
        int height = text == "–" ? glyph.Height : targetHeight;
        int width = Math.Min(size, (int)Math.Round(glyph.Width * (float)height / glyph.Height));
        int gap = Math.Max(1, (int)Math.Round(size / 16f));
        int lineHeight = Math.Max(2, (int)Math.Round(size / 8f));
        int textTop = Math.Max(0, (size - height - gap - lineHeight) / 2);
        using (var g = Graphics.FromImage(image))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(glyph, new Rectangle((size-width)/2, textTop, width, height),
                new Rectangle(0, 0, glyph.Width, glyph.Height), GraphicsUnit.Pixel);
        }
        if (charging)
        {
            using var g = Graphics.FromImage(image);
            using var brush = new SolidBrush(Color.FromArgb(0x6C, 0xCB, 0x5F));
            g.FillRectangle(brush, (size - width) / 2, textTop + height + gap, width, lineHeight);
        }
        return image;
    }
    public static Bitmap Charging()
    {
        using var resource = typeof(TrayArtwork).Assembly.GetManifestResourceStream("LogiTray.Assets.battery-charge.svg")!;
        using var reader = new StreamReader(resource);
        var svg = Svg.SvgDocument.FromSvg<Svg.SvgDocument>(reader.ReadToEnd().Replace("#212121", "#FFFFFF"));
        return svg.Draw(32, 32);
    }
    public static Icon ToIcon(Bitmap bitmap)
    {
        var handle = bitmap.GetHicon();
        try { using var borrowed = Icon.FromHandle(handle); return (Icon)borrowed.Clone(); }
        finally { DestroyIcon(handle); }
    }
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string? title);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}






