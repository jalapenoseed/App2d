using App2d.Animation;
using App2d.Cast.Clips;
using App2d.Core.Animation;
using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Rendering;
using App2d.Cast.Skeletons;
using App2d.Simulation.Enemies;
using App2d.Simulation.Player;
using App2d.Core.Kinematics;
using CentaurRig = App2d.Cast.Skeletons.Centaur;

namespace App2d.Cast;

/// <summary>The boss: a rider grafted onto a horse, who jabs with a spear up close and gallops with it lowered from afar.</summary>
public static partial class Roster
{
    private const string CentaurKey = "centaur";
    private const string CentaurArcherKey = "centaur-archer";
    private const string WingedCentaurKey = "winged-centaur";

    public static EnemyType Centaur => ResolveEnemy(CentaurKey);
    public static EnemyType CentaurArcher => ResolveEnemy(CentaurArcherKey);
    /// <summary>The centaur archer with wings: it keeps to the air and shoots down from there.</summary>
    public static EnemyType WingedCentaur => ResolveEnemy(WingedCentaurKey);

    private const float RushStart = .55f;
    private const float BrakeStart = 1.15f;

    private static EnemyType CreateCentaur(GameResources resources, WeaponId weapon, bool winged = false)
    {
        // Wings keep the centaur's numbering, so everything below is the same with or without them.
        var wings = winged ? Wings.OnCentaur : null;
        var graft = CentaurRig.Graft;
        var item = resources.Get<WeaponDefinition>(weapon.Id);
        var archer = item.Style == SwingStyle.Bow;
        var hand = archer ? PersonSkeleton.BowHand : PersonSkeleton.RightGrip;
        var mount = graft.Guest[hand];
        var thrust = CentaurRig.Person(EnemyClips.Thrust);
        var jab = AimThrust(thrust, mount, 1f);
        var chargeThrust = AimThrust(thrust, mount, 2f);
        var horseScrape = CentaurRig.Horse(QuadrupedClips.QuadrupedScrape);
        var riderGear = Attachment.Renumbered(
            [.. resources.Get<CharacterPart>("armor/plate-cuirass").Bind(PersonSkeleton.BodyArt),
                .. resources.Get<CharacterPart>("armor/plate-pauldron").Bind(PersonSkeleton.RightShoulderArt),
                .. PersonWardrobe.WildHair(PersonSkeleton.HeadArt, PersonWardrobe.HairBrown)],
            graft.Guest, CentaurRig.RiderScale);
        var bowAttack = CentaurRig.Person(PersonClips.BowAttack);
        var character = new Combatant
        {
            Name = winged ? WingedCentaurKey : archer ? CentaurArcherKey : CentaurKey,
            Skeleton = wings?.Skeleton ?? CentaurRig.Skeleton,
            Body = [.. wings?.Art ?? [], .. CentaurRig.Body.Select(PaintCoat), .. riderGear],
            Worn =
            [
                PersonFace.Wear(graft.Guest[PersonSkeleton.HeadArt], CentaurRig.RiderScale, "angry"),
                item.InHand(mount, CentaurRig.RiderScale),
            ],
            Roles = new Dictionary<string, SkeletonClip2D>
            {
                [CharacterAnimator.Idle] = wings?.Beating(CentaurRig.Idle) ?? CentaurRig.Idle,
                [CharacterAnimator.Walk] = CentaurRig.Horse(QuadrupedClips.QuadrupedWalk),
                [CharacterAnimator.ChargeWindup] = horseScrape,
                [CharacterAnimator.ChargeRush] = CentaurRig.Horse(QuadrupedClips.QuadrupedRush),
                [CharacterAnimator.ChargeBrake] = CentaurRig.Horse(QuadrupedClips.QuadrupedBrake),
                [CharacterAnimator.Hit] = CentaurRig.Hit,
                [CharacterAnimator.Death] = Collapse(),
            },
            Actions = archer ?
            [
                new(CharacterAnimator.Attack, bowAttack)
                {
                    Mask = CentaurRig.Rider, BlendIn = .12f, BlendOut = .16f,
                    Cues = [Cue("launch", bowAttack, "release", "shot")],
                    Projectile = new(new(.72f, .14f), new(3), Gravity: 5, FlightSeconds: .68f, Pointed: true)
                }
            ] :
            [
                new(CharacterAnimator.Attack, jab)
                {
                    Mask = CentaurRig.Rider, BlendIn = .12f, BlendOut = .18f, UninterruptibleUntil = jab.Marker("recover")!.Value,
                    Hits = [new("spear", jab.Marker("strike")!.Value, jab.Marker("recover")!.Value, 0, new(4))],
                    Cues = [new("jab", jab.Marker("strike")!.Value, "swing")],
                },
                new(CharacterAnimator.Charge, chargeThrust)
                {
                    Mask = CentaurRig.Rider, BlendIn = .16f, BlendOut = .38f, UninterruptibleUntil = BrakeStart,
                    Hits = [new("charge", RushStart, BrakeStart, 1, new(6, "heavy")),
                        new("charge", chargeThrust.Marker("strike")!.Value, BrakeStart, 0, new(6, "heavy"))],
                    Cues = [new("scrape", horseScrape.Marker("scrape")!.Value, "charge-scrape"),
                        new("rush", RushStart, "charge-rush"), new("brake", BrakeStart, "charge-stop")],
                },
            ],
            Movement = Rectangle2D.FromSize(1.65f, 2.35f, new(-.22f, 1.175f)),
            Colliders =
            [
                .. archer ? [] : new[]
                {
                    CharacterCollider.OnMount("spear-tip", ColliderUse.Attack, Rectangle2D.FromSize(.58f, .34f), mount, item.Tip * CentaurRig.RiderScale),
                    CharacterCollider.OnBody("hooves", ColliderUse.Attack, Rectangle2D.FromSize(.98f, 1f), new(.76f, .53f))
                },
                CharacterCollider.OnJoint("body", ColliderUse.Hurt, Rectangle2D.FromSize(1.82f, .85f), graft.Host[QuadrupedSkeleton.Body]),
                CharacterCollider.OnJoint("rider", ColliderUse.Hurt, Rectangle2D.FromSize(.62f, 1.2f), graft.Guest[PersonSkeleton.Hips], new(0, .56f)),
            ],
        };
        if (wings is not null)
        {
            return new("Winged centaur", character, new() { Range = 6.4f, Cooldown = 1.1f, Flight = new(HoverHeight: 2.6f, Speed: 3, ReadyDistance: 2) })
            { Health = 14, KnockbackResistance = 2.4f, EditorColor = new(120, 110, 150) };
        }
        return new(archer ? "Centaur archer" : "Centaur", character, archer ? new()
        {
            WalkSpeed = 1.35f,
            Range = 6.4f,
            VerticalRange = 2.8f,
            RetreatRange = 2.2f,
            Cooldown = .9f,
            RespectTerrain = true
        } : new()
        {
            WalkSpeed = 2.35f,
            Range = 2.1f,
            VerticalRange = 1.9f,
            RetreatRange = .95f,
            RetreatSeconds = .34f,
            RetreatPause = .13f,
            ChargeRange = 6.2f,
            ChargeSpeed = 7.8f,
            ChargeStartSeconds = RushStart,
            ChargeEndSeconds = BrakeStart,
            BrakeSeconds = .34f,
            Cooldown = .72f,
            RespectTerrain = true,
        })
        { Health = archer ? 16 : 28, KnockbackResistance = 3.4f, EditorColor = new(130, 185, 165) };
    }

    private static Attachment PaintCoat(Attachment piece) => piece switch
    {
        MountedShape { Material.Fill: "#79bdb0" } horse => horse with
        {
            Material = horse.Material with { Fill = "#b67f61" },
            Effects = [.. horse.Effects.Select(effect => effect is ClippedMarkingsEffect coat
                ? coat with { Markings = [.. coat.Markings.Select(mark => mark with { Fill = "#7b5248" })] }
                : effect)],
        },
        MountedShape { Material.Fill: "#527f78" } horse => horse with { Material = horse.Material with { Fill = "#775348" } },
        _ => piece,
    };

    // Keep the borrowed arm and chest motion. Aim the spear down from the taller rig and stretch the windup for the rush.
    private static SkeletonClip2D AimThrust(SkeletonClip2D source, MountId mount, float timeScale) =>
        new(source.Name, source.Duration * timeScale)
        {
            Joints = [.. source.Joints.Select(track => track with { Move = ScaleTime(track.Move, timeScale), Turn = ScaleTime(track.Turn, timeScale) })],
            Limbs = [.. source.Limbs.Select(track => track with { Target = ScaleTime(track.Target, timeScale), Bend = ScaleTime(track.Bend, timeScale) })],
            Mounts = [.. source.Mounts.Where(track => track.Mount != mount)
                .Select(track => track with { Turn = ScaleTime(track.Turn, timeScale)! }),
                new(mount, Track.Of<Vector3f>(new(0f, new(0f, 0f, -.37f)),
                new(.32f * timeScale, new(0f, 0f, -.25f)), new(.4f * timeScale, new(0f, 0f, -.82f)),
                new(.58f * timeScale, new(0f, 0f, -.82f)), new(source.Duration * timeScale, new(0f, 0f, -.37f))))],
            Markers = [.. source.Markers.Select(marker => marker with { Time = marker.Time * timeScale })],
            AttachmentStates = [.. source.AttachmentStates.Select(track => track with { State = ScaleTime(track.State, timeScale)! })],
        };

    private static Track<T>? ScaleTime<T>(Track<T>? track, float timeScale) => track is null || timeScale == 1f ? track :
        new(track.Rule, [.. track.Keys.Select(key => key with { Time = key.Time * timeScale })]);

    private static SkeletonClip2D Collapse()
    {
        var rider = CentaurRig.Person(PersonClips.PersonDeath);
        var body = CentaurRig.Graft.Host[QuadrupedSkeleton.Body];
        return new("centaur-collapse", rider.Duration)
        {
            Joints = [.. rider.Joints, new(body,
                Move: Track.Of<Vector2f>(new(0f, Vector2f.Zero), new(.22f, new(0f, .04f)), new(.73f, new(.08f, -.52f))),
                Turn: Track.Angle(new(0f, 0f), new(.24f, .24f), new(.73f, -.13f)))],
            Limbs = [.. rider.Limbs],
            Mounts = rider.Mounts,
            AttachmentStates = rider.AttachmentStates,
        };
    }
}
