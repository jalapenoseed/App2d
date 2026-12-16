using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Geometry.Transforms;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using System.Collections.Immutable;

namespace App2d.Cast;

/// <summary>What a hit that lands does: its damage, the sound it makes and whether it cuts like a sword.</summary>
public sealed record Strike(int Damage = 1, string? Sound = null, bool Sword = false);

/// <summary>
/// A convex or composite 2D shape that follows a character. It sits in one of three places: fixed to the character (no joint, no mount),
/// upright on a joint, or on a mount, turning with it. <see cref="Offset"/> is in the axes of whichever it is on. A mount
/// turned out of the plane carries its collider flattened into the plane: play stays 2D.
/// </summary>
public sealed record CharacterCollider(string Name, CollisionMask Collision, Shape2D Shape, JointId Joint = JointId.None, MountId Mount = MountId.None, Vector2f Offset = default)
{
    /// <summary>Optional logical slot or group name (e.g. a worn item's slot or a multi-piece natural weapon like "horns").</summary>
    public string? Group { get; init; }

    public bool Matches(string target) =>
        string.Equals(Name, target, StringComparison.Ordinal) ||
        (Group is not null && string.Equals(Group, target, StringComparison.Ordinal));

    /// <summary>Fixed to the character: feet at the origin, +X the way it faces.</summary>
    public static CharacterCollider OnBody(string name, CollisionMask collision, Shape2D shape, Vector2f offset = default) => new(name, collision, shape, Offset: offset);
    /// <summary>Follows a joint without turning.</summary>
    public static CharacterCollider OnJoint(string name, CollisionMask collision, Shape2D shape, JointId joint, Vector2f offset = default) => new(name, collision, shape, Joint: joint, Offset: offset);
    /// <summary>Follows a mount and turns with it; <paramref name="point"/> is a point on what the mount holds, such as a club's head.</summary>
    public static CharacterCollider OnMount(string name, CollisionMask collision, Shape2D shape, MountId mount, Vector2f point = default, string? group = null) =>
        new(name, collision, shape, Mount: mount, Offset: point) { Group = group };

    public static CharacterCollider OnMount(PartCollider part, MountId mount, string? group = null) =>
        OnMount(part.Name, part.Collision, part.Shape, mount, part.Offset, group ?? part.Group);

    /// <summary>Appends every functional collider carried by <paramref name="attachment"/> onto <paramref name="into"/>.</summary>
    public static void AppendFromAttachment(ImmutableArray<CharacterCollider>.Builder into, Attachment attachment, string? defaultGroup = null)
    {
        if (attachment.Colliders.IsDefaultOrEmpty || attachment.Mount == MountId.None) return;
        var transform = attachment.LocalTransform;
        var linear = transform.WithTranslation(Vector2f.Zero);
        foreach (var item in attachment.Colliders)
        {
            var shape = linear == Similarity2D.Identity ? item.Shape : item.Shape.Transform(linear);
            into.Add(OnMount(item.Name, item.Collision, shape, attachment.Mount, transform.TransformPoint(item.Offset), item.Group ?? defaultGroup));
        }
    }

    /// <summary>Binds every functional collider carried by <paramref name="part"/> onto <paramref name="mount"/>.</summary>
    public static ImmutableArray<CharacterCollider> FromPart(CharacterPart part, MountId mount, Similarity2D? localTransform = null, string? group = null)
    {
        Ensure.NotNull(part);
        if (part.Colliders.IsDefaultOrEmpty) return [];
        var transform = localTransform ?? Similarity2D.Identity;
        transform.Validate();
        var linear = transform.WithTranslation(Vector2f.Zero);
        var result = ImmutableArray.CreateBuilder<CharacterCollider>(part.Colliders.Length);
        foreach (var item in part.Colliders)
        {
            var shape = linear == Similarity2D.Identity ? item.Shape : item.Shape.Transform(linear);
            result.Add(OnMount(item.Name, item.Collision, shape, mount, transform.TransformPoint(item.Offset), group ?? item.Group ?? part.Name));
        }
        return result.MoveToImmutable();
    }

    public static ImmutableArray<CharacterCollider> FromPart(CharacterPart part, MountId mount, float scale, string? group = null) =>
        FromPart(part, mount, Similarity2D.FromScale(Ensure.Positive(scale)), group);

    /// <summary>Where the shape is in the world for a pose, with every length multiplied by <paramref name="scale"/>.</summary>
    public Similarity2D Place(CharacterPose pose, float scale = 1, bool? bodyMirror = null)
    {
        Similarity2D local;
        if (Mount == MountId.None)
        {
            var at = Joint == JointId.None ? Offset : pose.World[(int)Joint].Translation + Offset;
            local = Similarity2D.FromTranslation(at);
        }
        else
        {
            var frame = pose.MountFrame(Mount);
            var flat = frame.XAxis.XY;
            var axis = flat.LengthSquared() > 1e-8f ? Vector2f.Normalize(flat) : Vector2f.UnitX;
            var up = frame.YAxis.XY;
            var flipped = axis.X * up.Y < axis.Y * up.X;
            var origin = frame.TransformPoint(new(Offset, 0)).XY;
            local = Similarity2D.FromAxis(origin, axis, mirror: flipped);
        }
        var root = pose.Transform;
        if (Joint == JointId.None && Mount == MountId.None && bodyMirror is { } mirror)
            root = root.WithMirrored(mirror);
        var world = local.Then(root);
        return scale == 1f ? world : world.ScaledBy(scale);
    }
}

public sealed record HitWindow(string Group, float Start, float Finish, string Collider, Strike Strike)
{
    public ActionWindow Window => new(Start, Finish);
    public bool Active(double previous, double now) => Window.Active(previous, now);
}

public readonly record struct ActionWindow(float Start, float Finish)
{
    public bool Active(double previous, double now) => previous < Finish && now >= Start;

    internal ActionWindow Validate(float duration)
    {
        Ensure.NonNegative(Start);
        Ensure.GreaterThan(Finish, Start);
        Ensure.LessThanOrEqual(Finish, duration);
        return this;
    }
}

internal readonly record struct ActionTiming
{
    public CharacterAction Action { get; }
    public float Speed { get; }
    public float Duration => Seconds(Action.Clip.Duration);

    public ActionTiming(CharacterAction action, float speed)
    {
        Ensure.Positive(speed);
        Action = action;
        Speed = speed;
    }

    public float Seconds(float clipSeconds) => clipSeconds / Speed;

    public double ClipTime(double seconds) =>
        Speed == 1 ? seconds : seconds >= Duration ? Action.Clip.Duration : (float)(seconds * Speed);

    public ActionWindow Window(ActionWindow window) =>
        Speed == 1 ? window : new(Seconds(window.Start), Seconds(window.Finish));
}

internal readonly record struct ResolvedAction(ActionTiming Timing, ImmutableArray<CharacterCollider> Colliders);

public sealed record ActionCue(string Name, float Seconds, string? Sound = null);

public sealed record Projectile(Vector2f Size, Strike Strike, float Speed = 8, float Lifetime = 3, float Gravity = 0, float FlightSeconds = 0, bool Pointed = false, float Loft = 0)
{
    public CharacterPart? Part { get; init; }
}

public sealed record CharacterAction(string Name, SkeletonClip2D Clip)
{
    public ImmutableArray<HitWindow> Hits { get; init; } = [];
    public ImmutableArray<ActionCue> Cues { get; init; } = [];
    public Projectile? Projectile { get; init; }
    public SkeletonMask2D? Mask { get; init; }
    public float BlendIn { get; init; }
    public float BlendOut { get; init; }
    public float UninterruptibleUntil { get; init; }
    public string? Next { get; init; }
    public SkeletonClip2D? Recovery { get; init; }

    public string? FollowUp(float sinceEnd)
    {
        if (Next is null) return null;
        var window = Recovery is null ? 0 : Recovery.Marker(ClipMarkers.Sheathe) ?? Recovery.Duration;
        return sinceEnd <= window ? Next : null;
    }

    public ActionCue? Cue(string name)
    {
        foreach (var cue in Cues)
        {
            if (cue.Name == name) return cue;
        }
        return null;
    }

    public ActionCue RequireCue(string name) => Cue(name)
        ?? throw new InvalidDataException($"Action '{Name}' has no '{name}' cue.");

    public float Weight(double seconds)
    {
        if (Mask is null) return 1;
        var weight = 1f;
        if (BlendIn > 0) weight = MathF.Min(weight, (float)seconds / BlendIn);
        if (BlendOut > 0) weight = MathF.Min(weight, (Clip.Duration - (float)seconds) / BlendOut);
        return Realf.Clamp01(weight);
    }
}

public sealed class Combatant : Character
{
    private ImmutableArray<CharacterCollider> _allColliders;

    public ImmutableArray<CharacterAction> Actions { get; init; } = [];
    public required ConvexShape2D Movement { get; init; }
    public ImmutableArray<CharacterCollider> Colliders { get; init; } = [];

    public ImmutableArray<CharacterCollider> AllColliders => _allColliders.IsDefault ? (_allColliders = CollectColliders()) : _allColliders;

    private ImmutableArray<CharacterCollider> CollectColliders()
    {
        var builder = ImmutableArray.CreateBuilder<CharacterCollider>();
        foreach (var piece in Body)
            CharacterCollider.AppendFromAttachment(builder, piece);
        foreach (var worn in Worn)
        {
            foreach (var piece in worn.Pieces)
                CharacterCollider.AppendFromAttachment(builder, piece, worn.Name);
        }
        builder.AddRange(Colliders);
        return builder.ToImmutable();
    }

    internal ResolvedAction Resolve(CharacterAction action, float speed = 1, ImmutableArray<CharacterCollider> overrideColliders = default)
    {
        var pool = overrideColliders.IsDefault ? AllColliders : overrideColliders;
        foreach (var hit in action.Hits)
        {
            hit.Window.Validate(action.Clip.Duration);
            var matched = false;
            foreach (var candidate in pool)
            {
                if (candidate.Collision.Overlaps(CollisionMask.Attack) && candidate.Matches(hit.Collider))
                {
                    matched = true;
                    break;
                }
            }
            if (!matched)
                throw new InvalidDataException($"'{Name}' action '{action.Name}' needs an attack collider matching '{hit.Collider}'.");
        }
        return new(new(action, speed), pool);
    }

    public CharacterAction? Action(string name)
    {
        foreach (var action in Actions)
        {
            if (action.Name == name) return action;
        }
        return null;
    }

    private Worn? RangedWeapon => Worn.FirstOrDefault(w => w.LaunchPoint is not null);

    public (Vector2f Point, Vector2f Axis) LaunchPoint(CharacterPose pose)
    {
        var weapon = RangedWeapon ?? throw new InvalidOperationException($"'{Name}' holds nothing to shoot or throw.");
        var flat = pose.MountFrame(weapon.Mount).TransformDirection(new(weapon.LaunchDirection, 0)).XY;
        var axis = flat.LengthSquared() > 1e-8f ? Vector2f.Normalize(flat) : Vector2f.UnitX;
        return (pose.Place(pose.MountPoint(weapon.Mount, weapon.LaunchPoint!.Value)), Vector2f.Normalize(pose.Transform.TransformDirection(axis)));
    }
}
