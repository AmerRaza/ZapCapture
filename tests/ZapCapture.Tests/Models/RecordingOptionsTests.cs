using Xunit;
using ZapCapture.Models;

namespace ZapCapture.Tests.Models;

public class RecordingOptionsTests
{
    [Fact]
    public void RecordingOptions_DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var options = new RecordingOptions();

        // Assert
        Assert.True(options.IncludeSystemAudio);
        Assert.True(options.IncludeMicrophoneAudio);
        Assert.Equal(VideoQuality.Standard, options.VideoQuality);
        Assert.Equal(AudioQuality.Standard, options.AudioQuality);
        Assert.Equal(AudioSource.Both, options.AudioSource);
        Assert.Equal(FrameRate.Fps30, options.FrameRate);
        Assert.True(options.CaptureCursor);
        Assert.Null(options.MaxDuration);
    }

    [Fact]
    public void VideoBitrate_ReturnsCorrectValueForQuality()
    {
        // Arrange
        var options = new RecordingOptions();

        // Act & Assert
        options.VideoQuality = VideoQuality.Low;
        Assert.Equal(2000, options.VideoBitrate);

        options.VideoQuality = VideoQuality.Standard;
        Assert.Equal(5000, options.VideoBitrate);

        options.VideoQuality = VideoQuality.High;
        Assert.Equal(8000, options.VideoBitrate);

        options.VideoQuality = VideoQuality.VeryHigh;
        Assert.Equal(12000, options.VideoBitrate);
    }

    [Fact]
    public void AudioBitrate_ReturnsCorrectValueForQuality()
    {
        // Arrange
        var options = new RecordingOptions();

        // Act & Assert
        options.AudioQuality = AudioQuality.Low;
        Assert.Equal(64, options.AudioBitrate);

        options.AudioQuality = AudioQuality.Standard;
        Assert.Equal(128, options.AudioBitrate);

        options.AudioQuality = AudioQuality.High;
        Assert.Equal(192, options.AudioBitrate);

        options.AudioQuality = AudioQuality.VeryHigh;
        Assert.Equal(256, options.AudioBitrate);
    }

    [Fact]
    public void Validate_WithEmptyOutputPath_ReturnsError()
    {
        // Arrange
        var options = new RecordingOptions { OutputPath = "" };

        // Act
        var errors = options.Validate();

        // Assert
        Assert.Contains("Output path is required", errors);
        Assert.False(options.IsValid);
    }

    [Fact]
    public void Validate_WithNegativeMaxDuration_ReturnsError()
    {
        // Arrange
        var options = new RecordingOptions 
        { 
            OutputPath = "test.mp4",
            MaxDuration = TimeSpan.FromSeconds(-1)
        };

        // Act
        var errors = options.Validate();

        // Assert
        Assert.Contains("Maximum duration must be greater than zero", errors);
        Assert.False(options.IsValid);
    }

    [Fact]
    public void Validate_WithValidOptions_ReturnsNoErrors()
    {
        // Arrange
        var options = new RecordingOptions 
        { 
            OutputPath = "test.mp4",
            MaxDuration = TimeSpan.FromMinutes(5)
        };

        // Act
        var errors = options.Validate();

        // Assert
        Assert.Empty(errors);
        Assert.True(options.IsValid);
    }
}