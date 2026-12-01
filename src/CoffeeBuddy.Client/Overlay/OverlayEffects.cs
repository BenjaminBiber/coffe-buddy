using CoffeeBuddy.Avatar.Rig;

namespace CoffeeBuddy.Client.Overlay;

/// <summary>Ein Effekt-Pixel im Raster des Avatars (Rig-Pixel, darf außerhalb von 0..79 liegen). Farbe als ARGB.</summary>
public readonly record struct EffectPixel(int X, int Y, int Size, uint Argb);

public enum ParticleKind { Steam, Puff, Heart, Drop }

public sealed record Particle(ParticleKind Kind, DateTimeOffset Born, double X, double Y, double Phase)
{
    public static TimeSpan Lifetime(ParticleKind kind) => kind switch
    {
        ParticleKind.Heart => TimeSpan.FromMilliseconds(1600),
        ParticleKind.Drop => TimeSpan.FromMilliseconds(450),
        _ => TimeSpan.FromMilliseconds(1100),
    };
}

/// <summary>Was der Avatar gerade zeigt (pro gezeichnetem Frame).</summary>
public sealed record EffectInput(string Animation, int Frame, bool Mirrored, bool Moving, string? Item, RigRenderInfo? Info);

/// <summary>
/// Laufzeit-Effekte des Overlays ohne UI (PLAN.md Abschnitt 2 und 10): Hüpfer, Squash bei der Landung, Schatten,
/// Dampf/Rauch wie im Konfigurator (tools/sprite-lab/index.html, tick), Blinzeln, Herzchen und Regenwolke.
/// Alles in Rig-Pixeln; die Ansicht skaliert mit dem PixelScaler-Faktor.
/// </summary>
public sealed class OverlayEffects
{
    public static readonly TimeSpan BlinkDuration = TimeSpan.FromMilliseconds(120);
    public static readonly TimeSpan BlinkMinInterval = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan BlinkMaxInterval = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan SquashDuration = TimeSpan.FromMilliseconds(160);   // 2 Frames bei 12 fps
    public const int MaxSteam = 7;

    private const uint White = 0xFFFFFFFF;
    private const uint HeartRed = 0xFFE8506A;
    private const uint HeartLight = 0xFFFFA8B8;
    private const uint CloudGrey = 0xFF9AA3B0;
    private const uint CloudLight = 0xFFC8CED8;
    private const uint DropBlue = 0xFF5A9BE0;
    private const uint ShadowColor = 0x401E141E;   // rgba(30,20,30,.25)

    /// <summary>Herz 5×5.</summary>
    private static readonly string[] HeartShape = [".#.#.", "#####", "#####", ".###.", "..#.."];
    /// <summary>Regenwolke 13×5 (# Rand, o hell).</summary>
    private static readonly string[] CloudShape =
    [
        "....###......",
        "..##ooo#.##..",
        ".#oooooo#oo#.",
        "#ooooooooooo#",
        ".###########.",
    ];

    /// <summary>Sprungweite der Happy-Animation je Frame (b.Jump in RigAnims).</summary>
    private static readonly int[] HappyJump = [0, 0, -3, -6, -6, -3, 0, 0];

    private readonly TimeProvider _time;
    private readonly Random _random;
    private readonly List<Particle> _particles = [];
    private DateTimeOffset _nextBlink, _blinkUntil, _squashUntil, _walkStart, _nextDrop;
    private bool _wasMoving;
    private string? _lastAnim;
    private int _lastPuffFrame = -1;

    public OverlayEffects(TimeProvider time, Random? random = null)
    {
        _time = time;
        _random = random ?? Random.Shared;
        _nextBlink = time.GetUtcNow() + NextBlinkDelay();
    }

    public IReadOnlyList<Particle> Particles => _particles;

    /// <summary>Augen gerade zu.</summary>
    public bool Blink { get; private set; }

    /// <summary>Squash nach der Landung aktiv (1 px breiter, 1 px niedriger).</summary>
    public bool Squash { get; private set; }

    /// <summary>Hüpfer beim Laufen in Rig-Pixeln nach oben (0–2).</summary>
    public int Bounce { get; private set; }

    /// <summary>Regenwolke über dem Kopf (Sad).</summary>
    public bool Cloud { get; private set; }

    /// <summary>Halbe Breite des Schattens in Rig-Pixeln; schrumpft beim Sprung.</summary>
    public int ShadowRadius { get; private set; } = 15;

    public void Update(EffectInput input)
    {
        var now = _time.GetUtcNow();

        // Blinzeln: Zufallstimer 2–6 s, 120 ms zu
        if (now >= _nextBlink)
        {
            _blinkUntil = now + BlinkDuration;
            _nextBlink = now + NextBlinkDelay();
        }
        Blink = now < _blinkUntil;

        // Hüpfer im Laufzyklus, Squash bei der Landung
        if (input.Moving && !_wasMoving) _walkStart = now;
        if (!input.Moving && _wasMoving) _squashUntil = now + SquashDuration;
        _wasMoving = input.Moving;
        Squash = now < _squashUntil;
        Bounce = input.Moving ? WalkBounce(now - _walkStart) : 0;

        int jump = input.Animation == "happy" ? -HappyJump[Math.Clamp(input.Frame, 0, HappyJump.Length - 1)] : 0;
        ShadowRadius = 15 - jump - Bounce;

        if (input.Animation != _lastAnim)
        {
            if (input.Animation == "happy") SpawnHearts(now);
            _lastAnim = input.Animation;
        }
        Cloud = input.Animation == "sad";

        _particles.RemoveAll(p => now - p.Born >= Particle.Lifetime(p.Kind));
        SpawnSteam(input, now);
        if (Cloud && now >= _nextDrop)
        {
            _particles.Add(new Particle(ParticleKind.Drop, now, CloudLeft + 2 + _random.Next(CloudShape[0].Length - 4), CloudTop + CloudShape.Length, 0));
            _nextDrop = now + TimeSpan.FromMilliseconds(90 + _random.Next(120));
        }
    }

    /// <summary>Alles hinter dem Avatar (Schatten).</summary>
    public IEnumerable<EffectPixel> Back()
    {
        // Pixel-Ellipse unter den Füßen
        int rx = Math.Max(4, ShadowRadius), ry = Math.Max(1, rx / 5);
        int cx = RigCatalog.Size / 2, cy = RigCatalog.Ground + 1;
        for (int dy = -ry; dy <= ry; dy++)
        {
            int half = (int)Math.Round(rx * Math.Sqrt(1 - (double)(dy * dy) / ((ry + 0.5) * (ry + 0.5))));
            for (int dx = -half; dx < half; dx++) yield return new EffectPixel(cx + dx, cy + dy, 1, ShadowColor);
        }
    }

    /// <summary>Alles vor dem Avatar (Dampf, Rauch, Herzchen, Wolke, Tropfen).</summary>
    public IEnumerable<EffectPixel> Front()
    {
        var now = _time.GetUtcNow();
        foreach (var p in _particles)
        {
            double a = Math.Clamp((now - p.Born) / Particle.Lifetime(p.Kind), 0, 1);
            if (a < 0) continue;
            switch (p.Kind)
            {
                case ParticleKind.Steam:
                case ParticleKind.Puff:
                {
                    bool big = p.Kind == ParticleKind.Puff;
                    int x = (int)Math.Round(p.X + Math.Sin(a * 6 + p.Phase) * 1.5 - (big ? a * 5 : 0));
                    int y = (int)Math.Round(p.Y - a * 9);
                    yield return new EffectPixel(x, y, big ? 2 : 1, WithAlpha(White, 0.9 * (1 - a)));
                    break;
                }
                case ParticleKind.Heart:
                {
                    if (now < p.Born) break;
                    int x = (int)Math.Round(p.X + Math.Sin(a * 8 + p.Phase) * 2);
                    int y = (int)Math.Round(p.Y - a * 22);
                    double alpha = a < 0.7 ? 1 : (1 - a) / 0.3;
                    foreach (var px in Shape(HeartShape, x, y, HeartRed, HeartLight, alpha)) yield return px;
                    // Glanzpunkt
                    yield return new EffectPixel(x + 1, y + 1, 1, WithAlpha(HeartLight, alpha));
                    break;
                }
                case ParticleKind.Drop:
                {
                    int y = (int)Math.Round(p.Y + a * 12);
                    yield return new EffectPixel((int)p.X, y, 1, WithAlpha(DropBlue, 1 - a * 0.5));
                    yield return new EffectPixel((int)p.X, y + 1, 1, WithAlpha(DropBlue, 1 - a * 0.5));
                    break;
                }
            }
        }
        if (Cloud)
            foreach (var px in Shape(CloudShape, CloudLeft, CloudTop, CloudGrey, CloudLight, 1)) yield return px;
    }

    private const int CloudLeft = 34;
    private const int CloudTop = -4;

    public static int WalkBounce(TimeSpan sinceStart)
    {
        var cycle = OverlayChoreographer.AnimationLength("walk");
        double t = sinceStart / cycle;
        // zwei Schritte pro Zyklus → |sin| mit doppelter Frequenz, 0..2 px
        return (int)Math.Round(Math.Abs(Math.Sin(t * Math.PI * 2)) * 2);
    }

    private void SpawnHearts(DateTimeOffset now)
    {
        int count = 3 + _random.Next(3);
        for (int i = 0; i < count; i++)
            _particles.Add(new Particle(ParticleKind.Heart, now + TimeSpan.FromMilliseconds(i * 220),
                28 + _random.Next(20), 14 + _random.Next(6), _random.NextDouble() * 6));
    }

    /// <summary>Dampf über dem Kaffee bzw. Rauch an der Zigarette, Wölkchen beim Zug (wie tick im Konfigurator).</summary>
    private void SpawnSteam(EffectInput input, DateTimeOffset now)
    {
        if (input.Info is not { } info) return;
        bool steam = input.Item is "coffee" or "tea" && info.Item is { AtMouth: false };
        bool smoke = input.Item == "cigarette" && info.Item is not null;
        if ((steam || smoke) && _particles.Count(p => p.Kind == ParticleKind.Steam) < MaxSteam && _random.NextDouble() < 0.12)
        {
            var item = info.Item!;
            double x = (smoke ? item.X : item.X + 5) + _random.NextDouble() * 3;
            _particles.Add(new Particle(ParticleKind.Steam, now, Mirror(x, input.Mirrored), item.Y - 1, _random.NextDouble() * 6));
        }

        // Rauchwölkchen einmal pro Puff-Frame
        if (info.Puff > 0 && input.Frame != _lastPuffFrame)
        {
            for (int k = 0; k < 2; k++)
                _particles.Add(new Particle(ParticleKind.Puff, now - TimeSpan.FromMilliseconds(k * 80),
                    Mirror(info.Mouth.X - 3 - info.Puff * 2, input.Mirrored), info.Mouth.Y - 1 + k, k * 2));
            _lastPuffFrame = input.Frame;
        }
        else if (info.Puff == 0) _lastPuffFrame = -1;
    }

    private static double Mirror(double x, bool mirrored) => mirrored ? RigCatalog.Size - 1 - x : x;

    private TimeSpan NextBlinkDelay() => BlinkMinInterval + (BlinkMaxInterval - BlinkMinInterval) * _random.NextDouble();

    private static IEnumerable<EffectPixel> Shape(string[] rows, int left, int top, uint edge, uint fill, double alpha)
    {
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] != '.')
                    yield return new EffectPixel(left + x, top + y, 1, WithAlpha(rows[y][x] == 'o' ? fill : edge, alpha));
    }

    private static uint WithAlpha(uint argb, double alpha) =>
        ((uint)Math.Clamp((int)Math.Round((argb >> 24) * alpha), 0, 255) << 24) | (argb & 0x00FFFFFF);
}
