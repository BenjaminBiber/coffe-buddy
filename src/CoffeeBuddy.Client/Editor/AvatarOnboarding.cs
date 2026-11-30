using CoffeeBuddy.Shared;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Editor;

/// <summary>Öffnet den Avatar-Editor (UI-Thread egal; die Umsetzung marshallt selbst).</summary>
public interface IAvatarEditorOpener
{
    void Open(string? greeting = null);
}

/// <summary>
/// Prüft jede Buddy-Liste mit dem eigenen Eintrag: ohne Avatar auf dem Server und ohne lokales Rezept öffnet sich
/// (einmal je Programmstart) der Editor mit Begrüßung; gibt es nur lokal eins (z. B. offline gespeichert), wird es hochgeladen;
/// gibt es nur eins auf dem Server, wird es lokal gemerkt.
/// </summary>
public sealed class AvatarOnboarding : IDisposable
{
    public const string Greeting = "Willkommen bei Coffee Buddy! Bau dir deinen Avatar – so sehen dich die anderen, wenn du sie auf einen Kaffee einlädst.";

    private readonly IBuddyConnection _connection;
    private readonly AvatarProfile _profile;
    private readonly IAvatarEditorOpener _opener;
    private readonly ILogger<AvatarOnboarding> _logger;
    private int _opened;
    private int _uploading;

    public AvatarOnboarding(IBuddyConnection connection, AvatarProfile profile, IAvatarEditorOpener opener, ILogger<AvatarOnboarding> logger)
    {
        _connection = connection;
        _profile = profile;
        _opener = opener;
        _logger = logger;
        connection.BuddiesChanged += OnBuddiesChanged;
    }

    private void OnBuddiesChanged(IReadOnlyList<BuddyInfo> buddies)
    {
        if (_profile.Mine(buddies) is not { } me) return;

        if (me.Avatar is { } onServer)
        {
            if (_profile.Local is null) _profile.StoreLocal(onServer);
        }
        else if (_profile.Local is { } local)
        {
            // Auch nach späterem Wiederverbinden: offline Gespeichertes nachreichen.
            if (Interlocked.Exchange(ref _uploading, 1) == 0) _ = UploadAsync(local);
        }
        else if (Interlocked.Exchange(ref _opened, 1) == 0)
        {
            _logger.LogInformation("Kein Avatar vorhanden – öffne den Editor");
            _opener.Open(Greeting);
        }
    }

    private async Task UploadAsync(AvatarRecipe local)
    {
        try { await _connection.SaveAvatarAsync(local); }
        catch (Exception ex) { _logger.LogWarning(ex, "Lokales Rezept nicht hochgeladen"); }
        finally { Volatile.Write(ref _uploading, 0); }
    }

    public void Dispose() => _connection.BuddiesChanged -= OnBuddiesChanged;
}
