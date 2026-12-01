using CoffeeBuddy.Client.Messages;
using CoffeeBuddy.Client.Overlay;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Client.Tests;

public sealed class MessageTests : IDisposable
{
    private readonly RequestsFixture _f = new();

    public void Dispose() => _f.Dispose();

    private MessageSender Sender() => new(_f.Connection, _f.Directory, _f.Notifier);

    private static BuddyMessage Message(Emotion emotion, string text) =>
        new(Guid.NewGuid(), "bob", "Bob", null, emotion, text, RequestsFixture.Start);

    [Fact]
    public async Task Send_PassesTargetsEmotionAndTrimmedText_AndConfirms()
    {
        await Sender().SendAsync(["bob", "lisa"], Emotion.Wave, "  Hallo!  ");

        Assert.Equal("SendMessage bob,lisa Wave Hallo!", Assert.Single(_f.Connection.Calls));
        Assert.Equal(("Nachricht verschickt", "An Bob und Lisa"), Assert.Single(_f.Notifier.Shown));
    }

    [Fact]
    public async Task Send_WithGif_PassesGifId()
    {
        await Sender().SendAsync(["bob"], Emotion.Happy, "", "abc123");
        Assert.Equal("SendMessage bob Happy  gif:abc123", Assert.Single(_f.Connection.Calls));
    }

    [Fact]
    public async Task Send_InvalidGifId_FailsBeforeServer()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Sender().SendAsync(["bob"], Emotion.Happy, "", "../evil"));
        Assert.Empty(_f.Connection.Calls);
    }

    [Fact]
    public async Task Send_ReportsBuddiesNotReached()
    {
        _f.Connection.NextMessageResult = new MessageResult(["lisa"]);
        await Sender().SendAsync(["bob", "lisa"], Emotion.Happy, "");
        Assert.Equal(("Nachricht verschickt", "An Bob; nicht erreichbar: Lisa"), Assert.Single(_f.Notifier.Shown));
    }

    [Fact]
    public async Task Send_NobodyReached()
    {
        _f.Connection.NextMessageResult = new MessageResult(["lisa"]);
        await Sender().SendAsync(["lisa"], Emotion.Happy, "");
        Assert.Equal(("Nachricht nicht zugestellt", "Lisa ist gerade nicht erreichbar"), Assert.Single(_f.Notifier.Shown));
    }

    [Fact]
    public async Task Send_WithoutTargetsOrTooLong_FailsBeforeServer()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Sender().SendAsync([], Emotion.Happy, "x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Sender().SendAsync(["bob"], Emotion.Happy, new string('x', BuddyMessage.MaxTextLength + 1)));
        Assert.Empty(_f.Connection.Calls);
    }

    [Theory]
    [InlineData(Emotion.Happy, "", "Bob freut sich!")]
    [InlineData(Emotion.Sad, " ", "Bob ist traurig …")]
    [InlineData(Emotion.Wave, "", "Bob winkt dir zu!")]
    [InlineData(Emotion.Backflip, "", "Bob schlägt einen Salto!")]
    [InlineData(Emotion.Karate, "", "Bob zeigt dir Karate. Hai-ya!")]
    [InlineData(Emotion.Dance, "", "Bob tanzt für dich!")]
    [InlineData(Emotion.Happy, "Danke!", "Bob: Danke!")]
    public void Bubble_UsesTextOrEmotionDefault(Emotion emotion, string text, string expected) =>
        Assert.Equal(expected, MessageTexts.Bubble(Message(emotion, text)));

    [Theory]
    [InlineData("jump up whip back kick around and spin", true)]
    [InlineData("Jump up, whip back, kick around and SPIN!", true)]
    [InlineData("  jump   up whip back kick around and spin  ", true)]
    [InlineData("jump up whip back kick around", false)]
    [InlineData("", false)]
    public void SpinPhrase_TurnsAnyEmotionIntoSpin(string text, bool spins) =>
        Assert.Equal(spins ? Emotion.Spin : Emotion.Sad, MessageTexts.EffectiveEmotion(Message(Emotion.Sad, text)));

    [Fact]
    public void Spin_IsNotOfferedInDialog() => Assert.DoesNotContain(Emotion.Spin, MessageTexts.All);

    [Fact]
    public void Incoming_GoesToPresenter()
    {
        var presenter = new RecordingPresenter();
        _ = new MessageNotifications(_f.Connection, presenter);
        var message = Message(Emotion.Sad, "Schade");

        _f.Connection.RaiseMessage(message);

        Assert.Equal(message, Assert.Single(presenter.Shown));
    }

    [Fact]
    public void TrayPresenter_ShowsBubbleText()
    {
        new TrayMessagePresenter(_f.Notifier).PresentMessage(Message(Emotion.Happy, "Juhu"));
        Assert.Equal(("Coffee Buddy", "Bob: Juhu"), Assert.Single(_f.Notifier.Shown));
    }

    private SendMessageMenu Menu() => new(_f.Connection, _f.Directory, new MessageComposer(_f.Connection, _f.Directory, Sender()));

    [Fact]
    public void Menu_SingleEntryForSeveralBuddies()
    {
        var node = Assert.Single(Menu().CreateNodes());
        Assert.Equal("Nachricht an mehrere …", node.Header);
        Assert.True(node.IsEnabled);
        Assert.Empty(node.Children);
    }

    [Fact]
    public void Menu_NobodyOnline_Disabled()
    {
        _f.Connection.RaiseBuddies(RequestsFixture.Buddy("alice", "Alice"));
        Assert.False(Assert.Single(Menu().CreateNodes()).IsEnabled);
    }

    [Fact]
    public void Menu_Disconnected_IsEmpty()
    {
        _f.Connection.Status = ConnectionStatus.Disconnected;
        Assert.Empty(Menu().CreateNodes());
    }

    [Theory]
    [InlineData(Emotion.Wave, Emotion.Wave)]
    [InlineData(Emotion.Karate, Emotion.Karate)]
    [InlineData(Emotion.Spin, Emotion.Happy)]
    public void Reply_KeepsEmotion_ExceptEasterEgg(Emotion received, Emotion expected) =>
        Assert.Equal(expected, MessageTexts.ReplyEmotion(received));

    [Fact]
    public void Composer_Recipients_OthersOnline_PlusPreselectedOffline()
    {
        var composer = new MessageComposer(_f.Connection, _f.Directory, Sender());
        Assert.Equal(["bob", "lisa"], composer.Recipients([]).Select(b => b.UserId));
        Assert.Equal(["bob", "lisa", "otto"], composer.Recipients(["otto"]).Select(b => b.UserId));
    }

    private sealed class RecordingPresenter : IMessagePresenter
    {
        public List<BuddyMessage> Shown { get; } = [];
        public void PresentMessage(BuddyMessage message) => Shown.Add(message);
    }
}

public sealed class MessageChoreographyTests
{
    private const int Distance = 240;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(Emotion.Happy, "happy")]
    [InlineData(Emotion.Sad, "sad")]
    [InlineData(Emotion.Wave, "wave")]
    [InlineData(Emotion.Backflip, "backflip")]
    [InlineData(Emotion.Karate, "karate")]
    [InlineData(Emotion.Dance, "dance")]
    [InlineData(Emotion.Spin, "spin")]
    public void MessageMode_PlaysEmotion_ThenIdlesWithBubble_UntilOk(Emotion emotion, string anim)
    {
        using var c = new OverlayChoreographer(_time, Distance, new Random(1), OverlayMode.Message, emotion: emotion);
        c.Start();
        _time.Advance(OverlayChoreographer.WalkDuration);

        Assert.Equal(OverlayPhase.Reaction, c.Phase);
        Assert.Equal(anim, c.Animation);
        Assert.True(c.BubbleVisible);
        Assert.False(c.Respond(ResponseKind.Accept));

        _time.Advance(OverlayChoreographer.AnimationLength(anim) * OverlayChoreographer.ReactionCycles);
        Assert.Equal(OverlayPhase.Idle, c.Phase);
        Assert.Equal("idle", c.Animation);
        Assert.True(c.BubbleVisible);

        Assert.True(c.Dismiss());
        Assert.Equal(OverlayPhase.WalkOut, c.Phase);
    }

    [Fact]
    public void MessageMode_OkDuringEmotion_WalksOut()
    {
        using var c = new OverlayChoreographer(_time, Distance, new Random(1), OverlayMode.Message, emotion: Emotion.Happy);
        c.Start();
        _time.Advance(OverlayChoreographer.WalkDuration);

        Assert.True(c.Dismiss());
        Assert.Equal(OverlayPhase.WalkOut, c.Phase);
        // der Emotions-Timer darf danach nicht mehr auf Idle schalten
        _time.Advance(OverlayChoreographer.AnimationLength("happy") * OverlayChoreographer.ReactionCycles);
        Assert.NotEqual(OverlayPhase.Idle, c.Phase);
    }

    [Fact]
    public void MessageMode_TimesOutWithoutOk()
    {
        using var c = new OverlayChoreographer(_time, Distance, new Random(1), OverlayMode.Message, emotion: Emotion.Wave);
        c.Start();
        _time.Advance(OverlayChoreographer.WalkDuration);
        _time.Advance(OverlayChoreographer.AnimationLength("wave") * OverlayChoreographer.ReactionCycles);
        _time.Advance(OverlayChoreographer.Timeout);

        Assert.True(c.TimedOut);
        Assert.Equal(OverlayPhase.WalkOut, c.Phase);
    }

    [Fact]
    public void MessageMode_WithoutEmotion_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new OverlayChoreographer(_time, Distance, mode: OverlayMode.Message));
}
