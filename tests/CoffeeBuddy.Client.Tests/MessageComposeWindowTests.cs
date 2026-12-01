using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CoffeeBuddy.Client.Messages;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Tests;

/// <summary>Nachrichten-Fenster mit Pixel-Theme (STA, ohne es anzuzeigen): Stile greifen, Auswahl und Senden-Knopf.</summary>
[Collection(DesktopWindowCollection.Name)]
public sealed class MessageComposeWindowTests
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

    private static MessageComposeWindow Window(params string[] preselected)
    {
        using var f = new RequestsFixture();
        var sender = new MessageSender(f.Connection, f.Directory, f.Notifier);
        return new MessageComposeWindow(sender,
            [RequestsFixture.Buddy("bob", "Bob"), RequestsFixture.Buddy("lisa", "Lisa")], preselected, Emotion.Wave,
            _ => Task.FromResult<IReadOnlyList<GifInfo>>([]));
    }

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var nested in Find<T>(child)) yield return nested;
        }
    }

    [Fact]
    public void UsesPixelTheme() => RunSta(() =>
    {
        var window = Window();

        var send = Find<Button>(window).Single(b => Equals(b.Content, "Senden"));
        Assert.Same(window.Resources["PrimaryButton"], send.Style);
        Assert.IsType<Style>(window.TryFindResource(typeof(CheckBox)));
        Assert.Single(Find<ContentControl>(window), c => ReferenceEquals(c.Style, window.Resources["Card"]));
    });

    [Fact]
    public void SendNeedsRecipient_PresetChecksAndPicksEmotion() => RunSta(() =>
    {
        var window = Window();
        var send = Find<Button>(window).Single(b => Equals(b.Content, "Senden"));
        Assert.False(send.IsEnabled);

        window.Preset(["lisa"], Emotion.Happy);

        Assert.True(send.IsEnabled);
        Assert.Equal(["Lisa"], Find<CheckBox>(window).Where(c => c.IsChecked == true).Select(c => c.Content));
        Assert.Equal(MessageTexts.Label(Emotion.Happy), Find<RadioButton>(window).Single(r => r.IsChecked == true).Content);
    });
}
