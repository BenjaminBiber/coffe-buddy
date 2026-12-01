using System.Text.Json;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Anzeigenamen und Avatar-Rezepte eines Raums in SQLite; Rezepte aller bekannten Nutzer liegen zusätzlich im Speicher.</summary>
public class ProfileStore
{
    private readonly SqliteDatabase _db;
    private readonly string _roomId;
    private readonly TimeProvider _time;
    private readonly ILogger<ProfileStore> _logger;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, AvatarRecipe> _avatars = new(StringComparer.OrdinalIgnoreCase);

    public ProfileStore(SqliteDatabase db, string roomId, TimeProvider time, ILogger<ProfileStore> logger)
    {
        _db = db;
        _roomId = roomId;
        _time = time;
        _logger = logger;

        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT user_id, avatar_json FROM profiles WHERE room_id = $r AND avatar_json IS NOT NULL;";
        cmd.Parameters.AddWithValue("$r", _roomId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            if (Parse(reader.GetString(0), reader.GetString(1)) is { } recipe)
                _avatars[reader.GetString(0)] = recipe;
    }

    /// <summary>Legt das Profil an oder aktualisiert den Anzeigenamen.</summary>
    /// <returns>Das gespeicherte Rezept oder null.</returns>
    public AvatarRecipe? Upsert(Profile profile)
    {
        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO profiles(room_id, user_id, display_name, avatar_json, updated_at) VALUES ($r, $id, $name, NULL, $now)
            ON CONFLICT(room_id, user_id) DO UPDATE SET display_name = excluded.display_name, updated_at = excluded.updated_at;
            """;
        cmd.Parameters.AddWithValue("$r", _roomId);
        cmd.Parameters.AddWithValue("$id", profile.UserId);
        cmd.Parameters.AddWithValue("$name", profile.DisplayName);
        cmd.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O"));
        cmd.ExecuteNonQuery();
        return GetAvatar(profile.UserId);
    }

    /// <summary>Speichert das bereinigte Rezept (<see cref="AvatarRecipe.Sanitize"/>) und gibt es zurück.</summary>
    public AvatarRecipe SaveAvatar(string userId, AvatarRecipe recipe)
    {
        var clean = recipe.Sanitize();
        using var connection = _db.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO profiles(room_id, user_id, display_name, avatar_json, updated_at) VALUES ($r, $id, $id, $json, $now)
            ON CONFLICT(room_id, user_id) DO UPDATE SET avatar_json = excluded.avatar_json, updated_at = excluded.updated_at;
            """;
        cmd.Parameters.AddWithValue("$r", _roomId);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(clean, CoffeeBuddyJson.Options));
        cmd.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O"));
        cmd.ExecuteNonQuery();
        lock (_lock)
            _avatars[userId] = clean;
        return clean;
    }

    public AvatarRecipe? GetAvatar(string userId)
    {
        lock (_lock)
            return _avatars.GetValueOrDefault(userId);
    }

    /// <summary>Gespeichertes JSON lesen; Unlesbares wird verworfen, Unbekanntes bereinigt.</summary>
    private AvatarRecipe? Parse(string userId, string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AvatarRecipe>(json, CoffeeBuddyJson.Options)?.Sanitize();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Avatar-Rezept von {UserId} ist kein gültiges JSON", userId);
            return null;
        }
    }
}
