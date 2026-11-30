using CoffeeBuddy.Server;
using CoffeeBuddy.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<CoffeeBuddyOptions>()
    .Bind(builder.Configuration.GetSection(CoffeeBuddyOptions.Section))
    .Validate(o => !string.IsNullOrWhiteSpace(o.TeamKey), "CoffeeBuddy:TeamKey fehlt.")
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PresenceRegistry>();
builder.Services.AddSingleton(_ => new SqliteDatabase(
    builder.Configuration.GetConnectionString("Db") ?? SqliteDatabase.DefaultConnectionString));
builder.Services.AddSingleton<ProfileStore>();
builder.Services.AddSingleton<IMuteStore, SqliteMuteStore>();
builder.Services.AddSingleton<IRequestNotifier, HubRequestNotifier>();
builder.Services.AddSingleton<RequestService>();
builder.Services.AddSingleton<MessageService>();
builder.Services.AddHealthChecks();
builder.Services.AddSignalR()
    .AddJsonProtocol(o => CoffeeBuddyJson.Configure(o.PayloadSerializerOptions));

var app = builder.Build();

app.MapHealthChecks("/health");
app.UseMiddleware<TeamKeyMiddleware>();
app.MapHub<BuddyHub>(HubRoutes.Buddy);

app.Run();

public partial class Program;
