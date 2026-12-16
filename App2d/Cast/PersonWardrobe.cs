using App2d.Cast.Skeletons;
using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Immutable;
using static App2d.Core.Rendering.Paints;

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

    private static readonly SimplePolygon2D SheathShape1 = Polygon(
        new(0.075f, -0.095f), new(0.9f, -0.095f), new(1.07f, 0.03f), new(0.97f, 0.095f), new(0.075f, 0.095f));
    private static readonly SimplePolygon2D SheathShape2 = Polygon(
        new(0.078f, -0.105f), new(0.104f, -0.105f), new(0.112f, -0.097f), new(0.112f, 0.097f), new(0.104f, 0.105f),
        new(0.078f, 0.105f), new(0.07f, 0.097f), new(0.07f, -0.097f));
    private static readonly SimplePolygon2D SheathShape3 = Polygon(new(0.93f, -0.073f), new(1.07f, 0.03f), new(0.97f, 0.095f));

    private static readonly Vector2f QuiverFoot = new(-.2f, .12f), QuiverAlong = Vector2f.Normalize(new(-.24f, .6f));
    private static readonly Vector2f SpearQuiverFoot = new(-.16f, -.04f), SpearQuiverAlong = Vector2f.Normalize(new(-.34f, .6f));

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

    public const string HairBrown = "#69402a", HairRusset = "#843f27";
    public const string HideOchre = "#d7a348", HideRusset = "#b97549";

    public static readonly Vector2f HammerTip = new(0.8f, 0f);
    public static readonly Vector2f ArrowRest = new(.02f, .045f);
    public static readonly Vector2f SheathTip = new(1.07f, 0.03f);
    public static readonly Vector2f SpearTip = new(1.38f, 0f);
    public static readonly Vector2f SpearSecondGrip = new(-0.3f, 0f);
    public static readonly Vector2f SwordTip = new(1.02f, 0.03f);
    public static readonly Vector2f SwordGuard = new(0.07f, 0f);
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

        resources.Register("gear/boot", () => new CharacterPart("gear/boot", RenderGraphic.Group(
            RenderGraphic.Shape(BootBody, Mat("gear/boot-leather"), -0.036f, name: "boot/body"),
            RenderGraphic.Shape(BootSole, Mat("gear/boot-sole"), -0.04f, name: "boot/sole"),
            RenderGraphic.Shape(BootCuff, Mat("gear/boot-cuff"), -0.04f, name: "boot/cuff"))), source);

        resources.Register("gear/sandal", () => new CharacterPart("gear/sandal", RenderGraphic.Group(
            RenderGraphic.Shape(SandalSole, Mat("gear/sandal-sole"), -0.03f, name: "sandal/sole"),
            RenderGraphic.Shape(SandalBackStrap, Mat("gear/sandal-strap"), -0.034f, name: "sandal/back-strap"),
            RenderGraphic.Shape(SandalFrontStrap, Mat("gear/sandal-strap"), -0.034f, name: "sandal/front-strap"))), source);

        resources.Register("gear/copper-greaves", () => CharacterPart.FromShape(
            "gear/copper-greaves", CopperGreaveShape, Mat("metals/copper-flat")), source);

        resources.Register("gear/glove-leather", () => new CharacterPart("gear/glove-leather", RenderGraphic.Group(
            RenderGraphic.Shape(Ellipse2D.Create(new(0.053f, 0.068f), new(0f, -0.018f)), Mat("gear/glove-russet"), -0.016f, name: "glove-leather/palm"),
            RenderGraphic.Shape(Rectangle2D.FromSize(0.114f, 0.032f, new(0f, 0.034f)), Mat("gear/glove-trim"), -0.018f, name: "glove-leather/cuff"),
            RenderGraphic.Shape(Rectangle2D.FromSize(0.058f, 0.009f, new(0f, -0.012f)), Mat("gear/glove-stitch"), -0.02f, name: "glove-leather/stitch"))), source);

        resources.Register("gear/glove-steel", () => new CharacterPart("gear/glove-steel", RenderGraphic.Group(
            RenderGraphic.Shape(Ellipse2D.Create(new(0.058f, 0.071f), new(0f, -0.018f)), Mat("gear/gauntlet-blue"), -0.016f, name: "glove-steel/palm"),
            RenderGraphic.Shape(Rectangle2D.FromSize(0.124f, 0.055f, new(0f, 0.045f)), Mat("gear/gauntlet-cuff"), -0.018f, name: "glove-steel/cuff"),
            RenderGraphic.Shape(Rectangle2D.FromSize(0.073f, 0.018f, new(0f, -0.014f)), Mat("gear/gauntlet-plate"), -0.02f, name: "glove-steel/plate"))), source);

        resources.Register("gear/hair-short", () => new CharacterPart("gear/hair-short", RenderGraphic.Group(
            RenderGraphic.Shape(HairShortBackLock, Mat("hair/chestnut"), -0.095f, name: "hair-short/back"),
            RenderGraphic.Shape(HairShortTop, Mat("hair/chestnut"), -0.15f, name: "hair-short/top"))), source);

        resources.Register("gear/hair-short-back", () => CharacterPart.FromShape(
            "gear/hair-short-back", HairShortBackShape, Mat("hair/chestnut"), -0.15f), source);

        resources.Register("props/rock-thrower-bag", () => new CharacterPart("props/rock-thrower-bag", RenderGraphic.Group(
            RenderGraphic.Shape(RockThrowerPouch, Mat("props/hide-pouch"), 0.12f, name: "rock-thrower-bag/pouch"),
            RenderGraphic.Shape(RockThrowerStrap, Mat("props/teal-strap"), 0.116f, name: "rock-thrower-bag/strap"))), source);

        resources.Register("props/quiver", () =>
        {
            Vector2f At(float x, float y = 0) => Slung(QuiverFoot, QuiverAlong, x, y);
            var graphics = new List<RenderGraphic>
            {
                RenderGraphic.Shape(Polygon(At(0, -.06f), At(0, .06f), At(.62f, .075f), At(.62f, -.075f)), Mat("props/quiver-leather"), 0.12f, name: "quiver/body"),
                RenderGraphic.Shape(Polygon(At(.56f, -.082f), At(.56f, .082f), At(.63f, .082f), At(.63f, -.082f)), Mat("props/quiver-rim"), 0.119f, name: "quiver/rim"),
                RenderGraphic.Shape(RockThrowerStrap, Mat("props/quiver-leather"), 0.116f, name: "quiver/strap"),
            };
            for (var i = 0; i < 3; i++)
            {
                float across = (i - 1) * .04f, end = .84f + i * .03f;
                graphics.Add(RenderGraphic.Path([At(.5f, across), At(end, across)], Mat("props/arrow-shaft"), 0.122f, name: $"quiver/arrow-{i}"));
                graphics.Add(RenderGraphic.Path([At(end - .13f, across), At(end - .02f, across)], Mat("props/arrow-fletch"), 0.1215f, name: $"quiver/fletching-{i}"));
            }
            return new CharacterPart("props/quiver", RenderGraphic.Group([.. graphics]));
        }, source);

        resources.Register("props/spear-quiver", () =>
        {
            Vector2f At(float x, float y = 0) => Slung(SpearQuiverFoot, SpearQuiverAlong, x, y);
            var graphics = new List<RenderGraphic>
            {
                RenderGraphic.Shape(Polygon(At(0, -.08f), At(0, .08f), At(.5f, .095f), At(.5f, -.095f)), Mat("props/quiver-leather"), 0.12f, name: "spear-quiver/body"),
                RenderGraphic.Shape(Polygon(At(.44f, -.102f), At(.44f, .102f), At(.51f, .102f), At(.51f, -.102f)), Mat("props/quiver-rim"), 0.119f, name: "spear-quiver/rim"),
                RenderGraphic.Shape(RockThrowerStrap, Mat("props/quiver-leather"), 0.116f, name: "spear-quiver/strap"),
            };
            for (var i = 0; i < 2; i++)
            {
                float across = i == 0 ? -.04f : .045f, neck = .94f - i * .14f;
                graphics.Add(RenderGraphic.Path([At(.08f, across), At(neck + .05f, across)], Mat("weapons/short-spear-shaft"), 0.123f, name: $"spear-quiver/shaft-{i}"));
                graphics.Add(RenderGraphic.Shape(Polygon(At(neck, across), At(neck + .07f, across - .09f), At(neck + .29f, across), At(neck + .07f, across + .09f)), Mat("weapons/short-spear-head"), 0.122f, name: $"spear-quiver/head-{i}"));
            }
            return new CharacterPart("props/spear-quiver", RenderGraphic.Group([.. graphics]));
        }, source);

        resources.Register("shields/scavenged-shell", () =>
        {
            var guardCollider = PartCollider.Of("scavenged-shell/rim", CollisionMask.Guard, ScavengedShellGuardSilhouette);
            var bashCollider = new PartCollider("shell-bash", CollisionMask.Attack, guardCollider.Shape, new(0.28f, 0f));
            return new CharacterPart("shields/scavenged-shell", RenderGraphic.Group(
                RenderGraphic.Solid(ScavengedShellBackSolid, Mat("gear/boot-sole"), -0.06f, name: "scavenged-shell/back"),
                RenderGraphic.Solid(ScavengedShellRimSolid, Mat("shields/shell-rim"), -0.06f, name: "scavenged-shell/rim"),
                RenderGraphic.Solid(ScavengedShellDomeSolid, Mat("shields/shell-dome"), -0.06f, name: "scavenged-shell/dome"),
                RenderGraphic.Solid(ScavengedShellLowerScuteSolid, Mat("shields/shell-scute"), -0.06f, name: "scavenged-shell/lower-scute"),
                RenderGraphic.Solid(ScavengedShellMidScuteSolid, Mat("shields/shell-scute"), -0.06f, name: "scavenged-shell/mid-scute"),
                RenderGraphic.Solid(ScavengedShellUpperScuteSolid, Mat("shields/shell-scute"), -0.06f, name: "scavenged-shell/upper-scute")))
            {
                Colliders = [guardCollider, bashCollider]
            };
        }, source);

        resources.Register("props/sheath", () => new CharacterPart("props/sheath", RenderGraphic.Group(
            RenderGraphic.Extrude(SheathShape1, Mat("props/sheath-body"), 0.064f, name: "sheath/mesh-1"),
            RenderGraphic.Extrude(SheathShape2, Mat("props/sheath-brass"), 0.078f, name: "sheath/mesh-2"),
            RenderGraphic.Extrude(SheathShape3, Mat("props/sheath-brass"), 0.067f, name: "sheath/mesh-3")))
        { Tip = SheathTip }, source);

        resources.Register("weapons/sword", () => new CharacterPart("weapons/sword", RenderGraphic.Group(
            RenderGraphic.Extrude(SwordGuardShape, Mat("weapons/sword-guard"), 0.06f, name: "sword/mesh-1"),
            RenderGraphic.Extrude(SwordBladeShape, Mat("weapons/sword-blade"), 0.03f, name: "sword/mesh-2"),
            RenderGraphic.Path([new(-0.055f, 0f), new(0.025f, 0f)], Mat("weapons/sword-grip"), name: "sword/shape-1")))
        {
            Colliders = [PartCollider.Of("sword/mesh-2", CollisionMask.Attack, SwordBladeShape)],
            Guard = SwordGuard,
            Tip = SwordTip
        }, source);

        resources.Register("weapons/hammer", () => new CharacterPart("weapons/hammer", RenderGraphic.Group(
            RenderGraphic.Extrude(HammerShape1, Mat("weapons/hammer-haft"), 0.049f, name: "hammer/mesh-1"),
            RenderGraphic.Extrude(HammerShape2, Mat("weapons/hammer-grip"), 0.066f, name: "hammer/mesh-2"),
            RenderGraphic.Extrude(HammerShape3, Mat("weapons/hammer-collar"), 0.075f, name: "hammer/mesh-3"),
            RenderGraphic.Extrude(HammerShape4, Mat("weapons/hammer-block"), 0.235f, name: "hammer/mesh-4"),
            RenderGraphic.Extrude(HammerShape5, Mat("weapons/hammer-face"), 0.25f, name: "hammer/mesh-5"),
            RenderGraphic.Extrude(HammerShape6, Mat("weapons/hammer-face"), 0.25f, name: "hammer/mesh-6"),
            RenderGraphic.Extrude(HammerShape7, Mat("weapons/hammer-band"), 0.247f, name: "hammer/mesh-7")))
        {
            Colliders = [PartCollider.Of("hammer/mesh-4", CollisionMask.Attack, HammerShape4)],
            Tip = HammerTip
        }, source);

        resources.Register("weapons/short-spear", () => new CharacterPart("weapons/short-spear", RenderGraphic.Group(
            RenderGraphic.Path([new(-.43f, 0), new(.65f, 0)], Mat("weapons/short-spear-shaft"), name: "short-spear/shaft"),
            RenderGraphic.Extrude(ShortSpearHeadShape, Mat("weapons/short-spear-head"), .035f, name: "short-spear/head")))
        {
            Colliders = [PartCollider.Of("short-spear/head", CollisionMask.Attack, ShortSpearHeadShape)],
            Tip = new(.85f, 0)
        }, source);

        resources.Register("weapons/axe", () => new CharacterPart("weapons/axe", RenderGraphic.Group(
            RenderGraphic.Path([new(-.22f, -.02f), new(.88f, 0)], Mat("weapons/axe-haft"), name: "axe/haft"),
            RenderGraphic.Extrude(AxeHeadShape, Mat("weapons/axe-head"), .05f, name: "axe/head")))
        {
            Colliders = [PartCollider.Of("axe/head", CollisionMask.Attack, AxeHeadShape)],
            Tip = new(.96f, 0)
        }, source);

        resources.Register("weapons/spear", () => new CharacterPart("weapons/spear", RenderGraphic.Group(
            RenderGraphic.Solid(SpearMesh1, Mat("weapons/spear-shaft"), name: "spear/mesh-1"),
            RenderGraphic.Solid(SpearMesh2, Mat("weapons/spear-butt"), name: "spear/mesh-2"),
            RenderGraphic.Solid(SpearMesh3, Mat("weapons/spear-collar"), name: "spear/mesh-3"),
            RenderGraphic.Solid(SpearMesh4, Mat("weapons/spear-point"), name: "spear/mesh-4")))
        {
            Tip = SpearTip,
            Colliders =
            [
                PartCollider.Of("spear/mesh-4", CollisionMask.Attack, Triangle2D.Create(new(0.45f, -0.076f), new(1.38f, 0f), new(0.45f, 0.076f))),
                PartCollider.Of("reach", CollisionMask.Trigger, Circle2D.Create(.35f), SpearTip)
            ]
        }, source);

        resources.Register("weapons/throwing-rock", () => CharacterPart.FromShape(
            "throwing-rock", ThrowingRockShape, Mat("weapons/flint-rock"), -0.31f) with
        {
            Tip = ThrowingRockTip,
            LaunchPoint = ThrowingRockTip
        }, source);

        resources.Register("weapons/wooden-club", () => CharacterPart.FromShape(
            "weapons/wooden-club", WoodenClubShape, Mat("weapons/oak-club"), thickness: 0.09f, collision: CollisionMask.Attack) with
        {
            Tip = WoodenClubTip
        }, source);
    }

    private static Attachment BindPart(string key, MountId mount, float layer = 0, Similarity2D? localTransform = null) =>
        GameResources.Shared.Get<CharacterPart>(key).Bind(mount, layer, localTransform);

    public static Attachment Boot(MountId mount, float layer = 0) => BindPart("gear/boot", mount, layer);

    public static Attachment CavemanBeard(MountId mount, string color, bool large = false, float layer = 0) =>
        Attachment.Shape("caveman-beard", mount, large ? CavemanBeardLarge : CavemanBeardSmall, Paint(color, 0.045f), layer - 0.16f);

    public static Attachment WildHair(MountId mount, string color, bool large = false, float layer = 0) =>
        Attachment.Graphic("wild-hair", mount, RenderGraphic.Group(
            RenderGraphic.Shape(large ? WildHairLowerLarge : WildHairLowerSmall, Paint(color, 0.045f), -0.095f, name: "wild-hair/lower"),
            RenderGraphic.Shape(large ? WildHairUpperLarge : WildHairUpperSmall, Paint(color, 0.045f), -0.15f, name: "wild-hair/upper")), layer);

    public static Attachment HideWrap(MountId mount, string color, bool wide = false, float layer = 0)
    {
        var wrapLayer = layer - (wide ? 0.18f : 0.13f);
        return Attachment.Graphic("hide-wrap", mount, RenderGraphic.Group(
            RenderGraphic.Shape(wide ? HideWrapBodyWide : HideWrapBody, Paint(color, 0.045f), 0f,
                effects: [new ClippedMarkingsEffect(wide ? HideWrapSpotsWide : HideWrapSpots)], name: "hide-wrap/body"),
            RenderGraphic.Shape(wide ? HideWrapBeltWide : HideWrapBelt, Paint("#705039", 0.045f), -0.004f, name: "hide-wrap/belt")), wrapLayer);
    }

    public static Attachment CopperGreaves(MountId mount, float layer = 0, Similarity2D? localTransform = null) =>
        BindPart("gear/copper-greaves", mount, layer, localTransform);
    public static Attachment GloveLeather(MountId mount, float layer = 0) => BindPart("gear/glove-leather", mount, layer);
    public static Attachment GloveSteel(MountId mount, float layer = 0) => BindPart("gear/glove-steel", mount, layer);
    public static Attachment HairShort(MountId mount, float layer = 0) => BindPart("gear/hair-short", mount, layer);
    public static Attachment HairShortBack(MountId mount, float layer = 0) => BindPart("gear/hair-short-back", mount, layer);
    public static Attachment Hammer(MountId mount, float layer = 0) => BindPart("weapons/hammer", mount, layer);
    public static Attachment Falchion(MountId mount) => FalchionAssets.Bind(mount);
    public static Attachment ShortSpear(MountId mount) => BindPart("weapons/short-spear", mount);
    public static Attachment Axe(MountId mount) => BindPart("weapons/axe", mount);
    public static Attachment Bow(MountId mount, float scale = 1) =>
        Attachment.Graphic("bow", mount, BowGraphic(scale), stateSlot: "bow");

    private static readonly string[] BowStages =
        ["nocked", "1/8", "1/4", "3/8", "half", "5/8", "3/4", "7/8", "full"];

    private static readonly RenderMaterial2D BowStringPaint = Paint("#ece3cd", .008f, stroke: .014f);
    private static readonly RenderMaterial2D BowLimbPaint = Paint("#c18b53", .014f, stroke: .055f);
    private static readonly RenderMaterial2D BowGripPaint = Paint("#634539", .016f, stroke: .075f);
    private static readonly RenderMaterial2D BowArrowPaint = Paint("#dbc69d", .018f, stroke: .026f);
    private static readonly Rect2f BowBounds = Rect2f.Create(new(-.65f, -.66f), new(.66f, .66f));

    internal static AttachmentStateTrack BowDraw(float duration, bool release)
    {
        var count = BowStages.Length;
        var keys = new Key<string>[release ? count + 1 : count];
        for (var i = 0; i < count; i++) keys[i] = new(duration * i / count, BowStages[i]);
        if (release) keys[^1] = new(duration, "rest");
        return new("bow", Track.Held<string>(keys));
    }

    public static (float Draw, bool Nocked) ParseBowState(string? state)
    {
        if (string.IsNullOrEmpty(state) || state == "rest") return (0f, false);
        for (var i = 0; i < BowStages.Length; i++)
        {
            if (BowStages[i] == state) return ((float)i / (BowStages.Length - 1), true);
        }
        return (0f, false);
    }

    public static RenderGraphic BowGraphic(float scale = 1)
    {
        var graphic = RenderGraphic.Dynamic(
            BowBounds,
            static (LayeredMesh mesh, Frame3D placement, float layer, in RenderContext context) =>
            {
                var (draw, nocked) = ParseBowState(context.State);
                Vector2f upper = new(-.17f, .62f), lower = new(-.17f, -.62f);
                var nock = new Vector2f(-.17f - .42f * draw, ArrowRest.Y);
                ReadOnlySpan<Vector2f> stringPts = [upper, nock, lower];
                ReadOnlySpan<Vector2f> limbPts = [lower, new(-.04f, -.46f), new(.035f, -.21f), default, new(.035f, .21f), new(-.04f, .46f), upper];
                ReadOnlySpan<Vector2f> gripPts = [new(0, -.1f), new(0, .1f)];
                RenderGraphic.PaintStroke(mesh, stringPts, placement, BowStringPaint, layer);
                RenderGraphic.PaintStroke(mesh, limbPts, placement, BowLimbPaint, layer);
                RenderGraphic.PaintStroke(mesh, gripPts, placement, BowGripPaint, layer);
                if (nocked)
                {
                    ReadOnlySpan<Vector2f> arrowPts = [nock, nock + new Vector2f(.8f, 0)];
                    RenderGraphic.PaintStroke(mesh, arrowPts, placement, BowArrowPaint, layer);
                }
            },
            hasState: static state => state is "" or "rest" || Array.IndexOf(BowStages, state) >= 0,
            name: "bow");
        return scale == 1 ? graphic : graphic.Transformed(Similarity2D.FromScale(scale));
    }

    public static Worn WearBow(MountId mount, float scale = 1) =>
        new("bow", mount, Bow(mount, scale), ArrowRest * scale);

    public static Attachment RockThrowerBag(MountId mount, float layer = 0) => BindPart("props/rock-thrower-bag", mount, layer);
    public static Attachment Sandal(MountId mount, float layer = 0) => BindPart("gear/sandal", mount, layer);
    public static Attachment ScavengedShell(MountId mount, float layer = 0) => BindPart("shields/scavenged-shell", mount, layer);
    public static Attachment Sheath(MountId mount, float layer = 0) => BindPart("props/sheath", mount, layer);
    public static Attachment Spear(MountId mount, float layer = 0) => BindPart("weapons/spear", mount, layer);
    public static Attachment Sword(MountId mount, float layer = 0) => BindPart("weapons/sword", mount, layer);
    public static Attachment ThrowingRock(MountId mount, float layer = 0) => BindPart("weapons/throwing-rock", mount, layer);
    public static Attachment WoodenClub(MountId mount, float layer = 0) => BindPart("weapons/wooden-club", mount, layer);
}

/// <summary>The clip decides when a thrown item is in hand. With no throw playing it stays hidden inside its carrier.</summary>
internal static class ThrownItem
{
    public const string Slot = "thrown-item";
    public const string Held = "held";

    public static Worn Animate(Worn item) => item with { Name = Slot, Pieces = [.. item.Pieces.Select(piece => piece with { StateSlot = Slot, ShownOnlyIn = Held })] };
}
