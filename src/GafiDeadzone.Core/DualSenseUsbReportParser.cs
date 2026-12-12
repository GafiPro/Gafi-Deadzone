namespace GafiDeadzone.Core;

/// <summary>
/// Parses the DualSense USB input report (report ID 0x01, 64 bytes including
/// the report ID). Bluetooth uses a different report format and is not accepted.
/// Field offsets and bit masks follow the Linux hid-playstation driver.
/// </summary>
public static class DualSenseUsbReportParser
{
    public const int VendorId = 0x054C;
    public const int DualSenseProductId = 0x0CE6;
    public const int DualSenseEdgeProductId = 0x0DF2;
    public const byte InputReportId = 0x01;
    public const int UsbInputReportLength = 64;

    public static bool TryParse(ReadOnlySpan<byte> report, out GamepadState state)
    {
        state = GamepadState.Neutral;

        if (report.Length != UsbInputReportLength || report[0] != InputReportId)
        {
            return false;
        }

        // Report[0] is the Report ID. Sticks and triggers occupy bytes 1-6;
        // the sequence counter is byte 7; button bytes are 8-10.
        var buttons0 = report[8];
        var buttons1 = report[9];
        var buttons2 = report[10];
        var buttons = GamepadButtons.None;

        if ((buttons0 & 0x10) != 0) buttons |= GamepadButtons.Square;
        if ((buttons0 & 0x20) != 0) buttons |= GamepadButtons.Cross;
        if ((buttons0 & 0x40) != 0) buttons |= GamepadButtons.Circle;
        if ((buttons0 & 0x80) != 0) buttons |= GamepadButtons.Triangle;

        if ((buttons1 & 0x01) != 0) buttons |= GamepadButtons.L1;
        if ((buttons1 & 0x02) != 0) buttons |= GamepadButtons.R1;
        if ((buttons1 & 0x04) != 0) buttons |= GamepadButtons.L2Digital;
        if ((buttons1 & 0x08) != 0) buttons |= GamepadButtons.R2Digital;
        if ((buttons1 & 0x10) != 0) buttons |= GamepadButtons.Create;
        if ((buttons1 & 0x20) != 0) buttons |= GamepadButtons.Options;
        if ((buttons1 & 0x40) != 0) buttons |= GamepadButtons.L3;
        if ((buttons1 & 0x80) != 0) buttons |= GamepadButtons.R3;

        if ((buttons2 & 0x01) != 0) buttons |= GamepadButtons.Ps;
        if ((buttons2 & 0x02) != 0) buttons |= GamepadButtons.Touchpad;
        if ((buttons2 & 0x04) != 0) buttons |= GamepadButtons.Mute;
        if ((buttons2 & 0x10) != 0) buttons |= GamepadButtons.Fn1;
        if ((buttons2 & 0x20) != 0) buttons |= GamepadButtons.Fn2;
        if ((buttons2 & 0x40) != 0) buttons |= GamepadButtons.LeftPaddle;
        if ((buttons2 & 0x80) != 0) buttons |= GamepadButtons.RightPaddle;

        state = new GamepadState
        {
            LeftStick = new StickVector(NormalizeAxis(report[1]), NormalizeAxis(report[2], invert: true)),
            RightStick = new StickVector(NormalizeAxis(report[3]), NormalizeAxis(report[4], invert: true)),
            LeftTrigger = report[5] / 255f,
            RightTrigger = report[6] / 255f,
            SequenceNumber = report[7],
            Buttons = buttons,
            DPad = DecodeDPad((byte)(buttons0 & 0x0F))
        };

        return true;
    }

    private static DPadDirection DecodeDPad(byte value) => value switch
    {
        0 => DPadDirection.Up,
        1 => DPadDirection.UpRight,
        2 => DPadDirection.Right,
        3 => DPadDirection.DownRight,
        4 => DPadDirection.Down,
        5 => DPadDirection.DownLeft,
        6 => DPadDirection.Left,
        7 => DPadDirection.UpLeft,
        8 => DPadDirection.Neutral,
        _ => DPadDirection.Neutral
    };

    private static float NormalizeAxis(byte value, bool invert = false)
    {
        var normalized = value >= 128
            ? (value - 128) / 127f
            : (value - 128) / 128f;

        return invert ? -normalized : normalized;
    }
}
