using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Requests;

/// <summary>
/// Offene Anfragen an mich. Verschwinden bei <c>RequestWithdrawn</c>, nach meiner Antwort oder wenn sie
/// abgelaufen sind (Takt jede Sekunde).
/// </summary>
public sealed class IncomingRequestStore : IDisposable
{
    public static IReadOnlyList<int> LaterChoices { get; } = [5, 10, 15];

    private readonly IBuddyConnection _connection;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly List<BuddyRequest> _open = [];
    private readonly ITimer _ticker;

    public IncomingRequestStore(IBuddyConnection connection, TimeProvider time)
    {
        _connection = connection;
        _time = time;
        connection.RequestReceived += Add;
        connection.RequestWithdrawn += id => Remove(id);
        _ticker = time.CreateTimer(_ => Prune(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    /// <summary>Liste hat sich geändert (Hintergrund-Thread möglich).</summary>
    public event Action? Changed;

    /// <summary>Neue Anfrage an mich.</summary>
    public event Action<BuddyRequest>? Received;

    /// <summary>Noch gültige Anfragen, älteste zuerst.</summary>
    public IReadOnlyList<BuddyRequest> Open
    {
        get
        {
            var now = _time.GetUtcNow();
            lock (_lock)
                return _open.Where(r => now < r.ExpiresAt).OrderBy(r => r.CreatedAt).ToList();
        }
    }

    public BuddyRequest? Find(Guid requestId)
    {
        lock (_lock)
            return _open.FirstOrDefault(r => r.Id == requestId);
    }

    /// <summary>Antwort an den Server; danach ist die Anfrage nicht mehr offen.</summary>
    public async Task RespondAsync(Guid requestId, ResponseKind kind, int? laterMinutes = null)
    {
        await _connection.RespondAsync(requestId, kind, kind == ResponseKind.Later ? laterMinutes : null);
        Remove(requestId);
    }

    public void Prune()
    {
        var now = _time.GetUtcNow();
        int removed;
        lock (_lock)
            removed = _open.RemoveAll(r => now >= r.ExpiresAt);
        if (removed > 0) Changed?.Invoke();
    }

    private void Add(BuddyRequest request)
    {
        lock (_lock)
        {
            if (_open.Any(r => r.Id == request.Id)) return;
            _open.Add(request);
        }
        Received?.Invoke(request);
        Changed?.Invoke();
    }

    private bool Remove(Guid requestId)
    {
        int removed;
        lock (_lock)
            removed = _open.RemoveAll(r => r.Id == requestId);
        if (removed > 0) Changed?.Invoke();
        return removed > 0;
    }

    public void Dispose() => _ticker.Dispose();
}
