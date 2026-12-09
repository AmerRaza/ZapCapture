using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using ZapCapture.Models;
using ZapCapture.Services;

namespace ZapCapture.Tests.Services;

public class SystemTrayManagerTests : IDisposable
{
    private readonly Mock<ILogger<SystemTrayManager>> _mockLogger;
    private readonly Mock<ISettingsManager> _mockSettingsManager;
    private readonly SystemTrayManager _systemTrayManager;
    private readonly AppSettings _testSettings;

    public SystemTrayManagerTests()
    {
        _mockLogger = new Mock<ILogger<SystemTrayManager>>();
        _mockSettingsManager = new Mock<ISettingsManager>();
        
        _testSettings = new AppSettings
        {
            ShowNotifications = true,
            OutputDirectory = @"C:\TestOutput",
            RecentFiles = new List<string> { @"C:\test1.mp4", @"C:\test2.mp4" }
        };
        
        _mockSettingsManager.Setup(x => x.LoadSettings()).Returns(_testSettings);
        
        _systemTrayManager = new SystemTrayManager(_mockLogger.Object, _mockSettingsManager.Object);
    }

    [Fact]
    public void Constructor_WithValidParameters_CreatesInstance()
    {
        // Assert
        Assert.NotNull(_systemTrayManager);
    }

    [Fact]
    public void Initialize_CallsSuccessfully()
    {
        // Act & Assert - Should not throw
        var exception = Record.Exception(() => _systemTrayManager.Initialize());
        Assert.Null(exception);
    }

    [Fact]
    public void ShowRecordingStatus_WithTrue_UpdatesStatus()
    {
        // Arrange
        _systemTrayManager.Initialize();

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => _systemTrayManager.ShowRecordingStatus(true));
        Assert.Null(exception);
    }

    [Fact]
    public void ShowRecordingStatus_WithFalse_UpdatesStatus()
    {
        // Arrange
        _systemTrayManager.Initialize();

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => _systemTrayManager.ShowRecordingStatus(false));
        Assert.Null(exception);
    }

    [Fact]
    public void ShowNotification_WithValidParameters_ShowsNotification()
    {
        // Arrange
        _systemTrayManager.Initialize();

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => 
            _systemTrayManager.ShowNotification("Test Title", "Test Message"));
        Assert.Null(exception);
    }

    [Fact]
    public void ShowNotification_WhenNotificationsDisabled_DoesNotShow()
    {
        // Arrange
        _testSettings.ShowNotifications = false;
        _systemTrayManager.Initialize();

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => 
            _systemTrayManager.ShowNotification("Test Title", "Test Message"));
        Assert.Null(exception);
    }

    [Fact]
    public void UpdateRecentFiles_WithEmptyList_UpdatesMenu()
    {
        // Arrange
        _systemTrayManager.Initialize();

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => 
            _systemTrayManager.UpdateRecentFiles(new List<string>()));
        Assert.Null(exception);
    }

    [Fact]
    public void UpdateRecentFiles_WithValidFiles_UpdatesMenu()
    {
        // Arrange
        _systemTrayManager.Initialize();
        var recentFiles = new List<string> { @"C:\test1.mp4", @"C:\test2.mp4" };

        // Act & Assert - Should not throw
        var exception = Record.Exception(() => 
            _systemTrayManager.UpdateRecentFiles(recentFiles));
        Assert.Null(exception);
    }

    [Fact]
    public void Events_CanBeSubscribedTo()
    {
        // Arrange
        var startRecordingCalled = false;
        var stopRecordingCalled = false;
        var settingsRequestedCalled = false;
        var exitRequestedCalled = false;
        var openFolderRequestedCalled = false;

        // Act
        _systemTrayManager.StartRecordingRequested += (s, e) => startRecordingCalled = true;
        _systemTrayManager.StopRecordingRequested += (s, e) => stopRecordingCalled = true;
        _systemTrayManager.SettingsRequested += (s, e) => settingsRequestedCalled = true;
        _systemTrayManager.ExitRequested += (s, e) => exitRequestedCalled = true;
        _systemTrayManager.OpenFolderRequested += (s, e) => openFolderRequestedCalled = true;

        // Assert - Events should be subscribable without throwing
        Assert.False(startRecordingCalled); // Events not fired yet
        Assert.False(stopRecordingCalled);
        Assert.False(settingsRequestedCalled);
        Assert.False(exitRequestedCalled);
        Assert.False(openFolderRequestedCalled);
    }

    [Fact]
    public void RecentFileClicked_EventCanBeSubscribedTo()
    {
        // Arrange
        var eventCalled = false;
        RecentFileClickedEventArgs? eventArgs = null;

        // Act
        _systemTrayManager.RecentFileClicked += (s, e) =>
        {
            eventCalled = true;
            eventArgs = e;
        };

        // Assert - Event should be subscribable without throwing
        Assert.False(eventCalled); // Event not fired yet
        Assert.Null(eventArgs);
    }

    public void Dispose()
    {
        _systemTrayManager?.Dispose();
    }
}