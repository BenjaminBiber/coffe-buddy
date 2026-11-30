using Microsoft.Win32;

namespace CoffeeBuddy.Client.Updates;

/// <summary>Autostart über <c>HKCU\…\Run\CoffeeBuddy</c>; gesetzt bei Installation, entfernt bei Deinstallation.</summary>
public static class Autostart
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "CoffeeBuddy";

    /// <summary>
    /// Velopack legt eine Stub-Exe eine Ebene über <c>current\</c> ab, die immer die aktuelle Version startet.
    /// </summary>
    public static string StubExePath()
    {
        var appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var root = Path.GetDirectoryName(appDir) ?? appDir;
        var exeName = Path.GetFileName(Environment.ProcessPath) ?? "CoffeeBuddy.Client.exe";
        return Path.Combine(root, exeName);
    }

    public static void Enable(string exePath, string runKeyPath = RunKeyPath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(runKeyPath);
        key.SetValue(ValueName, $"\"{exePath}\"");
    }

    public static void Disable(string runKeyPath = RunKeyPath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    public static string? Read(string runKeyPath = RunKeyPath)
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKeyPath);
        return key?.GetValue(ValueName) as string;
    }
}
