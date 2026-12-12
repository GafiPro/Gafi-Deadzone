namespace GafiDeadzone.Core;

/// <summary>Processing options for one physical stick.</summary>
public sealed record StickSettings
{
    public bool Enabled { get; init; } = true;

    public DeadzoneMode Mode { get; init; } = DeadzoneMode.Square;

    /// <summary>Normalized deadzone size in the inclusive range [0, 0.5].</summary>
    public float Deadzone { get; init; } = 0.08f;

    public StickSettings Validate() => this with
    {
        Mode = Enum.IsDefined(typeof(DeadzoneMode), Mode) ? Mode : DeadzoneMode.Square,
        Deadzone = float.IsFinite(Deadzone) ? Math.Clamp(Deadzone, 0f, 0.5f) : 0.08f
    };
}
