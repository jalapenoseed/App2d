using App2d.Core.Validation;

namespace App2d.Core.Mathematics;

/// <summary>
/// A finite, nonzero 2D vector normalized to unit length. The default value is invalid;
/// construct one from a vector or angle before using it as a direction.
/// </summary>
public readonly record struct Direction2D
{
    public Direction2D(Vector2f vector)
    {
        Ensure.NonZero(vector);
        // Float squares can overflow or underflow for valid input vectors.
        var wide = vector.ToVector2d();
        Vector = (wide / wide.Length()).ToVector2f();
    }

    public Direction2D(float x, float y)
    {
        // Float squares can overflow or underflow for valid input vectors.
        var wide = new Vector2d(x, y);
        Ensure.NonZero(wide);
        Vector = (wide / wide.Length()).ToVector2f();
    }

    public Vector2f Vector { get; }
    public bool IsValid => Vector != Vector2f.Zero;

    public float AngleRadians
    {
        get
        {
            Validate();
            return Polar<float>.AngleOf(Vector);
        }
    }

    public Direction2D PerpCcw => new(new(-Vector.Y, Vector.X));

    public Direction2D PerpCw => new(Vector.Y, -Vector.X);

    public Direction2D Reversed => new(-Vector);

    public Vector2f ScaledBy(float distance)
    {
        Validate();
        return Vector * Ensure.Finite(distance);
    }

    public static Direction2D FromAngle(float angleRadians) => new(Vector2f.FromAngle(angleRadians));

    /// <summary>Unit direction from one finite point toward another, without float subtraction overflow.</summary>
    public static Direction2D FromPoints(Vector2f from, Vector2f to)
    {
        Ensure.Finite(from);
        Ensure.Finite(to);
        var delta = to.ToVector2d() - from.ToVector2d();
        var length = Ensure.NonZero(delta.Length(), nameof(to));

        return new((delta / length).ToVector2f());
    }

    internal static Direction2D FromUnitUnchecked(Vector2f unit) => new(unit, validated: true);

    private Direction2D(Vector2f unit, bool validated) => Vector = unit;

    internal void Validate() => Ensure.NonZero(Vector);
}
