using GafiDeadzone.Core;
using Xunit;

namespace GafiDeadzone.Core.Tests;

public sealed class DualSenseUsbReportParserTests
{
    [Fact]
    public void ParsesNeutralUsbReport()
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[1] = 128;
        report[2] = 128;
        report[3] = 128;
        report[4] = 128;
        report[8] = 0x08;

        var parsed = DualSenseUsbReportParser.TryParse(report, out var state);

        Assert.True(parsed);
        Assert.Equal(StickVector.Zero, state.LeftStick);
        Assert.Equal(StickVector.Zero, state.RightStick);
        Assert.Equal(0f, state.LeftTrigger);
        Assert.Equal(0f, state.RightTrigger);
        Assert.Equal(DPadDirection.Neutral, state.DPad);
        Assert.Equal(GamepadButtons.None, state.Buttons);
    }

    [Fact]
    public void ParsesStickAxesAndTriggers()
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[1] = 255;
        report[2] = 0;
        report[3] = 0;
        report[4] = 255;
        report[5] = 255;
        report[6] = 128;
        report[8] = 0x08;

        Assert.True(DualSenseUsbReportParser.TryParse(report, out var state));

        Assert.Equal(1f, state.LeftStick.X);
        Assert.Equal(1f, state.LeftStick.Y);
        Assert.Equal(-1f, state.RightStick.X);
        Assert.Equal(-1f, state.RightStick.Y);
        Assert.Equal(1f, state.LeftTrigger);
        Assert.InRange(state.RightTrigger, 0.501f, 0.503f);
    }

    [Fact]
    public void RejectsWrongReportIdOrLength()
    {
        Assert.False(DualSenseUsbReportParser.TryParse(new byte[63], out _));
        var report = new byte[64];
        report[0] = 0x02;
        Assert.False(DualSenseUsbReportParser.TryParse(report, out _));
    }
}
