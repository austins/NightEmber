using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using NightEmber.Controls;
using System.Globalization;
using TUnit.Assertions.Enums;
using static NightEmber.Tests.Unit.Controls.SpinnerTestHelper;
using NumericUpDown = NightEmber.Controls.NumericUpDown;

namespace NightEmber.Tests.Unit.Controls;

internal sealed class SpinnerAccessibilityTests
{
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Input_ArrowButtons_ExposeIncreaseAndDecreaseNames(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            UserControl control = timeInput ? new TimeUpDown() : new NumericUpDown();
            var window = AvaloniaTestHelper.ShowInWindow(control);

            // Act
            var names = (from increase in (bool[])[true, false]
                select ControlAutomationPeer.CreatePeerForElement(ArrowButton(control, increase)).GetName()).ToArray();

            // Assert
            await Assert.That(names).IsEquivalentTo(["Increase", "Decrease"], CollectionOrdering.Matching);
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Input_AccessibilityProperties_ExposeLabelHelpShortcutAndValue(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            UserControl control = timeInput ? new TimeUpDown() : new NumericUpDown();
            var label = new Label
            {
                Content = "Test _input",
                Target = control,
            };
            AutomationProperties.SetLabeledBy(control, label);
            AutomationProperties.SetHelpText(control, "Use Up and Down to adjust.");
            AutomationProperties.SetAcceleratorKey(control, "Alt+I");
            var input = Input(control);
            var host = new StackPanel();
            host.Children.Add(label);
            host.Children.Add(control);
            var window = AvaloniaTestHelper.ShowInWindow(host);

            // Act
            var peer = ControlAutomationPeer.CreatePeerForElement(input);
            var value = peer.GetProvider<IValueProvider>()!;

            // Assert
            await Assert.That(AutomationProperties.GetLabeledBy(input)).IsSameReferenceAs(label);
            await Assert.That(peer.GetName()).IsEqualTo("Test input");
            await Assert.That(peer.GetHelpText()).IsEqualTo("Use Up and Down to adjust.");
            await Assert.That(peer.GetAcceleratorKey()).IsEqualTo("Alt+I");
            await Assert.That(value.Value).IsEqualTo(input.Text);
            await Assert.That(value.IsReadOnly).IsFalse();
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Input_TabNavigation_ExposesOnlyTheEditableTextBox(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            UserControl control = timeInput ? new TimeUpDown() : new NumericUpDown();
            var window = ShowWithNeighbor(control, out var other);
            Focus(control);
            var arrows = new[] { ArrowButton(control, true), ArrowButton(control, false) };

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Tab);
            var afterTab = window.FocusManager.GetFocusedElement();
            AvaloniaTestHelper.PressKey(window, Key.Tab, KeyModifiers.Shift);
            var afterShiftTab = window.FocusManager.GetFocusedElement();

            // Assert
            await Assert.That(control.IsTabStop).IsFalse();
            await Assert.That(Input(control).IsTabStop).IsTrue();
            await Assert.That(arrows).All(static arrow => !arrow.IsTabStop);
            await Assert.That(afterTab).IsSameReferenceAs(other);
            await Assert.That(afterShiftTab).IsSameReferenceAs(Input(control));
            window.Close();
        });
    }

    [Test]
    [Arguments("h:mm tt", "Hour selected", "Minute selected", "AM/PM selected")]
    [Arguments("HH:mm", "Hour selected", "Minute selected", "Hour selected")]
    public async Task SelectedSegment_KeyboardNavigation_UpdatesAutomationStatus(
        string pattern,
        string initial,
        string next,
        string last)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
            culture.DateTimeFormat.ShortTimePattern = pattern;
            CultureInfo.CurrentCulture = culture;
            var control = new TimeUpDown { TimeValue = TimeSpan.FromHours(21) };
            var window = AvaloniaTestHelper.ShowInWindow(control);
            Focus(control);
            var input = Input(control);
            var peer = ControlAutomationPeer.CreatePeerForElement(input);
            var statuses = new List<string?> { peer.GetItemStatus() };

            // Act
            AvaloniaTestHelper.PressKey(window, Key.Right);
            statuses.Add(peer.GetItemStatus());
            AvaloniaTestHelper.PressKey(window, Key.Right);
            statuses.Add(peer.GetItemStatus());

            // Assert
            string?[] expected = [initial, next, last];
            await Assert.That(statuses).IsEquivalentTo(expected, CollectionOrdering.Matching);
            window.Close();
        });
    }
}
