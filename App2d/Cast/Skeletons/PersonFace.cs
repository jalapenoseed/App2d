using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry;
using App2d.Core.Geometry.Curves;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Curves;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Immutable;
using App2d.Core.Kinematics;

namespace App2d.Cast.Skeletons;

/// <summary>The person's face, for the head mount of <see cref="PersonSkeleton"/>: eyes, brows and a mouth, and every expression they can make.</summary>
public static class PersonFace
{
    public const string Slot = "face";
    public const string Default = "relaxed";
    public const float WinceSeconds = .38f;
    private const float Layer = -.122f;
    private const int CurveSegments = 32;
    private static readonly Vector2f Origin = new(.065f, 0);

    private sealed record Piece(string Name, RenderMaterial2D Material, float Layer = 0);
    private sealed record Look(string Name, bool Blinks, params ImmutableArray<(string Piece, IGeometryValue2D Geometry)> Shows);

    private static readonly ImmutableArray<Piece> Pieces =
        [
            new("left-pupil", new() { Fill = "#222b32" }),
            new("left-white", new() { Fill = "#ffffff" }, -0.002f),
            new("left-dot", new() { Fill = "#222b32" }, -0.004f),
            new("left-lid", new() { Fill = "#222b32", StrokeWidth = 0.027f }),
            new("left-cross", new() { Fill = "#222b32" }),
            new("left-brow", new() { Fill = "#222b32", StrokeWidth = 0.0324f }),
            new("right-pupil", new() { Fill = "#222b32" }),
            new("right-white", new() { Fill = "#ffffff" }, -0.002f),
            new("right-dot", new() { Fill = "#222b32" }, -0.004f),
            new("right-lid", new() { Fill = "#222b32", StrokeWidth = 0.027f }),
            new("right-cross", new() { Fill = "#222b32" }),
            new("right-brow", new() { Fill = "#222b32", StrokeWidth = 0.0324f }),
            new("mouth", new() { Fill = "#222b32", StrokeWidth = 0.0311f }),
            new("mouth-open", new() { Fill = "#222b32" }),
        ];
    private static readonly ImmutableArray<Look> Looks =
        [
            new("relaxed", true,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(-0.0498f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(0.1798f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.116f), new(0.065f, -0.116f), new(0.177f, -0.116f)))),
            new("happy", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(-0.0498f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(0.1798f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.116f), new(0.065f, -0.1876f), new(0.177f, -0.116f)))),
            new("focused", true,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(-0.0442f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(0.1854f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.116f), new(0.065f, -0.0885f), new(0.177f, -0.116f)))),
            new("determined", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0113f), new(-0.0498f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0113f), new(0.1798f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.0302f, -0.116f), new(0.065f, -0.0885f), new(0.1602f, -0.116f)))),
            new("angry", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0264f), new(-0.0498f, 0.0696f))),
                ("left-brow", LineSegmentCurve2D.Create(new(-0.103f, 0.2059f), new(0.0034f, 0.1305f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0264f), new(0.1798f, 0.0696f))),
                ("right-brow", LineSegmentCurve2D.Create(new(0.1266f, 0.1305f), new(0.233f, 0.2059f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.116f), new(0.065f, -0.0168f), new(0.177f, -0.116f)))),
            new("worried", true,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(-0.0498f, 0.0696f))),
                ("left-brow", LineSegmentCurve2D.Create(new(-0.103f, 0.1488f), new(0.0034f, 0.2016f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0377f), new(0.1798f, 0.0696f))),
                ("right-brow", LineSegmentCurve2D.Create(new(0.1266f, 0.2016f), new(0.233f, 0.1488f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.019f, -0.116f), new(0.065f, -0.0168f), new(0.149f, -0.116f)))),
            new("surprised", false,
                ("left-pupil", Ellipse2D.Create(new(0.0493f, 0.0822f), new(-0.0498f, 0.0696f))),
                ("left-white", Ellipse2D.Create(new(0.0379f, 0.0691f), new(-0.0498f, 0.0696f))),
                ("left-dot", Ellipse2D.Create(new(0.0145f, 0.015f), new(-0.0498f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0493f, 0.0822f), new(0.1798f, 0.0696f))),
                ("right-white", Ellipse2D.Create(new(0.0379f, 0.0691f), new(0.1798f, 0.0696f))),
                ("right-dot", Ellipse2D.Create(new(0.0145f, 0.015f), new(0.1798f, 0.0696f))),
                ("mouth-open", Ellipse2D.Create(new(0.0616f, 0.0597f), new(0.065f, -0.1218f)))),
            new("panic", false,
                ("left-pupil", Ellipse2D.Create(new(0.0493f, 0.1005f), new(-0.0498f, 0.0696f))),
                ("left-white", Ellipse2D.Create(new(0.0379f, 0.0844f), new(-0.0498f, 0.0696f))),
                ("left-dot", Ellipse2D.Create(new(0.0119f, 0.0123f), new(-0.0498f, 0.0696f))),
                ("left-brow", LineSegmentCurve2D.Create(new(-0.103f, 0.1828f), new(0.0034f, 0.2092f))),
                ("right-pupil", Ellipse2D.Create(new(0.0493f, 0.1005f), new(0.1798f, 0.0696f))),
                ("right-white", Ellipse2D.Create(new(0.0379f, 0.0844f), new(0.1798f, 0.0696f))),
                ("right-dot", Ellipse2D.Create(new(0.0119f, 0.0123f), new(0.1798f, 0.0696f))),
                ("right-brow", LineSegmentCurve2D.Create(new(0.1266f, 0.2092f), new(0.233f, 0.1828f))),
                ("mouth-open", Ellipse2D.Create(new(0.1232f, 0.0899f), new(0.065f, -0.1218f)))),
            new("hurt", false,
                ("left-lid", QuadraticBezier2D.Create(new(-0.0946f, 0.0754f), new(-0.0498f, 0.0754f), new(-0.005f, 0.0754f))),
                ("right-lid", QuadraticBezier2D.Create(new(0.135f, 0.0638f), new(0.1798f, 0.0638f), new(0.2246f, 0.0638f))),
                ("mouth-open", Ellipse2D.Create(new(0.1232f, 0.0333f), new(0.065f, -0.1218f)))),
            new("strained", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0132f), new(-0.0498f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0132f), new(0.1798f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.0582f, -0.116f), new(0.065f, -0.0499f), new(0.1882f, -0.116f)))),
            new("smug", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0149f), new(-0.0428f, 0.0797f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0228f), new(0.1868f, 0.0595f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.1302f), new(0.065f, -0.1766f), new(0.177f, -0.1018f)))),
            new("confused", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0245f), new(-0.0568f, 0.0841f))),
                ("left-brow", LineSegmentCurve2D.Create(new(-0.103f, 0.1943f), new(0.0034f, 0.1943f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0358f), new(0.1728f, 0.0551f))),
                ("right-brow", LineSegmentCurve2D.Create(new(0.1266f, 0.1421f), new(0.233f, 0.1421f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.0022f, -0.1363f), new(0.065f, -0.0664f), new(0.1322f, -0.0957f)))),
            new("delighted", false,
                ("left-lid", QuadraticBezier2D.Create(new(-0.0946f, 0.0696f), new(-0.0498f, 0.1479f), new(-0.005f, 0.0696f))),
                ("right-lid", QuadraticBezier2D.Create(new(0.135f, 0.0696f), new(0.1798f, 0.1479f), new(0.2246f, 0.0696f))),
                ("mouth-open", Ellipse2D.Create(new(0.1344f, 0.0748f), new(0.065f, -0.1218f)))),
            new("tired", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0113f), new(-0.0498f, 0.0696f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0113f), new(0.1798f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.0134f, -0.116f), new(0.065f, -0.0444f), new(0.1434f, -0.116f)))),
            new("blink", false,
                ("left-lid", QuadraticBezier2D.Create(new(-0.0946f, 0.0696f), new(-0.0498f, 0.0696f), new(-0.005f, 0.0696f))),
                ("right-lid", QuadraticBezier2D.Create(new(0.135f, 0.0696f), new(0.1798f, 0.0696f), new(0.2246f, 0.0696f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.116f), new(0.065f, -0.116f), new(0.177f, -0.116f)))),
            new("knocked-out", false,
                ("left-cross", SimplePolygon2D.Create([new(-0.0878f, 0.0999f), new(-0.0791f, 0.109f), new(-0.0498f, 0.0786f), new(-0.0205f, 0.109f), new(-0.0118f, 0.0999f), new(-0.0411f, 0.0696f), new(-0.0118f, 0.0393f), new(-0.0205f, 0.0302f), new(-0.0498f, 0.0606f), new(-0.0791f, 0.0302f), new(-0.0878f, 0.0393f), new(-0.0585f, 0.0696f)])),
                ("right-cross", SimplePolygon2D.Create([new(0.1418f, 0.0999f), new(0.1505f, 0.109f), new(0.1798f, 0.0786f), new(0.2091f, 0.109f), new(0.2178f, 0.0999f), new(0.1885f, 0.0696f), new(0.2178f, 0.0393f), new(0.2091f, 0.0302f), new(0.1798f, 0.0606f), new(0.1505f, 0.0302f), new(0.1418f, 0.0393f), new(0.1711f, 0.0696f)])),
                ("mouth-open", Ellipse2D.Create(new(0.0728f, 0.0371f), new(0.065f, -0.1218f)))),
            new("grumpy", false,
                ("left-pupil", Ellipse2D.Create(new(0.0252f, 0.0264f), new(-0.0498f, 0.0696f))),
                ("left-brow", LineSegmentCurve2D.Create(new(-0.103f, 0.2059f), new(0.0034f, 0.1305f))),
                ("right-pupil", Ellipse2D.Create(new(0.0252f, 0.0264f), new(0.1798f, 0.0696f))),
                ("right-brow", LineSegmentCurve2D.Create(new(0.1266f, 0.1305f), new(0.233f, 0.2059f))),
                ("mouth", QuadraticBezier2D.Create(new(-0.047f, -0.116f), new(0.065f, -0.0168f), new(0.177f, -0.116f)))),
        ];

    private static readonly AttachmentAnimation AmbientBlink = Blink(3.7f, 3.54f, 3.62f);

    private static bool IsPupil(string piece) => piece is "left-pupil" or "right-pupil";
    private static string Name(string piece) => Slot + "/" + piece;

    private static AttachmentAnimation Blink(float duration, float open, float closed)
    {
        var scale = Track.Of<Vector2f>(new(open, Vector2f.One), new(closed, new(1, 0)), new(duration, Vector2f.One));
        Ellipse2D? ScalePupil(Ellipse2D pupil, float time)
        {
            var factor = scale.Sample(time);
            if (factor.X <= 1e-4f || factor.Y <= 1e-4f) return null;
            // A nearly open blink can reuse the expression's resting pupil.
            return Vector2f.DistanceSquared(factor, Vector2f.One) <= 1e-12f ? pupil : pupil.ScaleRadii(factor);
        }
        return new(duration, [.. Pieces.Where(piece => IsPupil(piece.Name))
            .Select(piece => AttachmentTrack.ModifyShape<Ellipse2D>(Name(piece.Name), ScalePupil))]);
    }

    public static AttachmentStateTrack State(Track<string> state) => new(Slot, state);

    public static Worn Wear(MountId mount, float size = 1, string state = Default)
    {
        var placement = Similarity2D.FromScale(size, Origin);
        var states = Looks.ToImmutableDictionary(look => look.Name, look =>
        {
            var geometry = look.Shows.ToDictionary(entry => entry.Piece, entry => entry.Geometry);
            var shown = ImmutableArray.CreateBuilder<Attachment>(geometry.Count);
            foreach (var piece in Pieces)
            {
                if (geometry.TryGetValue(piece.Name, out var value)) shown.Add(Bind(piece, value, look.Blinks, mount).Transformed(placement));
            }
            return new AttachmentState(shown.MoveToImmutable(), look.Blinks ? AmbientBlink : null);
        });

        return new(Slot, mount, states[state].Pieces, Behind: []) { Animation = new(state, states) };
    }

    private static MountedAttachment Bind(Piece piece, IGeometryValue2D geometry, bool blinks, MountId mount)
    {
        var name = Name(piece.Name);
        var layer = Layer + piece.Layer;
        switch (geometry)
        {
            case Ellipse2D ellipse when blinks && IsPupil(piece.Name):
                return new MountedShape(name, mount, ellipse.ScaleRadii(new(1, .8f)), piece.Material, layer);
            case Shape2D shape:
                return new MountedShape(name, mount, shape, piece.Material, layer);
            case LineSegmentCurve2D line:
                return new MountedPath(name, mount, [line.Start, line.End], piece.Material, layer);
            case ICurve2D curve:
                var stroke = new Vector2f[CurveSegments + 1];
                curve.Ops.Sample(stroke);
                return new MountedPath(name, mount, [.. stroke], piece.Material, layer);
            default:
                throw new InvalidDataException($"Cannot mount {geometry.Kind} on '{piece.Name}'.");
        }
    }
}
