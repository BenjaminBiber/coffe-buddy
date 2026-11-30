using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoffeeBuddy.Shared;

/// <summary>Gemeinsame JSON-Einstellungen (camelCase, Enums als String) – auch für SignalR (AddJsonProtocol).</summary>
public static class CoffeeBuddyJson
{
    public static JsonSerializerOptions Options { get; } = Configure(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    /// <summary>Überträgt die Einstellungen auf vorhandene Optionen, z. B. die von SignalR.</summary>
    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
