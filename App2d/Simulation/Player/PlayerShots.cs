using App2d.Core;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Simulation.Combat;
using System.Collections.Immutable;

namespace App2d.Simulation.Player;

/// <summary>
/// What the player has shot or thrown that is still in flight. Each launch says what it is; a projectile's lengths are
/// <paramref name="scale"/> world units each. One that lands, or cannot leave because a wall is in the way, is reported with
/// where and whether it was pointed.
/// </summary>
internal sealed class PlayerShots(EntityIdAllocator2D ids, CollisionSystem2D collision, EntityId2D owner, CollisionMask worldLayer, float scale, Action<Vector2f, bool, AttackLanding?> landed)
{
    private readonly EntityIdSequence2D _ids = new(ids, 1 << 20);
    private readonly Shots _shots = new(collision, owner, Faction.Player, static (shot, _) => new(shot.Velocity.X < 0 ? -450f : 450f, 140f),
        (shot, contact) => landed(shot.Position, shot.Pointed, contact));
    private readonly List<CollisionOverlap2D> _overlaps = [];

    /// <summary>The shots in flight, oldest first.</summary>
    public IReadOnlyList<Shot> Flying => _shots.Flying;

    /// <summary>The shots in flight, for drawing them. Asked every tick, so with none in flight it allocates nothing.</summary>
    public ImmutableArray<ShotState> Capture()
    {
        var flying = _shots.Flying;
        if (flying.Count == 0)
        {
            return [];
        }

        var states = ImmutableArray.CreateBuilder<ShotState>(flying.Count);
        for (var i = 0; i < flying.Count; i++)
        {
            var shot = flying[i];
            states.Add(new(shot.Id, shot.Position, shot.Velocity, shot.Origin));
        }

        return states.MoveToImmutable();
    }

    /// <summary>Adds the hit box of every shot in flight.</summary>
    public void AppendActiveHitboxes(List<Collider2D> hitboxes)
    {
        var flying = _shots.Flying;
        for (var i = 0; i < flying.Count; i++) hitboxes.Add(flying[i].Collider);
    }

    public void Update(float deltaSeconds) => _shots.Advance(deltaSeconds);

    /// <summary>Launches a projectile from <paramref name="origin"/> the way the player faces, at its speed and rising by its loft.</summary>
    public void Launch(Projectile projectile, Vector2f owner, Vector2f origin, float direction)
    {
        // Nothing starts its flight beyond a thin wall the reach to the launch point crosses.
        var length = projectile.Size.X * scale;
        var offset = origin - owner;
        var reach = AxisAlignedRectangle2D.FromSize(Math.Abs(offset.X) + length, 4);
        var reachPose = Similarity2D.FromTranslation(owner + new Vector2f(offset.X * .5f, offset.Y));
        if (collision.Overlap(reach, reachPose, _overlaps, worldLayer, includeSensors: false) > 0)
        {
            landed(origin, projectile.Pointed, null);
            return;
        }

        _shots.Launch(projectile, scale, origin + new Vector2f(direction * length * 0.5f, 0f), new Vector2f(direction * projectile.Speed, projectile.Loft) * scale, origin, _ids.Next());
    }

    public void Reset() => _shots.Clear();
}
