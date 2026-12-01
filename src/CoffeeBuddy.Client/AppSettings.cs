using System.Text.Json;
using System.Text.Json.Serialization;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client;

/// <summary>Ein Raum, in dem man schon war: Server, Code und Name (für den Raum-Wechsel im Tray-Menü).</summary>
public sealed record SavedRoom(string ServerUrl, string Code, string Name)
{
    /// <summary>Der offene Bereich des Servers (ohne Code): dort sind alle, die keinen eigenen Raum gewählt haben.</summary>
    [JsonIgnore]
    public bool IsLobby => string.IsNullOrWhiteSpace(Code);

    public static SavedRoom Lobby(string serverUrl) => new(serverUrl, "", RoomRoutes.LobbyName);

    public bool SameAs(string serverUrl, string code) =>
        string.Equals(AppSettings.NormalizeUrl(ServerUrl), AppSettings.NormalizeUrl(serverUrl), StringComparison.OrdinalIgnoreCase)
        && string.Equals(AppSettings.NormalizeCode(Code), AppSettings.NormalizeCode(code), StringComparison.Ordinal);
}

/// <summary>Einstellungen pro Nutzer in <c>&lt;data&gt;/settings.json</c>.</summary>
/// <remarks>
/// Der Server ist nicht im Build enthalten: wer die App installiert, gibt beim ersten Start nur die Server-Adresse an
/// und landet im offenen Bereich „Alle“. Eigene Räume (mit Code) kommen später über das Fenster „Räume“ dazu.
/// </remarks>
public sealed class AppSettings
{
    public const string FileName = "settings.json";

    public string ServerUrl { get; set; } = DefaultServerUrl;
    /// <summary>Code des aktuellen Raums (früher „Team-Schlüssel“); leer = offener Bereich „Alle“.</summary>
    public string RoomCode { get; set; } = DefaultRoomCode;
    /// <summary>Anzeigename des aktuellen Raums (vom Server).</summary>
    public string RoomName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool SoundOn { get; set; } = true;

    /// <summary>Alle Räume mit Code, in denen man schon war (inklusive des aktuellen; der offene Bereich steht nicht drin).</summary>
    public List<SavedRoom> Rooms { get; set; } = [];

    /// <summary>Stummgeschaltete Buddies (User-Ids) im aktuellen Raum; der Server speichert das ebenfalls, hier nur für die Menüanzeige.</summary>
    public List<string> MutedBuddies { get; set; } = [];

    /// <summary>Eigenes Avatar-Rezept (Kopie des Server-Stands, für Offline-Anzeige); null = noch keins gebaut.</summary>
    public AvatarRecipe? Avatar { get; set; }

    /// <summary>Nur zum Lesen alter Dateien: der Team-Schlüssel wird beim Laden zum <see cref="RoomCode"/>.</summary>
    [JsonPropertyName("teamKey"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyTeamKey { get; set; }

#if DEBUG
    public const string DefaultServerUrl = "http://localhost:5080";
    public const string DefaultRoomCode = "dev-team-key";
#else
    public const string DefaultServerUrl = "";
    public const string DefaultRoomCode = "";
#endif

    /// <summary>Der Server ist bekannt; sonst fragt der Client beim Start danach. Ohne Raum-Code geht es in den offenen Bereich.</summary>
    [JsonIgnore]
    public bool IsConfigured => ServerUrl.Length > 0;

    /// <summary>Gerade im offenen Bereich „Alle“ (kein Raum-Code).</summary>
    [JsonIgnore]
    public bool IsLobby => string.IsNullOrWhiteSpace(RoomCode);

    [JsonIgnore]
    public SavedRoom CurrentRoom => IsLobby
        ? SavedRoom.Lobby(ServerUrl)
        : new(ServerUrl, RoomCode, RoomName.Length > 0 ? RoomName : "Raum");

    /// <summary>Macht <paramref name="room"/> zum aktuellen Raum und merkt ihn sich in <see cref="Rooms"/>.</summary>
    public void UseRoom(SavedRoom room)
    {
        var changed = !room.SameAs(ServerUrl, RoomCode);
        ServerUrl = NormalizeUrl(room.ServerUrl);
        RoomCode = room.Code.Trim();
        RoomName = room.Name;
        if (changed) MutedBuddies.Clear();
        Remember(CurrentRoom);
    }

    /// <summary>Nimmt den Raum auf bzw. aktualisiert seinen Namen. Der offene Bereich braucht keinen Eintrag.</summary>
    public void Remember(SavedRoom room)
    {
        if (room.IsLobby) return;
        var index = Rooms.FindIndex(r => r.SameAs(room.ServerUrl, room.Code));
        if (index >= 0) Rooms[index] = room;
        else Rooms.Add(room);
    }

    /// <summary>Vergisst den Raum. War es der aktuelle, ist man danach im offenen Bereich desselben Servers.</summary>
    public void Forget(SavedRoom room)
    {
        Rooms.RemoveAll(r => r.SameAs(room.ServerUrl, room.Code));
        if (room.SameAs(ServerUrl, RoomCode))
        {
            RoomCode = "";
            RoomName = "";
            MutedBuddies.Clear();
        }
    }

    public static string NormalizeUrl(string url) => url.Trim().TrimEnd('/');

    /// <summary>Wie der Server vergleicht: ohne Leerzeichen und Bindestriche, Großbuchstaben.</summary>
    public static string NormalizeCode(string code) =>
        new(code.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());

    public static string PathFor(string dataDir) => Path.Combine(dataDir, FileName);

    /// <summary>Liest die Datei; fehlt sie oder ist sie kaputt, gelten Standardwerte. DisplayName fällt auf <paramref name="defaultDisplayName"/> zurück.</summary>
    public static AppSettings Load(string dataDir, string defaultDisplayName)
    {
        AppSettings? settings = null;
        var path = PathFor(dataDir);
        if (File.Exists(path))
        {
            try { settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), CoffeeBuddyJson.Options); }
            catch (JsonException) { }
        }
        settings ??= new AppSettings();
        if (string.IsNullOrWhiteSpace(settings.DisplayName)) settings.DisplayName = defaultDisplayName;
        settings.ServerUrl = NormalizeUrl(settings.ServerUrl ?? "");
        settings.RoomCode ??= "";
        settings.RoomName ??= "";
        settings.Rooms ??= [];
        // Alte Dateien haben nur „teamKey“ (neue schreiben ihn nie), also gewinnt er.
        if (settings.LegacyTeamKey is { Length: > 0 } legacy)
            settings.RoomCode = legacy;
        settings.LegacyTeamKey = null;
        if (settings.IsConfigured && !settings.IsLobby && !settings.Rooms.Any(r => r.SameAs(settings.ServerUrl, settings.RoomCode)))
            settings.Rooms.Add(settings.CurrentRoom);
        return settings;
    }

    public void Save(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions(CoffeeBuddyJson.Options) { WriteIndented = true });
        File.WriteAllText(PathFor(dataDir), json);
    }
}
