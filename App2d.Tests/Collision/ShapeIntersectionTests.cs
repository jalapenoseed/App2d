using App2d.Core.Geometry.Distance;
using App2d.Core.Geometry.Intersection;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;

namespace App2d.Tests.Collision;

public sealed class ShapeIntersectionTests
{
    [Fact]
    public void IntersectsAgreesWithZeroDistanceForEveryShapePairing()
    {
        var grid = new List<ConvexShape2D>();
        for (var x = 0; x < 8; x++)
            for (var y = 0; y < 5; y++)
                grid.Add(Circle2D.Create(.2f, new(x * .7f - 2.5f, y * .7f - 1.4f)));
        Shape2D[] shapes =
        [
            Circle2D.Create(1.3f, new(.2f, -.1f)),
            Ellipse2D.Create(new(1.6f, .7f), new(.1f, -.2f)),
            Capsule2.Create(new(-1.5f, -.2f), new(1, .4f), .6f),
            AxisAlignedRectangle2D.Create(2, 1),
            Rectangle2D.FromSize(2, 3),
            RoundedRectangle2D.Create(2, 1.5f, .3f),
            Triangle2D.Create(new(-1, -1), new(2, -1), new(.5f, 2)),
            ConvexPolygon2D.Create([new(-1, -1), new(2, -1), new(1.5f, 1), new(.5f, 2)]),
            SimplePolygon2D.Create([new(-2, -2), new(2, -2), new(2, 2), new(1, 2), new(1, -1), new(-1, -1), new(-1, 2), new(-2, 2)]),
            CompositeShape2D.Create([Circle2D.Create(.5f, new(-1.5f, 0)), Rectangle2D.FromSize(1, 1), Circle2D.Create(.5f, new(1.5f, 0))]),
            CompositeShape2D.Create(grid),
            HalfSpace2D.Create(Vector2f.UnitY, .3f),
        ];
        var random = new Random(2026);
        var hits = 0;
        var misses = 0;
        foreach (var first in shapes)
        {
            foreach (var second in shapes)
            {
                for (var i = 0; i < 40; i++)
                {
                    var firstPose = RandomPose();
                    var secondPose = RandomPose();
                    var expected = ShapeDistance2D.Distance(first, firstPose, second, secondPose) == 0f;
                    Assert.True(expected == ShapeIntersection2D.Intersects(first, firstPose, second, secondPose), $"{first.GetType().Name}/{second.GetType().Name} #{i}");
                    Assert.True(expected == ShapeIntersection2D.Intersects(second, secondPose, first, firstPose), $"{second.GetType().Name}/{first.GetType().Name} reversed #{i}");
                    if (expected) hits++; else misses++;
                }
            }
        }
        Assert.True(hits > 500 && misses > 500, $"{hits} hits, {misses} misses");

        Similarity2D RandomPose() => Similarity2D.FromAxis(
            new(random.NextFloat(-5f, 5f), random.NextFloat(-5f, 5f)),
            Vector2f.FromAngle(random.NextFloat(MathF.Tau)),
            mirror: random.Next(2) == 0,
            scale: random.NextFloat(.5f, 2f));
    }
}
