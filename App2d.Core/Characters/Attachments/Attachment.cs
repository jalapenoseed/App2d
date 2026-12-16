using App2d.Core.Collision;
using App2d.Core.Geometry.Curves;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Validation;
using System.Collections.Immutable;

namespace App2d.Core.Characters.Attachments;

/// <summary>
/// One item bound onto a character's skeleton: its <see cref="PosedGraphic"/> visual (all rendering lives in
/// <see cref="App2d.Core.Rendering"/>), plus optional mount placement and 2D <see cref="Colliders"/>.
/// </summary>
public sealed record Attachment(
    string Name,
    PosedGraphic Visual,
    MountId Mount = MountId.None,
    float Layer = 0)
{
    /// <summary>
    /// Placement in the mount's local axes, shared by <see cref="Visual"/> and <see cref="Colliders"/>. A skin takes it at each
    /// corner, in that corner's mount; a limb takes only its offset, in each joint's axes.
    /// </summary>
    public Similarity2D LocalTransform
    {
        get;
        init
        {
            value.Validate();
            field = value;
        }
    } = Similarity2D.Identity;

    /// <summary>Mount-local 2D colliders carried by this attachment (before <see cref="LocalTransform"/>).</summary>
    public ImmutableArray<PartCollider> Colliders { get; init; } = [];

    /// <summary>Applies an additional mount-local similarity transform after <see cref="LocalTransform"/>.</summary>
    public Attachment Transformed(Similarity2D transform) =>
        transform == Similarity2D.Identity ? this : this with { LocalTransform = LocalTransform.Then(transform) };

    public Attachment WithLayerOffset(float delta) =>
        delta == 0 ? this : this with { Layer = Layer + delta };

    public Attachment MapStyle(
        Func<RenderMaterial2D, RenderMaterial2D> mapMaterial,
        Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
        this with { Visual = Visual.MapStyle(mapMaterial, mapEffect) };

    /// <summary>
    /// Re-indexes this attachment for a grafted skeleton at <paramref name="scale"/>; returns null when any required joint or mount is absent.
    /// </summary>
    public Attachment? Renumbered(SkeletonMap2D map, float scale = 1)
    {
        Ensure.Positive(scale);
        // The scale goes in exactly one place. With no mount of its own the visual takes it, and the placement keeps its
        // size and has only its offset scaled.
        if (Mount == MountId.None)
        {
            return Visual.Renumbered(map, scale) is { } scaled
                ? this with { Visual = scaled, LocalTransform = scale == 1 ? LocalTransform : LocalTransform.WithTranslation(LocalTransform.Translation * scale) }
                : null;
        }
        // On a mount the placement takes it, for the visual and the colliders alike, and the visual is only re-indexed.
        if (map[Mount] == MountId.None || Visual.Renumbered(map) is not { } mapped) return null;
        return this with
        {
            Mount = map[Mount],
            Visual = mapped,
            LocalTransform = scale == 1 ? LocalTransform : LocalTransform.Then(Similarity2D.FromScale(scale))
        };
    }

    public static ImmutableArray<Attachment> Renumbered(ImmutableArray<Attachment> pieces, SkeletonMap2D map, float scale = 1) =>
        [.. pieces.Select(p => p.Renumbered(map, scale)).OfType<Attachment>()];

    public Frame2D Place(Frame2D mountFrame) => RenderGraphic.Place(mountFrame, LocalTransform);
    public Frame3D Place(Frame3D mountFrame) => RenderGraphic.Place(mountFrame, LocalTransform);

    public void TraceRest(Skeleton2D skeleton, ReadOnlySpan<RigidTransform2D> restWorld, List<Vector2f> points) =>
        Visual.TraceRest(skeleton, restWorld, points, LocalTransform);

    // --- Convenience factories ---

    /// <summary>Mounts any standalone <see cref="RenderGraphic"/> onto <paramref name="mount"/>.</summary>
    public static Attachment Graphic(
        string name,
        MountId mount,
        RenderGraphic graphic,
        float layer = 0,
        string? stateSlot = null,
        ImmutableArray<PartCollider> colliders = default) =>
        new(name, PosedGraphic.Mount(mount, graphic, stateSlot: stateSlot), mount, layer)
        {
            Colliders = colliders.IsDefault ? [] : colliders
        };

    /// <summary>Mounts a 2D shape (flat or extruded) onto <paramref name="mount"/>, optionally sharing that shape as a 2D collider.</summary>
    public static Attachment Shape(
        string name,
        MountId mount,
        Shape2D shape,
        RenderMaterial2D material,
        float layer = 0,
        float thickness = 0,
        ImmutableArray<RenderEffect2D> effects = default,
        CollisionMask collision = default,
        string? collisionGroup = null) =>
        new(name, PosedGraphic.Mount(mount, RenderGraphic.Shape(shape, material, 0, thickness, effects, name)), mount, layer)
        {
            Colliders = collision.IsEmpty ? [] : [PartCollider.Of(name, collision, shape, group: collisionGroup)]
        };

    /// <summary>Mounts a stroked polyline onto <paramref name="mount"/>.</summary>
    public static Attachment Path(
        string name,
        MountId mount,
        ImmutableArray<Vector2f> points,
        RenderMaterial2D material,
        float layer = 0) =>
        new(name, PosedGraphic.Mount(mount, RenderGraphic.Path(points, material, 0, name: name)), mount, layer);

    /// <summary>Mounts a stroked 2D curve onto <paramref name="mount"/>.</summary>
    public static Attachment Curve(
        string name,
        MountId mount,
        ICurve2D curve,
        RenderMaterial2D material,
        float layer = 0,
        int segments = 24) =>
        new(name, PosedGraphic.Mount(mount, RenderGraphic.Curve(curve, material, 0, segments, name)), mount, layer);

    /// <summary>Mounts a 3D solid (optionally deformed by pose) onto <paramref name="mount"/>.</summary>
    public static Attachment Solid(
        string name,
        MountId mount,
        IndexedMesh3D solid,
        RenderMaterial2D material,
        float layer = 0,
        SolidPoseDeform? deform = null,
        PartCollider? collider = null) =>
        new(
            name,
            deform is not null
                ? PosedGraphic.DeformSolid(mount, solid, material, deform)
                : PosedGraphic.Mount(mount, RenderGraphic.Solid(solid, material, 0, name)),
            mount,
            layer)
        {
            Colliders = collider is { } c ? [c] : []
        };

    /// <summary>Binds a smooth multi-joint limb stroke onto the skeleton.</summary>
    public static Attachment Limb(
        string name,
        ImmutableArray<JointId> joints,
        RenderMaterial2D material,
        float layer = 0,
        float softness = 1,
        int sections = 20) =>
        new(name, PosedGraphic.Limb(joints, material, layer, softness, sections));

    /// <summary>Binds a multi-mount stretched polygon skin (such as a wing) onto the skeleton.</summary>
    public static Attachment Skin(
        string name,
        SimplePolygon2D outline,
        ImmutableArray<SkinCorner> corners,
        RenderMaterial2D material,
        float layer = 0,
        ImmutableArray<RenderEffect2D> effects = default) =>
        new(name, PosedGraphic.Skin(outline, corners, material, layer, effects));
}
