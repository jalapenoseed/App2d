using App2d.Core;
using App2d.Core.Collision;
using App2d.Core.Collision.Filtering;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Validation;
using App2d.Core.Geometry.Primitives.Operations;

namespace App2d.Simulation.Combat;

/// <summary>
/// What an attack collider does to what it touches. Every collider that can hurt something carries one as its
/// <see cref="Collider2D.UserData"/>: a sword swing, an enemy's club, an arrow in flight. Its owner keeps it up to date and
/// switches the collider on while the attack is live; <see cref="Combat.Resolve"/> does the rest.
/// </summary>
public sealed class Attack(EntityId2D attacker, Faction faction, HitLedger? ledger = null)
{
    /// <summary>Who is attacking: the one credited with the hit.</summary>
    public EntityId2D Attacker { get; } = attacker.IsValid ? attacker : throw Ensure.CreateInvalid("An attack needs a valid attacker.", nameof(attacker));
    public Faction Faction { get; } = faction;
    /// <summary>Which swing or shot this is. With a ledger, one sequence lands on each target once per <see cref="Group"/>, however long they touch.</summary>
    public int Sequence { get; set; }
    public string Group { get; set; } = "";
    /// <summary>Zero permits contact and guard handling without applying damage.</summary>
    public int Damage { get; set; } = 1;
    public ImpactKind Impact { get; set; }
    /// <summary>The sound it makes when it lands, when it has one of its own.</summary>
    public string? Sound { get; set; }
    /// <summary>Where it comes from: the side a guard has to face to stop it.</summary>
    public Vector2f From { get; set; }
    /// <summary>The way the blow travels, for what is drawn at the contact. Zero uses the knockback's direction.</summary>
    public Vector2f Direction { get; set; }
    public Func<ICombatant, Vector2f> Knockback { get; set; } = static _ => Vector2f.Zero;
    /// <summary>Called for each thing the attack lands on, in the tick it lands.</summary>
    public Action<AttackLanding>? Landed { get; set; }

    internal bool TryHit(EntityId2D target) => ledger?.TryHit(Sequence, Group, target) ?? true;

    /// <summary>A knockback up and away from where the blow came from.</summary>
    public static Vector2f Away(ICombatant target, float fromX, float horizontal = 220f, float vertical = 170f)
    {
        float direction = MathF.Sign(target.Position.X - fromX);
        if (direction == 0f)
        {
            direction = target is Player.Player player ? -player.Facing : 1f;
        }

        return new(direction * horizontal, vertical);
    }
}

/// <summary>
/// One attack landing on one thing: a combatant, or the world when <see cref="Target"/> is null. A guard that took it
/// instead of the body is <see cref="Blocked"/>; a target that shrugged it off (invulnerable, say) is not <see cref="Damaged"/>.
/// </summary>
public readonly record struct AttackLanding(Attack Attack, ICombatant? Target, Vector2f Position, bool Blocked, bool Damaged);

/// <summary>Remembers whom one attacker has hit, so one swing reaches each target once per hit group, however long the overlap lasts.</summary>
public sealed class HitLedger
{
    private readonly HashSet<(string Group, EntityId2D Target)> _hits = [];
    private int _sequence;

    public bool TryHit(int sequence, string group, EntityId2D target)
    {
        // Only the current swing's hits are kept, so a new swing number starts the ledger over.
        if (sequence != _sequence)
        {
            _hits.Clear();
            _sequence = sequence;
        }

        return _hits.Add((group, target));
    }

    public void Clear() => _hits.Clear();
}

/// <summary>
/// Turns touching colliders into hits. Nothing asks "did my sword reach an enemy": every attack collider is registered in
/// the collision system on its side's attack layer, every place a combatant can be hit or can guard is on a layer those
/// attacks are masked to meet, and once a tick <see cref="Resolve"/> reads the touching pairs and settles each one.
/// </summary>
public sealed class Combat(CollisionSystem2D collision, Combatants combatants)
{
    private readonly CollisionSystem2D _collision = Ensure.RequireNotNull(collision);
    private readonly List<CollisionPair2D> _touches = [];
    private readonly List<Reach> _reaches = [];
    private readonly AttackPairs _attackPairs = new();

    public Combatants Combatants { get; } = Ensure.RequireNotNull(combatants);
    public int DefeatedEnemies { get; private set; }
    public event Action<CombatDamage>? DamageResolved;

    /// <summary>
    /// Settles every attack that touches something this tick. An attack reaches a target once, however many of its
    /// colliders it crosses; a guard it touches from the side the guard faces takes it instead of the body. The player's
    /// attacks go first, so an enemy struck out of its swing does not land that swing in the same tick, and a combatant
    /// comes before the world, so an arrow that reaches a wall and an enemy together hits the enemy.
    /// </summary>
    public void Resolve()
    {
        _collision.CollectContacts(_touches, _attackPairs);
        _reaches.Clear();
        foreach (var touch in _touches)
        {
            var (attack, other) = touch.First.UserData is Attack ? (touch.First, touch.Second) : (touch.Second, touch.First);
            var guard = other.CollisionLayer.Contains(Layers.EnemyGuard) || other.CollisionLayer.Contains(Layers.PlayerGuard);
            var index = FindReach(attack, other.EntityId);
            if (index < 0)
            {
                _reaches.Add(new(attack, other.EntityId, guard ? null : other, guard ? other : null));
            }
            else if (guard)
            {
                _reaches[index] = _reaches[index] with { Guard = _reaches[index].Guard ?? other };
            }
            else
            {
                _reaches[index] = _reaches[index] with { Body = _reaches[index].Body ?? other };
            }
        }

        for (var turn = 0; turn < 4; turn++)
        {
            // Index by index: a landing may stagger an enemy or stop an arrow, but never adds a reach.
            for (var index = 0; index < _reaches.Count; index++)
            {
                var reach = _reaches[index];
                var attack = (Attack)reach.Attack.UserData!;
                var target = Combatants.Find(reach.Target);
                if (turn == (attack.Faction == Faction.Player ? 0 : 2) + (target is null ? 1 : 0))
                {
                    Land(reach, attack, target);
                }
            }
        }
    }

    private int FindReach(Collider2D attack, EntityId2D target)
    {
        for (var index = 0; index < _reaches.Count; index++)
        {
            if (ReferenceEquals(_reaches[index].Attack, attack) && _reaches[index].Target == target)
            {
                return index;
            }
        }

        return -1;
    }

    private void Land(Reach reach, Attack attack, ICombatant? target)
    {
        // Something earlier this tick ended it: the arrow already hit, or its owner was struck out of the swing.
        if (!reach.Attack.IsEnabled)
        {
            return;
        }

        var bounds = reach.Attack.WorldBounds;
        if (target is null)
        {
            attack.Landed?.Invoke(new(attack, null, bounds.OverlapCenter(reach.Body!.WorldBounds), false, false));
            return;
        }

        if (!target.IsAlive || target.Faction == attack.Faction)
        {
            return;
        }

        var blocked = reach.Guard is not null && target.GuardFaces(attack.From);
        if ((!blocked && reach.Body is null) || !attack.TryHit(target.Id))
        {
            return;
        }

        var position = bounds.OverlapCenter((blocked ? reach.Guard! : reach.Body!).WorldBounds);
        var damaged = false;
        if (blocked)
        {
            target.OnBlocked(position);
        }
        else if (attack.Damage != 0)
        {
            damaged = Damage(target, attack, position);
        }

        attack.Landed?.Invoke(new(attack, target, position, blocked, damaged));
    }

    /// <summary>Resolves damage from a charge already attached by an unblocked contact.</summary>
    internal void DetonateOn(ICombatant target, Attack attack, Vector2f position)
    {
        if (target.IsAlive && target.Faction != attack.Faction && ReferenceEquals(Combatants.Find(target.Id), target))
            Damage(target, attack, position);
    }

    private bool Damage(ICombatant target, Attack attack, Vector2f position)
    {
        var knockback = attack.Knockback(target);
        var wasAlive = target.IsAlive;
        if (!target.TakeDamage(attack.Damage, knockback))
        {
            return false;
        }

        var killed = wasAlive && !target.IsAlive;
        if (killed && target.Faction == Faction.Enemy)
        {
            DefeatedEnemies++;
        }

        var direction = attack.Direction == Vector2f.Zero ? knockback : attack.Direction;
        if (direction.LengthSquared() > 0)
        {
            direction = Vector2f.Normalize(direction);
        }

        DamageResolved?.Invoke(new CombatDamage(target.Id, target.Faction, target.Position, killed)
        {
            Contact = new CombatContact(attack.Attacker, attack.Sequence, position, direction, attack.Impact)
        });
        return true;
    }

    /// <summary>One attack collider and the one thing it reaches: where it can be hurt, its guard, or both.</summary>
    private readonly record struct Reach(Collider2D Attack, EntityId2D Target, Collider2D? Body, Collider2D? Guard);

    private sealed class AttackPairs : IPairFilter2D<Collider2D>
    {
        public bool ShouldTest(Collider2D first, Collider2D second) => first.UserData is Attack || second.UserData is Attack;
    }
}
