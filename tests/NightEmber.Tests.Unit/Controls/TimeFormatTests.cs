using NightEmber.Controls;
using System.Globalization;

namespace NightEmber.Tests.Unit.Controls;

internal sealed class TimeFormatTests
{
    [Test]
    [Arguments("H", "7")]
    [Arguments("HH", "07")]
    [Arguments("h", "7")]
    [Arguments("hh", "07")]
    [Arguments("m", "5")]
    [Arguments("mm", "05")]
    [Arguments("t", "A")]
    [Arguments("tt", "AM")]
    public async Task FormatToken_CustomTimeToken_ReturnsExpectedText(string token, string expected)
    {
        // Arrange
        var value = new DateTime(2026, 8, 24, 7, 5, 0, DateTimeKind.Unspecified);

        // Act
        var result = TimeFormat.FormatToken(value, token, CultureInfo.InvariantCulture);

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    [Arguments("H:mm", "H")]
    [Arguments("HH:mm", "HH")]
    [Arguments("'H' HH:mm", "HH")]
    [Arguments("\"H\" h:mm", "h")]
    [Arguments(@"\H h:mm", "h")]
    [Arguments("'h\"' HH:mm", "HH")]
    [Arguments("\"h'\" HH:mm", "HH")]
    [Arguments(@"'h\'H' HH:mm", "HH")]
    public async Task FindToken_HourPattern_IgnoresQuotedAndEscapedCharacters(string pattern, string expected)
    {
        // Act
        var result = TimeFormat.FindToken(pattern, 'H', 'h');

        // Assert
        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task FindToken_PatternContainingOnlyLiteralTokens_ReturnsNull()
    {
        // Arrange
        const string pattern = "'H' \"h\" \\H";

        // Act
        var result = TimeFormat.FindToken(pattern, 'H', 'h');

        // Assert
        await Assert.That(result).IsNull();
    }
}
