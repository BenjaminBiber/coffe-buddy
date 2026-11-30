using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Server;

/// <summary>Einstellungen aus der Section <c>CoffeeBuddy</c>.</summary>
public class CoffeeBuddyOptions
{
    public const string Section = "CoffeeBuddy";

    /// <summary>Gemeinsamer Team-Schlüssel; ohne ihn startet der Server nicht.</summary>
    public string TeamKey { get; set; } = "";

    /// <summary>Konfigurierte Anfragetypen; leer = <see cref="RequestType.Defaults"/>
    /// (kein Vorbelegen, weil der Binder Listen ergänzt statt ersetzt).</summary>
    public List<RequestType> RequestTypes { get; set; } = [];

    public IReadOnlyList<RequestType> EffectiveRequestTypes =>
        RequestTypes.Count > 0 ? RequestTypes : RequestType.Defaults;

    public int CooldownMinutes { get; set; } = 5;
}
