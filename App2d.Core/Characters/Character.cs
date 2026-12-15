using App2d.Core.Animation;
using App2d.Core.Characters.Attachments;
using App2d.Core.Kinematics;
using System.Collections.Immutable;

namespace App2d.Core.Characters;

/// <summary>
/// A thing worn or held: its drawn pieces on a mount. <see cref="LaunchPoint"/> is the point what it shoots or throws leaves it from, in that
/// mount's axes. <see cref="Behind"/> is what is drawn in its place while the character is seen from behind, such as the
/// back of its hair.
/// </summary>
public sealed record Worn(string Name, MountId Mount, ImmutableArray<Attachment> Pieces, Vector2f? LaunchPoint = null, ImmutableArray<Attachment> Behind = default)
{
    /// <summary>Forward at the launch point, in the mount's axes.</summary>
    public Vector2f LaunchDirection { get; init; } = Vector2f.UnitX;
    public AnimatedAttachment? Animation { get; init; }
    /// <summary>Additional part colliders (such as an offset shield-bash sensor) carried with this worn item.</summary>
    public ImmutableArray<ResolvedPartCollider> ExtraColliders { get; init; } = [];

    /// <summary>Draw this item in the state selected by the pose, including any ambient animation.</summary>
    public void AppendDrawn(List<Attachment> drawn, CharacterPose pose)
    {
        if (pose.SeenFromBehind && !Behind.IsDefault) drawn.AddRange(Behind.AsSpan());
        else if (Animation is { } animation) animation.AppendSample(drawn, pose.AttachmentState(Name), pose.Clock);
        else drawn.AddRange(Pieces.AsSpan());
    }
}

/// <summary>
/// What a character looks like and how it moves: a skeleton, what is drawn on it and the clips it plays by role. One is made
/// per kind of character and shared by every one of that kind.
/// </summary>
public class Character
{
    public required string Name { get; init; }
    public required Skeleton2D Skeleton { get; init; }
    /// <summary>The body itself.</summary>
    public ImmutableArray<Attachment> Body { get; init; } = [];
    /// <summary>What it wears and holds. A wardrobe can replace individual items when drawing the pose.</summary>
    public ImmutableArray<Worn> Worn { get; init; } = [];
    /// <summary>The clip for each thing it does on its own: "idle", "walk", "hit", "death".</summary>
    public required IReadOnlyDictionary<string, SkeletonClip2D> Roles { get; init; }

    public SkeletonClip2D? Clip(string role) => Roles.GetValueOrDefault(role);
    private float? _height;

    /// <summary>How tall the body is drawn at rest, from the feet to the top of its highest shape: what a character is scaled by to fit a size in the world.</summary>
    public float Height => _height ??= RestHeight();

    private float RestHeight()
    {
        var points = new List<Vector2f>();
        var world = Skeleton.RestWorld.AsSpan();
        foreach (var piece in Body)
        {
            if (piece is MountedShape shape) shape.Trace(Skeleton, world, points);
            else if (piece is JointPath path) path.Trace(world, points);
        }
        return points.Count == 0 ? 1 : points.Max(point => point.Y);
    }

    /// <summary>
    /// Everything drawn for a pose: the body and the worn items that pass <paramref name="shows"/>.
    /// </summary>
    public ImmutableArray<Attachment> Drawn(CharacterPose pose, Func<Worn, bool>? shows = null)
    {
        var drawn = new List<Attachment>();
        AppendDrawn(drawn, pose, shows);
        return [.. drawn];
    }

    /// <summary>Adds everything drawn for a pose to a list its caller keeps, so drawing a character every frame allocates nothing.</summary>
    public void AppendDrawn(List<Attachment> drawn, CharacterPose pose, Func<Worn, bool>? shows = null)
    {
        drawn.AddRange(Body.AsSpan());
        foreach (var worn in Worn)
        {
            if (shows?.Invoke(worn) == false) continue;
            worn.AppendDrawn(drawn, pose);
        }
    }

    /// <summary>Apply a reaction only when the character wears an item that supports it.</summary>
    public void ApplyAttachmentState(CharacterPose pose, string slot, string state)
    {
        if (HasAttachmentState(slot, state)) pose.SetAttachmentState(slot, state);
    }

    /// <summary>Whether a worn item defines this state.</summary>
    public bool HasAttachmentState(string slot, string state)
    {
        foreach (var item in Worn)
        {
            if (item.Name == slot && item.Animation?.HasState(state) == true) return true;
        }
        return false;
    }
}
