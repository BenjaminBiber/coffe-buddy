using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Avatar;

/// <summary>Zeigt einen Rig-Avatar pixelscharf an und spielt eine Animation ab.</summary>
public class AvatarView : FrameworkElement
{
    /// <summary>Zeitquelle für neue Animatoren (Tests können sie ersetzen).</summary>
    public static TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    public static readonly DependencyProperty RecipeProperty = Register(nameof(Recipe), typeof(AvatarRecipe), new AvatarRecipe());
    public static readonly DependencyProperty AnimationProperty = Register(nameof(Animation), typeof(string), "idle", restart: true);
    public static readonly DependencyProperty LoopProperty = Register(nameof(Loop), typeof(bool), true, restart: true);
    public static readonly DependencyProperty MirroredProperty = Register(nameof(Mirrored), typeof(bool), false);
    public static readonly DependencyProperty ItemOverrideProperty = Register(nameof(ItemOverride), typeof(string), null);
    public static readonly DependencyProperty BlinkProperty = Register(nameof(Blink), typeof(bool), false);

    public AvatarRecipe Recipe { get => (AvatarRecipe)GetValue(RecipeProperty); set => SetValue(RecipeProperty, value); }
    public string Animation { get => (string)GetValue(AnimationProperty); set => SetValue(AnimationProperty, value); }
    public bool Loop { get => (bool)GetValue(LoopProperty); set => SetValue(LoopProperty, value); }
    public bool Mirrored { get => (bool)GetValue(MirroredProperty); set => SetValue(MirroredProperty, value); }
    public string? ItemOverride { get => (string?)GetValue(ItemOverrideProperty); set => SetValue(ItemOverrideProperty, value); }
    public bool Blink { get => (bool)GetValue(BlinkProperty); set => SetValue(BlinkProperty, value); }

    /// <summary>Wird ausgelöst, wenn eine nicht-loopende Animation fertig ist (UI-Thread).</summary>
    public event EventHandler? Completed;

    private readonly Image _image = new() { Stretch = Stretch.Fill, SnapsToDevicePixels = true };
    private readonly AvatarAnimator _animator = new(TimeProvider);
    private double _dpiScale = 1;

    public AvatarView()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        AddVisualChild(_image);
        AddLogicalChild(_image);

        _animator.FrameChanged += (_, _) => Dispatcher.BeginInvoke(UpdateImage);
        _animator.Completed += (_, _) => Dispatcher.BeginInvoke(() => Completed?.Invoke(this, EventArgs.Empty));
        Loaded += (_, _) => { _dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX; Restart(); };
        Unloaded += (_, _) => _animator.Stop();
    }

    public int CurrentFrame => _animator.CurrentFrame;

    private static DependencyProperty Register(string name, Type type, object? defaultValue, bool restart = false) =>
        DependencyProperty.Register(name, type, typeof(AvatarView), new FrameworkPropertyMetadata(defaultValue,
            FrameworkPropertyMetadataOptions.AffectsMeasure,
            (d, _) => { var v = (AvatarView)d; if (restart || v.TimingChanged()) v.Restart(); else v.UpdateImage(); }));

    private string? Item => ItemOverride ?? Recipe.Item;

    /// <summary>Der neue Gegenstand spielt die laufende Animation in anderer Länge oder anderem Tempo (z. B. Lichtschwert).</summary>
    private bool TimingChanged() => _animator is { IsPlaying: true, Animation: { } anim } && RigCatalog.AnimOf(anim, Item) != RigCatalog.AnimOf(anim, _animator.Item);

    private void Restart()
    {
        if (!IsLoaded || RigCatalog.Anims.All(a => a.Id != Animation)) return;
        _animator.Play(Animation, Loop, item: Item);
    }

    private void UpdateImage()
    {
        if (_animator.Animation is not { } anim) return;
        int f = PixelScaler.Factor(_dpiScale);
        _image.Source = AvatarFrameCache.Shared.Get(Recipe, anim, _animator.CurrentFrame, ItemOverride, Mirrored, Blink, scale: f);
        _image.Width = _image.Height = PixelScaler.DisplaySize(RigCatalog.Size * f, _dpiScale);
        InvalidateMeasure();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _dpiScale = newDpi.DpiScaleX;
        UpdateImage();
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _image;

    protected override Size MeasureOverride(Size availableSize)
    {
        _image.Measure(availableSize);
        return _image.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _image.Arrange(new Rect(_image.DesiredSize));
        return _image.DesiredSize;
    }
}
