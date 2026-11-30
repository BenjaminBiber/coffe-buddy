namespace CoffeeBuddy.Client.Overlay;

/// <summary>Rechteck in physischen Pixeln (virtueller Desktop).</summary>
public readonly record struct PixelRect(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    /// <summary>Quadrat des Abstands eines Punkts zum Rechteck (0 = innen).</summary>
    public long DistanceSquared(int x, int y)
    {
        long dx = x < Left ? Left - x : x >= Right ? x - Right + 1 : 0;
        long dy = y < Top ? Top - y : y >= Bottom ? y - Bottom + 1 : 0;
        return dx * dx + dy * dy;
    }
}

/// <summary>Ein Monitor: Gesamtfläche, Arbeitsbereich (ohne Taskleiste) und DPI-Faktor (1.0 = 100 %).</summary>
public sealed record MonitorArea(PixelRect Bounds, PixelRect WorkArea, double DpiScale);

/// <summary>Wo das Overlay erscheint: unten rechts im Arbeitsbereich des Monitors unter der Maus.</summary>
public static class OverlayPlacement
{
    /// <summary>Monitor, der den Punkt enthält, sonst der nächstgelegene.</summary>
    public static MonitorArea MonitorAt(IReadOnlyList<MonitorArea> monitors, int x, int y)
    {
        if (monitors.Count == 0) throw new ArgumentException("Kein Monitor", nameof(monitors));
        return monitors.FirstOrDefault(m => m.Bounds.Contains(x, y))
               ?? monitors.MinBy(m => m.Bounds.DistanceSquared(x, y))!;
    }

    /// <summary>Fenster mit <paramref name="widthDip"/> × <paramref name="heightDip"/> (DIP) unten rechts im Arbeitsbereich, in physischen Pixeln.</summary>
    public static PixelRect WindowRect(MonitorArea monitor, double widthDip, double heightDip)
    {
        var work = monitor.WorkArea;
        int w = Math.Min(ToPixels(widthDip, monitor.DpiScale), work.Width);
        int h = Math.Min(ToPixels(heightDip, monitor.DpiScale), work.Height);
        return new PixelRect(work.Right - w, work.Bottom - h, w, h);
    }

    /// <summary>Fensterrechteck für den Monitor unter dem Mauszeiger.</summary>
    public static PixelRect WindowRect(IReadOnlyList<MonitorArea> monitors, int cursorX, int cursorY, double widthDip, double heightDip) =>
        WindowRect(MonitorAt(monitors, cursorX, cursorY), widthDip, heightDip);

    public static int ToPixels(double dip, double dpiScale) =>
        (int)Math.Ceiling(dip * (dpiScale > 0 ? dpiScale : 1) - 1e-9);
}
