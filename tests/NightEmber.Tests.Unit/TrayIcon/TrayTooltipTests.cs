using NightEmber.Core.Models;
using NightEmber.TrayIcon;
using System.Globalization;

namespace NightEmber.Tests.Unit.TrayIcon;

internal sealed class TrayTooltipTests
{
    private static readonly DateTime NextChange = new(2026, 9, 5, 7, 0, 0, DateTimeKind.Local);

    [Test]
    [Arguments(true, (int)ScheduleMode.Sunset, true, "Night Ember on - 3400K\nSun schedule: off 07:00")]
    [Arguments(false, (int)ScheduleMode.Sunset, true, "Night Ember off\nSun schedule: on 07:00")]
    [Arguments(true, (int)ScheduleMode.Sunset, false, "Night Ember on - 3400K\nSunset to sunrise")]
    [Arguments(true, (int)ScheduleMode.Custom, true, "Night Ember on - 3400K\nSet hours: off 07:00")]
    [Arguments(false, (int)ScheduleMode.Custom, false, "Night Ember off\nSet hours")]
    [Arguments(false, (int)ScheduleMode.Manual, false, "Night Ember off\nManual only")]
    public async Task Format_Schedule_DescribesStateAndNextChange(
        bool isOn,
        int mode,
        bool hasNextChange,
        string expected)
    {
        // Act
        var result = TrayTooltip.Format(
            isOn,
            3400,
            false,
            (ScheduleMode)mode,
            hasNextChange ? NextChange : null,
            CultureInfo.InvariantCulture);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, "Night Ember on - 3400K\nManual until 07:00")]
    [Arguments(false, "Night Ember on - 3400K\nManual")]
    public async Task Format_ManualOverride_DescribesOverrideExpiry(bool hasNextChange, string expected)
    {
        // Act
        var result = TrayTooltip.Format(
            true,
            3400,
            true,
            ScheduleMode.Custom,
            hasNextChange ? NextChange : null,
            CultureInfo.InvariantCulture);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(null, "Night Ember on - 3400K\nManual")]
    [Arguments("", "Night Ember on - 3400K\nManual")]
    [Arguments("Display error", "Night Ember on - 3400K\nManual\nDisplay error")]
    public async Task Format_GammaError_AppendsErrorLineWhenPresent(string? gammaError, string expected)
    {
        // Act
        var result = TrayTooltip.Format(
            true,
            3400,
            true,
            ScheduleMode.Custom,
            null,
            CultureInfo.InvariantCulture,
            gammaError);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }
}
