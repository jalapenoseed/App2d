using App2d.Cast.Clips;
using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Cast.Skeletons;
using App2d.Simulation.Player;

namespace App2d.Cast;

public static partial class Roster
{
    private const string HeroKey = "hero";

    /// <summary>How much damage the player can take.</summary>
    public const int HeroHealth = 30;

    /// <summary>The player's sword combo, spear thrust, bow and traversal animations.</summary>
    public static Combatant Hero => GameResources.Shared.Get<Combatant>(HeroKey);

    private static Combatant CreateHero(GameResources resources)
    {
        var skeleton = resources.Get<Skeleton2D>("person");
        var idle = resources.Get<SkeletonClip2D>("hero/idle");
        var blade = new Strike(resources.Get<WeaponDefinition>("sword").Damage, Sword: true);
        var thrust = EnemyClips.Thrust;
        var extended = CharacterPose.Sample(skeleton, thrust, thrust.Marker("recover")!.Value);
        var grip = extended.MountPoint(PersonSkeleton.RightGrip, default);
        var tip = extended.MountPoint(PersonSkeleton.RightGrip, PersonWardrobe.SpearTip);
        var character = new Combatant
        {
            Name = HeroKey,
            Skeleton = skeleton,
            Body = PersonBody.Standard,
            Worn =
            [
                PersonFace.Wear(PersonSkeleton.HeadArt, 1),
                resources.Get<CharacterPart>("weapons/sword").Wear(PersonSkeleton.SwordHand, "sword"),
                resources.Get<WeaponDefinition>("bow").InHand(PersonSkeleton.BowHand),
                new("hair-short", PersonSkeleton.HeadArt, resources.Get<CharacterPart>("gear/hair-short").Bind(PersonSkeleton.HeadArt),
                    Behind: resources.Get<CharacterPart>("gear/hair-short-back").Bind(PersonSkeleton.HeadArt)),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                ["idle"] = idle,
                ["walk"] = PersonClips.PersonWalk,
                ["run"] = PersonClips.PersonRun,
                ["jump"] = HeroClips.Jump,
                ["hit"] = HeroClips.Hit,
                ["death"] = HeroClips.Death,
                ["fall"] = HeroClips.Fall,
                ["land"] = HeroClips.Land,
                ["dash"] = HeroClips.Dash,
                ["climb-on"] = HeroClips.ClimbOn,
                ["climb"] = HeroClips.Climb,
                ["climb-off"] = HeroClips.ClimbOff,
                ["wall-grip"] = HeroClips.WallGrip,
                ["balance-forward"] = HeroClips.BalanceForward,
                ["balance-backward"] = HeroClips.BalanceBackward,
                ["celebrate"] = HeroClips.Celebrate,
                ["sheathe"] = HeroClips.SwordSheathe,
                ["down-attack"] = HeroClips.SwordDownAttack,
                ["bow-shot"] = HeroClips.BowShot,
                ["bow-wall-shot"] = HeroClips.BowWallShot,
                ["bow-draw"] = PersonClips.BowDraw,
                ["heal-gather"] = HeroClips.HealGather,
            },
            Actions =
            [
                new("attack", HeroClips.SwordSideCut) { Hits = [Hit("blade", HeroClips.SwordSideCut, "strike", "recover", 0, blade)], Cues = [Cue("swing", HeroClips.SwordSideCut, "strike", "swing")], Next = "follow-up", Recovery = HeroClips.SwordPutAway },
                new("follow-up", HeroClips.SwordBackhand) { Hits = [Hit("blade", HeroClips.SwordBackhand, "strike", "recover", 1, blade)], Cues = [Cue("swing", HeroClips.SwordBackhand, "strike", "swing")], Next = "forehand", Recovery = HeroClips.SwordPutAwayBackhand },
                new("forehand", HeroClips.SwordForehand) { Hits = [Hit("blade", HeroClips.SwordForehand, "strike", "recover", 2, blade)], Cues = [Cue("swing", HeroClips.SwordForehand, "strike", "swing")], Next = "follow-up", Recovery = HeroClips.SwordPutAway },
                new(HeroCombat.SpearThrust, thrust) { Hits = [Hit("spear", thrust, "strike", "recover", 3, new(resources.Get<WeaponDefinition>("spear").Damage))], Cues = [Cue("swing", thrust, "strike", "swing")] },
                new(HeroCombat.Overhead, EnemyClips.HammerSlam)
                {
                    Hits = [Hit("head", EnemyClips.HammerSlam, "strike", "recover", 9, new(resources.Get<WeaponDefinition>("hammer").Damage))],
                    Cues = [Cue("swing", EnemyClips.HammerSlam, "strike", "swing")]
                },
                new(HeroCombat.ShieldBash, HeroClips.ShieldBash)
                {
                    Hits = [Hit("shield", HeroClips.ShieldBash, "strike", "recover", 10, new(resources.Get<WeaponDefinition>("scavenged-shell").Damage))],
                    Cues = [Cue("bash", HeroClips.ShieldBash, "strike", "shield-bash")]
                },
                new(HeroCombat.LeftPunch, HeroClips.LeftPunch) { Hits = [Hit("fist", HeroClips.LeftPunch, "strike", "recover", 4, new(1))] },
                new(HeroCombat.RightPunch, HeroClips.RightPunch) { Hits = [Hit("fist", HeroClips.RightPunch, "strike", "recover", 5, new(1))] },
                new(HeroCombat.DownAttack, HeroClips.SwordDownAttack)
                {
                    Cues = [Cue("swing", HeroClips.SwordDownAttack, "strike", "swing")],
                    Recovery = HeroClips.SwordSheathe
                },
                new(HeroCombat.Shoot, HeroClips.BowShot) { Cues = [Cue("launch", HeroClips.BowShot, "release", "shot")] },
                new(HeroCombat.EnergyBlast, HeroClips.EnergyBlast) { Cues = [Cue("launch", HeroClips.EnergyBlast, "release", "blast")], Projectile = new(new(.44f, .44f), new(3), Speed: 20, Lifetime: 1.2f) },
                new(HeroCombat.WallShot, HeroClips.BowWallShot) { Cues = [Cue("launch", HeroClips.BowWallShot, "release", "shot")] },
                // What the bow shoots and what a throw throws belong to the weapon: see the ranged rows of WeaponCatalog.
                new(HeroCombat.Throw, EnemyClips.RockThrowerThrow) { Cues = [Cue("launch", EnemyClips.RockThrowerThrow, "release", "throw")] },
            ],
            Movement = Rectangle2D.FromSize(.55f, 1.705f, new(0, .8525f)),
            Colliders =
            [
                CharacterCollider.OnBody("attack-blade", ColliderUse.Attack, Rectangle2D.FromSize(1.274f, .667f), new(1.143f, .874f)),
                CharacterCollider.OnBody("follow-up-blade", ColliderUse.Attack, Rectangle2D.FromSize(1.342f, .559f), new(.937f, .946f)),
                CharacterCollider.OnBody("forehand-blade", ColliderUse.Attack, Rectangle2D.FromSize(1.524f, .667f), new(1.018f, .874f)),
                CharacterCollider.OnBody("thrust-spear", ColliderUse.Attack, Rectangle2D.FromSize(tip.X - grip.X, .26f), grip.Midpoint(tip)),
                Fist(HeroClips.LeftPunch, PersonSkeleton.LeftGrip),
                Fist(HeroClips.RightPunch, PersonSkeleton.RightGrip),
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(.46f, .93f), PersonSkeleton.Hips, new(-.02165f, .325f)),
                CharacterCollider.OnJoint("head", ColliderUse.Hurt, Rectangle2D.FromSize(.6f, .6f), PersonSkeleton.Head),
                CharacterCollider.OnJoint("legs", ColliderUse.Hurt, Rectangle2D.FromSize(.332f, .92f), PersonSkeleton.LeftHip, new(.096f, -.39f)),
                OverheadCollider(skeleton),
                ShieldBashCollider(resources.Get<CharacterPart>("shields/scavenged-shell")),
            ],
        };
        return character;

        static CharacterCollider OverheadCollider(Skeleton2D rig)
        {
            var clip = EnemyClips.HammerSlam;
            var pose = CharacterPose.Sample(rig, clip, clip.Marker("strike")!.Value);
            var hand = pose.MountPoint(PersonSkeleton.SwordHand, default);
            var head = pose.MountPoint(PersonSkeleton.SwordHand, PersonWardrobe.HammerTip);
            var size = Vector2f.Abs(head - hand) + new Vector2f(.32f, .42f);
            return CharacterCollider.OnBody("overhead-head", ColliderUse.Attack, Rectangle2D.FromSize(size), head.Midpoint(hand));
        }

        static CharacterCollider ShieldBashCollider(CharacterPart shield)
        {
            var attack = shield.EffectiveColliders().First(c => c.Use == ColliderUse.Attack);
            return CharacterCollider.OnMount("shield-bash-front", ColliderUse.Attack, attack.Shape, PersonSkeleton.LeftGrip, attack.Offset);
        }

        static CharacterCollider Fist(SkeletonClip2D clip, MountId hand) =>
            CharacterCollider.OnMount(clip.Name, ColliderUse.Attack, Rectangle2D.FromSize(.36f, .32f), hand);
    }
}
