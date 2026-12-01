using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client;

public enum ConnectionStatus { Disconnected, Connecting, Connected }

/// <summary>
/// SignalR-Verbindung zum Server: Team-Schlüssel im Header, automatisches Wiederverbinden
/// (<see cref="ReconnectPolicy"/>) plus Neustart-Schleife, nach jedem (Re)Connect automatisch <c>Join</c>.
/// Ereignisse des Servers (<see cref="IBuddyClient"/>) werden als C#-Events weitergereicht – Aufruf auf einem Hintergrund-Thread.
/// </summary>
public sealed class BuddyConnection : IBuddyConnection, IHostedService, IAsyncDisposable
{
    private readonly HubConnection _hub;
    private volatile Profile _me;
    private readonly ILogger<BuddyConnection> _logger;
    private readonly CommandLine _cli;
    private readonly AppSettings _settings;
    private readonly CancellationTokenSource _stop = new();
    private Task _runLoop = Task.CompletedTask;

    public BuddyConnection(CommandLine cli, AppSettings settings, ILogger<BuddyConnection> logger)
        : this(cli, settings, logger, configureHttp: null)
    {
    }

    /// <param name="configureHttp">Zusätzliche Verbindungsoptionen (Tests: Handler des TestServers).</param>
    internal BuddyConnection(CommandLine cli, AppSettings settings, ILogger<BuddyConnection> logger,
        Action<Microsoft.AspNetCore.Http.Connections.Client.HttpConnectionOptions>? configureHttp)
    {
        _logger = logger;
        _cli = cli;
        _settings = settings;
        _me = new Profile(cli.UserId, settings.DisplayName);
        _hub = new HubConnectionBuilder()
            .WithUrl(settings.ServerUrl.TrimEnd('/') + HubRoutes.Buddy, o =>
            {
                // Ohne Code landet man im offenen Bereich „Alle“.
                if (!settings.IsLobby) o.Headers[HubRoutes.RoomCodeHeader] = settings.RoomCode;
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

    public Task<MessageResult> SendMessageAsync(string[] targets, Emotion emotion, string text) =>
        _hub.InvokeAsync<MessageResult>(nameof(IBuddyHub.SendMessage), targets, emotion, text);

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
                _logger.LogWarning("Verbindung zu {Url} fehlgeschlagen: {Message}", HubRoutes.Buddy, ex.Message);
                SetStatus(ConnectionStatus.Disconnected);
            }
        }
    }

    private async Task JoinAsync()
    {
        try
        {
            var buddies = await _hub.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), _me);
            _logger.LogInformation("Angemeldet als {UserId}, {Count} online", _me.UserId, buddies.Count);
            SetStatus(ConnectionStatus.Connected);
            BuddiesChanged?.Invoke(buddies);
            _ = RefreshRoomNameAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Join fehlgeschlagen");
            throw;
        }
    }

    /// <summary>Übernimmt den Raum-Namen vom Server (z. B. nach dem Umstieg vom alten Team-Schlüssel, da fehlt er noch).</summary>
    private async Task RefreshRoomNameAsync()
    {
        try
        {
            var room = await _hub.InvokeAsync<RoomInfo>(nameof(IBuddyHub.GetRoom));
            if (room.Name == _settings.RoomName) return;
            _settings.RoomName = room.Name;
            _settings.Remember(_settings.CurrentRoom);
            _settings.Save(_cli.DataDir);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Raum-Name nicht abgefragt");
        }
    }

    private void SetStatus(ConnectionStatus status)
    {
        if (Status == status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }

    private int _disposed;

    /// <summary>Mehrfach aufrufbar: der DI-Container kennt die Instanz unter drei Registrierungen und entsorgt sie entsprechend oft.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _stop.Cancel();
        await _hub.DisposeAsync();
        _stop.Dispose();
    }
}

public static class BuddyConnectionServiceCollectionExtensions
{
    public static IServiceCollection AddBuddyConnection(this IServiceCollection services) => services
        .AddSingleton<BuddyConnection>()
        .AddSingleton<IBuddyConnection>(sp => sp.GetRequiredService<BuddyConnection>())
        .AddHostedService(sp => sp.GetRequiredService<BuddyConnection>());
}
