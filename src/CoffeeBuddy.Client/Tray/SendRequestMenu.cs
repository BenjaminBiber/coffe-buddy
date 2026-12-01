using System.Windows;
using CoffeeBuddy.Client.Messages;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Tray;

/// <summary>
/// Ein Untermenü „An alle“ direkt unter den Online-Buddies: je Anfragetyp ein Eintrag und „Nachricht …“
/// (öffnet den Dialog ohne Vorauswahl). Anfragen an eine einzelne Person gehen über deren Namen
/// (<see cref="OnlineBuddiesMenu"/>).
/// </summary>
public sealed class SendRequestMenu(
    IBuddyConnection connection,
    BuddyDirectory directory,
    RequestTypeCatalog types,
    OutgoingRequestStore outgoing,
    UserActions actions,
    MessageComposer composer) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.SendToAll;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes()
    {
        if (connection.Status != ConnectionStatus.Connected) return [];

        var anyone = directory.Buddies.Any(b =>
            b.Online && !string.Equals(b.UserId, connection.Me.UserId, StringComparison.OrdinalIgnoreCase));
        var me = directory.MyAvatar;
        return
        [
            new MenuNode("An alle")
            {
                IsEnabled = anyone,
                Children =
                [
                    .. types.Types.Select(type => new MenuNode(type.For(me).Label)
                    {
                        Click = () => _ = actions.RunAsync("Anfrage nicht verschickt", () => outgoing.SendAsync(type.Id, null)),
                    }),
                    MenuNode.Separator,
                    new MenuNode("Nachricht …") { Click = () => composer.Compose([], Emotion.Happy) },
                ],
            },
        ];
    }
}
