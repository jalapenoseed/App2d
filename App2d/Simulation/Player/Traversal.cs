using App2d.Core.Validation;

namespace App2d.Simulation.Player;

/// <summary>
/// How the player moves: speeds, jump and dash timing, and the tolerances of its ground and wall probes. The values are the
/// "player-tuning" resource in <see cref="GameResources"/>, so they live in one inspectable definition that can be backed
/// by C# or JSON; a level gives that definition the hero's collider size.
/// </summary>
public sealed record Traversal : IValidatable
{
    public const float DesignUnit = 8f;

    /// <summary>How a player with a collider of this size moves. <paramref name="colliderCenterOffsetX"/> shifts the collider from the player's position.</summary>
    public static Traversal ForBody(Vector2f colliderSize, float colliderCenterOffsetX = 0f) => new()
    {
        PlayerColliderSize = colliderSize,
        PlayerColliderCenterOffsetX = colliderCenterOffsetX,
    };

    public float TileSize { get; init; } = DesignUnit * 4f;
    public Vector2f PlayerColliderSize { get; internal init; }
    public float PlayerColliderCenterOffsetX { get; internal init; }
    public float RunSpeed { get; init; } = 430f;
    public float GuardSpeedMultiplier { get; init; } = 0.45f;
    public float LadderClimbSpeed { get; init; } = 180f;
    public float LadderGrabGrace { get; init; } = DesignUnit;
    public float LadderAlignSpeed { get; init; } = 120f;
    public float LadderRelatchDelay { get; init; } = 0.2f;
    public float GroundAcceleration { get; init; } = 3_600f;
    public float AirAcceleration { get; init; } = 1_450f;
    public float Gravity { get; init; } = 1_900f;
    public float JumpSpeed { get; init; } = 760f;
    public float DownAttackBounceSpeed { get; init; } = 520f;
    public float AirJumpSpeedMultiplier { get; init; } = 0.6f;
    public float AirJumpSpeed => JumpSpeed * AirJumpSpeedMultiplier;
    public int MaximumJumpCount { get; init; } = 2;
    public float OneWayDropSpeed { get; init; } = 140f;
    public float JumpReleaseSpeedMultiplier { get; init; } = 0.45f;
    public float CoyoteDuration { get; init; } = 0.11f;
    public float JumpBufferDuration { get; init; } = 0.12f;
    public float ApexVelocityThreshold { get; init; } = 105f;
    public float ApexGravityScale { get; init; } = 0.55f;
    public float MaximumFallSpeed { get; init; } = 1_100f;
    /// <summary>Ordinary jumps stay below this band; only fast downward motion meets drag.</summary>
    public float FallDragStartFraction { get; init; } = 0.8f;
    public float HardLandingSpeed => MaximumFallSpeed * 0.95f;

    /// <summary>
    /// Integrates vertical gravity with a soft terminal speed. In the upper band acceleration
    /// falls with the square of the remaining speed, so the final few percent take seconds.
    /// Upward motion and low-speed falls retain normal gravity. Throws above terminal speed
    /// shed their excess gradually instead of being clamped on the next frame.
    /// </summary>
    public float AdvanceVerticalSpeed(float velocityY, float downwardGravity, float seconds)
    {
        if (seconds <= 0f || downwardGravity <= 0f)
        {
            return velocityY;
        }

        var speed = -velocityY;
        var start = MaximumFallSpeed * FallDragStartFraction;
        if (speed + downwardGravity * seconds <= start)
        {
            return velocityY - downwardGravity * seconds;
        }

        var band = MaximumFallSpeed - start;
        if (speed > MaximumFallSpeed)
        {
            return -(MaximumFallSpeed + (speed - MaximumFallSpeed) * MathF.Exp(-seconds / 0.5f));
        }

        if (speed < start)
        {
            var ordinarySeconds = Math.Min(seconds, (start - speed) / downwardGravity);
            speed += downwardGravity * ordinarySeconds;
            seconds -= ordinarySeconds;
        }
        var remaining = MaximumFallSpeed - speed;
        return -(MaximumFallSpeed - remaining / (1f + downwardGravity * remaining * seconds / (band * band)));
    }

    /// <summary>
    /// Extra hard-landing emphasis, from 95% to 99% of terminal speed. Reciprocal remaining
    /// speed tracks elapsed time in the drag band; saturation avoids amplifying numerical noise
    /// near terminal speed and gives an immediate slam the full response without an airtime gate.
    /// </summary>
    public float HardLandingIntensity(float impactSpeed)
    {
        var fraction = Math.Clamp(impactSpeed / MaximumFallSpeed, 0f, 0.99f);
        return Realf.Clamp01((1f / (1f - fraction) - 20f) / 80f);
    }
    public float GroundProbeDistance { get; init; } = 2f;
    public float LandingSnapDistance { get; init; } = 4f;
    public float HorizontalSupportGrace { get; init; } = 2f;
    public float BalanceOverhangFraction { get; init; } = 0.35f;
    public int UpwardCornerCorrection { get; init; } = 8;
    public float WallGripProbeDistance { get; init; } = 4f;
    public float WallGripMinimumOverlap { get; init; } = DesignUnit;
    public float WallJumpHorizontalSpeed { get; init; } = 380f;
    public float WallJumpRelatchDelay { get; init; } = 0.14f;
    public float DashSpeed { get; init; } = 1_400f;
    public float DashDuration { get; init; } = 0.16f;
    public float DashCooldown { get; init; } = 0.35f;

    public int StandingPassageTiles => (int)MathF.Ceiling(PlayerColliderSize.Y / TileSize);
    public float StandingClearance => StandingPassageTiles * TileSize - PlayerColliderSize.Y;
    public int ReliableJumpRiseTiles { get; init; } = 4;

    /// <summary>Checks the tuning. Without a collider size yet, the scale contract is checked for a standard 3-tile-tall body, to catch broken jump and grid ratios early.</summary>
    public void Validate()
    {
        Ensure.Positive(RunSpeed);
        Ensure.InRange(GuardSpeedMultiplier, .1f, 1f);
        Ensure.NonNegative(GroundAcceleration);
        Ensure.NonNegative(AirAcceleration);
        Ensure.NonNegative(CoyoteDuration);
        Ensure.NonNegative(JumpBufferDuration);
        Ensure.Positive(Gravity);
        Ensure.Positive(JumpSpeed);
        (PlayerColliderSize == Vector2f.Zero ? this with { PlayerColliderSize = new(DesignUnit * 2f, DesignUnit * 9f) } : this).ValidateScaleContract();
    }

    public void ValidateScaleContract()
    {
        Ensure.Positive(TileSize);
        Ensure.Positive(LadderClimbSpeed);
        Ensure.Positive(LadderGrabGrace);
        Ensure.Positive(LadderAlignSpeed);
        Ensure.Positive(LadderRelatchDelay);
        Ensure.Positive(PlayerColliderSize);
        Ensure.Finite(PlayerColliderCenterOffsetX);
        Ensure.Positive(AirJumpSpeedMultiplier);
        Ensure.Positive(DownAttackBounceSpeed);
        Ensure.Positive(MaximumJumpCount);
        Ensure.Positive(OneWayDropSpeed);
        Ensure.Positive(WallGripProbeDistance);
        Ensure.Positive(WallGripMinimumOverlap);
        Ensure.Positive(WallJumpHorizontalSpeed);
        Ensure.Positive(WallJumpRelatchDelay);
        Ensure.Positive(DashSpeed);
        Ensure.Positive(DashDuration);
        Ensure.Positive(DashCooldown);
        Ensure.Positive(MaximumFallSpeed);
        Ensure.InRange(FallDragStartFraction, 0f, 0.95f, bounds: RangeBounds.Open);
        Ensure.InRange(BalanceOverhangFraction, 0f, 0.5f, bounds: RangeBounds.Open);
        Ensure.LessThan(AirJumpSpeedMultiplier, 1f);
        Ensure.ThrowIf(!IsDesignUnitMultiple(TileSize) || !IsHalfDesignUnitMultiple(PlayerColliderSize.Y),
            $"Tile and player collider heights must use half increments of the {DesignUnit:0}-unit design grid.");
        Ensure.GreaterThanOrEqual(StandingClearance, DesignUnit);
        Ensure.Positive(ReliableJumpRiseTiles);
        var requiredJumpHeight = TileSize * ReliableJumpRiseTiles + DesignUnit;
        var standingJump = MeasureJump(0f);
        Ensure.GreaterThanOrEqual(standingJump.ApexHeight, requiredJumpHeight);
    }

    public JumpProfile MeasureJump(float initialHorizontalSpeed, float fixedDeltaSeconds = 1f / 120f)
    {
        var position = Vector2f.Zero;
        var apexHeight = 0f;
        var timeToApex = 0f;
        var elapsed = 0f;
        foreach (var point in JumpSteps(initialHorizontalSpeed, fixedDeltaSeconds))
        {
            position = point;
            elapsed += fixedDeltaSeconds;
            if (point.Y > apexHeight)
            {
                apexHeight = point.Y;
                timeToApex = elapsed;
            }
        }

        Ensure.ThrowIf(position.Y > 0f, "Jump simulation did not return to its starting height.");
        return new JumpProfile(apexHeight, timeToApex, elapsed, position.X);
    }

    /// <summary>The path of a jump from the origin, as every second step of it.</summary>
    public Vector2f[] BuildJumpArc(float initialHorizontalSpeed, float fixedDeltaSeconds = 1f / 120f)
    {
        var points = new List<Vector2f> { Vector2f.Zero };
        var step = 0;
        foreach (var point in JumpSteps(initialHorizontalSpeed, fixedDeltaSeconds))
        {
            if (step++ % 2 == 1)
            {
                points.Add(point);
            }
        }

        return [.. points];
    }

    /// <summary>Where a jump from the origin is after each fixed step, until it is back at the height it left from or ten seconds' worth of steps have passed.</summary>
    private IEnumerable<Vector2f> JumpSteps(float initialHorizontalSpeed, float fixedDeltaSeconds)
    {
        Ensure.Positive(fixedDeltaSeconds);
        var position = Vector2f.Zero;
        var velocity = new Vector2f(initialHorizontalSpeed, JumpSpeed);
        for (var step = 0; step < 1_200; step++)
        {
            var horizontalSpeed = Realf.MoveTowards(velocity.X, RunSpeed, AirAcceleration * fixedDeltaSeconds);
            var gravityScale = MathF.Abs(velocity.Y) < ApexVelocityThreshold
                ? ApexGravityScale
                : 1f;
            velocity = new(horizontalSpeed, AdvanceVerticalSpeed(velocity.Y, Gravity * gravityScale, fixedDeltaSeconds));
            position += velocity * fixedDeltaSeconds;
            yield return position;
            if (step > 0 && position.Y <= 0f)
            {
                yield break;
            }
        }
    }

    private static bool IsDesignUnitMultiple(float value)
    {
        var increments = value / DesignUnit;
        return MathF.Abs(increments - MathF.Round(increments)) < 0.001f;
    }

    private static bool IsHalfDesignUnitMultiple(float value) => IsDesignUnitMultiple(value * 2f);
}

public readonly record struct JumpProfile(float ApexHeight, float TimeToApex, float Airtime, float HorizontalDistance);
