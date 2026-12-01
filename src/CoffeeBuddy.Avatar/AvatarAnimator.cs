using CoffeeBuddy.Avatar.Rig;

namespace CoffeeBuddy.Avatar;

/// <summary>
/// Spielt eine Rig-Animation mit ihrer fps ab. Events kommen auf dem Timer-Thread;
/// die Anzeige marshallt selbst auf den UI-Thread.
/// </summary>
public sealed class AvatarAnimator(TimeProvider time) : IDisposable
{
    private readonly object _gate = new();
    private ITimer? _timer;
    private int _frameCount;

    public string? Animation { get; private set; }
    public string? Item { get; private set; }
    public bool Loop { get; private set; }
    public bool Mirrored { get; private set; }
    public int CurrentFrame { get; private set; }
    public bool IsPlaying { get; private set; }

    public event EventHandler? FrameChanged;
    public event EventHandler? Completed;

    /// <param name="item">Gegenstand in der Hand: mit eigener Animation bestimmt er Länge und Tempo (<see cref="RigCatalog.AnimOf"/>).</param>
    public void Play(string anim, bool loop = true, bool mirrored = false, string? item = null)
    {
        if (RigCatalog.Anims.All(a => a.Id != anim)) throw new ArgumentException($"Unbekannte Animation: {anim}", nameof(anim));
        var info = RigCatalog.AnimOf(anim, item);
        lock (_gate)
        {
            _timer?.Dispose();
            Animation = anim;
            Item = item;
            Loop = loop;
            Mirrored = mirrored;
            CurrentFrame = 0;
            _frameCount = info.FrameCount;
            IsPlaying = true;
            var period = TimeSpan.FromSeconds(1.0 / info.Fps);
            _timer = time.CreateTimer(_ => Tick(), null, period, period);
        }
        FrameChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            IsPlaying = false;
        }
    }

    private void Tick()
    {
        bool completed;
        lock (_gate)
        {
            if (!IsPlaying) return;
            completed = !Loop && CurrentFrame + 1 >= _frameCount;
            if (completed)
            {
                _timer?.Dispose();
                _timer = null;
                IsPlaying = false;
            }
            else CurrentFrame = (CurrentFrame + 1) % _frameCount;
        }
        if (completed) Completed?.Invoke(this, EventArgs.Empty);
        else FrameChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => Stop();
}
