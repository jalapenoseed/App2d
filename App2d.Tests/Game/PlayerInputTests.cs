using App2d.Core.Input;

namespace App2d.Tests.Game;

public sealed class PlayerInputTests
{
    [Theory]
    [InlineData(GamepadButton2D.LeftTrigger)]
    [InlineData(GamepadButton2D.RightTrigger)]
    [InlineData(GamepadButton2D.LeftShoulder)]
    [InlineData(GamepadButton2D.RightShoulder)]
    [InlineData(GamepadButton2D.X)]
    [InlineData(GamepadButton2D.B)]
    [InlineData(GamepadButton2D.A)]
    [InlineData(GamepadButton2D.Y)]
    public void ControllerWeaponsSpellsAndJumpHaveIndependentBindings(GamepadButton2D button)
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetGamepad(new(default, button, button, default)
        {
            IsConnected = true
        });
        var command = mapper.Capture(input);
        Assert.Equal(button == GamepadButton2D.LeftTrigger, command.LeftWeaponHeld);
        Assert.Equal(button == GamepadButton2D.RightTrigger, command.RightWeaponHeld);
        Assert.Equal(button is GamepadButton2D.LeftShoulder or GamepadButton2D.RightShoulder, command.DashHeld);
        Assert.Equal(button == GamepadButton2D.X, command.BlastHeld);
        Assert.Equal(button == GamepadButton2D.Y, command.StickyBlastHeld);
        Assert.Equal(button == GamepadButton2D.B, command.HealHeld);
        Assert.Equal(button == GamepadButton2D.A, command.JumpHeld);
        input.SetGamepad(default);
        Assert.Equal(default, mapper.Capture(input));
    }

    [Fact]
    public void DeviceViewsReportTheSameHeldPressedAndReleasedLifecycle()
    {
        var input = new InputState();
        input.SetKey(Keys.Space, true);
        input.SetMouseButton(MouseButtons.Left, true);
        input.SetGamepad(new(default, GamepadButton2D.A, GamepadButton2D.A, default)
        {
            IsConnected = true
        });

        Assert.True(input.Keyboard.IsDown(Keys.Space));
        Assert.True(input.Keyboard.WasPressed(Keys.Space));
        Assert.True(input.Mouse.IsDown(MouseButtons.Left));
        Assert.True(input.Mouse.WasPressed(MouseButtons.Left));
        Assert.True(input.Gamepad.IsDown(GamepadButton2D.A));
        Assert.True(input.Gamepad.WasPressed(GamepadButton2D.A));

        input.EndFrame();
        Assert.True(input.Keyboard.IsDown(Keys.Space));
        Assert.True(input.Mouse.IsDown(MouseButtons.Left));
        Assert.True(input.Gamepad.IsDown(GamepadButton2D.A));
        Assert.False(input.Keyboard.WasPressed(Keys.Space));
        Assert.False(input.Mouse.WasPressed(MouseButtons.Left));
        Assert.False(input.Gamepad.WasPressed(GamepadButton2D.A));

        input.SetKey(Keys.Space, false);
        input.SetMouseButton(MouseButtons.Left, false);
        input.SetGamepad(new(default, default, default, GamepadButton2D.A)
        {
            IsConnected = true
        });
        Assert.True(input.Keyboard.WasReleased(Keys.Space));
        Assert.True(input.Mouse.WasReleased(MouseButtons.Left));
        Assert.True(input.Gamepad.WasReleased(GamepadButton2D.A));
    }

    [Fact]
    public void BriefTapSurvivesUntilOneSimulationTick()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetKey(Keys.Space, true);
        input.SetKey(Keys.Space, false);
        // A tap inside one tick is reported as a one-tick hold; the simulation derives the press.
        var first = mapper.Capture(input);
        Assert.True(first.JumpHeld);
        input.EndFrame();
        var second = mapper.Capture(input);
        Assert.False(second.JumpHeld);
    }

    [Fact]
    public void ReleasingOneAttackBindingDoesNotReleaseAnotherOrStartAnotherAttack()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetKey(Keys.F, true);
        Assert.True(mapper.Capture(input).LeftWeaponHeld);
        input.EndFrame();
        input.SetMouseButton(MouseButtons.Left, true);
        Assert.True(mapper.Capture(input).LeftWeaponHeld);
        input.EndFrame();
        input.SetKey(Keys.F, false);
        Assert.True(mapper.Capture(input).LeftWeaponHeld); // The mouse still holds the logical button.
        input.EndFrame();
        input.SetMouseButton(MouseButtons.Left, false);
        Assert.False(mapper.Capture(input).LeftWeaponHeld);
    }

    [Fact]
    public void KeyboardAndControllerShareJumpState()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetKey(Keys.Space, true);
        Assert.True(mapper.Capture(input).JumpHeld);
        input.EndFrame();
        var pad = new GamepadState2D(default, GamepadButton2D.A, GamepadButton2D.A, default);
        input.SetGamepad(pad);
        Assert.True(mapper.Capture(input).JumpHeld);
        input.SetKey(Keys.Space, false);
        pad = pad with
        {
            Pressed = default
        };
        input.SetGamepad(pad);
        Assert.True(mapper.Capture(input).JumpHeld); // The pad still holds the logical button.
        input.EndFrame();
        // A disconnected controller contributes no held buttons.
        input.SetGamepad(default);
        Assert.False(mapper.Capture(input).JumpHeld);
    }

    [Fact]
    public void UpOnlyClimbsAndShiftDoesNotDisableVerticalMovement()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetKey(Keys.Up, true);
        input.SetKey(Keys.ShiftKey, true);
        var command = mapper.Capture(input);
        Assert.Equal(1f, command.ClimbY);
        Assert.True(command.DashHeld);
        Assert.False(command.JumpHeld);
        input.EndFrame();
        input.SetKey(Keys.Up, false);
        input.SetKey(Keys.Down, true);
        input.SetKey(Keys.Space, true);
        command = mapper.Capture(input);
        Assert.Equal(-1f, command.ClimbY);
        Assert.True(command.DownHeld);
        Assert.True(command.JumpHeld);
    }

    [Fact]
    public void DevAndReservedKeysDoNotProduceGameplayActions()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        foreach (var key in new[] { Keys.E, Keys.B, Keys.F3 })
        {
            input.SetKey(key, true);
        }

        Assert.Equal(default, mapper.Capture(input));
    }

    [Fact]
    public void SuppressionCancelsActionsAndRequiresReleaseBeforeKeyboardRepeat()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetKey(Keys.F, true);
        Assert.True(mapper.Capture(input).LeftWeaponHeld);
        input.SetSuppressed(true);
        Assert.Equal(default, mapper.Capture(input));
        input.SetSuppressed(false);
        input.SetKey(Keys.F, true); // OS key repeat from the original hold.
        Assert.Equal(default, mapper.Capture(input));
        input.SetKey(Keys.F, false);
        input.SetKey(Keys.F, true);
        Assert.True(mapper.Capture(input).LeftWeaponHeld);
    }

    [Fact]
    public void FocusLossClearsPendingEventsAndSuppressesControllerToo()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetKey(Keys.Space, true);
        input.SetWindowActive(false);
        var pad = new GamepadState2D(default, GamepadButton2D.X, GamepadButton2D.X, default);
        input.SetGamepad(pad);
        Assert.True(input.IsSuppressed);
        Assert.False(input.Keyboard.WasPressed(Keys.Space));
        Assert.Equal(default, mapper.Capture(input));
        input.SetWindowActive(true);
        Assert.False(input.IsSuppressed);
        Assert.Equal(default, mapper.Capture(input));
    }

    [Fact]
    public void EditorTransitionDoesNotCarryPaintingIntoAnAttack()
    {
        var input = new InputState();
        var mapper = new PlayerInput();
        input.SetMouseButton(MouseButtons.Left, true);
        input.CancelButtons();
        Assert.Equal(default, mapper.Capture(input));
        input.SetMouseButton(MouseButtons.Left, false);
        input.SetMouseButton(MouseButtons.Left, true);
        Assert.True(mapper.Capture(input).LeftWeaponHeld);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TriggerAttackIsBlockedOnConnectAndUsesSeparatePressAndReleaseThresholds(bool left)
    {
        var device = new XboxControllerInput2D();
        var button = left ? GamepadButton2D.LeftTrigger : GamepadButton2D.RightTrigger;
        GamepadState2D Sample(byte value) => device.Update(0, default, left ? (byte)0 : value, leftTrigger: left ? value : (byte)0);
        Assert.False(Sample(255).IsDown(button));
        Assert.False(Sample(0).WasPressed(button));
        Assert.True(Sample(40).WasPressed(button));
        Assert.True(Sample(25).IsDown(button));
        Assert.False(Sample(39).WasPressed(button));
        Assert.True(Sample(24).WasReleased(button));
        Assert.True(Sample(40).WasPressed(button));
    }

    [Fact]
    public void ControllerResumeIgnoresHeldButtonsUntilReleased()
    {
        var device = new XboxControllerInput2D();
        Assert.Equal(GamepadButton2D.None, device.Update((ushort)GamepadButton2D.X, default, 255).Down);
        device.Update(0, default, 0);
        Assert.Equal(GamepadButton2D.X, device.Update((ushort)GamepadButton2D.X, default, 0).Pressed);
        device.Reset();
        Assert.Equal(GamepadButton2D.None, device.Update((ushort)GamepadButton2D.X, default, 0).Down);
    }

    [Fact]
    public void StickDeadZoneRemovesDriftAndKeepsFullDiagonalWithinUnitLength()
    {
        var device = new XboxControllerInput2D();
        Assert.Equal(Vector2f.Zero, device.Update(0, new Vector2f(100, -100), 0).LeftStick);
        var diagonal = device.Update(0, new Vector2f(short.MaxValue, short.MinValue), 0).LeftStick;
        Assert.InRange(diagonal.Length(), 0.999f, 1.001f);
        Assert.True(diagonal.X > 0 && diagonal.Y < 0);
    }

    [Fact]
    public void GamepadStateCarriesBothSticksAndTriggerValues()
    {
        var device = new XboxControllerInput2D();
        var state = device.Update(0, new Vector2f(short.MaxValue, 0), 128,
            new Vector2f(0, short.MaxValue), 255);

        Assert.True(state.IsConnected);
        Assert.Equal(Vector2f.UnitX, state.LeftStick);
        Assert.Equal(Vector2f.UnitY, state.RightStick);
        Assert.Equal(1f, state.LeftTrigger);
        Assert.InRange(state.RightTrigger, 0.50f, 0.51f);
    }
}
