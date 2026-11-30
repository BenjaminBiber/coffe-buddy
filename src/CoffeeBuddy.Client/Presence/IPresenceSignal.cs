namespace CoffeeBuddy.Client.Presence;

/// <summary>Lokale Quelle, die anzeigt, ob der Nutzer gerade beschäftigt ist (Mikrofon, Kamera, Präsentation …).</summary>
public interface IPresenceSignal
{
    string Name { get; }

    /// <summary>Wird alle paar Sekunden vom <see cref="PresenceMonitor"/> abgefragt; darf nicht werfen.</summary>
    bool IsActive();
}

/// <summary>Von Hand schaltbares Signal (Debug-Menü „Beschäftigt simulieren“).</summary>
public sealed class SimulatedSignal : IPresenceSignal
{
    public string Name => "Simuliert";
    public bool Active { get; set; }
    public bool IsActive() => Active;
}
