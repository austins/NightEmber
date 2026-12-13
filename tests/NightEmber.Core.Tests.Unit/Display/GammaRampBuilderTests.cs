using NightEmber.Core.Display;
using TUnit.Assertions.Enums;

namespace NightEmber.Core.Tests.Unit.Display;

internal sealed class GammaRampBuilderTests
{
    [Test]
    public async Task Build_IdentityMultipliers_ReturnsThreeIdentityChannels()
    {
        // Arrange
        var channel = Enumerable.Range(0, GammaRampBuilder.RampLength).Select(static index => (ushort)(index * 257)).ToArray();
        ushort[] expected = [.. channel, .. channel, .. channel];

        // Act
        var ramp = GammaRampBuilder.Build(1, 1, 1, 1, false);

        // Assert
        await Assert.That(ramp).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Build_DifferentChannelMultipliers_ScalesEachChannel()
    {
        // Act
        var ramp = GammaRampBuilder.Build(0.25, 0.5, 0.75, 0.8, false);

        // Assert
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo(new ushort[] { 13107, 26214, 39321 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Build_DriverFloorEnabled_KeepsEveryChannelAtOrAboveOneHalf()
    {
        // Act
        var ramp = GammaRampBuilder.Build(0, 0.25, 0.5, 0.5, true);

        // Assert
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo(new ushort[] { 32768, 32768, 32768 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Build_DriverFloorEnabled_DimsOnlyHeadroomAboveFloor()
    {
        // Act
        var ramp = GammaRampBuilder.Build(1, 0.75, 0.6, 0.75, true);

        // Assert
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo(new ushort[] { 49151, 40959, 36044 }, CollectionOrdering.Matching);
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
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo(new ushort[] { 32768, 32768, 32768 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Build_DriverFloorDisabled_AllowsZeroAndLowValues()
    {
        // Act
        var ramp = GammaRampBuilder.Build(0, 0.25, 0.5, 0.5, false);

        // Assert
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo(new ushort[] { 0, 8192, 16384 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Build_ValuesAboveOne_ClampsWithoutOverflow()
    {
        // Act
        var ramp = GammaRampBuilder.Build(2, double.PositiveInfinity, 4, 2, false);

        // Assert
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo([ushort.MaxValue, ushort.MaxValue, ushort.MaxValue], CollectionOrdering.Matching);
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
        await Assert.That(ChannelEndpoints(ramp))
            .IsEquivalentTo(new ushort[] { 13107, 26214, 39321 }, CollectionOrdering.Matching);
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

    private static ushort[] ChannelEndpoints(ushort[] ramp)
    {
        const int length = GammaRampBuilder.RampLength;
        return [ramp[length - 1], ramp[2 * length - 1], ramp[3 * length - 1]];
    }
}
