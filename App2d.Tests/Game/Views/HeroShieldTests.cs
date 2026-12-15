using App2d.Animation;
using App2d.Cast.Skeletons;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Core.Tiles;
using App2d.Simulation.Level;
using App2d.Simulation.Player;
using App2d.Tests.Game.Simulation;
using App2d.Views.Hero;

namespace App2d.Tests.Game.Views;

public sealed class HeroShieldTests
{
    [Fact]
    public void SwordHitstopDelaysOnlyTheDrawnPoseWhileTheGuardUsesLiveAnimation()
    {
        using var world = new World(new(TestLevels.Body(), TestLevels.Map(), []));
        var arsenal = world.Arsenal;
        var director = arsenal.Director;
        using var view = new HeroView(new Scene2D(), director);
        arsenal.SetShieldInput(new PlayerCommand { RightWeaponHeld = true }, true);
        arsenal.UseWeapon(WeaponHand.Left, 1);
        arsenal.UpdateAfterPhysics(.06f, 1);
        director.PresentContact(new(new(999), App2d.Simulation.Combat.Faction.Enemy, default, false)
        {
            Contact = new(world.Player.Id, 1, default, new(1, 0), App2d.Simulation.Combat.ImpactKind.Sword)
        }, world.Player.Id);
        arsenal.UpdateAfterPhysics(.03f, 1);
        view.ApplyState(world.Player.CaptureState());
        Assert.Same(director.VisualPose, view.Pose);
        Assert.NotSame(director.Animator.Pose, view.Pose);
        Assert.True(director.VisualFrame.PropSeconds < director.Animator.Frame.PropSeconds);
        Assert.Equal(.09, director.Animator.Frame.PropSeconds, 5);
        var guard = WeaponCatalog.Get(WeaponId.ScavengedShell).Shield!.Value.Guard;
        var expected = CharacterCollider.OnMount(guard, PersonSkeleton.RightGrip).Place(director.Animator.Pose, director.Scale);
        Assert.Equal(expected, arsenal.ActiveGuard!.Pose);
        arsenal.UpdateAfterPhysics(Hitstop.Curve.Duration, 1);
        Assert.Same(director.Animator.Pose, director.VisualPose);
    }

    [Fact]
    public void DrawingPreservesTheFaceKeyedByTheShieldBash()
    {
        var combat = new HeroCombat(Roster.Hero, new(26, 72));
        var director = new HeroDirector(new(Roster.Hero), combat.WorldUnitsPerModelUnit);
        var animator = director.Animator;
        using var view = new HeroView(new Scene2D(), director);
        var state = new PlayerState
        {
            HitPoints = 5, MaximumHitPoints = 5, Facing = 1, IsGrounded = true,
            Weapons = WeaponLoadout.Starting,
            Action = new(AttackKind.Melee, .15f, .38f, HeroCombat.ShieldBash, WeaponId.ScavengedShell)
        };
        director.Step(state, combat.Feet(state.Position), World.TickSeconds);
        Assert.Equal("angry", animator.Pose.AttachmentState(PersonFace.Slot));
        view.ApplyState(state);
        view.Advance(.02f);
        Assert.Equal("angry", animator.Pose.AttachmentState(PersonFace.Slot));
    }

    [Fact]
    public void EquippedShieldUsesTheLivePoseThroughCelebrationAndRespawn()
    {
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        using var world = new World(new(Traversal.ForBody(new(26, 72)), map,
            [new(1, ThingKind.PlayerSpawn, "Start", true, new(100, 36))]));
        var director = world.Arsenal.Director;
        var animator = director.Animator;
        using var view = new HeroView(new Scene2D(), director);
        for (var i = 0; i < 10; i++) world.Step(default);
        view.ApplyState(world.Player.CaptureState());
        Assert.Same(animator.Pose, view.Pose);
        director.PlayCelebrate();
        director.AdvancePresentation(.05f);
        Assert.Equal(HeroMoves.Celebrate, animator.Frame.Key);
        var first = animator.Frame.Seconds;
        director.AdvancePresentation(.05f);
        Assert.True(animator.Frame.Seconds > first);

        Assert.True(world.Player.TakeDamage(world.Player.Health.Current, default));
        Assert.Equal(HeroMoves.Death, animator.Frame.Key);
        for (var i = 0; i < 10; i++) world.Step(default);
        Assert.True(animator.Frame.Seconds > 0);
        for (var i = 0; i < 600 && !world.Player.IsAlive; i++) world.Step(default);
        Assert.True(world.Player.IsAlive);
        Assert.NotEqual(HeroMoves.Death, animator.Frame.Key);
        Assert.Same(view.Pose, animator.Pose);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(true, -1)]
    [InlineData(false, 1)]
    [InlineData(false, -1)]
    public void RenderedShieldRimMatchesGuardAndBashAcrossHandActions(bool left, int facing)
    {
        var traversal = Traversal.ForBody(new(26, 72));
        var map = TestLevels.Map();
        map.Fill((_, y) => y == 19 ? TileKind2D.Solid : TileKind2D.Empty);
        using var world = new World(new(traversal, map, [new(1, ThingKind.PlayerSpawn, "Start", true, new(100, 36))]));
        var scene = new Scene2D();
        using var view = new HeroView(scene, world.Arsenal.Director);
        var visual = Assert.Single(scene.OfType<CharacterVisual2D>());
        var wardrobe = view.Wardrobe;
        // Starting loadout is (Left: Sword, Right: ScavengedShell); swap when testing the shield in the left hand.
        if (left) Assert.True(wardrobe.SwapEquipped(WardrobeSlot.LeftWeapon, WardrobeSlot.RightWeapon));
        world.Player.Face(facing);
        world.Arsenal.EquipWeapons(wardrobe.Weapons);

        var part = WeaponCatalog.Get(WeaponId.ScavengedShell).Part!;
        var colliders = part.EffectiveColliders();
        var guard = colliders.Single(c => c.Collision.Overlaps(CollisionMask.Guard));
        var bash = colliders.Single(c => c.Collision.Overlaps(CollisionMask.Attack));
        var guardMount = left ? PersonSkeleton.LeftGrip : PersonSkeleton.RightGrip;
        var holdShield = left ? new PlayerCommand { LeftWeaponHeld = true } : new PlayerCommand { RightWeaponHeld = true };
        var holdShieldAndSwingSword = new PlayerCommand { LeftWeaponHeld = true, RightWeaponHeld = true };

        // At rest (no button down), the 3D shield rests angled at the hero's side with no active guard collider.
        Step();
        Assert.Null(world.Arsenal.ActiveGuard);
        Assert.False(world.Player.CaptureState().IsGuarding);
        var restTilt = visual.Pose!.MountTilt(guardMount);
        Assert.InRange(left ? restTilt : MathF.PI - restTilt, 0.50f, 1.05f);
        var dome = -visual.Pose.MountFrame(guardMount).ZAxis;
        Assert.True(dome.X > 0);
        Assert.True(left ? dome.Z < 0 : dome.Z > 0);
        if (!left)
        {
            var restPosed = visual.Pose.Posed;
            var restRim = Assert.Single(visual.Drawn.OfType<MountedSolid>(), p => p.Name == guard.Name);
            var restCuirass = Assert.Single(visual.Drawn.OfType<MountedShape>(), p => p.Name == "plate-cuirass");
            var restGauntlet = Assert.Single(visual.Drawn.OfType<MountedShape>(), p => p.Mount == PersonSkeleton.RightHandArt && p.Name == "plate-gauntlet");
            var restRimLayer = restPosed.MountLayer(restRim.Mount) + restRim.Layer;
            // On the far arm at rest, the shield sits over the far hand holding it while tucked behind the torso.
            Assert.True(restRimLayer < restPosed.MountLayer(restGauntlet.Mount) + restGauntlet.Layer);
            Assert.True(restRimLayer > restPosed.MountLayer(restCuirass.Mount) + restCuirass.Layer);
        }
        for (var tick = 0; tick < 20; tick++) Step(new PlayerCommand { MoveX = facing });
        var fullRunSpeed = MathF.Abs(world.Player.Body.LinearVelocity.X);
        Assert.True(fullRunSpeed > 350f);
        for (var tick = 0; tick < 25; tick++) Step();

        // Pressing and holding the shield button shoves the shield out in a punch, then holds it out in front as a blocker.
        var liveBashTicks = 0;
        Step(holdShield);
        do
        {
            if (world.Arsenal.GetActiveAttackHitboxes().SingleOrDefault() is { } hitbox)
            {
                AssertRim(hitbox, bash, mustFaceFront: true);
                AssertRim(world.Arsenal.ActiveGuard!, guard, mustFaceFront: true);
                liveBashTicks++;
            }
            Step(holdShield);
        } while (world.Arsenal.IsMeleeAttackActive);
        Assert.True(liveBashTicks > 1);
        Assert.True(world.Player.CaptureState().IsGuarding);
        AssertRim(world.Arsenal.ActiveGuard!, guard, mustFaceFront: true);

        // Once the held-guard pose and history have warmed up, sampling allocates nothing.
        for (var tick = 0; tick < 160; tick++) Step(holdShield);
        var quiet = 0;
        for (var tick = 0; tick < 120; tick++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            Step(holdShield);
            if (before == GC.GetAllocatedBytesForCurrentThread()) quiet++;
        }
        Assert.True(quiet >= 102, $"Only {quiet} of 120 quiet shield ticks and frames allocated nothing.");

        // Holding guard slows movement and strafe-locks facing even while backpedaling away from an enemy.
        for (var tick = 0; tick < 25; tick++) Step(holdShield with { MoveX = -facing });
        var guardedSpeed = MathF.Abs(world.Player.Body.LinearVelocity.X);
        Assert.Equal(facing, (int)world.Player.Facing);
        Assert.InRange(guardedSpeed, 100f, fullRunSpeed * 0.55f);
        AssertRim(world.Arsenal.ActiveGuard!, guard, mustFaceFront: true);

        // Swinging the other hand's sword while holding guard keeps the shield raised in front.
        Step(holdShieldAndSwingSword);
        do
        {
            AssertRim(world.Arsenal.ActiveGuard!, guard, mustFaceFront: true);
            Step(holdShield);
        } while (world.Arsenal.IsMeleeAttackActive);

        // Chaining a second sword swing clears any active shield-pose hitstop from an earlier blow.
        world.Arsenal.Director.PresentContact(
            new(new(999), App2d.Simulation.Combat.Faction.Enemy, world.Player.Position, false)
            {
                Contact = new(world.Player.Id, 1, world.Player.Position, new(facing, 0), App2d.Simulation.Combat.ImpactKind.Sword)
            },
            world.Player.Id);
        Step(holdShieldAndSwingSword);
        Assert.Equal("player-sword-backhand", world.Arsenal.Director.Animator.Frame.PropClip.Name);
        do { Step(holdShield); } while (world.Arsenal.IsMeleeAttackActive);

        // Releasing the shield button immediately drops guard and returns the shield to rest.
        Step();
        Assert.Null(world.Arsenal.ActiveGuard);
        Assert.False(world.Player.CaptureState().IsGuarding);

        // A quick tap pushes out to bash and drops guard again once the push finishes.
        Step(holdShield);
        var tapBashTicks = 0;
        do
        {
            Step();
            if (world.Arsenal.GetActiveAttackHitboxes().SingleOrDefault() is { } hitbox)
            {
                AssertRim(hitbox, bash, mustFaceFront: true);
                tapBashTicks++;
            }
        } while (world.Arsenal.IsMeleeAttackActive);
        Assert.True(tapBashTicks > 1);
        Assert.Null(world.Arsenal.ActiveGuard);

        // Re-hold guard, then verify health depletion drops the cached guard immediately.
        Step(holdShield);
        do { Step(holdShield); } while (world.Arsenal.IsMeleeAttackActive);
        var raised = world.Arsenal.ActiveGuard!;
        Assert.NotNull(raised);
        if (left)
        {
            Assert.True(world.Player.TakeDamage(world.Player.Health.Current, default));
        }
        else
        {
            world.Player.Health.Damage(world.Player.Health.Current);
            world.Arsenal.UpdateAfterPhysics(0, facing);
        }
        Assert.False(raised.IsEnabled);
        Assert.Null(world.Arsenal.ActiveGuard);
        world.Arsenal.UpdateAfterPhysics(0, facing);
        Assert.Null(world.Arsenal.ActiveGuard);

        void Step(PlayerCommand command = default)
        {
            world.Step(command);
            view.ApplyState(world.Player.CaptureState());
            view.Advance(World.TickSeconds * .5f);
        }

        void AssertRim(Collider2D collider, ResolvedPartCollider local, bool mustFaceFront = false)
        {
            Assert.NotNull(collider);
            Assert.True(collider.IsEnabled);
            Assert.Same(local.Shape, collider.Shape);
            var shellPieces = visual.Drawn.OfType<MountedSolid>().Where(p => p.Mount == guardMount).ToArray();
            Assert.Equal(6, shellPieces.Length);
            var rim = Assert.Single(shellPieces, p => p.Name == guard.Name);
            Assert.InRange(visual.Pose!.MountTilt(guardMount), 1.10f, MathF.PI - 1.10f);
            Assert.True(visual.Pose.MountFrame(guardMount).ZAxis.X < 0);
            var posed = visual.Pose.Posed;
            var rimLayer = posed.MountLayer(rim.Mount) + rim.Layer;
            var handMount = left ? PersonSkeleton.LeftHandArt : PersonSkeleton.RightHandArt;
            var gauntlet = Assert.Single(visual.Drawn.OfType<MountedShape>(), p => p.Mount == handMount && p.Name == "plate-gauntlet");
            var cuirass = Assert.Single(visual.Drawn.OfType<MountedShape>(), p => p.Name == "plate-cuirass");
            var leftCuisse = Assert.Single(visual.Drawn.OfType<MountedShape>(), p => p.Mount == PersonSkeleton.LeftThighArt && p.Name == "plate-cuisse");
            var leftGreave = Assert.Single(visual.Drawn.OfType<MountedShape>(), p => p.Mount == PersonSkeleton.LeftShinArt && p.Name == "plate-greave");
            // Smaller layer values draw closer to the camera: while guarding or bashing, the shield sits over its holding arm, torso, and both legs.
            Assert.True(rimLayer < posed.MountLayer(gauntlet.Mount) + gauntlet.Layer);
            Assert.True(rimLayer < posed.MountLayer(cuirass.Mount) + cuirass.Layer);
            Assert.True(rimLayer < posed.MountLayer(leftCuisse.Mount) + leftCuisse.Layer);
            Assert.True(rimLayer < posed.MountLayer(leftGreave.Mount) + leftGreave.Layer);
            if (mustFaceFront)
            {
                Assert.True((collider.Position.X - world.Player.Position.X) * facing > 0);
            }
            var frame = visual.Pose.MountFrame(rim.Mount);
            var localOffset = new Vector3f(local.Offset, 0);
            var projected = new List<Vector2f>();
            foreach (var piece in shellPieces)
            {
                foreach (var vertex in piece.Solid.Vertices)
                {
                    var model = frame.TransformPoint(vertex + localOffset).XY;
                    projected.Add(visual.LocalToWorld.TransformPoint(model));
                }
            }
            var renderedBounds = Rect2f.FromPoints(projected);
            var hitPoints = new List<Vector2f>();
            foreach (var child in Assert.IsType<CompositeShape2D>(collider.Shape).Parts)
            {
                var triangle = Assert.IsType<Triangle2D>(child);
                hitPoints.Add(collider.Pose.TransformPoint(triangle.A));
                hitPoints.Add(collider.Pose.TransformPoint(triangle.B));
                hitPoints.Add(collider.Pose.TransformPoint(triangle.C));
            }
            var hitBounds = Rect2f.FromPoints(hitPoints);
            Assert.InRange(MathF.Abs(renderedBounds.Min.X - hitBounds.Min.X), 0f, 2.5f);
            Assert.InRange(MathF.Abs(renderedBounds.Max.X - hitBounds.Max.X), 0f, 2.5f);
            Assert.InRange(MathF.Abs(renderedBounds.Min.Y - hitBounds.Min.Y), 0f, 2.5f);
            Assert.InRange(MathF.Abs(renderedBounds.Max.Y - hitBounds.Max.Y), 0f, 2.5f);
        }
    }
}
