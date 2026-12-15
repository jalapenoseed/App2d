using App2d.Animation;
using App2d.Core;
using App2d.Core.Characters;
using App2d.Core.Collision;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Validation;
using App2d.Simulation.Combat;

namespace App2d.Simulation.Enemies;

/// <summary>One character's own copy of one of its colliders, registered in the collision system. It is made once and then only moved.</summary>
public sealed class PlacedCollider
{
    internal PlacedCollider(CharacterCollider definition, CollisionMask role, Collider2D collider)
    {
        Definition = definition;
        Role = role;
        Collider = collider;
    }

    public CharacterCollider Definition { get; }
    /// <summary>The single lane-0 role bit (<see cref="CollisionMask.Hurt"/>, <see cref="CollisionMask.Guard"/>, or <see cref="CollisionMask.Attack"/>) this sensor serves.</summary>
    public CollisionMask Role { get; }
    public Collider2D Collider { get; }
    /// <summary>What it does to what it touches, when it is an attack collider.</summary>
    public Attack? Attack => Collider.UserData as Attack;
    public string Name => Definition.Name;
    public bool Enabled => Collider.IsEnabled;
    public Rect2f Bounds => Collider.WorldBounds;

    internal void Place(Similarity2D pose) => Collider.Pose = pose;

    internal void SetEnabled(bool enabled) => Collider.IsEnabled = enabled;
}

/// <summary>
/// The pose-driven combat sensors of one character in the world. Registered once from <see cref="Combatant.AllColliders"/>,
/// and <see cref="Sync"/> moves and enables them from its pose every step.
/// </summary>
public sealed class CharacterColliders
{
    private static readonly CollisionMask[] Roles = [CollisionMask.Hurt, CollisionMask.Guard, CollisionMask.Attack, CollisionMask.Trigger];

    private readonly List<PlacedCollider> _all = [];
    private readonly AttackExecution _attacks;
    private bool _active = true;

    /// <param name="scale">Turns the skeleton's units into the collision system's.</param>
    /// <param name="prepare">Fills in what every attack of this character shares: its knockback and what happens when it lands.</param>
    /// <param name="side">Which team lane these colliders occupy.</param>
    /// <param name="includedRoles">Optional subset of lane-0 role bits to register (defaults to all roles).</param>
    public CharacterColliders(
        Combatant character,
        CollisionSystem2D system,
        EntityId2D owner,
        float scale = 1,
        Action<Attack>? prepare = null,
        Faction side = Faction.Enemy,
        CollisionMask includedRoles = default)
    {
        Ensure.Positive(scale);
        Character = character;
        Owner = owner;
        Scale = scale;
        var filter = includedRoles.IsEmpty ? CollisionMask.All : includedRoles;
        _attacks = new(system, owner, side, prepare);
        foreach (var definition in character.AllColliders)
        {
            var activeBits = definition.Collision & filter;
            if (activeBits.IsEmpty) continue;
            foreach (var role in Roles)
            {
                if (!activeBits.Overlaps(role)) continue;
                var collider = role == CollisionMask.Attack
                    ? _attacks.Register(definition).Collider
                    : CharacterSensors.Register(system, definition, role, owner, side);
                if (role == CollisionMask.Guard) HasGuard = true;
                _all.Add(new(definition, role, collider));
            }
        }
    }

    public Combatant Character { get; }
    public EntityId2D Owner { get; }
    public float Scale { get; }
    public bool HasGuard { get; }
    public HitLedger Ledger => _attacks.Ledger;
    public IReadOnlyList<PlacedCollider> All => _all;

    public PlacedCollider? Find(string name, CollisionMask role = default) =>
        _all.FirstOrDefault(c => c.Definition.Matches(name) && (role.IsEmpty || c.Role == role));

    /// <summary>
    /// Places every collider from the pose and sets which are on for this step: an attack collider while one of the action's
    /// hits is open on it, carrying that hit; the guard by <paramref name="guardUp"/>; hurtboxes while the character is alive.
    /// </summary>
    internal void Sync(CharacterPose pose, List<HitWindow>? activeHits, in ActionClock step, Vector2f from, bool alive, bool guardUp = true)
    {
        _attacks.Disable();
        if (_active && alive && activeHits is not null)
        {
            foreach (var hit in activeHits) _attacks.Place(step, hit, from, pose, Scale);
        }

        foreach (var placed in _all)
        {
            // Keep inactive bounds available to callers inspecting the character.
            if (placed.Role == CollisionMask.Attack && placed.Enabled) continue;
            placed.Place(placed.Definition.Place(pose, Scale));
            if (placed.Role != CollisionMask.Attack)
            {
                var enable = _active && alive && placed.Role != CollisionMask.Trigger &&
                    (placed.Role != CollisionMask.Guard || guardUp);
                placed.SetEnabled(enable);
            }
        }
    }

    /// <summary>Places passive (non-attack) colliders such as hero hurtboxes directly from a pose.</summary>
    internal void SyncPassive(CharacterPose pose, bool alive, bool guardUp = false)
    {
        foreach (var placed in _all)
        {
            if (placed.Role == CollisionMask.Attack) continue;
            placed.Place(placed.Definition.Place(pose, Scale));
            var enable = _active && alive && placed.Role != CollisionMask.Trigger &&
                (placed.Role != CollisionMask.Guard || guardUp);
            placed.SetEnabled(enable);
        }
    }

    /// <summary>Off, the colliders stay registered but disabled until the next <see cref="Sync"/>.</summary>
    public void SetActive(bool active)
    {
        _active = active;
        if (!active)
        {
            _attacks.Disable();
            foreach (var placed in _all) placed.SetEnabled(false);
        }
    }
}
