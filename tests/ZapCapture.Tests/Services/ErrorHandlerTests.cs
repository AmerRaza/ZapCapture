using Microsoft.Extensions.Logging;
using Moq;
using System.IO;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

public class ErrorHandlerTests : IDisposable
{
    private readonly Mock<ILogger<ErrorHandler>> _mockLogger;
    private readonly Mock<ISystemTrayManager> _mockSystemTrayManager;
    private readonly Mock<IScreenCaptureService> _mockScreenCaptureService;
    private readonly Mock<IAudioCaptureService> _mockAudioCaptureService;
    private readonly ErrorHandler _errorHandler;

    public ErrorHandlerTests()
    {
        _mockLogger = new Mock<ILogger<ErrorHandler>>();
        _mockSystemTrayManager = new Mock<ISystemTrayManager>();
        _mockScreenCaptureService = new Mock<IScreenCaptureService>();
        _mockAudioCaptureService = new Mock<IAudioCaptureService>();
        
        _errorHandler = new ErrorHandler(
            _mockLogger.Object,
            _mockSystemTrayManager.Object,
            _mockScreenCaptureService.Object,
            _mockAudioCaptureService.Object);
    }

    [Fact]
    public void HandleError_WithException_LogsAndNotifies()
    {
        // Arrange
        var exception = new InvalidOperationException("Test exception");
        var context = "Test Context";

        // Act
        _errorHandler.HandleError(exception, context, true, ErrorSeverity.Error);

        // Assert
        _mockSystemTrayManager.Verify(x => x.ShowNotification(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public void HandleError_WithMessage_LogsAndNotifies()
    {
        // Arrange
        var message = "Test error message";
        var context = "Test Context";

        // Act
        _errorHandler.HandleError(message, context, true, ErrorSeverity.Warning);

        // Assert
        _mockSystemTrayManager.Verify(x => x.ShowNotification(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public void HandleError_WithCriticalSeverity_RaisesCriticalErrorEvent()
    {
        // Arrange
        var exception = new Exception("Critical error");
        var context = "Critical Context";
        var eventRaised = false;

        _errorHandler.CriticalErrorOccurred += (sender, e) => eventRaised = true;

        // Act
        _errorHandler.HandleError(exception, context, true, ErrorSeverity.Critical);

        // Assert
        Assert.True(eventRaised);
    }

    [Fact]
    public async Task HandleScreenCaptureError_WithFallback_AttemptsFallback()
    {
        // Arrange
        var exception = new UnauthorizedAccessException("Screen capture denied");

        // Act
        var result = await _errorHandler.HandleScreenCaptureError(exception, true);

        // Assert
        _mockSystemTrayManager.Verify(x => x.ShowNotification(It.IsAny<string>(), It.IsAny<string>()), Times.AtLeastOnce);
    }

    [Theory]
    [InlineData(AudioSource.Both, AudioSource.System)]
    [InlineData(AudioSource.System, AudioSource.Microphone)]
    [InlineData(AudioSource.Microphone, AudioSource.None)]
    [InlineData(AudioSource.None, AudioSource.None)]
    public void HandleAudioCaptureError_ReturnsCorrectFallback(AudioSource original, AudioSource expectedFallback)
    {
        // Arrange
        var exception = new InvalidOperationException("Audio capture failed");

        // Act
        var result = _errorHandler.HandleAudioCaptureError(exception, original);

        // Assert
        Assert.Equal(expectedFallback, result);
    }

    [Fact]
    public async Task HandleFileSystemError_WithDirectoryNotFound_CreatesDirectory()
    {
        // Arrange
        var exception = new DirectoryNotFoundException("Directory not found");
        var filePath = Path.Combine(Path.GetTempPath(), "test", "file.txt");

        // Act
        var result = await _errorHandler.HandleFileSystemError(exception, filePath);

        // Assert
        Assert.True(result.Resolved || result.AlternativePath != null);
    }

    [Fact]
    public async Task HandleFileSystemError_WithUnauthorizedAccess_RequiresUserAction()
    {
        // Arrange
        var exception = new UnauthorizedAccessException("Access denied");
        var filePath = "C:\\restricted\\file.txt";

        // Act
        var result = await _errorHandler.HandleFileSystemError(exception, filePath);

        // Assert
        Assert.True(result.RequiresUserAction);
        Assert.False(result.Resolved);
    }

    [Fact]
    public void CheckSystemHealth_WithValidDirectory_ReturnsHealthStatus()
    {
        // Arrange
        var outputDirectory = Path.GetTempPath();

        // Act
        var status = _errorHandler.CheckSystemHealth(outputDirectory);

        // Assert
        Assert.NotNull(status);
        Assert.True(status.AvailableDiskSpace > 0);
    }

    [Fact]
    public void CheckSystemHealth_WithInvalidDirectory_ReportsIssues()
    {
        // Arrange
        var outputDirectory = "Z:\\NonExistentDrive\\InvalidPath";

        // Act
        var status = _errorHandler.CheckSystemHealth(outputDirectory);

        // Assert
        Assert.False(status.IsHealthy);
        Assert.NotEmpty(status.CriticalIssues);
    }

    [Fact]
    public void ShowErrorNotification_WithCriticalSeverity_ShowsMessageBox()
    {
        // Arrange
        var title = "Critical Error";
        var message = "This is a critical error";

        // Act & Assert - This test verifies the method doesn't throw
        _errorHandler.ShowErrorNotification(title, message, ErrorSeverity.Critical);
        
        // Verify system tray notification was called
        _mockSystemTrayManager.Verify(x => x.ShowNotification(title, message), Times.Once);
    }

    [Fact]
    public void ErrorHandled_Event_IsRaisedCorrectly()
    {
        // Arrange
        var eventRaised = false;
        ErrorHandledEventArgs? capturedArgs = null;
        
        _errorHandler.ErrorHandled += (sender, e) =>
        {
            eventRaised = true;
            capturedArgs = e;
        };

        // Act
        _errorHandler.HandleError("Test message", "Test context", false, ErrorSeverity.Warning);

        // Assert
        Assert.True(eventRaised);
        Assert.NotNull(capturedArgs);
        Assert.Equal("Test message", capturedArgs.Message);
        Assert.Equal("Test context", capturedArgs.Context);
        Assert.Equal(ErrorSeverity.Warning, capturedArgs.Severity);
    }

    [Theory]
    [InlineData(typeof(UnauthorizedAccessException), "Access denied. Please check your permissions.")]
    [InlineData(typeof(DirectoryNotFoundException), "The specified directory was not found.")]
    [InlineData(typeof(FileNotFoundException), "The specified file was not found.")]
    [InlineData(typeof(NotSupportedException), "This operation is not supported on your system.")]
    [InlineData(typeof(OutOfMemoryException), "Insufficient memory available for this operation.")]
    public void HandleError_WithSpecificExceptions_ReturnsUserFriendlyMessages(Type exceptionType, string expectedMessage)
    {
        // Arrange
        var exception = (Exception)Activator.CreateInstance(exceptionType, "Test message")!;
        var eventRaised = false;
        string? actualMessage = null;

        _errorHandler.ErrorHandled += (sender, e) =>
        {
            eventRaised = true;
            actualMessage = e.Message;
        };

        // Act
        _errorHandler.HandleError(exception, "Test Context", false);

        // Assert
        Assert.True(eventRaised);
        Assert.Equal(expectedMessage, actualMessage);
    }

    [Fact]
    public void SystemHealthStatus_Properties_WorkCorrectly()
    {
        // Arrange & Act
        var status = new SystemHealthStatus
        {
            IsHealthy = true,
            AvailableDiskSpace = 1024 * 1024 * 1024,
            AvailableMemory = 512 * 1024 * 1024,
            CpuUsage = 25.5
        };

        status.Warnings.Add("Test warning");
        status.CriticalIssues.Add("Test critical issue");

        // Assert
        Assert.True(status.IsHealthy);
        Assert.Equal(1024 * 1024 * 1024, status.AvailableDiskSpace);
        Assert.Equal(512 * 1024 * 1024, status.AvailableMemory);
        Assert.Equal(25.5, status.CpuUsage);
        Assert.Single(status.Warnings);
        Assert.Single(status.CriticalIssues);
    }

    [Fact]
    public void FileSystemErrorResult_Properties_WorkCorrectly()
    {
        // Arrange & Act
        var result = new FileSystemErrorResult
        {
            Resolved = true,
            AlternativePath = "C:\\alternative\\path.txt",
            RecoveryAction = "Created alternative path",
            RequiresUserAction = false,
            Message = "Successfully recovered"
        };

        // Assert
        Assert.True(result.Resolved);
        Assert.Equal("C:\\alternative\\path.txt", result.AlternativePath);
        Assert.Equal("Created alternative path", result.RecoveryAction);
        Assert.False(result.RequiresUserAction);
        Assert.Equal("Successfully recovered", result.Message);
    }

    [Fact]
    public void ErrorAction_Properties_WorkCorrectly()
    {
        // Arrange
        var actionExecuted = false;
        var action = new ErrorAction
        {
            Name = "Test Action",
            Action = () => actionExecuted = true,
            IsPrimary = true
        };

        // Act
        action.Action();

        // Assert
        Assert.Equal("Test Action", action.Name);
        Assert.True(action.IsPrimary);
        Assert.True(actionExecuted);
    }

    public void Dispose()
    {
        // Cleanup if needed
    }
}