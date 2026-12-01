using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Editor;

/// <summary>Basis für die kleinen Editor-ViewModels.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Ausschnitt der Kachel-Vorschau (CROP im Konfigurator).</summary>
public enum TileCrop { Head, Body, Legs }

/// <summary>Knopf einer Auswahlleiste (Animation, Gegenstand, Hintergrund).</summary>
public sealed class EditorChoice(string id, string label) : Observable
{
    public string Id { get; } = id;
    public string Label { get; } = label;
    public bool IsSelected { get; internal set => Set(ref field, value); }
}

/// <summary>Kachel einer Option, z. B. Frisur „Locken“, mit Vorschau-Rezept (aktuelles Rezept mit dieser Option).</summary>
public sealed class OptionTile(string key, string id, string label, TileCrop crop) : Observable
{
    public string Key { get; } = key;
    public string Id { get; } = id;
    public string Label { get; } = label;
    public TileCrop Crop { get; } = crop;
    /// <summary>Preis einer Premium-Option (<see cref="AvatarShop"/>), sonst null.</summary>
    public string? Price { get; } = AvatarShop.PriceOf(key, id);
    /// <summary>Premium und noch nicht freigeschaltet: Klick fragt nach dem Code.</summary>
    public bool IsLocked { get; internal set => Set(ref field, value); }
    public bool IsSelected { get; internal set => Set(ref field, value); }
    public AvatarRecipe PreviewRecipe { get; internal set => Set(ref field, value); } = new();
}

/// <summary>Farbfeld aus SWATCHES.</summary>
public sealed class ColorSwatch(string material, string hex) : Observable
{
    public string Material { get; } = material;
    public string Hex { get; } = hex;
    public bool IsSelected { get; internal set => Set(ref field, value); }
}

/// <summary>Farbzeile: Farbfelder plus freie Hex-Eingabe; gültige Eingaben färben sofort um.</summary>
public sealed partial class ColorRow : Observable
{
    private readonly Action<string, string> _apply;

    internal ColorRow(string material, string label, IReadOnlyList<string> swatches, Action<string, string> apply)
    {
        Material = material;
        Label = label;
        Swatches = swatches.Select(h => new ColorSwatch(material, h)).ToArray();
        _apply = apply;
    }

    public string Material { get; }
    public string Label { get; }
    public IReadOnlyList<ColorSwatch> Swatches { get; }

    /// <summary>Aktuelle Farbe des Rezepts (#rrggbb).</summary>
    public string Current { get; private set => Set(ref field, value); } = "#000000";

    public bool IsHexValid { get; private set => Set(ref field, value); } = true;

    /// <summary>Text im Hex-Feld; „#a1b2c3“ oder „a1b2c3“.</summary>
    public string Hex
    {
        get;
        set
        {
            if (!Set(ref field, value) || _updating) return;
            var normalized = Normalize(value);
            IsHexValid = normalized is not null;
            if (normalized is not null) _apply(Material, normalized);
        }
    } = "";

    private bool _updating;

    internal void Update(string current)
    {
        Current = current;
        foreach (var s in Swatches) s.IsSelected = s.Hex == current;
        // Eingabe nicht überschreiben, solange sie dieselbe Farbe meint (z. B. Großbuchstaben).
        if (Normalize(Hex) != current)
        {
            _updating = true;
            Hex = current;
            _updating = false;
        }
        IsHexValid = true;
    }

    public static string? Normalize(string? text)
    {
        var t = text?.Trim() ?? "";
        if (!t.StartsWith('#')) t = "#" + t;
        return HexPattern().IsMatch(t) ? t.ToLowerInvariant() : null;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexPattern();
}

/// <summary>Abschnitt rechts (Karte im Konfigurator): Kacheln und/oder Farbzeilen.</summary>
public sealed class EditorSection(string title, string? key, IReadOnlyList<OptionTile> tiles, IReadOnlyList<ColorRow> colorRows)
{
    public string Title { get; } = title;
    /// <summary>Überschrift in Großbuchstaben wie im Konfigurator.</summary>
    public string Heading => Title.ToUpperInvariant();
    /// <summary>Rezept-Feld der Kacheln (z. B. „hair“) oder null bei reinen Farbabschnitten.</summary>
    public string? Key { get; } = key;
    public IReadOnlyList<OptionTile> Tiles { get; } = tiles;
    public IReadOnlyList<ColorRow> ColorRows { get; } = colorRows;
}
