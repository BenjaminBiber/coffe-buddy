using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace CoffeeBuddy.Server;

public class BuddyHub(
    PresenceRegistry registry,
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
        registry.Add(Context.ConnectionId, me);
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(me.UserId));
        logger.LogInformation("{UserId} angemeldet ({ConnectionId})", me.UserId, Context.ConnectionId);

        var buddies = registry.Snapshot();
        await Clients.All.BuddiesChanged(buddies);
        return buddies;
    }

    public Task<string> Ping() => Task.FromResult($"pong {time.GetUtcNow().UtcDateTime:O}");

    public Task<IReadOnlyList<RequestType>> GetRequestTypes() =>
        Task.FromResult(options.Value.EffectiveRequestTypes);

    public async Task SetPresence(PresenceState state)
    {
        registry.SetPresence(CurrentUserId, state);
        await Clients.All.BuddiesChanged(registry.Snapshot());
    }

    public Task<SendResult> SendRequest(string typeId, string[]? targets) => throw NotYet();
    public Task WithdrawRequest(Guid requestId) => throw NotYet();
    public Task Respond(Guid requestId, ResponseKind kind, int? laterMinutes) => throw NotYet();
    public Task AcceptLater(Guid requestId, string responderId) => throw NotYet();
    public Task SetMuted(string buddyId, bool muted) => throw NotYet();
    public Task SaveAvatar(AvatarRecipe recipe) => throw NotYet();

    private HubException NotYet()
    {
        _ = CurrentUserId;
        return new HubException("Noch nicht verfügbar");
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
