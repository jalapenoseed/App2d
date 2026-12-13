using App2d.Core;
using App2d.Core.Collision;
using App2d.Simulation.Combat;
using System.Collections.Immutable;

namespace App2d.Simulation.Player;

/// <summary>Flies harmless embers and keeps their fuses in simulation time after contact.</summary>
internal sealed class StickyBlasts
{
    private readonly record struct Charge(ICombatant Target, Vector2f LocalPosition, double Remaining)
    {
        public Vector2f Position => Target.Body.Pose.TransformPoint(LocalPosition);
    }

    private readonly Projectile _ember;
    private readonly Attack _detonation;
    private readonly float _fuseSeconds;
    private readonly Action<WeaponEvent> _publish;
    private readonly List<Charge> _charges = [];

    public StickyBlasts(EntityIdAllocator2D ids, CollisionSystem2D collision, EntityId2D owner, Faction faction,
        CollisionMask worldLayer, HeroCombat hero, SpellTuning tuning, Action<WeaponEvent> publish)
    {
        _ember = hero.BlastProjectile with { Strike = new(0) };
        _fuseSeconds = tuning.StickyBlastFuseSeconds;
        _publish = publish;
        _detonation = new(owner, faction) { Damage = tuning.StickyBlastDamage };
        _detonation.Knockback = target => Attack.Away(target, _detonation.From.X, 230f, 230f);
        Shots = new(ids, collision, owner, worldLayer, hero.WorldUnitsPerModelUnit, (position, _, contact) => Land(position, contact));
    }

    public PlayerShots Shots { get; }

    public void Launch(Vector2f owner, Vector2f origin, float facing)
    {
        _publish(new StickyBlastFired(origin));
        Shots.Launch(_ember, owner, origin, facing);
    }

    private void Land(Vector2f position, AttackLanding? contact)
    {
        if (contact is { Target: { } target, Blocked: false } landing)
        {
            var local = target.Body.Pose.InverseTransformPoint(landing.Position);
            _charges.Add(new(target, local, _fuseSeconds));
        }
        else
        {
            _publish(new StickyBlastFizzled(contact?.Position ?? position));
        }
    }

    public void DetonateDueCharges(Combat.Combat combat, float dt)
    {
        for (var i = 0; i < _charges.Count;)
        {
            var charge = _charges[i] with { Remaining = _charges[i].Remaining - dt };
            if (charge.Remaining > .000001)
            {
                _charges[i++] = charge;
                continue;
            }

            _charges.RemoveAt(i);
            var position = charge.Position;
            _detonation.From = position;
            _detonation.Sequence++;
            combat.DetonateOn(charge.Target, _detonation, position);
            _publish(new StickyBlastDetonated(position, charge.Target.Id));
        }
    }

    public ImmutableArray<StickyChargeState> Capture()
    {
        if (_charges.Count == 0) return [];
        var states = ImmutableArray.CreateBuilder<StickyChargeState>(_charges.Count);
        foreach (var charge in _charges)
        {
            states.Add(new(charge.Target.Id, charge.Position, Realf.Clamp01(1f - (float)(charge.Remaining / _fuseSeconds))));
        }
        return states.MoveToImmutable();
    }

    public void Reset()
    {
        Shots.Reset();
        _charges.Clear();
    }
}
