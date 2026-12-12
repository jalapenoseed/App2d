namespace App2d.Core.Physics.Constraints;

/// <summary>A firm bearing: two local anchors coincide, while relative rotation is unrestricted.</summary>
public sealed class RevoluteJoint2D : AnchoredJoint2D, IPhysicsConstraint2D
{
    public RevoluteJoint2D(RigidBody2D first, RigidBody2D second, Vector2f firstLocalAnchor, Vector2f secondLocalAnchor) : base(first, second, firstLocalAnchor, secondLocalAnchor)
    {
    }

    public void SolveVelocity(float deltaSeconds)
    {
        if (!IsEnabled) return;
        var firstArm = FirstWorldAnchor - First.WorldCenterOfMass;
        var secondArm = SecondWorldAnchor - Second.WorldCenterOfMass;
        var relativeVelocity = Second.VelocityAtOffset(secondArm) - First.VelocityAtOffset(firstArm);
        var impulse = -JointMath2D.SolvePointMass(First, Second, firstArm, secondArm, relativeVelocity);
        JointMath2D.ApplyVelocity(First, Second, impulse, firstArm.Cross(impulse), secondArm.Cross(impulse));
    }

    public bool SolvePosition(float deltaSeconds)
    {
        if (!IsEnabled) return false;
        var firstAnchor = FirstWorldAnchor;
        var secondAnchor = SecondWorldAnchor;
        var error = secondAnchor - firstAnchor;
        if (error.LengthSquared() <= JointMath2D.PositionTolerance * JointMath2D.PositionTolerance) return false;
        if (error.LengthSquared() > 100f) error = Vector2f.Normalize(error) * 10f;
        var firstArm = firstAnchor - First.WorldCenterOfMass;
        var secondArm = secondAnchor - Second.WorldCenterOfMass;
        var impulse = -JointMath2D.SolvePointMass(First, Second, firstArm, secondArm, error);
        return JointMath2D.ApplyPosition(First, Second, impulse, firstArm.Cross(impulse), secondArm.Cross(impulse));
    }
}
