using Microsoft.Extensions.Logging;
using Moq;
using System.IO;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

public class SettingsManagerTests : IDisposable
{
    private readonly Mock<ILogger<SettingsManager>> _mockLogger;
    private readonly SettingsManager _settingsManager;
    private readonly string _testDirectory;

    public SettingsManagerTests()
    {
        _mockLogger = new Mock<ILogger<SettingsManager>>();
        _settingsManager = new SettingsManager(_mockLogger.Object);
        
        // Create a temporary directory for testing
        _testDirectory = Path.Combine(Path.GetTempPath(), "ZapCaptureTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testDirectory);
    }

    [Fact]
    public void LoadSettings_WhenNoFileExists_ReturnsDefaultSettings()
    {
        // Act
        var settings = _settingsManager.LoadSettings();

        // Assert
        Assert.NotNull(settings);
        Assert.NotNull(settings.Hotkeys);
        Assert.NotNull(settings.Audio);
        Assert.True(settings.StartMinimized);
        Assert.True(settings.ShowNotifications);
        Assert.Equal(10, settings.MaxRecentFiles);
    }

    [Fact]
    public void LoadSettings_ReturnsConsistentInstance()
    {
        // Act
        var settings1 = _settingsManager.LoadSettings();
        var settings2 = _settingsManager.LoadSettings();

        // Assert
        Assert.Same(settings1, settings2);
    }

    [Fact]
    public void SaveSettings_WithValidSettings_SavesSuccessfully()
    {
        // Arrange
        var settings = new AppSettings
        {
            OutputDirectory = _testDirectory,
            ShowNotifications = false,
            MaxRecentFiles = 5
        };

        // Act & Assert
        var exception = Record.Exception(() => _settingsManager.SaveSettings(settings));
        Assert.Null(exception);
    }

    [Fact]
    public void SaveSettings_WithInvalidSettings_ThrowsException()
    {
        // Arrange
        var settings = new AppSettings
        {
            OutputDirectory = "", // Invalid - empty
            MaxRecentFiles = -1   // Invalid - negative
        };

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => _settingsManager.SaveSettings(settings));
    }

    [Fact]
    public void SaveSettings_WithNullSettings_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => _settingsManager.SaveSettings(null!));
    }

    [Fact]
    public void ResetToDefaults_CreatesDefaultSettings()
    {
        // Arrange
        var customSettings = new AppSettings
        {
            OutputDirectory = _testDirectory,
            ShowNotifications = false,
            MaxRecentFiles = 1
        };
        _settingsManager.SaveSettings(customSettings);

        // Act
        _settingsManager.ResetToDefaults();

        // Assert
        var settings = _settingsManager.LoadSettings();
        Assert.True(settings.ShowNotifications); // Should be back to default
        Assert.Equal(10, settings.MaxRecentFiles); // Should be back to default
    }

    [Fact]
    public void BackupSettings_WithValidPath_ReturnsTrue()
    {
        // Arrange
        var settings = new AppSettings { OutputDirectory = _testDirectory };
        _settingsManager.SaveSettings(settings);
        var backupPath = Path.Combine(_testDirectory, "backup.dat");

        // Act
        var result = _settingsManager.BackupSettings(backupPath);

        // Assert
        Assert.True(result);
        Assert.True(File.Exists(backupPath));
    }

    [Fact]
    public void RestoreSettings_WithValidBackup_ReturnsTrue()
    {
        // Arrange
        var originalSettings = new AppSettings 
        { 
            OutputDirectory = _testDirectory,
            ShowNotifications = false 
        };
        _settingsManager.SaveSettings(originalSettings);
        
        var backupPath = Path.Combine(_testDirectory, "backup.dat");
        _settingsManager.BackupSettings(backupPath);
        
        // Modify settings
        var modifiedSettings = new AppSettings 
        { 
            OutputDirectory = _testDirectory,
            ShowNotifications = true 
        };
        _settingsManager.SaveSettings(modifiedSettings);

        // Act
        var result = _settingsManager.RestoreSettings(backupPath);

        // Assert
        Assert.True(result);
        var restoredSettings = _settingsManager.LoadSettings();
        Assert.False(restoredSettings.ShowNotifications); // Should match original
    }

    [Fact]
    public void SettingsChanged_EventRaised_WhenSettingsSaved()
    {
        // Arrange
        var eventRaised = false;
        AppSettings? eventSettings = null;
        
        _settingsManager.SettingsChanged += (sender, args) =>
        {
            eventRaised = true;
            eventSettings = args.Settings;
        };

        var settings = new AppSettings { OutputDirectory = _testDirectory };

        // Act
        _settingsManager.SaveSettings(settings);

        // Assert
        Assert.True(eventRaised);
        Assert.NotNull(eventSettings);
        Assert.Equal(_testDirectory, eventSettings.OutputDirectory);
    }

    public void Dispose()
    {
        // Clean up test directory
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, true);
        }
    }
}