using App2d.Core.Geometry.Clipping;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace App2d.Core.Rendering;

/// <summary>A tessellated outline and its cached marking cuts, shared by draws of the same artwork.</summary>
internal sealed class PreparedSurface2D
{
    private readonly record struct Cut(int A, int B, int C, Vector3f[] Weights, Color4b Color, float Lift);

    // Editor replacements and unloaded art can release either key independently.
    private static readonly ConditionalWeakTable<Shape2D, ConditionalWeakTable<RenderEffect2D[], Dictionary<int, PreparedSurface2D>>> Cache = [];
    private readonly TriangleMesh2D? _polygonMesh;

    public Vector2f[] Outline { get; }
    private Cut[] Cuts { get; }
    private readonly VertexEffect2D[] _deformations;

    public Vector2f DeformPoint(Vector2f point, float time)
    {
        foreach (var effect in _deformations) point = effect.Deform(point, time);
        return point;
    }

    internal MeshTopology.TriangleEnumerable Topology => _polygonMesh is { } mesh
        ? MeshTopology.Triangles(mesh.Indices)
        : MeshTopology.TriangleFan(Outline.Length);

    public static PreparedSurface2D For(Shape2D shape, ImmutableArray<RenderEffect2D> effects, int roundSegments = 48)
    {
        var byEffects = Cache.GetValue(shape, static _ => []);
        var byDetail = byEffects.GetValue(ImmutableCollectionsMarshal.AsArray(effects) ?? [], static _ => []);
        lock (byDetail)
        {
            if (!byDetail.TryGetValue(roundSegments, out var prepared))
            {
                prepared = new(shape, effects, roundSegments);
                byDetail.Add(roundSegments, prepared);
            }
            return prepared;
        }
    }

    private PreparedSurface2D(Shape2D shape, ImmutableArray<RenderEffect2D> effects, int roundSegments)
    {
        Outline = new Vector2f[shape.GetOutlineVertCount(roundSegments)];
        shape.GetOutlineVerts(Outline, roundSegments);
        _polygonMesh = (shape as SimplePolygon2D)?.Mesh;
        var markings = new List<PaintPatch>();
        foreach (var effect in effects.AsSpan())
        {
            Ensure.RequireNotNull(effect).Validate();
            if (effect is MarkingEffect2D marking) marking.Prepare(shape, markings);
            else if (effect is not VertexEffect2D) throw new NotSupportedException($"Unsupported render effect type {effect.GetType().Name}.");
        }
        _deformations = [.. effects.OfType<VertexEffect2D>()];
        if (markings.Count == 0)
        {
            Cuts = [];
            return;
        }
        // Leave one ordinary marking step clear of the outline, even for densely spotted artwork.
        var spacing = MathF.Min(PaintPatch.Lift, (LayeredMesh.InkLift - PaintPatch.Lift) / markings.Count);
        var cuts = new List<Cut>();
        for (var i = 0; i < markings.Count; i++)
        {
            var marking = Ensure.RequireNotNull(markings[i]);
            marking.Validate();
            var color = ColorExtensions.FromHexRgb(marking.Fill);
            var lift = -spacing * (i + 1);
            var perimeter = new Vector2f[marking.Shape.GetOutlineVertCount(roundSegments)];
            marking.Shape.GetOutlineVerts(perimeter, roundSegments);
            foreach (var (a, b, c) in Topology)
            {
                var va = Outline[a];
                var vb = Outline[b];
                var vc = Outline[c];
                // Adjacent samples can coincide, for example at a zero-radius rounded corner.
                if (va.ToVector2d().Orientation(vb.ToVector2d(), vc.ToVector2d()) == 0) continue;
                var clipped = PolygonClipping2D.ClipConvex(perimeter, [va, vb, vc]);
                if (clipped.Count < 3) continue;
                var weights = new Vector3f[clipped.Count];
                for (var k = 0; k < weights.Length; k++)
                    weights[k] = TriangleMath2D.Barycentric(va, vb, vc, clipped[k]);
                cuts.Add(new(a, b, c, weights, color, lift));
            }
        }
        Cuts = [.. cuts];
    }

    /// <summary>Places cut markings on their parent triangles, including per-corner depth for skinned artwork.</summary>
    internal void Emit(LayeredMesh mesh, ReadOnlySpan<Vector3f> points, ReadOnlySpan<float> layers = default)
    {
        foreach (var cut in Cuts)
        {
            var a = points[cut.A];
            var b = points[cut.B];
            var c = points[cut.C];
            var depths = layers.IsEmpty ? Vector3f.Zero : new Vector3f(layers[cut.A], layers[cut.B], layers[cut.C]);
            var first = Place(cut.Weights[0], a, b, c);
            var firstLayer = Vector3f.Dot(cut.Weights[0], depths) + cut.Lift;
            var previous = Place(cut.Weights[1], a, b, c);
            var previousLayer = Vector3f.Dot(cut.Weights[1], depths) + cut.Lift;
            for (var i = 2; i < cut.Weights.Length; i++)
            {
                var weights = cut.Weights[i];
                var next = Place(weights, a, b, c);
                var nextLayer = Vector3f.Dot(weights, depths) + cut.Lift;
                mesh.Triangle(first, previous, next, cut.Color, firstLayer, previousLayer, nextLayer);
                previous = next;
                previousLayer = nextLayer;
            }
        }
    }

    private static Vector3f Place(Vector3f weights, Vector3f a, Vector3f b, Vector3f c) =>
        a * weights.X + b * weights.Y + c * weights.Z;
}
