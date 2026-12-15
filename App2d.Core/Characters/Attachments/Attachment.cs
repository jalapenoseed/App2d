using App2d.Core.Collision;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Curves;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Geometry.Transforms;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using System.Collections.Immutable;

namespace App2d.Core.Characters.Attachments;

/// <summary>
/// One drawn piece of a character: how it looks, and one number for its place in the drawing order. That number is an
/// offset from the layer of the joint or mount the piece is on, so a piece on the left arm is drawn with the left arm
/// wherever a clip puts it; smaller is nearer the viewer. A character is a skeleton and a list of these. The pose stays 2D
/// and provides the joint and mount transforms for these pieces.
/// </summary>
public abstract record Attachment(string Name, RenderMaterial2D Material, float Layer)
{
    /// <summary>
    /// This piece for a skeleton that numbers its joints and mounts differently, as a <see cref="SkeletonGraft2D"/> does, at a
    /// size; null when a joint or mount it is drawn on is gone there. A line's width is kept at any size.
    /// </summary>
    public abstract Attachment? Renumbered(SkeletonMap2D map, float scale = 1);

    /// <summary>Every piece that still has somewhere to be drawn, renumbered.</summary>
    public static ImmutableArray<Attachment> Renumbered(ImmutableArray<Attachment> pieces, SkeletonMap2D map, float scale = 1) =>
        [.. pieces.Select(p => p.Renumbered(map, scale)).OfType<Attachment>()];
}

/// <summary>A piece placed as a whole in one mount's coordinate frame.</summary>
public abstract record MountedAttachment(string Name, MountId Mount, RenderMaterial2D Material, float Layer) : Attachment(Name, Material, Layer)
{
    /// <summary>Lane-0 combat/trigger collision role bits carried directly by this visual piece (<see cref="CollisionMask.None"/> when purely visual).</summary>
    public CollisionMask Collision { get; init; }
    /// <summary>Optional logical group name so a single hit window can activate several visual shapes together (e.g. skull + horns).</summary>
    public string? CollisionGroup { get; init; }

    /// <summary>Maps the authored geometry into the mount's local axes.</summary>
    public Similarity2D LocalTransform
    {
        get;
        init
        {
            value.Validate();
            field = value;
        }
    } = Similarity2D.Identity;

    /// <summary>The mount-local 2D collision shape matching this visual piece (before <see cref="LocalTransform"/>).</summary>
    public abstract Shape2D CollisionShape();

    /// <summary>Applies another placement in mount-local coordinates, after this piece's current placement.</summary>
    public MountedAttachment Transformed(Similarity2D transform) =>
        transform == Similarity2D.Identity ? this : this with { LocalTransform = LocalTransform.Then(transform) };

    public sealed override Attachment? Renumbered(SkeletonMap2D map, float scale = 1) =>
        map[Mount] == MountId.None ? null : this with
        {
            Mount = map[Mount],
            LocalTransform = scale == 1 ? LocalTransform : LocalTransform.Then(Similarity2D.FromScale(scale))
        };

    public Frame2D Place(Frame2D mountFrame) =>
        LocalTransform == Similarity2D.Identity ? mountFrame : LocalTransform.ToFrame().Then(mountFrame);

    public Frame3D Place(Frame3D mountFrame)
    {
        if (LocalTransform == Similarity2D.Identity) return mountFrame;
        // Uniform scale includes extrusion depth. Flipping X leaves local Z pointing out of the artwork.
        var local = new Frame3D(new(LocalTransform.Translation, 0), new(LocalTransform.XAxis, 0),
            new(LocalTransform.YAxis, 0), Vector3f.UnitZ * LocalTransform.Scale);
        return local.Then(mountFrame);
    }
}

/// <summary>
/// A shape drawn in a mount's own axes, filled and edged. At zero <see cref="Thickness"/> it stays flat; with a positive
/// thickness it extrudes into a shaded 3D solid without leaving 2D shape authoring.
/// </summary>
public sealed record MountedShape(string Name, MountId Mount, Shape2D Shape, RenderMaterial2D Material, float Layer = 0) : MountedAttachment(Name, Mount, Material, Layer)
{
    /// <summary>How many straight pieces a round shape's outline is cut into.</summary>
    public const int RoundSegments = ShapePainter2D.RoundSegments;

    private IndexedMesh3D? _extrudedSolid;
    private Shape2D? _collisionShape;

    public Shape2D Shape
    {
        get;
        init
        {
            if (!ReferenceEquals(field, value))
            {
                _extrudedSolid = null;
                _collisionShape = null;
            }
            field = value;
        }
    } = Shape;

    /// <summary>Optional effects authored in the flat shape's local coordinates.</summary>
    public ImmutableArray<RenderEffect2D> Effects { get; init; } = [];

    /// <summary>Extrusion depth along the mount's Z axis; zero keeps the shape flat.</summary>
    public float Thickness { get; init; }

    /// <summary>The cached 3D solid when <see cref="Thickness"/> is positive, or null for a flat shape.</summary>
    public IndexedMesh3D? ExtrudedSolid
    {
        get => Thickness > 0 ? _extrudedSolid ??= MeshGenerators3D.Extrude(Shape, Thickness) : null;
        internal init => _extrudedSolid = value;
    }

    /// <summary>Adds the shape's outline in the skeleton's own space, for a mount that lies flat.</summary>
    public void Trace(Skeleton2D skeleton, ReadOnlySpan<RigidTransform2D> world, List<Vector2f> points)
    {
        var place = Place(skeleton.Mounts[(int)Mount].World(world).ToFrame());
        var count = Shape.GetOutlineVertCount(RoundSegments);
        Span<Vector2f> buffer = count <= 64 ? stackalloc Vector2f[count] : new Vector2f[count];
        foreach (var vertex in Shape.GetOutlineVerts(buffer, RoundSegments)) points.Add(place.TransformPoint(vertex));
    }

    public override Shape2D CollisionShape() =>
        _collisionShape ??= PartShape.ToCollisionShape(Shape, ShapeBounds2D.Calculate(Shape));
}

/// <summary>One corner of a <see cref="SkinnedShape"/>: a point in a mount's own axes, at a layer on top of that mount's.</summary>
public readonly record struct SkinCorner(MountId Mount, Vector2f Point, float Layer = 0);

/// <summary>
/// A flat polygon whose corners ride on different mounts, so it stretches as they move apart: a wing's skin between its
/// shoulder, elbow and tip. <see cref="Outline"/> is the shape as drawn at rest; it decides how the polygon is cut into
/// triangles and where its patches lie. <see cref="Corners"/> holds one entry per corner of that outline.
/// </summary>
public sealed record SkinnedShape(string Name, SimplePolygon2D Outline, ImmutableArray<SkinCorner> Corners, RenderMaterial2D Material, float Layer = 0)
    : Attachment(Name, Material, Layer)
{
    /// <summary>Markings follow the rest outline. Vertex effects act on the posed corners in character-local XY.</summary>
    public ImmutableArray<RenderEffect2D> Effects { get; init; } = [];

    public override Attachment? Renumbered(SkeletonMap2D map, float scale = 1)
    {
        if (Corners.Any(c => map[c.Mount] == MountId.None)) return null;
        var effects = Effects;
        if (scale != 1 && !effects.IsDefaultOrEmpty)
        {
            var transform = Similarity2D.FromScale(scale);
            effects = [.. effects.Select(effect => effect.Transformed(transform))];
        }
        return this with
        {
            Outline = scale == 1 ? Outline : Outline.Scale(scale),
            Corners = [.. Corners.Select(c => c with { Mount = map[c.Mount], Point = c.Point * scale })],
            Effects = effects
        };
    }
}

/// <summary>
/// A line through joints, rounded at each joint in between: a limb that bends with its elbow or knee. Its points are the
/// joints themselves, so it needs no mount and always lies in the skeleton's plane. Its layer runs from each joint's to the
/// next, so a leg whose hip and foot sit at different layers passes smoothly between them.
/// </summary>
public sealed record JointPath(string Name, ImmutableArray<JointId> Joints, RenderMaterial2D Material, float Layer = 0, float Softness = 1, int Sections = 20)
    : Attachment(Name, Material, Layer)
{
    public override Attachment? Renumbered(SkeletonMap2D map, float scale = 1) =>
        Joints.Any(j => map[j] == JointId.None) ? null : this with { Joints = [.. Joints.Select(j => map[j])] };

    /// <summary>Adds the line's points in the skeleton's own space.</summary>
    public void Trace(ReadOnlySpan<RigidTransform2D> world, List<Vector2f> points)
    {
        if (Joints.Length == 2)
        {
            points.Add(world[(int)Joints[0]].Translation);
            points.Add(world[(int)Joints[1]].Translation);
            return;
        }
        var curve = Curve(world);
        foreach (var amount in curve.SampleParameters(Sections)) points.Add(curve.Evaluate(amount));
    }

    private RoundedPolylineCurve2D Curve(ReadOnlySpan<RigidTransform2D> world)
    {
        var corners = new Vector2f[Joints.Length];
        for (var i = 0; i < corners.Length; i++) corners[i] = world[(int)Joints[i]].Translation;
        return RoundedPolylineCurve2D.Create(corners, Softness);
    }
}

/// <summary>A line of straight segments drawn in a mount's own axes, such as the wrap on a sword's grip.</summary>
public sealed record MountedPath(string Name, MountId Mount, ImmutableArray<Vector2f> Points, RenderMaterial2D Material, float Layer = 0)
    : MountedAttachment(Name, Mount, Material, Layer)
{
    private Shape2D? _collisionShape;

    public override Shape2D CollisionShape() => _collisionShape ??= PartPath.ToCollisionShape(Points, Material);
}

/// <summary>Displaces a solid's vertices in its local axes while preserving the rest mesh's topology and material coordinates.</summary>
public delegate void SolidDeformation3D(MountedSolid solid, PosedSkeleton2D pose, Span<Vector3f> vertices, float time);

/// <summary>
/// A solid drawn in a mount's own axes: the one kind of piece with real depth. Its faces are shaded by a fixed light and its
/// silhouette is edged, so a blade or a boot reads as a thing with thickness. X and Y lie in the mount's plane; Z is toward
/// or away from the viewer.
/// </summary>
public sealed record MountedSolid(string Name, MountId Mount, IndexedMesh3D Solid, RenderMaterial2D Material, float Layer = 0) : MountedAttachment(Name, Mount, Material, Layer)
{
    private Shape2D? _collisionShape;

    public SolidDeformation3D? Deform { get; init; }
    /// <summary>Optional exact 2D silhouette for collision when this solid participates in 2D contacts.</summary>
    public Shape2D? Silhouette { get; init; }

    public override Shape2D CollisionShape() => _collisionShape ??= Silhouette is { } silhouette
        ? PartShape.ToCollisionShape(silhouette, Rect2f.FromProjectedXY(Solid.Vertices))
        : PartShape.BoundsRectangle(Rect2f.FromProjectedXY(Solid.Vertices));
}
