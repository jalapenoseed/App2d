using App2d.Animation;
using App2d.Core.Characters;
using App2d.Cast.Skeletons;
using App2d.Simulation.Player;

namespace App2d.Tests.Characters;

public sealed class CharacterPlaybackTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void IdleFeetPlantAtSpawnAndRideTheSameMovingGround(int facing)
    {
        var hero = Roster.Hero;
        var combat = new HeroCombat(hero, new(26, 72));
        var player = new HeroDirector(new(hero), combat.WorldUnitsPerModelUnit);
        var actor = new CharacterAnimator(hero);
        var events = new List<CharacterEvent>();
        var state = new PlayerState
        {
            Facing = facing, Position = new(360, 180), IsGrounded = true,
            HitPoints = 5, MaximumHitPoints = 5, Weapons = new(WeaponId.None, WeaponId.None)
        };
        for (var i = 0; i < 20; i++)
        {
            var dt = i == 0 ? 0 : World.TickSeconds;
            var velocity = i == 0 ? Vector2f.Zero : new Vector2f(18, -6);
            var delta = velocity * dt;
            state = state with { Position = state.Position + delta, GroundVelocity = velocity };
            player.Step(state, combat.Feet(state.Position), dt);
            actor.Carry(delta / combat.WorldUnitsPerModelUnit);
            actor.Step(dt, combat.Feet(state.Position), facing, CharacterAnimator.Idle, 0, false, events);
            AssertSamePose(player.Animator.Pose, actor.Pose);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwordAndShieldMatchAcrossControllersWithOrWithoutALegGait(bool moving)
    {
        var hero = Roster.Hero;
        var combat = new HeroCombat(hero, new(26, 72));
        var stance = HeldShield.RestOverlay(PersonSkeleton.LeftGrip);
        var player = new HeroDirector(new(hero), combat.WorldUnitsPerModelUnit) { EquipmentStance = (_, _) => stance };
        var actor = new CharacterAnimator(hero);
        var events = new List<CharacterEvent>();
        var state = new PlayerState
        {
            Position = new(0, 36), Facing = 1, IsGrounded = true, HitPoints = 5, MaximumHitPoints = 5,
            Weapons = new(WeaponId.ScavengedShell, WeaponId.Sword),
            LinearVelocity = moving ? new(combat.WorldUnitsPerModelUnit * .5f, 0) : default
        };
        var role = moving ? CharacterAnimator.Walk : CharacterAnimator.Idle;
        player.Step(state, combat.Feet(state.Position), 0);
        actor.Step(0, default, 1, role, 0, false, events, equipment: [stance]);
        AssertSamePose(player.Animator.Pose, actor.Pose);

        Assert.True(actor.TryStart(CharacterAnimator.Attack, moving ? PersonSkeleton.UpperBody : null));
        var attack = actor.Action!;
        const float dt = .015625f;
        for (var tick = 1; tick <= 9; tick++)
        {
            var previous = combat.Feet(state.Position);
            state = state with
            {
                Position = state.Position + state.LinearVelocity * dt,
                Action = new(AttackKind.Melee, tick * dt, attack.Clip.Duration, attack.Name, WeaponId.Sword)
            };
            var feet = combat.Feet(state.Position);
            player.Step(state, feet, dt);
            actor.Step(dt, feet, 1, role, feet.X - previous.X, false, events, equipment: [stance]);
            Assert.Same(actor.Action, player.Animator.Action);
            Assert.Equal(actor.ActionSequence, player.Animator.ActionSequence);
            Assert.Equal(actor.ActionTime, player.Animator.ActionTime, 7);
            Assert.Equal(actor.PreviousActionTime, player.Animator.PreviousActionTime, 7);
            Assert.Same(attack.Clip, actor.Frame.PropClip);
            Assert.Same(attack.Clip, player.Animator.Frame.PropClip);
            Assert.Equal(moving, actor.Frame.Overlay.HasValue);
            AssertSamePose(player.Animator.Pose, actor.Pose);
        }
    }

    [Fact]
    public void MovementChangesTheMaskButOnlyANewPlayRestartsTheClock()
    {
        var director = new HeroDirector(new(Roster.Hero));
        var animator = director.Animator;
        var state = new PlayerState
        {
            Facing = 1, IsGrounded = true, HitPoints = 5, MaximumHitPoints = 5,
            Weapons = new(WeaponId.None, WeaponId.Sword)
        };
        void Tick(float elapsed, float speed = 0) => director.Step(state with
        {
            Action = new(AttackKind.Melee, elapsed, 1, CharacterAnimator.Attack, WeaponId.Sword),
            LinearVelocity = new(speed, 0)
        }, default, World.TickSeconds);

        Tick(.1f);
        Assert.False(animator.Locomoting);
        Tick(.2f, .5f);
        Tick(.3f);
        Assert.True(animator.Locomoting);
        Assert.Equal(1, animator.ActionSequence);
        Assert.Equal(.3 * animator.Action!.Clip.Duration, animator.ActionTime, 6);
        var time = animator.ActionTime;
        director.AdvancePresentation(.05f);
        Assert.True(animator.Frame.PropSeconds > time);
        Assert.Equal(time, animator.ActionTime);
        Tick(.31f);
        Assert.Equal(1, animator.ActionSequence);
        Tick(0);
        Assert.Equal(2, animator.ActionSequence);
        Assert.False(animator.Locomoting);
        Assert.Equal(0, animator.PreviousActionTime);
        Assert.Equal(0, animator.ActionTime);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReactionInterruptsAnActionWithoutStartingItsRecovery(bool dead)
    {
        var director = new HeroDirector(new(Roster.Hero));
        var state = new PlayerState
        {
            Facing = 1, IsGrounded = true, HitPoints = 5, MaximumHitPoints = 5,
            Weapons = new(WeaponId.None, WeaponId.Sword),
            Action = new(AttackKind.Melee, .1f, .5f, CharacterAnimator.Attack, WeaponId.Sword)
        };
        director.Step(state, default, 0);
        Assert.NotNull(director.Animator.Action?.Recovery);
        if (dead) director.PlayDeath();
        else director.PlayHit();
        director.Step(state with { HitPoints = dead ? 0 : 4 }, default, 0);
        Assert.Null(director.Animator.Action);
        Assert.Equal(dead ? CharacterAnimator.Death : CharacterAnimator.Hit, director.Animator.Frame.Key);
        director.Step(state with { HitPoints = dead ? 0 : 4, Action = default }, default, .01f);
        director.AdvancePresentation(2);
        Assert.Equal(dead ? CharacterAnimator.Death : CharacterAnimator.Idle, director.Animator.Frame.Key);
        Assert.Null(director.Animator.Frame.Overlay);
    }

    [Fact]
    public void AZeroTimeFirstStepReportsTheStartingMarkerAndCueExactlyOncePerPlay()
    {
        var animator = new CharacterAnimator(Roster.Hero);
        var events = new List<CharacterEvent>();
        for (var play = 1; play <= 2; play++)
        {
            Assert.True(animator.TryStart(HeroCombat.Shoot));
            animator.Step(0, default, 1, CharacterAnimator.Idle, 0, false, events);
            var marker = Assert.Single(events, e => !e.IsCue && e.Name == "release");
            var cue = Assert.Single(events, e => e.IsCue && e.Name == CharacterAnimator.Launch);
            Assert.Equal(play, marker.Sequence);
            Assert.Equal(play, cue.Sequence);
            events.Clear();
            animator.Step(0, default, 1, CharacterAnimator.Idle, 0, false, events);
            animator.Step(World.TickSeconds, default, 1, CharacterAnimator.Idle, 0, false, events);
            Assert.Empty(events);
        }
    }

    [Fact]
    public void BufferedReplayAtTheSameTimeStartsANewPlayExactlyOnce()
    {
        var hero = Roster.Hero;
        var director = new HeroDirector(new(hero));
        var player = new AttackPlayback();
        var swing = new HeroCombat(hero, new(22, 56)).Profile(null, WeaponId.Sword);
        var state = new PlayerState
        {
            Facing = 1, IsGrounded = true, HitPoints = 5, MaximumHitPoints = 5,
            Weapons = new(WeaponId.None, WeaponId.Sword)
        };
        void Present() => director.Step(state with { Action = player.CaptureActionState() }, default, 0);

        director.Animator.FollowAction(hero.Action(HeroCombat.EnergyBlast)!, .5, null);
        Assert.True(player.TryStart(swing, 1));
        Present();
        Assert.Equal(1, director.Animator.ActionSequence);
        Assert.False(player.TryStart(swing, 1));
        Assert.True(player.Update(swing.Timing.Duration));
        Present();
        Present();
        Assert.Equal(2, director.Animator.ActionSequence);
        Assert.Equal(0, director.Animator.ActionTime);
    }

    [Fact]
    public void AiAndPlayerCanRunTheSameEquippedActionAtWeaponSpeed()
    {
        var hero = Roster.Hero;
        var swing = new HeroCombat(hero, new(22, 56)).Profile(null, WeaponId.Falchion, WeaponHand.Right);
        var ai = new CharacterAnimator(hero);
        var player = new AttackPlayback();
        var events = new List<CharacterEvent>();
        var hits = new List<HitWindow>();
        ai.Start(swing.Resolved);
        player.TryStart(swing, 1);
        var strike = swing.Timing.Seconds(swing.Timing.Action.Hits[0].Start);
        foreach (var dt in new[] { strike, 0, swing.Timing.Duration })
        {
            events.Clear();
            ai.Step(dt, default, 1, CharacterAnimator.Idle, 0, false, events);
            player.Update(dt);
            ai.ActiveHits(hits);
            Assert.Equal(player.OpenHits, hits);
            Assert.Equal(player.Events, events.Where(e => e.Action is not null));
            Assert.Equal(player.AttackId, ai.ActionSequence);
            Assert.Equal(!player.IsInProgress, ai.ActionComplete);
        }
        Assert.Equal(swing.Resolved.Colliders, ai.ActionStep.Resolved.Colliders);
    }

    [Fact]
    public void ADelayedObservationUsesTheActualDamageStepAtWeaponSpeed()
    {
        var hero = Roster.Hero;
        var director = new HeroDirector(new(hero));
        var player = new AttackPlayback();
        var swing = new HeroCombat(hero, new(22, 56)).Profile(null, WeaponId.Falchion);
        player.TryStart(swing, 1);
        var start = swing.Timing.Seconds(swing.Timing.Action.Hits[0].Start);
        player.Update(start / 2);
        player.Update(start / 2);
        Assert.NotNull(player.Hit);
        var state = new PlayerState
        {
            Facing = 1, IsGrounded = true, HitPoints = 5, MaximumHitPoints = 5,
            Weapons = new(WeaponId.None, WeaponId.Falchion), Action = player.CaptureActionState()
        };
        player.Update(swing.Timing.Duration);
        director.Step(state, default, 0);
        Assert.Same(swing.Timing.Action, director.Animator.Action);
        Assert.Equal(swing.Timing.Action.Hits[0].Start / 2, director.Animator.PreviousActionTime, 6);
        Assert.Equal(swing.Timing.Action.Hits[0].Start, director.Animator.ActionTime, 6);
        var hits = new List<HitWindow>();
        director.Animator.ActiveHits(hits);
        Assert.Same(swing.Timing.Action.Hits[0], Assert.Single(hits));
    }

    [Fact]
    public void PlayerAndAiBothReportATimeZeroLaunchOnceEvenWithRepeatedZeroSteps()
    {
        var hero = Roster.Hero;
        var action = hero.Action(HeroCombat.Shoot)!;
        var toss = new ThrowProfile(hero.Resolve(action), WeaponId.Bow, action.RequireCue(CharacterAnimator.Launch), default);
        var player = new AttackPlayback();
        var ai = new CharacterAnimator(hero);
        var events = new List<CharacterEvent>();
        for (var play = 1; play <= 2; play++)
        {
            Assert.True(player.TryStart(toss, 1));
            Assert.True(ai.TryStart(action.Name));
            foreach (var dt in new[] { 0, 0, World.TickSeconds, action.Clip.Duration })
            {
                player.Update(dt);
                ai.Step(dt, default, 1, CharacterAnimator.Idle, 0, false, events);
                Assert.Equal(events.Any(e => e.IsCue && e.Name == CharacterAnimator.Launch), player.Released is not null);
                Assert.Equal(ai.ActionComplete, !player.IsInProgress);
                events.Clear();
            }
        }
    }

    private static void AssertSamePose(CharacterPose expected, CharacterPose actual)
    {
        Assert.Equal(expected.Clock, actual.Clock);
        Assert.Equal(expected.Transform, actual.Transform);
        Assert.Equal(expected.Local.ToArray(), actual.Local.ToArray());
        Assert.Equal(expected.World.ToArray(), actual.World.ToArray());
        Assert.Equal(expected.Layers.ToArray(), actual.Layers.ToArray());
        Assert.Equal(expected.MountRotations.ToArray(), actual.MountRotations.ToArray());
    }
}
