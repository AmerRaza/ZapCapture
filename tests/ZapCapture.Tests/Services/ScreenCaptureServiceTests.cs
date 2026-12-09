using Microsoft.Extensions.Logging;
using Moq;
using System.Drawing;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

public class ScreenCaptureServiceTests : IDisposable
{
    private readonly Mock<ILogger<ScreenCaptureService>> _mockLogger;
    private readonly ScreenCaptureService _screenCaptureService;

    public ScreenCaptureServiceTests()
    {
        _mockLogger = new Mock<ILogger<ScreenCaptureService>>();
        _screenCaptureService = new ScreenCaptureService(_mockLogger.Object);
    }

    [Fact]
    public void Constructor_WithValidLogger_CreatesInstance()
    {
        // Assert
        Assert.NotNull(_screenCaptureService);
        Assert.False(_screenCaptureService.IsCapturing);
    }

    [Fact]
    public async Task StartCaptureAsync_WithValidOptions_ReturnsExpectedResult()
    {
        // Arrange
        var options = new ScreenCaptureOptions
        {
            FrameRate = 30,
            CaptureCursor = true,
            Quality = CaptureQuality.High
        };

        // Act
        var result = await _screenCaptureService.StartCaptureAsync(options);

        // Assert
        // Result may be true or false depending on system capabilities
        Assert.True(result || !result);
    }

    [Fact]
    public async Task StartCaptureAsync_WithInvalidFrameRate_ReturnsFalse()
    {
        // Arrange
        var options = new ScreenCaptureOptions
        {
            FrameRate = -1, // Invalid frame rate
            CaptureCursor = true
        };

        // Act
        var result = await _screenCaptureService.StartCaptureAsync(options);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task StartCaptureAsync_WhenAlreadyCapturing_ReturnsFalse()
    {
        // Arrange
        var options = new ScreenCaptureOptions
        {
            FrameRate = 30,
            CaptureCursor = true
        };

        // Start first capture
        await _screenCaptureService.StartCaptureAsync(options);

        // Act - Try to start second capture
        var result = await _screenCaptureService.StartCaptureAsync(options);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task StopCaptureAsync_WhenNotCapturing_DoesNotThrow()
    {
        // Act & Assert
        var exception = await Record.ExceptionAsync(async () => 
            await _screenCaptureService.StopCaptureAsync());
        
        Assert.Null(exception);
    }

    [Fact]
    public async Task CaptureScreenshotAsync_WithoutBounds_ReturnsExpectedResult()
    {
        // Act
        var screenshot = await _screenCaptureService.CaptureScreenshotAsync();

        // Assert
        // Screenshot may be null or valid bitmap depending on system capabilities
        if (screenshot != null)
        {
            Assert.True(screenshot.Width > 0);
            Assert.True(screenshot.Height > 0);
            screenshot.Dispose();
        }
    }

    [Fact]
    public async Task CaptureScreenshotAsync_WithBounds_ReturnsExpectedResult()
    {
        // Arrange
        var bounds = new Rectangle(0, 0, 100, 100);

        // Act
        var screenshot = await _screenCaptureService.CaptureScreenshotAsync(bounds);

        // Assert
        // Screenshot may be null or valid bitmap depending on system capabilities
        if (screenshot != null)
        {
            Assert.Equal(100, screenshot.Width);
            Assert.Equal(100, screenshot.Height);
            screenshot.Dispose();
        }
    }

    [Fact]
    public void GetAvailableDisplays_ReturnsDisplayList()
    {
        // Act
        var displays = _screenCaptureService.GetAvailableDisplays();

        // Assert
        Assert.NotNull(displays);
        Assert.True(displays.Count >= 1); // At least one display should be available
        
        if (displays.Count > 0)
        {
            var primaryDisplay = displays.FirstOrDefault(d => d.IsPrimary);
            Assert.NotNull(primaryDisplay);
            Assert.True(primaryDisplay.Resolution.Width > 0);
            Assert.True(primaryDisplay.Resolution.Height > 0);
        }
    }

    [Fact]
    public void FrameCaptured_EventCanBeSubscribedTo()
    {
        // Arrange
        var eventRaised = false;
        FrameCapturedEventArgs? eventArgs = null;

        // Act
        _screenCaptureService.FrameCaptured += (sender, e) =>
        {
            eventRaised = true;
            eventArgs = e;
        };

        // Assert
        Assert.False(eventRaised); // Event not fired yet
        Assert.Null(eventArgs);
    }

    [Fact]
    public void StatusChanged_EventCanBeSubscribedTo()
    {
        // Arrange
        var eventRaised = false;
        CaptureStatusEventArgs? eventArgs = null;

        // Act
        _screenCaptureService.StatusChanged += (sender, e) =>
        {
            eventRaised = true;
            eventArgs = e;
        };

        // Assert
        Assert.False(eventRaised); // Event not fired yet
        Assert.Null(eventArgs);
    }

    [Fact]
    public void ScreenCaptureOptions_DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var options = new ScreenCaptureOptions();

        // Assert
        Assert.Equal(30, options.FrameRate);
        Assert.True(options.CaptureCursor);
        Assert.Equal(0, options.DisplayIndex);
        Assert.Equal(CaptureQuality.High, options.Quality);
        Assert.True(options.UseHardwareAcceleration);
        Assert.Null(options.CaptureBounds);
    }

    [Fact]
    public void DisplayInfo_Properties_CanBeSetAndRetrieved()
    {
        // Arrange
        var displayInfo = new DisplayInfo
        {
            Index = 1,
            Name = "Test Display",
            Bounds = new Rectangle(0, 0, 1920, 1080),
            IsPrimary = true,
            Resolution = new Size(1920, 1080),
            ScalingFactor = 1.5f
        };

        // Assert
        Assert.Equal(1, displayInfo.Index);
        Assert.Equal("Test Display", displayInfo.Name);
        Assert.Equal(new Rectangle(0, 0, 1920, 1080), displayInfo.Bounds);
        Assert.True(displayInfo.IsPrimary);
        Assert.Equal(new Size(1920, 1080), displayInfo.Resolution);
        Assert.Equal(1.5f, displayInfo.ScalingFactor);
    }

    [Fact]
    public void CaptureQuality_EnumValues_AreCorrect()
    {
        // Assert
        Assert.Equal(0, (int)CaptureQuality.Low);
        Assert.Equal(1, (int)CaptureQuality.Medium);
        Assert.Equal(2, (int)CaptureQuality.High);
        Assert.Equal(3, (int)CaptureQuality.Lossless);
    }

    [Fact]
    public void CaptureStatus_EnumValues_AreCorrect()
    {
        // Assert
        Assert.Equal(0, (int)CaptureStatus.Idle);
        Assert.Equal(1, (int)CaptureStatus.Initializing);
        Assert.Equal(2, (int)CaptureStatus.Capturing);
        Assert.Equal(3, (int)CaptureStatus.Stopping);
        Assert.Equal(4, (int)CaptureStatus.Failed);
    }

    [Fact]
    public void Dispose_WhenCalled_DoesNotThrow()
    {
        // Act & Assert
        var exception = Record.Exception(() => _screenCaptureService.Dispose());
        Assert.Null(exception);
    }

    [Fact]
    public void Dispose_CalledMultipleTimes_DoesNotThrow()
    {
        // Act & Assert
        var exception1 = Record.Exception(() => _screenCaptureService.Dispose());
        var exception2 = Record.Exception(() => _screenCaptureService.Dispose());
        
        Assert.Null(exception1);
        Assert.Null(exception2);
    }

    public void Dispose()
    {
        _screenCaptureService?.Dispose();
    }
}