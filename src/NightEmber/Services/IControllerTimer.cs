namespace NightEmber.Services;

/// <summary>
/// Controls recurring callbacks scheduled by the controller runtime.
/// </summary>
internal interface IControllerTimer
{
    /// <summary>
    /// Enables timer ticks; starting an already running timer leaves it enabled.
    /// </summary>
    public void Start();

    /// <summary>
    /// Disables timer ticks until <see cref="Start" /> is called again.
    /// </summary>
    public void Stop();
}
