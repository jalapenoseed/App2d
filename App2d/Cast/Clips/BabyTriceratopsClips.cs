using App2d.Core.Animation;
using System.Collections.Immutable;
using static App2d.Cast.Skeletons.QuadrupedSkeleton;

namespace App2d.Cast.Clips;

/// <summary>The baby triceratops animations, for <see cref="Baby"/>. Values are changes from rest, in that skeleton's own units.</summary>
public static class BabyTriceratopsClips
{
    private static readonly Interpolator<Vector2f, float> Smooth = Interpolation.Default<Vector2f, float>().WithProgress(Easingf.Smooth);
    private static readonly Interpolator<float, float> SmoothTurn = Interpolation.ShortestAngle<float>().WithProgress(Easingf.Smooth);
    private static Interpolator<Vector2f, float> Cubic(Vector2f c1, Vector2f c2) => Interpolation.Cubic(c1, c2);

    /// <summary>The far front and near hind feet move together through the charge.</summary>
    private static readonly Track<Vector2f> ChargeOffPair = new(Smooth,
        new(0f, new(0f, 0f)), new(1f, new(0f, 0f)),
        new(1.0202f, new(-0.1348f, 0f), Cubic(new(-0.087f, 0f), new(0.0931f, 0f))),
        new(1.1214f, new(0.1372f, 0f), Cubic(new(0.2391f, 0.0626f), new(-0.1705f, 0.1707f))),
        new(1.2833f, new(-0.1496f, 0f), Cubic(new(-0.1473f, 0f), new(0.0979f, 0f))),
        new(1.4048f, new(0.1413f, 0f), Cubic(new(0.2265f, 0.0878f), new(-0.1884f, 0.148f))),
        new(1.5667f, new(-0.1483f, 0f), Cubic(new(-0.1338f, 0f), new(0.1121f, 0f))),
        new(1.6881f, new(0.1447f, 0f), Cubic(new(0.2126f, 0.1116f), new(-0.2039f, 0.1253f))),
        new(1.85f, new(-0.1462f, 0f)),
        new(2.05f, new(0.14f, 0f)), new(2.15f, new(0.1f, 0f)), new(2.7f, new(0f, 0f)));

    /// <summary>Every foot slides forward in the brake, then settles.</summary>
    private static readonly Track<Vector2f> BrakeSlide = Track.Of<Vector2f>(new(0f, new(0.105f, 0f)), new(0.3f, new(0.154f, 0f)), new(0.65f, new(0f, 0f)));

    public static SkeletonClip2D BabyTriceratopsBrake { get; } = new("baby-triceratops-brake", 0.65f)
    {
        Joints =
        [
            new(Body,
                Move: Track.Of<Vector2f>(new(0f, new(0f, -0.0385f)), new(0.25f, new(0.056f, -0.07f)), new(0.65f, new(0f, 0f))),
                Turn: Track.Angle(new(0f, 0f), new(0.325f, 0.08f), new(0.65f, 0f))),
            new(Head, 
                Turn: Track.Angle(new(0f, -0.32f), new(0.325f, 0.1f), new(0.65f, 0f))),
        ],
        Limbs =
        [
            new(FarHind, Target: BrakeSlide),
            new(FarFront, Target: BrakeSlide),
            new(NearHind, Target: BrakeSlide),
            new(NearFront, Target: BrakeSlide),
        ],
        Markers = [new("stop", 0.3f)],
    };

    public static SkeletonClip2D BabyTriceratopsCharge { get; } = new("baby-triceratops-charge", 2.7f)
    {
        Joints =
        [
            new(Body,
                Move: new(Smooth, new(0f, new(0f, 0f)), new(0.65f, new(0f, 0.02f)), new(1f, new(0f, -0.04f)), new(1.85f, new(0f, -0.04f)), new(2.15f, new(0.04f, -0.06f)), new(2.7f, new(0f, 0f)))),
            new(Head,
                Move: new(Smooth, new(0f, new(0f, 0f)), new(1f, new(0f, -0.09f)), new(1.85f, new(0f, -0.09f)), new(2.15f, new(0f, -0.04f)), new(2.7f, new(0f, 0f))),
                Turn: new(SmoothTurn, new(0f, -0.1f), new(0.65f, -0.2f), new(1f, -0.55f), new(1.85f, -0.55f), new(2.15f, 0.1f), new(2.7f, 0f))),
            new(Tail,
                Turn: new(SmoothTurn, new(0f, 0f), new(0.3f, 0.15f), new(0.65f, -0.1f), new(1.85f, -0.1f), new(2.7f, 0f))),
        ],
        Limbs =
        [
            new(FarHind,
                Target: new(Smooth,
                    new(0f, new(0f, 0f)), new(1f, new(0f, 0f)),
                    new(1.0202f, new(0.1348f, 0.0439f), Cubic(new(0.0748f, 0.1421f), new(-0.1651f, 0.0959f))),
                    new(1.1417f, new(-0.1499f, 0f), Cubic(new(-0.1529f, 0f), new(0.0898f, 0f))),
                    new(1.2631f, new(0.1393f, 0f), Cubic(new(0.2331f, 0.0753f), new(-0.1796f, 0.1595f))),
                    new(1.425f, new(-0.1491f, 0f), Cubic(new(-0.1407f, 0f), new(0.1051f, 0f))),
                    new(1.5464f, new(0.1431f, 0f), Cubic(new(0.2196f, 0.0994f), new(-0.1957f, 0.137f))),
                    new(1.7083f, new(-0.1474f, 0f), Cubic(new(-0.1277f, 0f), new(0.1196f, 0f))),
                    new(1.8298f, new(0.1461f, 0f)),
                    new(1.85f, new(0.1462f, 0.0223f)), new(2.05f, new(0.14f, 0f)), new(2.15f, new(0.1f, 0f)), new(2.7f, new(0f, 0f)))),
            new(FarFront, Target: ChargeOffPair),
            new(NearHind, Target: ChargeOffPair),
            new(NearFront,
                Target: new(Smooth,
                    new(0f, new(0f, 0f)), new(0.2f, new(0.12f, 0.1f)), new(0.4f, new(0.16f, 0f)), new(0.65f, new(-0.12f, 0f)), new(1f, new(0f, 0f)),
                    new(1.0202f, new(0.1348f, 0.0439f), Cubic(new(0.0748f, 0.1421f), new(-0.1651f, 0.0959f))),
                    new(1.1417f, new(-0.1499f, 0f), Cubic(new(-0.1529f, 0f), new(0.0898f, 0f))),
                    new(1.2631f, new(0.1393f, 0f), Cubic(new(0.2331f, 0.0753f), new(-0.1796f, 0.1595f))),
                    new(1.425f, new(-0.1491f, 0f), Cubic(new(-0.1407f, 0f), new(0.1051f, 0f))),
                    new(1.5464f, new(0.1431f, 0f), Cubic(new(0.2196f, 0.0994f), new(-0.1957f, 0.137f))),
                    new(1.7083f, new(-0.1474f, 0f), Cubic(new(-0.1277f, 0f), new(0.1196f, 0f))),
                    new(1.8298f, new(0.1461f, 0f)),
                    new(1.85f, new(0.1462f, 0.0223f)), new(2.05f, new(0.14f, 0f)), new(2.15f, new(0.1f, 0f)), new(2.7f, new(0f, 0f)))),
        ],
        Contacts = [
            new(FarHind, 0f, 1f, new(0f, 0f)), new(FarHind, 2.15f, 2.7f, new(0f, 0f)), new(FarFront, 0f, 1f, new(0f, 0f)),
            new(FarFront, 2.15f, 2.7f, new(0f, 0f)), new(NearHind, 0f, 1f, new(0f, 0f)), new(NearHind, 2.15f, 2.7f, new(0f, 0f)),
            new(NearFront, 2.15f, 2.7f, new(0f, 0f))],
        Markers = [new("scrape", 0.4f), new("rush", 1f), new("brake", 1.85f), new("recover", 2.15f)],
    };

    public static SkeletonClip2D BabyTriceratopsDeath { get; } = new("baby-triceratops-death", 0.8f)
    {
        Joints =
        [
            new(Body,
                Move: new(Smooth, new(0f, new(0f, 0f)), new(0.32f, new(-0.08f, -0.35f)), new(0.8f, new(-0.08f, -0.35f))),
                Turn: new(SmoothTurn, new(0f, 0f), new(0.32f, 0.12f), new(0.8f, 0.12f))),
        ],
    };

    public static SkeletonClip2D BabyTriceratopsHeadDown { get; } = new("baby-triceratops-head-down", 0.55f)
    {
        Joints =
        [
            new(Head,
                Move: Track.Of<Vector2f>(new(0f, new(0f, 0f)), new(0.55f, new(0f, -0.126f))),
                Turn: Track.Angle(new(0f, 0f), new(0.275f, -0.4f), new(0.55f, -0.95f))),
        ],
        Contacts = [
            new(FarHind, 0f, 0.55f, new(0f, 0f)), new(FarFront, 0f, 0.55f, new(0f, 0f)), new(NearHind, 0f, 0.55f, new(0f, 0f)),
            new(NearFront, 0f, 0.55f, new(0f, 0f))],
    };

    public static SkeletonClip2D BabyTriceratopsHit { get; } = new("baby-triceratops-hit", 0.3f)
    {
        Joints =
        [
            new(Body,
                Move: new(Smooth, new(0f, new(0f, 0f)), new(0.12f, new(-0.08f, 0f)), new(0.3f, new(0f, 0f))),
                Turn: new(SmoothTurn, new(0f, 0f), new(0.12f, 0.18f), new(0.3f, 0f))),
        ],
    };

    public static SkeletonClip2D BabyTriceratopsIdle { get; } = new("baby-triceratops-idle", 2f, loop: true)
    {
        Joints =
        [
            new(Body, Move: Track.Of<Vector2f>(new(0f, new(0f, 0f)), new(1f, new(0f, 0.0175f)), new(2f, new(0f, 0f)))),
            new(Head, Turn: Track.Angle(new(0f, 0f), new(1f, -0.025f), new(2f, 0f))),
            new(Tail, Turn: Track.Angle(new(0f, 0f), new(1f, 0.12f), new(2f, 0f))),
        ],
        Contacts = [
            new(FarHind, 0f, 2f, new(0f, 0f)), new(FarFront, 0f, 2f, new(0f, 0f)), new(NearHind, 0f, 2f, new(0f, 0f)),
            new(NearFront, 0f, 2f, new(0f, 0f))],
    };

    public static SkeletonClip2D BabyTriceratopsRecover { get; } = new("baby-triceratops-recover", 1.2f)
    {
        Joints =
        [
            new(Head,
                Move: Track.Of<Vector2f>(new(0f, new(0f, -0.126f)), new(1.2f, new(0f, 0f))),
                Turn: Track.Angle(new(0f, -0.95f), new(0.6f, -0.35f), new(1.2f, 0f))),
            new(Tail, Turn: Track.Angle(new(0f, -0.15f), new(0.6f, 0.16f), new(1.2f, 0f))),
        ],
        Contacts = [
            new(FarHind, 0f, 1.2f, new(0f, 0f)), new(FarFront, 0f, 1.2f, new(0f, 0f)), new(NearHind, 0f, 1.2f, new(0f, 0f)),
            new(NearFront, 0f, 1.2f, new(0f, 0f))],
    };

    public static SkeletonClip2D BabyTriceratopsRun { get; } = new("baby-triceratops-run", 0.65f, loop: true)
    {
        Joints =
        [
            new(Body,
                Move: Track.Of<Vector2f>(
                    new(0f, new(0f, 0f)), new(0.0813f, new(0f, 0.0175f)), new(0.2437f, new(0f, -0.0175f)), new(0.4062f, new(0f, 0.0175f)),
                    new(0.5687f, new(0f, -0.0175f)), new(0.65f, new(0f, 0f)))),
            new(Head, Turn: Track.Angle(new(0f, 0f), new(0.325f, -0.04f), new(0.65f, 0f))),
            new(Tail, Turn: Track.Angle(new(0f, 0.05f), new(0.325f, -0.12f), new(0.65f, 0.05f))),
        ],
        Limbs =
        [
            new(FarHind,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0.147f, 0f)),
                    new(0.39f, new(-0.147f, 0f), Cubic(new(-0.049f, 0.1715f), new(0.0491f, 0.1717f))),
                    new(0.65f, new(0.147f, 0f)))),
            new(FarFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(-0.098f, 0f)),
                    new(0.065f, new(-0.147f, 0f), Cubic(new(-0.049f, 0.1714f), new(0.0491f, 0.1717f))),
                    new(0.325f, new(0.147f, 0f)),
                    new(0.65f, new(-0.098f, 0f)))),
            new(NearHind,
                Target: Track.Of<Vector2f>(
                    new(0f, new(-0.098f, 0f)),
                    new(0.065f, new(-0.147f, 0f), Cubic(new(-0.049f, 0.1714f), new(0.0491f, 0.1717f))),
                    new(0.325f, new(0.147f, 0f)),
                    new(0.65f, new(-0.098f, 0f)))),
            new(NearFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0.147f, 0f)),
                    new(0.39f, new(-0.147f, 0f), Cubic(new(-0.049f, 0.1715f), new(0.0491f, 0.1717f))),
                    new(0.65f, new(0.147f, 0f)))),
        ],
        Contacts = [
            new(FarHind, 0f, 0.39f, new(0.147f, 0f)), new(FarFront, 0f, 0.065f, new(-0.098f, 0f)),
            new(FarFront, 0.325f, 0.65f, new(0.392f, 0f)), new(NearHind, 0f, 0.065f, new(-0.098f, 0f)),
            new(NearHind, 0.325f, 0.65f, new(0.392f, 0f)), new(NearFront, 0f, 0.39f, new(0.147f, 0f))],
        Travel = Track.Of<Vector2f>(new(0f, new(0f, 0f)), new(0.65f, new(0.49f, 0f))),
    };

    public static SkeletonClip2D BabyTriceratopsRush { get; } = new("baby-triceratops-rush", 0.48f, loop: true)
    {
        Joints =
        [
            new(Body,
                Move: Track.Of<Vector2f>(
                    new(0f, new(0f, -0.0385f)), new(0.06f, new(0f, -0.021f)), new(0.18f, new(0f, -0.056f)), new(0.3f, new(0f, -0.021f)),
                    new(0.42f, new(0f, -0.056f)), new(0.48f, new(0f, -0.0385f)))),
            new(Head, Turn: Track.Angle(new(0f, -0.32f), new(0.24f, -0.36f), new(0.48f, -0.32f))),
            new(Tail, Turn: Track.Angle(new(0f, 0.05f), new(0.24f, -0.12f), new(0.48f, 0.05f))),
        ],
        Limbs =
        [
            new(FarHind,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0.161f, 0f)),
                    new(0.288f, new(-0.161f, 0f), Cubic(new(-0.0537f, 0.1353f), new(0.0537f, 0.1356f))),
                    new(0.48f, new(0.161f, 0f)))),
            new(FarFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(-0.1073f, 0f)),
                    new(0.048f, new(-0.161f, 0f), Cubic(new(-0.0537f, 0.1353f), new(0.0537f, 0.1356f))),
                    new(0.24f, new(0.161f, 0f)),
                    new(0.48f, new(-0.1073f, 0f)))),
            new(NearHind,
                Target: Track.Of<Vector2f>(
                    new(0f, new(-0.1073f, 0f)),
                    new(0.048f, new(-0.161f, 0f), Cubic(new(-0.0537f, 0.1353f), new(0.0537f, 0.1356f))),
                    new(0.24f, new(0.161f, 0f)),
                    new(0.48f, new(-0.1073f, 0f)))),
            new(NearFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0.161f, 0f)),
                    new(0.288f, new(-0.161f, 0f), Cubic(new(-0.0537f, 0.1353f), new(0.0537f, 0.1356f))),
                    new(0.48f, new(0.161f, 0f)))),
        ],
        Contacts = [
            new(FarHind, 0f, 0.288f, new(0.161f, 0f)), new(FarFront, 0f, 0.048f, new(-0.1073f, 0f)),
            new(FarFront, 0.24f, 0.48f, new(0.4293f, 0f)), new(NearHind, 0f, 0.048f, new(-0.1073f, 0f)),
            new(NearHind, 0.24f, 0.48f, new(0.4293f, 0f)), new(NearFront, 0f, 0.288f, new(0.161f, 0f))],
        Travel = Track.Of<Vector2f>(new(0f, new(0f, 0f)), new(0.48f, new(0.5367f, 0f))),
    };

    public static SkeletonClip2D BabyTriceratopsScrape { get; } = new("baby-triceratops-scrape", 1.1f, loop: true)
    {
        Joints =
        [
            new(Head, Turn: Track.Angle(new(0f, -0.12f), new(0.55f, -0.18f), new(1.1f, -0.12f))),
        ],
        Limbs =
        [
            new(NearFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0f, 0f)), new(0.25f, new(0.112f, 0.084f)), new(0.45f, new(0.154f, 0f)), new(0.78f, new(-0.126f, 0f)),
                    new(1.1f, new(0f, 0f)))),
        ],
        Contacts = [new(FarHind, 0f, 1.1f, new(0f, 0f)), new(FarFront, 0f, 1.1f, new(0f, 0f)), new(NearHind, 0f, 1.1f, new(0f, 0f))],
        Markers = [new("scrape", 0.45f)],
    };

    public static SkeletonClip2D BabyTriceratopsWalk { get; } = new("baby-triceratops-walk", 1.2f, loop: true)
    {
        Joints =
        [
            new(Body,
                Move: Track.Of<Vector2f>(
                    new(0f, new(0f, 0f)), new(0.15f, new(0f, 0.0175f)), new(0.45f, new(0f, -0.0175f)), new(0.75f, new(0f, 0.0175f)),
                    new(1.05f, new(0f, -0.0175f)), new(1.2f, new(0f, 0f)))),
            new(Head, Turn: Track.Angle(new(0f, 0f), new(0.6f, -0.04f), new(1.2f, 0f))),
            new(Tail, Turn: Track.Angle(new(0f, 0.05f), new(0.6f, -0.12f), new(1.2f, 0.05f))),
        ],
        Limbs =
        [
            new(FarHind,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0.105f, 0f)),
                    new(0.72f, new(-0.105f, 0f), Cubic(new(-0.0349f, 0.1173f), new(0.0349f, 0.1175f))),
                    new(1.2f, new(0.105f, 0f)))),
            new(FarFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(-0.07f, 0f)),
                    new(0.12f, new(-0.105f, 0f), Cubic(new(-0.0349f, 0.1173f), new(0.0349f, 0.1175f))),
                    new(0.6f, new(0.105f, 0f)),
                    new(1.2f, new(-0.07f, 0f)))),
            new(NearHind,
                Target: Track.Of<Vector2f>(
                    new(0f, new(-0.07f, 0f)),
                    new(0.12f, new(-0.105f, 0f), Cubic(new(-0.0349f, 0.1173f), new(0.0349f, 0.1175f))),
                    new(0.6f, new(0.105f, 0f)),
                    new(1.2f, new(-0.07f, 0f)))),
            new(NearFront,
                Target: Track.Of<Vector2f>(
                    new(0f, new(0.105f, 0f)),
                    new(0.72f, new(-0.105f, 0f), Cubic(new(-0.0349f, 0.1173f), new(0.0349f, 0.1175f))),
                    new(1.2f, new(0.105f, 0f)))),
        ],
        Contacts = [
            new(FarHind, 0f, 0.72f, new(0.105f, 0f)), new(FarFront, 0f, 0.12f, new(-0.07f, 0f)), new(FarFront, 0.6f, 1.2f, new(0.28f, 0f)),
            new(NearHind, 0f, 0.12f, new(-0.07f, 0f)), new(NearHind, 0.6f, 1.2f, new(0.28f, 0f)), new(NearFront, 0f, 0.72f, new(0.105f, 0f))],
        Travel = Track.Of<Vector2f>(new(0f, new(0f, 0f)), new(1.2f, new(0.35f, 0f))),
    };

    public static ImmutableArray<SkeletonClip2D> All { get; } = 
    [
        BabyTriceratopsBrake,
        BabyTriceratopsCharge,
        BabyTriceratopsDeath,
        BabyTriceratopsHeadDown,
        BabyTriceratopsHit,
        BabyTriceratopsIdle,
        BabyTriceratopsRecover,
        BabyTriceratopsRun,
        BabyTriceratopsRush,
        BabyTriceratopsScrape,
        BabyTriceratopsWalk
    ];
}
