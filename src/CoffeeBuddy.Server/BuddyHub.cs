using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace CoffeeBuddy.Server;

public class BuddyHub(
    PresenceRegistry registry,
    ProfileStore profiles,
    RequestService requests,
    MessageService messages,
    IOptions<CoffeeBuddyOptions> options,
    TimeProvider time,
    ILogger<BuddyHub> logger) : Hub<IBuddyClient>, IBuddyHub
{
    private const string UserIdKey = "userId";

    public static string UserGroup(string userId) => $"user:{userId.ToLowerInvariant()}";

    private string CurrentUserId =>
        Context.Items.TryGetValue(UserIdKey, out var id) && id is string s
            ? s
            : throw new HubException("Nicht angemeldet");

    public async Task<IReadOnlyList<BuddyInfo>> Join(Profile me)
    {
        if (string.IsNullOrWhiteSpace(me.UserId))
            throw new HubException("Benutzer-Id fehlt");

        Context.Items[UserIdKey] = me.UserId;
        registry.Add(Context.ConnectionId, me, profiles.Upsert(me));
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(me.UserId));
        logger.LogInformation("{UserId} angemeldet ({ConnectionId})", me.UserId, Context.ConnectionId);

        var buddies = registry.Snapshot();
        await Clients.All.BuddiesChanged(buddies);
        await requests.DeliverBuffered(me.UserId);
        return buddies;
    }

    public Task<string> Ping() => Task.FromResult($"pong {time.GetUtcNow().UtcDateTime:O}");

    public Task<IReadOnlyList<RequestType>> GetRequestTypes() =>
        Task.FromResult(options.Value.EffectiveRequestTypes);

    public async Task SetPresence(PresenceState state)
    {
        registry.SetPresence(CurrentUserId, state);
        await Clients.All.BuddiesChanged(registry.Snapshot());
        await requests.DeliverBuffered(CurrentUserId);
    }

    public Task<SendResult> SendRequest(string typeId, string[]? targets) =>
        requests.SendRequest(CurrentUserId, typeId, targets);

    public Task WithdrawRequest(Guid requestId) => requests.WithdrawRequest(CurrentUserId, requestId);

    public Task Respond(Guid requestId, ResponseKind kind, int? laterMinutes) =>
        requests.Respond(CurrentUserId, requestId, kind, laterMinutes);

    public Task AcceptLater(Guid requestId, string responderId) =>
        requests.AcceptLater(CurrentUserId, requestId, responderId);

    public Task SetMuted(string buddyId, bool muted)
    {
        requests.SetMuted(CurrentUserId, buddyId, muted);
        return Task.CompletedTask;
    }

    public Task<MessageResult> SendMessage(string[] targets, Emotion emotion, string text) =>
        messages.SendMessage(CurrentUserId, targets, emotion, text);

    public async Task SaveAvatar(AvatarRecipe recipe)
    {
        var userId = CurrentUserId;
        registry.SetAvatar(userId, profiles.SaveAvatar(userId, recipe ?? new AvatarRecipe()));
        await Clients.All.BuddiesChanged(registry.Snapshot());
    }

    public override Task OnConnectedAsync()
    {
        logger.LogInformation("Verbindung {ConnectionId} geöffnet", Context.ConnectionId);
        return base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        logger.LogInformation("Verbindung {ConnectionId} getrennt", Context.ConnectionId);
        if (Context.Items.TryGetValue(UserIdKey, out var id) && id is string userId
            && registry.Remove(Context.ConnectionId, userId))
            await Clients.All.BuddiesChanged(registry.Snapshot());
        await base.OnDisconnectedAsync(exception);
    }
}
