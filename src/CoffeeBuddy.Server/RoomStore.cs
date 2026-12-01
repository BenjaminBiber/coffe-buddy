using System.Security.Cryptography;
using System.Text;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Ein Raum (eine Gruppe): eigene Buddies, Anfragen, Profile und Stummschaltungen.</summary>
public sealed record RoomRecord(string Id, string Name);

/// <summary>
/// Räume in SQLite (Tabelle <c>rooms</c>). Gespeichert wird nur ein Hash des Raum-Codes; den Code im Klartext
/// kennt nur, wer den Raum erstellt hat bzw. ihn weitergegeben bekommt.
/// </summary>
public class RoomStore
{
    /// <summary>Id des Raums aus dem alten Team-Schlüssel (<see cref="CoffeeBuddyOptions.TeamKey"/>).</summary>
    public const string LegacyRoomId = "team";

    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeGroups = 3, CodeGroupLength = 4;

    private readonly SqliteDatabase _db;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, RoomRecord> _byHash = new(StringComparer.Ordinal);

    private readonly bool _openLobby;

    /// <summary>
    /// Offener Bereich ohne Code; null, wenn man nur mit Raum-Code hineinkommt. Gibt es einen alten Team-Raum
    /// (<see cref="EnsureLegacy"/>), ist er der offene Bereich – so landen neue und alte Clients beieinander.
    /// </summary>
    public RoomRecord? Lobby { get; private set; }

    /// <param name="openLobby">Verbindungen ohne Code landen im offenen Bereich (<see cref="RoomRoutes.LobbyName"/>).</param>
    public RoomStore(SqliteDatabase db, TimeProvider time, bool openLobby = true)
    {
        _db = db;
        _time = time;
        _openLobby = openLobby;
        Lobby = openLobby ? new RoomRecord(RoomRoutes.LobbyId, RoomRoutes.LobbyName) : null;

        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, code_hash FROM rooms;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            _byHash[reader.GetString(2)] = new RoomRecord(reader.GetString(0), reader.GetString(1));
    }

    /// <summary>Legt einen Raum mit zufälligem Code an.</summary>
    public (RoomRecord Room, string Code) Create(string name)
    {
        var clean = CleanName(name);
        var room = new RoomRecord(Guid.NewGuid().ToString("N")[..12], clean);
        var code = NewCode();
        Save(room, Hash(code));
        return (room, code);
    }

    /// <summary>Raum zum alten Team-Schlüssel anlegen bzw. auf den aktuellen Schlüssel setzen.</summary>
    public void EnsureLegacy(string teamKey, string name)
    {
        var hash = Hash(teamKey);
        lock (_lock)
        {
            foreach (var old in _byHash.Where(e => e.Value.Id == LegacyRoomId).Select(e => e.Key).ToList())
                _byHash.Remove(old);
        }
        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO rooms(id, name, code_hash, created_at) VALUES ($id, $name, $hash, $now)
            ON CONFLICT(id) DO UPDATE SET name = excluded.name, code_hash = excluded.code_hash;
            """;
        cmd.Parameters.AddWithValue("$id", LegacyRoomId);
        cmd.Parameters.AddWithValue("$name", CleanName(name));
        cmd.Parameters.AddWithValue("$hash", hash);
        cmd.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O"));
        cmd.ExecuteNonQuery();
        lock (_lock)
        {
            var legacy = new RoomRecord(LegacyRoomId, CleanName(name));
            _byHash[hash] = legacy;
            if (_openLobby) Lobby = legacy;
        }
    }

    /// <summary>Raum zum Code oder null. Groß-/Kleinschreibung, Leerzeichen und Bindestriche zählen nicht.</summary>
    public RoomRecord? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        var hash = Hash(code);
        lock (_lock)
            return _byHash.GetValueOrDefault(hash);
    }

    /// <summary>Code aus Header <see cref="HubRoutes.RoomCodeHeader"/> oder Query <c>key</c>; ohne Code der offene Bereich (<see cref="Lobby"/>).</summary>
    public RoomRecord? Find(HttpRequest request)
    {
        string? code = request.Headers[HubRoutes.RoomCodeHeader];
        if (string.IsNullOrWhiteSpace(code))
            code = request.Query["key"];
        return string.IsNullOrWhiteSpace(code) ? Lobby : Find(code);
    }

    public static string CleanName(string? name)
    {
        var clean = (name ?? "").Trim();
        if (clean.Length == 0)
            throw new ArgumentException("Der Raum braucht einen Namen.");
        return clean.Length <= RoomRoutes.MaxNameLength ? clean : clean[..RoomRoutes.MaxNameLength];
    }

    internal static string Normalize(string code) =>
        new(code.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());

    private static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));

    private static string NewCode() =>
        string.Join('-', Enumerable.Range(0, CodeGroups)
            .Select(_ => RandomNumberGenerator.GetString(CodeAlphabet, CodeGroupLength)));

    private void Save(RoomRecord room, string hash)
    {
        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "INSERT INTO rooms(id, name, code_hash, created_at) VALUES ($id, $name, $hash, $now);";
        cmd.Parameters.AddWithValue("$id", room.Id);
        cmd.Parameters.AddWithValue("$name", room.Name);
        cmd.Parameters.AddWithValue("$hash", hash);
        cmd.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O"));
        cmd.ExecuteNonQuery();
        lock (_lock)
            _byHash[hash] = room;
    }
}
