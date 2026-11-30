using System.Windows;
using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Messages;

/// <summary>„Nachricht an mehrere …“ öffnet den Dialog ohne Vorauswahl; Nachrichten an eine Person gehen über deren Namen im Menü.</summary>
public sealed class SendMessageMenu(IBuddyConnection connection, BuddyDirectory directory, MessageComposer composer) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.SendMessage;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes()
    {
        if (connection.Status != ConnectionStatus.Connected) return [];
        var anyone = directory.Buddies.Any(b =>
            b.Online && !string.Equals(b.UserId, connection.Me.UserId, StringComparison.OrdinalIgnoreCase));
        return [new MenuNode("Nachricht an mehrere …") { IsEnabled = anyone, Click = () => composer.Compose([], Emotion.Happy) }];
    }
}
