using NightEmber.Core.Display;
using System.Collections.ObjectModel;

namespace NightEmber.Tests.Shared;

/// <summary>
/// Hand-written fake gamma device API that records calls and replays queued results.
/// </summary>
public sealed class FakeDevices : IGammaDeviceApi
{
    private readonly Dictionary<nint, string> _deviceNamesByHandle = [];

    /// <summary>
    /// Gets the device names returned by enumeration.
    /// </summary>
    public IReadOnlyList<string> Names { get; init; } = ["first", "second"];

    /// <summary>
    /// Gets the last ramp accepted for each device name.
    /// </summary>
    public Dictionary<string, ushort[]> CurrentRamps { get; } = [];

    /// <summary>
    /// Gets queued handles returned by <c>Open</c>; when empty, the open count is used.
    /// </summary>
    public Queue<nint> OpenResults { get; } = new();

    /// <summary>
    /// Gets queued write outcomes; when empty, writes succeed.
    /// </summary>
    public Queue<bool> WriteResults { get; } = new();

    /// <summary>
    /// Gets queued read results; when empty, reads fail.
    /// </summary>
    public Queue<(bool Success, ushort Blue)> Reads { get; } = new();

    /// <summary>
    /// Gets every write attempted, with a copy of its ramp.
    /// </summary>
    public Collection<(nint Handle, ushort[] Ramp)> Writes { get; } = [];

    /// <summary>
    /// Gets the handles passed to <c>Read</c>.
    /// </summary>
    public Collection<nint> ReadHandles { get; } = [];

    /// <summary>
    /// Gets the handles passed to <c>Close</c>.
    /// </summary>
    public Collection<nint> Closed { get; } = [];

    /// <summary>
    /// Gets an exception thrown by every write, if set.
    /// </summary>
    public Exception? WriteException { get; init; }

    /// <summary>
    /// Gets the number of times <c>Open</c> was called.
    /// </summary>
    public int OpenCount { get; private set; }

    /// <inheritdoc />
    public IEnumerable<string> GetDeviceNames()
    {
        return Names;
    }

    /// <inheritdoc />
    public nint Open(string deviceName)
    {
        OpenCount++;
        var handle = OpenResults.TryDequeue(out var result) ? result : OpenCount;
        if (handle != 0)
        {
            _deviceNamesByHandle[handle] = deviceName;
        }

        return handle;
    }

    /// <inheritdoc />
    public int GetLastError()
    {
        return 5;
    }

    /// <inheritdoc />
    public bool Write(nint handle, ushort[] ramp)
    {
        Writes.Add((handle, (ushort[])ramp.Clone()));
        if (WriteException is not null)
        {
            throw WriteException;
        }

        var accepted = !WriteResults.TryDequeue(out var result) || result;
        if (accepted)
        {
            CurrentRamps[_deviceNamesByHandle[handle]] = (ushort[])ramp.Clone();
        }

        return accepted;
    }

    /// <inheritdoc />
    public bool Read(nint handle, ushort[] ramp)
    {
        ReadHandles.Add(handle);
        if (!Reads.TryDequeue(out var result))
        {
            return false;
        }

        ramp[640] = result.Blue;
        return result.Success;
    }

    /// <inheritdoc />
    public void Close(nint handle)
    {
        Closed.Add(handle);
    }
}
