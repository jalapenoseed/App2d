using App2d.Core.Geometry.Containment;
using App2d.Core.Geometry.Convex;
using App2d.Core.Geometry.Measurements;
using App2d.Core.Geometry.Meshes.Tessellation;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Serialization;
using App2d.Core.Geometry.Transforms;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using System.Text.Json.Serialization;

namespace App2d.Core.Geometry.Shapes;

/// <summary>
/// A filled ellipse with its own orientation in local space: radii along its own axes, in the frame of
/// <see cref="Center"/> and <see cref="Axis"/>. Every query projects into that frame and runs the axis-aligned math there.
/// </summary>
[JsonConverter(typeof(GeometryJsonConverterFactory))]
public sealed record Ellipse2D : ConvexShape2D, IInterpolatable<Ellipse2D, float>, ITransformable2D<Ellipse2D>
{
    private readonly Vector2f _axis;

    /// <summary>Default samples for callers requesting a drawable perimeter; collision queries do not use these.</summary>
    public const int DefaultOutlineSegments = 64;

    public override GeometryKind Kind => GeometryKind.Ellipse;

    public Ellipse2D() { }

    /// <summary>Creates an ellipse.</summary>
    /// <param name="radii">The finite, positive half-extents along the ellipse's own axes.</param>
    /// <param name="center">The finite local center.</param>
    /// <param name="axis">The unit direction of the ellipse's local +X.</param>
    public Ellipse2D(Vector2f radii, Vector2f center, Vector2f axis)
    {
        Radii = radii;
        Center = center;
        _axis = axis;
    }

    /// <summary>The half-extents along the ellipse's own axes.</summary>
    public Vector2f Radii { get; init; }

    /// <summary>The local center.</summary>
    public Vector2f Center { get; init; }

    /// <summary>The unit direction of the ellipse's local +X. An unset axis reads as local +X.</summary>
    public Vector2f Axis
    {
        get => OrientedFrame2D.AxisOrUnitX(_axis);
        init => _axis = value;
    }

    public override void Validate()
    {
        Ensure.Positive(Radii);
        Ensure.Finite(Center);
        OrientedFrame2D.ValidateAxis(Axis, "axis");
    }

    public static Ellipse2D Create(Vector2f radii, Vector2f center = default, float angleRadians = 0f) =>
        new Ellipse2D(radii, center, OrientedFrame2D.AxisFromAngle(angleRadians)).Validated();

    /// <summary>An ellipse whose local +X follows any finite nonzero direction; its length is ignored.</summary>
    public static Ellipse2D Create(Vector2f radii, Vector2f center, Vector2f axis) =>
        new Ellipse2D(radii, center, new Direction2D(axis).Vector).Validated();

    /// <summary>Scales the radii along the ellipse's own axes, keeping its center and orientation.</summary>
    public Ellipse2D ScaleRadii(Vector2f scale)
    {
        Ensure.Positive(scale);
        return scale == Vector2f.One ? this : (this with { Radii = Radii * scale }).Validated();
    }

    public override Ellipse2D Transform(Similarity2D pose)
    {
        pose.Validate();
        return Create(Radii * pose.Scale, pose.TransformPoint(Center), pose.TransformDirection(Axis));
    }

    /// <summary>Value equality on the effective axis, so an unset axis equals an explicit +X.</summary>
    public bool Equals(Ellipse2D? other) => other is not null && Radii.Equals(other.Radii) && Center.Equals(other.Center) && Axis.Equals(other.Axis);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Radii, Center, Axis);

    /// <summary>The heading of <see cref="Axis"/> in radians, counter-clockwise from local +X.</summary>
    public float AngleRadians => Frame.AngleRadians;

    /// <summary>True when the ellipse's axes coincide with the local axes.</summary>
    public bool IsAxisAligned => Frame.IsAxisAligned;

    /// <summary>The frame every query projects through.</summary>
    public OrientedFrame2D Frame => new(Center, Axis);

    /// <inheritdoc/>
    public override float Area => Area2D.Ellipse(Radii);

    /// <inheritdoc/>
    public override float Diameter => Diameter2D.Ellipse(Radii);

    /// <inheritdoc/>
    public override bool ContainsPoint(Vector2f localPoint) => Containment2D.Ellipse(Frame.ToFrame(localPoint), Vector2f.Zero, Radii);

    /// <inheritdoc/>
    public override Vector2f GetSupportPoint(Vector2f localDirection)
    {
        var frame = Frame;
        return frame.FromFrame(SupportPoint2D.Ellipse(frame.ToFrameDirection(localDirection), Vector2f.Zero, Radii));
    }

    /// <summary>Writes a counter-clockwise perimeter; the buffer length chooses the segment count.</summary>
    /// <param name="vertices">A buffer of at least three entries; every entry is written.</param>
    /// <returns>The number of vertices written.</returns>
    public int WriteVertices(Span<Vector2f> vertices)
    {
        var count = VertexGenerator2D.WriteEllipse(vertices, Vector2f.Zero, Radii);
        Frame.MapFromFrame(vertices[..count]);
        return count;
    }

    /// <summary>The parts of an ellipse an interpolator can drive on their own: one radius for a blink, the centre for a glance.</summary>
    public static class Channels
    {
        public static InterpolationChannel<Ellipse2D, Ellipse2D> V => InterpolationChannel<Ellipse2D, Ellipse2D>.Whole;
        public static InterpolationChannel<Ellipse2D, Vector2f> Center { get; } = new(static value => value.Center, static (value, center) => value with { Center = center });
        public static InterpolationChannel<Ellipse2D, Vector2f> Radii { get; } = new(static value => value.Radii, static (value, radii) => value with { Radii = radii });
        /// <summary>The radius along the ellipse's own X axis.</summary>
        public static InterpolationChannel<Ellipse2D, float> RadiusX { get; } = new(static value => value.Radii.X, static (value, radius) => value with { Radii = new(radius, value.Radii.Y) });
        /// <summary>The radius along the ellipse's own Y axis.</summary>
        public static InterpolationChannel<Ellipse2D, float> RadiusY { get; } = new(static value => value.Radii.Y, static (value, radius) => value with { Radii = new(value.Radii.X, radius) });
        /// <summary>The heading of the ellipse's own X axis, in radians.</summary>
        public static InterpolationChannel<Ellipse2D, float> Angle { get; } = new(static value => value.AngleRadians, static (value, angle) => value with { Axis = OrientedFrame2D.AxisFromAngle(angle) });
    }

    /// <summary>
    /// Moves the centre and the radii in straight lines and turns the axis the short way round. The result is not validated:
    /// on the way to or from a closed shape a radius passes through zero, and past either end the amount extrapolates.
    /// </summary>
    public static Ellipse2D Lerp(Ellipse2D start, Ellipse2D end, float amount) => new(Vector2f.Lerp(start.Radii, end.Radii, amount), Vector2f.Lerp(start.Center, end.Center, amount),
        // Two ellipses that already agree keep that axis exactly, so no rounding enters an ellipse that only moves or resizes.
        start.Axis == end.Axis ? start.Axis : OrientedFrame2D.AxisFromAngle(Interpolation.ShortestAngle<float>().Evaluate(start.AngleRadians, end.AngleRadians, amount)));
}
