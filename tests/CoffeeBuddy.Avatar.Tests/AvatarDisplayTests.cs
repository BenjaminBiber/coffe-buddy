using System.Runtime.ExceptionServices;
using System.Windows.Media;
using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Shared;
using Microsoft.Extensions.Time.Testing;

namespace CoffeeBuddy.Avatar.Tests;

/// <summary>Führt WPF-Code auf einem eigenen STA-Thread aus.</summary>
internal static class Sta
{
    public static void Run(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }
}

public class PixelScalerTests
{
    [Theory]
    [InlineData(1.0, 2)]
    [InlineData(1.25, 3)]
    [InlineData(1.5, 3)]
    [InlineData(2.0, 4)]
    [InlineData(0.1, 1)]
    public void Factor_RoundsTwiceDpi(double dpi, int expected) => Assert.Equal(expected, PixelScaler.Factor(dpi));

    [Fact]
    public void Scale_IsNearestNeighborOfRigFrame()
    {
        const int n = RigCatalog.Size, f = 3;
        var src = RigRenderer.RenderFrame(new AvatarRecipe(), "walk", 2);
        var scaled = PixelScaler.Scale(src, n, n, f);
        Assert.Equal(n * f * n * f * 4, scaled.Length);
        for (int y = 0; y < n * f; y++)
            for (int x = 0; x < n * f; x++)
                for (int c = 0; c < 4; c++)
                    Assert.Equal(src[((y / f) * n + x / f) * 4 + c], scaled[(y * n * f + x) * 4 + c]);
    }

    [Fact]
    public void Mirror_SwapsColumns()
    {
        const int n = RigCatalog.Size;
        var src = RigRenderer.RenderFrame(new AvatarRecipe(), "wave", 1);
        var m = PixelScaler.Mirror(src, n, n);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                for (int c = 0; c < 4; c++)
                    Assert.Equal(src[(y * n + x) * 4 + c], m[(y * n + n - 1 - x) * 4 + c]);
        Assert.Equal(src, PixelScaler.Mirror(m, n, n));
    }

    [Fact]
    public void DisplaySize_IsPhysicalPixelsOverDpi() => Assert.Equal(160 / 1.25, PixelScaler.DisplaySize(160, 1.25));
}

public class AvatarFrameCacheTests
{
    [Fact]
    public void Get_SameKey_ReturnsSameFrozenInstance()
    {
        var cache = new AvatarFrameCache();
        var a = cache.Get(new AvatarRecipe(), "idle", 0, scale: 2);
        var b = cache.Get(new AvatarRecipe(), "idle", 0, scale: 2);
        Assert.Same(a, b);
        Assert.True(a.IsFrozen);
        Assert.Equal(PixelFormats.Bgra32, a.Format);
        Assert.Equal(160, a.PixelWidth);
        Assert.NotSame(a, cache.Get(new AvatarRecipe(), "idle", 0, mirrored: true, scale: 2));
        Assert.NotSame(a, cache.Get(new AvatarRecipe { Hair = "bald" }, "idle", 0, scale: 2));
        Assert.NotSame(a, cache.Get(new AvatarRecipe(), "idle", 0, itemOverride: "water", scale: 2));
    }

    [Fact]
    public void Get_PixelsAreBgraOfRigFrame()
    {
        const int n = RigCatalog.Size;
        var rgba = RigRenderer.RenderFrame(new AvatarRecipe(), "use", 3);
        var bmp = new AvatarFrameCache().Get(new AvatarRecipe(), "use", 3);
        var bgra = new byte[n * n * 4];
        bmp.CopyPixels(bgra, n * 4, 0);
        for (int i = 0; i < rgba.Length; i += 4)
        {
            Assert.Equal(rgba[i], bgra[i + 2]);
            Assert.Equal(rgba[i + 1], bgra[i + 1]);
            Assert.Equal(rgba[i + 2], bgra[i]);
            Assert.Equal(rgba[i + 3], bgra[i + 3]);
        }
    }

    [Fact]
    public void Get_EvictsLeastRecentlyUsed()
    {
        var cache = new AvatarFrameCache(capacity: 2);
        var r = new AvatarRecipe();
        var f0 = cache.Get(r, "idle", 0);
        cache.Get(r, "idle", 1);
        cache.Get(r, "idle", 0);
        cache.Get(r, "idle", 2);
        Assert.Equal(2, cache.Count);
        Assert.Same(f0, cache.Get(r, "idle", 0));
    }
}

public class AvatarAnimatorTests
{
    [Fact]
    public void Play_AdvancesWithAnimationFps()
    {
        var time = new FakeTimeProvider();
        var walk = RigCatalog.Anims.First(a => a.Id == "walk");
        using var animator = new AvatarAnimator(time);
        int changes = 0;
        animator.FrameChanged += (_, _) => changes++;
        animator.Play("walk", loop: true);
        Assert.Equal(0, animator.CurrentFrame);
        var step = TimeSpan.FromSeconds(1.0 / walk.Fps);
        time.Advance(step);
        Assert.Equal(1, animator.CurrentFrame);
        for (int i = 1; i < walk.FrameCount; i++) time.Advance(step);
        Assert.Equal(0, animator.CurrentFrame);
        Assert.Equal(1 + walk.FrameCount, changes);
    }

    [Fact]
    public void Play_NoLoop_RaisesCompletedAndStays()
    {
        var time = new FakeTimeProvider();
        var use = RigCatalog.Anims.First(a => a.Id == "use");
        using var animator = new AvatarAnimator(time);
        int completed = 0;
        animator.Completed += (_, _) => completed++;
        animator.Play("use", loop: false);
        var step = TimeSpan.FromSeconds(1.0 / use.Fps);
        for (int i = 0; i < use.FrameCount - 1; i++) time.Advance(step);
        Assert.Equal(0, completed);
        Assert.Equal(use.FrameCount - 1, animator.CurrentFrame);
        time.Advance(step);
        Assert.Equal(1, completed);
        Assert.False(animator.IsPlaying);
        time.Advance(step * 5);
        Assert.Equal(1, completed);
        Assert.Equal(use.FrameCount - 1, animator.CurrentFrame);
    }

    [Fact]
    public void Play_UnknownAnimation_Throws() =>
        Assert.Throws<ArgumentException>(() => new AvatarAnimator(new FakeTimeProvider()).Play("nope"));
}

public class AvatarViewTests
{
    [Fact]
    public void View_HasPixelSharpSettingsAndDefaults() => Sta.Run(() =>
    {
        var view = new AvatarView();
        Assert.Equal(BitmapScalingMode.NearestNeighbor, RenderOptions.GetBitmapScalingMode(view));
        Assert.True(view.SnapsToDevicePixels);
        Assert.True(view.UseLayoutRounding);
        Assert.Equal("idle", view.Animation);
        Assert.True(view.Loop);
        view.Mirrored = true;
        view.ItemOverride = "water";
    });
}
