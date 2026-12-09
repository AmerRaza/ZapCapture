using Xunit;
using ZapCapture.Models;

namespace ZapCapture.Tests.Models;

public class RecordingSessionTests
{
    [Fact]
    public void RecordingSession_DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var session = new RecordingSession();

        // Assert
        Assert.NotEqual(Guid.Empty, session.Id);
        Assert.Equal(RecordingStatus.Idle, session.Status);
        Assert.NotNull(session.Options);
        Assert.Empty(session.FilePath);
        Assert.Equal(0, session.FileSizeBytes);
        Assert.Null(session.EndTime);
    }

    [Fact]
    public void Duration_WhenRecordingNotEnded_ReturnsCurrentDuration()
    {
        // Arrange
        var session = new RecordingSession
        {
            StartTime = DateTime.Now.AddMinutes(-5)
        };

        // Act
        var duration = session.Duration;

        // Assert
        Assert.True(duration.TotalMinutes >= 4.9); // Allow for small timing differences
        Assert.True(duration.TotalMinutes <= 5.1);
    }

    [Fact]
    public void Duration_WhenRecordingEnded_ReturnsActualDuration()
    {
        // Arrange
        var startTime = DateTime.Now.AddMinutes(-10);
        var endTime = startTime.AddMinutes(5);
        var session = new RecordingSession
        {
            StartTime = startTime,
            EndTime = endTime
        };

        // Act
        var duration = session.Duration;

        // Assert
        Assert.Equal(TimeSpan.FromMinutes(5), duration);
    }

    [Fact]
    public void FormattedFileSize_WithZeroBytes_ReturnsZeroB()
    {
        // Arrange
        var session = new RecordingSession { FileSizeBytes = 0 };

        // Act
        var formatted = session.FormattedFileSize;

        // Assert
        Assert.Equal("0 B", formatted);
    }

    [Fact]
    public void FormattedFileSize_WithKilobytes_ReturnsCorrectFormat()
    {
        // Arrange
        var session = new RecordingSession { FileSizeBytes = 1536 }; // 1.5 KB

        // Act
        var formatted = session.FormattedFileSize;

        // Assert
        Assert.Equal("1.5 KB", formatted);
    }

    [Fact]
    public void FormattedFileSize_WithMegabytes_ReturnsCorrectFormat()
    {
        // Arrange
        var session = new RecordingSession { FileSizeBytes = 2621440 }; // 2.5 MB

        // Act
        var formatted = session.FormattedFileSize;

        // Assert
        Assert.Equal("2.5 MB", formatted);
    }

    [Fact]
    public void FormattedDuration_WithHours_IncludesHours()
    {
        // Arrange
        var session = new RecordingSession
        {
            StartTime = DateTime.Now.AddHours(-2).AddMinutes(-30).AddSeconds(-45),
            EndTime = DateTime.Now
        };

        // Act
        var formatted = session.FormattedDuration;

        // Assert
        Assert.Contains("2:30:45", formatted);
    }

    [Fact]
    public void FormattedDuration_WithoutHours_ExcludesHours()
    {
        // Arrange
        var session = new RecordingSession
        {
            StartTime = DateTime.Now.AddMinutes(-5).AddSeconds(-30),
            EndTime = DateTime.Now
        };

        // Act
        var formatted = session.FormattedDuration;

        // Assert
        Assert.Equal("5:30", formatted);
    }
}