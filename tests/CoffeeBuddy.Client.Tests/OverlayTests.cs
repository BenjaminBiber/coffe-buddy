using CoffeeBuddy.Client.Overlay;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Client.Tests;

public sealed class OverlayChoreographerTests : IDisposable
{
    private const int Distance = 240;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.Zero));
    private readonly OverlayChoreographer _c;
    private int _finished;

    public OverlayChoreographerTests()
    {
        _c = new OverlayChoreographer(_time, Distance, new Random(1));
        _c.Finished += () => _finished++;
    }

    public void Dispose() => _c.Dispose();

    /// <summary>FakeTimeProvider springt bei Advance ans Ende; in Timer-Rückrufen neu angelegte Timer brauchen kleine Schritte.</summary>
    private void AdvanceInSteps(TimeSpan total)
    {
        var step = TimeSpan.FromMilliseconds(50);
        for (var t = TimeSpan.Zero; t < total; t += step) _time.Advance(step);
    }

    private void Land()
    {
        _c.Start();
        _time.Advance(OverlayChoreographer.WalkDuration);
    }

    [Fact]
    public void WalkIn_FromRight_NotMirrored_IntegerSteps()
    {
        _c.Start();

        Assert.Equal(OverlayPhase.WalkIn, _c.Phase);
        Assert.Equal("walk", _c.Animation);
        Assert.False(_c.Mirrored);
        Assert.False(_c.BubbleVisible);
        Assert.Equal(Distance, _c.Offset);

        _time.Advance(TimeSpan.FromSeconds(0.6));
        Assert.Equal(Distance / 2, _c.Offset);
        _time.Advance(TimeSpan.FromMilliseconds(123));
        Assert.InRange(_c.Offset, 1, Distance / 2 - 1);
    }

    [Fact]
    public void Landing_SwitchesToIdle_WithBubble()
    {
        Land();

        Assert.Equal(OverlayPhase.Idle, _c.Phase);
        Assert.Equal("idle", _c.Animation);
        Assert.True(_c.Loop);
        Assert.True(_c.BubbleVisible);
        Assert.Equal(0, _c.Offset);
    }

    [Fact]
    public void Idle_PlaysUseEvery6To10Seconds_ThenBackToIdle()
    {
        Land();
        _time.Advance(OverlayChoreographer.UseMinInterval - TimeSpan.FromMilliseconds(1));
        Assert.Equal("idle", _c.Animation);

        _time.Advance(OverlayChoreographer.UseMaxInterval - OverlayChoreographer.UseMinInterval);
        Assert.Equal("use", _c.Animation);
        Assert.False(_c.Loop);

        _time.Advance(OverlayChoreographer.AnimationLength("use"));
        Assert.Equal("idle", _c.Animation);
        Assert.Equal(OverlayPhase.Idle, _c.Phase);
    }

    [Theory]
    [InlineData(ResponseKind.Accept, "happy")]
    [InlineData(ResponseKind.Decline, "sad")]
    [InlineData(ResponseKind.Later, "wave")]
    public void Click_PlaysReaction_ThenWalksOutMirrored(ResponseKind kind, string anim)
    {
        Land();

        Assert.True(_c.Respond(kind));
        Assert.Equal(OverlayPhase.Reaction, _c.Phase);
        Assert.Equal(anim, _c.Animation);
        Assert.False(_c.BubbleVisible);
        Assert.Equal(kind, _c.Response);

        _time.Advance(OverlayChoreographer.AnimationLength(anim) * OverlayChoreographer.ReactionCycles);
        Assert.Equal(OverlayPhase.WalkOut, _c.Phase);
        Assert.Equal("walk", _c.Animation);
        Assert.True(_c.Mirrored);
        Assert.Equal(0, _c.Offset);

        _time.Advance(OverlayChoreographer.WalkDuration / 2);
        Assert.Equal(Distance / 2, _c.Offset);
        _time.Advance(OverlayChoreographer.WalkDuration / 2);
        Assert.Equal(OverlayPhase.Done, _c.Phase);
        Assert.Equal(Distance, _c.Offset);
        Assert.Equal(1, _finished);
        Assert.False(_c.TimedOut);
    }

    [Theory]
    [InlineData(ResponseKind.Accept, "happy")]
    [InlineData(ResponseKind.Decline, "sad")]
    [InlineData(ResponseKind.Later, "wave")]
    public void ReactionMode_WalkIn_React_ShortIdle_WalkOut_WithoutClick(ResponseKind kind, string anim)
    {
        using var c = new OverlayChoreographer(_time, Distance, new Random(1), OverlayMode.Reaction, kind);
        int finished = 0;
        c.Finished += () => finished++;
        c.Start();
        _time.Advance(OverlayChoreographer.WalkDuration);

        Assert.Equal(OverlayPhase.Reaction, c.Phase);
        Assert.Equal(anim, c.Animation);
        Assert.True(c.BubbleVisible);
        Assert.Equal(kind, c.Response);
        Assert.False(c.Respond(ResponseKind.Accept));

        _time.Advance(OverlayChoreographer.AnimationLength(anim) * OverlayChoreographer.ReactionCycles);
        Assert.Equal(OverlayPhase.Idle, c.Phase);
        Assert.Equal("idle", c.Animation);
        Assert.False(c.Respond(ResponseKind.Accept));

        _time.Advance(OverlayChoreographer.ReactionIdle - TimeSpan.FromMilliseconds(1));
        Assert.Equal(OverlayPhase.Idle, c.Phase);
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(OverlayPhase.WalkOut, c.Phase);
        Assert.True(c.Mirrored);
        Assert.False(c.BubbleVisible);

        _time.Advance(OverlayChoreographer.WalkDuration);
        Assert.Equal(OverlayPhase.Done, c.Phase);
        Assert.Equal(1, finished);
    }

    [Fact]
    public void ReactionMode_TakesAboutFourSecondsOnStage()
    {
        var onStage = OverlayChoreographer.AnimationLength("happy") * OverlayChoreographer.ReactionCycles + OverlayChoreographer.ReactionIdle;
        Assert.InRange(onStage.TotalSeconds, 2.5, 5.5);
    }

    [Fact]
    public void ReminderMode_IdlesWithBubble_UntilOk_NoAnswerButtons()
    {
        using var c = new OverlayChoreographer(_time, Distance, new Random(1), OverlayMode.Reminder);
        c.Start();
        _time.Advance(OverlayChoreographer.WalkDuration);

        Assert.Equal(OverlayPhase.Idle, c.Phase);
        Assert.True(c.BubbleVisible);
        Assert.False(c.Respond(ResponseKind.Accept));

        Assert.True(c.Dismiss());
        Assert.Equal(OverlayPhase.WalkOut, c.Phase);
        Assert.False(c.Dismiss());
    }

    [Fact]
    public void Dismiss_InRequestMode_IsIgnored()
    {
        Land();
        Assert.False(_c.Dismiss());
        Assert.Equal(OverlayPhase.Idle, _c.Phase);
    }

    [Fact]
    public void Click_DuringUse_StillReacts()
    {
        Land();
        _c.PlayUse();
        Assert.Equal("use", _c.Animation);

        Assert.True(_c.Respond(ResponseKind.Accept));
        Assert.Equal("happy", _c.Animation);
        // der abgebrochene use-Timer darf nicht zurück auf idle schalten
        _time.Advance(OverlayChoreographer.AnimationLength("use"));
        Assert.Equal("happy", _c.Animation);
    }

    [Fact]
    public void Click_BeforeLanding_IsIgnored()
    {
        _c.Start();
        Assert.False(_c.Respond(ResponseKind.Accept));
        Assert.Equal(OverlayPhase.WalkIn, _c.Phase);
    }

    [Fact]
    public void SecondClick_IsIgnored()
    {
        Land();
        Assert.True(_c.Respond(ResponseKind.Accept));
        Assert.False(_c.Respond(ResponseKind.Decline));
        Assert.Equal(ResponseKind.Accept, _c.Response);
    }

    [Fact]
    public void Timeout_After30Seconds_WalksOutWithoutReaction()
    {
        Land();
        _time.Advance(OverlayChoreographer.Timeout - TimeSpan.FromMilliseconds(1));
        Assert.Equal(OverlayPhase.Idle, _c.Phase);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(OverlayPhase.WalkOut, _c.Phase);
        Assert.True(_c.TimedOut);
        Assert.Null(_c.Response);
        Assert.False(_c.BubbleVisible);
        Assert.True(_c.Mirrored);

        _time.Advance(OverlayChoreographer.WalkDuration);
        Assert.Equal(OverlayPhase.Done, _c.Phase);
        Assert.Equal(1, _finished);
    }

    [Fact]
    public void Timeout_IsCancelledByClick()
    {
        Land();
        _c.Respond(ResponseKind.Decline);
        AdvanceInSteps(OverlayChoreographer.Timeout);
        Assert.False(_c.TimedOut);
        Assert.Equal(1, _finished);
    }

    [Fact]
    public void Withdraw_InIdle_WalksOutWithoutReaction()
    {
        Land();
        _c.Withdraw();

        Assert.Equal(OverlayPhase.WalkOut, _c.Phase);
        Assert.Null(_c.Response);
        Assert.False(_c.Respond(ResponseKind.Accept));

        _time.Advance(OverlayChoreographer.WalkDuration);
        Assert.Equal(OverlayPhase.Done, _c.Phase);
        Assert.Equal(1, _finished);
    }

    [Fact]
    public void Withdraw_DuringWalkIn_TurnsAroundFromCurrentPosition()
    {
        _c.Start();
        _time.Advance(TimeSpan.FromSeconds(0.3));   // ein Viertel des Wegs
        Assert.Equal(Distance * 3 / 4, _c.Offset);

        _c.Withdraw();
        Assert.Equal(OverlayPhase.WalkOut, _c.Phase);
        Assert.Equal(Distance * 3 / 4, _c.Offset);

        // Rest des Wegs (ein Viertel) in einem Viertel der Laufzeit; die Landung kommt nicht mehr
        _time.Advance(TimeSpan.FromSeconds(0.3));
        Assert.Equal(OverlayPhase.Done, _c.Phase);
        Assert.Equal(Distance, _c.Offset);
        Assert.False(_c.BubbleVisible);
        Assert.Equal(1, _finished);
    }

    [Fact]
    public void Withdraw_DuringReaction_IsIgnored()
    {
        Land();
        _c.Respond(ResponseKind.Accept);
        _c.Withdraw();
        Assert.Equal(OverlayPhase.Reaction, _c.Phase);
    }

    [Fact]
    public void Changed_IsRaisedOnEveryTransition()
    {
        var phases = new List<OverlayPhase>();
        _c.Changed += () => phases.Add(_c.Phase);
        Land();
        _c.Respond(ResponseKind.Later);
        AdvanceInSteps(TimeSpan.FromSeconds(10));

        Assert.Equal([OverlayPhase.WalkIn, OverlayPhase.Idle, OverlayPhase.Reaction, OverlayPhase.WalkOut, OverlayPhase.Done], phases);
    }
}

public sealed class OverlayPlacementTests
{
    private static readonly MonitorArea Left100 = new(new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 0, 1920, 1040), 1.0);
    private static readonly MonitorArea Right150 = new(new PixelRect(1920, -200, 2560, 1440), new PixelRect(1920, -200, 2560, 1380), 1.5);

    [Fact]
    public void PicksMonitorUnderCursor()
    {
        Assert.Same(Left100, OverlayPlacement.MonitorAt([Left100, Right150], 100, 500));
        Assert.Same(Right150, OverlayPlacement.MonitorAt([Left100, Right150], 2000, -100));
    }

    [Fact]
    public void CursorOutsideAllMonitors_TakesNearest()
    {
        Assert.Same(Right150, OverlayPlacement.MonitorAt([Left100, Right150], 5000, 0));
        Assert.Same(Left100, OverlayPlacement.MonitorAt([Left100, Right150], 50, 1500));
    }

    [Fact]
    public void Window_SitsBottomRightOfWorkArea_At100Percent()
    {
        var rect = OverlayPlacement.WindowRect([Left100, Right150], 100, 100, 400, 300);
        Assert.Equal(new PixelRect(1520, 740, 400, 300), rect);
    }

    [Fact]
    public void Window_ScalesWithMonitorDpi()
    {
        var rect = OverlayPlacement.WindowRect([Left100, Right150], 3000, 500, 400, 300);
        Assert.Equal(new PixelRect(1920 + 2560 - 600, -200 + 1380 - 450, 600, 450), rect);
    }

    [Fact]
    public void FractionalPixels_RoundUp_AndWindowNeverExceedsWorkArea()
    {
        var m125 = new MonitorArea(new PixelRect(0, 0, 800, 600), new PixelRect(0, 0, 800, 560), 1.25);
        Assert.Equal(new PixelRect(800 - 501, 560 - 375, 501, 375), OverlayPlacement.WindowRect(m125, 400.5, 300));
        Assert.Equal(new PixelRect(0, 0, 800, 560), OverlayPlacement.WindowRect(m125, 2000, 2000));
    }
}

public sealed class OverlayWiringTests
{
    [Fact]
    public void AddOverlay_ReplacesTrayPresenter_TrayStaysAvailableAsFallback()
    {
        var services = new ServiceCollection()
            .AddSingleton<IBuddyConnection>(new FakeBuddyConnection())
            .AddSingleton(TimeProvider.System)
            .AddSingleton(new AppSettings())
            .AddSingleton(new CommandLine("alice", Path.GetTempPath(), null, false))
            .AddSingleton<BuddyDirectory>()
            .AddLogging()
            .AddRequests()
            .AddOverlay();

        Assert.Single(services, d => d.ServiceType == typeof(IIncomingRequestPresenter));
        Assert.Contains(services, d => d.ServiceType == typeof(TrayNotificationPresenter));
        using var provider = services.BuildServiceProvider();
        Assert.IsType<OverlayRequestPresenter>(provider.GetRequiredService<IIncomingRequestPresenter>());
        Assert.Single(services, d => d.ServiceType == typeof(IReminderPresenter));
        Assert.IsType<ResponseReactionPresenter>(provider.GetRequiredService<IReminderPresenter>());
    }

    [Theory]
    [InlineData(ResponseKind.Accept, null, "Bob kommt mit!")]
    [InlineData(ResponseKind.Decline, null, "Bob kann nicht")]
    [InlineData(ResponseKind.Later, 10, "Bob: später (10 Min.)")]
    public void ReactionTexts(ResponseKind kind, int? minutes, string expected) =>
        Assert.Equal(expected, RequestTexts.Reaction("Bob", kind, minutes));

    [Fact]
    public void ReminderText() => Assert.Equal("Jetzt Kaffee mit Lisa!", RequestTexts.Reminder("Kaffee", "Lisa"));

    [Fact]
    public void Reaction_UsesAvatarFromDirectory_ElseDefaultWithName()
    {
        var connection = new FakeBuddyConnection();
        var services = new ServiceCollection()
            .AddSingleton<IBuddyConnection>(connection)
            .AddSingleton(TimeProvider.System)
            .AddSingleton(new AppSettings())
            .AddSingleton(new CommandLine("alice", Path.GetTempPath(), null, false))
            .AddSingleton<BuddyDirectory>()
            .AddLogging()
            .AddRequests()
            .AddOverlay();
        using var provider = services.BuildServiceProvider();
        var directory = provider.GetRequiredService<BuddyDirectory>();
        var bobAvatar = new AvatarRecipe { Name = "Bob", Hair = "bun" };
        directory.Update([new BuddyInfo("bob", "Bob", new PresenceState(PresenceKind.Free, null), true, bobAvatar)]);
        var presenter = provider.GetRequiredService<ResponseReactionPresenter>();

        var bob = presenter.RequestOf(Guid.NewGuid(), "bob", "coffee");
        Assert.Equal(bobAvatar, bob.FromAvatar);
        Assert.Equal("Bob", bob.FromDisplayName);
        var carl = presenter.RequestOf(Guid.NewGuid(), "carl", "water");
        Assert.Equal("carl", carl.FromAvatar!.Name);
        Assert.Equal("water", carl.TypeId);

        var sent = new AvatarRecipe { Name = "Bob", Hair = "mohawk" };
        Assert.Equal(sent, presenter.RequestOf(Guid.NewGuid(), "bob", "coffee", sent).FromAvatar);
    }

    [Theory]
    [InlineData("coffee", "coffee")]
    [InlineData("lunch", "lunch")]
    [InlineData("water", "water")]
    [InlineData("kebab", null)]
    [InlineData("none", null)]
    public void ItemInHand_IsTheRequestType_WhenTheRigKnowsIt(string typeId, string? expected) =>
        Assert.Equal(expected, OverlayWindow.ItemOf(typeId));

    [Theory]
    [InlineData("water", "beer")]
    [InlineData("coffee", "coffee")]
    public void ItemInHand_IsTheFavouriteDrink_ForTheDrinkType(string typeId, string expected) =>
        Assert.Equal(expected, OverlayWindow.ItemOf(typeId, new AvatarRecipe { Drink = "beer" }));
}

public sealed class OverlayQueueTests
{
    private readonly List<OverlayItem> _shown = [];
    private readonly HashSet<Guid> _closed = [];
    private readonly OverlayQueue _queue;

    public OverlayQueueTests() => _queue = new OverlayQueue(_shown.Add, i => !_closed.Contains(i.Request.Id));

    private static OverlayItem Item(string from = "bob") =>
        new(new BuddyRequest(Guid.NewGuid(), "coffee", from, from, null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(5)));

    [Fact]
    public void ShowsOneAtATime_InOrder()
    {
        var a = Item("a"); var b = Item("b"); var c = Item("c");
        _queue.Enqueue(a);
        _queue.Enqueue(b);
        _queue.Enqueue(c);
        Assert.Equal([a], _shown);
        Assert.Equal([b, c], _queue.Waiting);

        _queue.CurrentDone();
        Assert.Equal([a, b], _shown);
        _queue.CurrentDone();
        Assert.Equal([a, b, c], _shown);
        _queue.CurrentDone();
        Assert.Null(_queue.Current);
    }

    [Fact]
    public void SameRequestTwice_IsShownOnce()
    {
        var a = Item();
        _queue.Enqueue(a);
        _queue.Enqueue(a);
        _queue.CurrentDone();
        Assert.Single(_shown);
    }

    [Fact]
    public void WithdrawnWaitingRequest_IsDropped()
    {
        var a = Item("a"); var b = Item("b"); var c = Item("c");
        _queue.Enqueue(a);
        _queue.Enqueue(b);
        _queue.Enqueue(c);

        Assert.False(_queue.Remove(b.Request.Id));
        _queue.CurrentDone();
        Assert.Equal([a, c], _shown);
    }

    [Fact]
    public void WithdrawingCurrent_IsReported_AndQueueWaitsForDone()
    {
        var a = Item("a"); var b = Item("b");
        _queue.Enqueue(a);
        _queue.Enqueue(b);

        Assert.True(_queue.Remove(a.Request.Id));
        Assert.Equal([a], _shown);
        _queue.CurrentDone();
        Assert.Equal([a, b], _shown);
    }

    private static OverlayItem Reaction(string from = "bob") => OverlayItem.ForReaction(Item(from).Request, ResponseKind.Accept, $"{from} kommt mit!");

    [Fact]
    public void Requests_JumpAheadOfWaitingReactions_InOrder()
    {
        var current = Reaction("x"); var r1 = Reaction("r1"); var r2 = Reaction("r2");
        var a = Item("a"); var b = Item("b");
        _queue.Enqueue(current);
        _queue.Enqueue(r1);
        _queue.Enqueue(a);
        _queue.Enqueue(r2);
        _queue.Enqueue(b);

        Assert.Equal([a, b, r1, r2], _queue.Waiting);
    }

    [Fact]
    public void SeveralReactionsForSameRequest_AreAllShown_OneAfterAnother()
    {
        var request = Item().Request;
        var bob = OverlayItem.ForReaction(request, ResponseKind.Accept, "Bob kommt mit!");
        var carl = OverlayItem.ForReaction(request, ResponseKind.Decline, "Carl kann nicht");
        _queue.Enqueue(bob);
        _queue.Enqueue(carl);
        Assert.Equal([bob], _shown);
        _queue.CurrentDone();
        Assert.Equal([bob, carl], _shown);
    }

    [Fact]
    public void RequestNoLongerOpen_IsSkipped()
    {
        var a = Item("a"); var b = Item("b"); var c = Item("c");
        _queue.Enqueue(a);
        _queue.Enqueue(b);
        _queue.Enqueue(c);
        _closed.Add(b.Request.Id);

        _queue.CurrentDone();
        Assert.Equal([a, c], _shown);
    }
}
