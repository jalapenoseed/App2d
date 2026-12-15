using App2d.Animation;
using App2d.Core;
using App2d.Core.Characters;
using App2d.Simulation.Enemies;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Physics;
using App2d.Core.Tiles;
using App2d.Simulation.Combat;
using App2d.Simulation.Level;
using App2d.Simulation.Player;

namespace App2d.Tests.Game.Simulation;

/// <summary>The one place hits are settled, driven with plain colliders: who an attack lands on, how often, and in what order.</summary>
public sealed class CombatTests
{
    private sealed class Fighter : ICombatant
    {
        public Fighter(Arena arena, Faction faction, Vector2f position, int health = 10)
        {
            Id = arena.Ids.Allocate();
            Faction = faction;
            Health = new(health);
            Body = arena.Physics.AddBody(AxisAlignedRectangle2D.FromSize(10, 20), Similarity2D.FromTranslation(position), BodyMotionType2D.Dynamic);
            Body.EntityId = Id;
            Body.CollisionLayer = faction == Faction.Player ? Layers.Player : Layers.Enemy;
            Body.CollisionMask = faction == Faction.Player ? Layers.PlayerMask : Layers.World;
            arena.Combat.Combatants.Register(this);
        }

        public EntityId2D Id { get; }
        public RigidBody2D Body { get; }
        public Health Health { get; }
        public Faction Faction { get; }
        public bool IsAlive => Health.IsAlive;
        /// <summary>The side its guard is turned to: -1 left, 1 right.</summary>
        public int Facing { get; set; } = -1;
        public List<Vector2f> Blocks { get; } = [];
        public Vector2f LastKnockback { get; private set; }
        public Action? Struck { get; set; }

        public bool TakeDamage(int damage, Vector2f knockback)
        {
            if (!Health.Damage(damage)) return false;
            LastKnockback = knockback;
            Struck?.Invoke();
            return true;
        }

        public bool GuardFaces(Vector2f from) => (from.X - Body.Position.X) * Facing > 0;
        public void OnBlocked(Vector2f position) => Blocks.Add(position);
    }

    private sealed class Arena
    {
        public Arena()
        {
            Physics = new(Collision);
            Combat = new(Collision, new Combatants());
        }

        public EntityIdAllocator2D Ids { get; } = new();
        public CollisionSystem2D Collision { get; } = new();
        public PhysicsWorld2D Physics { get; }
        public Combat Combat { get; }
        public List<AttackLanding> Landings { get; } = [];

        public Collider2D Sensor(Vector2f position, Vector2f size, CollisionMask layer, CollisionMask mask, EntityId2D owner = default, object? data = null)
        {
            var collider = Collision.AddCollider(AxisAlignedRectangle2D.FromSize(size), Similarity2D.FromTranslation(position), ColliderMobility2D.Dynamic);
            collider.IsSensor = true;
            collider.CollisionLayer = layer;
            collider.CollisionMask = mask;
            collider.EntityId = owner;
            collider.UserData = data;
            return collider;
        }

        public Collider2D Hurt(Fighter fighter, Vector2f offset) =>
            Sensor(fighter.Body.Position + offset, new(10, 10), Layers.Hurt(fighter.Faction), Layers.Attack(fighter.Faction == Faction.Player ? Faction.Enemy : Faction.Player), fighter.Id);
        public Collider2D Guard(Fighter enemy, Vector2f offset) => Sensor(enemy.Body.Position + offset, new(4, 20), Layers.EnemyGuard, Layers.PlayerAttack, enemy.Id);

        public (Collider2D Collider, Attack Attack) Swing(Fighter attacker, Vector2f position, Vector2f size, int damage = 2)
        {
            var attack = new Attack(attacker.Id, attacker.Faction, new HitLedger())
            {
                Sequence = 1,
                Damage = damage,
                From = attacker.Body.Position,
                Knockback = target => Attack.Away(target, attacker.Body.Position.X),
                Landed = Landings.Add
            };
            return (Sensor(position, size, Layers.Attack(attacker.Faction), Layers.Targets(attacker.Faction), attacker.Id, attack), attack);
        }

        public Collider2D Wall(Vector2f position, Vector2f size)
        {
            var body = Physics.AddBody(AxisAlignedRectangle2D.FromSize(size), Similarity2D.FromTranslation(position), BodyMotionType2D.Static);
            body.CollisionLayer = Layers.World;
            return body.Collider;
        }
    }

    private static World Duel(EnemyType enemy, Vector2f playerSpawn)
    {
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        return new World(new(TestLevels.Body(), map,
        [
            new(1, ThingKind.PlayerSpawn, "Start", true, playerSpawn),
            new(2, ThingKind.Enemy, "Target", true, new(34, 36)) { Enemy = enemy }
        ]));
    }

    [Fact]
    public void AShieldStopsTheSwordFromTheFrontInARealLevel()
    {
        using var world = Duel(Roster.ShieldDefender, new(0, 28));
        var enemy = Assert.Single(world.Level.Enemies.All);
        var cues = new List<string>();
        var damage = 0;
        world.Step(new() { LeftWeaponHeld = true });
        var ticks = (int)Math.Ceiling(world.Arsenal.CaptureActionState().DurationSeconds / World.TickSeconds);
        for (var i = 0; i < ticks; i++)
        {
            world.Step(default);
            cues.AddRange(world.Events.OfType<EnemyCue>().Select(cue => cue.Cue));
            damage += world.Events.OfType<DamageDealt>().Count(dealt => dealt.Damage.TargetId == enemy.Id);
        }

        Assert.Single(cues, "shield-block");
        Assert.Equal(0, damage);
        Assert.Equal(enemy.Health.Maximum, enemy.Health.Current);
    }

    [Fact]
    public void ShieldDefenderOpensItsGuardAndDamagesTheHeroWithTheShellBash()
    {
        using var world = Duel(Roster.ShieldDefender, new(0, 28));
        var defender = Assert.Single(world.Level.Enemies.All);
        var bash = defender.Colliders.Find("shell-bash", CollisionMask.Attack)!;
        var rim = defender.Colliders.Find("scavenged-shell/rim", CollisionMask.Guard)!;
        Assert.True(defender.Colliders.HasGuard);

        var startingHealth = world.Player.Health.Current;
        for (var tick = 0; tick < 240; tick++)
        {
            world.Step(default);
            if (world.Player.Health.Current == startingHealth) continue;
            Assert.True(bash.Collider.IsEnabled);
            Assert.False(rim.Collider.IsEnabled);
            break;
        }
        Assert.Equal(startingHealth - 2, world.Player.Health.Current);
    }

    [Fact]
    public void TheHeroEquippedWithAShieldBlocksEnemyBlowsFromTheFrontInARealLevel()
    {
        using var world = Duel(Roster.ClubCaveman, new(-20, 28));
        world.Arsenal.EquipWeapons(new(WeaponId.ScavengedShell, WeaponId.Sword));
        // At rest (no button held), the shield hangs at the hero's side with no active guard.
        Assert.Null(world.Arsenal.ActiveGuard);

        var blocks = 0;
        world.Player.Blocked += _ => blocks++;
        // Hold the shield button to push out and hold guard up against the caveman's club slam.
        var holdGuard = new PlayerCommand { LeftWeaponHeld = true };
        for (var tick = 0; tick < 240 && blocks == 0; tick++)
        {
            world.Step(holdGuard);
        }

        Assert.NotNull(world.Arsenal.ActiveGuard);
        Assert.True(blocks > 0);
        Assert.Equal(world.Player.Health.Maximum, world.Player.Health.Current);
    }

    [Fact]
    public void ADownwardSwingBouncesOffTheEnemyItLandsOn()
    {
        using var world = Duel(Roster.ClubCaveman, new(34, 150));
        var enemy = Assert.Single(world.Level.Enemies.All);
        var bounced = false;
        world.Step(new() { DownHeld = true });
        for (var tick = 0; tick < 240 && !bounced; tick++)
        {
            // Press again each time the last swing has ended, so one is out when the player arrives.
            world.Step(new() { DownHeld = true, LeftWeaponHeld = !world.Arsenal.IsMeleeAttackActive && tick % 2 == 0 });
            bounced = world.Player.DownAttackBouncedThisFrame;
        }

        Assert.True(bounced);
        Assert.True(world.Player.Body.LinearVelocity.Y > 0);
        Assert.True(enemy.Health.Current < enemy.Health.Maximum);
        Assert.Contains(world.Events, e => e is DamageDealt { Damage.Contact.Kind: ImpactKind.Sword });
    }

    [Theory]
    [InlineData(Faction.Player)]
    [InlineData(Faction.Enemy)]
    public void OneLongStepLandsEachGroupOnceEvenWhenWindowsShareACollider(Faction side)
    {
        var arena = new Arena();
        var owner = new Fighter(arena, side, default);
        var player = side == Faction.Player;
        var target = new Fighter(arena, player ? Faction.Enemy : Faction.Player, default);
        arena.Hurt(target, default);

        // Two boxes cover the first blow. The second blow reuses the first box.
        var shape = AxisAlignedRectangle2D.FromSize(10, 10);
        var action = new CharacterAction("attack", new("double", .5f))
        {
            Hits =
            [
                new("first", .1f, .2f, "one", new(2, Sword: true)),
                new("first", .1f, .2f, "two", new(2, Sword: true)),
                new("second", .3f, .4f, "one", new(3, "heavy"))
            ]
        };
        var character = new Combatant
        {
            Name = "test", Skeleton = Roster.Hero.Skeleton, Roles = Roster.Hero.Roles, Movement = shape,
            Actions = [action],
            Colliders =
            [
                CharacterCollider.OnBody("one", CollisionMask.Attack, shape),
                CharacterCollider.OnBody("two", CollisionMask.Attack, shape)
            ]
        };
        var pose = CharacterPose.Sample(character.Skeleton, action.Clip, 0);
        Action stop;
        if (player)
        {
            var sampled = new List<float>();
            var melee = new PlayerMelee(arena.Collision, owner.Body, side, _ => { }, _ => { }, _ => { },
                _ => false, new(character, new(1, 1)), (_, _) => { }, (_, hit) => { sampled.Add(hit.Start); return pose; });
            melee.Use(WeaponId.Sword, WeaponHand.Left, 1, false);
            melee.Use(WeaponId.Sword, WeaponHand.Left, -1, false);
            melee.UpdateAfterPhysics(.5f, 1);
            melee.SyncHitboxes();
            Assert.Equal([.1f, .1f, .3f], sampled);
            var sensors = new List<Collider2D>();
            melee.AppendActiveHitboxes(sensors);
            Assert.Equal(3, sensors.Count);
            Assert.All(sensors, sensor => Assert.Equal(1, Assert.IsType<Attack>(sensor.UserData).Sequence));
            sensors.Clear();
            melee.AppendActiveHitboxes(sensors, swordsOnly: true);
            Assert.Equal(2, sensors.Count);
            stop = melee.Reset;
        }
        else
        {
            var animator = new CharacterAnimator(character);
            animator.FollowAction(action, 1, null);
            var open = new List<HitWindow>();
            animator.ActiveHits(open);
            var colliders = new CharacterColliders(character, arena.Collision, owner.Id);
            colliders.Sync(pose, open, animator.ActionStep, default, true);
            stop = () => colliders.SetActive(false);
        }

        arena.Combat.Resolve();
        arena.Combat.Resolve();
        Assert.Equal(5, target.Health.Current);
        stop();
        var fresh = new Fighter(arena, target.Faction, default);
        arena.Hurt(fresh, default);
        arena.Combat.Resolve();
        Assert.Equal(10, fresh.Health.Current);
    }

    [Fact]
    public void ASwingLandsOncePerTargetHoweverManyOfItsCollidersItCrossesAndHoweverLong()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var enemy = new Fighter(arena, Faction.Enemy, new(30, 0));
        var other = new Fighter(arena, Faction.Enemy, new(40, 0));
        arena.Hurt(enemy, new(0, 5));
        arena.Hurt(enemy, new(0, -5));
        arena.Hurt(other, default);
        var (_, attack) = arena.Swing(player, new(30, 0), new(40, 30));

        for (var tick = 0; tick < 5; tick++) arena.Combat.Resolve();

        Assert.Equal([enemy, other], arena.Landings.Select(landing => landing.Target));
        Assert.All(arena.Landings, landing => Assert.True(landing is { Damaged: true, Blocked: false }));
        Assert.Equal((8, 8), (enemy.Health.Current, other.Health.Current));
        Assert.True(enemy.LastKnockback.X > 0);

        attack.Sequence = 2;
        arena.Combat.Resolve();
        Assert.Equal((6, 6), (enemy.Health.Current, other.Health.Current));
    }

    [Fact]
    public void ASwingThatOnlyReachesAnEnemysBodyDoesNotLand()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var enemy = new Fighter(arena, Faction.Enemy, new(30, 0));
        arena.Hurt(enemy, new(0, 40));
        arena.Swing(player, new(30, 0), new(20, 20));

        arena.Combat.Resolve();

        Assert.Empty(arena.Landings);
        Assert.Equal(10, enemy.Health.Current);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    public void AGuardTakesABlowOnlyFromTheSideItFaces(int facing, bool blocked)
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var enemy = new Fighter(arena, Faction.Enemy, new(30, 0)) { Facing = facing };
        arena.Hurt(enemy, default);
        var guard = arena.Guard(enemy, new(-8, 0));
        arena.Swing(player, new(20, 0), new(30, 10));

        arena.Combat.Resolve();

        var landing = Assert.Single(arena.Landings);
        Assert.Equal((blocked, !blocked), (landing.Blocked, landing.Damaged));
        Assert.Equal(blocked ? 10 : 8, enemy.Health.Current);
        Assert.Equal(blocked ? 1 : 0, enemy.Blocks.Count);
        // A block is where the guard is, and uses the swing up like a hit would.
        if (blocked) Assert.InRange(landing.Position.X, guard.WorldBounds.Min.X, guard.WorldBounds.Max.X);
        arena.Combat.Resolve();
        Assert.Single(arena.Landings);
    }

    [Fact]
    public void AGuardTouchedFromBehindWithNothingElseReachedStopsNothingAndTakesNothing()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var enemy = new Fighter(arena, Faction.Enemy, new(30, 0)) { Facing = 1 };
        arena.Hurt(enemy, new(0, 60));
        arena.Guard(enemy, new(-8, 0));
        arena.Swing(player, new(20, 0), new(10, 10));

        arena.Combat.Resolve();

        Assert.Empty(arena.Landings);
        Assert.Empty(enemy.Blocks);
    }

    [Fact]
    public void ThePlayersBlowLandsFirstAndAnEnemyStruckOutOfItsSwingDoesNotLandIt()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var enemy = new Fighter(arena, Faction.Enemy, new(20, 0));
        arena.Hurt(player, default);
        arena.Hurt(enemy, default);
        var (club, _) = arena.Swing(enemy, new(0, 0), new(12, 12), damage: 3);
        arena.Swing(player, new(20, 0), new(12, 12));
        enemy.Struck = () => club.IsEnabled = false;

        arena.Combat.Resolve();

        Assert.Equal(enemy, Assert.Single(arena.Landings).Target);
        Assert.Equal(10, player.Health.Current);

        // Left to finish its swing, the enemy lands it on the player's body, knocking the player away.
        club.IsEnabled = true;
        enemy.Struck = null;
        arena.Combat.Resolve();
        Assert.Equal(7, player.Health.Current);
        Assert.True(player.LastKnockback.X < 0);
    }

    [Fact]
    public void TheDeadAndOnesOwnSideAreNotHit()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var dead = new Fighter(arena, Faction.Enemy, new(30, 0), health: 1);
        arena.Hurt(dead, default);
        dead.Health.Damage(1);
        arena.Swing(player, new(30, 0), new(20, 20));
        // An enemy's swing is masked to the player's body alone; another enemy standing in it is not touched.
        var bystander = new Fighter(arena, Faction.Enemy, new(60, 0));
        arena.Hurt(bystander, default);
        arena.Swing(dead, new(60, 0), new(20, 20));

        arena.Combat.Resolve();

        Assert.Empty(arena.Landings);
        Assert.Equal(10, bystander.Health.Current);
    }

    [Fact]
    public void AShotStopsAtTheFirstEnemyItReachesAndAnEnemyComesBeforeAWall()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var near = new Fighter(arena, Faction.Enemy, new(40, 0));
        var far = new Fighter(arena, Faction.Enemy, new(46, 0));
        arena.Hurt(near, default);
        arena.Hurt(far, default);
        arena.Wall(new(37, 0), new(4, 40));
        var ended = new List<(Shot Shot, AttackLanding Landing)>();
        var shots = new Shots(arena.Collision, player.Id, Faction.Player, (_, _) => new(450, 140), (shot, landing) => ended.Add((shot, landing)));
        var arrow = shots.Launch(new(10, 0), new(600, 0), new(12, 4), lifetime: 1, damage: 3);

        var ticks = 0;
        while (ended.Count == 0 && ticks++ < 60)
        {
            shots.Advance(1f / 120f);
            arena.Combat.Resolve();
        }

        Assert.Same(arrow, Assert.Single(ended).Shot);
        Assert.Same(near, ended[0].Landing.Target);
        Assert.Equal((7, 10), (near.Health.Current, far.Health.Current));
        Assert.False(arrow.IsActive);
        Assert.Empty(shots.Flying);
        arena.Combat.Resolve();
        Assert.Single(ended);
    }

    [Fact]
    public void AShotEndsAtAWallOrWhenItsTimeRunsOut()
    {
        var arena = new Arena();
        var enemy = new Fighter(arena, Faction.Enemy, new(0, 0));
        var player = new Fighter(arena, Faction.Player, new(200, 0));
        arena.Wall(new(60, 0), new(8, 80));
        var ended = new List<AttackLanding>();
        var shots = new Shots(arena.Collision, enemy.Id, Faction.Enemy, (shot, target) => Attack.Away(target, shot.Position.X), (_, landing) => ended.Add(landing));
        shots.Launch(new(10, 0), new(300, 0), new(8, 4), lifetime: 2, damage: 1, pointed: true);
        shots.Launch(new(10, 0), new(-300, 0), new(8, 4), lifetime: .25f, damage: 1);

        for (var tick = 0; tick < 60; tick++)
        {
            shots.Advance(1f / 120f);
            arena.Combat.Resolve();
        }

        var atWall = Assert.Single(ended);
        Assert.Null(atWall.Target);
        Assert.InRange(atWall.Position.X, 50, 60);
        Assert.Empty(shots.Flying);
        Assert.Equal(10, player.Health.Current);
    }

    [Fact]
    public void AShotReachesAGuardFromWhereItWasFired()
    {
        var arena = new Arena();
        var player = new Fighter(arena, Faction.Player, new(0, 0));
        var enemy = new Fighter(arena, Faction.Enemy, new(60, 0)) { Facing = -1 };
        arena.Hurt(enemy, default);
        arena.Guard(enemy, new(-8, 0));
        var ended = new List<AttackLanding>();
        var shots = new Shots(arena.Collision, player.Id, Faction.Player, (_, _) => new(450, 140), (_, landing) => ended.Add(landing));
        shots.Launch(new(10, 0), new(600, 0), new(12, 4), lifetime: 1, damage: 3);

        for (var tick = 0; tick < 30 && ended.Count == 0; tick++)
        {
            shots.Advance(1f / 120f);
            arena.Combat.Resolve();
        }

        Assert.True(Assert.Single(ended).Blocked);
        Assert.Equal(10, enemy.Health.Current);
        Assert.Empty(shots.Flying);
    }

    [Fact]
    public void CombinedHurtAndAttackBitsOnOneVisualPieceRegisterBothSensorsAndRespectTeamLanes()
    {
        using var world = Duel(Roster.BabyTriceratops, new(0, 28));
        var dino = Assert.Single(world.Level.Enemies.All);
        var hurtHead = dino.Colliders.Find("head", CollisionMask.Hurt);
        var attackHead = dino.Colliders.Find("head", CollisionMask.Attack);
        Assert.NotNull(hurtHead);
        Assert.NotNull(attackHead);
        Assert.Same(hurtHead.Definition.Shape, attackHead.Definition.Shape);
        Assert.Equal(Layers.EnemyHurt, hurtHead.Collider.CollisionLayer);
        Assert.Equal(Layers.EnemyAttack, attackHead.Collider.CollisionLayer);
        Assert.True(hurtHead.Enabled);
        Assert.False(attackHead.Enabled);

        // Player terrain body stays on Layers.Player (terrain/triggers only), while pose hurtboxes sit on Layers.PlayerHurt.
        Assert.Equal(Layers.Player, world.Player.Body.CollisionLayer);
        Assert.False(Layers.Targets(Faction.Enemy).Overlaps(world.Player.Body.CollisionLayer));
        Assert.Contains(world.Physics.CollisionSystem.Colliders,
            c => c.EntityId == world.Player.Id && c.IsEnabled && c.CollisionLayer == Layers.PlayerHurt);
    }
}
