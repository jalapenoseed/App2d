using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Immutable;
using static App2d.Cast.Skeletons.QuadrupedSkeleton;
using static App2d.Core.Rendering.Paints;

namespace App2d.Cast.Skeletons;

/// <summary>The drawn bodies of the four-legged animals, as attachments on the builds of <see cref="QuadrupedSkeleton"/>.</summary>
public static class QuadrupedBodies
{
    private const string NearSide = "#79bdb0", FarSide = "#527f78", Claw = "#f6e4bb", Outline = "#242a29";

    /// <summary>The plain quadruped, on <see cref="Skeleton"/>.</summary>
    public static ImmutableArray<Attachment> Quadruped { get; } =
    [
        .. Trunk(1f),
        Attachment.Shape("head", HeadToHeadUp, Ellipse2D.Create(new(0.37f, 0.29f), new(0.13f, 0.02f)),
            Paint("#79bdb0", 0.045f, "#242a29"), -0.24f, collision: CollisionMask.Hurt),
        Attachment.Shape("eye", HeadToHeadUp, Ellipse2D.Create(new(0.045f, 0.06f), new(0.34f, 0.01f)), Paint("#242a29"), -0.31f),
        Attachment.Shape("brow", HeadToHeadUp, SimplePolygon2D.Create([
            new(0.25f, 0.155f), new(0.41f, 0.1028f), new(0.386f, 0.065f), new(0.25f, 0.119f)]), Paint("#242a29"), -0.31f),
        Attachment.Shape("mouth", HeadToHeadUp, SimplePolygon2D.Create([
            new(0.235f, -0.194f), new(0.327f, -0.13f), new(0.465f, -0.198f), new(0.4512f, -0.21f), new(0.327f, -0.162f), new(0.2534f, -0.21f)]), Paint("#242a29"), -0.31f),
    ];

    /// <summary>The baby triceratops, on <see cref="Baby"/>: the quadruped's trunk at seven tenths, with its own frilled and horned head.</summary>
    public static ImmutableArray<Attachment> BabyTriceratops { get; } =
    [
        .. Trunk(0.7f),
        Attachment.Shape("head", HeadToHeadUp, SimplePolygon2D.Create([
            new(-0.2555f, -0.0997f), new(-0.0858f, -0.2139f), new(0.2537f, -0.252f), new(0.4099f, -0.1187f), new(0.4235f, -0.0045f),
            new(0.2537f, 0.105f), new(-0.0179f, 0.224f), new(-0.2419f, 0.1383f)]), Paint("#79bdb0", 0.045f, "#242a29"), -0.168f,
            collision: CollisionMask.Hurt | CollisionMask.Attack, collisionGroup: "horns"),
        Attachment.Shape("frill", HeadToHeadUp, SimplePolygon2D.Create([
            new(-0.3388f, -0.2187f), new(-0.1047f, -0.238f), new(0.1109f, 0.0228f), new(0.1355f, 0.3802f), new(0.0431f, 0.7087f),
            new(-0.037f, 0.728f), new(-0.117f, 0.6314f), new(-0.2156f, 0.6604f), new(-0.2895f, 0.5445f), new(-0.3881f, 0.5348f),
            new(-0.4189f, 0.3706f), new(-0.462f, 0.2643f), new(-0.4312f, 0.1001f), new(-0.4497f, -0.0255f)]), Paint("#91cebf", 0.045f, "#242a29"), -0.182f,
            collision: CollisionMask.Hurt),
        Attachment.Shape("far-brow-horn", HeadToHeadUp, SimplePolygon2D.Create([
            new(0.0882f, 0.2282f), new(0.1837f, 0.2484f), new(0.2618f, 0.4298f)]), Paint("#f6e4bb", 0.045f, "#242a29"), -0.1785f,
            collision: CollisionMask.Attack, collisionGroup: "horns"),
        Attachment.Shape("near-brow-horn", HeadToHeadUp, SimplePolygon2D.Create([
            new(-0.0658f, 0.2842f), new(0.0088f, 0.2324f), new(0.1358f, 0.4396f), new(0.0592f, 0.4189f)]), Paint("#f6e4bb", 0.045f, "#242a29"), -0.203f,
            collision: CollisionMask.Attack, collisionGroup: "horns"),
        Attachment.Shape("nose-horn", HeadToHeadUp, SimplePolygon2D.Create([
            new(0.3164f, 0.0952f), new(0.3854f, 0.07f), new(0.4396f, 0.21f)]), Paint("#f6e4bb", 0.045f, "#242a29"), -0.203f,
            collision: CollisionMask.Attack, collisionGroup: "horns"),
        Attachment.Shape("eye", HeadToHeadUp, Ellipse2D.Create(new(0.0378f, 0.0504f), new(0.238f, 0.007f)), Paint("#242a29"), -0.217f),
        Attachment.Shape("brow", HeadToHeadUp, SimplePolygon2D.Create([
            new(0.175f, 0.1085f), new(0.287f, 0.072f), new(0.2702f, 0.0455f), new(0.175f, 0.0833f)]), Paint("#242a29"), -0.217f),
        Attachment.Shape("mouth", HeadToHeadUp, SimplePolygon2D.Create([
            new(0.1645f, -0.1358f), new(0.2289f, -0.091f), new(0.3255f, -0.1386f), new(0.3158f, -0.147f), new(0.2289f, -0.1134f),
            new(0.1774f, -0.147f)]), Paint("#242a29"), -0.217f),
    ];

    /// <summary>The tail, four legs and marked body every quadruped shares, at a size. Edge widths stay as they are.</summary>
    private static IEnumerable<Attachment> Trunk(float scale)
    {
        var size = Similarity2D.FromScale(scale);
        Shape2D Scaled(Shape2D shape) => scale == 1f ? shape : shape.Transform(size);
        ImmutableArray<RenderEffect2D> bodyEffects =
        [
            new ClippedMarkingsEffect(
            [
                new("#397783", [new(-0.338f, 0.175f), new(-0.3612f, 0.2605f), new(-0.4244f, 0.3231f), new(-0.5108f, 0.346f), new(-0.5972f, 0.3231f), new(-0.6604f, 0.2605f), new(-0.6836f, 0.175f), new(-0.6604f, 0.0895f), new(-0.5972f, 0.0269f), new(-0.5108f, 0.004f), new(-0.4244f, 0.0269f), new(-0.3612f, 0.0895f)]),
                new("#397783", [new(-0.002f, 0.067f), new(-0.0187f, 0.13f), new(-0.0644f, 0.1761f), new(-0.1268f, 0.193f), new(-0.1892f, 0.1761f), new(-0.2349f, 0.13f), new(-0.2516f, 0.067f), new(-0.2349f, 0.004f), new(-0.1892f, -0.0421f), new(-0.1268f, -0.059f), new(-0.0644f, -0.0421f), new(-0.0187f, 0.004f)])
            ]).Transformed(size)
        ];

        return
        [
            Attachment.Shape("tail", TailToTailUp, Scaled(SimplePolygon2D.Create([
                new(0.075f, -0.1f), new(-0.52f, -0.0584f), new(-0.775f, 0.1964f), new(-0.452f, 0.0924f), new(0.075f, 0.264f)])),
                Paint("#79bdb0", 0.045f, "#242a29"), 0.02f * scale),
            .. Leg("far-hind", FarHindRootToFarHindJoint, FarSide, 0.3012f, scale, Scaled),
            .. Leg("far-front", FarFrontRootToFarFrontJoint, FarSide, 0.2942f, scale, Scaled),
            .. Leg("near-hind", NearHindRootToNearHindJoint, NearSide, 0.3012f, scale, Scaled),
            .. Leg("near-front", NearFrontRootToNearFrontJoint, NearSide, 0.2942f, scale, Scaled),
            Attachment.Shape("body", BodyToBodyUp, Scaled(Ellipse2D.Create(new(0.96f, 0.45f), new(-0.05f, 0.04f))),
                Paint("#79bdb0", 0.045f, "#242a29"), effects: bodyEffects, collision: CollisionMask.Hurt),
        ];
    }

    private static Attachment[] Leg(string name, MountId upper, string color, float upperRadius, float scale, Func<Shape2D, Shape2D> scaled)
    {
        var (lower, foot) = (upper + 1, upper + 2);
        var claw = Paint(Claw, 0.012f, Outline);
        var front = name.EndsWith("front", StringComparison.Ordinal);
        return
        [
            Attachment.Shape($"{name}-upper", upper, scaled(Ellipse2D.Create(new(0.125f, upperRadius), new(0f, upperRadius - 0.095f))),
                Paint(color, 0.045f, Outline), collision: CollisionMask.Hurt),
            Attachment.Shape($"{name}-lower", lower, scaled(Ellipse2D.Create(new(0.115f, 0.2681f), new(0f, 0.1931f))),
                Paint(color, 0.045f, Outline), -0.005f * scale, collision: CollisionMask.Hurt),
            Attachment.Shape($"{name}-paw", foot, scaled(SimplePolygon2D.Create([
                new(-0.165f, -0.093f), new(0.1842f, -0.093f), new(0.195f, -0.0094f), new(0.1014f, 0.094f), new(-0.075f, 0.105f), new(-0.1542f, 0.0214f)])),
                Paint(color, 0.045f, Outline), -0.015f * scale,
                collision: front ? CollisionMask.Hurt | CollisionMask.Attack : CollisionMask.Hurt,
                collisionGroup: front ? "hooves" : null),
            Attachment.Shape($"{name}-toe-0", foot, scaled(Ellipse2D.Create(new(0.0225f, 0.0325f), new(-0.08f, -0.055f))), claw, -0.025f * scale),
            Attachment.Shape($"{name}-toe-1", foot, scaled(Ellipse2D.Create(new(0.0225f, 0.0325f), new(0.005f, -0.055f))), claw, -0.025f * scale),
            Attachment.Shape($"{name}-toe-2", foot, scaled(Ellipse2D.Create(new(0.0225f, 0.0325f), new(0.09f, -0.055f))), claw, -0.025f * scale),
        ];
    }
}
