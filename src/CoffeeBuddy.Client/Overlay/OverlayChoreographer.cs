using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client.Overlay;

public enum OverlayPhase { Waiting, WalkIn, Idle, Reaction, WalkOut, Done }

/// <summary>
/// Ablauf eines Overlay-Auftritts ohne UI (PLAN.md 5.3): WalkIn von rechts → Idle (ab und zu <c>use</c>) →
/// Reaktion auf den Klick → WalkOut nach rechts. 30 s ohne Klick oder Zurückziehen → direkt WalkOut.
/// Die Position ist ein ganzzahliger Versatz in physischen Pixeln nach rechts (0 = Ziel, <see cref="WalkDistance"/> = außerhalb).
/// Threadsicher; Ereignisse kommen auf dem Timer-Thread.
/// </summary>
public sealed class OverlayChoreographer : IDisposable
{
    public static readonly TimeSpan WalkDuration = TimeSpan.FromSeconds(1.2);
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan UseMinInterval = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan UseMaxInterval = TimeSpan.FromSeconds(10);

    /// <summary>Reaktionen laufen zwei Durchgänge lang.</summary>
    public const int ReactionCycles = 2;

    private readonly TimeProvider _time;
    private readonly Random _random;
    private readonly Lock _lock = new();
    private ITimer? _phaseTimer, _timeoutTimer, _useTimer;
    private DateTimeOffset _moveStart;
    private TimeSpan _moveDuration;
    private int _moveFrom, _moveTo;

    public OverlayChoreographer(TimeProvider time, int walkDistance, Random? random = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(walkDistance);
        _time = time;
        _random = random ?? Random.Shared;
        WalkDistance = walkDistance;
        _moveFrom = _moveTo = walkDistance;
    }

    public int WalkDistance { get; }
    public OverlayPhase Phase { get; private set; } = OverlayPhase.Waiting;
    public string Animation { get; private set; } = "walk";
    public bool Loop { get; private set; } = true;
    public bool Mirrored { get; private set; }
    /// <summary>Sprechblase und Buttons sichtbar (nur im Idle).</summary>
    public bool BubbleVisible { get; private set; }
    public ResponseKind? Response { get; private set; }
    /// <summary>Endete durch Zeitablauf (Anfrage bleibt offen).</summary>
    public bool TimedOut { get; private set; }

    /// <summary>Zustand oder Animation hat sich geändert.</summary>
    public event Action? Changed;

    /// <summary>Avatar ist hinausgelaufen.</summary>
    public event Action? Finished;

    /// <summary>Aktueller Versatz nach rechts in physischen Pixeln.</summary>
    public int Offset
    {
        get { lock (_lock) return OffsetUnlocked(); }
    }

    /// <summary>Gerade in Bewegung (WalkIn/WalkOut).</summary>
    public bool IsMoving => Phase is OverlayPhase.WalkIn or OverlayPhase.WalkOut;

    public static string ReactionAnimation(ResponseKind kind) => kind switch
    {
        ResponseKind.Accept => "happy",
        ResponseKind.Decline => "sad",
        _ => "wave",
    };

    /// <summary>Dauer eines Durchgangs einer Rig-Animation.</summary>
    public static TimeSpan AnimationLength(string anim)
    {
        var info = RigCatalog.Anims.First(a => a.Id == anim);
        return TimeSpan.FromSeconds((double)info.FrameCount / info.Fps);
    }

    public void Start()
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.Waiting) return;
            Phase = OverlayPhase.WalkIn;
            SetAnim("walk", loop: true, mirrored: false);
            MoveTo(0, WalkDuration);
            _phaseTimer = Once(WalkDuration, Land);
        }
        Changed?.Invoke();
    }

    /// <summary>Klick auf einen Antwort-Button. Nur im Idle wirksam.</summary>
    public bool Respond(ResponseKind kind)
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.Idle) return false;
            StopIdleTimers();
            Phase = OverlayPhase.Reaction;
            Response = kind;
            BubbleVisible = false;
            var anim = ReactionAnimation(kind);
            SetAnim(anim, loop: true, mirrored: false);
            _phaseTimer = Once(AnimationLength(anim) * ReactionCycles, BeginWalkOut);
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Anfrage zurückgezogen oder anderweitig beantwortet: ohne Reaktion hinaus.</summary>
    public void Withdraw()
    {
        lock (_lock)
        {
            if (Phase is not (OverlayPhase.WalkIn or OverlayPhase.Idle)) return;
            StopIdleTimers();
            _phaseTimer?.Dispose();
        }
        BeginWalkOut();
    }

    /// <summary>Spielt einmal <c>use</c> (Schluck, Zug, Bissen), falls gerade Idle ohne andere Animation.</summary>
    public void PlayUse()
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.Idle || Animation != "idle") return;
            _useTimer?.Dispose();
            SetAnim("use", loop: false, mirrored: false);
            _useTimer = Once(AnimationLength("use"), EndUse);
        }
        Changed?.Invoke();
    }

    private void Land()
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.WalkIn) return;
            Phase = OverlayPhase.Idle;
            BubbleVisible = true;
            SetAnim("idle", loop: true, mirrored: false);
            _timeoutTimer = Once(Timeout, OnTimeout);
            ScheduleUse();
        }
        Changed?.Invoke();
    }

    private void EndUse()
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.Idle || Animation != "use") return;
            SetAnim("idle", loop: true, mirrored: false);
            ScheduleUse();
        }
        Changed?.Invoke();
    }

    private void OnTimeout()
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.Idle) return;
            TimedOut = true;
            StopIdleTimers();
        }
        BeginWalkOut();
    }

    private void BeginWalkOut()
    {
        lock (_lock)
        {
            if (Phase is OverlayPhase.WalkOut or OverlayPhase.Done) return;
            var from = OffsetUnlocked();
            Phase = OverlayPhase.WalkOut;
            BubbleVisible = false;
            SetAnim("walk", loop: true, mirrored: true);
            var duration = WalkDuration * ((double)(WalkDistance - from) / WalkDistance);
            MoveTo(WalkDistance, duration);
            _phaseTimer?.Dispose();
            _phaseTimer = Once(duration, Finish);
        }
        Changed?.Invoke();
    }

    private void Finish()
    {
        lock (_lock)
        {
            if (Phase != OverlayPhase.WalkOut) return;
            Phase = OverlayPhase.Done;
            DisposeTimers();
        }
        Changed?.Invoke();
        Finished?.Invoke();
    }

    private void ScheduleUse()
    {
        var span = UseMaxInterval - UseMinInterval;
        var due = UseMinInterval + span * _random.NextDouble();
        _useTimer?.Dispose();
        _useTimer = Once(due, PlayUse);
    }

    private void MoveTo(int target, TimeSpan duration)
    {
        _moveFrom = OffsetUnlocked();
        _moveTo = target;
        _moveStart = _time.GetUtcNow();
        _moveDuration = duration;
    }

    private int OffsetUnlocked()
    {
        if (_moveDuration <= TimeSpan.Zero) return _moveTo;
        var t = Math.Clamp((_time.GetUtcNow() - _moveStart) / _moveDuration, 0, 1);
        return _moveFrom + (int)Math.Round((_moveTo - _moveFrom) * t, MidpointRounding.AwayFromZero);
    }

    private void SetAnim(string anim, bool loop, bool mirrored)
    {
        Animation = anim;
        Loop = loop;
        Mirrored = mirrored;
    }

    /// <summary>Einmaliger Timer; mindestens 1 ms, damit er nie synchron im Lock feuert.</summary>
    private ITimer Once(TimeSpan due, Action action) =>
        _time.CreateTimer(_ => action(), null, due < MinDue ? MinDue : due, System.Threading.Timeout.InfiniteTimeSpan);

    private static readonly TimeSpan MinDue = TimeSpan.FromMilliseconds(1);

    private void StopIdleTimers()
    {
        _timeoutTimer?.Dispose();
        _timeoutTimer = null;
        _useTimer?.Dispose();
        _useTimer = null;
    }

    private void DisposeTimers()
    {
        StopIdleTimers();
        _phaseTimer?.Dispose();
        _phaseTimer = null;
    }

    public void Dispose()
    {
        lock (_lock) DisposeTimers();
    }
}
