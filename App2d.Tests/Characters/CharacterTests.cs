using App2d.Animation;
using App2d.Cast.Clips;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Cast.Skeletons;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Objects;
using App2d.Core.Rendering;
using App2d.Simulation.Enemies;
using App2d.Simulation.Player;
using App2d.Views.Hero;
using App2d.Core.Kinematics;

namespace App2d.Tests.Characters;

/// <summary>The game's cast and the character code it runs on: posing, drawing, colliders, the animator and joined skeletons.</summary>
public sealed class CharacterTests
{
    private static IEnumerable<Combatant> Cast() => Roster.Enemies.Select(e => e.Character).Prepend(Roster.Hero);

    [Fact]
    public void EveryCharacterPosesAndPaintsThroughEveryClipItPlays()
    {
        foreach (var character in Cast())
        {
            var clips = character.Roles.Values.Concat(character.Actions.Select(a => a.Clip)).Concat(character.Actions.Select(a => a.Recovery).OfType<Core.Animation.SkeletonClip2D>()).Distinct();
            foreach (var clip in clips)
            {
                for (var step = 0; step <= 4; step++)
                {
                    var pose = CharacterPose.Sample(character.Skeleton, clip, clip.Duration * step / 4);
                    Assert.All(pose.World.ToArray(), joint => Assert.True(float.IsFinite(joint.Translation.X) && float.IsFinite(joint.Translation.Y) && float.IsFinite(joint.Rotation), $"{character.Name}, {clip.Name}"));
                    var mesh = new LayeredMesh();
                    AttachmentPainter.Paint(mesh, pose.Posed, character.Drawn(pose));
                    Assert.True(mesh.Count > 0, $"{character.Name}, {clip.Name} drew nothing.");
                }
            }
            Assert.True(character.Height > .3f, $"{character.Name} has no height.");
        }
    }

    [Fact]
    public void TheHeroStartsInPlateAndEachPieceCanReturnToInventory()
    {
        var moves = new HeroMoves(Roster.Hero);
        var wardrobe = new Wardrobe(moves);
        var idle = moves[HeroMoves.Idle];
        var pose = CharacterPose.Sample(moves.Skeleton, idle, .5).SetAttachmentState(PersonFace.Slot, "relaxed");
        pose.Clock = .5;
        var iconPose = CharacterPose.Rest(Wardrobe.IconSkeleton);
        var dressed = new List<Attachment>();
        wardrobe.Dress(dressed, pose, idle, .5f, WeaponId.None);
        var mesh = new LayeredMesh();

        foreach (var slot in Enum.GetValues<WardrobeSlot>())
        {
            if (slot is WardrobeSlot.Robe or WardrobeSlot.Cape)
            {
                Assert.Null(wardrobe.Equipped(slot));
                continue;
            }
            var item = Assert.IsType<WardrobeItem>(wardrobe.Equipped(slot));
            var expectedAtIdle = item.Weapon is { } weapon && WeaponCatalog.Get(weapon.Kind).Style == SwingStyle.Shield
                ? (slot == WardrobeSlot.LeftWeapon ? weapon.LeftHand : weapon.RightHandAtSide).Pieces
                : item.Worn;
            Assert.All(expectedAtIdle, piece => Assert.Contains(piece, dressed));

            mesh.Clear();
            AttachmentPainter.Paint(mesh, iconPose.Posed, item.Icon);
            Assert.True(mesh.Count > 0, $"{item.Name} has no icon geometry.");
            mesh.Clear();
            AttachmentPainter.Paint(mesh, pose.Posed, expectedAtIdle);
            Assert.True(mesh.Count > 0, $"{item.Name} has no worn geometry.");

            Assert.True(wardrobe.Unequip(slot));
            var bareSlot = new List<Attachment>();
            wardrobe.Dress(bareSlot, pose, idle, .5f, WeaponId.None);
            Assert.All(expectedAtIdle, piece => Assert.DoesNotContain(piece, bareSlot));
            if (slot == WardrobeSlot.Head)
            {
                var head = moves.Hero.Worn.Where(item => item.Mount == PersonSkeleton.HeadArt).SelectMany(item => item.Pieces);
                Assert.All(head, piece =>
                {
                    Assert.DoesNotContain(piece, dressed);
                    Assert.Contains(piece, bareSlot);
                });
            }

            var cell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i] == item);
            Assert.True(wardrobe.Equip(cell, slot));
            Assert.Same(item, wardrobe.Equipped(slot));
            Assert.Null(wardrobe.Inventory[cell]);
        }

        var steelGreaves = wardrobe.Equipped(WardrobeSlot.Shins);
        var copperCell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i]?.Id == "copper-greaves");
        Assert.True(wardrobe.Equip(copperCell, WardrobeSlot.Shins));
        Assert.Equal("copper-greaves", wardrobe.Equipped(WardrobeSlot.Shins)?.Id);
        Assert.Same(steelGreaves, wardrobe.Inventory[copperCell]);
    }

    [Fact]
    public void WizardClothingLayersOverPlateAndTheCapeRespondsToAirflow()
    {
        var moves = new HeroMoves(Roster.Hero);
        var wardrobe = new Wardrobe(moves);
        var helmet = wardrobe.Equipped(WardrobeSlot.Head);
        var plate = wardrobe.Equipped(WardrobeSlot.Torso);
        var idle = moves[HeroMoves.Idle];
        var pose = CharacterPose.Sample(moves.Skeleton, idle, .5).SetAttachmentState(PersonFace.Slot, PersonFace.Default);
        var iconPose = CharacterPose.Rest(Wardrobe.IconSkeleton);
        var mesh = new LayeredMesh();
        var drawn = new List<Attachment>();

        foreach (var id in new[] { "wizard-hat", "wizard-robe", "cape" })
        {
            var cell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i]?.Id == id);
            var item = Assert.IsType<WardrobeItem>(wardrobe.Inventory[cell]);
            Assert.False(wardrobe.Equip(cell, WardrobeSlot.Torso));
            Assert.True(wardrobe.Equip(cell));
            Assert.Same(item, wardrobe.Equipped(item.Slot));
            mesh.Clear();
            AttachmentPainter.Paint(mesh, iconPose.Posed, item.Icon);
            Assert.True(mesh.Max.Z - mesh.Min.Z > .05f, $"{item.Name} icon needs real depth.");
        }
        Assert.Contains(helmet, wardrobe.Inventory);
        Assert.Same(plate, wardrobe.Equipped(WardrobeSlot.Torso));

        wardrobe.Dress(drawn, pose, idle, .5f, WeaponId.None);
        Assert.All(helmet!.Worn, piece => Assert.DoesNotContain(piece, drawn));
        Assert.All(plate!.Worn, piece => Assert.Contains(piece, drawn));
        Assert.Contains(drawn.OfType<MountedSolid>(), piece => piece.Name == "hat-brim");
        Assert.Contains(drawn.OfType<MountedSolid>(), piece => piece.Name == "robe-skirt" && piece.Deform is not null);
        Assert.Contains(drawn.OfType<MountedAttachment>(), piece => piece.Mount == PersonSkeleton.HeadArt && piece.Name == "face/left-pupil");

        mesh.Clear();
        Assert.Single(drawn, piece => piece.Name == "cape-cloth").Paint(mesh, pose.Posed, .5f);
        var idleHem = mesh.Min;
        wardrobe.Dress(drawn, pose, idle, .5f, WeaponId.None, new(1, 0));
        mesh.Clear();
        Assert.Single(drawn, piece => piece.Name == "cape-cloth").Paint(mesh, pose.Posed, .5f);
        Assert.True(mesh.Min.X < idleHem.X - .3f && mesh.Min.Y > idleHem.Y + .3f);

        Assert.True(wardrobe.Unequip(WardrobeSlot.Robe));
        Assert.True(wardrobe.Unequip(WardrobeSlot.Cape));
        var helmetCell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i] == helmet);
        Assert.True(wardrobe.Equip(helmetCell));
        wardrobe.Dress(drawn, pose, idle, .5f, WeaponId.None);
        Assert.DoesNotContain(drawn, piece => piece.Name is "cape-cloth" or "robe-skirt" or "hat-brim");
        Assert.Same(helmet, wardrobe.Equipped(WardrobeSlot.Head));
        Assert.Same(plate, wardrobe.Equipped(WardrobeSlot.Torso));
    }

    [Fact]
    public void WeaponSlotsSwapAndFillWithoutDuplicatingAnItem()
    {
        var wardrobe = new Wardrobe(new(Roster.Hero));
        Assert.Equal(WeaponLoadout.Starting, wardrobe.Weapons);
        Assert.True(wardrobe.SwapEquipped(WardrobeSlot.LeftWeapon, WardrobeSlot.RightWeapon));
        Assert.Equal(new(WeaponId.ScavengedShell, WeaponId.Sword), wardrobe.Weapons);
        Assert.True(wardrobe.Unequip(WardrobeSlot.RightWeapon));
        var spear = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), cell => wardrobe.Inventory[cell]?.Id == "spear");
        Assert.True(wardrobe.Equip(spear));
        Assert.Equal(new(WeaponId.ScavengedShell, WeaponId.Spear), wardrobe.Weapons);
        Assert.False(wardrobe.SwapEquipped(WardrobeSlot.RightWeapon, WardrobeSlot.Head));
        var carried = wardrobe.Inventory.Concat(Enum.GetValues<WardrobeSlot>().Select(wardrobe.Equipped)).OfType<WardrobeItem>();
        Assert.Equal(wardrobe.Items.OrderBy(i => i.Id), carried.OrderBy(i => i.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DrawingTheBowKeepsTheShieldInTheOtherHand(bool shieldOnLeft)
    {
        var moves = new HeroMoves(Roster.Hero);
        var wardrobe = new Wardrobe(moves);
        if (shieldOnLeft) Assert.True(wardrobe.SwapEquipped(WardrobeSlot.LeftWeapon, WardrobeSlot.RightWeapon));
        var shieldSlot = shieldOnLeft ? WardrobeSlot.LeftWeapon : WardrobeSlot.RightWeapon;
        var bowSlot = shieldOnLeft ? WardrobeSlot.RightWeapon : WardrobeSlot.LeftWeapon;
        var sword = wardrobe.Equipped(bowSlot);
        var shieldItem = Assert.IsType<WardrobeItem>(wardrobe.Equipped(shieldSlot));
        var bowCell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i]?.Id == "bow");

        Assert.True(wardrobe.Equip(bowCell, bowSlot));
        Assert.Same(sword, wardrobe.Inventory[bowCell]);
        Assert.Same(shieldItem, wardrobe.Equipped(shieldSlot));
        var shield = Assert.IsType<WeaponArt>(wardrobe.Equipped(shieldSlot)?.Weapon);
        var clip = moves[HeroMoves.BowDraw];
        var drawn = new List<Attachment>();
        for (var stage = 0; stage <= 8; stage++)
        {
            var time = clip.Duration * stage / 8;
            var pose = CharacterPose.Sample(moves.Skeleton, clip, time);
            wardrobe.Dress(drawn, pose, clip, time, WeaponId.Bow);
            var arrow = Assert.IsType<MountedPath>(Assert.Single(drawn, piece => piece.Name == "bow/nocked-arrow"));
            Assert.Equal(shieldOnLeft ? PersonSkeleton.BowHand : PersonSkeleton.LeftWeaponHand, arrow.Mount);
            Assert.Equal(-.17f - .42f * stage / 8, arrow.Points[0].X, 5);
            Assert.Single(drawn, piece => piece.Name == "quiver/body");
        }
        Assert.All((shieldOnLeft ? shield.LeftHand : shield.RightHandAtSide).Pieces, piece => Assert.Contains(piece, drawn));
        var shot = moves[HeroMoves.BowShot];
        wardrobe.Dress(drawn, CharacterPose.Sample(moves.Skeleton, shot, 0), shot, 0, WeaponId.Bow);
        Assert.DoesNotContain(drawn, piece => piece.Name == "bow/nocked-arrow");
        Assert.Single(drawn, piece => piece.Name == "bow/string");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheRockBagIsWornWhileEquippedAndARockIsInTheHandOnlyFromTheBagToTheThrow(bool leftHand)
    {
        var slot = leftHand ? WardrobeSlot.LeftWeapon : WardrobeSlot.RightWeapon;
        var moves = new HeroMoves(Roster.Hero);
        var wardrobe = new Wardrobe(moves);
        var cell = Assert.Single(Enumerable.Range(0, wardrobe.Inventory.Count), i => wardrobe.Inventory[i]?.Id == "rock-bag");
        var item = Assert.IsType<WardrobeItem>(wardrobe.Inventory[cell]);
        var art = Assert.IsType<WeaponArt>(item.Weapon);
        var bag = item.Worn;
        var rock = Assert.Single((slot == WardrobeSlot.LeftWeapon ? art.LeftHand : art.RightHand).Pieces);
        Assert.Equal(["rock-thrower-bag/pouch", "rock-thrower-bag/strap"], bag.Select(piece => piece.Name));
        Assert.Equal(bag.Select(piece => piece.Name), item.Icon.Select(piece => piece.Name));
        Assert.Equal("throwing-rock", rock.Name);

        var idle = moves[HeroMoves.Idle];
        var toss = moves.Action(HeroCombat.Throw).Clip;
        var drawn = new List<Attachment>();
        wardrobe.Dress(drawn, CharacterPose.Sample(moves.Skeleton, idle, .5), idle, .5f, WeaponId.None);
        Assert.All(bag, piece => Assert.DoesNotContain(piece, drawn));

        Assert.True(wardrobe.Equip(cell, slot));
        bool RockInHand(Core.Animation.SkeletonClip2D clip, float seconds, WeaponId gear)
        {
            wardrobe.Dress(drawn, CharacterPose.Sample(moves.Skeleton, clip, seconds), clip, seconds, gear);
            Assert.All(bag, piece => Assert.Contains(piece, drawn));
            return drawn.Contains(rock);
        }
        Assert.False(RockInHand(idle, .5f, WeaponId.None));
        var enemy = Roster.RockThrower.Character;
        var attack = enemy.Action(CharacterAnimator.Attack)!;
        Assert.Same(toss, attack.Clip);
        var grab = toss.Marker("grab")!.Value;
        var release = toss.Marker("release")!.Value;
        Assert.Equal(release, attack.Cue(CharacterAnimator.Launch)!.Seconds);
        foreach (var seconds in new[] { 0, MathF.BitDecrement(grab), grab, toss.Marker("aim")!.Value, MathF.BitDecrement(release), release })
        {
            var held = seconds >= grab && seconds < release;
            Assert.Equal(held, RockInHand(toss, seconds, WeaponId.RockBag));
            var pose = CharacterPose.Sample(enemy.Skeleton, attack.Clip, seconds);
            Assert.Equal(held, enemy.Drawn(pose).Any(piece => piece.Name == rock.Name));
        }
        var idlePose = CharacterPose.Sample(enemy.Skeleton, enemy.Clip(CharacterAnimator.Idle)!, 0);
        Assert.DoesNotContain(enemy.Drawn(idlePose), piece => piece.Name == rock.Name);
    }

    [Theory]
    [InlineData("sword", "sheath/mesh-1", false)]
    [InlineData("bow", "quiver/body", false)]
    [InlineData("rock-bag", "rock-thrower-bag/pouch", true)]
    [InlineData("throwing-spears", "spear-quiver/body", true)]
    public void WhatAWeaponComesWithIsWornInHandAndPutAwayAndHidesTheWeaponOnlyWhenItSays(string weaponKey, string comesWith, bool hides)
    {
        var wardrobe = new Wardrobe(new HeroMoves(Roster.Hero));
        var item = Assert.Single(wardrobe.Items, entry => entry.Id == weaponKey);
        var art = Assert.IsType<WeaponArt>(item.Weapon);
        var weapon = WeaponCatalog.Get(weaponKey);
        var own = weapon.Art(0).Select(piece => piece.Name).ToHashSet();
        bool Carried(IEnumerable<Attachment> pieces) => pieces.Any(piece => piece.Name == comesWith);
        bool Weapon(IEnumerable<Attachment> pieces) => pieces.Any(piece => own.Contains(piece.Name));

        // In either hand the weapon is drawn and what it comes with stays on.
        Assert.True(Carried(art.Carrier));
        Assert.All(new[] { art.RightHand, art.LeftHand }, held => Assert.True(Weapon(held.Pieces)));
        // Put away, from the side and from behind, what it comes with is there, and the weapon unless that hides it.
        Assert.All(new[] { item.Worn, art.StowedFromBehind }, put => Assert.Equal((true, !hides), (Carried(put), Weapon(put))));
        // The icon is what is seen of it put away.
        Assert.Equal((hides, !hides), (Carried(item.Icon), Weapon(item.Icon)));
        // A sheath rides where the weapon is put away; the others have their own place on the body.
        var worn = weapon.Carrier!.Value;
        Assert.All(worn.Part.Bind(worn.Mount ?? PersonSkeleton.Back), piece => Assert.Contains(piece, item.Worn));
    }

    [Fact]
    public void CollidersTurnRoundWithTheCharacter()
    {
        foreach (var character in Cast())
        {
            var pose = CharacterPose.Sample(character.Skeleton, character.Clip(CharacterAnimator.Idle)!, .2);
            var position = new Vector2f(4, 1);
            foreach (var collider in character.AllColliders)
            {
                var (right, left) = (collider.Place(pose.At(position, false), 10), collider.Place(pose.At(position, true), 10));
                // Facing the other way, a collider is the same distance from the feet on the other side, and flipped.
                Assert.Equal(right.Translation.X - position.X * 10, -(left.Translation.X - position.X * 10), 3);
                Assert.Equal(right.Translation.Y, left.Translation.Y, 3);
                Assert.NotEqual(right.IsMirrored, left.IsMirrored);
            }
        }
    }

    [Fact]
    public void AnAttackReportsEachCueOnceAndOpensItsHitBetweenItsMarkers()
    {
        var character = Roster.ClubCaveman.Character;
        var animator = new CharacterAnimator(character);
        Assert.True(animator.TryStart(CharacterAnimator.Attack));
        Assert.False(animator.TryStart("no-such-action"));
        var attack = animator.Action!;
        var hit = attack.Hits.Single();
        var events = new List<CharacterEvent>();
        var cues = new List<string>();
        var hits = new List<HitWindow>();
        var open = 0;
        while (!animator.ActionComplete)
        {
            events.Clear();
            animator.Step(1 / 120f, Vector2f.Zero, 1, CharacterAnimator.Idle, 0, false, events);
            cues.AddRange(events.Where(e => e.IsCue).Select(e => e.Name));
            animator.ActiveHits(hits);
            if (hits.Count > 0)
            {
                open++;
                Assert.True(animator.ActionTime >= hit.Start && animator.PreviousActionTime < hit.Finish);
            }
        }
        Assert.Equal(attack.Cues.OrderBy(c => c.Seconds).Select(c => c.Name), cues);
        Assert.InRange(open, (int)((hit.Finish - hit.Start) * 120) - 1, (int)((hit.Finish - hit.Start) * 120) + 2);
        animator.EndAction();
        Assert.Null(animator.Action);
    }

    [Fact]
    public void APlantedFootStaysWhereItLandedWhileTheBodyMoves()
    {
        var skeleton = PersonSkeleton.Skeleton;
        var walk = PersonClips.PersonWalk;
        var contact = walk.Contacts[0];
        var time = (contact.Start + contact.Finish) / 2;
        var foot = (int)skeleton.Limbs[(int)contact.Limb].End;
        var planted = new PlantedLimbs();
        var first = planted.Sample(CharacterPose.Rest(skeleton), walk, time, true, Vector2f.Zero, false);
        var moved = planted.Sample(CharacterPose.Rest(skeleton), walk, time, true, new(.08f, 0), false);
        var free = CharacterPose.Sample(skeleton, walk, time, true).At(new(.08f, 0), false);

        Vector2f Foot(CharacterPose pose) => pose.Place(pose.World[foot].Translation);
        Assert.True(Vector2f.Distance(Foot(first), Foot(moved)) < 1e-3f, $"The planted foot moved from {Foot(first)} to {Foot(moved)}.");
        Assert.True(Vector2f.Distance(Foot(first), Foot(free)) > .05f);
        planted.Clear();
        Assert.True(Vector2f.Distance(Foot(planted.Sample(CharacterPose.Rest(skeleton), walk, time, true, new(.08f, 0), false)), Foot(free)) < 1e-4f);
    }

    [Fact]
    public void TheCentaurIsTheQuadrupedWithoutItsHeadAndThePersonFromTheWaistUp()
    {
        var graft = Centaur.Graft;
        Assert.Equal(JointId.None, graft.Host[QuadrupedSkeleton.Head]);
        Assert.Equal(JointId.None, graft.Guest[PersonSkeleton.LeftFoot]);
        Assert.Equal(graft.Host[QuadrupedSkeleton.Body], Centaur.Skeleton.Joints[(int)graft.Guest[PersonSkeleton.Hips]].Parent);
        // Four legs under it and two arms on top; the person's legs went with its hips.
        Assert.Equal(6, Centaur.Skeleton.Limbs.Length);
        Assert.DoesNotContain(Centaur.Body, piece => piece.Name is "left-leg" or "right-foot");
        Assert.Contains(Centaur.Body, piece => piece.Name == "left-arm");

        var horse = Centaur.Horse(QuadrupedClips.QuadrupedWalk);
        var pose = CharacterPose.Sample(Centaur.Skeleton, horse, .3f,
            overlays: [new(Centaur.Person(EnemyClips.HammerSlam), .9f, Centaur.Rider)]);
        var chest = (int)graft.Guest[PersonSkeleton.Chest];
        var slam = pose.Local[chest];
        pose.Resample(horse, .3f, overlays: [new(Centaur.Person(PersonClips.PersonIdle), 0, Centaur.Rider)]);
        Assert.NotEqual(slam, pose.Local[chest]);
    }

    [Fact]
    public void MountedPlacementMovesSharedGeometryMarkingsAndTraceTogether()
    {
        var outline = Triangle2D.Create(new(0, 0), new(4, 0), new(0, 4));
        var marking = Triangle2D.Create(new(1, 1), new(2, 1), new(1, 2));
        var artwork = new PartShape("patch", outline, new() { Fill = "#0000ff" })
        {
            Effects = [new ClippedMarkingsEffect([new("#ff0000", marking)])]
        };
        var part = new CharacterPart("shirt", [artwork]);
        var bound = Assert.IsType<MountedShape>(Assert.Single(part.Bind(0)));
        var flipped = Assert.IsType<MountedShape>(Assert.Single(part.Bind(0, localTransform: Similarity2D.FlipX)));
        var rotated = flipped.Transformed(Similarity2D.FromRotation(MathF.PI / 2).Translated(new(3, 4)));
        var placed = Assert.IsType<MountedShape>(rotated.Renumbered(new([], [], [(MountId)1]), 2));
        Assert.Equal((MountId)1, placed.Mount);
        Assert.Equal(Similarity2D.Identity, bound.LocalTransform);
        Assert.Same(outline, placed.Shape);
        Assert.Same(artwork.Material, placed.Material);
        Assert.True(artwork.Effects == placed.Effects);

        var skeleton = new Skeleton2D(new Joint2D("body", Skeleton2D.NoParent, default))
        {
            Mounts = [Mount2D.On("origin", 0), Mount2D.On("shoulder", 0, new(new(12, -8), MathF.PI / 2))]
        };
        var pose = CharacterPose.Rest(skeleton);
        var mesh = new LayeredMesh();
        placed.Paint(mesh, pose.Posed);
        var vertices = mesh.Vertices.ToArray();
        // Flip X, turn a quarter turn, offset, double for the graft, then turn and offset at the shoulder.
        static Vector2f Expected(Vector2f p) => new(4 + 2 * p.X, -2 - 2 * p.Y);
        List<Vector2f> traced = [];
        placed.Trace(skeleton, pose.World, traced);
        foreach (var point in new[] { outline.A, outline.B, outline.C })
        {
            Assert.Contains(traced, p => Vector2f.Distance(p, Expected(point)) < .00001f);
            Assert.Contains(vertices, v => v.Color == Color4b.Blue && Vector2f.Distance(v.Position.XY, Expected(point)) < .00001f);
        }
        foreach (var point in new[] { marking.A, marking.B, marking.C })
            Assert.Contains(vertices, v => v.Color == Color4b.Red && Vector2f.Distance(v.Position.XY, Expected(point)) < .00001f);
    }

    [Fact]
    public void ExtrudedBindingsReuseTheSolidAndScaleItsDepthBeforeTheMountTilts()
    {
        var shape = Triangle2D.Create(new(0, 0), new(3, 0), new(1, 2));
        var artwork = new PartShape("plate", shape, new() { Fill = "#ffffff" }) { Thickness = .5f };
        var part = new CharacterPart("armor", [artwork]);
        var plain = Assert.IsType<MountedShape>(Assert.Single(part.Bind(0)));
        var placed = Assert.IsType<MountedShape>(plain.Transformed(Similarity2D.FlipX)
            .Transformed(Similarity2D.FromScale(3).Translated(new(1, 2))));
        var solid = Assert.IsType<Core.Geometry.Meshes.IndexedMesh3D>(artwork.ExtrudedSolid);
        Assert.Same(solid, plain.ExtrudedSolid);
        Assert.Same(solid, placed.ExtrudedSolid);

        var skeleton = new Skeleton2D(new Joint2D("arm", Skeleton2D.NoParent, new(new(3, 4)))) { Mounts = [Mount2D.On("armor", 0)] };
        var posed = new PosedSkeleton2D(skeleton, CharacterPose.Rest(skeleton).World,
            mountRotations: [Frame3D.Rotation(new(MathF.PI / 2, 0, 0))]);
        var mesh = new LayeredMesh();
        placed.Paint(mesh, posed);
        var vertices = mesh.Vertices.ToArray();
        foreach (var point in solid.Vertices)
        {
            // Tipping local Y and Z around the arm's X axis brings the plate's thickness into screen Y.
            var expected = new Vector3f(4 - 3 * point.X, 4 - 3 * point.Z, 2 + 3 * point.Y);
            Assert.Contains(vertices, v => Vector3f.Distance(v.Position, expected) < .00001f);
        }

        // Build the same reflected prism from its actual mount-local outline. Its faces wind outward again.
        Vector2f[] bakedOutline = [new(1, 2), new(-8, 2), new(-2, 8)];
        var baked = new MountedSolid("plate", 0, MeshGenerators3D.Extrude(bakedOutline, 1.5f), artwork.Material);
        var reference = new LayeredMesh();
        baked.Paint(reference, posed);
        Assert.Equal(reference.Count, vertices.Length);
        foreach (var vertex in reference.Vertices)
            Assert.Contains(vertices, v => v.Color == vertex.Color && Vector3f.Distance(v.Position, vertex.Position) < .00001f);
    }

    [Fact]
    public void ResizingAMountedEllipseUpdatesItsExtrudedMesh()
    {
        var piece = new MountedShape("eye", 0, Ellipse2D.Create(new(3, 2)), new() { Fill = "#ffffff" }) { Thickness = .5f };
        var original = Assert.IsType<Core.Geometry.Meshes.IndexedMesh3D>(piece.ExtrudedSolid);
        var track = AttachmentTrack.ModifyShape<Ellipse2D>(piece.Name, (ellipse, time) => ellipse.ScaleRadii(new(1, time)));

        Assert.Same(piece, track.Sample(piece, 1));
        var resized = Assert.IsType<MountedShape>(track.Sample(piece, .5f));
        var solid = Assert.IsType<Core.Geometry.Meshes.IndexedMesh3D>(resized.ExtrudedSolid);
        Assert.Equal(2f, original.Vertices.Max(vertex => vertex.Y), 4);
        Assert.Equal(1f, solid.Vertices.Max(vertex => vertex.Y), 4);
        Assert.Equal(3f, solid.Vertices.Max(vertex => vertex.X), 4);
    }

    [Fact]
    public void FlippingAPieceTwiceGivesItBack()
    {
        var pose = CharacterPose.Rest(PersonSkeleton.Skeleton);
        const MountId mount = PersonSkeleton.LeftShinArt;
        System.Collections.Immutable.ImmutableArray<Attachment>[] things =
        [
            PersonWardrobe.Boot(mount), PersonWardrobe.Sandal(mount), PersonWardrobe.GloveSteel(mount), PersonWardrobe.CopperGreaves(mount), PersonWardrobe.Sword(mount),
            PersonWardrobe.Bow(mount), PersonWardrobe.Sheath(mount), PersonWardrobe.ScavengedShell(mount), PersonWardrobe.CavemanBeard(mount, PersonWardrobe.HairRusset, large: true),
            PersonWardrobe.WildHair(mount, PersonWardrobe.HairBrown), PersonWardrobe.HideWrap(mount, PersonWardrobe.HideOchre, wide: true),
        ];
        foreach (var pieces in things)
        {
            LayeredMesh twice = new(), plain = new();
            AttachmentPainter.Paint(plain, pose.Posed, pieces);
            AttachmentPainter.Paint(twice, pose.Posed, [.. pieces.Cast<MountedAttachment>()
                .Select(p => p.Transformed(Similarity2D.FlipX).Transformed(Similarity2D.FlipX))]);
            Assert.Equal(plain.Vertices.ToArray(), twice.Vertices.ToArray());
        }
    }

    [Fact]
    public void AttachmentTracksReadTheOriginalPiecesAndAgreeWithTheDrawList()
    {
        var pupil = Ellipse2D.Create(Vector2f.One);
        var eye = new MountedShape("eye", PersonSkeleton.HeadArt, pupil, new() { Fill = "#ffffff" });
        var closed = eye with { Name = "closed" };
        var blink = new AttachmentAnimation(1,
        [
            AttachmentTrack.Replace("eye", closed),
            AttachmentTrack.Replace("closed", null)
        ]);
        var states = System.Collections.Immutable.ImmutableDictionary<string, AttachmentState>.Empty
            .Add("blink", new([eye], blink))
            .Add("hidden", new([eye], new(1, [AttachmentTrack.ModifyShape<Ellipse2D>("eye", (_, _) => null)])));
        var animation = new AnimatedAttachment("blink", states);
        var character = new Character
        {
            Name = "test", Skeleton = PersonSkeleton.Skeleton, Roles = Roster.Hero.Roles,
            Worn = [new Worn("face", PersonSkeleton.HeadArt, [eye]) { Animation = animation }]
        };
        var pose = CharacterPose.Rest(character.Skeleton);
        Assert.Same(closed, Assert.Single(animation.Sample("blink", 0)));
        foreach (var state in new[] { "blink", "hidden", "unknown", "" })
        {
            pose.SetAttachmentState("face", state);
            Assert.Equal(animation.Sample(state, 0).ToArray(), character.Drawn(pose).ToArray());
        }
    }

    [Fact]
    public void TheFaceReusesItsBaseGeometryAndHidesFromBehindLikeOtherWornItems()
    {
        foreach (var character in Cast().Where(c => c.HasAttachmentState(PersonFace.Slot, "relaxed")))
        {
            var face = character.Worn.Single(item => item.Name == PersonFace.Slot);
            var animation = face.Animation!;
            foreach (var (state, look) in animation.States)
            {
                Assert.True(look.Pieces == animation.Sample(state, 1.25));
                Assert.True(look.Pieces == animation.Sample(state, 2.5));
            }
            Assert.Equal(3, animation.Sample("relaxed", 1).Length);
            Assert.Single(animation.Sample("relaxed", 3.62));
            Assert.Equal(3, animation.Sample("happy", 3.62).Length);
            Assert.False(animation.HasState("no-such-state"));

            var back = new Core.Animation.SkeletonClip2D("back", 1) { Markers = [new(ClipMarkers.BackView, 0)] };
            var pose = CharacterPose.Sample(character.Skeleton, back, 0);
            Assert.All(face.Pieces, piece => Assert.DoesNotContain(piece, character.Drawn(pose)));
        }
    }

    [Fact]
    public void AnObjectFileRoundTripsAndABodyOfSeveralShapesCollidesAsOne()
    {
        var dumbbell = ObjectAsset2D.Load(Path.Combine(TestAssetPath.StaticRoot, "levels", "objects", "dumbbell.json"));
        Assert.Equal(3, dumbbell.Shapes.Count);
        Assert.IsType<Core.Geometry.Shapes.CompositeShape2D>(dumbbell.CollisionShape());
        Assert.Equal(dumbbell.ToJson(), ObjectAsset2D.FromJson(dumbbell.ToJson()).ToJson());
        Assert.Equal(3, new ObjectShader2D(dumbbell).Paints.Length);
        Assert.Throws<InvalidDataException>(() => (dumbbell with { Shapes = [] }).Validate());
    }

    [Fact]
    public void AMaskedActionFadesOutBeforeItsClipEndsEvenWhenTheFadesOverlap()
    {
        var action = new CharacterAction("reach", new("reach", 3))
        {
            Mask = new([], [], []),
            BlendIn = 2,
            BlendOut = 2
        };

        Assert.Equal(0f, action.Weight(0));
        Assert.Equal(.25f, action.Weight(.5));
        Assert.Equal(.75f, action.Weight(1.5));
        Assert.Equal(.25f, action.Weight(2.5));
        Assert.Equal(0f, action.Weight(3));
    }

    [Fact]
    public void OnlyMaskedActionsUseFadesAndAZeroBlendOutKeepsTheLastSample()
    {
        var action = new CharacterAction("reach", new("reach", 3)) { BlendIn = 1, BlendOut = 1 };
        Assert.Equal(1f, action.Weight(0));
        Assert.Equal(1f, action.Weight(3));

        var masked = action with { Mask = new([], [], []), BlendOut = 0 };
        Assert.Equal(.5f, masked.Weight(.5));
        Assert.Equal(1f, masked.Weight(3));
    }

    [Fact]
    public void AMaskedOverlayDrivesAttachmentStatesAndCentaurArcherDrawsItsBow()
    {
        var archer = Roster.CentaurArcher.Character;
        var animator = new CharacterAnimator(archer);
        Assert.True(animator.TryStart(CharacterAnimator.Attack));
        var events = new List<CharacterEvent>();
        var states = new HashSet<string?>();
        while (!animator.ActionComplete)
        {
            events.Clear();
            animator.Step(1 / 60f, Vector2f.Zero, 1, CharacterAnimator.Idle, 0, false, events);
            states.Add(animator.Pose.AttachmentState("bow"));
        }
        Assert.Equal(9, states.Count(state => state is not (null or "rest")));
        Assert.Contains("nocked", states);
        Assert.Contains("half", states);
        Assert.Contains("full", states);
        Assert.Contains("rest", states);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArchersShareTheHerosDrawUntilReleaseAndKeepTheirOwnMountAndScale(bool centaur)
    {
        var archer = centaur ? Roster.CentaurArcher.Character : Roster.CinderArcher.Character;
        var attack = archer.Action(CharacterAnimator.Attack)!;
        var release = attack.Cue(CharacterAnimator.Launch)!.Seconds;
        var hero = Roster.Hero;
        var draw = hero.Clip(HeroMoves.BowDraw)!;
        Assert.Equal(draw.Duration, release);
        var mount = centaur ? Centaur.Graft.Guest[PersonSkeleton.BowHand] : PersonSkeleton.BowHand;
        var scale = centaur ? Centaur.RiderScale : 1;
        for (var i = 0; i < 9; i++)
        {
            var time = (i + .5f) * release / 9;
            var charging = CharacterPose.Sample(hero.Skeleton, draw, time);
            var firing = CharacterPose.Sample(archer.Skeleton, attack.Clip, time);
            Assert.Equal(charging.AttachmentState("bow"), firing.AttachmentState("bow"));
            var arrow = Assert.IsType<MountedPath>(Assert.Single(archer.Drawn(firing), p => p.Name == "bow/nocked-arrow"));
            Assert.Equal(mount, arrow.Mount);
            Assert.Equal(scale, arrow.LocalTransform.Scale, 5);
            Assert.Equal(-.17f - .42f * i / 8, arrow.Points[0].X, 5);
        }
        var held = CharacterPose.Sample(hero.Skeleton, draw, release);
        var shot = CharacterPose.Sample(archer.Skeleton, attack.Clip, release);
        Assert.Single(hero.Drawn(held), p => p.Name == "bow/nocked-arrow");
        Assert.DoesNotContain(archer.Drawn(shot), p => p.Name == "bow/nocked-arrow");
    }

    [Fact]
    public void CentaurHitKeepsAllFourHoovesPlantedWhileFlinching()
    {
        var centaur = Roster.Centaur.Character;
        var hit = centaur.Clip(CharacterAnimator.Hit)!;
        Assert.Equal(4, hit.Contacts.Length);
        var planted = new PlantedLimbs();
        var start = planted.Sample(CharacterPose.Rest(centaur.Skeleton), hit, 0, false, Vector2f.Zero, false).World.ToArray();
        var moved = planted.Sample(CharacterPose.Rest(centaur.Skeleton), hit, .05, false, new(.06f, 0), false);
        int[] hooves =
        [
            (int)Centaur.Graft.Host[QuadrupedSkeleton.FarHindFoot],
            (int)Centaur.Graft.Host[QuadrupedSkeleton.FarFrontFoot],
            (int)Centaur.Graft.Host[QuadrupedSkeleton.NearHindFoot],
            (int)Centaur.Graft.Host[QuadrupedSkeleton.NearFrontFoot],
        ];
        foreach (var hoof in hooves)
        {
            Assert.True(Vector2f.Distance(start[hoof].Translation, moved.Place(moved.World[hoof].Translation)) < 1e-3f);
        }
        Assert.Equal("hurt", moved.AttachmentState(PersonFace.Slot));
    }

    [Fact]
    public void PersonBodyScalesLimbStrokeWidthAndHandsWithBuildWidth()
    {
        static float ArmStroke(System.Collections.Immutable.ImmutableArray<Attachment> body) =>
            body.OfType<JointPath>().First(p => p.Name == "left-arm").Material.StrokeWidth!.Value;
        static float HandWidth(System.Collections.Immutable.ImmutableArray<Attachment> body) =>
            ((Ellipse2D)body.OfType<MountedShape>().First(p => p.Name == "left-hand").Shape).Radii.X;

        var lean = PersonBody.Build(width: .8f);
        var standard = PersonBody.Standard;
        var broad = PersonBody.Build(width: 1.45f);
        Assert.True(ArmStroke(lean) < ArmStroke(standard) && ArmStroke(standard) < ArmStroke(broad));
        Assert.True(HandWidth(lean) < HandWidth(standard) && HandWidth(standard) < HandWidth(broad));
    }

    [Fact]
    public void AngleTracksWrapAcrossTheHalfTurnBoundary()
    {
        var track = Core.Animation.Track.Angle(new(0f, 3f), new(1f, -3f));
        var mid = Angles.WrapSigned(track.Sample(.5f));
        Assert.Equal(MathF.PI, MathF.Abs(mid), 3);
    }

    [Fact]
    public void FlatWardrobePiecesStayIn2DAndOrderByLayerAlone()
    {
        var pose = CharacterPose.Rest(PersonSkeleton.Skeleton);
        const MountId mount = PersonSkeleton.BodyArt;
        System.Collections.Immutable.ImmutableArray<Attachment>[] flatItems =
        [
            PersonWardrobe.Boot(mount), PersonWardrobe.Sandal(mount),
            PersonWardrobe.CavemanBeard(mount, PersonWardrobe.HairBrown, large: true),
            PersonWardrobe.WildHair(mount, PersonWardrobe.HairBrown, large: true),
            PersonWardrobe.HideWrap(mount, PersonWardrobe.HideOchre, wide: true),
            PersonWardrobe.HairShort(mount), PersonWardrobe.HairShortBack(mount),
            PersonWardrobe.RockThrowerBag(mount),
            PersonWardrobe.ThrowingRock(mount),
        ];
        var mesh = new LayeredMesh();
        foreach (var item in flatItems)
        {
            Assert.All(item, piece => Assert.IsType<MountedShape>(piece));
            mesh.Clear();
            AttachmentPainter.Paint(mesh, pose.Posed, item);
            Assert.Equal(0, mesh.Min.Z);
            Assert.Equal(0, mesh.Max.Z);
        }

        var shell = PersonWardrobe.ScavengedShell(PersonSkeleton.LeftGrip);
        Assert.Equal(6, shell.Length);
        Assert.All(shell, piece => Assert.IsType<MountedSolid>(piece));
        mesh.Clear();
        AttachmentPainter.Paint(mesh, pose.Posed, shell);
        Assert.True(mesh.Min.Z < -0.2f);
        Assert.True(mesh.Max.Z > 0.03f);
    }
}
