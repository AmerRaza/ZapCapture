using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for managing system tray functionality
/// </summary>
public interface ISystemTrayManager : IDisposable
{
    /// <summary>
    /// Initializes the system tray icon and context menu
    /// </summary>
    void Initialize();

    /// <summary>
    /// Shows or hides the recording status in the system tray
    /// </summary>
    /// <param name="isRecording">True if recording is active, false otherwise</param>
    void ShowRecordingStatus(bool isRecording);

    /// <summary>
    /// Shows a notification balloon in the system tray
    /// </summary>
    /// <param name="title">Notification title</param>
    /// <param name="message">Notification message</param>
    /// <param name="timeout">Timeout in milliseconds (default 3000)</param>
    void ShowNotification(string title, string message, int timeout = 3000);

    /// <summary>
    /// Updates the recent files list in the context menu
    /// </summary>
    /// <param name="recentFiles">List of recent recording files</param>
    void UpdateRecentFiles(List<string> recentFiles);

    /// <summary>
    /// Event raised when user requests to start recording
    /// </summary>
    event EventHandler? StartRecordingRequested;

    /// <summary>
    /// Event raised when user requests to stop recording
    /// </summary>
    event EventHandler? StopRecordingRequested;

    /// <summary>
    /// Event raised when user requests to open settings
    /// </summary>
    event EventHandler? SettingsRequested;

    /// <summary>
    /// Event raised when user requests to exit the application
    /// </summary>
    event EventHandler? ExitRequested;

    /// <summary>
    /// Event raised when user clicks on a recent file
    /// </summary>
    event EventHandler<RecentFileClickedEventArgs>? RecentFileClicked;

    /// <summary>
    /// Event raised when user requests to open the output folder
    /// </summary>
    event EventHandler? OpenFolderRequested;
}