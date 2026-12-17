using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Transforms;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Rendering;
using App2d.Core.Geometry.Primitives.Operations;

namespace App2d.Views.Level;

/// <summary>A frozen piece of cut foliage: a blade sliver or a flower petal, in world space at release.</summary>
public sealed class VegetationBladeTip
{
    private readonly VegetationTipPolygon[] _polygons;
    private readonly Rect2f _localBounds;
    public Vector2f ReleasePosition { get; }

    internal VegetationBladeTip(IReadOnlyList<VegetationTipPolygon> polygons)
    {
        var bounds = Rect2f.FromPoints(polygons.SelectMany(static polygon => polygon.Points));
        ReleasePosition = bounds.Center;
        _localBounds = bounds.TranslatedBy(-ReleasePosition);
        _polygons = [.. polygons.Select(p => p with { Points = [.. p.Points.Select(point => point - ReleasePosition)] })];
    }

    public Rect2f WorldBounds(Vector2f position, float rotation) =>
        _localBounds.TransformedBy(new RigidTransform2D(position, rotation).Matrix);

    public void Render(Renderer2D renderer, Vector2f position, float rotation, float opacity)
    {
        var transform = new RigidTransform2D(position, rotation).Matrix;
        Span<Vector2f> points = stackalloc Vector2f[16];
        Span<Vector2f> ring = stackalloc Vector2f[17];
        foreach (var polygon in _polygons)
        {
            var world = points[..polygon.Points.Length];
            VertexTransforms2D.Transform(polygon.Points, world, transform);

            renderer.DrawWorldConvexPolygon(world, polygon.Fill.ScaleAlpha(opacity));
            if (polygon.Outline is not { } outline)
            {
                continue;
            }

            var closed = ring[..(world.Length + 1)];
            world.CopyTo(closed);
            closed[^1] = world[0];
            renderer.DrawWorldPolyline(closed, outline.ScaleAlpha(opacity), polygon.OutlineWidth, units: StrokeUnits2D.World);
        }
    }
}

/// <summary>One convex piece of a clipping; an outline draws it in ink like the living plant (width in world units).</summary>
internal readonly record struct VegetationTipPolygon(Vector2f[] Points, Color4b Fill, Color4b? Outline, float OutlineWidth);
