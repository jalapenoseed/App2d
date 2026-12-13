using App2d.Core;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Physics;
using App2d.Core.Tiles;
using App2d.Core.Validation;
using App2d.Simulation.Combat;

namespace App2d.Simulation.Player;

/// <summary>
/// Shared humanoid simulation. Input, AI, rendering, audio, respawning, and
/// encounter policy live outside this type.
/// </summary>
public sealed class Player : ICombatant
{
    private const float FootstepSpeedThreshold = 65f;
    private const float FootstepIntervalSeconds = 0.29f;
    private const float DefaultDamageKnockbackX = 220f;
    private const float DefaultDamageKnockbackY = 170f;

    private readonly PlayerLocomotion _motor;
    private Arsenal? _actions;
    private PlayerCommand _previousCommand;
    private float _footstepSeconds;
    private bool _simulationEnabled = true;

    public Player(
        EntityId2D id,
        CollisionSystem2D collision,
        PhysicsWorld2D physics,
        Traversal traversal,
        Vector2f spawnPoint,
        CollisionMask bodyLayer,
        CollisionMask bodyMask,
        Faction faction,
        int maximumHealth = 5,
        float mass = 1f,
        IChunkedTileMap2D? tileMap = null)
    {
        Ensure.NotNull(collision);
        Ensure.NotNull(physics);
        Ensure.NotNull(traversal);
        Ensure.Finite(spawnPoint);
        Ensure.Positive(maximumHealth);
        Ensure.Positive(mass);
        Ensure.ThrowIf(!id.IsValid, "A person requires a valid entity ID.", nameof(id));
        Id = id;

        Body = physics.AddBody(
            AxisAlignedRectangle2D.FromSize(traversal.PlayerColliderSize, new Vector2f(traversal.PlayerColliderCenterOffsetX, 0f)),
            Similarity2D.FromTranslation(spawnPoint),
            BodyMotionType2D.Dynamic);
        Body.Restitution = 0f;
        Body.Mass = mass;
        Body.CollisionLayer = bodyLayer;
        Body.CollisionMask = bodyMask;
        Body.EntityId = Id;
        Health = new Health(maximumHealth);
        Faction = faction;

        _motor = new PlayerLocomotion(collision, physics, Body, traversal, tileMap);
        _motor.JumpStarted += () => JumpStarted?.Invoke();
        _motor.AirJumpStarted += () => AirJumpStarted?.Invoke();
        _motor.Landed += speed =>
        {
            LandingSpeedThisFrame = speed;
            Landed?.Invoke(speed);
            _footstepSeconds = FootstepIntervalSeconds * 0.5f;
        };
    }

    public EntityId2D Id { get; }
    public RigidBody2D Body { get; }
    public Health Health { get; }
    public Faction Faction { get; }
    public Vector2f Position => Body.Position;
    public float Facing { get; private set; } = 1f;
    public float InvulnerabilitySeconds { get; private set; }
    public float LandingSpeedThisFrame { get; private set; }
    public bool DownAttackBouncedThisFrame { get; private set; }
    public bool IsGrounded => _motor.IsGrounded;
    public int BalanceDirection => IsAlive && _simulationEnabled ? _motor.BalanceDirection : 0;
    public bool IsWallGripping => _motor.IsWallGripping;
    public bool IsDashing => _motor.IsDashing;
    public bool IsClimbingLadder => _motor.IsClimbingLadder;
    public bool IsSustainingJump => _motor.IsSustainingJump;
    public float JumpPower => _motor.JumpPower;
    public bool IsAlive => Health.IsAlive;
    public bool IsSimulationEnabled => _simulationEnabled;
    public Arsenal? Actions => _actions;

    public PlayerState CaptureState() => new(
        Id, Position, Body.LinearVelocity, Facing, Health.Current, Health.Maximum,
        InvulnerabilitySeconds, LandingSpeedThisFrame, BalanceDirection,
        IsGrounded, IsWallGripping, IsDashing, IsClimbingLadder,
        IsSustainingJump, JumpPower, _actions?.IsDrawingBow == true)
    {
        Action = _actions?.CaptureActionState() ?? default,
        Weapons = _actions?.Weapons ?? default,
        GroundVelocity = _motor.GroundVelocity,
        Spells = _actions?.CaptureSpellState() ?? default,
        IsGuarding = _actions?.IsGuarding == true
    };

    public event Action? JumpStarted;
    public event Action? AirJumpStarted;
    public event Action<float>? Landed;
    public event Action? Footstep;
    public event Action? Damaged;
    public event Action? Died;
    public event Action<Vector2f>? Blocked;

    public bool GuardFaces(Vector2f from) => IsAlive && !IsDashing && (from.X - Body.Position.X) * Facing > 0;
    public void OnBlocked(Vector2f position) => Blocked?.Invoke(position);

    public void BeginFrame(float deltaSeconds)
    {
        Ensure.NonNegative(deltaSeconds);
        LandingSpeedThisFrame = 0f;
        DownAttackBouncedThisFrame = false;
        InvulnerabilitySeconds = Math.Max(0f, InvulnerabilitySeconds - deltaSeconds);
        _actions?.BeginFrame(deltaSeconds);
    }

    public void AttachActions(Arsenal actions)
    {
        Ensure.NotNull(actions);
        Ensure.ThrowIf(
            _actions is not null,
            "The person already has an action set.");
        _actions = actions;
    }

    /// <summary>
    /// Applies one tick of held-state input. Edges come from the previous command this
    /// person saw, so the same command repeated (or a command that never arrived) cannot
    /// double or drop a press. The previous command is tracked even while dead or disabled.
    /// </summary>
    public void ApplyCommand(PlayerCommand command, float deltaSeconds)
    {
        var previous = _previousCommand;
        _previousCommand = command;
        if (!_simulationEnabled || !IsAlive)
        {
            return;
        }

        var intent = MovementIntent.Derive(command, previous);
        var leftPressed = command.LeftWeaponHeld && !previous.LeftWeaponHeld;
        var rightPressed = command.RightWeaponHeld && !previous.RightWeaponHeld;

        _actions?.SetShieldInput(command, !IsDashing && !IsClimbingLadder && !_motor.IsWallGripping && !command.DashHeld);
        var holdingShield = _actions?.IsHoldingShield == true;
        if (MathF.Abs(command.MoveX) > 0.01f && (!holdingShield || leftPressed || rightPressed))
        {
            Face(command.MoveX);
        }
        if (holdingShield)
        {
            intent = intent with { MoveX = intent.MoveX * _motor.Metrics.GuardSpeedMultiplier };
        }

        var previousWallDirection = _motor.IsWallGripping ? _motor.WallDirection : 0f;
        _motor.UpdateBeforePhysics(intent, Facing, deltaSeconds);
        var canCast = IsGrounded && !IsDashing && !IsClimbingLadder && !IsWallGripping &&
            MathF.Abs(command.MoveX) < .01f && MathF.Abs(command.ClimbY) < .01f &&
            !command.JumpHeld && !command.DashHeld && !command.LeftWeaponHeld && !command.RightWeaponHeld &&
            MathF.Abs(Body.LinearVelocity.X - _motor.GroundVelocity.X) < 1f;
        _actions?.SetSpellInput(command.HealHeld, command.BlastHeld && !previous.BlastHeld,
            command.StickyBlastHeld && !previous.StickyBlastHeld, canCast);
        _actions?.SetBowInput(command, !IsDashing && !IsClimbingLadder && !command.DashHeld);
        if ((leftPressed || rightPressed) && _actions is not null)
        {
            var isWallAttack = _motor.IsWallGripping;
            var attackFacing = isWallAttack
                ? -_motor.WallDirection
                : Facing;
            var isDownAttack = command.DownHeld && !_motor.IsGrounded &&
                !isWallAttack && !_motor.IsClimbingLadder && !_motor.IsDashing;
            _actions.UseWeapon(leftPressed ? WeaponHand.Left : WeaponHand.Right, attackFacing, isDownAttack);
            Face(attackFacing);
        }
        _actions?.SetShieldInput(command, !IsDashing && !IsClimbingLadder && !_motor.IsWallGripping && !command.DashHeld);
        if (_actions?.IsDrawingBow == true)
        {
            var wallDirection = _motor.IsWallGripping ? _motor.WallDirection : previousWallDirection;
            if (wallDirection != 0f)
            {
                Face(-wallDirection);
            }
        }
    }

    public void UpdateAfterPhysics(float deltaSeconds)
    {
        UpdateMotionAndWeapons(deltaSeconds);
        _actions?.ResolveCast(Facing);
    }

    internal void UpdateMotionAndWeapons(float deltaSeconds)
    {
        if (!_simulationEnabled)
        {
            return;
        }

        if (!IsAlive)
        {
            _motor.UpdatePassiveAfterPhysics();
            _actions?.SyncPose(deltaSeconds, Facing);
            return;
        }

        _motor.UpdateAfterPhysics(deltaSeconds);
        // Held toward the wall to grip it, but drawn (and fighting) with the back to it.
        if (IsWallGripping)
        {
            Face(-_motor.WallDirection);
        }

        if (!IsGrounded || IsDashing || IsClimbingLadder || IsWallGripping)
        {
            _actions?.CancelCast();
        }

        _actions?.AdvanceWeapons(deltaSeconds, Facing);
        BounceFromDownAttack();
        UpdateFootsteps(deltaSeconds);
    }

    /// <summary>Bounces off whatever a downward swing landed on: spikes as the swing moves, an enemy once combat has been settled.</summary>
    internal void BounceFromDownAttack()
    {
        if (IsAlive && _actions?.ConsumeDownAttackBounce() == true)
        {
            _motor.BounceFromDownAttack();
            DownAttackBouncedThisFrame = true;
        }
    }

    public void Face(float direction)
    {
        if (MathF.Abs(direction) <= 0.01f)
        {
            return;
        }

        Facing = MathF.Sign(direction);
        Body.IsMirrored = Facing < 0f;
    }

    public bool TakeDamage(int damage, Vector2f knockback)
    {
        Ensure.Positive(damage);
        Ensure.Finite(knockback);
        if (IsDashing || InvulnerabilitySeconds > 0f || !IsAlive)
        {
            return false;
        }

        Health.Damage(damage);
        _actions?.InterruptActions();
        _motor.DetachFromLadder();
        InvulnerabilitySeconds = 0.9f;
        Body.LinearVelocity = knockback;
        Damaged?.Invoke();
        if (!IsAlive)
        {
            Body.LinearVelocity = Vector2f.Zero;
            _motor.EnterPassiveState();
            _actions?.Reset();
            Died?.Invoke();
        }
        return true;
    }

    public bool TryTakeDamageFromX(
        int damage,
        float sourceX,
        float horizontalKnockback = DefaultDamageKnockbackX,
        float verticalKnockback = DefaultDamageKnockbackY)
    {
        Ensure.Positive(damage);
        Ensure.Finite(sourceX);
        Ensure.Positive(horizontalKnockback);
        Ensure.Positive(verticalKnockback);

        float direction = MathF.Sign(Position.X - sourceX);
        if (direction == 0f)
        {
            direction = -Facing;
        }

        return TakeDamage(
            damage,
            new Vector2f(direction * horizontalKnockback, verticalKnockback));
    }

    public void SetSimulationEnabled(bool enabled)
    {
        DownAttackBouncedThisFrame = false;
        _simulationEnabled = enabled;
        Body.IsCollider = enabled;
        Body.MotionType = enabled
            ? BodyMotionType2D.Dynamic
            : BodyMotionType2D.Static;
        if (!enabled)
        {
            _motor.DetachFromLadder();
            Body.LinearVelocity = Vector2f.Zero;
            _actions?.Reset();
        }
    }

    public void Reset(Vector2f spawnPoint, int? hitPoints = null)
    {
        DownAttackBouncedThisFrame = false;
        Ensure.Finite(spawnPoint);
        if (hitPoints is { } savedHitPoints)
        {
            Health.Reset(savedHitPoints);
        }
        else
        {
            Health.Reset();
        }

        Body.Position = spawnPoint;
        Body.IsCollider = _simulationEnabled;
        Body.MotionType = _simulationEnabled
            ? BodyMotionType2D.Dynamic
            : BodyMotionType2D.Static;
        Body.LinearVelocity = Vector2f.Zero;
        Body.AngularVelocity = 0f;
        _motor.Reset();
        _actions?.Reset();
        Face(Facing);
        _footstepSeconds = 0f;
        LandingSpeedThisFrame = 0f;
        InvulnerabilitySeconds = Math.Max(InvulnerabilitySeconds, 0.35f);
    }

    private void UpdateFootsteps(float deltaSeconds)
    {
        if (IsDashing ||
            !IsGrounded ||
            MathF.Abs(Body.LinearVelocity.X) < FootstepSpeedThreshold)
        {
            _footstepSeconds = 0f;
            return;
        }

        _footstepSeconds -= deltaSeconds;
        if (_footstepSeconds > 0f)
        {
            return;
        }

        Footstep?.Invoke();
        var speedRatio = Math.Clamp(
            MathF.Abs(Body.LinearVelocity.X) / _motor.Metrics.RunSpeed,
            0.65f,
            1.15f);
        _footstepSeconds = FootstepIntervalSeconds / speedRatio;
    }
}
