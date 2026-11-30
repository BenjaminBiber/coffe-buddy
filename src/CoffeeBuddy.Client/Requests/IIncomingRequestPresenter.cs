using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Zeigt eine eingehende Anfrage an. Erste Umsetzung: Tray-Benachrichtigung; später ersetzt durch das Avatar-Overlay.</summary>
public interface IIncomingRequestPresenter
{
    void Present(BuddyRequest request);
}

/// <summary>„Alice will Kaffee!“ als Benachrichtigung; beantwortet wird über „Offene Anfragen“ im Tray-Menü.</summary>
public sealed class TrayNotificationPresenter(ITrayNotifier notifier, RequestTypeCatalog types) : IIncomingRequestPresenter
{
    public void Present(BuddyRequest request) =>
        notifier.Notify("Coffee Buddy", Text(request, types));

    public static string Text(BuddyRequest request, RequestTypeCatalog types) =>
        $"{request.FromDisplayName} {types.Find(request.TypeId)?.Verb ?? $"will {request.TypeId}!"}";
}
