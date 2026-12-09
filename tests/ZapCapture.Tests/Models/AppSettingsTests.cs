using Xunit;
using ZapCapture.Models;

namespace ZapCapture.Tests.Models;

public class AppSettingsTests
{
    [Fact]
    public void AppSettings_DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var settings = new AppSettings();

        // Assert
        Assert.NotNull(settings.OutputDirectory);
        Assert.Contains("ZapCapture", settings.OutputDirectory);
        Assert.NotNull(settings.Hotkeys);
        Assert.NotNull(settings.Audio);
        Assert.NotNull(settings.RecentFiles);
        Assert.True(settings.StartMinimized);
        Assert.True(settings.ShowNotifications);
        Assert.Equal(10, settings.MaxRecentFiles);
    }

    [Fact]
    public void Validate_WithEmptyOutputDirectory_ReturnsError()
    {
        // Arrange
        var settings = new AppSettings { OutputDirectory = "" };

        // Act
        var errors = settings.Validate();

        // Assert
        Assert.Contains("Output directory is required", errors);
        Assert.False(settings.IsValid);
    }

    [Fact]
    public void Validate_WithInvalidMaxRecentFiles_ReturnsError()
    {
        // Arrange
        var settings = new AppSettings { MaxRecentFiles = -1 };

        // Act
        var errors = settings.Validate();

        // Assert
        Assert.Contains("Maximum recent files must be between 0 and 100", errors);
        Assert.False(settings.IsValid);
    }

    [Fact]
    public void Validate_WithInvalidAudioVolume_ReturnsError()
    {
        // Arrange
        var settings = new AppSettings();
        settings.Audio.SystemAudioVolume = 1.5; // Invalid - over 1.0

        // Act
        var errors = settings.Validate();

        // Assert
        Assert.Contains("System audio volume must be between 0.0 and 1.0", errors);
        Assert.False(settings.IsValid);
    }

    [Fact]
    public void Validate_WithValidSettings_ReturnsNoErrors()
    {
        // Arrange
        var settings = new AppSettings
        {
            OutputDirectory = @"C:\Videos\ZapCapture",
            MaxRecentFiles = 5
        };
        settings.Audio.SystemAudioVolume = 0.8;
        settings.Audio.MicrophoneVolume = 0.9;

        // Act
        var errors = settings.Validate();

        // Assert
        Assert.Empty(errors);
        Assert.True(settings.IsValid);
    }
}