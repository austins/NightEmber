using Avalonia.Controls;
using NightEmber.TrayIcon;
using TUnit.Assertions.Enums;

namespace NightEmber.Tests.Unit.TrayIcon;

internal sealed class TrayIconServiceTests
{
    [Test]
    public async Task Constructor_CreatesMenuWithAccessKeysAndInitialTooltip()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Act
            using var service = new TrayIconService(() => { }, () => { }, () => { });

            // Assert
            await Assert.That(service.NotifyIcon.ToolTipText).IsEqualTo("Night Ember");
            await Assert.That(service.NotifyIcon.Icon).IsNotNull();
            await Assert.That(service.NotifyIcon.Menu!.Items).Count().IsEqualTo(5);
            var headers = service.NotifyIcon.Menu.Items.Select(item => item is NativeMenuItemSeparator ? "-" : ((NativeMenuItem)item).Header);
            string?[] expected = ["_Turn on now", "-", "_Settings...", "-", "E_xit"];
            await Assert.That(headers).IsEquivalentTo(expected, CollectionOrdering.Matching);
        });
    }

    [Test]
    public async Task MenuItems_Clicked_InvokeTheMatchingActions()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var calls = new List<string>();
            using var service = new TrayIconService(
                () => calls.Add("toggle"),
                () => calls.Add("settings"),
                () => calls.Add("exit"));
            var items = service.NotifyIcon.Menu!.Items;

            // Act
#pragma warning disable CS0618 // Only the implementation assembly marks this unstable; NativeMenuItem has no stable way to raise Click.
            ((INativeMenuItemExporterEventsImplBridge)items[0]).RaiseClicked();
            ((INativeMenuItemExporterEventsImplBridge)items[2]).RaiseClicked();
            ((INativeMenuItemExporterEventsImplBridge)items[4]).RaiseClicked();
#pragma warning restore CS0618

            // Assert
            await Assert.That(calls).IsEquivalentTo(["toggle", "settings", "exit"], CollectionOrdering.Matching);
        });
    }

    [Test]
    [Arguments(true, "_Turn off now")]
    [Arguments(false, "_Turn on now")]
    public async Task Update_State_SwapsIconToggleCaptionAndTooltip(bool isOn, string caption)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            using var service = new TrayIconService(() => { }, () => { }, () => { });
            var initialIcon = service.NotifyIcon.Icon;

            // Act
            service.Update(true, "On");
            var onIcon = service.NotifyIcon.Icon;
            service.Update(isOn, "State");

            // Assert
            await Assert.That(onIcon).IsNotSameReferenceAs(initialIcon);
            await Assert.That(service.NotifyIcon.ToolTipText).IsEqualTo("State");
            await Assert.That(((NativeMenuItem)service.NotifyIcon.Menu!.Items[0]).Header).IsEqualTo(caption);
            await Assert.That(service.NotifyIcon.Icon == onIcon).IsEqualTo(isOn);
        });
    }

    [Test]
    public async Task Update_UnchangedState_KeepsTheCurrentIconAndTooltip()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            using var service = new TrayIconService(() => { }, () => { }, () => { });
            service.Update(true, "Same");
            var icon = service.NotifyIcon.Icon;

            // Act
            service.Update(true, "Same");

            // Assert
            await Assert.That(service.NotifyIcon.Icon).IsSameReferenceAs(icon);
            await Assert.That(service.NotifyIcon.ToolTipText).IsEqualTo("Same");
        });
    }

    [Test]
    public async Task Update_LongTooltip_IsTrimmedToTheShellLimit()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            using var service = new TrayIconService(() => { }, () => { }, () => { });

            // Act
            service.Update(true, new string('a', 200));

            // Assert
            await Assert.That(service.NotifyIcon.ToolTipText).Length().IsEqualTo(127);
        });
    }

    [Test]
    public async Task Dispose_RepeatedDisposal_IsIdempotentAndRejectsFurtherUpdates()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Arrange
            var service = new TrayIconService(() => { }, () => { }, () => { });

            // Act
            service.Dispose();

            // Assert
            await Assert.That(service.Dispose).ThrowsNothing();
            await Assert.That(() => service.Update(true, "After")).ThrowsExactly<ObjectDisposedException>();
        });
    }

    [Test]
    [Arguments("")]
    [Arguments("Night Ember off")]
    public async Task TrimTooltip_ShortText_ReturnsOriginalText(string tooltip)
    {
        // Act
        var result = TrayIconService.TrimTooltip(tooltip);

        // Assert
        await Assert.That(result).IsEqualTo(tooltip);
    }

    [Test]
    public async Task TrimTooltip_LongText_TrimsToShellLimit()
    {
        // Arrange
        var tooltip = new string('a', 200);

        // Act
        var result = TrayIconService.TrimTooltip(tooltip);

        // Assert
        await Assert.That(result).Length().IsEqualTo(127);
    }

    [Test]
    public async Task TrimTooltip_SurrogatePairAtLimit_DoesNotSplitThePair()
    {
        // Arrange
        var tooltip = new string('a', 126) + "\U0001F319" + new string('b', 20);

        // Act
        var result = TrayIconService.TrimTooltip(tooltip);

        // Assert
        await Assert.That(result).Length().IsEqualTo(126);
        await Assert.That(char.IsSurrogate(result[^1])).IsFalse();
    }

    [Test]
    public async Task TrimTooltip_SurrogatePairFitsAtLimit_KeepsThePair()
    {
        // Arrange
        var tooltip = new string('a', 125) + "\U0001F319" + "extra";

        // Act
        var result = TrayIconService.TrimTooltip(tooltip);

        // Assert
        await Assert.That(result).IsEqualTo(new string('a', 125) + "\U0001F319");
    }
}
