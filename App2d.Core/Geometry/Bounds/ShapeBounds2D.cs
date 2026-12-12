using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Geometry.Transforms;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;

namespace App2d.Core.Geometry.Bounds;

/// <summary>
/// Calculates local and similarity-posed bounds for shapes in the closed <see cref="Shape2D"/> hierarchy.
/// Axis-aligned half-spaces retain their finite boundary edge; tilted half-spaces report <see cref="Rect2f.Unbounded"/>.
/// </summary>
public static class ShapeBounds2D
{
    /// <summary>The axis-aligned bounds of a shape in its own coordinate space.</summary>
    public static Rect2f Calculate(Shape2D shape)
    {
        Ensure.NotNull(shape);
        return shape switch
        {
            Circle2D circle => Rect2f.FromCircle(circle.Center, circle.Radius),
            Ellipse2D ellipse => ellipse.Frame.EllipseBounds(ellipse.Radii),
            Capsule2 capsule => Rect2f.FromCapsule(capsule.Start, capsule.End, capsule.Radius),
            RoundedRectangle2D rounded => rounded.Frame.BoxBounds(rounded.InnerHalfSize, rounded.Radius),
            Rectangle2D rectangle => rectangle.Frame.BoxBounds(rectangle.HalfSize),
            AxisAlignedRectangle2D rectangle => rectangle.ToRect(),
            Triangle2D triangle => Rect2f.FromPoints(triangle.A, triangle.B, triangle.C),
            ConvexPolygon2D polygon => Rect2f.FromPoints(polygon.Vertices),
            SimplePolygon2D polygon => Rect2f.FromPoints(polygon.Vertices),
            CompositeShape2D composite => Composite(composite.Parts),
            HalfSpace2D halfSpace => HalfSpaceBounds(halfSpace.Normal, halfSpace.Offset),
        };
    }

    /// <summary>
    /// Bounds of a shape placed by a similarity pose. Circles use their scaled radius, ellipses use analytic extents,
    /// half-spaces retain any axis-aligned boundary, and other shapes conservatively transform their local bounding box.
    /// </summary>
    public static Rect2f CalculateTransformed(Shape2D shape, Similarity2D pose, Rect2f? localBounds = null)
    {
        Ensure.NotNull(shape);
        pose.Validate();
        return CalculateTransformedCore(shape, pose, localBounds);
    }

    /// <summary>Calculates bounds for a stored shape and a pose whose invariants have been established.</summary>
    internal static Rect2f CalculateTransformedCore(Shape2D shape, Similarity2D pose, Rect2f? localBounds)
    {
        var xAxis = pose.XAxis.ToVector2d();
        var yAxis = pose.YAxis.ToVector2d();
        var translation = pose.Translation.ToVector2d();
        return shape switch
        {
            Circle2D circle => CircleTransformed(circle, xAxis, yAxis, translation, pose.Scale),
            Ellipse2D ellipse => EllipseTransformed(ellipse, xAxis, yAxis, translation),
            HalfSpace2D halfSpace => HalfSpaceTransformed(halfSpace, pose),
            _ => TransformedBox(localBounds ?? Calculate(shape), xAxis, yAxis, translation),
        };
    }

    /// <summary>Bounds of a placed shape in the reference pose's local coordinates.</summary>
    internal static Rect2f CalculateInFrame(Shape2D shape, Similarity2D pose, Similarity2D frame) =>
        CalculateTransformed(shape, pose.RelativeTo(frame));

    /// <summary>
    /// A circle enclosing a shape in its own space. Rotation-invariant, cheap, and exact for symmetric shapes;
    /// polygonal shapes use the center of their bounding box and their farthest vertex.
    /// </summary>
    public static (Vector2f Center, float Radius) CalculateBoundingCircle(Shape2D shape)
    {
        Ensure.NotNull(shape);
        return shape switch
        {
            Circle2D circle => (circle.Center, circle.Radius),
            Ellipse2D ellipse => (ellipse.Center, Math.Max(ellipse.Radii.X, ellipse.Radii.Y)),
            Capsule2 capsule => (capsule.Center, float.IsFinite(capsule.Diameter) ? capsule.Diameter / 2
                : (float)(Vector2d.Distance(capsule.Start.ToVector2d(), capsule.End.ToVector2d()) / 2 + capsule.Radius)),
            RoundedRectangle2D rounded => (rounded.Center, (float)(new Vector2d(rounded.InnerHalfSize).Length() + rounded.Radius)),
            Rectangle2D rectangle => (rectangle.Center, (float)new Vector2d(rectangle.HalfSize).Length()),
            HalfSpace2D => (Vector2f.Zero, float.PositiveInfinity),
            CompositeShape2D composite => CompositeBoundingCircle(composite),
            AxisAlignedRectangle2D or Triangle2D or ConvexPolygon2D or SimplePolygon2D => PolygonalBoundingCircle(shape),
        };
    }

    internal static (Vector2f Center, float Radius) BoundingCircleFromPoints(ReadOnlySpan<Vector2f> points)
    {
        var bounds = Rect2f.FromPoints(points);
        var center = bounds.Center;
        var centerWide = center.ToVector2d();
        var radiusSquared = 0d;
        foreach (var point in points)
        {
            radiusSquared = Math.Max(radiusSquared, Vector2d.DistanceSquared(centerWide, point.ToVector2d()));
        }

        return (center, (float)Math.Sqrt(radiusSquared));
    }

    private static Rect2f CircleTransformed(Circle2D circle, Vector2d xAxis, Vector2d yAxis, Vector2d translation, float scale)
    {
        var center = xAxis * circle.Center.X + yAxis * circle.Center.Y + translation;
        var extent = new Vector2d((double)circle.Radius * scale);
        return OutwardRoundedBox(center - extent, center + extent);
    }

    private static Rect2f EllipseTransformed(Ellipse2D ellipse, Vector2d xAxis, Vector2d yAxis, Vector2d translation)
    {
        var center = xAxis * ellipse.Center.X + yAxis * ellipse.Center.Y + translation;
        var xRadius = (xAxis * ellipse.Axis.X + yAxis * ellipse.Axis.Y) * ellipse.Radii.X;
        var perp = ellipse.Frame.Perp;
        var yRadius = (xAxis * perp.X + yAxis * perp.Y) * ellipse.Radii.Y;
        var extent = new Vector2d(new Vector2d(xRadius.X, yRadius.X).Length(), new Vector2d(xRadius.Y, yRadius.Y).Length());
        return OutwardRoundedBox(center - extent, center + extent);
    }

    private static Rect2f HalfSpaceTransformed(HalfSpace2D halfSpace, Similarity2D pose)
    {
        var (normal, offset) = ShapeTransforms2D.HalfSpace(halfSpace, pose);
        return HalfSpaceBounds(normal, offset);
    }

    private static Rect2f HalfSpaceBounds(Vector2f normal, float offset)
    {
        // A linear coordinate has a finite bound on a half-space only when the boundary is strictly axis-aligned.
        if (normal == Vector2f.UnitX)
            return Rect2f.CreateUnbounded(new(float.NegativeInfinity, float.NegativeInfinity), new(offset, float.PositiveInfinity));
        if (normal == -Vector2f.UnitX)
            return Rect2f.CreateUnbounded(new(-offset, float.NegativeInfinity), new(float.PositiveInfinity, float.PositiveInfinity));
        if (normal == Vector2f.UnitY)
            return Rect2f.CreateUnbounded(new(float.NegativeInfinity, float.NegativeInfinity), new(float.PositiveInfinity, offset));
        if (normal == -Vector2f.UnitY)
            return Rect2f.CreateUnbounded(new(float.NegativeInfinity, -offset), new(float.PositiveInfinity, float.PositiveInfinity));

        return Rect2f.Unbounded;
    }

    private static (Vector2f Center, float Radius) CompositeBoundingCircle(CompositeShape2D composite)
    {
        var center = Calculate(composite).Center;
        var radius = 0f;
        foreach (var part in composite.Parts)
        {
            var (partCenter, partRadius) = CalculateBoundingCircle(part);
            radius = Math.Max(radius, Vector2f.Distance(center, partCenter) + partRadius);
        }
        return (center, radius);
    }

    private static (Vector2f Center, float Radius) PolygonalBoundingCircle(Shape2D shape)
    {
        var count = shape.GetOutlineVertCount();
        Span<Vector2f> vertices = count <= 64 ? stackalloc Vector2f[count] : new Vector2f[count];
        shape.GetOutlineVerts(vertices);
        return BoundingCircleFromPoints(vertices);
    }

    private static Rect2f TransformedBox(Rect2f bounds, Vector2d xAxis, Vector2d yAxis, Vector2d translation)
    {
        if (!bounds.IsFinite)
        {
            return Rect2f.Unbounded;
        }

        var fromMinX = xAxis * bounds.Min.X;
        var fromMaxX = xAxis * bounds.Max.X;
        var fromMinY = yAxis * bounds.Min.Y;
        var fromMaxY = yAxis * bounds.Max.Y;
        var min = Vector2d.Min(fromMinX, fromMaxX) + Vector2d.Min(fromMinY, fromMaxY) + translation;
        var max = Vector2d.Max(fromMinX, fromMaxX) + Vector2d.Max(fromMinY, fromMaxY) + translation;
        return OutwardRoundedBox(min, max);
    }

    internal static Rect2f OutwardRoundedBox(Vector2d min, Vector2d max) =>
        Rect2f.CreateUnbounded(new(Lower(min.X), Lower(min.Y)), new(Upper(max.X), Upper(max.Y)));

    private static float Lower(double value)
    {
        var result = (float)value;
        return result > value ? MathF.BitDecrement(result) : result;
    }

    private static float Upper(double value)
    {
        var result = (float)value;
        return result < value ? MathF.BitIncrement(result) : result;
    }

    private static Rect2f Composite(ReadOnlySpan<Shape2D> parts)
    {
        var bounds = Calculate(parts[0]);
        foreach (var part in parts[1..])
        {
            bounds = bounds.Union(Calculate(part));
        }

        return bounds;
    }
}
