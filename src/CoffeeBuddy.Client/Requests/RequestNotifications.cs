using System.Collections.Concurrent;
using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Requests;

/// <summary>
/// Benachrichtigungen rund um Anfragen: eingehende Anfrage (über <see cref="IIncomingRequestPresenter"/>),
/// Verabredung („Kaffee mit Lisa um 14:35“), Erinnerung („Jetzt Kaffee mit Lisa!“) und Cooldown.
/// </summary>
public sealed class RequestNotifications
{
    private readonly RequestTypeCatalog _types;
    private readonly BuddyDirectory _directory;
    private readonly OutgoingRequestStore _outgoing;
    private readonly ITrayNotifier _notifier;
    private readonly TimeProvider _time;
    private readonly IReminderPresenter _reminders;
    /// <summary>Typ eingehender Anfragen; nach der Antwort sind sie aus dem Store verschwunden, die Verabredung kommt erst danach.</summary>
    private readonly ConcurrentDictionary<Guid, string> _incomingTypes = new();

    public RequestNotifications(
        IBuddyConnection connection,
        IncomingRequestStore incoming,
        OutgoingRequestStore outgoing,
        RequestTypeCatalog types,
        BuddyDirectory directory,
        IIncomingRequestPresenter presenter,
        ITrayNotifier notifier,
        TimeProvider time,
        IReminderPresenter? reminders = null)
    {
        _reminders = reminders ?? new TrayReminderPresenter(notifier);
        _types = types;
        _directory = directory;
        _outgoing = outgoing;
        _notifier = notifier;
        _time = time;

        incoming.Received += request =>
        {
            _incomingTypes[request.Id] = request.TypeId;
            presenter.Present(request);
        };
        outgoing.CooldownHit += remaining => notifier.Notify("Coffee Buddy", RequestTexts.Cooldown(remaining));
        connection.LaterConfirmed += OnLaterConfirmed;
        connection.Reminder += OnReminder;
    }

    private void OnLaterConfirmed(Guid requestId, DateTimeOffset at, string withId)
    {
        var typeId = _outgoing.Find(requestId)?.TypeId ?? _incomingTypes.GetValueOrDefault(requestId);
        var label = typeId is null ? "Treffen" : _types.LabelOf(typeId, SenderAvatar(requestId, withId));
        _notifier.Notify("Verabredet", $"{label} mit {_directory.NameOf(withId)} um {RequestTexts.ClockTime(at, _time)}");
    }

    private void OnReminder(Guid requestId, string withId, string typeId)
    {
        _incomingTypes.TryRemove(requestId, out _);
        var label = _types.LabelOf(typeId, SenderAvatar(requestId, withId));
        _reminders.PresentReminder(requestId, withId, typeId, RequestTexts.Reminder(label, _directory.NameOf(withId)));
    }

    /// <summary>Wer die Anfrage geschickt hat (bestimmt das Getränk): ich bei eigenen, sonst die andere Person.</summary>
    private AvatarRecipe? SenderAvatar(Guid requestId, string withId) =>
        _outgoing.Find(requestId) is not null ? _directory.MyAvatar : _directory.AvatarOf(withId);
}
