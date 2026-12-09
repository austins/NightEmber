using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NightEmber.Controls;
using static NightEmber.Tests.Unit.Controls.SpinnerTestHelper;
using NumericUpDown = NightEmber.Controls.NumericUpDown;

namespace NightEmber.Tests.Unit.Controls;

internal sealed class SpinnerThemeTests
{
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ThemeVariant_Changed_UpdatesSpinnerBrushesWithoutChangingItsSize(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            UserControl control = timeInput ? new TimeUpDown() : new NumericUpDown();
            var window = AvaloniaTestHelper.ShowInWindow(control);
            var results = new List<(IBrush? Foreground, double Height)>();

            // Act
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                window.UpdateLayout();
                results.Add((Input(control).Foreground, control.Bounds.Height));

                // Assert
                await Assert.That(SolidColor(Spinner(control).Background)).IsEqualTo(await ResourceColorAsync(window, "TextControlBackground", variant));
                await Assert.That(BorderElement(control).BorderBrush).IsSameReferenceAs(await ResourceValueAsync(window, "TextControlBorderBrush", variant));
                await Assert.That(SolidColor(Input(control).Foreground)).IsEqualTo(await ResourceColorAsync(window, "TextControlForeground", variant));
            }

            await Assert.That(results[0].Height).IsEqualTo(results[1].Height);
            await Assert.That(SolidColor(results[0].Foreground)).IsNotEqualTo(SolidColor(results[1].Foreground));
            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task IsEnabled_DisabledSpinner_UsesDisabledThemeBrush(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            UserControl control = timeInput ? new TimeUpDown() : new NumericUpDown();
            var window = AvaloniaTestHelper.ShowInWindow(control);

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                control.IsEnabled = true;
                window.UpdateLayout();
                var enabled = Input(control).Foreground;

                // Act
                control.IsEnabled = false;
                window.UpdateLayout();

                // Assert
                await Assert.That(SolidColor(Input(control).Foreground)).IsEqualTo(await ResourceColorAsync(window, "TextControlForegroundDisabled", variant));
                await Assert.That(Input(control).Foreground).IsNotSameReferenceAs(enabled);
            }

            window.Close();
        });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task InvalidEdit_ThemeOutline_UsesErrorBrushWithoutMovingContent(bool timeInput)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            UserControl control = timeInput ? new TimeUpDown() : new NumericUpDown();
            var window = AvaloniaTestHelper.ShowInWindow(control);
            var errorColors = new List<Color>();

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                Input(control).Text = "valid-looking text is not required";
                window.UpdateLayout();
                var before = (Spinner(control).Bounds, Input(control).Bounds);

                // Act
                Input(control).Text = "invalid";
                Commit(control);
                window.UpdateLayout();
                var errorBrush = BorderElement(control).BorderBrush;
                var after = (Spinner(control).Bounds, Input(control).Bounds);
                control.IsEnabled = false;
                window.UpdateLayout();
                var disabledBrush = BorderElement(control).BorderBrush;
                control.IsEnabled = true;

                // Assert
                var errorColor = await ResourceColorAsync(window, "SystemFillColorCritical", variant);
                await Assert.That(SolidColor(errorBrush)).IsEqualTo(errorColor);
                await Assert.That(SolidColor(disabledBrush)).IsEqualTo(errorColor);
                await Assert.That(after).IsEqualTo(before);
                await Assert.That(await HasErrorAsync(control)).IsTrue();
                errorColors.Add(SolidColor(errorBrush));

                control.Focus();
                Input(control).Focus();
                window.UpdateLayout();
                await Assert.That(SolidColor(BorderElement(control).BorderBrush)).IsEqualTo(errorColor);
                AvaloniaTestHelper.PressKey(window, Key.Escape);
                window.UpdateLayout();
                await Assert.That(await HasErrorAsync(control)).IsFalse();
                await Assert.That(BorderElement(control).BorderBrush).IsSameReferenceAs(await ResourceValueAsync(window, "TextControlBorderBrushFocused", variant));
            }

            await Assert.That(errorColors[0]).IsNotEqualTo(errorColors[1]);
            window.Close();
        });
    }

    /// <summary>
    /// Gets the border the spinner theme draws. Its states set the brush on this part rather than on the spinner.
    /// </summary>
    /// <param name="control">The shown control.</param>
    /// <returns>The border.</returns>
    private static Border BorderElement(UserControl control)
    {
        return Spinner(control).GetVisualDescendants().OfType<Border>().Single(static border => border.Name == "BorderElement");
    }

    private static async Task<object> ResourceValueAsync(Control scope, string key, ThemeVariant variant)
    {
        await Assert.That(scope.TryFindResource(key, variant, out var resource)).IsTrue().Because($"{key} should resolve for {variant}");
        return resource!;
    }

    private static async Task<Color> ResourceColorAsync(Control scope, string key, ThemeVariant variant)
    {
        var resource = await ResourceValueAsync(scope, key, variant);
        return resource is ISolidColorBrush brush ? brush.Color : (Color)resource;
    }

    private static Color SolidColor(IBrush? brush)
    {
        return ((ISolidColorBrush)brush!).Color;
    }
}
