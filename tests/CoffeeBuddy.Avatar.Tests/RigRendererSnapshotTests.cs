using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Avatar.Tests;

/// <summary>
/// Vergleicht RigRenderer Pixel für Pixel mit den Referenz-PNGs aus tools/sprite-lab/export-fixtures.js
/// (neu erzeugen: <c>cd tools/sprite-lab &amp;&amp; node export-fixtures.js</c>).
/// </summary>
public class RigRendererSnapshotTests
{
    private const int Size = RigCatalog.Size;

    private sealed record FixtureOpts(bool Sticker, bool Blink);
    private sealed record FixtureItem(int X, int Y, int W, int H, bool AtMouth);
    private sealed record FixtureInfo(FixtureItem? Item, int[] Mouth, int Puff);
    private sealed record Fixture(string File, AvatarRecipe Recipe, string Anim, int Frame, FixtureOpts Opts, FixtureInfo Info);

    private static readonly string FixtureDir = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private static readonly Lazy<Dictionary<string, Fixture>> Manifest = new(() =>
        JsonSerializer.Deserialize<Fixture[]>(File.ReadAllText(Path.Combine(FixtureDir, "manifest.json")), CoffeeBuddyJson.Options)!
            .ToDictionary(f => f.File));

    public static TheoryData<string> Fixtures()
    {
        var data = new TheoryData<string>();
        foreach (var file in Manifest.Value.Keys) data.Add(file);
        return data;
    }

    [Fact]
    public void Manifest_CoversAllAnimationsAndOptions()
    {
        var all = Manifest.Value.Values.ToList();
        Assert.True(all.Count >= 300, $"nur {all.Count} Fixtures");
        foreach (var a in RigCatalog.Anims)
            Assert.Equal(AvatarCatalog.Items.Count * a.FrameCount,all.Count(f => f.File.StartsWith("default-") && f.Anim == a.Id));
        Assert.Contains(all, f => f.Opts.Blink);
        Assert.Contains(all, f => !f.Opts.Sticker);
        foreach (var h in AvatarCatalog.Hats) Assert.Contains(all, f => f.Recipe.Hat == h.Id);
        foreach (var h in AvatarCatalog.Hairstyles) Assert.Contains(all, f => f.Recipe.Hair == h.Id);
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void RenderFrame_MatchesReference(string file)
    {
        var fx = Manifest.Value[file];
        var info = new RigRenderInfo();
        var actual = RigRenderer.RenderFrame(fx.Recipe, fx.Anim, fx.Frame, new RigRenderOptions { Sticker = fx.Opts.Sticker, Blink = fx.Opts.Blink, Info = info });
        var expected = LoadRgba(Path.Combine(FixtureDir, file));

        Assert.Equal(Size * Size * 4, actual.Length);
        var diffs = new List<(int X, int Y)>();
        for (var p = 0; p < Size * Size; p++)
            if (!actual.AsSpan(p * 4, 4).SequenceEqual(expected.AsSpan(p * 4, 4))) diffs.Add((p % Size, p / Size));
        if (diffs.Count > 0)
        {
            var diffFile = WriteDiff(file, expected, actual, diffs);
            var sb = new StringBuilder($"{file}: {diffs.Count} Pixel weichen ab (Diff: {diffFile}).");
            foreach (var (x, y) in diffs.Take(10))
            {
                var p = (y * Size + x) * 4;
                sb.Append($"\n  ({x},{y}) erwartet {Hex(expected, p)}, erhalten {Hex(actual, p)}");
            }
            Assert.Fail(sb.ToString());
        }

        Assert.Equal((fx.Info.Mouth[0], fx.Info.Mouth[1]), info.Mouth);
        Assert.Equal(fx.Info.Puff, info.Puff);
        Assert.Equal(fx.Info.Item is { } i ? new RigItemInfo(i.X, i.Y, i.W, i.H, i.AtMouth) : null, info.Item);
    }

    [Fact]
    public void RenderFrame_IsThreadSafe()
    {
        var recipe = new AvatarRecipe { Hair = "long", Hat = "santa", Top = "striped" };
        var reference = RigRenderer.RenderFrame(recipe, "walk", 3);
        var results = new byte[32][];
        Parallel.For(0, results.Length, i => results[i] = RigRenderer.RenderFrame(recipe, "walk", 3));
        Assert.All(results, r => Assert.Equal(reference, r));
    }

    [Fact]
    public void RenderFrame_NegativeFrameWrapsAround()
    {
        var recipe = new AvatarRecipe();
        var last = RigCatalog.Anims.First(a => a.Id == "walk").FrameCount - 1;
        Assert.Equal(RigRenderer.RenderFrame(recipe, "walk", last), RigRenderer.RenderFrame(recipe, "walk", -1));
    }

    [Fact]
    public void RenderFrame_UnknownAnimation_Throws() =>
        Assert.Throws<ArgumentException>(() => RigRenderer.RenderFrame(new AvatarRecipe(), "fly", 0));

    private static string Hex(byte[] d, int p) => $"#{d[p]:x2}{d[p + 1]:x2}{d[p + 2]:x2}/{d[p + 3]}";

    private static byte[] LoadRgba(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var px = new byte[Size * Size * 4];
        bgra.CopyPixels(px, Size * 4, 0);
        for (var p = 0; p < px.Length; p += 4) (px[p], px[p + 2]) = (px[p + 2], px[p]);
        return px;
    }

    // Diff-PNG nach TestResults: links Soll, Mitte Ist, rechts abweichende Pixel in Rot (je 4×)
    private static string WriteDiff(string file, byte[] expected, byte[] actual, List<(int X, int Y)> diffs)
    {
        const int s = 4, w = Size * 3 * s, h = Size * s;
        var bad = diffs.ToHashSet();
        var px = new byte[w * h * 4];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                int panel = x / (Size * s), sx = x % (Size * s) / s, sy = y / s, src = (sy * Size + sx) * 4, dst = (y * w + x) * 4;
                byte[] c = panel == 0 ? expected[src..(src + 4)] : panel == 1 ? actual[src..(src + 4)]
                    : bad.Contains((sx, sy)) ? [255, 0, 0, 255] : [expected[src], expected[src + 1], expected[src + 2], (byte)(expected[src + 3] / 4)];
                (px[dst], px[dst + 1], px[dst + 2], px[dst + 3]) = (c[2], c[1], c[0], c[3]);
            }
        var dir = Path.Combine(AppContext.BaseDirectory, "TestResults", "RigDiff");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4)));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    [Fact]
    public void Unbekannter_Gegenstand_bekommt_die_allgemeinen_Posen()
    {
        // z. B. ein Gegenstand aus einer neueren Version: RigAnims.json führt dafür den Eintrag „*“
        foreach (var anim in RigCatalog.Anims)
            for (var i = 0; i < anim.FrameCount; i++)
                Assert.Equal(RigCatalog.Size * RigCatalog.Size * 4, RigRenderer.RenderFrame(new AvatarRecipe { Item = "gibt-es-nicht" }, anim.Id, i).Length);
    }
}
