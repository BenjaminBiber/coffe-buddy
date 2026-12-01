using System.Windows;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Tray;

/// <summary>„Offene Anfragen“: je Anfrage an mich Annehmen, Ablehnen, Später ▸ 5/10/15 Min.</summary>
public sealed class OpenRequestsMenu(
    IncomingRequestStore incoming,
    RequestTypeCatalog types,
    UserActions actions,
    TimeProvider time) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.OpenRequests;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes()
    {
        var open = incoming.Open;
        if (open.Count == 0) return [MenuNode.Info("Keine offenen Anfragen")];

        var now = time.GetUtcNow();
        return
        [
            new($"Offene Anfragen ({open.Count})")
            {
                Children = open.Select(request => new MenuNode(
                    $"{request.FromDisplayName} {types.Find(request.TypeId)?.For(request.FromAvatar).Verb ?? request.TypeId} (noch {RequestTexts.Remaining(request.ExpiresAt - now)})")
                {
                    Children =
                    [
                        new("Annehmen") { Click = () => Respond(request.Id, ResponseKind.Accept, null) },
                        new("Ablehnen") { Click = () => Respond(request.Id, ResponseKind.Decline, null) },
                        new("Später")
                        {
                            Children = IncomingRequestStore.LaterChoices
                                .Select(m => new MenuNode($"{m} Min.") { Click = () => Respond(request.Id, ResponseKind.Later, m) })
                                .ToList(),
                        },
                    ],
                }).ToList(),
            },
        ];
    }

    private void Respond(Guid requestId, ResponseKind kind, int? minutes) =>
        _ = actions.RunAsync("Antwort nicht verschickt", () => incoming.RespondAsync(requestId, kind, minutes));
}
