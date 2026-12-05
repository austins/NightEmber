using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using NightEmber.Core.Models;
using NightEmber.Services;
using System.Globalization;

namespace NightEmber;

/// <summary>
/// Provides the settings window for configuring and previewing Night Ember.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const int MinimumStrength = 0;
    private const int MaximumStrength = 100;

    private const double KelvinPerStrengthPoint =
        (AppSettings.MaximumTemperature - AppSettings.MinimumTemperature) / (double)MaximumStrength;

    private readonly bool _initialized;
    private readonly AppController _controller;
    private int _originalTemperature;
    private bool _saved;
    private bool _showScheduleValidation;
    private bool _previewPending;
    private string _offHelpText = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow" /> class for the XAML previewer only;
    /// the app always passes a controller.
    /// </summary>
    public MainWindow()
    {
        _controller = null!;
        InitializeComponent();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow" /> class from the active application state.
    /// </summary>
    /// <param name="controller">The application controller that owns settings and previews.</param>
    internal MainWindow(AppController controller)
    {
        _controller = controller;
        InitializeComponent();
        _offHelpText = AutomationProperties.GetHelpText(CustomOffInput) ?? string.Empty;
        LoadSettings(controller.CurrentSettings);
        ScheduleOptions.AddHandler(KeyDownEvent, ScheduleOptions_KeyDown, RoutingStrategies.Tunnel);

        // TextChanging is synchronous; TextChanged is posted and would arrive after programmatic updates finish.
        CustomTimePanel.AddHandler(TextBox.TextChangingEvent, ScheduleTimes_TextChanging);
        controller.GammaErrorChanged += Controller_GammaErrorChanged;
        Opened += MainWindow_Opened;
        Closed += MainWindow_Closed;
        _initialized = true;
        UpdatePreviewLabels();
        UpdateScheduleControls();
        UpdateGammaError();
    }

    internal static int TemperatureToStrength(int temperature)
    {
        return (int)Math.Round((AppSettings.MaximumTemperature - temperature) / KelvinPerStrengthPoint);
    }

    internal static int StrengthToTemperature(int strength)
    {
        return (int)Math.Round(
            AppSettings.MaximumTemperature
            - Math.Clamp(strength, MinimumStrength, MaximumStrength) * KelvinPerStrengthPoint);
    }

    /// <summary>
    /// Determines whether a custom schedule can ever change state.
    /// </summary>
    /// <param name="on">The configured activation time.</param>
    /// <param name="off">The configured deactivation time.</param>
    /// <returns><see langword="true" /> when the schedule is usable.</returns>
    /// <remarks>
    /// Matching times describe a zero-length window, which never activates and
    /// never produces a next-change boundary.
    /// </remarks>
    internal static bool IsCustomWindowValid(TimeSpan on, TimeSpan off)
    {
        return AppSettings.FormatTime(on) != AppSettings.FormatTime(off);
    }

    internal static AppSettings BuildSettings(
        int originalTemperature,
        double strength,
        double brightness,
        ScheduleMode mode,
        TimeSpan customOn,
        TimeSpan customOff,
        int fadeMilliseconds)
    {
        var roundedStrength = (int)Math.Round(strength);
        return new AppSettings
        {
            Temperature = roundedStrength == TemperatureToStrength(originalTemperature)
                ? originalTemperature
                : StrengthToTemperature(roundedStrength),
            Brightness = (int)Math.Round(brightness),
            Mode = mode,
            CustomOn = AppSettings.FormatTime(customOn),
            CustomOff = AppSettings.FormatTime(customOff),
            FadeMs = fadeMilliseconds,
        };
    }

    private void LoadSettings(AppSettings settings)
    {
        StrengthSlider.Value = TemperatureToStrength(settings.Temperature);
        _originalTemperature = settings.Temperature;
        BrightnessSlider.Value = settings.Brightness;

        ManualModeRadio.IsChecked = settings.Mode == ScheduleMode.Manual;
        SunsetModeRadio.IsChecked = settings.Mode == ScheduleMode.Sunset;
        CustomModeRadio.IsChecked = settings.Mode == ScheduleMode.Custom;

        if (!AppSettings.TryParseTime(settings.CustomOn, out var customOn))
        {
            customOn = TimeSpan.Zero;
        }

        if (!AppSettings.TryParseTime(settings.CustomOff, out var customOff))
        {
            customOff = TimeSpan.Zero;
        }

        CustomOnInput.TimeValue = customOn;
        CustomOffInput.TimeValue = customOff;
        FadeDurationInput.NumericValue = settings.FadeMs;
        StartupCheckBox.IsChecked = _controller.IsStartupEnabled;

        var solar = AppController.GetSolarSummary();
        var timePattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern;
        SunInfoText.Text = solar.Sunrise is not null && solar.Sunset is not null
            ? $"Today: sunset {solar.Sunset.Value.ToString(timePattern, CultureInfo.CurrentCulture)}, "
              + $"sunrise {solar.Sunrise.Value.ToString(timePattern, CultureInfo.CurrentCulture)}\n"
              + $"Estimated from time zone: {solar.Source}"
            : "The sun does not rise or set here today.";
    }

    private void MainWindow_Opened(object? sender, EventArgs e)
    {
        StrengthSlider.Focus();
    }

    private void PreviewSlider_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_initialized)
        {
            return;
        }

        UpdatePreviewLabels();

        // Slider drags raise many value changes per frame; applying only the latest value once
        // input and rendering are processed avoids a gamma write for every intermediate step.
        if (!_previewPending)
        {
            _previewPending = true;
            Dispatcher.UIThread.Post(ApplyPreview, DispatcherPriority.Background);
        }
    }

    private void ApplyPreview()
    {
        if (!_previewPending)
        {
            return;
        }

        _previewPending = false;
        _controller.Preview(
            StrengthToTemperature((int)Math.Round(StrengthSlider.Value)),
            (int)Math.Round(BrightnessSlider.Value));
    }

    private void ScheduleMode_CheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            UpdateScheduleControls();
        }
    }

    private void ScheduleOptions_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Source is not RadioButton current)
        {
            return;
        }

        var direction = e.Key switch
        {
            Key.Up => -1,
            Key.Down => 1,
            Key.Left => FlowDirection == Avalonia.Media.FlowDirection.RightToLeft
                ? 1
                : -1,
            Key.Right => FlowDirection == Avalonia.Media.FlowDirection.RightToLeft
                ? -1
                : 1,
            _ => 0,
        };

        if (direction == 0)
        {
            return;
        }

        RadioButton[] options = [ManualModeRadio, SunsetModeRadio, CustomModeRadio];
        var index = Array.IndexOf(options, current);
        var next = options[(index + direction + options.Length) % options.Length];
        next.IsChecked = true;
        next.Focus();
        e.Handled = true;
    }

    private void SaveButton_Click(object? sender, RoutedEventArgs e)
    {
        if (!ValidateInputs())
        {
            return;
        }

        ScheduleMode mode;
        if (SunsetModeRadio.IsChecked == true)
        {
            mode = ScheduleMode.Sunset;
        }
        else if (CustomModeRadio.IsChecked == true)
        {
            mode = ScheduleMode.Custom;
        }
        else
        {
            mode = ScheduleMode.Manual;
        }

        var settings = BuildSettings(
            _originalTemperature,
            StrengthSlider.Value,
            BrightnessSlider.Value,
            mode,
            CustomOnInput.TimeValue,
            CustomOffInput.TimeValue,
            FadeDurationInput.NumericValue);

        try
        {
            var warning = _controller.SaveSettings(settings, StartupCheckBox.IsChecked == true);
            _saved = true;
            Close();
            if (warning is not null)
            {
                MessageBox.ShowWarning(warning);
            }
        }
        catch (Exception ex) when (ex is IOException
                                       or UnauthorizedAccessException
                                       or System.Security.SecurityException)
        {
            MessageBox.ShowError($"The settings could not be saved.\n\n{ex.Message}");
        }
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _previewPending = false;
        _controller.GammaErrorChanged -= Controller_GammaErrorChanged;
        if (!_saved)
        {
            _controller.CancelPreview();
        }
    }

    private void Controller_GammaErrorChanged(object? sender, EventArgs e)
    {
        UpdateGammaError();
    }

    private void UpdateGammaError()
    {
        var error = _controller.GammaError;
        GammaErrorText.Text = error;
        GammaErrorText.IsVisible = !string.IsNullOrEmpty(error);
    }

    private void UpdatePreviewLabels()
    {
        var strength = (int)Math.Round(StrengthSlider.Value);
        var temperature = StrengthToTemperature(strength);
        var brightness = (int)Math.Round(BrightnessSlider.Value);
        StrengthValueText.Text = $"{strength}% ({temperature} K)";
        BrightnessValueText.Text = brightness == 100
            ? "100% (no dimming)"
            : $"{brightness}%";
    }

    private void UpdateScheduleControls()
    {
        // Only the selected option is a tab stop; arrow keys move between options.
        ManualModeRadio.IsTabStop = ManualModeRadio.IsChecked == true;
        SunsetModeRadio.IsTabStop = SunsetModeRadio.IsChecked == true;
        CustomModeRadio.IsTabStop = CustomModeRadio.IsChecked == true;
        CustomTimePanel.IsEnabled = CustomModeRadio.IsChecked == true;
        ScheduleErrors.IsVisible = CustomModeRadio.IsChecked == true;
        UpdateScheduleValidation();
    }

    private bool ValidateInputs()
    {
        _showScheduleValidation = true;
        var custom = CustomModeRadio.IsChecked == true;
        var onValid = !custom || CustomOnInput.CommitEdit();
        var offValid = !custom || CustomOffInput.CommitEdit();
        var durationValid = FadeDurationInput.CommitEdit();
        var scheduleValid = UpdateScheduleValidation();

        if (!onValid)
        {
            CustomOnInput.FocusEditor();
        }
        else if (!offValid || !scheduleValid)
        {
            CustomOffInput.FocusEditor();
        }
        else if (!durationValid)
        {
            FadeDurationInput.FocusEditor();
        }
        else
        {
            return true;
        }

        return false;
    }

    private void ScheduleTimes_TextChanging(object? sender, TextChangingEventArgs e)
    {
        if (_initialized)
        {
            UpdateScheduleValidation();
        }
    }

    private bool UpdateScheduleValidation()
    {
        var invalid = _showScheduleValidation
                      && CustomModeRadio.IsChecked == true
                      && CustomOnInput.TryGetEditedTime(out var on)
                      && CustomOffInput.TryGetEditedTime(out var off)
                      && !IsCustomWindowValid(on, off);
        var message = invalid
            ? "Set different turn-on and turn-off times. Matching times would never turn Night Ember on."
            : string.Empty;

        // The element stays visible (zero height when empty) so its automation peer exists and
        // the first text change is announced; a peer created at the same time as the text may not be.
        ScheduleErrorText.Text = message;
        ScheduleErrorText.Margin = invalid ? new Thickness(0, 4, 0, 0) : default;

        // Save focuses the turn-off editor, so the error must also be exposed there.
        AutomationProperties.SetHelpText(
            CustomOffInput,
            invalid ? $"{message} {_offHelpText}" : _offHelpText);
        return !invalid;
    }
}
