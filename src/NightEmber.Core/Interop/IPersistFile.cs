using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace NightEmber.Core.Interop;

/// <summary>
/// Loads and saves a shell link object to a file. Vtable order matters: slots must stay in declared order.
/// </summary>
[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("0000010B-0000-0000-C000-000000000046")]
internal partial interface IPersistFile
{
    /// <summary>
    /// Gets the class ID (inherited from <c>IPersist</c>). Unused; reserves the vtable slot.
    /// </summary>
    /// <param name="classId">Receives the class ID.</param>
    public void GetClassID(out Guid classId);

    /// <summary>
    /// Checks for unsaved changes. Unused; reserves the vtable slot.
    /// </summary>
    /// <returns><c>S_OK</c> when dirty; otherwise <c>S_FALSE</c>.</returns>
    [PreserveSig]
    public int IsDirty();

    /// <summary>
    /// Loads the shortcut from a file.
    /// </summary>
    /// <param name="fileName">The shortcut path.</param>
    /// <param name="mode"><c>STGM_*</c> access flags.</param>
    public void Load(string fileName, uint mode);

    /// <summary>
    /// Saves the shortcut to a file.
    /// </summary>
    /// <param name="fileName">The shortcut path, or <see langword="null" /> for the current file.</param>
    /// <param name="remember">Whether the path becomes the current file.</param>
    public void Save(string? fileName, [MarshalAs(UnmanagedType.Bool)] bool remember);
}
