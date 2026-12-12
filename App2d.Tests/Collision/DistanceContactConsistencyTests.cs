using App2d.Core.Geometry.Contacts;
using App2d.Core.Geometry.Distance;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;

namespace App2d.Tests.Collision;

public sealed class DistanceContactConsistencyTests
{
    [Fact]
    public void SignedDistancesAgreeWithExistingContactDepthsAcrossSupportedPairsAndPoses()
    {
        Shape2D circle = Circle2D.Create(1.3f, new(.2f, -.1f));
        Shape2D capsule = Capsule2.Create(new(-1.5f, -.2f), new(1, .4f), .6f);
        Shape2D rectangle = Rectangle2D.FromSize(2, 3);
        Shape2D polygon = ConvexPolygon2D.Create([new(-1, -1), new(2, -1), new(.5f, 2)]);
        Shape2D triangle = Triangle2D.Create(new(-1, -1), new(2, -1), new(.5f, 2));
        Shape2D halfSpace = HalfSpace2D.Create(Vector2f.UnitY, .3f);
        Shape2D ellipse = Ellipse2D.Create(new(1.6f, .7f), new(.1f, -.2f));
        (Shape2D First, Shape2D Second)[] pairs =
        [
            (circle, circle), (circle, capsule), (circle, rectangle), (circle, polygon),
            (circle, triangle), (triangle, triangle), (triangle, rectangle),
            (triangle, capsule), (triangle, polygon),
            (capsule, capsule), (capsule, rectangle), (rectangle, rectangle),
            (circle, halfSpace), (capsule, halfSpace), (rectangle, halfSpace),
            (polygon, halfSpace), (triangle, halfSpace),
            (polygon, polygon), (polygon, rectangle), (polygon, capsule),
            (circle, ellipse), (ellipse, ellipse), (ellipse, rectangle), (ellipse, triangle),
            (ellipse, polygon), (ellipse, capsule), (ellipse, halfSpace)
        ];
        var random = new Random(1984);
        foreach (var (firstShape, secondShape) in pairs)
        {
            for (var i = 0; i < 50; i++)
            {
                var firstPose = RandomPose();
                var secondPose = RandomPose();
                var distance = ShapeDistance2D.SignedDistance(firstShape, firstPose, secondShape, secondPose);
                var reversed = ShapeDistance2D.SignedDistance(secondShape, secondPose, firstShape, firstPose);
                Assert.True(MathF.Abs(distance - reversed) < .0001f, $"Asymmetric distance: {distance}, {reversed}");
                var hasContact = ShapeContact2D.TryGetContact(firstShape, firstPose, secondShape, secondPose, out var contact);
                Assert.Equal(distance < 0f, hasContact);
                if (hasContact)
                {
                    Assert.True(MathF.Abs(contact.PenetrationDepth + distance) < .0002f,
                        $"{firstShape.GetType().Name}/{secondShape.GetType().Name}: depth {contact.PenetrationDepth}, signed distance {distance}");
                }
            }
        }

        Similarity2D RandomPose() => Similarity2D.FromAxis(
            new(random.NextFloat(-3f, 3f), random.NextFloat(-3f, 3f)),
            Vector2f.FromAngle(random.NextFloat(MathF.Tau)),
            mirror: random.Next(2) == 0,
            scale: random.NextFloat(.5f, 2f));
    }
}
