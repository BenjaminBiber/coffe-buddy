using Microsoft.Win32;

namespace CoffeeBuddy.Client.Presence;

/// <summary>Lesezugriff auf HKEY_CURRENT_USER; in Tests durch Beispieldaten ersetzt.</summary>
public interface IRegistryReader
{
    IReadOnlyList<string> SubKeyNames(string path);
    object? GetValue(string path, string name);
}

public sealed class CurrentUserRegistryReader : IRegistryReader
{
    public IReadOnlyList<string> SubKeyNames(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetSubKeyNames() ?? [];
    }

    public object? GetValue(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue(name);
    }
}

/// <summary>
/// Mikrofon bzw. Kamera in Benutzung: Windows trägt je App unter
/// <c>CapabilityAccessManager\ConsentStore\&lt;cap&gt;</c> (und <c>NonPackaged\*</c> für klassische Programme)
/// <c>LastUsedTimeStart</c>/<c>LastUsedTimeStop</c> ein; Stop == 0 heißt „läuft gerade“.
/// </summary>
public sealed class ConsentStoreSignal(string capability, IRegistryReader registry) : IPresenceSignal
{
    private const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    public string Name => capability;

    public bool IsActive()
    {
        try
        {
            var basePath = Root + capability;
            foreach (var app in registry.SubKeyNames(basePath))
            {
                var path = basePath + "\\" + app;
                if (app == "NonPackaged")
                {
                    if (registry.SubKeyNames(path).Any(exe => InUse(path + "\\" + exe))) return true;
                }
                else if (InUse(path)) return true;
            }
            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool InUse(string path) =>
        ToLong(registry.GetValue(path, "LastUsedTimeStart")) > 0 && ToLong(registry.GetValue(path, "LastUsedTimeStop")) == 0;

    private static long ToLong(object? value) => value switch
    {
        long l => l,
        int i => i,
        _ => -1,
    };
}
