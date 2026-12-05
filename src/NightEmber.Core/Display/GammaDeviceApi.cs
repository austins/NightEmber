using NightEmber.Core.Interop;
using System.Runtime.InteropServices;

namespace NightEmber.Core.Display;

/// <summary>
/// Provides native monitor enumeration and GDI gamma-ramp operations.
/// </summary>
internal sealed class GammaDeviceApi : IGammaDeviceApi
{
    public IEnumerable<string> GetDeviceNames()
    {
        return MonitorEnumerator.GetDeviceNames();
    }

    public nint Open(string deviceName)
    {
        return NativeMethods.CreateDc("DISPLAY", deviceName, null, 0);
    }

    public int GetLastError()
    {
        return Marshal.GetLastPInvokeError();
    }

    public bool Write(nint handle, ushort[] ramp)
    {
        return NativeMethods.SetDeviceGammaRamp(handle, ramp);
    }

    public bool Read(nint handle, ushort[] ramp)
    {
        return NativeMethods.GetDeviceGammaRamp(handle, ramp);
    }

    public void Close(nint handle)
    {
        NativeMethods.DeleteDc(handle);
    }
}
