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
/// Additional or offset functional collider on a <see cref="CharacterPart"/>. When <see cref="Piece"/> names one of the
/// part's pieces, it reuses that piece's exact <see cref="PartPiece.CollisionShape"/>; when both <see cref="Piece"/> and
/// <see cref="Shape"/> are omitted, it uses the part's local geometry bounds.
/// </summary>
public readonly record struct PartCollider(string Name, CollisionMask Collision, Shape2D? Shape = null, Vector2f Offset = default, string? Piece = null) : IValidatable
{
    public static PartCollider FromPiece(string name, CollisionMask collision, string piece, Vector2f offset = default) =>
        new(name, collision, Offset: offset, Piece: piece);
    public static PartCollider ImplicitBounds(string name, CollisionMask collision, Vector2f offset = default) => new(name, collision, null, offset);

    public void Validate()
    {
        Ensure.NotNullOrWhiteSpace(Name);
        Ensure.ThrowIf(Collision.IsEmpty, $"Part collider '{Name}' requires at least one collision bit.");
        Shape?.Validate();
        Ensure.Finite(Offset);
        if (Piece is not null) Ensure.NotNullOrWhiteSpace(Piece);
    }
}

/// <summary>A resolved mount-local collision shape, offset, and lane-0 collision bits ready to bind onto a skeleton mount.</summary>
public readonly record struct ResolvedPartCollider(string Name, CollisionMask Collision, Shape2D Shape, Vector2f Offset);

/// <summary>
/// One mount-independent piece of a <see cref="CharacterPart"/>, authored in the mount's local axes. Tagging
/// <see cref="Collision"/> reuses the piece's own geometry directly for attack, guard, hurt, or trigger collision without
/// duplicating shapes.
/// </summary>
public abstract record PartPiece(string Name, RenderMaterial2D Material, float Layer) : IValidatable
{
    /// <summary>Lane-0 collision role bits carried by this piece's own geometry (<see cref="CollisionMask.None"/> when purely visual).</summary>
    public CollisionMask Collision { get; init; }
    /// <summary>Optional logical group name carried onto bound attachments.</summary>
    public string? CollisionGroup { get; init; }

    public abstract MountedAttachment Bind(MountId mount, float layerOffset = 0, Similarity2D? localTransform = null);
    public abstract Rect2f LocalBounds();
    public abstract Shape2D CollisionShape();

    public virtual void Validate()
    {
        Ensure.NotNullOrWhiteSpace(Name);
        Ensure.NotNull(Material);
        Material.Validate();
        Ensure.Finite(Layer);
    }
}

/// <summary>A 2D shape piece in mount-local axes, optionally extruded by <see cref="Thickness"/> into a 3D solid.</summary>
public sealed record PartShape(string Name, Shape2D Shape, RenderMaterial2D Material, float Layer = 0) : PartPiece(Name, Material, Layer)
{
    private IndexedMesh3D? _extruded;
    private Shape2D? _collisionShape;

    public float Thickness { get; init; }
    /// <summary>Ordered effects on this flat surface, shared by every binding of the part.</summary>
    public ImmutableArray<RenderEffect2D> Effects { get; init; } = [];

    /// <summary>The shared extruded mesh when <see cref="Thickness"/> is positive, or null when flat.</summary>
    public IndexedMesh3D? ExtrudedSolid => Thickness > 0 ? _extruded ??= MeshGenerators3D.Extrude(Shape, Thickness) : null;

    public override MountedShape Bind(MountId mount, float layerOffset = 0, Similarity2D? localTransform = null) =>
        new(Name, mount, Shape, Material, Layer + layerOffset)
        {
            LocalTransform = localTransform ?? Similarity2D.Identity,
            Thickness = Thickness,
            Effects = Effects,
            ExtrudedSolid = ExtrudedSolid,
            Collision = Collision,
            CollisionGroup = CollisionGroup,
        };

    public override Rect2f LocalBounds() => ShapeBounds2D.Calculate(Shape);

    /// <summary>Reuses convex shapes directly and decomposes concave polygons into their exact triangle mesh.</summary>
    public override Shape2D CollisionShape() => _collisionShape ??= ToCollisionShape(Shape, LocalBounds());

    internal static Shape2D ToCollisionShape(Shape2D shape, Rect2f bounds) => shape switch
    {
        ConvexShape2D or CompositeShape2D => shape,
        SimplePolygon2D { Mesh.TriangleCount: 1 } single => SingleTriangle(single.Mesh),
        SimplePolygon2D polygon => polygon.Mesh.ToCompositeShape(),
        _ => BoundsRectangle(bounds)
    };

    private static Triangle2D SingleTriangle(TriangleMesh2D mesh)
    {
        var (a, b, c) = mesh.TriangleAt(0);
        return Triangle2D.Create(a, b, c);
    }

    internal static Rectangle2D BoundsRectangle(Rect2f bounds) =>
        Rectangle2D.FromSize(MathF.Max(bounds.Size.X, .05f), MathF.Max(bounds.Size.Y, .05f), bounds.Center);

    public override void Validate()
    {
        base.Validate();
        Ensure.NotNull(Shape);
        Shape.Validate();
        Ensure.NonNegative(Thickness, nameof(Thickness));
        Ensure.ThrowIf(Thickness > 0 && !Effects.IsDefaultOrEmpty, "Render effects require a flat surface.");
        foreach (var effect in Effects.AsSpan()) Ensure.RequireNotNull(effect).Validate();
    }
}

/// <summary>A stroked path of straight segments in mount-local axes.</summary>
public sealed record PartPath(string Name, ImmutableArray<Vector2f> Points, RenderMaterial2D Material, float Layer = 0) : PartPiece(Name, Material, Layer)
{
    public override MountedPath Bind(MountId mount, float layerOffset = 0, Similarity2D? localTransform = null) =>
        new(Name, mount, Points, Material, Layer + layerOffset)
        {
            LocalTransform = localTransform ?? Similarity2D.Identity,
            Collision = Collision,
            CollisionGroup = CollisionGroup,
        };

    public override Rect2f LocalBounds() =>
        Rect2f.FromPoints(Points.AsSpan(), (Material.StrokeWidth ?? 0f) * .5f);

    public override Shape2D CollisionShape() => ToCollisionShape(Points, Material);

    internal static Shape2D ToCollisionShape(ImmutableArray<Vector2f> points, RenderMaterial2D material)
    {
        var radius = MathF.Max((material.StrokeWidth ?? .02f) * .5f, .01f);
        if (points.Length == 2) return Capsule2.Create(points[0], points[1], radius);
        return CompositeShape2D.Create(Enumerable.Range(0, points.Length - 1)
            .Select(i => (ConvexShape2D)Capsule2.Create(points[i], points[i + 1], radius)));
    }

    public override void Validate()
    {
        base.Validate();
        Ensure.ThrowIf(Points.IsDefault || Points.Length < 2, $"Part path '{Name}' needs at least two points.");
    }
}

/// <summary>A bespoke 3D solid piece in mount-local axes for shapes that are not simple 2D extrusions.</summary>
public sealed record PartSolid(string Name, IndexedMesh3D Solid, RenderMaterial2D Material, float Layer = 0) : PartPiece(Name, Material, Layer)
{
    private Shape2D? _collisionShape;

    /// <summary>Optional exact 2D silhouette for collision (such as a spearhead's <see cref="Triangle2D"/>).</summary>
    public Shape2D? Silhouette { get; init; }

    public override MountedSolid Bind(MountId mount, float layerOffset = 0, Similarity2D? localTransform = null) =>
        new(Name, mount, Solid, Material, Layer + layerOffset)
        {
            LocalTransform = localTransform ?? Similarity2D.Identity,
            Collision = Collision,
            CollisionGroup = CollisionGroup,
            Silhouette = Silhouette,
        };

    public override Rect2f LocalBounds() =>
        Rect2f.FromProjectedXY(Solid.Vertices);

    public override Shape2D CollisionShape() => _collisionShape ??= Silhouette is { } silhouette
        ? PartShape.ToCollisionShape(silhouette, LocalBounds())
        : PartShape.BoundsRectangle(LocalBounds());

    public override void Validate()
    {
        base.Validate();
        Ensure.NotNull(Solid);
        Solid.Validate();
        Silhouette?.Validate();
    }
}

/// <summary>
/// A reusable prop or wardrobe asset in mount-local coordinates, independent of any skeleton mount index. Characters and
/// inventory screens bind its visual pieces and geometry-derived colliders to whichever mount holds or wears it.
/// </summary>
public sealed record CharacterPart(string Name, ImmutableArray<PartPiece> Pieces) : IValidatable
{
    private Rect2f? _bounds;

    /// <summary>Optional weapon reach tip in mount-local coordinates.</summary>
    public Vector2f? Tip { get; init; }
    /// <summary>Optional projectile launch point in mount-local coordinates.</summary>
    public Vector2f? LaunchPoint { get; init; }
    /// <summary>Additional or secondary-role colliders (beyond pieces tagged directly with <see cref="PartPiece.Collider"/>).</summary>
    public ImmutableArray<PartCollider> Colliders { get; init; } = [];

    /// <summary>Mount-local bounding box enclosing all pieces of this part.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rect2f Bounds() => _bounds ??= CalculateBounds();

    private Rect2f CalculateBounds()
    {
        var bounds = Pieces[0].LocalBounds();
        for (var i = 1; i < Pieces.Length; i++)
        {
            bounds = Rect2f.UnionUnchecked(bounds, Pieces[i].LocalBounds());
        }
        return bounds.Validated();
    }

    /// <summary>Explicit <see cref="Tip"/> when given, otherwise the forward-most (+X) point of the part's geometry bounds.</summary>
    public Vector2f EffectiveTip => Tip ?? Bounds().CenterRight;

    /// <summary>Every functional collider on this part: pieces tagged with <see cref="PartPiece.Collision"/> followed by <see cref="Colliders"/>.</summary>
    public ImmutableArray<ResolvedPartCollider> EffectiveColliders()
    {
        var builder = ImmutableArray.CreateBuilder<ResolvedPartCollider>();
        foreach (var piece in Pieces)
        {
            if (!piece.Collision.IsEmpty)
            {
                builder.Add(new(piece.Name, piece.Collision, piece.CollisionShape(), Vector2f.Zero));
            }
        }
        foreach (var entry in Colliders)
        {
            var (shape, offset) = ResolveCollider(entry);
            builder.Add(new(entry.Name, entry.Collision, shape, offset));
        }
        return builder.ToImmutable();
    }

    public (Shape2D Shape, Vector2f Offset) ResolveCollider(PartCollider collider)
    {
        if (collider.Piece is { } pieceName)
        {
            var piece = Pieces.FirstOrDefault(p => string.Equals(p.Name, pieceName, StringComparison.Ordinal))
                ?? throw new InvalidDataException($"Part '{Name}' has no piece '{pieceName}' for collider '{collider.Name}'.");
            return (piece.CollisionShape(), collider.Offset);
        }
        if (collider.Shape is { } explicitShape) return (explicitShape, collider.Offset);
        var b = Bounds();
        return (Rectangle2D.FromSize(MathF.Max(b.Size.X, .05f), MathF.Max(b.Size.Y, .05f)), b.Center + collider.Offset);
    }

    public ImmutableArray<Attachment> Bind(MountId mount, float layerOffset = 0, Similarity2D? localTransform = null)
    {
        Ensure.NonNegative((int)mount);
        var bound = ImmutableArray.CreateBuilder<Attachment>(Pieces.Length);
        foreach (var piece in Pieces)
        {
            bound.Add(piece.Bind(mount, layerOffset, localTransform));
        }
        return bound.MoveToImmutable();
    }

    public Worn Wear(MountId mount, string? slot = null, float layerOffset = 0, Similarity2D? localTransform = null)
    {
        var transform = localTransform ?? Similarity2D.Identity;
        var extra = ImmutableArray<ResolvedPartCollider>.Empty;
        if (!Colliders.IsDefaultOrEmpty)
        {
            var linear = transform.WithTranslation(Vector2f.Zero);
            var builder = ImmutableArray.CreateBuilder<ResolvedPartCollider>(Colliders.Length);
            foreach (var entry in Colliders)
            {
                var (shape, offset) = ResolveCollider(entry);
                var transformedShape = linear == Similarity2D.Identity ? shape : shape.Transform(linear);
                builder.Add(new(entry.Name, entry.Collision, transformedShape, transform.TransformPoint(offset)));
            }
            extra = builder.MoveToImmutable();
        }
        return new(slot ?? Name, mount, Bind(mount, layerOffset, transform), LaunchPoint is { } p ? transform.TransformPoint(p) : null)
        {
            LaunchDirection = transform.XAxis / transform.Scale,
            ExtraColliders = extra,
        };
    }

    public ImmutableArray<Attachment> Bind(Skeleton2D skeleton, string mountName, float layerOffset = 0, Similarity2D? localTransform = null)
    {
        Ensure.NotNull(skeleton);
        return Bind(skeleton.MountIndex(mountName), layerOffset, localTransform);
    }

    public Worn Wear(Skeleton2D skeleton, string mountName, string? slot = null, float layerOffset = 0, Similarity2D? localTransform = null)
    {
        Ensure.NotNull(skeleton);
        return Wear(skeleton.MountIndex(mountName), slot, layerOffset, localTransform);
    }

    public void Validate()
    {
        Ensure.NotNullOrWhiteSpace(Name);
        Ensure.ThrowIf(Pieces.IsDefaultOrEmpty, $"Character part '{Name}' needs at least one piece.");
        foreach (var piece in Pieces)
        {
            Ensure.NotNull(piece);
            piece.Validate();
        }
        foreach (var collider in Colliders)
        {
            collider.Validate();
            _ = ResolveCollider(collider);
        }
        if (Tip is { } tip) Ensure.Finite(tip);
        if (LaunchPoint is { } launchPoint) Ensure.Finite(launchPoint);
    }
}
