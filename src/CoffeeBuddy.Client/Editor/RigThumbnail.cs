using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CoffeeBuddy.Avatar;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Editor;

/// <summary>
/// Kachel-Vorschau: „idle“ Frame 0 ohne Sticker-Rand, auf Kopf/Körper/Beine zugeschnitten (CROP im Konfigurator),
/// 2 DIP je Rig-Pixel. Frames kommen aus <see cref="AvatarFrameCache"/>; gezeichnet wird gebündelt mit niedriger Priorität,
/// damit viele Kacheln die Bedienung nicht bremsen.
/// </summary>
public sealed class RigThumbnail : FrameworkElement
{
    private const int DipPerPixel = 2;

    /// <summary>x, y, Breite, Höhe in Rig-Pixeln.</summary>
    private static readonly Dictionary<TileCrop, Int32Rect> Crops = new()
    {
        [TileCrop.Head] = new(18, 2, 46, 46),
        [TileCrop.Body] = new(18, 36, 46, 32),
        [TileCrop.Legs] = new(20, 52, 46, 26),
    };

    public static readonly DependencyProperty RecipeProperty = DependencyProperty.Register(nameof(Recipe), typeof(AvatarRecipe),
        typeof(RigThumbnail), new PropertyMetadata(null, (d, _) => ((RigThumbnail)d).Schedule()));

    public static readonly DependencyProperty CropProperty = DependencyProperty.Register(nameof(Crop), typeof(TileCrop),
        typeof(RigThumbnail), new FrameworkPropertyMetadata(TileCrop.Head, FrameworkPropertyMetadataOptions.AffectsMeasure,
            (d, _) => ((RigThumbnail)d).Schedule()));

    public AvatarRecipe? Recipe { get => (AvatarRecipe?)GetValue(RecipeProperty); set => SetValue(RecipeProperty, value); }
    public TileCrop Crop { get => (TileCrop)GetValue(CropProperty); set => SetValue(CropProperty, value); }

    private ImageSource? _image;
    private bool _scheduled;

    public RigThumbnail()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        SnapsToDevicePixels = true;
    }

    private void Schedule()
    {
        if (_scheduled) return;
        _scheduled = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _scheduled = false;
            _image = Recipe is { } r ? Render(r, Crop) : null;
            InvalidateVisual();
        });
    }

    /// <summary>Zugeschnittener Frame (Skalierung 2, physisch scharf bei 100 %).</summary>
    public static BitmapSource Render(AvatarRecipe recipe, TileCrop crop)
    {
        const int scale = 2;
        var frame = AvatarFrameCache.Shared.Get(recipe, "idle", 0, sticker: false, scale: scale);
        var c = Crops[crop];
        var cropped = new CroppedBitmap(frame, new Int32Rect(c.X * scale, c.Y * scale, c.Width * scale, c.Height * scale));
        cropped.Freeze();
        return cropped;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var c = Crops[Crop];
        return new Size(c.Width * DipPerPixel, c.Height * DipPerPixel);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_image is not null) dc.DrawImage(_image, new Rect(RenderSize));
    }
}
