using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Client.Tests;

/// <summary>
/// Abnahme-Ablauf mit zwei Fake-Usern über den echten Server (TestServer) und echte <see cref="RoomConnections"/>:
/// Alice schickt Kaffee an alle, Bob antwortet „Später 10 Min.“, Alice klickt „passt“, beide werden erinnert.
/// </summary>
public sealed class TwoUsersEndToEndTests : IAsyncLifetime
{
    private const string Key = "e2e-key";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.Zero));
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cb-e2e-" + Guid.NewGuid().ToString("N"));
    private WebApplicationFactory<Program> _server = null!;
    private User _alice = null!;
    private User _bob = null!;

    public async Task InitializeAsync()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        Directory.CreateDirectory(_dir);
        _server = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("CoffeeBuddy:TeamKey", Key);
            b.UseSetting("ConnectionStrings:Db", $"Data Source={Path.Combine(_dir, "server.db")}");
            b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_time));
        });
        _server.Server.PreserveExecutionContext = true;

        _alice = await User.Start(this, "alice", "Alice");
        _bob = await User.Start(this, "bob", "Bob");
        await Until(() => _alice.Directory.Buddies.Count(b => b.Online) == 2, "Alice sieht Bob");
    }

    public async Task DisposeAsync()
    {
        await _alice.DisposeAsync();
        await _bob.DisposeAsync();
        await _server.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public async Task Coffee_Later_Passt_Reminder_Cooldown_Mute()
    {
        // Alice schickt Kaffee an alle → Bob: Benachrichtigung + offene Anfrage; Alice: Panel „Zugestellt“.
        await _alice.Outgoing.SendAsync("coffee", null);
        await Until(() => _bob.Incoming.Open.Count == 1, "Bob hat die Anfrage");
        Assert.Contains(("Coffee Buddy", "Alice will Kaffee!"), _bob.Notifier.Shown);
        await Until(() => PanelStatus(_alice) == "Bob: Zugestellt", "Alice sieht Zugestellt");

        // Bob: „Später 10 Min.“ → Alice sieht es mit „passt“.
        var request = _bob.Incoming.Open.Single();
        await _bob.Incoming.RespondAsync(request.Id, ResponseKind.Later, 10);
        Assert.Empty(_bob.Incoming.Open);
        await Until(() => PanelStatus(_alice) == "Bob: Später (10 Min.)", "Alice sieht Später");

        // „passt“ → beide bekommen die Verabredung.
        _alice.Panel.ConfirmLaterCommand.Execute(_alice.Panel.Requests.Single().Rows.Single());
        await Until(() => _alice.Notifier.Shown.Contains(("Verabredet", "Kaffee mit Bob um 14:10")), "Alice: Verabredet");
        await Until(() => _bob.Notifier.Shown.Contains(("Verabredet", "Kaffee mit Alice um 14:10")), "Bob: Verabredet");
        await Until(() => PanelStatus(_alice) == "Bob: Verabredet um 14:10", "Panel: Verabredet");

        // Cooldown: zweite Anfrage gleich danach wird abgelehnt.
        await _alice.Outgoing.SendAsync("water", null);
        Assert.Contains(_alice.Notifier.Shown, n => n.Message.StartsWith("Noch ") && n.Message.EndsWith(" Min. bis zur nächsten Anfrage"));

        // Nach 10 Minuten: Erinnerung an beide; die abgelaufene Anfrage ist aus dem Panel verschwunden.
        _time.Advance(TimeSpan.FromMinutes(10));
        await Until(() => _alice.Notifier.Shown.Contains(("Coffee Buddy", "Jetzt Kaffee mit Bob!")), "Alice: Erinnerung");
        await Until(() => _bob.Notifier.Shown.Contains(("Coffee Buddy", "Jetzt Kaffee mit Alice!")), "Bob: Erinnerung");
        _alice.Panel.Refresh();
        Assert.False(_alice.Panel.HasActive);

        // Bob schaltet Alice stumm → ihre nächste Anfrage kommt bei Bob nicht an, Alice sieht trotzdem „Zugestellt“.
        await _bob.Mutes.SetMutedAsync("alice", true);
        await _alice.Outgoing.SendAsync("lunch", null);
        await Until(() => PanelStatus(_alice) == "Bob: Zugestellt", "Alice sieht Zugestellt trotz Stumm");
        await Task.Delay(300);
        Assert.Empty(_bob.Incoming.Open);
    }

    [Fact]
    public async Task Unanswered_Expires_AndDisappearsOnBothSides()
    {
        await _alice.Outgoing.SendAsync("coffee", ["bob"]);
        await Until(() => _bob.Incoming.Open.Count == 1, "Bob hat die Anfrage");

        _time.Advance(TimeSpan.FromMinutes(5));

        await Until(() => _bob.Incoming.Open.Count == 0, "Bob: abgelaufen");
        await Until(() => _alice.Outgoing.Active.Count == 0, "Alice: abgelaufen");
    }

    [Fact]
    public async Task Withdraw_RemovesRequestAtRecipient()
    {
        await _alice.Outgoing.SendAsync("coffee", null);
        await Until(() => _bob.Incoming.Open.Count == 1, "Bob hat die Anfrage");

        await _alice.Outgoing.WithdrawAsync(_alice.Outgoing.Active.Single().Id);

        await Until(() => _bob.Incoming.Open.Count == 0, "Bob: zurückgezogen");
    }

    [Fact]
    public async Task SaveAvatar_OtherUserSeesNewAvatarAndName_AndInRequests()
    {
        Assert.True(await _alice.Avatar.SaveAsync(new AvatarRecipe { Name = "Ali", Hat = "crown", Colors = new AvatarColors { Top = "#c8504a" } }));

        await Until(() => _bob.Directory.Buddies.Any(b => b is { UserId: "alice", DisplayName: "Ali", Avatar.Hat: "crown" }),
            "Bob sieht Alices Avatar und Namen");

        await _alice.Outgoing.SendAsync("coffee", ["bob"]);
        await Until(() => _bob.Incoming.Open.Count == 1, "Bob hat die Anfrage");
        var request = _bob.Incoming.Open.Single();
        Assert.Equal("Ali", request.FromDisplayName);
        Assert.Equal("#c8504a", request.FromAvatar?.Colors.Top);
    }

    private static string? PanelStatus(User user)
    {
        user.Panel.Refresh();
        return user.Panel.Requests.SingleOrDefault()?.Rows.SingleOrDefault() is { } row ? $"{row.Name}: {row.Status}" : null;
    }

    private static async Task Until(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Zeitüberschreitung: {what}");
            await Task.Delay(20);
        }
    }

    private sealed class User : IAsyncDisposable
    {
        private RoomConnections _connection = null!;

        public BuddyDirectory Directory { get; private set; } = null!;
        public OutgoingRequestStore Outgoing { get; private set; } = null!;
        public IncomingRequestStore Incoming { get; private set; } = null!;
        public MuteList Mutes { get; private set; } = null!;
        public ResponsePanelViewModel Panel { get; private set; } = null!;
        public Editor.AvatarProfile Avatar { get; private set; } = null!;
        public ThreadSafeNotifier Notifier { get; } = new();

        public static async Task<User> Start(TwoUsersEndToEndTests test, string id, string name)
        {
            var cli = new CommandLine(id, Path.Combine(test._dir, id), null, false);
            var url = test._server.Server.BaseAddress.ToString();
            var settings = new AppSettings { ServerUrl = url, LobbyActive = false, DisplayName = name };
            settings.SetActive(new SavedRoom(url, Key, "Team"), true);
            var user = new User();
            var connection = user._connection = new RoomConnections(cli, settings, NullLoggerFactory.Instance, o =>
            {
                o.HttpMessageHandlerFactory = _ => test._server.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            });
            var types = new RequestTypeCatalog(connection, NullLogger<RequestTypeCatalog>.Instance);
            user.Directory = new BuddyDirectory(connection);
            user.Outgoing = new OutgoingRequestStore(connection, types, test._time);
            user.Incoming = new IncomingRequestStore(connection, test._time);
            user.Mutes = new MuteList(connection, settings, cli);
            var actions = new UserActions(user.Notifier, NullLogger<UserActions>.Instance);
            _ = new RequestNotifications(connection, user.Incoming, user.Outgoing, types, user.Directory,
                new TrayNotificationPresenter(user.Notifier, types), user.Notifier, test._time);
            user.Panel = new ResponsePanelViewModel(user.Outgoing, types, user.Directory, actions, test._time);
            user.Avatar = new Editor.AvatarProfile(connection, settings, cli, user.Directory, NullLogger<Editor.AvatarProfile>.Instance);

            await connection.StartAsync(CancellationToken.None);
            await Until(() => connection.Status == ConnectionStatus.Connected, $"{name} verbunden");
            return user;
        }

        public async ValueTask DisposeAsync()
        {
            await _connection.StopAsync(CancellationToken.None);
            await _connection.DisposeAsync();
            Outgoing.Dispose();
            Incoming.Dispose();
        }
    }

    /// <summary>Server-Ereignisse kommen auf Hintergrund-Threads.</summary>
    private sealed class ThreadSafeNotifier : Tray.ITrayNotifier
    {
        private readonly Lock _lock = new();
        private readonly List<(string Title, string Message)> _shown = [];

        public IReadOnlyList<(string Title, string Message)> Shown
        {
            get { lock (_lock) return _shown.ToList(); }
        }

        public void Notify(string title, string message)
        {
            lock (_lock) _shown.Add((title, message));
        }
    }
}
