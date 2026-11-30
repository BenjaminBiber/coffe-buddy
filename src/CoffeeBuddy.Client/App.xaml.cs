using System.Diagnostics;
using System.Windows;

namespace CoffeeBuddy.Client;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Trace.WriteLine("Coffee Buddy Client gestartet.");
#if DEBUG
        if (e.Args.Contains("--gallery"))
        {
            var gallery = new AnimationGalleryWindow();
            gallery.Closed += (_, _) => Shutdown();
            gallery.Show();
        }
#endif
    }
}
