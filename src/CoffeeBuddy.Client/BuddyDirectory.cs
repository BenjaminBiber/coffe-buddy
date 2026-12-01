using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client;

/// <summary>Hält die zuletzt vom Server gemeldete Buddy-Liste.</summary>
public sealed class BuddyDirectory
{
    private readonly IBuddyConnection _connection;
    private IReadOnlyList<BuddyInfo> _buddies = [];

    public BuddyDirectory(IBuddyConnection connection)
    {
        _connection = connection;
        connection.BuddiesChanged += Update;
        connection.StatusChanged += s => { if (s == ConnectionStatus.Disconnected) Update([]); };
    }

    public IReadOnlyList<BuddyInfo> Buddies => Volatile.Read(ref _buddies);

    /// <summary>Anzeigename, sonst die Id.</summary>
    public string NameOf(string userId) =>
        Buddies.FirstOrDefault(b => string.Equals(b.UserId, userId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? userId;

    /// <summary>Avatar laut Server oder null.</summary>
    public AvatarRecipe? AvatarOf(string userId) =>
        Buddies.FirstOrDefault(b => string.Equals(b.UserId, userId, StringComparison.OrdinalIgnoreCase))?.Avatar;

    /// <summary>Eigener Avatar laut Server (für das eigene Lieblingsgetränk) oder null.</summary>
    public AvatarRecipe? MyAvatar => AvatarOf(_connection.Me.UserId);

    public event Action<IReadOnlyList<BuddyInfo>>? Changed;

    public void Update(IReadOnlyList<BuddyInfo> buddies)
    {
        Volatile.Write(ref _buddies, buddies);
        Changed?.Invoke(buddies);
    }
}
