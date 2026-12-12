namespace GafiDeadzone.Core;

/// <summary>Parser for the standard 64-byte DualSense USB input report (ID 0x01).</summary>
public static class DualSenseUsbReportParser
{
    public const int VendorId = 0x054C;
    public const int ProductId = 0x0CE6;
    public const byte InputReportId = 0x01;
    public const int UsbInputReportLength = 64;

    public static bool TryParse(ReadOnlySpan<byte> report, out GamepadState state)
    {
        state = GamepadState.Neutral;
        if (report.Length < UsbInputReportLength || report[0] != InputReportId)
        {
            return false;
        }

        // USB report offsets include the report ID at offset 0.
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

        var hat = (byte)(buttons0 & 0x0F);
        var dpad = hat <= 7
            ? (DPadDirection)(hat + 1)
            : DPadDirection.Neutral;

        state = new GamepadState
        {
            LeftStick = new StickVector(NormalizeAxis(report[1]), NormalizeAxis(report[2], invert: true)),
            RightStick = new StickVector(NormalizeAxis(report[3]), NormalizeAxis(report[4], invert: true)),
            LeftTrigger = report[5] / 255f,
            RightTrigger = report[6] / 255f,
            Buttons = buttons,
            DPad = dpad
        };

        return true;
    }

    private static float NormalizeAxis(byte value, bool invert = false)
    {
        var normalized = value >= 128
            ? (value - 128) / 127f
            : (value - 128) / 128f;

        return invert ? -normalized : normalized;
    }
}
