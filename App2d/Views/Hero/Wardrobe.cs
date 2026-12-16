using App2d.Animation;
using App2d.Core.Animation;
using App2d.Core.Characters;
using App2d.Core.Characters.Attachments;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;
using App2d.Simulation.Player;
using System.Collections.Immutable;
using static App2d.Cast.Skeletons.PersonSkeleton;

namespace App2d.Views.Hero;

internal enum WardrobeSlot { Shoes, Gloves, Shins, Thighs, Hips, Torso, Shoulders, UpperArms, Forearms, Neck, Head, LeftWeapon, RightWeapon, Robe, Cape }

/// <summary>
/// Something the player can wear: its attachments on the hero's mounts, and its standalone <see cref="RenderGraphic"/> for an icon.
/// </summary>
internal sealed record WardrobeItem(string Id, string Name, WardrobeSlot Slot, ImmutableArray<Attachment> Worn, RenderGraphic Icon)
{
    public WeaponArt? Weapon { get; init; }
    public bool Fits(WardrobeSlot slot) => Weapon is null ? slot == Slot : slot is WardrobeSlot.LeftWeapon or WardrobeSlot.RightWeapon;
}

internal sealed record WeaponArt(
    WeaponId Kind,
    Worn RightHand,
    Worn LeftHand,
    ImmutableArray<Attachment> Carrier,
    ImmutableArray<Attachment> StowedFromBehind)
{
    public Worn RightHandAtSide { get; init; } = RightHand;
}

/// <summary>
/// The player's inventory and equipped items. The current pose determines where each weapon is drawn.
/// </summary>
internal sealed class Wardrobe
{
    public const int Columns = 6, Rows = 6;

    private readonly WardrobeItem?[] _inventory = new WardrobeItem?[Columns * Rows];
    private readonly WardrobeItem?[] _equipped = new WardrobeItem?[Enum.GetValues<WardrobeSlot>().Length];
    private readonly PersonWizardClothing.CapeRig _cape = new();

    public Wardrobe(HeroMoves moves)
    {
        Moves = moves;
        static RenderGraphic PartIcon(string key) => GameResources.Shared.Get<CharacterPart>(key).Visual;
        WardrobeItem[] spares =
        [
            new("boot", "Boot", WardrobeSlot.Shoes, [PersonWardrobe.Boot(LeftFootArt), PersonWardrobe.Boot(RightFootArt)], PartIcon("gear/boot")),
            new("sandal", "Sandal", WardrobeSlot.Shoes, [PersonWardrobe.Sandal(LeftFootArt), PersonWardrobe.Sandal(RightFootArt)], PartIcon("gear/sandal")),
            new("glove-leather", "Leather glove", WardrobeSlot.Gloves, [PersonWardrobe.GloveLeather(LeftHandArt), PersonWardrobe.GloveLeather(RightHandArt)], PartIcon("gear/glove-leather")),
            new("glove-steel", "Steel glove", WardrobeSlot.Gloves, [PersonWardrobe.GloveSteel(LeftHandArt), PersonWardrobe.GloveSteel(RightHandArt)], PartIcon("gear/glove-steel")),
            new("copper-greaves", "Copper greaves", WardrobeSlot.Shins,
                [PersonWardrobe.CopperGreaves(LeftShinArt), PersonWardrobe.CopperGreaves(RightShinArt, localTransform: Similarity2D.FlipX)], PartIcon("gear/copper-greaves")),
            .. WeaponCatalog.All.Where(item => !item.Kind.IsNone && !WeaponLoadout.Starting.Contains(item.Kind)).Select(WeaponItem),
            new("wizard-hat", "Wizard hat", WardrobeSlot.Head, [PersonWizardClothing.Hat(HeadArt)], PersonWizardClothing.HatIcon()),
            new("wizard-robe", "Wizard robe", WardrobeSlot.Robe, PersonWizardClothing.Robe(), PersonWizardClothing.RobeIcon()),
            new("cape", "Crimson cape", WardrobeSlot.Cape, _cape.Front, PersonWizardClothing.CapeIcon()),
        ];
        WardrobeItem[] plate =
        [
            PlateItem("plate-boot", "Plate boots", WardrobeSlot.Shoes, "armor/plate-boot", LeftFootArt, RightFootArt),
            PlateItem("plate-greave", "Steel greaves", WardrobeSlot.Shins, "armor/plate-greave", LeftShinArt, RightShinArt),
            PlateItem("plate-cuisse", "Cuisses", WardrobeSlot.Thighs, "armor/plate-cuisse", LeftThighArt, RightThighArt),
            PlateItem("plate-fauld", "Fauld", WardrobeSlot.Hips, "armor/plate-fauld", HipsArt),
            PlateItem("plate-cuirass", "Cuirass", WardrobeSlot.Torso, "armor/plate-cuirass", BodyArt),
            PlateItem("plate-pauldron", "Pauldrons", WardrobeSlot.Shoulders, "armor/plate-pauldron", LeftShoulderArt, RightShoulderArt),
            PlateItem("plate-rerebrace", "Rerebraces", WardrobeSlot.UpperArms, "armor/plate-rerebrace", LeftUpperArmArt, RightUpperArmArt),
            PlateItem("plate-vambrace", "Vambraces", WardrobeSlot.Forearms, "armor/plate-vambrace", LeftForearmArt, RightForearmArt),
            PlateItem("plate-gauntlet", "Gauntlets", WardrobeSlot.Gloves, "armor/plate-gauntlet", LeftHandArt, RightHandArt),
            PlateItem("plate-gorget", "Gorget", WardrobeSlot.Neck, "armor/plate-gorget", NeckArt),
            PlateItem("plate-helmet", "Plate helmet", WardrobeSlot.Head, "armor/plate-helmet", HeadArt),
        ];
        spares.CopyTo(_inventory, 0);
        foreach (var item in plate) _equipped[(int)item.Slot] = item;
        var left = WeaponItem(WeaponCatalog.Get(WeaponLoadout.Starting.Left));
        var right = WeaponItem(WeaponCatalog.Get(WeaponLoadout.Starting.Right));
        _equipped[(int)WardrobeSlot.LeftWeapon] = left;
        _equipped[(int)WardrobeSlot.RightWeapon] = right;
        Items = [.. spares, .. plate, left, right];
    }

    private static WardrobeItem WeaponItem(WeaponDefinition item)
    {
        var (grip, leftGrip, stowed, behind) = item.Style switch
        {
            SwingStyle.Thrust => (RightGrip, LeftGrip, SpearSling, SpearSlingBackView),
            SwingStyle.Bow => (BowHand, LeftWeaponHand, SpearSling, SpearSlingBackView),
            SwingStyle.Shield or SwingStyle.Throw => (RightGrip, LeftGrip, Back, BackView),
            _ => (SwordHand, LeftWeaponHand, Back, BackView)
        };
        // What a weapon comes with (a sheath, a quiver, a bag) is worn the whole time the weapon is equipped: where it says,
        // or wherever the weapon is put away. A weapon put away inside one that hides it is not drawn.
        ImmutableArray<Attachment> Carrier(MountId put) => item.Carrier is { } worn ? [worn.Part.Bind(worn.Mount ?? put)] : [];
        ImmutableArray<Attachment> Stowed(MountId put) => item.Carrier is { HidesWeapon: true } ? Carrier(put) : item.Art(put).AddRange(Carrier(put));
        // On the far (right) arm, tuck a resting shield behind the torso/legs at the hero's side, and bring it forward
        // in front of the torso, far arm, and both legs (behind the near arm) whenever raised in guard or bashing.
        var rightAtSide = item.InHand(grip);
        var right = item is { Style: SwingStyle.Shield, Part: { } shieldPart }
            ? shieldPart.Wear(grip, item.Id, layerOffset: -0.242f)
            : rightAtSide;
        var art = new WeaponArt(item.Kind, right, item.InHand(leftGrip), Carrier(stowed), Stowed(behind))
        {
            RightHandAtSide = rightAtSide
        };
        var slot = item.Style == SwingStyle.Bow ? WardrobeSlot.RightWeapon : WardrobeSlot.LeftWeapon;
        // Its icon is what is seen of it put away: the weapon, or what hides it.
        var icon = item.Carrier is { HidesWeapon: true } hidden ? hidden.Part.Visual : item.Icon;
        return new(item.Id, item.Name, slot, Stowed(stowed), icon) { Weapon = art };
    }

    private static WardrobeItem PlateItem(string id, string name, WardrobeSlot slot, string partKey, MountId mount, MountId? otherMount = null)
    {
        var part = PersonPlateArmor.Part(partKey);
        ImmutableArray<Attachment> worn = otherMount is { } other
            ? [part.Bind(mount, name: id), part.Bind(other, name: id)]
            : [part.Bind(mount, name: id)];
        return new(id, name, slot, worn, part.Visual);
    }

    public HeroMoves Moves { get; }
    public IReadOnlyList<WardrobeItem> Items { get; }
    public IReadOnlyList<WardrobeItem?> Inventory => _inventory;
    public WardrobeItem? Equipped(WardrobeSlot slot) => Enum.IsDefined(slot) ? _equipped[(int)slot] : null;
    public WeaponLoadout Weapons => new(Equipped(WardrobeSlot.LeftWeapon)?.Weapon?.Kind ?? WeaponId.None,
        Equipped(WardrobeSlot.RightWeapon)?.Weapon?.Kind ?? WeaponId.None);
    public event Action? Changed;

    public bool Equip(int cell)
    {
        if (!ValidCell(cell) || _inventory[cell] is not { } item) return false;
        var slot = item.Slot;
        if (item.Weapon is not null && Equipped(slot) is not null)
        {
            var other = slot == WardrobeSlot.LeftWeapon ? WardrobeSlot.RightWeapon : WardrobeSlot.LeftWeapon;
            if (Equipped(other) is null) slot = other;
        }
        return Equip(cell, slot);
    }

    public bool Equip(int cell, WardrobeSlot slot)
    {
        if (!Enum.IsDefined(slot) || !ValidCell(cell) || _inventory[cell] is not { } item || !item.Fits(slot)) return false;
        (_inventory[cell], _equipped[(int)slot]) = (_equipped[(int)slot], item);
        Changed?.Invoke();
        return true;
    }

    public bool Unequip(WardrobeSlot slot, int cell = -1)
    {
        if (!Enum.IsDefined(slot)) return false;
        if (cell == -1) cell = Array.FindIndex(_inventory, item => item is null);
        if (!ValidCell(cell) || _equipped[(int)slot] is not { } worn || (_inventory[cell] is { } replacement && !replacement.Fits(slot)))
            return false;
        (_inventory[cell], _equipped[(int)slot]) = (worn, _inventory[cell]);
        Changed?.Invoke();
        return true;
    }

    public bool Move(int from, int to)
    {
        if (!ValidCell(from) || !ValidCell(to) || from == to || _inventory[from] is null) return false;
        (_inventory[from], _inventory[to]) = (_inventory[to], _inventory[from]);
        return true;
    }

    public bool SwapEquipped(WardrobeSlot from, WardrobeSlot to)
    {
        if (from == to || !Enum.IsDefined(to) || Equipped(from) is not { } item || !item.Fits(to)) return false;
        (_equipped[(int)from], _equipped[(int)to]) = (_equipped[(int)to], item);
        Changed?.Invoke();
        return true;
    }

    private static bool ValidCell(int cell) => cell >= 0 && cell < Columns * Rows;

    /// <summary>
    /// Fills <paramref name="drawn"/> with everything drawn for a pose, replacing what it held: the hero and what is
    /// equipped, with the active weapon in its equipped hand. Stowed weapons ride on the back.
    /// </summary>
    public void Dress(List<Attachment> drawn, CharacterPose pose, SkeletonClip2D clip, float seconds, WeaponId gear, Vector2f capeAirflow = default)
    {
        var helmetOn = Equipped(WardrobeSlot.Head) is { Id: "plate-helmet" };
        drawn.Clear();
        Moves.Hero.AppendDrawn(drawn, pose, helmetOn
            ? static worn => worn.Mount is not (SwordHand or BowHand or HeadArt)
            : static worn => worn.Mount is not (SwordHand or BowHand));
        foreach (var item in _equipped)
        {
            if (item is null) continue;
            if (item.Slot == WardrobeSlot.Cape)
            {
                _cape.Dress(drawn, capeAirflow, pose.SeenFromBehind);
                continue;
            }
            if (item.Slot == WardrobeSlot.Robe)
            {
                PersonWizardClothing.DressRobe(drawn, item.Worn, pose.Posed);
                continue;
            }
            var pieces = item.Worn;
            if (item.Weapon is { } weapon)
            {
                var style = WeaponCatalog.Get(weapon.Kind).Style;
                var inHand = style == SwingStyle.Shield ||
                    (weapon.Kind == gear && (style != SwingStyle.Slash || clip.SwordInHand(seconds)));
                if (inHand)
                {
                    var left = ReferenceEquals(item, Equipped(WardrobeSlot.LeftWeapon));
                    // Either face can be visible at rest. Only a nearly edge-on shield is raised.
                    var rightShieldAtRest = !left && style == SwingStyle.Shield && weapon.Kind != gear
                        && MathF.Abs(pose.MountFrame(RightGrip).ZAxis.Z) > MathF.Cos(1.08f);
                    var held = left ? weapon.LeftHand : rightShieldAtRest ? weapon.RightHandAtSide : weapon.RightHand;
                    held.AppendDrawn(drawn, pose);
                    pieces = weapon.Carrier;
                }
                else if (pose.SeenFromBehind)
                {
                    pieces = weapon.StowedFromBehind;
                }
            }
            drawn.AddRange(pieces.AsSpan());
        }
    }
}
