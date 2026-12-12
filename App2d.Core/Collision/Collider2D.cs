using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Contacts;
using App2d.Core.Geometry.Intersection.Raycast;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;

namespace App2d.Core.Collision;

public sealed class Collider2D
{
    private Similarity2D _pose;
    private Rect2f _worldBounds;
    private bool _worldBoundsDirty = true;
    private ColliderMobility2D _mobility;
    private bool _isEnabled = true;

    internal Collider2D(CollisionSystem2D system, int id, Shape2D shape, Similarity2D pose, ColliderMobility2D mobility)
    {
        pose.Validate();
        System = system;
        Id = id;
        Shape = Ensure.RequireNotNull(shape);
        LocalBounds = ShapeBounds2D.Calculate(Shape);
        _pose = pose;
        _mobility = mobility;
    }

    internal CollisionSystem2D System { get; }
    /// <summary>Its number in the broad phase its mobility puts it in, or -1 while it is in none (disabled, or not yet synchronized).</summary>
    internal int Proxy { get; set; } = -1;
    /// <summary>Whether the system already has it down to bring its broad phase up to date.</summary>
    internal bool IsSyncPending { get; set; }
    internal bool IsDetached { get; private set; }
    public int Id { get; }
    public Shape2D Shape { get; }
    /// <summary>Calculated once when the immutable shape is attached; independent of this collider's pose.</summary>
    public Rect2f LocalBounds { get; }

    public Similarity2D Pose
    {
        get => _pose;
        set
        {
            value.Validate();
            SetPose(value);
        }
    }

    public Vector2f Position
    {
        get => _pose.Translation;
        set
        {
            var translation = value;
            Ensure.Finite(translation);
            _pose.ValidateInvariant();
            SetPose(_pose.WithTranslationUnchecked(translation));
        }
    }

    private void SetPose(Similarity2D pose)
    {
        if (_pose == pose)
        {
            return;
        }

        _pose = pose;
        _worldBoundsDirty = true;
        if (!IsDetached)
        {
            System.OnChanged(this);
        }
    }

    /// <summary>Rotation in radians.</summary>
    public float Rotation
    {
        get => _pose.Rotation;
        set => Pose = _pose.WithRotation(value);
    }

    /// <summary>The positive uniform scale of the pose.</summary>
    public float Scale
    {
        get => _pose.Scale;
        set => Pose = _pose.WithScale(value);
    }

    /// <summary>Whether the pose flips handedness across the local Y axis.</summary>
    public bool IsMirrored
    {
        get => _pose.IsMirrored;
        set => Pose = _pose.WithMirrored(value);
    }

    public Rect2f WorldBounds
    {
        get
        {
            if (!_worldBoundsDirty)
            {
                return _worldBounds;
            }

            _pose.ValidateInvariant();
            _worldBounds = ShapeBounds2D.CalculateTransformedCore(Shape, _pose, LocalBounds);
            _worldBoundsDirty = false;
            return _worldBounds;
        }
    }

    public ColliderMobility2D Mobility
    {
        get => _mobility;
        set
        {
            if (_mobility == value)
            {
                return;
            }

            var previous = _mobility;
            _mobility = value;
            System.OnMobilityChanged(this, previous);
        }
    }
    /// <summary>A disabled collider is in no broad phase: no query and no contact pass finds it.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
            {
                return;
            }

            _isEnabled = value;
            System.OnChanged(this);
        }
    }
    public bool IsSensor { get; set; }
    /// <summary>The layers this collider belongs to.</summary>
    public CollisionMask CollisionLayer { get; set; } = CollisionMask.DefaultLayer;
    /// <summary>The layers this collider accepts for contact.</summary>
    public CollisionMask CollisionMask { get; set; } = CollisionMask.All;
    /// <summary>Owning gameplay entity, or None for unowned terrain/geometry.</summary>
    public EntityId2D EntityId { get; set; }
    public object? UserData { get; set; }

    public bool CanCollideWith(Collider2D other) =>
        IsEnabled && other.IsEnabled &&
        CollisionMask.Overlaps(other.CollisionLayer) &&
        other.CollisionMask.Overlaps(CollisionLayer);

    public bool ContainsWorldPoint(Vector2f worldPoint) =>
        Shape.ContainsPoint(_pose.InverseTransformPoint(worldPoint));

    /// <summary>Finds the deepest penetrating contact with another collider, ignoring layers and enabled state.</summary>
    public bool TryGetContact(Collider2D other, out CollisionContact2D contact) =>
        ShapeContact2D.TryGetContact(Shape, _pose, Ensure.RequireNotNull(other).Shape, other._pose, out contact);

    public bool TryRaycast(Ray2D ray, float maxDistance, out RayHit2D hit) =>
        ShapeRaycast2D.TryIntersect(ray, Shape, _pose, maxDistance, out hit, WorldBounds);

    internal void Detach() => IsDetached = true;
}
