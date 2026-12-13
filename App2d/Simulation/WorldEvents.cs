using App2d.Core;
using App2d.Simulation.Combat;

namespace App2d.Simulation;

/// <summary>Something that happened during one tick of a <see cref="World"/>, for whoever draws it and plays its sounds. Positions are where it happened, even when its source moved later in the tick.</summary>
public abstract record WorldEvent;

public sealed record PlayerJumped : WorldEvent;
public sealed record PlayerAirJumped(Vector2f Position) : WorldEvent;
public sealed record PlayerLanded(float ImpactSpeed) : WorldEvent;
public sealed record PlayerStepped : WorldEvent;
public sealed record PlayerDamaged : WorldEvent;
public sealed record PlayerBlocked(Vector2f Position) : WorldEvent;
public sealed record PlayerDied : WorldEvent;
public sealed record PlayerRespawned(Vector2f Position) : WorldEvent;
public sealed record GoalReached : WorldEvent;
public sealed record CheckpointActivated(long CheckpointId, int HitPoints, Vector2f Position) : WorldEvent;
/// <summary>A hit that was accepted: the target took the damage.</summary>
public sealed record DamageDealt(CombatDamage Damage) : WorldEvent;
/// <summary>A named moment of an enemy's action or of something it threw: a swing, a shot, an impact. Mostly sounds.</summary>
public sealed record EnemyCue(EntityId2D EnemyId, Vector2f Position, string Cue) : WorldEvent;

public enum AttackKind
{
    Melee, Downward, Shot, Punch, Throw
}

/// <summary>Something the player's sword, bow, throw or spells did.</summary>
public abstract record WeaponEvent(Vector2f Position) : WorldEvent;
public sealed record PlayerActionSound(Vector2f Position, string Sound) : WeaponEvent(Position);
public sealed record ChargeStarted(Vector2f Position) : WeaponEvent(Position);
public sealed record ChargeCancelled(Vector2f Position, float Progress) : WeaponEvent(Position);
public sealed record ArrowShot(Vector2f Position) : WeaponEvent(Position);
/// <summary>Something thrown left the hand.</summary>
public sealed record WeaponThrown(Vector2f Position) : WeaponEvent(Position);
/// <summary>An arrow or something thrown ended its flight; a pointed one sticks, another knocks.</summary>
public sealed record ShotLanded(Vector2f Position, bool Pointed) : WeaponEvent(Position);
public sealed record SwordImpact(Vector2f Position) : WeaponEvent(Position);
public sealed record HealStarted(Vector2f Position) : WeaponEvent(Position);
public sealed record HealCancelled(Vector2f Position) : WeaponEvent(Position);
public sealed record HealCompleted(Vector2f Position, int Amount) : WeaponEvent(Position);
public sealed record EnergyBlastFired(Vector2f Position) : WeaponEvent(Position);
public sealed record EnergyBlastImpact(Vector2f Position) : WeaponEvent(Position);
public sealed record StickyBlastFired(Vector2f Position) : WeaponEvent(Position);
public sealed record StickyBlastFizzled(Vector2f Position) : WeaponEvent(Position);
public sealed record StickyBlastDetonated(Vector2f Position, EntityId2D TargetId) : WeaponEvent(Position);
