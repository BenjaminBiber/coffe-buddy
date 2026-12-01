using CoffeeBuddy.Shared;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Presence;

/// <summary>
/// Fragt alle 3 s die <see cref="IPresenceSignal"/>s ab und meldet den eigenen Status per SetPresence:
/// beschäftigt sofort, frei erst nach 60 s ohne Signal. Ein manueller Status (Nicht stören, Heute nicht im Büro)
/// hat Vorrang und läuft zur gewählten Zeit ab. Ist der PC gesperrt (<see cref="ISessionLock"/>), gilt man sofort als
/// abwesend – das schlägt auch „Nicht stören“; beim Entsperren gilt sofort wieder der vorige Status.
/// Nach jedem (Wieder-)Verbinden wird der Status erneut gesendet.
/// </summary>
public sealed class PresenceMonitor : IDisposable
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan FreeAfter = TimeSpan.FromSeconds(60);

    private readonly IBuddyConnection _connection;
    private readonly TimeProvider _time;
    private readonly IReadOnlyList<IPresenceSignal> _signals;
    private readonly ILogger<PresenceMonitor> _logger;
    private readonly ISessionLock? _sessionLock;
    private readonly Lock _lock = new();
    private ITimer? _timer;

    private DateTimeOffset? _lastSignal;
    private PresenceState? _manual;
    private PresenceState _current = new(PresenceKind.Free, null);

    public PresenceMonitor(IBuddyConnection connection, TimeProvider time, IEnumerable<IPresenceSignal> signals, ILogger<PresenceMonitor> logger,
        ISessionLock? sessionLock = null)
    {
        _connection = connection;
        _time = time;
        _signals = signals.ToList();
        _logger = logger;
        _sessionLock = sessionLock;
        if (_sessionLock is not null)
            _sessionLock.Changed += locked =>
            {
                _logger.LogInformation("PC {State}", locked ? "gesperrt" : "entsperrt");
                Update();
            };
        _connection.StatusChanged += status =>
        {
            if (status == ConnectionStatus.Connected) Send(Current);
        };
    }

    public event Action<PresenceState>? Changed;

    public PresenceState Current { get { lock (_lock) return _current; } }

    /// <summary>Ob der aktuelle Status aus der automatischen Erkennung stammt (für „im Meeting (automatisch)“).</summary>
    public bool IsAutomatic { get { lock (_lock) return _manual is null || IsLocked; } }

    private bool IsLocked => _sessionLock?.IsLocked == true;

    public void Start() => _timer ??= _time.CreateTimer(_ => Tick(), null, TimeSpan.Zero, PollInterval);

    /// <summary>Eine Abfrage; der Timer ruft das alle 3 s auf.</summary>
    public void Tick()
    {
        var active = _signals.Where(s => s.IsActive()).Select(s => s.Name).ToList();
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            if (active.Count > 0) _lastSignal = now;
            else if (_lastSignal is { } last && now - last >= FreeAfter) _lastSignal = null;
            if (_manual?.Until is { } until && now >= until) _manual = null;
        }
        if (active.Count > 0) _logger.LogDebug("Aktive Signale: {Signals}", string.Join(", ", active));
        Update();
    }

    public void SetDoNotDisturb(TimeSpan duration) => SetManual(new(PresenceKind.DoNotDisturb, _time.GetUtcNow() + duration));

    public void SetDoNotDisturbUntilTomorrow() => SetManual(new(PresenceKind.DoNotDisturb, NextLocal(TimeSpan.FromHours(6))));

    public void SetAwayToday() => SetManual(new(PresenceKind.Away, NextLocal(TimeSpan.Zero)));

    /// <summary>„Verfügbar“: manuellen Status aufheben, automatische Erkennung gilt wieder.</summary>
    public void ClearManual() => SetManual(null);

    private void SetManual(PresenceState? state)
    {
        lock (_lock) _manual = state;
        Update();
    }

    /// <summary>Nächster Tag zur angegebenen lokalen Uhrzeit.</summary>
    private DateTimeOffset NextLocal(TimeSpan timeOfDay)
    {
        var zone = _time.LocalTimeZone;
        var local = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone);
        var target = local.Date.AddDays(1) + timeOfDay;
        return new DateTimeOffset(target, zone.GetUtcOffset(target));
    }

    private void Update()
    {
        PresenceState next;
        lock (_lock)
        {
            next = IsLocked
                ? new PresenceState(PresenceKind.Away, null)
                : _manual ?? new PresenceState(_lastSignal is null ? PresenceKind.Free : PresenceKind.Busy, null);
            if (next == _current) return;
            _current = next;
        }
        _logger.LogInformation("Status: {Kind} bis {Until}", next.Kind, next.Until);
        Changed?.Invoke(next);
        Send(next);
    }

    private void Send(PresenceState state)
    {
        if (_connection.Status != ConnectionStatus.Connected) return;
        _ = SendAsync(state);
    }

    private async Task SendAsync(PresenceState state)
    {
        try { await _connection.SetPresenceAsync(state); }
        catch (Exception ex) { _logger.LogWarning("SetPresence fehlgeschlagen: {Message}", ex.Message); }
    }

    public void Dispose() => _timer?.Dispose();
}
