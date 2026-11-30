#if DEBUG
using System.Windows;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Overlay;

/// <summary>Nur im Debug-Build: Overlay ohne Server ausprobieren.</summary>
public sealed class OverlayDebugMenu(
    OverlayRequestPresenter presenter,
    IBuddyConnection connection,
    BuddyDirectory directory,
    RequestTypeCatalog types,
    TimeProvider time) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Debug;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes() =>
    [
        new("Overlay-Test")
        {
            Children =
            [
                new("Test-Anfrage an mich")
                {
                    Children = types.Types.Select(t => new MenuNode(t.Label) { Click = () => presenter.PresentLocal(TestRequest(t.Id)) }).ToList(),
                },
                new("Alle Animationen abspielen") { Click = PlayAll },
            ],
        },
    ];

    /// <summary>Drei Auftritte nacheinander: laufen, stehen, benutzen, freuen / enttäuscht / winken, hinauslaufen.</summary>
    private void PlayAll()
    {
        presenter.PresentLocal(TestRequest("coffee"), ResponseKind.Accept);
        presenter.PresentLocal(TestRequest("cigarette"), ResponseKind.Decline);
        presenter.PresentLocal(TestRequest("lunch"), ResponseKind.Later);
    }

    /// <summary>Lokale Anfrage von mir selbst, mit meinem Avatar-Rezept (sofern der Server es kennt).</summary>
    private BuddyRequest TestRequest(string typeId)
    {
        var me = connection.Me;
        var avatar = directory.Buddies.FirstOrDefault(b => string.Equals(b.UserId, me.UserId, StringComparison.OrdinalIgnoreCase))?.Avatar;
        var now = time.GetUtcNow();
        var minutes = types.Find(typeId)?.ValidityMinutes ?? 5;
        return new BuddyRequest(Guid.NewGuid(), typeId, me.UserId, me.DisplayName, avatar, now, now.AddMinutes(minutes));
    }
}
#endif
