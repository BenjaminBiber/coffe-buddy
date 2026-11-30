using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Wer ist online: je Nutzer alle Verbindungen, Anzeigename und Präsenz. Offline erst, wenn keine Verbindung mehr übrig ist.</summary>
public class PresenceRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Entry> _users = new(StringComparer.OrdinalIgnoreCase);

    private sealed class Entry(string displayName)
    {
        public string DisplayName = displayName;
        public PresenceState Presence = new(PresenceKind.Free, null);
        public readonly HashSet<string> Connections = [];
    }

    public void Add(string connectionId, Profile profile)
    {
        lock (_lock)
        {
            if (!_users.TryGetValue(profile.UserId, out var entry))
                _users[profile.UserId] = entry = new Entry(profile.DisplayName);
            entry.DisplayName = profile.DisplayName;
            entry.Connections.Add(connectionId);
        }
    }

    /// <returns>true, wenn sich dadurch etwas geändert hat.</returns>
    public bool Remove(string connectionId, string userId)
    {
        lock (_lock)
            return _users.TryGetValue(userId, out var entry) && entry.Connections.Remove(connectionId);
    }

    public void SetPresence(string userId, PresenceState state)
    {
        lock (_lock)
            if (_users.TryGetValue(userId, out var entry))
                entry.Presence = state;
    }

    public IReadOnlyList<BuddyInfo> Snapshot()
    {
        lock (_lock)
            return _users
                .Select(u => new BuddyInfo(u.Key, u.Value.DisplayName, u.Value.Presence, u.Value.Connections.Count > 0, null))
                .OrderBy(b => b.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
    }
}
