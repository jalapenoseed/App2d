using App2d.Core.Animation;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Timing;
using App2d.Core.Validation;
using System.Collections.Immutable;

namespace App2d.Core.Characters.Attachments;

/// <summary>Samples one named piece. A null result hides it, and a modifier can read the current base piece.</summary>
/// <param name="Piece">The name of the piece this track controls.</param>
/// <param name="Sample">Produces the piece at a clip time, given its current base piece.</param>
public readonly record struct AttachmentTrack(string Piece, Func<Attachment?, float, Attachment?> Sample)
{
    public static AttachmentTrack Replace(string piece, Attachment? value) => new(piece, (_, _) => value);

    public static AttachmentTrack Frames(string piece, AnimationClip2D<Attachment> frames) =>
        new(piece, (_, time) => frames[frames.GetFrameIndexAtTime(time)]);

    /// <summary>Modifies a matching mounted shape relative to the geometry supplied by the current state; null hides it.</summary>
    public static AttachmentTrack ModifyShape<TShape>(string piece, Func<TShape, float, TShape?> sample) where TShape : Shape2D =>
        new(piece, (basis, time) =>
        {
            if (basis is not MountedShape { Shape: TShape shape } mounted) return basis;
            return sample(shape, time) is { } result
                ? (ReferenceEquals(result, shape) ? mounted : mounted with { Shape = result })
                : null;
        });
}

/// <summary>A timed set of tracks on one worn item. Every track owns a different piece.</summary>
public sealed class AttachmentAnimation
{
    public AttachmentAnimation(
        float duration,
        ImmutableArray<AttachmentTrack> tracks,
        PlaybackEndMode endMode = PlaybackEndMode.Loop,
        PlaybackDirection direction = PlaybackDirection.Forward)
    {
        Duration = Ensure.Positive(duration);
        Ensure.EnumIsDefined(endMode);
        Ensure.EnumIsDefined(direction);
        Tracks = tracks;
        EndMode = endMode;
        Direction = direction;
        if (tracks.Select(track => track.Piece).Distinct().Count() != tracks.Length)
            throw new ArgumentException("An attachment clip needs unique piece names.", nameof(tracks));
    }

    public float Duration { get; }
    public ImmutableArray<AttachmentTrack> Tracks { get; }
    public PlaybackEndMode EndMode { get; }
    public PlaybackDirection Direction { get; }

    internal float TimeAt(double seconds) => (float)PlaybackClock.SampleTime(Math.Max(0, seconds), Duration, EndMode, Direction);
}

/// <summary>A set of visible pieces and an optional ambient clip synchronized to the character clock.</summary>
public sealed record AttachmentState(ImmutableArray<Attachment> Pieces, AttachmentAnimation? Ambient = null);

/// <summary>The animation data shared by every wearer of an item.</summary>
public sealed record AnimatedAttachment(string Default, ImmutableDictionary<string, AttachmentState> States)
{
    public bool HasState(string state) => state.Length == 0 || States.ContainsKey(state);

    public ImmutableArray<Attachment> Sample(string? state, double seconds)
    {
        if (Select(state) is not { } shown) return [];
        var sampled = Append(shown, seconds, null);
        return sampled is null ? shown.Pieces : [.. sampled];
    }

    internal void AppendSample(List<Attachment> drawn, string? state, double seconds)
    {
        if (Select(state) is { } shown) Append(shown, seconds, drawn);
    }

    private AttachmentState? Select(string? state) => state switch
    {
        "" => null,
        not null when States.TryGetValue(state, out var selected) => selected,
        _ => States[Default]
    };

    // Tracks address the original pieces, so replacements never become inputs to later tracks.
    // With no destination, keep the original array until a piece actually changes.
    private static List<Attachment>? Append(AttachmentState shown, double seconds, List<Attachment>? drawn)
    {
        var pieces = shown.Pieces;
        var ambient = shown.Ambient;
        var time = ambient?.TimeAt(seconds) ?? 0;
        for (var i = 0; i < pieces.Length; i++)
        {
            var piece = pieces[i];
            Attachment? current = piece;
            if (ambient is not null)
            {
                foreach (var track in ambient.Tracks)
                {
                    if (track.Piece != piece.Name) continue;
                    current = track.Sample(piece, time);
                    break;
                }
            }
            if (drawn is null)
            {
                if (ReferenceEquals(current, piece)) continue;
                drawn = [with(pieces.Length), .. pieces.AsSpan(0, i)];
            }
            if (current is not null) drawn.Add(current);
        }
        if (ambient is null) return drawn;
        foreach (var track in ambient.Tracks)
        {
            if (Contains(pieces, track.Piece)) continue;
            var added = track.Sample(null, time);
            if (added is null) continue;
            drawn ??= [.. pieces];
            drawn.Add(added);
        }
        return drawn;
    }

    private static bool Contains(ImmutableArray<Attachment> pieces, string name)
    {
        foreach (var piece in pieces)
            if (piece.Name == name) return true;
        return false;
    }
}
