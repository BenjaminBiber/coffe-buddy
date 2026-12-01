using System.Diagnostics;
using System.Windows;

namespace CoffeeBuddy.Client;

/// <summary>
/// Neustart nach einem Raum-Wechsel: alles (Verbindung, offene Anfragen, Buddy-Liste) hängt am Raum, ein frischer
/// Prozess ist da am einfachsten und sichersten. Die neue Instanz wartet, bis die alte ihren Mutex freigibt.
/// </summary>
public static class AppRestart
{
    /// <summary>Kennzeichnet die neu gestartete Instanz; nur sie wartet auf das Ende der alten.</summary>
    public const string Flag = "--restart";

    private static readonly TimeSpan WaitForExit = TimeSpan.FromSeconds(15);

    public static void Restart()
    {
        if (Environment.ProcessPath is not { } exe)
            return;
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        foreach (var arg in Environment.GetCommandLineArgs().Skip(1).Where(a => !string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase)))
            start.ArgumentList.Add(arg);
        start.ArgumentList.Add(Flag);
        Process.Start(start);
        Application.Current.Shutdown();
    }

    /// <returns>true, wenn die vorige Instanz innerhalb der Wartezeit beendet wurde und der Mutex jetzt uns gehört.</returns>
    public static bool WaitForPreviousInstance(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(WaitForExit);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }
}
