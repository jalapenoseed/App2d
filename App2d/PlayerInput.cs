using App2d.Core.Input;
using App2d.Core.Validation;
using App2d.Simulation.Player;

namespace App2d;

/// <summary>
/// Default gameplay bindings and conversion to device-independent, held-state person
/// commands. Presses and releases are derived by the simulation from consecutive commands.
/// </summary>
public sealed class PlayerInput
{
    private static readonly ButtonBinding Left = new([Keys.A, Keys.Left], GamepadButton2D.DPadLeft);
    private static readonly ButtonBinding Right = new([Keys.D, Keys.Right], GamepadButton2D.DPadRight);
    private static readonly ButtonBinding Up = new([Keys.W, Keys.Up], GamepadButton2D.DPadUp);
    private static readonly ButtonBinding Down = new([Keys.S, Keys.Down], GamepadButton2D.DPadDown);
    private static readonly ButtonBinding Jump = new([Keys.Space], GamepadButton2D.A);
    private static readonly ButtonBinding Dash = new([Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey], GamepadButton2D.LeftShoulder | GamepadButton2D.RightShoulder);
    private static readonly ButtonBinding LeftWeapon = new([Keys.F], GamepadButton2D.LeftTrigger, MouseButtons.Left);
    private static readonly ButtonBinding RightWeapon = new([Keys.Q], GamepadButton2D.RightTrigger, MouseButtons.Right);
    private static readonly ButtonBinding Blast = new([Keys.C], GamepadButton2D.X);
    private static readonly ButtonBinding StickyBlast = new([Keys.V], GamepadButton2D.Y);
    private static readonly ButtonBinding Heal = new([Keys.R], GamepadButton2D.B);
    // E is reserved for Interact once gameplay has an interaction command.

    private InputButtonState _jump;
    private InputButtonState _dash;
    private InputButtonState _leftWeapon;
    private InputButtonState _rightWeapon;
    private InputButtonState _heal;
    private InputButtonState _blast;
    private InputButtonState _stickyBlast;

    public PlayerCommand Capture(InputState input)
    {
        Ensure.NotNull(input);
        if (input.IsSuppressed)
        {
            Reset();
            return default;
        }

        _jump = Jump.Read(input, _jump);
        _dash = Dash.Read(input, _dash);
        _leftWeapon = LeftWeapon.Read(input, _leftWeapon);
        _rightWeapon = RightWeapon.Read(input, _rightWeapon);
        _heal = Heal.Read(input, _heal);
        _blast = Blast.Read(input, _blast);
        _stickyBlast = StickyBlast.Read(input, _stickyBlast);
        var moveX = Axis(Left, Right, input, input.Gamepad.LeftStick.X);
        var climbY = Axis(Down, Up, input, input.Gamepad.LeftStick.Y);
        var downHeld = Down.Read(input).Held || input.Gamepad.LeftStick.Y < -0.5f;

        return new PlayerCommand(
            moveX,
            climbY,
            JumpHeld: Pulse(_jump),
            DashHeld: Pulse(_dash),
            DownHeld: downHeld,
            LeftWeaponHeld: Pulse(_leftWeapon),
            RightWeaponHeld: Pulse(_rightWeapon),
            HealHeld: Pulse(_heal),
            BlastHeld: Pulse(_blast),
            StickyBlastHeld: Pulse(_stickyBlast));
    }

    public void Reset()
    {
        _jump = _dash = _leftWeapon = _rightWeapon = _heal = _blast = _stickyBlast = default;
    }

    /// <summary>A tap that begins and ends inside one tick still reaches the simulation as a one-tick hold.</summary>
    private static bool Pulse(InputButtonState button) => button.Held || button.Pressed;

    private static float Axis(ButtonBinding negative, ButtonBinding positive, InputState input, float analog)
    {
        return Math.Clamp((positive.Read(input).Held ? 1f : 0f) - (negative.Read(input).Held ? 1f : 0f) + analog, -1f, 1f);
    }
}
