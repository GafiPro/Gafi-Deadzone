namespace GafiDeadzone.Core;

/// <summary>Pure, allocation-free stick processing. Positive Y points up.</summary>
public static class StickProcessor
{
    private const float Epsilon = 0.000001f;

    public static StickVector Process(StickVector input, StickSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!float.IsFinite(input.X) || !float.IsFinite(input.Y)) return StickVector.Zero;

        var safeInput = input.ClampToSquare();
        var safeSettings = settings.Validate();
        if (!safeSettings.Enabled) return safeInput;

        return safeSettings.Mode switch
        {
            DeadzoneMode.Circular => ApplyCircularDeadzone(safeInput, safeSettings.Deadzone),
            DeadzoneMode.Square => ApplySquareDeadzone(safeInput, safeSettings.Deadzone),
            DeadzoneMode.CircleToSquare => ApplyCircleToSquare(safeInput, safeSettings.Deadzone),
            _ => ApplySquareDeadzone(safeInput, safeSettings.Deadzone)
        };
    }

    /// <summary>Radial deadzone, remapped linearly while preserving direction.</summary>
    public static StickVector ApplyCircularDeadzone(StickVector input, float deadzone)
    {
        var dz = ClampDeadzone(deadzone);
        var originalMagnitude = input.Magnitude;
        var magnitude = MathF.Min(1f, originalMagnitude);

        if (magnitude <= dz || originalMagnitude <= Epsilon) return StickVector.Zero;

        var remappedMagnitude = (magnitude - dz) / (1f - dz);
        return (input * (remappedMagnitude / originalMagnitude)).ClampToSquare();
    }

    /// <summary>Independent per-axis deadzone; the zero region is a square.</summary>
    public static StickVector ApplySquareDeadzone(StickVector input, float deadzone)
    {
        var dz = ClampDeadzone(deadzone);
        return new StickVector(ApplyAxis(input.X, dz), ApplyAxis(input.Y, dz));
    }

    /// <summary>
    /// Applies a circular deadzone, then maps the circular response boundary to a
    /// square boundary while preserving angle and radial progression.
    /// </summary>
    public static StickVector ApplyCircleToSquare(StickVector input, float deadzone)
    {
        var circular = ApplyCircularDeadzone(input, deadzone);
        var radius = MathF.Min(1f, circular.Magnitude);
        var maxAxis = circular.MaxAxisMagnitude;
        if (radius <= Epsilon || maxAxis <= Epsilon) return StickVector.Zero;

        var scale = radius / maxAxis;
        return new StickVector(
            Math.Clamp(circular.X * scale, -1f, 1f),
            Math.Clamp(circular.Y * scale, -1f, 1f));
    }

    private static float ApplyAxis(float value, float deadzone)
    {
        var magnitude = MathF.Abs(value);
        if (magnitude <= deadzone) return 0f;
        var remapped = (magnitude - deadzone) / (1f - deadzone);
        return MathF.CopySign(Math.Clamp(remapped, 0f, 1f), value);
    }

    private static float ClampDeadzone(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, 0f, 0.5f) : 0.08f;
}
