using App2d.Cast.Skeletons;
using App2d.Simulation.Player;
using App2d.Core;
using App2d.Core.Characters;
using App2d.Simulation.Combat;

namespace App2d.Animation;

public sealed partial class HeroDirector
{
    private readonly HeroFrameHistory _history = new();
    private readonly HeroHitstop _hitstop = new(Hitstop.Curve);
    private readonly HeroAttachmentReactions _face = new();

    private CharacterPlayback? _delayed;
    private CharacterPlayback? _finishing;
    private bool _showDelayed;
    internal CharacterFrame VisualFrame => _showDelayed ? _delayed!.Frame : Animator.Frame;
    internal CharacterPose VisualPose => _showDelayed ? _delayed!.Pose : Animator.Pose;

    internal float Scale => worldUnitsPerModelUnit;
    internal Func<PlayerState, CharacterFrame, PoseOverlay?>? EquipmentStance { private get; set; }

    /// <summary>Translate player state into animation requests and present the resulting frame.</summary>
    internal void Step(PlayerState state, Vector2f feet, float dt)
    {
        if (state.Weapons != State.Weapons)
        {
            // An equipment change takes effect immediately, even between ticks.
            Animator.Reset();
            ResetContact();
            _history.Clear();
        }
        if (state.LandingSpeedThisFrame > 0 && state.LandingSpeedThisFrame >= HardLandingSpeed)
            _face.Land();
        if (state.IsGrounded && state.GroundVelocity != Vector2f.Zero)
            Animator.Carry(state.GroundVelocity * dt / Scale);
        ApplyState(state, feet, Clock + dt);
        _history.Record(Clock, _frame);
        var wasDelayed = _showDelayed;
        Sample(_frame, dt);
        var visual = _hitstop.Sample(_history, Clock, _frame);
        if (visual == _frame) return;

        _delayed ??= new(moves.Skeleton);
        // Each hitstop starts clean, then blends its own clip changes as the live pose would.
        if (!wasDelayed) _delayed.Reset();
        _delayed.Sample(visual, dt, Clock, _position, State.Facing < 0, [Stance(visual)], CharacterPlayback.BlendTime(visual.PropClip));
        Animator.Character.ApplyAttachmentState(_delayed.Pose, PersonFace.Slot, _face.State);
        _showDelayed = true;
    }

    // Only while gameplay is suspended (briefing or celebration).
    internal void AdvancePresentation(float dt)
    {
        Advance(dt);
        Sample(_frame, dt);
    }

    private void Sample(CharacterFrame frame, float dt)
    {
        _showDelayed = false;
        Animator.Sample(frame, dt, Clock, _position, State.Facing < 0 ? -1 : 1, [Stance(frame)], CharacterPlayback.BlendTime(frame.PropClip));
        var pose = Animator.Pose;
        // Falling starts with the clip's expression, then escalates with time in the air.
        var authored = pose.AttachmentState(PersonFace.Slot);
        _face.Update(State, dt, authored, falling: frame.Key == HeroMoves.Fall && frame.Overlay is null);
        Animator.Character.ApplyAttachmentState(pose, PersonFace.Slot, _face.State);
    }

    // A finishing step can already be showing recovery or the next buffered action.
    // Sample its outgoing contact separately so neither the new pose nor its transitions are disturbed.
    internal CharacterPose PoseForHit(AttackPlayback.Contact contact, HitWindow hit)
    {
        if (!contact.Clock.Complete) return Animator.Pose;
        // Sample at strike if a long tick crossed the entire window, otherwise the last active time.
        var seconds = Math.Clamp(contact.Clock.PreviousClipTime, hit.Start, hit.Finish);
        var profile = contact.Profile;
        var mask = UseUpperBody(State, profile.Kind) ? PersonSkeleton.UpperBody : null;
        var frame = Locomotion(profile.Weapon).WithAction(profile.Timing.Action, seconds, mask);
        frame = moves.EquipHand(frame, State.Weapons.Left);
        _finishing ??= new(moves.Skeleton);
        _finishing.Sample(frame with { Planted = false }, 0, Clock, _position, contact.Facing < 0, [Stance(frame)]);
        return _finishing.Pose;
    }

    private PoseOverlay? Stance(CharacterFrame frame) => State.IsAlive ? EquipmentStance?.Invoke(State, frame) : null;

    internal void PresentContact(CombatDamage damage, EntityId2D playerId) => _hitstop.Present(damage, playerId, Clock);
    internal void ResetContact()
    {
        _hitstop.Reset();
        _showDelayed = false;
        _delayed?.Reset();
    }
}
