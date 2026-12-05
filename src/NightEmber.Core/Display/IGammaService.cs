namespace NightEmber.Core.Display;

/// <summary>
/// Manages display gamma ramps, drift repair, and recovery to a neutral display state.
/// </summary>
public interface IGammaService : IDisposable
{
    /// <summary>
    /// Rebuilds the device-context collection from the currently connected displays.
    /// </summary>
    /// <exception cref="System.ComponentModel.Win32Exception">
    /// Thrown when Windows provides no usable display device contexts.
    /// </exception>
    public void OpenDisplays();

    /// <summary>
    /// Applies a color temperature and software brightness to every display.
    /// </summary>
    /// <param name="kelvin">The requested color temperature in Kelvin.</param>
    /// <param name="brightnessPercent">The requested software brightness percentage.</param>
    /// <returns><see langword="true" /> when every display accepted the ramp.</returns>
    /// <remarks>
    /// Stale display handles are rebuilt and retried once. Generated channel multipliers
    /// are clamped to a driver-safe floor of half of linear.
    /// </remarks>
    public bool Apply(double kelvin, double brightnessPercent);

    /// <summary>
    /// Applies an identity ramp to every tracked display.
    /// </summary>
    /// <returns><see langword="true" /> when every display accepted the reset.</returns>
    public bool Reset();

    /// <summary>
    /// Detects whether another component replaced the active ramp and reapplies it.
    /// </summary>
    /// <returns>
    /// <see langword="false" /> when drift was detected and the reapply was rejected; otherwise <see langword="true" />.
    /// </returns>
    /// <remarks>
    /// Only the midpoint of the blue channel is read because a reset changes it by
    /// thousands of units while ordinary driver rounding differs by only a few.
    /// </remarks>
    public bool RepairDrift();

    /// <summary>
    /// Opens each current display independently and attempts to restore an identity ramp.
    /// </summary>
    /// <remarks>
    /// Recovery does not depend on tracked display handles. It writes the identity ramp
    /// twice per usable display and releases each newly opened handle afterward.
    /// Displays that cannot be opened are skipped rather than counted as failures.
    /// </remarks>
    /// <returns><see langword="true" /> when every opened display accepted at least one write.</returns>
    public bool ResetAll();
}
