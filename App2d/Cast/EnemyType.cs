namespace App2d.Cast;

/// <summary>How a flying enemy flies: the height it hovers above its target, and its speeds when cruising, diving and skimming low.</summary>
/// <param name="ReadyDistance">How near its hovering place it must be before it attacks.</param>
public sealed record EnemyFlight(float HoverHeight = 3.2f, float Speed = 3, float DiveSpeed = 10, float LowSpeed = .8f, float ReadyDistance = .5f);

/// <summary>How an enemy moves and picks its fights. Lengths are in its character's units and speeds in those units per second.</summary>
public sealed record EnemyControl
{
    public float WalkSpeed { get; init; } = 1.5f;
    /// <summary>How near its target must be, sideways and in height, before it attacks.</summary>
    public float Range { get; init; } = 1.5f;
    public float VerticalRange { get; init; } = 2;
    /// <summary>The wait after an attack before the next.</summary>
    public float Cooldown { get; init; } = 1;
    /// <summary>How many actions it strings together, each going on to the last one's next, before that wait.</summary>
    public int Combo { get; init; } = 1;
    /// <summary>Stops at ledges and walls instead of walking off or into them.</summary>
    public bool RespectTerrain { get; init; }
    /// <summary>Backs away once when its target comes this near, for this long, then waits.</summary>
    public float RetreatRange { get; init; }
    public float RetreatSeconds { get; init; } = .35f;
    public float RetreatPause { get; init; } = .65f;
    /// <summary>The speed it rushes at during its attack, between the action's "rush" and "brake" cues, or these times without them.</summary>
    public float ChargeSpeed { get; init; }
    /// <summary>Starts a separate charge action outside melee range and within this distance. Zero uses the attack's own motion.</summary>
    public float ChargeRange { get; init; }
    public float ChargeStartSeconds { get; init; }
    public float ChargeEndSeconds { get; init; }
    public float BrakeSeconds { get; init; } = .3f;
    public EnemyFlight? Flight { get; init; }
}

/// <summary>
/// A kind of enemy: the character it is, how it behaves and how much it can take. A level places one by its
/// <see cref="Key"/>, which is its character's name; the level editor lists it by <see cref="Name"/>.
/// </summary>
public sealed record EnemyType(string Name, Combatant Character, EnemyControl Control)
{
    /// <summary>What a level calls this enemy.</summary>
    public string Key => Character.Name;
    /// <summary>The colour of its marker in the level editor.</summary>
    public Color4b EditorColor { get; init; } = new(215, 163, 72);
    public int Health { get; init; } = 3;
    /// <summary>
    /// What it fights with, bound to its actions as the player's weapon is to the player's: the weapon's speed, its damage
    /// and reach on a swing, and what it launches. Without one its actions play as they were made.
    /// </summary>
    internal WeaponDefinition? Weapon { get; init; }
    /// <summary>A knockback is divided by this.</summary>
    public float KnockbackResistance { get; init; } = 1;
    /// <summary>How long it looks hurt after a hit.</summary>
    public float HurtSeconds { get; init; } = .45f;
    /// <summary>How long a hit staggers it when it has no hit clip.</summary>
    public float StaggerSeconds { get; init; } = .3f;
    /// <summary>The index of the collider it guards with, or -1. The guard is up until the attack's <see cref="GuardOpenCue"/>.</summary>
    public int Guard { get; init; } = -1;
    public string GuardOpenCue { get; init; } = "guard-open";
    public string? BlockSound { get; init; } = "shield-block";
}
