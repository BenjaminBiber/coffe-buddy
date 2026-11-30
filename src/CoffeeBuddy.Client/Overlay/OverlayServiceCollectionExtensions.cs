using CoffeeBuddy.Client.Requests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CoffeeBuddy.Client.Overlay;

public static class OverlayServiceCollectionExtensions
{
    /// <summary>Avatar-Overlay statt Tray-Benachrichtigung für eingehende Anfragen (nach <c>AddRequests</c> aufrufen).</summary>
    public static IServiceCollection AddOverlay(this IServiceCollection services)
    {
        services.AddSingleton<Sound.SoundService>();
        services.AddSingleton<Tray.ITrayMenuContributor, Sound.SoundMenu>();
        services.AddSingleton<OverlayRequestPresenter>();
        services.Replace(ServiceDescriptor.Singleton<IIncomingRequestPresenter>(sp => sp.GetRequiredService<OverlayRequestPresenter>()));
#if DEBUG
        services.AddSingleton<Tray.ITrayMenuContributor, OverlayDebugMenu>();
#endif
        return services;
    }
}
