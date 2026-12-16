using App2d.Core.Collision;
using App2d.Core.Geometry;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Construction;
using App2d.Core.Geometry.Meshes;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Core.Validation;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace App2d.Core.Characters.Attachments;

/// <summary>
/// A 2D functional collider in a part's or mount's local axes, carrying its lane-0 combat/trigger role bits and optional hit group.
/// </summary>
public readonly record struct PartCollider(
    string Name,
    CollisionMask Collision,
    Shape2D Shape,
    Vector2f Offset = default,
    string? Group = null) : IValidatable
{
    /// <summary>Creates a collider from any 2D shape, decomposing concave polygons into their exact triangle mesh.</summary>
    public static PartCollider Of(string name, CollisionMask collision, Shape2D shape, Vector2f offset = default, string? group = null)
    {
        Ensure.NotNull(shape);
        return new(name, collision, ToCollisionShape(shape), offset, group);
    }

    public static PartCollider Capsule(string name, CollisionMask collision, Vector2f start, Vector2f end, float radius, string? group = null) =>
        new(name, collision, Capsule2.Create(start, end, MathF.Max(radius, .01f)), default, group);

    public static Shape2D ToCollisionShape(Shape2D shape) => shape switch
    {
        ConvexShape2D or CompositeShape2D => shape,
        SimplePolygon2D { Mesh.TriangleCount: 1 } single => SingleTriangle(single.Mesh),
        SimplePolygon2D polygon => polygon.Mesh.ToCompositeShape(),
        _ => BoundsRectangle(ShapeBounds2D.Calculate(shape))
    };

    private static Triangle2D SingleTriangle(TriangleMesh2D mesh)
    {
        var (a, b, c) = mesh.TriangleAt(0);
        return Triangle2D.Create(a, b, c);
    }

    internal static Rectangle2D BoundsRectangle(Rect2f bounds) =>
        Rectangle2D.FromSize(MathF.Max(bounds.Size.X, .05f), MathF.Max(bounds.Size.Y, .05f), bounds.Center);

    public void Validate()
    {
        Ensure.NotNullOrWhiteSpace(Name);
        Ensure.ThrowIf(Collision.IsEmpty, $"Part collider '{Name}' requires at least one collision bit.");
        Ensure.NotNull(Shape);
        Shape.Validate();
        Ensure.Finite(Offset);
        if (Group is not null) Ensure.NotNullOrWhiteSpace(Group);
    }
}

/// <summary>
/// A reusable prop, weapon, or wardrobe asset in local coordinates, independent of any skeleton. Holds its self-contained
/// <see cref="RenderGraphic"/> visual, 2D functional <see cref="Colliders"/>, and named local anchor/spawn points.
/// </summary>
public sealed record CharacterPart(string Name, RenderGraphic Visual) : IValidatable
{
    private Rect2f? _bounds;

    public CharacterPart(string name) : this(name, RenderGraphic.Empty) { }

    /// <summary>2D functional colliders in this part's local axes.</summary>
    public ImmutableArray<PartCollider> Colliders { get; init; } = [];
    /// <summary>Named local anchor points (for trails, sockets, or gameplay queries).</summary>
    public ImmutableDictionary<string, Vector2f> Points { get; init; } = ImmutableDictionary<string, Vector2f>.Empty;

    /// <summary>Optional weapon reach tip in local coordinates.</summary>
    public Vector2f? Tip { get; init; }
    /// <summary>Optional weapon guard / base point in local coordinates (such as where a blade trail starts).</summary>
    public Vector2f? Guard { get; init; }
    /// <summary>Optional projectile spawn point in local coordinates.</summary>
    public Vector2f? LaunchPoint { get; init; }
    /// <summary>Forward aim direction at <see cref="LaunchPoint"/> in local coordinates.</summary>
    public Vector2f LaunchDirection { get; init; } = Vector2f.UnitX;

    /// <summary>Builds a single-shape part that optionally reuses the exact same 2D shape for both rendering and collision.</summary>
    public static CharacterPart FromShape(
        string name,
        Shape2D shape,
        RenderMaterial2D material,
        float layer = 0,
        float thickness = 0,
        ImmutableArray<RenderEffect2D> effects = default,
        CollisionMask collision = default,
        string? collisionGroup = null) =>
        new(name, RenderGraphic.Shape(shape, material, layer, thickness, effects, name))
        {
            Colliders = collision.IsEmpty ? [] : [PartCollider.Of(name, collision, shape, group: collisionGroup)]
        };

    /// <summary>Local 2D bounding box enclosing this part's visual (or its colliders when purely invisible).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rect2f Bounds() => _bounds ??= CalculateBounds();

    private Rect2f CalculateBounds()
    {
        if (Visual.Bounds.IsFinite) return Visual.Bounds;
        if (!Colliders.IsDefaultOrEmpty)
        {
            static Rect2f OffsetBounds(PartCollider c)
            {
                var b = ShapeBounds2D.Calculate(c.Shape);
                return Rect2f.Create(b.Min + c.Offset, b.Max + c.Offset);
            }
            var acc = OffsetBounds(Colliders[0]);
            for (var i = 1; i < Colliders.Length; i++)
                acc = Rect2f.UnionUnchecked(acc, OffsetBounds(Colliders[i]));
            return acc.Validated();
        }
        return Rect2f.Create(new(-.025f, -.025f), new(.025f, .025f));
    }

    /// <summary>Explicit <see cref="Tip"/> when given, otherwise named point "tip", otherwise the forward-most (+X) point of bounds.</summary>
    public Vector2f EffectiveTip => Tip ?? (Points.TryGetValue("tip", out var p) ? p : Bounds().CenterRight);

    /// <summary>Explicit <see cref="Guard"/> when given, otherwise named point "guard", otherwise the local origin.</summary>
    public Vector2f EffectiveGuard => Guard ?? (Points.TryGetValue("guard", out var p) ? p : Vector2f.Zero);

    public bool TryGetPoint(string name, out Vector2f localPoint)
    {
        if (Points.TryGetValue(name, out localPoint)) return true;
        if (string.Equals(name, "tip", StringComparison.OrdinalIgnoreCase))
        {
            localPoint = EffectiveTip;
            return true;
        }
        if (string.Equals(name, "guard", StringComparison.OrdinalIgnoreCase))
        {
            localPoint = EffectiveGuard;
            return true;
        }
        if (string.Equals(name, "launch", StringComparison.OrdinalIgnoreCase) && LaunchPoint is { } launch)
        {
            localPoint = launch;
            return true;
        }
        localPoint = default;
        return false;
    }

    /// <summary>Transforms a local point on this part into character-model 3D space (including mount 3D rotation).</summary>
    public static Vector3f ModelPoint3D(Vector2f localPoint, CharacterPose pose, MountId mount, Similarity2D? localTransform = null)
    {
        var placed = localTransform is { } t ? t.TransformPoint(localPoint) : localPoint;
        return pose.MountFrame(mount).TransformPoint(new(placed, 0));
    }

    /// <summary>Transforms a local point on this part into 2D world space.</summary>
    public static Vector2f WorldPoint(Vector2f localPoint, CharacterPose pose, MountId mount, Similarity2D? localTransform = null) =>
        pose.Place(ModelPoint3D(localPoint, pose, mount, localTransform).XY);

    /// <summary>Binds this part onto <paramref name="mount"/> as a single character attachment.</summary>
    public Attachment Bind(
        MountId mount,
        float layerOffset = 0,
        Similarity2D? localTransform = null,
        string? name = null,
        string? stateSlot = null)
    {
        Ensure.NonNegative((int)mount);
        return new(name ?? Name, PosedGraphic.Mount(mount, Visual, stateSlot: stateSlot), mount, layerOffset)
        {
            LocalTransform = localTransform ?? Similarity2D.Identity,
            Colliders = Colliders
        };
    }

    public Worn Wear(
        MountId mount,
        string? slot = null,
        float layerOffset = 0,
        Similarity2D? localTransform = null,
        string? stateSlot = null)
    {
        var transform = localTransform ?? Similarity2D.Identity;
        var slotName = slot ?? Name;
        var bound = Bind(mount, layerOffset, transform, slotName, stateSlot);
        return new(slotName, mount, [bound], LaunchPoint is { } p ? transform.TransformPoint(p) : null)
        {
            LaunchDirection = transform.XAxis / transform.Scale
        };
    }

    public Attachment Bind(
        Skeleton2D skeleton,
        string mountName,
        float layerOffset = 0,
        Similarity2D? localTransform = null,
        string? name = null,
        string? stateSlot = null)
    {
        Ensure.NotNull(skeleton);
        return Bind(skeleton.MountIndex(mountName), layerOffset, localTransform, name, stateSlot);
    }

    public Worn Wear(
        Skeleton2D skeleton,
        string mountName,
        string? slot = null,
        float layerOffset = 0,
        Similarity2D? localTransform = null,
        string? stateSlot = null)
    {
        Ensure.NotNull(skeleton);
        return Wear(skeleton.MountIndex(mountName), slot, layerOffset, localTransform, stateSlot);
    }

    public void Validate()
    {
        Ensure.NotNullOrWhiteSpace(Name);
        Ensure.NotNull(Visual);
        Ensure.ThrowIf(Visual.IsEmpty && Colliders.IsDefaultOrEmpty, $"Character part '{Name}' needs a visual or at least one collider.");
        Visual.Validate();
        foreach (var collider in Colliders) collider.Validate();
        foreach (var (key, point) in Points)
        {
            Ensure.NotNullOrWhiteSpace(key);
            Ensure.Finite(point);
        }
        if (Tip is { } tip) Ensure.Finite(tip);
        if (Guard is { } guard) Ensure.Finite(guard);
        if (LaunchPoint is { } launchPoint) Ensure.Finite(launchPoint);
        Ensure.NonZero(LaunchDirection);
    }
}
