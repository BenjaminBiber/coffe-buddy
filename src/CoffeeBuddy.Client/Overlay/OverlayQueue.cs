using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Overlay;

/// <summary>Ein Auftritt im Overlay.</summary>
/// <param name="IsLocal">Test-Anfrage aus dem Debug-Menü: Antworten gehen nicht an den Server.</param>
/// <param name="DemoResponse">Debug „Alle Animationen“: antwortet nach der Landung selbst.</param>
public sealed record OverlayItem(BuddyRequest Request, bool IsLocal = false, ResponseKind? DemoResponse = null);

/// <summary>
/// Warteschlange der Auftritte: immer nur einer gleichzeitig, weitere warten, bis der aktuelle fertig ist.
/// Anfragen, die beim Nachrücken nicht mehr offen sind, werden übersprungen. Threadsicher.
/// </summary>
public sealed class OverlayQueue(Action<OverlayItem> show, Func<OverlayItem, bool> stillOpen)
{
    private readonly Lock _lock = new();
    private readonly LinkedList<OverlayItem> _waiting = [];

    public OverlayItem? Current { get; private set; }

    public IReadOnlyList<OverlayItem> Waiting
    {
        get { lock (_lock) return _waiting.ToList(); }
    }

    public void Enqueue(OverlayItem item)
    {
        lock (_lock)
        {
            if (Current?.Request.Id == item.Request.Id || _waiting.Any(w => w.Request.Id == item.Request.Id)) return;
            _waiting.AddLast(item);
        }
        ShowNextIfIdle();
    }

    /// <summary>Entfernt eine wartende Anfrage. Liefert true, wenn sie gerade gezeigt wird (dann muss der Auftritt selbst enden).</summary>
    public bool Remove(Guid requestId)
    {
        lock (_lock)
        {
            if (Current?.Request.Id == requestId) return true;
            var node = _waiting.First;
            while (node is not null)
            {
                var next = node.Next;
                if (node.Value.Request.Id == requestId) _waiting.Remove(node);
                node = next;
            }
            return false;
        }
    }

    /// <summary>Der aktuelle Auftritt ist zu Ende; der nächste rückt nach.</summary>
    public void CurrentDone()
    {
        lock (_lock) Current = null;
        ShowNextIfIdle();
    }

    private void ShowNextIfIdle()
    {
        OverlayItem? next = null;
        lock (_lock)
        {
            if (Current is not null) return;
            while (_waiting.First is { } first)
            {
                _waiting.RemoveFirst();
                if (!stillOpen(first.Value)) continue;
                next = first.Value;
                break;
            }
            Current = next;
        }
        if (next is not null) show(next);
    }
}
