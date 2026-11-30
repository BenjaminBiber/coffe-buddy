using System.Windows;
using CoffeeBuddy.Client.Requests;

namespace CoffeeBuddy.Client.Tray;

/// <summary>
/// Je Anfragetyp ein Untermenü: „An alle“, Trenner, dann die Online-Personen. Je Person: Anfrage nur an sie
/// und „Stummschalten“ bzw. „Stumm aufheben“.
/// </summary>
public sealed class SendRequestMenu(
    IBuddyConnection connection,
    BuddyDirectory directory,
    RequestTypeCatalog types,
    OutgoingRequestStore outgoing,
    MuteList mutes,
    UserActions actions) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.SendRequest;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes()
    {
        if (connection.Status != ConnectionStatus.Connected) return [];

        var online = directory.Buddies
            .Where(b => b.Online && !string.Equals(b.UserId, connection.Me.UserId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(b => b.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return types.Types.Select(type =>
        {
            var children = new List<MenuNode>
            {
                new("An alle")
                {
                    IsEnabled = online.Count > 0,
                    Click = () => Send(type.Id, null),
                },
                MenuNode.Separator,
            };
            if (online.Count == 0) children.Add(MenuNode.Info("Niemand sonst online"));
            foreach (var buddy in online)
            {
                var muted = mutes.IsMuted(buddy.UserId);
                children.Add(new MenuNode(muted ? $"{buddy.DisplayName} (stumm)" : buddy.DisplayName)
                {
                    ToolTip = buddy.UserId,
                    Children =
                    [
                        new($"{type.Label} an {buddy.DisplayName} schicken") { Click = () => Send(type.Id, [buddy.UserId]) },
                        MenuNode.Separator,
                        new(muted ? "Stumm aufheben" : "Stummschalten")
                        {
                            Click = () => _ = actions.RunAsync("Stummschalten fehlgeschlagen",
                                () => mutes.SetMutedAsync(buddy.UserId, !muted)),
                        },
                    ],
                });
            }
            return new MenuNode(type.Label) { Children = children };
        }).ToList();
    }

    private void Send(string typeId, string[]? targets) =>
        _ = actions.RunAsync("Anfrage nicht verschickt", () => outgoing.SendAsync(typeId, targets));
}
