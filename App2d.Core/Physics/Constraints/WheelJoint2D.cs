using App2d.Core.Constraints;
using App2d.Core.Validation;

namespace App2d.Core.Physics.Constraints;

/// <summary>
/// Keeps the second anchor on a line fixed in the first body. Suspension acts along that line;
/// perpendicular motion is constrained, and the second body remains free to spin.
/// </summary>
public sealed class WheelJoint2D : AnchoredJoint2D, IPhysicsConstraint2D
{
    private float _frequencyHertz = 6f;
    private float _dampingRatio = 0.7f;
    private float _restTranslation;
    private JointAxis2D _axial, _lateral;
    private SpringCoefficients2D _spring;
    private float _translation, _springImpulse, _lowerImpulse, _upperImpulse;

    public WheelJoint2D(RigidBody2D first, RigidBody2D second, Vector2f firstLocalAnchor, Vector2f secondLocalAnchor, Vector2f firstLocalAxis) : base(first, second, firstLocalAnchor, secondLocalAnchor)
    {
        Ensure.NonZero(firstLocalAxis);
        FirstLocalAxis = Vector2f.Normalize(firstLocalAxis);
    }

    public Vector2f FirstLocalAxis { get; }
    public Vector2f WorldAxis => Vector2f.Normalize(First.Pose.TransformDirection(FirstLocalAxis));
    public float Translation => Vector2f.Dot(SecondWorldAnchor - FirstWorldAnchor, WorldAxis);
    public float LateralError => Vector2f.Dot(SecondWorldAnchor - FirstWorldAnchor, WorldAxis.PerpCcw);
    public bool IsSpringEnabled { get; set; } = true;
    /// <summary>Allowed travel in world units along the guide axis, measured from coincident anchors.</summary>
    public Interval<float> TranslationLimits { get; set; } = Interval.Entire<float>();
    /// <summary>Unloaded spring coordinate in world units; zero means the anchors coincide.</summary>
    public float RestTranslation
    {
        get => _restTranslation;
        set => _restTranslation = Ensure.Finite(value, nameof(RestTranslation));
    }
    public float FrequencyHertz
    {
        get => _frequencyHertz;
        set => _frequencyHertz = Ensure.Positive(value, nameof(FrequencyHertz));
    }
    public float DampingRatio
    {
        get => _dampingRatio;
        set => _dampingRatio = Ensure.NonNegative(value, nameof(DampingRatio));
    }

    public void PrepareVelocity(float deltaSeconds)
    {
        Ensure.Positive(deltaSeconds);
        _springImpulse = _lowerImpulse = _upperImpulse = 0f;
        if (!IsEnabled) return;
        _axial = CreateAxis(WorldAxis);
        _lateral = CreateAxis(WorldAxis.PerpCcw);
        _translation = Translation;
        _spring = SpringCoefficients2D.Create(FrequencyHertz, DampingRatio, deltaSeconds);
    }

    public void SolveVelocity(float deltaSeconds)
    {
        if (!IsEnabled) return;
        if (IsSpringEnabled)
        {
            var impulse = _spring.Impulse(_axial, _translation - RestTranslation, _springImpulse);
            _springImpulse += impulse;
            _axial.ApplyVelocity(impulse);
        }
        _axial.SolveLimits(_translation, TranslationLimits, deltaSeconds, ref _lowerImpulse, ref _upperImpulse);
        _lateral.ApplyVelocity(-_lateral.EffectiveMass * _lateral.Speed);
    }

    public bool SolvePosition(float deltaSeconds)
    {
        if (!IsEnabled) return false;
        var moved = CreateAxis(WorldAxis.PerpCcw).CorrectPosition(LateralError);
        var error = ConstraintMath1D.EvaluateLimit(TranslationLimits, Translation).Error;
        return CreateAxis(WorldAxis).CorrectPosition(error) || moved;
    }

    private JointAxis2D CreateAxis(Vector2f direction)
    {
        var firstAnchor = FirstWorldAnchor;
        var secondAnchor = SecondWorldAnchor;
        var firstArm = firstAnchor - First.WorldCenterOfMass;
        var secondArm = secondAnchor - Second.WorldCenterOfMass;
        // q = direction dot (pB - pA). The direction itself rotates with body A.
        // Differentiating adds wA x direction, giving the d + rA lever instead of just rA.
        // q' = direction dot (vB-vA) + cross(rB,direction)*wB - cross(d+rA,direction)*wA.
        return new(First, Second, direction,
            (secondAnchor - firstAnchor + firstArm).Cross(direction), secondArm.Cross(direction));
    }
}
