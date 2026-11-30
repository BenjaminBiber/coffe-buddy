using System.Runtime.InteropServices;

namespace CoffeeBuddy.Client.Presence;

/// <summary>
/// Präsentationsmodus, Vollbild (D3D), „beschäftigt“ und Ruhezeit laut <c>SHQueryUserNotificationState</c>.
/// Ruhezeit (QUNS_QUIET_TIME) ist der Best-effort-Ersatz für Windows „Nicht stören“ (siehe docs/presence-spike.md).
/// </summary>
public sealed partial class NotificationStateSignal : IPresenceSignal
{
    public string Name => "Präsentation/Vollbild";

    public bool IsActive()
    {
        try { return SHQueryUserNotificationState(out var state) == 0 && IsBusyState(state); }
        catch (Exception) { return false; }
    }

    // QUERY_USER_NOTIFICATION_STATE
    internal const int QunsBusy = 2, QunsRunningD3DFullScreen = 3, QunsPresentationMode = 4, QunsAcceptsNotifications = 5, QunsQuietTime = 6;

    internal static bool IsBusyState(int state) =>
        state is QunsBusy or QunsRunningD3DFullScreen or QunsPresentationMode or QunsQuietTime;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
