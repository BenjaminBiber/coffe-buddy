using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Client.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Client.Tests;

public class UpdateTests
{
    private sealed class FakeSource : IUpdateSource
    {
        public bool IsInstalled { get; set; } = true;
        public int Checks;
        public Func<string?> Next = () => null;

        public Task<string?> DownloadAvailableUpdateAsync(CancellationToken ct)
        {
            Interlocked.Increment(ref Checks);
            return Task.FromResult(Next());
        }

        public void ApplyAndRestart() { }
    }

    private sealed class FakeNotifier : ITrayNotifier
    {
        public readonly List<string> Messages = [];
        public void Notify(string title, string message) { lock (Messages) Messages.Add(message); }
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }

    [Fact]
    public async Task Not_installed_skips_check()
    {
        var source = new FakeSource { IsInstalled = false };
        var service = new UpdateService(source, new FakeTimeProvider(), new FakeNotifier(), NullLogger<UpdateService>.Instance);
        await service.StartAsync(default);
        await service.ExecuteTask!;
        Assert.Equal(0, source.Checks);
    }

    [Fact]
    public async Task Checks_at_start_and_every_six_hours()
    {
        var time = new FakeTimeProvider();
        var source = new FakeSource();
        var service = new UpdateService(source, time, new FakeNotifier(), NullLogger<UpdateService>.Instance);
        await service.StartAsync(default);
        await WaitFor(() => source.Checks == 1);
        await Task.Delay(50); // Timer für die nächste Prüfung registrieren lassen

        time.Advance(TimeSpan.FromHours(5));
        await Task.Delay(50);
        Assert.Equal(1, source.Checks);

        time.Advance(TimeSpan.FromHours(1));
        await WaitFor(() => source.Checks == 2);
        await service.StopAsync(default);
    }

    [Fact]
    public async Task Errors_are_only_logged()
    {
        var source = new FakeSource { Next = () => throw new System.Net.Http.HttpRequestException("offline") };
        var service = new UpdateService(source, new FakeTimeProvider(), new FakeNotifier(), NullLogger<UpdateService>.Instance);
        await service.CheckOnceAsync(default);
        Assert.Null(service.ReadyVersion);
    }

    [Fact]
    public async Task Downloaded_update_is_announced_and_offered_in_tray()
    {
        var notifier = new FakeNotifier();
        var service = new UpdateService(new FakeSource { Next = () => "1.2.3" }, new FakeTimeProvider(), notifier, NullLogger<UpdateService>.Instance);
        await service.CheckOnceAsync(default);
        Assert.Equal("1.2.3", service.ReadyVersion);
        Assert.Contains(notifier.Messages, m => m.Contains("1.2.3"));
    }

    [Fact]
    public void Autostart_is_set_and_removed()
    {
        var key = @"Software\CoffeeBuddyTests\" + Guid.NewGuid().ToString("N");
        try
        {
            Autostart.Enable(@"C:\Apps\CoffeeBuddy\CoffeeBuddy.Client.exe", key);
            Assert.Equal("\"C:\\Apps\\CoffeeBuddy\\CoffeeBuddy.Client.exe\"", Autostart.Read(key));
            Autostart.Disable(key);
            Assert.Null(Autostart.Read(key));
            Autostart.Disable(key);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\CoffeeBuddyTests", throwOnMissingSubKey: false);
        }
    }
}
