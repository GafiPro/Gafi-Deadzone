using GafiDeadzone.Core;
using Xunit;

namespace GafiDeadzone.Core.Tests;

public sealed class XInputGamepadMapperTests
{
    [Fact]
    public void MapsFaceShoulderMenuAndStickButtons()
    {
        var input = new GamepadState
        {
            Buttons = GamepadButtons.Cross | GamepadButtons.Circle |
                      GamepadButtons.Square | GamepadButtons.Triangle |
                      GamepadButtons.L1 | GamepadButtons.R1 |
                      GamepadButtons.L3 | GamepadButtons.R3 |
                      GamepadButtons.Create | GamepadButtons.Options |
                      GamepadButtons.Ps
        };

        var state = XInputGamepadMapper.Map(input, DeadzoneProfile.CreateDefault());

        var expected = XInputButtons.A | XInputButtons.B | XInputButtons.X | XInputButtons.Y |
                       XInputButtons.LeftShoulder | XInputButtons.RightShoulder |
                       XInputButtons.LeftThumb | XInputButtons.RightThumb |
                       XInputButtons.Back | XInputButtons.Start | XInputButtons.Guide;
        Assert.Equal((uint)expected, state.Buttons);
    }

    [Theory]
    [InlineData(DPadDirection.UpRight, XInputButtons.DPadUp | XInputButtons.DPadRight)]
    [InlineData(DPadDirection.DownLeft, XInputButtons.DPadDown | XInputButtons.DPadLeft)]
    [InlineData(DPadDirection.Neutral, XInputButtons.None)]
    public void MapsDiagonalAndNeutralDpad(DPadDirection direction, XInputButtons expected)
    {
        var state = XInputGamepadMapper.Map(
            new GamepadState { DPad = direction },
            DeadzoneProfile.CreateDefault());

        Assert.Equal((uint)expected, state.Buttons);
    }

    [Fact]
    public void MapsAnalogAndDigitalTriggers()
    {
        var input = new GamepadState
        {
            LeftTrigger = 0.5f,
            RightTrigger = 0.25f,
            Buttons = GamepadButtons.R2Digital
        };

        var state = XInputGamepadMapper.Map(input, DeadzoneProfile.CreateDefault());

        Assert.Equal(128, state.LeftTrigger);
        Assert.Equal(255, state.RightTrigger);
    }

    [Fact]
    public void MapsStickExtremesToSignedXInputRange()
    {
        var input = new GamepadState
        {
            LeftStick = new StickVector(-1f, 1f),
            RightStick = new StickVector(1f, -1f)
        };

        var state = XInputGamepadMapper.Map(input, DeadzoneProfile.CreateDefault());

        Assert.Equal(short.MinValue, state.LeftX);
        Assert.Equal(short.MaxValue, state.LeftY);
        Assert.Equal(short.MaxValue, state.RightX);
        Assert.Equal(short.MinValue, state.RightY);
    }

    [Fact]
    public void AppliesProfileAndGlobalBypassToGameOutput()
    {
        var profile = new DeadzoneProfile
        {
            Name = "Test",
            LeftStick = new StickSettings { Enabled = true, Mode = DeadzoneMode.Square, Deadzone = 0.25f },
            RightStick = new StickSettings { Enabled = true, Mode = DeadzoneMode.Square, Deadzone = 0.5f }
        };
        var input = new GamepadState
        {
            LeftStick = new StickVector(0.5f, -0.5f),
            RightStick = new StickVector(0.75f, 0.5f)
        };

        var processed = XInputGamepadMapper.Map(input, profile, processingEnabled: true);
        var bypassed = XInputGamepadMapper.Map(input, profile, processingEnabled: false);

        Assert.InRange(processed.LeftX, 10920, 10924);
        Assert.InRange(processed.LeftY, -10924, -10920);
        Assert.Equal(16384, bypassed.LeftX);
        Assert.Equal(-16384, bypassed.LeftY);
        Assert.Equal(24575, bypassed.RightX);
        Assert.Equal(16384, bypassed.RightY);
    }

    [Fact]
    public void DisabledPerStickSettingPassesThatStickThrough()
    {
        var profile = new DeadzoneProfile
        {
            LeftStick = new StickSettings { Enabled = false, Mode = DeadzoneMode.Square, Deadzone = 0.4f }
        };
        var input = new GamepadState { LeftStick = new StickVector(0.5f, 0f) };

        var state = XInputGamepadMapper.Map(input, profile);

        Assert.Equal(16384, state.LeftX);
    }

    [Fact]
    public void NonFiniteTriggerAndStickValuesBecomeNeutral()
    {
        var input = new GamepadState
        {
            LeftStick = new StickVector(float.NaN, float.PositiveInfinity),
            LeftTrigger = float.NaN,
            RightTrigger = float.PositiveInfinity
        };

        var state = XInputGamepadMapper.Map(input, DeadzoneProfile.CreateDefault());

        Assert.Equal(XInputGamepadState.Neutral, state);
    }
}
