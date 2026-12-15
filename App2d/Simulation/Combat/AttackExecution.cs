using App2d.Core;
using App2d.Core.Characters;
using App2d.Core.Collision;
using App2d.Animation;

namespace App2d.Simulation.Combat;

/// <summary>One character's reusable attack sensors. Each open window carries its own strike,
/// while the shared ledger limits each hit group to one landing per target and action.</summary>
internal sealed class AttackExecution(CollisionSystem2D system, EntityId2D owner, Faction side, Action<Attack>? prepare)
{
    internal readonly record struct Sensor(CharacterCollider Definition, Collider2D Collider, Attack Attack);

    private readonly List<Sensor> _pool = [];
    public List<Sensor> Active { get; } = [];
    public HitLedger Ledger { get; } = new();

    public Sensor Register(CharacterCollider definition)
    {
        var collider = CharacterSensors.Register(system, definition, CollisionMask.Attack, owner, side);
        var attack = new Attack(owner, side, Ledger);
        prepare?.Invoke(attack);
        collider.UserData = attack;
        var sensor = new Sensor(definition, collider, attack);
        _pool.Add(sensor);
        return sensor;
    }

    private Sensor Acquire(CharacterCollider definition)
    {
        // A long step can cross two different groups on the very same collider.
        foreach (var sensor in _pool)
        {
            if (!sensor.Collider.IsEnabled && ReferenceEquals(sensor.Definition, definition)) return sensor;
        }
        return Register(definition);
    }

    public void Disable()
    {
        foreach (var sensor in Active) sensor.Collider.IsEnabled = false;
        Active.Clear();
    }

    public void Place(in ActionClock step, HitWindow hit, Vector2f from, CharacterPose pose, float scale,
        bool? bodyMirror = null, Vector2f direction = default)
    {
        foreach (var definition in step.Resolved.Colliders)
        {
            if (!definition.Collision.Overlaps(CollisionMask.Attack) || !definition.Matches(hit.Collider)) continue;
            var sensor = Acquire(definition);
            var attack = sensor.Attack;
            attack.Sequence = step.Sequence;
            attack.Group = hit.Group;
            attack.Damage = hit.Strike.Damage;
            attack.Sound = hit.Strike.Sound;
            attack.Impact = hit.Strike.Sword ? ImpactKind.Sword : ImpactKind.Generic;
            attack.From = from;
            attack.Direction = direction;
            sensor.Collider.Pose = definition.Place(pose, scale, bodyMirror);
            sensor.Collider.IsEnabled = true;
            Active.Add(sensor);
        }
    }
}
