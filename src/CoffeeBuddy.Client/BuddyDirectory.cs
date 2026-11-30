using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client;

/// <summary>Hält die zuletzt vom Server gemeldete Buddy-Liste.</summary>
public sealed class BuddyDirectory
{
    private IReadOnlyList<BuddyInfo> _buddies = [];

    public BuddyDirectory(IBuddyConnection connection)
    {
        connection.BuddiesChanged += Update;
        connection.StatusChanged += s => { if (s == ConnectionStatus.Disconnected) Update([]); };
    }

    public IReadOnlyList<BuddyInfo> Buddies => Volatile.Read(ref _buddies);

    /// <summary>Anzeigename, sonst die Id.</summary>
    public string NameOf(string userId) =>
        Buddies.FirstOrDefault(b => string.Equals(b.UserId, userId, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? userId;

    public event Action<IReadOnlyList<BuddyInfo>>? Changed;

    public void Update(IReadOnlyList<BuddyInfo> buddies)
    {
        Volatile.Write(ref _buddies, buddies);
        Changed?.Invoke(buddies);
    }
}
