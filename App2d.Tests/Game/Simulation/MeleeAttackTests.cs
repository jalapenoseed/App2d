using App2d.Core;
using App2d.Core.Characters;
using App2d.Core.Collision;
using App2d.Cast.Skeletons;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Tiles;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Simulation.Combat;
using App2d.Simulation.Level;
using App2d.Simulation.Player;

namespace App2d.Tests.Game.Simulation;

public sealed class MeleeAttack2DTests
{
    [Theory]
    [InlineData(WeaponHand.Left, 1)]
    [InlineData(WeaponHand.Left, -1)]
    [InlineData(WeaponHand.Right, 1)]
    [InlineData(WeaponHand.Right, -1)]
    public void PunchFollowsTheVisibleGripUntilCancelled(WeaponHand hand, int facing)
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(),
            [new(1, ThingKind.PlayerSpawn, "Start", true, new(100, 36))]));
        var arsenal = world.Arsenal;
        arsenal.EquipWeapons(default);
        arsenal.UseWeapon(hand, facing);
        var left = hand == WeaponHand.Left;
        var grip = left ? PersonSkeleton.LeftGrip : PersonSkeleton.RightGrip;
        var hit = Roster.Hero.Action(left ? HeroCombat.LeftPunch : HeroCombat.RightPunch)!.Hits[0];
        arsenal.UpdateAfterPhysics(hit.Start, facing);
        var sensor = Assert.Single(arsenal.GetActiveAttackHitboxes());
        CheckPosition();
        arsenal.UpdateAfterPhysics((hit.Finish - hit.Start) * .75f, facing);
        Assert.Same(sensor, Assert.Single(arsenal.GetActiveAttackHitboxes()));
        CheckPosition();
        arsenal.Reset();
        Assert.False(sensor.IsEnabled);

        void CheckPosition()
        {
            var pose = arsenal.Director.Animator.Pose;
            var expected = pose.Transform.TransformPoint(pose.MountPoint(grip, default)) * arsenal.Director.Scale;
            Assert.InRange((sensor.Pose.Translation - expected).LengthSquared(), 0, .0001f);
        }
    }

    [Theory]
    [InlineData(56)]
    [InlineData(72)]
    public void DownwardBounceKeepsItsWorldSizeAndCentre(int height)
    {
        using var world = new World(new(Traversal.ForBody(new(22, height)), TestLevels.Map(),
            [new(1, ThingKind.PlayerSpawn, "Start", true, new(100, 36))]));
        world.Arsenal.UseWeapon(WeaponHand.Left, -1, downward: true);
        world.Arsenal.UpdateAfterPhysics(World.TickSeconds, -1);
        var bounds = Assert.Single(world.Arsenal.GetActiveSwordHitboxes()).WorldBounds;
        Assert.InRange((bounds.Size - new Vector2f(64, 48)).LengthSquared(), 0, .0001f);
        Assert.InRange((bounds.Center - world.Player.Position + new Vector2f(0, 32)).LengthSquared(), 0, .0001f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FinishingPunchUsesItsOwnHandAtStrikeEvenAcrossABufferedSwitch(bool buffered)
    {
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        using var world = new World(new(TestLevels.Body(), map,
            [new(1, ThingKind.PlayerSpawn, "Start", true, new(100, 28))]));
        world.Step(default);
        Assert.True(world.Player.CaptureState().IsGrounded);
        var arsenal = world.Arsenal;
        arsenal.EquipWeapons(default);
        arsenal.UseWeapon(WeaponHand.Left, 1);
        if (buffered) arsenal.UseWeapon(WeaponHand.Right, -1);
        var punch = Roster.Hero.Action(HeroCombat.LeftPunch)!;
        arsenal.UpdateAfterPhysics(punch.Clip.Duration, -1);
        var sensor = Assert.Single(arsenal.GetActiveAttackHitboxes());
        var director = arsenal.Director;
        Assert.Equal(buffered ? HeroCombat.RightPunch : null, director.Animator.Action?.Name);
        var strike = CharacterPose.Sample(Roster.Hero.Skeleton, punch.Clip, punch.Hits[0].Start);
        var hand = strike.MountPoint(PersonSkeleton.LeftGrip, default);
        var expected = (director.Animator.Pose.Transform.Translation + hand) * director.Scale;
        Assert.InRange((sensor.Pose.Translation - expected).LengthSquared(), 0, .0001f);
        arsenal.UpdateAfterPhysics(World.TickSeconds, -1);
        Assert.False(sensor.IsEnabled);
    }

    [Fact]
    public void MountedSwordSwingFollowsTheVisiblePoseWhenTurningWhileBodyAttacksLockPressFacing()
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        world.Arsenal.UseWeapon(WeaponHand.Left, -1);
        world.Arsenal.UpdateAfterPhysics(Roster.Hero.Action("attack")!.Hits[0].Start, 1);
        var sensor = Assert.Single(world.Arsenal.GetActiveSwordHitboxes());
        Assert.False(world.Arsenal.Director.Animator.Pose.Transform.IsMirrored);
        Assert.True(sensor.WorldBounds.Center.X > world.Player.Position.X);

        var bodyBox = CharacterCollider.OnBody("body-probe", CollisionMask.Attack, AxisAlignedRectangle2D.FromSize(1, 1), new(1, 0));
        var placed = bodyBox.Place(world.Arsenal.Director.Animator.Pose, world.Arsenal.Director.Scale, bodyMirror: true);
        Assert.True(placed.Translation.X < world.Player.Position.X);
    }

    [Fact]
    public void TheBowsLaunchPointMatchesTheReleasePoseForBothStancesAndFacings()
    {
        var colliderSize = new Vector2f(22, 56);
        var hero = Roster.Hero;
        var combat = new HeroCombat(hero, colliderSize);
        foreach (var facing in new[] { 1, -1 })
        {
            foreach (var wallGrip in new[] { false, true })
            {
                var action = hero.Action(wallGrip ? "wall-shot" : "shoot")!;
                var pose = CharacterPose.Sample(hero.Skeleton, action.Clip, action.Cue("launch")!.Seconds);
                var point = hero.LaunchPoint(pose.At(Vector2f.Zero, facing < 0)).Point;
                var expected = point * combat.WorldUnitsPerModelUnit - new Vector2f(0, colliderSize.Y / 2);
                Assert.Equal(expected, combat.BowLaunchPoint(facing, wallGrip));
            }
        }
    }

    [Fact]
    public void SwappedBowUsesItsOwnButtonAndLocksOutMeleeThroughRecovery()
    {
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        using var world = new World(new(TestLevels.Body(), map,
            [new(1, ThingKind.PlayerSpawn, "Start", true, new(100, 28))])
        {
            Spells = GameResources.Shared.Get<SpellTuning>("player-spells")
        });
        world.Arsenal.EquipWeapons(new(WeaponId.Bow, WeaponId.Sword));
        var left = new PlayerCommand { LeftWeaponHeld = true };
        var right = new PlayerCommand { RightWeaponHeld = true };
        world.Step(left);
        Assert.True(world.Player.CaptureState().IsDrawingBow);
        world.Step(left with { RightWeaponHeld = true });
        Assert.False(world.Arsenal.IsMeleeAttackActive);
        var attack = Roster.CinderArcher.Character.Action("attack")!;
        var release = attack.Cue("launch")!.Seconds;
        Assert.Equal(release, world.Setup.Spells.ShotChargeSeconds);
        Assert.Equal(attack.Clip.Duration - release, world.Setup.Spells.ShotRecoverySeconds);
        var chargeTicks = (int)Math.Ceiling(release / World.TickSeconds);
        for (var i = 2; i < chargeTicks - 1; i++) world.Step(left);
        Assert.True(world.Player.CaptureState().IsDrawingBow);
        world.Step(left);
        Assert.Contains(world.Events, e => e is ArrowShot);
        world.Step(right);
        Assert.Equal(AttackKind.Shot, world.Player.CaptureState().Action.Kind);
        var recoveryTicks = (int)Math.Ceiling(world.Setup.Spells.ShotRecoverySeconds / World.TickSeconds);
        for (var i = 0; i < recoveryTicks; i++) world.Step(default);
        world.Step(right);
        Assert.Equal("attack", world.Player.CaptureState().Action.Swing);
        world.Step(left);
        Assert.False(world.Player.CaptureState().IsDrawingBow);
    }

    [Fact]
    public void RemovingChargingBowRequiresANewPressAndEmptyHandsShareTheSwing()
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(),
            [new(1, ThingKind.PlayerSpawn, "Start", true, Vector2f.Zero)]));
        world.Arsenal.EquipWeapons(new(WeaponId.Sword, WeaponId.Bow));
        var right = new PlayerCommand { RightWeaponHeld = true };
        world.Step(right);
        Assert.True(world.Arsenal.IsDrawingBow);
        world.Arsenal.EquipWeapons(default);
        for (var i = 0; i < 40; i++)
        {
            world.Step(right);
            Assert.False(world.Arsenal.IsDrawingBow);
            Assert.False(world.Player.CaptureState().Action.IsActive);
            Assert.DoesNotContain(world.Events, e => e is ArrowShot);
        }
        Assert.Equal(world.Setup.Spells.StartingEnergy, world.Arsenal.CaptureSpellState().Energy);
        world.Step(default);
        world.Step(right);
        Assert.Equal(HeroCombat.RightPunch, world.Player.CaptureState().Action.Swing);
        world.Step(new PlayerCommand { LeftWeaponHeld = true });
        Assert.Equal(HeroCombat.RightPunch, world.Player.CaptureState().Action.Swing);
        var punch = Roster.Hero.Action(HeroCombat.RightPunch)!;
        var strikeTicks = (int)Math.Ceiling(punch.Hits[0].Start / World.TickSeconds);
        for (var i = 2; i < strikeTicks; i++) world.Step(default);
        Assert.Single(world.Arsenal.GetActiveAttackHitboxes());
        Assert.Empty(world.Arsenal.GetActiveSwordHitboxes());
        for (var i = 0; i < 30 && world.Player.CaptureState().Action.Swing != HeroCombat.LeftPunch; i++) world.Step(default);
        Assert.Equal(HeroCombat.LeftPunch, world.Player.CaptureState().Action.Swing);
        Assert.Equal(AttackKind.Punch, world.Player.CaptureState().Action.Kind);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void SpearReachesItsDrawnTipBeyondTheSwordOnEitherSide(int facing)
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        var arsenal = world.Arsenal;
        arsenal.UseWeapon(WeaponHand.Left, facing);
        var cut = Roster.Hero.Action("attack")!;
        arsenal.UpdateAfterPhysics(cut.Hits[0].Start, facing);
        var sword = Assert.Single(arsenal.GetActiveAttackHitboxes()).WorldBounds;

        arsenal.EquipWeapons(new(WeaponId.Spear, WeaponId.Bow));
        arsenal.UseWeapon(WeaponHand.Left, facing, downward: true);
        var thrust = Roster.Hero.Action(HeroCombat.SpearThrust)!;
        Assert.Equal(thrust.Name, arsenal.CaptureActionState().Swing);
        arsenal.UpdateAfterPhysics(thrust.Hits[0].Start - .01f, facing);
        Assert.Empty(arsenal.GetActiveAttackHitboxes());
        arsenal.UpdateAfterPhysics(.03f, facing);
        var spearSensor = Assert.Single(arsenal.GetActiveAttackHitboxes());
        var spear = spearSensor.WorldBounds;
        Assert.True(facing > 0 ? spear.Right > sword.Right : spear.Left < sword.Left);
        Assert.True(spear.Height < sword.Height);

        var livePose = arsenal.Director.Animator.Pose;
        var tip = livePose.Place(livePose.MountPoint(PersonSkeleton.LeftGrip, PersonWardrobe.SpearTip)) * arsenal.Director.Scale;
        var actualTip = spearSensor.Pose.TransformPoint(PersonWardrobe.SpearTip);
        Assert.Equal(tip.X, actualTip.X, 3);
        Assert.Equal(tip.Y, actualTip.Y, 3);
    }

    [Theory]
    [InlineData("sword", "falchion", "attack")]
    [InlineData("spear", "short-spear", HeroCombat.SpearThrust)]
    [InlineData("axe", "hammer", HeroCombat.Overhead)]
    public void TwoWeaponsSharingAClipKeepTheirOwnReachTimingAndBufferedHand(string leftKey, string rightKey, string action)
    {
        WeaponId left = leftKey, right = rightKey;
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        var arsenal = world.Arsenal;
        arsenal.EquipWeapons(new(left, right));
        arsenal.UseWeapon(WeaponHand.Left, 1);
        var first = arsenal.CaptureActionState();
        var hit = Roster.Hero.Action(action)!.Hits[0];
        arsenal.UpdateAfterPhysics(hit.Start / WeaponCatalog.Get(left).Speed, 1);
        var firstSensor = Assert.Single(arsenal.GetActiveAttackHitboxes());
        var firstReach = firstSensor.LocalBounds.Max.X;
        var firstBounds = firstSensor.WorldBounds;
        arsenal.UseWeapon(WeaponHand.Right, 1);
        Assert.Equal(left, arsenal.CaptureActionState().Weapon);
        arsenal.UpdateAfterPhysics(first.DurationSeconds - arsenal.CaptureActionState().ElapsedSeconds + .0001f, 1);
        var second = arsenal.CaptureActionState();
        Assert.Equal((left, action), (first.Weapon, first.Swing));
        Assert.Equal((right, action), (second.Weapon, second.Swing));
        Assert.NotEqual(first.DurationSeconds, second.DurationSeconds);
        arsenal.UpdateAfterPhysics(hit.Start / WeaponCatalog.Get(right).Speed, 1);
        var secondSensor = Assert.Single(arsenal.GetActiveAttackHitboxes());
        Assert.True(firstReach > secondSensor.LocalBounds.Max.X);
        Assert.NotEqual(firstBounds, secondSensor.WorldBounds);
    }

    [Theory]
    [InlineData("sword", 2)]
    [InlineData("falchion", 3)]
    [InlineData("spear", 2)]
    [InlineData("short-spear", 2)]
    [InlineData("axe", 3)]
    [InlineData("hammer", 5)]
    [InlineData("wooden-club", 3)]
    [InlineData("scavenged-shell", 2, 26)] // The shield bashes with the rim at the hand.
    public void EachMeleeWeaponDamagesAnEnemyOnce(string weaponKey, int damage, int targetX = 34)
    {
        WeaponId weapon = weaponKey;
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        using var world = new World(new(TestLevels.Body(), map,
        [
            new(1, ThingKind.PlayerSpawn, "Start", true, new(0, 28)),
            new(2, ThingKind.Enemy, "Target", true, new(targetX, 36)) { Enemy = Roster.ClubCaveman }
        ]));
        world.Arsenal.EquipWeapons(new(weapon, WeaponId.None));
        world.Step(new() { LeftWeaponHeld = true });
        var enemy = Assert.Single(world.Level.Enemies.All);
        var ticks = (int)Math.Ceiling(world.Arsenal.CaptureActionState().DurationSeconds / World.TickSeconds);
        for (var i = 0; i < ticks; i++) world.Step(default);
        Assert.Equal(enemy.Health.Maximum - damage, enemy.Health.Current);
    }

    [Theory]
    [InlineData(WeaponHand.Left, "rock-bag")]
    [InlineData(WeaponHand.Right, "rock-bag")]
    [InlineData(WeaponHand.Left, "throwing-spears")]
    [InlineData(WeaponHand.Right, "throwing-spears")]
    public void WhatIsThrownLeavesTheHandAtTheReleaseAndLandsOnAnEnemyOnce(WeaponHand hand, string weaponKey)
    {
        WeaponId weapon = weaponKey;
        var item = WeaponCatalog.Get(weapon);
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        using var world = new World(new(TestLevels.Body(), map,
        [
            new(1, ThingKind.PlayerSpawn, "Start", true, new(0, 28)),
            new(2, ThingKind.Enemy, "Target", true, new(230, 36)) { Enemy = Roster.SpearGuard }
        ]));
        var left = hand == WeaponHand.Left;
        world.Arsenal.EquipWeapons(left ? new(weapon, WeaponId.None) : new(WeaponId.None, weapon));
        world.Step(new() { LeftWeaponHeld = left, RightWeaponHeld = !left });

        var action = world.Player.CaptureState().Action;
        var thrown = Roster.Hero.Action(HeroCombat.Throw)!;
        var speed = item.Speed;
        Assert.Equal((AttackKind.Throw, HeroCombat.Throw, weapon), (action.Kind, action.Swing, action.Weapon));
        Assert.Equal(thrown.Clip.Duration / speed, action.DurationSeconds, 4);
        Assert.True(world.Arsenal.IsMeleeAttackActive);

        var ticks = 1;
        while (!world.Events.Any(e => e is WeaponThrown))
        {
            Assert.Empty(world.Arsenal.Shots);
            Assert.True(ticks++ < 240, "Nothing ever left the hand.");
            world.Step(default);
        }
        Assert.InRange(ticks * World.TickSeconds - thrown.Cue("launch")!.Seconds / speed, -.0001f, World.TickSeconds + .0001f);
        // What flies is the weapon itself: the part that was in the hand.
        var thing = Assert.Single(world.Arsenal.Shots);
        Assert.True(thing.Velocity.X > 0 && thing.Velocity.Y > 0);
        Assert.Same(item.Part, thing.Part);
        Assert.Equal(item.Projectile!.Pointed, thing.Pointed);

        var enemy = Assert.Single(world.Level.Enemies.All);
        for (var i = 0; i < 240 && world.Arsenal.Shots.Count > 0; i++) world.Step(default);
        Assert.Empty(world.Arsenal.Shots);
        Assert.Equal(enemy.Health.Maximum - item.Damage, enemy.Health.Current);
        Assert.Equal(item.Projectile.Pointed, Assert.Single(world.Events.OfType<ShotLanded>()).Pointed);
    }

    [Fact]
    public void APressDuringAThrowIsKeptForItsEndAndASwingWaitsForTheThrow()
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        var arsenal = world.Arsenal;
        arsenal.EquipWeapons(new(WeaponId.RockBag, WeaponId.Sword));
        arsenal.UseWeapon(WeaponHand.Left, 1);
        var first = arsenal.CaptureActionState();
        arsenal.UpdateAfterPhysics(first.DurationSeconds * .75f, 1);
        arsenal.UseWeapon(WeaponHand.Right, 1);
        arsenal.UseWeapon(WeaponHand.Left, 1);
        Assert.Equal(AttackKind.Throw, arsenal.CaptureActionState().Kind);
        Assert.Single(arsenal.Shots);
        arsenal.UpdateAfterPhysics(first.DurationSeconds * .25f + .0001f, 1);
        var second = arsenal.CaptureActionState();
        Assert.Equal((AttackKind.Throw, 0f), (second.Kind, second.ElapsedSeconds));
        arsenal.UpdateAfterPhysics(second.DurationSeconds, 1);
        Assert.False(arsenal.CaptureActionState().IsActive);
        Assert.Equal(2, arsenal.Shots.Count);
        arsenal.UseWeapon(WeaponHand.Right, 1);
        Assert.Equal("attack", arsenal.CaptureActionState().Swing);
    }

    [Fact]
    public void RecoveryWaitsForTheLastWindowEvenWhenTheHitsAreListedOutOfOrder()
    {
        var action = new CharacterAction("double", new("double", 1))
        {
            Hits = [new("late", .6f, .8f, "test", new()), new("early", .1f, .2f, "test", new())]
        };
        var swing = new MeleeAttackProfile(new(new(action, 2), TestSwing().Resolved.Colliders), WeaponId.Sword, AttackKind.Melee, 0);
        var playback = new AttackPlayback();
        playback.TryStart(swing, 1);
        playback.Update(.125f);
        Assert.Equal("early", Assert.Single(playback.OpenHits).Group);
        playback.Update(.125f);
        Assert.Empty(playback.OpenHits);
        Assert.False(playback.PastDamageWindow);
        playback.Update(.15f);
        Assert.Equal("late", Assert.Single(playback.OpenHits).Group);
        Assert.True(playback.PastDamageWindow);
        playback.Cancel();
        Assert.Empty(playback.OpenHits);
    }

    [Theory]
    [InlineData(WeaponHand.Left, "attack", "swing")]
    [InlineData(WeaponHand.Right, HeroCombat.ShieldBash, "shield-bash")]
    public void SwingSoundFollowsTheAuthoredCueOnce(WeaponHand hand, string action, string sound)
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        var sounds = new List<string>();
        world.Arsenal.WeaponOccurred += e => { if (e is PlayerActionSound cue) sounds.Add(cue.Sound); };
        world.Arsenal.UseWeapon(hand, 1);
        var time = Assert.Single(Roster.Hero.Action(action)!.Cues).Seconds;
        world.Arsenal.UpdateAfterPhysics(time / 2, 1);
        Assert.Empty(sounds);
        world.Arsenal.UpdateAfterPhysics(time / 2, 1);
        Assert.Equal(sound, Assert.Single(sounds));
        world.Arsenal.UpdateAfterPhysics(0, 1);
        world.Arsenal.UpdateAfterPhysics(1, 1);
        Assert.Single(sounds);
    }

    [Fact]
    public void DamageWindowTracksTheVisibleMiddleOfTheSwing()
    {
        var attack = new AttackPlayback();
        var profile = TestSwing();

        Assert.True(attack.TryStart(profile, 1));
        Assert.True(attack.IsInProgress);
        Assert.Null(attack.Hit);

        Assert.False(attack.Update(0.09f));
        Assert.Null(attack.Hit);

        Assert.False(attack.Update(0.02f));
        Assert.NotNull(attack.Hit);

        Assert.False(attack.Update(0.15f));
        Assert.NotNull(attack.Hit);

        Assert.False(attack.Update(0.02f));
        Assert.NotNull(attack.Hit);

        Assert.False(attack.Update(0.01f));
        Assert.Null(attack.Hit);
        Assert.True(attack.IsInProgress);
    }

    [Fact]
    public void LatePressStartsBufferedSwingAfterRecovery()
    {
        var attack = new AttackPlayback();
        var profile = TestSwing();
        attack.TryStart(profile, 1);
        attack.Update(0.27f);

        Assert.False(attack.TryStart(profile, 1));
        Assert.Equal(1, attack.AttackId);

        Assert.True(attack.Update(0.081f));
        Assert.Equal(2, attack.AttackId);
        Assert.True(attack.IsInProgress);
        Assert.Null(attack.Hit);
    }

    [Fact]
    public void EarlyPressExpiresInsteadOfRestartingTheAnimation()
    {
        var attack = new AttackPlayback();
        var profile = TestSwing();
        attack.TryStart(profile, 1);

        Assert.False(attack.TryStart(profile, 1));
        Assert.False(attack.Update(0.11f));
        Assert.Equal(1, attack.AttackId);

        Assert.False(attack.Update(0.25f));
        Assert.Equal(1, attack.AttackId);
        Assert.False(attack.IsInProgress);

        Assert.False(attack.Update(0.001f));
        Assert.Null(attack.Hit);
    }

    [Fact]
    public void DamageWindowUsesOneAttackIdAcrossMultipleUpdates()
    {
        var attack = new AttackPlayback();
        var profile = TestSwing();
        attack.TryStart(profile, 1);
        attack.Update(0.11f);

        var attackId = attack.AttackId;
        Assert.NotNull(attack.Hit);

        attack.Update(0.05f);

        Assert.NotNull(attack.Hit);
        Assert.Equal(attackId, attack.AttackId);
    }

    [Fact]
    public void BufferedHandStartsEvenWhenOneLongStepCrossesTheWholeFirstSwing()
    {
        var hero = new HeroCombat(Roster.Hero, new(22, 56));
        var first = hero.Profile(null, WeaponId.Sword);
        var second = hero.Profile(null, WeaponId.Falchion);
        var playback = new AttackPlayback();
        Assert.True(playback.TryStart(first, 1));
        Assert.False(playback.TryStart(second, -1));
        Assert.True(playback.Update(first.Timing.Duration + .01f));
        Assert.Same(second, playback.Profile);
        Assert.Equal(0, playback.ElapsedSeconds);
        var contact = playback.Hit!.Value;
        Assert.Same(first, contact.Profile);
        Assert.Equal(1, contact.Sequence);
        Assert.Equal(1, contact.Facing);
        playback.Update(second.Timing.Seconds(second.Timing.Action.Hits[0].Start));
        Assert.Same(second, playback.Hit!.Value.Profile);
        Assert.Equal(2, playback.Hit.Value.Sequence);
        Assert.Equal(-1, playback.Hit.Value.Facing);
    }

    [Fact]
    public void InterruptingAQueuedThrowClearsBothThePressAndTheRelease()
    {
        var hero = new HeroCombat(Roster.Hero, new(22, 56));
        var playback = new AttackPlayback();
        var rock = hero.ThrowProfile(WeaponId.RockBag);
        var spear = hero.ThrowProfile(WeaponId.ThrowingSpears);
        playback.TryStart(rock, 1);
        playback.TryStart(spear, -1);
        playback.Update(rock.Timing.Seconds(rock.Launch.Seconds));
        Assert.Same(rock, playback.Released);
        playback.Cancel();
        Assert.Null(playback.Released);
        Assert.False(playback.Update(2));
        Assert.False(playback.IsInProgress);
        Assert.Null(playback.Released);
        Assert.True(playback.TryStart(rock, 1));
        Assert.False(playback.Update(rock.Timing.Duration));
        Assert.Same(rock, playback.Released);
        playback.Update(0);
        Assert.Null(playback.Released);
    }

    [Fact]
    public void DownwardContactStartsImmediatelyAndEndsAtTheClipsRecoveryMarker()
    {
        var hero = new HeroCombat(Roster.Hero, new(22, 56));
        var playback = new AttackPlayback();
        var down = hero.Profile(HeroCombat.DownAttack, WeaponId.Sword);
        var clip = Roster.Hero.Action(HeroCombat.DownAttack)!.Clip;
        playback.TryStart(down, 1);
        Assert.Equal(clip.Duration, playback.CaptureActionState().DurationSeconds);
        Assert.Equal(AttackKind.Downward, playback.CaptureActionState().Kind);
        playback.Update(0);
        Assert.NotNull(playback.Hit);
        playback.Update(clip.Marker("recover")!.Value);
        Assert.NotNull(playback.Hit);
        playback.Update(0);
        Assert.Null(playback.Hit);
    }

    [Fact]
    public void AComboCanContinueExactlyUntilItsRecoveryPutsTheBladeAway()
    {
        var cut = Roster.Hero.Action("attack")!;
        var end = cut.Recovery!.Marker(ClipMarkers.Sheathe)!.Value;
        Assert.NotNull(cut.Next);
        Assert.Equal(cut.Next, cut.FollowUp(end));
        Assert.Null(cut.FollowUp(MathF.BitIncrement(end)));
    }

    private static MeleeAttackProfile TestSwing()
    {
        var action = new CharacterAction("test", new("swing", .35f))
        {
            Hits = [new("blade", .1f, .27f, "test", new(Sword: true))]
        };
        var box = CharacterCollider.OnBody("test", CollisionMask.Attack, AxisAlignedRectangle2D.FromSize(56f, 72f), new(52, 0));
        return new(new(new(action, 1), [box]), WeaponId.Sword, AttackKind.Melee, .1f);
    }
}
