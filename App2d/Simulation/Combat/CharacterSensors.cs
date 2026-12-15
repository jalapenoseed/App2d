using App2d.Core;
using App2d.Core.Collision;

namespace App2d.Simulation.Combat;

internal static class CharacterSensors
{
    public static Collider2D Register(CollisionSystem2D system, CharacterCollider definition, CollisionMask role, EntityId2D owner, Faction side)
    {
        var sensor = system.AddCollider(definition.Shape, ColliderMobility2D.Dynamic);
        sensor.IsSensor = true;
        sensor.EntityId = owner;
        sensor.IsEnabled = false;
        (sensor.CollisionLayer, sensor.CollisionMask) = Layers.Filter(role, side);
        return sensor;
    }
}
