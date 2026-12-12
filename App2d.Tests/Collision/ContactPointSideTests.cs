using App2d.Core.Geometry.Contacts;
using App2d.Core.Geometry.Distance;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;

namespace App2d.Tests.Collision;

public sealed class ContactPointSideTests
{
    [Fact]
    public void ContactPointLiesOnTheSecondShapeInEitherArgumentOrder()
    {
        Shape2D[] shapes =
        [
            Circle2D.Create(1.3f, new(.2f, -.1f)),
            Capsule2.Create(new(-1.5f, -.2f), new(1, .4f), .6f),
            Rectangle2D.FromSize(2, 3),
            Triangle2D.Create(new(-1, -1), new(2, -1), new(.5f, 2)),
            SimplePolygon2D.Create([new(-2, -2), new(2, -2), new(2, 2), new(1, 2), new(1, -1), new(-1, -1), new(-1, 2), new(-2, 2)]),
            CompositeShape2D.Create([Circle2D.Create(.5f, new(-1.5f, 0)), Circle2D.Create(.5f, new(1.5f, 0))]),
            HalfSpace2D.Create(Vector2f.UnitY, .3f),
        ];
        var random = new Random(77);
        var contacts = 0;
        foreach (var first in shapes)
        {
            foreach (var second in shapes)
            {
                for (var i = 0; i < 40; i++)
                {
                    var firstPose = RandomPose();
                    var secondPose = RandomPose();
                    if (!ShapeContact2D.TryGetContact(first, firstPose, second, secondPose, out var contact)) continue;
                    contacts++;
                    var label = $"{first.GetType().Name}/{second.GetType().Name} #{i}";
                    Assert.True(OffSurface(contact.Point, second, secondPose) < .002f, $"{label}: point is {OffSurface(contact.Point, second, secondPose)} off the second shape");
                    var onFirst = contact.Point - contact.Normal * contact.PenetrationDepth;
                    Assert.True(OffSurface(onFirst, first, firstPose) < .002f, $"{label}: matching point is {OffSurface(onFirst, first, firstPose)} off the first shape");
                    Assert.Equal(contact.Normal, -contact.Flipped().Normal);
                    Assert.True(Vector2f.Distance(onFirst, contact.Flipped().Point) < 1e-5f, label);
                }
            }
        }
        Assert.True(contacts > 300, $"{contacts} contacts");

        // A composite or concave-polygon contact lies on the surface of one convex part, which is on or inside the whole.
        static float OffSurface(Vector2f point, Shape2D shape, Similarity2D pose) => shape is CompositeShape2D or SimplePolygon2D
            ? ShapeDistance2D.Distance(point, shape, pose)
            : MathF.Abs(ShapeDistance2D.SignedDistance(point, shape, pose));

        Similarity2D RandomPose() => Similarity2D.FromAxis(
            new(random.NextFloat(-2f, 2f), random.NextFloat(-2f, 2f)),
            Vector2f.FromAngle(random.NextFloat(MathF.Tau)),
            mirror: random.Next(2) == 0,
            scale: random.NextFloat(.5f, 2f));
    }
}
