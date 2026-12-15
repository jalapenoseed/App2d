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
/// A convex shape that follows a character. It sits in one of three places: fixed to the character (no joint, no mount),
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

    public static CharacterCollider OnMount(ResolvedPartCollider part, MountId mount, string? group = null) =>
        OnMount(part.Name, part.Collision, part.Shape, mount, part.Offset, group);

    public static CharacterCollider FromAttachment(MountedAttachment piece, string? defaultGroup = null)
    {
        var transform = piece.LocalTransform;
        var linear = transform.WithTranslation(Vector2f.Zero);
        var baseShape = piece.CollisionShape();
        var shape = linear == Similarity2D.Identity ? baseShape : baseShape.Transform(linear);
        return OnMount(piece.Name, piece.Collision, shape, piece.Mount, transform.Translation, piece.CollisionGroup ?? defaultGroup);
    }

    /// <summary>Binds every functional collider carried by <paramref name="part"/> (including pieces tagged directly as colliders) onto <paramref name="mount"/>.</summary>
    public static ImmutableArray<CharacterCollider> FromPart(CharacterPart part, MountId mount, Similarity2D? localTransform = null, string? group = null)
    {
        Ensure.NotNull(part);
        var transform = localTransform ?? Similarity2D.Identity;
        transform.Validate();
        var linear = transform.WithTranslation(Vector2f.Zero);
        var effective = part.EffectiveColliders();
        var result = ImmutableArray.CreateBuilder<CharacterCollider>(effective.Length);
        foreach (var item in effective)
        {
            var shape = linear == Similarity2D.Identity ? item.Shape : item.Shape.Transform(linear);
            result.Add(OnMount(item.Name, item.Collision, shape, mount, transform.TransformPoint(item.Offset), group ?? part.Name));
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
            // The mount's X axis as seen in the plane; pointing straight at the viewer it has no direction there, and faces forward.
            var frame = pose.MountFrame(Mount);
            var flat = frame.XAxis.XY;
            var axis = flat.LengthSquared() > 1e-8f ? Vector2f.Normalize(flat) : Vector2f.UnitX;
            var up = frame.YAxis.XY;
            var flipped = axis.X * up.Y < axis.Y * up.X;
            var origin = frame.TransformPoint(new(Offset, 0)).XY;
            local = Similarity2D.FromAxis(origin, axis, mirror: flipped);
        }
        // Body attacks can lock their facing at wind-up. Animated attachments always follow the visible pose.
        var root = pose.Transform;
        if (Joint == JointId.None && Mount == MountId.None && bodyMirror is { } mirror)
            root = root.WithMirrored(mirror);
        var world = local.Then(root);
        return scale == 1f ? world : world.ScaledBy(scale);
    }
}

/// <summary>
/// A stretch of an action during which one attack collider can hit, from <see cref="Start"/> up to but not including
/// <see cref="Finish"/>, in seconds. One play of the action hits each target once per <see cref="Group"/>, however many of
/// the target's colliders it crosses.
/// </summary>
public sealed record HitWindow(string Group, float Start, float Finish, string Collider, Strike Strike)
{
    public ActionWindow Window => new(Start, Finish);
    public bool Active(double previous, double now) => Window.Active(previous, now);
}

/// <summary>Open from Start up to but excluding Finish. A step can cross the whole window.</summary>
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

/// <summary>Convert one action's authored times to gameplay seconds at a fixed playback speed.</summary>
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

/// <summary>The action as performed, including any equipment changes. Collider names in
/// its windows refer to this set for the entire play, even when the next action is queued.</summary>
internal readonly record struct ResolvedAction(ActionTiming Timing, ImmutableArray<CharacterCollider> Colliders);

/// <summary>Something that happens at a moment of an action: a sound, a shot leaving the hand, a guard opening.</summary>
public sealed record ActionCue(string Name, float Seconds, string? Sound = null);

/// <summary>
/// What a weapon or an action launches: an arrow, a rock, a spear, a spell. With a flight time it is lobbed to land on its
/// target after that long; otherwise it leaves at its speed, rising by its loft. One that is <see cref="Pointed"/> flies
/// point first, turned the way it goes.
/// </summary>
public sealed record Projectile(Vector2f Size, Strike Strike, float Speed = 8, float Lifetime = 3, float Gravity = 0, float FlightSeconds = 0, bool Pointed = false, float Loft = 0)
{
    /// <summary>The thing itself, drawn as it flies: the rock or spear that was in the hand. Without one, whoever shows the shot draws it.</summary>
    public CharacterPart? Part { get; init; }
}

/// <summary>
/// Something a character does: a clip, the hits it opens and the things that happen along the way. With a
/// <see cref="Mask"/> it plays over whatever the rest of the body is doing and fades in and out.
/// </summary>
public sealed record CharacterAction(string Name, SkeletonClip2D Clip)
{
    public ImmutableArray<HitWindow> Hits { get; init; } = [];
    public ImmutableArray<ActionCue> Cues { get; init; } = [];
    public Projectile? Projectile { get; init; }
    public SkeletonMask2D? Mask { get; init; }
    public float BlendIn { get; init; }
    public float BlendOut { get; init; }
    /// <summary>Enemies keep the action and its momentum through nonlethal hits before this time.</summary>
    public float UninterruptibleUntil { get; init; }
    /// <summary>The action another press goes on to while this one plays or its recovery still runs.</summary>
    public string? Next { get; init; }
    /// <summary>The clip played once the action ends, when nothing else takes over.</summary>
    public SkeletonClip2D? Recovery { get; init; }

    /// <summary>A combo can continue until the recovery puts the item away.</summary>
    public string? FollowUp(float sinceEnd)
    {
        if (Next is null) return null;
        var window = Recovery is null ? 0 : Recovery.Marker(ClipMarkers.Sheathe) ?? Recovery.Duration;
        return sinceEnd <= window ? Next : null;
    }

    /// <summary>The first cue with this name, or null. It is asked every step, so it is found without a query that would allocate.</summary>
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

    /// <summary>How strongly a masked action shows at a time: fading in at its start and out at its end. One without a mask.</summary>
    public float Weight(double seconds)
    {
        if (Mask is null) return 1;
        var weight = 1f;
        if (BlendIn > 0) weight = MathF.Min(weight, (float)seconds / BlendIn);
        if (BlendOut > 0) weight = MathF.Min(weight, (Clip.Duration - (float)seconds) / BlendOut);
        return Realf.Clamp01(weight);
    }
}

/// <summary>
/// A character that takes part in play: the actions it can take, the shape it moves through the world as and the shapes that
/// follow it. One is made per kind and shared by every one of that kind in the world.
/// </summary>
public sealed class Combatant : Character
{
    private ImmutableArray<CharacterCollider> _allColliders;

    public ImmutableArray<CharacterAction> Actions { get; init; } = [];

    /// <summary>The shape it moves through the world as: feet at the origin.</summary>
    public required ConvexShape2D Movement { get; init; }
    /// <summary>Additional non-visual sensors or hurtboxes beyond those tagged directly on <see cref="Character.Body"/> and <see cref="Character.Worn"/>.</summary>
    public ImmutableArray<CharacterCollider> Colliders { get; init; } = [];

    /// <summary>All functional colliders on this character: tagged visual pieces on <see cref="Character.Body"/> and <see cref="Character.Worn"/> plus <see cref="Colliders"/>.</summary>
    public ImmutableArray<CharacterCollider> AllColliders => _allColliders.IsDefault ? (_allColliders = CollectColliders()) : _allColliders;

    private ImmutableArray<CharacterCollider> CollectColliders()
    {
        var builder = ImmutableArray.CreateBuilder<CharacterCollider>();
        foreach (var piece in Body)
        {
            if (piece is MountedAttachment mounted && !mounted.Collision.IsEmpty)
                builder.Add(CharacterCollider.FromAttachment(mounted));
        }
        foreach (var worn in Worn)
        {
            foreach (var piece in worn.Pieces)
            {
                if (piece is MountedAttachment mounted && !mounted.Collision.IsEmpty)
                    builder.Add(CharacterCollider.FromAttachment(mounted, worn.Name));
            }
            foreach (var extra in worn.ExtraColliders)
            {
                builder.Add(CharacterCollider.OnMount(extra, worn.Mount, worn.Name));
            }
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

    /// <summary>The first thing held that shoots or is thrown.</summary>
    private Worn? RangedWeapon => Worn.FirstOrDefault(w => w.LaunchPoint is not null);

    /// <summary>The launch point and aim of the ranged weapon in world space. An aim directly toward the viewer falls back to forward.</summary>
    public (Vector2f Point, Vector2f Axis) LaunchPoint(CharacterPose pose)
    {
        var weapon = RangedWeapon ?? throw new InvalidOperationException($"'{Name}' holds nothing to shoot or throw.");
        var flat = pose.MountFrame(weapon.Mount).TransformDirection(new(weapon.LaunchDirection, 0)).XY;
        var axis = flat.LengthSquared() > 1e-8f ? Vector2f.Normalize(flat) : Vector2f.UnitX;
        return (pose.Place(pose.MountPoint(weapon.Mount, weapon.LaunchPoint!.Value)), Vector2f.Normalize(pose.Transform.TransformDirection(axis)));
    }
}
