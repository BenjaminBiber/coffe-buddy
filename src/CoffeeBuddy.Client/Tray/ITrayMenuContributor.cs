using System.Windows;

namespace CoffeeBuddy.Client.Tray;

/// <summary>
/// Liefert Einträge für das Tray-Menü. Das Menü wird bei jedem Öffnen neu aus allen Contributors
/// (aufsteigend nach <see cref="Order"/>, getrennt durch Trennlinien) zusammengesetzt.
/// Jedes Feature registriert seinen eigenen Contributor per DI.
/// </summary>
public interface ITrayMenuContributor
{
    int Order { get; }

    /// <summary>Wird auf dem UI-Thread aufgerufen; liefert MenuItems oder Separators.</summary>
    IEnumerable<FrameworkElement> CreateItems();
}

/// <summary>Übliche Positionen.</summary>
public static class TrayMenuOrder
{
    public const int Buddies = 100;
    public const int OpenRequests = 200;
    public const int SendRequest = 300;
    public const int SendMessage = 350;
    public const int ResponsePanel = 400;
    public const int Features = 500;
    public const int Debug = 900;
    public const int Exit = 1000;
}
