using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Client.Overlay;
using CoffeeBuddy.Client.Sound;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Client.Tests;

public sealed class ChiptuneSynthTests
{
    [Theory]
    [InlineData(Jingle.Hello)]
    [InlineData(Jingle.Happy)]
    [InlineData(Jingle.Sad)]
    [InlineData(Jingle.Ping)]
    public void Wav_HasValidHeaderAndLength(Jingle jingle)
    {
        var wav = ChiptuneSynth.Wav(jingle);
        int expected = ChiptuneSynth.Notes(jingle).Sum(n => ChiptuneSynth.SampleCount(n.Duration));

        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal("fmt ", System.Text.Encoding.ASCII.GetString(wav, 12, 4));
        Assert.Equal("data", System.Text.Encoding.ASCII.GetString(wav, 36, 4));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(1, BitConverter.ToInt16(wav, 20));             // PCM
        Assert.Equal(1, BitConverter.ToInt16(wav, 22));             // mono
        Assert.Equal(ChiptuneSynth.SampleRate, BitConverter.ToInt32(wav, 24));
        Assert.Equal(8, BitConverter.ToInt16(wav, 34));
        Assert.Equal(expected, BitConverter.ToInt32(wav, 40));
        Assert.Equal(ChiptuneSynth.HeaderSize + expected, wav.Length);
    }

    [Fact]
    public void Wav_DurationMatchesNotes()
    {
        var wav = ChiptuneSynth.Wav([new ChipNote(440, TimeSpan.FromMilliseconds(100)), new ChipNote(0, TimeSpan.FromMilliseconds(50))]);
        Assert.Equal(ChiptuneSynth.HeaderSize + ChiptuneSynth.SampleRate * 150 / 1000, wav.Length);
    }

    [Fact]
    public void Wav_SquareWaveSwingsAroundMidpoint_PauseIsSilent()
    {
        var wav = ChiptuneSynth.Wav([new ChipNote(440, TimeSpan.FromMilliseconds(100)), new ChipNote(0, TimeSpan.FromMilliseconds(20))]);
        var tone = wav.Skip(ChiptuneSynth.HeaderSize).Take(ChiptuneSynth.SampleCount(TimeSpan.FromMilliseconds(100))).ToArray();
        Assert.Contains(tone, b => b > 150);
        Assert.Contains(tone, b => b < 106);
        Assert.All(wav.Skip(ChiptuneSynth.HeaderSize + tone.Length), b => Assert.Equal(128, b));
    }
}

public sealed class OverlayEffectsTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));

    private static EffectInput Idle(string item = "coffee", RigRenderInfo? info = null, string anim = "idle", int frame = 0, bool moving = false) =>
        new(anim, frame, false, moving, item, info ?? new RigRenderInfo { Item = new RigItemInfo(50, 40, 8, 8, false), Mouth = (44, 20) });

    private void Run(OverlayEffects fx, EffectInput input, TimeSpan duration)
    {
        for (var t = TimeSpan.Zero; t < duration; t += TimeSpan.FromMilliseconds(16))
        {
            _time.Advance(TimeSpan.FromMilliseconds(16));
            fx.Update(input);
        }
    }

    [Fact]
    public void Steam_RisesAboveCup_AtMostSeven_AndDiesAfterLifetime()
    {
        var fx = new OverlayEffects(_time, new Random(1));
        Run(fx, Idle(), TimeSpan.FromSeconds(3));

        var steam = fx.Particles.Where(p => p.Kind == ParticleKind.Steam).ToList();
        Assert.NotEmpty(steam);
        Assert.True(steam.Count <= OverlayEffects.MaxSteam);
        Assert.All(steam, p => { Assert.InRange(p.X, 55, 58); Assert.Equal(39, p.Y); });
        Assert.All(steam, p => Assert.True(_time.GetUtcNow() - p.Born < Particle.Lifetime(ParticleKind.Steam)));

        // Pixel steigen mit der Zeit nach oben
        var first = fx.Front().Min(p => p.Y);
        Assert.True(first < 39);

        // Ohne Gegenstand stirbt alles nach der Lebensdauer
        Run(fx, Idle(item: "water"), TimeSpan.FromMilliseconds(1200));
        Assert.DoesNotContain(fx.Particles, p => p.Kind == ParticleKind.Steam);
    }

    [Fact]
    public void Steam_NotWhileCupAtMouth()
    {
        var fx = new OverlayEffects(_time, new Random(1));
        Run(fx, Idle(info: new RigRenderInfo { Item = new RigItemInfo(50, 40, 8, 8, true) }), TimeSpan.FromSeconds(2));
        Assert.Empty(fx.Particles);
    }

    [Fact]
    public void Smoke_AtCigaretteTip_PuffSpawnsTwoBigCloudsPerFrame()
    {
        var fx = new OverlayEffects(_time, new Random(2));
        var info = new RigRenderInfo { Item = new RigItemInfo(50, 40, 4, 1, false), Mouth = (44, 20), Puff = 1 };
        Run(fx, Idle("cigarette", info, "use", frame: 5), TimeSpan.FromMilliseconds(500));

        var puffs = fx.Particles.Where(p => p.Kind == ParticleKind.Puff).ToList();
        Assert.Equal(2, puffs.Count);
        Assert.All(puffs, p => Assert.Equal(44 - 3 - 2, p.X));
        Assert.Contains(fx.Particles, p => p.Kind == ParticleKind.Steam && p.X is >= 50 and < 53);
        Assert.Contains(fx.Front(), p => p.Size == 2);
    }

    [Fact]
    public void Mirrored_FlipsParticleX()
    {
        var fx = new OverlayEffects(_time, new Random(1));
        Run(fx, Idle() with { Mirrored = true }, TimeSpan.FromSeconds(2));
        Assert.All(fx.Particles, p => Assert.InRange(p.X, RigCatalog.Size - 1 - 58, RigCatalog.Size - 1 - 55));
    }

    [Fact]
    public void Happy_SpawnsThreeToFiveRisingHearts_ThatDisappear()
    {
        var fx = new OverlayEffects(_time, new Random(3));
        fx.Update(Idle(anim: "happy"));
        int hearts = fx.Particles.Count(p => p.Kind == ParticleKind.Heart);
        Assert.InRange(hearts, 3, 5);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        var early = fx.Front().Where(p => p.Argb >> 16 == 0xFFE8).Min(p => p.Y);
        _time.Advance(TimeSpan.FromMilliseconds(600));
        var later = fx.Front().Where(p => p.Argb >> 16 == 0xFFE8).Min(p => p.Y);
        Assert.True(later < early);

        Run(fx, Idle(anim: "happy"), TimeSpan.FromSeconds(3));
        Assert.DoesNotContain(fx.Particles, p => p.Kind == ParticleKind.Heart);
    }

    [Fact]
    public void Sad_ShowsCloudWithFallingDrops()
    {
        var fx = new OverlayEffects(_time, new Random(4));
        Run(fx, Idle(item: "water", anim: "sad"), TimeSpan.FromSeconds(1));
        Assert.True(fx.Cloud);
        Assert.Contains(fx.Particles, p => p.Kind == ParticleKind.Drop);
        Assert.Contains(fx.Front(), p => p.Y < 0);   // Wolke über dem Kopf

        Run(fx, Idle(item: "water"), TimeSpan.FromSeconds(1));
        Assert.False(fx.Cloud);
        Assert.DoesNotContain(fx.Particles, p => p.Kind == ParticleKind.Drop);
    }

    [Fact]
    public void Blink_Every2To6Seconds_For120Ms()
    {
        var fx = new OverlayEffects(_time, new Random(5));
        var closedAt = new List<DateTimeOffset>();
        bool was = false;
        for (int i = 0; i < 30_000 / 10; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(10));
            fx.Update(Idle(item: "water"));
            if (fx.Blink && !was) closedAt.Add(_time.GetUtcNow());
            if (!fx.Blink && was) Assert.Equal(OverlayEffects.BlinkDuration.TotalMilliseconds, (_time.GetUtcNow() - closedAt[^1]).TotalMilliseconds, 10);
            was = fx.Blink;
        }
        Assert.InRange(closedAt.Count, 5, 15);
        for (int i = 1; i < closedAt.Count; i++)
            Assert.InRange((closedAt[i] - closedAt[i - 1]).TotalSeconds, 2, 6.02);
    }

    [Fact]
    public void Walk_Bounces_LandingSquashesTwoFrames()
    {
        var fx = new OverlayEffects(_time, new Random(6));
        var bounces = new HashSet<int>();
        for (int i = 0; i < 60; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(16));
            fx.Update(Idle(item: "water", anim: "walk", moving: true));
            bounces.Add(fx.Bounce);
            Assert.False(fx.Squash);
        }
        Assert.Equal([0, 1, 2], bounces.Order());

        _time.Advance(TimeSpan.FromMilliseconds(16));
        fx.Update(Idle(item: "water"));
        Assert.True(fx.Squash);
        Assert.Equal(0, fx.Bounce);
        _time.Advance(OverlayEffects.SquashDuration);
        fx.Update(Idle(item: "water"));
        Assert.False(fx.Squash);
    }

    [Fact]
    public void Shadow_UnderFeet_ShrinksWhileJumping()
    {
        var fx = new OverlayEffects(_time, new Random(7));
        fx.Update(Idle(item: "water", anim: "happy", frame: 0));
        var ground = fx.Back().ToList();
        Assert.All(ground, p => Assert.InRange(p.Y, RigCatalog.Ground - 2, RigCatalog.Ground + 4));
        Assert.All(ground, p => Assert.True(p.Argb >> 24 is > 0 and < 0x80));

        fx.Update(Idle(item: "water", anim: "happy", frame: 3));
        Assert.True(fx.Back().Count() < ground.Count);
        Assert.True(fx.ShadowRadius < 15);
    }
}
