using App2d.Core.Collision;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Physics;
using App2d.Core.Tiles;
using App2d.Core.Validation;
using App2d.Simulation.Level;

namespace App2d.Simulation.Player;

public sealed partial class PlayerLocomotion
{
    private readonly PhysicsWorld2D _physics;
    private readonly CollisionSystem2D _collision;
    private readonly RigidBody2D _body;
    private readonly PlatformRules _platformRules;
    private readonly List<Collider2D> _queryResults = [];
    private readonly Func<RigidBody2D, bool> _canSupport;
    private MovementIntent _intent;
    private Vector2f _positionBeforePhysics;
    private float _verticalSpeedBeforePhysics;
    private float _gravityScaleBeforePhysics;
    private bool _wasGroundedBeforePhysics;
    private float _coyoteTime;
    private float _jumpBufferTime;
    private float _jumpInitialSpeed;
    private float _wallJumpBufferTime;
    private float _wallRelatchTime;
    private float _wallDirection;
    private float _dashTimeRemaining;
    private float _dashCooldownRemaining;
    private float _dashDirection;
    private bool _airDashAvailable = true;
    private int _airJumpsRemaining;

    public PlayerLocomotion(
        CollisionSystem2D collision,
        PhysicsWorld2D physics,
        RigidBody2D body,
        Traversal metrics,
        IChunkedTileMap2D? tileMap = null)
    {
        Ensure.NotNull(collision);
        Ensure.NotNull(physics);
        Ensure.NotNull(body);
        Ensure.NotNull(metrics);

        _collision = collision;
        _physics = physics;
        _body = body;
        _platformRules = PlatformRules.Attach(physics);
        _canSupport = CanSupport;
        Metrics = metrics;
        _tileMap = tileMap;
    }

    public Traversal Metrics { get; }
    public event Action? JumpStarted;
    public event Action? AirJumpStarted;
    public event Action<float>? Landed;
    public bool IsGrounded { get; private set; }
    /// <summary>The velocity of the ground under the person (a moving platform's), or zero when airborne.</summary>
    public Vector2f GroundVelocity => IsGrounded ? GetGroundSupportVelocity() : Vector2f.Zero;
    public bool IsWallGripping { get; private set; }
    public bool IsDashing { get; private set; }
    /// <summary>The unsupported edge in world space: -1 left, +1 right, or 0.</summary>
    public int BalanceDirection => GetBalanceDirection();
    public float WallDirection => _wallDirection;
    public float CoyoteTimeRemaining => _coyoteTime;
    public float JumpBufferTimeRemaining => _jumpBufferTime;
    public bool IsSustainingJump =>
        _jumpInitialSpeed > 0f &&
        _intent.JumpHeld &&
        !IsDashing &&
        !IsGrounded &&
        _body.LinearVelocity.Y > 0f;
    public float JumpPower => IsSustainingJump
        ? Realf.Clamp01(1f - (_body.LinearVelocity.Y / _jumpInitialSpeed))
        : 0f;

    internal void UpdateBeforePhysics(
        MovementIntent intent,
        float facing,
        float deltaSeconds)
    {
        _wasGroundedBeforePhysics = IsGrounded;
        _intent = intent;
        _ladderRelatchTime = Math.Max(0f, _ladderRelatchTime - deltaSeconds);
        _wallRelatchTime = Math.Max(0f, _wallRelatchTime - deltaSeconds);
        _dashCooldownRemaining = Math.Max(0f, _dashCooldownRemaining - deltaSeconds);
        UpdateIgnoredOneWayPlatforms();
        IsGrounded = HasGroundSupport(Metrics.GroundProbeDistance);
        if (IsGrounded)
        {
            _jumpInitialSpeed = 0f;
            RestoreAirJumps();
            _airDashAvailable = true;
        }

        if (IsDashing && _dashTimeRemaining <= 0f)
        {
            EndDash();
        }

        if (!IsDashing &&
            intent.DashPressed &&
            _dashCooldownRemaining <= 0f &&
            (IsGrounded || _airDashAvailable))
        {
            BeginDash(facing);
        }
        if (IsDashing)
        {
            DetachFromLadder();
            _dashTimeRemaining = Math.Max(0f, _dashTimeRemaining - deltaSeconds);
            _body.LinearVelocity = new Vector2f(_dashDirection * Metrics.DashSpeed, 0f);
            IsWallGripping = false;
            _wallDirection = 0f;
            _body.GravityScale = 0f;
            RecordPrePhysicsState();
            return;
        }

        if (TryUpdateLadder(deltaSeconds))
        {
            RecordPrePhysicsState();
            return;
        }

        var beganDropThrough = intent.DropThroughPressed && TryBeginDropThrough();
        if (beganDropThrough)
        {
            IsGrounded = false;
            _coyoteTime = 0f;
            _jumpBufferTime = 0f;
            _wallJumpBufferTime = 0f;
        }
        else
        {
            _coyoteTime = IsGrounded ? Metrics.CoyoteDuration : Math.Max(0f, _coyoteTime - deltaSeconds);
            _jumpBufferTime = intent.JumpPressed
                ? Metrics.JumpBufferDuration
                : Math.Max(0f, _jumpBufferTime - deltaSeconds);
            _wallJumpBufferTime = intent.JumpPressed
                ? Metrics.JumpBufferDuration
                : Math.Max(0f, _wallJumpBufferTime - deltaSeconds);
        }

        UpdateWallGrip();
        ApplyHorizontalControl(deltaSeconds);
        if (!beganDropThrough)
        {
            TryConsumeBufferedWallJump();
            TryConsumeBufferedJump();
        }

        if (intent.JumpReleased && _body.LinearVelocity.Y > 0f)
        {
            _body.LinearVelocity = new Vector2f(_body.LinearVelocity.X, _body.LinearVelocity.Y * Metrics.JumpReleaseSpeedMultiplier);
        }

        UpdateGravityScale();
        ApplyFallResistance(deltaSeconds);
        RecordPrePhysicsState();
    }

    public void UpdateAfterPhysics(float deltaSeconds)
    {
        if (IsClimbingLadder && TryFindLadder(out _) &&
            !(_intent.ClimbY <= 0f && HasGroundSupport(Metrics.GroundProbeDistance)))
        {
            IsGrounded = false;
            return;
        }
        if (IsClimbingLadder)
        {
            DetachFromLadder();
        }

        TryCorrectUpwardCorner(deltaSeconds);
        UpdateIgnoredOneWayPlatforms();

        IsGrounded = HasGroundSupport(Metrics.GroundProbeDistance);
        if (!IsGrounded)
        {
            IsGrounded = TrySnapToGround();
        }

        UpdateWallGrip();
        TryConsumeBufferedWallJump();

        if (IsGrounded)
        {
            RestoreAirJumps();
            _coyoteTime = Metrics.CoyoteDuration;
            TryConsumeBufferedJump();
        }

        if (!_wasGroundedBeforePhysics && IsGrounded)
        {
            var relativeLandingSpeed =
                GetGroundSupportVelocity().Y - _verticalSpeedBeforePhysics;
            if (relativeLandingSpeed > 60f)
            {
                Landed?.Invoke(relativeLandingSpeed);
            }
        }

        UpdateGravityScale();
    }

    public void BounceFromDownAttack()
    {
        DetachFromLadder();
        IsGrounded = false;
        IsWallGripping = false;
        IsDashing = false;
        _wallDirection = 0f;
        _wallRelatchTime = Metrics.WallJumpRelatchDelay;
        _dashTimeRemaining = 0f;
        _coyoteTime = 0f;
        _jumpBufferTime = 0f;
        _wallJumpBufferTime = 0f;
        _jumpInitialSpeed = 0f;
        _body.LinearVelocity = new Vector2f(
            _body.LinearVelocity.X,
            Math.Max(_body.LinearVelocity.Y, Metrics.DownAttackBounceSpeed));
        UpdateGravityScale();
    }

    public void EnterPassiveState()
    {
        DetachFromLadder();
        _intent = default;
        _coyoteTime = 0f;
        _jumpBufferTime = 0f;
        _jumpInitialSpeed = 0f;
        _wallJumpBufferTime = 0f;
        _wallRelatchTime = 0f;
        _wallDirection = 0f;
        _dashTimeRemaining = 0f;
        _dashCooldownRemaining = 0f;
        _dashDirection = 0f;
        IsGrounded = false;
        _wasGroundedBeforePhysics = false;
        IsWallGripping = false;
        IsDashing = false;
        _body.GravityScale = 1f;
        _platformRules.ClearIgnoredPlatforms(_body);
    }

    public void UpdatePassiveAfterPhysics()
    {
        IsGrounded = HasGroundSupport(Metrics.GroundProbeDistance);
        if (!IsGrounded)
        {
            IsGrounded = TrySnapToGround();
        }
    }

    public void Reset()
    {
        DetachFromLadder();
        _ladderRelatchTime = 0f;
        _coyoteTime = 0f;
        _jumpBufferTime = 0f;
        _jumpInitialSpeed = 0f;
        _wallJumpBufferTime = 0f;
        _wallRelatchTime = 0f;
        _wallDirection = 0f;
        _dashTimeRemaining = 0f;
        _dashCooldownRemaining = 0f;
        _dashDirection = 0f;
        _airDashAvailable = true;
        _airJumpsRemaining = 0;
        _intent = default;
        IsGrounded = false;
        _wasGroundedBeforePhysics = false;
        IsWallGripping = false;
        IsDashing = false;
        _body.Scale = 1f;
        _body.IsMirrored = false;
        _body.GravityScale = 1f;
        _platformRules.ClearIgnoredPlatforms(_body);
    }

    private void ApplyHorizontalControl(float deltaSeconds)
    {
        var acceleration = IsGrounded
            ? Metrics.GroundAcceleration
            : Metrics.AirAcceleration;
        var velocityX = _body.LinearVelocity.X;
        var keepAirMomentum = !IsGrounded && MathF.Abs(velocityX) > Metrics.RunSpeed && (_intent.MoveX == 0f || MathF.Sign(_intent.MoveX) == MathF.Sign(velocityX));

        if (!keepAirMomentum)
        {
            velocityX = Realf.MoveTowards(velocityX, _intent.MoveX * Metrics.RunSpeed, acceleration * deltaSeconds);
        }

        _body.LinearVelocity = new Vector2f(velocityX, _body.LinearVelocity.Y);
    }

    private void BeginDash(float facing)
    {
        _jumpInitialSpeed = 0f;
        _dashDirection = MathF.Abs(_intent.MoveX) > 0.01f
            ? MathF.Sign(_intent.MoveX)
            : MathF.Sign(facing);
        if (_dashDirection == 0f)
        {
            _dashDirection = 1f;
        }

        IsDashing = true;
        IsWallGripping = false;
        _wallDirection = 0f;
        _dashTimeRemaining = Metrics.DashDuration;
        _dashCooldownRemaining = Metrics.DashCooldown;
        if (!IsGrounded)
        {
            _airDashAvailable = false;
        }
    }

    private void EndDash()
    {
        IsDashing = false;
        _body.LinearVelocity = new Vector2f(
            _dashDirection * Metrics.RunSpeed,
            _body.LinearVelocity.Y);
    }

    private void RecordPrePhysicsState()
    {
        _positionBeforePhysics = _body.Position;
        _verticalSpeedBeforePhysics = _body.LinearVelocity.Y;
        _gravityScaleBeforePhysics = _body.GravityScale;
    }

    private void TryConsumeBufferedJump()
    {
        if (_jumpBufferTime <= 0f)
        {
            return;
        }

        if (IsWallGripping)
        {
            BeginWallJump(_wallDirection);
            return;
        }

        var isGroundJump = _coyoteTime > 0f;
        if (!isGroundJump && _airJumpsRemaining <= 0)
        {
            return;
        }

        var fullJumpSpeed = isGroundJump
            ? Metrics.JumpSpeed
            : Metrics.AirJumpSpeed;
        var jumpSpeed = _intent.JumpHeld
            ? fullJumpSpeed
            : fullJumpSpeed * Metrics.JumpReleaseSpeedMultiplier;
        _body.LinearVelocity = new Vector2f(_body.LinearVelocity.X, jumpSpeed);
        _jumpInitialSpeed = jumpSpeed;
        if (!isGroundJump)
        {
            _airJumpsRemaining--;
        }

        _jumpBufferTime = 0f;
        _coyoteTime = 0f;
        IsGrounded = false;
        JumpStarted?.Invoke();
        if (!isGroundJump)
            AirJumpStarted?.Invoke();
    }

    private void TryConsumeBufferedWallJump()
    {
        if (_wallJumpBufferTime <= 0f ||
            IsDashing ||
            IsGrounded ||
            _wallRelatchTime > 0f ||
            MathF.Abs(_intent.MoveX) <= 0.01f)
        {
            return;
        }

        var wallDirection = MathF.Sign(_intent.MoveX);
        if (!HasWallSupport(wallDirection, Metrics.WallGripProbeDistance))
        {
            return;
        }

        BeginWallJump(wallDirection);
    }

    private void BeginWallJump(float wallDirection)
    {
        _body.LinearVelocity = new Vector2f(
            -wallDirection * Metrics.WallJumpHorizontalSpeed,
            Metrics.JumpSpeed);
        _jumpInitialSpeed = Metrics.JumpSpeed;
        _jumpBufferTime = 0f;
        _wallJumpBufferTime = 0f;
        _coyoteTime = 0f;
        _wallRelatchTime = Metrics.WallJumpRelatchDelay;
        _wallDirection = 0f;
        IsWallGripping = false;
        JumpStarted?.Invoke();
    }

    private void RestoreAirJumps() =>
        _airJumpsRemaining = Metrics.MaximumJumpCount - 1;

    private void UpdateGravityScale()
    {
        _body.GravityScale = IsDashing || IsWallGripping
            ? 0f
            : _intent.JumpHeld &&
            MathF.Abs(_body.LinearVelocity.Y) < Metrics.ApexVelocityThreshold &&
            !IsGrounded
            ? Metrics.ApexGravityScale
            : 1f;
    }

    private void ApplyFallResistance(float deltaSeconds)
    {
        if (deltaSeconds <= 0f || _body.GravityScale == 0f || _physics.Gravity.Y >= 0f)
        {
            return;
        }

        var velocity = _body.LinearVelocity.Y;
        if (velocity + _physics.Gravity.Y * _body.GravityScale * deltaSeconds >= -Metrics.MaximumFallSpeed * Metrics.FallDragStartFraction)
        {
            return;
        }

        var nextVelocity = Metrics.AdvanceVerticalSpeed(velocity, -_physics.Gravity.Y * _body.GravityScale, deltaSeconds);
        // Let the integrator apply this acceleration before moving/colliding. This leaves lateral
        // air control intact and keeps the pre-impact velocity available to landing detection.
        _body.GravityScale = (nextVelocity - velocity) / (_physics.Gravity.Y * deltaSeconds);
    }

    private void UpdateWallGrip()
    {
        IsWallGripping = false;
        _wallDirection = 0f;
        if (IsDashing ||
            IsGrounded ||
            _wallRelatchTime > 0f ||
            _body.LinearVelocity.Y > 0f ||
            MathF.Abs(_intent.MoveX) <= 0.01f)
        {
            return;
        }

        var direction = MathF.Sign(_intent.MoveX);
        if (!HasWallSupport(direction, Metrics.WallGripProbeDistance))
        {
            return;
        }

        _wallDirection = direction;
        IsWallGripping = true;
        _body.LinearVelocity = new Vector2f(_body.LinearVelocity.X, 0f);
    }

    private bool HasWallSupport(float direction, float maximumGap)
    {
        var bodyBounds = _body.WorldBounds;
        QueryBodyBounds(ExpandedSide(bodyBounds, direction, maximumGap));
        foreach (var collider in _queryResults)
        {
            if (collider.UserData is not RigidBody2D other ||
                ReferenceEquals(other, _body) ||
                other.MotionType == BodyMotionType2D.Dynamic ||
                other.IsSensor ||
                !_physics.CanCollide(_body, other))
            {
                continue;
            }

            var surface = _platformRules.Surface(other);
            if (!surface.IsWallGrippable || surface.OneWaySurfaceNormal is { } normal &&
                (normal.Y >= GroundSupport.MinimumNormalY || -direction * normal.X < GroundSupport.MinimumNormalY))
            {
                continue;
            }

            var otherBounds = other.WorldBounds;
            if (!otherBounds.IsFinite)
            {
                continue;
            }

            var verticalOverlap = Math.Min(bodyBounds.Top, otherBounds.Top) -
                Math.Max(bodyBounds.Bottom, otherBounds.Bottom);
            if (verticalOverlap < Metrics.WallGripMinimumOverlap)
            {
                continue;
            }

            var gap = direction > 0f
                ? otherBounds.Left - bodyBounds.Right
                : bodyBounds.Left - otherBounds.Right;
            if (gap >= -0.01f && gap <= maximumGap)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasGroundSupport(float maximumGap)
    {
        if (HasGroundContact())
        {
            return true;
        }

        if (_body.LinearVelocity.Y > 0f)
        {
            return false;
        }

        return NearestFloorGap(-0.01f, maximumGap) <= maximumGap;
    }

    /// <summary>
    /// The smallest drop from the body's feet to the top of a floor under it, among drops from <paramref name="minimumGap"/>
    /// to <paramref name="maximumGap"/>; infinity when there is none.
    /// </summary>
    private float NearestFloorGap(float minimumGap, float maximumGap)
    {
        var bodyBounds = _body.WorldBounds;
        var nearestGap = float.PositiveInfinity;
        QueryBodyBounds(ExpandedDown(bodyBounds, maximumGap));
        foreach (var collider in _queryResults)
        {
            if (collider.UserData is not RigidBody2D other)
            {
                continue;
            }

            if (!CanSupport(other) || !CanProbeFloorBounds(other))
            {
                continue;
            }

            var otherBounds = other.WorldBounds;
            if (!otherBounds.IsFinite || !HasHorizontalSupport(bodyBounds, otherBounds))
            {
                continue;
            }

            var gap = bodyBounds.Bottom - otherBounds.Top;
            if (gap >= minimumGap && gap <= maximumGap && gap < nearestGap)
            {
                nearestGap = gap;
            }
        }

        return nearestGap;
    }

    private int GetBalanceDirection()
    {
        if (!IsGrounded || IsDashing || IsClimbingLadder || IsWallGripping ||
            MathF.Abs(_intent.MoveX) > 0.01f || MathF.Abs(_body.LinearVelocity.X) > 5f)
        {
            return 0;
        }

        var bounds = _body.WorldBounds;
        var supportLeft = float.PositiveInfinity;
        var supportRight = float.NegativeInfinity;
        QueryBodyBounds(ExpandedDown(bounds, Metrics.GroundProbeDistance));
        foreach (var collider in _queryResults)
        {
            if (collider.UserData is not RigidBody2D other || !CanSupport(other) || !CanProbeFloorBounds(other))
            {
                continue;
            }

            var support = other.WorldBounds;
            var gap = bounds.Bottom - support.Top;
            if (!support.IsFinite || gap < -0.01f || gap > Metrics.GroundProbeDistance ||
                support.Right <= bounds.Left || support.Left >= bounds.Right)
            {
                continue;
            }

            // Combine adjoining terrain/platform supports so collider seams
            // don't look like ledges. Horizontal grounding grace isn't footing.
            supportLeft = Math.Min(supportLeft, Math.Max(bounds.Left, support.Left));
            supportRight = Math.Max(supportRight, Math.Min(bounds.Right, support.Right));
        }

        if (!float.IsFinite(supportLeft))
        {
            return 0;
        }

        var threshold = bounds.Size.X * Metrics.BalanceOverhangFraction;
        var leftOverhang = supportLeft - bounds.Left >= threshold;
        var rightOverhang = bounds.Right - supportRight >= threshold;
        return leftOverhang == rightOverhang ? 0 : leftOverhang ? -1 : 1;
    }

    private bool TryBeginDropThrough()
    {
        List<RigidBody2D>? oneWaySupports = null;
        var bodyBounds = _body.WorldBounds;
        QueryBodyBounds(ExpandedDown(bodyBounds, Metrics.GroundProbeDistance));
        foreach (var collider in _queryResults)
        {
            if (collider.UserData is not RigidBody2D other)
            {
                continue;
            }

            if (!CanSupport(other))
            {
                continue;
            }

            var surface = _platformRules.Surface(other);
            if (!HasGroundContact(other))
            {
                var bounds = other.WorldBounds;
                var gap = bodyBounds.Bottom - bounds.Top;
                if (!CanProbeFloorBounds(other) || !bounds.IsFinite || !HasHorizontalSupport(bodyBounds, bounds) ||
                    gap < -surface.OneWaySlop || gap > Metrics.GroundProbeDistance)
                {
                    continue;
                }
            }

            if (surface.OneWaySurfaceNormal is not { Y: >= GroundSupport.MinimumNormalY })
            {
                return false;
            }

            oneWaySupports ??= [];
            oneWaySupports.Add(other);
        }

        if (oneWaySupports is null)
        {
            return false;
        }

        foreach (var support in oneWaySupports)
        {
            _platformRules.IgnorePlatform(_body, support);
        }

        _body.LinearVelocity = new Vector2f(_body.LinearVelocity.X, Math.Min(_body.LinearVelocity.Y, -Metrics.OneWayDropSpeed));
        return true;
    }

    private void UpdateIgnoredOneWayPlatforms()
    {
        // The pruning is a method of its own: its lambda captures a local, and here that would allocate on every tick.
        if (_platformRules.IgnoredPlatformCount(_body) > 0)
        {
            RemovePassedOneWayPlatforms();
        }
    }

    private void RemovePassedOneWayPlatforms()
    {
        var bodyTop = _body.WorldBounds.Top;
        _platformRules.RemoveIgnoredPlatformsWhere(_body, platform =>
            !_physics.Bodies.Contains(platform) ||
            bodyTop < platform.WorldBounds.Bottom);
    }

    private bool HasGroundContact(RigidBody2D? support = null)
    {
        var contacts = _physics.LastContacts;
        for (var index = 0; index < contacts.Count; index++)
        {
            var other = GroundSupport.SupportingBody(contacts[index], _body);
            if (other is not null && (support is null || support == other) && CanSupport(other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The fastest-rising support's velocity: the one a landing is measured against and a rider moves with.</summary>
    private Vector2f GetGroundSupportVelocity()
    {
        if (GroundSupport.Velocity(_physics.LastContacts, _body, _canSupport) is { } touching)
        {
            return touching;
        }

        var support = new Vector2f(0f, float.NegativeInfinity);
        void Consider(Vector2f velocity)
        {
            if (velocity.Y > support.Y)
            {
                support = velocity;
            }
        }

        var bodyBounds = _body.WorldBounds;
        QueryBodyBounds(ExpandedDown(bodyBounds, Metrics.LandingSnapDistance));
        foreach (var collider in _queryResults)
        {
            if (collider.UserData is not RigidBody2D other || !CanSupport(other) || !CanProbeFloorBounds(other))
            {
                continue;
            }

            var otherBounds = other.WorldBounds;
            if (!otherBounds.IsFinite || !HasHorizontalSupport(bodyBounds, otherBounds))
            {
                continue;
            }

            var gap = bodyBounds.Bottom - otherBounds.Top;
            if (gap >= -0.01f && gap <= Metrics.LandingSnapDistance)
            {
                Consider(other.LinearVelocity);
            }
        }

        return float.IsFinite(support.Y) ? support : Vector2f.Zero;
    }

    private bool TrySnapToGround()
    {
        if (_body.LinearVelocity.Y > 0f)
        {
            return false;
        }

        // Strictly beyond the ground probe: the next float up is the smallest gap that counts.
        var nearestGap = NearestFloorGap(MathF.BitIncrement(Metrics.GroundProbeDistance), Metrics.LandingSnapDistance);
        if (!float.IsFinite(nearestGap))
        {
            return false;
        }

        _body.Position -= new Vector2f(0f, nearestGap);
        _body.LinearVelocity = new Vector2f(_body.LinearVelocity.X, 0f);
        return true;
    }

    private void TryCorrectUpwardCorner(float deltaSeconds)
    {
        if (_verticalSpeedBeforePhysics <= 0f || !HasCeilingContact())
        {
            return;
        }

        var integratedVerticalSpeed = _verticalSpeedBeforePhysics + _physics.Gravity.Y * _gravityScaleBeforePhysics * deltaSeconds;
        if (integratedVerticalSpeed <= 0f)
        {
            return;
        }

        var desiredY = _positionBeforePhysics.Y + integratedVerticalSpeed * deltaSeconds;
        var preferredDirection = MathF.Abs(_intent.MoveX) > 0.01f
            ? MathF.Sign(_intent.MoveX)
            : MathF.Sign(_body.LinearVelocity.X);
        if (preferredDirection == 0)
        {
            preferredDirection = 1;
        }

        for (var distance = 1; distance <= Metrics.UpwardCornerCorrection; distance++)
        {
            var first = new Vector2f(_positionBeforePhysics.X + preferredDirection * distance, desiredY);
            if (CanOccupy(first))
            {
                CompleteCornerCorrection(first, integratedVerticalSpeed);
                return;
            }

            var second = new Vector2f(_positionBeforePhysics.X - preferredDirection * distance, desiredY);
            if (CanOccupy(second))
            {
                CompleteCornerCorrection(second, integratedVerticalSpeed);
                return;
            }
        }
    }

    private bool HasCeilingContact()
    {
        var contacts = _physics.LastContacts;
        for (var index = 0; index < contacts.Count; index++)
        {
            var contact = contacts[index];
            if (contact.First == _body && contact.Geometry.Normal.Y <= -0.9f)
            {
                return true;
            }

            if (contact.Second == _body && -contact.Geometry.Normal.Y <= -0.9f)
            {
                return true;
            }
        }

        return false;
    }

    private bool CanOccupy(Vector2f position)
    {
        var originalPosition = _body.Position;
        _body.Position = position;
        try
        {
            QueryBodyBounds(_body.WorldBounds);
            foreach (var collider in _queryResults)
            {
                if (collider.UserData is not RigidBody2D other)
                {
                    continue;
                }

                if (ReferenceEquals(other, _body) ||
                    _platformRules.Surface(other).OneWaySurfaceNormal is { Y: >= GroundSupport.MinimumNormalY } ||
                    other.IsSensor ||
                    !_physics.CanCollide(_body, other))
                {
                    continue;
                }

                if (_collision.TryGetContact(_body.Collider, other.Collider, out _))
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            _body.Position = originalPosition;
        }
    }

    private void CompleteCornerCorrection(Vector2f position, float verticalSpeed)
    {
        _body.Position = position;
        _body.LinearVelocity = new Vector2f(_body.LinearVelocity.X, verticalSpeed);
    }

    private bool CanSupport(RigidBody2D other) =>
        !ReferenceEquals(other, _body) &&
        other.MotionType != BodyMotionType2D.Dynamic &&
        !other.IsSensor &&
        _physics.CanCollide(_body, other);

    // The high corner of a tilted platform makes its bounds look like a flat ledge across its entire width.
    // Trust actual floor contacts there. Keep the normal probe and snap distances on level placements.
    private bool CanProbeFloorBounds(RigidBody2D other)
    {
        // A quarter or full turn entered in degrees can leave a small sine or cosine after conversion.
        const float axisTolerance = 1e-6f;
        var axis = other.Shape is Rectangle2D rectangle ? other.Pose.TransformDirection(rectangle.Axis) : other.Pose.XAxis;
        if (MathF.Min(MathF.Abs(axis.X), MathF.Abs(axis.Y)) > axisTolerance * other.Pose.Scale) return false;
        return _platformRules.Surface(other).OneWaySurfaceNormal is not { } normal ||
            (normal.Y > 0f && MathF.Abs(normal.X) <= axisTolerance);
    }

    private void QueryBodyBounds(Rect2f bounds) =>
        _collision.QueryBounds(
            bounds,
            _queryResults,
            _body.CollisionMask,
            includeSensors: false,
            excluded: _body.Collider);

    private static Rect2f ExpandedDown(Rect2f bounds, float distance) =>
        Rect2f.Create(bounds.Min - new Vector2f(0f, distance), bounds.Max);

    private static Rect2f ExpandedSide(Rect2f bounds, float direction, float distance) =>
        direction > 0f
            ? Rect2f.Create(bounds.Min, bounds.Max + new Vector2f(distance, 0f))
            : Rect2f.Create(bounds.Min - new Vector2f(distance, 0f), bounds.Max);

    private bool HasHorizontalSupport(Rect2f bodyBounds, Rect2f supportBounds) =>
        bodyBounds.Right + Metrics.HorizontalSupportGrace >= supportBounds.Left &&
        bodyBounds.Left - Metrics.HorizontalSupportGrace <= supportBounds.Right;
}
