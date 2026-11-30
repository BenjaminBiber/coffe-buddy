#if DEBUG
using System.Windows;
using System.Windows.Controls;

namespace CoffeeBuddy.Client.Tray;

/// <summary>Nur im Debug-Build: Server anpingen, Animations-Galerie.</summary>
public sealed class DebugMenu(BuddyConnection connection) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Debug;

    public IEnumerable<FrameworkElement> CreateItems()
    {
        var debug = new MenuItem { Header = "Debug" };

        var ping = new MenuItem { Header = "Server anpingen" };
        ping.Click += async (_, _) =>
        {
            string text;
            try { text = await connection.PingAsync(); }
            catch (Exception ex) { text = $"Fehler: {ex.Message}"; }
            MessageBox.Show(text, "Server anpingen");
        };
        debug.Items.Add(ping);

        var gallery = new MenuItem { Header = "Animations-Galerie" };
        gallery.Click += (_, _) => new AnimationGalleryWindow().Show();
        debug.Items.Add(gallery);

        yield return debug;
    }
}
#endif
