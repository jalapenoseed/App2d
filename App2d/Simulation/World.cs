using App2d.Core;
using App2d.Core.Collision;
using App2d.Core.Objects;
using App2d.Core.Physics;
using App2d.Core.Tiles;
using App2d.Core.Validation;
using App2d.Simulation.Combat;
using App2d.Simulation.Level;
using App2d.Simulation.Player;
using System.Collections.Immutable;

namespace App2d.Simulation;

/// <summary>
/// The collision layers of a world. Bits 0..3 are shared environment layers; Team 0 (player) and Team 1 (enemy) occupy
/// consecutive 4-bit lanes (<see cref="CollisionMask.Body"/>, <see cref="CollisionMask.Hurt"/>,
/// <see cref="CollisionMask.Guard"/>, <see cref="CollisionMask.Attack"/>).
/// </summary>
public static class Layers
{
    /// <summary>Terrain, platforms and placed objects.</summary>
    public static readonly CollisionMask World = CollisionMask.DefaultLayer;
    /// <summary>World triggers and sensors: checkpoints, the goal, and placed pickups or zones.</summary>
    public static readonly CollisionMask Trigger = CollisionMask.Trigger;

    /// <summary>The player's terrain-movement body (also meets world triggers).</summary>
    public static readonly CollisionMask Player = CollisionMask.Body.ForTeam(0);
    /// <summary>Where the player can be hit: pose-driven body hurtboxes.</summary>
    public static readonly CollisionMask PlayerHurt = CollisionMask.Hurt.ForTeam(0);
    /// <summary>What the player stops a blow with, such as an equipped shield, while it is up.</summary>
    public static readonly CollisionMask PlayerGuard = CollisionMask.Guard.ForTeam(0);
    /// <summary>What the player hits with: swings, arrows, spells.</summary>
    public static readonly CollisionMask PlayerAttack = CollisionMask.Attack.ForTeam(0);

    /// <summary>An enemy's terrain-movement body.</summary>
    public static readonly CollisionMask Enemy = CollisionMask.Body.ForTeam(1);
    /// <summary>Where an enemy can be hit.</summary>
    public static readonly CollisionMask EnemyHurt = CollisionMask.Hurt.ForTeam(1);
    /// <summary>What an enemy stops a blow with, while it is up.</summary>
    public static readonly CollisionMask EnemyGuard = CollisionMask.Guard.ForTeam(1);
    /// <summary>What an enemy hits with: its swings and what it shoots or throws.</summary>
    public static readonly CollisionMask EnemyAttack = CollisionMask.Attack.ForTeam(1);

    /// <summary>The player's terrain body meets the world and world triggers; combat hits land on <see cref="PlayerHurt"/>.</summary>
    public static readonly CollisionMask PlayerMask = World | Trigger;

    public static int Team(Faction side) => side == Faction.Player ? 0 : 1;
    public static CollisionMask Hurt(Faction side) => CollisionMask.Hurt.ForTeam(Team(side));
    public static CollisionMask Guard(Faction side) => CollisionMask.Guard.ForTeam(Team(side));
    /// <summary>The layer a side's attacks are on.</summary>
    public static CollisionMask Attack(Faction side) => CollisionMask.Attack.ForTeam(Team(side));
    /// <summary>The layers a side's attacks land on.</summary>
    public static CollisionMask Targets(Faction side) => (CollisionMask.Hurt | CollisionMask.Guard).ForTeam(1 - Team(side));

    /// <summary>Resolves a lane-0 role bit into a concrete <c>(CollisionLayer, CollisionMask)</c> pair for <paramref name="side"/>.</summary>
    public static (CollisionMask Layer, CollisionMask Mask) Filter(CollisionMask role, Faction side)
    {
        var team = Team(side);
        var otherTeam = 1 - team;
        var layer = role.ForTeam(team);
        var mask = CollisionMask.None;
        if (role.Overlaps(CollisionMask.Attack)) mask |= (CollisionMask.Hurt | CollisionMask.Guard).ForTeam(otherTeam);
        if (role.Overlaps(CollisionMask.Hurt | CollisionMask.Guard)) mask |= CollisionMask.Attack.ForTeam(otherTeam);
        if (role.Overlaps(CollisionMask.Trigger)) mask |= Player | Enemy;
        return (layer, mask);
    }
}

/// <summary>Where a returning player resumes: the checkpoint and health they saved with.</summary>
public readonly record struct SavedProgress(long SavePointId, int HitPoints);

/// <summary>Where the player comes back after dying or falling out of the level.</summary>
public readonly record struct RespawnPoint(Vector2f Position, int HitPoints, long? CheckpointId = null);

/// <summary>Everything a world is made from: the level's terrain and what is placed in it, and how the player moves and fights.</summary>
public sealed record WorldSetup(Traversal Traversal, IChunkedTileMap2D TileMap, IReadOnlyList<LevelThing> Things)
{
    public IReadOnlyList<ObjectPlacement2D> Objects { get; init; } = [];
    public ImmutableArray<Zone> Zones { get; init; } = [];
    public ImmutableArray<GiantTree> GiantTrees { get; init; } = [];
    public int PlayerMaximumHealth { get; init; } = 5;
    public SpellTuning Spells { get; init; } = new();
    /// <summary>The enemy placements that must fall before the goal opens.</summary>
    public ImmutableArray<long> GoalGuardianThingIds { get; init; } = [];
    /// <summary>Ignored when it names a checkpoint the level no longer has, or health the player cannot have.</summary>
    public SavedProgress? SavedProgress { get; init; }

    public WorldSetup Validate()
    {
        Ensure.NotNull(Traversal);
        Ensure.NotNull(TileMap);
        Ensure.NotNull(Things);
        Ensure.NotNull(Objects);
        Ensure.ThrowIf(GiantTrees.IsDefault || GiantTrees.Any(tree => tree is null), "Trees must be initialized and non-null.", nameof(GiantTrees));
        Ensure.ThrowIf(Zones.IsDefault || Zones.Any(z => z is null) || Zones.Select(z => z.Id).Distinct(StringComparer.Ordinal).Count() != Zones.Length, "Zones must be initialized and have unique IDs.", nameof(Zones));
        Ensure.Positive(PlayerMaximumHealth);
        Ensure.NotNull(Spells);
        Spells.Validate();
        Traversal.ValidateScaleContract();
        return this;
    }
}

/// <summary>
/// The running level: its terrain, the player, the enemies and everything else that plays. It advances one fixed tick at a
/// time and knows nothing of input devices, drawing, sound or save files. What happened during a tick is in
/// <see cref="Events"/> until the next one.
/// </summary>
public sealed class World : IDisposable
{
    public const float TickSeconds = 1f / 120f;
    private const float DeathRestartSeconds = 1.1f;
    /// <summary>How far below the level's floor the player falls before coming back.</summary>
    private const float FallOutDepth = 260f;

    private readonly List<WorldEvent> _events = [];
    private Vector2f? _pendingTravel;
    private bool _goalEligible = true;
    private bool _disposed;

    public World(WorldSetup setup)
    {
        Setup = Ensure.RequireNotNull(setup).Validate();
        var traversal = setup.Traversal;
        var ids = new EntityIdAllocator2D();
        var collision = new CollisionSystem2D();
        var combatants = new Combatants();
        Physics = new PhysicsWorld2D(collision)
        {
            Gravity = new Vector2f(0f, -traversal.Gravity),
            MaxSubstepSeconds = TickSeconds,
            PositionIterations = 3,
            VelocityIterations = 2,
        };

        Level = new(traversal, setup.TileMap, Physics, ids, setup.Things, setup.Zones, setup.GiantTrees, setup.Objects);
        Respawn = setup.SavedProgress is { HitPoints: > 0 } saved && saved.HitPoints <= setup.PlayerMaximumHealth && Level.FindSavePoint(saved.SavePointId) is { } savePoint
            ? new(savePoint.Position, saved.HitPoints, savePoint.ThingId)
            : new(Level.SpawnPoint, setup.PlayerMaximumHealth);
        Level.UpdateStreaming(Respawn.Position);

        Player = new(ids.Allocate(), collision, Physics, traversal, Respawn.Position, Layers.Player, Layers.PlayerMask, Faction.Player, setup.PlayerMaximumHealth, tileMap: setup.TileMap);
        combatants.Register(Player);
        Combat = new(collision, combatants);
        Level.SpawnEnemies(Combat, setup.GoalGuardianThingIds);
        // The player's sword timing, hit box and launch points come from its character, posed exactly as it is drawn.
        var hero = new HeroCombat(Roster.Hero, traversal.PlayerColliderSize);
        Arsenal = new Arsenal(ids, Player.Body, collision, Layers.World, Faction.Player,
            bounds => Level.TryGetSpikeSource(bounds, out _), hero, facing => hero.BowLaunchPoint(facing, Player.IsWallGripping), Player.Health, setup.Spells,
            Player.CaptureState, traversal.HardLandingSpeed);
        Player.AttachActions(Arsenal);

        Player.Health.Reset(Respawn.HitPoints);
        Arsenal.SyncPose(0, Player.Facing);
        Level.SetActiveSavePoint(Respawn.CheckpointId);
        Level.UpdateStreaming(Player.Position);
        _ = Level.UpdateSavePoints(0f, Player.Body.Collider);

        Combat.DamageResolved += damage =>
        {
            Arsenal.Director.PresentContact(damage, Player.Id);
            _events.Add(new DamageDealt(damage));
        };
        Player.JumpStarted += () => _events.Add(new PlayerJumped());
        Player.AirJumpStarted += () => _events.Add(new PlayerAirJumped(Player.Position));
        Player.Landed += speed => _events.Add(new PlayerLanded(speed));
        Player.Footstep += () => _events.Add(new PlayerStepped());
        Player.Damaged += () =>
        {
            Arsenal.Director.PlayHit();
            _events.Add(new PlayerDamaged());
        };
        Player.Died += () =>
        {
            Arsenal.Director.PlayDeath();
            Arsenal.SyncPose(0, Player.Facing);
            _events.Add(new PlayerDied());
        };
        Player.Blocked += position => _events.Add(new PlayerBlocked(position));
        Arsenal.WeaponOccurred += _events.Add;
    }

    public WorldSetup Setup { get; }
    public PhysicsWorld2D Physics { get; }
    public Level.Level Level { get; }
    public Player.Player Player { get; }
    public Arsenal Arsenal { get; }
    public Combat.Combat Combat { get; }
    public long Tick { get; private set; }
    /// <summary>What happened during the latest tick, in order.</summary>
    public IReadOnlyList<WorldEvent> Events => _events;
    public RespawnPoint Respawn { get; private set; }
    /// <summary>Time left before a dead player comes back; zero while alive.</summary>
    public float RestartSeconds { get; private set; }
    public bool ReachedGoal { get; private set; }

    /// <summary>Moves the player somewhere else in the level at the start of the next tick, as if it had respawned there. For playtesting.</summary>
    public void Travel(Vector2f destination)
    {
        Ensure.InRange(destination, Level.TileMap.WorldBounds.Min, Level.TileMap.WorldBounds.Max, bounds: RangeBounds.ClosedOpen);
        _pendingTravel = destination;
    }

    /// <summary>Interrupts the player's current weapon action or spell cast when play is paused.</summary>
    public void InterruptPlayer() => Arsenal.InterruptActions();

    /// <summary>Advances one tick. The command is what the player holds this tick; presses and releases are worked out from the tick before.</summary>
    public void Step(PlayerCommand command)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Ensure.ThrowIf(!(MathF.Abs(command.MoveX) <= 1f) || !(MathF.Abs(command.ClimbY) <= 1f), "Movement axes must be within -1 and 1.", nameof(command));
        const float dt = TickSeconds;
        Tick++;
        _events.Clear();
        if (_pendingTravel is { } destination)
        {
            _pendingTravel = null;
            Respawn = new(destination, Player.Health.Maximum);
            command = default;
            _goalEligible = destination.X < Level.GoalX;
            Level.SetActiveSavePoint(null);
            RespawnPlayer();
        }

        Level.UpdateStreaming(Player.Position);
        Level.UpdateWorldMotion(dt);
        Player.BeginFrame(dt);
        Level.Enemies.Update(dt, Player.Position);
        var restarting = RestartSeconds > 0f;
        if (restarting)
        {
            RestartSeconds = Math.Max(0f, RestartSeconds - dt);
        }

        // A dead player only records the command, so a held button is not a fresh press when it comes back.
        Player.ApplyCommand(command, dt);
        Physics.Step(dt);
        Player.UpdateMotionAndWeapons(dt);
        Level.Enemies.SyncAfterPhysics();

        if (restarting)
        {
            if (RestartSeconds <= 0f)
            {
                RespawnPlayer();
            }
        }
        else
        {
            ResolveDamage();
            if (!Player.IsAlive)
            {
                RestartSeconds = DeathRestartSeconds;
            }
            else
            {
                Arsenal.ResolveCast(Player.Facing);
                UpdateProgress(dt);
            }
        }

        Level.Enemies.DrainEvents(_events);
    }

    private void ResolveDamage()
    {
        if (Player.IsAlive)
        {
            var cutting = Arsenal.GetActiveSwordHitboxes();
            for (var i = 0; i < cutting.Count; i++)
            {
                Level.CutGrass(cutting[i].WorldBounds);
            }
        }

        // Everything is where it ends this tick: weapons swung, enemies posed, shots flown. Now who hit whom.
        Level.Enemies.AdvanceShots();
        // Settle fuses before new projectile contacts so a charge gets its full fuse on the target.
        Arsenal.ResolveStickyBlasts(Combat, TickSeconds);
        Combat.Resolve();
        Player.BounceFromDownAttack();
        if (!Player.DownAttackBouncedThisFrame && Level.TryGetSpikeSource(Player.Body.WorldBounds, out var sourceX))
        {
            Player.TryTakeDamageFromX(1, sourceX, 180f, 300f);
        }
    }

    private void UpdateProgress(float dt)
    {
        Level.QueryTriggers(dt, Player.Body.Collider, out var checkpoint, out var touchingGoal);
        if (checkpoint is not null)
        {
            Player.Health.Reset();
            Respawn = new(checkpoint.Position, Player.Health.Current, checkpoint.ThingId);
            Level.SetActiveSavePoint(checkpoint.ThingId);
            _events.Add(new CheckpointActivated(checkpoint.ThingId, Player.Health.Current, Player.Position));
        }

        if (Player.Position.Y < Level.TileMap.WorldBounds.Min.Y - FallOutDepth)
        {
            RespawnPlayer();
        }
        else if (_goalEligible && !ReachedGoal && touchingGoal)
        {
            ReachedGoal = true;
            Arsenal.Director.PlayCelebrate();
            _events.Add(new GoalReached());
        }
    }

    private void RespawnPlayer()
    {
        RestartSeconds = 0f;
        Player.Reset(Respawn.Position, Respawn.HitPoints);
        Arsenal.SyncPose(0, Player.Facing);
        Level.UpdateStreaming(Respawn.Position);
        _ = Level.UpdateSavePoints(0f, Player.Body.Collider);
        ReachedGoal = false;
        _events.Add(new PlayerRespawned(Respawn.Position));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Level.Dispose();
    }
}
