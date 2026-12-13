namespace App2d.Simulation.Player;

/// <summary>
/// One tick of player intent as held state only. Edges (pressed/released) are derived by
/// the simulation from the previous tick's command, so a lost or repeated command cannot
/// drop or double a press. Axes are clamped to [-1, 1] by the session before use.
/// </summary>
public readonly record struct PlayerCommand(
    float MoveX,
    float ClimbY,
    bool JumpHeld,
    bool DashHeld,
    bool DownHeld,
    bool LeftWeaponHeld,
    bool RightWeaponHeld = false,
    bool HealHeld = false,
    bool BlastHeld = false,
    bool StickyBlastHeld = false);
