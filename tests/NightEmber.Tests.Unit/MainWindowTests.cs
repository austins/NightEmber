using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.VisualTree;
using NightEmber.Controls;
using NightEmber.Core.Models;
using NightEmber.Tests.Unit.Services;
using System.Globalization;
using TUnit.Assertions.Enums;
using static NightEmber.Tests.Unit.Controls.SpinnerTestHelper;
using NumericUpDown = NightEmber.Controls.NumericUpDown;

namespace NightEmber.Tests.Unit;

internal sealed class MainWindowTests
{
    [Test]
    public async Task Show_InitialFocus_IsOnStrength()
    {
        await WithWindow(async (window, _) =>
        {
            // Assert
            await Assert.That(Focused(window)).IsSameReferenceAs(Find<Slider>(window, "StrengthSlider"));
        });
    }

    [Test]
    public async Task Show_DefaultSize_ShowsAllContentWithoutScrolling()
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            var scroller = window.GetVisualDescendants().OfType<ScrollViewer>().First();

            // Assert
            await Assert.That(scroller.Extent.Height).IsLessThanOrEqualTo(scroller.Viewport.Height);
            await Assert.That(scroller.Extent.Width).IsLessThanOrEqualTo(scroller.Viewport.Width);
        });
    }

    [Test]
    [Arguments("invalid", "invalid")]
    [Arguments("21:00", "21:00")]
    public async Task Save_DefaultSizeWithMostErrorsShown_ShowsAllContentWithoutScrolling(string on, string off)
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            Find<RadioButton>(window, "CustomModeRadio").IsChecked = true;
            Input(Find<TimeUpDown>(window, "CustomOnInput")).Text = on;
            Input(Find<TimeUpDown>(window, "CustomOffInput")).Text = off;
            Input(Find<NumericUpDown>(window, "FadeDurationInput")).Text = "5001";
            var scroller = window.GetVisualDescendants().OfType<ScrollViewer>().First();

            // Act
            Save(window);
            window.UpdateLayout();

            // Assert
            await Assert.That(Find<TextBlock>(window, "FadeDurationErrorText").IsEffectivelyVisible).IsTrue();
            await Assert.That(Find<StackPanel>(window, "ScheduleErrors").Bounds.Height).IsGreaterThan(0);
            await Assert.That(scroller.Extent.Height).IsLessThanOrEqualTo(scroller.Viewport.Height);
        });
    }

    [Test]
    public async Task Tab_CustomSchedule_VisitsEachControlOnceWithOneRadioStopAndCycles()
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            var expected = new object?[]
            {
                Find<Slider>(window, "StrengthSlider"),
                Find<Slider>(window, "BrightnessSlider"),
                Find<RadioButton>(window, "CustomModeRadio"),
                Input(Find<TimeUpDown>(window, "CustomOnInput")),
                Input(Find<TimeUpDown>(window, "CustomOffInput")),
                Input(Find<NumericUpDown>(window, "FadeDurationInput")),
                Find<CheckBox>(window, "StartupCheckBox"),
                CancelButton(window),
                Find<Button>(window, "SaveButton"),
                Find<Slider>(window, "StrengthSlider"),
            };

            // Act
            var forward = new List<object?>();
            for (var i = 1; i < expected.Length; i++)
            {
                AvaloniaTestHelper.PressKey(window, Key.Tab);
                forward.Add(Focused(window));
            }

            var backward = new List<object?>();
            for (var i = 1; i < expected.Length; i++)
            {
                AvaloniaTestHelper.PressKey(window, Key.Tab, KeyModifiers.Shift);
                backward.Add(Focused(window));
            }

            // Assert
            await Assert.That(forward)
                .IsEquivalentTo(expected.Skip(1), ReferenceEqualityComparer.Instance, CollectionOrdering.Matching);
            await Assert.That(backward)
                .IsEquivalentTo(expected.Reverse().Skip(1), ReferenceEqualityComparer.Instance, CollectionOrdering.Matching);
        });
    }

    [Test]
    [Arguments("ManualModeRadio")]
    [Arguments("SunsetModeRadio")]
    public async Task Tab_NonCustomSchedule_SelectedRadioIsTheStopAndCustomFieldsAreSkipped(string radioName)
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            Find<RadioButton>(window, radioName).IsChecked = true;
            var expected = new object?[]
            {
                Find<Slider>(window, "BrightnessSlider"),
                Find<RadioButton>(window, radioName),
                Input(Find<NumericUpDown>(window, "FadeDurationInput")),
                Find<CheckBox>(window, "StartupCheckBox"),
            };

            // Act
            var visited = new List<object?>();
            for (var i = 0; i < expected.Length; i++)
            {
                AvaloniaTestHelper.PressKey(window, Key.Tab);
                visited.Add(Focused(window));
            }

            // Assert
            await Assert.That(visited)
                .IsEquivalentTo(expected, ReferenceEqualityComparer.Instance, CollectionOrdering.Matching);
            await Assert.That(Find<Grid>(window, "CustomTimePanel").IsEnabled).IsFalse();
        });
    }

    [Test]
    [Arguments(Key.Down, FlowDirection.LeftToRight, "ManualModeRadio")]
    [Arguments(Key.Up, FlowDirection.LeftToRight, "SunsetModeRadio")]
    [Arguments(Key.Right, FlowDirection.LeftToRight, "ManualModeRadio")]
    [Arguments(Key.Left, FlowDirection.LeftToRight, "SunsetModeRadio")]
    [Arguments(Key.Left, FlowDirection.RightToLeft, "ManualModeRadio")]
    [Arguments(Key.Right, FlowDirection.RightToLeft, "SunsetModeRadio")]
    public async Task ScheduleArrowKey_SelectsAndWrapsAccordingToFlowDirection(
        Key key,
        FlowDirection flowDirection,
        string expectedRadio)
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            window.FlowDirection = flowDirection;
            var current = Find<RadioButton>(window, "CustomModeRadio");
            var expected = Find<RadioButton>(window, expectedRadio);
            current.Focus();
            AvaloniaTestHelper.FlushDispatcher();

            // Act
            var handled = AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(handled).IsTrue();
            await Assert.That(expected.IsChecked).IsTrue();
            await Assert.That(current.IsChecked).IsFalse();
            await Assert.That(Focused(window)).IsSameReferenceAs(expected);
            await Assert.That(expected.IsTabStop).IsTrue();
            await Assert.That(current.IsTabStop).IsFalse();
            await Assert.That(Find<Grid>(window, "CustomTimePanel").IsEnabled).IsFalse();
        });
    }

    [Test]
    [Arguments(Key.Down, KeyModifiers.Control)]
    [Arguments(Key.Up, KeyModifiers.Shift)]
    [Arguments(Key.Right, KeyModifiers.Alt)]
    [Arguments(Key.Home, KeyModifiers.None)]
    public async Task ScheduleKey_ModifiedOrUnrelated_DoesNotChangeTheSelection(Key key, KeyModifiers modifiers)
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            var current = Find<RadioButton>(window, "CustomModeRadio");
            current.Focus();
            AvaloniaTestHelper.FlushDispatcher();

            // Act
            AvaloniaTestHelper.PressKey(window, key, modifiers);

            // Assert
            await Assert.That(current.IsChecked).IsTrue();
            await Assert.That(Find<Grid>(window, "CustomTimePanel").IsEnabled).IsTrue();
        });
    }

    [Test]
    [Arguments('g', "StrengthSlider")]
    [Arguments('b', "BrightnessSlider")]
    [Arguments('o', "CustomOnInput")]
    [Arguments('f', "CustomOffInput")]
    [Arguments('t', "FadeDurationInput")]
    public async Task AccessKey_FieldLabel_FocusesTheEditor(char letter, string name)
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            Find<CheckBox>(window, "StartupCheckBox").Focus();
            AvaloniaTestHelper.FlushDispatcher();

            // Act
            AvaloniaTestHelper.PressAccessKey(window, letter);

            // Assert
            var target = Find<Control>(window, name);
            await Assert.That(Focused(window)).IsEqualTo(target is UserControl input ? Input(input) : target);
        });
    }

    [Test]
    [Arguments('n', "ManualModeRadio")]
    [Arguments('u', "SunsetModeRadio")]
    [Arguments('h', "CustomModeRadio")]
    public async Task AccessKey_ScheduleOption_SelectsIt(char letter, string radioName)
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            Find<RadioButton>(window, letter == 'h' ? "ManualModeRadio" : "CustomModeRadio").IsChecked = true;

            // Act
            AvaloniaTestHelper.PressAccessKey(window, letter);

            // Assert
            await Assert.That(Find<RadioButton>(window, radioName).IsChecked).IsTrue();
            await Assert.That(Find<Grid>(window, "CustomTimePanel").IsEnabled).IsEqualTo(letter == 'h');
        });
    }

    [Test]
    public async Task AccessKey_Startup_TogglesTheCheckBox()
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            var startup = Find<CheckBox>(window, "StartupCheckBox");
            var before = startup.IsChecked;

            // Act
            AvaloniaTestHelper.PressAccessKey(window, 'a');

            // Assert
            await Assert.That(startup.IsChecked).IsEqualTo(before != true);
        });
    }

    [Test]
    [Arguments(ColorContrastPreference.High, "#FFFFFF", "#000000")]
    [Arguments(ColorContrastPreference.High, "#000000", "#FFFFFF")]
    [Arguments(ColorContrastPreference.NoPreference, "#FFFFFF", null)]
    public async Task GetHighContrastAccentForeground_Contrast_ReadsOnTheAccent(
        ColorContrastPreference contrast,
        string accent,
        string? expected)
    {
        // Arrange
        var values = new PlatformColorValues { ContrastPreference = contrast, AccentColor1 = Color.Parse(accent) };

        // Act
        var foreground = App.GetHighContrastAccentForeground(values);

        // Assert
        await Assert.That(foreground).IsEqualTo(expected is null ? null : Color.Parse(expected));
    }

    [Test]
    public async Task AccessKey_Save_SavesAndClosesTheWindow()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var closed = WatchClosed(window);

            // Act
            AvaloniaTestHelper.PressAccessKey(window, 's');

            // Assert
            await Assert.That(fixture.Runtime.Saved).IsNotNull();
            await Assert.That(closed()).IsTrue();
        });
    }

    [Test]
    public async Task AccessKey_Cancel_ClosesWithoutSaving()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var closed = WatchClosed(window);

            // Act
            AvaloniaTestHelper.PressAccessKey(window, 'c');

            // Assert
            await Assert.That(fixture.Runtime.Saved).IsNull();
            await Assert.That(closed()).IsTrue();
        });
    }

    [Test]
    public async Task Enter_FromASlider_ActivatesSave()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var closed = WatchClosed(window);

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Enter);

            // Assert
            await Assert.That(fixture.Runtime.Saved).IsNotNull();
            await Assert.That(closed()).IsTrue();
        });
    }

    [Test]
    public async Task Enter_OnAFocusedCheckBox_TogglesItInsteadOfSaving()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var startup = Find<CheckBox>(window, "StartupCheckBox");
            var before = startup.IsChecked;
            startup.Focus();
            AvaloniaTestHelper.FlushDispatcher();

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Enter);

            // Assert
            await Assert.That(startup.IsChecked).IsEqualTo(before != true);
            await Assert.That(fixture.Runtime.Saved).IsNull();
        });
    }

    [Test]
    public async Task Escape_FromAControl_ActivatesCancel()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var closed = WatchClosed(window);

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Escape);

            // Assert
            await Assert.That(fixture.Runtime.Saved).IsNull();
            await Assert.That(closed()).IsTrue();
        });
    }

    [Test]
    [Arguments("en-US", 1.0)]
    [Arguments("en-US", 1.5)]
    [Arguments("en-US", 2.0)]
    [Arguments("de-DE", 1.0)]
    [Arguments("de-DE", 1.5)]
    [Arguments("de-DE", 2.0)]
    public async Task Show_MinimumWidth_SpinnerValuesFitTheirEditors(string culture, double scaling)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            using var fixture = new AppControllerTests.ControllerFixture();
            var window = new MainWindow(fixture.Controller) { Width = 460 };
            AvaloniaTestHelper.Show(window);
            window.SetRenderScaling(scaling);
            AvaloniaTestHelper.FlushDispatcher();
            Find<RadioButton>(window, "CustomModeRadio").IsChecked = true;
            Find<TimeUpDown>(window, "CustomOnInput").TimeValue = TimeSpan.FromHours(12);
            Find<TimeUpDown>(window, "CustomOffInput").TimeValue = TimeSpan.FromHours(21);
            Find<NumericUpDown>(window, "FadeDurationInput").NumericValue = 5000;
            window.UpdateLayout();
            var editors = new UserControl[]
            {
                Find<TimeUpDown>(window, "CustomOnInput"),
                Find<TimeUpDown>(window, "CustomOffInput"),
                Find<NumericUpDown>(window, "FadeDurationInput"),
            }.Select(Input);

            // Act
            var slack = editors
                .Select(editor => editor.GetVisualDescendants().OfType<ScrollViewer>().Single())
                .Select(scroller => scroller.Viewport.Width - scroller.Extent.Width)
                .ToArray();

            // Assert
            await Assert.That(window.RenderScaling).IsEqualTo(scaling);
            await Assert.That(slack).All(static value => value >= 0);
            var page = window.GetVisualDescendants().OfType<ScrollViewer>().First();
            await Assert.That(page.Extent.Width).IsLessThanOrEqualTo(page.Viewport.Width);
            window.Close();
        });
    }

    [Test]
    [Arguments("en-US", "CustomOnInput")]
    [Arguments("en-US", "CustomOffInput")]
    [Arguments("de-DE", "CustomOnInput")]
    [Arguments("de-DE", "CustomOffInput")]
    public async Task Show_MinimumWidth_CustomTimeEditorStaysInsideViewport(string culture, string editorName)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            using var fixture = new AppControllerTests.ControllerFixture();
            var window = new MainWindow(fixture.Controller) { Width = 460 };
            AvaloniaTestHelper.Show(window);
            AvaloniaTestHelper.FlushDispatcher();
            Find<RadioButton>(window, "CustomModeRadio").IsChecked = true;
            window.UpdateLayout();
            var page = window.GetVisualDescendants().OfType<ScrollViewer>().First();
            var editor = Find<TimeUpDown>(window, editorName);

            // Act
            var left = editor.TranslatePoint(new Point(0, 0), page)?.X ?? double.NaN;
            var right = left + editor.Bounds.Width;

            // Assert
            await Assert.That(left).IsGreaterThanOrEqualTo(0);
            await Assert.That(right).IsLessThanOrEqualTo(page.Viewport.Width);
            window.Close();
        });
    }

    [Test]
    public async Task Automation_FocusableInputs_ExposeNameHelpAndAccessKey()
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            (string Name, string Label, string Shortcut)[] expected =
            [
                ("StrengthSlider", "Strength", "Alt+G"),
                ("BrightnessSlider", "Brightness", "Alt+B"),
                ("CustomOnInput", "Turn on", "Alt+O"),
                ("CustomOffInput", "Turn off", "Alt+F"),
                ("FadeDurationInput", "Transition duration (0 to 5000 ms)", "Alt+T"),
            ];

            foreach (var (name, label, shortcut) in expected)
            {
                // Act
                var control = Find<Control>(window, name);
                var focusable = control is UserControl input ? Input(input) : control;
                var peer = ControlAutomationPeer.CreatePeerForElement(focusable);

                // Assert
                await Assert.That(peer.GetName()).IsEqualTo(label).Because(name);
                await Assert.That(string.IsNullOrWhiteSpace(peer.GetHelpText())).IsFalse().Because(name);
                await Assert.That(peer.GetAcceleratorKey()).IsEqualTo(shortcut).Because(name);
            }
        });
    }

    [Test]
    public async Task Automation_Buttons_ExposeNamesWithoutAccessKeyMarkers()
    {
        await WithWindow(async (window, _) =>
        {
            // Act
            var names = new Control[]
                {
                    CancelButton(window),
                    Find<Button>(window, "SaveButton"),
                    Find<RadioButton>(window, "ManualModeRadio"),
                    Find<RadioButton>(window, "SunsetModeRadio"),
                    Find<RadioButton>(window, "CustomModeRadio"),
                    Find<CheckBox>(window, "StartupCheckBox"),
                }
                .Select(static control => ControlAutomationPeer.CreatePeerForElement(control).GetName())
                .ToArray();

            // Assert
            await Assert.That(names).IsEquivalentTo(
                [
                    "Cancel",
                    "Save",
                    "Never (manual only)",
                    "Sunset to sunrise",
                    "Set hours",
                    "Start automatically when I sign in",
                ],
                CollectionOrdering.Matching);
        });
    }

    [Test]
    public async Task Cancel_AfterSliderPreview_RestoresSavedGammaWithoutSaving()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var strength = Find<Slider>(window, "StrengthSlider");
            var brightness = Find<Slider>(window, "BrightnessSlider");

            // Act
            strength.Value = 40;
            brightness.Value = 80;
            var appliedBeforeDispatch = fixture.Gamma.Applied.Count;
            AvaloniaTestHelper.FlushDispatcher();
            var preview = fixture.Gamma.Applied[^1];
            CancelButton(window).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            // Assert
            await Assert.That(appliedBeforeDispatch).IsEqualTo(0);
            await Assert.That(preview).IsEqualTo((MainWindow.StrengthToTemperature(40), 80d));
            await Assert.That(fixture.Gamma.Applied).Count().IsEqualTo(2);
            await Assert.That(fixture.Gamma.Applied[^1]).IsEqualTo((3400d, 75d));
            await Assert.That(fixture.Runtime.Saved).IsNull();
        });
    }

    [Test]
    public async Task Close_WithPendingSliderPreview_DiscardsPreview()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var strength = Find<Slider>(window, "StrengthSlider");

            // Act
            strength.Value = 40;
            window.Close();
            AvaloniaTestHelper.FlushDispatcher();

            // Assert
            await Assert.That(fixture.Gamma.Applied).IsEmpty();
        });
    }

    [Test]
    public async Task GammaError_WhileOpen_IsShownInlineUntilAnApplySucceeds()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var error = Find<TextBlock>(window, "GammaErrorText");
            fixture.Gamma.ApplyResults.Enqueue(false);

            // Act
            Find<Slider>(window, "StrengthSlider").Value = 40;
            AvaloniaTestHelper.FlushDispatcher();
            var shown = (error.IsVisible, error.Text);
            Find<Slider>(window, "StrengthSlider").Value = 41;
            AvaloniaTestHelper.FlushDispatcher();

            // Assert
            await Assert.That(shown.IsVisible).IsTrue();
            await Assert.That(string.IsNullOrWhiteSpace(shown.Text)).IsFalse();
            await Assert.That(error.IsVisible).IsFalse();
        });
    }

    [Test]
    [Arguments("CustomOnInput", "1212:00 PM", "CustomOnErrorText")]
    [Arguments("CustomOffInput", "", "CustomOffErrorText")]
    [Arguments("FadeDurationInput", "5001", "FadeDurationErrorText")]
    [Arguments("FadeDurationInput", "", "FadeDurationErrorText")]
    [Arguments("FadeDurationInput", "99999999999999", "FadeDurationErrorText")]
    public async Task Save_InvalidInput_PreservesTextShowsInlineErrorFocusesItAndDoesNotSave(
        string inputName,
        string text,
        string errorName)
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var control = Find<UserControl>(window, inputName);
            var input = Input(control);
            input.Text = text;

            // Act
            Save(window);
            Save(window);

            // Assert
            await Assert.That(fixture.Runtime.Saved).IsNull();
            await Assert.That(input.Text).IsEqualTo(text);
            await Assert.That(await HasErrorAsync(control)).IsTrue();
            var error = Find<TextBlock>(window, errorName);
            await Assert.That(error.Text).Contains(ErrorMessage(control));
            await Assert.That(error.IsEffectivelyVisible).IsTrue();
            await Assert.That(Focused(window)).IsSameReferenceAs(input);
        });
    }

    [Test]
    public async Task Save_MultipleInvalidInputs_ReportsEveryFieldFocusesTheFirstThenSavesCorrections()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var on = Find<TimeUpDown>(window, "CustomOnInput");
            var off = Find<TimeUpDown>(window, "CustomOffInput");
            var duration = Find<NumericUpDown>(window, "FadeDurationInput");
            Input(on).Text = "invalid";
            Input(off).Text = "invalid";
            Input(duration).Text = "5001";

            // Act
            Save(window);
            var errors = new[] { await HasErrorAsync(on), await HasErrorAsync(off), await HasErrorAsync(duration) };
            var focused = Focused(window);
            Input(on).Text = "22:30";
            Input(off).Text = "06:15";
            Input(duration).Text = "5000";
            Save(window);

            // Assert
            await Assert.That(errors).All(static error => error);
            await Assert.That(focused).IsSameReferenceAs(Input(on));
            await Assert.That(fixture.Runtime.Saved).IsNotNull();
            await Assert.That(fixture.Runtime.Saved.CustomOn).IsEqualTo("22:30");
            await Assert.That(fixture.Runtime.Saved.CustomOff).IsEqualTo("06:15");
            await Assert.That(fixture.Runtime.Saved.FadeMs).IsEqualTo(5000);
        });
    }

    [Test]
    [Arguments("ManualModeRadio", (int)ScheduleMode.Manual)]
    [Arguments("SunsetModeRadio", (int)ScheduleMode.Sunset)]
    public async Task Save_InactiveCustomInputs_DoesNotBlockOnUnusedInvalidEdits(string radioName, int mode)
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var on = Find<TimeUpDown>(window, "CustomOnInput");
            Input(on).Text = "invalid";
            on.CommitEdit();
            Find<RadioButton>(window, radioName).IsChecked = true;
            var errorsShown = Find<StackPanel>(window, "ScheduleErrors").IsEffectivelyVisible;

            // Act
            Save(window);

            // Assert
            await Assert.That(errorsShown).IsFalse();
            await Assert.That(fixture.Runtime.Saved).IsNotNull();
            await Assert.That(fixture.Runtime.Saved.Mode).IsEqualTo((ScheduleMode)mode);
            await Assert.That(fixture.Runtime.Saved.CustomOn).IsEqualTo("21:00");
        });
    }

    [Test]
    public async Task Save_MatchingScheduleTimes_ShowsInlineErrorThatClearsWhenCorrected()
    {
        await WithWindow(async (window, fixture) =>
        {
            // Arrange
            var input = Input(Find<TimeUpDown>(window, "CustomOffInput"));
            input.Text = "21:00";

            // Act
            Save(window);
            var error = Find<TextBlock>(window, "ScheduleErrorText");
            var message = error.Text;
            var savedBeforeCorrection = fixture.Runtime.Saved;
            var focused = Focused(window);
            input.Text = "07:00";
            var correctedMessage = error.Text;
            Save(window);

            // Assert
            await Assert.That(savedBeforeCorrection).IsNull();
            await Assert.That(focused).IsSameReferenceAs(input);
            await Assert.That(message).Contains("different");
            await Assert.That(correctedMessage).IsEmpty();
            await Assert.That(fixture.Runtime.Saved).IsNotNull();
            await Assert.That(fixture.Runtime.Saved.CustomOff).IsEqualTo("07:00");
        });
    }

    [Test]
    public async Task Save_MatchingScheduleTimes_ExposesErrorOnFocusedEditorAndLiveRegionUntilCorrected()
    {
        await WithWindow(async (window, _) =>
        {
            // Arrange
            var input = Input(Find<TimeUpDown>(window, "CustomOffInput"));
            var error = Find<TextBlock>(window, "ScheduleErrorText");
            var liveRegionVisibleBeforeError = error.IsVisible;
            input.Text = "21:00";

            // Act
            Save(window);
            var peer = ControlAutomationPeer.CreatePeerForElement((Control)Focused(window)!);
            var helpWithError = peer.GetHelpText();
            var errorLiveSetting = ControlAutomationPeer.CreatePeerForElement(error).GetLiveSetting();
            input.Text = "07:00";
            var helpCorrected = ControlAutomationPeer.CreatePeerForElement(input).GetHelpText();

            // Assert
            await Assert.That(liveRegionVisibleBeforeError).IsTrue();
            await Assert.That(error.IsEffectivelyVisible).IsTrue();
            await Assert.That(Focused(window)).IsSameReferenceAs(input);
            await Assert.That(helpWithError).Contains("Set different turn-on and turn-off times");
            await Assert.That(errorLiveSetting).IsEqualTo(AutomationLiveSetting.Assertive);
            await Assert.That(helpCorrected).DoesNotContain("Set different");
            await Assert.That(helpCorrected).Contains("Turn-off time");
        });
    }

    [Test]
    [Arguments(3400, 67, 3400)]
    [Arguments(3400, 67.4, 3400)]
    [Arguments(3400, 66.5, 3464)]
    [Arguments(3400, 67.6, 3372)]
    [Arguments(6500, -1, 6500)]
    [Arguments(1900, 101, 1900)]
    public async Task BuildSettings_Strength_PreservesUnchangedTemperatureOrRoundsAndClamps(
        int original,
        double strength,
        int expected)
    {
        // Arrange
        var off = TimeSpan.FromHours(7);

        // Act
        var settings = MainWindow.BuildSettings(original, strength, 80, ScheduleMode.Manual, TimeSpan.Zero, off, 300);

        // Assert
        await Assert.That(settings.Temperature).IsEqualTo(expected);
    }

    [Test]
    [Arguments((int)ScheduleMode.Manual, 80.5, 80)]
    [Arguments((int)ScheduleMode.Custom, 81.5, 82)]
    [Arguments((int)ScheduleMode.Sunset, 99.6, 100)]
    public async Task BuildSettings_SaveValues_PreservesModeFadeAndPortableTimes(
        int mode,
        double brightness,
        int expectedBrightness)
    {
        // Arrange
        var customOn = new TimeSpan(21, 35, 0);
        var customOff = new TimeSpan(7, 5, 0);

        // Act
        var settings = MainWindow.BuildSettings(3400, 67, brightness, (ScheduleMode)mode, customOn, customOff, 1234);

        // Assert
        await Assert.That(settings.Brightness).IsEqualTo(expectedBrightness);
        await Assert.That(settings.Mode).IsEqualTo((ScheduleMode)mode);
        await Assert.That(settings.CustomOn).IsEqualTo("21:35");
        await Assert.That(settings.CustomOff).IsEqualTo("07:05");
        await Assert.That(settings.FadeMs).IsEqualTo(1234);
    }

    [Test]
    [Arguments(6500, 0)]
    [Arguments(3400, 67)]
    [Arguments(1900, 100)]
    public async Task TemperatureToStrength_KnownTemperature_ReturnsExpectedStrength(int temperature, int expected)
    {
        // Act
        var result = MainWindow.TemperatureToStrength(temperature);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(-1, 6500)]
    [Arguments(0, 6500)]
    [Arguments(1, 6454)]
    [Arguments(50, 4200)]
    [Arguments(99, 1946)]
    [Arguments(100, 1900)]
    [Arguments(101, 1900)]
    public async Task StrengthToTemperature_Strength_ClampsAndConvertsTemperature(int strength, int expected)
    {
        // Act
        var result = MainWindow.StrengthToTemperature(strength);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(21, 7, true)]
    [Arguments(0, 1, true)]
    [Arguments(7, 7, false)]
    public async Task IsCustomWindowValid_ScheduleTimes_DetectsZeroLengthWindow(int onHours, int offHours, bool expected)
    {
        // Act
        var result = MainWindow.IsCustomWindowValid(TimeSpan.FromHours(onHours), TimeSpan.FromHours(offHours));

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task IsCustomWindowValid_TimesWithinSameMinute_RejectsIdenticalPersistedTimes()
    {
        // Arrange
        var on = new TimeSpan(21, 0, 15);
        var off = new TimeSpan(21, 0, 45);

        // Act
        var result = MainWindow.IsCustomWindowValid(on, off);

        // Assert
        await Assert.That(result).IsFalse();
    }

    private static Task WithWindow(Func<MainWindow, AppControllerTests.ControllerFixture, Task> action)
    {
        return AvaloniaTestHelper.RunAsync(async () =>
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
            using var fixture = new AppControllerTests.ControllerFixture();
            var window = new MainWindow(fixture.Controller);
            var closed = WatchClosed(window);
            AvaloniaTestHelper.Show(window);
            try
            {
                await action(window, fixture);
            }
            finally
            {
                if (!closed())
                {
                    window.Close();
                }
            }
        });
    }

    private static Func<bool> WatchClosed(Window window)
    {
        var closed = false;
        window.Closed += (_, _) => closed = true;
        return () => closed;
    }

    private static T Find<T>(MainWindow window, string name)
        where T : Control
    {
        return window.FindControl<T>(name)!;
    }

    private static IInputElement? Focused(TopLevel window)
    {
        return window.FocusManager.GetFocusedElement();
    }

    private static Button CancelButton(MainWindow window)
    {
        return window.GetVisualDescendants().OfType<Button>().Single(static button => button.IsCancel);
    }

    private static void Save(MainWindow window)
    {
        Find<Button>(window, "SaveButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        AvaloniaTestHelper.FlushDispatcher();
    }
}
