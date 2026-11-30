using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Client.Requests;

public static class RequestsServiceCollectionExtensions
{
    /// <summary>Anfragen senden, empfangen und beantworten: Stores, Benachrichtigungen, Panel und Tray-Menüs.</summary>
    public static IServiceCollection AddRequests(this IServiceCollection services) => services
        .AddSingleton<TrayNotifier>()
        .AddSingleton<ITrayNotifier>(sp => sp.GetRequiredService<TrayNotifier>())
        .AddSingleton<RequestTypeCatalog>()
        .AddSingleton<OutgoingRequestStore>()
        .AddSingleton<IncomingRequestStore>()
        .AddSingleton<MuteList>()
        .AddSingleton<UserActions>()
        .AddSingleton<TrayNotificationPresenter>()
        .AddSingleton<IIncomingRequestPresenter>(sp => sp.GetRequiredService<TrayNotificationPresenter>())
        .AddSingleton<IReminderPresenter, TrayReminderPresenter>()
        .AddSingleton<RequestNotifications>()
        .AddSingleton<ResponsePanelViewModel>()
        .AddSingleton<ResponsePanelController>()
        .AddSingleton<ITrayMenuContributor, OpenRequestsMenu>()
        .AddSingleton<ITrayMenuContributor, SendRequestMenu>()
        .AddSingleton<ITrayMenuContributor, ShowPanelMenu>()
        .AddSingleton<Messages.MessageSender>()
        .AddSingleton<Messages.MessageComposer>()
        .AddSingleton<Messages.IMessagePresenter, Messages.TrayMessagePresenter>()
        .AddSingleton<Messages.MessageNotifications>()
        .AddSingleton<ITrayMenuContributor, Messages.SendMessageMenu>();

    /// <summary>Erzeugt die Dienste, die nur über Server-Ereignisse leben, vor dem Verbindungsaufbau.</summary>
    public static void StartRequests(this IServiceProvider services)
    {
        services.GetRequiredService<RequestTypeCatalog>();
        services.GetRequiredService<RequestNotifications>();
        services.GetRequiredService<ResponsePanelController>();
        services.GetRequiredService<Messages.MessageNotifications>();
    }
}
