using System.Text.RegularExpressions;

namespace CoffeeBuddy.Shared;

/// <summary>Avatar-Rezept wie „Rezept kopieren“ im Konfigurator; Defaults = DEFAULT aus tools/sprite-lab/rig.js.</summary>
public sealed record AvatarRecipe
{
    public string Name { get; init; } = "Ben";
    public string Hair { get; init; } = "messy";
    public string Beard { get; init; } = "none";
    public string Glasses { get; init; } = "none";
    public string Hat { get; init; } = "none";
    public string Neck { get; init; } = "none";
    public string Extra { get; init; } = "none";
    public string Top { get; init; } = "sweater";
    public string Pants { get; init; } = "long";
    public string Legs { get; init; } = "none";
    public string Item { get; init; } = "coffee";
    /// <summary>Lieblingsgetränk: kommt statt Wasser, wenn man den Getränke-Typ (<see cref="RequestType.DrinkId"/>) schickt.</summary>
    public string Drink { get; init; } = RequestType.DrinkId;
    public AvatarColors Colors { get; init; } = new();

    /// <summary>Ersetzt unbekannte IDs und ungültige Farben durch die Defaults.</summary>
    public AvatarRecipe Sanitize()
    {
        var d = new AvatarRecipe();
        var c = Colors ?? d.Colors;
        return new AvatarRecipe
        {
            Name = string.IsNullOrWhiteSpace(Name) ? d.Name : Name,
            Hair = Pick(AvatarCatalog.Hairstyles, Hair, d.Hair),
            Beard = Pick(AvatarCatalog.Beards, Beard, d.Beard),
            Glasses = Pick(AvatarCatalog.Glasses, Glasses, d.Glasses),
            Hat = Pick(AvatarCatalog.Hats, Hat, d.Hat),
            Neck = Pick(AvatarCatalog.Neck, Neck, d.Neck),
            Extra = Pick(AvatarCatalog.Extras, Extra, d.Extra),
            Top = Pick(AvatarCatalog.Tops, Top, d.Top),
            Pants = Pick(AvatarCatalog.PantsStyles, Pants, d.Pants),
            Legs = Pick(AvatarCatalog.Legwear, Legs, d.Legs),
            Item = Pick(AvatarCatalog.Items, Item, d.Item),
            Drink = Pick(AvatarCatalog.Drinks, Drink, d.Drink),
            Colors = new AvatarColors
            {
                Skin = Color(c.Skin, d.Colors.Skin),
                Hair = Color(c.Hair, d.Colors.Hair),
                Top = Color(c.Top, d.Colors.Top),
                Pants = Color(c.Pants, d.Colors.Pants),
                Shoes = Color(c.Shoes, d.Colors.Shoes),
                Accent = Color(c.Accent, d.Colors.Accent),
            },
        };
    }

    private static string Pick(IReadOnlyList<AvatarOption> options, string? id, string fallback) =>
        id is not null && options.Any(o => o.Id == id) ? id : fallback;

    private static string Color(string? value, string fallback) =>
        value is not null && HexColor.IsMatch(value) ? value.ToLowerInvariant() : fallback;

    private static readonly Regex HexColor = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);
}

public sealed record AvatarColors
{
    public string Skin { get; init; } = "#fccc8c";
    public string Hair { get; init; } = "#663d31";
    public string Top { get; init; } = "#3c74a4";
    public string Pants { get; init; } = "#62a6ba";
    public string Shoes { get; init; } = "#335a86";
    public string Accent { get; init; } = "#e9b949";
}
