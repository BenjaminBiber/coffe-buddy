using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Client.Tray;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Tests;

public sealed class OutgoingRequestStoreTests : IDisposable
{
    private readonly RequestsFixture _f = new();
    public void Dispose() => _f.Dispose();

    [Fact]
    public async Task StatusesArrivingBeforeSendResult_AreKept()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered), ("lisa", DeliveryState.Buffered));

        var request = Assert.Single(_f.Outgoing.Active);
        Assert.Equal(id, request.Id);
        Assert.Equal("coffee", request.TypeId);
        Assert.Equal(RequestsFixture.Start.AddMinutes(5), request.ExpiresAt);
        Assert.Equal(["bob:Delivered", "lisa:Buffered"], request.Recipients.Select(r => $"{r.UserId}:{r.Phase}"));
        Assert.Contains("SendRequest coffee alle", _f.Connection.Calls);
    }

    [Fact]
    public async Task StatusesBeforeSend_AreNotVisibleUntilIdKnown()
    {
        var id = Guid.NewGuid();
        _f.Connection.RaiseStatus(id, "bob", DeliveryState.Delivered);
        Assert.Empty(_f.Outgoing.Active);

        _f.Connection.NextSendResult = SendResult.Ok(id);
        await _f.Outgoing.SendAsync("water", ["bob"]);

        var request = Assert.Single(_f.Outgoing.Active);
        Assert.Equal(["bob"], request.Targets!);
        Assert.Equal(RecipientPhase.Delivered, Assert.Single(request.Recipients).Phase);
    }

    [Fact]
    public async Task Responses_SetPhases_AndAreNotOverwrittenByLaterStatus()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered), ("lisa", DeliveryState.Delivered), ("otto", DeliveryState.Away));
        var now = _f.Time.GetUtcNow();

        _f.Connection.RaiseResponse(id, new BuddyResponse("bob", ResponseKind.Later, 10, now));
        _f.Connection.RaiseResponse(id, new BuddyResponse("lisa", ResponseKind.Decline, null, now));
        _f.Connection.RaiseStatus(id, "lisa", DeliveryState.Expired);

        var r = _f.Outgoing.Active.Single().Recipients.ToDictionary(x => x.UserId);
        Assert.Equal(RecipientPhase.Later, r["bob"].Phase);
        Assert.Equal(10, r["bob"].LaterMinutes);
        Assert.Equal(now.AddMinutes(10), r["bob"].LaterAt);
        Assert.Equal(RecipientPhase.Declined, r["lisa"].Phase);
        Assert.Equal(RecipientPhase.Away, r["otto"].Phase);
    }

    [Fact]
    public async Task Cooldown_RaisesEvent_AndStoresNothing()
    {
        TimeSpan? hit = null;
        _f.Outgoing.CooldownHit += t => hit = t;
        _f.Connection.NextSendResult = SendResult.Cooldown(TimeSpan.FromSeconds(192));

        var result = await _f.Outgoing.SendAsync("coffee", null);

        Assert.Equal(SendStatus.Cooldown, result.Status);
        Assert.Equal(TimeSpan.FromSeconds(192), hit);
        Assert.Empty(_f.Outgoing.Active);
    }

    [Fact]
    public async Task ExpiredRequest_DisappearsOnTick()
    {
        await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        var changes = 0;
        _f.Outgoing.Changed += () => changes++;

        _f.Time.Advance(TimeSpan.FromMinutes(5));

        Assert.Empty(_f.Outgoing.Active);
        Assert.True(changes > 0);
    }

    [Fact]
    public async Task UnconfirmedLater_KeepsRequestActiveAfterExpiry_UntilProposedTime()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        _f.Connection.RaiseResponse(id, new BuddyResponse("bob", ResponseKind.Later, 10, _f.Time.GetUtcNow()));

        _f.Time.Advance(TimeSpan.FromMinutes(6));
        Assert.Single(_f.Outgoing.Active);

        _f.Time.Advance(TimeSpan.FromMinutes(4));
        Assert.Empty(_f.Outgoing.Active);
    }

    [Fact]
    public async Task LaterConfirmed_MarksRecipientConfirmed()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        var at = _f.Time.GetUtcNow().AddMinutes(10);
        _f.Connection.RaiseResponse(id, new BuddyResponse("bob", ResponseKind.Later, 10, _f.Time.GetUtcNow()));

        await _f.Outgoing.AcceptLaterAsync(id, "bob");
        _f.Connection.RaiseLaterConfirmed(id, at, "bob");

        var bob = _f.Outgoing.Active.Single().Recipients.Single();
        Assert.Equal(RecipientPhase.Confirmed, bob.Phase);
        Assert.Equal(at, bob.LaterAt);
        Assert.False(bob.CanConfirm(_f.Time.GetUtcNow()));
        Assert.Contains($"AcceptLater {id} bob", _f.Connection.Calls);
    }

    [Fact]
    public void LaterConfirmed_ForForeignRequest_CreatesNothing()
    {
        _f.Connection.RaiseLaterConfirmed(Guid.NewGuid(), _f.Time.GetUtcNow().AddMinutes(5), "bob");
        _f.Outgoing.Prune();
        Assert.Empty(_f.Outgoing.Active);
    }

    [Fact]
    public async Task Withdraw_CallsServer_AndRemovesImmediately()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));

        await _f.Outgoing.WithdrawAsync(id);

        Assert.Empty(_f.Outgoing.Active);
        Assert.Contains($"Withdraw {id}", _f.Connection.Calls);
    }
}

public sealed class IncomingRequestStoreTests : IDisposable
{
    private readonly RequestsFixture _f = new();
    public void Dispose() => _f.Dispose();

    [Fact]
    public void Received_IsOpen_AndWithdrawnRemovesIt()
    {
        var request = _f.IncomingRequest();
        _f.Connection.RaiseRequest(request);
        Assert.Equal(request, Assert.Single(_f.Incoming.Open));

        _f.Connection.RaiseWithdrawn(request.Id);
        Assert.Empty(_f.Incoming.Open);
    }

    [Fact]
    public void Duplicate_IsIgnored()
    {
        var request = _f.IncomingRequest();
        _f.Connection.RaiseRequest(request);
        _f.Connection.RaiseRequest(request);
        Assert.Single(_f.Incoming.Open);
    }

    [Theory]
    [InlineData(ResponseKind.Accept, null, "")]
    [InlineData(ResponseKind.Decline, null, "")]
    [InlineData(ResponseKind.Later, 10, "10")]
    public async Task Respond_SendsAndRemoves(ResponseKind kind, int? minutes, string expectedMinutes)
    {
        var request = _f.IncomingRequest();
        _f.Connection.RaiseRequest(request);

        await _f.Incoming.RespondAsync(request.Id, kind, minutes);

        Assert.Empty(_f.Incoming.Open);
        Assert.Contains($"Respond {request.Id} {kind} {expectedMinutes}", _f.Connection.Calls);
    }

    [Fact]
    public async Task FailedRespond_KeepsRequestOpen()
    {
        var request = _f.IncomingRequest();
        _f.Connection.RaiseRequest(request);
        _f.Connection.FailNext = new InvalidOperationException("weg");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _f.Incoming.RespondAsync(request.Id, ResponseKind.Accept));
        Assert.Single(_f.Incoming.Open);
    }

    [Fact]
    public void Expired_Disappears()
    {
        _f.Connection.RaiseRequest(_f.IncomingRequest(minutes: 5));
        _f.Connection.RaiseRequest(_f.IncomingRequest(from: "lisa", name: "Lisa", type: "lunch", minutes: 15));

        _f.Time.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal("lisa", Assert.Single(_f.Incoming.Open).FromUserId);
    }
}

public sealed class ResponsePanelViewModelTests : IDisposable
{
    private readonly RequestsFixture _f = new();
    public void Dispose() => _f.Dispose();

    [Fact]
    public void WithoutRequests_HasNothingToShow()
    {
        _f.Panel.Refresh();
        Assert.False(_f.Panel.HasActive);
        Assert.Empty(_f.Panel.Requests);
    }

    [Fact]
    public async Task ShowsStatusPerPerson_AndCountdown()
    {
        var id = await _f.SendAsync("coffee", null,
            ("bob", DeliveryState.Delivered), ("lisa", DeliveryState.Buffered), ("otto", DeliveryState.Away));
        _f.Time.Advance(TimeSpan.FromSeconds(48));
        _f.Panel.Refresh();

        Assert.True(_f.Panel.HasActive);
        var request = Assert.Single(_f.Panel.Requests);
        Assert.Equal(id, request.Id);
        Assert.Equal("Kaffee an alle", request.Title);
        Assert.Equal("noch 4:12", request.Countdown);
        Assert.True(request.CanWithdraw);
        Assert.Null(request.EmptyText);
        Assert.Equal(["Bob: Zugestellt", "Lisa: Im Meeting", "Otto: Nicht da"], request.Rows.Select(r => $"{r.Name}: {r.Status}"));
        Assert.All(request.Rows, r => Assert.False(r.CanConfirm));
    }

    [Fact]
    public async Task AnswerStates_AndPasstOnlyForLater()
    {
        var id = await _f.SendAsync("coffee", ["bob", "lisa", "otto"],
            ("bob", DeliveryState.Delivered), ("lisa", DeliveryState.Delivered), ("otto", DeliveryState.Delivered));
        var now = _f.Time.GetUtcNow();
        _f.Connection.RaiseResponse(id, new BuddyResponse("bob", ResponseKind.Accept, null, now));
        _f.Connection.RaiseResponse(id, new BuddyResponse("lisa", ResponseKind.Decline, null, now));
        _f.Connection.RaiseResponse(id, new BuddyResponse("otto", ResponseKind.Later, 10, now));
        _f.Panel.Refresh();

        var request = Assert.Single(_f.Panel.Requests);
        Assert.Equal("Kaffee an Bob, Lisa, Otto", request.Title);
        Assert.Equal(["Bob: Angenommen: False", "Lisa: Abgelehnt: False", "Otto: Später (10 Min.): True"],
            request.Rows.Select(r => $"{r.Name}: {r.Status}: {r.CanConfirm}"));
    }

    [Fact]
    public async Task Passt_CallsAcceptLater_AndConfirmationShowsTime()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        _f.Connection.RaiseResponse(id, new BuddyResponse("bob", ResponseKind.Later, 10, _f.Time.GetUtcNow()));
        _f.Panel.Refresh();

        var row = _f.Panel.Requests.Single().Rows.Single();
        _f.Panel.ConfirmLaterCommand.Execute(row);
        Assert.Contains($"AcceptLater {id} bob", _f.Connection.Calls);

        _f.Connection.RaiseLaterConfirmed(id, RequestsFixture.Start.AddMinutes(10), "bob");
        _f.Panel.Refresh();
        Assert.Equal("Verabredet um 14:10", _f.Panel.Requests.Single().Rows.Single().Status);
    }

    [Fact]
    public async Task Withdraw_RemovesRequest()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        _f.Panel.Refresh();

        _f.Panel.WithdrawCommand.Execute(_f.Panel.Requests.Single());
        _f.Panel.Refresh();

        Assert.Contains($"Withdraw {id}", _f.Connection.Calls);
        Assert.False(_f.Panel.HasActive);
    }

    [Fact]
    public async Task Expiry_MarksUnansweredExpired_AndClosesWhenNothingPending()
    {
        var id = await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered), ("lisa", DeliveryState.Delivered));
        _f.Connection.RaiseResponse(id, new BuddyResponse("bob", ResponseKind.Later, 15, _f.Time.GetUtcNow()));

        _f.Time.Advance(TimeSpan.FromMinutes(5));
        _f.Connection.RaiseStatus(id, "lisa", DeliveryState.Expired);
        _f.Panel.Refresh();

        var request = Assert.Single(_f.Panel.Requests);
        Assert.Equal("abgelaufen", request.Countdown);
        Assert.False(request.CanWithdraw);
        Assert.Equal(["Bob: Später (15 Min.)", "Lisa: Abgelaufen"], request.Rows.Select(r => $"{r.Name}: {r.Status}"));

        _f.Time.Advance(TimeSpan.FromMinutes(10));
        _f.Panel.Refresh();
        Assert.False(_f.Panel.HasActive);
    }

    [Fact]
    public async Task NobodyReached_ShowsHint()
    {
        await _f.SendAsync("lunch");
        _f.Panel.Refresh();
        Assert.Equal("Noch keine Rückmeldung", _f.Panel.Requests.Single().EmptyText);
        Assert.Equal("noch 15:00", _f.Panel.Requests.Single().Countdown);
    }

    [Fact]
    public async Task Refresh_KeepsRowsInstance_WhenNothingChanged()
    {
        await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        _f.Panel.Refresh();
        var request = _f.Panel.Requests.Single();
        var rows = request.Rows;

        _f.Time.Advance(TimeSpan.FromSeconds(1));
        _f.Panel.Refresh();

        Assert.Same(request, _f.Panel.Requests.Single());
        Assert.Same(rows, request.Rows);
    }

    [Fact]
    public async Task FailedAction_ShowsNotification()
    {
        await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        _f.Panel.Refresh();
        _f.Connection.FailNext = new Exception("An unexpected error occurred invoking 'WithdrawRequest' on the server. HubException: Die Anfrage gibt es nicht mehr");

        _f.Panel.WithdrawCommand.Execute(_f.Panel.Requests.Single());

        Assert.Contains(("Zurückziehen fehlgeschlagen", "Die Anfrage gibt es nicht mehr"), _f.Notifier.Shown);
    }
}

public sealed class RequestMenuTests : IDisposable
{
    private readonly RequestsFixture _f = new();
    public void Dispose() => _f.Dispose();

    private SendRequestMenu SendMenu() => new(_f.Connection, _f.Directory, _f.Types, _f.Outgoing, _f.Actions);
    private OnlineBuddiesMenu BuddiesMenu() => new(_f.Connection, _f.Directory, _f.Types, _f.Outgoing, _f.Mutes, _f.Actions,
        new Messages.MessageComposer(_f.Connection, _f.Directory, new Messages.MessageSender(_f.Connection, _f.Directory, _f.Notifier)));
    private OpenRequestsMenu OpenMenu() => new(_f.Incoming, _f.Types, _f.Actions, _f.Time);

    [Fact]
    public void SendMenu_OneEntryPerType_AlwaysToAll()
    {
        var nodes = SendMenu().CreateNodes();

        Assert.Equal(["Kaffee an alle", "Wasser an alle", "Zigarette an alle", "Mittagessen an alle"], nodes.Select(n => n.Header));
        Assert.All(nodes, n => Assert.Empty(n.Children));
        nodes[0].Click!();

        Assert.Equal(["SendRequest coffee alle"], _f.Connection.Calls);
    }

    [Fact]
    public void SendMenu_NobodyOnline_Disabled()
    {
        _f.Connection.RaiseBuddies(RequestsFixture.Buddy("alice", "Alice"));
        Assert.All(SendMenu().CreateNodes(), n => Assert.False(n.IsEnabled));
    }

    [Fact]
    public void SendMenu_Disconnected_IsEmpty()
    {
        _f.Connection.Status = ConnectionStatus.Disconnected;
        Assert.Empty(SendMenu().CreateNodes());
    }

    [Fact]
    public async Task SendMenu_UsesServerTypes()
    {
        _f.Connection.Types = [new RequestType("tea", "Tee", "will Tee!", 5)];
        await _f.Types.LoadAsync();

        Assert.Equal(["Tee an alle"], SendMenu().CreateNodes().Select(n => n.Header));
        Assert.Equal("Tee", BuddiesMenu().CreateNodes()[1].Children[0].Header);
    }

    [Fact]
    public void BuddiesMenu_PerOnlineBuddy_TypesMessageAndMute()
    {
        var nodes = BuddiesMenu().CreateNodes();

        Assert.Equal(["Online (2)", "Bob", "Lisa"], nodes.Select(n => n.Header));
        Assert.False(nodes[0].IsEnabled);
        Assert.Equal(["Kaffee", "Wasser", "Zigarette", "Mittagessen", "—", "Nachricht", "—", "Stummschalten"],
            nodes[1].Children.Select(n => n.Header));
        Assert.Equal(["Freude", "Winken", "Traurig", "Tanzen", "Salto", "Karate"], nodes[1].Child("Nachricht").Children.Select(n => n.Header));
    }

    [Fact]
    public void BuddiesMenu_TypeClick_SendsOnlyToThatBuddy()
    {
        BuddiesMenu().CreateNodes()[2].Child("Wasser").Click!();
        Assert.Equal(["SendRequest water lisa"], _f.Connection.Calls);
    }

    [Fact]
    public void BuddiesMenu_Mute_TogglesAndShowsState()
    {
        BuddiesMenu().CreateNodes()[1].Child("Stummschalten").Click!();

        Assert.Contains("SetMuted bob True", _f.Connection.Calls);
        Assert.True(_f.Mutes.IsMuted("bob"));
        var bob = BuddiesMenu().CreateNodes().Single(n => n.Header == "Bob (stumm)");
        bob.Child("Stumm aufheben").Click!();

        Assert.Contains("SetMuted bob False", _f.Connection.Calls);
        Assert.False(_f.Mutes.IsMuted("bob"));
    }

    [Fact]
    public void BuddiesMenu_NobodyOnline_ShowsHint()
    {
        _f.Connection.RaiseBuddies(RequestsFixture.Buddy("alice", "Alice"));
        var node = Assert.Single(BuddiesMenu().CreateNodes());
        Assert.Equal("Niemand sonst online", node.Header);
    }

    [Fact]
    public void BuddiesMenu_Disconnected_ShowsStatus()
    {
        _f.Connection.Status = ConnectionStatus.Disconnected;
        Assert.Equal("Keine Verbindung zum Server", Assert.Single(BuddiesMenu().CreateNodes()).Header);
    }

    [Fact]
    public void OpenMenu_Empty_ShowsHint()
    {
        var node = Assert.Single(OpenMenu().CreateNodes());
        Assert.Equal("Keine offenen Anfragen", node.Header);
        Assert.False(node.IsEnabled);
    }

    [Fact]
    public void OpenMenu_PerRequest_AcceptDeclineLater()
    {
        var request = _f.IncomingRequest();
        _f.Connection.RaiseRequest(request);
        _f.Time.Advance(TimeSpan.FromSeconds(30));

        var open = Assert.Single(OpenMenu().CreateNodes());
        Assert.Equal("Offene Anfragen (1)", open.Header);
        var entry = Assert.Single(open.Children);
        Assert.Equal("Bob will Kaffee! (noch 4:30)", entry.Header);
        Assert.Equal(["Annehmen", "Ablehnen", "Später"], entry.Children.Select(n => n.Header));
        Assert.Equal(["5 Min.", "10 Min.", "15 Min."], entry.Child("Später").Children.Select(n => n.Header));

        entry.Child("Später").Child("10 Min.").Click!();

        Assert.Contains($"Respond {request.Id} Later 10", _f.Connection.Calls);
        Assert.Equal("Keine offenen Anfragen", Assert.Single(OpenMenu().CreateNodes()).Header);
    }

    [Fact]
    public async Task ShowPanelMenu_OnlyWithActiveRequest()
    {
        var menu = new ShowPanelMenu(_f.Outgoing, new ResponsePanelController(_f.Outgoing, _f.Panel));
        Assert.Empty(menu.CreateNodes());

        await _f.SendAsync("coffee", null, ("bob", DeliveryState.Delivered));
        Assert.Equal("Antworten anzeigen", Assert.Single(menu.CreateNodes()).Header);
    }
}

public sealed class RequestNotificationsTests : IDisposable
{
    private readonly RequestsFixture _f = new();
    public void Dispose() => _f.Dispose();

    [Fact]
    public void IncomingRequest_ShowsVerb()
    {
        _f.Connection.RaiseRequest(_f.IncomingRequest(type: "cigarette"));
        Assert.Contains(("Coffee Buddy", "Bob will eine rauchen!"), _f.Notifier.Shown);
    }

    [Fact]
    public async Task Cooldown_ShowsRemainingTime()
    {
        _f.Connection.NextSendResult = SendResult.Cooldown(TimeSpan.FromSeconds(191.2));
        await _f.Outgoing.SendAsync("coffee", null);
        Assert.Contains(("Coffee Buddy", "Noch 3:12 Min. bis zur nächsten Anfrage"), _f.Notifier.Shown);
    }

    [Fact]
    public async Task LaterConfirmed_AtSender_ShowsTypeNameAndTime()
    {
        var id = await _f.SendAsync("coffee", null, ("lisa", DeliveryState.Delivered));
        _f.Connection.RaiseLaterConfirmed(id, RequestsFixture.Start.AddMinutes(35), "lisa");
        Assert.Contains(("Verabredet", "Kaffee mit Lisa um 14:35"), _f.Notifier.Shown);
    }

    [Fact]
    public async Task LaterConfirmed_AtResponder_UsesTypeOfAnsweredRequest()
    {
        var request = _f.IncomingRequest(from: "lisa", name: "Lisa", type: "lunch");
        _f.Connection.RaiseRequest(request);
        await _f.Incoming.RespondAsync(request.Id, ResponseKind.Later, 10);

        _f.Connection.RaiseLaterConfirmed(request.Id, RequestsFixture.Start.AddMinutes(10), "lisa");

        Assert.Contains(("Verabredet", "Mittagessen mit Lisa um 14:10"), _f.Notifier.Shown);
    }

    [Fact]
    public void Reminder_ShowsNow()
    {
        _f.Connection.RaiseReminder(Guid.NewGuid(), "lisa", "coffee");
        Assert.Contains(("Coffee Buddy", "Jetzt Kaffee mit Lisa!"), _f.Notifier.Shown);
    }
}

public class RequestTextsTests
{
    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(-5, "0:00")]
    [InlineData(0.2, "0:01")]
    [InlineData(59, "0:59")]
    [InlineData(192, "3:12")]
    [InlineData(900, "15:00")]
    public void Remaining_MinutesAndSeconds(double seconds, string expected) =>
        Assert.Equal(expected, RequestTexts.Remaining(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Error_StripsSignalRPrefix()
    {
        Assert.Equal("Die Anfrage ist nicht mehr gültig",
            RequestTexts.Error(new Exception("An unexpected error occurred invoking 'Respond' on the server. HubException: Die Anfrage ist nicht mehr gültig")));
        Assert.Equal("Timeout", RequestTexts.Error(new Exception("Timeout")));
    }
}
