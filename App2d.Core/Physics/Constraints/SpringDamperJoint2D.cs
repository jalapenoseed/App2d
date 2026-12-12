using App2d.Core.Constraints;
using App2d.Core.Validation;

namespace App2d.Core.Physics.Constraints;

/// <summary>
/// A telescoping shock between offset attachment points. Spring and damping act only along
/// the line joining the points; neither attachment's angle is locked. Optional length stops are firm.
/// </summary>
public sealed class SpringDamperJoint2D : AnchoredJoint2D, IPhysicsConstraint2D
{
    private float _frequencyHertz = 6f, _dampingRatio = 0.7f, _restLength;
    private Interval<float> _lengthLimits = Interval.Entire<float>();
    private JointAxis2D _axis;
    private SpringCoefficients2D _spring;
    private float _length, _springImpulse, _lowerImpulse, _upperImpulse;

    public SpringDamperJoint2D(RigidBody2D first, RigidBody2D second, Vector2f firstLocalAnchor, Vector2f secondLocalAnchor, float restLength) : base(first, second, firstLocalAnchor, secondLocalAnchor)
    {
        RestLength = restLength;
    }

    public float Length => Vector2f.Distance(FirstWorldAnchor, SecondWorldAnchor);
    public float RestLength
    {
        get => _restLength;
        set => _restLength = Ensure.Positive(value, nameof(RestLength));
    }
    public Interval<float> LengthLimits
    {
        get => _lengthLimits;
        set
        {
            if (value.IsBoundedBelow) Ensure.NonNegative(value.Min);
            if (value.IsBoundedAbove) Ensure.NonNegative(value.Max);
            _lengthLimits = value;
        }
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
        _axis = CreateAxis();
        _length = Length;
        _spring = SpringCoefficients2D.Create(FrequencyHertz, DampingRatio, deltaSeconds);
    }

    public void SolveVelocity(float deltaSeconds)
    {
        if (!IsEnabled) return;
        var impulse = _spring.Impulse(_axis, _length - RestLength, _springImpulse);
        _springImpulse += impulse;
        _axis.ApplyVelocity(impulse);
        _axis.SolveLimits(_length, LengthLimits, deltaSeconds, ref _lowerImpulse, ref _upperImpulse);
    }

    public bool SolvePosition(float deltaSeconds) => IsEnabled && CreateAxis().CorrectPosition(ConstraintMath1D.EvaluateLimit(LengthLimits, Length).Error);

    private JointAxis2D CreateAxis()
    {
        var firstAnchor = FirstWorldAnchor;
        var secondAnchor = SecondWorldAnchor;
        var delta = secondAnchor - firstAnchor;
        var direction = delta.LengthSquared() > 1e-8f ? Vector2f.Normalize(delta) : Vector2f.UnitX;
        // length' = n dot (attachmentVelocityB - attachmentVelocityA).
        // Attachment velocity includes w x r; a force at the attachment also produces r x force torque.
        return new(First, Second, direction,
            (firstAnchor - First.WorldCenterOfMass).Cross(direction),
            (secondAnchor - Second.WorldCenterOfMass).Cross(direction));
    }
}
