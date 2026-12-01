using System.Net.Http;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using CoffeeBuddy.Shared;
using XamlAnimatedGif;

namespace CoffeeBuddy.Client.Messages;

/// <summary>Lädt GIFs von Giphy (nur über <see cref="Gifs"/>-Adressen) und spielt sie animiert in einem <see cref="Image"/>.</summary>
public static class GifLoader
{
    /// <summary>Größere Dateien werden nicht geladen.</summary>
    public const int MaxBytes = 4 * 1024 * 1024;
    private const int CacheSize = 60;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly Dictionary<Uri, byte[]> Cache = [];
    private static readonly Queue<Uri> CacheOrder = new();

    /// <summary>Bytes des GIFs; null, wenn es nicht geladen werden konnte.</summary>
    public static async Task<byte[]?> LoadAsync(Uri url, CancellationToken ct = default)
    {
        lock (Cache)
            if (Cache.TryGetValue(url, out var cached)) return cached;
        try
        {
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > MaxBytes) return null;
                buffer.Write(chunk, 0, read);
            }
            var bytes = buffer.ToArray();
            lock (Cache)
            {
                if (Cache.TryAdd(url, bytes)) CacheOrder.Enqueue(url);
                while (CacheOrder.Count > CacheSize) Cache.Remove(CacheOrder.Dequeue());
            }
            return bytes;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return null;
        }
    }

    /// <summary>Lädt das GIF und spielt es endlos im Bild (UI-Thread). false = nicht geladen.</summary>
    public static async Task<bool> ShowAsync(Image image, Uri url, CancellationToken ct = default)
    {
        var bytes = await LoadAsync(url, ct);
        if (bytes is null || ct.IsCancellationRequested) return false;
        AnimationBehavior.SetRepeatBehavior(image, RepeatBehavior.Forever);
        AnimationBehavior.SetSourceStream(image, new MemoryStream(bytes, writable: false));
        return true;
    }
}
