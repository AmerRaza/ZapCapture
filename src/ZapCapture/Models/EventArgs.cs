namespace ZapCapture.Models;

/// <summary>
/// Event arguments for recording status changes
/// </summary>
public class RecordingStatusEventArgs : EventArgs
{
    public RecordingStatus Status { get; }
    public string? Message { get; }

    public RecordingStatusEventArgs(RecordingStatus status, string? message = null)
    {
        Status = status;
        Message = message;
    }
}

/// <summary>
/// Event arguments for recording completion
/// </summary>
public class RecordingCompletedEventArgs : EventArgs
{
    public string FilePath { get; }
    public TimeSpan Duration { get; }
    public long FileSizeBytes { get; }
    public bool Success { get; }
    public string? ErrorMessage { get; }

    public RecordingCompletedEventArgs(string filePath, TimeSpan duration, long fileSizeBytes, bool success, string? errorMessage = null)
    {
        FilePath = filePath;
        Duration = duration;
        FileSizeBytes = fileSizeBytes;
        Success = success;
        ErrorMessage = errorMessage;
    }
}

/// <summary>
/// Event arguments for hotkey press events
/// </summary>
public class HotkeyPressedEventArgs : EventArgs
{
    public int HotkeyId { get; }

    public HotkeyPressedEventArgs(int hotkeyId)
    {
        HotkeyId = hotkeyId;
    }
}

/// <summary>
/// Event arguments for settings changes
/// </summary>
public class SettingsChangedEventArgs : EventArgs
{
    public AppSettings Settings { get; }

    public SettingsChangedEventArgs(AppSettings settings)
    {
        Settings = settings;
    }
}

/// <summary>
/// Event arguments for recent file clicks
/// </summary>
public class RecentFileClickedEventArgs : EventArgs
{
    public string FilePath { get; }
    public RecentFileAction Action { get; }

    public RecentFileClickedEventArgs(string filePath, RecentFileAction action)
    {
        FilePath = filePath;
        Action = action;
    }
}

/// <summary>
/// Actions that can be performed on recent files
/// </summary>
public enum RecentFileAction
{
    /// <summary>
    /// Open the file with default application
    /// </summary>
    Open,

    /// <summary>
    /// Show the file in Windows Explorer
    /// </summary>
    ShowInExplorer,

    /// <summary>
    /// Copy file path to clipboard
    /// </summary>
    CopyPath
}

/// <summary>
/// Event arguments for recording trigger events
/// </summary>
public class RecordingTriggerEventArgs : EventArgs
{
    public TriggerType TriggerType { get; }
    public TriggerAction Action { get; }
    public DateTime Timestamp { get; }
    public object? TriggerData { get; }

    public RecordingTriggerEventArgs(TriggerType triggerType, TriggerAction action, object? triggerData = null)
    {
        TriggerType = triggerType;
        Action = action;
        Timestamp = DateTime.Now;
        TriggerData = triggerData;
    }
}

/// <summary>
/// Types of recording triggers
/// </summary>
public enum TriggerType
{
    /// <summary>
    /// Long left mouse click trigger
    /// </summary>
    LongMouseClick,

    /// <summary>
    /// Escape key trigger
    /// </summary>
    EscapeKey,

    /// <summary>
    /// Global hotkey trigger
    /// </summary>
    Hotkey,

    /// <summary>
    /// System tray trigger
    /// </summary>
    SystemTray,

    /// <summary>
    /// Manual trigger (API call)
    /// </summary>
    Manual
}

/// <summary>
/// Actions that can be triggered
/// </summary>
public enum TriggerAction
{
    /// <summary>
    /// Start recording
    /// </summary>
    StartRecording,

    /// <summary>
    /// Stop recording
    /// </summary>
    StopRecording,

    /// <summary>
    /// Toggle recording (start if stopped, stop if started)
    /// </summary>
    ToggleRecording
}

/// <summary>
/// Represents a trigger conflict
/// </summary>
public class TriggerConflict
{
    public TriggerType ConflictingTrigger1 { get; set; }
    public TriggerType ConflictingTrigger2 { get; set; }
    public string Description { get; set; } = string.Empty;
    public TriggerConflictSeverity Severity { get; set; }
    public string? SuggestedResolution { get; set; }
}

/// <summary>
/// Severity levels for trigger conflicts
/// </summary>
public enum TriggerConflictSeverity
{
    /// <summary>
    /// Low severity - triggers may interfere but both can work
    /// </summary>
    Low,

    /// <summary>
    /// Medium severity - triggers may cause confusion or unexpected behavior
    /// </summary>
    Medium,

    /// <summary>
    /// High severity - triggers will definitely conflict and cause issues
    /// </summary>
    High
}

/// <summary>
/// Recording modes for ZapCapture
/// </summary>
public enum RecordingMode
{
    /// <summary>
    /// Zap Mode: Short recordings, stopped on mouse release
    /// </summary>
    Zap,

    /// <summary>
    /// Long Mode: Extended recordings, stopped with Esc key or hotkey
    /// </summary>
    Long
}