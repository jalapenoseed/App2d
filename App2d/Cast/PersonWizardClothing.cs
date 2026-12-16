using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Immutable;
using static App2d.Cast.Skeletons.PersonSkeleton;

namespace App2d.Cast;

/// <summary>Wizard clothes for the standard person rig, in character units.</summary>
internal static class PersonWizardClothing
{
    private const string HatKey = "clothing/wizard-hat", RobeKey = "clothing/wizard-robe", CapeKey = "clothing/cape";
    private const string SkirtName = "robe-skirt", HemName = "robe-hem", BeltName = "robe-belt", BuckleName = "robe-buckle";
    private const string FastenerName = "cape-fastener";
    private const float SkirtLayer = -.133f;
    private static readonly RenderMaterial2D Violet = Cloth("#8964ab", "#50355f", "#291b3a");
    private static readonly RenderMaterial2D Brim = Cloth("#735089", "#413052", "#291b3a");
    private static readonly RenderMaterial2D Teal = Cloth("#529e9c", "#245464", "#18343c");
    private static readonly RenderMaterial2D Crimson = Cloth("#cf5567", "#8f2b50", "#4c1934");
    private static readonly RenderMaterial2D Leather = Cloth("#563849", "#322638", "#291d30");
    private static readonly RenderMaterial2D Gold = new() { Fill = "#f8d68b", GradientEnd = "#be854d" };

    private static readonly IndexedMesh3D RobeBodiceMesh = Loft(20, loop: false,
        new(0, .045f, .204f, .181f, .03f), new(0, .19f, .201f, .172f, .06f),
        new(.006f, .48f, .226f, .178f, .06f), new(-.002f, .57f, .209f, .157f),
        new(0, .625f, .122f, .114f));
    private static readonly IndexedMesh3D RobeLapelMesh = MeshGenerators3D.Extrude(new Vector3f[]
    {
        new(-.102f, .612f, -.126f), new(-.073f, .616f, -.141f), new(.104f, .474f, -.181f),
        new(.028f, .135f, -.186f), new(-.001f, .135f, -.192f), new(.062f, .456f, -.193f),
    }, .015f);
    private static readonly IndexedMesh3D RobeSkirtMesh = Loft(26, loop: false,
        new(-.05f, -.655f, .298f, .219f, .14f), new(-.040f, -.58f, .282f, .211f, .14f),
        new(-.018f, -.36f, .249f, .203f, .125f), new(-.003f, -.13f, .226f, .188f, .09f),
        new(0, .094f, .19f, .164f, .045f));
    private static readonly IndexedMesh3D RobeHemMesh = Loft(26, loop: false,
        new(-.050f, -.649f, .301f, .223f, .14f), new(-.046f, -.612f, .294f, .221f, .14f));
    private static readonly IndexedMesh3D RobeBeltMesh = Loft(20, loop: false,
        new(0, .056f, .215f, .197f, .025f), new(0, .118f, .209f, .191f, .025f));
    private static readonly IndexedMesh3D RobeBuckleMesh = Diamond(.018f, .088f, -.207f, .042f, .037f);
    private static readonly IndexedMesh3D RobeShoulderMesh = Loft(16, loop: false,
        new(0, -.141f, .103f, .087f), new(0, -.071f, .133f, .102f),
        new(0, .057f, .126f, .106f), new(0, .122f, .061f, .074f));
    private static readonly IndexedMesh3D RobeUpperSleeveMesh = Loft(16, loop: false,
        new(0, -.077f, .092f, .085f), new(0, .042f, .087f, .087f), new(0, .240f, .092f, .090f),
        new(0, .313f, .099f, .095f));
    private static readonly IndexedMesh3D RobeLowerSleeveMesh = Loft(16, loop: false,
        new(-.016f, .045f, .121f, .099f, .065f), new(-.012f, .109f, .111f, .099f, .055f),
        new(0, .202f, .095f, .087f), new(0, .330f, .090f, .081f));
    private static readonly IndexedMesh3D RobeCuffMesh = Loft(16, loop: false,
        new(-.016f, .045f, .123f, .104f, .065f), new(-.014f, .077f, .119f, .103f, .06f));

    private static readonly float[] CapeAcross = [-1, -.93f, -.75f, -.56f, -.37f, -.19f, 0, .19f, .37f, .56f, .75f, .93f, 1];
    private const float CapeHem = .967f;
    private static readonly IndexedMesh3D CapeClothMesh = CapePanel(CapeAcross.AsSpan(1..^1), 0, CapeHem, 16, .020f);
    private static readonly IndexedMesh3D CapeLeadingEdgeMesh = CapePanel(CapeAcross.AsSpan(..2), 0, CapeHem, 16, .030f);
    private static readonly IndexedMesh3D CapeTrailingEdgeMesh = CapePanel(CapeAcross.AsSpan(^2..), 0, CapeHem, 16, .030f);
    private static readonly IndexedMesh3D CapeHemMesh = CapePanel(CapeAcross, CapeHem, 1, 1, .030f);
    private static readonly IndexedMesh3D CapeFastenerMesh = Diamond(-.135f, .549f, -.177f, .063f, .055f);

    internal static void Register(GameResources resources)
    {
        const string source = nameof(PersonWizardClothing);
        resources.Register(HatKey, BuildHat, source);
        resources.Register(RobeKey, BuildRobe, source);
        resources.Register(CapeKey, BuildCape, source);
    }

    private static CharacterPart Part(string key) => GameResources.Shared.Get<CharacterPart>(key);

    public static RenderGraphic HatIcon() => Part(HatKey).Visual;
    public static Attachment Hat(MountId mount) => Part(HatKey).Bind(mount, name: "hat-brim");

    public static RenderGraphic RobeIcon() => Part(RobeKey).Visual;

    public static ImmutableArray<Attachment> Robe() =>
    [
        Attachment.Solid("robe-bodice", BodyArt, RobeBodiceMesh, Teal, -.064f),
        Attachment.Solid("robe-lapel", BodyArt, RobeLapelMesh, Gold, -.064f),
        Attachment.Solid(SkirtName, BodyArt, RobeSkirtMesh, Teal, SkirtLayer, PoseSkirt),
        Attachment.Solid(HemName, BodyArt, RobeHemMesh, Gold, SkirtLayer, PoseSkirt),
        Attachment.Solid(BeltName, BodyArt, RobeBeltMesh, Leather, -.138f),
        Attachment.Solid(BuckleName, BodyArt, RobeBuckleMesh, Gold, -.139f),
        Attachment.Solid("robe-shoulder-left", LeftShoulderArt, RobeShoulderMesh, Teal, -.059f),
        Attachment.Solid("robe-shoulder-right", RightShoulderArt, RobeShoulderMesh, Teal, -.059f),
        Attachment.Solid("robe-upper-sleeve-left", LeftUpperArmArt, RobeUpperSleeveMesh, Teal, -.033f),
        Attachment.Solid("robe-upper-sleeve-right", RightUpperArmArt, RobeUpperSleeveMesh, Teal, -.033f),
        Attachment.Solid("robe-lower-sleeve-left", LeftForearmArt, RobeLowerSleeveMesh, Teal, -.031f),
        Attachment.Solid("robe-lower-sleeve-right", RightForearmArt, RobeLowerSleeveMesh, Teal, -.031f),
        Attachment.Solid("robe-cuff-left", LeftForearmArt, RobeCuffMesh, Gold, -.031f),
        Attachment.Solid("robe-cuff-right", RightForearmArt, RobeCuffMesh, Gold, -.031f),
    ];

    public static void DressRobe(List<Attachment> drawn, ImmutableArray<Attachment> pieces, PosedSkeleton2D pose)
    {
        var thighs = MathF.Min(pose.MountLayer(LeftThighArt), pose.MountLayer(RightThighArt));
        var shins = MathF.Min(pose.MountLayer(LeftShinArt), pose.MountLayer(RightShinArt));
        var feet = MathF.Min(pose.MountLayer(LeftFootArt), pose.MountLayer(RightFootArt));
        var legArmor = MathF.Min(MathF.Min(thighs, shins) - .014f, feet - .036f);
        var skirtLayer = MathF.Min(SkirtLayer, legArmor - pose.MountLayer(BodyArt) - .009f);
        var lift = skirtLayer - SkirtLayer;
        if (lift >= 0)
        {
            drawn.AddRange(pieces.AsSpan());
            return;
        }
        foreach (var piece in pieces)
        {
            drawn.Add(piece.Name is SkirtName or HemName or BeltName or BuckleName
                ? piece.WithLayerOffset(lift)
                : piece);
        }
    }

    public static RenderGraphic CapeIcon() => Part(CapeKey).Visual;

    /// <summary>Per-wardrobe reusable cape attachments so updating airflow allocates zero closures or records per frame.</summary>
    internal sealed class CapeRig
    {
        private Vector2f _airflow;
        public ImmutableArray<Attachment> Front { get; }
        public ImmutableArray<Attachment> Behind { get; }

        public CapeRig()
        {
            SolidPoseDeform drape = Drape;
            var cloth = Attachment.Solid("cape-cloth", BodyArt, CapeClothMesh, Crimson, .31f, drape);
            var leading = Attachment.Solid("cape-leading-edge", BodyArt, CapeLeadingEdgeMesh, Gold, .31f, drape);
            var trailing = Attachment.Solid("cape-trailing-edge", BodyArt, CapeTrailingEdgeMesh, Gold, .31f, drape);
            var hem = Attachment.Solid("cape-hem", BodyArt, CapeHemMesh, Gold, .31f, drape);
            var fastener = Attachment.Solid(FastenerName, BodyArt, CapeFastenerMesh, Gold, -.202f);
            Front = [cloth, leading, trailing, hem, fastener];
            Behind = [cloth.WithLayerOffset(-.77f), leading.WithLayerOffset(-.77f), trailing.WithLayerOffset(-.77f), hem.WithLayerOffset(-.77f)];
        }

        public void Dress(List<Attachment> drawn, Vector2f airflow, bool fromBehind)
        {
            _airflow = airflow;
            drawn.AddRange((fromBehind ? Behind : Front).AsSpan());
        }

        private void Drape(MountId mountId, PosedSkeleton2D pose, Span<Vector3f> vertices, float time)
        {
            var airflow = _airflow;
            var mount = pose.MountFrame2D(mountId);
            var foot = MathF.Min(mount.ToLocal(pose.World[(int)LeftFoot].Translation).Y,
                mount.ToLocal(pose.World[(int)RightFoot].Translation).Y);
            var shortening = Math.Clamp(foot + .75f, 0, .52f);
            foreach (ref var vertex in vertices)
            {
                var length = Math.Clamp((.58f - vertex.Y) / 1.27f, 0, 1);
                var loose = length * length;
                var ripple = MathF.Sin(time * (4.2f + 3.6f * airflow.X) - length * 7.8f + vertex.X * 4f);
                vertex += new Vector3f(
                    (-.58f * airflow.X + .065f * ripple) * loose,
                    (.54f * airflow.X - .28f * airflow.Y + shortening + .045f * ripple) * loose,
                    (.11f + .12f * airflow.X) * ripple * loose);
            }
        }
    }

    private static Similarity2D SleeveIcon(int side, float height, float spread) =>
        Similarity2D.FromRotation(-side * .30f).Then(Similarity2D.FromTranslation(new(side * (.16f + spread), height)));

    private static void PoseSkirt(MountId mountId, PosedSkeleton2D pose, Span<Vector3f> vertices, float time)
    {
        var mount = pose.MountFrame2D(mountId);
        var left = mount.ToLocal(pose.World[(int)LeftKnee].Translation);
        var right = mount.ToLocal(pose.World[(int)RightKnee].Translation);
        var leftFoot = mount.ToLocal(pose.World[(int)LeftFoot].Translation);
        var rightFoot = mount.ToLocal(pose.World[(int)RightFoot].Translation);
        var lift = Math.Clamp(MathF.Min(leftFoot.Y, rightFoot.Y) + .73f, 0, .46f);
        var flare = Math.Clamp(MathF.Abs(left.X - right.X) - .12f, 0, .46f) * .55f;
        var swing = Math.Clamp((left.X + right.X) * .40f, -.22f, .26f);
        foreach (ref var vertex in vertices)
        {
            var length = Math.Clamp((.10f - vertex.Y) / .73f, 0, 1);
            var loose = length * length;
            vertex += new Vector3f((swing + vertex.X * flare + .022f * MathF.Sin(5f * time + vertex.Z * 8f)) * loose,
                lift * loose, .022f * MathF.Sin(time * 5f - length * 6f) * loose);
        }
    }

    private static CharacterPart BuildHat() => new(HatKey, RenderGraphic.Group(
        RenderGraphic.Solid(Loft(28, loop: true,
            new(-.015f, .235f, .23f, .20f, Tilt: .05f), new(-.024f, .190f, .445f, .36f, .035f, .085f),
            new(-.022f, .225f, .455f, .367f, .035f, .085f), new(-.013f, .285f, .224f, .195f, Tilt: .07f)), Brim, -.16f, name: "hat-brim"),
        RenderGraphic.Solid(Loft(20, loop: false,
            new(-.015f, .24f, .242f, .217f, Tilt: .047f), new(-.008f, .34f, .224f, .192f, Tilt: .043f),
            new(-.050f, .47f, .171f, .151f, Tilt: .025f), new(-.101f, .59f, .119f, .103f),
            new(-.155f, .70f, .077f, .064f), new(-.234f, .747f, .051f, .042f),
            new(-.321f, .729f, .026f, .022f), new(-.381f, .675f, .006f, .006f)), Violet, -.16f, name: "hat-crown"),
        RenderGraphic.Solid(Loft(20, loop: false,
            new(-.014f, .271f, .246f, .226f, Tilt: .053f), new(-.010f, .337f, .230f, .205f, Tilt: .046f)), Leather, -.16f, name: "hat-band"),
        RenderGraphic.Solid(Diamond(.075f, .278f, -.229f, .047f, .042f), Gold, -.16f, name: "hat-buckle"),
        RenderGraphic.Solid(Diamond(.075f, .278f, -.241f, .024f, .020f), Violet, -.16f, name: "hat-buckle-inset")));

    private static CharacterPart BuildRobe()
    {
        var shoulder = RenderGraphic.Solid(RobeShoulderMesh, Teal, -.059f, name: "robe-shoulder");
        var upper = RenderGraphic.Solid(RobeUpperSleeveMesh, Teal, -.033f, name: "robe-upper-sleeve");
        var lower = RenderGraphic.Solid(RobeLowerSleeveMesh, Teal, -.031f, name: "robe-lower-sleeve");
        var cuff = RenderGraphic.Solid(RobeCuffMesh, Gold, -.031f, name: "robe-cuff");
        return new(RobeKey, RenderGraphic.Group(
            RenderGraphic.Solid(RobeBodiceMesh, Teal, -.064f, name: "robe-bodice"),
            RenderGraphic.Solid(RobeLapelMesh, Gold, -.064f, name: "robe-lapel"),
            RenderGraphic.Solid(RobeSkirtMesh, Teal, SkirtLayer, name: SkirtName),
            RenderGraphic.Solid(RobeHemMesh, Gold, SkirtLayer, name: HemName),
            RenderGraphic.Solid(RobeBeltMesh, Leather, -.138f, name: BeltName),
            RenderGraphic.Solid(RobeBuckleMesh, Gold, -.139f, name: BuckleName),
            shoulder.Transformed(SleeveIcon(-1, .59f, 0), -.06f),
            shoulder.Transformed(SleeveIcon(1, .59f, 0), -.06f),
            upper.Transformed(SleeveIcon(-1, .30f, .09f), -.06f),
            upper.Transformed(SleeveIcon(1, .30f, .09f), -.06f),
            lower.Transformed(SleeveIcon(-1, .01f, .15f), -.06f),
            lower.Transformed(SleeveIcon(1, .01f, .15f), -.06f),
            cuff.Transformed(SleeveIcon(-1, .01f, .15f), -.06f),
            cuff.Transformed(SleeveIcon(1, .01f, .15f), -.06f)));
    }

    private static CharacterPart BuildCape() => new(CapeKey, RenderGraphic.Group(
        RenderGraphic.Solid(CapeClothMesh, Crimson, .31f, name: "cape-cloth"),
        RenderGraphic.Solid(CapeLeadingEdgeMesh, Gold, .31f, name: "cape-leading-edge"),
        RenderGraphic.Solid(CapeTrailingEdgeMesh, Gold, .31f, name: "cape-trailing-edge"),
        RenderGraphic.Solid(CapeHemMesh, Gold, .31f, name: "cape-hem"),
        RenderGraphic.Solid(CapeFastenerMesh, Gold, -.202f, name: FastenerName)));

    private static RenderMaterial2D Cloth(string light, string dark, string ink) =>
        new() { Fill = light, GradientEnd = dark, Outline = new(ink, .011f) };

    private static IndexedMesh3D Diamond(float x, float y, float z, float width, float height) =>
        MeshGenerators3D.Extrude(new Vector3f[] { new(x - width, y, z), new(x, y - height, z), new(x + width, y, z), new(x, y + height, z) }, .018f);

    private readonly record struct Ring(float X, float Y, float Width, float Depth, float Fold = 0, float Tilt = 0)
    {
        public Vector3f Point(float angle)
        {
            var (sin, cos) = MathF.SinCos(angle);
            var fold = Fold * MathF.Cos(5f * angle + 2f * Y);
            return new(X + Width * cos * (1 + fold), Y + Tilt * sin + .10f * fold, Depth * sin * (1 + fold));
        }
    }

    private static IndexedMesh3D Loft(int sides, bool loop, params Ring[] rings)
    {
        var vertices = new List<Vector3f>();
        var indices = new List<int>();
        foreach (var ring in rings)
            for (var side = 0; side < sides; side++)
                vertices.Add(ring.Point(MathF.Tau * side / sides));

        for (var row = 0; row < (loop ? rings.Length : rings.Length - 1); row++)
        {
            var nextRow = (row + 1) % rings.Length;
            for (var side = 0; side < sides; side++)
            {
                var nextSide = (side + 1) % sides;
                Quad(indices, row * sides + side, nextRow * sides + side, nextRow * sides + nextSide, row * sides + nextSide);
            }
        }
        if (!loop)
        {
            var bottom = vertices.Count;
            vertices.Add(new(rings[0].X, rings[0].Y, 0));
            var top = vertices.Count;
            vertices.Add(new(rings[^1].X, rings[^1].Y, 0));
            var last = (rings.Length - 1) * sides;
            for (var side = 0; side < sides; side++)
            {
                var next = (side + 1) % sides;
                indices.AddRange([bottom, side, next, top, last + next, last + side]);
            }
        }
        return IndexedMesh3D.Create(vertices, indices);
    }

    private static IndexedMesh3D CapePanel(ReadOnlySpan<float> across, float top, float bottom, int rows, float thickness)
    {
        var stride = across.Length;
        var count = stride * (rows + 1);
        var points = new Vector3f[count * 2];
        var indices = new List<int>();
        for (var row = 0; row <= rows; row++)
        {
            var length = top + (bottom - top) * row / rows;
            for (var col = 0; col < stride; col++)
            {
                var width = across[col];
                var fold = MathF.Cos(width * 10f + length * 2.2f);
                var point = new Vector3f(-.20f - .335f * length + width * (.100f + .235f * length),
                    .58f - 1.27f * length + (.062f * width * width + .022f * fold) * length * length,
                    .155f + .13f * width + (.018f + .064f * length) * fold);
                var index = row * stride + col;
                var depth = Vector3f.UnitZ * (thickness / 2);
                points[index] = point - depth;
                points[index + count] = point + depth;
            }
        }
        for (var row = 0; row < rows; row++)
        {
            for (var col = 0; col < stride - 1; col++)
            {
                var a = row * stride + col;
                var b = a + 1;
                var d = a + stride;
                var c = d + 1;
                Quad(indices, a, b, c, d);
                Quad(indices, a + count, d + count, c + count, b + count);
                if (row == 0) Quad(indices, b, a, a + count, b + count);
                if (row == rows - 1) Quad(indices, d, c, c + count, d + count);
                if (col == 0) Quad(indices, a, d, d + count, a + count);
                if (col == stride - 2) Quad(indices, c, b, b + count, c + count);
            }
        }
        return IndexedMesh3D.Create(points, indices);
    }

    private static void Quad(List<int> indices, int a, int b, int c, int d) => indices.AddRange([a, b, c, a, c, d]);
}
