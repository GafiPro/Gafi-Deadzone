namespace GafiDeadzone.Core;

[Flags]
public enum XInputButtons : uint
{
    None = 0,
    DPadUp = 0x0001,
    DPadDown = 0x0002,
    DPadLeft = 0x0004,
    DPadRight = 0x0008,
    Start = 0x0010,
    Back = 0x0020,
    LeftThumb = 0x0040,
    RightThumb = 0x0080,
    LeftShoulder = 0x0100,
    RightShoulder = 0x0200,
    Guide = 0x0400,
    A = 0x1000,
    B = 0x2000,
    X = 0x4000,
    Y = 0x8000
}

/// <summary>Normalized XInput state ready for a virtual Xbox 360 controller.</summary>
public readonly record struct XInputGamepadState(
    uint Buttons,
    byte LeftTrigger,
    byte RightTrigger,
    short LeftX,
    short LeftY,
    short RightX,
    short RightY)
{
    public static XInputGamepadState Neutral => new(0, 0, 0, 0, 0, 0, 0);
}

/// <summary>
/// Maps DualSense USB input into the Xbox 360/XInput button and axis layout.
/// Processing is applied here so the exact same values reach the virtual device
/// and the preview, while the physical controller remains untouched.
/// </summary>
public static class XInputGamepadMapper
{
    public static XInputGamepadState Map(
        GamepadState input,
        DeadzoneProfile profile,
        bool processingEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(profile);

        var left = processingEnabled
            ? StickProcessor.Process(input.LeftStick, profile.LeftStick)
            : input.LeftStick.ClampToSquare();
        var right = processingEnabled
            ? StickProcessor.Process(input.RightStick, profile.RightStick)
            : input.RightStick.ClampToSquare();

        var buttons = MapButtons(input.Buttons, input.DPad);
        var leftTrigger = ToTrigger(input.LeftTrigger);
        var rightTrigger = ToTrigger(input.RightTrigger);

        if ((input.Buttons & GamepadButtons.L2Digital) != 0)
        {
            leftTrigger = byte.MaxValue;
        }

        if ((input.Buttons & GamepadButtons.R2Digital) != 0)
        {
            rightTrigger = byte.MaxValue;
        }

        return new XInputGamepadState(
            (uint)buttons,
            leftTrigger,
            rightTrigger,
            ToAxis(left.X),
            ToAxis(left.Y),
            ToAxis(right.X),
            ToAxis(right.Y));
    }

    private static XInputButtons MapButtons(GamepadButtons source, DPadDirection dPad)
    {
        var result = XInputButtons.None;

        if ((source & GamepadButtons.Cross) != 0) result |= XInputButtons.A;
        if ((source & GamepadButtons.Circle) != 0) result |= XInputButtons.B;
        if ((source & GamepadButtons.Square) != 0) result |= XInputButtons.X;
        if ((source & GamepadButtons.Triangle) != 0) result |= XInputButtons.Y;
        if ((source & GamepadButtons.L1) != 0) result |= XInputButtons.LeftShoulder;
        if ((source & GamepadButtons.R1) != 0) result |= XInputButtons.RightShoulder;
        if ((source & GamepadButtons.L3) != 0) result |= XInputButtons.LeftThumb;
        if ((source & GamepadButtons.R3) != 0) result |= XInputButtons.RightThumb;
        if ((source & GamepadButtons.Create) != 0) result |= XInputButtons.Back;
        if ((source & GamepadButtons.Options) != 0) result |= XInputButtons.Start;
        if ((source & GamepadButtons.Ps) != 0) result |= XInputButtons.Guide;

        result |= dPad switch
        {
            DPadDirection.Up => XInputButtons.DPadUp,
            DPadDirection.UpRight => XInputButtons.DPadUp | XInputButtons.DPadRight,
            DPadDirection.Right => XInputButtons.DPadRight,
            DPadDirection.DownRight => XInputButtons.DPadDown | XInputButtons.DPadRight,
            DPadDirection.Down => XInputButtons.DPadDown,
            DPadDirection.DownLeft => XInputButtons.DPadDown | XInputButtons.DPadLeft,
            DPadDirection.Left => XInputButtons.DPadLeft,
            DPadDirection.UpLeft => XInputButtons.DPadUp | XInputButtons.DPadLeft,
            _ => XInputButtons.None
        };

        return result;
    }

    private static byte ToTrigger(float value)
    {
        if (!float.IsFinite(value))
        {
            return 0;
        }

        var normalized = Math.Clamp(value, 0f, 1f);
        return (byte)Math.Clamp(
            (int)Math.Round(normalized * byte.MaxValue, MidpointRounding.AwayFromZero),
            byte.MinValue,
            byte.MaxValue);
    }

    private static short ToAxis(float value)
    {
        if (!float.IsFinite(value))
        {
            return 0;
        }

        var normalized = Math.Clamp(value, -1f, 1f);
        var scaled = normalized < 0f
            ? normalized * 32768d
            : normalized * 32767d;

        return (short)Math.Clamp(
            (int)Math.Round(scaled, MidpointRounding.AwayFromZero),
            short.MinValue,
            short.MaxValue);
    }
}
