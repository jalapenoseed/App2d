using App2d.Cast.Clips;
using App2d.Cast.Stalker;
using App2d.Core.Animation;
using App2d.Core.Collision;
using App2d.Core.Geometry.Shapes;
using App2d.Cast.Skeletons;

namespace App2d.Cast;

/// <summary>The enemies that are not people: a three-legged pest, a quadruped and a flier.</summary>
public static partial class Roster
{
    private const string StalkerPestKey = "stalker-pest";
    private const string BabyTriceratopsKey = "baby-triceratops";
    private const string FlyingPterosaurKey = "pterosaur";

    /// <summary>A three-legged pest that lunges with its stinger.</summary>
    public static EnemyType StalkerPest => ResolveEnemy(StalkerPestKey);

    private static EnemyType CreateStalkerPest()
    {
        var character = new Combatant
        {
            Name = StalkerPestKey,
            Skeleton = StalkerSkeleton.Skeleton,
            Body = StalkerBody.Body,
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = StalkerClips.StalkerIdle,
                ["walk"] = StalkerClips.StalkerWalk,
                ["hit"] = StalkerClips.StalkerHit,
                ["death"] = StalkerClips.StalkerDeath,
            },
            Actions =
            [
                new("attack", StalkerClips.StalkerLunge) { Hits = [Hit("sting", StalkerClips.StalkerLunge, "strike", "recover", "sting", new())], Cues = [Cue("bite", StalkerClips.StalkerLunge, "strike", "bite")] },
            ],
            Movement = Rectangle2D.FromSize(1, 1.1f, new(0, .55f)),
            Colliders =
            [
                CharacterCollider.OnMount("sting", CollisionMask.Attack, Circle2D.Create(.16f), StalkerSkeleton.Stinger),
            ],
        };
        return new("Stalker pest", character, new() { WalkSpeed = .6f, Range = 1.05f, Cooldown = 1.4f }) { Health = 2, EditorColor = new(142, 205, 92) };
    }

    /// <summary>A baby triceratops that lowers its head and charges.</summary>
    public static EnemyType BabyTriceratops => ResolveEnemy(BabyTriceratopsKey);

    private static EnemyType CreateBabyTriceratops()
    {
        var character = new Combatant
        {
            Name = BabyTriceratopsKey,
            Skeleton = QuadrupedSkeleton.Baby,
            Body = QuadrupedBodies.BabyTriceratops,
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = BabyTriceratopsClips.BabyTriceratopsIdle,
                ["walk"] = BabyTriceratopsClips.BabyTriceratopsWalk,
                ["run"] = BabyTriceratopsClips.BabyTriceratopsRun,
                ["scrape"] = BabyTriceratopsClips.BabyTriceratopsScrape,
                ["head-down"] = BabyTriceratopsClips.BabyTriceratopsHeadDown,
                ["rush"] = BabyTriceratopsClips.BabyTriceratopsRush,
                ["brake"] = BabyTriceratopsClips.BabyTriceratopsBrake,
                ["recover"] = BabyTriceratopsClips.BabyTriceratopsRecover,
                ["hit"] = BabyTriceratopsClips.BabyTriceratopsHit,
                ["death"] = BabyTriceratopsClips.BabyTriceratopsDeath,
            },
            Actions =
            [
                new("attack", BabyTriceratopsClips.BabyTriceratopsCharge)
                {
                    Hits = [Hit("horns", BabyTriceratopsClips.BabyTriceratopsCharge, "rush", "brake", "horns", new(3, "hit"))],
                    Cues = [Cue("scrape", BabyTriceratopsClips.BabyTriceratopsCharge, "scrape", "charge-scrape"), Cue("rush", BabyTriceratopsClips.BabyTriceratopsCharge, "rush", "charge-rush"), Cue("brake", BabyTriceratopsClips.BabyTriceratopsCharge, "brake", "charge-stop")] },
            ],
            Movement = Rectangle2D.FromSize(1.6f, .95f, new(-.1f, .475f)),
        };
        return new("Baby triceratops", character, new()
        {
            WalkSpeed = 1.2f,
            Range = 4.5f,
            VerticalRange = .8f,
            Cooldown = .7f,
            ChargeSpeed = 5,
            ChargeStartSeconds = 1,
            ChargeEndSeconds = 1.85f,
            RespectTerrain = true
        })
        {
            Health = 8,
            KnockbackResistance = 1.5f,
            EditorColor = new(121, 189, 176)
        };
    }

    /// <summary>A pterosaur that hovers, then swoops.</summary>
    public static EnemyType FlyingPterosaur => ResolveEnemy(FlyingPterosaurKey);

    private static EnemyType CreateFlyingPterosaur()
    {
        var character = new Combatant
        {
            Name = FlyingPterosaurKey,
            Skeleton = PterosaurSkeleton.Skeleton,
            Body = PterosaurBody.Body,
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PterosaurClips.PterosaurHover,
                ["hover"] = PterosaurClips.PterosaurHover,
                ["fold"] = PterosaurClips.PterosaurFold,
                ["dive"] = PterosaurClips.PterosaurDive,
                ["brake"] = PterosaurClips.PterosaurBrake,
                ["low-recovery"] = PterosaurClips.PterosaurLowRecovery,
                ["reset"] = PterosaurClips.PterosaurReset,
                ["hit"] = PterosaurClips.PterosaurHit,
                ["death"] = PterosaurClips.PterosaurDeath,
            },
            Actions =
            [
                new("attack", PterosaurClips.PterosaurSwoop) { Hits = [Hit("beak", PterosaurClips.PterosaurSwoop, "rush", "brake", "beak", new(2, "hit"))], Cues = [Cue("screech", PterosaurClips.PterosaurSwoop, "screech", "pterosaur-screech"), Cue("commit", PterosaurClips.PterosaurSwoop, "commit"), Cue("rush", PterosaurClips.PterosaurSwoop, "rush", "pterosaur-rush"), Cue("brake", PterosaurClips.PterosaurSwoop, "brake", "pterosaur-brake"), Cue("low", PterosaurClips.PterosaurSwoop, "low"), Cue("reset", PterosaurClips.PterosaurSwoop, "reset", "pterosaur-reset")] },
            ],
            Movement = Rectangle2D.FromSize(.85f, .6f, new(0, .7f)),
        };
        return new("Pterosaur", character, new() { Range = 3.2f, Cooldown = .8f, Flight = new() }) { Health = 4, KnockbackResistance = .8f, EditorColor = new(181, 110, 139) };
    }
}
