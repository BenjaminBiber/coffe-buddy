namespace CoffeeBuddy.Shared;

public sealed record AvatarOption(string Id, string Label);

/// <summary>Gültige Avatar-IDs mit Labels und Reihenfolge wie in tools/sprite-lab/rig.js.</summary>
public static class AvatarCatalog
{
    private static AvatarOption[] L(params (string Id, string Label)[] o) => o.Select(x => new AvatarOption(x.Id, x.Label)).ToArray();

    public static IReadOnlyList<AvatarOption> Hairstyles { get; } = L(
        ("messy", "Wuschelig"), ("short", "Kurz"), ("sidepart", "Seitenscheitel"), ("quiff", "Tolle"),
        ("buzz", "Raspelkurz"), ("curly", "Locken"), ("afro", "Afro"), ("bob", "Bob"), ("long", "Lang"),
        ("wavy", "Wellen"), ("braid", "Flechtzopf"), ("pigtails", "Zöpfe"), ("ponytail", "Zopf"), ("bun", "Dutt"), ("spacebuns", "Space-Buns"), ("mohawk", "Irokese"), ("spiky", "Stachelig"),
        ("mullet", "Vokuhila"), ("bowl", "Topfschnitt"), ("undercut", "Undercut"), ("curtains", "Mittelscheitel"),
        ("dreads", "Dreadlocks"), ("topknot", "Samurai-Knoten"), ("sides", "Halbglatze"), ("none", "Glatze"));

    public static IReadOnlyList<AvatarOption> Beards { get; } = L(
        ("none", "Kein Bart"), ("stubble", "Stoppeln"), ("mustache", "Schnurrbart"), ("goatee", "Kinnbart"), ("full", "Vollbart"),
        ("handlebar", "Zwirbelbart"), ("sideburns", "Koteletten"), ("chinstrap", "Kinnriemen"), ("longbeard", "Rauschebart"),
        ("pencil", "Oberlippenbärtchen"), ("soulpatch", "Unterlippenbart"), ("vandyke", "Van Dyke"), ("viking", "Wikingerbart"));

    public static IReadOnlyList<AvatarOption> Glasses { get; } = L(
        ("none", "Keine"), ("round", "Rund"), ("square", "Eckig"), ("sun", "Sonnenbrille"), ("monocle", "Monokel"), ("patch", "Augenklappe"),
        ("heart", "Herzbrille"), ("anaglyph", "3D-Brille"), ("browline", "Hornbrille"), ("visor", "Cyber-Visor"),
        ("aviator", "Pilotenbrille"), ("cateye", "Katzenaugenbrille"), ("ski", "Skibrille"), ("pixel", "Pixel-Brille"));

    public static IReadOnlyList<AvatarOption> Hats { get; } = L(
        ("none", "Keine"), ("beanie", "Mütze"), ("pompom", "Bommelmütze"), ("cap", "Cap"),
        ("tophat", "Zylinder"), ("cowboy", "Cowboyhut"), ("crown", "Krone"), ("chef", "Kochmütze"),
        ("santa", "Weihnachtsmütze"), ("party", "Partyhut"), ("headband", "Stirnband"), ("bow", "Schleife"), ("headphones", "Kopfhörer"),
        ("catears", "Katzenohren"), ("wizard", "Zauberhut"), ("viking", "Wikingerhelm"), ("beret", "Baskenmütze"), ("halo", "Heiligenschein"),
        ("bucket", "Fischerhut"), ("pirate", "Piratenhut"), ("flowers", "Blumenkranz"), ("antlers", "Rentiergeweih"), ("propeller", "Propellermütze"));

    public static IReadOnlyList<AvatarOption> Neck { get; } = L(
        ("none", "Nichts"), ("scarf", "Schal"), ("tie", "Krawatte"), ("bowtie", "Fliege"), ("badge", "Ausweis"), ("necklace", "Kette"), ("diamonds", "Diamantkette"),
        ("lei", "Blumenkette"), ("cape", "Umhang"), ("bandana", "Halstuch"), ("medal", "Medaille"),
        ("pearls", "Perlenkette"), ("bell", "Glöckchen"), ("whistle", "Trillerpfeife"), ("camera", "Kamera"));

    public static IReadOnlyList<AvatarOption> Extras { get; } = L(
        ("none", "Nichts"), ("freckles", "Sommersprossen"), ("blush", "Rote Wangen"), ("earring", "Ohrring"), ("plaster", "Pflaster"),
        ("scar", "Narbe"), ("warpaint", "Kriegsbemalung"), ("mole", "Schönheitsfleck"), ("piercing", "Nasenpiercing"),
        ("lashes", "Wimpern"), ("lipstick", "Lippenstift"), ("whiskers", "Schnurrhaare"), ("teardrop", "Tränen-Tattoo"),
        ("eyebags", "Augenringe"), ("sweat", "Schweißtropfen"));

    public static IReadOnlyList<AvatarOption> Tops { get; } = L(
        ("sweater", "Pulli"), ("hoodie", "Hoodie"), ("tshirt", "T-Shirt"), ("shirt", "Hemd"), ("striped", "Ringelpulli"), ("cardigan", "Strickjacke"),
        ("dress", "Kleid"), ("blazer", "Sakko"), ("overalls", "Latzhose"), ("apron", "Schürze"), ("gown", "Prinzessinnenkleid"),
        ("flannel", "Karohemd"), ("polo", "Poloshirt"), ("croptop", "Crop-Top"), ("panther", "Pinker Panther"), ("cow", "Kuh-Kostüm"),
        ("hawaii", "Hawaiihemd"), ("jersey", "Trikot"), ("labcoat", "Laborkittel"), ("dino", "Dino-Kostüm"),
        ("tanktop", "Tanktop"), ("tuxedo", "Smoking"), ("superhero", "Superheld"), ("xmas", "Weihnachtspulli"), ("bathrobe", "Bademantel"),
        ("maid", "Maid-Outfit"));

    public static IReadOnlyList<AvatarOption> PantsStyles { get; } = L(
        ("long", "Lang"), ("shorts", "Kurz"), ("skirt", "Rock"), ("lederhose", "Lederhose"), ("dolphin", "Dolphin-Shorts"), ("baggy", "Baggy"),
        ("ripped", "Zerrissene Jeans"), ("cargo", "Cargohose"), ("flares", "Schlaghose"), ("tutu", "Tutu"),
        ("camo", "Tarnhose"), ("jogger", "Jogginghose"), ("pajama", "Pyjamahose"), ("kilt", "Schottenrock"));

    public static IReadOnlyList<AvatarOption> Legwear { get; } = L(
        ("none", "Nichts"), ("kneesocks", "Kniestrümpfe"), ("thighhighs", "Overknees"), ("furboots", "Fellstiefel"),
        ("striped", "Ringelstrümpfe"), ("fishnet", "Netzstrümpfe"), ("rainboots", "Gummistiefel"), ("rollerskates", "Rollschuhe"),
        ("sneakers", "Turnschuhe"), ("flipflops", "Flip-Flops"), ("sandals", "Socken & Sandalen"), ("slippers", "Hasenpantoffeln"));

    public static IReadOnlyList<AvatarOption> Items { get; } = L(
        ("none", "Nichts"), ("coffee", "Kaffee"), ("water", "Wasser"), ("cigarette", "Zigarette"), ("lunch", "Mittagessen"),
        ("beer", "Bier"), ("monster", "Monster Ultra White"), ("cola", "Cola"), ("mate", "Mate"), ("tea", "Tee"), ("cocktail", "Cocktail"),
        ("wine", "Wein"), ("champagne", "Sekt"), ("milkshake", "Milchshake"), ("bubbletea", "Bubble Tea"), ("juice", "O-Saft"),
        ("donut", "Donut"), ("icecream", "Eis"), ("pizza", "Pizza"), ("croissant", "Croissant"), ("banana", "Banane"),
        ("syringe", "Spritze"), ("phone", "Handy"), ("book", "Buch"), ("saber", "Lichtschwert"), ("rod", "Angel"));

    /// <summary>
    /// Getränke (DRINKS in rig.js): eigene Kategorie im Editor, das gewählte ist das Lieblingsgetränk (<see cref="AvatarRecipe.Drink"/>).
    /// Alle sind auch Gegenstände, damit man sie in der Hand halten kann.
    /// </summary>
    public static IReadOnlyList<AvatarOption> Drinks { get; } =
        Items.Where(i => i.Id is "water" or "beer" or "monster" or "cola" or "mate" or "tea" or "cocktail"
            or "wine" or "champagne" or "milkshake" or "bubbletea" or "juice").ToArray();

    public static class Swatches
    {
        public static IReadOnlyList<string> Skin { get; } = ["#ffe2c6", "#fccc8c", "#eeb07a", "#d4915f", "#b0714a", "#84523a", "#5e3a2a"];
        public static IReadOnlyList<string> Hair { get; } = ["#663d31", "#2e2a33", "#8a5a3a", "#c98a4a", "#ecc66a", "#f4ead2", "#b9482e", "#e8804a", "#9a9aa6", "#e87a9c", "#5a7ed8", "#4aa88a", "#8a5ac8"];
        public static IReadOnlyList<string> Top { get; } = ["#3c74a4", "#c8504a", "#4c9a5c", "#e2a83a", "#8662b8", "#e07a9a", "#3aa39a", "#e8823c", "#ece6dc", "#8a8a96", "#3c3844", "#2f4a78"];
        public static IReadOnlyList<string> Pants { get; } = ["#62a6ba", "#3e5a8c", "#56505e", "#2e2c36", "#c4a674", "#7a5a40", "#6a8a56", "#b8b2ac"];
        public static IReadOnlyList<string> Shoes { get; } = ["#335a86", "#7a4a34", "#2e2a33", "#ece8e4", "#c8504a", "#4c9a5c", "#e2a83a"];
        public static IReadOnlyList<string> Accent { get; } = ["#e9b949", "#c8504a", "#ece6dc", "#3c3844", "#4c9a5c", "#e07a9a", "#3c74a4", "#8662b8", "#e8823c"];
    }
}
