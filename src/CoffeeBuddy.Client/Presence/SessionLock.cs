using Microsoft.Win32;

namespace CoffeeBuddy.Client.Presence;

/// <summary>Ob der PC gerade gesperrt ist (bzw. die Sitzung getrennt); dann gilt man als abwesend.</summary>
public interface ISessionLock
{
    bool IsLocked { get; }

    /// <summary>Gesperrt/entsperrt; kann auf einem beliebigen Thread kommen.</summary>
    event Action<bool>? Changed;
}

/// <summary>Von Hand schaltbar (Tests, Debug-Menü).</summary>
public sealed class SimulatedSessionLock : ISessionLock
{
    private bool _locked;

    public bool IsLocked
    {
        get => _locked;
        set
        {
            if (_locked == value) return;
            _locked = value;
            Changed?.Invoke(value);
        }
    }

    public event Action<bool>? Changed;
}

/// <summary>
/// Sperren/Entsperren über <see cref="SystemEvents.SessionSwitch"/>. Getrennte Konsolen- oder Remote-Sitzungen
/// zählen wie gesperrt. Beim Start gilt der PC als entsperrt (die App startet in einer aktiven Sitzung).
/// </summary>
public sealed class WindowsSessionLock : ISessionLock, IDisposable
{
    private volatile bool _locked;

    public WindowsSessionLock() => SystemEvents.SessionSwitch += OnSessionSwitch;

    public bool IsLocked => _locked;

    public event Action<bool>? Changed;

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        bool? locked = e.Reason switch
        {
            SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect
                or SessionSwitchReason.SessionLogoff => true,
            SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect
                or SessionSwitchReason.SessionLogon => false,
            _ => null,
        };
        if (locked is not { } value || value == _locked) return;
        _locked = value;
        Changed?.Invoke(value);
    }

    public void Dispose() => SystemEvents.SessionSwitch -= OnSessionSwitch;
}
