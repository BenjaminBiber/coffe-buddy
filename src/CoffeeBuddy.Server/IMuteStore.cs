namespace CoffeeBuddy.Server;

/// <summary>Wer wen stummgeschaltet hat. Der Absender erfährt davon nichts.</summary>
public interface IMuteStore
{
    /// <summary>true, wenn <paramref name="userId"/> den <paramref name="buddyId"/> stummgeschaltet hat.</summary>
    bool IsMuted(string userId, string buddyId);
    void SetMuted(string userId, string buddyId, bool muted);
}

/// <summary>Stumm-Liste eines Raums in SQLite (Tabelle <c>mutes</c>); überlebt Neustarts.</summary>
public class SqliteMuteStore(SqliteDatabase db, string roomId) : IMuteStore
{
    public bool IsMuted(string userId, string buddyId)
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM mutes WHERE room_id = $r AND user_id = $u AND muted_id = $m;";
        cmd.Parameters.AddWithValue("$r", roomId);
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$m", buddyId);
        return cmd.ExecuteScalar() is not null;
    }

    public void SetMuted(string userId, string buddyId, bool muted)
    {
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = muted
            ? "INSERT OR IGNORE INTO mutes(room_id, user_id, muted_id) VALUES ($r, $u, $m);"
            : "DELETE FROM mutes WHERE room_id = $r AND user_id = $u AND muted_id = $m;";
        cmd.Parameters.AddWithValue("$r", roomId);
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$m", buddyId);
        cmd.ExecuteNonQuery();
    }
}

/// <summary>Stumm-Liste im Speicher (Tests); geht beim Neustart verloren.</summary>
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
