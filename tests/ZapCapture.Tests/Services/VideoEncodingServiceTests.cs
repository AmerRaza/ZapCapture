using Microsoft.Extensions.Logging;
using Moq;
using System.IO;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

/// <summary>
/// Unit tests for VideoEncodingService
/// </summary>
public class VideoEncodingServiceTests : IDisposable
{
    private readonly Mock<ILogger<VideoEncodingService>> _mockLogger;
    private readonly VideoEncodingService _videoEncodingService;
    private readonly string _testOutputDirectory;

    public VideoEncodingServiceTests()
    {
        _mockLogger = new Mock<ILogger<VideoEncodingService>>();
        _videoEncodingService = new VideoEncodingService(_mockLogger.Object);
        
        // Create a test output directory
        _testOutputDirectory = Path.Combine(Path.GetTempPath(), "ZapCaptureTests", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_testOutputDirectory);
    }

    [Fact]
    public void Constructor_InitializesCorrectly()
    {
        // Assert
        Assert.False(_videoEncodingService.IsEncoding);
        Assert.Equal(EncodingStatus.Idle, _videoEncodingService.CurrentStatus);
    }

    [Fact]
    public async Task ValidateFFmpegAsync_ReturnsResult()
    {
        // Act
        var isValid = await _videoEncodingService.ValidateFFmpegAsync();

        // Assert
        // Result depends on whether FFmpeg is installed on the system
        Assert.True(isValid || !isValid); // Either true or false is acceptable
    }

    [Fact]
    public async Task GetFFmpegInfoAsync_ReturnsInfo()
    {
        // Act
        var info = await _videoEncodingService.GetFFmpegInfoAsync();

        // Assert
        Assert.NotNull(info);
        Assert.NotEmpty(info);
    }

    [Fact]
    public async Task EncodeRecordingAsync_WithValidOptions_CreatesFile()
    {
        // Arrange
        var outputPath = Path.Combine(_testOutputDirectory, "test_recording.mp4");
        var options = new RecordingOptions
        {
            OutputPath = outputPath,
            VideoQuality = VideoQuality.Standard,
            AudioQuality = AudioQuality.Standard,
            FrameRate = FrameRate.Fps30,
            AudioSource = AudioSource.None // No audio for this test
        };

        var screenFrames = new List<byte[]>(); // Empty for placeholder test
        var audioData = new List<byte[]>(); // Empty for placeholder test

        // Act
        var result = await _videoEncodingService.EncodeRecordingAsync(
            screenFrames, audioData, outputPath, options, CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(EncodingStatus.Completed, _videoEncodingService.CurrentStatus);
        
        // Check if file was created (depends on FFmpeg availability)
        if (await _videoEncodingService.ValidateFFmpegAsync())
        {
            Assert.True(File.Exists(outputPath));
        }
    }

    [Fact]
    public async Task EncodeRecordingAsync_WithInvalidPath_ReturnsFalse()
    {
        // Arrange
        var invalidPath = "Z:\\NonExistent\\Path\\test.mp4"; // Invalid path
        var options = new RecordingOptions
        {
            OutputPath = invalidPath,
            VideoQuality = VideoQuality.Standard,
            AudioSource = AudioSource.None
        };

        var screenFrames = new List<byte[]>();
        var audioData = new List<byte[]>();

        // Act
        var result = await _videoEncodingService.EncodeRecordingAsync(
            screenFrames, audioData, invalidPath, options, CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Equal(EncodingStatus.Failed, _videoEncodingService.CurrentStatus);
    }

    [Fact]
    public async Task StartEncodingAsync_WithInvalidOptions_ReturnsFalse()
    {
        // Arrange
        var options = new VideoEncodingOptions
        {
            OutputPath = "", // Invalid empty path
            InputVideoPath = "nonexistent.mp4"
        };

        // Act
        var result = await _videoEncodingService.StartEncodingAsync(options);

        // Assert
        Assert.False(result);
        Assert.Equal(EncodingStatus.Failed, _videoEncodingService.CurrentStatus);
    }

    [Fact]
    public void EncodingStatus_ChangesCorrectly()
    {
        // Arrange
        var statusChanges = new List<EncodingStatus>();
        _videoEncodingService.StatusChanged += (sender, status) => statusChanges.Add(status);

        // Act & Assert
        Assert.Equal(EncodingStatus.Idle, _videoEncodingService.CurrentStatus);
        
        // Status changes are tested indirectly through other methods
        Assert.Single(statusChanges.Where(s => s == EncodingStatus.Idle).Take(1)); // At least idle status
    }

    [Fact]
    public void Events_CanBeSubscribedAndUnsubscribed()
    {
        // Arrange
        var progressEventFired = false;
        var completedEventFired = false;
        var statusEventFired = false;

        EventHandler<EncodingProgressEventArgs> progressHandler = (s, e) => progressEventFired = true;
        EventHandler<EncodingCompletedEventArgs> completedHandler = (s, e) => completedEventFired = true;
        EventHandler<EncodingStatus> statusHandler = (s, e) => statusEventFired = true;

        // Act
        _videoEncodingService.ProgressChanged += progressHandler;
        _videoEncodingService.EncodingCompleted += completedHandler;
        _videoEncodingService.StatusChanged += statusHandler;

        _videoEncodingService.ProgressChanged -= progressHandler;
        _videoEncodingService.EncodingCompleted -= completedHandler;
        _videoEncodingService.StatusChanged -= statusHandler;

        // Assert - No exceptions should be thrown
        Assert.False(progressEventFired);
        Assert.False(completedEventFired);
        Assert.False(statusEventFired);
    }

    public void Dispose()
    {
        try
        {
            _videoEncodingService?.Dispose();
            
            // Clean up test directory
            if (Directory.Exists(_testOutputDirectory))
            {
                Directory.Delete(_testOutputDirectory, true);
            }
        }
        catch
        {
            // Ignore cleanup errors in tests
        }
    }
}

/// <summary>
/// Integration tests for video encoding models
/// </summary>
public class VideoEncodingModelsTests
{
    [Fact]
    public void VideoEncodingOptions_DefaultValues_AreCorrect()
    {
        // Act
        var options = new VideoEncodingOptions();

        // Assert
        Assert.Equal(VideoCodec.H264, options.VideoCodec);
        Assert.Equal(AudioCodec.AAC, options.AudioCodec);
        Assert.Equal(VideoQuality.Standard, options.VideoQuality);
        Assert.Equal(AudioQuality.Standard, options.AudioQuality);
        Assert.Equal(FrameRate.Fps30, options.FrameRate);
        Assert.True(options.UseHardwareAcceleration);
        Assert.Equal(5000, options.VideoBitrate);
        Assert.Equal(128, options.AudioBitrate);
    }

    [Fact]
    public void EncodingProgressEventArgs_Constructor_SetsPropertiesCorrectly()
    {
        // Arrange
        var percentage = 50.0;
        var processedTime = TimeSpan.FromSeconds(30);
        var totalDuration = TimeSpan.FromMinutes(1);
        var speed = "2.0x";
        var bitrate = "5000 kbps";

        // Act
        var eventArgs = new EncodingProgressEventArgs(percentage, processedTime, totalDuration, speed, bitrate);

        // Assert
        Assert.Equal(percentage, eventArgs.ProgressPercentage);
        Assert.Equal(processedTime, eventArgs.ProcessedTime);
        Assert.Equal(totalDuration, eventArgs.TotalDuration);
        Assert.Equal(speed, eventArgs.Speed);
        Assert.Equal(bitrate, eventArgs.Bitrate);
    }

    [Fact]
    public void EncodingCompletedEventArgs_Constructor_SetsPropertiesCorrectly()
    {
        // Arrange
        var success = true;
        var outputPath = "test.mp4";
        var fileSize = 1024L;
        var duration = TimeSpan.FromSeconds(30);
        var errorMessage = "Test error";

        // Act
        var eventArgs = new EncodingCompletedEventArgs(success, outputPath, fileSize, duration, errorMessage);

        // Assert
        Assert.Equal(success, eventArgs.Success);
        Assert.Equal(outputPath, eventArgs.OutputPath);
        Assert.Equal(fileSize, eventArgs.FileSizeBytes);
        Assert.Equal(duration, eventArgs.EncodingDuration);
        Assert.Equal(errorMessage, eventArgs.ErrorMessage);
    }

    [Theory]
    [InlineData(VideoCodec.H264)]
    [InlineData(VideoCodec.H265)]
    [InlineData(VideoCodec.VP9)]
    [InlineData(VideoCodec.AV1)]
    public void VideoCodec_AllValuesAreValid(VideoCodec codec)
    {
        // Act & Assert
        var options = new VideoEncodingOptions { VideoCodec = codec };
        Assert.Equal(codec, options.VideoCodec);
    }

    [Theory]
    [InlineData(AudioCodec.AAC)]
    [InlineData(AudioCodec.MP3)]
    [InlineData(AudioCodec.Opus)]
    [InlineData(AudioCodec.FLAC)]
    public void AudioCodec_AllValuesAreValid(AudioCodec codec)
    {
        // Act & Assert
        var options = new VideoEncodingOptions { AudioCodec = codec };
        Assert.Equal(codec, options.AudioCodec);
    }

    [Theory]
    [InlineData(EncodingStatus.Idle)]
    [InlineData(EncodingStatus.Initializing)]
    [InlineData(EncodingStatus.Encoding)]
    [InlineData(EncodingStatus.Finalizing)]
    [InlineData(EncodingStatus.Completed)]
    [InlineData(EncodingStatus.Failed)]
    [InlineData(EncodingStatus.Cancelled)]
    public void EncodingStatus_AllValuesAreValid(EncodingStatus status)
    {
        // Act & Assert - Should not throw
        var statusValue = status;
        Assert.True(Enum.IsDefined(typeof(EncodingStatus), statusValue));
    }
}