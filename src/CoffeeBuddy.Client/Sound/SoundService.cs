using System.Collections.Concurrent;
using System.Media;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Sound;

/// <summary>Spielt die 8-Bit-Klänge, sofern „Sound“ an ist; Erinnerungen bekommen ein Pling.</summary>
public sealed class SoundService
{
    private readonly AppSettings _settings;
    private readonly CommandLine _cli;
    private readonly ILogger<SoundService> _logger;
    private readonly ConcurrentDictionary<Jingle, byte[]> _cache = new();

    public SoundService(AppSettings settings, CommandLine cli, IBuddyConnection connection, ILogger<SoundService> logger)
    {
        _settings = settings;
        _cli = cli;
        _logger = logger;
        connection.Reminder += (_, _, _) => Play(Jingle.Ping);
    }

    public bool Enabled => _settings.SoundOn;

    public void Toggle()
    {
        _settings.SoundOn = !_settings.SoundOn;
        _settings.Save(_cli.DataDir);
    }

    /// <summary>Nicht blockierend (SoundPlayer.Play spielt asynchron).</summary>
    public void Play(Jingle jingle)
    {
        if (!_settings.SoundOn) return;
        try
        {
            var wav = _cache.GetOrAdd(jingle, ChiptuneSynth.Wav);
            using var player = new SoundPlayer(new MemoryStream(wav));
            player.Play();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sound {Jingle} konnte nicht abgespielt werden", jingle);
        }
    }
}
