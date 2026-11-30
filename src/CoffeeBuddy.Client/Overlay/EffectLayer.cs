using System.Windows;
using System.Windows.Media;
using CoffeeBuddy.Avatar;

namespace CoffeeBuddy.Client.Overlay;

/// <summary>
/// Zeichnet Effekt-Pixel im Raster des Avatars: ein Rig-Pixel = PixelScaler-Faktor physische Pixel, harte Kanten.
/// Ursprung ist die linke obere Ecke des Avatar-Frames; Pixel außerhalb werden nicht abgeschnitten.
/// </summary>
public sealed class EffectLayer : FrameworkElement
{
    private readonly Dictionary<uint, Brush> _brushes = [];
    private IReadOnlyList<EffectPixel> _pixels = [];

    public EffectLayer()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    public void Show(IEnumerable<EffectPixel> pixels)
    {
        _pixels = pixels.ToList();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double unit = PixelScaler.Factor(dpi) / dpi;
        foreach (var p in _pixels)
        {
            if (p.Argb >> 24 == 0) continue;
            dc.DrawRectangle(BrushOf(p.Argb), null, new Rect(p.X * unit, p.Y * unit, p.Size * unit, p.Size * unit));
        }
    }

    private Brush BrushOf(uint argb)
    {
        if (_brushes.TryGetValue(argb, out var brush)) return brush;
        brush = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
        brush.Freeze();
        return _brushes[argb] = brush;
    }
}
