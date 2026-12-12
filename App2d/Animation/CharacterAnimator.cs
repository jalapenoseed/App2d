using App2d.Cast.Skeletons;
using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Validation;

namespace App2d.Animation;

/// <summary>Something an animator passed while stepping: a clip's marker, or one of an action's cues.</summary>
public readonly record struct CharacterEvent(string Name, bool IsCue, string? Sound, string? Action, int Sequence);

/// <summary>
/// The animation of one character in play: which role it is in and how far through, the action it is taking, and its pose.
/// It never moves the character; whoever does tells it each step where the character is and how far it went. A walk advances
/// by the ground actually covered over the clip's stride, so feet keep pace with the body. A masked action plays over the
/// role underneath, which keeps its own time and its planted feet. Every marker and cue is reported by the step that passes it.
/// It keeps one <see cref="Pose"/> and samples into it every step, so stepping allocates nothing.
/// </summary>
public sealed class CharacterAnimator
{
    public const string Idle = "idle";
    public const string Walk = "walk";
    public const string Run = "run";
    public const string Hit = "hit";
    public const string Death = "death";
    public const string Attack = "attack";
    public const string Launch = "launch";
    public const string Charge = "charge";
    public const string ChargeWindup = "charge-windup";
    public const string ChargeRush = "charge-rush";
    public const string ChargeBrake = "charge-brake";

    public const float RoleBlendSeconds = .1f;
    public const float ActionBlendSeconds = .06f;

    private readonly CharacterPlayback _playback;
    private ActionClock _action;
    private bool _reversed;
    private SkeletonMask2D? _actionMask;
    private SkeletonClip2D _roleClip;
    private float _stride;

    public CharacterAnimator(Combatant character)
    {
        Character = character;
        _playback = new(character.Skeleton);
        // Preview idle without planting at the origin. The first step supplies the actual placement.
        _roleClip = Clip(Idle);
        _stride = MathF.Abs(_roleClip.Stride(character.Skeleton).X);
        Pose.Resample(_roleClip, 0);
    }

    public Combatant Character { get; }
    public string Role { get; private set; } = Idle;
    public double RoleTime { get; private set; }
    public CharacterAction? Action => _action.Action;
    public double ActionTime => _action.ClipTime;

    /// <summary>The action's time before the latest step, so a hit shorter than the step is not missed.</summary>
    public double PreviousActionTime => _action.PreviousClipTime;

    /// <summary>Identity supplied by the clock that started this action.</summary>
    public int ActionSequence => _action.Sequence;
    internal ActionClock ActionStep => _action;
    public int Facing { get; private set; } = 1;

    /// <summary>Time since the character was made, independent of the role or action.</summary>
    public double Clock => Pose.Clock;

    /// <summary>The character as the latest step left it. It is the same pose every step, sampled again in place.</summary>
    public CharacterPose Pose => _playback.Pose;
    public CharacterFrame Frame => _playback.Frame;
    public bool ActionComplete => _action.Complete;
    internal float ActionDuration => Action is null ? 0 : _action.Timing.Duration;

    /// <summary>Whether the role is playing: no action, or a masked one over it.</summary>
    public bool Locomoting => Action is null || _actionMask is not null;

    private SkeletonClip2D Clip(string role) => Character.Clip(role) ?? throw new InvalidOperationException($"'{Character.Name}' has no '{role}' clip.");

    /// <summary>Starts a known action. An optional moving mask lets a full-body clip play
    /// over locomotion without modifying the shared action.</summary>
    public bool TryStart(string action, SkeletonMask2D? movingMask = null)
    {
        if (Character.Action(action) is not { } found) return false;
        Start(Character.Resolve(found), movingMask);
        return true;
    }

    internal void Start(ResolvedAction resolved, SkeletonMask2D? movingMask = null)
    {
        BeginActionPose(resolved.Timing.Action, movingMask);
        _action.Start(resolved);
    }

    private void BeginActionPose(CharacterAction found, SkeletonMask2D? movingMask)
    {
        _actionMask = found.Mask ?? movingMask;
        // A masked clip already has its own authored weight curve.
        if (found.Mask is null) _playback.Blend(CharacterPlayback.BlendTime(found.Clip));
        else if (Action is not null) _playback.Blend(ActionBlendSeconds);
        if (_actionMask is null) _playback.Lift();
    }

    /// <summary>Adopt the simulation's exact step, including its play identity. Gameplay already emitted the cues.</summary>
    internal void FollowAction(in ActionClock clock, SkeletonMask2D? movingMask)
    {
        if (clock.Action is not { } action) throw new ArgumentException("Expected an active action.", nameof(clock));
        if (!ReferenceEquals(Action, action) || clock.Sequence != _action.Sequence) BeginActionPose(action, movingMask);
        else _actionMask ??= movingMask;
        _action = clock;
    }

    /// <summary>For externally timed clips such as spell progress or bow recoil.</summary>
    internal void FollowAction(CharacterAction action, double progress, SkeletonMask2D? movingMask = null, bool restart = false)
    {
        var seconds = Reald.Clamp01(progress) * action.Clip.Duration;
        if (restart || !ReferenceEquals(Action, action) || seconds < ActionTime)
        {
            Start(Character.Resolve(action), movingMask);
        }
        else _actionMask ??= movingMask;
        _action.Seek(seconds);
    }

    /// <summary>Returns to the role. A masked action leaves the gait and its anchors intact.</summary>
    public void EndAction()
    {
        if (Action is not { } action) return;
        var blend = action.Weight(ActionTime) > 1e-3f;
        _action.Stop();
        if (blend) _playback.Blend(RoleBlendSeconds);
        if (_actionMask is null)
        {
            _playback.Lift();
            RoleTime = 0;
        }
    }

    /// <summary>Plays a role from its start, even the one already playing, and ends any action. A clip that does not loop then holds its end.</summary>
    public void Play(string role, bool reversed = false)
    {
        StartRole(role, ActionBlendSeconds, reversed);
        _action.Stop();
    }

    private void StartRole(string role, float blendSeconds, bool reversed = false)
    {
        SetRole(role, Clip(role), 0, reversed);
        _playback.Blend(blendSeconds);
        _playback.Lift();
    }

    private void SetRole(string role, SkeletonClip2D clip, double seconds, bool reversed)
    {
        Role = role;
        RoleTime = seconds;
        _reversed = reversed;
        if (_roleClip == clip) return;
        _roleClip = clip;
        _stride = MathF.Abs(clip.Stride(Character.Skeleton).X);
    }

    /// <summary>The ground under the character moved; planted limbs ride with it.</summary>
    public void Carry(Vector2f delta) => _playback.Carry(delta);

    /// <summary>The character left the ground; planted limbs let go.</summary>
    public void Lift() => _playback.Lift();

    /// <summary>
    /// Advances one step and poses the character at <paramref name="position"/>. <paramref name="groundDistance"/> is how far
    /// it moved along the ground this step. <paramref name="hold"/> freezes the role where it is.
    /// <paramref name="attachmentState"/> can override a state selected by the clip.
    /// Equipment layers follow the action. Set planted to false in flight to release all contacts.
    /// </summary>
    public void Step(
        float dt,
        Vector2f position,
        int facing,
        string role,
        float groundDistance,
        bool hold,
        List<CharacterEvent> events,
        (string Slot, string State)? attachmentState = null,
        bool planted = true,
        ReadOnlySpan<PoseOverlay?> equipment = default)
    {
        if (Action is not null) _action.Advance(dt, events);
        if (Locomoting)
        {
            if (role != Role) StartRole(role, RoleBlendSeconds);
            if (!hold)
            {
                var clip = _roleClip;
                var advance = clip.Loop && _stride > 1e-4f ? groundDistance / _stride * clip.Duration : dt;
                var from = RoleTime;
                var to = RoleTime + advance;
                CrossRoleMarkers(clip, from, to, events);
                RoleTime = clip.Loop ? to : Math.Min(to, clip.Duration);
            }
        }

        var frame = new CharacterFrame(Role, _roleClip, RoleTime, _roleClip.Loop, Planted: planted, ReverseMotion: _reversed);
        Sample(Compose(frame), dt, Clock + dt, position, facing, equipment);
        if (attachmentState is { } state) Character.ApplyAttachmentState(Pose, state.Slot, state.State);
    }

    /// <summary>Combine the selected role with the current action before any presentation delay.</summary>
    internal CharacterFrame Compose(CharacterFrame role, double presentationProgress = 0)
    {
        if (Locomoting) SetRole(role.Key, role.Clip, role.Seconds, role.ReverseMotion);
        if (Action is not { } active) return role;
        var seconds = Math.Min(ActionTime + presentationProgress * active.Clip.Duration, active.Clip.Duration);
        return role.WithAction(active, seconds, _actionMask);
    }

    internal void Sample(CharacterFrame frame, float dt, double clock, Vector2f position, int facing,
        ReadOnlySpan<PoseOverlay?> equipment, float blendSeconds = 0)
    {
        Facing = facing;
        _playback.Sample(frame, dt, clock, position, facing < 0, equipment, blendSeconds);
    }

    internal void Reset()
    {
        Play(Idle);
        _action = default;
        _playback.Reset();
        Pose.Clock = 0;
    }

    /// <summary>Fills a list with the hits open during the last step, replacing what it held. Unlike the sequence, it allocates nothing.</summary>
    public void ActiveHits(List<HitWindow> open) => _action.ActiveHits(open);

    private void CrossRoleMarkers(SkeletonClip2D clip, double from, double to, List<CharacterEvent> events)
    {
        if (clip.Markers.Length == 0 || to <= from) return;
        var duration = clip.Loop ? clip.Duration : 0;
        for (var cycle = clip.Loop ? Math.Floor(from / duration) : 0; cycle * duration <= to; cycle++)
        {
            foreach (var marker in clip.Markers)
            {
                var time = cycle * duration + marker.Time;
                if (NumericValidation.IsInRange(time, from, to, from == 0 ? RangeBounds.Closed : RangeBounds.OpenClosed))
                    events.Add(new(marker.Name, false, null, null, ActionSequence));
            }
            if (!clip.Loop) break;
        }
    }
}

/// <summary>A wince is independent of whether the hit interrupts the current action.</summary>
internal struct DamageExpression
{
    private float _remaining;

    public void Wince(float seconds) => _remaining = seconds;
    public void Tick(float dt) => _remaining = MathF.Max(0, _remaining - dt);
    public readonly string? State(bool alive) => !alive ? "knocked-out" : _remaining > 0 ? "hurt" : null;
}

/// <summary>
/// How a character reacts to being hit. Whoever deals damage says when; the character's "hit" and "death" clips say what it
/// looks like. A hit ends the action and staggers the character for the length of the hit clip, or a given time without
/// one; while staggered it should not be steered, so a knockback carries. Death plays once and holds its last frame.
/// </summary>
public sealed class CharacterReaction(float staggerSeconds = .3f)
{
    private DamageExpression _damage;
    public float Stagger { get; private set; }
    public bool Staggered => Stagger > 0;

    /// <summary>A hit can show on the face even during an action that cannot be interrupted.</summary>
    public void Wince(float seconds) => _damage.Wince(seconds);

    public (string Slot, string State)? Expression(bool alive) =>
        _damage.State(alive) is { } state ? (PersonFace.Slot, state) : null;

    public void Hit(CharacterAnimator animator, int incomingDirection = 0)
    {
        animator.EndAction();
        var clip = animator.Character.Clip(CharacterAnimator.Hit);
        Stagger = clip?.Duration ?? staggerSeconds;
        if (clip is not null) animator.Play(CharacterAnimator.Hit, incomingDirection * animator.Facing > 0);
    }

    public void Die(CharacterAnimator animator, int incomingDirection = 0)
    {
        animator.EndAction();
        Stagger = 0;
        if (animator.Character.Clip(CharacterAnimator.Death) is not null) animator.Play(CharacterAnimator.Death, incomingDirection * animator.Facing > 0);
    }

    /// <summary>Advances the wince and stagger timers. True on the step the stagger ends.</summary>
    public bool Tick(float dt)
    {
        _damage.Tick(dt);
        if (!Staggered) return false;
        Stagger = MathF.Max(0, Stagger - dt);
        return !Staggered;
    }

    /// <summary>The role to play instead of moving about: death when dead, hit while staggered, if the character has the clip.</summary>
    public string? Role(Character character, bool alive)
    {
        var role = !alive ? CharacterAnimator.Death : Staggered ? CharacterAnimator.Hit : null;
        return role is not null && character.Clip(role) is not null ? role : null;
    }
}
