namespace CoffeeBuddy.Avatar.Rig;

/// <summary>Eine Animation des Rigs (ANIMS in rig.js).</summary>
public sealed record RigAnimInfo(string Id, string Label, int Fps, int FrameCount);

/// <summary>Öffentliche Kataloge des Rigs.</summary>
public static class RigCatalog
{
    public const int Size = RigColors.W;   // SIZE in rig.js
    public const int Ground = 76;          // GROUND in rig.js

    /// <summary>Alle Animationen in der Reihenfolge des Konfigurators.</summary>
    public static IReadOnlyList<RigAnimInfo> Anims { get; } = RigAnims.All.Select(a => new RigAnimInfo(a.Id, a.Label, a.Fps, a.N)).ToArray();
}

/// <summary>Optionen für <see cref="RigRenderer.RenderFrame"/> (opts in rig.js renderFrame).</summary>
public sealed record RigRenderOptions
{
    /// <summary>Weißer 1-Pixel-Rand um die Figur (opts.sticker !== false).</summary>
    public bool Sticker { get; init; } = true;

    /// <summary>Augen geschlossen, sofern die Pose sie offen hätte (recipe.blink im Konfigurator).</summary>
    public bool Blink { get; init; }

    /// <summary>Wird beim Rendern befüllt (opts.info).</summary>
    public RigRenderInfo? Info { get; init; }
}

/// <summary>Lage von Gegenstand und Mund im Frame, z. B. für Dampf und Rauch.</summary>
public sealed class RigRenderInfo
{
    /// <summary>Gegenstand in der Hand; null, wenn keiner gezeichnet wurde.</summary>
    public RigItemInfo? Item { get; set; }
    public (int X, int Y) Mouth { get; set; }
    /// <summary>Rauchwolke beim Zigarette-Benutzen (0 = keine).</summary>
    public int Puff { get; set; }
}

public sealed record RigItemInfo(int X, int Y, int W, int H, bool AtMouth);
