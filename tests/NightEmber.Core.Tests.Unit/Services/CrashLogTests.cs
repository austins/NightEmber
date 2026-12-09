using NightEmber.Core.Services;

namespace NightEmber.Core.Tests.Unit.Services;

internal sealed class CrashLogTests : IDisposable
{
    private static readonly DateTimeOffset Timestamp = new(2026, 9, 4, 22, 0, 0, TimeSpan.Zero);

    private readonly string _directory = Directory.CreateTempSubdirectory("NightEmber.CrashLogTests.").FullName;

    private string LogPath => Path.Combine(_directory, "NightEmber.log");

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Test]
    public async Task Write_RepeatedExceptions_AppendsTimestampedEntries()
    {
        // Act
        CrashLog.Write(LogPath, new InvalidOperationException("first"), Timestamp);
        CrashLog.Write(LogPath, new InvalidOperationException("second"), Timestamp.AddMinutes(1));

        // Assert
        var text = await File.ReadAllTextAsync(LogPath);
        await Assert.That(text)
            .Contains("[2026-09-04T22:00:00.0000000+00:00] Unhandled exception")
            .And.Contains("first")
            .And.Contains("[2026-09-04T22:01:00.0000000+00:00] Unhandled exception")
            .And.Contains("second");
    }

    [Test]
    public async Task Write_OversizedLog_StartsNewFile()
    {
        // Arrange
        await File.WriteAllTextAsync(LogPath, new string('x', (int)CrashLog.MaximumBytes));

        // Act
        CrashLog.Write(LogPath, new InvalidOperationException("latest"), Timestamp);

        // Assert
        var text = await File.ReadAllTextAsync(LogPath);
        await Assert.That(text).DoesNotContain("xxx");
        await Assert.That(text).Contains("latest");
    }

    [Test]
    public async Task Write_UnwritableLocation_DoesNotThrow()
    {
        // Arrange
        var path = Path.Combine(_directory, "missing", "NightEmber.log");

        // Act
        var write = () => CrashLog.Write(path, new InvalidOperationException("lost"), Timestamp);

        // Assert
        await Assert.That(write).ThrowsNothing();
    }
}
