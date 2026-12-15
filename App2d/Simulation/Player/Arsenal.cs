using App2d.Animation;
using App2d.Core;
using App2d.Cast.Skeletons;
using App2d.Core.Collision;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Physics;
using App2d.Core.Validation;
using App2d.Simulation.Combat;
using App2d.Simulation.Enemies;
using App2d.Core.Kinematics;

namespace App2d.Simulation.Player;

public sealed partial class Arsenal
{
    private readonly PlayerMelee _melee;
    private readonly Bow _bow;
    private readonly CollisionSystem2D _collision;
    private readonly RigidBody2D _ownerBody;
    private readonly Faction _ownerFaction;
    private readonly HeroCombat _hero;
    private readonly PlayerShots _shots;
    private readonly Func<PlayerState>? _playerState;
    internal HeroDirector Director { get; }
    private readonly CharacterColliders _hurtboxes;
    private HeldShield? Shield { get; set; }
    private Collider2D? _guard;
    private bool _shieldHeld;
    private readonly List<Collider2D> _hitboxes = [];

    public Arsenal(EntityIdAllocator2D ids, RigidBody2D ownerBody, CollisionSystem2D collision, CollisionMask worldLayer, Faction ownerFaction, Func<Rect2f, bool> overlapsSpikes, HeroCombat hero, Func<float, Vector2f> bowLaunchPoint, Health health, SpellTuning spells, Func<PlayerState>? playerState = null, float hardLandingSpeed = 0)
    {
        Ensure.NotNull(ids);
        Ensure.NotNull(ownerBody);
        Ensure.NotNull(collision);
        _collision = collision;
        _ownerBody = ownerBody;
        _ownerFaction = ownerFaction;
        _hero = hero;
        _playerState = playerState;
        Director = new(new(hero.Character), hero.WorldUnitsPerModelUnit) { HardLandingSpeed = hardLandingSpeed };
        _spellHealth = health;
        _spellTuning = spells.Validate();
        _spellPosition = () => ownerBody.Position;
        _energy = _spellTuning.StartingEnergy;

        _melee = new PlayerMelee(collision, ownerBody, ownerFaction,
            _ => Director.ResetContact(), Publish,
            _ => Director.ResetContact(), overlapsSpikes,
            hero, Throw, Director.PoseForHit);
        // Arrows and what is thrown fly together; each launch says what it is.
        _shots = new(ids, collision, ownerBody.EntityId, worldLayer, hero.WorldUnitsPerModelUnit,
            (position, pointed, _) => Publish(new ShotLanded(position, pointed)));
        _bow = new((from, facing) => _shots.Launch(Launched(WeaponId.Bow), ownerBody.Position, from, facing), bowLaunchPoint, _spellPosition,
            spells.ShotChargeSeconds, spells.ShotRecoverySeconds, () => SpendEnergy(spells.ShotCost),
            Director.ResetContact, Publish);
        _blasts = new(ids, collision, ownerBody.EntityId, worldLayer, hero.WorldUnitsPerModelUnit,
            (position, _, _) => Publish(new EnergyBlastImpact(position)));
        _stickyBlasts = new(ids, collision, ownerBody.EntityId, ownerFaction, worldLayer, hero, _spellTuning, Publish);
        _blastLaunchPoint = hero.BlastLaunchPoint();
        _hurtboxes = new(hero.Character, collision, ownerBody.EntityId, hero.WorldUnitsPerModelUnit, side: ownerFaction, includedRoles: CollisionMask.Hurt);
        BindEquipment();
        SyncPose(0, ownerBody.IsMirrored ? -1f : 1f);
    }

    public event Action<WeaponEvent>? WeaponOccurred;
    private void Publish(WeaponEvent occurrence) => WeaponOccurred?.Invoke(occurrence);
    public BowState CaptureWeaponState() => _bow.CaptureState();
    /// <summary>The arrows the player has shot and the things it has thrown that are still in flight.</summary>
    public IReadOnlyList<Shot> Shots => _shots.Flying;
    public WeaponLoadout Weapons { get; private set; } = WeaponLoadout.Starting;
    public Collider2D? ActiveGuard { get; private set; }
    public bool IsGuarding { get; private set; }
    public bool IsHoldingShield => _shieldHeld;
    public void EquipWeapons(WeaponLoadout weapons)
    {
        if (Weapons == weapons) return;
        if (!WeaponCatalog.IsKnown(weapons.Left) || !WeaponCatalog.IsKnown(weapons.Right) ||
            (weapons.Left == weapons.Right && !weapons.Left.IsNone))
        {
            throw new ArgumentOutOfRangeException(nameof(weapons));
        }

        _melee.Reset();
        _bow.CancelCharge();
        _shieldHeld = false;
        IsGuarding = false;
        Weapons = weapons;
        if (_guard is not null) _collision.RemoveCollider(_guard);
        _guard = ActiveGuard = null;
        BindEquipment();
        SyncPose(0, _ownerBody.IsMirrored ? -1f : 1f);
    }
    public AttackState CaptureActionState() => _melee.IsAttackActive
        ? _melee.CaptureActionState() : _bow.CaptureActionState();

    public bool ConsumeDownAttackBounce() => _melee.ConsumeBounce();
    public bool IsDrawingBow => _bow.IsCharging;
    public void InterruptActions()
    {
        _bow.CancelCharge();
        _melee.Reset();
        _shieldHeld = false;
        IsGuarding = false;
        DisableGuard();
        CancelCast();
        _healNeedsRelease = true;
    }

    public bool IsMeleeAttackActive => _melee.IsAttackActive;

    /// <summary>
    /// Every hit box showing now: the swing's, the shots' and the blasts'. This and <see cref="GetActiveSwordHitboxes"/> fill
    /// the one list the arsenal keeps, so what either returns holds until the next call to either.
    /// </summary>
    public IReadOnlyList<Collider2D> GetActiveAttackHitboxes()
    {
        _hitboxes.Clear();
        _melee.AppendActiveHitboxes(_hitboxes);
        _shots.AppendActiveHitboxes(_hitboxes);
        _blasts.AppendActiveHitboxes(_hitboxes);
        _stickyBlasts.Shots.AppendActiveHitboxes(_hitboxes);
        return _hitboxes;
    }

    /// <summary>The swing's hit boxes that cut, such as grass.</summary>
    public IReadOnlyList<Collider2D> GetActiveSwordHitboxes()
    {
        _hitboxes.Clear();
        _melee.AppendActiveHitboxes(_hitboxes, swordsOnly: true);
        return _hitboxes;
    }

    public void BeginFrame(float deltaSeconds)
    {
        _bow.BeginFrame(deltaSeconds);
    }

    public void UpdateAfterPhysics(float deltaSeconds, float facing)
    {
        AdvanceWeapons(deltaSeconds, facing);
        ResolveCast(facing);
    }

    internal void AdvanceWeapons(float deltaSeconds, float facing)
    {
        RechargeEnergy(deltaSeconds);
        _shots.Update(deltaSeconds);
        _melee.UpdateAfterPhysics(deltaSeconds, facing);
        _bow.UpdateAfterPhysics(deltaSeconds, facing);
        _blasts.Update(deltaSeconds);
        _stickyBlasts.Shots.Update(deltaSeconds);
        if (_cast != Cast.None) _castElapsed += deltaSeconds;
        SyncPose(deltaSeconds, facing);
    }

    public void Reset()
    {
        _melee.Reset();
        _bow.Reset();
        _shots.Reset();
        _blasts.Reset();
        _stickyBlasts.Reset();
        _shieldHeld = false;
        IsGuarding = false;
        DisableGuard();
        Director.Reset();
        _hurtboxes.SyncPassive(Director.Animator.Pose, _spellHealth.IsAlive);
        CancelCast();
        _healNeedsRelease = true;
        _energy = _spellTuning.StartingEnergy;
        _energyRecharge = 0;
    }

    public void SetShieldInput(PlayerCommand command, bool canGuard)
    {
        if (Shield is not { } shield || !canGuard || _cast != Cast.None || IsDrawingBow || !_spellHealth.IsAlive)
        {
            _shieldHeld = false;
            IsGuarding = false;
            return;
        }
        _shieldHeld = (Weapons.Left == shield.Weapon && command.LeftWeaponHeld) ||
            (Weapons.Right == shield.Weapon && command.RightWeaponHeld);
        var swingingShield = _melee.IsAttackActive && _melee.CaptureActionState().Weapon == shield.Weapon;
        IsGuarding = _shieldHeld && !swingingShield;
    }

    public void SetBowInput(PlayerCommand command, bool canShoot)
    {
        var held = (Weapons.Left == WeaponId.Bow && command.LeftWeaponHeld) ||
            (Weapons.Right == WeaponId.Bow && command.RightWeaponHeld);
        _bow.SetInput(held, canShoot && _cast == Cast.None && !_melee.IsAttackActive && _energy >= _spellTuning.ShotCost);
    }

    public void UseWeapon(WeaponHand hand, float facing, bool downward = false)
    {
        var weapon = Weapons[hand];
        if (weapon == WeaponId.Bow) _bow.Use(facing);
        else if (!SpellBusy) _melee.Use(weapon, hand, facing, downward);
    }

    /// <summary>What a ranged weapon launches.</summary>
    private static Projectile Launched(WeaponId weapon) => WeaponCatalog.Get(weapon).Projectile ?? throw new InvalidDataException($"Weapon '{weapon}' launches nothing.");

    private void Throw(ThrowProfile toss, float facing)
    {
        var owner = _ownerBody.Position;
        var point = toss.LaunchPoint;
        var from = owner + new Vector2f(facing * point.X, point.Y);
        Publish(new WeaponThrown(from));
        _shots.Launch(Launched(toss.Weapon), owner, from, facing);
    }

    private void BindEquipment()
    {
        Shield = EquipShield(Weapons.Left, PersonSkeleton.LeftGrip) ?? EquipShield(Weapons.Right, PersonSkeleton.RightGrip);
        Director.EquipmentStance = Shield is { } shield ? shield.Stance : null;
    }

    private HeldShield? EquipShield(WeaponId weapon, MountId grip) =>
        WeaponCatalog.Get(weapon).Shield is { } shape ? new(weapon, grip, shape, _hero.Character.Skeleton) : null;

    internal void SyncPose(float deltaSeconds, float facing)
    {
        var swingingGuardWeapon = Shield is { } equipped && _melee.IsAttackActive && _melee.CaptureActionState().Weapon == equipped.Weapon;
        IsGuarding = _shieldHeld && !swingingGuardWeapon;
        var state = _playerState?.Invoke() ?? new PlayerState
        {
            Position = _ownerBody.Position, LinearVelocity = _ownerBody.LinearVelocity, IsGrounded = true,
            HitPoints = _spellHealth.Current, MaximumHitPoints = _spellHealth.Maximum,
            IsDrawingBow = IsDrawingBow, IsGuarding = IsGuarding,
            Action = CaptureActionState(), Spells = CaptureSpellState(), Weapons = Weapons
        };
        Director.Step(state with { Facing = facing, IsGuarding = IsGuarding }, _hero.Feet(state.Position), deltaSeconds);
        _hurtboxes.SyncPassive(Director.Animator.Pose, _spellHealth.IsAlive);
        var contactPose = _melee.SyncHitboxes();
        if (Shield is not { } shield || !_spellHealth.IsAlive)
        {
            DisableGuard();
            return;
        }

        var bashLive = _melee.ContactWeapon == shield.Weapon;
        var guardActive = bashLive || (_shieldHeld && (!swingingGuardWeapon || _melee.PastDamageWindow));
        if (guardActive)
        {
            var guard = shield.Guard;
            _guard ??= CharacterSensors.Register(_collision, guard, CollisionMask.Guard, _ownerBody.EntityId, _ownerFaction);
            _guard.Pose = guard.Place(bashLive && contactPose is not null ? contactPose : Director.Animator.Pose, _hero.WorldUnitsPerModelUnit);
            _guard.IsEnabled = true;
            ActiveGuard = _guard;
        }
        else
        {
            DisableGuard();
        }
    }

    private void DisableGuard()
    {
        if (_guard is not null) _guard.IsEnabled = false;
        ActiveGuard = null;
    }
}
