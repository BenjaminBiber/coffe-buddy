using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Input;
using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Client.Requests;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Editor;

/// <summary>
/// Avatar-Editor wie tools/sprite-lab/index.html: Kacheln je Kategorie, Farbzeilen, Animation, Gegenstand,
/// Hintergrund, Name, Zufall, Zurücksetzen, Rezept kopieren/einfügen. Ohne WPF-Abhängigkeiten außer <see cref="ICommand"/>.
/// </summary>
public sealed class AvatarEditorViewModel : Observable
{
    public const int MaxNameLength = 16;

    /// <summary>Sprechblase je Gegenstand (ITEM_VERB im Konfigurator).</summary>
    private static readonly Dictionary<string, string> ItemVerbs = new()
    {
        ["coffee"] = "will Kaffee!", ["water"] = "will Wasser!", ["cigarette"] = "will eine rauchen!",
        ["lunch"] = "will Mittagessen!", ["beer"] = "will Bier!", ["monster"] = "will Monster Ultra White!",
        ["cola"] = "will Cola!", ["mate"] = "will Mate!", ["tea"] = "will Tee!", ["cocktail"] = "will einen Cocktail!",
        ["wine"] = "will Wein!", ["champagne"] = "will Sekt!", ["milkshake"] = "will einen Milchshake!", ["bubbletea"] = "will Bubble Tea!",
        ["juice"] = "will O-Saft!", ["donut"] = "will Donuts!", ["icecream"] = "will ein Eis!", ["pizza"] = "will Pizza!",
        ["croissant"] = "will ein Croissant!", ["banana"] = "will eine Banane!", ["syringe"] = "will eine Spritze!",
        ["phone"] = "will telefonieren!", ["book"] = "will lesen!", ["saber"] = "will ein Lichtschwert-Duell!", ["rod"] = "will angeln!",
        ["none"] = "sagt Hallo!",
    };

    private static readonly Dictionary<string, IReadOnlyList<string>> SwatchesByMaterial = new()
    {
        ["skin"] = AvatarCatalog.Swatches.Skin, ["hair"] = AvatarCatalog.Swatches.Hair, ["top"] = AvatarCatalog.Swatches.Top,
        ["pants"] = AvatarCatalog.Swatches.Pants, ["shoes"] = AvatarCatalog.Swatches.Shoes, ["accent"] = AvatarCatalog.Swatches.Accent,
    };

    private readonly Random _random;

    public AvatarEditorViewModel(AvatarRecipe initial, Random? random = null, string? greeting = null)
    {
        _random = random ?? Random.Shared;
        Greeting = greeting;
        Sections =
        [
            Section("Haut", null, null, TileCrop.Head, ("skin", "Hautton")),
            Section("Haare", "hair", AvatarCatalog.Hairstyles, TileCrop.Head, ("hair", "Haarfarbe")),
            Section("Bart", "beard", AvatarCatalog.Beards, TileCrop.Head),
            Section("Brille", "glasses", AvatarCatalog.Glasses, TileCrop.Head),
            Section("Kopfbedeckung", "hat", AvatarCatalog.Hats, TileCrop.Head, ("accent", "Akzentfarbe")),
            Section("Hals", "neck", AvatarCatalog.Neck, TileCrop.Body, ("accent", "Akzentfarbe")),
            Section("Extras im Gesicht", "extra", AvatarCatalog.Extras, TileCrop.Head),
            Section("Oberteil", "top", AvatarCatalog.Tops, TileCrop.Body, ("top", "Farbe"), ("accent", "Akzentfarbe")),
            Section("Hose & Schuhe", "pants", AvatarCatalog.PantsStyles, TileCrop.Legs, ("pants", "Hose"), ("shoes", "Schuhe")),
            Section("Strümpfe & Schuhe", "legs", AvatarCatalog.Legwear, TileCrop.Legs, ("accent", "Strümpfe"), ("shoes", "Schuhe")),
            // Lieblingsgetränk: kommt statt Wasser, wenn man ein Getränk schickt; zur Vorschau gleich in der Hand
            Section("Getränke", "drink", AvatarCatalog.Drinks, TileCrop.Body),
        ];
        Animations = RigCatalog.Anims.Select(a => new EditorChoice(a.Id, a.Label)).ToArray();
        // Getränke haben ihre eigene Kategorie
        Items = AvatarCatalog.Items.Where(i => !AvatarCatalog.Drinks.Contains(i)).Select(i => new EditorChoice(i.Id, i.Label)).ToArray();
        Backgrounds = [new("desktop", "Desktop"), new("light", "Hell"), new("dark", "Dunkel")];

        SelectTileCommand = new RelayCommand(p =>
        {
            if (p is not OptionTile t) return;
            if (t.IsLocked) UnlockRequested?.Invoke(t);
            else Select(t.Key, t.Id);
        });
        SelectSwatchCommand = new RelayCommand(p => { if (p is ColorSwatch s) SetColor(s.Material, s.Hex); });
        SelectAnimationCommand = new RelayCommand(p => { if (p is EditorChoice c) Animation = c.Id; });
        SelectItemCommand = new RelayCommand(p => { if (p is EditorChoice c) Recipe = Recipe with { Item = c.Id }; });
        SelectBackgroundCommand = new RelayCommand(p => { if (p is EditorChoice c) Background = c.Id; });
        RandomizeCommand = new RelayCommand(_ => Randomize());
        ResetCommand = new RelayCommand(_ => Reset());

        Recipe = initial.Sanitize() with { Name = Truncate(initial.Name ?? "") };
        Animation = "idle";
        Background = "desktop";
    }

    public IReadOnlyList<EditorSection> Sections { get; }
    public IReadOnlyList<EditorChoice> Animations { get; }
    /// <summary>Gegenstände in der Hand ohne Getränke; die wählt man als Kategorie „Getränke“ (<see cref="AvatarRecipe.Drink"/>).</summary>
    public IReadOnlyList<EditorChoice> Items { get; }
    public IReadOnlyList<EditorChoice> Backgrounds { get; }

    /// <summary>Begrüßung beim ersten Start; sonst null.</summary>
    public string? Greeting { get; }

    public ICommand SelectTileCommand { get; }
    public ICommand SelectSwatchCommand { get; }
    public ICommand SelectAnimationCommand { get; }
    public ICommand SelectItemCommand { get; }
    public ICommand SelectBackgroundCommand { get; }
    public ICommand RandomizeCommand { get; }
    public ICommand ResetCommand { get; }

    public EditorSection Section(string key) => Sections.Single(s => s.Key == key);

    /// <summary>Klick auf eine gesperrte Premium-Kachel: das Fenster fragt nach dem Freischalt-Code.</summary>
    public event Action<OptionTile>? UnlockRequested;

    private HashSet<string> _unlocked = [];

    /// <summary>Freigeschaltete Premium-Optionen (vom Server); alles andere mit Preis bleibt gesperrt.</summary>
    public IReadOnlyCollection<string> Unlocked => _unlocked;

    public void SetUnlocked(IEnumerable<string> ids)
    {
        _unlocked = [.. ids];
        Refresh();
    }

    /// <summary>Nach erfolgreichem Einlösen: freischalten und gleich anziehen.</summary>
    public void Unlock(string key, string id)
    {
        _unlocked.Add(id);
        Select(key, id);
    }

    public AvatarRecipe Recipe
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            var nameChanged = field?.Name != value.Name;
            field = value;
            OnPropertyChanged();
            if (nameChanged) OnPropertyChanged(nameof(Name));
            Refresh();
        }
    } = null!;

    public string Name
    {
        get => Recipe.Name;
        set => Recipe = Recipe with { Name = Truncate(value ?? "") };
    }

    /// <summary>Gewählte Animation der Vorschau (Id aus RigCatalog.Anims).</summary>
    public string Animation
    {
        get;
        set { if (Set(ref field, value)) foreach (var a in Animations) a.IsSelected = a.Id == value; }
    } = "";

    /// <summary>Hintergrund der Vorschau: desktop, light oder dark.</summary>
    public string Background
    {
        get;
        set { if (Set(ref field, value)) foreach (var b in Backgrounds) b.IsSelected = b.Id == value; }
    } = "";

    /// <summary>„&lt;Name&gt; will Kaffee!“</summary>
    public string Bubble { get; private set => Set(ref field, value); } = "";

    public void Select(string key, string id) => Recipe = With(Recipe, key, id);

    /// <returns>false bei ungültiger Farbe.</returns>
    public bool SetColor(string material, string hex)
    {
        if (ColorRow.Normalize(hex) is not { } color) return false;
        var c = Recipe.Colors;
        Recipe = Recipe with
        {
            Colors = material switch
            {
                "skin" => c with { Skin = color },
                "hair" => c with { Hair = color },
                "top" => c with { Top = color },
                "pants" => c with { Pants = color },
                "shoes" => c with { Shoes = color },
                "accent" => c with { Accent = color },
                _ => throw new ArgumentException($"Unbekanntes Material: {material}", nameof(material)),
            },
        };
        return true;
    }

    /// <summary>Wie „🎲 Zufall“ im Konfigurator; Name, Gegenstand und Getränk bleiben.</summary>
    public void Randomize()
    {
        string Pick(IReadOnlyList<string> ids) => ids[_random.Next(ids.Count)];
        string Some(IReadOnlyList<AvatarOption> options, double p) =>
            _random.NextDouble() < p ? Pick(options.Select(o => o.Id).Where(id => id != "none").ToArray()) : "none";
        static string[] Ids(IReadOnlyList<AvatarOption> o) => o.Select(x => x.Id).ToArray();

        var hair = Pick(Ids(AvatarCatalog.Hairstyles));
        var beard = Some(AvatarCatalog.Beards, .3);
        var glasses = Some(AvatarCatalog.Glasses, .35);
        var hat = Some(AvatarCatalog.Hats, .35);
        var neck = Some(AvatarCatalog.Neck, .3);
        var extra = Some(AvatarCatalog.Extras, .25);
        var top = Pick(Ids(AvatarCatalog.Tops).Where(id => !AvatarShop.IsLocked("top", id, _unlocked)).ToArray());
        var pr = _random.NextDouble();
        var pants = pr < .1 ? "shorts" : pr < .2 ? "skirt" : pr < .25 ? "dolphin" : pr < .3 ? "baggy" : pr < .33 ? "lederhose"
            : pr < .37 ? "ripped" : pr < .41 ? "cargo" : pr < .44 ? "flares" : pr < .47 ? "tutu"
            : pr < .5 ? "camo" : pr < .53 ? "jogger" : pr < .56 ? "pajama" : pr < .59 ? "kilt" : "long";
        var legs = Some(AvatarCatalog.Legwear, .15);
        var s = AvatarCatalog.Swatches.Hair;
        Recipe = Recipe with
        {
            Hair = hair, Beard = beard, Glasses = glasses, Hat = hat, Neck = neck, Extra = extra, Top = top, Pants = pants, Legs = legs,
            Colors = new AvatarColors
            {
                Skin = Pick(AvatarCatalog.Swatches.Skin),
                Hair = Pick(s.Take(9).ToArray()),
                Top = Pick(AvatarCatalog.Swatches.Top),
                Pants = Pick(AvatarCatalog.Swatches.Pants),
                Shoes = Pick(AvatarCatalog.Swatches.Shoes),
                Accent = Pick(AvatarCatalog.Swatches.Accent),
            },
        };
    }

    /// <summary>Standard-Avatar (DEFAULT in rig.js); Name und Lieblingsgetränk bleiben.</summary>
    public void Reset() => Recipe = new AvatarRecipe { Name = Recipe.Name, Drink = Recipe.Drink };

    /// <summary>JSON wie „Rezept kopieren“ im Konfigurator (eingerückt, camelCase).</summary>
    public string CopyRecipe() =>
        JsonSerializer.Serialize(Recipe, new JsonSerializerOptions(CoffeeBuddyJson.Options) { WriteIndented = true });

    /// <summary>Übernimmt ein kopiertes Rezept (bereinigt). Fehlt der Name, bleibt der aktuelle.</summary>
    /// <returns>false, wenn der Text kein Rezept-Objekt ist.</returns>
    public bool PasteRecipe(string text)
    {
        AvatarRecipe? pasted;
        string? name;
        try
        {
            if (JsonNode.Parse(text) is not JsonObject obj) return false;
            var nameNode = obj.FirstOrDefault(p => string.Equals(p.Key, "name", StringComparison.OrdinalIgnoreCase)).Value;
            name = nameNode is JsonValue v && v.TryGetValue<string>(out var n) ? n : null;
            pasted = obj.Deserialize<AvatarRecipe>(CoffeeBuddyJson.Options);
        }
        catch (JsonException) { return false; }
        if (pasted is null) return false;

        var clean = AvatarShop.WithoutLocked(pasted.Sanitize(), _unlocked);
        Recipe = clean with { Name = Truncate(string.IsNullOrWhiteSpace(name) ? Recipe.Name : name) };
        return true;
    }

    private void Refresh()
    {
        var r = Recipe;
        var preview = r with { Name = "" };
        foreach (var section in Sections)
        {
            foreach (var tile in section.Tiles)
            {
                tile.IsSelected = Get(r, tile.Key) == tile.Id;
                tile.IsLocked = AvatarShop.IsLocked(tile.Key, tile.Id, _unlocked);
                var p = With(preview, tile.Key, tile.Id);
                if (tile.Crop == TileCrop.Head) p = p with { Item = "none" };
                // Gleiches Rezept → gleiche Instanz behalten, damit die Kachel nicht neu zeichnet.
                if (!Equals(p, tile.PreviewRecipe)) tile.PreviewRecipe = p;
            }
            foreach (var row in section.ColorRows) row.Update(GetColor(r.Colors, row.Material));
        }
        foreach (var item in Items) item.IsSelected = item.Id == r.Item;
        Bubble = $"{(string.IsNullOrWhiteSpace(r.Name) ? "Buddy" : r.Name)} {ItemVerbs.GetValueOrDefault(r.Item, "sagt Hallo!")}";
    }

    private EditorSection Section(string title, string? key, IReadOnlyList<AvatarOption>? options, TileCrop crop,
        params (string Material, string Label)[] colors) =>
        new(title, key,
            options?.Select(o => new OptionTile(key!, o.Id, o.Label, crop)).ToArray() ?? [],
            colors.Select(c => new ColorRow(c.Material, c.Label, SwatchesByMaterial[c.Material], (m, hex) => SetColor(m, hex))).ToArray());

    private static string Truncate(string name) => name.Length > MaxNameLength ? name[..MaxNameLength] : name;

    private static string Get(AvatarRecipe r, string key) => key switch
    {
        "hair" => r.Hair, "beard" => r.Beard, "glasses" => r.Glasses, "hat" => r.Hat, "neck" => r.Neck,
        "extra" => r.Extra, "top" => r.Top, "pants" => r.Pants, "legs" => r.Legs, "item" => r.Item, "drink" => r.Drink,
        _ => throw new ArgumentException($"Unbekanntes Feld: {key}", nameof(key)),
    };

    private static AvatarRecipe With(AvatarRecipe r, string key, string id) => key switch
    {
        "hair" => r with { Hair = id }, "beard" => r with { Beard = id }, "glasses" => r with { Glasses = id },
        "hat" => r with { Hat = id }, "neck" => r with { Neck = id }, "extra" => r with { Extra = id },
        "top" => r with { Top = id }, "pants" => r with { Pants = id }, "legs" => r with { Legs = id }, "item" => r with { Item = id },
        // Lieblingsgetränk gleich in die Hand, damit man es in der Vorschau sieht
        "drink" => r with { Drink = id, Item = id },
        _ => throw new ArgumentException($"Unbekanntes Feld: {key}", nameof(key)),
    };

    private static string GetColor(AvatarColors c, string material) => material switch
    {
        "skin" => c.Skin, "hair" => c.Hair, "top" => c.Top, "pants" => c.Pants, "shoes" => c.Shoes, "accent" => c.Accent,
        _ => throw new ArgumentException($"Unbekanntes Material: {material}", nameof(material)),
    };
}
