using NightEmber.Core.Display;

namespace NightEmber.Core.Tests.Unit.Display;

internal sealed class GammaRampBuilderTests
{
    [Test]
    public async Task Build_IdentityMultipliers_ReturnsThreeIdentityChannels()
    {
        // Act
        var ramp = GammaRampBuilder.Build(1, 1, 1, 1, false);

        // Assert
        await Assert.That(ramp).Count().IsEqualTo(GammaRampBuilder.RampLength * 3);
        for (var index = 0; index < GammaRampBuilder.RampLength; index++)
        {
            var expected = (ushort)(index * 257);
            await Assert.That(ramp[index]).IsEqualTo(expected);
            await Assert.That(ramp[GammaRampBuilder.RampLength + index]).IsEqualTo(expected);
            await Assert.That(ramp[2 * GammaRampBuilder.RampLength + index]).IsEqualTo(expected);
        }
    }

    [Test]
    public async Task Build_DifferentChannelMultipliers_ScalesEachChannel()
    {
        // Act
        var ramp = GammaRampBuilder.Build(0.25, 0.5, 0.75, 0.8, false);

        // Assert
        await Assert.That(ramp[255]).IsEqualTo(13107);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(26214);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(39321);
    }

    [Test]
    public async Task Build_DriverFloorEnabled_KeepsEveryChannelAtOrAboveOneHalf()
    {
        // Act
        var ramp = GammaRampBuilder.Build(0, 0.25, 0.5, 0.5, true);

        // Assert
        await Assert.That(ramp[255]).IsEqualTo(32768);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(32768);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(32768);
    }

    [Test]
    public async Task Build_DriverFloorEnabled_DimsOnlyHeadroomAboveFloor()
    {
        // Act
        var ramp = GammaRampBuilder.Build(1, 0.75, 0.6, 0.75, true);

        // Assert
        await Assert.That(ramp[255]).IsEqualTo(49151);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(40959);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(36044);
    }

    [Test]
    public async Task Build_DriverFloorEnabled_DistinctWarmChannelsStayDistinctWhenDimmed()
    {
        // Act
        var ramp = GammaRampBuilder.Build(1, 0.75, 0.55, 0.8, true);

        // Assert
        await Assert.That(ramp[255]).IsGreaterThan(ramp[GammaRampBuilder.RampLength + 255]);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsGreaterThan(ramp[2 * GammaRampBuilder.RampLength + 255]);
    }

    [Test]
    public async Task Build_DriverFloorEnabledAndBrightnessBelowFloor_ClampsBrightnessToFloor()
    {
        // Act
        var ramp = GammaRampBuilder.Build(1, 1, 1, 0.2, true);

        // Assert
        await Assert.That(ramp[255]).IsEqualTo(32768);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(32768);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(32768);
    }

    [Test]
    public async Task Build_DriverFloorDisabled_AllowsZeroAndLowValues()
    {
        // Act
        var ramp = GammaRampBuilder.Build(0, 0.25, 0.5, 0.5, false);

        // Assert
        await Assert.That(ramp[255]).IsEqualTo(0);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(8192);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(16384);
    }

    [Test]
    public async Task Build_ValuesAboveOne_ClampsWithoutOverflow()
    {
        // Act
        var ramp = GammaRampBuilder.Build(2, double.PositiveInfinity, 4, 2, false);

        // Assert
        await Assert.That(ramp[255]).IsEqualTo(ushort.MaxValue);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(ushort.MaxValue);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(ushort.MaxValue);
    }

    [Test]
    public async Task BuildInto_PreviouslyUsedBuffer_OverwritesEveryRampEntry()
    {
        // Arrange
        var ramp = new ushort[GammaRampBuilder.RampElementCount];
        Array.Fill(ramp, ushort.MaxValue);

        // Act
        GammaRampBuilder.BuildInto(ramp, 0.25, 0.5, 0.75, 0.8, false);

        // Assert
        await Assert.That(ramp).DoesNotContain(ushort.MaxValue);
        await Assert.That(ramp[255]).IsEqualTo(13107);
        await Assert.That(ramp[GammaRampBuilder.RampLength + 255]).IsEqualTo(26214);
        await Assert.That(ramp[2 * GammaRampBuilder.RampLength + 255]).IsEqualTo(39321);
    }

    [Test]
    public async Task Build_UndersizedBuffer_Throws()
    {
        // Arrange
        var ramp = new ushort[GammaRampBuilder.RampElementCount - 1];

        // Act
        var action = () => GammaRampBuilder.BuildInto(ramp, 1, 1, 1, 1, false);

        // Assert
        await Assert.That(action).Throws<ArgumentException>().WithParameterName("ramp");
    }
}
