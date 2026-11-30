using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Wer ist online: je Nutzer alle Verbindungen, Anzeigename und Präsenz. Offline erst, wenn keine Verbindung mehr übrig ist.</summary>
public class PresenceRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Entry> _users = new(StringComparer.OrdinalIgnoreCase);

    private sealed class Entry(string userId, string displayName)
    {
        public readonly string UserId = userId;
        public string DisplayName = displayName;
        public PresenceState Presence = new(PresenceKind.Free, null);
        public AvatarRecipe? Avatar;
        public readonly HashSet<string> Connections = [];
    }

    public void Add(string connectionId, Profile profile, AvatarRecipe? avatar = null)
    {
        lock (_lock)
        {
            if (!_users.TryGetValue(profile.UserId, out var entry))
                _users[profile.UserId] = entry = new Entry(profile.UserId, profile.DisplayName);
            entry.DisplayName = profile.DisplayName;
            entry.Avatar = avatar;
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

    public void SetAvatar(string userId, AvatarRecipe avatar)
    {
        lock (_lock)
            if (_users.TryGetValue(userId, out var entry))
                entry.Avatar = avatar;
    }

    /// <summary>Bekannter Nutzer (auch offline) oder null.</summary>
    public BuddyInfo? Find(string userId)
    {
        lock (_lock)
            return _users.TryGetValue(userId, out var entry) ? ToInfo(entry) : null;
    }

    private static BuddyInfo ToInfo(Entry e) => new(e.UserId, e.DisplayName, e.Presence, e.Connections.Count > 0, e.Avatar);

    public IReadOnlyList<BuddyInfo> Snapshot()
    {
        lock (_lock)
            return _users
                .Select(u => ToInfo(u.Value))
                .OrderBy(b => b.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
    }
}
