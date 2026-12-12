namespace GafiDeadzone.Core;

/// <summary>
/// Pure, allocation-free stick processing. All public methods accept normalized
/// axes in [-1, +1]. Positive Y points up.
/// </summary>
public static class StickProcessor
{
    private const float Epsilon = 0.000001f;

    public static StickVector Process(StickVector input, StickSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!TryClampInput(input, out var safeInput))
        {
            return StickVector.Zero;
        }

        var safeSettings = settings.Validate();
        if (!safeSettings.Enabled)
        {
            return safeInput;
        }

        return safeSettings.Mode switch
        {
            DeadzoneMode.Circular => ApplyCircularDeadzone(safeInput, safeSettings.Deadzone),
            DeadzoneMode.Square => ApplySquareDeadzone(safeInput, safeSettings.Deadzone),
            DeadzoneMode.CircleToSquare => ApplyCircleToSquare(safeInput, safeSettings.Deadzone),
            _ => ApplySquareDeadzone(safeInput, safeSettings.Deadzone)
        };
    }

    /// <summary>
    /// Radial deadzone. The circular input is remapped linearly from [deadzone, 1]
    /// to [0, 1], preserving its angle.
    /// </summary>
    public static StickVector ApplyCircularDeadzone(StickVector input, float deadzone)
    {
        if (!TryClampInput(input, out var safeInput))
        {
            return StickVector.Zero;
        }

        var unitInput = safeInput.ClampToCircle();
        var magnitude = unitInput.Magnitude;
        var dz = ClampDeadzone(deadzone);

        if (magnitude <= dz || magnitude <= Epsilon)
        {
            return StickVector.Zero;
        }

        var remappedMagnitude = (magnitude - dz) / (1f - dz);
        return (unitInput * (remappedMagnitude / magnitude)).ClampToSquare();
    }

    /// <summary>
    /// Independent per-axis deadzone. The zero-input region is the square
    /// [-deadzone, +deadzone] on both axes.
    /// </summary>
    public static StickVector ApplySquareDeadzone(StickVector input, float deadzone)
    {
        if (!TryClampInput(input, out var safeInput))
        {
            return StickVector.Zero;
        }

        var dz = ClampDeadzone(deadzone);
        return new StickVector(
            ApplyAxisDeadzone(safeInput.X, dz),
            ApplyAxisDeadzone(safeInput.Y, dz));
    }

    /// <summary>
    /// Applies a circular deadzone, then maps the unit-circle boundary onto a
    /// square boundary along each ray from the origin. Direction is preserved.
    /// </summary>
    public static StickVector ApplyCircleToSquare(StickVector input, float deadzone)
    {
        var circular = ApplyCircularDeadzone(input, deadzone);
        var radius = circular.Magnitude;
        var maxAxis = circular.MaxAxisMagnitude;

        if (radius <= Epsilon || maxAxis <= Epsilon)
        {
            return StickVector.Zero;
        }

        var scale = radius / maxAxis;
        return new StickVector(
            Math.Clamp(circular.X * scale, -1f, 1f),
            Math.Clamp(circular.Y * scale, -1f, 1f));
    }

    private static bool TryClampInput(StickVector input, out StickVector safeInput)
    {
        if (!float.IsFinite(input.X) || !float.IsFinite(input.Y))
        {
            safeInput = StickVector.Zero;
            return false;
        }

        safeInput = input.ClampToSquare();
        return true;
    }

    private static float ApplyAxisDeadzone(float value, float deadzone)
    {
        var magnitude = MathF.Abs(value);
        if (magnitude <= deadzone)
        {
            return 0f;
        }

        var remapped = (magnitude - deadzone) / (1f - deadzone);
        return MathF.CopySign(Math.Clamp(remapped, 0f, 1f), value);
    }

    private static float ClampDeadzone(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, 0f, 0.5f) : 0.08f;
}
