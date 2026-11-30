using System.Windows;
using H.NotifyIcon;

namespace CoffeeBuddy.Client.Tray;

/// <summary>Kurze Meldung als Benachrichtigung am Tray-Icon (Windows-Toast). Von jedem Thread aus aufrufbar.</summary>
public interface ITrayNotifier
{
    void Notify(string title, string message);
}

/// <summary>Zeigt Meldungen am Icon, das <see cref="TrayIconService"/> anhängt; vorher gehen sie verloren.</summary>
public sealed class TrayNotifier : ITrayNotifier
{
    /// <summary>Nur auf dem UI-Thread setzen.</summary>
    public TaskbarIcon? Icon { get; set; }

    public void Notify(string title, string message) =>
        Application.Current?.Dispatcher.BeginInvoke(() => Icon?.ShowNotification(title, message));
}
