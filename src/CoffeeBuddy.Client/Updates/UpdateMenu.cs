using System.Windows;
using System.Windows.Controls;
using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Client.Updates;

/// <summary>
/// „Nach Updates suchen“ unter „Einstellungen“ (prüft sofort und installiert direkt) bzw. „Update bereit – Neustart“
/// direkt über „Beenden“, sobald ein Update im Hintergrund heruntergeladen wurde.
/// </summary>
public sealed class UpdateMenu(UpdateService updates) : ITrayMenuContributor
{
    public int Order => updates.ReadyVersion is null ? TrayMenuOrder.Updates : TrayMenuOrder.UpdateReady;

    public IEnumerable<FrameworkElement> CreateItems()
    {
        if (updates.ReadyVersion is not null)
        {
            var ready = new MenuItem { Header = $"Update {updates.ReadyVersion} bereit – Neustart" };
            ready.Click += (_, _) => updates.ApplyAndRestart();
            yield return ready;
            yield break;
        }

        var check = updates.IsCheckingManually
            ? new MenuItem { Header = "Suche nach Updates …", IsEnabled = false }
            : new MenuItem { Header = "Nach Updates suchen" };
        check.Click += async (_, _) => await updates.CheckNowAndInstallAsync();
        yield return check;
    }
}

public static class UpdatesServiceCollectionExtensions
{
    public static IServiceCollection AddUpdates(this IServiceCollection services)
    {
        services.AddSingleton<IUpdateSource, VelopackUpdateSource>();
        services.AddSingleton<UpdateService>();
        services.AddHostedService(sp => sp.GetRequiredService<UpdateService>());
        services.AddSingleton<ITrayMenuContributor, UpdateMenu>();
        return services;
    }
}
