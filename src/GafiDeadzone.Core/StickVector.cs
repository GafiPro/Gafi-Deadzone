namespace GafiDeadzone.Core;

public readonly record struct StickVector(float X, float Y)
{
    public static StickVector Zero => new(0f, 0f);
    public float Magnitude => MathF.Sqrt((X * X) + (Y * Y));
    public float MaxAxisMagnitude => MathF.Max(MathF.Abs(X), MathF.Abs(Y));

    public StickVector ClampToSquare() =>
        new(Math.Clamp(X, -1f, 1f), Math.Clamp(Y, -1f, 1f));

    public StickVector ClampToCircle()
    {
        var magnitude = Magnitude;
        if (magnitude <= 1f || magnitude <= float.Epsilon) return this;
        return this * (1f / magnitude);
    }

    public static StickVector operator *(StickVector value, float scale) =>
        new(value.X * scale, value.Y * scale);
}
