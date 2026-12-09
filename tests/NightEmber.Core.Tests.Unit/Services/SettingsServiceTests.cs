using NightEmber.Core.Models;
using System.Text.Json;
using ProductionSettingsService = NightEmber.Core.Services.SettingsService;

namespace NightEmber.Core.Tests.Unit.Services;

internal sealed class SettingsServiceTests : IDisposable
{
    private readonly string _configPath;
    private readonly string _directory;
    private readonly ProductionSettingsService _service;

    public SettingsServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "NightEmber.Tests.Unit", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _configPath = Path.Combine(_directory, "settings.json");
        _service = new ProductionSettingsService(_configPath);
    }

    [Test]
    public async Task Load_MissingFile_ReturnsDefaultsAsFirstRun()
    {
        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings).IsEquivalentTo(AppSettings.Default);
        await Assert.That(result.IsFirstRun).IsTrue();
        await Assert.That(result.Warning).IsNull();
    }

    [Test]
    public async Task Load_ValidFile_ReturnsEveryPersistedValue()
    {
        // Arrange
        await File.WriteAllTextAsync(
            _configPath,
            """
            {
              "Temperature": 2400,
              "Brightness": 80,
              "Mode": "Custom",
              "CustomOn": "19:30",
              "CustomOff": "05:45",
              "FadeMs": 950
            }
            """);

        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings).IsEquivalentTo(
            new AppSettings
            {
                Temperature = 2400,
                Brightness = 80,
                Mode = ScheduleMode.Custom,
                CustomOn = "19:30",
                CustomOff = "05:45",
                FadeMs = 950,
            });
        await Assert.That(result.IsFirstRun).IsFalse();
        await Assert.That(result.Warning).IsNull();
    }

    [Test]
    public async Task Load_OutOfRangeValues_ReturnsNormalizedSettings()
    {
        // Arrange
        await File.WriteAllTextAsync(
            _configPath,
            """
            {
              "Temperature": 999,
              "Brightness": 101,
              "Mode": 999,
              "CustomOn": "25:00",
              "CustomOff": "invalid",
              "FadeMs": -1
            }
            """);

        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings).IsEquivalentTo(AppSettings.Default);
        await Assert.That(result.IsFirstRun).IsFalse();
        await Assert.That(result.Warning).IsNull();
    }

    [Test]
    public async Task Load_PartialFile_KeepsDefaultsForMissingValues()
    {
        // Arrange
        await File.WriteAllTextAsync(_configPath, """{ "Temperature": 2500 }""");

        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings.Temperature).IsEqualTo(2500);
        await Assert.That(result.Settings).IsEquivalentTo(AppSettings.Default).IgnoringMember("Temperature");
        await Assert.That(result.Warning).IsNull();
    }

    [Test]
    public async Task Load_JsonNull_ReturnsDefaultsAndEmptyFileWarning()
    {
        // Arrange
        await File.WriteAllTextAsync(_configPath, "null");

        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings).IsEquivalentTo(AppSettings.Default);
        await Assert.That(result.IsFirstRun).IsFalse();
        await Assert.That(result.Warning).StartsWith("The settings file was empty.");
    }

    [Test]
    [Arguments("{")]
    [Arguments("""{"Mode":"Unknown"}""")]
    [Arguments("[]")]
    public async Task Load_InvalidJson_ReturnsDefaultsAndInvalidFileWarning(string json)
    {
        // Arrange
        await File.WriteAllTextAsync(_configPath, json);

        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings).IsEquivalentTo(AppSettings.Default);
        await Assert.That(result.IsFirstRun).IsFalse();
        await Assert.That(result.Warning).StartsWith("The settings file is invalid.");
    }

    [Test]
    public async Task Load_LockedFile_ReturnsDefaultsAndReadWarning()
    {
        // Arrange
        await File.WriteAllTextAsync(_configPath, "{}");
        using var lockStream = new FileStream(_configPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        // Act
        var result = _service.Load();

        // Assert
        await Assert.That(result.Settings).IsEquivalentTo(AppSettings.Default);
        await Assert.That(result.IsFirstRun).IsFalse();
        await Assert.That(result.Warning).StartsWith("The settings file could not be read.");
    }

    [Test]
    public async Task Save_ValidSettings_WritesIndentedPortableJsonAndRoundTrips()
    {
        // Arrange
        var settings = new AppSettings
        {
            Temperature = 2000,
            Brightness = 65,
            Mode = ScheduleMode.Manual,
            CustomOn = "20:15",
            CustomOff = "08:30",
            FadeMs = 1500,
        };

        // Act
        _service.Save(settings);
        var json = await File.ReadAllTextAsync(_configPath);
        using var document = JsonDocument.Parse(json);
        var mode = document.RootElement.GetProperty("Mode").GetString();
        var loadedSettings = _service.Load().Settings;
        var temporaryFileExists = File.Exists(TemporaryPath());

        // Assert
        await Assert.That(mode).IsEqualTo("Manual");
        await Assert.That(json).Contains("\n  \"Temperature\"");
        await Assert.That(loadedSettings).IsEquivalentTo(settings);
        await Assert.That(temporaryFileExists).IsFalse();
    }

    [Test]
    public async Task Save_InvalidSettings_PersistsNormalizedDefaults()
    {
        // Arrange
        var settings = new AppSettings
        {
            Temperature = 0,
            Brightness = 0,
            Mode = (ScheduleMode)999,
            CustomOn = string.Empty,
            CustomOff = string.Empty,
            FadeMs = int.MaxValue,
        };

        // Act
        _service.Save(settings);
        var loadedSettings = _service.Load().Settings;

        // Assert
        await Assert.That(loadedSettings).IsEquivalentTo(AppSettings.Default);
    }

    [Test]
    public async Task Save_ExistingFile_ReplacesItsContents()
    {
        // Arrange
        await File.WriteAllTextAsync(_configPath, "old content");
        var settings = new AppSettings { Temperature = 4200 };

        // Act
        _service.Save(settings);
        var loadedSettings = _service.Load().Settings;

        // Assert
        await Assert.That(loadedSettings).IsEquivalentTo(settings);
    }

    [Test]
    public async Task Save_MoveFails_RemovesTemporaryFile()
    {
        // Arrange
        Directory.CreateDirectory(_configPath);

        // Act
        Exception? exception = null;
        try
        {
            _service.Save(AppSettings.Default);
        }
        catch (Exception e)
        {
            exception = e;
        }

        var temporaryFileExists = File.Exists(TemporaryPath());

        // Assert
        await Assert.That(exception).IsNotNull();
        await Assert.That(temporaryFileExists).IsFalse();
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    private string TemporaryPath()
    {
        return _configPath + $".{Environment.ProcessId}.tmp";
    }
}
