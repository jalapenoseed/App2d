using App2d.Core.Collision;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Validation;
using System.Collections.Immutable;

namespace App2d.Core.Characters.Attachments;

/// <summary>
/// One item on a character's skeleton, and the only place that says where it sits: its <see cref="Mount"/>, its
/// <see cref="Layer"/> over that mount's, and its <see cref="LocalTransform"/>. What it draws there is <see cref="Visual"/>,
/// any standalone <see cref="RenderGraphic"/>. Art that follows several joints or mounts at once, or that the pose deforms, is
/// <see cref="Posed"/> in its place.
/// </summary>
public sealed record Attachment(string Name, RenderGraphic Visual, MountId Mount = MountId.None, float Layer = 0)
{
    /// <summary>Artwork that needs the whole pose, drawn in place of <see cref="Visual"/>.</summary>
    public PosedGraphic? Posed { get; init; }

    /// <summary>
    /// Placement in the mount's local axes, shared by the artwork and <see cref="Colliders"/>. A skin takes it at each corner,
    /// in that corner's mount; a limb takes only its offset, in each joint's axes.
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

    /// <summary>The state that hides whatever follows a slot.</summary>
    public const string Hidden = "";

    /// <summary>
    /// The pose's state slot this attachment follows: see <see cref="CharacterPose.SetAttachmentState"/>. The slot's state
    /// reaches <see cref="Visual"/>, and <see cref="Hidden"/> stops the attachment being drawn. One with no slot is always drawn.
    /// </summary>
    public string? StateSlot { get; init; }

    /// <summary>When set, the attachment is drawn only while its slot is in this state, and is hidden when the slot has none.</summary>
    public string? ShownOnlyIn { get; init; }

    public bool HasVertexEffects => Posed?.HasVertexEffects ?? Visual.HasVertexEffects;

    /// <summary>Whether the attachment is drawn while its slot is in <paramref name="state"/>, null being no state at all. This is the one place that decides.</summary>
    public bool ShownIn(string? state) => StateSlot is null || (ShownOnlyIn is { } only ? state == only : state != Hidden);

    /// <summary>Whether this attachment follows <paramref name="slot"/> and <paramref name="state"/> means something to it.</summary>
    public bool Knows(string slot, string state) =>
        StateSlot == slot && (state == Hidden || (ShownOnlyIn is { } only ? state == only : Visual.HasState(state)));

    /// <summary>Applies an additional mount-local similarity transform after <see cref="LocalTransform"/>.</summary>
    public Attachment Transformed(Similarity2D transform) =>
        transform == Similarity2D.Identity ? this : this with { LocalTransform = LocalTransform.Then(transform) };

    public Attachment WithLayerOffset(float delta) =>
        delta == 0 ? this : this with { Layer = Layer + delta };

    public Attachment MapStyle(Func<RenderMaterial2D, RenderMaterial2D> mapMaterial, Func<RenderEffect2D, RenderEffect2D>? mapEffect = null) =>
        this with { Visual = Visual.MapStyle(mapMaterial, mapEffect), Posed = Posed?.MapStyle(mapMaterial, mapEffect) };

    /// <summary>
    /// Re-indexes this attachment for a grafted skeleton at <paramref name="scale"/>; returns null when any required joint or mount is absent.
    /// </summary>
    public Attachment? Renumbered(SkeletonMap2D map, float scale = 1)
    {
        Ensure.Positive(scale);
        // The scale goes in exactly one place. On a mount the placement takes it, for the artwork and the colliders alike.
        // With no mount the posed artwork takes it, and the placement keeps its size and has only its offset scaled.
        var mounted = Mount != MountId.None;
        var posed = Posed?.Renumbered(map, mounted ? 1 : scale);
        if ((Posed is not null && posed is null) || (mounted && map[Mount] == MountId.None)) return null;
        return this with
        {
            Mount = mounted ? map[Mount] : Mount,
            Posed = posed,
            LocalTransform = scale == 1 ? LocalTransform
                : mounted ? LocalTransform.Then(Similarity2D.FromScale(scale))
                : LocalTransform.WithTranslation(LocalTransform.Translation * scale)
        };
    }

    public static ImmutableArray<Attachment> Renumbered(ImmutableArray<Attachment> pieces, SkeletonMap2D map, float scale = 1) =>
        [.. pieces.Select(p => p.Renumbered(map, scale)).OfType<Attachment>()];

    public Frame2D Place(Frame2D mountFrame) => RenderGraphic.Place(mountFrame, LocalTransform);
    public Frame3D Place(Frame3D mountFrame) => RenderGraphic.Place(mountFrame, LocalTransform);

    /// <summary>Appends where the artwork reaches at rest, in skeleton space, so a character's height can be measured.</summary>
    public void TraceRest(Skeleton2D skeleton, ReadOnlySpan<RigidTransform2D> restWorld, List<Vector2f> points)
    {
        if (Posed is { } posed) posed.TraceRest(skeleton, restWorld, points, LocalTransform);
        else Visual.TraceOutline(Place(skeleton.Mounts[(int)Mount].World(restWorld).ToFrame()), points);
    }

    // --- Convenience factories ---

    /// <summary>Mounts any standalone <see cref="RenderGraphic"/> onto <paramref name="mount"/>.</summary>
    public static Attachment Graphic(string name, MountId mount, RenderGraphic graphic, float layer = 0, string? stateSlot = null, ImmutableArray<PartCollider> colliders = default) =>
        new(name, graphic, mount, layer) { StateSlot = stateSlot, Colliders = colliders.IsDefault ? [] : colliders };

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
        new(name, RenderGraphic.Shape(shape, material, 0, thickness, effects, name), mount, layer)
        {
            Colliders = collision.IsEmpty ? [] : [PartCollider.Of(name, collision, shape, group: collisionGroup)]
        };

    /// <summary>Mounts a 3D solid (optionally deformed by pose) onto <paramref name="mount"/>.</summary>
    public static Attachment Solid(string name, MountId mount, IndexedMesh3D solid, RenderMaterial2D material, float layer = 0, SolidPoseDeform? deform = null, PartCollider? collider = null) =>
        new(name, deform is null ? RenderGraphic.Solid(solid, material, 0, name) : RenderGraphic.Empty, mount, layer)
        {
            Posed = deform is null ? null : PosedGraphic.DeformSolid(solid, material, deform),
            Colliders = collider is { } c ? [c] : []
        };

    /// <summary>Binds a smooth multi-joint limb stroke onto the skeleton.</summary>
    public static Attachment Limb(string name, ImmutableArray<JointId> joints, RenderMaterial2D material, float layer = 0, float softness = 1, int sections = 20) =>
        new(name, RenderGraphic.Empty, Layer: layer) { Posed = PosedGraphic.Limb(joints, material, softness, sections) };

    /// <summary>Binds a multi-mount stretched polygon skin (such as a wing) onto the skeleton.</summary>
    public static Attachment Skin(string name, SimplePolygon2D outline, ImmutableArray<SkinCorner> corners, RenderMaterial2D material, float layer = 0, ImmutableArray<RenderEffect2D> effects = default) =>
        new(name, RenderGraphic.Empty, Layer: layer) { Posed = PosedGraphic.Skin(outline, corners, material, effects) };
}
