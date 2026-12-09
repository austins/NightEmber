using NightEmber.Core.Models;
using NightEmber.Core.Scheduling;

namespace NightEmber.Core.Tests.Unit.Scheduling;

internal sealed class ScheduleServiceTests
{
    private static readonly SolarLocation Equator = new(0, 0, "Test");

    [Test]
    public async Task ResolveOverride_FirstObservation_PreservesManualOverride()
    {
        // Act
        var result = ScheduleService.ResolveOverride(true, null, false);

        // Assert
        await Assert.That(result.DesiredState).IsTrue();
        await Assert.That(result.ManualOverride).IsTrue();
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, true)]
    public async Task ResolveOverride_UnchangedSchedule_PreservesManualOverride(bool manualOverride, bool scheduledState)
    {
        // Act
        var result = ScheduleService.ResolveOverride(manualOverride, scheduledState, scheduledState);

        // Assert
        await Assert.That(result.DesiredState).IsEqualTo(manualOverride);
        await Assert.That(result.ManualOverride).IsEqualTo(manualOverride);
    }

    [Test]
    [Arguments(false, false, true)]
    [Arguments(true, true, false)]
    public async Task ResolveOverride_ScheduleBoundary_ExpiresManualOverride(
        bool manualOverride,
        bool previousScheduledState,
        bool scheduledState)
    {
        // Act
        var result = ScheduleService.ResolveOverride(manualOverride, previousScheduledState, scheduledState);

        // Assert
        await Assert.That(result.DesiredState).IsEqualTo(scheduledState);
        await Assert.That(result.ManualOverride).IsNull();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ResolveOverride_NoManualOverride_FollowsSchedule(bool scheduledState)
    {
        // Act
        var result = ScheduleService.ResolveOverride(null, !scheduledState, scheduledState);

        // Assert
        await Assert.That(result.DesiredState).IsEqualTo(scheduledState);
        await Assert.That(result.ManualOverride).IsNull();
    }

    [Test]
    public async Task ShouldBeOn_ManualMode_IsAlwaysOff()
    {
        // Arrange
        var settings = new AppSettings { Mode = ScheduleMode.Manual };
        var now = LocalDateTime(2026, 3, 20, 22);

        // Act
        var isOn = ScheduleService.ShouldBeOn(settings, now);
        var nextChange = ScheduleService.GetNextChange(settings, now);

        // Assert
        await Assert.That(isOn).IsFalse();
        await Assert.That(nextChange).IsNull();
    }

    [Test]
    public async Task ScheduleMethods_UnknownMode_HasNoSchedule()
    {
        // Arrange
        var settings = new AppSettings { Mode = (ScheduleMode)999 };
        var now = LocalDateTime(2026, 3, 20, 22);

        // Act
        var isOn = ScheduleService.ShouldBeOn(settings, now);
        var nextChange = ScheduleService.GetNextChange(settings, now);

        // Assert
        await Assert.That(isOn).IsFalse();
        await Assert.That(nextChange).IsNull();
    }

    [Test]
    [Arguments(20, 59, false)]
    [Arguments(21, 0, true)]
    [Arguments(23, 59, true)]
    [Arguments(0, 0, true)]
    [Arguments(6, 59, true)]
    [Arguments(7, 0, false)]
    [Arguments(12, 0, false)]
    public async Task ShouldBeOn_OvernightCustomWindow_UsesInclusiveStartExclusiveEnd(int hour, int minute, bool expected)
    {
        // Arrange
        var settings = CustomSettings("21:00", "07:00");
        var now = LocalDateTime(2026, 4, 10, hour, minute);

        // Act
        var result = ScheduleService.ShouldBeOn(settings, now);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments(7, 59, false)]
    [Arguments(8, 0, true)]
    [Arguments(11, 59, true)]
    [Arguments(12, 0, false)]
    [Arguments(20, 0, false)]
    public async Task ShouldBeOn_SameDayCustomWindow_UsesInclusiveStartExclusiveEnd(int hour, int minute, bool expected)
    {
        // Arrange
        var settings = CustomSettings("08:00", "12:00");
        var now = LocalDateTime(2026, 4, 10, hour, minute);

        // Act
        var result = ScheduleService.ShouldBeOn(settings, now);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments("invalid", "07:00")]
    [Arguments("21:00", "invalid")]
    [Arguments("07:00", "07:00")]
    public async Task CustomSchedule_InvalidOrEqualBoundaries_HasNoSchedule(string on, string off)
    {
        // Arrange
        var settings = CustomSettings(on, off);
        var now = LocalDateTime(2026, 4, 10, 22);

        // Act
        var isOn = ScheduleService.ShouldBeOn(settings, now);
        var nextChange = ScheduleService.GetNextChange(settings, now);

        // Assert
        await Assert.That(isOn).IsFalse();
        await Assert.That(nextChange).IsNull();
    }

    [Test]
    [Arguments(6, 0, 7, 0, 0)]
    [Arguments(7, 0, 21, 0, 0)]
    [Arguments(20, 59, 21, 0, 0)]
    [Arguments(21, 0, 7, 0, 1)]
    [Arguments(23, 0, 7, 0, 1)]
    public async Task GetNextChange_OvernightCustomWindow_ReturnsNextBoundary(
        int nowHour,
        int nowMinute,
        int expectedHour,
        int expectedMinute,
        int expectedDayOffset)
    {
        // Arrange
        var settings = CustomSettings("21:00", "07:00");
        var now = LocalDateTime(2026, 4, 10, nowHour, nowMinute);
        var expected = now.Date.AddDays(expectedDayOffset).AddHours(expectedHour).AddMinutes(expectedMinute);

        // Act
        var next = ScheduleService.GetNextChange(settings, now);

        // Assert
        await Assert.That(next).IsEqualTo(expected);
    }

    [Test]
    [Arguments(6, 0, 8, 0, 0)]
    [Arguments(8, 0, 12, 0, 0)]
    [Arguments(9, 0, 12, 0, 0)]
    [Arguments(12, 0, 8, 0, 1)]
    [Arguments(13, 0, 8, 0, 1)]
    public async Task GetNextChange_SameDayCustomWindow_ReturnsNextBoundary(
        int nowHour,
        int nowMinute,
        int expectedHour,
        int expectedMinute,
        int expectedDayOffset)
    {
        // Arrange
        var settings = CustomSettings("08:00", "12:00");
        var now = LocalDateTime(2026, 4, 10, nowHour, nowMinute);
        var expected = now.Date.AddDays(expectedDayOffset).AddHours(expectedHour).AddMinutes(expectedMinute);

        // Act
        var next = ScheduleService.GetNextChange(settings, now);

        // Assert
        await Assert.That(next).IsEqualTo(expected);
    }

    [Test]
    public async Task SolarSchedule_AtCalculatedSunriseAndSunset_Transitions()
    {
        // Arrange
        var settings = new AppSettings { Mode = ScheduleMode.Sunset };
        var date = LocalDateTime(2026, 3, 20);
        var sun = SolarCalculator.GetSunTimes(Equator, date, TimeZoneInfo.Utc);
        var sunrise = sun.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var sunset = sun.Sunset ?? throw new InvalidOperationException("Expected sunset.");

        // Act
        var beforeSunrise = ScheduleService.ShouldBeOn(settings, sunrise.AddTicks(-1), Equator, TimeZoneInfo.Utc);
        var atSunrise = ScheduleService.ShouldBeOn(settings, sunrise, Equator, TimeZoneInfo.Utc);
        var beforeSunset = ScheduleService.ShouldBeOn(settings, sunset.AddTicks(-1), Equator, TimeZoneInfo.Utc);
        var atSunset = ScheduleService.ShouldBeOn(settings, sunset, Equator, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(beforeSunrise).IsTrue();
        await Assert.That(atSunrise).IsFalse();
        await Assert.That(beforeSunset).IsFalse();
        await Assert.That(atSunset).IsTrue();
    }

    [Test]
    public async Task GetNextChange_SolarSchedule_ReturnsTodayThenTomorrowBoundaries()
    {
        // Arrange
        var settings = new AppSettings { Mode = ScheduleMode.Sunset };
        var date = LocalDateTime(2026, 3, 20);
        var today = SolarCalculator.GetSunTimes(Equator, date, TimeZoneInfo.Utc);
        var sunrise = today.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var sunset = today.Sunset ?? throw new InvalidOperationException("Expected sunset.");
        var tomorrowSunrise = SolarCalculator.GetSunTimes(Equator, date.AddDays(1), TimeZoneInfo.Utc).Sunrise;

        // Act
        var beforeSunrise = ScheduleService.GetNextChange(settings, sunrise.AddMinutes(-1), Equator, TimeZoneInfo.Utc);
        var afterSunrise = ScheduleService.GetNextChange(settings, sunrise.AddMinutes(1), Equator, TimeZoneInfo.Utc);
        var afterSunset = ScheduleService.GetNextChange(settings, sunset.AddMinutes(1), Equator, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(beforeSunrise).IsEqualTo(sunrise);
        await Assert.That(afterSunrise).IsEqualTo(sunset);
        await Assert.That(afterSunset).IsEqualTo(tomorrowSunrise);
    }

    [Test]
    public async Task SolarSchedule_PolarDateWithoutCrossings_HasNoSchedule()
    {
        // Arrange
        var settings = new AppSettings { Mode = ScheduleMode.Sunset };
        var location = new SolarLocation(90, 0, "North Pole");
        var now = LocalDateTime(2026, 6, 21, 12);

        // Act
        var isOn = ScheduleService.ShouldBeOn(settings, now, location, TimeZoneInfo.Utc);
        var nextChange = ScheduleService.GetNextChange(settings, now, location, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(isOn).IsFalse();
        await Assert.That(nextChange).IsNull();
    }

    [Test]
    public async Task SolarSchedule_PolarNightWithoutCrossings_HasNoSchedule()
    {
        // Arrange
        var settings = new AppSettings { Mode = ScheduleMode.Sunset };
        var location = new SolarLocation(90, 0, "North Pole");
        var now = LocalDateTime(2026, 12, 21, 12);

        // Act
        var isOn = ScheduleService.ShouldBeOn(settings, now, location, TimeZoneInfo.Utc);
        var nextChange = ScheduleService.GetNextChange(settings, now, location, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(isOn).IsFalse();
        await Assert.That(nextChange).IsNull();
    }

    private static AppSettings CustomSettings(string on, string off)
    {
        return new AppSettings
        {
            Mode = ScheduleMode.Custom,
            CustomOn = on,
            CustomOff = off,
        };
    }

    private static DateTime LocalDateTime(int year, int month, int day, int hour = 0, int minute = 0)
    {
        return new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
    }
}
