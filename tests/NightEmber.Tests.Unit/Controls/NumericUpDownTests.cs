using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Globalization;
using static NightEmber.Tests.Unit.Controls.SpinnerTestHelper;
using NumericUpDown = NightEmber.Controls.NumericUpDown;

namespace NightEmber.Tests.Unit.Controls;

internal sealed class NumericUpDownTests
{
    [Test]
    [Arguments(-1, 10)]
    [Arguments(10, 10)]
    [Arguments(50, 50)]
    [Arguments(101, 100)]
    public async Task NumericValue_OutsideRange_IsCoerced(int value, int expected)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown
            {
                Minimum = 10,
                Maximum = 100,
            };

            // Act
            control.NumericValue = value;

            // Assert
            await Assert.That(control.NumericValue).IsEqualTo(expected);
            await Assert.That(Input(control).Text).IsEqualTo(expected.ToString(CultureInfo.CurrentCulture));
        });
    }

    [Test]
    public async Task RangeChanges_ExistingValue_RecoercesAndRefreshesText()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown { NumericValue = 50 };

            // Act
            control.Maximum = 40;
            var afterMaximum = (control.NumericValue, Input(control).Text);
            control.Maximum = 100;
            control.Minimum = 60;

            // Assert
            await Assert.That(afterMaximum).IsEqualTo((40, "40"));
            await Assert.That(control.NumericValue).IsEqualTo(60);
            await Assert.That(Input(control).Text).IsEqualTo("60");
        });
    }

    [Test]
    [Arguments(0, 1)]
    [Arguments(-5, 1)]
    [Arguments(25, 25)]
    public async Task Increment_InvalidValue_IsCoercedToPositive(int increment, int expected)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown();

            // Act
            control.Increment = increment;

            // Assert
            await Assert.That(control.Increment).IsEqualTo(expected);
        });
    }

    [Test]
    [Arguments("0", 0, true)]
    [Arguments("35", 35, true)]
    [Arguments("100", 100, true)]
    [Arguments("150", 25, false)]
    [Arguments("", 25, false)]
    [Arguments("invalid", 25, false)]
    [Arguments("12.5", 25, false)]
    [Arguments("-10", 25, false)]
    [Arguments("2147483648", 25, false)]
    public async Task CommitEdit_ValidOrInvalidText_CommitsOrPreservesInvalidEdit(string text, int expected, bool valid)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var control = new NumericUpDown { NumericValue = 25 };
            Input(control).Text = text;

            // Act
            var committed = control.CommitEdit();

            // Assert
            await Assert.That(committed).IsEqualTo(valid);
            await Assert.That(control.NumericValue).IsEqualTo(expected);
            await Assert.That(Input(control).Text).IsEqualTo(text);
            await Assert.That(await HasErrorAsync(control)).IsEqualTo(!valid);
        });
    }

    [Test]
    [Arguments(Key.Up, 95, 100)]
    [Arguments(Key.Down, 5, 0)]
    [Arguments(Key.Up, 40, 50)]
    [Arguments(Key.Down, 40, 30)]
    public async Task ArrowKeys_ValueNearBoundary_AdjustsAndClamps(Key key, int initial, int expected)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown
            {
                NumericValue = initial,
                Increment = 10,
            };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);

            // Act
            var handled = AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(handled).IsTrue();
            await Assert.That(control.NumericValue).IsEqualTo(expected);
            await Assert.That(Input(control).SelectedText).IsEqualTo(Input(control).Text);
            window.Close();
        });
    }

    [Test]
    [Arguments(Key.Enter, 42)]
    [Arguments(Key.Escape, 25)]
    public async Task EditKeys_PendingText_CommitsOrCancels(Key key, int expected)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown { NumericValue = 25 };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            Input(control).Text = "42";

            // Act
            var handled = AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(handled).IsTrue();
            await Assert.That(control.NumericValue).IsEqualTo(expected);
            await Assert.That(Input(control).Text).IsEqualTo(expected.ToString(CultureInfo.CurrentCulture));
            window.Close();
        });
    }

    [Test]
    [Arguments(true, 45)]
    [Arguments(false, 35)]
    public async Task SpinnerButtons_PendingEdit_CommitsBeforeAdjusting(bool increase, int expected)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown
            {
                NumericValue = 25,
                Increment = 5,
            };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Input(control).Text = "40";

            // Act
            ArrowButton(control, increase).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            // Assert
            await Assert.That(control.NumericValue).IsEqualTo(expected);
            window.Close();
        });
    }

    [Test]
    public async Task CommitEdit_TwoWayBoundValue_PreservesBindingAndUpdatesSource()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var source = new NumericUpDown { NumericValue = 25 };
            var control = new NumericUpDown();
            control.Bind(
                NumericUpDown.NumericValueProperty,
                new Binding(nameof(NumericUpDown.NumericValue))
                {
                    Source = source,
                    Mode = BindingMode.TwoWay,
                });
            Input(control).Text = "42";

            // Act
            control.CommitEdit();
            var sourceAfterCommit = source.NumericValue;
            source.NumericValue = 60;

            // Assert
            await Assert.That(sourceAfterCommit).IsEqualTo(42);
            await Assert.That(control.NumericValue).IsEqualTo(60);
            await Assert.That(Input(control).Text).IsEqualTo("60");
        });
    }

    [Test]
    public async Task LostFocus_PendingEdit_CommitsValue()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown { NumericValue = 25 };
            var window = ShowWithNeighbor(control, out var other);
            Focus(control);
            Input(control).Text = "42";

            // Act
            other.Focus();

            // Assert
            await Assert.That(control.NumericValue).IsEqualTo(42);
            window.Close();
        });
    }

    [Test]
    [Arguments("42")]
    [Arguments("-42")]
    [Arguments("4 2")]
    [Arguments("12.5")]
    [Arguments("abc")]
    [Arguments("-")]
    [Arguments(".")]
    public async Task Typing_Text_IsNotFilteredAndLeavesValidationToCommit(string text)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown { NumericValue = 25 };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            Input(control).SelectAll();

            // Act
            window.KeyTextInput(text);

            // Assert
            await Assert.That(Input(control).Text).IsEqualTo(text);
            await Assert.That(await HasErrorAsync(control)).IsFalse();
            await Assert.That(control.NumericValue).IsEqualTo(25);
            window.Close();
        });
    }

    [Test]
    public async Task MouseWheel_WithoutKeyboardFocus_DoesNotChangeValueOrConsumeScroll()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown { NumericValue = 25 };
            var window = ShowWithNeighbor(control, out var other);
            other.Focus();

            // Act
            var handled = WheelOver(window, control);

            // Assert
            await Assert.That(control.NumericValue).IsEqualTo(25);
            await Assert.That(handled).IsFalse();
            window.Close();
        });
    }

    [Test]
    public async Task MouseWheel_WithKeyboardFocus_AdjustsByTheIncrement()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = new NumericUpDown
            {
                NumericValue = 25,
                Increment = 5,
            };
            var window = ShowWithNeighbor(control, out _);
            Focus(control);

            // Act
            WheelOver(window, control);

            // Assert
            await Assert.That(control.NumericValue).IsEqualTo(30);
            window.Close();
        });
    }
}
