using System.Windows;
using System.Windows.Controls;

namespace CoffeeBuddy.Client.Tray;

public sealed class ExitMenu : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Exit;

    public IEnumerable<FrameworkElement> CreateItems()
    {
        var exit = new MenuItem { Header = "Beenden" };
        exit.Click += (_, _) => Application.Current.Shutdown();
        yield return exit;
    }
}
