using NightEmber.Core.Models;

namespace NightEmber.Core.Tests.Unit.Models;

internal sealed class AppSettingsTests
{
    [Test]
    public async Task Default_WhenAccessed_ReturnsSafeDefaultsAndASeparateInstance()
    {
        // Act
        var first = AppSettings.Default;
        var second = AppSettings.Default;

        // Assert
        await Assert.That(first).IsEquivalentTo(
            new AppSettings
            {
                Temperature = 3400,
                Brightness = 100,
                Mode = ScheduleMode.Sunset,
                CustomOn = "21:00",
                CustomOff = "07:00",
                FadeMs = 300,
            });

        await Assert.That(first).IsNotSameReferenceAs(second);
    }

    [Test]
    public async Task Clone_PopulatedSettings_CopiesEveryValueToASeparateInstance()
    {
        // Arrange
        var settings = new AppSettings
        {
            Temperature = 2200,
            Brightness = 75,
            Mode = ScheduleMode.Custom,
            CustomOn = "18:45",
            CustomOff = "06:15",
            FadeMs = 1200,
        };

        // Act
        var clone = settings.Clone();

        // Assert
        await Assert.That(clone).IsEquivalentTo(settings);
        await Assert.That(clone).IsNotSameReferenceAs(settings);
    }

    [Test]
    [Arguments(1900, 50, 0)]
    [Arguments(6500, 100, 5000)]
    public async Task Normalize_BoundaryValues_PreservesValues(int temperature, int brightness, int fadeMs)
    {
        // Arrange
        var settings = new AppSettings
        {
            Temperature = temperature,
            Brightness = brightness,
            Mode = ScheduleMode.Manual,
            CustomOn = "00:00",
            CustomOff = "23:59",
            FadeMs = fadeMs,
        };

        // Act
        var normalized = settings.Normalize();

        // Assert
        await Assert.That(normalized).IsEquivalentTo(settings);
    }

    [Test]
    [Arguments(1200)]
    [Arguments(1500)]
    [Arguments(1899)]
    public async Task Normalize_LegacyLowTemperature_RaisesToMinimum(int temperature)
    {
        // Arrange
        var settings = new AppSettings { Temperature = temperature };

        // Act
        var normalized = settings.Normalize();

        // Assert
        await Assert.That(normalized.Temperature).IsEqualTo(AppSettings.MinimumTemperature);
    }

    [Test]
    [Arguments(1199, 49, -1)]
    [Arguments(6501, 101, 5001)]
    [Arguments(int.MinValue, int.MinValue, int.MinValue)]
    [Arguments(int.MaxValue, int.MaxValue, int.MaxValue)]
    public async Task Normalize_OutOfRangeNumericValues_UsesDefaults(int temperature, int brightness, int fadeMs)
    {
        // Arrange
        var settings = new AppSettings
        {
            Temperature = temperature,
            Brightness = brightness,
            FadeMs = fadeMs,
        };

        // Act
        var normalized = settings.Normalize();

        // Assert
        await Assert.That(normalized.Temperature).IsEqualTo(3400);
        await Assert.That(normalized.Brightness).IsEqualTo(100);
        await Assert.That(normalized.FadeMs).IsEqualTo(300);
    }

    [Test]
    public async Task Normalize_InvalidModeAndTimes_UsesDefaults()
    {
        // Arrange
        var settings = new AppSettings
        {
            Mode = (ScheduleMode)999,
            CustomOn = "24:00",
            CustomOff = "not a time",
        };

        // Act
        var normalized = settings.Normalize();

        // Assert
        await Assert.That(normalized.Mode).IsEqualTo(ScheduleMode.Sunset);
        await Assert.That(normalized.CustomOn).IsEqualTo("21:00");
        await Assert.That(normalized.CustomOff).IsEqualTo("07:00");
    }

    [Test]
    [Arguments("00:00", 0, 0)]
    [Arguments("07:05", 7, 5)]
    [Arguments("12:30", 12, 30)]
    [Arguments("23:59", 23, 59)]
    public async Task TryParseTime_ValidPortableTime_ReturnsTime(string value, int hours, int minutes)
    {
        // Act
        var parsed = AppSettings.TryParseTime(value, out var result);

        // Assert
        await Assert.That(parsed).IsTrue();
        await Assert.That(result).IsEqualTo(new TimeSpan(hours, minutes, 0));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("7:00")]
    [Arguments("24:00")]
    [Arguments("12:60")]
    [Arguments("00:00:00")]
    [Arguments(" 07:00")]
    [Arguments("07:00 ")]
    public async Task TryParseTime_InvalidPortableTime_ReturnsFalse(string? value)
    {
        // Act
        var parsed = AppSettings.TryParseTime(value, out var result);

        // Assert
        await Assert.That(parsed).IsFalse();
        await Assert.That(result).IsEqualTo(TimeSpan.Zero);
    }

    [Test]
    [Arguments(0, 0, "00:00")]
    [Arguments(7, 5, "07:05")]
    [Arguments(23, 59, "23:59")]
    [Arguments(24, 0, "00:00")]
    [Arguments(-1, 0, "23:00")]
    public async Task FormatTime_TimeSpan_FormatsAndWrapsTimeOfDay(int hours, int minutes, string expected)
    {
        // Arrange
        var time = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes);

        // Act
        var result = AppSettings.FormatTime(time);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }
}
