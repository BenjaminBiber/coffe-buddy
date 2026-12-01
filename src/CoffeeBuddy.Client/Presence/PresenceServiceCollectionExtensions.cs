using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Client.Presence;

public static class PresenceServiceCollectionExtensions
{
    /// <summary>Meeting-Erkennung, manueller Status und Tray-Menü „Status“.</summary>
    public static IServiceCollection AddPresence(this IServiceCollection services)
    {
        services
            .AddSingleton<IRegistryReader, CurrentUserRegistryReader>()
            .AddSingleton<IPresenceSignal>(sp => new ConsentStoreSignal("microphone", sp.GetRequiredService<IRegistryReader>()))
            .AddSingleton<IPresenceSignal>(sp => new ConsentStoreSignal("webcam", sp.GetRequiredService<IRegistryReader>()))
            .AddSingleton<IPresenceSignal, NotificationStateSignal>()
            .AddSingleton<SimulatedSignal>()
            .AddSingleton<IPresenceSignal>(sp => sp.GetRequiredService<SimulatedSignal>())
            .AddSingleton<ISessionLock, WindowsSessionLock>()
            .AddSingleton<PresenceMonitor>()
            .AddSingleton<ITrayMenuContributor, StatusMenu>();
#if DEBUG
        services.AddSingleton<ITrayMenuContributor, PresenceDebugMenu>();
#endif
        return services;
    }

    /// <summary>Vor dem Verbindungsaufbau erzeugen, damit der Status nach dem Anmelden gesendet wird.</summary>
    public static void StartPresence(this IServiceProvider services) =>
        services.GetRequiredService<PresenceMonitor>().Start();
}
