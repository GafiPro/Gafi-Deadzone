using GafiDeadzone.Core;
using Xunit;

namespace GafiDeadzone.Core.Tests;

public sealed class StickProcessorTests
{
    [Fact]
    public void SquareDeadzone_ZeroesValuesInsideSquare()
    {
        var result = StickProcessor.Process(
            new StickVector(0.07f, -0.07f),
            new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.08f });

        Assert.Equal(StickVector.Zero, result);
    }

    [Fact]
    public void SquareDeadzone_RemapsEachAxisIndependently()
    {
        var result = StickProcessor.Process(
            new StickVector(0.54f, 0f),
            new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.08f });

        Assert.InRange(result.X, 0.499f, 0.501f);
        Assert.Equal(0f, result.Y);
    }

    [Fact]
    public void CircularDeadzone_ZeroesValuesInsideCircle()
    {
        var result = StickProcessor.Process(
            new StickVector(0.05f, 0.05f),
            new StickSettings { Mode = DeadzoneMode.Circular, Deadzone = 0.08f });

        Assert.Equal(StickVector.Zero, result);
    }

    [Fact]
    public void CircularDeadzone_PreservesDirectionOutsideDeadzone()
    {
        var result = StickProcessor.Process(
            new StickVector(0.6f, 0.8f),
            new StickSettings { Mode = DeadzoneMode.Circular, Deadzone = 0.1f });

        Assert.InRange(result.X / result.Y, 0.749f, 0.751f);
        Assert.InRange(result.Magnitude, 0.999f, 1.001f);
    }

    [Fact]
    public void CircleToSquare_MapsDiagonalCircleBoundaryToSquareCorner()
    {
        var component = MathF.Sqrt(0.5f);
        var result = StickProcessor.Process(
            new StickVector(component, component),
            new StickSettings { Mode = DeadzoneMode.CircleToSquare, Deadzone = 0f });

        Assert.InRange(result.X, 0.999f, 1f);
        Assert.InRange(result.Y, 0.999f, 1f);
    }

    [Fact]
    public void DisabledSettings_PreserveClampedInput()
    {
        var result = StickProcessor.Process(
            new StickVector(1.2f, -0.4f),
            new StickSettings { Enabled = false, Deadzone = 0.3f });

        Assert.Equal(new StickVector(1f, -0.4f), result);
    }

    [Fact]
    public void InvalidNumbers_AreMadeNeutral()
    {
        var result = StickProcessor.Process(
            new StickVector(float.NaN, float.PositiveInfinity),
            new StickSettings());

        Assert.Equal(StickVector.Zero, result);
    }
}
