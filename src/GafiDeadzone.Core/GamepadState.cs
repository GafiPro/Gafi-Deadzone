namespace GafiDeadzone.Core;

[Flags]
public enum GamepadButtons : ushort
{
    None = 0,
    Square = 1 << 0,
    Cross = 1 << 1,
    Circle = 1 << 2,
    Triangle = 1 << 3,
    L1 = 1 << 4,
    R1 = 1 << 5,
    L2Digital = 1 << 6,
    R2Digital = 1 << 7,
    Create = 1 << 8,
    Options = 1 << 9,
    L3 = 1 << 10,
    R3 = 1 << 11,
    Ps = 1 << 12,
    Touchpad = 1 << 13,
    Mute = 1 << 14
}

public enum DPadDirection
{
    Neutral,
    Up,
    UpRight,
    Right,
    DownRight,
    Down,
    DownLeft,
    Left,
    UpLeft
}

public sealed record GamepadState
{
    public string DeviceName { get; init; } = "Sony DualSense (USB)";
    public StickVector LeftStick { get; init; }
    public StickVector RightStick { get; init; }
    public float LeftTrigger { get; init; }
    public float RightTrigger { get; init; }
    public GamepadButtons Buttons { get; init; }
    public DPadDirection DPad { get; init; } = DPadDirection.Neutral;

    public static GamepadState Neutral { get; } = new();
}
