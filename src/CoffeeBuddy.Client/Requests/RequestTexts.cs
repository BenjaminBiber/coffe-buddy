using System.Globalization;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Sichtbare Texte rund um Anfragen (Restzeiten, Uhrzeiten, Fehlermeldungen).</summary>
public static class RequestTexts
{
    /// <summary>„3:12“ – Minuten und Sekunden, angefangene Sekunden aufgerundet, nie negativ.</summary>
    public static string Remaining(TimeSpan remaining)
    {
        var seconds = Math.Max(0, (long)Math.Ceiling(remaining.TotalSeconds));
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>„14:35“ in der lokalen Zeitzone des <paramref name="time"/>.</summary>
    public static string ClockTime(DateTimeOffset at, TimeProvider time) =>
        TimeZoneInfo.ConvertTime(at, time.LocalTimeZone).ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Cooldown(TimeSpan remaining) => $"Noch {Remaining(remaining)} Min. bis zur nächsten Anfrage";

    /// <summary>„Jetzt Kaffee mit Lisa!“</summary>
    public static string Reminder(string typeLabel, string name) => $"Jetzt {typeLabel} mit {name}!";

    /// <summary>Blase beim Absender: „Bob kommt mit!“, „Bob kann nicht“, „Bob: später (10 Min.)“.</summary>
    public static string Reaction(string name, Shared.ResponseKind kind, int? laterMinutes) => kind switch
    {
        Shared.ResponseKind.Accept => $"{name} kommt mit!",
        Shared.ResponseKind.Decline => $"{name} kann nicht",
        _ => laterMinutes is { } m ? $"{name}: später ({m} Min.)" : $"{name}: später",
    };

    /// <summary>Meldung einer HubException ohne den technischen Vorspann von SignalR.</summary>
    public static string Error(Exception ex)
    {
        const string marker = "HubException: ";
        var i = ex.Message.IndexOf(marker, StringComparison.Ordinal);
        return i >= 0 ? ex.Message[(i + marker.Length)..] : ex.Message;
    }
}
