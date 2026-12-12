namespace GafiDeadzone.Core;

public sealed record StickSettings
{
    public bool Enabled { get; init; } = true;
    public DeadzoneMode Mode { get; init; } = DeadzoneMode.Square;
    public float Deadzone { get; init; } = 0.08f;

    public StickSettings Validate() => this with
    {
        Deadzone = float.IsFinite(Deadzone) ? Math.Clamp(Deadzone, 0f, 0.5f) : 0.08f
    };
}
