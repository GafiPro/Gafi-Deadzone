namespace GafiDeadzone.Core;

public sealed record DeadzoneProfile
{
    public string Name { get; init; } = "Default";
    public StickSettings LeftStick { get; init; } = new();
    public StickSettings RightStick { get; init; } = new();

    public static DeadzoneProfile CreateDefault() => new()
    {
        Name = "Default",
        LeftStick = new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.08f },
        RightStick = new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.08f }
    };
}
