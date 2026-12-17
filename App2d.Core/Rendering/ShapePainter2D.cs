using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using System.Collections.Immutable;
using System.Numerics;

namespace App2d.Core.Rendering;

/// <summary>Paints one finite outline on the mesh's current layer. Effects work in the shape's local coordinates.</summary>
public static class ShapePainter2D
{
    public static void Paint(LayeredMesh mesh, Shape2D shape, RenderMaterial2D material, Frame3D placement,
        ImmutableArray<RenderEffect2D> effects = default, float time = 0)
    {
        var segments = Segments(shape, mesh.PixelsPerUnit, placement.XAxis, placement.YAxis);
        if (!effects.IsDefaultOrEmpty)
        {
            PaintSurface(mesh, shape, material, effects, placement, time, segments);
            return;
        }
        if (material.FillColor is { } fill)
        {
            var first = mesh.Count;
            mesh.Fill(shape, placement, fill, segments);
            mesh.ApplyGradient(first, material, fill, placement.YAxis);
        }
        if (material.Edge is { } edge) mesh.Outline(shape, placement, edge.Color, edge.Width, segments);
    }

    internal const int RoundSegments = 48;

    private static int Segments(Shape2D shape, float pixelsPerUnit, Vector3f xAxis, Vector3f yAxis)
    {
        if (pixelsPerUnit == 0 || shape is not (Circle2D or Ellipse2D or Capsule2)) return RoundSegments;
        var scale = MathF.Sqrt(MathF.Max(xAxis.LengthSquared(), yAxis.LengthSquared()));
        return Math.Min(RoundSegments, shape.RoundSegmentsFor(Matrix3x2.CreateScale(pixelsPerUnit * scale)));
    }

    private static void PaintSurface(LayeredMesh mesh, Shape2D shape, RenderMaterial2D material,
        ImmutableArray<RenderEffect2D> effects, Frame3D placement, float time, int segments)
    {
        var surface = PreparedSurface2D.For(shape, effects, segments);
        var points = mesh.SurfacePoints(surface.Outline.Length);
        for (var i = 0; i < points.Length; i++)
            points[i] = placement.TransformPoint(new(surface.DeformPoint(surface.Outline[i], time), 0));

        if (material.FillColor is { } fill)
        {
            var first = mesh.Count;
            foreach (var (a, b, c) in surface.Topology)
                mesh.Triangle(points[a], points[b], points[c], fill);
            mesh.ApplyGradient(first, material, fill, placement.YAxis);
        }
        surface.Emit(mesh, points);
        if (material.Edge is { } edge)
            mesh.Polyline(points, edge.Width, edge.Color, closed: true, -LayeredMesh.InkLift);
    }
}
