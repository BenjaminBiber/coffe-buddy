using System.Reflection;
using System.Text.Json;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client;

/// <summary>Einstellungen pro Nutzer in <c>&lt;data&gt;/settings.json</c>.</summary>
public sealed class AppSettings
{
    public const string FileName = "settings.json";

    public string ServerUrl { get; set; } = DefaultServerUrl;
    public string TeamKey { get; set; } = DefaultTeamKey;
    public string DisplayName { get; set; } = "";
    public bool SoundOn { get; set; } = true;

    /// <summary>Stummgeschaltete Buddies (User-Ids); der Server speichert das ebenfalls, hier nur für die Menüanzeige.</summary>
    public List<string> MutedBuddies { get; set; } = [];

    /// <summary>Eigenes Avatar-Rezept (Kopie des Server-Stands, für Offline-Anzeige); null = noch keins gebaut.</summary>
    public AvatarRecipe? Avatar { get; set; }

    public static string DefaultServerUrl { get; } =
        typeof(AppSettings).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "DefaultServerUrl")?.Value is { Length: > 0 } url ? url : "http://localhost:5080";

#if DEBUG
    public const string DefaultTeamKey = "dev-team-key";
#else
    public const string DefaultTeamKey = "";
#endif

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
        if (string.IsNullOrWhiteSpace(settings.ServerUrl)) settings.ServerUrl = DefaultServerUrl;
        return settings;
    }

    public void Save(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions(CoffeeBuddyJson.Options) { WriteIndented = true });
        File.WriteAllText(PathFor(dataDir), json);
    }
}
