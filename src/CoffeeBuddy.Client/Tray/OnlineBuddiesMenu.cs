using System.Windows;
using System.Windows.Controls;

namespace CoffeeBuddy.Client.Tray;

/// <summary>Verbindungszustand und Liste der Buddies, die gerade online sind.</summary>
public sealed class OnlineBuddiesMenu(BuddyConnection connection, BuddyDirectory directory) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Buddies;

    public IEnumerable<FrameworkElement> CreateItems()
    {
        if (connection.Status != ConnectionStatus.Connected)
        {
            yield return Info(connection.Status == ConnectionStatus.Connecting ? "Verbinde mit Server …" : "Keine Verbindung zum Server");
            yield break;
        }

        var online = directory.Buddies
            .Where(b => b.Online && b.UserId != connection.Me.UserId)
            .OrderBy(b => b.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        yield return Info(online.Count == 0 ? "Niemand sonst online" : $"Online ({online.Count})");
        foreach (var buddy in online)
            yield return new MenuItem { Header = buddy.DisplayName, ToolTip = buddy.UserId };
    }

    private static MenuItem Info(string text) => new() { Header = text, IsEnabled = false };
}
