using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client;

/// <summary>Hält die zuletzt vom Server gemeldete Buddy-Liste.</summary>
public sealed class BuddyDirectory
{
    private IReadOnlyList<BuddyInfo> _buddies = [];

    public BuddyDirectory(BuddyConnection connection)
    {
        connection.BuddiesChanged += Update;
        connection.StatusChanged += s => { if (s == ConnectionStatus.Disconnected) Update([]); };
    }

    public IReadOnlyList<BuddyInfo> Buddies => Volatile.Read(ref _buddies);

    public event Action<IReadOnlyList<BuddyInfo>>? Changed;

    public void Update(IReadOnlyList<BuddyInfo> buddies)
    {
        Volatile.Write(ref _buddies, buddies);
        Changed?.Invoke(buddies);
    }
}
