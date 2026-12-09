using NightEmber.Core.Models;
using NightEmber.Core.Scheduling;

namespace NightEmber.Core.Tests.Unit.Scheduling;

internal sealed class SolarCalculatorTests
{
    [Test]
    public async Task GetTimeZoneLocation_KnownZone_UsesRepresentativeLatitudeAndOffsetLongitude()
    {
        // Arrange
        var timeZone = TimeZoneInfo.CreateCustomTimeZone(
            "Eastern Standard Time",
            TimeSpan.FromHours(-5),
            "Eastern Standard Time",
            "Eastern Standard Time");

        // Act
        var result = SolarCalculator.GetTimeZoneLocation(timeZone);

        // Assert
        await Assert.That(result.Latitude).IsEqualTo(40);
        await Assert.That(result.Longitude).IsEqualTo(-75);
        await Assert.That(result.Source).IsEqualTo("Eastern Standard Time");
    }

    [Test]
    public async Task GetTimeZoneLocation_UnknownZone_UsesClampedEquatorialEstimate()
    {
        // Arrange
        var timeZone = TimeZoneInfo.CreateCustomTimeZone(
            "Unknown Test Zone",
            TimeSpan.FromHours(14),
            "Unknown Test Zone",
            "Unknown Test Zone");

        // Act
        var result = SolarCalculator.GetTimeZoneLocation(timeZone);

        // Assert
        await Assert.That(result.Latitude).IsEqualTo(0);
        await Assert.That(result.Longitude).IsEqualTo(180);
        await Assert.That(result.Source).IsEqualTo("Unknown Test Zone (equatorial estimate)");
    }

    [Test]
    public async Task GetSunTimes_EquatorAtEquinox_ReturnsExpectedApproximateTimes()
    {
        // Arrange
        var date = CalendarDate(2026, 3, 20);

        // Act
        var result = SolarCalculator.GetSunTimes(new SolarLocation(0, 0, "Equator"), date, TimeZoneInfo.Utc);
        var sunrise = result.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var sunset = result.Sunset ?? throw new InvalidOperationException("Expected sunset.");

        // Assert
        await Assert.That(sunrise.Date).IsEqualTo(date);
        await Assert.That(sunset.Date).IsEqualTo(date);
        await Assert.That(sunrise.TimeOfDay).IsGreaterThanOrEqualTo(TimeSpan.FromHours(5));
        await Assert.That(sunrise.TimeOfDay).IsLessThanOrEqualTo(TimeSpan.FromHours(7));
        await Assert.That(sunset.TimeOfDay).IsGreaterThanOrEqualTo(TimeSpan.FromHours(17));
        await Assert.That(sunset.TimeOfDay).IsLessThanOrEqualTo(TimeSpan.FromHours(19));
        await Assert.That(sunset).IsGreaterThan(sunrise);
    }

    [Test]
    public async Task GetSunTimes_NorthernLatitude_HasLongerSummerDayThanWinterDay()
    {
        // Arrange
        var location = new SolarLocation(40, -75, "Test");
        var timeZone = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");

        // Act
        var summer = SolarCalculator.GetSunTimes(location, CalendarDate(2026, 6, 21), timeZone);
        var winter = SolarCalculator.GetSunTimes(location, CalendarDate(2026, 12, 21), timeZone);
        var summerDayLength = DayLength(summer);
        var winterDayLength = DayLength(winter);

        // Assert
        await Assert.That(summerDayLength).IsGreaterThan(winterDayLength);
    }

    [Test]
    public async Task GetSunTimes_SouthernLatitude_HasLongerDecemberDayThanJuneDay()
    {
        // Arrange
        var location = new SolarLocation(-34, 151, "Test");
        var timeZone = TimeZoneInfo.CreateCustomTimeZone("UTC+10", TimeSpan.FromHours(10), "UTC+10", "UTC+10");

        // Act
        var june = SolarCalculator.GetSunTimes(location, CalendarDate(2026, 6, 21), timeZone);
        var december = SolarCalculator.GetSunTimes(location, CalendarDate(2026, 12, 21), timeZone);
        var juneDayLength = DayLength(june);
        var decemberDayLength = DayLength(december);

        // Assert
        await Assert.That(decemberDayLength).IsGreaterThan(juneDayLength);
    }

    [Test]
    [Arguments(90, 6, 21)]
    [Arguments(90, 12, 21)]
    [Arguments(-90, 6, 21)]
    [Arguments(-90, 12, 21)]
    public async Task GetSunTimes_PolarDateWithoutHorizonCrossing_ReturnsNulls(double latitude, int month, int day)
    {
        // Act
        var result = SolarCalculator.GetSunTimes(
            new SolarLocation(latitude, 0, "Pole"),
            CalendarDate(2026, month, day),
            TimeZoneInfo.Utc);

        // Assert
        await Assert.That(result.Sunrise).IsNull();
        await Assert.That(result.Sunset).IsNull();
    }

    [Test]
    public async Task GetSunTimes_AlignedLongitudeAndUtcOffset_PreservesApproximateWallClockTime()
    {
        // Arrange
        var date = CalendarDate(2026, 4, 15);
        var plusTwo = TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2");

        // Act
        var utcResult = SolarCalculator.GetSunTimes(new SolarLocation(0, 0, "UTC"), date, TimeZoneInfo.Utc);
        var shiftedResult = SolarCalculator.GetSunTimes(new SolarLocation(0, 30, "UTC+2"), date, plusTwo);
        var utcSunrise = utcResult.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var shiftedSunrise = shiftedResult.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var utcSunset = utcResult.Sunset ?? throw new InvalidOperationException("Expected sunset.");
        var shiftedSunset = shiftedResult.Sunset ?? throw new InvalidOperationException("Expected sunset.");
        var sunriseDifference = (shiftedSunrise.TimeOfDay - utcSunrise.TimeOfDay).Duration();
        var sunsetDifference = (shiftedSunset.TimeOfDay - utcSunset.TimeOfDay).Duration();

        // Assert
        await Assert.That(sunriseDifference).IsLessThanOrEqualTo(TimeSpan.FromMinutes(5));
        await Assert.That(sunsetDifference).IsLessThanOrEqualTo(TimeSpan.FromMinutes(5));
    }

    [Test]
    public async Task GetSunTimes_RequestedTimeZone_ChangesWallClockResultWithoutChangingDate()
    {
        // Arrange
        var date = CalendarDate(2026, 3, 20);
        var location = new SolarLocation(0, 0, "Test");
        var plusFive = TimeZoneInfo.CreateCustomTimeZone("UTC+5", TimeSpan.FromHours(5), "UTC+5", "UTC+5");

        // Act
        var utcResult = SolarCalculator.GetSunTimes(location, date, TimeZoneInfo.Utc);
        var shiftedResult = SolarCalculator.GetSunTimes(location, date, plusFive);
        var utcSunrise = utcResult.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var shiftedSunrise = shiftedResult.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var difference = shiftedSunrise - utcSunrise;

        // Assert
        await Assert.That(shiftedSunrise.Date).IsEqualTo(date);
        await Assert.That(difference).IsEqualTo(TimeSpan.FromHours(5));
    }

    [Test]
    public async Task GetSunTimes_DaylightSavingZone_AppliesOffsetForCalculatedDate()
    {
        // Arrange
        var location = new SolarLocation(40, -75, "Test");
        var standardZone = TimeZoneInfo.CreateCustomTimeZone(
            "Fixed UTC-5",
            TimeSpan.FromHours(-5),
            "Fixed UTC-5",
            "Fixed UTC-5");
        var daylightTransition = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(
            new DateTime(1, 1, 1, 2, 0, 0, DateTimeKind.Unspecified),
            3,
            2,
            DayOfWeek.Sunday);
        var standardTransition = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(
            new DateTime(1, 1, 1, 2, 0, 0, DateTimeKind.Unspecified),
            11,
            1,
            DayOfWeek.Sunday);
        var adjustmentRule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            CalendarDate(2020, 1, 1),
            CalendarDate(2030, 12, 31),
            TimeSpan.FromHours(1),
            daylightTransition,
            standardTransition);
        var daylightZone = TimeZoneInfo.CreateCustomTimeZone(
            "Test Eastern",
            TimeSpan.FromHours(-5),
            "Test Eastern",
            "Test Eastern Standard",
            "Test Eastern Daylight",
            [adjustmentRule]);
        var summerDate = CalendarDate(2026, 6, 21);
        var winterDate = CalendarDate(2026, 1, 15);

        // Act
        var summerStandard = SolarCalculator.GetSunTimes(location, summerDate, standardZone);
        var summerDaylight = SolarCalculator.GetSunTimes(location, summerDate, daylightZone);
        var winterStandard = SolarCalculator.GetSunTimes(location, winterDate, standardZone);
        var winterDaylight = SolarCalculator.GetSunTimes(location, winterDate, daylightZone);

        // Assert
        await Assert.That(summerDaylight.Sunrise).IsEqualTo(summerStandard.Sunrise?.AddHours(1));
        await Assert.That(summerDaylight.Sunset).IsEqualTo(summerStandard.Sunset?.AddHours(1));
        await Assert.That(winterDaylight).IsEqualTo(winterStandard);
    }

    [Test]
    [Arguments("Pacific Standard Time", 3, 8, 1)]
    [Arguments("Pacific Standard Time", 3, 9, 1)]
    [Arguments("Pacific Standard Time", 11, 1, 0)]
    [Arguments("Pacific Standard Time", 11, 2, 0)]
    [Arguments("AUS Eastern Standard Time", 4, 5, 0)]
    [Arguments("AUS Eastern Standard Time", 4, 6, 0)]
    [Arguments("AUS Eastern Standard Time", 10, 4, 1)]
    [Arguments("AUS Eastern Standard Time", 10, 5, 1)]
    public async Task GetSunTimes_DaylightSavingBoundary_UsesEventDateOffset(
        string zoneId, int month, int day, int daylightHours)
    {
        // Arrange
        var date = CalendarDate(2026, month, day);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var location = SolarCalculator.GetTimeZoneLocation(timeZone);
        var standardZone = TimeZoneInfo.CreateCustomTimeZone(
            "Fixed offset", timeZone.BaseUtcOffset, "Fixed offset", "Fixed offset");

        // Act
        var actual = SolarCalculator.GetSunTimes(location, date, timeZone);
        var standard = SolarCalculator.GetSunTimes(location, date, standardZone);

        // Assert
        await Assert.That(actual.Sunrise).IsEqualTo(standard.Sunrise?.AddHours(daylightHours));
        await Assert.That(actual.Sunset).IsEqualTo(standard.Sunset?.AddHours(daylightHours));
        await Assert.That(actual.Sunrise).IsNotNull();
        await Assert.That(actual.Sunset).IsNotNull();
        await Assert.That(actual.Sunrise.Value.Date).IsEqualTo(date);
        await Assert.That(actual.Sunset.Value.Date).IsEqualTo(date);
    }

    [Test]
    [Arguments(3, 8, 18, false)]
    [Arguments(11, 1, 17, true)]
    public async Task ShouldBeOn_PacificDaylightSavingBoundary_UsesCorrectSunset(
        int month, int day, int hour, bool expected)
    {
        // Arrange
        var now = CalendarDate(2026, month, day).AddHours(hour).AddMinutes(30);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var location = SolarCalculator.GetTimeZoneLocation(timeZone);
        var settings = new AppSettings { Mode = ScheduleMode.Sunset };

        // Act
        var on = ScheduleService.ShouldBeOn(settings, now, location, timeZone);

        // Assert
        await Assert.That(on).IsEqualTo(expected);
    }

    [Test]
    [Arguments(-180)]
    [Arguments(180)]
    public async Task GetSunTimes_DateLineLongitude_NormalizesResultToRequestedDate(double longitude)
    {
        // Arrange
        var date = CalendarDate(2026, 1, 1);

        // Act
        var result = SolarCalculator.GetSunTimes(new SolarLocation(0, longitude, "Date line"), date, TimeZoneInfo.Utc);

        // Assert
        await Assert.That(result.Sunrise).IsNotNull();
        await Assert.That(result.Sunset).IsNotNull();
        await Assert.That(result.Sunrise.Value.Date).IsEqualTo(date);
        await Assert.That(result.Sunset.Value.Date).IsEqualTo(date);
    }

    private static TimeSpan DayLength(SunTimes times)
    {
        var sunrise = times.Sunrise ?? throw new InvalidOperationException("Expected sunrise.");
        var sunset = times.Sunset ?? throw new InvalidOperationException("Expected sunset.");
        return sunset - sunrise;
    }

    private static DateTime CalendarDate(int year, int month, int day)
    {
        return new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
    }
}
