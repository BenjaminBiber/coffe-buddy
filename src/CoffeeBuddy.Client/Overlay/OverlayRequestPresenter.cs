using System.Windows;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Client.Sound;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Overlay;

/// <summary>
/// Zeigt eingehende Anfragen als Avatar-Overlay, eine nach der anderen. Zurückgezogene oder anderweitig beantwortete
/// Anfragen laufen ohne Reaktion hinaus bzw. werden übersprungen. Klappt das Overlay nicht, übernimmt die Tray-Benachrichtigung.
/// </summary>
public sealed class OverlayRequestPresenter : IIncomingRequestPresenter
{
    private readonly IncomingRequestStore _incoming;
    private readonly RequestTypeCatalog _types;
    private readonly UserActions _actions;
    private readonly TrayNotificationPresenter _fallback;
    private readonly TimeProvider _time;
    private readonly ILogger<OverlayRequestPresenter> _logger;
    private readonly OverlayQueue _queue;
    private readonly SoundService? _sound;
    private readonly Tray.ITrayNotifier _notifier;
    private readonly Messages.MessageComposer? _composer;
    private OverlayWindow? _window;

    public OverlayRequestPresenter(
        IBuddyConnection connection,
        IncomingRequestStore incoming,
        RequestTypeCatalog types,
        UserActions actions,
        TrayNotificationPresenter fallback,
        TimeProvider time,
        ILogger<OverlayRequestPresenter> logger,
        Tray.ITrayNotifier notifier,
        SoundService? sound = null,
        Messages.MessageComposer? composer = null)
    {
        _notifier = notifier;
        _composer = composer;
        _sound = sound;
        _incoming = incoming;
        _types = types;
        _actions = actions;
        _fallback = fallback;
        _time = time;
        _logger = logger;
        _queue = new OverlayQueue(item => OnUi(() => Show(item)), StillOpen);
        connection.RequestWithdrawn += id => OnUi(() => EndIfGone(id));
        incoming.Changed += () => OnUi(() => { if (_window?.Item is { IsLocal: false } item) EndIfGone(item.Request.Id); });
    }

    public void Present(BuddyRequest request) => _queue.Enqueue(new OverlayItem(request));

    /// <summary>Reaktion oder Erinnerung in die gemeinsame Warteschlange; eingehende Anfragen ziehen vor.</summary>
    public void Enqueue(OverlayItem item) => _queue.Enqueue(item);

    /// <summary>Debug: Anfrage, die nur lokal existiert; Antworten gehen nicht an den Server.</summary>
    public void PresentLocal(BuddyRequest request, ResponseKind? demoResponse = null) =>
        _queue.Enqueue(new OverlayItem(request, IsLocal: true, demoResponse));

    private bool StillOpen(OverlayItem item) =>
        item.IsLocal || item.Mode != OverlayMode.Request || (_incoming.Find(item.Request.Id) is { } r && _time.GetUtcNow() < r.ExpiresAt);

    /// <summary>Nicht mehr offen: wartend → streichen, gerade gezeigt → hinauslaufen.</summary>
    private void EndIfGone(Guid requestId)
    {
        if (_incoming.Find(requestId) is not null) return;
        if (_queue.Remove(requestId) && _window?.Item.Request.Id == requestId) _window.Withdraw();
    }

    private void Show(OverlayItem item)
    {
        // zwischen Warteschlange und UI-Thread erledigt
        if (!StillOpen(item))
        {
            _queue.CurrentDone();
            return;
        }
        try
        {
            var request = item.Request;
            var window = new OverlayWindow(item, request.FromAvatar?.Sanitize() ?? new AvatarRecipe(),
                item.Text ?? TrayNotificationPresenter.Text(request, _types), _time, _sound);
            window.Responded += (kind, minutes) => OnResponded(item, kind, minutes);
            window.ReplyRequested += () => _composer?.Reply(item.Request.FromUserId, item.Emotion ?? Emotion.Happy, item.Text);
            window.Closed += (_, _) =>
            {
                _window = null;
                _queue.CurrentDone();
            };
            _window = window;
            window.Show();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Overlay konnte nicht angezeigt werden, zeige Benachrichtigung");
            _window = null;
            if (item.Mode != OverlayMode.Request) _notifier.Notify("Coffee Buddy", item.Text ?? "");
            else if (!item.IsLocal) _fallback.Present(item.Request);
            _queue.CurrentDone();
        }
    }

    private void OnResponded(OverlayItem item, ResponseKind kind, int? laterMinutes)
    {
        if (item.IsLocal)
        {
            _logger.LogInformation("Test-Anfrage beantwortet: {Kind} {Minutes}", kind, laterMinutes);
            return;
        }
        _ = _actions.RunAsync("Antwort fehlgeschlagen", () => _incoming.RespondAsync(item.Request.Id, kind, laterMinutes));
    }

    private static void OnUi(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);
}
