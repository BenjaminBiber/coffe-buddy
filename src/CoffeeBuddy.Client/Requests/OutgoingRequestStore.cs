using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Zustand eines Empfängers aus Sicht des Absenders.</summary>
public enum RecipientPhase { Delivered, Buffered, Away, Accepted, Declined, Later, Confirmed, Expired }

/// <param name="LaterAt">Bei Später: vorgeschlagener Zeitpunkt; bei Bestätigt: vereinbarter Zeitpunkt.</param>
public sealed record OutgoingRecipient(string UserId, RecipientPhase Phase, int? LaterMinutes = null, DateTimeOffset? LaterAt = null)
{
    /// <summary>Später-Vorschlag, den der Absender noch mit „passt“ bestätigen kann.</summary>
    public bool CanConfirm(DateTimeOffset now) => Phase == RecipientPhase.Later && LaterAt > now;
}

public sealed record OutgoingRequest(
    Guid Id,
    string TypeId,
    string[]? Targets,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<OutgoingRecipient> Recipients)
{
    /// <summary>Gültig oder es wartet noch ein Später-Vorschlag auf „passt“.</summary>
    public bool IsActive(DateTimeOffset now) => now < ExpiresAt || Recipients.Any(r => r.CanConfirm(now));
}

/// <summary>
/// Eigene Anfragen und je Empfänger der Stand aus <c>RecipientStatus</c>, <c>ReceiveResponse</c> und <c>LaterConfirmed</c>.
/// Nicht mehr aktive Anfragen (<see cref="OutgoingRequest.IsActive"/>) verschwinden beim nächsten Takt (jede Sekunde).
/// </summary>
/// <remarks>
/// Der Server meldet die Zustellstatus, bevor <c>SendRequest</c> zurückkehrt; solche Meldungen werden gesammelt
/// und erst sichtbar, sobald die Anfrage-Id bekannt ist.
/// </remarks>
public sealed class OutgoingRequestStore : IDisposable
{
    private readonly IBuddyConnection _connection;
    private readonly RequestTypeCatalog _types;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Entry> _entries = new();
    private readonly ITimer _ticker;

    public OutgoingRequestStore(IBuddyConnection connection, RequestTypeCatalog types, TimeProvider time)
    {
        _connection = connection;
        _types = types;
        _time = time;
        connection.RecipientStatus += OnRecipientStatus;
        connection.ResponseReceived += OnResponse;
        connection.LaterConfirmed += OnLaterConfirmed;
        _ticker = time.CreateTimer(_ => Prune(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    /// <summary>Etwas an den eigenen Anfragen hat sich geändert (Hintergrund-Thread möglich).</summary>
    public event Action? Changed;

    /// <summary>Eine Anfrage wurde erfolgreich verschickt.</summary>
    public event Action<OutgoingRequest>? Sent;

    /// <summary>Ein Empfänger hat geantwortet.</summary>
    public event Action<Guid, BuddyResponse>? ResponseArrived;

    /// <summary>Der Server hat wegen Cooldown abgelehnt; Restzeit.</summary>
    public event Action<TimeSpan>? CooldownHit;

    /// <summary>Aktive, verschickte Anfragen, älteste zuerst.</summary>
    public IReadOnlyList<OutgoingRequest> Active
    {
        get
        {
            var now = _time.GetUtcNow();
            lock (_lock)
                return _entries.Values
                    .Where(e => e.TypeId is not null)
                    .Select(e => e.ToView())
                    .Where(r => r.IsActive(now))
                    .OrderBy(r => r.ExpiresAt)
                    .ToList();
        }
    }

    public OutgoingRequest? Find(Guid requestId)
    {
        lock (_lock)
            return _entries.TryGetValue(requestId, out var e) && e.TypeId is not null ? e.ToView() : null;
    }

    /// <param name="targets">null = alle</param>
    public async Task<SendResult> SendAsync(string typeId, string[]? targets)
    {
        var sentAt = _time.GetUtcNow();
        var result = await _connection.SendRequestAsync(typeId, targets);
        if (result is { Status: SendStatus.Cooldown, Remaining: var remaining })
        {
            CooldownHit?.Invoke(remaining ?? TimeSpan.Zero);
            return result;
        }
        if (result.RequestId is not { } id) return result;

        var validity = TimeSpan.FromMinutes(_types.Find(typeId)?.ValidityMinutes ?? 5);
        OutgoingRequest view;
        lock (_lock)
        {
            var entry = GetOrAdd(id);
            entry.TypeId = typeId;
            entry.Targets = targets;
            entry.ExpiresAt = sentAt + validity;
            view = entry.ToView();
        }
        Sent?.Invoke(view);
        Changed?.Invoke();
        return result;
    }

    /// <summary>Zieht die Anfrage beim Server zurück und entfernt sie sofort.</summary>
    public async Task WithdrawAsync(Guid requestId)
    {
        await _connection.WithdrawRequestAsync(requestId);
        bool removed;
        lock (_lock)
            removed = _entries.Remove(requestId);
        if (removed) Changed?.Invoke();
    }

    /// <summary>„passt“: bestätigt den Später-Vorschlag eines Empfängers.</summary>
    public Task AcceptLaterAsync(Guid requestId, string responderId) =>
        _connection.AcceptLaterAsync(requestId, responderId);

    /// <summary>Entfernt nicht mehr aktive Anfragen; läuft jede Sekunde.</summary>
    public void Prune()
    {
        var now = _time.GetUtcNow();
        int removed;
        lock (_lock)
        {
            var stale = _entries.Values
                .Where(e => e.TypeId is not null ? !e.ToView().IsActive(now) : now - e.FirstSeen > TimeSpan.FromMinutes(1))
                .Select(e => e.Id)
                .ToList();
            foreach (var id in stale) _entries.Remove(id);
            removed = stale.Count;
        }
        if (removed > 0) Changed?.Invoke();
    }

    private void OnRecipientStatus(Guid requestId, string recipientId, DeliveryState state) =>
        Update(requestId, entry =>
        {
            var current = entry.Recipients.GetValueOrDefault(recipientId);
            // Eine Antwort ist endgültig; spätere Zustellmeldungen überschreiben sie nicht.
            if (current is { Phase: RecipientPhase.Accepted or RecipientPhase.Declined or RecipientPhase.Later or RecipientPhase.Confirmed })
                return;
            entry.Recipients[recipientId] = new OutgoingRecipient(recipientId, state switch
            {
                DeliveryState.Buffered => RecipientPhase.Buffered,
                DeliveryState.Away => RecipientPhase.Away,
                DeliveryState.Expired => RecipientPhase.Expired,
                _ => RecipientPhase.Delivered,
            });
        });

    private void OnResponse(Guid requestId, BuddyResponse response)
    {
        Update(requestId, entry =>
            entry.Recipients[response.ResponderId] = response.Kind switch
            {
                ResponseKind.Accept => new OutgoingRecipient(response.ResponderId, RecipientPhase.Accepted),
                ResponseKind.Decline => new OutgoingRecipient(response.ResponderId, RecipientPhase.Declined),
                _ => new OutgoingRecipient(response.ResponderId, RecipientPhase.Later,
                    response.LaterMinutes, response.At.AddMinutes(response.LaterMinutes ?? 0)),
            });
        ResponseArrived?.Invoke(requestId, response);
    }

    private void OnLaterConfirmed(Guid requestId, DateTimeOffset at, string withId) =>
        Update(requestId, entry =>
        {
            // Kommt auch beim Empfänger an; dort gibt es keinen Eintrag (Update legt nur für unbekannte Ids einen an).
            var current = entry.Recipients.GetValueOrDefault(withId);
            entry.Recipients[withId] = new OutgoingRecipient(withId, RecipientPhase.Confirmed, current?.LaterMinutes, at);
        }, createIfMissing: false);

    private void Update(Guid requestId, Action<Entry> change, bool createIfMissing = true)
    {
        lock (_lock)
        {
            if (!_entries.TryGetValue(requestId, out var entry))
            {
                if (!createIfMissing) return;
                entry = GetOrAdd(requestId);
            }
            change(entry);
        }
        Changed?.Invoke();
    }

    private Entry GetOrAdd(Guid id)
    {
        if (!_entries.TryGetValue(id, out var entry))
            _entries[id] = entry = new Entry(id, _time.GetUtcNow());
        return entry;
    }

    public void Dispose() => _ticker.Dispose();

    /// <summary>Veränderlicher Stand; nur unter <see cref="_lock"/>. <see cref="TypeId"/> ist null, bis <c>SendRequest</c> zurückkam.</summary>
    private sealed class Entry(Guid id, DateTimeOffset firstSeen)
    {
        public Guid Id { get; } = id;
        public DateTimeOffset FirstSeen { get; } = firstSeen;
        public string? TypeId { get; set; }
        public string[]? Targets { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
        public Dictionary<string, OutgoingRecipient> Recipients { get; } = new(StringComparer.OrdinalIgnoreCase);

        public OutgoingRequest ToView() => new(Id, TypeId ?? "", Targets, ExpiresAt,
            Recipients.Values.OrderBy(r => r.UserId, StringComparer.OrdinalIgnoreCase).ToList());
    }
}
