using App2d.Core.Collision;
using App2d.Core.Collision.BroadPhase;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;

namespace App2d.Tests.Collision;

public sealed class CollisionSystem2DTests
{
    private static readonly CollisionMask WorldLayer = CollisionMask.DefaultLayer;
    private static readonly CollisionMask ActorLayer = CollisionMask.Layer(1);

    [Fact]
    public void GridQueriesMatchBoundsScanningAcrossNegativeCoordinatesAndCellEdges()
    {
        var system = new CollisionSystem2D(new GridBroadPhase2D<Collider2D>(16f), new GridBroadPhase2D<Collider2D>(16f));
        var random = new Random(173);
        for (var i = 0; i < 80; i++)
        {
            var pose = Similarity2D.FromTranslation(new(random.Next(-8, 9) * 16, random.Next(-4, 5) * 16));
            system.AddCollider(Rectangle2D.FromSize(8 + i % 7, 10), pose, i % 2 == 0 ? ColliderMobility2D.Static : ColliderMobility2D.Dynamic);
        }
        var results = new List<Collider2D>();
        for (var i = 0; i < 40; i++)
        {
            var min = new Vector2f(random.Next(-10, 10) * 16, random.Next(-6, 6) * 16);
            var query = Rect2f.Create(min, min + new Vector2f(i % 3 * 16, i % 4 * 16));
            system.QueryBounds(query, results);
            var expected = system.Colliders.Where(c => query.Intersects(c.WorldBounds)).Select(c => c.Id).Order();
            Assert.Equal(expected, results.Select(c => c.Id).Order());
        }
    }

    [Fact]
    public void UnrepresentableGridCoordinatesUseTheOverflowPathWithoutLosingColliders()
    {
        var system = new CollisionSystem2D(new GridBroadPhase2D<Collider2D>(1e-20f), new GridBroadPhase2D<Collider2D>(1e-20f));
        var collider = system.AddCollider(Circle2D.Create(2), Similarity2D.FromTranslation(new(50, -50)));
        var results = new List<Collider2D>();
        system.QueryBounds(Rect2f.Create(new(49, -51), new(51, -49)), results);
        Assert.Same(collider, Assert.Single(results));
        system.QueryBounds(Rect2f.Unbounded, results);
        Assert.Same(collider, Assert.Single(results));
    }

    [Fact]
    public void RegistersAndRemovesColliders()
    {
        var system = new CollisionSystem2D();
        var collider = system.AddCollider(Circle2D.Create(10f));

        Assert.Same(collider, Assert.Single(system.Colliders));
        Assert.True(system.RemoveCollider(collider));
        Assert.Empty(system.Colliders);
    }

    [Fact]
    public void BoundsQueriesDistinguishAnOmittedMaskFromAnEmptyOne()
    {
        var system = new CollisionSystem2D();
        var collider = system.AddCollider(Circle2D.Create(4f));
        collider.CollisionLayer = WorldLayer.With(ActorLayer);
        collider.CollisionMask = ActorLayer;
        var results = new List<Collider2D>();

        Assert.Equal(1, system.QueryBounds(Rect2f.Unbounded, results));
        Assert.Equal(0, system.QueryBounds(Rect2f.Unbounded, results, CollisionMask.None));
        Assert.Equal(0, system.QueryBounds(Rect2f.Unbounded, results, WorldLayer, queryLayer: WorldLayer));
        Assert.Equal(1, system.QueryBounds(Rect2f.Unbounded, results, WorldLayer, queryLayer: WorldLayer.With(ActorLayer)));
    }

    [Fact]
    public void BoundsQueriesUseLayersAndTrackDynamicMovement()
    {
        var system = new CollisionSystem2D(new GridBroadPhase2D<Collider2D>(32f), new GridBroadPhase2D<Collider2D>(32f));
        var collider = system.AddCollider(
            Circle2D.Create(4f),
            ColliderMobility2D.Dynamic);
        collider.CollisionLayer = ActorLayer;
        var results = new List<Collider2D>();

        Assert.Equal(1, system.QueryBounds(
            Rect2f.Create(new Vector2f(-5f), new Vector2f(5f)),
            results,
            ActorLayer));
        Assert.Equal(0, system.QueryBounds(
            Rect2f.Create(new Vector2f(-5f), new Vector2f(5f)),
            results,
            WorldLayer));

        collider.Position = new Vector2f(100f, 0f);

        Assert.Equal(0, system.QueryBounds(
            Rect2f.Create(new Vector2f(-5f), new Vector2f(5f)),
            results,
            ActorLayer));
        Assert.Equal(1, system.QueryBounds(
            Rect2f.Create(new Vector2f(95f, -5f), new Vector2f(105f, 5f)),
            results,
            ActorLayer));
    }

    [Fact]
    public void PositionUpdatesPreserveThePoseBasisAndRejectNonFiniteTranslations()
    {
        var system = new CollisionSystem2D();
        var pose = Similarity2D.FromAxis(new(2f, 3f), new(3f, 4f), mirror: true, scale: 2f);
        var collider = system.AddCollider(Circle2D.Create(1f), pose, ColliderMobility2D.Dynamic);
        var oldBounds = collider.WorldBounds;
        var position = new Vector2f(12f, -7f);

        collider.Position = position;

        Assert.Equal(pose.WithTranslation(position), collider.Pose);
        Assert.NotEqual(oldBounds, collider.WorldBounds);
        var movedBounds = collider.WorldBounds;

        Assert.Throws<ArgumentOutOfRangeException>(() => { collider.Position = new(float.NaN, 0f); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { collider.Position = new(0f, float.PositiveInfinity); });
        Assert.Equal(position, collider.Position);
        Assert.Equal(movedBounds, collider.WorldBounds);
    }

    [Fact]
    public void StaticTransformChangesRefreshTheStaticIndex()
    {
        var system = new CollisionSystem2D(new GridBroadPhase2D<Collider2D>(32f), new GridBroadPhase2D<Collider2D>(32f));
        var collider = system.AddCollider(Circle2D.Create(4f), ColliderMobility2D.Static);
        var results = new List<Collider2D>();
        system.QueryBounds(
            Rect2f.Create(new Vector2f(-5f), new Vector2f(5f)),
            results);

        collider.Position = new Vector2f(100f, 0f);

        Assert.Equal(1, system.QueryBounds(
            Rect2f.Create(new Vector2f(95f, -5f), new Vector2f(105f, 5f)),
            results));
    }

    [Fact]
    public void CollectContactsFindsDynamicAgainstStaticWithoutStaticPairs()
    {
        var system = new CollisionSystem2D();
        var firstStatic = system.AddCollider(Circle2D.Create(10f));
        system.AddCollider(Circle2D.Create(10f), Similarity2D.FromTranslation(new Vector2f(5f, 0f)));
        var dynamicCollider = system.AddCollider(
            Circle2D.Create(10f),
            Similarity2D.FromTranslation(new Vector2f(15f, 0f)),
            ColliderMobility2D.Dynamic);
        var contacts = new List<CollisionPair2D>();

        system.CollectContacts(contacts);

        Assert.Equal(2, contacts.Count);
        Assert.All(contacts, contact =>
            Assert.True(
                ReferenceEquals(contact.First, dynamicCollider) ||
                ReferenceEquals(contact.Second, dynamicCollider)));
        Assert.DoesNotContain(contacts, contact =>
            ReferenceEquals(contact.First, firstStatic) &&
            contact.Second.Mobility == ColliderMobility2D.Static);
    }

    public static readonly TheoryData<string, string> BroadPhaseChoices = new()
    {
        { "grid", "sweep" }, { "grid", "brute" }, { "sweep", "grid" }, { "brute", "sweep" }, { "sweep", "sweep" }
    };

    private static IBroadPhase2D<Collider2D> BroadPhase(string kind) => kind switch
    {
        "grid" => new GridBroadPhase2D<Collider2D>(24f),
        "sweep" => new SweepAndPruneBroadPhase2D<Collider2D>(),
        "brute" => new BruteForceBroadPhase2D<Collider2D>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>A crowd of circles and boxes, a third of them dynamic, some disabled, some sensors, on two layers.</summary>
    private static List<Collider2D> Populate(CollisionSystem2D system)
    {
        var random = new Random(911);
        var objects = new List<Collider2D>();
        for (var i = 0; i < 120; i++)
        {
            var shape = i % 2 == 0 ? (Shape2D)Circle2D.Create(3 + i % 5) : Rectangle2D.FromSize(6 + i % 7, 5 + i % 3);
            var pose = Similarity2D.FromTranslation(new(random.Next(-60, 60), random.Next(-30, 30)));
            var collider = system.AddCollider(shape, pose, i % 3 == 0 ? ColliderMobility2D.Dynamic : ColliderMobility2D.Static);
            collider.CollisionLayer = i % 4 == 0 ? ActorLayer : WorldLayer;
            collider.IsSensor = i % 11 == 0;
            collider.IsEnabled = i % 13 != 0;
            objects.Add(collider);
        }

        return objects;
    }

    [Theory]
    [MemberData(nameof(BroadPhaseChoices))]
    public void EveryChoiceOfBroadPhaseGivesTheSameAnswersInTheSameOrder(string staticKind, string dynamicKind)
    {
        var reference = new CollisionSystem2D();
        var system = new CollisionSystem2D(BroadPhase(staticKind), BroadPhase(dynamicKind));
        var referenceObjects = Populate(reference);
        var objects = Populate(system);
        var random = new Random(37);
        var (expectedContacts, contacts) = (new List<CollisionPair2D>(), new List<CollisionPair2D>());
        var (expectedFound, found) = (new List<Collider2D>(), new List<Collider2D>());
        for (var step = 0; step < 25; step++)
        {
            for (var move = 0; move < 30; move++)
            {
                var index = random.Next(objects.Count);
                var position = objects[index].Position + new Vector2f(random.Next(-4, 5), random.Next(-4, 5));
                referenceObjects[index].Position = position;
                objects[index].Position = position;
            }

            var toggled = random.Next(objects.Count);
            reference.Colliders[toggled].IsEnabled = system.Colliders[toggled].IsEnabled = step % 2 == 0;
            var switched = random.Next(objects.Count);
            reference.Colliders[switched].Mobility = system.Colliders[switched].Mobility = step % 3 == 0 ? ColliderMobility2D.Dynamic : ColliderMobility2D.Static;

            reference.CollectContacts(expectedContacts);
            system.CollectContacts(contacts);
            Assert.NotEmpty(contacts);
            Assert.Equal(expectedContacts.Select(c => (c.First.Id, c.Second.Id, c.Contact)), contacts.Select(c => (c.First.Id, c.Second.Id, c.Contact)));
            Assert.Equal(reference.LastCandidatePairCount, system.LastCandidatePairCount);

            var min = new Vector2f(random.Next(-70, 50), random.Next(-40, 20));
            var query = Rect2f.Create(min, min + new Vector2f(random.Next(1, 60), random.Next(1, 40)));
            reference.QueryBounds(query, expectedFound, WorldLayer, includeSensors: step % 2 == 0);
            system.QueryBounds(query, found, WorldLayer, includeSensors: step % 2 == 0);
            Assert.Equal(expectedFound.Select(c => c.Id), found.Select(c => c.Id));
            Assert.Equal(found.Select(c => c.Id).Order(), found.Select(c => c.Id));
        }
    }

    [Fact]
    public void ADisabledColliderIsFoundByNothingUntilItIsEnabledAgain()
    {
        var system = new CollisionSystem2D();
        var still = system.AddCollider(Circle2D.Create(10f));
        var mover = system.AddCollider(Circle2D.Create(10f), Similarity2D.FromTranslation(new(5f, 0f)), ColliderMobility2D.Dynamic);
        var found = new List<Collider2D>();
        var contacts = new List<CollisionPair2D>();

        still.IsEnabled = false;
        system.CollectContacts(contacts);
        Assert.Empty(contacts);
        system.QueryBounds(Rect2f.Unbounded, found);
        Assert.Same(mover, Assert.Single(found));

        still.IsEnabled = true;
        mover.IsEnabled = false;
        system.CollectContacts(contacts);
        Assert.Empty(contacts);
        system.QueryBounds(Rect2f.Unbounded, found);
        Assert.Same(still, Assert.Single(found));

        mover.IsEnabled = true;
        system.CollectContacts(contacts);
        Assert.Equal((mover, still), (Assert.Single(contacts).First, contacts[0].Second));
    }

    [Fact]
    public void SwappingABroadPhaseKeepsEveryColliderAndTheAnswers()
    {
        var system = new CollisionSystem2D();
        Populate(system);
        var before = new List<CollisionPair2D>();
        var after = new List<CollisionPair2D>();
        system.CollectContacts(before);
        var previous = system.DynamicBroadPhase;

        system.DynamicBroadPhase = new SweepAndPruneBroadPhase2D<Collider2D>();
        system.StaticBroadPhase = new BruteForceBroadPhase2D<Collider2D>();
        system.CollectContacts(after);

        Assert.NotEmpty(before);
        Assert.Equal(before, after);
        Assert.Equal(0, previous.Count);
        Assert.Equal(system.Colliders.Count(c => c.IsEnabled), system.StaticBroadPhase.Count + system.DynamicBroadPhase.Count);
        Assert.ThrowsAny<ArgumentException>(() => system.StaticBroadPhase = system.DynamicBroadPhase);
    }

    [Fact]
    public void OverlapReturnsExactContactsFromNearbyCandidates()
    {
        var system = new CollisionSystem2D();
        var collider = system.AddCollider(Circle2D.Create(10f), Similarity2D.FromTranslation(new Vector2f(15f, 0f)));
        collider.CollisionLayer = ActorLayer;
        var overlaps = new List<CollisionOverlap2D>();

        var count = system.Overlap(
            Circle2D.Create(10f),
            overlaps,
            ActorLayer);

        var overlap = Assert.Single(overlaps);
        Assert.Equal(1, count);
        Assert.Same(collider, overlap.Collider);
        Assert.Equal(5f, overlap.Contact.PenetrationDepth, 5);
    }
}
