namespace CoffeeBuddy.Shared;

/// <summary>Kostenpflichtige Avatar-Option: <paramref name="Field"/> ist das Rezept-Feld (z. B. „top“).</summary>
public sealed record PremiumOption(string Field, string Id, string Price);

/// <summary>
/// Kostenpflichtige Avatar-Optionen. Freigeschaltet wird je Nutzer mit einem Code (<see cref="IBuddyHub.RedeemUnlockCode"/>);
/// der Server entfernt gesperrte Optionen beim Speichern (<see cref="WithoutLocked"/>).
/// </summary>
public static class AvatarShop
{
    public static IReadOnlyList<PremiumOption> Premium { get; } = [new("top", "maid", "9,99 €")];

    /// <summary>Preis der Option oder null, wenn sie frei ist.</summary>
    public static string? PriceOf(string field, string id) =>
        Premium.FirstOrDefault(p => p.Field == field && p.Id == id)?.Price;

    public static bool IsLocked(string field, string id, IReadOnlyCollection<string> unlocked) =>
        PriceOf(field, id) is not null && !unlocked.Contains(id);

    /// <summary>Ersetzt nicht freigeschaltete Optionen durch den Standard.</summary>
    public static AvatarRecipe WithoutLocked(AvatarRecipe recipe, IReadOnlyCollection<string> unlocked)
    {
        var d = new AvatarRecipe();
        foreach (var p in Premium)
        {
            if (unlocked.Contains(p.Id)) continue;
            recipe = p.Field switch
            {
                "hair" when recipe.Hair == p.Id => recipe with { Hair = d.Hair },
                "beard" when recipe.Beard == p.Id => recipe with { Beard = d.Beard },
                "glasses" when recipe.Glasses == p.Id => recipe with { Glasses = d.Glasses },
                "hat" when recipe.Hat == p.Id => recipe with { Hat = d.Hat },
                "neck" when recipe.Neck == p.Id => recipe with { Neck = d.Neck },
                "extra" when recipe.Extra == p.Id => recipe with { Extra = d.Extra },
                "top" when recipe.Top == p.Id => recipe with { Top = d.Top },
                "pants" when recipe.Pants == p.Id => recipe with { Pants = d.Pants },
                "legs" when recipe.Legs == p.Id => recipe with { Legs = d.Legs },
                "item" when recipe.Item == p.Id => recipe with { Item = d.Item },
                _ => recipe,
            };
        }
        return recipe;
    }
}

public enum RedeemStatus
{
    /// <summary>Freigeschaltet (auch, wenn derselbe Nutzer den Code schon einmal eingelöst hat).</summary>
    Ok,
    /// <summary>Kein gültiger Code.</summary>
    Invalid,
    /// <summary>Gültig, aber schon von jemand anderem eingelöst.</summary>
    Used,
}

/// <param name="Item">Freigeschaltete Option bei <see cref="RedeemStatus.Ok"/>.</param>
public record RedeemResult(RedeemStatus Status, string? Item);
