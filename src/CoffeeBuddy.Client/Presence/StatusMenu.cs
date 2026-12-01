using System.Windows;
using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Presence;

/// <summary>Tray-Menü „Status“: aktueller Zustand und manuelle Auswahl.</summary>
public sealed class StatusMenu(PresenceMonitor monitor, TimeProvider time) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Buddies - 50;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes() =>
    [
        new MenuNode($"Status: {Describe(monitor.Current, monitor.IsAutomatic)}")
        {
            Children =
            [
                new MenuNode("Verfügbar") { Click = monitor.ClearManual },
                new MenuNode("Nicht stören")
                {
                    Children =
                    [
                        new MenuNode("30 Minuten") { Click = () => monitor.SetDoNotDisturb(TimeSpan.FromMinutes(30)) },
                        new MenuNode("1 Stunde") { Click = () => monitor.SetDoNotDisturb(TimeSpan.FromHours(1)) },
                        new MenuNode("2 Stunden") { Click = () => monitor.SetDoNotDisturb(TimeSpan.FromHours(2)) },
                        new MenuNode("Bis morgen") { Click = monitor.SetDoNotDisturbUntilTomorrow },
                    ],
                },
                new MenuNode("Heute nicht im Büro") { Click = monitor.SetAwayToday },
            ],
        },
    ];

    public string Describe(PresenceState state, bool automatic) => state.Kind switch
    {
        PresenceKind.Busy when automatic => "im Meeting (automatisch)",
        PresenceKind.Busy => "beschäftigt",
        PresenceKind.DoNotDisturb when state.Until is { } until => $"Nicht stören bis {Local(until)}",
        PresenceKind.DoNotDisturb => "Nicht stören",
        PresenceKind.Away when automatic => "abwesend (PC gesperrt)",
        PresenceKind.Away => "Heute nicht im Büro",
        _ => "Verfügbar",
    };

    private string Local(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, time.LocalTimeZone);
        var today = TimeZoneInfo.ConvertTime(time.GetUtcNow(), time.LocalTimeZone).Date;
        return local.Date == today ? local.ToString("HH:mm") : $"morgen {local:HH:mm}";
    }
}

#if DEBUG
/// <summary>Nur im Debug-Build: Mikrofon/Kamera-Signal vortäuschen.</summary>
public sealed class PresenceDebugMenu(SimulatedSignal simulated, PresenceMonitor monitor) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Debug + 1;

    public IEnumerable<FrameworkElement> CreateItems() =>
    [
        new MenuNode(simulated.Active ? "✓ Beschäftigt simulieren" : "Beschäftigt simulieren")
        {
            Click = () => { simulated.Active = !simulated.Active; monitor.Tick(); },
        }.ToWpf(),
    ];
}
#endif
