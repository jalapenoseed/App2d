using App2d.Cast.Clips;
using App2d.Cast.Skeletons;
using App2d.Core;
using App2d.Core.Animation;
using App2d.Core.Audio;
using App2d.Core.Characters.Attachments;
using App2d.Core.Characters;
using App2d.Core.Collision;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.IO;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Objects;
using App2d.Core.Physics;
using App2d.Core.Rendering;
using App2d.Simulation.Level;
using App2d.Simulation.Player;
using App2d.Views.Audio;

namespace App2d.Tests.Assets;

public sealed class GameResourcesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "app2d-resources-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void ClashingCodeAndDiskDefinitionsThrowInsteadOfSilentlyShadowing()
    {
        var clashPath = Path.Combine(_root, "characters", "clips", "hero", "idle.json");
        AtomicFile.WriteAllText(clashPath, """{"name":"override","duration":1}""");
        using var resources = new GameResources(_root);

        var error = Assert.Throws<InvalidOperationException>(() => resources.Get<SkeletonClip2D>("hero/idle"));
        Assert.Contains("characters/clips/hero/idle", error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(HeroClips), error.Message, StringComparison.Ordinal);

        File.Delete(clashPath);
        var idle = resources.Get<SkeletonClip2D>("hero/idle");
        Assert.Equal("player-idle", idle.Name);
        Assert.Same(idle, resources.Get<Combatant>("hero").Roles["idle"]);
        Assert.Same(resources.Get<Skeleton2D>("person"), resources.Get<Combatant>("hero").Skeleton);
    }

    [Fact]
    public void SharedCatalogResolvesCastMaterialsWeaponsAudioAndTuning()
    {
        var shared = GameResources.Shared;
        Assert.Same(shared.Get<SkeletonClip2D>("hero/idle"), HeroClips.Idle);
        Assert.Same(HeroClips.Idle, Roster.Hero.Roles["idle"]);
        Assert.Same(shared.Get<EnemyType>("spear-guard"), Roster.SpearGuard);
        Assert.Same(PhysicsMaterial2D.Stone, shared.Get<PhysicsMaterial2D>("stone"));
        Assert.True(shared.Get<SurfaceMaterial>("stone").BlocksBlades);
        Assert.False(shared.Get<SurfaceMaterial>("ice").IsWallGrippable);
        Assert.Same(SoundEffectCues.Cues[SoundEffect.HammerImpact], shared.Get<SoundCue2D>("hammer-impact"));
        Assert.Equal(90, shared.Get<SpellTuning>("player-spells").MaximumEnergy);
        Assert.Equal(430f, shared.Get<Traversal>("player-tuning").RunSpeed);
    }

    [Theory]
    [InlineData(0u, "character part")]
    [InlineData(1u << 6, "Attack")]
    [InlineData(1u << 7, "Guard")]
    public void LoadingAShieldRequiresItsAuthoredGuardAndBash(uint roleBits, string missing)
    {
        var role = roleBits == 0 ? CollisionMask.None : roleBits == (1u << 6) ? CollisionMask.Guard : CollisionMask.Attack;
        using var resources = new GameResources(_root);
        var part = role.IsEmpty ? null : CharacterPart.FromShape("rim", AxisAlignedRectangle2D.FromSize(1, 1), new(), collision: role);
        WeaponDefinition item = new("test-shield", "test-shield", "Test shield", SwingStyle.Shield,
            default, 1, 1f, _ => []) { Part = part };
        resources.Register(item.Id, () => item, "test");

        var error = Assert.Throws<InvalidDataException>(() => resources.Get<WeaponDefinition>(item.Id));
        Assert.Contains(item.Id, error.Message);
        Assert.Contains(missing, error.Message);
        if (role == CollisionMask.Guard)
        {
            var passive = item with { Id = "parrying-sword", Kind = "parrying-sword", Style = SwingStyle.Slash };
            resources.Register(passive.Id, () => passive, "test");
            var guard = resources.Get<WeaponDefinition>(passive.Id).Shield;
            Assert.Equal("rim", guard?.Guard.Name);
            Assert.Null(guard?.Bash);
        }
    }

    [Fact]
    public void FileClipCanBeFixedAfterAMissOrParseErrorAndIsSharedOnceLoaded()
    {
        using var resources = new GameResources(_root);
        const string name = "custom/nod";
        var path = Path.Combine(_root, "characters", "clips", "custom", "nod.json");
        Assert.Throws<FileNotFoundException>(() => resources.Get<SkeletonClip2D>(name));
        AtomicFile.WriteAllText(path, "{");
        var error = Assert.Throws<InvalidDataException>(() => resources.Get<SkeletonClip2D>(name));
        Assert.Contains(path, error.Message, StringComparison.OrdinalIgnoreCase);

        AtomicFile.WriteAllText(path, """
            {"name":"nod","duration":2,"joints":[{"joint":0,"turn":{"rule":"linear",
              "keys":[{"time":0,"value":0},{"time":2,"value":4}]}}]}
            """);
        var clip = resources.Get<SkeletonClip2D>(name);
        Assert.Equal(2f, Assert.Single(clip.Joints).Turn!.Sample(1f));
        File.Delete(path);
        Assert.Same(clip, resources.Get<SkeletonClip2D>(name));
    }

    [Fact]
    public void ResolvingAMeshChecksItsTriangleIndices()
    {
        var path = Path.Combine(_root, "characters", "meshes", "test", "triangle.json");
        const string vertices = """[{"x":0,"y":0,"z":0},{"x":1,"y":0,"z":0},{"x":0,"y":1,"z":0}]""";
        using var resources = new GameResources(_root);
        AtomicFile.WriteAllText(path, $$"""{"vertices":{{vertices}},"triangles":[0,1,3]}""");
        Assert.Throws<InvalidDataException>(() => resources.Get<IndexedMesh3D>("test/triangle"));
        AtomicFile.WriteAllText(path, $$"""{"vertices":{{vertices}},"triangles":[0,1,2]}""");
        Assert.Equal(1, resources.Get<IndexedMesh3D>("test/triangle").FaceCount);
    }

    [Fact]
    public void TwoFalchionMountsShareCharacterPartExtrudedShapesAndRenderMaterials()
    {
        var part = GameResources.Shared.Get<CharacterPart>(FalchionAssets.Key);
        var right = PersonWardrobe.Falchion(PersonSkeleton.RightGrip);
        var left = PersonWardrobe.Falchion(PersonSkeleton.LeftGrip);
        Assert.Equal(new Vector2f(.85f, .09f), part.Tip);
        Assert.Equal(PersonSkeleton.RightGrip, right.Mount);
        Assert.Equal(PersonSkeleton.LeftGrip, left.Mount);

        var rightMounted = Assert.IsType<PosedGraphic.MountedGraphic>(right.Visual);
        var leftMounted = Assert.IsType<PosedGraphic.MountedGraphic>(left.Visual);
        Assert.Same(part.Visual, rightMounted.Graphic);
        Assert.Same(part.Visual, leftMounted.Graphic);

        var group = Assert.IsType<RenderGraphic.GroupGraphic>(part.Visual);
        foreach (var shape in group.Items.OfType<RenderGraphic.ShapeGraphic>())
        {
            Assert.True(shape.Thickness > 0);
            Assert.NotNull(shape.ExtrudedSolid);
            Assert.Same(GameResources.Shared.Get<RenderMaterial2D>(shape.Name!), shape.Material);
        }
        Assert.Equal("#c4dcde", GameResources.Shared.Get<RenderMaterial2D>("falchion/blade").Fill);
    }

    [Fact]
    public void WornLaunchPointAndColliderFollowTheSamePartTransform()
    {
        var muzzle = Circle2D.Create(.5f, new(1, 0));
        var part = new CharacterPart("launcher", RenderGraphic.Shape(muzzle, new()))
        {
            Colliders = [PartCollider.Of("trigger", CollisionMask.Trigger, muzzle, new(2, 1))],
            LaunchPoint = new(3, 1)
        };
        var skeleton = new Skeleton2D(new Joint2D("body", Skeleton2D.NoParent, default))
        {
            Mounts = [Mount2D.On("grip", 0, new(new(10, 20), MathF.PI / 2))]
        };
        var local = Similarity2D.FromAxis(new(4, 2), Vector2f.UnitY, mirror: true, scale: 2);
        var character = new Combatant
        {
            Name = "shooter", Skeleton = skeleton, Movement = muzzle, Roles = new Dictionary<string, SkeletonClip2D>(),
            Worn = [part.Wear(skeleton, "grip", localTransform: local)]
        };
        var pose = CharacterPose.Rest(skeleton).At(new(100, 50), mirror: true);
        var (point, axis) = character.LaunchPoint(pose);
        var collider = Assert.Single(CharacterCollider.FromPart(part, skeleton.MountIndex("grip"), local));
        var circle = Assert.IsType<Circle2D>(collider.Shape);

        // Both centers start at (3,1), become (6,8) on the grip, then (2,26) on the character.
        var expected = new Vector2f(98, 76);
        Assert.InRange(Vector2f.Distance(expected, point), 0f, .0001f);
        Assert.InRange(Vector2f.Distance(Vector2f.UnitX, axis), 0f, .0001f);
        Assert.InRange(Vector2f.Distance(expected, collider.Place(pose).TransformPoint(circle.Center)), 0f, .0001f);
        Assert.Equal(1f, circle.Radius);
    }

    [Fact]
    public void NamedMountBindingResolvesUniqueMountsAndRejectsAmbiguousGraftedMounts()
    {
        var person = GameResources.Shared.Get<Skeleton2D>("person");
        var centaur = GameResources.Shared.Get<Skeleton2D>("centaur");
        var hammer = GameResources.Shared.Get<CharacterPart>("weapons/hammer");

        Assert.Equal(PersonSkeleton.RightGrip, person.MountIndex("right-grip"));
        var bound = hammer.Bind(person, "sword-hand");
        Assert.Equal(PersonSkeleton.SwordHand, bound.Mount);
        var hammerGroup = Assert.IsType<RenderGraphic.GroupGraphic>(hammer.Visual);
        Assert.Equal(7, hammerGroup.Items.Length);
        Assert.All(hammerGroup.Items, item =>
        {
            var shape = Assert.IsType<RenderGraphic.ShapeGraphic>(item);
            Assert.True(shape.Thickness > 0);
            Assert.NotNull(shape.ExtrudedSolid);
        });

        // Centaur keeps unique rider mounts by name, but both quadruped and rider have "body-art".
        Assert.True(centaur.TryGetMountIndex("right-grip", out var centaurGrip));
        Assert.Equal(centaurGrip, centaur.MountIndex("right-grip"));
        Assert.False(centaur.TryGetMountIndex("body-art", out _));
        Assert.Throws<InvalidOperationException>(() => centaur.MountIndex("body-art"));

        // Plate armor and weapon catalog share their underlying CharacterPart definitions.
        var leftBoot = Assert.IsType<PosedGraphic.MountedGraphic>(PersonPlateArmor.Boot(PersonSkeleton.LeftFootArt).Visual);
        var rightBoot = Assert.IsType<PosedGraphic.MountedGraphic>(PersonPlateArmor.Boot(PersonSkeleton.RightFootArt).Visual);
        Assert.Same(leftBoot.Graphic, rightBoot.Graphic);
        Assert.Equal("weapons/hammer", WeaponCatalog.Get(WeaponId.Hammer).PartKey);
        Assert.Equal(PersonWardrobe.HammerTip, WeaponCatalog.Get(WeaponId.Hammer).Tip);

        var shell = GameResources.Shared.Get<CharacterPart>("shields/scavenged-shell");
        var shellColliders = shell.Colliders;
        Assert.Equal(2, shellColliders.Length);
        var guardCollider = Assert.Single(shellColliders, c => c.Collision.Overlaps(CollisionMask.Guard));
        var bashCollider = Assert.Single(shellColliders, c => c.Collision.Overlaps(CollisionMask.Attack));
        Assert.IsType<CompositeShape2D>(guardCollider.Shape);
        Assert.Same(guardCollider.Shape, bashCollider.Shape);

        var spear = GameResources.Shared.Get<CharacterPart>("weapons/spear");
        var spearTipCollider = Assert.Single(spear.Colliders, c => c.Collision.Overlaps(CollisionMask.Attack));
        Assert.IsType<Triangle2D>(spearTipCollider.Shape);
        Assert.Single(spear.Colliders, c => c.Collision.Overlaps(CollisionMask.Trigger));

        var sword = GameResources.Shared.Get<CharacterPart>("weapons/sword");
        var swordBladeCollider = Assert.Single(sword.Colliders);
        Assert.Equal("sword/mesh-2", swordBladeCollider.Name);
        Assert.Equal(CollisionMask.Attack, swordBladeCollider.Collision);
        Assert.IsType<CompositeShape2D>(swordBladeCollider.Shape);
    }

    [Fact]
    public void WorldObjectsResolveSharedRenderPhysicsAndSurfaceMaterialKeys()
    {
        var raw = new ObjectAsset2D
        {
            Id = "ice-ledge",
            Shapes = [new() { Shape = Rectangle2D.FromSize(64, 12), MaterialKey = PersonPlateArmor.SteelMaterialKey }],
            Physics = new() { MotionType = BodyMotionType2D.Static },
            Surface = new() { MaterialKey = "ice", OneWayNormal = Vector2f.UnitY }
        };
        var resolved = GameResources.Shared.Resolve(raw);
        var expectedRender = GameResources.Shared.Get<RenderMaterial2D>(PersonPlateArmor.SteelMaterialKey);
        Assert.Same(expectedRender, resolved.Shapes[0].Material);
        Assert.Same(PhysicsMaterial2D.Ice, resolved.Physics!.Material);

        var physicsWorld = new PhysicsWorld2D();
        using var levelObject = new LevelObject(new EntityId2D(1), new ObjectPlacement2D("1", raw, Vector2f.Zero),
            physicsWorld, CollisionMask.DefaultLayer, CollisionMask.All);
        var body = Assert.IsType<RigidBody2D>(levelObject.Body);
        var surface = PlatformRules.Attach(physicsWorld).Surface(body);
        Assert.Equal("ice", surface.Material?.Id);
        Assert.False(surface.IsWallGrippable);
        Assert.Equal(PhysicsMaterial2D.Ice.Friction, body.Friction);
        Assert.Equal(PhysicsMaterial2D.Ice.Restitution, body.Restitution);
    }

    [Fact]
    public void SavingAResolvedObjectKeepsItsMaterialReferencesLive()
    {
        var paintPath = Path.Combine(_root, "materials", "render", "ledge.json");
        AtomicFile.WriteAllText(paintPath, """{"fill":"#aa0000"}""");
        AtomicFile.WriteAllText(Path.Combine(_root, "materials", "surfaces", "slick.json"), """{"id":"slick","physics":"ice","isWallGrippable":false}""");
        var raw = new ObjectAsset2D
        {
            Id = "ledge",
            Shapes = [new() { Shape = Rectangle2D.FromSize(64, 12), MaterialKey = "ledge" }],
            Physics = new() { MotionType = BodyMotionType2D.Static },
            Surface = new() { MaterialKey = "slick" }
        };
        using var original = new GameResources(_root);
        var bound = original.Resolve(raw);
        Assert.Equal("#aa0000", bound.Shapes[0].Material!.Fill);
        Assert.Equal(raw.ToJson(), bound.ToJson());

        AtomicFile.WriteAllText(paintPath, """{"fill":"#00aa00"}""");
        using var reopened = new GameResources(_root);
        var saved = reopened.Resolve(ObjectAsset2D.FromJson(bound.ToJson()));
        Assert.Equal("#00aa00", saved.Shapes[0].Material!.Fill);
        var physics = new PhysicsWorld2D();
        using var placed = new LevelObject(new(1), new("1", saved, default), physics, CollisionMask.DefaultLayer, CollisionMask.All);
        var body = Assert.IsType<RigidBody2D>(placed.Body);
        Assert.Equal(PhysicsMaterial2D.Ice.Friction, body.Friction);
        Assert.Same(reopened.Get<SurfaceMaterial>("slick"), PlatformRules.Attach(physics).Surface(body).Material);
    }

    [Fact]
    public void MissingNamedPhysicsMaterialFailsBeforeAddingABody()
    {
        var asset = new ObjectAsset2D
        {
            Id = "crate",
            Shapes = [new() { Shape = Rectangle2D.FromSize(10, 10) }],
            Physics = new() { MaterialKey = "missing-crate-material" }
        };
        var physics = new PhysicsWorld2D();
        Assert.Throws<FileNotFoundException>(() => new LevelObject(new(1), new("1", asset, default),
            physics, CollisionMask.DefaultLayer, CollisionMask.All));
        Assert.Empty(physics.Bodies);
    }

    [Fact]
    public void InlineMaterialsRoundTripAndUnresolvedKeysRequireTheCatalog()
    {
        var shape = new ObjectShape2D { Shape = Rectangle2D.FromSize(10, 10), Material = new() { Fill = "#112233" } };
        var settings = new PhysicsBodySettings2D { Material = PhysicsMaterial2D.Wood };
        var asset = new ObjectAsset2D { Id = "crate", Shapes = [shape], Physics = settings };
        var loaded = ObjectAsset2D.FromJson(asset.ToJson());
        Assert.Equal(shape.Material, loaded.Shapes[0].ResolvedMaterial());
        Assert.Equal(settings.Material, loaded.Physics!.Material);

        var keyed = shape with { MaterialKey = "crate-paint" };
        Assert.Throws<InvalidOperationException>(() => keyed.ResolvedMaterial());
        var physics = new PhysicsWorld2D();
        var keyedSettings = settings with { MaterialKey = "crate-contact" };
        Assert.Throws<InvalidOperationException>(() => keyedSettings.CreateBody(physics, shape.Shape));
        Assert.Empty(physics.Bodies);
    }

    [Fact]
    public void EnemyEquipmentResolvesFromItsOwningCatalog()
    {
        using var local = new GameResources(_root);
        var enemy = local.Get<EnemyType>("spear-guard");
        var weapon = Assert.Single(enemy.Character.Worn, item => item.Name == "spear");
        var spear = local.Get<CharacterPart>("weapons/spear");
        var mounted = Assert.IsType<PosedGraphic.MountedGraphic>(weapon.Pieces[0].Visual);
        Assert.Same(spear.Visual, mounted.Graphic);
    }

    [Fact]
    public void DiscoverFilesFindsUnloadedJsonResourcesForToolBrowsing()
    {
        var goldPath = Path.Combine(_root, "materials", "render", "metals", "gold.json");
        AtomicFile.WriteAllText(goldPath, """{"fill":"#f0c451","gradientEnd":"#a97822","outline":{"color":"#2e2212","width":0.015}}""");
        using var resources = new GameResources(_root);

        Assert.DoesNotContain(resources.Snapshot(), info => info.Key == "materials/render/metals/gold");
        resources.DiscoverFiles();
        var discovered = Assert.Single(resources.Snapshot(), info => info.Key == "materials/render/metals/gold");
        Assert.False(discovered.IsLoaded);

        var loaded = Assert.IsType<RenderMaterial2D>(resources.Load(discovered.Key));
        Assert.Equal("#f0c451", loaded.Fill);
        Assert.IsType<LinearGradientShader>(loaded.ToShader());
        Assert.True(Assert.Single(resources.Snapshot(), info => info.Key == "materials/render/metals/gold").IsLoaded);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
