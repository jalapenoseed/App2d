using App2d.Animation;
using App2d.Cast.Skeletons;
using App2d.Core;
using App2d.Core.Characters;
using App2d.Core.Collision;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Convex;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Physics;
using App2d.Core.Physics.Queries;
using App2d.Simulation.Combat;
using App2d.Simulation.Level;
using System.Collections.Immutable;

namespace App2d.Simulation.Enemies;

/// <summary>
/// One enemy in the level: a character of some <see cref="EnemyType"/> with a physics body, driven toward the player. Its
/// <see cref="CharacterAnimator"/> produces one pose per tick; its hurt, attack and guard colliders follow that pose and the
/// view draws the same pose. The body does the moving and the gait follows the ground the body actually covered. The
/// colliders are synchronized at the end of every <see cref="SyncAfterPhysics"/> and on the tick it takes damage, before
/// <see cref="Combat"/> reads what touches what. An action's "release" cue launches its projectile from the launch point of what the
/// enemy holds, unless terrain is in the way.
/// </summary>
public sealed class Enemy : ICombatant
{
    private const float Scale = WorldUnits.WorldUnitsPerAuthoredUnit;
    private readonly CharacterAnimator _animator;
    private readonly List<EnemyCue> _events = [];
    private readonly List<CharacterEvent> _scratch = [];
    private readonly Shots _shots;
    private readonly List<CollisionOverlap2D> _overlaps = [];
    private readonly List<Collider2D> _queryColliders = [];
    private readonly List<HitWindow> _openHits = [];
    private readonly CollisionSystem2D _collision;
    private readonly PhysicsWorld2D _physics;
    private static readonly Shape2D GroundProbe = AxisAlignedRectangle2D.FromSize(4, 8);
    private readonly CollisionMask _worldLayer;
    private bool _enabled;
    private float _cooldown, _dt;
    private readonly CharacterReaction _reaction;
    private int _facing = -1;
    private Vector2f _rootBefore;
    private Vector2f _attackTarget;
    private readonly bool _shootsArrows;
    // Asked every tick; made once so the question allocates nothing.
    private readonly Func<RigidBody2D, bool> _canStandOn;
    private readonly Func<Vector2f, float> _recoveryAltitude;
    private float _retreatRemaining;
    private bool _retreatUsed;
    private bool _chargeBlocked;
    private readonly Dictionary<string, ResolvedAction> _resolved = [];
    private string? _nextAction;
    private int _comboStep;
    private bool IsChargeAction => _animator.Action?.Name == CharacterAnimator.Charge;
    private float ChargeStart => _animator.Action?.Cue("rush")?.Seconds ?? Type.Control.ChargeStartSeconds;
    private float ChargeEnd => _animator.Action?.Cue("brake")?.Seconds ?? Type.Control.ChargeEndSeconds;
    private readonly FlightController? _flight;
    /// <summary>The movement shape's local bounds: feet at the origin, +X toward facing, authored units.</summary>
    private readonly Rect2f _movement;

    public Enemy(EntityId2D id, EnemyType type, PhysicsWorld2D physics, Vector2f position, CollisionMask worldLayer)
    {
        Id = id;
        Type = type;
        _animator = new(type.Character);
        _canStandOn = CanStandOn;
        _recoveryAltitude = RecoveryAltitude;
        _shootsArrows = (type.Character.Action(CharacterAnimator.Attack)?.Projectile ?? type.Weapon?.Projectile)?.Pointed == true;
        _reaction = new(type.StaggerSeconds);
        _collision = physics.CollisionSystem;
        _physics = physics;
        _worldLayer = worldLayer;
        _flight = type.Control.Flight is { } flight ? new(flight) : null;
        _movement = ShapeBounds2D.Calculate(type.Character.Movement);
        Body = physics.AddBody(AxisAlignedRectangle2D.FromSize(_movement.Size * Scale), Similarity2D.FromTranslation(position), BodyMotionType2D.Dynamic);
        Body.EntityId = id;
        Body.CollisionLayer = Layers.Enemy;
        Body.CollisionMask = worldLayer;
        Body.Restitution = 0;
        Body.GravityScale = _flight is null ? 1 : 0;
        Health = new(type.Health);
        Colliders = new(type.Character, physics.CollisionSystem, id, Scale, attack =>
        {
            attack.Knockback = target => Attack.Away(target, Body.Position.X);
            attack.Landed = landing =>
            {
                if (landing.Damaged)
                {
                    _events.Add(new EnemyCue(Id, landing.Position, landing.Attack.Sound ?? "hit"));
                }
            };
        });
        _shots = new(physics.CollisionSystem, id, Faction.Enemy, (shot, target) => Attack.Away(target, shot.Position.X),
            (shot, landing) => _events.Add(new EnemyCue(Id, shot.Position, landing.Target is not null ? "hit" : shot.Pointed ? "arrow-impact" : "rock-impact")));
        _rootBefore = Root;
        Evaluate(0, true);
    }

    /// <summary>The registered attached colliders, as the collision system holds them (world units).</summary>
    public CharacterColliders Colliders { get; }

    public EnemyType Type { get; }
    public Combatant Character => Type.Character;
    public EntityId2D Id { get; }
    public RigidBody2D Body { get; }
    public Vector2f Position => Body.Position;
    public Health Health { get; }
    public Faction Faction => Faction.Enemy;
    public bool IsAlive => Health.IsAlive;
    /// <summary>Whether it is playing: its home terrain is loaded.</summary>
    public bool IsEnabled => _enabled;
    public CharacterPose Pose => _animator.Pose;
    /// <summary>The action it is taking, or the role it is in when it is taking none.</summary>
    public string ActionName => _animator.Action?.Name ?? _animator.Role;
    /// <summary>How far through <see cref="ActionName"/> it is.</summary>
    public double ActionSeconds => _animator.Action is null ? _animator.RoleTime : _animator.ActionTime;
    public bool IsAttacking => _animator.Action?.Name == CharacterAnimator.Attack || IsChargeAction;
    /// <summary>What it has shot or thrown that is still in flight. They keep flying after it falls.</summary>
    public IReadOnlyList<Shot> Shots => _shots.Flying;
    /// <summary>The feet origin in world pixels; the animator works in model units from here.</summary>
    private Vector2f Root => Body.Position - new Vector2f(_movement.Center.X * _facing, _movement.Center.Y) * Scale;

    public void SetSimulationEnabled(bool isEnabled)
    {
        _enabled = isEnabled;
        Body.IsCollider = isEnabled && IsAlive;
        Body.MotionType = Body.IsCollider ? BodyMotionType2D.Dynamic : BodyMotionType2D.Static;
        Colliders.SetActive(isEnabled);
        if (!isEnabled)
        {
            Body.LinearVelocity = Vector2f.Zero;
            _shots.Clear();
        }
        else
        {
            SyncColliders();
        }
    }

    private bool TryStartAction(string name)
    {
        if (Character.Action(name) is not { } action) return false;
        if (!_resolved.TryGetValue(name, out var resolved)) _resolved[name] = resolved = Resolve(action);
        _animator.Start(resolved);
        // A combo runs on without the wait until its last action.
        var chains = action.Next is not null && _comboStep + 1 < Type.Control.Combo;
        _nextAction = chains ? action.Next : null;
        _comboStep = chains ? _comboStep + 1 : 0;
        _cooldown = _animator.ActionDuration + (chains ? 0 : Type.Control.Cooldown);
        _chargeBlocked = false;
        return true;
    }

    /// <summary>The action as this enemy performs it: with its weapon's speed, and on a swing the weapon's damage and reach.</summary>
    private ResolvedAction Resolve(CharacterAction action) => Type.Weapon is not { } weapon ? Character.Resolve(action)
        : action.Hits.IsDefaultOrEmpty ? Character.Resolve(action, weapon.Speed)
        : weapon.ResolveMelee(Character, action, weapon.MeleeMount(Player.WeaponHand.Right));

    private void EndCombo()
    {
        _nextAction = null;
        _comboStep = 0;
    }

    public void Update(float dt, Vector2f targetPosition)
    {
        if (!_enabled)
        {
            return;
        }

        _dt = dt;
        _rootBefore = Root;
        _cooldown = MathF.Max(0, _cooldown - dt);
        Body.AngularVelocity = 0;
        Body.Rotation = 0;
        if (!IsAlive)
        {
            return;
        }

        var config = Type.Control;
        if (_reaction.Tick(dt))
        {
            _cooldown = MathF.Max(_cooldown, config.Cooldown);
        }
        // Staggered: no steering, so the knockback carries.
        if (_reaction.Staggered)
        {
            return;
        }

        if (_flight is not null)
        {
            var velocity = _flight.Update(dt, Body.Position, targetPosition,
                _animator.Action, (float)_animator.ActionTime, Type.Control, ref _facing, _chargeBlocked, _recoveryAltitude);
            if (_animator.Action is null && _flight.Ready && _cooldown <= 0 && CanFly(targetPosition - Body.Position) &&
                TryStartAction(CharacterAnimator.Attack))
            {
                _attackTarget = targetPosition;
                _flight.Begin(Body.Position);
                velocity = Vector2f.Zero;
            }
            if (!CanFly(velocity * dt))
            {
                if (_animator.Action is not null && !_chargeBlocked)
                {
                    _events.Add(new EnemyCue(Id, Root, "flight-stop"));
                }

                if (_animator.Action is not null)
                {
                    _chargeBlocked = true;
                }

                velocity = Vector2f.Zero;
            }
            Body.LinearVelocity = velocity;
            return;
        }
        if (_animator.Action is not null)
        {
            var at = (float)_animator.ActionTime;
            var usesChargeMotion = config.ChargeSpeed > 0 && (config.ChargeRange <= 0 || IsChargeAction);
            var speed = usesChargeMotion && at >= ChargeStart && !_chargeBlocked
                ? config.ChargeSpeed * Realf.Clamp01(1 - (at - ChargeEnd) / config.BrakeSeconds) : 0;
            if (speed > 0 && config.RespectTerrain && !CanAdvance(dt, _facing, speed))
            {
                _chargeBlocked = true;
                speed = 0;
                _events.Add(new EnemyCue(Id, Root, "charge-stop"));
            }
            Body.LinearVelocity = new(_facing * speed * Scale, Body.LinearVelocity.Y);
            return;
        }
        var delta = targetPosition - Body.Position;
        if (Math.Abs(delta.X) > 1)
        {
            _facing = Math.Sign(delta.X);
        }

        if (config.RetreatRange > 0 && !_retreatUsed && Math.Abs(delta.X) < config.RetreatRange * Scale)
        {
            _retreatUsed = true;
            _retreatRemaining = config.RetreatSeconds + config.RetreatPause;
        }
        if (_retreatRemaining > 0)
        {
            _retreatRemaining = MathF.Max(0, _retreatRemaining - dt);
            var retreat = _retreatRemaining > config.RetreatPause ? -_facing : 0;
            if (config.RespectTerrain && retreat != 0 && !CanAdvance(dt, retreat))
            {
                retreat = 0;
            }

            Body.LinearVelocity = new(retreat * config.WalkSpeed * Scale, Body.LinearVelocity.Y);
            return;
        }
        var horizontalDistance = MathF.Abs(delta.X);
        var inHeight = MathF.Abs(delta.Y) < config.VerticalRange * Scale;
        var inRange = horizontalDistance <= config.Range * Scale && inHeight;
        var canCharge = !inRange && _cooldown <= 0 && config.ChargeRange > 0 && horizontalDistance <= config.ChargeRange * Scale && inHeight;
        if (config.RespectTerrain && inRange && AttackPathBlocked(targetPosition))
        {
            inRange = false;
        }

        // The target got away before the next swing: the combo is over.
        if (!inRange && _cooldown <= 0) EndCombo();
        if (_cooldown <= 0 && (inRange || (canCharge && ChargeLaneClear(dt, delta))) &&
            TryStartAction(inRange ? _nextAction ?? CharacterAnimator.Attack : CharacterAnimator.Charge))
        {
            _attackTarget = targetPosition;
            _retreatUsed = false;
            Body.LinearVelocity = new(0, Body.LinearVelocity.Y);
            return;
        }
        var move = inRange || horizontalDistance > 14 * Scale ? 0 : _facing;
        if (config.RespectTerrain && move != 0 && !CanAdvance(dt, move))
        {
            move = 0;
        }

        Body.LinearVelocity = new(move * config.WalkSpeed * Scale, Body.LinearVelocity.Y);
    }

    private bool AttackPathBlocked(Vector2f target)
    {
        // A mounted archer can see a target below its ledge. Melee needs a clear path at the target's height.
        if (!_shootsArrows) return LaunchBlocked(target);
        var aim = target - Body.Position;
        return aim.LengthSquared() > 0 && _physics.Raycast(Ray2D.Create(Body.Position, aim), aim.Length(), out _, _worldLayer, includeSensors: false);
    }

    private bool ChargeLaneClear(float dt, Vector2f toTarget) => CanAdvance(dt, _facing) &&
        !_physics.Raycast(Ray2D.Create(Body.Position, toTarget), toTarget.Length(), out _, _worldLayer, includeSensors: false);

    private float RecoveryAltitude(Vector2f target)
    {
        const float halfProbe = 2f;
        const float maxDrop = 800f;
        var columnMin = new Vector2f(target.X - halfProbe, target.Y - maxDrop - halfProbe);
        var columnMax = new Vector2f(target.X + halfProbe, target.Y + halfProbe);
        if (_collision.QueryBounds(Rect2f.Create(columnMin, columnMax), _queryColliders, _worldLayer, includeSensors: false) == 0)
        {
            return target.Y;
        }

        Span<Vector2f> columnHull = stackalloc Vector2f[4];
        VertexGenerator2D.WriteRectangle(columnHull, columnMin, columnMax);
        var found = false;
        var top = float.NegativeInfinity;
        foreach (var collider in _queryColliders)
        {
            var bounds = collider.WorldBounds;
            if (!PenetratesConvexHull(columnHull, columnMin, columnMax, collider))
            {
                continue;
            }

            if (!found || bounds.Max.Y > top)
            {
                top = bounds.Max.Y;
                found = true;
            }
        }

        return found ? top + 26f : target.Y;
    }

    private bool CanFly(Vector2f displacement)
    {
        var steps = Math.Max(1, (int)MathF.Ceiling(displacement.Length() / 4f));
        var p0 = Body.Position + displacement * (1f / steps);
        var p1 = Body.Position + displacement;
        var half = _movement.Size * (Scale * 0.5f);
        var sweptMin = Vector2f.Min(p0, p1) - half;
        var sweptMax = Vector2f.Max(p0, p1) + half;
        if (_collision.QueryBounds(Rect2f.Create(sweptMin, sweptMax), _queryColliders, _worldLayer, includeSensors: false) == 0)
        {
            return true;
        }

        Span<Vector2f> hull = stackalloc Vector2f[6];
        var hullCount = WriteSweptBoxHull(p0, p1, half, hull);
        var sweptHull = hull[..hullCount];
        foreach (var collider in _queryColliders)
        {
            if (PenetratesConvexHull(sweptHull, sweptMin, sweptMax, collider))
            {
                return false;
            }
        }

        return true;
    }

    // Look beyond the leading foot by this tick's travel: do not walk off ledges or into walls.
    private bool CanAdvance(float dt, int direction, float? speed = null)
    {
        var bounds = Body.WorldBounds;
        var x = Body.Position.X + direction *
            (_movement.Width * Scale / 2 + (speed ?? Type.Control.WalkSpeed) * Scale * dt + 3);
        if (_collision.Overlap(GroundProbe, Similarity2D.FromTranslation(new(x, bounds.Min.Y - 3)), _overlaps, _worldLayer, includeSensors: false) == 0)
        {
            return false;
        }

        return _collision.Overlap(GroundProbe, Similarity2D.FromTranslation(new(x, bounds.Min.Y + 8)), _overlaps, _worldLayer, includeSensors: false) == 0;
    }

    public void SyncAfterPhysics()
    {
        if (!_enabled)
        {
            return;
        }

        Evaluate(_dt, false);
        foreach (var e in _scratch)
        {
            if (e.Sound is { } sound && !(IsChargeAction && _chargeBlocked && e.Name == "brake"))
            {
                _events.Add(new EnemyCue(Id, Root, sound));
            }

            // An action launches its own projectile, or else what the weapon launches.
            if (IsAlive && e.IsCue && e.Name == CharacterAnimator.Launch && (_animator.Action?.Projectile ?? Type.Weapon?.Projectile) is { } shot)
            {
                Launch(shot);
            }
        }
        if (_animator.ActionComplete)
        {
            _animator.EndAction();
        }
    }

    private void Evaluate(float dt, bool initial)
    {
        _scratch.Clear();
        // Grounded means still relative to the ground, so a rising or sinking platform counts; planted feet ride with it.
        // In the air nothing is held from one step to the next, so the feet plant afresh where they land. The platform
        // carried the body before _rootBefore was taken, so the distance walked is already the body's own.
        var ground = initial ? null : GroundSupport.Velocity(_physics.LastContacts, Body, _canStandOn);
        var root = Root;
        var grounded = MathF.Abs(Body.LinearVelocity.Y - (ground?.Y ?? 0)) < 1;
        var airborne = _flight is not null || !initial && !grounded;
        if (!airborne && ground is { } carry && carry != Vector2f.Zero)
        {
            _animator.Carry(carry * dt / Scale);
        }

        var moved = MathF.Abs(root.X - _rootBefore.X) / Scale;
        var role = IsAlive && grounded && _flight is null && MathF.Abs(Body.LinearVelocity.X) > 1 ? CharacterAnimator.Walk : CharacterAnimator.Idle;
        if (IsChargeAction)
        {
            var at = _animator.ActionTime;
            role = _chargeBlocked || at >= ChargeEnd ? CharacterAnimator.ChargeBrake :
                at >= ChargeStart ? CharacterAnimator.ChargeRush : CharacterAnimator.ChargeWindup;
        }
        // A reaction role wins; otherwise dead, or airborne without an action, holds the current pose as the explicit fallback.
        var reaction = _reaction.Role(Character, IsAlive);
        var hold = !initial && reaction is null && (!IsAlive || _flight is null && !grounded && _animator.Action is null);
        _animator.Step(dt, root / Scale, _facing, reaction ?? (hold ? _animator.Role : role), grounded && _flight is null ? moved : 0, hold, _scratch,
            _reaction.Expression(IsAlive), planted: !airborne);

        SyncColliders();
    }

    /// <summary>The pose/collider synchronization point: the registered colliders follow the final pose the animator just produced.</summary>
    private void SyncColliders()
    {
        _animator.ActiveHits(_openHits);
        Colliders.Sync(Pose, _chargeBlocked ? null : _openHits, _animator.ActionStep, Body.Position, IsAlive, GuardUp);
    }

    /// <summary>Whether the shield is up: alive, not staggered and the action has not passed its guard-open event.</summary>
    private bool GuardUp
    {
        get
        {
            if (!IsAlive || _reaction.Staggered || !Colliders.HasGuard)
            {
                return false;
            }

            var open = _animator.Action?.Cue(Type.GuardOpenCue);
            return open is null || _animator.ActionTime < open.Seconds;
        }
    }

    private bool CanStandOn(RigidBody2D other) => other.MotionType != BodyMotionType2D.Dynamic && !other.IsSensor && _physics.CanCollide(Body, other);

    private void Launch(Projectile projectile)
    {
        var from = Character.LaunchPoint(Pose).Point * Scale;
        if (LaunchBlocked(from))
        {
            _events.Add(new EnemyCue(Id, from, "blocked"));
            return;
        }
        // Aimed at where the target was when the action began. A set flight time lobs it; otherwise its speed says how long it takes.
        var aim = _attackTarget - from;
        var seconds = projectile.FlightSeconds > 0 ? projectile.FlightSeconds : MathF.Max(.05f, aim.Length() / (projectile.Speed * Scale));
        var velocity = aim / seconds + new Vector2f(0, projectile.Gravity * Scale * seconds / 2);
        _shots.Launch(projectile, Scale, from, velocity);
    }

    /// <summary>Terrain between the body's centre line and a point: nothing held through a wall is launched beyond it.</summary>
    private bool LaunchBlocked(Vector2f point)
    {
        const float halfProbe = 2f;
        var min = new Vector2f(MathF.Min(Body.Position.X, point.X) - halfProbe, point.Y - halfProbe);
        var max = new Vector2f(MathF.Max(Body.Position.X, point.X) + halfProbe, point.Y + halfProbe);
        if (_collision.QueryBounds(Rect2f.Create(min, max), _queryColliders, _worldLayer, includeSensors: false) == 0)
        {
            return false;
        }

        Span<Vector2f> hull = stackalloc Vector2f[4];
        VertexGenerator2D.WriteRectangle(hull, min, max);
        foreach (var collider in _queryColliders)
        {
            if (PenetratesConvexHull(hull, min, max, collider))
            {
                return true;
            }
        }

        return false;
    }

    private static int WriteSweptBoxHull(Vector2f p0, Vector2f p1, Vector2f half, Span<Vector2f> hull)
    {
        var delta = p1 - p0;
        if (delta.X == 0f || delta.Y == 0f)
        {
            var min = Vector2f.Min(p0, p1) - half;
            var max = Vector2f.Max(p0, p1) + half;
            return VertexGenerator2D.WriteRectangle(hull, min, max);
        }

        var (a, b) = delta.X > 0f ? (p0, p1) : (p1, p0);
        if (b.Y > a.Y)
        {
            hull[0] = a - half;
            hull[1] = new(a.X + half.X, a.Y - half.Y);
            hull[2] = new(b.X + half.X, b.Y - half.Y);
            hull[3] = b + half;
            hull[4] = new(b.X - half.X, b.Y + half.Y);
            hull[5] = new(a.X - half.X, a.Y + half.Y);
        }
        else
        {
            hull[0] = a - half;
            hull[1] = b - half;
            hull[2] = new(b.X + half.X, b.Y - half.Y);
            hull[3] = b + half;
            hull[4] = a + half;
            hull[5] = new(a.X - half.X, a.Y + half.Y);
        }

        return 6;
    }

    private static bool PenetratesConvexHull(ReadOnlySpan<Vector2f> worldHull, Vector2f hullMin, Vector2f hullMax, Collider2D collider)
    {
        var bounds = collider.WorldBounds;
        if (bounds.Max.X <= hullMin.X || bounds.Min.X >= hullMax.X || bounds.Max.Y <= hullMin.Y || bounds.Min.Y >= hullMax.Y)
        {
            return false;
        }

        // Fast exact check for unrotated axis-aligned boxes when the query hull is also an axis-aligned rectangle.
        if (worldHull.Length == 4 && collider.Shape is AxisAlignedRectangle2D && collider.Rotation == 0f)
        {
            return true;
        }

        return PenetratesShape(new ConvexProxy2D(worldHull), collider.Shape, collider.Pose);
    }

    private static bool PenetratesShape(ConvexProxy2D hullProxy, Shape2D shape, Similarity2D pose)
    {
        if (shape is SimplePolygon2D simple)
        {
            return PenetratesShape(hullProxy, simple.ConvexPieces, pose);
        }

        if (shape is CompositeShape2D composite)
        {
            foreach (var part in composite.Parts)
            {
                if (PenetratesShape(hullProxy, part, pose))
                {
                    return true;
                }
            }

            return false;
        }

        if (shape is not ConvexShape2D convex)
        {
            return false;
        }

        if (convex is ConvexPolygon2D polygon)
        {
            return Gjk2D.QuerySeparation(hullProxy, new ConvexProxy2D(polygon.Vertices, pose)).SignedDistance < 0f;
        }

        var count = convex.GetVertCount();
        if (count == 0)
        {
            return Gjk2D.QuerySeparation(hullProxy, new ConvexProxy2D(convex, pose)).SignedDistance < 0f;
        }

        Span<Vector2f> vertices = count <= 64 ? stackalloc Vector2f[count] : new Vector2f[count];
        convex.GetVerts(vertices, out var radius);
        return Gjk2D.QuerySeparation(hullProxy, new ConvexProxy2D(vertices, pose, radius)).SignedDistance < 0f;
    }

    /// <summary>Flies what it has shot or thrown one step.</summary>
    public void AdvanceShots()
    {
        if (_enabled)
        {
            _shots.Advance(_dt);
        }
    }

    /// <summary>Its guard faces a blow from the side it is turned to.</summary>
    public bool GuardFaces(Vector2f from) => (from.X - Body.Position.X) * _facing > 0;

    public void OnBlocked(Vector2f position)
    {
        if (Type.BlockSound is { } blockSound)
        {
            _events.Add(new EnemyCue(Id, position, blockSound));
        }
    }

    public bool TakeDamage(int damage, Vector2f knockback)
    {
        if (!Health.Damage(damage))
        {
            return false;
        }

        _reaction.Wince(Type.HurtSeconds);
        if (IsAlive && !_chargeBlocked && _animator.Action is { } action && _animator.ActionTime < action.UninterruptibleUntil)
        {
            return true;
        }

        // A hit interrupts an attack and staggers; contacts are released and re-captured from the next pose.
        EndCombo();
        if (IsAlive)
        {
            _reaction.Hit(_animator, Math.Sign(knockback.X));
        }
        else
        {
            _reaction.Die(_animator, Math.Sign(knockback.X));
        }
        // Publish the reaction pose on the damage tick; collision and rendering continue to share it.
        Evaluate(0, false);
        Body.LinearVelocity = IsAlive ? knockback / Type.KnockbackResistance : Vector2f.Zero;
        if (!IsAlive)
        {
            Body.IsCollider = false;
            Body.MotionType = BodyMotionType2D.Static;
        }
        return true;
    }

    /// <summary>Moves what happened this tick onto the end of <paramref name="events"/>.</summary>
    public void DrainEvents(List<WorldEvent> events)
    {
        // One by one: a list of cues is not a collection of world events to AddRange, which would then enumerate it and allocate.
        for (var i = 0; i < _events.Count; i++)
        {
            events.Add(_events[i]);
        }

        _events.Clear();
    }
}
