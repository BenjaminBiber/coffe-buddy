using CoffeeBuddy.Client.Tray;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Führt Klick-Aktionen aus, die den Server aufrufen; Fehler werden geloggt und als Benachrichtigung gezeigt.</summary>
public sealed class UserActions(ITrayNotifier notifier, ILogger<UserActions> logger)
{
    public async Task RunAsync(string failureTitle, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{Title}", failureTitle);
            notifier.Notify(failureTitle, RequestTexts.Error(ex));
        }
    }
}
