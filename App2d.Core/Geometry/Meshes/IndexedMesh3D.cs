using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Validation;

namespace App2d.Core.Geometry.Meshes;

/// <summary>A triangle mesh as shared vertices and three indices per face, counter-clockwise seen from outside.</summary>
public sealed record IndexedMesh3D(IReadOnlyList<Vector3f> Vertices, IReadOnlyList<int> Triangles) : IValidatable
{
    public int FaceCount => Triangles.Count / 3;

    public static IndexedMesh3D Create(IEnumerable<Vector3f> vertices, IEnumerable<int> triangles) =>
        new IndexedMesh3D([.. Ensure.RequireNotNull(vertices)], [.. Ensure.RequireNotNull(triangles)]).Validated();

    /// <summary>Rejects missing faces, indices outside the vertices and degenerate triangles.</summary>
    public void Validate()
    {
        Ensure.NotNull(Vertices);
        Ensure.NotNull(Triangles);
        if (Vertices.Count < 3 || Triangles.Count < 3 || Triangles.Count % 3 != 0)
            throw new InvalidDataException("A mesh needs indexed triangles.");
        if (Triangles.Any(i => i < 0 || i >= Vertices.Count))
            throw new InvalidDataException("Mesh triangle index outside vertices.");
        for (var i = 0; i < Triangles.Count; i += 3)
        {
            var triangle = Triangle3D.Create(Vertices[Triangles[i]], Vertices[Triangles[i + 1]], Vertices[Triangles[i + 2]]);
            Ensure.GreaterThan(triangle.DoubleArea, 1e-8d);
        }
    }
}

/// <summary>Closed solids as indexed meshes, the 3D counterpart of shape outline vertices.</summary>
public static class MeshGenerators3D
{
    /// <summary>Extrudes a finite 2D shape symmetrically about Z = 0 to the requested thickness.</summary>
    public static IndexedMesh3D Extrude(Shape2D shape, float thickness, int roundSegments = 24, int cornerSegments = 6)
    {
        Ensure.NotNull(shape);
        var count = shape.GetOutlineVertCount(roundSegments, cornerSegments);
        Span<Vector2f> buffer = count <= 128 ? stackalloc Vector2f[count] : new Vector2f[count];
        return Extrude(shape.GetOutlineVerts(buffer, roundSegments, cornerSegments), thickness);
    }

    /// <summary>
    /// Extrudes a simple 2D outline symmetrically about Z = 0: the first ring is the back (-thickness / 2), the second the front
    /// (+thickness / 2). A clockwise outline is reversed first, so rings follow the counter-clockwise outline.
    /// </summary>
    public static IndexedMesh3D Extrude(ReadOnlySpan<Vector2f> outline, float thickness)
    {
        Ensure.ThrowIf(outline.Length < 3, "An extrusion needs an outline.");
        Ensure.Positive(thickness);
        var points = CounterClockwise(outline);
        var triangles = PolygonTriangulation2D.Triangulate(points, 1e-8);
        var n = points.Count;
        var half = thickness / 2;
        var vertices = new List<Vector3f>(n * 2);
        foreach (var p in points) vertices.Add(new(p, -half));
        foreach (var p in points) vertices.Add(new(p, half));
        return IndexedMesh3D.Create(vertices, ExtrusionIndices(triangles.Indices, n));
    }

    /// <summary>
    /// Extrudes a simple XY outline symmetrically about each point's Z: the first ring is the back (Z - thickness / 2), the second
    /// the front. A clockwise outline is reversed first, so rings follow the counter-clockwise outline.
    /// </summary>
    public static IndexedMesh3D Extrude(IReadOnlyList<Vector3f> outline, float thickness)
    {
        Ensure.ThrowIf(outline.Count < 3, "An extrusion needs an outline.");
        Ensure.Positive(thickness);
        var points = CounterClockwise(outline);
        var triangles = PolygonTriangulation2D.Triangulate(points.Select(p => p.XY), 1e-8);
        var n = points.Count;
        var vertices = new List<Vector3f>(n * 2);
        vertices.AddRange(points.Select(p => p with { Z = p.Z - thickness / 2 }));
        vertices.AddRange(points.Select(p => p with { Z = p.Z + thickness / 2 }));
        return IndexedMesh3D.Create(vertices, ExtrusionIndices(triangles.Indices, n));
    }

    private static List<int> ExtrusionIndices(ReadOnlySpan<int> capIndices, int ringSize)
    {
        var indices = new List<int>();
        foreach (var (a, b, c) in MeshTopology.Triangles(capIndices))
        {
            indices.AddRange([a, c, b, ringSize + a, ringSize + b, ringSize + c]);
        }
        foreach (var (i, j) in MeshTopology.Edges(ringSize))
        {
            indices.AddRange([i, j, ringSize + j, i, ringSize + j, ringSize + i]);
        }
        return indices;
    }

    /// <summary>The 2D outline in counter-clockwise order.</summary>
    public static List<Vector2f> CounterClockwise(ReadOnlySpan<Vector2f> outline)
    {
        var points = new List<Vector2f>(outline.Length);
        foreach (var p in outline) points.Add(p);
        if (PolygonGeometry2D.SignedAreaTwiceDouble(outline) < 0)
        {
            points.Reverse();
        }

        return points;
    }

    /// <summary>The outline in counter-clockwise XY order: itself when it already is, otherwise reversed.</summary>
    public static List<Vector3f> CounterClockwise(IEnumerable<Vector3f> outline)
    {
        var points = outline.ToList();
        if (PolygonGeometry2D.SignedAreaTwiceDouble([.. points.Select(p => new Vector2f(p.X, p.Y))]) < 0)
        {
            points.Reverse();
        }

        return points;
    }

    /// <summary>An axis-aligned box about the origin. Faces come in pairs of triangles: -Z, +Z, -X, +X, +Y, -Y.</summary>
    public static IndexedMesh3D Box(Vector3f halfExtents)
    {
        Ensure.Positive(halfExtents.X);
        Ensure.Positive(halfExtents.Y);
        Ensure.Positive(halfExtents.Z);
        var (x, y, z) = (halfExtents.X, halfExtents.Y, halfExtents.Z);
        Vector3f[] corners = [new(-x, -y, -z), new(x, -y, -z), new(x, y, -z), new(-x, y, -z), new(-x, -y, z), new(x, -y, z), new(x, y, z), new(-x, y, z)];
        return IndexedMesh3D.Create(corners, [0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5, 3, 7, 6, 3, 6, 2, 0, 1, 5, 0, 5, 4]);
    }
}
