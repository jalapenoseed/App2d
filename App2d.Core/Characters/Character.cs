using App2d.Core.Animation;
using App2d.Core.Characters.Attachments;
using App2d.Core.Kinematics;
using System.Collections.Immutable;

namespace App2d.Core.Characters;

/// <summary>
/// A thing worn or held on a mount. <see cref="LaunchPoint"/> is the local point projectiles leave from in that mount's axes.
/// <see cref="Behind"/> is drawn in place of <see cref="Pieces"/> while the character is seen from behind (for example, back hair, or empty to hide a face).
/// </summary>
public sealed record Worn(
    string Name,
    MountId Mount,
    ImmutableArray<Attachment> Pieces,
    Vector2f? LaunchPoint = null,
    ImmutableArray<Attachment> Behind = default)
{
    public Worn(string name, MountId mount, Attachment piece, Vector2f? LaunchPoint = null, ImmutableArray<Attachment> Behind = default)
        : this(name, mount, [piece], LaunchPoint, Behind) { }

    /// <summary>Forward at the launch point, in the mount's axes.</summary>
    public Vector2f LaunchDirection { get; init; } = Vector2f.UnitX;
    /// <summary>When set, this item is only drawn while <see cref="Name"/>'s slot state equals this value.</summary>
    public string? VisibleInState { get; init; }

    public bool HasState(string state)
    {
        if (VisibleInState is { } required) return state.Length == 0 || state == required || state == "stowed";
        if (state.Length == 0) return Pieces.Any(p => p.Visual.StateSlot == Name);
        foreach (var piece in Pieces)
            if (piece.Visual.HasState(state)) return true;
        return false;
    }

    /// <summary>Appends this item's attachments for the current pose and view direction.</summary>
    public void AppendDrawn(List<Attachment> drawn, CharacterPose pose)
    {
        if (pose.SeenFromBehind && !Behind.IsDefault)
        {
            drawn.AddRange(Behind.AsSpan());
            return;
        }
        var state = pose.AttachmentState(Name);
        if (VisibleInState is { } required && state != required) return;
        if (state is { Length: 0 })
        {
            foreach (var piece in Pieces)
            {
                if (piece.Visual.StateSlot != Name) drawn.Add(piece);
            }
            return;
        }
        drawn.AddRange(Pieces.AsSpan());
    }
}

/// <summary>
/// What a character looks like and how it moves: a skeleton, what is attached to it, and the clips it plays by role. One is made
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

    /// <summary>How tall the body is drawn at rest, from the feet to the top of its highest visual: what a character is scaled by to fit a size in the world.</summary>
    public float Height => _height ??= RestHeight();

    private float RestHeight()
    {
        var points = new List<Vector2f>();
        var world = Skeleton.RestWorld.AsSpan();
        foreach (var piece in Body) piece.TraceRest(Skeleton, world, points);
        return points.Count == 0 ? 1 : points.Max(static point => point.Y);
    }

    /// <summary>Everything drawn for a pose: the body and the worn items that pass <paramref name="shows"/>.</summary>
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
            if (item.Name == slot && item.HasState(state)) return true;
        }
        return false;
    }
}
