using CoffeeBuddy.Shared;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeBuddy.Server.Tests;

/// <summary>Premium-Optionen: Code-Format, Einlösen und dass der Server gesperrte Outfits nicht speichert.</summary>
public class UnlockCodeTests
{
    private const string Secret = "geheim";

    [Fact]
    public void Generate_CodesVerifyForTheirOption_InAnySpelling()
    {
        var codes = UnlockCodes.Generate(Secret, "maid", 5);

        Assert.Equal(5, codes.Distinct().Count());
        foreach (var code in codes)
        {
            Assert.Matches("^[0-9A-Z]{4}-[0-9A-Z]{4}-[0-9A-Z]{4}-[0-9A-Z]{4}$", code);
            Assert.Equal(("maid", code), UnlockCodes.Verify(Secret, code));
            Assert.Equal(("maid", code), UnlockCodes.Verify(Secret, $" {code.Replace("-", "").ToLowerInvariant()} "));
        }
    }

    [Fact]
    public void Verify_RejectsTamperedForeignAndMalformedCodes()
    {
        var code = UnlockCodes.Generate(Secret, "maid", 1)[0];
        var tampered = (code[0] == 'A' ? "B" : "A") + code[1..];

        Assert.Null(UnlockCodes.Verify(Secret, tampered));
        Assert.Null(UnlockCodes.Verify("anderes-geheimnis", code));
        Assert.Null(UnlockCodes.Verify("", code));
        Assert.Null(UnlockCodes.Verify(Secret, "ABCD-EFGH"));
        Assert.Null(UnlockCodes.Verify(Secret, "UUUU-UUUU-UUUU-UUUU"));   // U kommt in Crockford-Base32 nicht vor
        Assert.Null(UnlockCodes.Verify(Secret, null));
    }

    [Fact]
    public void Generate_NeedsSecretAndPremiumOption()
    {
        Assert.Throws<ArgumentException>(() => UnlockCodes.Generate("", "maid", 1));
        Assert.Throws<ArgumentException>(() => UnlockCodes.Generate(Secret, "hoodie", 1));
    }

    [Fact]
    public void WithoutLocked_ReplacesLockedTop_KeepsUnlockedAndFreeOptions()
    {
        var maid = new AvatarRecipe { Top = "maid", Hair = "bob" };

        Assert.Equal(maid with { Top = "sweater" }, AvatarShop.WithoutLocked(maid, []));
        Assert.Equal(maid, AvatarShop.WithoutLocked(maid, ["maid"]));
        Assert.Equal(new AvatarRecipe { Top = "hoodie" }, AvatarShop.WithoutLocked(new AvatarRecipe { Top = "hoodie" }, []));
        Assert.Equal("9,99 €", AvatarShop.PriceOf("top", "maid"));
        Assert.Null(AvatarShop.PriceOf("top", "hoodie"));
    }

    [Fact]
    public void PremiumOptions_AreInTheCatalog()
    {
        foreach (var p in AvatarShop.Premium)
            Assert.Contains(p.Field switch { "top" => AvatarCatalog.Tops, _ => throw new InvalidOperationException(p.Field) }, o => o.Id == p.Id);
    }
}

public class UnlockHubTests : IAsyncDisposable
{
    private readonly HubFactory _factory = new();

    private async Task<HubConnection> Join(string userId)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, HubRoutes.Buddy), HttpTransportType.LongPolling, o =>
            {
                o.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                o.Headers[HubRoutes.RoomCodeHeader] = HubFactory.Key;
            })
            .AddJsonProtocol(o => CoffeeBuddyJson.Configure(o.PayloadSerializerOptions))
            .Build();
        await connection.StartAsync();
        await connection.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile(userId, userId));
        return connection;
    }

    private static Task<RedeemResult> Redeem(HubConnection c, string code) =>
        c.InvokeAsync<RedeemResult>(nameof(IBuddyHub.RedeemUnlockCode), code);

    private static Task<IReadOnlyList<string>> Unlocks(HubConnection c) =>
        c.InvokeAsync<IReadOnlyList<string>>(nameof(IBuddyHub.GetUnlocks));

    private static async Task<AvatarRecipe?> SaveAndRead(HubConnection c, string userId, AvatarRecipe recipe)
    {
        await c.InvokeAsync(nameof(IBuddyHub.SaveAvatar), recipe);
        var buddies = await c.InvokeAsync<IReadOnlyList<BuddyInfo>>(nameof(IBuddyHub.Join), new Profile(userId, userId));
        return buddies.Single(b => b.UserId == userId).Avatar;
    }

    [Fact]
    public async Task Code_UnlocksOnlyForTheFirstUser_AndOnlyThenTheOutfitIsSaved()
    {
        await using var alice = await Join("alice");
        await using var bob = await Join("bob");
        var code = UnlockCodes.Generate(HubFactory.UnlockSecret, "maid", 1)[0];

        Assert.Equal("sweater", (await SaveAndRead(alice, "alice", new AvatarRecipe { Top = "maid" }))!.Top);   // noch gesperrt
        Assert.Empty(await Unlocks(alice));

        Assert.Equal(new RedeemResult(RedeemStatus.Ok, "maid"), await Redeem(alice, code.ToLowerInvariant()));
        Assert.Equal(new RedeemResult(RedeemStatus.Ok, "maid"), await Redeem(alice, code));   // nochmal: bleibt Ok
        Assert.Equal(new RedeemResult(RedeemStatus.Used, null), await Redeem(bob, code));
        Assert.Equal(new RedeemResult(RedeemStatus.Invalid, null), await Redeem(bob, "AAAA-BBBB-CCCC-DDDD"));

        Assert.Equal(["maid"], await Unlocks(alice));
        Assert.Empty(await Unlocks(bob));
        Assert.Equal("maid", (await SaveAndRead(alice, "alice", new AvatarRecipe { Top = "maid" }))!.Top);
        Assert.Equal("sweater", (await SaveAndRead(bob, "bob", new AvatarRecipe { Top = "maid" }))!.Top);
    }

    [Fact]
    public async Task TooManyWrongCodes_StopCheckingOnThisConnection()
    {
        await using var carol = await Join("carol");
        for (var i = 0; i < 10; i++) await Redeem(carol, "AAAA-BBBB-CCCC-DDDD");
        var valid = UnlockCodes.Generate(HubFactory.UnlockSecret, "maid", 1)[0];

        Assert.Equal(RedeemStatus.Invalid, (await Redeem(carol, valid)).Status);

        await using var again = await Join("carol");   // neue Verbindung zählt neu
        Assert.Equal(RedeemStatus.Ok, (await Redeem(again, valid)).Status);
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
