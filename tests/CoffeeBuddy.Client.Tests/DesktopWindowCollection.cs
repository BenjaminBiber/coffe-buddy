namespace CoffeeBuddy.Client.Tests;

/// <summary>
/// Tests mit echten Fenstern auf dem Desktop laufen nacheinander: Ein aktivierendes Fenster (z. B. der Avatar-Editor)
/// holt sich sonst den Vordergrund, während der Overlay-Test prüft, dass sich der Vordergrund nicht ändert.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DesktopWindowCollection
{
    public const string Name = "Desktop-Fenster";
}
