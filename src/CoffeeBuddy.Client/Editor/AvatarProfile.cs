using CoffeeBuddy.Shared;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Editor;

/// <summary>Eigenes Avatar-Rezept: lokale Kopie in <see cref="AppSettings.Avatar"/>, Server-Stand über <see cref="BuddyDirectory"/>.</summary>
public sealed class AvatarProfile(IBuddyConnection connection, AppSettings settings, CommandLine cli, BuddyDirectory directory,
    ILogger<AvatarProfile> logger)
{
    private readonly Lock _lock = new();

    /// <summary>Lokale Kopie; null, solange noch keins gebaut wurde.</summary>
    public AvatarRecipe? Local
    {
        get { lock (_lock) return settings.Avatar; }
    }

    /// <summary>Rezept vom Server laut letzter Buddy-Liste oder null.</summary>
    public AvatarRecipe? OnServer => Mine(directory.Buddies)?.Avatar;

    internal BuddyInfo? Mine(IReadOnlyList<BuddyInfo> buddies) =>
        buddies.FirstOrDefault(b => string.Equals(b.UserId, connection.Me.UserId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Startrezept für den Editor: lokal, sonst vom Server, sonst Standard mit dem Anzeigenamen.</summary>
    public AvatarRecipe Current() => Local ?? OnServer ?? new AvatarRecipe { Name = DisplayName };

    private string DisplayName
    {
        get { lock (_lock) return string.IsNullOrWhiteSpace(settings.DisplayName) ? cli.UserId : settings.DisplayName; }
    }

    /// <summary>
    /// Speichert lokal (settings.json) und schickt das Rezept an den Server; der Name wird Anzeigename.
    /// </summary>
    /// <returns>false, wenn der Server nicht erreichbar war (lokal ist es trotzdem gespeichert).</returns>
    public async Task<bool> SaveAsync(AvatarRecipe recipe)
    {
        var name = string.IsNullOrWhiteSpace(recipe.Name) ? DisplayName : recipe.Name.Trim();
        var clean = (recipe with { Name = name }).Sanitize();
        lock (_lock)
        {
            settings.Avatar = clean;
            settings.DisplayName = name;
            settings.Save(cli.DataDir);
        }

        try
        {
            await connection.SaveAvatarAsync(clean);
            await connection.SetDisplayNameAsync(name);
            logger.LogInformation("Avatar gespeichert ({Name})", name);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Avatar nur lokal gespeichert");
            return false;
        }
    }

    /// <summary>Freigeschaltete Premium-Optionen laut Server; leer, wenn er nicht erreichbar ist.</summary>
    public async Task<IReadOnlyList<string>> GetUnlocksAsync()
    {
        try { return await connection.GetUnlocksAsync(); }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Freischaltungen nicht geladen");
            return [];
        }
    }

    /// <summary>Löst einen Freischalt-Code ein; null, wenn der Server nicht erreichbar war.</summary>
    public async Task<RedeemResult?> RedeemAsync(string code)
    {
        try
        {
            var result = await connection.RedeemUnlockCodeAsync(code.Trim());
            logger.LogInformation("Freischalt-Code eingelöst: {Status} {Item}", result.Status, result.Item);
            return result;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Freischalt-Code nicht eingelöst");
            return null;
        }
    }

    /// <summary>Übernimmt den Server-Stand als lokale Kopie.</summary>
    internal void StoreLocal(AvatarRecipe recipe)
    {
        lock (_lock)
        {
            settings.Avatar = recipe;
            settings.Save(cli.DataDir);
        }
    }
}
