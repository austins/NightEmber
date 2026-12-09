using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using NightEmber.Controls;
using System.Globalization;
using static NightEmber.Tests.Unit.Controls.SpinnerTestHelper;

namespace NightEmber.Tests.Unit.Controls;

internal sealed class TimeUpDownTests
{
    [Test]
    [Arguments(-1, 1439)]
    [Arguments(0, 0)]
    [Arguments(1440, 0)]
    [Arguments(1505, 65)]
    [Arguments(-1441, 1439)]
    public async Task TimeValue_OutsideDay_WrapsIntoTimeOfDay(int minutes, int expectedMinutes)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new TimeUpDown();

            // Act
            control.TimeValue = TimeSpan.FromMinutes(minutes);

            // Assert
            await Assert.That(control.TimeValue).IsEqualTo(TimeSpan.FromMinutes(expectedMinutes));
        });
    }

    [Test]
    [Arguments(-1, 1)]
    [Arguments(0, 1)]
    [Arguments(5, 5)]
    [Arguments(60, 59)]
    public async Task MinuteIncrement_OutOfRange_IsClamped(int increment, int expected)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new TimeUpDown();

            // Act
            control.MinuteIncrement = increment;

            // Assert
            await Assert.That(control.MinuteIncrement).IsEqualTo(expected);
        });
    }

    [Test]
    [Arguments("en-US", "h:mm tt", "9:45 PM", 21, 45)]
    [Arguments("en-GB", "HH:mm", "21:45", 21, 45)]
    [Arguments("de-DE", "HH:mm", "07:05", 7, 5)]
    [Arguments("en-US", "h:mm tt", "12:00 AM", 0, 0)]
    [Arguments("en-US", "h:mm tt", "12:00 PM", 12, 0)]
    [Arguments("en-US", "h:mm t", "7:05 P", 19, 5)]
    [Arguments("en-US", "tt h:mm", "PM 7:05", 19, 5)]
    public async Task CommitEdit_CultureSpecificTime_UsesCurrentCulture(
        string cultureName,
        string pattern,
        string text,
        int hour,
        int minute)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture(cultureName, pattern);
            var control = new TimeUpDown();
            Input(control).Text = text;

            // Act
            var committed = control.CommitEdit();

            // Assert
            await Assert.That(committed).IsTrue();
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(hour, minute, 0));
            await Assert.That(Input(control).Text).IsEqualTo(text);
        });
    }

    [Test]
    [Arguments("")]
    [Arguments("not a time")]
    [Arguments("25:99")]
    [Arguments("1212:00 PM")]
    [Arguments("01/01/2026")]
    [Arguments("01/01/0001")]
    [Arguments("01/01/0001 09:00")]
    public async Task CommitEdit_InvalidText_PreservesEditAndPreviousValue(string text)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            Input(control).Text = text;

            // Act
            var committed = control.CommitEdit();

            // Assert
            await Assert.That(committed).IsFalse();
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(7, 5, 0));
            await Assert.That(Input(control).Text).IsEqualTo(text);
            await Assert.That(await HasErrorAsync(control)).IsTrue();
            await Assert.That(control.ErrorMessage).Contains("21:00");
        });
    }

    [Test]
    [Arguments(Key.Up, 23, 0)]
    [Arguments(Key.Down, 0, 23)]
    public async Task HourAdjustment_DayBoundary_WrapsAtMidnight(Key key, int initialHour, int expectedHour)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown { TimeValue = new TimeSpan(initialHour, 15, 0) };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);

            // Act
            var handled = AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(handled).IsTrue();
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(expectedHour, 15, 0));
            await Assert.That(Input(control).SelectedText).IsEqualTo(expectedHour.ToString("D2", CultureInfo.InvariantCulture));
            window.Close();
        });
    }

    [Test]
    [Arguments(Key.Up, 23, 58, 0, 3)]
    [Arguments(Key.Down, 0, 2, 23, 57)]
    public async Task MinuteAdjustment_DayBoundary_UsesIncrementAndWraps(
        Key key,
        int hour,
        int minute,
        int expectedHour,
        int expectedMinute)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown
            {
                TimeValue = new TimeSpan(hour, minute, 0),
                MinuteIncrement = 5,
            };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            AvaloniaTestHelper.PressKey(window, Key.Right);

            // Act
            AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(expectedHour, expectedMinute, 0));
            await Assert.That(Input(control).SelectedText).IsEqualTo(expectedMinute.ToString("D2", CultureInfo.InvariantCulture));
            window.Close();
        });
    }

    [Test]
    [Arguments("h:mm tt", 7, "PM")]
    [Arguments("tt h:mm", 0, "PM")]
    [Arguments("h:mm t", 5, "P")]
    public async Task PeriodAdjustment_CustomPatterns_SupportsPrefixSuffixAndAbbreviation(
        string pattern,
        int caretIndex,
        string expectedSelection)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-US", pattern);
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            input.CaretIndex = caretIndex;
            window.MouseUp(Center(input, window), MouseButton.Left);

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Up);

            // Assert
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(19, 5, 0));
            await Assert.That(input.SelectedText).IsEqualTo(expectedSelection);
            window.Close();
        });
    }

    [Test]
    public async Task SegmentNavigation_FormattedTime_SelectsAndWrapsSegments()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-US", "h:mm tt");
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);

            // Act
            var initial = input.SelectedText;
            AvaloniaTestHelper.PressKey(window, Key.Right);
            var minute = input.SelectedText;
            AvaloniaTestHelper.PressKey(window, Key.Right);
            var period = input.SelectedText;
            AvaloniaTestHelper.PressKey(window, Key.Right);
            var wrappedHour = input.SelectedText;
            AvaloniaTestHelper.PressKey(window, Key.Left);

            // Assert
            await Assert.That(initial).IsEqualTo("7");
            await Assert.That(minute).IsEqualTo("05");
            await Assert.That(period).IsEqualTo("AM");
            await Assert.That(wrappedHour).IsEqualTo("7");
            await Assert.That(input.SelectedText).IsEqualTo("AM");
            window.Close();
        });
    }

    [Test]
    [Arguments(true, 8)]
    [Arguments(false, 6)]
    public async Task SpinnerButtons_HourSelected_AdjustsHour(bool increase, int expectedHour)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var window = AvaloniaTestHelper.ShowInWindow(control);

            // Act
            ArrowButton(control, increase).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            // Assert
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(expectedHour, 5, 0));
            window.Close();
        });
    }

    [Test]
    [Arguments(Key.Enter, 21)]
    [Arguments(Key.Escape, 7)]
    public async Task EditKeys_PendingText_CommitsOrCancels(Key key, int expectedHour)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            Input(control).Text = "21:05";

            // Act
            var handled = AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(handled).IsTrue();
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(expectedHour, 5, 0));
            await Assert.That(Input(control).Text).IsEqualTo($"{expectedHour:D2}:05");
            window.Close();
        });
    }

    [Test]
    public async Task TypingMode_TypedText_KeepsCaretNavigationUntilCommitted()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            input.SelectAll();
            window.KeyTextInput("21:30");

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Left);
            var caretAfterLeft = input.CaretIndex;
            var textAfterLeft = input.Text;
            AvaloniaTestHelper.PressKey(window, Key.Enter);
            var selectionAfterCommit = input.SelectedText;
            AvaloniaTestHelper.PressKey(window, Key.Right);

            // Assert
            await Assert.That(caretAfterLeft).IsEqualTo(4);
            await Assert.That(textAfterLeft).IsEqualTo("21:30");
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(21, 30, 0));
            await Assert.That(selectionAfterCommit).IsEqualTo("21");
            await Assert.That(input.SelectedText).IsEqualTo("30");
            window.Close();
        });
    }

    [Test]
    public async Task CommitEdit_TwoWayBoundValue_PreservesBindingAndUpdatesSource()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var source = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var control = new TimeUpDown();
            control.Bind(
                TimeUpDown.TimeValueProperty,
                new Binding(nameof(TimeUpDown.TimeValue))
                {
                    Source = source,
                    Mode = BindingMode.TwoWay,
                });
            Input(control).Text = "21:45";

            // Act
            var committed = control.CommitEdit();
            var sourceAfterCommit = source.TimeValue;
            source.TimeValue = new TimeSpan(6, 0, 0);

            // Assert
            await Assert.That(committed).IsTrue();
            await Assert.That(sourceAfterCommit).IsEqualTo(new TimeSpan(21, 45, 0));
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(6, 0, 0));
            await Assert.That(Input(control).Text).IsEqualTo("06:00");
        });
    }

    [Test]
    public async Task LostFocus_PendingEdit_CommitsValue()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            SetCulture("en-GB", "HH:mm");
            var control = new TimeUpDown();
            var window = ShowWithNeighbor(control, out var other);
            Focus(control);
            Input(control).Text = "21:45";

            // Act
            other.Focus();

            // Assert
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(21, 45, 0));
            window.Close();
        });
    }

    [Test]
    public async Task MouseWheel_WithoutKeyboardFocus_DoesNotChangeValueOrConsumeScroll()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new TimeUpDown { TimeValue = new TimeSpan(7, 5, 0) };
            var window = ShowWithNeighbor(control, out var other);
            other.Focus();

            // Act
            var handled = WheelOver(window, control);

            // Assert
            await Assert.That(control.TimeValue).IsEqualTo(new TimeSpan(7, 5, 0));
            await Assert.That(handled).IsFalse();
            window.Close();
        });
    }

    private static void SetCulture(string name, string shortTimePattern)
    {
        var culture = new CultureInfo(name);
        culture.DateTimeFormat.ShortTimePattern = shortTimePattern;
        CultureInfo.CurrentCulture = culture;
    }
}
