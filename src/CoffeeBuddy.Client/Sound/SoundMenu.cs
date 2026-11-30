using System.Windows;
using CoffeeBuddy.Client.Tray;

namespace CoffeeBuddy.Client.Sound;

/// <summary>Tray-Schalter „Sound“ (gespeichert in den Einstellungen).</summary>
public sealed class SoundMenu(SoundService sound) : ITrayMenuContributor
{
    public int Order => TrayMenuOrder.Features;

    public IEnumerable<FrameworkElement> CreateItems() => CreateNodes().Select(n => n.ToWpf());

    public IReadOnlyList<MenuNode> CreateNodes() =>
    [
        new(sound.Enabled ? "✓ Sound" : "Sound") { Click = sound.Toggle },
    ];
}
