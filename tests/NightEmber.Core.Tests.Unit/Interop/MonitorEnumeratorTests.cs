using NightEmber.Core.Interop;
using System.ComponentModel;
using System.Runtime.InteropServices;
using TUnit.Assertions.Enums;

namespace NightEmber.Core.Tests.Unit.Interop;

internal sealed class MonitorEnumeratorTests
{
    [Test]
    public async Task GetDeviceNames_MultipleMonitors_ReturnsNamesInEnumerationOrder()
    {
        // Arrange
        var sizes = new List<uint>();

        // Act
        var result = MonitorEnumerator.GetDeviceNames(
            static callback => callback(1, 0, 0, 0) && callback(2, 0, 0, 0),
            (monitor, ref info) =>
            {
                sizes.Add(info.Size);
                var name = monitor == 1 ? @"\\.\DISPLAY1" : @"\\.\DISPLAY2";
                WriteDeviceName(ref info, name);
                return true;
            });

        // Assert
        await Assert.That(sizes).IsEquivalentTo(new uint[] { 104, 104 });
        await Assert.That(result).IsEquivalentTo(new List<string> { @"\\.\DISPLAY1", @"\\.\DISPLAY2" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetDeviceNames_MaximumTerminatedName_PreservesAllCharacters()
    {
        // Arrange
        var name = new string('a', 31);

        // Act
        var result = MonitorEnumerator.GetDeviceNames(
            static callback => callback(1, 0, 0, 0),
            (_, ref info) =>
            {
                WriteDeviceName(ref info, name);
                return true;
            });

        // Assert
        await Assert.That(result).IsEquivalentTo(new[] { name });
    }

    [Test]
    public async Task GetDeviceNames_DataAfterTerminator_IgnoresUnusedBuffer()
    {
        // Act
        var result = MonitorEnumerator.GetDeviceNames(
            static callback => callback(1, 0, 0, 0),
            static (_, ref info) =>
            {
                WriteDeviceName(ref info, "\\\\.\\DISPLAY1\0unused");
                return true;
            });

        // Assert
        await Assert.That(result).IsEquivalentTo(new List<string> { @"\\.\DISPLAY1" });
    }

    [Test]
    public async Task GetDeviceNames_EnumerationFailure_ThrowsNativeError()
    {
        // Act
        var action = () => MonitorEnumerator.GetDeviceNames(
            static _ =>
            {
                Marshal.SetLastPInvokeError(5);
                return false;
            },
            static (_, ref _) => throw new InvalidOperationException());

        // Assert
        var exception = await Assert.That(action).Throws<Win32Exception>();
        await Assert.That(exception!.NativeErrorCode).IsEqualTo(5);
    }

    [Test]
    public async Task GetDeviceNames_InfoFailure_PreservesErrorAcrossNativeCallback()
    {
        // Arrange
        bool? callbackResult = null;

        // Act
        var action = () => MonitorEnumerator.GetDeviceNames(
            callback =>
            {
                var result = callback(1, 0, 0, 0);
                callbackResult = result;
                Marshal.SetLastPInvokeError(0);
                return result;
            },
            static (_, ref _) =>
            {
                Marshal.SetLastPInvokeError(6);
                return false;
            });

        // Assert
        var exception = await Assert.That(action).Throws<Win32Exception>();
        await Assert.That(exception!.NativeErrorCode).IsEqualTo(6);
        await Assert.That(callbackResult).IsFalse();
    }

    [Test]
    public async Task GetDeviceNames_CallbackThrows_RethrowsOutsideNativeCallback()
    {
        // Arrange
        var error = new InvalidOperationException("Monitor information failed.");
        bool? callbackResult = null;

        // Act
        var action = () => MonitorEnumerator.GetDeviceNames(
            callback =>
            {
                callbackResult = callback(1, 0, 0, 0);
                return false;
            },
            (_, ref _) => throw error);

        // Assert
        var exception = await Assert.That(action).Throws<InvalidOperationException>();
        await Assert.That(exception!).IsSameReferenceAs(error);
        await Assert.That(callbackResult).IsFalse();
    }

    [Test]
    public async Task GetDeviceNames_NoMonitors_ThrowsInsteadOfReturningEmptyList()
    {
        // Act
        var action = () => MonitorEnumerator.GetDeviceNames(
            static _ => true,
            static (_, ref _) => throw new InvalidOperationException());

        // Assert
        await Assert.That(action).Throws<Win32Exception>();
    }

    [Test]
    [Arguments("")]
    [Arguments("12345678901234567890123456789012")]
    public async Task GetDeviceNames_InvalidName_ThrowsInsteadOfReturningPartialList(string name)
    {
        // Act
        var action = () => MonitorEnumerator.GetDeviceNames(
            static callback => callback(1, 0, 0, 0) && callback(2, 0, 0, 0),
            (monitor, ref info) =>
            {
                WriteDeviceName(ref info, monitor == 1 ? @"\\.\DISPLAY1" : name);
                return true;
            });

        // Assert
        await Assert.That(action).Throws<Win32Exception>();
    }

    private static void WriteDeviceName(ref NativeMethods.MonitorInfo info, string name)
    {
        for (var index = 0; index < name.Length; index++)
        {
            info.DeviceName[index] = name[index];
        }
    }
}
