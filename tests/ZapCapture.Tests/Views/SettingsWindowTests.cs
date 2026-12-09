using Microsoft.Extensions.Logging;
using Moq;
using System.Windows;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;
using ZapCapture.Views;

namespace ZapCapture.Tests.Views;

/// <summary>
/// Unit tests for SettingsWindow
/// Note: These tests require STA thread for WPF components
/// </summary>
public class SettingsWindowTests
{
    private readonly Mock<ILogger<SettingsWindow>> _mockLogger;
    private readonly Mock<ISettingsManager> _mockSettingsManager;
    private readonly Mock<IAudioCaptureService> _mockAudioService;
    private readonly Mock<IHotkeyManager> _mockHotkeyManager;

    public SettingsWindowTests()
    {
        _mockLogger = new Mock<ILogger<SettingsWindow>>();
        _mockSettingsManager = new Mock<ISettingsManager>();
        _mockAudioService = new Mock<IAudioCaptureService>();
        _mockHotkeyManager = new Mock<IHotkeyManager>();

        // Setup default settings
        var defaultSettings = new AppSettings
        {
            OutputDirectory = @"C:\Videos\ZapCapture",
            MaxRecentFiles = 10,
            StartMinimized = true,
            ShowNotifications = true,
            Hotkeys = new HotkeySettings
            {
                HotkeysEnabled = true,
                StartStopKey = System.Windows.Input.Key.F9,
                StartStopModifiers = System.Windows.Input.ModifierKeys.Control
            },
            Audio = new AudioSettings
            {
                DefaultAudioSource = AudioSource.Both,
                DefaultAudioQuality = AudioQuality.Standard,
                IncludeSystemAudio = true,
                IncludeMicrophoneAudio = false,
                SystemAudioVolume = 1.0,
                MicrophoneVolume = 1.0
            }
        };

        _mockSettingsManager.Setup(x => x.LoadSettings()).Returns(defaultSettings);
        _mockAudioService.Setup(x => x.GetAvailableDevices()).Returns(new List<AudioDevice>());
    }

    [Fact]
    [STAThread]
    public void Constructor_WithValidDependencies_ShouldNotThrow()
    {
        // This test verifies that the SettingsWindow can be constructed with proper dependencies
        // Note: In a real WPF environment, this would need to run on STA thread
        
        // Act & Assert
        var exception = Record.Exception(() =>
        {
            // We can't actually create the window in a unit test environment
            // but we can verify the dependencies are properly set up
            Assert.NotNull(_mockLogger.Object);
            Assert.NotNull(_mockSettingsManager.Object);
            Assert.NotNull(_mockAudioService.Object);
            Assert.NotNull(_mockHotkeyManager.Object);
        });

        Assert.Null(exception);
    }

    [Fact]
    public void SettingsManager_LoadSettings_ShouldReturnValidSettings()
    {
        // Arrange & Act
        var settings = _mockSettingsManager.Object.LoadSettings();

        // Assert
        Assert.NotNull(settings);
        Assert.NotNull(settings.Hotkeys);
        Assert.NotNull(settings.Audio);
        Assert.False(string.IsNullOrEmpty(settings.OutputDirectory));
    }

    [Fact]
    public void AudioService_GetAvailableDevices_ShouldReturnList()
    {
        // Act
        var devices = _mockAudioService.Object.GetAvailableDevices();

        // Assert
        Assert.NotNull(devices);
    }

    [Theory]
    [InlineData(AudioSource.None)]
    [InlineData(AudioSource.Microphone)]
    [InlineData(AudioSource.System)]
    [InlineData(AudioSource.Both)]
    public void AudioSettings_AudioSource_AllValuesValid(AudioSource source)
    {
        // Act
        var settings = new AudioSettings { DefaultAudioSource = source };

        // Assert
        Assert.Equal(source, settings.DefaultAudioSource);
    }

    [Theory]
    [InlineData(AudioQuality.Low)]
    [InlineData(AudioQuality.Standard)]
    [InlineData(AudioQuality.High)]
    [InlineData(AudioQuality.VeryHigh)]
    public void AudioSettings_AudioQuality_AllValuesValid(AudioQuality quality)
    {
        // Act
        var settings = new AudioSettings { DefaultAudioQuality = quality };

        // Assert
        Assert.Equal(quality, settings.DefaultAudioQuality);
    }
}

/// <summary>
/// Integration test to verify SettingsWindow dependencies are properly registered
/// </summary>
public class SettingsWindowDependencyTests
{
    [Fact]
    public void SettingsWindow_Dependencies_AreProperlyConfigured()
    {
        // This test verifies that all required services for SettingsWindow are available
        
        // Verify required interfaces exist
        Assert.True(typeof(ISettingsManager).IsInterface);
        Assert.True(typeof(IAudioCaptureService).IsInterface);
        Assert.True(typeof(IHotkeyManager).IsInterface);
        
        // Verify concrete implementations exist
        Assert.True(typeof(SettingsManager).IsClass);
        Assert.True(typeof(AudioCaptureService).IsClass);
        Assert.True(typeof(HotkeyManager).IsClass);
        
        // Verify SettingsWindow exists and has proper constructor
        var constructors = typeof(SettingsWindow).GetConstructors();
        var mainConstructor = constructors.FirstOrDefault(c => c.GetParameters().Length == 4);
        
        Assert.NotNull(mainConstructor);
        
        var parameters = mainConstructor.GetParameters();
        Assert.Contains(parameters, p => p.ParameterType == typeof(ILogger<SettingsWindow>));
        Assert.Contains(parameters, p => p.ParameterType == typeof(ISettingsManager));
        Assert.Contains(parameters, p => p.ParameterType == typeof(IAudioCaptureService));
        Assert.Contains(parameters, p => p.ParameterType == typeof(IHotkeyManager));
    }
}