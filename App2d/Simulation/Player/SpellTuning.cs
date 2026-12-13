using App2d.Cast.Skeletons;
using App2d.Core.Validation;

namespace App2d.Simulation.Player;

/// <summary>Shared by the session and its clients; casting art follows progress, not fixed clip lengths.</summary>
public sealed record SpellTuning : IValidatable
{
    void IValidatable.Validate() => Validate();
    public int MaximumEnergy { get; init; } = 90;
    public int StartingEnergy { get; init; } = 90;
    public float EnergyPerSecond { get; init; } = 10f;
    public int ShotCost { get; init; } = 30;
    public int HealCost { get; init; } = 30;
    public int BlastCost { get; init; } = 30;
    public float BlastSeconds { get; init; } = .6f;
    private readonly int? _stickyBlastCost;
    public int StickyBlastCost { get => _stickyBlastCost ?? BlastCost; init => _stickyBlastCost = value; }
    public float StickyBlastCastSeconds { get; init; } = .35f;
    public float StickyBlastFuseSeconds { get; init; } = 1.5f;
    public int StickyBlastDamage { get; init; } = 4;
    public float ShotChargeSeconds { get; init; } = PersonClips.BowDraw.Duration;
    public float ShotRecoverySeconds { get; init; } = PersonClips.BowAttack.Duration - PersonClips.BowDraw.Duration;
    public float HealSeconds { get; init; } = 1f;
    public float HealFraction { get; init; } = .2f;

    public SpellTuning Validate()
    {
        Ensure.Positive(MaximumEnergy);
        Ensure.InRange(StartingEnergy, 0, MaximumEnergy);
        Ensure.NonNegative(EnergyPerSecond);
        Ensure.InRange(ShotCost, 1, MaximumEnergy);
        Ensure.InRange(HealCost, 1, MaximumEnergy);
        Ensure.InRange(BlastCost, 1, MaximumEnergy);
        Ensure.Positive(BlastSeconds);
        Ensure.InRange(StickyBlastCost, 1, MaximumEnergy);
        Ensure.Positive(StickyBlastCastSeconds);
        Ensure.Positive(StickyBlastFuseSeconds);
        Ensure.Positive(StickyBlastDamage);
        Ensure.Positive(ShotChargeSeconds);
        Ensure.Positive(ShotRecoverySeconds);
        Ensure.Positive(HealSeconds);
        Ensure.InRange(HealFraction, 0f, 1f, bounds: RangeBounds.OpenClosed);
        return this;
    }
}
