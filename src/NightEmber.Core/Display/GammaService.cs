namespace NightEmber.Core.Display;

/// <summary>
/// Owns display device contexts and applies GDI gamma ramps to every active monitor.
/// </summary>
public sealed class GammaService : IGammaService
{
    private const int PercentageScale = 100;
    private const int RampMidpointIndex = GammaRampBuilder.RampLength / 2;

    // Driver rounding can alter ramp values slightly; a reset changes the midpoint
    // by thousands, so one 8-bit step is a conservative drift threshold.
    private const int DriftTolerance = 256;

    private readonly List<DisplayContext> _displays = [];
    private readonly IGammaDeviceApi _devices;
    private readonly ushort[] _rampBuffer = new ushort[GammaRampBuilder.RampElementCount];
    private readonly ushort[] _readbackBuffer = new ushort[GammaRampBuilder.RampElementCount];
    private ushort? _expectedBlue;
    private double _lastKelvin = ColorTemperature.NeutralKelvin;
    private double _lastBrightness = 100;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="GammaService" /> class backed by the native Windows display APIs.
    /// </summary>
    public GammaService()
        : this(new GammaDeviceApi())
    {
    }

    internal GammaService(IGammaDeviceApi devices)
    {
        _devices = devices;
    }

    /// <summary>
    /// Opens each current display independently and attempts to restore an identity ramp.
    /// </summary>
    /// <remarks>
    /// This static recovery path is usable by the watchdog after the main process,
    /// and therefore its tracked display handles, no longer exist.
    /// </remarks>
    public static void ResetAllDisplays()
    {
        _ = ResetAllDisplays(new GammaDeviceApi());
    }

    /// <summary>
    /// Determines whether a blue-channel midpoint differs by more than the drift tolerance.
    /// </summary>
    /// <param name="expected">The midpoint of the last successfully applied ramp.</param>
    /// <param name="actual">The midpoint read from the display.</param>
    /// <returns><see langword="true" /> when the absolute difference exceeds 256 ramp units.</returns>
    public static bool HasDrifted(ushort expected, ushort actual)
    {
        return Math.Abs(actual - expected) > DriftTolerance;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        CloseDisplays();
        _disposed = true;
    }

    /// <inheritdoc />
    public void OpenDisplays()
    {
        ThrowIfDisposed();
        CloseDisplays();

        var lastError = 0;
        foreach (var deviceName in _devices.GetDeviceNames())
        {
            var deviceContext = _devices.Open(deviceName);
            if (deviceContext == 0)
            {
                lastError = _devices.GetLastError();
                continue;
            }

            _displays.Add(new DisplayContext(deviceContext));
        }

        if (_displays.Count == 0)
        {
            const string message = "Windows did not provide a display device context.";
            throw lastError == 0
                ? new System.ComponentModel.Win32Exception(message)
                : new System.ComponentModel.Win32Exception(lastError, message);
        }
    }

    /// <inheritdoc />
    public bool Apply(double kelvin, double brightnessPercent)
    {
        ThrowIfDisposed();
        EnsureDisplays();

        var rgb = ColorTemperature.ToRgb(kelvin);
        var brightness = brightnessPercent / PercentageScale;
        GammaRampBuilder.BuildInto(_rampBuffer, rgb.Red, rgb.Green, rgb.Blue, brightness, true);

        if (ApplyToAll(_rampBuffer))
        {
            RememberRamp(_rampBuffer, kelvin, brightnessPercent);
            return true;
        }

        OpenDisplays();

        var applied = ApplyToAll(_rampBuffer);
        if (applied)
        {
            RememberRamp(_rampBuffer, kelvin, brightnessPercent);
        }

        return applied;
    }

    /// <inheritdoc />
    public bool Reset()
    {
        ThrowIfDisposed();
        EnsureDisplays();

        GammaRampBuilder.BuildInto(_rampBuffer, 1, 1, 1, 1, false);
        var applied = ApplyToAll(_rampBuffer);
        if (applied)
        {
            RememberRamp(_rampBuffer, ColorTemperature.NeutralKelvin, 100);
        }

        return applied;
    }

    /// <inheritdoc />
    public bool RepairDrift()
    {
        ThrowIfDisposed();
        if (_expectedBlue is null || _displays.Count == 0)
        {
            return true;
        }

        foreach (var display in _displays)
        {
            if (!_devices.Read(display.Handle, _readbackBuffer))
            {
                continue;
            }

            var actualBlue = _readbackBuffer[2 * GammaRampBuilder.RampLength + RampMidpointIndex];
            if (HasDrifted(_expectedBlue.Value, actualBlue))
            {
                return Apply(_lastKelvin, _lastBrightness);
            }
        }

        return true;
    }

    bool IGammaService.ResetAll()
    {
        return ResetAllDisplays(_devices);
    }

    internal static bool ResetAllDisplays(IGammaDeviceApi devices)
    {
        var ramp = GammaRampBuilder.Build(1, 1, 1, 1, false);
        var restored = true;
        foreach (var deviceName in devices.GetDeviceNames())
        {
            var deviceContext = devices.Open(deviceName);
            if (deviceContext == 0)
            {
                continue;
            }

            try
            {
                // Some display drivers intermittently ignore the first identity ramp,
                // so the watchdog recovery path repeats the reset once.
                var first = devices.Write(deviceContext, ramp);
                restored &= devices.Write(deviceContext, ramp) || first;
            }
            finally
            {
                devices.Close(deviceContext);
            }
        }

        return restored;
    }

    private void EnsureDisplays()
    {
        if (_displays.Count == 0)
        {
            OpenDisplays();
        }
    }

    private bool ApplyToAll(ushort[] ramp)
    {
        var allApplied = _displays.Count > 0;
        foreach (var displayHandle in _displays.Select(static display => display.Handle))
        {
            var result = _devices.Write(displayHandle, ramp);
            if (!result)
            {
                result = _devices.Write(displayHandle, ramp);
            }

            allApplied &= result;
        }

        return allApplied;
    }

    private void RememberRamp(ushort[] ramp, double kelvin, double brightnessPercent)
    {
        _expectedBlue = ramp[2 * GammaRampBuilder.RampLength + RampMidpointIndex];
        _lastKelvin = kelvin;
        _lastBrightness = brightnessPercent;
    }

    private void CloseDisplays()
    {
        foreach (var display in _displays)
        {
            _devices.Close(display.Handle);
        }

        _displays.Clear();
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed record DisplayContext(nint Handle);
}
