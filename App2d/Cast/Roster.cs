using App2d.Cast.Clips;
using App2d.Core.Animation;
using App2d.Core.Geometry.Shapes;
using App2d.Simulation.Player;
using System.Collections.Immutable;

namespace App2d.Cast;

/// <summary>
/// The game's cast: the player and every kind of enemy. Each is a skeleton, what is drawn on it, the clips it plays, its
/// actions with their hits, and the shapes that follow it. Lengths are in the skeleton's units, about 1.8 for a standing
/// person. Register an enemy's key and factory in <c>EnemyDefinitions</c> to make it available to levels and the map editor.
/// </summary>
public static partial class Roster
{
    private static readonly (string Key, Func<GameResources, EnemyType> Create)[] EnemyDefinitions =
    [
        (SpearGuardKey, CreateSpearGuard),
        (StalkerPestKey, _ => CreateStalkerPest()),
        (CinderArcherKey, CreateCinderArcher),
        (MaulBruteKey, CreateMaulBrute),
        (ClubCavemanKey, CreateClubCaveman),
        (RockThrowerKey, CreateRockThrower),
        (BabyTriceratopsKey, _ => CreateBabyTriceratops()),
        (ShieldDefenderKey, CreateShieldDefender),
        (SwordsmanKey, CreateSwordsman),
        (WingedThrowerKey, CreateWingedThrower),
        (WingedCentaurKey, resources => CreateCentaur(resources, WeaponId.Bow, winged: true)),
        (FlyingPterosaurKey, _ => CreateFlyingPterosaur()),
        (CentaurKey, resources => CreateCentaur(resources, WeaponId.Spear)),
        (CentaurArcherKey, resources => CreateCentaur(resources, WeaponId.Bow)),
    ];

    private static readonly Lazy<EnemyType[]> AllEnemies = new(() => [.. EnemyDefinitions.Select(definition => ResolveEnemy(definition.Key))]);

    internal static void RegisterCharacters(GameResources resources)
    {
        resources.Register(HeroKey, () => CreateHero(resources), source: "Roster.Hero.cs");
        foreach (var (key, create) in EnemyDefinitions)
        {
            resources.Register(key, () => create(resources), source: nameof(Roster));
        }
    }

    /// <summary>Every kind of enemy.</summary>
    public static IReadOnlyList<EnemyType> Enemies => AllEnemies.Value;

    /// <summary>The kind of enemy a level calls by this key, or null when there is none.</summary>
    public static EnemyType? Enemy(string key)
    {
        foreach (var definition in EnemyDefinitions)
        {
            if (definition.Key == key) return ResolveEnemy(key);
        }
        return null;
    }

    private static EnemyType ResolveEnemy(string key) => GameResources.Shared.Get<EnemyType>(key);

    /// <summary>
    /// The three-swing sword combo for anyone on the standard person skeleton: each swing goes on to the next, and its hit is
    /// the blade shape of the same number. The shapes go first among the character's colliders.
    /// </summary>
    private static (ImmutableArray<CharacterAction> Actions, ImmutableArray<CharacterCollider> Colliders) SwordCombo(Strike blade)
    {
        CharacterAction Swing(string name, SkeletonClip2D clip, int collider, string next, SkeletonClip2D recovery) => new(name, clip)
        {
            Hits = [Hit("blade", clip, "strike", "recover", collider, blade)],
            Cues = [Cue("swing", clip, "strike", "swing")],
            Next = next,
            Recovery = recovery,
        };
        return (
        [
            Swing("attack", HeroClips.SwordSideCut, 0, "follow-up", HeroClips.SwordPutAway),
            Swing("follow-up", HeroClips.SwordBackhand, 1, "forehand", HeroClips.SwordPutAwayBackhand),
            Swing("forehand", HeroClips.SwordForehand, 2, "follow-up", HeroClips.SwordPutAway),
        ],
        [
            CharacterCollider.OnBody("attack-blade", ColliderUse.Attack, Rectangle2D.FromSize(1.274f, .667f), new(1.143f, .874f)),
            CharacterCollider.OnBody("follow-up-blade", ColliderUse.Attack, Rectangle2D.FromSize(1.342f, .559f), new(.937f, .946f)),
            CharacterCollider.OnBody("forehand-blade", ColliderUse.Attack, Rectangle2D.FromSize(1.524f, .667f), new(1.018f, .874f)),
        ]);
    }

    /// <summary>A hit that is open between two of its clip's markers.</summary>
    private static HitWindow Hit(string group, SkeletonClip2D clip, string from, string to, int collider, Strike strike) =>
        new(group, clip.Marker(from)!.Value, clip.Marker(to)!.Value, collider, strike);

    /// <summary>Something that happens at one of its clip's markers.</summary>
    private static ActionCue Cue(string name, SkeletonClip2D clip, string marker, string? sound = null) => new(name, clip.Marker(marker)!.Value, sound);
}
