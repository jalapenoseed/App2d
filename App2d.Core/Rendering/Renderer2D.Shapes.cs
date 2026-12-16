using App2d.Core.Collision;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Intersection;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Rendering.Characters;
using App2d.Core.Rendering.Textures;
using App2d.Core.Validation;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Immutable;
using System.Numerics;

namespace App2d.Rendering;

public sealed partial class Renderer2D
{
    private LayeredMesh? _surfaceMesh;

    /// <summary>Draws a single finite outline, with optional local markings and vertex effects, in scene order.</summary>
    public void Draw(Shape2D shape, RenderMaterial2D material, Matrix3x2 localToWorld,
        ImmutableArray<RenderEffect2D> effects = default)
    {
        RequireFrame();
        Ensure.NotNull(shape);
        Ensure.NotNull(material);
        Ensure.Finite(localToWorld);
        var matrix = View.LocalToDevice(localToWorld);
        var surface = _surfaceMesh ??= new(256);
        surface.Clear();
        surface.PixelsPerUnit = MathF.Max(matrix.X.Length(), matrix.Y.Length());
        ShapePainter2D.Paint(surface, shape, material, Frame3D.Identity, effects, _effectTime);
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

    /// <summary>Draws a local shape with the same material and placement it would have in a scene.</summary>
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

    /// <summary>Draws a shape in world coordinates, with a fill, an outline, or both.</summary>
    public void DrawShape(Shape2D shape, Color4b? fillColor = null, Color4b? outlineColor = null,
        float screenStrokeWidth = 2f) =>
        DrawShape(shape, Matrix3x2.Identity, fillColor, outlineColor, screenStrokeWidth);

    /// <summary>Draws a local shape through a local-to-world transform.</summary>
    public void DrawShape(Shape2D shape, Matrix3x2 localToWorld, Color4b? fillColor = null, Color4b? outlineColor = null, float screenStrokeWidth = 2f)
    {
        RequireFrame();
        Ensure.NotNull(shape);
        ValidateShapeStyle(fillColor, outlineColor, screenStrokeWidth);
        Ensure.Finite(localToWorld);
        var bounds = ShapeBounds2D.Calculate(shape);
        var matrix = View.LocalToDevice(localToWorld);
        DrawShapeCore(shape, matrix, bounds, fillColor, outlineColor, screenStrokeWidth);
    }

    /// <summary>Draws a local shape through a similarity pose.</summary>
    public void DrawShape(Shape2D shape, Similarity2D pose, Color4b? fillColor = null, Color4b? outlineColor = null, float screenStrokeWidth = 2f)
    {
        pose.Validate();
        DrawShape(shape, pose.ToMatrix(), fillColor, outlineColor, screenStrokeWidth);
    }

    /// <summary>Draws the shape and pose of a collider.</summary>
    public void DrawShape(Collider2D item, Color4b? fillColor = null, Color4b? outlineColor = null,
        float screenStrokeWidth = 2f)
    {
        RequireFrame();
        Ensure.NotNull(item);
        ValidateShapeStyle(fillColor, outlineColor, screenStrokeWidth);
        if (IsCulled(item.WorldBounds))
        {
            return;
        }

        var matrix = View.LocalToDevice(item.Pose.ToMatrix());
        DrawShapeCore(item.Shape, matrix, item.LocalBounds, fillColor, outlineColor, screenStrokeWidth);
    }

    /// <summary>Draws the shape and transform of an existing world visual.</summary>
    public void DrawShape(WorldObject2D item, Color4b? fillColor = null, Color4b? outlineColor = null,
        float screenStrokeWidth = 2f)
    {
        RequireFrame();
        Ensure.NotNull(item);
        ValidateShapeStyle(fillColor, outlineColor, screenStrokeWidth);
        if (IsCulled(item.WorldBounds))
        {
            return;
        }

        var matrix = View.LocalToDevice(item.Matrix);
        DrawShapeCore(item.Shape, matrix, item.LocalBounds, fillColor, outlineColor, screenStrokeWidth);
    }

    private void DrawShapeCore(Shape2D shape, Matrix3x2 matrix, Rect2f bounds,
        Color4b? fillColor, Color4b? outlineColor, float width)
    {
        SelectBatch(null, null);
        if (fillColor is { } fill)
        {
            FillShape(shape, matrix, bounds.IsFinite ? bounds : GetVisibleLocalBounds(matrix), new SolidColorShader(fill));
        }

        if (outlineColor is { } outline)
        {
            OutlineShape(shape, matrix, bounds, outline, width);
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

    public void DrawShapeOutline(Collider2D item, Color4b color, float screenStrokeWidth = 2f) =>
        DrawShape(item, outlineColor: color, screenStrokeWidth: screenStrokeWidth);

    public void DrawShapeOverlay(Collider2D item, Color4b fillColor, Color4b outlineColor, float screenStrokeWidth = 2f) =>
        DrawShape(item, fillColor, outlineColor, screenStrokeWidth);

    public void DrawShapeOutline(WorldObject2D item, Color4b color, float screenStrokeWidth = 2f) =>
        DrawShape(item, outlineColor: color, screenStrokeWidth: screenStrokeWidth);

    public void DrawShapeOverlay(WorldObject2D item, Color4b fillColor, Color4b outlineColor, float screenStrokeWidth = 2f) =>
        DrawShape(item, fillColor, outlineColor, screenStrokeWidth);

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

    /// <summary>Draws an indexed triangle mesh. The outline follows edges used by exactly one triangle.</summary>
    public void DrawTriangleMesh(TriangleMesh2D mesh, Color4b? fillColor = null, Color4b? outlineColor = null,
        float screenStrokeWidth = 2f) =>
        DrawTriangleMesh(mesh, Matrix3x2.Identity, fillColor, outlineColor, screenStrokeWidth);

    /// <summary>Draws an indexed mesh through a local-to-world transform.</summary>
    public void DrawTriangleMesh(TriangleMesh2D mesh, Matrix3x2 localToWorld, Color4b? fillColor = null,
        Color4b? outlineColor = null, float screenStrokeWidth = 2f)
    {
        RequireFrame();
        Ensure.NotNull(mesh);
        ValidateShapeStyle(fillColor, outlineColor, screenStrokeWidth);
        Ensure.Finite(localToWorld);
        SelectBatch(null, null);
        var matrix = View.LocalToDevice(localToWorld);
        if (fillColor is { } fill)
        {
            DrawMeshCore(mesh, matrix, mesh.Bounds, new SolidColorShader(fill));
        }
        if (outlineColor is not { } outline)
        {
            return;
        }

        foreach (var edge in mesh.BoundarySegments)
        {
            StrokeSegment(edge, matrix, outline, screenStrokeWidth);
        }
    }

    /// <summary>Draws a finite world-space segment with pixel-sized width and optional caps.</summary>
    public void DrawWorldSegment(Vector2f start, Vector2f end, Color4b color,
        float screenStrokeWidth = 2f, LineCap2D cap = LineCap2D.Butt)
    {
        RequireFrame();
        Ensure.Finite(start);
        Ensure.Finite(end);
        Ensure.Positive(screenStrokeWidth);
        ValidateLineCap(cap);
        SelectBatch(null, null);
        Line(View.WorldToDevice(start), View.WorldToDevice(end), color, screenStrokeWidth, cap, cap);
    }

    /// <summary>Draws a segment with width specified in world units, scaling with camera zoom.</summary>
    public void DrawWorldThickSegment(Vector2f start, Vector2f end, float worldWidth, Color4b color,
        LineCap2D cap = LineCap2D.Butt) =>
        DrawWorldThickSegment(start, end, worldWidth, worldWidth, color, cap, cap);

    /// <summary>Draws a tapered segment with start and end widths specified in world units, scaling with camera zoom.</summary>
    public void DrawWorldThickSegment(Vector2f start, Vector2f end, float startWorldWidth, float endWorldWidth,
        Color4b color, LineCap2D startCap = LineCap2D.Butt, LineCap2D endCap = LineCap2D.Butt)
    {
        RequireFrame();
        Ensure.Finite(start);
        Ensure.Finite(end);
        Ensure.Positive(startWorldWidth);
        Ensure.Positive(endWorldWidth);
        ValidateLineCap(startCap);
        ValidateLineCap(endCap);
        SelectBatch(null, null);
        var ppu = View.PixelsPerWorldUnit;
        Line(View.WorldToDevice(start), View.WorldToDevice(end), color,
            Math.Max(1f, startWorldWidth * ppu), Math.Max(1f, endWorldWidth * ppu), startCap, endCap);
    }

    /// <summary>Draws the visible part of an infinite world-space line.</summary>
    public void DrawWorldLine(Line2D line, Color4b color, float screenStrokeWidth = 2f)
    {
        RequireFrame();
        if (!line.IsValid)
        {
            throw new ArgumentException("The line needs a valid direction.", nameof(line));
        }

        Ensure.Positive(screenStrokeWidth);
        var deviceLine = Line2D.Create(View.WorldToDevice(line.Origin),
            Vector2f.TransformNormal(line.Direction, View.WorldToDeviceMatrix));
        if (!deviceLine.TryClipToRectangle(PaddedDeviceBounds(screenStrokeWidth), out var start, out var end))
        {
            return;
        }

        SelectBatch(null, null);
        Line(start, end, color, screenStrokeWidth);
    }

    /// <summary>Draws the visible part of a world-space ray. Its origin can have a cap.</summary>
    public void DrawWorldRay(Ray2D ray, Color4b color, float screenStrokeWidth = 2f,
        LineCap2D originCap = LineCap2D.Butt)
    {
        RequireFrame();
        if (!ray.IsValid)
        {
            throw new ArgumentException("The ray needs a valid direction.", nameof(ray));
        }

        Ensure.Positive(screenStrokeWidth);
        ValidateLineCap(originCap);
        var deviceOrigin = View.WorldToDevice(ray.Origin);
        var bounds = PaddedDeviceBounds(screenStrokeWidth);
        var deviceRay = Ray2D.Create(deviceOrigin,
            Vector2f.TransformNormal(ray.Direction, View.WorldToDeviceMatrix));
        if (!deviceRay.TryClipToRectangle(bounds, out var start, out var end))
        {
            return;
        }

        SelectBatch(null, null);
        Line(start, end, color, screenStrokeWidth, bounds.Contains(deviceOrigin) ? originCap : LineCap2D.Butt);
    }

    private Rect2f PaddedDeviceBounds(float width)
    {
        var padding = width * 0.5f + 1f;
        return Rect2f.Create(View.TargetBounds.Min - new Vector2f(padding).ToVector2f(), View.TargetBounds.Max + new Vector2f(padding).ToVector2f());
    }

    private static void ValidateShapeStyle(Color4b? fillColor, Color4b? outlineColor, float width)
    {
        if (fillColor is null && outlineColor is null)
        {
            throw new ArgumentException("Provide a fill color, an outline color, or both.", nameof(fillColor));
        }

        if (outlineColor is not null)
        {
            Ensure.Positive(width);
        }
    }

    private static void ValidateLineCap(LineCap2D cap)
    {
        if (cap is < LineCap2D.Butt or > LineCap2D.Round)
        {
            throw new ArgumentOutOfRangeException(nameof(cap));
        }
    }

}
