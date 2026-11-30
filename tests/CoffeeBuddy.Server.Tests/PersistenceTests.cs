using System.Text.Json;
using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Server.Tests;

/// <summary>Profile, Avatar-Rezepte und Stummschaltungen in SQLite; jeder Test mit eigener DB-Datei.</summary>
public class PersistenceTests : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private readonly string _dbPath = Path.GetTempFileName();
    private readonly List<HubFactory> _factories = [];

    private HubFactory Start()
    {
        var factory = new HubFactory { DbPath = _dbPath };
        _factories.Add(factory);
        return factory;
    }

    private static HubConnection Connect(HubFactory factory) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, HubRoutes.Buddy), HttpTransportType.LongPolling, o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Headers[HubRoutes.TeamKeyHeader] = HubFactory.Key;
            })
            .AddJsonProtocol(o => CoffeeBuddyJson.Configure(o.PayloadSerializerOptions))
            .Build();

    private static async Task<HubConnection> Join(HubFactory factory, string userId, string name)
    {
        var connection = Connect(factory);
        await connection.StartAsync();
        await connection.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile(userId, name));
        return connection;
    }

    private static readonly AvatarRecipe Fancy = new()
    {
        Name = "Alice",
        Hair = "bob",
        Glasses = "round",
        Colors = new AvatarColors { Skin = "#AABBCC", Top = "#112233" },
    };

    private (string Name, string? Json) ReadProfile(string userId)
    {
        using var connection = new SqliteConnection($"Data Source={_dbPath};Pooling=False");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT display_name, avatar_json FROM profiles WHERE user_id = $id;";
        cmd.Parameters.AddWithValue("$id", userId);
        using var reader = cmd.ExecuteReader();
        Assert.True(reader.Read(), $"Profil {userId} fehlt");
        return (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1));
    }

    [Fact]
    public void Schema_IsCreatedOnStart_WithVersion1()
    {
        var factory = Start();
        _ = factory.Server;

        Assert.Equal(1, factory.Services.GetRequiredService<SqliteDatabase>().Version);
        // zweiter Start migriert nicht erneut
        Assert.Equal(1, new SqliteDatabase($"Data Source={_dbPath}").Version);
    }

    [Fact]
    public async Task Join_CreatesProfile_AndUpdatesDisplayName()
    {
        var factory = Start();
        await using (var first = await Join(factory, "alice", "Alice"))
            Assert.Equal("Alice", ReadProfile("alice").Name);

        await using var second = await Join(factory, "alice", "Alice Neu");
        Assert.Equal("Alice Neu", ReadProfile("alice").Name);
        Assert.Null(ReadProfile("alice").Json);
    }

    [Fact]
    public async Task SaveAvatar_StoresSanitizedRecipe_AndBroadcastsBuddiesChanged()
    {
        var factory = Start();
        await using var alice = await Join(factory, "alice", "Alice");
        await using var bob = await Join(factory, "bob", "Bob");
        var seen = new TaskCompletionSource<IReadOnlyList<BuddyInfo>>(TaskCreationOptions.RunContinuationsAsynchronously);
        bob.On<IReadOnlyList<BuddyInfo>>(nameof(IBuddyClient.BuddiesChanged), b =>
        {
            if (b.Any(x => x.UserId == "alice" && x.Avatar is not null))
                seen.TrySetResult(b);
        });

        await alice.InvokeAsync(nameof(IBuddyHub.SaveAvatar), Fancy with { Hat = "kein-hut", Colors = Fancy.Colors with { Hair = "rot" } });

        var expected = Fancy.Sanitize();
        var buddies = await seen.Task.WaitAsync(Timeout);
        var avatar = buddies.Single(b => b.UserId == "alice").Avatar;
        Assert.Equal(expected, avatar);
        Assert.Equal("none", avatar!.Hat);
        Assert.Equal("#663d31", avatar.Colors.Hair);
        Assert.Equal("#aabbcc", avatar.Colors.Skin);
        var stored = JsonSerializer.Deserialize<AvatarRecipe>(ReadProfile("alice").Json!, CoffeeBuddyJson.Options);
        Assert.Equal(expected, stored);
    }

    [Fact]
    public async Task AvatarAndMute_SurviveRestart_AndRequestCarriesAvatar()
    {
        var first = Start();
        await using (var alice = await Join(first, "alice", "Alice"))
        await using (var bob = await Join(first, "bob", "Bob"))
        {
            await alice.InvokeAsync(nameof(IBuddyHub.SaveAvatar), Fancy);
            await bob.InvokeAsync(nameof(IBuddyHub.SetMuted), "carol", true);
        }
        await first.DisposeAsync();

        var second = Start();
        Assert.True(second.Services.GetRequiredService<IMuteStore>().IsMuted("bob", "carol"));
        Assert.False(second.Services.GetRequiredService<IMuteStore>().IsMuted("carol", "bob"));

        await using var alice2 = Connect(second);
        await alice2.StartAsync();
        var buddies = await alice2.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile("alice", "Alice"));
        Assert.Equal(Fancy.Sanitize(), buddies.Single(b => b.UserId == "alice").Avatar);

        await using var bob2 = Connect(second);
        var received = new TaskCompletionSource<BuddyRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        bob2.On<BuddyRequest>(nameof(IBuddyClient.ReceiveRequest), r => received.TrySetResult(r));
        await bob2.StartAsync();
        await bob2.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile("bob", "Bob"));

        await alice2.InvokeAsync<SendResult>(nameof(IBuddyHub.SendRequest), "coffee", new[] { "bob" });

        var request = await received.Task.WaitAsync(Timeout);
        Assert.Equal(Fancy.Sanitize(), request.FromAvatar);
    }

    [Fact]
    public void ProfileStore_DropsInvalidJson_AndSanitizesStoredValues()
    {
        _ = new SqliteDatabase($"Data Source={_dbPath}");
        using (var connection = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO profiles VALUES ('broken', 'B', '{kein json', '2026-01-01');
                INSERT INTO profiles VALUES ('odd', 'O', '{"hair":"glatze","colors":{"skin":"blau"}}', '2026-01-01');
                """;
            cmd.ExecuteNonQuery();
        }

        var store = Start().Services.GetRequiredService<ProfileStore>();

        Assert.Null(store.GetAvatar("broken"));
        var odd = store.GetAvatar("odd");
        Assert.Equal(new AvatarRecipe(), odd);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var factory in _factories)
            await factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            try { File.Delete(file); } catch (IOException) { }
    }
}
