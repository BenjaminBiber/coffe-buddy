namespace CoffeeBuddy.Client.Requests;

/// <summary>Stummschalten je Person: an den Server melden und lokal merken (<see cref="AppSettings.MutedBuddies"/>).</summary>
public sealed class MuteList(IBuddyConnection connection, AppSettings settings, CommandLine cli)
{
    private readonly Lock _lock = new();

    public bool IsMuted(string userId)
    {
        lock (_lock)
            return settings.MutedBuddies.Contains(userId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task SetMutedAsync(string userId, bool muted)
    {
        await connection.SetMutedAsync(userId, muted);
        lock (_lock)
        {
            settings.MutedBuddies.RemoveAll(id => string.Equals(id, userId, StringComparison.OrdinalIgnoreCase));
            if (muted) settings.MutedBuddies.Add(userId);
            settings.Save(cli.DataDir);
        }
    }
}
