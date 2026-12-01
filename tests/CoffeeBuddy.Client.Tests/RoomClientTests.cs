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

        s.Forget(s.CurrentRoom);
        Assert.False(s.IsConfigured);
        Assert.Equal(["B"], s.Rooms.Select(r => r.Name));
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

        Assert.Equal(["A", "B"], vm.Rooms.Select(r => r.Name));
        Assert.Equal("B", vm.Rooms.Single(r => r.IsCurrent).Name);
        Assert.Equal("Verlassen", vm.Rooms[1].LeaveLabel);

        vm.CopyCodeCommand.Execute(vm.Rooms[0]);
        Assert.Equal("A-CODE", clipboard);

        vm.SwitchCommand.Execute(vm.Rooms[0]);
        Assert.Equal(1, restarts);
        Assert.Equal("A", AppSettings.Load(_dir, "x").RoomName);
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

        vm.LeaveCommand.Execute(vm.Rooms[0]);
        Assert.Equal(2, vm.Rooms.Count); // abgelehnt

        answer = true;
        vm.LeaveCommand.Execute(vm.Rooms[0]);
        Assert.Equal(["B"], vm.Rooms.Select(r => r.Name));
        Assert.Equal(0, restarts);

        vm.LeaveCommand.Execute(vm.Rooms[0]);
        Assert.Equal(1, restarts);
        Assert.False(AppSettings.Load(_dir, "x").IsConfigured);
    }

    [Fact]
    public async Task Setup_CreateRoom_ShowsCode_ThenFinishes()
    {
        await using var server = StartServer();
        var s = new AppSettings { ServerUrl = "", RoomCode = "" };
        var vm = new RoomsViewModel(s, Cli, new RoomApi(server.Server.CreateHandler()), isSetup: true)
        {
            ServerUrl = server.Server.BaseAddress.ToString(),
            IsCreating = true,
            Name = "Büro 3",
        };
        SavedRoom? finished = null;
        vm.Finished += r => finished = r;

        await vm.SubmitAsync();

        Assert.Equal("", vm.Error);
        Assert.True(vm.HasAdded);
        Assert.True(vm.AddedWasCreated);
        Assert.Null(finished); // erst Code zeigen
        Assert.Equal("Los geht's", vm.UseAddedLabel);

        vm.UseAddedCommand.Execute(null);
        Assert.Equal("Büro 3", finished?.Name);
        Assert.True(s.IsConfigured);
        Assert.Equal(vm.Added!.Code, AppSettings.Load(_dir, "x").RoomCode);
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

        Assert.Equal(["A", "Neu"], vm.Rooms.Select(r => r.Name));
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
        var vm = new RoomsViewModel(new AppSettings(), Cli, new RoomApi(server.Server.CreateHandler()), isSetup: true)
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
