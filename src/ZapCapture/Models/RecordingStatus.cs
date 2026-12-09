namespace ZapCapture.Models;

/// <summary>
/// Enumeration of recording status states
/// </summary>
public enum RecordingStatus
{
    /// <summary>
    /// Recording is being initialized
    /// </summary>
    Starting,

    /// <summary>
    /// Recording is currently active
    /// </summary>
    Recording,

    /// <summary>
    /// Recording is being stopped and finalized
    /// </summary>
    Stopping,

    /// <summary>
    /// Recording completed successfully
    /// </summary>
    Completed,

    /// <summary>
    /// Recording failed due to an error
    /// </summary>
    Failed,

    /// <summary>
    /// Recording is idle/not active
    /// </summary>
    Idle
}