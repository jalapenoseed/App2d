using App2d.Core.Validation;
using System.Diagnostics;
using System.Numerics;

namespace App2d.Core.Mathematics.Transforms;

/// <summary>
/// Rotation + uniform scale + optional mirror + translation: the exact family of transforms 2D collision supports.
/// Row-vector convention matching <see cref="Matrix3x2"/>: <see cref="XAxis"/> and <see cref="YAxis"/> are the images
/// of the local axes, each of length <see cref="Scale"/>.
/// </summary>
public readonly record struct Similarity2D : ITransform<Vector2f>
{
    private Similarity2D(Vector2f xAxis, Vector2f yAxis, Vector2f translation, float scale)
    {
        XAxis = xAxis;
        YAxis = yAxis;
        Translation = translation;
        Scale = scale;
    }

    /// <summary>The pose that leaves everything where it is.</summary>
    public static Similarity2D Identity { get; } = new(Vector2f.UnitX, Vector2f.UnitY, Vector2f.Zero, 1f);

    /// <summary>Negates X and preserves Y, reflecting across the local Y axis.</summary>
    public static Similarity2D FlipX { get; } = new(-Vector2f.UnitX, Vector2f.UnitY, Vector2f.Zero, 1f);

    /// <summary>The image of local +X, of length <see cref="Scale"/>.</summary>
    public Vector2f XAxis { get; }

    /// <summary>The image of local +Y, of length <see cref="Scale"/>.</summary>
    public Vector2f YAxis { get; }

    /// <summary>Where the local origin lands.</summary>
    public Vector2f Translation { get; }

    /// <summary>The uniform scale factor.</summary>
    public float Scale { get; }

    /// <summary>True when both axes, translation and scale are finite. This does not require a nonzero scale.</summary>
    public bool IsFinite => XAxis.IsFinite() && YAxis.IsFinite() && Translation.IsFinite() && float.IsFinite(Scale);

    /// <summary>True when the pose flips handedness, such as a character mirrored to face the other way.</summary>
    public bool IsMirrored => new Vector2d(XAxis).Cross(new(YAxis)) < 0d;

    /// <summary>The counter-clockwise angle of the pose's forward axis in radians; mirroring preserves this angle.</summary>
    public float Rotation
    {
        get
        {
            var forward = IsMirrored ? -XAxis : XAxis;
            return forward.Y == 0f && forward.X > 0f ? 0f : forward.AngleRadians;
        }
    }

    /// <summary>Checks that this pose has finite components and a nonzero scale.</summary>
    public void Validate()
    {
        Ensure.Positive(Scale);
        Ensure.Finite(XAxis);
        Ensure.Finite(YAxis);
        Ensure.Finite(Translation);
    }

    [Conditional("DEBUG"), Conditional("APP2D_VALIDATE_INTERNALS")]
    internal void ValidateInvariant() => Validate();

    /// <summary>Uniformly scales about a fixed point. A negative amount also makes a half-turn.</summary>
    public static Similarity2D FromScale(float amount, Vector2f centerOfScaling = default)
    {
        Ensure.NonZero(amount);
        Ensure.Finite(centerOfScaling);
        var translation = (centerOfScaling.ToVector2d() * (1d - amount)).ToVector2f();
        Ensure.Finite(translation);
        return new(new(amount, 0), new(0, amount), translation, MathF.Abs(amount));
    }

    /// <summary>A pose with unit scale and no rotation, placed at a finite position and optionally mirrored across its local Y axis.</summary>
    /// <param name="translation">Where the local origin lands.</param>
    /// <param name="mirror">Flip the handedness so local +X points toward world -X while local +Y stays world +Y.</param>
    /// <returns>A placed pose.</returns>
    public static Similarity2D FromTranslation(Vector2f translation, bool mirror = false)
    {
        Ensure.Finite(translation);
        return new Similarity2D(mirror ? -Vector2f.UnitX : Vector2f.UnitX, Vector2f.UnitY, translation, 1f);
    }

    /// <summary>Rotates counter-clockwise by an angle in radians about a fixed point.</summary>
    public static Similarity2D FromRotation(float angleRadians, Vector2f centerOfRotation = default)
    {
        Ensure.Finite(angleRadians);
        Ensure.Finite(centerOfRotation);
        var xAxis = angleRadians == 0f ? Vector2f.UnitX : Vector2f.FromAngle(angleRadians);
        var yAxis = xAxis.PerpCcw;
        var pivot = centerOfRotation.ToVector2d();
        var translation = pivot == Vector2d.Zero
            ? Vector2f.Zero
            : (pivot - (xAxis.ToVector2d() * pivot.X + yAxis.ToVector2d() * pivot.Y)).ToVector2f();
        Ensure.Finite(translation);
        return new Similarity2D(xAxis, yAxis, translation, 1f);
    }

    /// <summary>
    /// A pose whose local +X points along an axis. Local +Y is the counter-clockwise perpendicular, or the clockwise
    /// one when mirrored, so a mirrored actor keeps its up direction while its facing flips.
    /// </summary>
    /// <param name="translation">Where the local origin lands.</param>
    /// <param name="xAxis">A finite, nonzero direction for local +X; its length is ignored.</param>
    /// <param name="mirror">Flip the handedness so local +Y is the clockwise perpendicular of the axis.</param>
    /// <param name="scale">The finite, positive uniform scale.</param>
    /// <returns>The pose.</returns>
    public static Similarity2D FromAxis(Vector2f translation, Vector2f xAxis, bool mirror = false, float scale = 1f)
    {
        Ensure.Finite(translation);
        Ensure.NonZero(xAxis);
        Ensure.Positive(scale);
        var x = new Direction2D(xAxis).Vector * scale;
        return new Similarity2D(x, mirror ? x.PerpCw : x.PerpCcw, translation, scale);
    }

    /// <summary>Reads a pose from a matrix whose linear part is a rotation, uniform scale and optional mirror.</summary>
    /// <param name="matrix">The local-to-world matrix.</param>
    /// <param name="similarity">The pose, or default when the matrix shears or scales non-uniformly.</param>
    /// <returns>True when the matrix is a similarity.</returns>
    public static bool TryFromMatrix(Matrix3x2 matrix, out Similarity2D similarity)
    {
        var (xAxis, yAxis, translation) = matrix.GetRows();
        var xLength = xAxis.Length();
        var yLength = yAxis.Length();
        var largest = Math.Max(xLength, yLength);
        var dot = xAxis.ToVector2d().Dot(yAxis.ToVector2d());
        if (!matrix.IsFinite() || !float.IsFinite(largest) || largest <= float.Epsilon ||
            MathF.Abs(xLength - yLength) > largest * 0.001f || Math.Abs(dot) > (double)xLength * yLength * 0.001)
        {
            similarity = default;
            return false;
        }

        similarity = new Similarity2D(xAxis, yAxis, translation, (xLength + yLength) / 2f);
        return true;
    }

    /// <summary>The same pose moved by an offset.</summary>
    /// <param name="offset">A finite translation added in world space.</param>
    /// <returns>The moved pose.</returns>
    public Similarity2D Translated(Vector2f offset)
    {
        Ensure.Finite(offset);
        return new Similarity2D(XAxis, YAxis, Translation + offset, Scale);
    }

    /// <summary>The same orientation, mirror and scale placed at a new world translation.</summary>
    public Similarity2D WithTranslation(Vector2f translation)
    {
        Ensure.Finite(translation);
        Validate();
        return WithTranslationUnchecked(translation);
    }

    /// <summary>Replaces the translation of an already valid pose with an already checked finite value.</summary>
    internal Similarity2D WithTranslationUnchecked(Vector2f translation) => new(XAxis, YAxis, translation, Scale);

    /// <summary>The same translation, mirror and scale turned to a new counter-clockwise angle in radians.</summary>
    public Similarity2D WithRotation(float angleRadians)
    {
        Ensure.Finite(angleRadians);
        Validate();
        var forward = angleRadians == 0f ? Vector2f.UnitX : Vector2f.FromAngle(angleRadians);
        return FromAxis(Translation, IsMirrored ? -forward : forward, IsMirrored, Scale);
    }

    /// <summary>The same translation, orientation and mirror at a new positive uniform scale.</summary>
    public Similarity2D WithScale(float scale)
    {
        Ensure.Positive(scale);
        Validate();
        return FromAxis(Translation, XAxis, IsMirrored, scale);
    }

    /// <summary>The same translation, rotation and scale with the requested handedness.</summary>
    public Similarity2D WithMirrored(bool mirrored)
    {
        Validate();
        return IsMirrored == mirrored ? this : new Similarity2D(-XAxis, YAxis, Translation, Scale);
    }

    /// <summary>The same pose scaled about the world origin: the axes and the translation all grow by the factor.</summary>
    /// <param name="factor">A finite, positive factor, such as a unit conversion.</param>
    /// <returns>The scaled pose.</returns>
    public Similarity2D ScaledBy(float factor)
    {
        Ensure.Positive(factor);
        return new Similarity2D(XAxis * factor, YAxis * factor, Translation * factor, Scale * factor);
    }

    /// <summary>The pose as a row-vector matrix.</summary>
    /// <returns>A matrix that transforms points the same way as <see cref="TransformPoint"/>.</returns>
    public Matrix3x2 ToMatrix() => new(XAxis.X, XAxis.Y, YAxis.X, YAxis.Y, Translation.X, Translation.Y);

    /// <summary>Applies this pose followed by the next pose.</summary>
    public Similarity2D Then(Similarity2D next)
    {
        var result = new Similarity2D(next.TransformDirection(XAxis), next.TransformDirection(YAxis),
            next.TransformPoint(Translation), Scale * next.Scale);
        result.Validate();
        return result;
    }

    /// <summary>This pose as an affine coordinate frame.</summary>
    public Frame2D ToFrame() => new(ToMatrix());

    /// <summary>Maps a local point into world space.</summary>
    /// <param name="point">The local point.</param>
    /// <returns>The world point.</returns>
    public Vector2f TransformPoint(Vector2f point) => Translation + XAxis * point.X + YAxis * point.Y;

    /// <summary>Maps a local direction into world space, scaling its length by <see cref="Scale"/>.</summary>
    /// <param name="direction">The local direction.</param>
    /// <returns>The world direction.</returns>
    public Vector2f TransformDirection(Vector2f direction) => XAxis * direction.X + YAxis * direction.Y;

    /// <summary>
    /// Multiplies by the transpose of the linear part: maps a world support or normal direction into local space
    /// (direction-preserving up to <see cref="Scale"/>).
    /// </summary>
    /// <param name="direction">The world direction.</param>
    /// <returns>The local direction, scaled by <see cref="Scale"/>.</returns>
    public Vector2f TransposeTransformDirection(Vector2f direction) => new(Vector2f.Dot(XAxis, direction), Vector2f.Dot(YAxis, direction));

    /// <summary>Maps a world point into local space.</summary>
    /// <param name="point">The world point.</param>
    /// <returns>The local point.</returns>
    public Vector2f InverseTransformPoint(Vector2f point)
    {
        var relative = point - Translation;
        return new Vector2f(Vector2f.Dot(XAxis, relative), Vector2f.Dot(YAxis, relative)) / (Scale * Scale);
    }

    /// <summary>Maps a world direction into local space, dividing its length by <see cref="Scale"/>.</summary>
    /// <param name="direction">The world direction.</param>
    /// <returns>The local direction.</returns>
    public Vector2f InverseTransformDirection(Vector2f direction) => TransposeTransformDirection(direction) / (Scale * Scale);

    /// <summary>Expresses this pose in the reference pose's local coordinates.</summary>
    public Similarity2D RelativeTo(Similarity2D frame)
    {
        var (xAxis, yAxis, translation) = GetAxesRelativeTo(frame);
        var result = new Similarity2D(xAxis.ToVector2f(), yAxis.ToVector2f(), translation.ToVector2f(), Scale / frame.Scale);
        result.Validate();
        return result;
    }

    /// <summary>Expresses this pose's axes and origin in the reference pose's local coordinates.</summary>
    internal (Vector2d XAxis, Vector2d YAxis, Vector2d Translation) GetAxesRelativeTo(Similarity2D frame)
    {
        var frameX = frame.XAxis.ToVector2d();
        var frameY = frame.YAxis.ToVector2d();
        var determinant = frameX.Cross(frameY);
        Ensure.ThrowIf(determinant == 0d, "The reference pose must have nonzero scale.", nameof(frame));

        // Subtract the world origins before projecting to keep small offsets at large translations.
        var offset = Translation.ToVector2d() - frame.Translation.ToVector2d();
        return (InFrame(XAxis.ToVector2d()), InFrame(YAxis.ToVector2d()), InFrame(offset));

        Vector2d InFrame(Vector2d vector) => new(vector.Cross(frameY) / determinant, frameX.Cross(vector) / determinant);
    }
}
