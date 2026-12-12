namespace GafiDeadzone.Core;

[Flags]
public enum GamepadButtons : uint
{
    None = 0,
    Square = 1u << 0,
    Cross = 1u << 1,
    Circle = 1u << 2,
    Triangle = 1u << 3,
    L1 = 1u << 4,
    R1 = 1u << 5,
    L2Digital = 1u << 6,
    R2Digital = 1u << 7,
    Create = 1u << 8,
    Options = 1u << 9,
    L3 = 1u << 10,
    R3 = 1u << 11,
    Ps = 1u << 12,
    Touchpad = 1u << 13,
    Mute = 1u << 14,
    Fn1 = 1u << 15,
    Fn2 = 1u << 16,
    LeftPaddle = 1u << 17,
    RightPaddle = 1u << 18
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

/// <summary>Decoded state from one physical controller input report.</summary>
public sealed record GamepadState
{
    public string DeviceName { get; init; } = "Sony DualSense (USB)";
    public StickVector LeftStick { get; init; }
    public StickVector RightStick { get; init; }
    public float LeftTrigger { get; init; }
    public float RightTrigger { get; init; }
    public GamepadButtons Buttons { get; init; }
    public DPadDirection DPad { get; init; } = DPadDirection.Neutral;

    /// <summary>Unsigned input-report sequence counter from the controller.</summary>
    public byte SequenceNumber { get; init; }

    public static GamepadState Neutral { get; } = new();
}
