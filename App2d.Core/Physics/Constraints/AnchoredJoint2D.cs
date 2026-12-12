namespace App2d.Core.Physics.Constraints;

/// <summary>What every joint between two bodies shares: a point fixed in each body, and whether the joint is on.</summary>
public abstract class AnchoredJoint2D
{
    protected AnchoredJoint2D(RigidBody2D first, RigidBody2D second, Vector2f firstLocalAnchor, Vector2f secondLocalAnchor)
    {
        JointMath2D.Validate(first, second, firstLocalAnchor, secondLocalAnchor);
        First = first;
        Second = second;
        FirstLocalAnchor = firstLocalAnchor;
        SecondLocalAnchor = secondLocalAnchor;
    }

    public RigidBody2D First { get; }
    public RigidBody2D Second { get; }
    public Vector2f FirstLocalAnchor { get; }
    public Vector2f SecondLocalAnchor { get; }
    public Vector2f FirstWorldAnchor => JointMath2D.Anchor(First, FirstLocalAnchor);
    public Vector2f SecondWorldAnchor => JointMath2D.Anchor(Second, SecondLocalAnchor);
    public bool IsEnabled { get; set; } = true;
}
