using Avalonia.Threading;
using NightEmber.Core.Models;
using NightEmber.Core.Services;
using System.Diagnostics;

namespace NightEmber.Services;

/// <summary>
/// Connects the controller to the system clock, settings storage, startup registration, and Avalonia dispatcher.
/// </summary>
/// <param name="dispatcher">The dispatcher that owns controller callbacks and timers.</param>
internal sealed class AppControllerRuntime(Dispatcher dispatcher) : IAppControllerRuntime
{
    private readonly SettingsService _settings = new();
    private readonly StartupService _startup = new();

    public DateTime Now => DateTime.Now;

    public bool IsStartupEnabled => _startup.IsEnabled;

    public long GetTimestamp()
    {
        return Stopwatch.GetTimestamp();
    }

    public TimeSpan GetElapsedTime(long timestamp)
    {
        return Stopwatch.GetElapsedTime(timestamp);
    }

    public SettingsLoadResult LoadSettings()
    {
        return _settings.Load();
    }

    public void SaveSettings(AppSettings settings)
    {
        _settings.Save(settings);
    }

    public void SetStartupEnabled(bool enabled)
    {
        _startup.SetEnabled(enabled);
    }

    public IControllerTimer CreateTimer(TimeSpan interval, EventHandler handler)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = interval };
        timer.Tick += handler;
        return new ControllerTimer(timer);
    }

    public void Post(Action action)
    {
        dispatcher.Post(action, DispatcherPriority.Normal);
    }

    public bool CheckAccess()
    {
        return dispatcher.CheckAccess();
    }

    public void Invoke(Action action)
    {
        dispatcher.Invoke(action);
    }

    public void RefreshTimeZone()
    {
        TimeZoneInfo.ClearCachedData();
    }

    private sealed class ControllerTimer(DispatcherTimer timer) : IControllerTimer
    {
        public void Start()
        {
            timer.Start();
        }

        public void Stop()
        {
            timer.Stop();
        }
    }
}
