using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using CoffeeBuddy.Server;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.Options;

// Freischalt-Codes erzeugen statt den Server zu starten: unlock-codes <option> <anzahl>
if (args is ["unlock-codes", var unlockItem, var countText, ..])
{
    var config = WebApplication.CreateBuilder(args[3..]).Configuration;
    var secret = config.GetSection(CoffeeBuddyOptions.Section).Get<CoffeeBuddyOptions>()?.UnlockSecret ?? "";
    if (!int.TryParse(countText, out var count) || count < 1)
    {
        Console.Error.WriteLine("Aufruf: unlock-codes <option> <anzahl>, z. B. unlock-codes maid 10");
        return 1;
    }
    try
    {
        foreach (var code in UnlockCodes.Generate(secret, unlockItem, count)) Console.WriteLine(code);
        return 0;
    }
    catch (ArgumentException ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<CoffeeBuddyOptions>()
    .Bind(builder.Configuration.GetSection(CoffeeBuddyOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(_ => new SqliteDatabase(
    builder.Configuration.GetConnectionString("Db") ?? SqliteDatabase.DefaultConnectionString));
builder.Services.AddSingleton(sp =>
{
    var o = sp.GetRequiredService<IOptions<CoffeeBuddyOptions>>().Value;
    var store = new RoomStore(sp.GetRequiredService<SqliteDatabase>(), sp.GetRequiredService<TimeProvider>(), o.OpenLobby);
    if (!string.IsNullOrWhiteSpace(o.TeamKey))
        store.EnsureLegacy(o.TeamKey, o.TeamName);
    return store;
});
builder.Services.AddSingleton<RoomManager>();
builder.Services.AddSingleton<UnlockStore>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IGifSearch, GiphyGifSearch>(c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddHealthChecks();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RoomRoutes.Rooms, http =>
    {
        var perMinute = Math.Max(1, http.RequestServices.GetRequiredService<IOptions<CoffeeBuddyOptions>>().Value.RoomsPerMinute);
        return RateLimitPartition.GetFixedWindowLimiter("create-room", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = perMinute,
            Window = TimeSpan.FromMinutes(1),
        });
    });
});
builder.Services.AddSignalR()
    .AddJsonProtocol(o => CoffeeBuddyJson.Configure(o.PayloadSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(o => CoffeeBuddyJson.Configure(o.SerializerOptions));

var app = builder.Build();

app.MapHealthChecks("/health");
app.UseRateLimiter();

// Neuen Raum anlegen: liefert den Code einmalig zurück (gespeichert wird nur sein Hash).
app.MapPost(RoomRoutes.Rooms, (CreateRoomRequest body, HttpRequest request, RoomStore rooms, IOptions<CoffeeBuddyOptions> options) =>
{
    var required = options.Value.CreateRoomKey;
    if (required.Length > 0)
    {
        var given = request.Headers[RoomRoutes.CreateKeyHeader].ToString();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(required)))
            return Results.Problem("Auf diesem Server darf nicht jeder Räume erstellen.", statusCode: StatusCodes.Status403Forbidden);
    }
    try
    {
        var (room, code) = rooms.Create(body.Name);
        return Results.Ok(new CreatedRoom(room.Id, room.Name, code));
    }
    catch (ArgumentException ex)
    {
        return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
    }
}).RequireRateLimiting(RoomRoutes.Rooms);

// Raum zum Code prüfen (Beitreten): 200 mit Name oder 401.
app.MapGet(RoomRoutes.Current, (HttpRequest request, RoomStore rooms) =>
    rooms.Find(request) is { } room ? Results.Ok(new RoomInfo(room.Id, room.Name)) : Results.Unauthorized());

app.UseMiddleware<RoomCodeMiddleware>();
app.MapHub<BuddyHub>(HubRoutes.Buddy);

app.Run();
return 0;

public partial class Program;
