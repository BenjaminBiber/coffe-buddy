namespace CoffeeBuddy.Server;

/// <summary>Wer wen stummgeschaltet hat. Der Absender erfährt davon nichts.</summary>
public interface IMuteStore
{
    /// <summary>true, wenn <paramref name="userId"/> den <paramref name="buddyId"/> stummgeschaltet hat.</summary>
    bool IsMuted(string userId, string buddyId);
    void SetMuted(string userId, string buddyId, bool muted);
}

/// <summary>Stumm-Liste im Speicher; geht beim Neustart verloren.</summary>
public class InMemoryMuteStore : IMuteStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, HashSet<string>> _muted = new(StringComparer.OrdinalIgnoreCase);

    public bool IsMuted(string userId, string buddyId)
    {
        lock (_lock)
            return _muted.TryGetValue(userId, out var set) && set.Contains(buddyId);
    }

    public void SetMuted(string userId, string buddyId, bool muted)
    {
        lock (_lock)
        {
            if (!_muted.TryGetValue(userId, out var set))
                _muted[userId] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (muted)
                set.Add(buddyId);
            else
                set.Remove(buddyId);
        }
    }
}
