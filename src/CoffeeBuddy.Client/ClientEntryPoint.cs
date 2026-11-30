using CoffeeBuddy.Client.Updates;
using Velopack;

namespace CoffeeBuddy.Client;

/// <summary>
/// Eigener Einstiegspunkt: Velopack muss vor WPF laufen, weil es bei Installation, Update und
/// Deinstallation die App mit Hook-Argumenten startet und danach sofort beendet.
/// </summary>
public static class ClientEntryPoint
{
    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build()
            .OnAfterInstallFastCallback(_ => Autostart.Enable(Autostart.StubExePath()))
            .OnAfterUpdateFastCallback(_ => Autostart.Enable(Autostart.StubExePath()))
            .OnBeforeUninstallFastCallback(_ => Autostart.Disable())
            .Run();

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
