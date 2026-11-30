using System.Windows;
using System.Windows.Controls;
using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Client.Updates;

/// <summary>Zeigt „Update bereit – Neustart“, sobald ein Update heruntergeladen ist.</summary>
public sealed class UpdateMenu(UpdateService updates) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Exit - 1;

    public IEnumerable<FrameworkElement> CreateItems()
    {
        if (updates.ReadyVersion is null) yield break;
        var item = new MenuItem { Header = $"Update {updates.ReadyVersion} bereit – Neustart" };
        item.Click += (_, _) => updates.ApplyAndRestart();
        yield return item;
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
