using System.Text.Json;
using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CoffeeBuddy.Server;

/// <summary>GIF-Suche für den Nachrichten-Dialog.</summary>
public interface IGifSearch
{
    /// <param name="query">Leer = gerade beliebte GIFs.</param>
    Task<IReadOnlyList<GifInfo>> Search(string query, CancellationToken ct = default);
}

/// <summary>
/// Sucht bei Giphy (Key bleibt auf dem Server). Ergebnisse werden kurz zwischengespeichert, weil Giphy-Keys
/// pro Stunde nur begrenzt viele Aufrufe erlauben. Ohne <see cref="CoffeeBuddyOptions.GiphyApiKey"/> sind GIFs aus.
/// </summary>
public sealed class GiphyGifSearch(HttpClient http, IMemoryCache cache, IOptions<CoffeeBuddyOptions> options, ILogger<GiphyGifSearch> logger) : IGifSearch
{
    public const int Limit = 24;
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(15);

    public async Task<IReadOnlyList<GifInfo>> Search(string query, CancellationToken ct = default)
    {
        var key = options.Value.GiphyApiKey;
        if (string.IsNullOrWhiteSpace(key))
            throw new HubException("GIFs sind auf diesem Server nicht eingerichtet");
        var q = (query ?? "").Trim();
        if (q.Length > Gifs.MaxQueryLength) q = q[..Gifs.MaxQueryLength];

        var cacheKey = "gifs:" + q.ToLowerInvariant();
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<GifInfo>? cached) && cached is not null) return cached;

        var url = q.Length == 0
            ? $"https://api.giphy.com/v1/gifs/trending?api_key={Uri.EscapeDataString(key)}&limit={Limit}&rating=g"
            : $"https://api.giphy.com/v1/gifs/search?api_key={Uri.EscapeDataString(key)}&q={Uri.EscapeDataString(q)}&limit={Limit}&rating=g&lang=de";
        try
        {
            using var response = await http.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var result = Parse(await JsonDocument.ParseAsync(stream, cancellationToken: ct));
            cache.Set(cacheKey, result, CacheFor);
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Giphy-Suche fehlgeschlagen");
            throw new HubException("Die GIF-Suche hat gerade nicht geklappt");
        }
    }

    /// <summary>Antwort von Giphy (<c>data[].id</c>, <c>data[].title</c>); ungültige Ids fallen weg.</summary>
    public static IReadOnlyList<GifInfo> Parse(JsonDocument doc)
    {
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
        var gifs = new List<GifInfo>();
        foreach (var item in data.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString() : null;
            if (!Gifs.IsValidId(id)) continue;
            var title = item.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
            gifs.Add(new GifInfo(id!, title));
        }
        return gifs;
    }
}
