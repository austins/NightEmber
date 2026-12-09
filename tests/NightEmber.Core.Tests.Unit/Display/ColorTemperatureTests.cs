using NightEmber.Core.Display;

namespace NightEmber.Core.Tests.Unit.Display;

internal sealed class ColorTemperatureTests
{
    [Test]
    [Arguments(1000, 1, 0.2672873820, 0)]
    [Arguments(3400, 1, 0.7463314345, 0.5405974320)]
    [Arguments(6500, 1, 1, 1)]
    [Arguments(6600, 1, 1, 1)]
    [Arguments(40000, 0.5948014943, 0.7301137511, 1)]
    public async Task ToRgb_KnownTemperature_ReturnsExpectedMultipliers(double kelvin, double red, double green, double blue)
    {
        // Act
        var result = ColorTemperature.ToRgb(kelvin);

        // Assert
        await Assert.That(result.Red).IsEqualTo(red).Within(0.0000001);
        await Assert.That(result.Green).IsEqualTo(green).Within(0.0000001);
        await Assert.That(result.Blue).IsEqualTo(blue).Within(0.0000001);
    }

    [Test]
    public async Task ToRgb_NeutralTemperature_ReturnsIdentityMultipliers()
    {
        // Act
        var result = ColorTemperature.ToRgb(ColorTemperature.NeutralKelvin);

        // Assert
        await Assert.That(result).IsEqualTo(new RgbMultipliers(1, 1, 1));
    }

    [Test]
    [Arguments(-1000, 1000)]
    [Arguments(0, 1000)]
    [Arguments(999, 1000)]
    [Arguments(40001, 40000)]
    [Arguments(double.NegativeInfinity, 1000)]
    [Arguments(double.PositiveInfinity, 40000)]
    public async Task ToRgb_OutOfRangeTemperature_ClampsToSupportedRange(double input, double clamped)
    {
        // Act
        var result = ColorTemperature.ToRgb(input);
        var expected = ColorTemperature.ToRgb(clamped);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(1000)]
    [Arguments(1900)]
    [Arguments(3400)]
    [Arguments(6500)]
    [Arguments(6600)]
    [Arguments(10000)]
    [Arguments(40000)]
    public async Task ToRgb_SupportedTemperature_ReturnsNormalizedChannels(double kelvin)
    {
        // Act
        var result = ColorTemperature.ToRgb(kelvin);

        // Assert
        await Assert.That(result.Red).IsBetween(0, 1);
        await Assert.That(result.Green).IsBetween(0, 1);
        await Assert.That(result.Blue).IsBetween(0, 1);
    }
}
