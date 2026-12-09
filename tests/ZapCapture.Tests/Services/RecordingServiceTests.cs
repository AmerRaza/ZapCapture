using Microsoft.Extensions.Logging;
using Moq;
using System.IO;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

public class RecordingServiceTests : IDisposable
{
    private readonly Mock<ILogger<RecordingService>> _mockLogger;
    private readonly Mock<ISettingsManager> _mockSettingsManager;
    private readonly RecordingService _recordingService;
    private readonly AppSettings _testSettings;
    private readonly string _testDirectory;

    public RecordingServiceTests()
    {
        _mockLogger = new Mock<ILogger<RecordingService>>();
        _mockSettingsManager = new Mock<ISettingsManager>();
        
        // Create a temporary directory for testing
        _testDirectory = Path.Combine(Path.GetTempPath(), "ZapCaptureTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testDirectory);
        
        _testSettings = new AppSettings
        {
            OutputDirectory = _testDirectory,
            RecentFiles = new List<string>(),
            MaxRecentFiles = 10
        };
        
        _mockSettingsManager.Setup(x => x.LoadSettings()).Returns(_testSettings);
        
        _recordingService = new RecordingService(_mockLogger.Object, _mockSettingsManager.Object);
    }

    [Fact]
    public void Constructor_WithValidParameters_CreatesInstance()
    {
        // Assert
        Assert.NotNull(_recordingService);
        Assert.False(_recordingService.IsRecording);
        Assert.Equal(RecordingStatus.Idle, _recordingService.CurrentStatus);
        Assert.Null(_recordingService.CurrentSession);
    }

    [Fact]
    public async Task StartRecordingAsync_WithValidOptions_ReturnsTrue()
    {
        // Arrange
        var options = new RecordingOptions
        {
            OutputPath = Path.Combine(_testDirectory, "test.mp4"),
            IncludeSystemAudio = true,
            IncludeMicrophoneAudio = false
        };

        // Act
        var result = await _recordingService.StartRecordingAsync(options);

        // Assert
        Assert.True(result);
        Assert.True(_recordingService.IsRecording);
        Assert.Equal(RecordingStatus.Recording, _recordingService.CurrentStatus);
        Assert.NotNull(_recordingService.CurrentSession);
    }

    [Fact]
    public async Task StartRecordingAsync_WithInvalidOptions_ReturnsFalse()
    {
        // Arrange
        var options = new RecordingOptions
        {
            OutputPath = "", // Invalid - empty path
            IncludeSystemAudio = true
        };

        // Act
        var result = await _recordingService.StartRecordingAsync(options);

        // Assert
        Assert.False(result);
        Assert.False(_recordingService.IsRecording);
        Assert.Equal(RecordingStatus.Idle, _recordingService.CurrentStatus);
    }

    [Fact]
    public async Task StartRecordingAsync_WhenAlreadyRecording_ReturnsFalse()
    {
        // Arrange
        var options1 = new RecordingOptions
        {
            OutputPath = Path.Combine(_testDirectory, "test1.mp4")
        };
        var options2 = new RecordingOptions
        {
            OutputPath = Path.Combine(_testDirectory, "test2.mp4")
        };

        await _recordingService.StartRecordingAsync(options1);

        // Act
        var result = await _recordingService.StartRecordingAsync(options2);

        // Assert
        Assert.False(result);
        Assert.True(_recordingService.IsRecording); // Still recording the first one
    }

    [Fact]
    public async Task StopRecordingAsync_WhenRecording_StopsSuccessfully()
    {
        // Arrange
        var options = new RecordingOptions
        {
            OutputPath = Path.Combine(_testDirectory, "test.mp4")
        };
        await _recordingService.StartRecordingAsync(options);

        // Act
        await _recordingService.StopRecordingAsync();

        // Assert
        Assert.False(_recordingService.IsRecording);
        Assert.Equal(RecordingStatus.Idle, _recordingService.CurrentStatus);
        Assert.Null(_recordingService.CurrentSession);
    }

    [Fact]
    public async Task StopRecordingAsync_WhenNotRecording_DoesNotThrow()
    {
        // Act & Assert
        var exception = await Record.ExceptionAsync(async () => 
            await _recordingService.StopRecordingAsync());
        
        Assert.Null(exception);
    }

    [Fact]
    public async Task PauseRecordingAsync_ReturnsExpectedResult()
    {
        // Act
        var result = await _recordingService.PauseRecordingAsync();

        // Assert
        Assert.False(result); // Not implemented in MVP
    }

    [Fact]
    public async Task ResumeRecordingAsync_ReturnsExpectedResult()
    {
        // Act
        var result = await _recordingService.ResumeRecordingAsync();

        // Assert
        Assert.False(result); // Not implemented in MVP
    }

    [Fact]
    public void GetRecentSessions_WithEmptyRecentFiles_ReturnsEmptyList()
    {
        // Act
        var sessions = _recordingService.GetRecentSessions();

        // Assert
        Assert.NotNull(sessions);
        Assert.Empty(sessions);
    }

    [Fact]
    public void GetRecentSessions_WithValidFiles_ReturnsSessions()
    {
        // Arrange
        var testFile = Path.Combine(_testDirectory, "existing.mp4");
        File.WriteAllText(testFile, "test content");
        
        _testSettings.RecentFiles.Add(testFile);

        // Act
        var sessions = _recordingService.GetRecentSessions();

        // Assert
        Assert.NotNull(sessions);
        Assert.Single(sessions);
        Assert.Equal(testFile, sessions[0].FilePath);
        Assert.Equal(RecordingStatus.Completed, sessions[0].Status);
    }

    [Fact]
    public async Task StatusChanged_EventRaised_WhenStatusChanges()
    {
        // Arrange
        var eventRaised = false;
        RecordingStatusEventArgs? eventArgs = null;
        
        _recordingService.StatusChanged += (sender, args) =>
        {
            eventRaised = true;
            eventArgs = args;
        };

        var options = new RecordingOptions
        {
            OutputPath = Path.Combine(_testDirectory, "test.mp4")
        };

        // Act
        await _recordingService.StartRecordingAsync(options);

        // Assert
        Assert.True(eventRaised);
        Assert.NotNull(eventArgs);
        Assert.Equal(RecordingStatus.Recording, eventArgs.Status);
    }

    [Fact]
    public async Task RecordingCompleted_EventRaised_WhenRecordingStops()
    {
        // Arrange
        var eventRaised = false;
        RecordingCompletedEventArgs? eventArgs = null;
        
        _recordingService.RecordingCompleted += (sender, args) =>
        {
            eventRaised = true;
            eventArgs = args;
        };

        var options = new RecordingOptions
        {
            OutputPath = Path.Combine(_testDirectory, "test.mp4")
        };

        await _recordingService.StartRecordingAsync(options);

        // Act
        await _recordingService.StopRecordingAsync();

        // Assert
        Assert.True(eventRaised);
        Assert.NotNull(eventArgs);
        Assert.True(eventArgs.Success);
        Assert.Contains("test.mp4", eventArgs.FilePath);
    }

    [Fact]
    public void Dispose_WhenCalled_DoesNotThrow()
    {
        // Act & Assert
        var exception = Record.Exception(() => _recordingService.Dispose());
        Assert.Null(exception);
    }

    [Fact]
    public void Dispose_CalledMultipleTimes_DoesNotThrow()
    {
        // Act & Assert
        var exception1 = Record.Exception(() => _recordingService.Dispose());
        var exception2 = Record.Exception(() => _recordingService.Dispose());
        
        Assert.Null(exception1);
        Assert.Null(exception2);
    }

    public void Dispose()
    {
        _recordingService?.Dispose();
        
        // Clean up test directory
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, true);
        }
    }
}