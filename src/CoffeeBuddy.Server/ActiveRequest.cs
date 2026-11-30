using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Laufende Anfrage im Speicher. Zugriff nur unter dem Lock des <see cref="RequestService"/>.</summary>
public sealed class ActiveRequest(BuddyRequest dto)
{
    public BuddyRequest Dto { get; } = dto;
    public Guid Id => Dto.Id;
    public string From => Dto.FromUserId;
    public Dictionary<string, RecipientEntry> Recipients { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Abgelaufen oder zurückgezogen; bleibt nur noch für Später-Verabredungen im Speicher.</summary>
    public bool Closed { get; set; }
    public bool CleanupScheduled { get; set; }
}

/// <summary>Stumm sieht der Absender als <see cref="DeliveryState.Delivered"/>.</summary>
public enum RecipientState { Delivered, Buffered, Muted, Away }

public sealed class RecipientEntry(string userId)
{
    public string UserId { get; } = userId;
    public RecipientState State { get; set; }
    public BuddyResponse? Response { get; set; }

    /// <summary>Absender hat das „Später“ bestätigt; Erinnerung ist geplant.</summary>
    public bool Confirmed { get; set; }

    public DateTimeOffset? LaterAt =>
        Response is { Kind: ResponseKind.Later, LaterMinutes: { } minutes } r ? r.At.AddMinutes(minutes) : null;
}
