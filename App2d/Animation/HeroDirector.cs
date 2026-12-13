using App2d.Core.Characters;
using App2d.Cast.Skeletons;
using App2d.Simulation.Player;

namespace App2d.Animation;

/// <summary>
/// Selects one frame per update. Movement advances by the distance the feet travel in model units.
/// Player velocities are in world units per second. Attack progress comes from the current player action.
/// </summary>
public sealed partial class HeroDirector(HeroMoves moves, float worldUnitsPerModelUnit = 1)
{
    /// <summary>Height climbed per climb cycle: two rungs of the ladder the clip is keyed against.</summary>
    public const float ClimbRise = 1.1f;
    private readonly float _walkStride = MathF.Abs(moves[HeroMoves.Walk].Stride(moves.Skeleton).X);
    private readonly float _runStride = MathF.Abs(moves[HeroMoves.Run].Stride(moves.Skeleton).X);
    private Vector2f _position;
    private bool _hasState;
    private double _stateClock, _keyStart, _reactionStart = double.NegativeInfinity, _celebrateStart = double.NegativeInfinity;
    private double _climbStart = double.NegativeInfinity, _climbEnd = double.NegativeInfinity, _airStart, _landUntil = double.NegativeInfinity;
    private double _dashStart;
    private double _cycle;
    private bool _outpaced;
    private string? _reaction;
    private CharacterFrame _frame;
    internal CharacterAnimator Animator { get; } = new(moves.Hero);
    private Recovery? _recovery;
    private readonly record struct Recovery(string Key, WeaponId Weapon, double Start);

    internal PlayerState State { get; private set; }
    internal double Clock { get; private set; }
    public HeroMoves Moves => moves;
    public float HardLandingSpeed { get; init; }
    public string Key => _frame.Key ?? "";

    public void PlayHit()
    {
        ResetContact();
        _face.Hit();
        Interrupt();
        _reaction = HeroMoves.Hit;
        _reactionStart = Clock;
        RefreshFrame();
    }

    public void PlayDeath()
    {
        ResetContact();
        Interrupt();
        _reaction = HeroMoves.Death;
        _reactionStart = Clock;
        RefreshFrame();
    }

    public void PlayCelebrate()
    {
        // The level stops ticking at the goal. A held action must not mask the celebration forever.
        State = State with { Action = default, IsDrawingBow = false, IsDashing = false, Spells = default, IsGuarding = false };
        Interrupt();
        _face.Celebrate();
        _celebrateStart = Clock;
        RefreshFrame();
    }

    public void Reset()
    {
        Clock = _stateClock = 0;
        _reaction = null;
        _reactionStart = _celebrateStart = _climbStart = _climbEnd = _landUntil = double.NegativeInfinity;
        _recovery = null;
        _face.Reset();
        Animator.Reset();
        ResetContact();
        _history.Clear();
        _frame = default;
        State = default;
        _hasState = false;
    }

    /// <summary>A new authoritative state; <paramref name="feet"/> is its feet position in model units.</summary>
    public void ApplyState(PlayerState state, Vector2f feet, double clock)
    {
        if (_hasState) AdvanceGait(state, feet, Math.Max(0, clock - _stateClock));
        UpdateAction(state, clock);
        if (state.LandingSpeedThisFrame > 0)
        {
            _landUntil = state.LandingSpeedThisFrame >= HardLandingSpeed
                ? clock + moves[HeroMoves.Land].Duration : double.NegativeInfinity;
        }

        if (state.IsClimbingLadder && !State.IsClimbingLadder) _climbStart = clock;
        if (!state.IsClimbingLadder && State.IsClimbingLadder) _climbEnd = clock;
        if (state.IsDashing && !State.IsDashing) _dashStart = clock;
        if (!state.IsGrounded && (!_hasState || State.IsGrounded)) _airStart = clock;

        State = state;
        _position = feet;
        _hasState = true;
        Clock = _stateClock = clock;
        RefreshFrame();
    }

    private void AdvanceGait(PlayerState state, Vector2f feet, double dt)
    {
        var (covered, stride) = Key switch
        {
            HeroMoves.Walk when state.IsGrounded => (MathF.Abs(feet.X - _position.X), _walkStride),
            HeroMoves.Run when state.IsGrounded => (MathF.Abs(feet.X - _position.X), _runStride),
            HeroMoves.Climb when state.IsClimbingLadder => (MathF.Abs(feet.Y - _position.Y), ClimbRise),
            _ => (0f, 0f),
        };
        if (stride <= 0) return;
        var matched = covered / stride * moves[Key].Duration;
        var limit = MaxCadence * dt;
        _outpaced = matched > limit + 1e-9;
        _cycle += Math.Min(matched, limit);
    }

    private void Interrupt()
    {
        Animator.EndAction();
        _recovery = null;
    }

    private bool HitActive(double clock) => _reaction == HeroMoves.Hit && clock - _reactionStart < moves[HeroMoves.Hit].Duration;

    private void UpdateAction(PlayerState state, double clock)
    {
        if (!state.IsAlive || HitActive(clock))
        {
            Interrupt();
            return;
        }
        if (state.Weapons != State.Weapons) Interrupt();

        var action = state.Action;
        var previous = State.Action;
        if (state.Spells.IsCastingBlast || state.Spells.IsCastingStickyBlast)
        {
            var progress = state.Spells.IsCastingBlast ? state.Spells.BlastProgress : state.Spells.StickyBlastProgress;
            Animator.FollowAction(moves.Action(HeroCombat.EnergyBlast), progress);
            _recovery = null;
            return;
        }

        var selected = action.IsActive ? action.Clock.Action ?? action.Kind switch
        {
            AttackKind.Shot when state.Weapons.Contains(WeaponId.Bow) => moves.Action(state.IsWallGripping ? HeroCombat.WallShot : HeroCombat.Shoot),
            AttackKind.Downward => moves.Action(HeroMoves.DownAttack),
            AttackKind.Melee or AttackKind.Punch or AttackKind.Throw => moves.Action(action.Swing),
            _ => null
        } : null;

        if (selected is null)
        {
            if (Animator.Action?.Recovery is { } clip) _recovery = new(moves.KeyFor(clip), previous.Weapon, clock);
            Animator.EndAction();
            return;
        }

        var mask = UseUpperBody(state, action.Kind) ? PersonSkeleton.UpperBody : null;
        if (action.Clock.Action is not null) Animator.FollowAction(action.Clock, mask);
        else Animator.FollowAction(selected, (double)action.ElapsedSeconds / action.DurationSeconds, mask,
            restart: action.Weapon != previous.Weapon || action.Kind != previous.Kind);
        _recovery = null;
    }

    private bool UseUpperBody(PlayerState state, AttackKind kind) => kind switch
    {
        AttackKind.Downward => false,
        AttackKind.Shot => !state.IsWallGripping,
        _ => !state.IsGrounded || state.IsClimbingLadder || state.IsWallGripping || Speed(state) > WalkSpeedThreshold
    };

    public void Advance(float dt)
    {
        Clock += dt;
        RefreshFrame();
    }

    /// <summary>Reads the last selection without advancing a swing, gait or recovery.</summary>
    public CharacterFrame Frame() => _frame;

    private void RefreshFrame()
    {
        if (!_hasState) return;
        if (_recovery is { } recovery && Clock - recovery.Start >= moves[recovery.Key].Duration)
            _recovery = null;

        // Presentation can run ahead between ticks. Keep the combat clock authoritative.
        var extra = State.Action.IsActive ? (Clock - _stateClock) / State.Action.DurationSeconds : 0;
        var frame = Animator.Compose(SelectFrame(), extra);
        if (!Animator.Locomoting) frame = frame with { Key = moves.KeyFor(frame.Clip) };
        if (frame.Key != Key)
        {
            _keyStart = Clock;
            _cycle = 0;
            _outpaced = false;
        }
        // An interruption cancels the put-away instead of resuming it after the reaction.
        if (_recovery is { } playing && frame.PropClip != moves[playing.Key]) _recovery = null;
        _frame = moves.EquipHand(frame, State.Weapons.Left);
    }

    private CharacterFrame Play(string id, double seconds, WeaponId gear, PoseOverlay? overlay = null)
    {
        var clip = moves[id];
        return new(id, clip, seconds, clip.Loop, overlay, gear);
    }

    private CharacterFrame SelectFrame()
    {
        var s = State;
        var gear = _recovery?.Weapon ??
            (s.Weapons.Contains(WeaponId.Sword) ? WeaponId.Sword : WeaponId.None);

        if (!s.IsAlive)
            return Play(HeroMoves.Death, _reaction == HeroMoves.Death ? Clock - _reactionStart : moves[HeroMoves.Death].Duration, gear);
        if (HitActive(Clock))
            return Play(HeroMoves.Hit, Clock - _reactionStart, gear);

        if (Animator.Action is { } action)
        {
            gear = action.Name switch
            {
                HeroCombat.Shoot or HeroCombat.WallShot => WeaponId.Bow,
                HeroCombat.EnergyBlast or HeroCombat.LeftPunch or HeroCombat.RightPunch => WeaponId.None,
                _ => s.Action.Weapon
            };
            return Locomotion(gear);
        }
        if (s.Spells.IsHealing)
            return Play(HeroMoves.HealGather, s.Spells.HealProgress * moves[HeroMoves.HealGather].Duration, gear);
        if (s.IsDrawingBow)
        {
            var progress = s.Spells.Enabled ? s.Spells.ChargeProgress : .5f;
            return s.IsWallGripping ? Play(HeroMoves.BowWallShot, 0, WeaponId.Bow)
                : Locomotion(WeaponId.Bow) with
                {
                    Overlay = new(moves[HeroMoves.BowDraw], progress * moves[HeroMoves.BowDraw].Duration, PersonSkeleton.UpperBody)
                };
        }
        if (s.IsDashing) return Play(HeroMoves.Dash, Clock - _dashStart, gear);
        if (s.IsGrounded && Clock - _celebrateStart < moves[HeroMoves.Celebrate].Duration)
            return Play(HeroMoves.Celebrate, Clock - _celebrateStart, gear);
        return Locomotion(gear, _recovery);
    }

    private float Speed(PlayerState state) => MathF.Abs(state.LinearVelocity.X) / worldUnitsPerModelUnit;

    private CharacterFrame Locomotion(WeaponId gear, Recovery? recovery = null)
    {
        var s = State;
        double TimeInClip(string id) => id == Key ? Clock - _keyStart : 0;
        CharacterFrame Gait(string id, PoseOverlay? overlay = null) => Play(id, id == Key ? _cycle : 0, gear, overlay) with
        {
            Planted = id != Key || !_outpaced
        };

        if (s.IsClimbingLadder)
            return Clock - _climbStart < moves[HeroMoves.ClimbOn].Duration
                ? Play(HeroMoves.ClimbOn, Clock - _climbStart, gear) : Gait(HeroMoves.Climb);
        if (s.IsGrounded && Clock - _climbEnd < moves[HeroMoves.ClimbOff].Duration)
            return Play(HeroMoves.ClimbOff, Clock - _climbEnd, gear);
        if (s.IsWallGripping)
            return Play(HeroMoves.WallGrip, TimeInClip(HeroMoves.WallGrip), gear);

        PoseOverlay? arms = recovery is { } putAway ? new(moves[putAway.Key], Clock - putAway.Start, PersonSkeleton.UpperBody) : null;
        if (!s.IsGrounded)
            return s.LinearVelocity.Y > 0 ? Play(HeroMoves.Jump, Clock - _airStart, gear, arms)
                : Play(HeroMoves.Fall, TimeInClip(HeroMoves.Fall), gear, arms);
        var speed = Speed(s);
        if (speed > WalkSpeedThreshold)
            return Gait(!s.IsGuarding && speed > RunThreshold ? HeroMoves.Run : HeroMoves.Walk, arms);
        if (recovery is { } rest) return Play(rest.Key, Clock - rest.Start, gear);
        if (Clock < _landUntil)
            return Play(HeroMoves.Land, Clock - (_landUntil - moves[HeroMoves.Land].Duration), gear);
        if (s.BalanceDirection != 0)
        {
            var edge = s.BalanceDirection == Math.Sign(s.Facing) ? HeroMoves.BalanceForward : HeroMoves.BalanceBackward;
            return Play(edge, TimeInClip(edge), gear);
        }
        return Play(HeroMoves.Idle, TimeInClip(HeroMoves.Idle), gear);
    }

    /// <summary>
    /// The fastest a gait cycle may play, as a multiple of its authored pace. The game's movement outruns the run's stride
    /// by far (430 px/s is several times the run's own pace at the player's drawn size), so distance matching stops here.
    /// </summary>
    public double MaxCadence { get; set; } = 2.5;
    /// <summary>Ground speed, in model units per second, above which the body walks rather than stands.</summary>
    public float WalkSpeedThreshold { get; set; } = .12f;
    /// <summary>Above this ground speed the run plays: halfway between the walk's and the run's own paces.</summary>
    public float RunThreshold => (_walkStride / moves[HeroMoves.Walk].Duration + _runStride / moves[HeroMoves.Run].Duration) / 2;
}
