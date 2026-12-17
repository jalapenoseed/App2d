using App2d.Core.Collision;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Textures;
using App2d.Core.Validation;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Immutable;
using System.Numerics;

namespace App2d.Rendering;

public sealed partial class Renderer2D
{
    private LayeredMesh? _surfaceMesh;

    /// <summary>Draws a shape with a material (fill and/or outline), optional local-to-world transform, and optional local surface effects.</summary>
    public void Draw(Shape2D shape, RenderMaterial2D material, Matrix3x2 localToWorld,
        ImmutableArray<RenderEffect2D> effects = default)
    {
        RequireFrame();
        Ensure.NotNull(shape);
        Ensure.NotNull(material);
        Ensure.Finite(localToWorld);
        var matrix = View.LocalToDevice(localToWorld);
        if (effects.IsDefaultOrEmpty)
        {
            DrawMaterialShape(shape, matrix, ShapeBounds2D.Calculate(shape), material);
            return;
        }

        var surface = _surfaceMesh ??= new(256);
        surface.Clear();
        surface.PixelsPerUnit = MathF.Max(matrix.X.Length(), matrix.Y.Length());
        var surfaceMaterial = material.OutlineUnits == StrokeUnits2D.Pixels
            && material.Outline is { Width: > 0 and var pixelWidth } outline
            && surface.PixelsPerUnit > 0
            ? material with { Outline = outline with { Width = pixelWidth / surface.PixelsPerUnit, Units = StrokeUnits2D.World } }
            : material;
        ShapePainter2D.Paint(surface, shape, surfaceMaterial, Frame3D.Identity, effects, _effectTime);
        SelectBatch(null, null);
        var vertices = surface.Vertices;
        for (var i = 0; i < vertices.Length; i += 3)
            Triangle(Placed(vertices[i]), Placed(vertices[i + 1]), Placed(vertices[i + 2]));

        VertexPositionColorTexture Placed(LayeredVertex vertex) =>
            Vertex(Vector2f.Transform(vertex.Position.XY, matrix), vertex.Color);
    }

    /// <summary>Draws a shape authored directly in world coordinates.</summary>
    public void Draw(Shape2D shape, RenderMaterial2D material, ImmutableArray<RenderEffect2D> effects = default) =>
        Draw(shape, material, Matrix3x2.Identity, effects);

    /// <summary>Draws the shape and pose of a collider with a material (such as a debug overlay).</summary>
    public void Draw(Collider2D collider, RenderMaterial2D material)
    {
        RequireFrame();
        Ensure.NotNull(collider);
        Ensure.NotNull(material);
        if (!IsCulled(collider.WorldBounds))
        {
            DrawMaterialShape(collider.Shape, View.LocalToDevice(collider.Pose.ToMatrix()), collider.LocalBounds, material);
        }
    }

    /// <summary>Draws the shape and transform of an existing world visual with an override material.</summary>
    public void Draw(WorldObject2D worldObject, RenderMaterial2D material)
    {
        RequireFrame();
        Ensure.NotNull(worldObject);
        Ensure.NotNull(material);
        if (!IsCulled(worldObject.WorldBounds))
        {
            DrawMaterialShape(worldObject.Shape, View.LocalToDevice(worldObject.Matrix), worldObject.LocalBounds, material);
        }
    }

    /// <summary>Draws a local shape with the same shader and placement it would have in a scene.</summary>
    public void Draw(Shape2D shape, Matrix3x2 localToWorld, IShader2D material)
    {
        RequireFrame();
        Ensure.NotNull(shape);
        Ensure.NotNull(material);
        Ensure.Finite(localToWorld);
        DrawMaterial(shape, View.LocalToDevice(localToWorld), ShapeBounds2D.Calculate(shape), material);
    }

    private void DrawMaterial(Shape2D shape, Matrix3x2 matrix, Rect2f localBounds, IShader2D material)
    {
        switch (material)
        {
            case Core.Objects.ObjectShader2D placed:
                DrawObject(placed, matrix);
                return;
            case SpriteShader2D:
                Ensure.Finite(localBounds.Min);
                Ensure.Finite(localBounds.Max);
                break;
        }

        SelectMaterial(material);
        FillShape(shape, matrix, localBounds.IsFinite ? localBounds : GetVisibleLocalBounds(matrix), material);
    }

    private void DrawMaterialShape(Shape2D shape, Matrix3x2 matrix, Rect2f bounds, RenderMaterial2D material)
    {
        SelectBatch(null, null);
        if (material.ToShader() is { } shader)
        {
            FillShape(shape, matrix, bounds.IsFinite ? bounds : GetVisibleLocalBounds(matrix), shader);
        }

        if (material.Edge is { } edge)
        {
            if (material.OutlineUnits == StrokeUnits2D.Pixels)
            {
                OutlineShape(shape, matrix, bounds, edge.Color, edge.Width);
            }
            else
            {
                var pixelsPerUnit = MathF.Sqrt(MathF.Abs(matrix.GetDeterminant()));
                OutlineShape(shape, matrix, bounds, edge.Color, Math.Max(1f, edge.Width * pixelsPerUnit), LineCap2D.Round);
            }
        }
    }

    /// <summary>
    /// Draws a level object's shapes in order, each filled and then outlined. An outline's width is in the object's own units
    /// and goes through the same transform as the shape, so it grows with the object and the camera; it never thins below a pixel.
    /// </summary>
    private void DrawObject(Core.Objects.ObjectShader2D placed, Matrix3x2 matrix)
    {
        SelectBatch(null, null);
        var pixelsPerUnit = MathF.Sqrt(MathF.Abs(matrix.GetDeterminant()));
        foreach (var paint in placed.Paints)
        {
            if (paint.Fill is { } fill) FillShape(paint.Shape, matrix, paint.Bounds, fill);
            // Rounding each corner closes the gap two butt ends leave on the outside of a wide outline.
            if (paint.Outline is { } outline) OutlineShape(paint.Shape, matrix, paint.Bounds, outline, Math.Max(1f, paint.OutlineWidth * pixelsPerUnit), LineCap2D.Round);
        }
    }

    private void FillShape(Shape2D shape, Matrix3x2 matrix, Rect2f bounds, IShader2D shader)
    {
        if (shape is CompositeShape2D composite)
        {
            foreach (var part in composite.Parts)
            {
                FillShape(part, matrix, bounds, shader);
            }

            return;
        }
        if (shape is SimplePolygon2D polygon && polygon.Mesh.TriangleCount >= RetainedShapeTriangleThreshold
            && TryGetMeshStyle(shader, out _))
        {
            DrawMeshCore(polygon.Mesh, matrix, bounds, shader);
            return;
        }
        Span<Vector2f> points = stackalloc Vector2f[260];
        var hasFirst = false;
        var firstPoint = Vector2f.Zero;
        var firstVertex = default(VertexPositionColorTexture);
        foreach (var triangle in shape.Triangles(points, shape.RoundSegmentsFor(matrix), clipBounds: bounds))
        {
            if (!hasFirst || firstPoint != triangle.A)
            {
                firstPoint = triangle.A;
                firstVertex = MaterialVertex(firstPoint, matrix, bounds, shader);
                hasFirst = true;
            }
            Triangle(firstVertex,
                MaterialVertex(triangle.B, matrix, bounds, shader), MaterialVertex(triangle.C, matrix, bounds, shader));
        }
    }

    /// <summary>Strokes a shape's outline at a width in device pixels. <paramref name="join"/> caps the start of every segment, which on a closed outline is every corner once.</summary>
    private void OutlineShape(Shape2D shape, Matrix3x2 matrix, Rect2f bounds, Color4b color, float width, LineCap2D join = LineCap2D.Butt)
    {
        if (shape is CompositeShape2D composite)
        {
            foreach (var part in composite.Parts)
            {
                OutlineShape(part, matrix, bounds, color, width, join);
            }

            return;
        }
        Span<Vector2f> points = stackalloc Vector2f[260];
        foreach (var segment in shape.OutlineSegments(points, shape.RoundSegmentsFor(matrix),
            clipBounds: bounds.IsFinite ? bounds : GetVisibleLocalBounds(matrix)))
        {
            var (start, end) = segment.TransformedBy(matrix);
            Line(start, end, color, width, join, LineCap2D.Butt);
        }
    }

    /// <summary>Draws a finite world-space segment with width in device pixels or world units, and optional caps.</summary>
    public void DrawWorldSegment(Vector2f start, Vector2f end, Color4b color,
        float strokeWidth = 2f, LineCap2D cap = LineCap2D.Butt, StrokeUnits2D units = StrokeUnits2D.Pixels)
    {
        RequireFrame();
        Ensure.Finite(start);
        Ensure.Finite(end);
        var width = DeviceStrokeWidth(strokeWidth, units);
        ValidateLineCap(cap);
        SelectBatch(null, null);
        Line(View.WorldToDevice(start), View.WorldToDevice(end), color, width, cap, cap);
    }

    /// <summary>Draws a world-space circle outline with width in device pixels or world units.</summary>
    public void DrawWorldCircle(Vector2f center, float radius, Color4b color,
        float strokeWidth = 2f, StrokeUnits2D units = StrokeUnits2D.Pixels)
    {
        RequireFrame();
        Ensure.NonNegative(radius);
        var width = DeviceStrokeWidth(strokeWidth, units);
        SelectBatch(null, null);
        Span<Vector2f> points = stackalloc Vector2f[128];
        var segments = ShapeTessellation2D.CurveSegments(radius, View.WorldToDeviceMatrix);
        VertexGenerator2D.WriteCircle(points[..segments], center, radius);
        StrokePolygon(points[..segments], View.WorldToDeviceMatrix, color, width);
    }

    /// <summary>Draws a world-space polyline with width in device pixels or world units, and optional endpoint caps.</summary>
    public void DrawWorldPolyline(ReadOnlySpan<Vector2f> points, Color4b color,
        float strokeWidth = 2f, LineCap2D cap = LineCap2D.Butt, StrokeUnits2D units = StrokeUnits2D.Pixels)
    {
        RequireFrame();
        var width = DeviceStrokeWidth(strokeWidth, units);
        ValidateLineCap(cap);
        foreach (var point in points)
        {
            Ensure.Finite(point, nameof(points));
        }

        SelectBatch(null, null);
        for (var i = 1; i < points.Length; i++)
        {
            Line(View.WorldToDevice(points[i - 1]), View.WorldToDevice(points[i]), color, width,
                i == 1 ? cap : LineCap2D.Butt,
                i == points.Length - 1 ? cap : LineCap2D.Butt);
        }
    }

    /// <summary>Draws a transient convex world-space polygon without creating a scene object.</summary>
    public void DrawWorldConvexPolygon(ReadOnlySpan<Vector2f> points, Color4b color) =>
        DrawWorldConvexPolygon(points, color, null, 0f);

    /// <summary>Draws a transient convex world-space polygon with optional fill and outline.</summary>
    public void DrawWorldConvexPolygon(ReadOnlySpan<Vector2f> points, Color4b? fillColor,
        Color4b? outlineColor = null, float strokeWidth = 0f, StrokeUnits2D units = StrokeUnits2D.World)
    {
        RequireFrame();
        Ensure.ThrowIfTooShort(points, 3);
        if (fillColor is null && outlineColor is null)
        {
            throw new ArgumentException("Provide a fill color, an outline color, or both.", nameof(fillColor));
        }

        foreach (var point in points)
        {
            Ensure.Finite(point, nameof(points));
        }

        SelectBatch(null, null);
        var matrix = View.WorldToDeviceMatrix;
        if (fillColor is { } fill)
        {
            foreach (var triangle in MeshTopology.TriangleFan(points))
            {
                Triangle(
                    Vertex(Vector2f.Transform(triangle.A, matrix), fill),
                    Vertex(Vector2f.Transform(triangle.B, matrix), fill),
                    Vertex(Vector2f.Transform(triangle.C, matrix), fill));
            }
        }

        if (outlineColor is { } outline && strokeWidth > 0f)
        {
            StrokePolygon(points, matrix, outline, DeviceStrokeWidth(strokeWidth, units));
        }
    }

    private float DeviceStrokeWidth(float width, StrokeUnits2D units)
    {
        Ensure.Positive(width);
        return units switch
        {
            StrokeUnits2D.Pixels => width,
            StrokeUnits2D.World => Math.Max(1f, width * View.PixelsPerWorldUnit),
            _ => throw new ArgumentOutOfRangeException(nameof(units))
        };
    }

    private static void ValidateLineCap(LineCap2D cap)
    {
        if (cap is < LineCap2D.Butt or > LineCap2D.Round)
        {
            throw new ArgumentOutOfRangeException(nameof(cap));
        }
    }
}
