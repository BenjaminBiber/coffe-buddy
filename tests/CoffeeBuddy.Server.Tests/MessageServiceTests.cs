using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Server.Tests;

public class MessageServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly PresenceRegistry _registry = new();
    private readonly InMemoryMuteStore _mutes = new();
    private readonly FakeNotifier _notifier = new();
    private readonly MessageService _service;

    public MessageServiceTests()
    {
        _service = new MessageService(_registry, _mutes, _notifier, _time, NullLogger<MessageService>.Instance);
        foreach (var user in new[] { "alice", "bob", "carol", "erin" })
            _registry.Add($"c-{user}", new Profile(user, char.ToUpper(user[0]) + user[1..]));
        _registry.Add("c-dave", new Profile("dave", "Dave"));
        _registry.Remove("c-dave", "dave");
    }

    private IReadOnlyList<BuddyMessage> Received(string user) =>
        _notifier.To(user, nameof(IBuddyClient.ReceiveMessage)).Select(m => (BuddyMessage)m.Args[0]!).ToList();

    [Fact]
    public async Task Send_OnlyToChosenBuddies_WithEmotionAndText()
    {
        var result = await _service.SendMessage("alice", ["bob", "carol"], Emotion.Happy, "  Danke für den Kaffee!  ");

        Assert.Empty(result.NotReached);
        var message = Assert.Single(Received("bob"));
        Assert.Equal(Emotion.Happy, message.Emotion);
        Assert.Equal("Danke für den Kaffee!", message.Text);
        Assert.Equal("alice", message.FromUserId);
        Assert.Equal("Alice", message.FromDisplayName);
        Assert.Equal(Start, message.At);
        Assert.Single(Received("carol"));
        Assert.Empty(Received("erin"));
        Assert.Empty(Received("alice"));
    }

    [Fact]
    public async Task Send_EmptyText_IsAllowed()
    {
        await _service.SendMessage("alice", ["bob"], Emotion.Wave, "");
        Assert.Equal("", Assert.Single(Received("bob")).Text);
    }

    [Fact]
    public async Task Send_DuplicatesAndSelf_AreIgnored()
    {
        await _service.SendMessage("alice", ["bob", "BOB", "alice"], Emotion.Sad, "x");
        Assert.Single(Received("bob"));
        Assert.Empty(Received("alice"));
    }

    [Fact]
    public async Task Send_OfflineUnknownAwayAndBusy_AreNotReached()
    {
        _registry.SetPresence("carol", new PresenceState(PresenceKind.Away, null));
        _registry.SetPresence("erin", new PresenceState(PresenceKind.DoNotDisturb, Start.AddMinutes(30)));

        var result = await _service.SendMessage("alice", ["bob", "carol", "dave", "erin", "zoe"], Emotion.Happy, "hi");

        Assert.Equal(["carol", "dave", "erin", "zoe"], result.NotReached.Order());
        Assert.Single(Received("bob"));
        Assert.Empty(Received("carol"));
        Assert.Empty(Received("erin"));
    }

    [Fact]
    public async Task Send_BusyWithElapsedUntil_CountsAsFree()
    {
        _registry.SetPresence("bob", new PresenceState(PresenceKind.Busy, Start.AddMinutes(-1)));
        var result = await _service.SendMessage("alice", ["bob"], Emotion.Happy, "hi");
        Assert.Empty(result.NotReached);
        Assert.Single(Received("bob"));
    }

    [Fact]
    public async Task Send_ToBuddyWhoMutedSender_IsSilentlyDropped_ButLooksReached()
    {
        _mutes.SetMuted("bob", "alice", true);

        var result = await _service.SendMessage("alice", ["bob"], Emotion.Happy, "hi");

        Assert.Empty(result.NotReached);
        Assert.Empty(Received("bob"));
    }

    [Fact]
    public async Task Send_WithoutTargets_Throws()
    {
        await Assert.ThrowsAsync<HubException>(() => _service.SendMessage("alice", [], Emotion.Happy, "hi"));
        await Assert.ThrowsAsync<HubException>(() => _service.SendMessage("alice", null, Emotion.Happy, "hi"));
        await Assert.ThrowsAsync<HubException>(() => _service.SendMessage("alice", ["alice"], Emotion.Happy, "hi"));
    }

    [Fact]
    public async Task Send_TooLongText_Throws()
    {
        var text = new string('a', BuddyMessage.MaxTextLength + 1);
        await Assert.ThrowsAsync<HubException>(() => _service.SendMessage("alice", ["bob"], Emotion.Happy, text));
        Assert.Empty(Received("bob"));
    }

    [Fact]
    public async Task Send_UnknownEmotion_Throws()
    {
        await Assert.ThrowsAsync<HubException>(() => _service.SendMessage("alice", ["bob"], (Emotion)42, "hi"));
    }

    [Fact]
    public async Task Send_WithGif_DeliversGifId()
    {
        await _service.SendMessage("alice", ["bob"], Emotion.Happy, "", "xT9IgG50Fb7Mi0prBC");
        Assert.Equal("xT9IgG50Fb7Mi0prBC", Assert.Single(Received("bob")).GifId);
    }

    [Fact]
    public async Task Send_WithoutGif_HasNoGifId()
    {
        await _service.SendMessage("alice", ["bob"], Emotion.Happy, "hi");
        Assert.Null(Assert.Single(Received("bob")).GifId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("../../evil")]
    [InlineData("https://example.com/a.gif")]
    public async Task Send_InvalidGifId_Throws(string gifId)
    {
        await Assert.ThrowsAsync<HubException>(() => _service.SendMessage("alice", ["bob"], Emotion.Happy, "", gifId));
        Assert.Empty(Received("bob"));
    }
}

public class GifTests
{
    [Fact]
    public void Urls_PointToGiphyOnly()
    {
        Assert.Equal("https://media.giphy.com/media/abc123/200w.gif", Gifs.Url("abc123").ToString());
        Assert.Equal("https://media.giphy.com/media/abc123/100w.gif", Gifs.PreviewUrl("abc123").ToString());
        Assert.Throws<ArgumentException>(() => Gifs.Url("a/b"));
    }

    [Fact]
    public void Parse_GiphyResponse_KeepsValidIds()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""
            {"data":[{"id":"abc123","title":"Kaffee GIF"},{"id":"../bad","title":"x"},{"title":"ohne id"},{"id":"Zz9"}]}
            """);
        var gifs = GiphyGifSearch.Parse(doc);
        Assert.Equal([new GifInfo("abc123", "Kaffee GIF"), new GifInfo("Zz9", "")], gifs);
    }

    [Fact]
    public async Task Search_WithoutKey_Throws()
    {
        var search = new GiphyGifSearch(new HttpClient(), new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            Microsoft.Extensions.Options.Options.Create(new CoffeeBuddyOptions()), NullLogger<GiphyGifSearch>.Instance);
        await Assert.ThrowsAsync<HubException>(() => search.Search("kaffee"));
    }
}
