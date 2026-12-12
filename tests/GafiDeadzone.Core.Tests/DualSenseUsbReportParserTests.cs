using GafiDeadzone.Core;
using Xunit;

namespace GafiDeadzone.Core.Tests;

public sealed class DualSenseUsbReportParserTests
{
    [Fact]
    public void ParsesNeutralUsbReport()
    {
        var report = CreateNeutralReport();

        var parsed = DualSenseUsbReportParser.TryParse(report, out var state);

        Assert.True(parsed);
        Assert.Equal(StickVector.Zero, state.LeftStick);
        Assert.Equal(StickVector.Zero, state.RightStick);
        Assert.Equal(0f, state.LeftTrigger);
        Assert.Equal(0f, state.RightTrigger);
        Assert.Equal(DPadDirection.Neutral, state.DPad);
        Assert.Equal(GamepadButtons.None, state.Buttons);
        Assert.Equal((byte)0, state.SequenceNumber);
    }

    [Fact]
    public void ParsesStickAxesTriggersAndSequenceNumber()
    {
        var report = CreateNeutralReport();
        report[1] = 255;
        report[2] = 0;
        report[3] = 0;
        report[4] = 255;
        report[5] = 255;
        report[6] = 128;
        report[7] = 0xA7;

        Assert.True(DualSenseUsbReportParser.TryParse(report, out var state));

        Assert.Equal(1f, state.LeftStick.X);
        Assert.Equal(1f, state.LeftStick.Y);
        Assert.Equal(-1f, state.RightStick.X);
        Assert.Equal(-1f, state.RightStick.Y);
        Assert.Equal(1f, state.LeftTrigger);
        Assert.InRange(state.RightTrigger, 0.501f, 0.503f);
        Assert.Equal((byte)0xA7, state.SequenceNumber);
    }

    [Theory]
    [InlineData(0, DPadDirection.Up)]
    [InlineData(1, DPadDirection.UpRight)]
    [InlineData(2, DPadDirection.Right)]
    [InlineData(3, DPadDirection.DownRight)]
    [InlineData(4, DPadDirection.Down)]
    [InlineData(5, DPadDirection.DownLeft)]
    [InlineData(6, DPadDirection.Left)]
    [InlineData(7, DPadDirection.UpLeft)]
    [InlineData(8, DPadDirection.Neutral)]
    [InlineData(15, DPadDirection.Neutral)]
    public void DecodesDPadHatValues(byte hat, DPadDirection expected)
    {
        var report = CreateNeutralReport();
        report[8] = hat;

        Assert.True(DualSenseUsbReportParser.TryParse(report, out var state));
        Assert.Equal(expected, state.DPad);
    }

    [Fact]
    public void DecodesFaceAndShoulderButtons()
    {
        var report = CreateNeutralReport();
        report[8] = 0xF8;
        report[9] = 0xFF;
        report[10] = 0x07;

        Assert.True(DualSenseUsbReportParser.TryParse(report, out var state));

        Assert.True(state.Buttons.HasFlag(GamepadButtons.Square));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Cross));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Circle));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Triangle));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.L1));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.R1));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.L2Digital));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.R2Digital));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Create));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Options));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.L3));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.R3));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Ps));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Touchpad));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Mute));
    }

    [Fact]
    public void DecodesDualSenseEdgeFnButtonsAndPaddles()
    {
        var report = CreateNeutralReport();
        report[10] = 0xF0;

        Assert.True(DualSenseUsbReportParser.TryParse(report, out var state));

        Assert.True(state.Buttons.HasFlag(GamepadButtons.Fn1));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.Fn2));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.LeftPaddle));
        Assert.True(state.Buttons.HasFlag(GamepadButtons.RightPaddle));
    }

    [Fact]
    public void ParsesPublishedNeutralHardwareSample()
    {
        byte[] report =
        [
            0x01, 0x7E, 0x81, 0x84, 0x84, 0x00, 0x00, 0x4B,
            0x08, 0x00, 0x00, 0x00, 0xAC, 0x0A, 0xAF, 0x14,
            0xF2, 0xFF, 0x0A, 0x00, 0xF2, 0xFF, 0xB8, 0xFF,
            0xFF, 0x1D, 0x9E, 0x08, 0xDA, 0x8F, 0xE8, 0xAE,
            0x1B, 0xFC, 0x3E, 0x00, 0x26, 0xF9, 0x7F, 0x87,
            0x0B, 0xBD, 0x09, 0x09, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x92, 0xA0, 0xE8, 0xAE, 0x29, 0x08, 0x00,
            0xB0, 0x7E, 0xC8, 0x76, 0xF8, 0xCC, 0xA2, 0x2B
        ];

        Assert.True(DualSenseUsbReportParser.TryParse(report, out var state));
        Assert.Equal((byte)0x4B, state.SequenceNumber);
        Assert.Equal(DPadDirection.Neutral, state.DPad);
        Assert.Equal(GamepadButtons.None, state.Buttons);
        Assert.InRange(state.LeftStick.X, -0.016f, -0.015f);
        Assert.InRange(state.LeftStick.Y, -0.008f, -0.007f);
        Assert.InRange(state.RightStick.X, 0.031f, 0.032f);
        Assert.InRange(state.RightStick.Y, -0.032f, -0.031f);
    }

    [Fact]
    public void RejectsWrongReportIdOrLength()
    {
        Assert.False(DualSenseUsbReportParser.TryParse(new byte[63], out _));
        Assert.False(DualSenseUsbReportParser.TryParse(new byte[65], out _));

        var report = CreateNeutralReport();
        report[0] = 0x02;
        Assert.False(DualSenseUsbReportParser.TryParse(report, out _));
    }

    private static byte[] CreateNeutralReport()
    {
        var report = new byte[DualSenseUsbReportParser.UsbInputReportLength];
        report[0] = DualSenseUsbReportParser.InputReportId;
        report[1] = 128;
        report[2] = 128;
        report[3] = 128;
        report[4] = 128;
        report[8] = 0x08;
        return report;
    }
}
