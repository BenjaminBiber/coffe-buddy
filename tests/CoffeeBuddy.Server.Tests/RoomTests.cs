using System.Net;
using System.Net.Http.Json;
using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Server.Tests;

/// <summary>Räume: erstellen, beitreten, und dass Räume nichts voneinander mitbekommen.</summary>
public class RoomTests : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly HubFactory _factory = new();

    private async Task<CreatedRoom> Create(string name, HubFactory? factory = null)
    {
        using var client = (factory ?? _factory).CreateClient();
        var response = await client.PostAsJsonAsync(RoomRoutes.Rooms, new CreateRoomRequest(name), CoffeeBuddyJson.Options);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreatedRoom>(CoffeeBuddyJson.Options))!;
    }

    private async Task<HttpResponseMessage> GetCurrent(string code)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, RoomRoutes.Current);
        if (code.Length > 0) request.Headers.Add(HubRoutes.RoomCodeHeader, code);
        return await client.SendAsync(request);
    }

    private HubConnection Connect(string code) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, HubRoutes.Buddy), HttpTransportType.LongPolling, o =>
            {
                o.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                o.Headers[HubRoutes.RoomCodeHeader] = code;
            })
            .AddJsonProtocol(o => CoffeeBuddyJson.Configure(o.PayloadSerializerOptions))
            .Build();

    private async Task<(HubConnection Connection, IReadOnlyList<BuddyInfo> Buddies)> Join(string code, string userId)
    {
        var connection = Connect(code);
        await connection.StartAsync();
        var buddies = await connection.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile(userId, userId));
        return (connection, buddies);
    }

    [Fact]
    public async Task CreatedRoom_CanBeJoined_WithCodeInAnySpelling()
    {
        var room = await Create("  Kaffeeklatsch  ");

        Assert.Equal("Kaffeeklatsch", room.Name);
        Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}-[A-Z2-9]{4}$", room.Code);

        foreach (var spelling in new[] { room.Code, room.Code.ToLowerInvariant(), room.Code.Replace("-", " ") })
        {
            var response = await GetCurrent(spelling);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var info = await response.Content.ReadFromJsonAsync<RoomInfo>(CoffeeBuddyJson.Options);
            Assert.Equal(new RoomInfo(room.Id, "Kaffeeklatsch"), info);
        }

        var (connection, _) = await Join(room.Code, "alice");
        await using (connection)
            Assert.Equal("Kaffeeklatsch", (await connection.InvokeAsync<RoomInfo>(nameof(IBuddyHub.GetRoom))).Name);
    }

    [Fact]
    public async Task UnknownCode_IsRejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetCurrent("AAAA-BBBB-CCCC")).StatusCode);
    }

    [Fact]
    public async Task WithoutCode_EveryoneMeetsInTheTeamRoom_SeparateFromOtherRooms()
    {
        // HubFactory setzt einen TeamKey: dessen Raum ist der offene Bereich.
        var response = await GetCurrent("");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new RoomInfo(RoomStore.LegacyRoomId, "Team"), await response.Content.ReadFromJsonAsync<RoomInfo>(CoffeeBuddyJson.Options));

        var room = await Create("Privat");
        var (alice, _) = await Join("", "alice");
        var (bob, inLobby) = await Join(HubFactory.Key, "bob"); // alter Client mit Team-Schlüssel
        var (carol, inRoom) = await Join(room.Code, "carol");
        await using var _1 = alice;
        await using var _2 = bob;
        await using var _3 = carol;

        Assert.Equal(["alice", "bob"], inLobby.Select(x => x.UserId).Order());
        Assert.Equal(["carol"], inRoom.Select(x => x.UserId));
    }

    [Fact]
    public async Task WithoutTeamKey_LobbyIsCalledAlle()
    {
        await using var plain = new HubFactory();
        var factory = plain.WithWebHostBuilder(b => b.UseSetting("CoffeeBuddy:TeamKey", ""));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(RoomRoutes.Current);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new RoomInfo(RoomRoutes.LobbyId, RoomRoutes.LobbyName), await response.Content.ReadFromJsonAsync<RoomInfo>(CoffeeBuddyJson.Options));
    }

    [Fact]
    public async Task ClosedLobby_RequiresCode()
    {
        await using var closed = new HubFactory();
        var factory = closed.WithWebHostBuilder(b => b.UseSetting("CoffeeBuddy:OpenLobby", "false"));
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(RoomRoutes.Current)).StatusCode);
    }

    [Fact]
    public async Task LegacyTeamKey_IsARoom()
    {
        var response = await GetCurrent(HubFactory.Key);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new RoomInfo(RoomStore.LegacyRoomId, "Team"), await response.Content.ReadFromJsonAsync<RoomInfo>(CoffeeBuddyJson.Options));
    }

    [Fact]
    public async Task CreateRoom_WithoutName_IsBadRequest()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync(RoomRoutes.Rooms, new CreateRoomRequest("   "), CoffeeBuddyJson.Options);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rooms_AreIsolated_EvenWithTheSameUserId()
    {
        var a = await Create("A");
        var b = await Create("B");

        var (maxA, _) = await Join(a.Code, "max");
        var (aliceA, inA) = await Join(a.Code, "alice");
        var (maxB, inB) = await Join(b.Code, "max");
        await using var _1 = maxA;
        await using var _2 = aliceA;
        await using var _3 = maxB;

        Assert.Equal(["alice", "max"], inA.Select(x => x.UserId).Order());
        Assert.Equal(["max"], inB.Select(x => x.UserId));

        var inRoomA = new TaskCompletionSource<BuddyRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        var inRoomB = new TaskCompletionSource<BuddyRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        maxA.On<BuddyRequest>(nameof(IBuddyClient.ReceiveRequest), r => inRoomA.TrySetResult(r));
        maxB.On<BuddyRequest>(nameof(IBuddyClient.ReceiveRequest), r => inRoomB.TrySetResult(r));

        // „an alle“ aus Raum A: max in Raum A bekommt sie, max in Raum B nicht.
        await aliceA.InvokeAsync<SendResult>(nameof(IBuddyHub.SendRequest), "coffee", null);
        Assert.Equal("alice", (await inRoomA.Task.WaitAsync(Timeout)).FromUserId);
        await Task.Delay(300);
        Assert.False(inRoomB.Task.IsCompleted);

        // Avatar je Raum: in A gespeichert, in B nicht da.
        await maxA.InvokeAsync(nameof(IBuddyHub.SaveAvatar), new AvatarRecipe { Hair = "bob" });
        var again = await maxB.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile("max", "max"));
        Assert.Null(again.Single().Avatar);
    }

    [Fact]
    public async Task CreateRoomKey_IsRequired_WhenConfigured()
    {
        await using var guarded = new HubFactory();
        var factory = guarded.WithWebHostBuilder(b => b.UseSetting("CoffeeBuddy:CreateRoomKey", "geheim"));
        using var client = factory.CreateClient();

        var without = await client.PostAsJsonAsync(RoomRoutes.Rooms, new CreateRoomRequest("X"), CoffeeBuddyJson.Options);
        Assert.Equal(HttpStatusCode.Forbidden, without.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Post, RoomRoutes.Rooms)
        {
            Content = JsonContent.Create(new CreateRoomRequest("X"), options: CoffeeBuddyJson.Options),
        };
        request.Headers.Add(RoomRoutes.CreateKeyHeader, "geheim");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(request)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();
}
