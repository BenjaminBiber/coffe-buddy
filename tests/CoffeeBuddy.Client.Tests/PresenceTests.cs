using CoffeeBuddy.Client.Presence;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Client.Tests;

public sealed class PresenceTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly FakeBuddyConnection _connection = new();
    private readonly SimulatedSignal _signal = new();
    private readonly PresenceMonitor _monitor;

    public PresenceTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _monitor = new PresenceMonitor(_connection, _time, [_signal], NullLogger<PresenceMonitor>.Instance);
        _monitor.Start();
    }

    public void Dispose() => _monitor.Dispose();

    private void Advance(TimeSpan by) => _time.Advance(by);

    [Fact]
    public void Busy_immediately_free_only_after_60s_without_signal()
    {
        _signal.Active = true;
        Advance(PresenceMonitor.PollInterval);
        Assert.Equal(PresenceKind.Busy, _monitor.Current.Kind);
        Assert.Contains("SetPresence Busy ", _connection.Calls);

        _signal.Active = false;
        Advance(TimeSpan.FromSeconds(57));
        Assert.Equal(PresenceKind.Busy, _monitor.Current.Kind);

        // kurzes Wiederaufflackern setzt die 60 s zurück
        _signal.Active = true;
        Advance(PresenceMonitor.PollInterval);
        _signal.Active = false;
        Advance(TimeSpan.FromSeconds(57));
        Assert.Equal(PresenceKind.Busy, _monitor.Current.Kind);

        Advance(PresenceMonitor.PollInterval);
        Assert.Equal(PresenceKind.Free, _monitor.Current.Kind);
        Assert.Equal(["SetPresence Busy ", "SetPresence Free "], _connection.Calls);
    }

    [Fact]
    public void Locked_pc_is_away_immediately_and_back_on_unlock()
    {
        var sessionLock = new SimulatedSessionLock();
        var connection = new FakeBuddyConnection();
        using var monitor = new PresenceMonitor(connection, _time, [_signal], NullLogger<PresenceMonitor>.Instance, sessionLock);
        monitor.Start();

        sessionLock.IsLocked = true;
        Assert.Equal(new PresenceState(PresenceKind.Away, null), monitor.Current);
        Assert.True(monitor.IsAutomatic);
        Assert.Equal("abwesend (PC gesperrt)", new StatusMenu(monitor, _time).Describe(monitor.Current, monitor.IsAutomatic));

        // gesperrt schlägt „Nicht stören“ und Meeting-Signale
        monitor.SetDoNotDisturb(TimeSpan.FromMinutes(30));
        _signal.Active = true;
        Advance(PresenceMonitor.PollInterval);
        Assert.Equal(PresenceKind.Away, monitor.Current.Kind);

        // entsperrt: sofort wieder der vorige Status
        sessionLock.IsLocked = false;
        Assert.Equal(PresenceKind.DoNotDisturb, monitor.Current.Kind);
        monitor.ClearManual();
        Assert.Equal(PresenceKind.Busy, monitor.Current.Kind);
        Assert.Contains("SetPresence Away ", connection.Calls);
    }

    [Fact]
    public void Manual_status_overrides_detection_and_expires()
    {
        _signal.Active = true;
        Advance(PresenceMonitor.PollInterval);

        _monitor.SetDoNotDisturb(TimeSpan.FromMinutes(30));
        Assert.Equal(new PresenceState(PresenceKind.DoNotDisturb, Start.AddSeconds(3).AddMinutes(30)), _monitor.Current);
        Assert.False(_monitor.IsAutomatic);

        _signal.Active = false;
        Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(PresenceKind.DoNotDisturb, _monitor.Current.Kind);

        Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(PresenceKind.Free, _monitor.Current.Kind);
        Assert.True(_monitor.IsAutomatic);
    }

    [Fact]
    public void Until_tomorrow_is_next_day_6am_local()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test+1", TimeSpan.FromHours(1), "Test+1", "Test+1");
        _time.SetLocalTimeZone(zone);
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero)); // lokal schon 01.12. 00:30

        _monitor.SetDoNotDisturbUntilTomorrow();

        Assert.Equal(new DateTimeOffset(2026, 12, 2, 6, 0, 0, TimeSpan.FromHours(1)), _monitor.Current.Until);
    }

    [Fact]
    public void Away_today_lasts_until_midnight_and_available_clears_it()
    {
        _monitor.SetAwayToday();
        Assert.Equal(new PresenceState(PresenceKind.Away, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)), _monitor.Current);

        _monitor.ClearManual();
        Assert.Equal(PresenceKind.Free, _monitor.Current.Kind);
    }

    [Fact]
    public void Status_is_resent_after_reconnect()
    {
        _signal.Active = true;
        Advance(PresenceMonitor.PollInterval);
        _connection.Calls.Clear();

        _connection.SetStatus(ConnectionStatus.Connecting);
        _connection.SetStatus(ConnectionStatus.Connected);

        Assert.Equal(["SetPresence Busy "], _connection.Calls);
    }

    [Fact]
    public void Status_menu_shows_current_state_and_choices()
    {
        var menu = new StatusMenu(_monitor, _time);
        Assert.Equal("Status: Verfügbar", menu.CreateNodes()[0].Header);

        _signal.Active = true;
        Advance(PresenceMonitor.PollInterval);
        Assert.Equal("Status: im Meeting (automatisch)", menu.CreateNodes()[0].Header);

        menu.CreateNodes()[0].Child("Nicht stören").Child("1 Stunde").Click!();
        Assert.Equal("Status: Nicht stören bis 15:00", menu.CreateNodes()[0].Header);

        menu.CreateNodes()[0].Child("Heute nicht im Büro").Click!();
        Assert.Equal("Status: Heute nicht im Büro", menu.CreateNodes()[0].Header);
    }

    [Fact]
    public void Consent_store_detects_running_app_including_non_packaged()
    {
        const string root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
        var registry = new FakeRegistry();
        registry.Add(root + @"\MSTeams_8wekyb3d8bbwe", 134000000000000000L, 134000000100000000L);
        registry.Add(root + @"\NonPackaged\C:#Program Files#Zoom#Zoom.exe", 134000000000000000L, 134000000100000000L);
        var signal = new ConsentStoreSignal("microphone", registry);
        Assert.False(signal.IsActive());

        registry.Add(root + @"\NonPackaged\C:#Program Files#Zoom#Zoom.exe", 134000000200000000L, 0L);
        Assert.True(signal.IsActive());

        Assert.False(new ConsentStoreSignal("webcam", registry).IsActive());
    }

    [Fact]
    public void Consent_store_ignores_never_used_apps()
    {
        const string root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";
        var registry = new FakeRegistry();
        registry.Add(root + @"\SomeApp", 0L, 0L);
        Assert.False(new ConsentStoreSignal("webcam", registry).IsActive());
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void Notification_state_busy_values(int state, bool busy) =>
        Assert.Equal(busy, NotificationStateSignal.IsBusyState(state));

    private sealed class FakeRegistry : IRegistryReader
    {
        private readonly Dictionary<string, (long Start, long Stop)> _apps = new(StringComparer.OrdinalIgnoreCase);

        public void Add(string path, long start, long stop) => _apps[path] = (start, stop);

        public IReadOnlyList<string> SubKeyNames(string path)
        {
            var prefix = path + "\\";
            return _apps.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(k => k[prefix.Length..].Split('\\')[0]).Distinct().ToList();
        }

        public object? GetValue(string path, string name) => _apps.TryGetValue(path, out var v)
            ? name switch { "LastUsedTimeStart" => v.Start, "LastUsedTimeStop" => v.Stop, _ => null }
            : null;
    }
}
