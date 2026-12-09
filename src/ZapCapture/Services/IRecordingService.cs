using ZapCapture.Models;

namespace ZapCapture.Services;

/// <summary>
/// Interface for managing screen recording functionality
/// </summary>
public interface IRecordingService
{
    /// <summary>
    /// Gets a value indicating whether recording is currently active
    /// </summary>
    bool IsRecording { get; }

    /// <summary>
    /// Gets the current recording status
    /// </summary>
    RecordingStatus CurrentStatus { get; }

    /// <summary>
    /// Gets the current recording session (if any)
    /// </summary>
    RecordingSession? CurrentSession { get; }

    /// <summary>
    /// Starts recording with the specified options
    /// </summary>
    /// <param name="options">Recording configuration options</param>
    /// <returns>True if recording started successfully, false otherwise</returns>
    Task<bool> StartRecordingAsync(RecordingOptions options);

    /// <summary>
    /// Stops the current recording session
    /// </summary>
    /// <returns>Task representing the stop operation</returns>
    Task StopRecordingAsync();

    /// <summary>
    /// Pauses the current recording session (future feature)
    /// </summary>
    /// <returns>True if pause was successful, false otherwise</returns>
    Task<bool> PauseRecordingAsync();

    /// <summary>
    /// Resumes a paused recording session (future feature)
    /// </summary>
    /// <returns>True if resume was successful, false otherwise</returns>
    Task<bool> ResumeRecordingAsync();

    /// <summary>
    /// Gets a list of recent recording sessions
    /// </summary>
    /// <param name="count">Maximum number of sessions to return</param>
    /// <returns>List of recent recording sessions</returns>
    List<RecordingSession> GetRecentSessions(int count = 10);

    /// <summary>
    /// Checks if recording can be started based on system requirements
    /// </summary>
    /// <returns>True if recording can start, false otherwise</returns>
    bool CanStartRecording();

    /// <summary>
    /// Gets a human-readable status message for the current recording state
    /// </summary>
    /// <returns>Status message describing current recording state</returns>
    string GetRecordingStatusMessage();

    /// <summary>
    /// Event raised when recording status changes
    /// </summary>
    event EventHandler<RecordingStatusEventArgs>? StatusChanged;

    /// <summary>
    /// Event raised when recording is completed
    /// </summary>
    event EventHandler<RecordingCompletedEventArgs>? RecordingCompleted;
}