using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using NightEmber.Controls;
using System.Globalization;
using static NightEmber.Tests.Unit.Controls.SpinnerTestHelper;
using NumericUpDown = NightEmber.Controls.NumericUpDown;

namespace NightEmber.Tests.Unit.Controls;

internal sealed class SpinnerValidationTests
{
    [Test]
    [Arguments(false, Key.Up, KeyModifiers.Control)]
    [Arguments(false, Key.Down, KeyModifiers.Shift)]
    [Arguments(false, Key.Enter, KeyModifiers.Alt)]
    [Arguments(true, Key.Up, KeyModifiers.Control)]
    [Arguments(true, Key.Down, KeyModifiers.Shift)]
    [Arguments(true, Key.Enter, KeyModifiers.Alt)]
    public async Task ModifiedKey_InvalidEdit_KeepsTextEditingBehaviorWithoutValidating(
        bool timeInput,
        Key key,
        KeyModifiers modifiers)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            input.Text = "invalid";

            // Act
            AvaloniaTestHelper.PressKey(window, key, modifiers);

            // Assert
            await Assert.That(input.Text).IsEqualTo("invalid");
            await Assert.That(await HasErrorAsync(control)).IsFalse();
            await AssertPreviousValueAsync(control);
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LostFocus_InvalidEdit_PreservesTextAndExposesAccessibleError(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var window = ShowWithNeighbor(control, out var other);
            Focus(control);
            var input = Input(control);
            input.Text = "invalid";
            var errorBeforeCommit = await HasErrorAsync(control);

            // Act
            other.Focus();

            // Assert
            await Assert.That(errorBeforeCommit).IsFalse();
            await Assert.That(input.Text).IsEqualTo("invalid");
            await Assert.That(other.IsFocused).IsTrue();
            await Assert.That(input.IsFocused).IsFalse();
            await Assert.That(await HasErrorAsync(control)).IsTrue();
            await Assert.That(AutomationProperties.GetItemStatus(input)).IsEqualTo(ErrorMessage(control));
            await Assert.That(string.IsNullOrWhiteSpace(AutomationProperties.GetItemStatus(input))).IsFalse();
            await AssertPreviousValueAsync(control);
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Correction_AfterValidation_UpdatesErrorWithoutDiscardingText(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var input = Input(control);
            input.Text = "invalid";
            Commit(control);

            // Act
            input.Text = timeInput ? "09:45" : "5000";
            var corrected = await HasErrorAsync(control);
            input.Text = timeInput ? "99:45" : "5001";
            var invalidAgain = await HasErrorAsync(control);
            input.Text = timeInput ? "09:45" : "5000";
            var committed = Commit(control);

            // Assert
            await Assert.That(corrected).IsFalse();
            await Assert.That(invalidAgain).IsTrue();
            await Assert.That(committed).IsTrue();
            await Assert.That(await HasErrorAsync(control)).IsFalse();
            await Assert.That(ErrorMessage(control)).IsEmpty();
            await Assert.That(input.Text).IsEqualTo(timeInput ? "09:45" : "5000");
        });
    }

    [Test]
    [Arguments(false, Key.Enter)]
    [Arguments(false, Key.Up)]
    [Arguments(false, Key.Down)]
    [Arguments(true, Key.Enter)]
    [Arguments(true, Key.Up)]
    [Arguments(true, Key.Down)]
    public async Task AdjustmentOrCommit_InvalidEdit_DoesNotSilentlyReplaceIt(bool timeInput, Key key)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            input.Text = "invalid";

            // Act
            var handled = AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(handled).IsTrue();
            await Assert.That(input.Text).IsEqualTo("invalid");
            await Assert.That(await HasErrorAsync(control)).IsTrue();
            await AssertPreviousValueAsync(control);
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Escape_InvalidEdit_RestoresValueAndClearsError(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            input.Text = "invalid";
            Commit(control);

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Escape);

            // Assert
            await Assert.That(input.Text).IsEqualTo(timeInput ? "21:00" : "300");
            await Assert.That(await HasErrorAsync(control)).IsFalse();
            await Assert.That(AutomationProperties.GetItemStatus(input)).IsEqualTo(timeInput ? "Hour selected" : null);
            await AssertPreviousValueAsync(control);
            window.Close();
        });
    }

    [Test]
    [Arguments(Key.Left, 4)]
    [Arguments(Key.Right, 6)]
    public async Task HorizontalArrows_PendingTimeEdit_AllowNormalCaretNavigation(Key key, int expectedCaret)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(true);
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            input.Text = "1212:00 PM";
            input.CaretIndex = 5;

            // Act
            AvaloniaTestHelper.PressKey(window, key);

            // Assert
            await Assert.That(input.Text).IsEqualTo("1212:00 PM");
            await Assert.That(input.CaretIndex).IsEqualTo(expectedCaret);
            await Assert.That(input.SelectedText).IsEmpty();
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task InvalidEdit_Outline_ShowsOneErrorMessageOwnedByTheWindow(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Input(control).Text = "invalid";
            var heightBefore = control.Bounds.Height;

            // Act
            Commit(control);
            window.UpdateLayout();

            // Assert
            await Assert.That(await HasErrorAsync(control)).IsTrue();
            await Assert.That(control.Bounds.Height).IsEqualTo(heightBefore);
            var inlineMessages = Spinner(control)
                .GetVisualDescendants()
                .OfType<TextBlock>()
                .Where(static text => text.IsVisible && !string.IsNullOrEmpty(text.Text));
            await Assert.That(inlineMessages).IsEmpty()
                .Because("the settings window shows the message, so the control only draws the outline");
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ArrowClick_InvalidEdit_KeepsEditorFocusSoEscapeRevertsInsteadOfCancelling(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var control = CreateInput(timeInput);
            var cancelled = false;
            var cancel = new Button { Content = "Cancel", IsCancel = true };
            cancel.Click += (_, _) => cancelled = true;
            var panel = new StackPanel();
            panel.Children.Add(control);
            panel.Children.Add(cancel);
            var window = AvaloniaTestHelper.ShowInWindow(panel);
            Focus(control);
            var input = Input(control);
            input.Text = "invalid";
            var arrow = ArrowButton(control, true);

            // Act
            window.MouseDown(Center(arrow, window), MouseButton.Left);
            window.MouseUp(Center(arrow, window), MouseButton.Left);
            AvaloniaTestHelper.PressKey(window, Key.Escape);

            // Assert
            await Assert.That(input.Text).IsEqualTo(timeInput ? "21:00" : "300");
            await Assert.That(await HasErrorAsync(control)).IsFalse();
            await Assert.That(cancelled).IsFalse();
            window.Close();
        });
    }

    private static UserControl CreateInput(bool timeInput)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
        return timeInput
            ? new TimeUpDown { TimeValue = TimeSpan.FromHours(21) }
            : new NumericUpDown
            {
                Maximum = 5000,
                NumericValue = 300,
            };
    }

    private static async Task AssertPreviousValueAsync(UserControl control)
    {
        if (control is TimeUpDown time)
        {
            await Assert.That(time.TimeValue).IsEqualTo(TimeSpan.FromHours(21));
        }
        else
        {
            await Assert.That(((NumericUpDown)control).NumericValue).IsEqualTo(300);
        }
    }
}
