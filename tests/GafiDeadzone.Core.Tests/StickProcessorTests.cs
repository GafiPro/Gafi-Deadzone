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
    public void SquareDeadzone_IsSymmetricAcrossBothAxes()
    {
        var settings = new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.12f };

        var positive = StickProcessor.Process(new StickVector(0.62f, 0.31f), settings);
        var negative = StickProcessor.Process(new StickVector(-0.62f, -0.31f), settings);

        Assert.Equal(positive.X, -negative.X, 5);
        Assert.Equal(positive.Y, -negative.Y, 5);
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
    public void CircleToSquare_PreservesRayDirection()
    {
        var input = new StickVector(0.3f, 0.8f);
        var result = StickProcessor.Process(
            input,
            new StickSettings { Mode = DeadzoneMode.CircleToSquare, Deadzone = 0.1f });

        Assert.InRange(result.X / result.Y, 0.374f, 0.376f);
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

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void PublicAlgorithms_RejectNonFiniteInputs(float x)
    {
        var input = new StickVector(x, 0.25f);

        Assert.Equal(StickVector.Zero, StickProcessor.ApplyCircularDeadzone(input, 0.1f));
        Assert.Equal(StickVector.Zero, StickProcessor.ApplySquareDeadzone(input, 0.1f));
        Assert.Equal(StickVector.Zero, StickProcessor.ApplyCircleToSquare(input, 0.1f));
    }

    [Fact]
    public void PublicAlgorithms_ClampInputsOutsideNormalizedRange()
    {
        var expected = StickProcessor.Process(
            new StickVector(1f, -1f),
            new StickSettings { Deadzone = 0.1f });

        Assert.Equal(expected, StickProcessor.ApplySquareDeadzone(
            new StickVector(5f, -4f), 0.1f));
    }

    [Fact]
    public void MaximumDeadzone_ProducesNeutralForHalfScaleAxes()
    {
        var result = StickProcessor.Process(
            new StickVector(0.5f, -0.5f),
            new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.5f });

        Assert.Equal(StickVector.Zero, result);
    }

    [Fact]
    public void SettingsValidation_ClampsDeadzoneAndRejectsUnknownMode()
    {
        var settings = new StickSettings
        {
            Mode = (DeadzoneMode)999,
            Deadzone = float.NaN
        }.Validate();

        Assert.Equal(DeadzoneMode.Square, settings.Mode);
        Assert.Equal(0.08f, settings.Deadzone);
    }

    [Fact]
    public void DeterministicSweep_AlwaysProducesFiniteNormalizedOutputs()
    {
        var modes = Enum.GetValues<DeadzoneMode>();
        var random = new Random(0x47414649);

        foreach (var mode in modes)
        {
            for (var index = 0; index < 20_000; index++)
            {
                var input = new StickVector(
                    (float)(random.NextDouble() * 4d - 2d),
                    (float)(random.NextDouble() * 4d - 2d));
                var deadzone = (float)random.NextDouble() * 0.5f;

                var output = StickProcessor.Process(input, new StickSettings
                {
                    Mode = mode,
                    Deadzone = deadzone
                });

                Assert.True(float.IsFinite(output.X));
                Assert.True(float.IsFinite(output.Y));
                Assert.InRange(output.X, -1f, 1f);
                Assert.InRange(output.Y, -1f, 1f);
            }
        }
    }
}
