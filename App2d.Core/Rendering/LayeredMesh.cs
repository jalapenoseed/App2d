using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using XVector2 = Microsoft.Xna.Framework.Vector2;
using XVector3 = Microsoft.Xna.Framework.Vector3;

namespace App2d.Core.Rendering;

/// <summary>Physical vertex position and independent compositing layer.</summary>
public readonly record struct LayeredVertex(Vector3f Position, Color4b Color, XVector2 TextureCoordinate, float Layer);

/// <summary>
/// A triangle mesh whose vertices carry a draw-order layer beside their real position, for cutout art drawn by a fixed camera.
/// Only the fixed-camera GPU adapter encodes Layer into depth; positions and bounds never include it.
/// </summary>
public sealed class LayeredMesh(int initialCapacity = 32768)
{
    /// <summary>
    /// How much one unit of physical Z shifts fixed-camera depth relative to one unit of <see cref="Layer"/>.
    /// Keeps 3D self-occlusion and multi-part prop relief working inside a layer without letting a tilted prop
    /// cross another body part's layer or its own swoosh.
    /// </summary>
    public const float PhysicalDepthScale = .006f;

    /// <summary>How much nearer the viewer an outline sits than what it goes round, so it never fights the fill for the same depth.</summary>
    internal const float InkLift = .0005f;
    /// <summary>Fine outline lift for 3D solids so coplanar edges sit on their faces while nearer solid parts still occlude recessed ink.</summary>
    private const float SolidInkLift = .00008f;
    // Working room for sampling a shape's outline and placing it, and for a solid's placed vertices, face normals and inked
    // edges; kept so painting a shape or a solid allocates nothing.
    private Vector2f[] _flat = new Vector2f[64];
    private Vector3f[] _placed = new Vector3f[64];
    private Vector3f[] _normals = new Vector3f[64];
    private bool[] _faces = new bool[64];
    private readonly List<IndexedEdge3D> _edges = [];
    private readonly List<Surface> _pointMaterials = [];
    private readonly List<Vector3f> _ribbonPoints = [];

    private readonly record struct Surface(Color4b Color, float Layer);
    private readonly struct VertexFactory : IMeshVertexFactory<LayeredVertex, Surface>
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LayeredVertex Create(Vector3f point, Surface surface, Vector2f uv) => new(point, surface.Color, new(uv.X, uv.Y), surface.Layer);
    }
    private readonly TriangleMeshBuilder3D<LayeredVertex, Surface, VertexFactory> _geometry = new(initialCapacity);
    private VertexPositionColorTexture[] _buffer = [];
    private long _bufferVersion = -1;
    private LayerDepth _depth = LayerDepth.Cutout;

    /// <summary>How each vertex's <see cref="LayeredVertex.Layer"/> and local Z combine into a depth value.</summary>
    public LayerDepth Depth
    {
        get => _depth;
        set
        {
            if (_depth == value) return;
            _depth = value;
            _bufferVersion = -1;
        }
    }

    /// <summary>Layer offset for subsequently emitted primitives. It never changes positions or bounds.</summary>
    public float Layer { get; set; }
    /// <summary>
    /// How many device pixels one unit of the mesh will cover when it is drawn, when whoever fills it knows; zero when not.
    /// Whoever paints a curve into the mesh may cut it into fewer sides the smaller it will be seen. Clearing leaves it alone.
    /// </summary>
    public float PixelsPerUnit
    {
        get;
        set => field = Ensure.NonNegative(value);
    }
    public ReadOnlySpan<LayeredVertex> Vertices => _geometry.Vertices;
    internal VertexPositionColorTexture[] Buffer
    {
        get
        {
            if (_buffer.Length < Count) Array.Resize(ref _buffer, _geometry.GetBuffer().Length);
            if (_bufferVersion != Version)
            {
                for (var i = 0; i < Count; i++)
                {
                    var v = Vertices[i];
                    var vertPos = new Vector3f(v.Position.XY, _depth.ToDepth(v.Layer, v.Position.Z));
                    _buffer[i] = new VertexPositionColorTexture(vertPos.ToXnaVector3(), v.Color, v.TextureCoordinate);
                }
                _bufferVersion = Version;
            }
            return _buffer;
        }
    }
    public int Count => _geometry.Count;
    public long Version => _geometry.Version;
    public int TriangleCount => _geometry.TriangleCount;
    public Vector3f Min => _geometry.Min;
    public Vector3f Max => _geometry.Max;

    internal void ApplyVertexEffects(ImmutableArray<MeshVertexEffect2D> effects, float time)
    {
        if (effects.IsDefaultOrEmpty || Count == 0) return;
        TransformByEffects(effects, time);
    }

    // In a method of its own: the lambda captures its parameters, and that closure is made on entry, before any early
    // return. Left in ApplyVertexEffects it cost every character 32 bytes a frame, effects or not.
    private void TransformByEffects(ImmutableArray<MeshVertexEffect2D> effects, float time) =>
        _geometry.TransformVertices(vertex =>
        {
            foreach (var effect in effects.AsSpan()) vertex = effect.Apply(vertex, time);
            return vertex;
        }, static vertex => vertex.Position);

    /// <summary>Colours one freshly emitted fill or stroke along its local up axis, including the sides of wide strokes.</summary>
    internal void ApplyGradient(int first, RenderMaterial2D material, Color4b top, Vector3f up)
    {
        if (first == Count || material.GradientEndColor is not { } bottom) return;
        var vertices = _geometry.EditAttributes(first);
        var origin = vertices[0].Position;
        var min = 0f;
        var max = 0f;
        foreach (var vertex in vertices)
        {
            var y = Vector3f.Dot(vertex.Position - origin, up);
            min = MathF.Min(min, y);
            max = MathF.Max(max, y);
        }
        foreach (ref var vertex in vertices)
        {
            var y = Vector3f.Dot(vertex.Position - origin, up);
            vertex = vertex with { Color = LinearGradientShader.SampleY(top, bottom, y, min, max) };
        }
    }

    public void Clear() { _geometry.Clear(); Layer = 0; }
    public void Vertex(Vector2f point, Color4b color, Vector2f uv = default, float layer = 0) => Vertex(new Vector3f(point, 0), color, uv, layer);
    [OverloadResolutionPriority(1)]
    public void Vertex(Vector3f point, Color4b color, Vector2f uv = default, float layer = 0) => _geometry.Vertex(point, new(color, Layer + layer), uv);
    public void Triangle(Vector2f a, Vector2f b, Vector2f c, Color4b color) => Triangle(new Vector3f(a, 0), new Vector3f(b, 0), new Vector3f(c, 0), color);
    [OverloadResolutionPriority(1)]
    public void Triangle(Vector3f a, Vector3f b, Vector3f c, Color4b color) => _geometry.Triangle(a, b, c, new(color, Layer));
    public void Triangle(Vector2f a, Vector2f b, Vector2f c, Color4b color, float firstLayer, float secondLayer, float thirdLayer) =>
        Triangle(new Vector3f(a, 0), new Vector3f(b, 0), new Vector3f(c, 0), color, firstLayer, secondLayer, thirdLayer);
    [OverloadResolutionPriority(1)]
    public void Triangle(Vector3f a, Vector3f b, Vector3f c, Color4b color, float firstLayer, float secondLayer, float thirdLayer) =>
        _geometry.Triangle(a, b, c, new(color, Layer + firstLayer), new(color, Layer + secondLayer), new(color, Layer + thirdLayer));
    public void Disk(Vector2f center, float radius, Color4b color) => Disk(new Vector3f(center, 0), radius, color);
    [OverloadResolutionPriority(1)]
    public void Disk(Vector3f center, float radius, Color4b color, bool dome = false) => _geometry.Disk(center, radius, new(color, Layer), dome);
    public void Ellipse(Vector2f center, Vector2f radii, Func<Vector2f, Vector3f> place, Color4b color, int segments = 24) =>
        _geometry.Ellipse(center, radii, place, new(color, Layer), segments);
    public void Line(Vector2f start, Vector2f end, float width, Color4b color) => Line(new Vector3f(start, 0), new Vector3f(end, 0), width, color);
    [OverloadResolutionPriority(1)]
    public void Line(Vector3f start, Vector3f end, float width, Color4b color) => _geometry.Line(start, end, width, new(color, Layer));
    public void Line(Vector2f start, Vector2f end, float width, Color4b color, float startLayer, float endLayer) =>
        Line(new Vector3f(start, 0), new Vector3f(end, 0), width, color, startLayer, endLayer);
    [OverloadResolutionPriority(1)]
    public void Line(Vector3f start, Vector3f end, float width, Color4b color, float startLayer, float endLayer) =>
        _geometry.Line(start, end, width, new(color, Layer + startLayer), new(color, Layer + endLayer));

    /// <summary>Straight 2D strokes through the points, round at every point, at <paramref name="layer"/> on top of the mesh's.</summary>
    public void Polyline(ReadOnlySpan<Vector2f> points, float width, Color4b color, bool closed = false, float layer = 0)
    {
        var placed = Scratch(ref _placed, points.Length)[..points.Length];
        for (var i = 0; i < points.Length; i++) placed[i] = new(points[i], 0);
        Polyline(placed, width, color, closed, layer);
    }

    /// <summary>Straight strokes through the points, round at every point, at <paramref name="layer"/> on top of the mesh's.</summary>
    [OverloadResolutionPriority(1)]
    public void Polyline(ReadOnlySpan<Vector3f> points, float width, Color4b color, bool closed = false, float layer = 0) =>
        _geometry.Polyline(points, width, new(color, Layer + layer), closed);

    /// <summary>Fills a flat shape standing in a 2D frame, on the current layer.</summary>
    public void Fill(Shape2D shape, Frame2D placement, Color4b color, int roundSegments = 32)
    {
        var surface = new Surface(color, Layer);
        foreach (var triangle in shape.Triangles(Scratch(ref _flat, shape is SimplePolygon2D ? 0 : shape.GetOutlineVertCount(roundSegments)), roundSegments))
        {
            _geometry.Triangle(new(placement.TransformPoint(triangle.A), 0), new(placement.TransformPoint(triangle.B), 0), new(placement.TransformPoint(triangle.C), 0), surface);
        }
    }

    /// <summary>
    /// Fills a flat shape standing in a frame, on the current layer. A polygon is filled by its own triangles, so it may be
    /// concave; any other shape is a fan of its outline.
    /// </summary>
    public void Fill(Shape2D shape, Frame3D placement, Color4b color, int roundSegments = 32)
    {
        var surface = new Surface(color, Layer);
        foreach (var triangle in shape.Triangles(Scratch(ref _flat, shape is SimplePolygon2D ? 0 : shape.GetOutlineVertCount(roundSegments)), roundSegments))
        {
            _geometry.Triangle(placement.TransformPoint(new(triangle.A, 0)), placement.TransformPoint(new(triangle.B, 0)), placement.TransformPoint(new(triangle.C, 0)), surface);
        }
    }

    /// <summary>Draws the outline of a flat shape standing in a 2D frame, just in front of its fill and round at every corner.</summary>
    public void Outline(Shape2D shape, Frame2D placement, Color4b color, float width, int roundSegments = 32)
    {
        var count = shape.GetOutlineVertCount(roundSegments);
        var outline = shape.GetOutlineVerts(Scratch(ref _flat, count), roundSegments);
        var placed = Scratch(ref _placed, outline.Length)[..outline.Length];
        for (var i = 0; i < outline.Length; i++) placed[i] = new(placement.TransformPoint(outline[i]), 0);
        Polyline(placed, width, color, closed: true, -InkLift);
    }

    /// <summary>
    /// Draws the outline of a flat shape standing in a frame, just in front of its fill and round at every corner. The width
    /// is measured after placing, so a shape tipped out of the plane keeps an even line.
    /// </summary>
    public void Outline(Shape2D shape, Frame3D placement, Color4b color, float width, int roundSegments = 32)
    {
        var count = shape.GetOutlineVertCount(roundSegments);
        var outline = shape.GetOutlineVerts(Scratch(ref _flat, count), roundSegments);
        var placed = Scratch(ref _placed, count);
        for (var i = 0; i < outline.Length; i++) placed[i] = placement.TransformPoint(new(outline[i], 0));
        Polyline(placed[..outline.Length], width, color, closed: true, -InkLift);
    }

    private static Span<T> Scratch<T>(ref T[] buffer, int count)
    {
        if (buffer.Length < count) buffer = new T[Math.Max(count, buffer.Length * 2)];
        return buffer;
    }

    /// <summary>Temporary surface positions, valid until another shape uses this mesh's placement buffer.</summary>
    internal Span<Vector3f> SurfacePoints(int count) => Scratch(ref _placed, count)[..count];

    /// <summary>A fan-filled polygon and/or its outline, all on the current layer.</summary>
    public void Polygon(IReadOnlyList<Vector3f> points, Color4b? fill, Color4b? ink, float width) => Polygon(new LayeredContour(points), fill, ink, width);

    /// <summary>A fan-filled polygon and/or its outline, each point on its own layer. The outline sits just in front of the fill.</summary>
    public void Polygon(LayeredContour points, Color4b? fill, Color4b? ink, float width)
    {
        var count = points.Count;
        Span<Vector3f> positions = count <= 128 ? stackalloc Vector3f[count] : new Vector3f[count];
        Span<float> layers = count <= 128 ? stackalloc float[count] : new float[count];
        for (var i = 0; i < count; i++)
        {
            positions[i] = points[i];
            layers[i] = points.LayerAt(i);
        }
        Polygon(positions, layers, fill, ink, width);
    }

    /// <summary>A fan-filled 2D polygon and/or its outline, each point on its own layer, from points its caller keeps. The outline sits just in front of the fill.</summary>
    internal void Polygon(ReadOnlySpan<Vector2f> points, ReadOnlySpan<float> layers, Color4b? fill, Color4b? ink, float width)
    {
        if (fill is { } color)
        {
            foreach (var (a, b, c) in MeshTopology.TriangleFan(points.Length))
            {
                Triangle(points[a], points[b], points[c], color, layers[a], layers[b], layers[c]);
            }
        }
        if (ink is { } outline)
        {
            foreach (var (a, b) in MeshTopology.Edges(points.Length))
            {
                Line(points[a], points[b], width, outline, layers[a] - InkLift, layers[b] - InkLift);
            }
        }
    }

    /// <summary>A fan-filled polygon and/or its outline, each point on its own layer, from points its caller keeps. The outline sits just in front of the fill.</summary>
    internal void Polygon(ReadOnlySpan<Vector3f> points, ReadOnlySpan<float> layers, Color4b? fill, Color4b? ink, float width)
    {
        if (fill is { } color)
        {
            foreach (var (a, b, c) in MeshTopology.TriangleFan(points.Length))
            {
                Triangle(points[a], points[b], points[c], color, layers[a], layers[b], layers[c]);
            }
        }
        if (ink is { } outline)
        {
            foreach (var (a, b) in MeshTopology.Edges(points.Length))
            {
                Line(points[a], points[b], width, outline, layers[a] - InkLift, layers[b] - InkLift);
            }
        }
    }
    private List<Surface> Attributes(LayeredContour points, Color4b color)
    {
        _pointMaterials.Clear();
        for (var i = 0; i < points.Count; i++) _pointMaterials.Add(new(color, Layer + points.LayerAt(i)));
        return _pointMaterials;
    }
    public void Path(LayeredContour points, Color4b color, float startWidth, float? endWidth = null) =>
        _geometry.Path(points, new(color, Layer), startWidth, endWidth, Attributes(points, color));
    public void Ribbon(LayeredContour points, Color4b color, float width) => _geometry.Ribbon(points, new(color, Layer), width, Attributes(points, color));

    internal void Ribbon(ReadOnlySpan<Vector2f> points, ReadOnlySpan<float> layers, Color4b color, float width)
    {
        _ribbonPoints.Clear();
        foreach (var p in points) _ribbonPoints.Add(new(p, 0));
        _pointMaterials.Clear();
        foreach (var layer in layers) _pointMaterials.Add(new(color, Layer + layer));
        _geometry.Ribbon(_ribbonPoints, new(color, Layer), width, _pointMaterials);
    }

    internal void Ribbon(ReadOnlySpan<Vector3f> points, ReadOnlySpan<float> layers, Color4b color, float width)
    {
        _ribbonPoints.Clear();
        _ribbonPoints.AddRange(points);
        _pointMaterials.Clear();
        foreach (var layer in layers) _pointMaterials.Add(new(color, Layer + layer));
        _geometry.Ribbon(_ribbonPoints, new(color, Layer), width, _pointMaterials);
    }
    public void Shell(Vector3f center, IReadOnlyList<Vector3f> contour, float depth, Color4b color) =>
        _geometry.Shell(center, contour, depth, new(color, Layer));
    public void Add(TriangleMesh2D mesh, Func<Vector2f, Vector3f> place, Color4b color) => _geometry.Add(mesh, place, new(color, Layer));

    /// <summary>
    /// A placed solid with one shade per face and ink on the silhouette and creases a camera looking down -Z sees. Coplanar
    /// triangulation never becomes ink. <paramref name="tint"/> multiplies after shading. A collapsed placement draws nothing.
    /// </summary>
    public void Solid(IndexedMesh3D solid, Frame3D placement, Color4b? fill, Color4b? ink, float inkWidth, DirectionalLight3D light,
        Color4b? tint = null, Color4b? gradientEnd = null) =>
        Solid(solid, placement, fill, ink, inkWidth, light, default, tint, gradientEnd);

    internal void Solid(IndexedMesh3D solid, Frame3D placement, Color4b? fill, Color4b? ink, float inkWidth, DirectionalLight3D light,
        ReadOnlySpan<Vector3f> localVertices, Color4b? tint = null, Color4b? gradientEnd = null)
    {
        if (!Orientation3D.TryGetHandedness(placement.XAxis, placement.YAxis, placement.ZAxis, out var handedness))
        {
            return;
        }

        // Which faces share each edge is known once per solid; only the normals follow the placement.
        var topology = IndexedMeshTopology3D.Of(solid);
        var triangles = topology.Triangles;
        var vertices = Scratch(ref _placed, solid.Vertices.Count)[..solid.Vertices.Count];
        Ensure.ThrowIf(!localVertices.IsEmpty && localVertices.Length != vertices.Length, "A deformed solid must preserve its vertex count.");
        for (var i = 0; i < vertices.Length; i++)
            vertices[i] = Ensure.Finite(placement.TransformPoint(localVertices.IsEmpty ? solid.Vertices[i] : localVertices[i]));
        var normals = Scratch(ref _normals, topology.FaceCount)[..topology.FaceCount];
        var faces = Scratch(ref _faces, topology.FaceCount)[..topology.FaceCount];
        topology.FaceNormals(vertices, handedness, normals, faces);
        if (fill is { } color)
        {
            var minY = float.PositiveInfinity;
            var maxY = float.NegativeInfinity;
            if (gradientEnd.HasValue)
            {
                for (var i = 0; i < solid.Vertices.Count; i++)
                {
                    minY = MathF.Min(minY, solid.Vertices[i].Y);
                    maxY = MathF.Max(maxY, solid.Vertices[i].Y);
                }
            }
            for (var face = 0; face < faces.Length; face++)
            {
                if (faces[face])
                {
                    var brightness = light.Shade(normals[face]);
                    if (gradientEnd is { } bottom)
                    {
                        for (var corner = 0; corner < 3; corner++)
                        {
                            var index = triangles[face * 3 + corner];
                            var paint = LinearGradientShader.SampleY(color, bottom, solid.Vertices[index].Y, minY, maxY);
                            Vertex(vertices[index], paint.ScaleRgb(brightness).Multiply(tint));
                        }
                    }
                    else
                    {
                        Triangle(vertices[triangles[face * 3]], vertices[triangles[face * 3 + 1]], vertices[triangles[face * 3 + 2]], color.ScaleRgb(brightness).Multiply(tint));
                    }
                }
            }
        }
        if (ink is not { } outline || inkWidth <= 0)
        {
            return;
        }

        var layer = Layer;
        Layer -= SolidInkLift;
        _edges.Clear();
        topology.FeatureEdges(normals, faces, -Vector3f.UnitZ, .7f, 1e-5f, _edges);
        foreach (var edge in _edges)
        {
            Line(vertices[edge.A], vertices[edge.B], inkWidth, outline.Multiply(tint));
        }
        Layer = layer;
    }

    /// <summary>
    /// Copies vertices into a real 3D mesh for <see cref="Renderer3D"/>, converting each vertex's draw layer and local Z
    /// into right-handed world Z via <paramref name="depth"/> (defaulting to <see cref="LayerDepth.Real3D"/>).
    /// </summary>
    public void CopySpatialTo(TriangleMeshBuilder3D<VertexPositionColorTexture, Color4b, ColoredVertexFactory> destination, LayerDepth? depth = null)
    {
        var mapping = depth ?? LayerDepth.Real3D;
        destination.Clear();
        foreach (var v in Vertices)
        {
            var worldPos = new Vector3f(v.Position.XY, mapping.ToWorldZ(v.Layer, v.Position.Z));
            destination.Vertex(worldPos, v.Color, new(v.TextureCoordinate.X, v.TextureCoordinate.Y));
        }
    }
}
