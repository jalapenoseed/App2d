using App2d.Core.Geometry.Shapes;

namespace App2d.Tests.Geometry;

internal static class ShapeQueryFixtures
{
    internal static FiniteShape2D[] CreateFiniteShapes() =>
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
    ];
}
