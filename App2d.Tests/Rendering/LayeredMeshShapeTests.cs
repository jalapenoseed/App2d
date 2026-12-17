using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;

namespace App2d.Tests.Rendering;

/// <summary>Flat shapes and strokes built into a <see cref="LayeredMesh"/>, and the rigid pieces painted with them.</summary>
public sealed class LayeredMeshShapeTests
{
    private static readonly Frame3D Placed = new(new(10, 5, 0), Vector3f.UnitX, Vector3f.UnitY, Vector3f.UnitZ);

    /// <summary>The area of every triangle of one colour, and whether all of them pass a test on their middle point.</summary>
    private static (float Area, bool AllInside) Measure(LayeredMesh mesh, Color4b color, Func<Vector2f, bool> inside)
    {
        var vertices = mesh.Vertices;
        var (area, all) = (0f, true);
        for (var i = 0; i < vertices.Length; i += 3)
        {
            if (vertices[i].Color != color) continue;
            Vector2f a = new(vertices[i].Position.X, vertices[i].Position.Y);
            Vector2f b = new(vertices[i + 1].Position.X, vertices[i + 1].Position.Y);
            Vector2f c = new(vertices[i + 2].Position.X, vertices[i + 2].Position.Y);
            area += MathF.Abs((b - a).Cross(c - a)) / 2;
            all &= inside((a + b + c) / 3);
        }
        return (area, all);
    }

    /// <summary>Whether a point is inside any triangle of the mesh, seen from the front.</summary>
    private static bool Covers(LayeredMesh mesh, Vector2f point)
    {
        var vertices = mesh.Vertices;
        for (var i = 0; i < vertices.Length; i += 3)
        {
            Vector2f a = new(vertices[i].Position.X, vertices[i].Position.Y), b = new(vertices[i + 1].Position.X, vertices[i + 1].Position.Y), c = new(vertices[i + 2].Position.X, vertices[i + 2].Position.Y);
            var (ab, bc, ca) = ((b - a).Cross(point - a), (c - b).Cross(point - b), (a - c).Cross(point - c));
            if ((ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0)) return true;
        }
        return false;
    }

    private static float DistanceToSegment(Vector2f point, Vector2f start, Vector2f end)
    {
        var along = end - start;
        var t = along.LengthSquared() > 0 ? Realf.Clamp01(Vector2f.Dot(point - start, along) / along.LengthSquared()) : 0;
        return Vector2f.Distance(point, start + along * t);
    }

    public static TheoryData<string, bool> Strokes() => new()
    {
        { "zigzag", false },
        { "zigzag", true },
        { "back on itself", false },
        { "repeated point", false },
        { "repeated point", true },
        { "one segment", false },
        { "one segment", true },
        { "one point", false },
        { "circle", true },
        { "sharp", true }
    };

    private static Vector3f[] Stroke(string name) => name switch
    {
        "zigzag" => [new(0, 0, 0), new(4, 0, 0), new(4, 3, 0), new(1, 5, 0)],
        "back on itself" => [new(0, 0, 0), new(4, 1, 0), new(0, 0, 0), new(-2, 3, 0)],
        "repeated point" => [new(0, 0, 0), new(3, 0, 0), new(3, 0, 0), new(3, 4, 0)],
        "one segment" => [new(0, 0, 0), new(3, 2, 0)],
        "one point" => [new(1, 1, 0)],
        "circle" => [.. Enumerable.Range(0, 48).Select(i => new Vector3f(3 * MathF.Cos(i * MathF.Tau / 48), 3 * MathF.Sin(i * MathF.Tau / 48), 0))],
        "sharp" => [new(0, 0, 0), new(5, .3f, 0), new(0, .6f, 0), new(-2, -4, 0)],
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    [Theory]
    [MemberData(nameof(Strokes))]
    public void APolylineCoversEverythingWithinHalfItsWidthOfItsSegmentsAndNothingElse(string name, bool closed)
    {
        const float width = .5f, radius = width / 2;
        var points = Stroke(name);
        var mesh = new LayeredMesh(64);
        mesh.Polyline(points, width, Color4b.Black, closed);

        var segments = points.Length == 1 ? 1 : closed ? points.Length : points.Length - 1;
        var checkedInside = 0;
        for (var y = -6f; y <= 7f; y += .0625f)
        {
            for (var x = -5f; x <= 7f; x += .0625f)
            {
                var point = new Vector2f(x + .013f, y + .007f);
                var distance = float.PositiveInfinity;
                for (var i = 0; i < segments; i++)
                {
                    var (start, end) = (points[i], points[(i + 1) % points.Length]);
                    distance = MathF.Min(distance, DistanceToSegment(point, new(start.X, start.Y), new(end.X, end.Y)));
                }

                // A round corner is cut into flat sides, so the very rim of one is neither promised nor refused.
                if (distance < radius * .96f)
                {
                    checkedInside++;
                    Assert.True(Covers(mesh, point), $"{point} is {distance} from the line and should be covered.");
                }
                else if (distance > radius * 1.001f)
                {
                    Assert.False(Covers(mesh, point), $"{point} is {distance} from the line and should not be covered.");
                }
            }
        }

        Assert.True(checkedInside > 20);
    }

    [Fact]
    public void APolylineSpendsTrianglesOnACornerOnlyWhereTheLineTurns()
    {
        // A circle cut into 48 pieces turns 7.5 degrees at each point: two triangles a piece and one to close each corner.
        var circle = new LayeredMesh(64);
        circle.Polyline(Stroke("circle"), .5f, Color4b.Black, closed: true);
        Assert.Equal(48 * (2 + 1) * 3, circle.Count);

        // An open line has a whole disk at each end, of twelve triangles; a right angle takes three and a 56 degree turn two.
        var zigzag = new LayeredMesh(64);
        zigzag.Polyline(Stroke("zigzag"), .5f, Color4b.Black);
        Assert.Equal((3 * 2 + 2 * 12 + 3 + 2) * 3, zigzag.Count);

        // Straight on, the two pieces already meet edge to edge.
        var straight = new LayeredMesh(64);
        straight.Polyline([new(0, 0, 0), new(2, 0, 0), new(5, 0, 0)], .5f, Color4b.Black);
        Assert.Equal((2 * 2 + 2 * 12) * 3, straight.Count);
    }

    [Fact]
    public void AFilledConcavePolygonStaysInsideItselfWhereverItIsPlaced()
    {
        // An L whose first corner cannot see all of it: a fan from that corner would cover the notch.
        var shape = SimplePolygon2D.Create([new(32, -24), new(32, 0), new(16, 0), new(16, 24), new(-32, 24), new(-32, -24)]);
        var mesh = new LayeredMesh(64);
        mesh.Fill(shape, Placed, Color4b.White);

        var (area, inside) = Measure(mesh, Color4b.White, point => shape.ContainsPoint(point - new Vector2f(10, 5)));
        Assert.True(inside);
        Assert.Equal(shape.Area, area, 2);
    }

    [Fact]
    public void AnOutlineIsRoundAtEachCornerAndSitsJustInFrontOfTheLayer()
    {
        var mesh = new LayeredMesh(64) { Layer = 2 };
        mesh.Outline(Rectangle2D.Create(new(-2, -1), new(2, 1)), Placed, Color4b.Black, .5f);

        // Four sides of two triangles, and a quarter turn at each corner filled with three.
        Assert.Equal((4 * 2 + 4 * 3) * 3, mesh.Count);
        Assert.All(mesh.Vertices.ToArray(), vertex => Assert.InRange(vertex.Layer, 1.999f, 1.99999f));
        // Half the line's width lies outside the rectangle, placed at (10, 5).
        Assert.Equal(7.75f, mesh.Min.X, 4);
        Assert.Equal(6.25f, mesh.Max.Y, 4);
    }

    [Fact]
    public void CharacterPieceGradientsTurnWithTheirGeometryAndLeaveOutlinesSolid()
    {
        var skeleton = new Skeleton2D(new Joint2D("item", Skeleton2D.NoParent, new(new(3, 5), MathF.PI / 2)))
        {
            Mounts = [Mount2D.On("item", 0)]
        };
        var pose = CharacterPose.Rest(skeleton);
        RenderMaterial2D material = new() { Fill = "#ff0000", GradientEnd = "#0000ff", StrokeWidth = .3f, Outline = new("#00ff00", .1f) };
        Vector2f[] corners = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];
        var skin = SimplePolygon2D.Create(corners);
        Attachment[] pieces =
        [
            Attachment.Shape("plate", 0, Rectangle2D.FromSize(2, 2), material),
            Attachment.Shape("plate-extruded", 0, Rectangle2D.FromSize(2, 2), material, thickness: .15f),
            Attachment.Graphic("stripe", 0, RenderGraphic.Path([new(0, -1), new(0, 1)], material)),
            Attachment.Solid("solid", 0, MeshGenerators3D.Extrude(corners, .15f), material),
            Attachment.Skin("skin", skin, [.. skin.Vertices.ToArray().Select(point => new SkinCorner(0, point))], material)
        ];
        foreach (var piece in pieces)
        {
            var mesh = new LayeredMesh(128);
            piece.Paint(mesh, pose.Posed);
            var vertices = mesh.Vertices.ToArray();
            // The mount's up direction points left. Shaded solid faces can darken either endpoint.
            Assert.Contains(vertices, v => v.Color.R > 0 && v.Color.G == 0 && v.Color.B == 0 && v.Position.X < 2.1f);
            Assert.Contains(vertices, v => v.Color.B > 0 && v.Color.G == 0 && v.Color.R == 0 && v.Position.X > 3.9f);
            Assert.Contains(vertices, v => v.Color == Color4b.Lime);
        }
    }

    [Fact]
    public void JointPathGradientsInterpolateAlongThePosedSkeleton()
    {
        var skeleton = new Skeleton2D(new Joint2D("base", Skeleton2D.NoParent, default),
            new Joint2D("bend", 0, new(new(1, 2))), new Joint2D("tip", (JointId)1, new(new(-1, 2))));
        var pose = CharacterPose.Rest(skeleton);
        RenderMaterial2D material = new() { Fill = "#ff0000", GradientEnd = "#0000ff", StrokeWidth = .5f };
        Attachment[] paths = [Attachment.Limb("straight", [0, (JointId)2], material), Attachment.Limb("bent", [0, (JointId)1, (JointId)2], material)];
        foreach (var path in paths)
        {
            var mesh = new LayeredMesh(128);
            path.Paint(mesh, pose.Posed);
            var vertices = mesh.Vertices.ToArray();
            Assert.Contains(vertices, v => v.Color == Color4b.Red && v.Position.Y >= 4f);
            Assert.Contains(vertices, v => v.Color == Color4b.Blue && v.Position.Y <= 0f);
            Assert.Contains(vertices, v => v.Color.R > 0 && v.Color.B > 0);
        }
    }

    [Fact]
    public void ARoundPieceIsCutIntoFewerSidesTheSmallerItWillBeSeen()
    {
        var skeleton = new Skeleton2D(new Joint2D("item", Skeleton2D.NoParent, default)) { Mounts = [Mount2D.On("item", 0)] };
        var style = new RenderMaterial2D { Fill = "#ffffff", Outline = new() { Color = "#000000", Width = .012f } };
        var toe = Attachment.Shape("toe", 0, Circle2D.Create(.03f), style);
        LayeredMesh Painted(float pixelsPerUnit, Attachment? piece = null)
        {
            var mesh = new LayeredMesh(64) { PixelsPerUnit = pixelsPerUnit };
            (piece ?? toe).Paint(mesh, CharacterPose.Rest(skeleton).Posed);
            return mesh;
        }

        // Not told how big it will be seen, every side it was authored with: a fan and an outline of 48.
        var full = Painted(0);
        Assert.Equal((46 + 48 * 3) * 3, full.Count);
        // In play a unit is some 40 pixels and the toe a couple across: sixteen sides are within a quarter pixel of round.
        var small = Painted(40);
        Assert.Equal((14 + 16 * 3) * 3, small.Count);
        // Seen close, as in the studio, it gets them all back, and never more than it was authored with.
        Assert.Equal(full.Count, Painted(20_000).Count);
        Assert.Equal(full.Count, Painted(2_000_000).Count);
        // Fewer sides, same piece: it covers the same place to within that quarter pixel.
        Assert.Equal(full.Min.X, small.Min.X, 3);
        Assert.Equal(full.Max.Y, small.Max.Y, 3);
        Assert.Equal(Measure(full, Color4b.White, _ => true).Area, Measure(small, Color4b.White, _ => true).Area, 3);

        // Scaling the binding must give the same curve detail and ink width as authoring the larger circle.
        var enlarged = Painted(1_000, toe.Transformed(Similarity2D.FromScale(4)));
        var authored = Painted(1_000, Attachment.Shape("toe", 0, Circle2D.Create(.12f), style));
        Assert.Equal(authored.Count, enlarged.Count);
        Assert.Equal(authored.Max.X, enlarged.Max.X, 5);
    }

    [Fact]
    public void APatchIsCutToItsShapeAndCutAgainForACopyWithAnotherShape()
    {
        var skeleton = new Skeleton2D(new Joint2D("item", Skeleton2D.NoParent, default)) { Mounts = [Mount2D.On("item", 0)] };
        var red = ColorExtensions.FromHexRgb("#ff0000");
        System.Collections.Immutable.ImmutableArray<RenderEffect2D> effects =
            [new ClippedMarkingsEffect([new("#ff0000", [new(1, -3), new(5, -3), new(5, 3), new(1, 3)])])];
        var piece = Attachment.Shape("hide", 0, Rectangle2D.Create(new(-2, -1), new(2, 1)), new() { Fill = "#ffffff" }, effects: effects);
        LayeredMesh Painted(Attachment shape)
        {
            var mesh = new LayeredMesh(64);
            shape.Paint(mesh, CharacterPose.Rest(skeleton).Posed);
            return mesh;
        }

        // The patch reaches past the rectangle on three sides; only the part over it is painted.
        var (area, inside) = Measure(Painted(piece), red, point => point.X is > 1 and < 2 && point.Y is > -1 and < 1);
        Assert.True(inside);
        Assert.Equal(2f, area, 4);
        // Painting again uses the same cut.
        Assert.True(Painted(piece).Vertices.SequenceEqual(Painted(piece).Vertices));
        // Another shape gets a cut of its own.
        var wider = Attachment.Shape("hide", 0, Rectangle2D.Create(new(-4, -1), new(4, 1)), new() { Fill = "#ffffff" }, effects: effects);
        Assert.Equal(6f, Measure(Painted(wider), red, _ => true).Area, 4);
        Assert.Equal(2f, Measure(Painted(piece), red, _ => true).Area, 4);
    }

    [Fact]
    public void DenseMarkingsStayInPaintOrderBetweenFillAndOutline()
    {
        var mesh = new LayeredMesh();
        var shape = Rectangle2D.FromSize(2, 2);
        var mark = new PaintPatch("#ff0000", [new(-1, -1), new(1, -1), new(0, 1)]);
        var material = new RenderMaterial2D { Fill = "#ffffff", Outline = new("#000000", .1f) };
        ShapePainter2D.Paint(mesh, shape, material, Placed,
            [new ClippedMarkingsEffect([.. Enumerable.Repeat(mark, 64)])]);

        var vertices = mesh.Vertices.ToArray();
        var layers = vertices.Where(v => v.Color == Color4b.Red).Select(v => v.Layer).Distinct().ToArray();
        Assert.Equal(64, layers.Length);
        Assert.True(vertices.First(v => v.Color == Color4b.White).Layer > layers[0]);
        for (var i = 1; i < layers.Length; i++) Assert.True(layers[i - 1] > layers[i]);
        Assert.True(layers[^1] > vertices.First(v => v.Color == Color4b.Black).Layer);
    }
}
