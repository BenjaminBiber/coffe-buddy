using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Sources;

namespace CoffeeBuddy.Client.Updates;

/// <summary>Abstraktion über den Velopack-<see cref="UpdateManager"/>, damit die Ablauflogik testbar bleibt.</summary>
public interface IUpdateSource
{
    bool IsInstalled { get; }

    /// <summary>Prüft, lädt herunter und liefert die bereitliegende Version oder null.</summary>
    Task<string?> DownloadAvailableUpdateAsync(CancellationToken ct);

    void ApplyAndRestart();
}

public sealed class VelopackUpdateSource : IUpdateSource
{
    public const string RepoUrl = "https://github.com/BenjaminBiber/coffe-buddy";

    private readonly UpdateManager _manager = new(new GithubSource(RepoUrl, null, false));
    private UpdateInfo? _ready;

    public bool IsInstalled => _manager.IsInstalled;

    public async Task<string?> DownloadAvailableUpdateAsync(CancellationToken ct)
    {
        var info = await _manager.CheckForUpdatesAsync();
        if (info is null) return null;
        await _manager.DownloadUpdatesAsync(info, cancelToken: ct);
        _ready = info;
        return info.TargetFullRelease.Version.ToString();
    }

    public void ApplyAndRestart()
    {
        if (_ready is not null) _manager.ApplyUpdatesAndRestart(_ready.TargetFullRelease);
    }
}

/// <summary>
/// Prüft beim Start und alle 6 Stunden auf Updates. Heruntergeladene Updates werden beim nächsten
/// Neustart angewendet oder sofort über den Tray-Eintrag „Update bereit – Neustart“. Fehler werden nur geloggt.
/// </summary>
public sealed class UpdateService(IUpdateSource source, TimeProvider time, ITrayNotifier notifier, ILogger<UpdateService> logger)
    : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    public string? ReadyVersion { get; private set; }

    public void ApplyAndRestart() => source.ApplyAndRestart();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!source.IsInstalled)
        {
            logger.LogDebug("Nicht über Velopack installiert – Update-Prüfung übersprungen");
            return;
        }

        do
        {
            await CheckOnceAsync(stoppingToken);
            if (ReadyVersion is not null) return;
        }
        while (await WaitAsync(stoppingToken));
    }

    internal async Task CheckOnceAsync(CancellationToken ct)
    {
        try
        {
            var version = await source.DownloadAvailableUpdateAsync(ct);
            if (version is null) return;
            ReadyVersion = version;
            logger.LogInformation("Update {Version} heruntergeladen", version);
            notifier.Notify("Coffee Buddy", $"Update {version} bereit – wird beim nächsten Neustart installiert.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Update-Prüfung fehlgeschlagen");
        }
    }

    private async Task<bool> WaitAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(Interval, time, ct);
            return true;
        }
        catch (OperationCanceledException) { return false; }
    }
}
