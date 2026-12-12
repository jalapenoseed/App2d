using App2d.Animation;
using App2d.Core.Validation;

namespace App2d.Simulation.Player;

/// <summary>A buffered press keeps the equipped action and its input policy together.</summary>
internal abstract record AttackProfile(ResolvedAction Resolved, WeaponId Weapon, AttackKind Kind, float InputBufferSeconds)
{
    public ActionTiming Timing => Resolved.Timing;
}

internal sealed record MeleeAttackProfile(ResolvedAction Resolved, WeaponId Weapon, AttackKind Kind, float InputBufferSeconds)
    : AttackProfile(Resolved, Weapon, Kind, InputBufferSeconds)
{
    public float DamageEnd { get; } = Resolved.Timing.Seconds(Resolved.Timing.Action.Hits.Max(hit => hit.Finish));
}

internal sealed record ThrowProfile(ResolvedAction Resolved, WeaponId Weapon, ActionCue Launch, Vector2f LaunchPoint)
    : AttackProfile(Resolved, Weapon, AttackKind.Throw, Resolved.Timing.Duration);

/// <summary>One clock and one pending press for the player's swings, punches and throws.</summary>
internal sealed class AttackPlayback
{
    private (AttackProfile Profile, float Facing)? _queued;
    private float _facing;
    private ActionClock _clock;

    public AttackProfile? Profile { get; private set; }
    public int AttackId => _clock.Sequence;
    public float ElapsedSeconds => (float)_clock.Elapsed;
    public float SinceEnd { get; private set; } = float.PositiveInfinity;
    public bool IsInProgress => Profile is not null && !_clock.Complete;
    public bool PastDamageWindow => Profile is MeleeAttackProfile swing && _clock.Elapsed >= swing.DamageEnd;

    // The step can finish one action and start another. Contacts still belong to the action that made them.
    public readonly record struct Contact(MeleeAttackProfile Profile, ActionClock Clock, float Facing)
    {
        public int Sequence => Clock.Sequence;
    }
    public List<CharacterEvent> Events { get; } = [];
    public List<HitWindow> OpenHits { get; } = [];
    public Contact? Hit { get; private set; }
    public ThrowProfile? Released { get; private set; }

    public AttackState CaptureActionState() => IsInProgress && Profile is { } profile
        ? new(profile.Kind, ElapsedSeconds, profile.Timing.Duration, profile.Timing.Action.Name, profile.Weapon) { Clock = _clock }
        : default;

    public bool TryStart(AttackProfile next, float facing)
    {
        if (IsInProgress && Profile is { } current)
        {
            // Decide on the press. A large finishing step cannot expire an accepted input.
            if (current.Timing.Duration - ElapsedSeconds <= current.InputBufferSeconds) _queued = (next, facing);
            return false;
        }

        Start(next, facing);
        return true;
    }

    /// <summary>Returns true when a buffered action starts.</summary>
    public bool Update(float deltaSeconds)
    {
        Ensure.NonNegative(deltaSeconds);
        Events.Clear();
        OpenHits.Clear();
        Hit = null;
        Released = null;
        if (!IsInProgress || Profile is not { } current)
        {
            SinceEnd += deltaSeconds;
            return false;
        }

        _clock.Advance(deltaSeconds, Events);
        switch (current)
        {
            case MeleeAttackProfile swing:
                _clock.ActiveHits(OpenHits);
                if (OpenHits.Count > 0) Hit = new(swing, _clock, _facing);
                break;
            case ThrowProfile toss:
                foreach (var e in Events)
                {
                    if (e.IsCue && e.Name == toss.Launch.Name) Released = toss;
                }
                break;
        }

        if (IsInProgress || _queued is not { } next) return false;
        Start(next.Profile, next.Facing);
        return true;
    }

    public void Cancel()
    {
        Profile = null;
        _queued = null;
        Events.Clear();
        OpenHits.Clear();
        Hit = null;
        Released = null;
        _clock.Stop();
        SinceEnd = float.PositiveInfinity;
    }

    private void Start(AttackProfile next, float facing)
    {
        Profile = next;
        _facing = facing;
        _queued = null;
        _clock.Start(next.Resolved);
        SinceEnd = 0;
    }
}
