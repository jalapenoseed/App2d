using App2d.Cast.Clips;
using App2d.Core.Animation;
using App2d.Core.Characters.Attachments;
using App2d.Cast.Skeletons;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;

namespace App2d.Cast;

/// <summary>The enemies built on the person skeleton.</summary>
public static partial class Roster
{
    private const string SpearGuardKey = "spear-guard";
    private const string CinderArcherKey = "cinder-gunner";
    private const string MaulBruteKey = "maul-brute";
    private const string ClubCavemanKey = "club-caveman";
    private const string RockThrowerKey = "rock-thrower";
    private const string ShieldDefenderKey = "shield-defender";
    private const string SwordsmanKey = "swordsman";
    private const string WingedThrowerKey = "winged-thrower";

    /// <summary>A tall, thin guard who thrusts a spear.</summary>
    public static EnemyType SpearGuard => ResolveEnemy(SpearGuardKey);

    private static EnemyType CreateSpearGuard(GameResources resources)
    {
        var skeleton = PersonSkeleton.Build(1.2f, 1.12f, 1.15f, .8f);
        var spear = resources.Get<CharacterPart>("weapons/spear");
        var spearColliders = CharacterCollider.FromPart(spear, PersonSkeleton.RightGrip);
        var character = new Combatant
        {
            Name = SpearGuardKey,
            Skeleton = skeleton,
            Body = PersonBody.Build(1.12f, .8f, .92f, shirt: "#d9e2ef"),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, .92f),
                spear.Wear(PersonSkeleton.RightGrip, "spear"),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PersonClips.PersonIdle,
                ["walk"] = PersonClips.PersonWalk,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                new("attack", EnemyClips.Thrust) { Hits = [Hit("spear-tip", EnemyClips.Thrust, "strike", "recover", 0, new())], Cues = [Cue("swing", EnemyClips.Thrust, "strike", "swing")] },
            ],
            Movement = Rectangle2D.FromSize(.5f, 1.866f, new(0, .933f)),
            Colliders =
            [
                spearColliders[0],
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.424f, 1.008f), PersonSkeleton.Hips, new(-.01732f, .364f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.3224f, 1.076f), PersonSkeleton.LeftHip, new(.0912f, -.468f)),
                spearColliders[1],
            ],
        };
        return new("Spear guard", character, new() { WalkSpeed = .9f, Range = 2.1f, Cooldown = 1.1f }) { EditorColor = new(150, 190, 230) };
    }

    /// <summary>An archer in a spotted hide.</summary>
    public static EnemyType CinderArcher => ResolveEnemy(CinderArcherKey);

    private static EnemyType CreateCinderArcher(GameResources resources)
    {
        var skeleton = PersonSkeleton.Build(.9f, .95f, .95f, 1.05f);
        var character = new Combatant
        {
            Name = CinderArcherKey,
            Skeleton = skeleton,
            Body = PersonBody.Build(.95f, 1.05f, 1.05f, skin: "#f3dcc6", shirt: "#b97549", spottedHide: true),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1.05f, "smug"),
                resources.Get<WeaponDefinition>("bow").InHand(PersonSkeleton.BowHand),
                new("hide-wrap", PersonSkeleton.BodyArt, PersonWardrobe.HideWrap(PersonSkeleton.BodyArt, PersonWardrobe.HideRusset)),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairRusset, large: true)),
                new("beard", PersonSkeleton.HeadArt, PersonWardrobe.CavemanBeard(PersonSkeleton.HeadArt, PersonWardrobe.HairRusset, large: true)),
                resources.Get<CharacterPart>("gear/sandal").Wear(PersonSkeleton.LeftFootArt, "sandal-left"),
                resources.Get<CharacterPart>("gear/sandal").Wear(PersonSkeleton.RightFootArt, "sandal-right"),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PersonClips.PersonIdle,
                ["walk"] = PersonClips.PersonWalk,
                ["run"] = PersonClips.PersonRun,
                ["jump"] = PersonClips.PersonJump,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                new("attack", PersonClips.BowAttack) { Cues = [Cue("launch", PersonClips.BowAttack, "release", "shot")], Projectile = new(new(.68f, .13f), new(2), Gravity: 5, FlightSeconds: .65f, Pointed: true) },
            ],
            Movement = Rectangle2D.FromSize(.353f, 2.01f, new(0, 1.005f)),
            Colliders =
            [
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.469f, .8975f), PersonSkeleton.Hips, new(-.02273f, .30875f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.3308f, .842f), PersonSkeleton.LeftHip, new(.0954f, -.351f)),
            ],
        };
        return new("Cinder archer", character, new() { WalkSpeed = 1.4f, Range = 4.5f }) { Health = 7, EditorColor = new(240, 210, 110) };
    }

    /// <summary>A broad brute who slams a hammer.</summary>
    public static EnemyType MaulBrute => ResolveEnemy(MaulBruteKey);

    private static EnemyType CreateMaulBrute(GameResources resources)
    {
        var skeleton = PersonSkeleton.Build(.95f, 1.05f, 1.1f, 1.45f);
        var hammer = resources.Get<CharacterPart>("weapons/hammer");
        var character = new Combatant
        {
            Name = MaulBruteKey,
            Skeleton = skeleton,
            Body = PersonBody.Build(1.05f, 1.45f, .95f, skin: "#ead6c1", shirt: "#ead6c1"),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, .95f, "angry"),
                hammer.Wear(PersonSkeleton.SwordHand, "hammer"),
                new("hide-wrap", PersonSkeleton.BodyArt, PersonWardrobe.HideWrap(PersonSkeleton.BodyArt, PersonWardrobe.HideOchre, wide: true)),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
                new("beard", PersonSkeleton.HeadArt, PersonWardrobe.CavemanBeard(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
                resources.Get<CharacterPart>("gear/boot").Wear(PersonSkeleton.LeftFootArt, "boot-left"),
                resources.Get<CharacterPart>("gear/boot").Wear(PersonSkeleton.RightFootArt, "boot-right"),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PersonClips.PersonIdle,
                ["walk"] = PersonClips.PersonHeavyWalk,
                ["run"] = PersonClips.PersonRun,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                new("attack", EnemyClips.HammerSlam) { Hits = [Hit("hammer-head", EnemyClips.HammerSlam, "strike", "recover", 0, new(5, "heavy"))], Cues = [Cue("heavy", EnemyClips.HammerSlam, "strike", "heavy")] },
            ],
            Movement = Rectangle2D.FromSize(.319f, 2.123f, new(0, 1.0615f)),
            Colliders =
            [
                .. CharacterCollider.FromPart(hammer, PersonSkeleton.SwordHand),
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.541f, .9625f), PersonSkeleton.Hips, new(-.03139f, .34125f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.3824f, .881f), PersonSkeleton.LeftHip, new(.1212f, -.3705f)),
            ],
        };
        return new("Maul brute", character, new() { WalkSpeed = 1.1f, Range = 1.3f }) { Health = 22, KnockbackResistance = 3, EditorColor = new(240, 160, 100) };
    }

    /// <summary>A caveman who runs in and slams a club.</summary>
    public static EnemyType ClubCaveman => ResolveEnemy(ClubCavemanKey);

    private static EnemyType CreateClubCaveman(GameResources resources)
    {
        var skeleton = PersonSkeleton.Build(.9f, .95f, .95f, 1.05f);
        var club = resources.Get<CharacterPart>("weapons/wooden-club");
        var character = new Combatant
        {
            Name = ClubCavemanKey,
            Skeleton = skeleton,
            Body = PersonBody.Build(.95f, 1.05f, 1.05f, skin: "#f3dcc6", shirt: "#d7a348", spottedHide: true),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1.05f, "smug"),
                club.Wear(PersonSkeleton.SwordHand, "wooden-club"),
                new("hide-wrap", PersonSkeleton.BodyArt, PersonWardrobe.HideWrap(PersonSkeleton.BodyArt, PersonWardrobe.HideOchre)),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
                new("beard", PersonSkeleton.HeadArt, PersonWardrobe.CavemanBeard(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PersonClips.PersonIdle,
                ["walk"] = PersonClips.PersonRun,
                ["run"] = PersonClips.PersonRun,
                ["jump"] = PersonClips.PersonJump,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                new("attack", EnemyClips.ClubCavemanSlam) { Hits = [Hit("club-head", EnemyClips.ClubCavemanSlam, "strike", "recover", 0, new(3, "heavy"))], Cues = [Cue("club-lift", EnemyClips.ClubCavemanSlam, "windup", "club-windup"), Cue("heavy", EnemyClips.ClubCavemanSlam, "strike", "heavy")] },
            ],
            Movement = Rectangle2D.FromSize(.353f, 2.01f, new(0, 1.005f)),
            Colliders =
            [
                .. CharacterCollider.FromPart(club, PersonSkeleton.SwordHand),
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.469f, .8975f), PersonSkeleton.Hips, new(-.02273f, .30875f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.3308f, .842f), PersonSkeleton.LeftHip, new(.0954f, -.351f)),
            ],
        };
        return new("Club caveman", character, new() { WalkSpeed = 2.5f, Range = 1.15f, VerticalRange = .75f, Cooldown = .35f, RespectTerrain = true }) { Health = 9, EditorColor = new(215, 163, 72) };
    }

    /// <summary>A caveman who keeps his distance and lobs rocks from a bag.</summary>
    public static EnemyType RockThrower => ResolveEnemy(RockThrowerKey);

    private static EnemyType CreateRockThrower(GameResources resources)
    {
        var skeleton = PersonSkeleton.Build(.9f, .95f, 1.05f, 1.05f);
        var character = new Combatant
        {
            Name = RockThrowerKey,
            Skeleton = skeleton,
            Body = PersonBody.Build(.95f, 1.05f, 1.05f, skin: "#f3dcc6", shirt: "#f3dcc6"),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1.05f, "smug"),
                resources.Get<WeaponDefinition>("rock-bag").InHand(PersonSkeleton.SwordHand),
                new("hide-wrap", PersonSkeleton.BodyArt, PersonWardrobe.HideWrap(PersonSkeleton.BodyArt, PersonWardrobe.HideRusset)),
                resources.Get<CharacterPart>("props/rock-thrower-bag").Wear(PersonSkeleton.BodyArt, "rock-thrower-bag"),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown, large: true)),
                new("beard", PersonSkeleton.HeadArt, PersonWardrobe.CavemanBeard(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown, large: true)),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PersonClips.PersonIdle,
                ["walk"] = PersonClips.PersonRun,
                ["run"] = PersonClips.PersonRun,
                ["jump"] = PersonClips.PersonJump,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                new("attack", EnemyClips.RockThrowerThrow) { Cues = [Cue("bag-search", EnemyClips.RockThrowerThrow, "search", "rock-search"), Cue("launch", EnemyClips.RockThrowerThrow, "release", "rock-throw")], Projectile = new(new(.36f, .36f), new(2), Gravity: 15, FlightSeconds: .85f) { Part = resources.Get<CharacterPart>("weapons/throwing-rock") } },
            ],
            Movement = Rectangle2D.FromSize(.353f, 2.01f, new(0, 1.005f)),
            Colliders =
            [
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.469f, .8975f), PersonSkeleton.Hips, new(-.02273f, .30875f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.3308f, .842f), PersonSkeleton.LeftHip, new(.0954f, -.351f)),
            ],
        };
        return new("Rock thrower", character, new() { WalkSpeed = 1.8f, Range = 7, VerticalRange = 3, Cooldown = .7f, RetreatRange = 2, RespectTerrain = true }) { Health = 6, EditorColor = new(83, 142, 137) };
    }

    /// <summary>A caveman behind a shell shield, who opens his guard only to bash with it.</summary>
    public static EnemyType ShieldDefender => ResolveEnemy(ShieldDefenderKey);

    private static EnemyType CreateShieldDefender(GameResources resources)
    {
        var skeleton = PersonSkeleton.Build(.9f, .95f, .95f, 1.05f);
        var shell = resources.Get<CharacterPart>("shields/scavenged-shell");
        var shellColliders = CharacterCollider.FromPart(shell, PersonSkeleton.LeftGrip);
        var bashIndex = shellColliders.Index().Single(c => c.Item.Name == "shell-bash" && c.Item.Use == ColliderUse.Attack).Index;
        var guardIndex = shellColliders.Index().Single(c => c.Item.Use == ColliderUse.Guard).Index;
        var character = new Combatant
        {
            Name = ShieldDefenderKey,
            Skeleton = skeleton,
            Body = PersonBody.Build(.95f, 1.05f, 1.05f, skin: "#f3dcc6", shirt: "#d7a348", spottedHide: true),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1.05f, "smug"),
                shell.Wear(PersonSkeleton.LeftGrip, "scavenged-shell"),
                new("hide-wrap", PersonSkeleton.BodyArt, PersonWardrobe.HideWrap(PersonSkeleton.BodyArt, PersonWardrobe.HideOchre)),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
                new("beard", PersonSkeleton.HeadArt, PersonWardrobe.CavemanBeard(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = EnemyClips.ShieldDefenderIdle,
                ["walk"] = EnemyClips.ShieldDefenderWalk,
                ["run"] = PersonClips.PersonRun,
                ["jump"] = PersonClips.PersonJump,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                new("attack", EnemyClips.ShieldDefenderBash) { Hits = [Hit("shell-bash", EnemyClips.ShieldDefenderBash, "strike", "recover", bashIndex, new(2, "hit"))], Cues = [Cue("guard-open", EnemyClips.ShieldDefenderBash, "pullback", "shield-pullback"), Cue("bash", EnemyClips.ShieldDefenderBash, "strike", "shield-bash")] },
            ],
            Movement = Rectangle2D.FromSize(.353f, 2.01f, new(0, 1.005f)),
            Colliders =
            [
                .. shellColliders,
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.469f, .8975f), PersonSkeleton.Hips, new(-.02273f, .30875f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.3308f, .842f), PersonSkeleton.LeftHip, new(.0954f, -.351f)),
            ],
        };
        return new("Shell-shield defender", character, new() { WalkSpeed = .8f, Range = 1.1f, VerticalRange = .75f, Cooldown = .5f, RespectTerrain = true }) { Health = 8, KnockbackResistance = 1.5f, Guard = guardIndex, EditorColor = new(145, 162, 118) };
    }

    /// <summary>A soldier in plate who fights with the player's own sword: the same three swings, slowed so each can be read.</summary>
    public static EnemyType Swordsman => ResolveEnemy(SwordsmanKey);

    private static EnemyType CreateSwordsman(GameResources resources)
    {
        var sword = resources.Get<WeaponDefinition>("sword");
        var combo = SwordCombo(new(sword.Damage, "hit"));
        var character = new Combatant
        {
            Name = SwordsmanKey,
            Skeleton = resources.Get<Skeleton2D>("person"),
            Body = PersonBody.Build(skin: "#e9d3bd", shirt: "#3f4756"),
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1, "angry"),
                sword.Part!.Wear(PersonSkeleton.SwordHand, "sword"),
                resources.Get<CharacterPart>("armor/plate-cuirass").Wear(PersonSkeleton.BodyArt, "plate-cuirass"),
                resources.Get<CharacterPart>("armor/plate-pauldron").Wear(PersonSkeleton.RightShoulderArt, "plate-pauldron"),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)),
                resources.Get<CharacterPart>("gear/boot").Wear(PersonSkeleton.LeftFootArt, "boot-left"),
                resources.Get<CharacterPart>("gear/boot").Wear(PersonSkeleton.RightFootArt, "boot-right"),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = PersonClips.PersonIdle,
                ["walk"] = PersonClips.PersonWalk,
                ["run"] = PersonClips.PersonRun,
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions = combo.Actions,
            Movement = Rectangle2D.FromSize(.55f, 1.705f, new(0, .8525f)),
            Colliders =
            [
                .. combo.Colliders,
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.46f, .93f), PersonSkeleton.Hips, new(-.02165f, .325f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.332f, .92f), PersonSkeleton.LeftHip, new(.096f, -.39f)),
            ],
        };
        return new("Swordsman", character, new() { WalkSpeed = 1.6f, Range = 1.5f, VerticalRange = .9f, Cooldown = 1.1f, Combo = 3, RespectTerrain = true })
        {
            Health = 12,
            KnockbackResistance = 1.3f,
            // The player's swings last a sixth to a quarter of a second. At that speed an enemy's cannot be answered.
            Weapon = sword with { Speed = .4f },
            EditorColor = new(170, 178, 196),
        };
    }

    /// <summary>A javelin thrower with wings, who keeps to the air above its target.</summary>
    public static EnemyType WingedThrower => ResolveEnemy(WingedThrowerKey);

    private static EnemyType CreateWingedThrower(GameResources resources)
    {
        var wings = Wings.OnPerson;
        var javelins = resources.Get<WeaponDefinition>("throwing-spears");
        var javelin = javelins.Part!;
        var toss = EnemyClips.RockThrowerThrow;
        var character = new Combatant
        {
            Name = WingedThrowerKey,
            Skeleton = wings.Skeleton,
            Body = [.. wings.Art, .. PersonBody.Build(skin: "#f3dcc6", shirt: "#f3dcc6")],
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1, "smug"),
                // The javelin leaves the hand from its middle, where it is held.
                javelins.InHand(PersonSkeleton.SwordHand) with { LaunchPoint = javelin.LaunchPoint ?? javelin.Bounds().Center },
                javelins.Carrier!.Value.Part.Wear(PersonSkeleton.BodyArt, "spear-quiver"),
                new("hide-wrap", PersonSkeleton.BodyArt, PersonWardrobe.HideWrap(PersonSkeleton.BodyArt, PersonWardrobe.HideOchre)),
                new("hair", PersonSkeleton.HeadArt, PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairRusset, large: true)),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = wings.Beating(PersonClips.PersonIdle),
                ["hit"] = PersonClips.PersonHit,
                ["death"] = PersonClips.PersonDeath,
            },
            Actions =
            [
                // Over the hover, so the wings keep beating through the throw. What it throws is the weapon's.
                new("attack", toss) { Mask = PersonSkeleton.UpperBody, BlendIn = .12f, BlendOut = .16f, Cues = [Cue("launch", toss, "release", "rock-throw")] },
            ],
            Movement = Rectangle2D.FromSize(.5f, 1.705f, new(0, .8525f)),
            Colliders =
            [
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.46f, .93f), PersonSkeleton.Hips, new(-.02165f, .325f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.332f, .92f), PersonSkeleton.LeftHip, new(.096f, -.39f)),
            ],
        };
        return new("Winged javelin thrower", character, new() { Range = 6, Cooldown = 1.3f, Flight = new(HoverHeight: 2.4f, Speed: 3.4f, ReadyDistance: 2) })
        {
            Health = 6,
            KnockbackResistance = .9f,
            // Slower in the air than from the player's hand, so it can be seen coming.
            Weapon = javelins with { Projectile = javelins.Projectile! with { Speed = 9 } },
            EditorColor = new(214, 205, 180),
        };
    }
}
