using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using CoffeeBuddy.Avatar;
using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Overlay;

/// <summary>
/// Ein Auftritt: Avatar läuft unten rechts auf dem Monitor unter der Maus herein, Sprechblase mit Antwort-Buttons.
/// Transparent, immer oben, stiehlt nie den Fokus. Schließt sich selbst, sobald der Avatar hinausgelaufen ist.
/// </summary>
public partial class OverlayWindow : Window
{
    /// <summary>Abstand des Avatars zum rechten Rand (DIP).</summary>
    private const double AvatarMargin = 12;

    private readonly OverlayItem _item;
    private readonly TimeProvider _time;
    private MonitorArea? _monitor;
    private OverlayChoreographer? _choreographer;
    private ITimer? _demoTimer;
    private bool _bubbleShown;
    private bool _demoStarted;

    public OverlayWindow(OverlayItem item, AvatarRecipe recipe, string text, TimeProvider time)
    {
        _item = item;
        _time = time;
        InitializeComponent();

        Avatar.Recipe = recipe;
        Avatar.ItemOverride = ItemOf(item.Request.TypeId);
        BubbleText.Text = text;
        ItemIcon.Source = ItemIconOf(item.Request.TypeId);
        foreach (var minutes in IncomingRequestStore.LaterChoices)
        {
            var button = new Button { Content = $"{minutes} Min.", Tag = minutes, Style = (Style)FindResource("PixelButton") };
            button.Click += OnLaterMinutesClick;
            LaterButtons.Children.Insert(LaterButtons.Children.Count - 1, button);
        }

        SourceInitialized += OnSourceInitialized;
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        ContentRendered += (_, _) => Start();
        Closed += OnClosed;
    }

    /// <summary>Klick auf eine Antwort (UI-Thread). Bei „Später“ mit Minuten.</summary>
    public event Action<ResponseKind, int?>? Responded;

    public OverlayItem Item => _item;

    /// <summary>Aktuelle Phase (Tests).</summary>
    internal OverlayPhase Phase => _choreographer?.Phase ?? OverlayPhase.Waiting;

    /// <summary>Klick auf eine Antwort wie über die Buttons (Tests).</summary>
    internal void Click(ResponseKind kind, int? laterMinutes = null) => Answer(kind, laterMinutes);

    /// <summary>Anfrage zurückgezogen oder anderweitig erledigt: ohne Reaktion hinaus.</summary>
    public void Withdraw() => _choreographer?.Withdraw();

    /// <summary>Gegenstand in der Hand = Anfragetyp, sofern das Rig ihn kennt.</summary>
    public static string? ItemOf(string typeId) =>
        typeId != "none" && AvatarCatalog.Items.Any(i => i.Id == typeId) ? typeId : null;

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var source = (HwndSource)PresentationSource.FromVisual(this)!;
        OverlayNative.MakeNonActivating(source.Handle);
        source.AddHook(WndProc);
        var (x, y) = OverlayNative.CursorPosition();
        var monitors = OverlayNative.Monitors();
        if (monitors.Count > 0) _monitor = OverlayPlacement.MonitorAt(monitors, x, y);
        Place();
    }

    /// <summary>Unten rechts in den Arbeitsbereich; nach einem DPI-Wechsel erneut, weil Windows die Größe anpasst.</summary>
    private void Place()
    {
        if (_monitor is null || PresentationSource.FromVisual(this) is not HwndSource source) return;
        OverlayNative.MoveWindow(source.Handle, OverlayPlacement.WindowRect(_monitor, Width, Height));
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != OverlayNative.WM_MOUSEACTIVATE) return IntPtr.Zero;
        handled = true;
        return OverlayNative.MA_NOACTIVATE;
    }

    private void Start()
    {
        if (_choreographer is not null) return;
        double dpi = _monitor?.DpiScale ?? VisualTreeHelper.GetDpi(this).DpiScaleX;
        int distance = RigCatalog.Size * PixelScaler.Factor(dpi) + OverlayPlacement.ToPixels(AvatarMargin, dpi);
        _choreographer = new OverlayChoreographer(_time, distance);
        _choreographer.Changed += () => Dispatcher.BeginInvoke(Apply);
        CompositionTarget.Rendering += OnRendering;
        _choreographer.Start();
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_choreographer is null) return;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        WalkOffset.X = _choreographer.Offset / dpi;
    }

    private void Apply()
    {
        if (_choreographer is not { } c) return;
        Avatar.Mirrored = c.Mirrored;
        Avatar.Loop = c.Loop;
        Avatar.Animation = c.Animation;

        if (c.BubbleVisible && !_bubbleShown) PopBubble();
        else if (!c.BubbleVisible && _bubbleShown) HideBubble();

        if (c.Phase == OverlayPhase.Idle && _item.DemoResponse is { } demo && !_demoStarted) RunDemo(demo);
        if (c.Phase == OverlayPhase.Done) Close();
    }

    /// <summary>Sprechblase ploppt mit Overshoot auf.</summary>
    private void PopBubble()
    {
        _bubbleShown = true;
        AnswerButtons.Visibility = Visibility.Visible;
        LaterButtons.Visibility = Visibility.Collapsed;
        Bubble.Visibility = Visibility.Visible;
        var pop = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 },
        };
        BubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        BubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
    }

    private void HideBubble()
    {
        _bubbleShown = false;
        BubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        BubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        Bubble.Visibility = Visibility.Hidden;
    }

    /// <summary>Debug „Alle Animationen abspielen“: einmal benutzen, dann selbst antworten.</summary>
    private void RunDemo(ResponseKind response)
    {
        _demoStarted = true;
        _choreographer!.PlayUse();
        var delay = OverlayChoreographer.AnimationLength("use") + TimeSpan.FromSeconds(1);
        _demoTimer = _time.CreateTimer(_ => Dispatcher.BeginInvoke(() => Answer(response, response == ResponseKind.Later ? IncomingRequestStore.LaterChoices[0] : null)),
            null, delay, Timeout.InfiniteTimeSpan);
    }

    private void Answer(ResponseKind kind, int? laterMinutes)
    {
        if (_choreographer?.Respond(kind) == true) Responded?.Invoke(kind, laterMinutes);
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e) => Answer(ResponseKind.Accept, null);
    private void OnDeclineClick(object sender, RoutedEventArgs e) => Answer(ResponseKind.Decline, null);

    private void OnLaterClick(object sender, RoutedEventArgs e)
    {
        AnswerButtons.Visibility = Visibility.Collapsed;
        LaterButtons.Visibility = Visibility.Visible;
    }

    private void OnLaterBackClick(object sender, RoutedEventArgs e)
    {
        LaterButtons.Visibility = Visibility.Collapsed;
        AnswerButtons.Visibility = Visibility.Visible;
    }

    private void OnLaterMinutesClick(object sender, RoutedEventArgs e) =>
        Answer(ResponseKind.Later, (int)((Button)sender).Tag);

    private void OnClosed(object? sender, EventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        _demoTimer?.Dispose();
        _choreographer?.Dispose();
    }

    /// <summary>Kleines Bild des Gegenstands aus dem Rig (Ausschnitt eines Idle-Frames), null bei unbekanntem Typ.</summary>
    private static BitmapSource? ItemIconOf(string typeId)
    {
        if (ItemOf(typeId) is not { } item) return null;
        const int scale = 2;
        var recipe = new AvatarRecipe { Item = item };
        var info = new RigRenderInfo();
        RigRenderer.RenderFrame(recipe, "idle", 0, new RigRenderOptions { Info = info });
        if (info.Item is not { } r) return null;
        var full = AvatarFrameCache.Render(recipe, "idle", 0, sticker: false, scale: scale);
        int x = Math.Clamp(r.X, 0, RigCatalog.Size - 1), y = Math.Clamp(r.Y, 0, RigCatalog.Size - 1);
        int w = Math.Min(r.W, RigCatalog.Size - x), h = Math.Min(r.H, RigCatalog.Size - y);
        if (w <= 0 || h <= 0) return null;
        var icon = new CroppedBitmap(full, new Int32Rect(x * scale, y * scale, w * scale, h * scale));
        icon.Freeze();
        return icon;
    }
}
