using System.Windows.Interop;
using System.Windows.Threading;
using CoffeeBuddy.Client.Overlay;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Tests;

/// <summary>Echtes Overlay-Fenster auf dem Desktop (STA, echte Zeit): Fensterstile, Fokus, Ablauf bis zum Schließen.</summary>
[Collection(DesktopWindowCollection.Name)]
public sealed class OverlayWindowTests
{
    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new AggregateException(error);
    }

    /// <summary>Pumpt Nachrichten, bis die Bedingung gilt oder die Zeit um ist.</summary>
    private static bool PumpUntil(Func<bool> condition, TimeSpan max)
    {
        var end = DateTime.UtcNow + max;
        while (!condition() && DateTime.UtcNow < end)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }
        return condition();
    }

    private static BuddyRequest Request() =>
        new(Guid.NewGuid(), "coffee", "bob", "Bob", null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5));

    [Fact]
    public void Overlay_IsNonActivating_DoesNotStealFocus_AndClosesAfterReaction()
    {
        RunSta(() =>
        {
            var foreground = OverlayNative.GetForegroundWindow();
            var responses = new List<(ResponseKind, int?)>();
            var window = new OverlayWindow(new OverlayItem(Request(), IsLocal: true), new AvatarRecipe(), "Bob will Kaffee!", TimeProvider.System);
            window.Responded += (k, m) => responses.Add((k, m));
            var closed = false;
            window.Closed += (_, _) => closed = true;
            window.Show();

            var hwnd = new WindowInteropHelper(window).Handle;
            var style = OverlayNative.ExStyle(hwnd);
            Assert.NotEqual(0, style & OverlayNative.WS_EX_NOACTIVATE);
            Assert.NotEqual(0, style & OverlayNative.WS_EX_TOOLWINDOW);
            Assert.False(window.IsActive);
            Assert.NotEqual(hwnd, OverlayNative.GetForegroundWindow());

            Assert.True(PumpUntil(() => window.Phase == OverlayPhase.Idle, TimeSpan.FromSeconds(5)), $"Phase {window.Phase}");
            Assert.False(window.IsActive);
            Assert.True(foreground == OverlayNative.GetForegroundWindow(), $"Vordergrund {foreground} → {OverlayNative.GetForegroundWindow()}, Overlay {hwnd}");

            window.Click(ResponseKind.Later, 10);
            Assert.Equal([(ResponseKind.Later, (int?)10)], responses);
            Assert.True(PumpUntil(() => closed, TimeSpan.FromSeconds(8)), $"Phase {window.Phase}");
            Assert.False(window.IsActive);
        });
    }

    [Fact]
    public void Message_Reply_RaisesReplyAndCloses()
    {
        RunSta(() =>
        {
            var replies = 0;
            var item = OverlayItem.ForMessage(Request() with { TypeId = "none" }, Emotion.Wave, "Bob: Kaffee?");
            var window = new OverlayWindow(item, new AvatarRecipe(), "Bob: Kaffee?", TimeProvider.System);
            window.ReplyRequested += () => replies++;
            var closed = false;
            window.Closed += (_, _) => closed = true;
            window.Show();

            Assert.True(PumpUntil(() => window.Phase == OverlayPhase.Idle, TimeSpan.FromSeconds(8)), $"Phase {window.Phase}");
            window.Reply();
            Assert.Equal(1, replies);
            Assert.True(PumpUntil(() => closed, TimeSpan.FromSeconds(8)), $"Phase {window.Phase}");
        });
    }

    [Fact]
    public void Withdraw_DuringIdle_ClosesWithoutResponse()
    {
        RunSta(() =>
        {
            var responded = false;
            var window = new OverlayWindow(new OverlayItem(Request()), new AvatarRecipe(), "Bob will Kaffee!", TimeProvider.System);
            window.Responded += (_, _) => responded = true;
            var closed = false;
            window.Closed += (_, _) => closed = true;
            window.Show();

            Assert.True(PumpUntil(() => window.Phase == OverlayPhase.Idle, TimeSpan.FromSeconds(5)));
            window.Withdraw();
            Assert.True(PumpUntil(() => closed, TimeSpan.FromSeconds(5)));
            Assert.False(responded);
        });
    }
}
