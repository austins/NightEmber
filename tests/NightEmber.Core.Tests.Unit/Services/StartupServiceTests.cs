using NightEmber.Core.Services;

namespace NightEmber.Core.Tests.Unit.Services;

internal sealed class StartupServiceTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("NightEmber.StartupServiceTests.").FullName;

    public StartupServiceTests()
    {
        ExecutablePath = CreateFile("current", "NightEmber.exe");
        OtherExecutablePath = CreateFile("other", "NightEmber.exe");
    }

    private string ShortcutPath => Path.Combine(_directory, "Night Ember.lnk");

    private string ExecutablePath { get; }

    private string OtherExecutablePath { get; }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Test]
    public async Task SetEnabled_True_CreatesShortcutForThisExecutable()
    {
        // Arrange
        var service = new StartupService(ShortcutPath, ExecutablePath);

        // Act
        var enabledBefore = service.IsEnabled;
        service.SetEnabled(true);

        // Assert
        await Assert.That(enabledBefore).IsFalse();
        await Assert.That(File.Exists(ShortcutPath)).IsTrue();
        await Assert.That(service.IsEnabled).IsTrue();
    }

    [Test]
    public async Task SetEnabled_TrueWhenAlreadyCurrent_LeavesShortcutUntouched()
    {
        // Arrange
        var service = new StartupService(ShortcutPath, ExecutablePath);
        service.SetEnabled(true);
        var marker = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(ShortcutPath, marker);

        // Act
        service.SetEnabled(true);

        // Assert
        await Assert.That(File.GetLastWriteTimeUtc(ShortcutPath)).IsEqualTo(marker);
    }

    [Test]
    public async Task SetEnabled_False_RemovesThisExecutablesShortcut()
    {
        // Arrange
        var service = new StartupService(ShortcutPath, ExecutablePath);
        service.SetEnabled(true);

        // Act
        service.SetEnabled(false);
        service.SetEnabled(false);

        // Assert
        await Assert.That(File.Exists(ShortcutPath)).IsFalse();
        await Assert.That(service.IsEnabled).IsFalse();
    }

    [Test]
    public async Task ShortcutForOtherExistingCopy_IsNotEnabledAndDisablingLeavesIt()
    {
        // Arrange
        new StartupService(ShortcutPath, OtherExecutablePath).SetEnabled(true);
        var service = new StartupService(ShortcutPath, ExecutablePath);

        // Act
        var enabled = service.IsEnabled;
        service.SetEnabled(false);

        // Assert
        await Assert.That(enabled).IsFalse();
        await Assert.That(File.Exists(ShortcutPath)).IsTrue();
        await Assert.That(new StartupService(ShortcutPath, OtherExecutablePath).IsEnabled).IsTrue();
    }

    [Test]
    public async Task SetEnabled_TrueOverOtherCopy_RetargetsShortcut()
    {
        // Arrange
        var other = new StartupService(ShortcutPath, OtherExecutablePath);
        other.SetEnabled(true);
        var service = new StartupService(ShortcutPath, ExecutablePath);

        // Act
        service.SetEnabled(true);

        // Assert
        await Assert.That(service.IsEnabled).IsTrue();
        await Assert.That(other.IsEnabled).IsFalse();
    }

    [Test]
    public async Task SetEnabled_FalseWithShortcutToMissingExecutable_RemovesStaleShortcut()
    {
        // Arrange
        var movedPath = CreateFile("moved", "NightEmber.exe");
        new StartupService(ShortcutPath, movedPath).SetEnabled(true);
        File.Delete(movedPath);
        var service = new StartupService(ShortcutPath, ExecutablePath);

        // Act
        var enabled = service.IsEnabled;
        service.SetEnabled(false);

        // Assert
        await Assert.That(enabled).IsFalse();
        await Assert.That(File.Exists(ShortcutPath)).IsFalse();
    }

    [Test]
    public async Task SetEnabled_FalseWithUnreadableShortcut_RemovesIt()
    {
        // Arrange
        await File.WriteAllTextAsync(ShortcutPath, "not a shortcut");
        var service = new StartupService(ShortcutPath, ExecutablePath);

        // Act
        var enabled = service.IsEnabled;
        service.SetEnabled(false);

        // Assert
        await Assert.That(enabled).IsFalse();
        await Assert.That(File.Exists(ShortcutPath)).IsFalse();
    }

    private string CreateFile(string folder, string name)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_directory, folder)).FullName;
        var path = Path.Combine(directory, name);
        File.WriteAllBytes(path, []);
        return path;
    }
}
