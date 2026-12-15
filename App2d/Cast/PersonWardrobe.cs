using App2d.Core.Animation;
using App2d.Cast.Skeletons;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Immutable;
using App2d.Core.Kinematics;
using static App2d.Core.Characters.Attachments.Paints;

namespace App2d.Cast;

/// <summary>
/// Reusable wardrobe, shield, prop, and weapon parts for <see cref="PersonSkeleton"/>. Reusable items are registered as
/// mount-independent <see cref="CharacterPart"/>s and shared <see cref="RenderMaterial2D"/>s in <see cref="GameResources"/>.
/// </summary>
public static class PersonWardrobe
{
    private static SimplePolygon2D Polygon(params ReadOnlySpan<Vector2f> outline) =>
        SimplePolygon2D.Create(outline.ToArray());

    private static readonly SimplePolygon2D BootBody = Polygon(
        new(-0.058f, -0.023f), new(0.145f, -0.023f), new(0.153f, -0.006f), new(0.145f, 0.027f), new(0.11f, 0.045f),
        new(0.047f, 0.055f), new(0.043f, 0.165f), new(-0.05f, 0.165f));
    private static readonly SimplePolygon2D BootSole = Polygon(
        new(-0.06f, -0.024f), new(0.147f, -0.024f), new(0.153f, -0.009f), new(-0.06f, -0.009f));
    private static readonly Rectangle2D BootCuff = Rectangle2D.Create(new(-0.052f, 0.135f), new(0.045f, 0.163f));
    private static readonly SimplePolygon2D CavemanBeardSmall = Polygon(
        new(-0.2993f, -0.1966f), new(-0.247f, -0.2076f), new(-0.285f, -0.3277f), new(-0.19f, -0.295f),
        new(-0.2042f, -0.4152f), new(-0.0998f, -0.3933f), new(-0.0712f, -0.5026f), new(0.0143f, -0.437f),
        new(0.076f, -0.5353f), new(0.1425f, -0.3824f), new(0.228f, -0.4261f), new(0.228f, -0.2731f),
        new(0.323f, -0.3168f), new(0.266f, -0.1857f), new(0.304f, -0.142f), new(0.2565f, -0.0492f),
        new(0.209f, -0.0874f), new(0.19f, -0.1966f), new(-0.076f, -0.1966f), new(-0.0998f, -0.1092f),
        new(-0.171f, -0.0601f), new(-0.2422f, 0.0164f));
    private static readonly SimplePolygon2D WildHairLowerSmall = Polygon(
        new(-0.2755f, 0.19f), new(-0.3515f, 0.057f), new(-0.2945f, 0.057f), new(-0.3705f, -0.0855f),
        new(-0.2945f, -0.057f), new(-0.304f, -0.2185f), new(-0.1995f, -0.1615f), new(0.2185f, -0.171f),
        new(0.323f, -0.2185f), new(0.2945f, -0.0475f), new(0.361f, -0.095f), new(0.304f, 0.1235f),
        new(0.2185f, 0.2565f));
    private static readonly SimplePolygon2D WildHairUpperSmall = Polygon(
        new(-0.209f, 0.0268f), new(-0.171f, 0.1288f), new(-0.1045f, 0.2362f), new(-0.0143f, 0.204f),
        new(0.0665f, 0.2576f), new(0.1615f, 0.1932f), new(0.2755f, 0.204f), new(0.2185f, 0.2684f),
        new(0.266f, 0.3221f), new(0.1425f, 0.3328f), new(0.1805f, 0.4079f), new(0.0428f, 0.365f),
        new(0.0333f, 0.4616f), new(-0.057f, 0.365f), new(-0.1425f, 0.4294f), new(-0.1425f, 0.3221f),
        new(-0.2755f, 0.3435f), new(-0.2185f, 0.2469f), new(-0.285f, 0.2576f), new(-0.2565f, 0.1074f));
    private static readonly SimplePolygon2D HideWrapBodyWide = Polygon(
        new(-0.29f, -0.0788f), new(-0.1668f, -0.0525f), new(-0.0798f, -0.1155f),
        new(0.0145f, -0.0683f), new(0.1087f, -0.1207f), new(0.1812f, -0.0525f),
        new(0.2973f, -0.0788f), new(0.261f, 0.084f), new(-0.261f, 0.084f));
    private static readonly SimplePolygon2D HideWrapBeltWide = Polygon(
        new(-0.2755f, 0.0262f), new(0.2755f, 0.0262f), new(0.2682f, 0.0892f), new(-0.2682f, 0.0892f));
    private static readonly ImmutableArray<PaintPatch> HideWrapSpotsWide =
    [
        new("#765033", [
            new(-0.1371f, -0.0158f), new(-0.1428f, -0.0009f), new(-0.1556f, 0.0028f),
            new(-0.1659f, -0.0075f), new(-0.1659f, -0.024f), new(-0.1556f, -0.0343f), new(-0.1428f, -0.0306f)]),
        new("#765033", [
            new(0.1481f, -0.021f), new(0.1415f, -0.0038f), new(0.1266f, 0.0004f),
            new(0.1146f, -0.0115f), new(0.1146f, -0.0305f), new(0.1266f, -0.0424f), new(0.1415f, -0.0382f)]),
    ];
    private static readonly SimplePolygon2D CavemanBeardLarge = Polygon(
        new(-0.3307f, -0.1739f), new(-0.273f, -0.1835f), new(-0.315f, -0.2898f), new(-0.21f, -0.2608f),
        new(-0.2258f, -0.3671f), new(-0.1103f, -0.3478f), new(-0.0788f, -0.4444f), new(0.0158f, -0.3864f),
        new(0.084f, -0.4733f), new(0.1575f, -0.3381f), new(0.252f, -0.3767f), new(0.252f, -0.2415f),
        new(0.357f, -0.2801f), new(0.294f, -0.1642f), new(0.336f, -0.1256f), new(0.2835f, -0.0435f),
        new(0.231f, -0.0773f), new(0.21f, -0.1739f), new(-0.084f, -0.1739f), new(-0.1103f, -0.0966f),
        new(-0.189f, -0.0531f), new(-0.2677f, 0.0145f));
    private static readonly SimplePolygon2D WildHairLowerLarge = Polygon(
        new(-0.3045f, 0.21f), new(-0.3885f, 0.063f), new(-0.3255f, 0.063f), new(-0.4095f, -0.0945f),
        new(-0.3255f, -0.063f), new(-0.336f, -0.2415f), new(-0.2205f, -0.1785f), new(0.2415f, -0.189f),
        new(0.357f, -0.2415f), new(0.3255f, -0.0525f), new(0.399f, -0.105f), new(0.336f, 0.1365f),
        new(0.2415f, 0.2835f));
    private static readonly SimplePolygon2D WildHairUpperLarge = Polygon(
        new(-0.231f, 0.0297f), new(-0.189f, 0.1424f), new(-0.1155f, 0.261f), new(-0.0158f, 0.2254f),
        new(0.0735f, 0.2848f), new(0.1785f, 0.2136f), new(0.3045f, 0.2254f), new(0.2415f, 0.2966f),
        new(0.294f, 0.3559f), new(0.1575f, 0.3678f), new(0.1995f, 0.4509f), new(0.0473f, 0.4034f),
        new(0.0367f, 0.5102f), new(-0.063f, 0.4034f), new(-0.1575f, 0.4746f), new(-0.1575f, 0.3559f),
        new(-0.3045f, 0.3797f), new(-0.2415f, 0.2729f), new(-0.315f, 0.2848f), new(-0.2835f, 0.1187f));
    private static readonly SimplePolygon2D HideWrapBody = Polygon(
        new(-0.21f, -0.0712f), new(-0.1207f, -0.0475f), new(-0.0578f, -0.1045f),
        new(0.0105f, -0.0617f), new(0.0788f, -0.1092f), new(0.1313f, -0.0475f),
        new(0.2152f, -0.0712f), new(0.189f, 0.076f), new(-0.189f, 0.076f));
    private static readonly SimplePolygon2D HideWrapBelt = Polygon(
        new(-0.1995f, 0.0238f), new(0.1995f, 0.0238f), new(0.1943f, 0.0808f), new(-0.1943f, 0.0808f));
    private static readonly ImmutableArray<PaintPatch> HideWrapSpots =
    [
        new("#765033", [
            new(-0.095f, -0.0143f), new(-0.1008f, 0.0006f), new(-0.1136f, 0.0043f),
            new(-0.1239f, -0.006f), new(-0.1239f, -0.0225f), new(-0.1136f, -0.0328f), new(-0.1008f, -0.0291f)]),
        new("#765033", [
            new(0.1121f, -0.019f), new(0.1055f, -0.0018f), new(0.0906f, 0.0024f),
            new(0.0786f, -0.0095f), new(0.0786f, -0.0285f), new(0.0906f, -0.0404f), new(0.1055f, -0.0362f)]),
    ];
    private static readonly SimplePolygon2D HairShortBackLock = Polygon(
        new(-0.25f, 0.18f), new(-0.28f, 0.03f), new(-0.25f, -0.14f), new(-0.19f, -0.17f), new(-0.19f, 0.19f));
    private static readonly SimplePolygon2D HairShortTop = Polygon(
        new(-0.22f, 0.0217f), new(-0.18f, 0.1044f), new(-0.11f, 0.1914f), new(-0.015f, 0.1653f),
        new(0.07f, 0.2088f), new(0.17f, 0.1566f), new(0.29f, 0.1653f), new(0.23f, 0.2175f),
        new(0.28f, 0.261f), new(0.15f, 0.2697f), new(0.19f, 0.3306f), new(0.045f, 0.2958f),
        new(0.035f, 0.3741f), new(-0.06f, 0.2958f), new(-0.15f, 0.348f), new(-0.15f, 0.261f),
        new(-0.29f, 0.2784f), new(-0.23f, 0.2001f), new(-0.3f, 0.2088f), new(-0.27f, 0.087f));
    private static readonly SimplePolygon2D HairShortBackShape = Polygon(
        new(-0.28f, -0.06f), new(-0.23f, -0.17f), new(-0.12f, -0.24f), new(0.11f, -0.25f),
        new(0.22f, -0.19f), new(0.28f, -0.08f), new(0.29f, 0.16f), new(0.23f, 0.22f), new(0.28f, 0.26f),
        new(0.15f, 0.27f), new(0.19f, 0.33f), new(0.045f, 0.3f), new(0.035f, 0.37f), new(-0.06f, 0.3f),
        new(-0.15f, 0.35f), new(-0.15f, 0.26f), new(-0.29f, 0.28f), new(-0.23f, 0.2f), new(-0.3f, 0.21f),
        new(-0.27f, 0.1f));

    private static readonly SimplePolygon2D HammerShape1 = Polygon(
        new(-0.128f, -0.028f), new(0.728f, -0.028f), new(0.74f, -0.016f), new(0.74f, 0.016f), new(0.728f, 0.028f),
        new(-0.128f, 0.028f), new(-0.14f, 0.016f), new(-0.14f, -0.016f));
    private static readonly SimplePolygon2D HammerShape2 = Polygon(
        new(-0.088f, -0.041f), new(0.158f, -0.041f), new(0.17f, -0.029f), new(0.17f, 0.029f), new(0.158f, 0.041f),
        new(-0.088f, 0.041f), new(-0.1f, 0.029f), new(-0.1f, -0.029f));
    private static readonly SimplePolygon2D HammerShape3 = Polygon(
        new(0.598f, -0.046f), new(0.642f, -0.046f), new(0.65f, -0.038f), new(0.65f, 0.038f), new(0.642f, 0.046f),
        new(0.598f, 0.046f), new(0.59f, 0.038f), new(0.59f, -0.038f));
    private static readonly SimplePolygon2D HammerShape4 = Polygon(
        new(0.69f, -0.165f), new(0.91f, -0.165f), new(0.95f, -0.125f), new(0.95f, 0.125f), new(0.91f, 0.165f),
        new(0.69f, 0.165f), new(0.65f, 0.125f), new(0.65f, -0.125f));
    private static readonly SimplePolygon2D HammerShape5 = Polygon(
        new(0.662f, -0.193f), new(0.938f, -0.193f), new(0.96f, -0.171f), new(0.96f, -0.142f), new(0.938f, -0.12f),
        new(0.662f, -0.12f), new(0.64f, -0.142f), new(0.64f, -0.171f));
    private static readonly SimplePolygon2D HammerShape6 = Polygon(
        new(0.662f, 0.12f), new(0.938f, 0.12f), new(0.96f, 0.142f), new(0.96f, 0.171f), new(0.938f, 0.193f),
        new(0.662f, 0.193f), new(0.64f, 0.171f), new(0.64f, 0.142f));
    private static readonly SimplePolygon2D HammerShape7 = Polygon(
        new(0.768f, -0.115f), new(0.832f, -0.115f), new(0.844f, -0.103f), new(0.844f, 0.103f), new(0.832f, 0.115f),
        new(0.768f, 0.115f), new(0.756f, 0.103f), new(0.756f, -0.103f));

    private static readonly SimplePolygon2D RockThrowerPouch = Polygon(
        new(-0.39f, -0.12f), new(-0.58f, -0.02f), new(-0.56f, 0.25f), new(-0.39f, 0.29f), new(-0.21f, 0.22f),
        new(-0.23f, -0.05f));
    private static readonly SimplePolygon2D RockThrowerStrap = Polygon(
        new(-0.42f, 0.18f), new(0.13f, 0.71f), new(0.17f, 0.67f), new(-0.37f, 0.13f));
    private static readonly SimplePolygon2D SandalSole = Polygon(
        new(-0.053f, -0.023f), new(0.135f, -0.023f), new(0.15f, -0.012f), new(0.146f, 0.004f), new(-0.05f, 0.004f));
    private static readonly SimplePolygon2D SandalBackStrap = Polygon(
        new(-0.037f, 0.003f), new(-0.015f, 0.003f), new(0.009f, 0.072f), new(-0.014f, 0.078f));
    private static readonly SimplePolygon2D SandalFrontStrap = Polygon(
        new(0.054f, 0.003f), new(0.079f, 0.003f), new(0.06f, 0.038f), new(0.037f, 0.033f));
    private static readonly Vector2f[] ScavengedShellOutline =
    [
        new(-0.10f, -0.62f), new(0.19f, -0.58f), new(0.37f, -0.35f), new(0.41f, -0.04f), new(0.33f, 0.33f),
        new(0.15f, 0.58f), new(-0.10f, 0.62f), new(-0.33f, 0.40f), new(-0.39f, 0.07f), new(-0.33f, -0.35f),
    ];
    private static readonly SimplePolygon2D ScavengedShellGuardSilhouette = Polygon(
        new(-0.08f, -0.61f), new(0.11f, -0.58f), new(0.23f, -0.32f), new(0.25f, 0.01f), new(0.22f, 0.33f),
        new(0.10f, 0.58f), new(-0.08f, 0.61f), new(-0.16f, 0.39f), new(-0.18f, 0.06f), new(-0.16f, -0.34f));
    private static readonly IndexedMesh3D ScavengedShellBackSolid = MeshGenerators3D.Extrude(
        [.. ScavengedShellOutline.Select(p => new Vector3f(p.X * 0.80f, p.Y * 0.80f, 0.041f))], 0.020f);
    private static readonly IndexedMesh3D ScavengedShellRimSolid = MeshGenerators3D.Extrude(
        [.. ScavengedShellOutline.Select(p => new Vector3f(p.X, p.Y, -0.012f))], 0.084f);
    private static readonly IndexedMesh3D ScavengedShellDomeSolid = BuildScavengedShellDome();
    private static readonly IndexedMesh3D ScavengedShellLowerScuteSolid = ExtrudeTiltedScute(
        [new(-0.08f, -0.45f), new(0.09f, -0.44f), new(0.16f, -0.30f), new(0.08f, -0.18f), new(-0.07f, -0.18f), new(-0.14f, -0.31f)],
        z0: -0.195f, slopeX: -0.04f, slopeY: -0.22f, thickness: 0.056f);
    private static readonly IndexedMesh3D ScavengedShellMidScuteSolid = ExtrudeTiltedScute(
        [new(-0.08f, -0.13f), new(0.10f, -0.13f), new(0.18f, 0.01f), new(0.10f, 0.14f), new(-0.08f, 0.14f), new(-0.15f, 0.01f)],
        z0: -0.194f, slopeX: -0.04f, slopeY: 0f, thickness: 0.060f);
    private static readonly IndexedMesh3D ScavengedShellUpperScuteSolid = ExtrudeTiltedScute(
        [new(-0.07f, 0.18f), new(0.08f, 0.18f), new(0.16f, 0.31f), new(0.09f, 0.45f), new(-0.08f, 0.45f), new(-0.14f, 0.31f)],
        z0: -0.195f, slopeX: -0.04f, slopeY: 0.22f, thickness: 0.056f);

    private static IndexedMesh3D ExtrudeTiltedScute(ReadOnlySpan<Vector2f> xy, float z0, float slopeX, float slopeY, float thickness)
    {
        var ring = new Vector3f[xy.Length];
        for (var i = 0; i < xy.Length; i++)
        {
            ring[i] = new(xy[i].X, xy[i].Y, z0 + slopeX * xy[i].X + slopeY * xy[i].Y);
        }
        return MeshGenerators3D.Extrude(ring, thickness);
    }

    private static IndexedMesh3D BuildScavengedShellDome()
    {
        var n = ScavengedShellOutline.Length;
        var vertices = new Vector3f[n * 2 + 1];
        for (var i = 0; i < n; i++)
        {
            var p = ScavengedShellOutline[i];
            vertices[i] = new(p.X * 0.86f, p.Y * 0.86f, -0.055f);
            vertices[n + i] = new(p.X * 0.54f + 0.015f, p.Y * 0.54f, -0.152f);
        }
        var apex = n * 2;
        vertices[apex] = new(0.02f, 0.01f, -0.205f);

        var indices = new List<int>((n * 3 + (n - 2)) * 3);
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            indices.AddRange([j, i, n + j, i, n + i, n + j, n + j, n + i, apex]);
        }
        for (var i = 1; i < n - 1; i++)
        {
            indices.AddRange([0, i, i + 1]);
        }
        return IndexedMesh3D.Create(vertices, indices);
    }
    // The sheath is cut to the sword's blade, a little wider and longer, so the blade put away in it is covered.
    private static readonly SimplePolygon2D SheathShape1 = Polygon(
        new(0.075f, -0.095f), new(0.9f, -0.095f), new(1.07f, 0.03f), new(0.97f, 0.095f), new(0.075f, 0.095f));
    private static readonly SimplePolygon2D SheathShape2 = Polygon(
        new(0.078f, -0.105f), new(0.104f, -0.105f), new(0.112f, -0.097f), new(0.112f, 0.097f), new(0.104f, 0.105f),
        new(0.078f, 0.105f), new(0.07f, 0.097f), new(0.07f, -0.097f));
    private static readonly SimplePolygon2D SheathShape3 = Polygon(new(0.93f, -0.073f), new(1.07f, 0.03f), new(0.97f, 0.095f));

    // A quiver is slung on the back, in the body's axes: its foot at the waist and its mouth leaning back past the shoulder,
    // so what stands in it shows behind the head.
    private static readonly Vector2f QuiverFoot = new(-.2f, .12f), QuiverAlong = Vector2f.Normalize(new(-.24f, .6f));
    private static readonly Vector2f SpearQuiverFoot = new(-.16f, -.04f), SpearQuiverAlong = Vector2f.Normalize(new(-.34f, .6f));

    /// <summary>A point of something slung along a line: <paramref name="x"/> along it from its foot and <paramref name="y"/> across it.</summary>
    private static Vector2f Slung(Vector2f foot, Vector2f along, float x, float y = 0) => foot + along * x + new Vector2f(along.Y, -along.X) * y;

    private static readonly IndexedMesh3D SpearMesh1 = IndexedMesh3D.Create([
        new(-0.5f, -0.024f, -0.0195f), new(1.12f, -0.021f, -0.0195f), new(1.12f, 0.021f, -0.0195f), new(-0.5f, 0.024f, -0.0195f),
        new(-0.5f, -0.024f, 0.0195f), new(1.12f, -0.021f, 0.0195f), new(1.12f, 0.021f, 0.0195f), new(-0.5f, 0.024f, 0.0195f)], [0, 2, 1, 4, 5, 6, 0, 3, 2, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7]);
    private static readonly IndexedMesh3D SpearMesh2 = IndexedMesh3D.Create([
        new(-0.5f, -0.031f, -0.025f), new(-0.41f, -0.031f, -0.025f), new(-0.41f, 0.031f, -0.025f), new(-0.5f, 0.031f, -0.025f),
        new(-0.5f, -0.031f, 0.025f), new(-0.41f, -0.031f, 0.025f), new(-0.41f, 0.031f, 0.025f), new(-0.5f, 0.031f, 0.025f)], [0, 2, 1, 4, 5, 6, 0, 3, 2, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7]);
    private static readonly IndexedMesh3D SpearMesh3 = IndexedMesh3D.Create([
        new(1.035f, -0.039f, -0.032f), new(1.115f, -0.039f, -0.032f), new(1.115f, 0.039f, -0.032f), new(1.035f, 0.039f, -0.032f),
        new(1.035f, -0.039f, 0.032f), new(1.115f, -0.039f, 0.032f), new(1.115f, 0.039f, 0.032f), new(1.035f, 0.039f, 0.032f)], [0, 2, 1, 4, 5, 6, 0, 3, 2, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7]);
    private static readonly IndexedMesh3D SpearMesh4 = IndexedMesh3D.Create([
        new(1.1f, -0.076f, 0f), new(1.1f, 0f, -0.022f), new(1.1f, 0.076f, 0f), new(1.1f, 0f, 0.022f), new(1.17f, -0.0547f, 0f),
        new(1.17f, 0f, -0.022f), new(1.17f, 0.0547f, 0f), new(1.17f, 0f, 0.022f), new(1.38f, 0f, 0f)], [0, 2, 1, 0, 3, 2, 0, 1, 5, 0, 5, 4, 4, 5, 8, 1, 2, 6, 1, 6, 5, 5, 6, 8, 2, 3, 7, 2, 7, 6, 6, 7, 8, 3, 0, 4, 3, 4, 7, 7, 4, 8]);

    private static readonly SimplePolygon2D SwordGuardShape = Polygon(
        new(0.045f, -0.11f), new(0.055f, -0.11f), new(0.065f, -0.1f), new(0.065f, 0.1f), new(0.055f, 0.11f),
        new(0.045f, 0.11f), new(0.035f, 0.1f), new(0.035f, -0.1f));
    private static readonly SimplePolygon2D SwordBladeShape = Polygon(
        new(0.065f, -0.075f), new(0.88f, -0.075f), new(1.02f, 0.03f), new(0.96f, 0.075f), new(0.065f, 0.075f));
    private static readonly SimplePolygon2D ShortSpearHeadShape = Polygon(
        new(.56f, 0), new(.63f, -.09f), new(.85f, 0), new(.63f, .09f));
    private static readonly SimplePolygon2D AxeHeadShape = Polygon(
        new(.72f, .1f), new(.71f, -.09f), new(.58f, -.18f), new(.55f, -.29f), new(.82f, -.24f), new(.96f, -.11f), new(.91f, .1f));
    private static readonly SimplePolygon2D ThrowingRockShape = Polygon(
        new(-0.19f, 0.07f), new(-0.08f, -0.01f), new(0.13f, 0.01f), new(0.22f, 0.15f), new(0.13f, 0.33f),
        new(-0.1f, 0.35f), new(-0.22f, 0.21f));
    private static readonly SimplePolygon2D WoodenClubShape = Polygon(
        new(-0.14f, -0.04f), new(0.35f, -0.055f), new(0.68f, -0.16f), new(0.94f, -0.14f), new(1.06f, -0.07f),
        new(1.08f, 0.05f), new(0.99f, 0.13f), new(0.72f, 0.17f), new(0.35f, 0.055f), new(-0.14f, 0.04f));
    private static readonly SimplePolygon2D CopperGreaveShape = Polygon(
        new(0.0081f, 0.0725f), new(-0.0179f, 0.0482f), new(-0.0208f, 0.4086f), new(0.0052f, 0.4115f), new(0.0289f, 0.2781f));

    /// <summary>The colours wild hair and a caveman's beard come in.</summary>
    public const string HairBrown = "#69402a", HairRusset = "#843f27";
    /// <summary>The colours a hide wrap comes in.</summary>
    public const string HideOchre = "#d7a348", HideRusset = "#b97549";

    public static readonly Vector2f HammerTip = new(0.8f, 0f);
    public static readonly Vector2f ArrowRest = new(.02f, .045f);
    public static readonly Vector2f SheathTip = new(1.07f, 0.03f);
    public static readonly Vector2f SpearTip = new(1.38f, 0f);
    public static readonly Vector2f SpearSecondGrip = new(-0.3f, 0f);
    public static readonly Vector2f SwordTip = new(1.02f, 0.03f);
    /// <summary>The middle of the rock: where it reaches, and where it leaves the hand from.</summary>
    public static readonly Vector2f ThrowingRockTip = new(0f, 0.17f);
    public static readonly Vector2f WoodenClubTip = new(0.98f, 0f);

    internal static void Register(GameResources resources)
    {
        const string source = nameof(PersonWardrobe);
        (string Key, Func<RenderMaterial2D> Create)[] materials =
        [
            ("gear/boot-leather", static () => Paint("#754c38", 0.01f)),
            ("gear/boot-sole", static () => Paint("#3d302b", 0.01f)),
            ("gear/boot-cuff", static () => Paint("#b98a59", 0.01f)),
            ("gear/sandal-sole", static () => Paint("#68432e", 0.008f)),
            ("gear/sandal-strap", static () => Paint("#bc8853", 0.008f)),
            ("metals/copper-flat", static () => Paint("#856d43")),
            ("gear/glove-russet", static () => Paint("#b7593f", 0.01f, "#402d32")),
            ("gear/glove-trim", static () => Paint("#e6b87a", 0.008f, "#402d32")),
            ("gear/glove-stitch", static () => Paint("#e6b87a")),
            ("gear/gauntlet-blue", static () => Paint("#679fb8", 0.011f, "#24384c")),
            ("gear/gauntlet-cuff", static () => Paint("#365b79", 0.009f, "#24384c")),
            ("gear/gauntlet-plate", static () => Paint("#c6e4e9", 0.004f, "#365b79")),
            ("hair/chestnut", static () => Paint("#654334", 0.045f)),
            ("props/hide-pouch", static () => Paint("#987347", 0.025f, "#30373a")),
            ("props/teal-strap", static () => Paint("#538e89", 0.025f, "#30373a")),
            ("shields/shell-rim", static () => Paint("#4b6653", 0.03f, "#303b32")),
            ("shields/shell-dome", static () => Paint("#91a276", 0.03f, "#303b32")),
            ("shields/shell-scute", static () => Paint("#738e65", 0.03f, "#303b32")),
            ("props/quiver-leather", static () => Paint("#7b5537", 0.02f, "#30373a")),
            ("props/quiver-rim", static () => Paint("#c5a26b", 0.02f, "#30373a")),
            ("props/arrow-shaft", static () => Paint("#dbc69d", 0.012f, stroke: 0.022f)),
            ("props/arrow-fletch", static () => Paint("#b9503f", 0.012f, stroke: 0.05f)),
            ("props/sheath-body", static () => Paint("#344b53", 0.012f)),
            ("props/sheath-brass", static () => Paint("#c5a26b", 0.012f)),
            ("weapons/sword-guard", static () => Paint("#465963", 0.02f)),
            ("weapons/sword-blade", static () => Paint("#dce5e7", 0.02f)),
            ("weapons/sword-grip", static () => Paint("#714b3e", 0.02f, stroke: 0.006f)),
            ("weapons/hammer-haft", static () => Paint("#866344", 0.016f)),
            ("weapons/hammer-grip", static () => Paint("#714b3e", 0.016f)),
            ("weapons/hammer-collar", static () => Paint("#c5a26b", 0.016f)),
            ("weapons/hammer-block", static () => Paint("#798c96", 0.016f)),
            ("weapons/hammer-face", static () => Paint("#dce5e7", 0.016f)),
            ("weapons/hammer-band", static () => Paint("#465963", 0.016f)),
            ("weapons/short-spear-shaft", static () => Paint("#a67e52", .012f, stroke: .05f)),
            ("weapons/short-spear-head", static () => Paint("#c08357", .014f)),
            ("weapons/axe-haft", static () => Paint("#9c6f49", .015f, stroke: .065f)),
            ("weapons/axe-head", static () => Paint("#9cadaf", .018f)),
            ("weapons/spear-shaft", static () => Paint("#876646", 0.013f)),
            ("weapons/spear-butt", static () => Paint("#465963", 0.013f)),
            ("weapons/spear-collar", static () => Paint("#c5a26b", 0.013f)),
            ("weapons/spear-point", static () => Paint("#dce5e7", 0.013f)),
            ("weapons/flint-rock", static () => Paint("#858b86", 0.025f, "#30373a")),
            ("weapons/oak-club", static () => Paint("#895a32", 0.025f, "#392b23")),
        ];
        foreach (var (key, create) in materials) resources.Register(key, create, source);
        RenderMaterial2D Mat(string key) => resources.Get<RenderMaterial2D>(key);

        resources.Register("gear/boot", () => new CharacterPart("gear/boot",
        [
            new PartShape("boot/body", BootBody, Mat("gear/boot-leather"), -0.036f),
            new PartShape("boot/sole", BootSole, Mat("gear/boot-sole"), -0.04f),
            new PartShape("boot/cuff", BootCuff, Mat("gear/boot-cuff"), -0.04f),
        ]), source);

        resources.Register("gear/sandal", () => new CharacterPart("gear/sandal",
        [
            new PartShape("sandal/sole", SandalSole, Mat("gear/sandal-sole"), -0.03f),
            new PartShape("sandal/back-strap", SandalBackStrap, Mat("gear/sandal-strap"), -0.034f),
            new PartShape("sandal/front-strap", SandalFrontStrap, Mat("gear/sandal-strap"), -0.034f),
        ]), source);

        resources.Register("gear/copper-greaves", () => new CharacterPart("gear/copper-greaves",
        [
            new PartShape("copper-greaves/piece", CopperGreaveShape, Mat("metals/copper-flat")),
        ]), source);

        resources.Register("gear/glove-leather", () => new CharacterPart("gear/glove-leather",
        [
            new PartShape("glove-leather/palm", Ellipse2D.Create(new(0.053f, 0.068f), new(0f, -0.018f)), Mat("gear/glove-russet"), -0.016f),
            new PartShape("glove-leather/cuff", Rectangle2D.FromSize(0.114f, 0.032f, new(0f, 0.034f)), Mat("gear/glove-trim"), -0.018f),
            new PartShape("glove-leather/stitch", Rectangle2D.FromSize(0.058f, 0.009f, new(0f, -0.012f)), Mat("gear/glove-stitch"), -0.02f),
        ]), source);

        resources.Register("gear/glove-steel", () => new CharacterPart("gear/glove-steel",
        [
            new PartShape("glove-steel/palm", Ellipse2D.Create(new(0.058f, 0.071f), new(0f, -0.018f)), Mat("gear/gauntlet-blue"), -0.016f),
            new PartShape("glove-steel/cuff", Rectangle2D.FromSize(0.124f, 0.055f, new(0f, 0.045f)), Mat("gear/gauntlet-cuff"), -0.018f),
            new PartShape("glove-steel/plate", Rectangle2D.FromSize(0.073f, 0.018f, new(0f, -0.014f)), Mat("gear/gauntlet-plate"), -0.02f),
        ]), source);

        resources.Register("gear/hair-short", () => new CharacterPart("gear/hair-short",
        [
            new PartShape("hair-short/back", HairShortBackLock, Mat("hair/chestnut"), -0.095f),
            new PartShape("hair-short/top", HairShortTop, Mat("hair/chestnut"), -0.15f),
        ]), source);

        resources.Register("gear/hair-short-back", () => new CharacterPart("gear/hair-short-back",
        [
            new PartShape("hair-short-back", HairShortBackShape, Mat("hair/chestnut"), -0.15f),
        ]), source);

        resources.Register("props/rock-thrower-bag", () => new CharacterPart("props/rock-thrower-bag",
        [
            new PartShape("rock-thrower-bag/pouch", RockThrowerPouch, Mat("props/hide-pouch"), 0.12f),
            new PartShape("rock-thrower-bag/strap", RockThrowerStrap, Mat("props/teal-strap"), 0.116f),
        ]), source);

        // The bow's quiver: a tube on the back with three arrows standing out of its mouth, behind the body like the bag.
        resources.Register("props/quiver", () =>
        {
            Vector2f At(float x, float y = 0) => Slung(QuiverFoot, QuiverAlong, x, y);
            var pieces = ImmutableArray.CreateBuilder<PartPiece>();
            pieces.Add(new PartShape("quiver/body", Polygon(At(0, -.06f), At(0, .06f), At(.62f, .075f), At(.62f, -.075f)), Mat("props/quiver-leather"), 0.12f));
            pieces.Add(new PartShape("quiver/rim", Polygon(At(.56f, -.082f), At(.56f, .082f), At(.63f, .082f), At(.63f, -.082f)), Mat("props/quiver-rim"), 0.119f));
            pieces.Add(new PartShape("quiver/strap", RockThrowerStrap, Mat("props/quiver-leather"), 0.116f));
            for (var i = 0; i < 3; i++)
            {
                float across = (i - 1) * .04f, end = .84f + i * .03f;
                pieces.Add(new PartPath($"quiver/arrow-{i}", [At(.5f, across), At(end, across)], Mat("props/arrow-shaft"), 0.122f));
                pieces.Add(new PartPath($"quiver/fletching-{i}", [At(end - .13f, across), At(end - .02f, across)], Mat("props/arrow-fletch"), 0.1215f));
            }
            return new CharacterPart("props/quiver", pieces.ToImmutable());
        }, source);

        // The thrower's quiver: a wider tube with two more short spears standing in it, points up.
        resources.Register("props/spear-quiver", () =>
        {
            Vector2f At(float x, float y = 0) => Slung(SpearQuiverFoot, SpearQuiverAlong, x, y);
            var pieces = ImmutableArray.CreateBuilder<PartPiece>();
            pieces.Add(new PartShape("spear-quiver/body", Polygon(At(0, -.08f), At(0, .08f), At(.5f, .095f), At(.5f, -.095f)), Mat("props/quiver-leather"), 0.12f));
            pieces.Add(new PartShape("spear-quiver/rim", Polygon(At(.44f, -.102f), At(.44f, .102f), At(.51f, .102f), At(.51f, -.102f)), Mat("props/quiver-rim"), 0.119f));
            pieces.Add(new PartShape("spear-quiver/strap", RockThrowerStrap, Mat("props/quiver-leather"), 0.116f));
            for (var i = 0; i < 2; i++)
            {
                float across = i == 0 ? -.04f : .045f, neck = .94f - i * .14f;
                pieces.Add(new PartPath($"spear-quiver/shaft-{i}", [At(.08f, across), At(neck + .05f, across)], Mat("weapons/short-spear-shaft"), 0.123f));
                pieces.Add(new PartShape($"spear-quiver/head-{i}", Polygon(At(neck, across), At(neck + .07f, across - .09f), At(neck + .29f, across), At(neck + .07f, across + .09f)), Mat("weapons/short-spear-head"), 0.122f));
            }
            return new CharacterPart("props/spear-quiver", pieces.ToImmutable());
        }, source);

        resources.Register("shields/scavenged-shell", () => new CharacterPart("shields/scavenged-shell",
        [
            new PartSolid("scavenged-shell/back", ScavengedShellBackSolid, Mat("gear/boot-sole"), -0.06f),
            new PartSolid("scavenged-shell/rim", ScavengedShellRimSolid, Mat("shields/shell-rim"), -0.06f)
            {
                Collision = CollisionMask.Guard,
                Silhouette = ScavengedShellGuardSilhouette
            },
            new PartSolid("scavenged-shell/dome", ScavengedShellDomeSolid, Mat("shields/shell-dome"), -0.06f),
            new PartSolid("scavenged-shell/lower-scute", ScavengedShellLowerScuteSolid, Mat("shields/shell-scute"), -0.06f),
            new PartSolid("scavenged-shell/mid-scute", ScavengedShellMidScuteSolid, Mat("shields/shell-scute"), -0.06f),
            new PartSolid("scavenged-shell/upper-scute", ScavengedShellUpperScuteSolid, Mat("shields/shell-scute"), -0.06f),
        ])
        {
            Colliders = [PartCollider.FromPiece("shell-bash", CollisionMask.Attack, "scavenged-shell/rim", new(0.28f, 0f))]
        }, source);

        resources.Register("props/sheath", () => new CharacterPart("props/sheath",
        [
            new PartShape("sheath/mesh-1", SheathShape1, Mat("props/sheath-body")) { Thickness = 0.064f },
            new PartShape("sheath/mesh-2", SheathShape2, Mat("props/sheath-brass")) { Thickness = 0.078f },
            new PartShape("sheath/mesh-3", SheathShape3, Mat("props/sheath-brass")) { Thickness = 0.067f },
        ]) { Tip = SheathTip }, source);

        resources.Register("weapons/sword", () => new CharacterPart("weapons/sword",
        [
            new PartShape("sword/mesh-1", SwordGuardShape, Mat("weapons/sword-guard")) { Thickness = 0.06f },
            new PartShape("sword/mesh-2", SwordBladeShape, Mat("weapons/sword-blade")) { Thickness = 0.03f, Collision = CollisionMask.Attack },
            new PartPath("sword/shape-1", [new(-0.055f, 0f), new(0.025f, 0f)], Mat("weapons/sword-grip")),
        ]) { Tip = SwordTip }, source);

        resources.Register("weapons/hammer", () => new CharacterPart("weapons/hammer",
        [
            new PartShape("hammer/mesh-1", HammerShape1, Mat("weapons/hammer-haft")) { Thickness = 0.049f },
            new PartShape("hammer/mesh-2", HammerShape2, Mat("weapons/hammer-grip")) { Thickness = 0.066f },
            new PartShape("hammer/mesh-3", HammerShape3, Mat("weapons/hammer-collar")) { Thickness = 0.075f },
            new PartShape("hammer/mesh-4", HammerShape4, Mat("weapons/hammer-block")) { Thickness = 0.235f, Collision = CollisionMask.Attack },
            new PartShape("hammer/mesh-5", HammerShape5, Mat("weapons/hammer-face")) { Thickness = 0.25f },
            new PartShape("hammer/mesh-6", HammerShape6, Mat("weapons/hammer-face")) { Thickness = 0.25f },
            new PartShape("hammer/mesh-7", HammerShape7, Mat("weapons/hammer-band")) { Thickness = 0.247f },
        ]) { Tip = HammerTip }, source);

        resources.Register("weapons/short-spear", () => new CharacterPart("weapons/short-spear",
        [
            new PartPath("short-spear/shaft", [new(-.43f, 0), new(.65f, 0)], Mat("weapons/short-spear-shaft")),
            new PartShape("short-spear/head", ShortSpearHeadShape, Mat("weapons/short-spear-head")) { Thickness = .035f, Collision = CollisionMask.Attack },
        ]) { Tip = new(.85f, 0) }, source);

        resources.Register("weapons/axe", () => new CharacterPart("weapons/axe",
        [
            new PartPath("axe/haft", [new(-.22f, -.02f), new(.88f, 0)], Mat("weapons/axe-haft")),
            new PartShape("axe/head", AxeHeadShape, Mat("weapons/axe-head")) { Thickness = .05f, Collision = CollisionMask.Attack },
        ]) { Tip = new(.96f, 0) }, source);

        resources.Register("weapons/spear", () => new CharacterPart("weapons/spear",
        [
            new PartSolid("spear/mesh-1", SpearMesh1, Mat("weapons/spear-shaft")),
            new PartSolid("spear/mesh-2", SpearMesh2, Mat("weapons/spear-butt")),
            new PartSolid("spear/mesh-3", SpearMesh3, Mat("weapons/spear-collar")),
            new PartSolid("spear/mesh-4", SpearMesh4, Mat("weapons/spear-point"))
            {
                Collision = CollisionMask.Attack,
                Silhouette = Triangle2D.Create(new(0.45f, -0.076f), new(1.38f, 0f), new(0.45f, 0.076f))
            },
        ])
        {
            Tip = SpearTip,
            Colliders = [new("reach", CollisionMask.Trigger, Circle2D.Create(.35f), SpearTip)]
        }, source);

        resources.Register("weapons/throwing-rock", () => new CharacterPart("weapons/throwing-rock",
        [
            new PartShape("throwing-rock", ThrowingRockShape, Mat("weapons/flint-rock"), -0.31f),
        ]) { Tip = ThrowingRockTip, LaunchPoint = ThrowingRockTip }, source);

        resources.Register("weapons/wooden-club", () => new CharacterPart("weapons/wooden-club",
        [
            new PartShape("wooden-club/mesh-1", WoodenClubShape, Mat("weapons/oak-club")) { Thickness = 0.09f, Collision = CollisionMask.Attack },
        ]) { Tip = WoodenClubTip }, source);
    }

    private static ImmutableArray<Attachment> BindPart(string key, MountId mount, float layer = 0, Similarity2D? localTransform = null) =>
        GameResources.Shared.Get<CharacterPart>(key).Bind(mount, layer, localTransform);

    /// <summary>A short leather boot. The same boot goes on either foot.</summary>
    public static ImmutableArray<Attachment> Boot(MountId mount, float layer = 0) => BindPart("gear/boot", mount, layer);

    /// <summary>A caveman's ragged beard, in a hair colour. The large one is a tenth bigger.</summary>
    public static ImmutableArray<Attachment> CavemanBeard(MountId mount, string color, bool large = false, float layer = 0) =>
    [
        new MountedShape("caveman-beard", mount, large ? CavemanBeardLarge : CavemanBeardSmall, Paint(color, 0.045f), layer - 0.16f),
    ];

    /// <summary>Wild hair in two ragged pieces, one round the head and one on top, in a hair colour. The large one is a tenth bigger.</summary>
    public static ImmutableArray<Attachment> WildHair(MountId mount, string color, bool large = false, float layer = 0) =>
    [
        new MountedShape("wild-hair/lower", mount, large ? WildHairLowerLarge : WildHairLowerSmall, Paint(color, 0.045f), layer - 0.095f),
        new MountedShape("wild-hair/upper", mount, large ? WildHairUpperLarge : WildHairUpperSmall, Paint(color, 0.045f), layer - 0.15f),
    ];

    /// <summary>A ragged hide wrapped round the body, in a hide colour, with a darker belt and two spots. The wide one fits a broad build.</summary>
    public static ImmutableArray<Attachment> HideWrap(MountId mount, string color, bool wide = false, float layer = 0)
    {
        var wrapLayer = layer - (wide ? 0.18f : 0.13f);
        return
        [
            new MountedShape("hide-wrap/body", mount, wide ? HideWrapBodyWide : HideWrapBody, Paint(color, 0.045f), wrapLayer)
            {
                Effects = [new ClippedMarkingsEffect(wide ? HideWrapSpotsWide : HideWrapSpots)],
            },
            new MountedShape("hide-wrap/belt", mount, wide ? HideWrapBeltWide : HideWrapBelt, Paint("#705039", 0.045f), wrapLayer - 0.004f),
        ];
    }

    /// <summary>A copper greave for the left shin; flip it for the right.</summary>
    public static ImmutableArray<Attachment> CopperGreaves(MountId mount, float layer = 0, Similarity2D? localTransform = null) =>
        BindPart("gear/copper-greaves", mount, layer, localTransform);
    public static ImmutableArray<Attachment> GloveLeather(MountId mount, float layer = 0) => BindPart("gear/glove-leather", mount, layer);
    public static ImmutableArray<Attachment> GloveSteel(MountId mount, float layer = 0) => BindPart("gear/glove-steel", mount, layer);
    public static ImmutableArray<Attachment> HairShort(MountId mount, float layer = 0) => BindPart("gear/hair-short", mount, layer);
    public static ImmutableArray<Attachment> HairShortBack(MountId mount, float layer = 0) => BindPart("gear/hair-short-back", mount, layer);
    public static ImmutableArray<Attachment> Hammer(MountId mount, float layer = 0) => BindPart("weapons/hammer", mount, layer);
    public static ImmutableArray<Attachment> Falchion(MountId mount) => FalchionAssets.Bind(mount);
    public static ImmutableArray<Attachment> ShortSpear(MountId mount) => BindPart("weapons/short-spear", mount);
    public static ImmutableArray<Attachment> Axe(MountId mount) => BindPart("weapons/axe", mount);
    public static ImmutableArray<Attachment> Bow(MountId mount) => Bow(mount, 0, false);

    // The same ordered stages drive both the clip keys and the prebuilt art on any mount.
    private static readonly string[] BowStages =
        ["nocked", "1/8", "1/4", "3/8", "half", "5/8", "3/4", "7/8", "full"];

    internal static AttachmentStateTrack BowDraw(float duration, bool release)
    {
        // Give every stage a full interval, including the nocked arrow during the blend into a draw.
        var count = BowStages.Length;
        var keys = new Key<string>[release ? count + 1 : count];
        for (var i = 0; i < count; i++) keys[i] = new(duration * i / count, BowStages[i]);
        if (release) keys[^1] = new(duration, "rest");
        return new("bow", Track.Held<string>(keys));
    }

    public static Worn WearBow(MountId mount, float scale = 1)
    {
        var rest = Bow(mount, 0, false, scale);
        var states = ImmutableDictionary.CreateBuilder<string, AttachmentState>();
        states.Add("rest", new(rest));
        for (var i = 0; i < BowStages.Length; i++)
        {
            var draw = (float)i / (BowStages.Length - 1);
            states.Add(BowStages[i], new(Bow(mount, draw, true, scale)));
        }
        return new("bow", mount, rest, ArrowRest * scale) { Animation = new("rest", states.ToImmutable()) };
    }

    public static ImmutableArray<Attachment> Bow(MountId mount, float draw, bool nocked, float scale = 1)
    {
        var placement = Similarity2D.FromScale(scale);
        MountedPath Path(string name, ImmutableArray<Vector2f> points, RenderMaterial2D material) =>
            new(name, mount, points, material) { LocalTransform = placement };

        Vector2f upper = new(-.17f, .62f), lower = new(-.17f, -.62f);
        var nock = new Vector2f(-.17f - .42f * draw, ArrowRest.Y);
        ImmutableArray<Attachment> bow =
        [
            Path("bow/string", [upper, nock, lower], Paint("#ece3cd", .008f, stroke: .014f)),
            Path("bow/limbs", [lower, new(-.04f, -.46f), new(.035f, -.21f), default,
                new(.035f, .21f), new(-.04f, .46f), upper], Paint("#c18b53", .014f, stroke: .055f)),
            Path("bow/grip", [new(0, -.1f), new(0, .1f)], Paint("#634539", .016f, stroke: .075f))
        ];
        if (nocked)
        {
            bow = bow.Add(Path("bow/nocked-arrow", [nock, nock + new Vector2f(.8f, 0)],
                Paint("#dbc69d", .018f, stroke: .026f)));
        }

        return bow;
    }

    public static ImmutableArray<Attachment> RockThrowerBag(MountId mount, float layer = 0) => BindPart("props/rock-thrower-bag", mount, layer);
    public static ImmutableArray<Attachment> Sandal(MountId mount, float layer = 0) => BindPart("gear/sandal", mount, layer);
    public static ImmutableArray<Attachment> ScavengedShell(MountId mount, float layer = 0) => BindPart("shields/scavenged-shell", mount, layer);
    public static ImmutableArray<Attachment> Sheath(MountId mount, float layer = 0) => BindPart("props/sheath", mount, layer);
    public static ImmutableArray<Attachment> Spear(MountId mount, float layer = 0) => BindPart("weapons/spear", mount, layer);
    public static ImmutableArray<Attachment> Sword(MountId mount, float layer = 0) => BindPart("weapons/sword", mount, layer);
    public static ImmutableArray<Attachment> ThrowingRock(MountId mount, float layer = 0) => BindPart("weapons/throwing-rock", mount, layer);
    public static ImmutableArray<Attachment> WoodenClub(MountId mount, float layer = 0) => BindPart("weapons/wooden-club", mount, layer);
}

/// <summary>The clip decides when the item is in hand. With no throw playing it stays in its carrier.</summary>
internal static class ThrownItem
{
    public const string Slot = "thrown-item";
    public const string Held = "held";

    public static Worn Animate(Worn item)
    {
        var states = ImmutableDictionary<string, AttachmentState>.Empty
            .Add("stowed", new([]))
            .Add(Held, new(item.Pieces));
        return item with { Name = Slot, Animation = new("stowed", states) };
    }
}
