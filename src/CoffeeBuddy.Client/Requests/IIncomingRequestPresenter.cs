using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Zeigt eine eingehende Anfrage an. Erste Umsetzung: Tray-Benachrichtigung; später ersetzt durch das Avatar-Overlay.</summary>
public interface IIncomingRequestPresenter
{
    void Present(BuddyRequest request);
}

/// <summary>Zeigt die Erinnerung zum vereinbarten Später-Termin. Erste Umsetzung: Tray-Benachrichtigung; mit Overlay der Avatar der anderen Person.</summary>
public interface IReminderPresenter
{
    void PresentReminder(Guid requestId, string withId, string typeId, string text);
}

public sealed class TrayReminderPresenter(ITrayNotifier notifier) : IReminderPresenter
{
    public void PresentReminder(Guid requestId, string withId, string typeId, string text) =>
        notifier.Notify("Coffee Buddy", text);
}

/// <summary>„Alice will Kaffee!“ als Benachrichtigung; beantwortet wird über „Offene Anfragen“ im Tray-Menü.</summary>
public sealed class TrayNotificationPresenter(ITrayNotifier notifier, RequestTypeCatalog types) : IIncomingRequestPresenter
{
    public void Present(BuddyRequest request) =>
        notifier.Notify("Coffee Buddy", Text(request, types));

    public static string Text(BuddyRequest request, RequestTypeCatalog types) =>
        $"{request.FromDisplayName} {types.Find(request.TypeId)?.For(request.FromAvatar).Verb ?? $"will {request.TypeId}!"}";
}
