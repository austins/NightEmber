using NightEmber.Core.Models;
using NightEmber.Core.Services;

namespace NightEmber.Services;

/// <summary>
/// Supplies external dependencies for controller scheduling, persistence, and UI-thread execution.
/// </summary>
internal interface IAppControllerRuntime
{
    /// <summary>
    /// Gets the current local date and time for schedule evaluation.
    /// </summary>
    public DateTime Now { get; }

    /// <summary>
    /// Gets a value indicating whether launch at sign-in is enabled.
    /// </summary>
    public bool IsStartupEnabled { get; }

    /// <summary>
    /// Captures a monotonic timestamp for measuring elapsed time.
    /// </summary>
    /// <returns>A timestamp to pass to <see cref="GetElapsedTime" />.</returns>
    public long GetTimestamp();

    /// <summary>
    /// Measures the time elapsed since a previously captured monotonic timestamp.
    /// </summary>
    /// <param name="timestamp">A value returned by <see cref="GetTimestamp" />.</param>
    /// <returns>The elapsed duration, unaffected by wall-clock adjustments.</returns>
    public TimeSpan GetElapsedTime(long timestamp);

    /// <summary>
    /// Loads application settings, including first-run status and any recoverable load warning.
    /// </summary>
    /// <returns>The loaded or default settings and their load status.</returns>
    public SettingsLoadResult LoadSettings();

    /// <summary>
    /// Persists application settings.
    /// </summary>
    /// <param name="settings">The settings to save.</param>
    public void SaveSettings(AppSettings settings);

    /// <summary>
    /// Enables or disables application launch at sign-in.
    /// </summary>
    /// <param name="enabled">Whether to enable launch at sign-in.</param>
    public void SetStartupEnabled(bool enabled);

    /// <summary>
    /// Creates a stopped, recurring timer whose callbacks execute on the controller's dispatcher.
    /// </summary>
    /// <param name="interval">The interval between timer ticks.</param>
    /// <param name="handler">The callback invoked on each tick.</param>
    /// <returns>A timer controlled through <see cref="IControllerTimer.Start" /> and <see cref="IControllerTimer.Stop" />.</returns>
    public IControllerTimer CreateTimer(TimeSpan interval, EventHandler handler);

    /// <summary>
    /// Queues an action on the controller's dispatcher without waiting for it to execute.
    /// </summary>
    /// <param name="action">The action to queue.</param>
    public void Post(Action action);

    /// <summary>
    /// Determines whether the current thread owns the controller's dispatcher.
    /// </summary>
    /// <returns><see langword="true" /> when dispatcher-bound work can run directly.</returns>
    public bool CheckAccess();

    /// <summary>
    /// Executes an action on the controller's dispatcher and waits for completion.
    /// </summary>
    /// <param name="action">The action to execute.</param>
    public void Invoke(Action action);

    /// <summary>
    /// Discards cached time-zone data so local time reflects the current Windows time zone.
    /// </summary>
    public void RefreshTimeZone();
}
