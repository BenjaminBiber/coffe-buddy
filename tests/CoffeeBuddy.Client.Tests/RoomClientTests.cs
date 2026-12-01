using CoffeeBuddy.Client.Rooms;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CoffeeBuddy.Client.Tests;

/// <summary>Raum-Einstellungen, Raum-Menü und die HTTP-Aufrufe zum Beitreten/Erstellen.</summary>
public sealed class RoomClientTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cb-room-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void OldTeamKey_BecomesRoomCode()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(AppSettings.PathFor(_dir), """{ "serverUrl": "https://cb.example/", "teamKey": "alt-schluessel" }""");

        var s = AppSettings.Load(_dir, "Alice");

        Assert.Equal("https://cb.example", s.ServerUrl);
        Assert.Equal("alt-schluessel", s.RoomCode);
        Assert.True(s.IsConfigured);
        Assert.Single(s.Rooms);
        s.Save(_dir);
        Assert.DoesNotContain("teamKey", File.ReadAllText(AppSettings.PathFor(_dir)));
    }

    [Fact]
    public void UseRoom_RemembersRooms_AndForgetClearsCurrent()
    {
        var s = new AppSettings { ServerUrl = "", RoomCode = "" };
        s.UseRoom(new SavedRoom("https://a.example/", "AAAA-BBBB-CCCC", "A"));
        s.MutedBuddies.Add("bob");
        s.UseRoom(new SavedRoom("https://b.example", "DDDD-EEEE-FFFF", "B"));

        Assert.Equal(["A", "B"], s.Rooms.Select(r => r.Name));
        Assert.Equal("https://b.example", s.ServerUrl);
        Assert.Empty(s.MutedBuddies);

        // derselbe Raum anders geschrieben: kein Duplikat
        s.UseRoom(new SavedRoom("https://a.example", "aaaabbbbcccc", "A neu"));
        Assert.Equal(["A neu", "B"], s.Rooms.Select(r => r.Name));

        // Verlassen: weiter im offenen Bereich desselben Servers
        s.Forget(s.CurrentRoom);
        Assert.True(s.IsConfigured);
        Assert.True(s.IsLobby);
        Assert.Equal("https://a.example", s.CurrentRoom.ServerUrl);
        Assert.Equal("Alle", s.CurrentRoom.Name);
        Assert.Equal(["B"], s.Rooms.Select(r => r.Name));

        // der offene Bereich landet nicht in der Liste
        s.UseRoom(SavedRoom.Lobby("https://b.example"));
        Assert.Equal(["B"], s.Rooms.Select(r => r.Name));
    }

    [Fact]
    public void ServerOnly_IsConfigured_InLobby()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(AppSettings.PathFor(_dir), """{ "serverUrl": "https://coffeebuddy.example/", "roomCode": "" }""");

        var s = AppSettings.Load(_dir, "Alice");

        Assert.True(s.IsConfigured);
        Assert.True(s.IsLobby);
        Assert.Empty(s.Rooms);
    }

    private CommandLine Cli => new("alice", _dir, null, false);

    [Fact]
    public void RoomsWindow_ListsRooms_SwitchesAndLeaves_ThenRestarts()
    {
        var s = new AppSettings();
        s.UseRoom(new SavedRoom("https://a.example", "A-CODE", "A"));
        s.UseRoom(new SavedRoom("https://b.example", "B-CODE", "B"));
        var restarts = 0;
        string? clipboard = null;
        var vm = new RoomsViewModel(s, Cli, new RoomApi(), isSetup: false)
        {
            Restart = () => restarts++,
            SetClipboard = t => clipboard = t,
        };

        Assert.Equal(["Alle", "A", "B"], vm.Rooms.Select(r => r.Name));
        Assert.Equal("B", vm.Rooms.Single(r => r.IsCurrent).Name);
        Assert.Equal("Verlassen", vm.Rooms[2].LeaveLabel);
        Assert.False(vm.Rooms[0].CanLeave);
        Assert.False(vm.Rooms[0].CanCopy);

        vm.CopyCodeCommand.Execute(vm.Rooms[1]);
        Assert.Equal("A-CODE", clipboard);

        vm.SwitchCommand.Execute(vm.Rooms[1]);
        Assert.Equal(1, restarts);
        Assert.Equal("A", AppSettings.Load(_dir, "x").RoomName);

        vm.SwitchCommand.Execute(vm.Rooms[0]);
        Assert.Equal(2, restarts);
        Assert.True(AppSettings.Load(_dir, "x").IsLobby);
    }

    [Fact]
    public void Leaving_OtherRoom_OnlyRemovesIt_LeavingCurrent_Restarts()
    {
        var s = new AppSettings();
        s.UseRoom(new SavedRoom("https://a.example", "A-CODE", "A"));
        s.UseRoom(new SavedRoom("https://b.example", "B-CODE", "B"));
        var restarts = 0;
        var answer = false;
        var vm = new RoomsViewModel(s, Cli, new RoomApi(), isSetup: false) { Restart = () => restarts++, Confirm = _ => answer };

        vm.LeaveCommand.Execute(vm.Rooms[1]);
        Assert.Equal(3, vm.Rooms.Count); // abgelehnt

        answer = true;
        vm.LeaveCommand.Execute(vm.Rooms[0]); // „Alle“ lässt sich nicht verlassen
        Assert.Equal(3, vm.Rooms.Count);

        vm.LeaveCommand.Execute(vm.Rooms[1]);
        Assert.Equal(["Alle", "B"], vm.Rooms.Select(r => r.Name));
        Assert.Equal(0, restarts);

        vm.LeaveCommand.Execute(vm.Rooms[1]);
        Assert.Equal(1, restarts);
        var saved = AppSettings.Load(_dir, "x");
        Assert.True(saved.IsConfigured);
        Assert.True(saved.IsLobby);
        Assert.Equal("https://b.example", saved.ServerUrl);
    }

    [Fact]
    public async Task Setup_AsksOnlyForServer_AndLandsInLobby()
    {
        await using var server = StartServer();
        var s = new AppSettings { ServerUrl = "", RoomCode = "" };
        var vm = new RoomsViewModel(s, Cli, new RoomApi(server.Server.CreateHandler()), isSetup: true)
        {
            ServerUrl = server.Server.BaseAddress.ToString(),
        };
        SavedRoom? finished = null;
        vm.Finished += r => finished = r;

        Assert.Empty(vm.Rooms);
        await vm.ConnectAsync();

        Assert.Equal("", vm.Error);
        Assert.True(finished?.IsLobby);
        var saved = AppSettings.Load(_dir, "x");
        Assert.True(saved.IsConfigured);
        Assert.True(saved.IsLobby);
        Assert.Empty(saved.Rooms);
    }

    [Fact]
    public async Task Setup_ServerWithoutLobby_AsksForCode()
    {
        await using var server = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Db", $"Data Source={Path.Combine(Path.GetTempPath(), "cb-room-" + Guid.NewGuid().ToString("N") + ".db")}");
            b.UseSetting("CoffeeBuddy:OpenLobby", "false");
        });
        var api = new RoomApi(server.Server.CreateHandler());
        var url = server.Server.BaseAddress.ToString();
        var created = await api.CreateAsync(url, "Büro 3");
        var s = new AppSettings { ServerUrl = "", RoomCode = "" };
        var vm = new RoomsViewModel(s, Cli, api, isSetup: true) { ServerUrl = url };
        SavedRoom? finished = null;
        vm.Finished += r => finished = r;

        await vm.ConnectAsync();
        Assert.True(vm.NeedsCode);
        Assert.Null(finished);

        vm.SetupCode = created.Code;
        await vm.ConnectAsync();
        Assert.Equal("Büro 3", finished?.Name);
        Assert.Equal(created.Code, s.RoomCode);
    }

    [Fact]
    public async Task Manage_JoinRoom_AddsToList_WithoutSwitching()
    {
        await using var server = StartServer();
        var url = server.Server.BaseAddress.ToString();
        var api = new RoomApi(server.Server.CreateHandler());
        var created = await api.CreateAsync(url, "Neu");
        var s = new AppSettings();
        s.UseRoom(new SavedRoom("https://a.example", "A-CODE", "A"));
        var restarts = 0;
        var vm = new RoomsViewModel(s, Cli, api, isSetup: false) { ServerUrl = url, Code = created.Code, Restart = () => restarts++ };

        await vm.SubmitAsync();

        Assert.Equal(["Alle", "A", "Neu"], vm.Rooms.Select(r => r.Name));
        Assert.Equal("A", s.RoomName);
        Assert.True(vm.AddedCanSwitch);
        Assert.Equal("", vm.Code);
        vm.UseAddedCommand.Execute(null);
        Assert.Equal(1, restarts);
        Assert.Equal("Neu", s.RoomName);
    }

    [Fact]
    public async Task Join_WithWrongCode_ShowsError()
    {
        await using var server = StartServer();
        var vm = new RoomsViewModel(new AppSettings(), Cli, new RoomApi(server.Server.CreateHandler()), isSetup: false)
        {
            ServerUrl = server.Server.BaseAddress.ToString(),
            Code = "FALSCH",
        };

        await vm.SubmitAsync();

        Assert.Contains("kennt der Server nicht", vm.Error);
        Assert.False(vm.HasAdded);
    }

    private static WebApplicationFactory<Program> StartServer() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Db", $"Data Source={Path.Combine(Path.GetTempPath(), "cb-room-" + Guid.NewGuid().ToString("N") + ".db")}"));

    [Fact]
    public async Task BuddyConnection_CanBeDisposedTwice()
    {
        // Beim Raumwechsel/Beenden entsorgt der DI-Container die Instanz mehrfach (drei Registrierungen).
        var connection = new BuddyConnection(Cli, new AppSettings { ServerUrl = "http://localhost:1" },
            Microsoft.Extensions.Logging.Abstractions.NullLogger<BuddyConnection>.Instance);
        await connection.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public void SavedRoom_IsLobby_IsNotWrittenToSettings()
    {
        var s = new AppSettings();
        s.UseRoom(new SavedRoom("https://a.example", "A-CODE", "A"));
        s.Save(_dir);
        Assert.DoesNotContain("isLobby", File.ReadAllText(AppSettings.PathFor(_dir)));
    }

    [Theory]
    [InlineData("coffee.example.org", "https://coffee.example.org")]
    [InlineData("http://localhost:5080/", "http://localhost:5080")]
    public void CheckUrl_AddsScheme(string input, string expected) => Assert.Equal(expected, RoomApi.CheckUrl(input));

    [Theory]
    [InlineData("")]
    [InlineData("ftp://x")]
    public void CheckUrl_RejectsInvalid(string input) => Assert.Throws<RoomApiException>(() => RoomApi.CheckUrl(input));

    [Fact]
    public async Task RoomApi_CreatesAndJoins_AgainstRealServer()
    {
        await using var server = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:Db", $"Data Source={Path.Combine(Path.GetTempPath(), "cb-room-" + Guid.NewGuid().ToString("N") + ".db")}"));
        var api = new RoomApi(server.Server.CreateHandler());
        var url = server.Server.BaseAddress.ToString();

        var created = await api.CreateAsync(url, "Büro 3");
        Assert.Equal("Büro 3", created.Name);

        var joined = await api.JoinAsync(url, created.Code.ToLowerInvariant());
        Assert.Equal("Büro 3", joined.Name);

        var ex = await Assert.ThrowsAsync<RoomApiException>(() => api.JoinAsync(url, "FALSCH"));
        Assert.Contains("kennt der Server nicht", ex.Message);
    }
}
