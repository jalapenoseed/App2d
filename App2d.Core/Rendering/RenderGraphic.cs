using App2d.Core.Geometry;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Curves;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Curves;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace App2d.Core.Rendering;

/// <summary>Frame-varying inputs supplied when painting a <see cref="RenderGraphic"/>.</summary>
public readonly record struct RenderContext(float Time = 0, string? State = null)
{
    public RenderContext WithState(string? state) => new(Time, state);
}

/// <summary>Paints procedural or animated 2D/3D artwork into <paramref name="mesh"/> at <paramref name="placement"/> and <paramref name="layer"/>.</summary>
public delegate void GraphicPaintAction(LayeredMesh mesh, Frame3D placement, float layer, in RenderContext context);

/// <summary>
/// A self-contained visual definition in local coordinates: 2D shapes, stroked curves and paths, 2D extrusions, shaded 3D solids,
/// composite groups, or dynamic/state-driven artwork. Can be drawn standalone in the world or UI, or mounted onto a skeleton bone.
/// </summary>
public abstract record RenderGraphic : IValidatable
{
    public static RenderGraphic Empty { get; } = new EmptyGraphic();

    public virtual string? Name { get; init; }
    public virtual bool IsEmpty => false;
    /// <summary>Whether every primitive in this graphic lies flat in local XY (no 3D extrusion or solid depth).</summary>
    public virtual bool IsPlanar => true;
    public virtual bool HasVertexEffects => false;
    public abstract Rect2f Bounds { get; }

    /// <summary>Whether this graphic recognizes <paramref name="state"/> (the empty string always hides stateful graphics).</summary>
    public virtual bool HasState(string state) => state.Length == 0;

    public abstract void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default);

    public virtual void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default) =>
        Paint(mesh, Frame3D.FromPlanar(placement), layer, in context);

    /// <summary>Appends representative 2D outline points for planar height and extent queries.</summary>
    public virtual void TraceOutline(Frame2D placement, List<Vector2f> points)
    {
        var b = Bounds;
        if (!b.IsFinite) return;
        points.Add(placement.TransformPoint(b.Min));
        points.Add(placement.TransformPoint(new(b.Max.X, b.Min.Y)));
        points.Add(placement.TransformPoint(b.Max));
        points.Add(placement.TransformPoint(new(b.Min.X, b.Max.Y)));
    }

    public abstract void Validate();

    /// <summary>Re-colors or re-styles materials and render effects without altering geometry.</summary>
    public virtual RenderGraphic MapStyle(
        Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
        Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) => this;

    /// <summary>Appends human-readable piece descriptions and materials for editor inspection.</summary>
    public virtual void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into) { }

    /// <summary>Applies a local 2D similarity transform (scaling extrusion/solid depth uniformly) and/or layer offset.</summary>
    public RenderGraphic Transformed(Similarity2D transform, float layerOffset = 0)
    {
        transform.Validate();
        Ensure.Finite(layerOffset);
        if (IsEmpty || (transform == Similarity2D.Identity && layerOffset == 0)) return this;
        if (this is TransformedGraphic existing)
        {
            var combined = existing.Transform.Then(transform);
            var totalLayer = existing.LayerOffset + layerOffset;
            return combined == Similarity2D.Identity && totalLayer == 0
                ? existing.Inner
                : new TransformedGraphic(existing.Inner, combined, totalLayer) { Name = Name ?? existing.Name };
        }
        return new TransformedGraphic(this, transform, layerOffset) { Name = Name };
    }

    public RenderGraphic WithLayerOffset(float layerOffset) => Transformed(Similarity2D.Identity, layerOffset);

    /// <summary>Embeds a 2D similarity transform in 3D, scaling Z uniformly and preserving +Z direction under X reflection.</summary>
    public static Frame3D Place(Frame3D parent, Similarity2D local)
    {
        if (local == Similarity2D.Identity) return parent;
        var frame = new Frame3D(new(local.Translation, 0), new(local.XAxis, 0), new(local.YAxis, 0), Vector3f.UnitZ * local.Scale);
        return frame.Then(parent);
    }

    public static Frame2D Place(Frame2D parent, Similarity2D local) =>
        local == Similarity2D.Identity ? parent : local.ToFrame().Then(parent);

    // --- Factory builders ---

    /// <summary>A 2D shape filled and/or outlined, optionally carrying surface effects (when flat) or extruded into a 3D solid.</summary>
    public static RenderGraphic Shape(
        Shape2D shape,
        RenderMaterial2D material,
        float layer = 0,
        float thickness = 0,
        ImmutableArray<RenderEffect2D> effects = default,
        string? name = null) =>
        new ShapeGraphic(shape, material, layer, thickness, effects.IsDefault ? [] : effects) { Name = name };

    /// <summary>A 2D shape extruded along local Z into a shaded, silhouette-inked 3D solid.</summary>
    public static RenderGraphic Extrude(
        Shape2D shape,
        RenderMaterial2D material,
        float thickness,
        float layer = 0,
        string? name = null) =>
        Shape(shape, material, layer, Ensure.Positive(thickness), name: name);

    /// <summary>A stroked polyline in local XY.</summary>
    public static RenderGraphic Path(
        ImmutableArray<Vector2f> points,
        RenderMaterial2D material,
        float layer = 0,
        bool closed = false,
        string? name = null) =>
        new PathGraphic(points, material, layer, closed) { Name = name };

    /// <summary>A stroked 2D curve sampled in local XY.</summary>
    public static RenderGraphic Curve(
        ICurve2D curve,
        RenderMaterial2D material,
        float layer = 0,
        int segments = 24,
        string? name = null)
    {
        Ensure.NotNull(curve);
        Ensure.Positive(segments);
        ImmutableArray<Vector2f> points;
        if (curve is LineSegmentCurve2D line)
        {
            points = [line.Start, line.End];
        }
        else if (curve is PolylineCurve2D polyline)
        {
            points = [.. polyline.Points];
        }
        else
        {
            var sampled = new Vector2f[segments + 1];
            curve.Ops.Sample(sampled);
            points = [.. sampled];
        }
        return Path(points, material, layer, name: name);
    }

    /// <summary>A shaded, crease- and silhouette-inked 3D triangle mesh in local XYZ.</summary>
    public static RenderGraphic Solid(
        IndexedMesh3D solid,
        RenderMaterial2D material,
        float layer = 0,
        string? name = null) =>
        new SolidGraphic(solid, material, layer) { Name = name };

    /// <summary>Combines multiple graphics into a single composite graphic.</summary>
    [OverloadResolutionPriority(1)]
    public static RenderGraphic Group(params ReadOnlySpan<RenderGraphic> items)
    {
        var flat = new List<RenderGraphic>(items.Length);
        Flatten(items, flat);
        return flat.Count switch
        {
            0 => Empty,
            1 => flat[0],
            _ => new GroupGraphic([.. flat])
        };
    }

    public static RenderGraphic Group(ImmutableArray<RenderGraphic> items) =>
        items.IsDefaultOrEmpty ? Empty : Group(items.AsSpan());

    /// <summary>Selects one of several named graphics from <see cref="RenderContext.State"/> (empty state hides).</summary>
    public static RenderGraphic States(string defaultState, ImmutableDictionary<string, RenderGraphic> states, string? name = null) =>
        new StateGraphic(defaultState, states) { Name = name };

    /// <summary>Shows <paramref name="graphic"/> only when <see cref="RenderContext.State"/> matches <paramref name="shownState"/>.</summary>
    public static RenderGraphic WhenState(string shownState, RenderGraphic graphic, string defaultState = "stowed", string? name = null) =>
        new StateGraphic(
            defaultState,
            ImmutableDictionary<string, RenderGraphic>.Empty
                .Add(defaultState, Empty)
                .SetItem(shownState, graphic))
        { Name = name ?? graphic.Name };

    /// <summary>Procedural or animated artwork evaluated directly into the mesh at paint time with zero allocations.</summary>
    public static RenderGraphic Dynamic(
        Rect2f bounds,
        GraphicPaintAction paint,
        Func<string, bool>? hasState = null,
        bool isPlanar = true,
        string? name = null) =>
        new DynamicGraphic(bounds, paint, hasState, isPlanar) { Name = name };

    // --- Immediate painting primitives for Dynamic graphics and custom painters ---

    public static void PaintShape(
        LayeredMesh mesh,
        Shape2D shape,
        Frame3D placement,
        RenderMaterial2D material,
        float layer = 0,
        ImmutableArray<RenderEffect2D> effects = default,
        float time = 0)
    {
        var previous = mesh.Layer;
        mesh.Layer = layer;
        ShapePainter2D.Paint(mesh, shape, material, placement, effects, time);
        mesh.Layer = previous;
    }

    public static void PaintShape(
        LayeredMesh mesh,
        Shape2D shape,
        Frame2D placement,
        RenderMaterial2D material,
        float layer = 0,
        ImmutableArray<RenderEffect2D> effects = default,
        float time = 0)
    {
        var previous = mesh.Layer;
        mesh.Layer = layer;
        ShapePainter2D.Paint(mesh, shape, material, placement, effects, time);
        mesh.Layer = previous;
    }

    public static void PaintStroke(
        LayeredMesh mesh,
        ReadOnlySpan<Vector2f> localPoints,
        Frame2D placement,
        RenderMaterial2D material,
        float layer = 0,
        bool closed = false)
    {
        if (localPoints.Length < 2) return;
        var previous = mesh.Layer;
        mesh.Layer = layer;
        Span<Vector2f> placed = localPoints.Length <= 64 ? stackalloc Vector2f[localPoints.Length] : new Vector2f[localPoints.Length];
        for (var i = 0; i < localPoints.Length; i++) placed[i] = placement.TransformPoint(localPoints[i]);
        Stroke2D(mesh, placed, material, placement.YAxis, closed);
        mesh.Layer = previous;
    }

    public static void PaintStroke(
        LayeredMesh mesh,
        ReadOnlySpan<Vector2f> localPoints,
        Frame3D placement,
        RenderMaterial2D material,
        float layer = 0,
        bool closed = false)
    {
        if (localPoints.Length < 2) return;
        var previous = mesh.Layer;
        mesh.Layer = layer;
        Span<Vector3f> placed = localPoints.Length <= 64 ? stackalloc Vector3f[localPoints.Length] : new Vector3f[localPoints.Length];
        for (var i = 0; i < localPoints.Length; i++) placed[i] = placement.TransformPoint(new(localPoints[i], 0));
        Stroke3D(mesh, placed, material, placement.YAxis, closed);
        mesh.Layer = previous;
    }

    public static void PaintSolid(
        LayeredMesh mesh,
        IndexedMesh3D solid,
        Frame3D placement,
        RenderMaterial2D material,
        float layer = 0,
        ReadOnlySpan<Vector3f> localVertices = default)
    {
        var previous = mesh.Layer;
        mesh.Layer = layer;
        var edge = material.Edge;
        mesh.Solid(solid, placement, material.FillColor, edge?.Color, edge?.Width ?? 0, DirectionalLight3D.Props,
            localVertices: localVertices, gradientEnd: material.GradientEndColor);
        mesh.Layer = previous;
    }

    /// <summary>Fills an axis-aligned local ellipse directly from the precomputed unit circle with zero allocations.</summary>
    public static void PaintEllipse(
        LayeredMesh mesh,
        Vector2f center,
        Vector2f radii,
        Frame3D placement,
        Color4b color,
        float layer = 0,
        int segments = 24)
    {
        if (radii.X <= 0 || radii.Y <= 0) return;
        var previous = mesh.Layer;
        mesh.Layer = layer;
        var stride = VertexGenerator2D.UnitCircleSegments / segments;
        var circle = VertexGenerator2D.UnitCircle;
        var origin = placement.TransformPoint(new(center, 0));
        var previousRim = placement.TransformPoint(new(center + circle[0] * radii, 0));
        for (var i = 1; i <= segments; i++)
        {
            var dir = stride * i <= VertexGenerator2D.UnitCircleSegments && VertexGenerator2D.UnitCircleSegments % segments == 0
                ? circle[stride * i]
                : Vector2f.FromAngle(i * MathF.Tau / segments);
            var nextRim = placement.TransformPoint(new(center + dir * radii, 0));
            mesh.Triangle(origin, previousRim, nextRim, color);
            previousRim = nextRim;
        }
        mesh.Layer = previous;
    }

    /// <summary>Strokes a local quadratic Bezier curve directly on the stack with zero allocations.</summary>
    public static void PaintQuadraticBezier(
        LayeredMesh mesh,
        Vector2f start,
        Vector2f control,
        Vector2f end,
        Frame3D placement,
        RenderMaterial2D material,
        float layer = 0,
        int segments = 16)
    {
        Ensure.Positive(segments);
        var count = segments + 1;
        Span<Vector2f> points = count <= 64 ? stackalloc Vector2f[count] : new Vector2f[count];
        points[0] = start;
        for (var i = 1; i < segments; i++)
        {
            var t = (float)i / segments;
            var u = 1f - t;
            points[i] = start * (u * u) + control * (2f * u * t) + end * (t * t);
        }
        points[segments] = end;
        PaintStroke(mesh, points, placement, material, layer);
    }

    private static void Stroke2D(LayeredMesh mesh, ReadOnlySpan<Vector2f> points, RenderMaterial2D material, Vector2f localUp, bool closed)
    {
        var width = material.StrokeWidth ?? 0;
        if (material.Edge is { } edge) mesh.Polyline(points, width + edge.Width * 2, edge.Color, closed);
        if (material.FillColor is { } ink && width > 0)
        {
            var first = mesh.Count;
            mesh.Polyline(points, width, ink, closed);
            mesh.ApplyGradient(first, material, ink, new(localUp, 0));
        }
    }

    private static void Stroke3D(LayeredMesh mesh, ReadOnlySpan<Vector3f> points, RenderMaterial2D material, Vector3f localUp, bool closed)
    {
        var width = material.StrokeWidth ?? 0;
        if (material.Edge is { } edge) mesh.Polyline(points, width + edge.Width * 2, edge.Color, closed);
        if (material.FillColor is { } ink && width > 0)
        {
            var first = mesh.Count;
            mesh.Polyline(points, width, ink, closed);
            mesh.ApplyGradient(first, material, ink, localUp);
        }
    }

    private static void Flatten(ReadOnlySpan<RenderGraphic> items, List<RenderGraphic> into)
    {
        foreach (var item in items)
        {
            Ensure.NotNull(item);
            if (item.IsEmpty) continue;
            if (item is GroupGraphic group && group.Name is null) Flatten(group.Items.AsSpan(), into);
            else into.Add(item);
        }
    }

    private sealed record EmptyGraphic : RenderGraphic
    {
        public override bool IsEmpty => true;
        public override Rect2f Bounds => default;
        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default) { }
        public override void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default) { }
        public override void TraceOutline(Frame2D placement, List<Vector2f> points) { }
        public override void Validate() { }
    }

    internal sealed record ShapeGraphic(
        Shape2D Geometry,
        RenderMaterial2D Material,
        float Layer,
        float Thickness,
        ImmutableArray<RenderEffect2D> Effects) : RenderGraphic
    {
        private Derived<IndexedMesh3D> _extruded;
        private Derived<Rect2f> _bounds;

        // Get-only: the kept bounds and extrusion are worked out from these, so `with` must not be able to change them.
        public Shape2D Geometry { get; } = Geometry;
        public float Thickness { get; } = Thickness;

        public IndexedMesh3D? ExtrudedSolid => Thickness <= 0 ? null : _extruded.TryGet(out var solid) ? solid : _extruded.Set(MeshGenerators3D.Extrude(Geometry, Thickness));
        public override bool IsPlanar => Thickness <= 0;
        public override bool HasVertexEffects => HasAnyVertexEffect(Effects);
        public override Rect2f Bounds => _bounds.TryGet(out var bounds) ? bounds : _bounds.Set(ShapeBounds2D.Calculate(Geometry));

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default)
        {
            if (ExtrudedSolid is { } extrusion)
            {
                Ensure.ThrowIf(!Effects.IsDefaultOrEmpty, "Render effects require a flat surface.");
                PaintSolid(mesh, extrusion, placement, Material, layer + Layer);
                return;
            }
            PaintShape(mesh, Geometry, placement, Material, layer + Layer, Effects, context.Time);
        }

        public override void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default)
        {
            if (ExtrudedSolid is { } extrusion)
            {
                Ensure.ThrowIf(!Effects.IsDefaultOrEmpty, "Render effects require a flat surface.");
                PaintSolid(mesh, extrusion, Frame3D.FromPlanar(placement), Material, layer + Layer);
                return;
            }
            PaintShape(mesh, Geometry, placement, Material, layer + Layer, Effects, context.Time);
        }

        public override void TraceOutline(Frame2D placement, List<Vector2f> points)
        {
            var count = Geometry.GetOutlineVertCount(ShapePainter2D.RoundSegments);
            Span<Vector2f> buffer = count <= 64 ? stackalloc Vector2f[count] : new Vector2f[count];
            foreach (var vertex in Geometry.GetOutlineVerts(buffer, ShapePainter2D.RoundSegments))
                points.Add(placement.TransformPoint(vertex));
        }

        public override RenderGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with
            {
                Material = mapMaterial(Material),
                Effects = mapEffect is null || Effects.IsDefaultOrEmpty ? Effects : [.. Effects.Select(mapEffect)]
            };

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into)
        {
            var kind = Thickness > 0 ? $"2D {Geometry.Kind} extruded {Thickness:0.###}" : $"2D {Geometry.Kind} (flat)";
            into.Add(($"{Name ?? "shape"}: {kind} @ layer {Layer:0.###}", Material));
        }

        public override void Validate()
        {
            Ensure.NotNull(Geometry);
            Geometry.Validate();
            Ensure.NotNull(Material);
            Material.Validate();
            Ensure.Finite(Layer);
            Ensure.NonNegative(Thickness, nameof(Thickness));
            Ensure.ThrowIf(Thickness > 0 && !Effects.IsDefaultOrEmpty, "Render effects require a flat surface.");
            foreach (var effect in Effects.AsSpan()) Ensure.RequireNotNull(effect).Validate();
        }
    }

    internal sealed record PathGraphic(
        ImmutableArray<Vector2f> Points,
        RenderMaterial2D Material,
        float Layer,
        bool Closed) : RenderGraphic
    {
        private Derived<Rect2f> _bounds;

        // Get-only: the kept bounds are worked out from the points and the stroke width.
        public ImmutableArray<Vector2f> Points { get; } = Points;
        public RenderMaterial2D Material { get; } = Material;

        public override Rect2f Bounds => _bounds.TryGet(out var bounds) ? bounds : _bounds.Set(Rect2f.FromPoints(Points.AsSpan(), (Material.StrokeWidth ?? 0f) * .5f));

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default) =>
            PaintStroke(mesh, Points.AsSpan(), placement, Material, layer + Layer, Closed);

        public override void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default) =>
            PaintStroke(mesh, Points.AsSpan(), placement, Material, layer + Layer, Closed);

        public override void TraceOutline(Frame2D placement, List<Vector2f> points)
        {
            foreach (var point in Points) points.Add(placement.TransformPoint(point));
        }

        public override RenderGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            new PathGraphic(Points, mapMaterial(Material), Layer, Closed) { Name = Name };

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into) =>
            into.Add(($"{Name ?? "path"}: Path ({Points.Length} pts) @ layer {Layer:0.###}", Material));

        public override void Validate()
        {
            Ensure.ThrowIf(Points.IsDefault || Points.Length < 2, $"Path graphic '{Name ?? "path"}' needs at least two points.");
            foreach (var p in Points) Ensure.Finite(p);
            Ensure.NotNull(Material);
            Material.Validate();
            Ensure.Finite(Layer);
        }
    }

    internal sealed record SolidGraphic(
        IndexedMesh3D Mesh,
        RenderMaterial2D Material,
        float Layer) : RenderGraphic
    {
        private Derived<Rect2f> _bounds;

        // Get-only: the kept bounds are worked out from the mesh.
        public IndexedMesh3D Mesh { get; } = Mesh;

        public override bool IsPlanar => false;
        public override Rect2f Bounds => _bounds.TryGet(out var bounds) ? bounds : _bounds.Set(Rect2f.FromProjectedXY(Mesh.Vertices));

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default) =>
            PaintSolid(mesh, Mesh, placement, Material, layer + Layer);

        public override RenderGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            this with { Material = mapMaterial(Material) };

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into) =>
            into.Add(($"{Name ?? "solid"}: 3D Mesh ({Mesh.FaceCount} tris) @ layer {Layer:0.###}", Material));

        public override void Validate()
        {
            Ensure.NotNull(Mesh);
            Mesh.Validate();
            Ensure.NotNull(Material);
            Material.Validate();
            Ensure.Finite(Layer);
        }
    }

    internal sealed record GroupGraphic(ImmutableArray<RenderGraphic> Items) : RenderGraphic
    {
        private Derived<Rect2f> _bounds;
        private readonly bool _isPlanar = Items.All(static item => item.IsPlanar);
        private readonly bool _hasVertexEffects = Items.Any(static item => item.HasVertexEffects);

        // Get-only: everything kept here is worked out from the items.
        public ImmutableArray<RenderGraphic> Items { get; } = Items;

        public override bool IsPlanar => _isPlanar;
        public override bool HasVertexEffects => _hasVertexEffects;
        public override Rect2f Bounds => _bounds.TryGet(out var bounds) ? bounds : _bounds.Set(CalculateBounds());

        private Rect2f CalculateBounds()
        {
            Rect2f? acc = null;
            foreach (var item in Items)
            {
                var b = item.Bounds;
                if (!b.IsFinite) continue;
                acc = acc is { } current ? Rect2f.UnionUnchecked(current, b) : b;
            }
            return acc?.Validated() ?? default;
        }

        public override bool HasState(string state)
        {
            if (state.Length == 0) return true;
            foreach (var item in Items)
                if (item.HasState(state)) return true;
            return false;
        }

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default)
        {
            foreach (var item in Items) item.Paint(mesh, placement, layer, in context);
        }

        public override void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default)
        {
            foreach (var item in Items) item.Paint(mesh, placement, layer, in context);
        }

        public override void TraceOutline(Frame2D placement, List<Vector2f> points)
        {
            foreach (var item in Items) item.TraceOutline(placement, points);
        }

        public override RenderGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            new GroupGraphic([.. Items.Select(item => item.MapStyle(mapMaterial, mapEffect))]) { Name = Name };

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into)
        {
            foreach (var item in Items) item.CollectSummary(into);
        }

        public override void Validate()
        {
            Ensure.ThrowIf(Items.IsDefaultOrEmpty, "A graphic group needs at least one item.");
            foreach (var item in Items) Ensure.RequireNotNull(item).Validate();
        }
    }

    internal sealed record TransformedGraphic(
        RenderGraphic Inner,
        Similarity2D Transform,
        float LayerOffset) : RenderGraphic
    {
        private Derived<Rect2f> _bounds;

        // Get-only: the kept bounds are worked out from the inner graphic and the transform.
        public RenderGraphic Inner { get; } = Inner;
        public Similarity2D Transform { get; } = Transform;

        public override bool IsPlanar => Inner.IsPlanar;
        public override bool HasVertexEffects => Inner.HasVertexEffects;
        public override Rect2f Bounds => _bounds.TryGet(out var bounds) ? bounds : _bounds.Set(Inner.Bounds.IsFinite ? Inner.Bounds.TransformedBy(Transform.ToMatrix()) : default);

        public override bool HasState(string state) => Inner.HasState(state);

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default) =>
            Inner.Paint(mesh, Place(placement, Transform), layer + LayerOffset, in context);

        public override void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default)
        {
            if (!Inner.IsPlanar)
            {
                Inner.Paint(mesh, Place(Frame3D.FromPlanar(placement), Transform), layer + LayerOffset, in context);
                return;
            }
            Inner.Paint(mesh, Place(placement, Transform), layer + LayerOffset, in context);
        }

        public override void TraceOutline(Frame2D placement, List<Vector2f> points) =>
            Inner.TraceOutline(Place(placement, Transform), points);

        public override RenderGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            new TransformedGraphic(Inner.MapStyle(mapMaterial, mapEffect), Transform, LayerOffset) { Name = Name };

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into) =>
            Inner.CollectSummary(into);

        public override void Validate()
        {
            Ensure.NotNull(Inner);
            Inner.Validate();
            Transform.Validate();
            Ensure.Finite(LayerOffset);
        }
    }

    internal sealed record StateGraphic(
        string DefaultState,
        ImmutableDictionary<string, RenderGraphic> Map) : RenderGraphic
    {
        private Derived<Rect2f> _bounds;
        private readonly bool _isPlanar = Map.Values.All(static g => g.IsPlanar);
        private readonly bool _hasVertexEffects = Map.Values.Any(static g => g.HasVertexEffects);

        // Get-only: everything kept here is worked out from the states.
        public ImmutableDictionary<string, RenderGraphic> Map { get; } = Map;

        public override bool IsPlanar => _isPlanar;
        public override bool HasVertexEffects => _hasVertexEffects;
        public override Rect2f Bounds => _bounds.TryGet(out var bounds) ? bounds : _bounds.Set(CalculateBounds());

        private Rect2f CalculateBounds()
        {
            Rect2f? acc = null;
            foreach (var item in Map.Values)
            {
                var b = item.Bounds;
                if (!b.IsFinite) continue;
                acc = acc is { } current ? Rect2f.UnionUnchecked(current, b) : b;
            }
            return acc?.Validated() ?? default;
        }

        public override bool HasState(string state) => state.Length == 0 || Map.ContainsKey(state);

        private RenderGraphic? Select(string? state) => state switch
        {
            "" => null,
            not null when Map.TryGetValue(state, out var found) => found,
            _ => Map[DefaultState]
        };

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default) =>
            Select(context.State)?.Paint(mesh, placement, layer, in context);

        public override void Paint(LayeredMesh mesh, Frame2D placement, float layer = 0, in RenderContext context = default) =>
            Select(context.State)?.Paint(mesh, placement, layer, in context);

        public override RenderGraphic MapStyle(
            Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
            Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
            new StateGraphic(DefaultState, Map.ToImmutableDictionary(static kv => kv.Key, kv => kv.Value.MapStyle(mapMaterial, mapEffect))) { Name = Name };

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into) =>
            into.Add(($"{Name ?? "states"}: Stateful ({Map.Count} states, default '{DefaultState}')", null));

        public override void Validate()
        {
            Ensure.NotNull(Map);
            Ensure.ThrowIf(!Map.ContainsKey(DefaultState), $"Stateful graphic '{Name ?? "states"}' is missing default state '{DefaultState}'.");
            foreach (var item in Map.Values) Ensure.RequireNotNull(item).Validate();
        }
    }

    internal sealed record DynamicGraphic(
        Rect2f LocalBounds,
        GraphicPaintAction Painter,
        Func<string, bool>? StateCheck,
        bool Planar) : RenderGraphic
    {
        public override bool IsPlanar => Planar;
        public override Rect2f Bounds => LocalBounds;

        public override bool HasState(string state) => state.Length == 0 || (StateCheck?.Invoke(state) ?? false);

        public override void Paint(LayeredMesh mesh, Frame3D placement, float layer = 0, in RenderContext context = default)
        {
            if (context.State is "") return;
            Painter(mesh, placement, layer, in context);
        }

        public override void CollectSummary(List<(string Label, RenderMaterial2D? Material)> into) =>
            into.Add(($"{Name ?? "dynamic"}: Dynamic procedural graphic", null));

        public override void Validate()
        {
            Ensure.NotNull(Painter);
            if (LocalBounds.IsFinite)
            {
                Ensure.Finite(LocalBounds.Min);
                Ensure.Finite(LocalBounds.Max);
            }
        }
    }

    internal static bool HasAnyVertexEffect(ImmutableArray<RenderEffect2D> effects)
    {
        foreach (var effect in effects.AsSpan())
            if (effect is VertexEffect2D) return true;
        return false;
    }
}
