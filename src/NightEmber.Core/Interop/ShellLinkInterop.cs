using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace NightEmber.Core.Interop;

/// <summary>
/// Declares the shell link COM interop used to manage <c>.lnk</c> shortcuts without reflection or runtime COM support.
/// </summary>
internal static partial class ShellLinkInterop
{
    private const uint ClsctxInprocServer = 1;
    private static readonly Guid ShellLinkClassId = new("00021401-0000-0000-C000-000000000046");
    private static readonly Guid UnknownInterfaceId = new("00000000-0000-0000-C000-000000000046");

    /// <summary>
    /// Creates a new in-process shell link object.
    /// </summary>
    /// <returns>A uniquely wrapped shell link; pass it to <see cref="Release" /> when done.</returns>
    internal static IShellLinkW CreateShellLink()
    {
        var classId = ShellLinkClassId;
        var interfaceId = UnknownInterfaceId;
        Marshal.ThrowExceptionForHR(CoCreateInstance(ref classId, 0, ClsctxInprocServer, ref interfaceId, out var pointer));

        try
        {
            return (IShellLinkW)new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(
                pointer,
                CreateObjectFlags.UniqueInstance);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    /// <summary>
    /// Releases a shell link created by <see cref="CreateShellLink" /> without waiting for finalization.
    /// </summary>
    /// <param name="link">The shell link to release.</param>
    internal static void Release(IShellLinkW link)
    {
        ((ComObject)(object)link).FinalRelease();
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(
        ref Guid classId,
        nint outer,
        uint classContext,
        ref Guid interfaceId,
        out nint instance);
}
