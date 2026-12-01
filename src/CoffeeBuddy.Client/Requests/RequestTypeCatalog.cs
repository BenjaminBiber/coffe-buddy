using CoffeeBuddy.Shared;
using Microsoft.Extensions.Logging;

namespace CoffeeBuddy.Client.Requests;

/// <summary>Anfragetypen des Servers; nach jedem Join neu geladen, bis dahin <see cref="RequestType.Defaults"/>.</summary>
public sealed class RequestTypeCatalog
{
    private readonly IBuddyConnection _connection;
    private readonly ILogger<RequestTypeCatalog> _logger;
    private IReadOnlyList<RequestType> _types = RequestType.Defaults;

    public RequestTypeCatalog(IBuddyConnection connection, ILogger<RequestTypeCatalog> logger)
    {
        _connection = connection;
        _logger = logger;
        connection.StatusChanged += s => { if (s == ConnectionStatus.Connected) _ = LoadAsync(); };
    }

    public IReadOnlyList<RequestType> Types => Volatile.Read(ref _types);

    public RequestType? Find(string typeId) => Types.FirstOrDefault(t => t.Id == typeId);

    /// <summary>Bezeichnung („Kaffee“, beim Getränk das Lieblingsgetränk des Absenders), bei unbekanntem Typ die Id.</summary>
    public string LabelOf(string typeId, AvatarRecipe? sender = null) => Find(typeId)?.For(sender).Label ?? typeId;

    public async Task LoadAsync()
    {
        try
        {
            var types = await _connection.GetRequestTypesAsync();
            if (types.Count > 0) Volatile.Write(ref _types, types);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Anfragetypen konnten nicht geladen werden");
        }
    }
}
