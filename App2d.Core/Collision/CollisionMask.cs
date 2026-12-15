using App2d.Core.Validation;

namespace App2d.Core.Collision;

/// <summary>
/// An immutable 32-bit set of collision layers. Bits 0..3 are shared world layers; bits 4..27 hold six 4-bit team lanes
/// (<see cref="Body"/>, <see cref="Hurt"/>, <see cref="Guard"/>, <see cref="Attack"/>), so assets can author team-neutral role
/// bits in lane 0 and shift them into any team's lane via <see cref="ForTeam"/>.
/// </summary>
public readonly record struct CollisionMask
{
    private const int TeamBaseBit = 4;
    private const int TeamStride = 4;
    private const int MaxTeams = 6;
    private const uint RoleLaneMask = 0xFu << TeamBaseBit;

    private readonly uint _bits;

    private CollisionMask(uint bits) => _bits = bits;

    public static CollisionMask None => default;
    public static CollisionMask All => new(uint.MaxValue);
    public static CollisionMask DefaultLayer => new(1u);
    public static CollisionMask Trigger => new(1u << 1);

    /// <summary>Team-lane role bit for terrain movement bodies (lane 0 template).</summary>
    public static CollisionMask Body => new(1u << (TeamBaseBit + 0));
    /// <summary>Team-lane role bit for surfaces that can take damage (lane 0 template).</summary>
    public static CollisionMask Hurt => new(1u << (TeamBaseBit + 1));
    /// <summary>Team-lane role bit for shields and blocking surfaces (lane 0 template).</summary>
    public static CollisionMask Guard => new(1u << (TeamBaseBit + 2));
    /// <summary>Team-lane role bit for active strikes and projectiles (lane 0 template).</summary>
    public static CollisionMask Attack => new(1u << (TeamBaseBit + 3));
    /// <summary>All combat role bits in lane 0 (<see cref="Hurt"/>, <see cref="Guard"/>, <see cref="Attack"/>).</summary>
    public static CollisionMask CombatRoles => Hurt | Guard | Attack;

    public bool IsEmpty => _bits == 0;
    public uint Bits => _bits;

    /// <summary>A set containing a single layer, numbered from 0 to 31.</summary>
    public static CollisionMask Layer(int index) => new(1u << Ensure.Index(index, 32));

    /// <summary>Shifts lane-0 team role bits into <paramref name="team"/>'s 4-bit lane while keeping global/tag bits intact.</summary>
    public CollisionMask ForTeam(int team)
    {
        var shift = Ensure.Index(team, MaxTeams) * TeamStride;
        var roles = (_bits & RoleLaneMask) << shift;
        return new((_bits & ~RoleLaneMask) | roles);
    }

    /// <summary>Whether this set includes every requested layer.</summary>
    public bool Contains(CollisionMask layers) => (_bits & layers._bits) == layers._bits;

    /// <summary>Whether the two sets share any layer.</summary>
    public bool Overlaps(CollisionMask other) => (_bits & other._bits) != 0;

    public CollisionMask With(CollisionMask layers) => new(_bits | layers._bits);
    public CollisionMask Without(CollisionMask layers) => new(_bits & ~layers._bits);
    public CollisionMask Intersect(CollisionMask other) => new(_bits & other._bits);
    public CollisionMask SymmetricDifference(CollisionMask other) => new(_bits ^ other._bits);

    public static CollisionMask BitwiseOr(CollisionMask left, CollisionMask right) => left.With(right);
    public static CollisionMask BitwiseAnd(CollisionMask left, CollisionMask right) => left.Intersect(right);
    public static CollisionMask operator |(CollisionMask left, CollisionMask right) => left.With(right);
    public static CollisionMask operator &(CollisionMask left, CollisionMask right) => left.Intersect(right);
}
