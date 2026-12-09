using NightEmber.Core.Display;
using NightEmber.Tests.Shared;
using TUnit.Assertions.Enums;

namespace NightEmber.Core.Tests.Unit.Display;

internal sealed class GammaServiceTests
{
    [Test]
    public async Task Apply_AllDisplays_UsesIndependentHandlesAndExpectedRamp()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        var rgb = ColorTemperature.ToRgb(3400);
        var expected = GammaRampBuilder.Build(rgb.Red, rgb.Green, rgb.Blue, 0.8, true);

        // Act
        var result = service.Apply(3400, 80);

        // Assert
        await Assert.That(result).IsTrue();
        await Assert.That(devices.Writes.Select(static write => write.Handle)).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
        await Assert.That(devices.Writes.Select(static write => write.Ramp)).All().Satisfy(ramp => ramp.IsEquivalentTo(expected, CollectionOrdering.Matching));
    }

    [Test]
    public async Task Apply_TransientWriteFailure_RetriesWithoutReopening()
    {
        // Arrange
        var devices = new FakeDevices();
        devices.WriteResults.Enqueue(false);
        using var service = new GammaService(devices);

        // Act
        var applied = service.Apply(3400, 80);

        // Assert
        await Assert.That(applied).IsTrue();
        await Assert.That(devices.Writes.Select(static write => write.Handle)).IsEquivalentTo(new List<nint> { 1, 1, 2 }, CollectionOrdering.Matching);
        await Assert.That(devices.OpenCount).IsEqualTo(2);
        await Assert.That(devices.Closed).IsEmpty();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Apply_PersistentPartialFailure_ReopensAndAttemptsEveryDisplay(bool retrySucceeds)
    {
        // Arrange
        var devices = new FakeDevices();
        foreach (var result in new[] { false, false, true, retrySucceeds, retrySucceeds, true })
        {
            devices.WriteResults.Enqueue(result);
        }

        using var service = new GammaService(devices);

        // Act
        var applied = service.Apply(3400, 80);

        // Assert
        await Assert.That(applied).IsEqualTo(retrySucceeds);
        await Assert.That(devices.Closed).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
        await Assert.That(devices.OpenCount).IsEqualTo(4);
        await Assert.That(devices.Writes).Contains(static write => write.Handle == 2);
        await Assert.That(devices.Writes).Contains(static write => write.Handle == 4);
    }

    [Test]
    public async Task Apply_FailedReplacement_RepairUsesLastSuccessfulState()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        var initialApplied = service.Apply(3400, 80);
        var expected = devices.Writes[0].Ramp;
        for (var index = 0; index < 8; index++)
        {
            devices.WriteResults.Enqueue(false);
        }

        devices.Reads.Enqueue((true, 0));

        // Act
        var replacementApplied = service.Apply(5000, 90);
        service.RepairDrift();

        // Assert
        await Assert.That(initialApplied).IsTrue();
        await Assert.That(replacementApplied).IsFalse();
        await Assert.That(devices.Writes.TakeLast(2).Select(static write => write.Ramp)).All().Satisfy(ramp => ramp.IsEquivalentTo(expected, CollectionOrdering.Matching));
    }

    [Test]
    public async Task RepairDrift_NoSuccessfulRamp_DoesNotReadOrOpenDisplays()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);

        // Act
        service.RepairDrift();
        service.OpenDisplays();
        service.RepairDrift();

        // Assert
        await Assert.That(devices.ReadHandles).IsEmpty();
        await Assert.That(devices.Writes).IsEmpty();
        await Assert.That(devices.OpenCount).IsEqualTo(2);
    }

    [Test]
    public async Task RepairDrift_FailedInitialApply_DoesNotRememberRejectedRamp()
    {
        // Arrange
        var devices = new FakeDevices();
        for (var index = 0; index < 8; index++)
        {
            devices.WriteResults.Enqueue(false);
        }

        using var service = new GammaService(devices);
        var initialApplied = service.Apply(3400, 80);

        // Act
        service.RepairDrift();

        // Assert
        await Assert.That(initialApplied).IsFalse();
        await Assert.That(devices.ReadHandles).IsEmpty();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RepairDrift_ReadFailureOrWithinTolerance_DoesNotWrite(bool readSucceeds)
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        var initialApplied = service.Apply(3400, 80);
        var midpoint = devices.Writes[0].Ramp[640];
        devices.Reads.Enqueue((readSucceeds, (ushort)(midpoint + 256)));
        devices.Reads.Enqueue((readSucceeds, midpoint));
        devices.Writes.Clear();

        // Act
        service.RepairDrift();

        // Assert
        await Assert.That(initialApplied).IsTrue();
        await Assert.That(devices.ReadHandles).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
        await Assert.That(devices.Writes).IsEmpty();
    }

    [Test]
    public async Task RepairDrift_LaterDisplayDrift_ReappliesAllDisplaysOnce()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        var initialApplied = service.Apply(3400, 80);
        devices.Reads.Enqueue((false, 0));
        devices.Reads.Enqueue((true, 0));
        devices.Writes.Clear();

        // Act
        service.RepairDrift();

        // Assert
        await Assert.That(initialApplied).IsTrue();
        await Assert.That(devices.ReadHandles).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
        await Assert.That(devices.Writes.Select(static write => write.Handle)).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task RepairDrift_DriftedAndReapplyRejected_ReturnsFalse()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        service.Apply(3400, 80);
        devices.Reads.Enqueue((true, 0));
        for (var index = 0; index < 8; index++)
        {
            devices.WriteResults.Enqueue(false);
        }

        // Act
        var repaired = service.RepairDrift();

        // Assert
        await Assert.That(repaired).IsFalse();
    }

    [Test]
    public async Task RepairDrift_ReopenFailsAfterRejectedReapply_ThrowsThenApplyRecovers()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        service.Apply(3400, 80);
        devices.Reads.Enqueue((true, 0));
        for (var index = 0; index < 4; index++)
        {
            devices.WriteResults.Enqueue(false);
        }

        devices.OpenResults.Enqueue(0);
        devices.OpenResults.Enqueue(0);

        // Act
        await Assert.That(() => service.RepairDrift()).ThrowsExactly<System.ComponentModel.Win32Exception>();

        var emptyRepair = service.RepairDrift();
        var applied = service.Apply(3400, 80);

        // Assert
        await Assert.That(emptyRepair).IsTrue();
        await Assert.That(applied).IsTrue();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Reset_IdentityRamp_OnlySuccessfulResetChangesRememberedState(bool succeeds)
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        var initialApplied = service.Apply(3400, 80);
        var previous = devices.Writes[0].Ramp;
        var identity = GammaRampBuilder.Build(1, 1, 1, 1, false);
        var expectedRepair = succeeds ? GammaRampBuilder.Build(1, 1, 1, 1, true) : previous;
        devices.Writes.Clear();
        if (!succeeds)
        {
            devices.WriteResults.Enqueue(false);
            devices.WriteResults.Enqueue(false);
        }

        devices.Reads.Enqueue((true, 0));

        // Act
        var reset = service.Reset();
        var resetWrites = devices.Writes.ToArray();
        devices.Writes.Clear();
        service.RepairDrift();

        // Assert
        await Assert.That(initialApplied).IsTrue();
        await Assert.That(reset).IsEqualTo(succeeds);
        await Assert.That(resetWrites.Select(static write => write.Ramp)).All().Satisfy(ramp => ramp.IsEquivalentTo(identity, CollectionOrdering.Matching));
        await Assert.That(devices.OpenCount).IsEqualTo(2);
        await Assert.That(devices.Writes.Select(static write => write.Ramp)).All().Satisfy(ramp => ramp.IsEquivalentTo(expectedRepair, CollectionOrdering.Matching));
        await Assert.That(devices.Writes).Count().IsEqualTo(2);
    }

    [Test]
    public async Task OpenDisplays_UnusableDisplay_IsSkippedAndExistingHandlesAreClosed()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        service.OpenDisplays();
        devices.OpenResults.Enqueue(0);
        devices.OpenResults.Enqueue(20);

        // Act
        service.OpenDisplays();
        var reset = service.Reset();

        // Assert
        await Assert.That(reset).IsTrue();
        await Assert.That(devices.Closed).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
        var onlyWrite = await Assert.That(devices.Writes).HasSingleItem();
        await Assert.That(onlyWrite.Handle).IsEqualTo(20);
    }

    [Test]
    public async Task OpenDisplays_NoUsableDisplay_ReportsNativeError()
    {
        // Arrange
        var devices = new FakeDevices();
        devices.OpenResults.Enqueue(0);
        devices.OpenResults.Enqueue(0);
        using var service = new GammaService(devices);

        // Act
        var open = service.OpenDisplays;

        // Assert
        var exception = await Assert.That(open).Throws<System.ComponentModel.Win32Exception>();
        await Assert.That(exception!.NativeErrorCode).IsEqualTo(5);
    }

    [Test]
    public async Task ResetAllDisplays_OpensIndependently_WritesIdentityTwiceAndClosesHandles()
    {
        // Arrange
        var devices = new FakeDevices { Names = ["unavailable", "first", "second"] };
        devices.OpenResults.Enqueue(0);
        devices.OpenResults.Enqueue(10);
        devices.OpenResults.Enqueue(20);
        devices.WriteResults.Enqueue(false);
        var identity = GammaRampBuilder.Build(1, 1, 1, 1, false);

        // Act
        var restored = GammaService.ResetAllDisplays(devices);

        // Assert
        await Assert.That(restored).IsTrue();
        await Assert.That(devices.Writes.Select(static write => write.Handle)).IsEquivalentTo(new List<nint> { 10, 10, 20, 20 }, CollectionOrdering.Matching);
        await Assert.That(devices.Writes.Select(static write => write.Ramp)).All().Satisfy(ramp => ramp.IsEquivalentTo(identity, CollectionOrdering.Matching));
        await Assert.That(devices.Closed).IsEquivalentTo(new List<nint> { 10, 20 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task ResetAllDisplays_BothWritesRejected_ReportsFailure()
    {
        // Arrange
        var devices = new FakeDevices { Names = ["first", "second"] };
        devices.OpenResults.Enqueue(10);
        devices.OpenResults.Enqueue(20);
        devices.WriteResults.Enqueue(true);
        devices.WriteResults.Enqueue(true);
        devices.WriteResults.Enqueue(false);
        devices.WriteResults.Enqueue(false);

        // Act
        var restored = GammaService.ResetAllDisplays(devices);

        // Assert
        await Assert.That(restored).IsFalse();
        await Assert.That(devices.Closed).IsEquivalentTo(new List<nint> { 10, 20 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task ResetAllDisplays_WriteThrows_ClosesHandleAndPropagates()
    {
        // Arrange
        var devices = new FakeDevices { WriteException = new IOException("write failed") };

        // Act
        var reset = () => GammaService.ResetAllDisplays(devices);

        // Assert
        await Assert.That(reset).Throws<IOException>().WithMessage("write failed", StringComparison.OrdinalIgnoreCase);
        await Assert.That(devices.Closed).IsEquivalentTo(new List<nint> { 1 });
    }

    [Test]
    public async Task Dispose_RepeatedCalls_ClosesHandlesOnceAndRejectsFurtherUse()
    {
        // Arrange
        var devices = new FakeDevices();
        using var service = new GammaService(devices);
        service.OpenDisplays();
        Action[] operations =
        [
            service.OpenDisplays, () => service.Apply(3400, 80), () => service.Reset(), () => service.RepairDrift(),
        ];

        // Act
#pragma warning disable IDISP016, IDISP017 // Explicit repeated disposal exercises idempotence and disposed guards.
        service.Dispose();
        service.Dispose();
#pragma warning restore IDISP016, IDISP017

        // Assert
        await Assert.That(devices.Closed).IsEquivalentTo(new List<nint> { 1, 2 }, CollectionOrdering.Matching);
        foreach (var operation in operations)
        {
            await Assert.That(operation).Throws<ObjectDisposedException>();
        }
    }

    [Test]
    [Arguments(30000, 30000, false)]
    [Arguments(30000, 29745, false)]
    [Arguments(30000, 29744, false)]
    [Arguments(30000, 29743, true)]
    [Arguments(30000, 30255, false)]
    [Arguments(30000, 30256, false)]
    [Arguments(30000, 30257, true)]
    public async Task HasDrifted_ExpectedAndActualBlueValues_UsesExclusiveThreshold(int expected, int actual, bool hasDrifted)
    {
        // Act
        var result = GammaService.HasDrifted((ushort)expected, (ushort)actual);

        // Assert
        await Assert.That(result).IsEqualTo(hasDrifted);
    }
}
