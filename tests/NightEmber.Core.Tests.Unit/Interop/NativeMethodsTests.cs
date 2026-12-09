using NightEmber.Core.Interop;
using System.Runtime.InteropServices;

namespace NightEmber.Core.Tests.Unit.Interop;

internal sealed class NativeMethodsTests
{
    [Test]
    public async Task MonitorInfo_NativeLayout_MatchesMonitorInfoExW()
    {
        // Act
        var size = Marshal.SizeOf<NativeMethods.MonitorInfo>();
        var monitorOffset = Marshal.OffsetOf<NativeMethods.MonitorInfo>(nameof(NativeMethods.MonitorInfo.MonitorArea));
        var workOffset = Marshal.OffsetOf<NativeMethods.MonitorInfo>(nameof(NativeMethods.MonitorInfo.WorkArea));
        var flagsOffset = Marshal.OffsetOf<NativeMethods.MonitorInfo>(nameof(NativeMethods.MonitorInfo.Flags));
        var nameOffset = Marshal.OffsetOf<NativeMethods.MonitorInfo>(nameof(NativeMethods.MonitorInfo.DeviceName));

        // Assert
        await Assert.That(size).IsEqualTo(104);
        await Assert.That(monitorOffset).IsEqualTo(4);
        await Assert.That(workOffset).IsEqualTo(20);
        await Assert.That(flagsOffset).IsEqualTo(36);
        await Assert.That(nameOffset).IsEqualTo(40);
    }

    [Test]
    public async Task NativeRectangle_NativeLayout_MatchesRect()
    {
        // Act
        var size = Marshal.SizeOf<NativeMethods.NativeRectangle>();
        var leftOffset = Marshal.OffsetOf<NativeMethods.NativeRectangle>(nameof(NativeMethods.NativeRectangle.Left));
        var topOffset = Marshal.OffsetOf<NativeMethods.NativeRectangle>(nameof(NativeMethods.NativeRectangle.Top));
        var rightOffset = Marshal.OffsetOf<NativeMethods.NativeRectangle>(nameof(NativeMethods.NativeRectangle.Right));
        var bottomOffset =
            Marshal.OffsetOf<NativeMethods.NativeRectangle>(nameof(NativeMethods.NativeRectangle.Bottom));

        // Assert
        await Assert.That(size).IsEqualTo(16);
        await Assert.That(leftOffset).IsEqualTo(nint.Zero);
        await Assert.That(topOffset).IsEqualTo(4);
        await Assert.That(rightOffset).IsEqualTo(8);
        await Assert.That(bottomOffset).IsEqualTo(12);
    }
}
