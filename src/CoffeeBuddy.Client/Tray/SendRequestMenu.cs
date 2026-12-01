using System.Windows;
using CoffeeBuddy.Client.Requests;

namespace CoffeeBuddy.Client.Tray;

/// <summary>
/// Je Anfragetyp ein Eintrag „Kaffee an alle“. Anfragen an eine einzelne Person gehen über deren Namen
/// (<see cref="OnlineBuddiesMenu"/>).
/// </summary>
public sealed class SendRequestMenu(
    IBuddyConnection connection,
    BuddyDirectory directory,
    RequestTypeCatalog types,
    OutgoingRequestStore outgoing,
    UserActions actions) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.SendRequest;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes()
    {
        if (connection.Status != ConnectionStatus.Connected) return [];

        var anyone = directory.Buddies.Any(b =>
            b.Online && !string.Equals(b.UserId, connection.Me.UserId, StringComparison.OrdinalIgnoreCase));
        var me = directory.MyAvatar;
        return types.Types.Select(type => new MenuNode($"{type.For(me).Label} an alle")
        {
            IsEnabled = anyone,
            Click = () => _ = actions.RunAsync("Anfrage nicht verschickt", () => outgoing.SendAsync(type.Id, null)),
        }).ToList();
    }
}
