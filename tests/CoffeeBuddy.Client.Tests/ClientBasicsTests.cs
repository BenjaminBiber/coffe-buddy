using Microsoft.AspNetCore.SignalR.Client;

namespace CoffeeBuddy.Client.Tests;

public class CommandLineTests
{
    private static CommandLine Parse(params string[] args) => CommandLine.Parse(args, "Benjamin", @"C:\default");

    [Fact]
    public void Defaults_UseLowercaseUserAndDefaultDataDir()
    {
        var cli = Parse();
        Assert.Equal("benjamin", cli.UserId);
        Assert.Equal(@"C:\default", cli.DataDir);
        Assert.Null(cli.ServerUrl);
        Assert.False(cli.Gallery);
    }

    [Fact]
    public void ParsesAllOptions()
    {
        var cli = Parse("--user", "Alice", "--data", @"C:\tmp\cb-alice", "--server", "http://localhost:5080/", "--gallery");
        Assert.Equal("alice", cli.UserId);
        Assert.Equal(@"C:\tmp\cb-alice", cli.DataDir);
        Assert.Equal("http://localhost:5080", cli.ServerUrl);
        Assert.True(cli.Gallery);
    }

    [Theory]
    [InlineData("--user")]
    [InlineData("--user", "--data", "x")]
    [InlineData("--bogus")]
    public void InvalidArguments_Throw(params string[] args) =>
        Assert.Throws<ArgumentException>(() => Parse(args));
}

public sealed class AppSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cb-test-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        var s = AppSettings.Load(_dir, "Alice");
        Assert.Equal("Alice", s.DisplayName);
        Assert.Equal("http://localhost:5080", s.ServerUrl);
        Assert.Equal(AppSettings.DefaultRoomCode, s.ActiveRooms.SingleOrDefault()?.Code ?? "");
        Assert.True(s.SoundOn);
    }

    [Fact]
    public void RoundTrip_InDataFolder()
    {
        var saved = new AppSettings { ServerUrl = "https://cb.example", LobbyActive = false, DisplayName = "Alice A.", SoundOn = false };
        saved.SetActive(new SavedRoom("https://cb.example", "secret", "Geheim"), true);
        saved.Save(_dir);

        Assert.True(File.Exists(Path.Combine(_dir, "settings.json")));
        var s = AppSettings.Load(_dir, "fallback");
        Assert.Equal("https://cb.example", s.ServerUrl);
        Assert.Equal("secret", s.ActiveRooms.Single().Code);
        Assert.Equal("Alice A.", s.DisplayName);
        Assert.False(s.SoundOn);
    }

    [Fact]
    public void CorruptFile_GivesDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ kaputt");
        Assert.Equal("Bob", AppSettings.Load(_dir, "Bob").DisplayName);
    }
}

public class ReconnectPolicyTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    [InlineData(3, 10)]
    [InlineData(4, 30)]
    [InlineData(5, 30)]
    [InlineData(1000, 30)]
    public void Delays_Follow_0_2_5_10_30_ThenEvery30s(long retries, int seconds)
    {
        var delay = new ReconnectPolicy().NextRetryDelay(new RetryContext { PreviousRetryCount = retries });
        Assert.Equal(TimeSpan.FromSeconds(seconds), delay);
    }
}
