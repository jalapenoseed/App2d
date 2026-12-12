using App2d.Core.Characters;
using App2d.Core.Geometry.Bounds;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Geometry.Primitives.Operations;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Mathematics.Transforms;
using App2d.Cast.Skeletons;
using App2d.Core.Characters.Attachments;
using App2d.Simulation.Player;
using App2d.Core.Validation;
using System.Collections.Immutable;
using App2d.Core.Kinematics;

namespace App2d.Cast;

internal enum SwingStyle { Punch, Slash, Thrust, Overhead, Bow, Shield, Throw }

/// <summary>The authored guard, and the attack geometry of a weapon that can bash with it.</summary>
internal readonly record struct WeaponGuard(ResolvedPartCollider Guard, ResolvedPartCollider? Bash);

/// <summary>
/// What a weapon comes with, worn the whole time the weapon is equipped: a sword's sheath, a bow's quiver, the bag a
/// thrower's rocks are in. With no <see cref="Mount"/> it rides wherever the weapon is put away, as a sheath does. One that
/// <see cref="HidesWeapon"/> has the weapon inside it, out of sight until it is in a hand.
/// </summary>
internal readonly record struct WeaponCarrier(CharacterPart Part, MountId? Mount = null, bool HidesWeapon = false);

/// <summary>Tip is measured from the grip in model units. Speed is a multiplier on the shared clip.</summary>
internal sealed record WeaponDefinition(WeaponId Kind, string Id, string Name, SwingStyle Style, Vector2f Tip,
    int Damage, float Speed, Func<MountId, ImmutableArray<Attachment>> Art) : IValidatable
{
    public string? PartKey { get; init; }
    public CharacterPart? Part { get; init; }
    public WeaponCarrier? Carrier { get; init; }
    /// <summary>What a ranged weapon launches: a bow its arrow, a thrown weapon itself.</summary>
    public Projectile? Projectile { get; init; }
    public WeaponGuard? Shield { get; private set; }

    /// <summary>Bind the held item once. Its animation follows the same pose on any character.</summary>
    public Worn InHand(MountId mount, float scale = 1)
    {
        if (Style == SwingStyle.Bow) return PersonWardrobe.WearBow(mount, scale);
        if (Part is null) return new(Id, mount, Art(mount));
        var held = Part.Wear(mount, Id, localTransform: Similarity2D.FromScale(scale));
        return Style == SwingStyle.Throw ? ThrownItem.Animate(held) : held;
    }

    /// <summary>Bind an equipped melee action once, independently of how the character is controlled.</summary>
    public ResolvedAction ResolveMelee(Combatant character, CharacterAction swing, MountId grip)
    {
        if (swing.Hits.IsDefaultOrEmpty)
            throw new InvalidDataException($"'{character.Name}' action '{swing.Name}' needs at least one hit.");
        // Equipment sets reach on the first collider and damage on its group. Other groups keep their strikes.
        var group = swing.Hits[0].Group;
        if (swing.Hits.Any(hit => hit.Group == group && hit.Strike.Damage != Damage))
        {
            swing = swing with
            {
                Hits = [.. swing.Hits.Select(hit => hit.Group == group
                    ? hit with { Strike = hit.Strike with { Damage = Damage } }
                    : hit)]
            };
        }
        var resolved = character.Resolve(swing, Speed);
        var primary = swing.Hits[0].Collider;
        var collider = EquipCollider(resolved.Colliders[primary], grip);
        if (!ReferenceEquals(collider, resolved.Colliders[primary]))
            resolved = resolved with { Colliders = resolved.Colliders.SetItem(primary, collider) };
        return resolved;
    }

    private CharacterCollider EquipCollider(CharacterCollider collider, MountId grip)
    {
        var extraReach = Style switch
        {
            SwingStyle.Slash => Tip.X - PersonWardrobe.SwordTip.X,
            SwingStyle.Thrust => Tip.X - PersonWardrobe.SpearTip.X,
            SwingStyle.Overhead => Tip.X - PersonWardrobe.HammerTip.X,
            _ => 0f
        };
        if (extraReach != 0f)
        {
            var size = ShapeBounds2D.Calculate(collider.Shape).Size;
            return collider with
            {
                Shape = AxisAlignedRectangle2D.FromSize(size.X + extraReach, size.Y),
                Offset = collider.Offset + new Vector2f(extraReach * .5f, 0)
            };
        }
        if (Shield?.Bash is { } bash)
        {
            return CharacterCollider.OnMount(bash, grip);
        }
        return collider;
    }

    public void Validate()
    {
        Shield = null;
        if (Style is SwingStyle.Bow or SwingStyle.Throw && Projectile is null) throw new InvalidDataException($"Ranged weapon '{Id}' needs a projectile.");
        if (Part is null)
        {
            if (Style == SwingStyle.Shield) throw new InvalidDataException($"Shield weapon '{Id}' needs a character part.");
            return;
        }
        var geometry = Part.EffectiveColliders();
        var guard = geometry.FirstOrDefault(c => c.Use == ColliderUse.Guard);
        if (guard.Shape is null)
        {
            if (Style == SwingStyle.Shield) throw new InvalidDataException($"Shield weapon '{Id}' part '{Part.Name}' needs a Guard collider.");
            return;
        }
        ResolvedPartCollider? bash = null;
        if (Style == SwingStyle.Shield)
        {
            var attack = geometry.FirstOrDefault(c => c.Use == ColliderUse.Attack);
            if (attack.Shape is null) throw new InvalidDataException($"Shield weapon '{Id}' part '{Part.Name}' needs an Attack collider for its bash.");
            bash = attack;
        }
        Shield = new(guard, bash);
    }
}

internal static class WeaponCatalog
{
    /// <summary>A weapon as the catalog lists it. Parts are named by their keys.</summary>
    private sealed record Spec(WeaponId Kind, string Id, string Name, SwingStyle Style, int Damage, float Speed, string? PartKey)
    {
        public Comes? With { get; init; }
        /// <summary>What a ranged weapon launches, given the hit it lands.</summary>
        public Func<Strike, Projectile>? Launches { get; init; }
    }

    /// <summary>What a weapon comes with: see <see cref="WeaponCarrier"/>.</summary>
    private sealed record Comes(string PartKey, MountId? Mount = null, bool HidesWeapon = false);

    private static readonly Spec[] Specs =
    [
        new(WeaponId.None, "punch", "Punch", SwingStyle.Punch, 1, 1f, null),
        new(WeaponId.Sword, "sword", "Sword", SwingStyle.Slash, 2, 1f, "weapons/sword") { With = new("props/sheath") },
        new(WeaponId.Falchion, "falchion", "Falchion", SwingStyle.Slash, 3, .8f, FalchionAssets.Key),
        new(WeaponId.Spear, "spear", "Spear", SwingStyle.Thrust, 2, 1f, "weapons/spear"),
        new(WeaponId.ShortSpear, "short-spear", "Short spear", SwingStyle.Thrust, 2, 1.4f, "weapons/short-spear"),
        new(WeaponId.Axe, "axe", "Bearded axe", SwingStyle.Overhead, 3, 2.2f, "weapons/axe"),
        new(WeaponId.Hammer, "hammer", "War hammer", SwingStyle.Overhead, 5, 1.45f, "weapons/hammer"),
        new(WeaponId.WoodenClub, "wooden-club", "Wooden club", SwingStyle.Overhead, 3, 1.55f, "weapons/wooden-club"),
        new(WeaponId.ScavengedShell, "scavenged-shell", "Scavenged shell", SwingStyle.Shield, 2, 1f, "shields/scavenged-shell"),
        // The ranged weapons. Each says what it launches and what it comes with.
        new(WeaponId.Bow, "bow", "Bow", SwingStyle.Bow, 2, 1f, null)
        {
            With = new("props/quiver", PersonSkeleton.BodyArt),
            Launches = hit => new(new(.75f, .14f), hit, Speed: 24, Lifetime: 1.5f, Gravity: 5, Pointed: true)
        },
        new(WeaponId.RockBag, "rock-bag", "Rock bag", SwingStyle.Throw, 2, 2.2f, "weapons/throwing-rock")
        {
            With = new("props/rock-thrower-bag", PersonSkeleton.BodyArt, HidesWeapon: true),
            Launches = hit => new(new(.36f, .36f), hit, Speed: 9, Gravity: 15, Loft: 5)
        },
        new(WeaponId.ThrowingSpears, "throwing-spears", "Throwing spears", SwingStyle.Throw, 3, 1.8f, "weapons/short-spear")
        {
            With = new("props/spear-quiver", PersonSkeleton.BodyArt, HidesWeapon: true),
            Launches = hit => new(new(.9f, .16f), hit, Speed: 17, Gravity: 9, Loft: 2.5f, Pointed: true)
        },
    ];

    private static readonly Lazy<ImmutableArray<WeaponDefinition>> AllCached =
        new(() => [.. Specs.Select(item => GameResources.Shared.Get<WeaponDefinition>(item.Id))]);

    internal static void Register(GameResources resources)
    {
        foreach (var spec in Specs)
        {
            var (kind, id, name, style, damage, speed, partKey) = spec;
            resources.Register(id, () =>
            {
                var part = partKey is null ? null : resources.Get<CharacterPart>(partKey);
                var bow = kind == WeaponId.Bow;
                Func<MountId, ImmutableArray<Attachment>> art = part is not null ? mount => part.Bind(mount) : bow ? PersonWardrobe.Bow : _ => [];
                var projectile = spec.Launches?.Invoke(new(damage));
                return new WeaponDefinition(kind, id, name, style, part?.EffectiveTip ?? (bow ? PersonWardrobe.ArrowRest : default), damage, speed, art)
                {
                    PartKey = partKey,
                    Part = part,
                    Carrier = spec.With is { } with ? new(resources.Get<CharacterPart>(with.PartKey), with.Mount, with.HidesWeapon) : null,
                    // What is thrown is the weapon itself: it flies as the part that was in the hand.
                    Projectile = style == SwingStyle.Throw && projectile is not null ? projectile with { Part = part } : projectile
                };
            }, nameof(WeaponCatalog));
        }
    }

    public static ImmutableArray<WeaponDefinition> All => AllCached.Value;

    public static bool IsKnown(WeaponId weapon) => GameResources.Shared.IsRegistered<WeaponDefinition>(weapon.Id);

    public static WeaponDefinition Get(WeaponId weapon) => GameResources.Shared.Get<WeaponDefinition>(weapon.Id);
}
