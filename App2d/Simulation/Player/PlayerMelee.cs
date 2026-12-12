using App2d.Animation;
using App2d.Core;
using App2d.Core.Characters;
using App2d.Core.Collision;
using App2d.Core.Geometry.Primitives;
using App2d.Core.Physics;
using App2d.Simulation.Combat;

namespace App2d.Simulation.Player;

/// <summary>Chooses a hand action and applies its gameplay effects. AttackPlayback owns the timeline.</summary>
internal sealed class PlayerMelee
{
    private readonly AttackPlayback _playback = new();
    private readonly AttackExecution _execution;
    private Vector2f _knockback;
    private readonly HeroCombat _hero;
    private readonly Func<AttackPlayback.Contact, HitWindow, CharacterPose> _poseForHit;
    private readonly Action<float> _attackStarted, _downAttackStarted;
    private readonly Action<ThrowProfile, float> _thrown;
    private readonly Action<WeaponEvent> _publish;
    private readonly Func<Rect2f, bool> _overlapsSpikes;
    private readonly RigidBody2D _owner;
    private bool _hasBounced, _bouncePending;

    public PlayerMelee(CollisionSystem2D collision, RigidBody2D owner, Faction faction,
        Action<float> attackStarted, Action<WeaponEvent> publish, Action<float> downAttackStarted,
        Func<Rect2f, bool> overlapsSpikes, HeroCombat hero, Action<ThrowProfile, float> thrown,
        Func<AttackPlayback.Contact, HitWindow, CharacterPose> poseForHit)
    {
        _execution = new(collision, owner.EntityId, faction, attack =>
        {
            attack.Knockback = _ => _knockback;
            attack.Landed = _ => OnHit();
        });
        _owner = owner;
        _hero = hero;
        _poseForHit = poseForHit;
        _attackStarted = attackStarted;
        _downAttackStarted = downAttackStarted;
        _publish = publish;
        _overlapsSpikes = overlapsSpikes;
        _thrown = thrown;
    }

    public bool IsAttackActive => _playback.IsInProgress;
    public AttackState CaptureActionState() => _playback.CaptureActionState();
    public WeaponId ContactWeapon => _playback.Hit?.Profile.Weapon ?? WeaponId.None;
    public bool PastDamageWindow => _playback.PastDamageWindow;

    public void AppendActiveHitboxes(List<Collider2D> hitboxes, bool swordsOnly = false)
    {
        foreach (var sensor in _execution.Active)
        {
            if (!swordsOnly || sensor.Attack.Impact == ImpactKind.Sword) hitboxes.Add(sensor.Collider);
        }
    }

    public void Use(WeaponId weapon, WeaponHand hand, float facing, bool downward)
    {
        var style = WeaponCatalog.Get(weapon).Style;
        var down = downward && style == SwingStyle.Slash;
        var last = _playback.Profile;
        // A downward press must recheck airborne eligibility. Throws only buffer another throw.
        if (IsAttackActive && (down || last?.Kind == AttackKind.Downward ||
            (style == SwingStyle.Throw) != (last?.Kind == AttackKind.Throw))) return;

        var action = style switch
        {
            SwingStyle.Slash when down => HeroCombat.DownAttack,
            SwingStyle.Slash => _hero.Chain(last?.Weapon == weapon ? last.Timing.Action.Name : null, _playback.SinceEnd),
            SwingStyle.Thrust => HeroCombat.SpearThrust,
            SwingStyle.Overhead => HeroCombat.Overhead,
            SwingStyle.Shield => HeroCombat.ShieldBash,
            SwingStyle.Punch => hand == WeaponHand.Left ? HeroCombat.LeftPunch : HeroCombat.RightPunch,
            SwingStyle.Throw => HeroCombat.Throw,
            _ => throw new ArgumentOutOfRangeException(nameof(weapon))
        };
        AttackProfile profile = style == SwingStyle.Throw ? _hero.ThrowProfile(weapon) : _hero.Profile(action, weapon, hand);
        if (_playback.TryStart(profile, MathF.Sign(facing))) Started(profile);
    }

    private void Started(AttackProfile profile)
    {
        if (profile.Kind == AttackKind.Downward)
        {
            _hasBounced = _bouncePending = false;
            _downAttackStarted(profile.Timing.Duration);
        }
        else _attackStarted(profile.Timing.Duration);
    }

    public void UpdateAfterPhysics(float deltaSeconds, float facing)
    {
        var started = _playback.Update(deltaSeconds);
        foreach (var e in _playback.Events)
        {
            if (e.IsCue && e.Sound is { } sound && e.Name != CharacterAnimator.Launch)
                _publish(new PlayerActionSound(_owner.Position, sound));
        }
        if (_playback.Released is { } toss) _thrown(toss, facing);
        if (started) Started(_playback.Profile!);
    }

    public CharacterPose? SyncHitboxes()
    {
        _execution.Disable();
        if (_playback.Hit is not { } contact) return null;
        var down = contact.Profile.Kind == AttackKind.Downward;
        _knockback = down ? new(0, -285f) : new(contact.Facing * 520f, 285f);
        Vector2f direction = down ? new(0, -1) : new(contact.Facing, 0);
        CharacterPose? pose = null;
        foreach (var hit in _playback.OpenHits)
        {
            pose = _poseForHit(contact, hit);
            _execution.Place(contact.Clock, hit, _owner.Position, pose, _hero.WorldUnitsPerModelUnit, contact.Facing < 0, direction);
        }
        if (!down || _hasBounced) return pose;
        foreach (var sensor in _execution.Active)
        {
            if (!_overlapsSpikes(sensor.Collider.WorldBounds)) continue;
            _publish(new SwordImpact(_owner.Position));
            OnHit();
            break;
        }
        return pose;
    }

    private void OnHit()
    {
        if (_hasBounced || _playback.Hit?.Profile.Kind != AttackKind.Downward) return;
        _hasBounced = _bouncePending = true;
    }

    public bool ConsumeBounce()
    {
        var pending = _bouncePending;
        _bouncePending = false;
        return pending;
    }

    public void Reset()
    {
        _playback.Cancel();
        _execution.Disable();
        _hasBounced = _bouncePending = false;
    }
}
