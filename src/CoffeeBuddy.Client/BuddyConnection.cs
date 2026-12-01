using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client;

public enum ConnectionStatus { Disconnected, Connecting, Connected }

/// <summary>
/// SignalR-Verbindung in einen Raum: Raum-Code im Header, automatisches Wiederverbinden
/// (<see cref="ReconnectPolicy"/>) plus Neustart-Schleife, nach jedem (Re)Connect automatisch <c>Join</c>.
/// Ereignisse des Servers (<see cref="IBuddyClient"/>) werden als C#-Events weitergereicht – Aufruf auf einem Hintergrund-Thread.
/// Mehrere Räume gleichzeitig fasst <see cref="RoomConnections"/> zusammen.
/// </summary>
public sealed class BuddyConnection : IBuddyConnection, IAsyncDisposable
{
    private readonly HubConnection _hub;
    private volatile Profile _me;
    private readonly ILogger<BuddyConnection> _logger;
    private readonly CancellationTokenSource _stop = new();
    private Task _runLoop = Task.CompletedTask;

    /// <param name="configureHttp">Zusätzliche Verbindungsoptionen (Tests: Handler des TestServers).</param>
    public BuddyConnection(SavedRoom room, Profile me, ILogger<BuddyConnection> logger,
        Action<Microsoft.AspNetCore.Http.Connections.Client.HttpConnectionOptions>? configureHttp = null)
    {
        _logger = logger;
        Room = room;
        _me = me;
        _hub = new HubConnectionBuilder()
            .WithUrl(room.ServerUrl.TrimEnd('/') + HubRoutes.Buddy, o =>
            {
                // Ohne Code landet man im offenen Bereich „Alle“.
                if (!room.IsLobby) o.Headers[HubRoutes.RoomCodeHeader] = room.Code;
                configureHttp?.Invoke(o);
            })
            .AddJsonProtocol(o => CoffeeBuddyJson.Configure(o.PayloadSerializerOptions))
            .WithAutomaticReconnect(new ReconnectPolicy())
            .Build();

        _hub.On<IReadOnlyList<BuddyInfo>>(nameof(IBuddyClient.BuddiesChanged), b => BuddiesChanged?.Invoke(b));
        _hub.On<BuddyRequest>(nameof(IBuddyClient.ReceiveRequest), r => RequestReceived?.Invoke(r));
        _hub.On<Guid>(nameof(IBuddyClient.RequestWithdrawn), id => RequestWithdrawn?.Invoke(id));
        _hub.On<Guid, string, DeliveryState>(nameof(IBuddyClient.RecipientStatus), (id, who, s) => RecipientStatus?.Invoke(id, who, s));
        _hub.On<Guid, BuddyResponse>(nameof(IBuddyClient.ReceiveResponse), (id, r) => ResponseReceived?.Invoke(id, r));
        _hub.On<Guid, DateTimeOffset, string>(nameof(IBuddyClient.LaterConfirmed), (id, at, with) => LaterConfirmed?.Invoke(id, at, with));
        _hub.On<Guid, string, string>(nameof(IBuddyClient.Reminder), (id, with, type) => Reminder?.Invoke(id, with, type));
        _hub.On<BuddyMessage>(nameof(IBuddyClient.ReceiveMessage), m => MessageReceived?.Invoke(m));

        _hub.Reconnecting += _ => { SetStatus(ConnectionStatus.Connecting); return Task.CompletedTask; };
        _hub.Reconnected += async _ => await JoinAsync();
        _hub.Closed += ex =>
        {
            SetStatus(ConnectionStatus.Disconnected);
            if (!_stop.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Verbindung geschlossen, starte neu");
                _runLoop = RunAsync(_stop.Token);
            }
            return Task.CompletedTask;
        };
    }

    /// <summary>Raum dieser Verbindung (wie beim Start übergeben).</summary>
    public SavedRoom Room { get; }

    public ConnectionStatus Status { get; private set; } = ConnectionStatus.Disconnected;
    public Profile Me => _me;

    public event Action<ConnectionStatus>? StatusChanged;
    public event Action<IReadOnlyList<BuddyInfo>>? BuddiesChanged;
    public event Action<BuddyRequest>? RequestReceived;
    public event Action<Guid>? RequestWithdrawn;
    public event Action<Guid, string, DeliveryState>? RecipientStatus;
    public event Action<Guid, BuddyResponse>? ResponseReceived;
    public event Action<Guid, DateTimeOffset, string>? LaterConfirmed;
    public event Action<Guid, string, string>? Reminder;
    public event Action<BuddyMessage>? MessageReceived;

    /// <summary>Direkter Zugriff auf Hub-Methoden für Features (z. B. <c>InvokeAsync&lt;string&gt;("Ping")</c>).</summary>
    public HubConnection Hub => _hub;

    /// <summary>Raum laut Server (Name kann sich geändert haben).</summary>
    public Task<RoomInfo> GetRoomAsync() => _hub.InvokeAsync<RoomInfo>(nameof(IBuddyHub.GetRoom));

    public Task<string> PingAsync() => _hub.InvokeAsync<string>(nameof(IBuddyHub.Ping));

    public Task<IReadOnlyList<RequestType>> GetRequestTypesAsync() =>
        _hub.InvokeAsync<IReadOnlyList<RequestType>>(nameof(IBuddyHub.GetRequestTypes));

    public Task<SendResult> SendRequestAsync(string typeId, string[]? targets) =>
        _hub.InvokeAsync<SendResult>(nameof(IBuddyHub.SendRequest), typeId, targets);

    public Task WithdrawRequestAsync(Guid requestId) =>
        _hub.InvokeAsync(nameof(IBuddyHub.WithdrawRequest), requestId);

    public Task RespondAsync(Guid requestId, ResponseKind kind, int? laterMinutes) =>
        _hub.InvokeAsync(nameof(IBuddyHub.Respond), requestId, kind, laterMinutes);

    public Task AcceptLaterAsync(Guid requestId, string responderId) =>
        _hub.InvokeAsync(nameof(IBuddyHub.AcceptLater), requestId, responderId);

    public Task SetMutedAsync(string buddyId, bool muted) =>
        _hub.InvokeAsync(nameof(IBuddyHub.SetMuted), buddyId, muted);

    public Task SaveAvatarAsync(AvatarRecipe recipe) =>
        _hub.InvokeAsync(nameof(IBuddyHub.SaveAvatar), recipe);

    public Task<IReadOnlyList<string>> GetUnlocksAsync() =>
        _hub.InvokeAsync<IReadOnlyList<string>>(nameof(IBuddyHub.GetUnlocks));

    public Task<RedeemResult> RedeemUnlockCodeAsync(string code) =>
        _hub.InvokeAsync<RedeemResult>(nameof(IBuddyHub.RedeemUnlockCode), code);

    public Task<MessageResult> SendMessageAsync(string[] targets, Emotion emotion, string text, string? gifId = null) =>
        gifId is null
            ? _hub.InvokeAsync<MessageResult>(nameof(IBuddyHub.SendMessage), targets, emotion, text)
            : _hub.InvokeAsync<MessageResult>(nameof(IBuddyHub.SendGifMessage), targets, emotion, text, gifId);

    public Task<IReadOnlyList<GifInfo>> SearchGifsAsync(string query) =>
        _hub.InvokeAsync<IReadOnlyList<GifInfo>>(nameof(IBuddyHub.SearchGifs), query);

    public async Task SetDisplayNameAsync(string displayName)
    {
        if (_me.DisplayName == displayName) return;
        _me = _me with { DisplayName = displayName };
        if (_hub.State == HubConnectionState.Connected) await JoinAsync();
    }

    public Task SetPresenceAsync(PresenceState state) =>
        _hub.InvokeAsync(nameof(IBuddyHub.SetPresence), state);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _runLoop = RunAsync(_stop.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stop.CancelAsync();
        try { await _hub.StopAsync(cancellationToken); } catch (Exception ex) { _logger.LogDebug(ex, "Stop fehlgeschlagen"); }
        try { await _runLoop; } catch (OperationCanceledException) { }
    }

    /// <summary>Startet, bis es klappt (Wartezeiten wie beim Wiederverbinden), und meldet sich dann an.</summary>
    private async Task RunAsync(CancellationToken ct)
    {
        for (long attempt = 0; !ct.IsCancellationRequested; attempt++)
        {
            await Task.Delay(ReconnectPolicy.DelayFor(attempt), ct);
            if (_hub.State != HubConnectionState.Disconnected) return;
            SetStatus(ConnectionStatus.Connecting);
            try
            {
                await _hub.StartAsync(ct);
                await JoinAsync();
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                _logger.LogWarning("Verbindung zu {Room} ({Url}) fehlgeschlagen: {Message}", Room.Name, Room.ServerUrl, ex.Message);
                SetStatus(ConnectionStatus.Disconnected);
            }
        }
    }

    private async Task JoinAsync()
    {
        try
        {
            var buddies = await _hub.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), _me);
            _logger.LogInformation("Angemeldet als {UserId} in {Room}, {Count} online", _me.UserId, Room.Name, buddies.Count);
            SetStatus(ConnectionStatus.Connected);
            BuddiesChanged?.Invoke(buddies);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Join in {Room} fehlgeschlagen", Room.Name);
            throw;
        }
    }

    private void SetStatus(ConnectionStatus status)
    {
        if (Status == status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }

    private int _disposed;

    /// <summary>Mehrfach aufrufbar.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        await _hub.DisposeAsync();
        _stop.Dispose();
    }
}

