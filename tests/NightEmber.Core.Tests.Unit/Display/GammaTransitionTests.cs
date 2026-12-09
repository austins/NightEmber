using NightEmber.Core.Display;

namespace NightEmber.Core.Tests.Unit.Display;

internal sealed class GammaTransitionTests
{
    [Test]
    [Arguments(-100, 400, 0)]
    [Arguments(0, 400, 0)]
    [Arguments(100, 400, 0.25)]
    [Arguments(400, 400, 1)]
    [Arguments(500, 400, 1)]
    [Arguments(0, 0, 1)]
    public async Task CalculateProgress_ElapsedTime_ReturnsClampedProgress(
        int elapsedMilliseconds,
        int durationMilliseconds,
        double expected)
    {
        // Act
        var result = GammaTransition.CalculateProgress(
            TimeSpan.FromMilliseconds(elapsedMilliseconds),
            TimeSpan.FromMilliseconds(durationMilliseconds));

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(-0.5, 6500, 100)]
    [Arguments(0.25, 5725, 95)]
    [Arguments(0.5, 4950, 90)]
    [Arguments(1, 3400, 80)]
    [Arguments(1.25, 3400, 80)]
    public async Task Interpolate_FadeProgress_InterpolatesAndClampsToEndpoints(
        double progress,
        double expectedKelvin,
        double expectedBrightness)
    {
        // Act
        var result = GammaTransition.Interpolate(6500, 100, 3400, 80, progress);

        // Assert
        await Assert.That(result.Kelvin).IsEqualTo(expectedKelvin);
        await Assert.That(result.Brightness).IsEqualTo(expectedBrightness);
    }

    [Test]
    [Arguments(3400, 80, 3400, 80, true)]
    [Arguments(3400, 80, 3400.009, 80.009, true)]
    [Arguments(3400, 80, 3400.01, 80, false)]
    [Arguments(3400, 80, 3400, 80.01, false)]
    public async Task StatesMatch_States_UsesExclusiveTolerance(
        double firstKelvin,
        double firstBrightness,
        double secondKelvin,
        double secondBrightness,
        bool expected)
    {
        // Act
        var result = GammaTransition.StatesMatch(firstKelvin, firstBrightness, secondKelvin, secondBrightness);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }
}
